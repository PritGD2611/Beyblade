using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Authoritative fixed-step planar contact solver with surface-relative vertical motion.</summary>
    public sealed class BattleSimulation
    {
        public const float FixedDelta = 1f / 240f;
        private const float RpmToRad = Mathf.PI / 30f;
        private const float Gravity = 9.81f;
        private const float StopRpm = BattleTuning.StopRpm;
        private readonly TopSpec[] specs;
        private readonly StadiumSpec arena;
        private readonly TopState[] states;
        private readonly Vector2[] controls;
        private readonly long[,] nextContactTick;
        // The final column is reserved for wall contacts; each unordered pair has one record.
        private readonly ContactSample[,] contacts;
        private readonly long[,] contactStartTicks;
        private readonly int[] lastAttacker;
        private readonly long[] lastAttackerTick;
        private double accumulated;
        private long ticks;
        private bool stepping;

        public int Count => states.Length;
        public TopState A => states[0];
        public TopState B => states[1];
        public TopSpec SpecA => specs[0];
        public TopSpec SpecB => specs[1];
        public StadiumSpec Arena => arena;
        public Vector2 ControlA => controls[0];
        public Vector2 ControlB => controls[1];
        public TopState GetState(int slot) => states[CheckSlot(slot)];
        public TopSpec GetSpec(int slot) => specs[CheckSlot(slot)];
        public Vector2 GetControl(int slot) => controls[CheckSlot(slot)];
        public float Elapsed => (float)(ticks * (double)FixedDelta);
        public event Action<Impact> Collided;
        public event Action<ContactSample> OnContactStart, OnContactStay, OnContactEnd;
        public event Action<Impact> OnHit;

        /// <summary>Current visual-contact duration (seconds), zero for separated pairs; b=-1 means wall.</summary>
        public float GetContactDuration(int a, int b)
        {
            CheckSlot(a);
            if (b == -1) return contacts[a, Count].Duration;
            CheckSlot(b);
            return contacts[Mathf.Min(a, b), Mathf.Max(a, b)].Duration;
        }

        /// <summary>Most recent attributed incoming hit, or -1 if none.</summary>
        public int GetLastAttacker(int slot) => lastAttacker[CheckSlot(slot)];

        /// <summary>Simulation seconds since the last attributed incoming hit, or infinity if none.</summary>
        public float GetSecondsSinceLastHit(int slot)
        {
            CheckSlot(slot);
            return lastAttacker[slot] < 0 ? float.PositiveInfinity : (ticks - lastAttackerTick[slot]) * FixedDelta;
        }

        public BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium,
            LaunchSignature launchA, LaunchSignature launchB)
            : this(new[] { a, b }, stadium, new[] { launchA, launchB }) { }

        public BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium,
            LaunchSignature launchA, LaunchSignature launchB, Vector2 spawnA, Vector2 spawnB)
            : this(new[] { a, b }, stadium, new[] { launchA, launchB }, new[] { spawnA, spawnB }) { }

        public BattleSimulation(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches)
            : this(specs, stadium, launches, null) { }

        public BattleSimulation(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches, Vector2[] spawns)
        {
            if (specs == null || specs.Length < 2 || specs.Length > 8)
                throw new ArgumentException("Expected 2–8 competitors.", nameof(specs));
            if (launches == null || launches.Length != specs.Length)
                throw new ArgumentException("Expected one launch per competitor.", nameof(launches));
            if (spawns != null && spawns.Length != specs.Length)
                throw new ArgumentException("Expected one spawn per competitor.", nameof(spawns));
            this.specs = new TopSpec[specs.Length];
            states = new TopState[specs.Length];
            controls = new Vector2[specs.Length];
            nextContactTick = new long[specs.Length, specs.Length];
            contacts = new ContactSample[specs.Length, specs.Length + 1];
            contactStartTicks = new long[specs.Length, specs.Length + 1];
            lastAttacker = new int[specs.Length];
            lastAttackerTick = new long[specs.Length];
            arena = Sanitize(stadium);
            float maximumRadius = 0f;
            for (int i = 0; i < Count; i++)
            {
                lastAttacker[i] = -1;
                this.specs[i] = Sanitize(specs[i]);
                maximumRadius = Mathf.Max(maximumRadius, this.specs[i].Radius);
            }
            if (spawns == null)
            {
                spawns = new Vector2[Count];
                float available = arena.Radius - maximumRadius - 0.005f;
                float separation = Mathf.Min(available, Mathf.Max(arena.Radius * 0.63f,
                    maximumRadius / Mathf.Sin(Mathf.PI / Count) + 0.001f));
                for (int i = 0; i < Count; i++)
                {
                    float angle = Mathf.PI * 2f * i / Count;
                    spawns[i] = new Vector2(-Mathf.Cos(angle), -Mathf.Sin(angle)) * separation;
                }
                if (Count == 2) spawns[1] = new Vector2(separation, 0f);
            }
            for (int i = 0; i < Count; i++)
            {
                if (!ValidSpawn(spawns[i], this.specs[i]))
                    throw new ArgumentException("Spawn positions must be finite and inside the stadium.");
                for (int j = 0; j < i; j++)
                {
                    float radius = this.specs[i].Radius + this.specs[j].Radius;
                    if ((spawns[i] - spawns[j]).sqrMagnitude < radius * radius)
                        throw new ArgumentException("Spawn positions must not overlap.");
                }
                states[i] = Launch(this.specs[i], launches[i], spawns[i], Inward(spawns[i], spawns[(i + 1) % Count]));
            }
        }

        private int CheckSlot(int slot)
        {
            if ((uint)slot >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return slot;
        }

        internal void Eliminate(int slot)
        {
            CheckSlot(slot);
            if (stepping) throw new InvalidOperationException("Cannot eliminate during a simulation step.");
            controls[slot] = Vector2.zero;
            states[slot].Rpm = 0f;
            FinalizeState(ref states[slot], specs[slot]);
            EndSlotContacts(slot);
        }

        private bool ValidSpawn(Vector2 p, TopSpec spec)
            => IsFinite(p.x) && IsFinite(p.y) && p.sqrMagnitude <=
                (arena.Radius - spec.Radius) * (arena.Radius - spec.Radius);
        private static Vector2 Inward(Vector2 p, Vector2 other)
            => p.sqrMagnitude > 1e-10f ? -p.normalized : (other - p).normalized;

        /// <summary>Persistent world-space input; magnitude is clamped to one, zero is neutral.
        /// Control affects only grounded spinning tops and consumes rotational energy.</summary>
        public void SetControl(int slot, Vector2 direction)
        {
            CheckSlot(slot);
            if (!IsFinite(direction.x) || !IsFinite(direction.y)) direction = Vector2.zero;
            // Rescale first to avoid overflow for extremely large finite inputs.
            float largest = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            if (largest > 1f) direction /= largest;
            if (largest > 1f || direction.sqrMagnitude > 1f) direction.Normalize();
            controls[slot] = direction;
        }

        /// <summary>Advance by elapsed seconds. Fractional ticks carry over; never drop simulation time.</summary>
        public void Step(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (stepping)
                throw new InvalidOperationException("Cannot step recursively from an impact handler.");
            accumulated += dt;
            stepping = true;
            try
            {
                while (accumulated + 1e-10 >= FixedDelta)
                {
                    accumulated = Math.Max(0d, accumulated - FixedDelta);
                    ++ticks;
                    for (int i = 0; i < Count; i++) Advance(ref states[i], specs[i], controls[i]);
                    for (int i = 0; i < Count; i++)
                        for (int j = i + 1; j < Count; j++) ResolveContact(i, j);
                    for (int i = 0; i < Count; i++) ResolveWall(ref states[i], specs[i], i);
                    for (int i = 0; i < Count; i++) FinalizeState(ref states[i], specs[i]);
                    for (int i = 0; i < Count; i++)
                        if (Inactive(states[i])) EndSlotContacts(i);
                }
            }
            finally { stepping = false; }
        }

        private static TopState Launch(TopSpec spec, LaunchSignature launch, Vector2 position, Vector2 inward)
        {
            var tuning = BattleTuning.Current;
            float quality = Mathf.Clamp01(Finite(launch.Quality, 0.5f));
            float tilt = Mathf.Clamp(Mathf.Abs(Finite(launch.Angle, 0f)), 0f, 65f);
            float rpm = Mathf.Clamp(Finite(launch.Rpm, 0f), 0f, tuning.MaxExplicitRpm);
            float aim = Mathf.Repeat(Finite(launch.Aim, 0f), 360f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(inward.x * Mathf.Cos(aim) - inward.y * Mathf.Sin(aim),
                inward.x * Mathf.Sin(aim) + inward.y * Mathf.Cos(aim));
            float travel = (0.55f + tilt * 0.047f) * Mathf.Sqrt(spec.Attack * spec.Grip)
                * Mathf.Lerp(0.65f, 1.2f, quality) * Mathf.Min(tuning.MaxLaunchTravelSpinFactor,
                    Mathf.Sqrt(rpm / tuning.LaunchTravelReferenceRpm));
            var state = new TopState
            {
                Position = position,
                Velocity = direction * Mathf.Min(travel, tuning.MaxLaunchTravel),
                Rpm = rpm,
                Stability = LaunchResult.InitialStability(quality,tilt),
                Wobble = tilt * 0.42f,
                // Launcher release drops the tip only a few millimetres. This is
                // initial launch energy, not a recurring force or a player jump.
                Height = 0.003f + 0.006f * tilt / 65f + 0.003f * (1f - quality)
            };
            FinalizeState(ref state, spec);
            return state;
        }

        private void Advance(ref TopState s, TopSpec spec, Vector2 control)
        {
            if (Inactive(s)) return;
            var tuning = BattleTuning.Current;
            float dt = FixedDelta;
            float initialRpm = s.Rpm;
            Vector2 previousVelocity = s.Velocity;
            s.TimeAlive += dt;
            s.StaggerSeconds = Mathf.Max(0f, s.StaggerSeconds - dt);
            float radius = s.Position.magnitude;
            // A bowl provides a gradual inward restoring acceleration, with more banking near its edge.
            AdvanceVertical(ref s, spec, dt);
            float bank = Mathf.Sin(arena.Banking * Mathf.Deg2Rad);
            Vector2 inward = -s.Position / Mathf.Max(arena.Radius, radius);
            Vector2 acceleration = s.Grounded ? inward * (Gravity * bank) : Vector2.zero;
            // A tilted spinning tip drifts perpendicular to its radial heading. The spin direction reverses that drift.
            float spinSupport = Mathf.Clamp01(s.Rpm / 700f);
            float orbit = Mathf.Clamp01(s.Wobble / 25f) * spinSupport * spec.Attack * 1.1f;
            if (s.Grounded) acceleration += Perp(inward) * (Sign(spec) * orbit);
            s.Velocity += acceleration * dt;
            float drag = (0.22f + arena.Friction * 0.44f) / Mathf.Sqrt(spec.Grip)
                + (1f - s.Stability) * 0.8f;
            s.Velocity *= Mathf.Exp(-(s.Grounded ? drag : .04f) * dt);
            if (s.Grounded && control.sqrMagnitude > 1e-8f)
                ApplyControl(ref s, spec, s.StaggerSeconds > 0f ? control * tuning.StaggerControlMultiplier : control, dt);
            s.Position += s.Velocity * dt;

            // The authored RPM loss rates are equivalent to opposing torque / inertia.
            // Air resistance grows with omega squared; floor loss is grounded only.
            float omega = s.Rpm * RpmToRad;
            float inertia = Inertia(spec);
            float dragTorque = tuning.SpinLossRate(spec, arena, s.Rpm, s.Grounded) * RpmToRad * inertia;
            float support = GyroSupport(spec, omega);
            float recovery = (tuning.StabilityRecoveryBase + tuning.StabilityRecoveryBalance * spec.Balance) * support;
            float instability = (1f - support) * tuning.UnsupportedInstability / spec.Balance;
            s.Stability = Mathf.Clamp01(s.Stability + (recovery * (1f - s.Stability) - instability) * dt);
            float desiredWobble = (1f - s.Stability) * 42f + (1f - support) * 24f;
            s.Wobble = Mathf.Lerp(s.Wobble, desiredWobble, 1f - Mathf.Exp(-2.1f * dt));
            float scrapeAngle = Mathf.Atan2(spec.CenterOfMass * 0.85f, spec.Radius) * Mathf.Rad2Deg;
            float scrape = Mathf.Clamp01((s.Wobble - scrapeAngle) / 22f);
            if (scrape > 0f && s.Grounded)
            {
                s.ScrapingTime += dt;
                s.Velocity *= Mathf.Exp(-tuning.ScrapeDrag * scrape * dt);
                dragTorque += spec.Mass * Gravity * spec.Radius * tuning.ScrapeTorque * scrape * (0.5f + arena.Friction);
            }
            float newOmega = Mathf.Max(0f, omega - dragTorque / inertia * dt);
            s.Rotation = Mathf.Repeat(s.Rotation + Sign(spec) * (omega + newOmega) * 0.5f * Mathf.Rad2Deg * dt, 360f);
            s.Rpm = newOmega / RpmToRad;
            s.RpmDecayPerSecond = Mathf.Max(0f, (initialRpm - s.Rpm) / dt);
            s.BurstStress = Mathf.Max(0f, s.BurstStress - tuning.BurstRecoveryPerSecond * dt);
            CombatBalanceMath.AdvanceMomentum(ref s, spec, previousVelocity, dt, CombatBalanceConfig.Current);
        }

        // L/(mgh) is the inverse gravity-driven precession rate in seconds.
        // Reference bands are calibrated to the previous 35mm top's RPM curve.
        private static float GyroSupport(TopSpec spec, float omega)
        {
            float inversePrecession = Inertia(spec) * Mathf.Abs(omega) /
                (spec.Mass * Gravity * spec.CenterOfMass);
            var tuning = BattleTuning.Current;
            return Mathf.Clamp01((inversePrecession - tuning.GyroMinimumSeconds) / tuning.GyroSupportBandSeconds);
        }

        private static void AdvanceVertical(ref TopState s, TopSpec spec, float dt)
        {
            if (s.Grounded) return;
            s.Height += s.VerticalVelocity * dt - .5f * Gravity * dt * dt;
            s.VerticalVelocity -= Gravity * dt;
            if (s.Height > 0f) return;
            float speed = Mathf.Max(0f, -s.VerticalVelocity);
            s.Height = s.VerticalVelocity = 0f;
            s.Grounded = true;
            s.LandingImpulse = spec.Mass * speed;
            s.LandingCount++;
            s.Stability = Mathf.Clamp01(s.Stability - speed * .025f / spec.Balance);
            s.Wobble = Mathf.Min(85f, s.Wobble + speed * 1.2f / spec.Balance);
            s.Velocity *= Mathf.Clamp01(1f - speed * .025f * spec.Grip);
        }

        private static void ApplyControl(ref TopState s, TopSpec spec, Vector2 direction, float dt)
        {
            var tuning = BattleTuning.Current;
            var balance = CombatBalanceConfig.Current;
            float omega = s.Rpm * RpmToRad;
            float inertia = Inertia(spec);
            float spinEnergy = .5f * inertia * omega * omega;
            // No free thrust: steering transfers positive linear work from spin,
            // with a continuous tip-slip loss even when steering against velocity.
            float support = GyroSupport(spec, omega);
            Vector2 dv = direction * (tuning.SteeringAcceleration * Mathf.Sqrt(spec.Grip) *
                Mathf.Lerp(.25f, 1f, support) * Mathf.Lerp(.35f, 1f, s.Stability) * dt);
            float slip = spec.Mass * tuning.SteeringSlipLoss * direction.magnitude * dt;
            float speed = s.Velocity.magnitude;
            float upperWork = spec.Mass * (speed * dv.magnitude + .5f * dv.sqrMagnitude);
            float upperCost = CombatBalanceMath.SteeringCost(upperWork, slip, speed, spec, balance);
            float fraction = upperCost > 0f ? Mathf.Clamp01(spinEnergy / upperCost) : 0f;
            dv *= fraction;
            Vector2 velocity = s.Velocity + dv;
            float work = .5f * spec.Mass * (velocity.sqrMagnitude - s.Velocity.sqrMagnitude);
            float cost = Mathf.Min(spinEnergy, CombatBalanceMath.SteeringCost(work, slip * fraction, speed, spec, balance));
            s.Velocity = velocity;
            s.Rpm = Mathf.Sqrt(Mathf.Max(0f, 2f * (spinEnergy - cost) / inertia)) / RpmToRad;
            s.ControlEnergySpent += cost;
            s.Stability = Mathf.Clamp01(s.Stability - tuning.SteeringStabilityLoss * direction.magnitude * fraction * dt *
                CombatBalanceMath.MovementMultiplier(spec, balance) / spec.Balance);
        }

        private void ResolveContact(int i, int j)
        {
            ref TopState a = ref states[i];
            ref TopState b = ref states[j];
            TopSpec specA = specs[i], specB = specs[j];
            if (Inactive(a) || Inactive(b)) { EndContact(i, j); return; }
            var tuning = BattleTuning.Current;
            Vector2 delta = b.Position - a.Position;
            float dist = delta.magnitude;
            float combinedRadius = specA.Radius + specB.Radius;
            Vector2 n = dist > 1e-6f ? delta / dist : Vector2.right;
            Vector2 relative = b.Velocity - a.Velocity;
            float approaching = Vector2.Dot(relative, n);
            // The floor marker is wider than the blade, and remains visible during hops.
            // Observe that geometry without changing the actual physical collision radius.
            float visualRadius = combinedRadius * tuning.ContactVisualRadiusMultiplier;
            ObserveContact(i, j, a.Position + n * (dist * specA.Radius / combinedRadius), n,
                relative, visualRadius - dist, visualRadius - combinedRadius, approaching, tuning);
            // Blades must be near the same elevation to exchange horizontal impulses.
            if (Mathf.Abs(a.Height - b.Height) > tuning.ContactHeightTolerance || dist >= combinedRadius) return;
            float invA = 1f / specA.Mass;
            float invB = 1f / specB.Mass;
            float invSum = invA + invB;
            // Correct overlap even when separating; collision impulses only occur while approaching.
            Vector2 correction = n * ((combinedRadius - dist + 0.00002f) / invSum);
            a.Position -= correction * invA;
            b.Position += correction * invB;
            // Gentle passive rebound during cooldown and weak contacts. A sustained
            // physical engagement may receive a small spin-funded separation nudge.
            // Neither path creates damaging hit events or resets the damage cooldown.
            if (approaching >= 0f || ticks < nextContactTick[i, j] ||
                -approaching / invSum < tuning.ContactEventMinimum * .5f)
            {
                float separating = approaching < 0f ? -approaching * Mathf.Clamp01(tuning.ContactRestitution) : approaching;
                if (GetContactDuration(i, j) >= tuning.ContactUnstickSeconds && separating < tuning.ContactUnstickSpeed)
                    separating = FundSeparation(ref a, ref b, specA, specB, separating, tuning.ContactUnstickSpeed, invSum);
                Vector2 separationImpulse = n * ((separating - approaching) / invSum);
                a.Velocity -= separationImpulse * invA;
                b.Velocity += separationImpulse * invB;
                return;
            }
            var hit = BattleContactSolver.Resolve(ref a, ref b, specA, specB, n, tuning);
            if (hit.Impulse >= tuning.ContactEventMinimum)
                nextContactTick[i, j] = ticks + Mathf.Max(1, Mathf.CeilToInt(tuning.ContactCooldownSeconds / FixedDelta));
            TryHop(ref a, specA, hit.NormalImpulse, hit.DissipatedNormalEnergy * tuning.ContactHopEnergyFraction);
            TryHop(ref b, specB, hit.NormalImpulse, hit.DissipatedNormalEnergy * tuning.ContactHopEnergyFraction);
            FinalizeState(ref a, specA);
            FinalizeState(ref b, specB);
            if (hit.Impulse >= tuning.ContactEventMinimum)
                PublishHit(new Impact
                {
                    A = i, B = j, Point = a.Position + n * specA.Radius, Impulse = hit.Impulse,
                    AttackerSlot = hit.Attacker < 0 ? -1 : hit.Attacker == 0 ? i : j,
                    NormalImpulse = hit.NormalImpulse, RpmLossA = hit.RpmLossA, RpmLossB = hit.RpmLossB,
                    Normal = n, Critical = hit.Critical
                });
        }

        private static float FundSeparation(ref TopState a, ref TopState b, TopSpec sa, TopSpec sb,
            float currentSpeed, float desiredSpeed, float inverseMass)
        {
            float inertiaA = Inertia(sa), inertiaB = Inertia(sb);
            float omegaA = a.Rpm * RpmToRad, omegaB = b.Rpm * RpmToRad;
            float energyA = .5f * inertiaA * omegaA * omegaA;
            float energyB = .5f * inertiaB * omegaB * omegaB;
            float available = energyA + energyB;
            if (available <= 0f) return currentSpeed;
            float work = Mathf.Min(available, .5f * (desiredSpeed * desiredSpeed - currentSpeed * currentSpeed) / inverseMass);
            float retained = Mathf.Sqrt(Mathf.Clamp01(1f - work / available));
            a.Rpm *= retained;
            b.Rpm *= retained;
            return Mathf.Sqrt(currentSpeed * currentSpeed + 2f * work * inverseMass);
        }

        private void ObserveContact(int a, int b, Vector2 point, Vector2 normal, Vector2 relative,
            float overlap, float visualPadding, float normalRelativeSpeed, BattleTuning tuning)
        {
            int column = b < 0 ? Count : b;
            long start = contactStartTicks[a, column];
            if (overlap < (start == 0 ? 0f : -tuning.ContactReleaseMargin))
            {
                EndContact(a, column);
                return;
            }
            float penetration = Mathf.Clamp01(overlap / Mathf.Max(.00001f, visualPadding));
            float closing = Mathf.Clamp01(-normalRelativeSpeed / Mathf.Max(.00001f, tuning.ContactPressureSpeed));
            float pressure = Mathf.Clamp01(.5f * penetration + .5f * closing);
            bool entered = start == 0;
            if (entered) contactStartTicks[a, column] = start = ticks;
            var sample = new ContactSample(a, b, point, normal, relative, pressure, (ticks - start + 1) * FixedDelta);
            contacts[a, column] = sample;
            if (entered) OnContactStart?.Invoke(sample);
            else OnContactStay?.Invoke(sample);
        }

        private void EndContact(int a, int column)
        {
            if (contactStartTicks[a, column] == 0) return;
            ContactSample last = contacts[a, column];
            contactStartTicks[a, column] = 0;
            contacts[a, column] = default;
            OnContactEnd?.Invoke(new ContactSample(last.A, last.B, last.Point, last.Normal,
                last.RelativeVelocity, 0f, last.Duration));
        }

        private void EndSlotContacts(int slot)
        {
            for (int i = 0; i < Count; i++)
                if (i != slot) EndContact(Mathf.Min(i, slot), Mathf.Max(i, slot));
            EndContact(slot, Count);
        }

        private void PublishHit(Impact impact)
        {
            if (impact.B >= 0 && impact.AttackerSlot >= 0)
            {
                int defender = impact.AttackerSlot == impact.A ? impact.B : impact.A;
                lastAttacker[defender] = impact.AttackerSlot;
                lastAttackerTick[defender] = ticks;
            }
            Collided?.Invoke(impact);
            OnHit?.Invoke(impact);
        }

        private void ResolveWall(ref TopState s, TopSpec spec, int index)
        {
            if (Inactive(s)) { EndContact(index, Count); return; }
            float r = s.Position.magnitude;
            float limit = arena.Radius - spec.Radius;
            Vector2 n = r > .00001f ? s.Position / r : Vector2.right;
            float outward = Vector2.Dot(s.Velocity, n);
            var tuning = BattleTuning.Current;
            float visualPadding = spec.Radius * (tuning.ContactVisualRadiusMultiplier - 1f);
            ObserveContact(index, -1, n * arena.Radius, n, -s.Velocity,
                r - limit + visualPadding, visualPadding, -outward, tuning);
            if (r <= limit) return;
            // Short walls can be climbed by a fast, outward-moving top; taller walls demand more energy.
            float effectiveWall = Mathf.Max(0f, arena.WallHeight - spec.CenterOfMass * 0.35f - s.Height);
            float escape = Mathf.Sqrt(arena.EscapeSpeed * arena.EscapeSpeed + 2f * Gravity * effectiveWall);
            escape *= Mathf.Lerp(0.72f, 1.13f, s.Stability);
            if (outward >= escape)
            {
                s.Position = n * (arena.Radius + spec.Radius);
                s.Out = true;
                FinalizeState(ref s, spec);
                s.LastHitImpulse = spec.Mass * outward;
                PublishHit(new Impact { A = index, B = -1, AttackerSlot = -1, Point = n * arena.Radius, Normal = n, Impulse = s.LastHitImpulse, NormalImpulse = s.LastHitImpulse });
                return;
            }
            s.Position = n * (limit - 0.00002f);
            if (outward <= 0f) return;
            float jn = spec.Mass * outward * (1f + arena.Restitution);
            Vector2 t = Perp(n);
            float omega = Sign(spec) * s.Rpm * RpmToRad;
            float slip = Vector2.Dot(s.Velocity, t) + omega * spec.Radius;
            float effectiveMass = 1f / spec.Mass + spec.Radius * spec.Radius / Inertia(spec);
            float jt = Mathf.Clamp(-slip / effectiveMass, -jn * 0.27f, jn * 0.27f);
            s.Velocity += (-n * jn + t * jt) / spec.Mass;
            omega += jt * spec.Radius / Inertia(spec);
            s.Rpm = Mathf.Max(0f, Sign(spec) * omega / RpmToRad);
            float magnitude = Mathf.Sqrt(jn * jn + jt * jt);
            s.LastHitImpulse = magnitude;
            Damage(ref s, spec, magnitude, 0.55f);
            TryHop(ref s, spec, jn, .04f * .5f * spec.Mass * outward * outward *
                (1f - arena.Restitution * arena.Restitution));
            FinalizeState(ref s, spec);
            PublishHit(new Impact { A = index, B = -1, AttackerSlot = -1, Point = n * arena.Radius, Normal = n, Impulse = magnitude, NormalImpulse = jn });
        }

        private static void TryHop(ref TopState s, TopSpec spec, float impulse, float energy)
        {
            if (!s.Grounded || Inactive(s) || impulse / spec.Mass < 1.25f || energy <= 0f) return;
            // Bound the hop velocity so blade-height clearance remains small.
            float velocity = Mathf.Min(.6f, Mathf.Sqrt(2f * energy / spec.Mass));
            if (velocity < .12f) return;
            s.VerticalVelocity = velocity;
            s.Height = 0f;
            s.Grounded = false;
        }

        private static void Damage(ref TopState s, TopSpec spec, float impulse, float attacker)
        {
            // Specific impulse (m/s) scales the response across different top masses.
            float shock = impulse / spec.Mass * Mathf.Sqrt(attacker) / spec.Defense;
            float spinProtection = Mathf.Lerp(1.35f, 0.65f, Mathf.Clamp01(s.Rpm / 1000f));
            float destabilization = shock * 0.075f * spinProtection / spec.Balance;
            s.Stability = Mathf.Clamp01(s.Stability - destabilization);
            s.Wobble = Mathf.Min(85f, s.Wobble + destabilization * 45f);
            s.BurstStress = Mathf.Clamp01(s.BurstStress + shock * shock * 0.036f *
                Mathf.Lerp(1.45f, 0.8f, s.Stability) / spec.BurstResistance);
            if (s.BurstStress >= 1f) s.Burst = true;
        }

        private static void FinalizeState(ref TopState s, TopSpec spec)
        {
            if (s.Burst || s.Out || s.Rpm <= StopRpm)
            {
                s.Rpm = 0f;
                s.Velocity = Vector2.zero;
                s.Stability = 0f;
                s.HitMomentum = 0f;
                s.Height = s.VerticalVelocity = 0f;
                s.Grounded = true;
            }
            float omega = s.Rpm * RpmToRad;
            s.AngularMomentum = Sign(spec) * Inertia(spec) * omega;
            s.GyroSupport = GyroSupport(spec, omega);
            s.Energy = 0.5f * Inertia(spec) * omega * omega +
                0.5f * spec.Mass * (s.Velocity.sqrMagnitude + s.VerticalVelocity * s.VerticalVelocity) +
                spec.Mass * Gravity * s.Height;
        }

        private static bool Inactive(TopState s) => s.Out || s.Burst || s.Rpm <= StopRpm;
        private static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
        private static float Sign(TopSpec s) => s.Direction == SpinDirection.Left ? -1f : 1f;
        private static float Inertia(TopSpec s) => 0.55f * s.Mass * s.Radius * s.Radius;
        private static float Finite(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float Bound(float value, float fallback, float min, float max)
            => Mathf.Clamp(Finite(value > 0f ? value : fallback, fallback), min, max);

        private static TopSpec Sanitize(TopSpec s)
        {
            s.Mass = Bound(s.Mass, 0.06f, 0.015f, 0.2f);
            s.Radius = Bound(s.Radius, 0.035f, 0.015f, 0.075f);
            s.CenterOfMass = Bound(s.CenterOfMass, 0.025f, 0.008f, 0.065f);
            s.Grip = Bound(s.Grip, 1f, 0.2f, 3f);
            s.Attack = Bound(s.Attack, 1f, 0.2f, 3f);
            s.Defense = Bound(s.Defense, 1f, 0.2f, 3f);
            s.Stamina = Bound(s.Stamina, 1f, 0.2f, 3f);
            s.Balance = Bound(s.Balance, 1f, 0.2f, 3f);
            s.BurstResistance = Bound(s.BurstResistance, 1f, 0.2f, 3f);
            s.Direction = s.Direction == SpinDirection.Left ? SpinDirection.Left : SpinDirection.Right;
            return s;
        }

        private static StadiumSpec Sanitize(StadiumSpec s)
        {
            s.Radius = Bound(s.Radius, 0.5f, 0.18f, 2f);
            s.WallHeight = Mathf.Clamp(Finite(s.WallHeight, 0.045f), 0f, 0.3f);
            s.Friction = Mathf.Clamp(Finite(s.Friction, 0.3f), 0f, 2f);
            s.Banking = Mathf.Clamp(Finite(s.Banking, 12f), 0f, 50f);
            s.Restitution = Mathf.Clamp01(Finite(s.Restitution, 0.5f));
            s.EscapeSpeed = Mathf.Clamp(Finite(s.EscapeSpeed, 2f), 0f, 8f);
            return s;
        }
    }
}

