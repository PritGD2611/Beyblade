using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>
    /// Deterministic opponent policy. Selects configurations, launch inputs and legal
    /// steering intents; never modifies the assembled physical properties.
    /// </summary>
    public static class OpponentAI
    {
        /// <summary>Decision cadence in simulation ticks (240 Hz), independent of caller/render frame rate.</summary>
        public static int DecisionIntervalTicks(Difficulty difficulty)
        {
            switch (difficulty)
            {
                case Difficulty.Easy: return 48;
                case Difficulty.Hard: return 8;
                default: return 24;
            }
        }

        /// <summary>Creates a stateless slot-B decision function; BattleMatch holds its intent between decisions.</summary>
        public static Func<BattleSimulation, Vector2> CreateAdaptivePolicy(
            TopSpec self, TopSpec opponent, StadiumSpec stadium, Difficulty difficulty) =>
            simulation => ChooseControl(self, opponent, stadium, difficulty, simulation.B, simulation.A);

        /// <summary>Chooses a bounded planar steering intent from public physical state.</summary>
        public static Vector2 ChooseControl(TopSpec self, TopSpec opponent, StadiumSpec stadium,
            Difficulty difficulty, TopState state, TopState rival)
        {
            if (state.Burst || state.Out || rival.Burst || rival.Out || state.Rpm <= 35f ||
                !IsFinite(state.Rpm) || !IsFinite(rival.Rpm) ||
                !FiniteVector(state.Position) || !FiniteVector(state.Velocity) ||
                !FiniteVector(rival.Position) || !FiniteVector(rival.Velocity))
                return Vector2.zero;

            float adaptation = Adaptation(difficulty);
            float radius = PositiveOr(stadium.Radius, .48f);
            float topRadius = PositiveOr(self.Radius, .035f);
            float limit = Mathf.Max(topRadius, radius - topRadius);
            float risk = RingOutRisk(stadium);
            Vector2 radial = state.Position.normalized;
            float radialSpeed = Vector2.Dot(state.Velocity, radial);
            // Anticipate the next decision interval: slower reactions need a larger margin.
            float horizon = DecisionIntervalTicks(difficulty) * BattleSimulation.FixedDelta;
            float margin = limit - state.Position.magnitude - Mathf.Max(0f, radialSpeed) * horizon;
            float safety = Mathf.Max(.035f, limit * (.14f + risk * .12f));
            if (margin < safety && radial.sqrMagnitude > 0f)
                return -radial * Mathf.Clamp01((safety - margin) / safety + .25f);

            // Opposite objectives emerge from the actual top stats and live reserves.
            float offense = Rating(self.Attack) * .65f + Rating(self.Grip) * .35f;
            float endurance = Rating(self.Stamina) * .65f + Rating(self.Balance) * .35f;
            bool vulnerable = state.Stability < .52f || state.BurstStress > .66f ||
                state.Rpm < 280f || (state.Grounded && state.GyroSupport < .22f);
            bool behind = state.Rpm < rival.Rpm * (.85f + adaptation * .07f);
            bool pressure = offense > endurance * .95f || (behind && adaptation > .3f);
            Vector2 separation = rival.Position - state.Position;
            float distance = separation.magnitude;
            Vector2 threat = separation.normalized;
            float reach = topRadius + PositiveOr(opponent.Radius, .035f);
            float closing = Vector2.Dot(state.Velocity - rival.Velocity, threat);
            bool threatened = distance < reach + .10f + Mathf.Max(0f, closing) * horizon;
            Vector2 inward = -radial;
            if (vulnerable || (!pressure && threatened))
            {
                // Avoid a close incoming contact while favoring the safe interior.
                if (!threatened && state.Position.magnitude < limit * .45f) return Vector2.zero;
                return Vector2.ClampMagnitude((inward * .55f - threat * (threatened ? .60f : 0f))
                    * (vulnerable ? .85f : .65f), 1f);
            }

            if (pressure)
            {
                // Hard leads the moving target; easy reacts to the present position.
                Vector2 target = rival.Position + rival.Velocity * (.16f * adaptation);
                target = Vector2.ClampMagnitude(target, limit * .85f);
                Vector2 pursuit = target - state.Position;
                // Do not pay for steering into an already aligned, imminent impact.
                if (distance < reach + .025f && closing > .2f) return Vector2.zero;
                Vector2 desired = pursuit.normalized * (.48f + .40f * adaptation);
                Vector2 velocityDirection = state.Velocity.normalized;
                if (Vector2.Dot(desired, velocityDirection) > .72f && closing > .2f)
                    desired *= .35f;
                return Vector2.ClampMagnitude(desired + inward * (risk * .12f), 1f);
            }

            // Endurance builds spend no control energy in the safe interior.
            // A distant outward drift receives a small correction instead of constant steering.
            if (state.Position.magnitude > limit * .62f && radialSpeed > .04f)
                return inward * (.18f + .12f * adaptation);
            return Vector2.zero;
        }

        private static bool FiniteVector(Vector2 value) => IsFinite(value.x) && IsFinite(value.y);

        public static LaunchSignature ChooseLaunch(
            TopSpec self, TopSpec opponent, StadiumSpec stadium, Difficulty difficulty)
        {
            float adaptation = Adaptation(difficulty);
            float risk = RingOutRisk(stadium);

            // Attackers benefit from controlled lateral movement, while endurance builds
            // preserve spin by staying upright. A dangerous stadium discourages tilt.
            float offense = Rating(self.Attack) * 0.60f + Rating(self.Grip) * 0.40f;
            float endurance = Rating(self.Stamina) * 0.65f + Rating(self.Balance) * 0.35f;
            float attackPreference = Clamp01(0.5f + (offense - endurance) * 0.75f);
            float opportunity = Clamp01(0.5f + (Rating(opponent.Stamina) -
                Rating(opponent.Defense)) * 0.5f);
            float aggression = Clamp01(attackPreference +
                adaptation * (opportunity - 0.5f) * 0.65f - risk * 0.25f);

            // Lower difficulties commit less precisely to their preferred launch.
            // The actual RPM, tilt, aim and quality remain within player input bounds.
            float rpmBase, rpmRange, qualityBase, qualityRange, error;
            switch (difficulty)
            {
                case Difficulty.Hard:
                    rpmBase = 1110f; rpmRange = 130f;
                    qualityBase = 0.89f; qualityRange = 0.10f; error = 0f;
                    break;
                case Difficulty.Easy:
                    rpmBase = 760f; rpmRange = 150f;
                    qualityBase = 0.50f; qualityRange = 0.20f; error = 6f;
                    break;
                default:
                    rpmBase = 930f; rpmRange = 160f;
                    qualityBase = 0.73f; qualityRange = 0.14f; error = 3f;
                    break;
            }

            float stability = Clamp01(Rating(self.Balance) * 0.5f);
            float tilt = Lerp(2f, 21f, aggression) * (1f - risk * 0.30f);
            tilt += error * (1f - stability);
            float aim = Lerp(2f, 29f, aggression) * (1f - risk * 0.4f) + error;
            SpinDirection direction = self.Direction == SpinDirection.Left
                ? SpinDirection.Left : SpinDirection.Right;
            // Aim is signed relative to the inward heading, not an absolute world angle.
            aim *= (int)direction;

            return new LaunchSignature
            {
                Rpm = Clamp(rpmBase + rpmRange * Lerp(0.35f, 1f, aggression), 650f, 1250f),
                Angle = Clamp(tilt, 0f, 25f),
                Aim = Clamp(aim, -45f, 45f),
                Quality = Clamp01(qualityBase + qualityRange * stability),
                Direction = direction
            };
        }

        /// <summary>
        /// Returns the index of the best available build, or -1 if no valid candidate
        /// exists. The caller supplies the legal configurations; ties prefer the first.
        /// The candidate array is never modified.
        /// </summary>
        public static int ChooseConfiguration(
            TopSpec[] candidates, TopSpec opponent, StadiumSpec stadium, Difficulty difficulty)
        {
            if (candidates == null || candidates.Length == 0)
                return -1;

            float bestScore = float.NegativeInfinity;
            int bestIndex = -1;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!IsValid(candidates[i]))
                    continue;

                float score = ScoreConfiguration(candidates[i], opponent, stadium, difficulty);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }
            return bestIndex;
        }

        /// <summary>
        /// Rates a build using its actual properties and the public matchup information.
        /// This is a selection heuristic, not a prediction of simulation outcomes.
        /// </summary>
        public static float ScoreConfiguration(
            TopSpec candidate, TopSpec opponent, StadiumSpec stadium, Difficulty difficulty)
        {
            if (!IsValid(candidate))
                return float.NegativeInfinity;

            float adaptation = Adaptation(difficulty);
            float risk = RingOutRisk(stadium);
            float attack = Rating(candidate.Attack);
            float defense = Rating(candidate.Defense);
            float stamina = Rating(candidate.Stamina);
            float balance = Rating(candidate.Balance);
            float grip = Rating(candidate.Grip);
            float lockStrength = Rating(candidate.BurstResistance);
            float relativeMass = Relative(candidate.Mass, opponent.Mass, 0.04f);
            float relativeRadius = Relative(candidate.Radius, opponent.Radius, 0.035f);
            // A lower centre of mass and additional mass aid resistance to tipping.
            float lowCenter = 1f - Clamp01(candidate.CenterOfMass / candidate.Radius);
            float impact = 0.56f * attack + 0.24f * grip + 0.12f * relativeMass +
                0.08f * relativeRadius;
            float resilience = 0.36f * defense + 0.25f * balance + 0.25f * lockStrength +
                0.10f * relativeMass + 0.04f * lowCenter;
            float endurance = 0.60f * stamina + 0.25f * balance +
                0.15f * (2f - grip);
            float general = 0.34f * impact + 0.33f * resilience + 0.33f * endurance;

            // Favor resilience against aggressive builds, pressure against endurance
            // builds, and sustained spin against defensive builds.
            float attackThreat = Rating(opponent.Attack) * 0.7f + Rating(opponent.Grip) * 0.3f;
            float enduranceThreat = Rating(opponent.Stamina);
            float defenseThreat = Rating(opponent.Defense);
            float totalThreat = attackThreat + enduranceThreat + defenseThreat;
            float counter = (attackThreat * resilience + enduranceThreat * impact +
                defenseThreat * endurance) / totalThreat;
            float terrain = risk * (resilience - impact) * 0.25f;
            float friction = Clamp01((NonnegativeOr(stadium.Friction, 1f) - 0.8f) / 0.8f);
            terrain += friction * (endurance - impact) * 0.10f;

            return Lerp(general, counter, adaptation) + terrain * Lerp(0.35f, 1f, adaptation);
        }

        private static float Adaptation(Difficulty difficulty)
        {
            switch (difficulty)
            {
                case Difficulty.Easy: return 0f;
                case Difficulty.Hard: return 0.95f;
                default: return 0.55f;
            }
        }

        private static float RingOutRisk(StadiumSpec stadium)
        {
            float wall = Clamp01((0.075f - NonnegativeOr(stadium.WallHeight, 0.055f)) / 0.06f);
            float escape = Clamp01((2.6f - NonnegativeOr(stadium.EscapeSpeed, 2.1f)) / 1.5f);
            float radius = Clamp01((0.56f - PositiveOr(stadium.Radius, 0.48f)) / 0.20f);
            float bank = Clamp01(NonnegativeOr(stadium.Banking, 9f) / 25f);
            float rebound = Clamp01(NonnegativeOr(stadium.Restitution, 0.62f));
            return 0.30f * wall + 0.30f * escape + 0.20f * radius +
                0.10f * bank + 0.10f * rebound;
        }

        private static bool IsValid(TopSpec spec)
        {
            return IsFinite(spec.Mass) && spec.Mass > 0f &&
                IsFinite(spec.Radius) && spec.Radius > 0f &&
                IsFinite(spec.CenterOfMass) && spec.CenterOfMass > 0f &&
                IsFinite(spec.Grip) && spec.Grip > 0f &&
                IsFinite(spec.Attack) && spec.Attack > 0f &&
                IsFinite(spec.Defense) && spec.Defense > 0f &&
                IsFinite(spec.Stamina) && spec.Stamina > 0f &&
                IsFinite(spec.Balance) && spec.Balance > 0f &&
                IsFinite(spec.BurstResistance) && spec.BurstResistance > 0f &&
                (spec.Direction == SpinDirection.Left || spec.Direction == SpinDirection.Right);
        }

        private static float Rating(float value) => Clamp(PositiveOr(value, 1f), 0.25f, 2f);
        private static float Relative(float value, float reference, float fallback) =>
            Clamp(PositiveOr(value, fallback) / PositiveOr(reference, fallback), 0.5f, 1.5f);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float PositiveOr(float value, float fallback) =>
            IsFinite(value) && value > 0f ? value : fallback;
        private static float NonnegativeOr(float value, float fallback) =>
            IsFinite(value) && value >= 0f ? value : fallback;
        private static float Clamp(float value, float min, float max) =>
            Math.Max(min, Math.Min(max, value));
        private static float Clamp01(float value) => Clamp(value, 0f, 1f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
