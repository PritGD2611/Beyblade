using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BeybladeCombat
{
    public enum AiEngagementState { Roam, PickTarget, Approach, Strike, Disengage }

    /// <summary>Match-local, deterministic engagement state shared by the registered AI slots.</summary>
    internal static class EngagementPolicy
    {
        private sealed class Agent
        {
            public object Owner;
            public AiEngagementState State;
            public BattleArchetype Archetype;
            public uint Random;
            public int Target = -1, RetreatFrom = -1, PendingHit = -1, Grudge = -1;
            public int Strikes, OrbitSign;
            public float LastDecision, RestUntil, AttackUntil, PhaseUntil, NextPick;
            public float IdleSince = -1f, GrudgeUntil, AimError;
        }

        private sealed class MatchState
        {
            public readonly Agent[] Agents;
            public readonly float[,] PairUntil;
            public int Strikes, HumanStrikes;
            private readonly BattleSimulation simulation;

            public MatchState(BattleSimulation simulation)
            {
                this.simulation = simulation;
                Agents = new Agent[simulation.Count];
                PairUntil = new float[simulation.Count, simulation.Count];
                simulation.OnHit += RecordHit;
            }

            private void RecordHit(Impact hit)
            {
                if (hit.A < 0 || hit.B < 0 || hit.A >= Agents.Length || hit.B >= Agents.Length) return;
                Record(hit.A, hit.B, hit.AttackerSlot != hit.A);
                Record(hit.B, hit.A, hit.AttackerSlot != hit.B);
            }

            private void Record(int slot, int rival, bool incoming)
            {
                Agent agent = Agents[slot];
                if (agent == null) return;
                agent.PendingHit = rival;
                if (incoming)
                {
                    agent.Grudge = rival;
                    agent.GrudgeUntil = simulation.Elapsed + AiBehaviorConfig.Current.GrudgeSeconds;
                }
            }

            public bool IsBot(int slot, float now)
            {
                Agent agent = Agents[slot];
                // A cleared/replaced policy stops making decisions; do not reserve
                // attack capacity for it. The longest normal cadence is .2 seconds.
                return agent != null && now - agent.LastDecision <= .4f;
            }
        }

        private static readonly ConditionalWeakTable<BattleSimulation, MatchState> Matches =
            new ConditionalWeakTable<BattleSimulation, MatchState>();
        private static readonly ConditionalWeakTable<BattleSimulation, MatchState>.CreateValueCallback
            CreateMatch = simulation => new MatchState(simulation);

        public static Func<BattleSimulation, Vector2> Create(int slot, Difficulty difficulty)
        {
            // Token distinguishes newly installed policies without sharing state
            // across separate matches or retaining a completed simulation.
            object owner = new object();
            return simulation => Decide(simulation, slot, difficulty, owner);
        }

        public static bool TryGetState(BattleSimulation simulation, int slot,
            out AiEngagementState state, out int target)
        {
            state = AiEngagementState.Roam;
            target = -1;
            if (simulation == null || (uint)slot >= (uint)simulation.Count ||
                !Matches.TryGetValue(simulation, out MatchState match) ||
                !match.IsBot(slot, simulation.Elapsed) || !Active(simulation.GetState(slot))) return false;
            Agent agent = match.Agents[slot];
            state = agent.State;
            target = state == AiEngagementState.Disengage ? agent.RetreatFrom : agent.Target;
            return true;
        }

        private static Vector2 Decide(BattleSimulation simulation, int slot, Difficulty difficulty, object owner)
        {
            if (simulation == null || (uint)slot >= (uint)simulation.Count) return Vector2.zero;
            TopState self = simulation.GetState(slot);
            if (!Active(self)) return Vector2.zero;
            AiBehaviorConfig cfg = AiBehaviorConfig.Current;
            float now = simulation.Elapsed;
            TopSpec spec = simulation.GetSpec(slot);
            MatchState match = Matches.GetValue(simulation, CreateMatch);
            Agent agent = match.Agents[slot];
            if (agent == null || agent.Owner != owner)
            {
                agent = new Agent
                {
                    Owner = owner,
                    Archetype = BattleTuning.GetArchetype(spec),
                    Random = unchecked(0x9e3779b9u * (uint)(slot + 1)),
                    OrbitSign = slot % 2 == 0 ? 1 : -1
                };
                agent.RestUntil = now + Sample(agent, cfg.InitialRest);
                match.Agents[slot] = agent;
            }
            agent.LastDecision = now;

            bool lowReserve = self.Rpm < cfg.MinimumStrikeRpm || self.Stability < cfg.MinimumStrikeStability;
            if (self.Velocity.sqrMagnitude < cfg.IdleSpeed * cfg.IdleSpeed)
            {
                if (agent.IdleSince < 0f) agent.IdleSince = now;
            }
            else agent.IdleSince = -1f;
            bool idle = agent.IdleSince >= 0f && now - agent.IdleSince >= cfg.AntiIdleTime;

            // A real hit is remembered even if contact begins and ends between decisions.
            // Duration also detects gentle sustained contact that never generates a hit.
            int hit = agent.PendingHit;
            agent.PendingHit = -1;
            for (int other = 0; other < simulation.Count; ++other)
            {
                if (other != slot && Active(simulation.GetState(other)) &&
                    simulation.GetContactDuration(slot, other) >= cfg.MaxContactTime)
                {
                    hit = other;
                    break;
                }
            }

            if (hit >= 0 && (agent.State != AiEngagementState.Disengage ||
                agent.RetreatFrom != hit || now >= agent.PhaseUntil))
            {
                if (agent.State == AiEngagementState.Approach && agent.Target == hit)
                    CountStrike(match, agent, hit, now);
                Disengage(match, agent, slot, hit, now, cfg);
                if (agent.Archetype == BattleArchetype.Defense && agent.Grudge == hit &&
                    agent.GrudgeUntil > now && !lowReserve)
                {
                    // Make a counter opportunity available when separation/cooldown permits.
                    agent.RestUntil = Mathf.Min(agent.RestUntil, Mathf.Max(now + cfg.CounterDelay,
                        match.PairUntil[slot, hit]));
                }
            }

            Vector2 desired;
            switch (agent.State)
            {
                case AiEngagementState.Disengage:
                    if (now >= agent.PhaseUntil)
                    {
                        if (!lowReserve && now < agent.AttackUntil && agent.Strikes < StrikeLimit(cfg, difficulty))
                            BeginPick(agent, now);
                        else
                            BeginRest(agent, now, difficulty, cfg, agent.AttackUntil > 0f);
                    }
                    break;
                case AiEngagementState.Roam:
                    if (!lowReserve && now >= agent.RestUntil)
                    {
                        agent.Strikes = 0;
                        agent.AttackUntil = now + Jitter(agent, cfg.AttackWindow *
                            (agent.Archetype == BattleArchetype.Attack ? cfg.AttackWindowMultiplier : 1f), cfg);
                        BeginPick(agent, now);
                    }
                    break;
                case AiEngagementState.PickTarget:
                case AiEngagementState.Approach:
                case AiEngagementState.Strike:
                    if (lowReserve || now >= agent.AttackUntil)
                    {
                        if (agent.Target >= 0)
                            Disengage(match, agent, slot, agent.Target, now, cfg);
                        else BeginRest(agent, now, difficulty, cfg, true);
                    }
                    break;
            }

            switch (agent.State)
            {
                case AiEngagementState.PickTarget:
                case AiEngagementState.Approach:
                    if (agent.Target >= 0 && (!Active(simulation.GetState(agent.Target)) ||
                        match.PairUntil[slot, agent.Target] > now))
                    {
                        agent.Target = -1;
                        agent.State = AiEngagementState.PickTarget;
                        agent.NextPick = now;
                    }
                    if (now >= agent.NextPick)
                    {
                        int target = PickTarget(simulation, match, agent, slot, now, cfg);
                        agent.NextPick = now + Sample(agent, cfg.TargetInterval);
                        if (target >= 0)
                        {
                            if (target != agent.Target)
                                agent.AimError = (Next(agent) * 2f - 1f) * AimError(cfg, difficulty);
                            agent.Target = target;
                            agent.State = AiEngagementState.Approach;
                        }
                        else
                        {
                            agent.Target = -1;
                            agent.State = AiEngagementState.PickTarget;
                        }
                    }
                    if (agent.Target >= 0)
                    {
                        TopState rival = simulation.GetState(agent.Target);
                        float reach = spec.Radius + simulation.GetSpec(agent.Target).Radius + cfg.StrikeRange;
                        if ((rival.Position - self.Position).sqrMagnitude <= reach * reach)
                        {
                            CountStrike(match, agent, agent.Target, now);
                            agent.State = AiEngagementState.Strike;
                            agent.PhaseUntil = now + cfg.StrikeTimeout;
                            desired = Pursuit(self, rival, simulation.Arena, spec, agent, cfg, difficulty, true);
                        }
                        else desired = Pursuit(self, rival, simulation.Arena, spec, agent, cfg, difficulty, false);
                    }
                    else desired = Patrol(simulation, self, slot, agent, cfg);
                    break;
                case AiEngagementState.Strike:
                    if (!Active(simulation.GetState(agent.Target)) || now >= agent.PhaseUntil)
                    {
                        Disengage(match, agent, slot, agent.Target, now, cfg);
                        desired = Retreat(simulation, self, agent, cfg);
                    }
                    else desired = Pursuit(self, simulation.GetState(agent.Target), simulation.Arena,
                        spec, agent, cfg, difficulty, true);
                    break;
                case AiEngagementState.Disengage:
                    desired = Retreat(simulation, self, agent, cfg);
                    break;
                default:
                    desired = Patrol(simulation, self, slot, agent, cfg);
                    break;
            }

            // Idle recovery raises ordinary steering effort, never teleports or adds energy.
            // The arena bowl correction keeps the patrol from collapsing into a stationary center.
            return Steer(simulation.Arena, spec, self, desired, cfg,
                idle || agent.State == AiEngagementState.Strike || agent.State == AiEngagementState.Disengage ||
                agent.State == AiEngagementState.Approach);
        }

        private static void BeginPick(Agent agent, float now)
        {
            agent.State = AiEngagementState.PickTarget;
            agent.Target = -1;
            agent.NextPick = now;
        }

        private static void BeginRest(Agent agent, float now, Difficulty difficulty, AiBehaviorConfig cfg, bool fresh)
        {
            agent.State = AiEngagementState.Roam;
            agent.Target = -1;
            agent.AttackUntil = 0f;
            if (!fresh) return; // resume the previous rest after a defensive retreat
            Vector2 range = cfg.BalanceRest;
            switch (agent.Archetype)
            {
                case BattleArchetype.Attack: range = cfg.AttackRest; break;
                case BattleArchetype.Defense: range = cfg.DefenseRest; break;
                case BattleArchetype.Stamina: range = cfg.StaminaRest; break;
            }
            // Difficulty and personality both influence rest rather than erasing either.
            if (difficulty == Difficulty.Easy) range = Vector2.Lerp(range, cfg.EasyRest, cfg.DifficultyRestBlend);
            if (difficulty == Difficulty.Hard) range = Vector2.Lerp(range, cfg.HardRest, cfg.DifficultyRestBlend);
            agent.RestUntil = now + Jitter(agent, Sample(agent, range), cfg);
            if (agent.Archetype == BattleArchetype.Defense && agent.GrudgeUntil > now)
                agent.RestUntil = Mathf.Min(agent.RestUntil, now + cfg.CounterDelay);
        }

        private static void Disengage(MatchState match, Agent agent, int slot, int rival,
            float now, AiBehaviorConfig cfg)
        {
            agent.State = AiEngagementState.Disengage;
            agent.Target = -1;
            agent.RetreatFrom = rival;
            agent.PhaseUntil = now + Jitter(agent, Sample(agent, cfg.DisengageTime), cfg);
            if (rival >= 0 && rival < match.Agents.Length && rival != slot)
            {
                float until = now + Jitter(agent, Sample(agent, cfg.PairCooldown), cfg);
                until = Mathf.Max(Mathf.Max(until, match.PairUntil[slot, rival]), agent.PhaseUntil);
                match.PairUntil[slot, rival] = match.PairUntil[rival, slot] = until;
            }
        }

        private static int PickTarget(BattleSimulation simulation, MatchState match, Agent agent, int slot,
            float now, AiBehaviorConfig cfg)
        {
            TopState self = simulation.GetState(slot);
            int living = 0, livingBots = 0, pendingHuman = 0;
            for (int i = 0; i < simulation.Count; i++)
            {
                if (!Active(simulation.GetState(i))) continue;
                living++;
                if (!match.IsBot(i, now)) continue;
                livingBots++;
                Agent other = match.Agents[i];
                if (i != slot && other.State == AiEngagementState.Approach && other.Target >= 0)
                {
                    if (!match.IsBot(other.Target, now)) pendingHuman++;
                }
            }
            int best = -1;
            float bestScore = float.NegativeInfinity;
            float radius = Mathf.Max(.01f, simulation.Arena.Radius);
            for (int i = 0; i < simulation.Count; i++)
            {
                if (i == slot || match.PairUntil[slot, i] > now) continue;
                TopState rival = simulation.GetState(i);
                if (!Active(rival)) continue;
                int attackers = 0;
                for (int j = 0; j < simulation.Count; j++)
                {
                    if (j == slot || !match.IsBot(j, now) || !Active(simulation.GetState(j))) continue;
                    Agent other = match.Agents[j];
                    if (other.Target == i && (other.State == AiEngagementState.Approach ||
                        other.State == AiEngagementState.Strike)) attackers++;
                }
                if (attackers >= cfg.MaxSimultaneousAttackers) continue;
                // Reserve human-directed attempts while approaching. Only actual
                // AI-directed strike attempts create quota, so a cancelled approach
                // cannot permit extra human-directed strikes. Relax in the final duel.
                if (simulation.Count >= 4 && living > 2 && livingBots > 1 &&
                    !match.IsBot(i, now) && match.HumanStrikes + pendingHuman + 1 >
                    (match.Strikes + pendingHuman + 1) * cfg.HumanStrikeShare) continue;

                float distance = (rival.Position - self.Position).magnitude / radius;
                float weakness = (1f - Mathf.Clamp01(rival.Stability) + Mathf.Clamp01(rival.BurstStress) +
                    Mathf.Clamp01(1f - rival.Rpm / Mathf.Max(1f, self.Rpm))) / 3f;
                float weakWeight = agent.Archetype == BattleArchetype.Stamina ? 2f : 1f;
                float score = -distance * cfg.DistanceWeight + weakness * cfg.WeaknessWeight * weakWeight
                    - attackers * cfg.AttackerPenalty + (Next(agent) * 2f - 1f) * cfg.RandomWeight;
                if (i == agent.Grudge && now < agent.GrudgeUntil)
                    score += cfg.GrudgeWeight * (agent.Archetype == BattleArchetype.Defense ? 2f : 1f);
                if (i == agent.Target) score += cfg.ExistingTargetBonus;
                if (score > bestScore) { best = i; bestScore = score; }
            }
            return best;
        }

        private static void CountStrike(MatchState match, Agent agent, int target, float now)
        {
            agent.Strikes++;
            match.Strikes++;
            if (!match.IsBot(target, now)) match.HumanStrikes++;
        }

        private static Vector2 Patrol(BattleSimulation simulation, TopState self, int slot, Agent agent, AiBehaviorConfig cfg)
        {
            float radius = Mathf.Max(.01f, simulation.Arena.Radius) * cfg.PatrolRadiusFraction;
            Vector2 radial = self.Position.normalized;
            if (radial.sqrMagnitude < 1e-6f)
            {
                float angle = slot * Mathf.PI * 2f / simulation.Count;
                radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            Vector2 desired = Perp(radial) * (cfg.PatrolSpeed * agent.OrbitSign) +
                radial * Mathf.Clamp((radius - self.Position.magnitude) * cfg.PatrolRadialGain,
                    -cfg.PatrolSpeed, cfg.PatrolSpeed);
            // All bots avoid very close contacts during rest; stamina types favor
            // an even wider arc. This is ordinary steering and spends spin energy.
            for (int i = 0; i < simulation.Count; i++)
            {
                if (i == slot) continue;
                TopState rival = simulation.GetState(i);
                if (!Active(rival)) continue;
                Vector2 away = self.Position - rival.Position;
                float reach = simulation.GetSpec(slot).Radius + simulation.GetSpec(i).Radius +
                    cfg.AvoidanceRange * (agent.Archetype == BattleArchetype.Stamina ? 1.5f : 1f);
                float distance = away.magnitude;
                if (distance < reach && distance > 1e-5f)
                    desired += away / distance * (1f - distance / reach) * cfg.RetreatSpeed;
            }
            return Vector2.ClampMagnitude(desired, cfg.RetreatSpeed);
        }

        private static Vector2 Retreat(BattleSimulation simulation, TopState self, Agent agent, AiBehaviorConfig cfg)
        {
            Vector2 away = self.Position - simulation.GetState(agent.RetreatFrom).Position;
            if (away.sqrMagnitude < 1e-8f) away = self.Position.sqrMagnitude > 1e-8f ? -self.Position : Vector2.right;
            away.Normalize();
            return (away + Perp(away) * (cfg.RetreatArc * agent.OrbitSign)).normalized * cfg.RetreatSpeed;
        }

        private static Vector2 Pursuit(TopState self, TopState rival, StadiumSpec arena, TopSpec spec,
            Agent agent, AiBehaviorConfig cfg, Difficulty difficulty, bool strike)
        {
            float lead = Mathf.Lerp(cfg.EasyLeadSeconds, cfg.HardLeadSeconds, Skill(difficulty));
            float limit = Mathf.Max(.01f, arena.Radius - spec.Radius);
            Vector2 goal = Vector2.ClampMagnitude(rival.Position + rival.Velocity * lead, limit);
            Vector2 heading = goal - self.Position;
            if (heading.sqrMagnitude < 1e-8f) heading = rival.Position - self.Position;
            if (heading.sqrMagnitude < 1e-8f) heading = Vector2.right;
            float angle = agent.AimError * Mathf.Deg2Rad;
            heading.Normalize();
            heading = new Vector2(heading.x * Mathf.Cos(angle) - heading.y * Mathf.Sin(angle),
                heading.x * Mathf.Sin(angle) + heading.y * Mathf.Cos(angle));
            return heading * (strike ? cfg.StrikeSpeed : cfg.ApproachSpeed);
        }

        private static Vector2 Steer(StadiumSpec arena, TopSpec spec, TopState self, Vector2 desired,
            AiBehaviorConfig cfg, bool fullEffort)
        {
            float radius = Mathf.Max(.01f, arena.Radius - spec.Radius);
            Vector2 radial = self.Position.normalized;
            float safety = Mathf.Max(.01f, radius * cfg.WallMarginFraction);
            float margin = radius - self.Position.magnitude -
                Mathf.Max(0f, Vector2.Dot(self.Velocity, radial)) * cfg.WallPredictionSeconds;
            if (margin < safety && radial.sqrMagnitude > 0f)
            {
                float outward = Vector2.Dot(desired, radial);
                if (outward > 0f) desired -= radial * outward;
                desired -= radial * cfg.RetreatSpeed * Mathf.Clamp01((safety - margin) / safety);
            }
            Vector2 intent = (desired - self.Velocity) * cfg.VelocityGain +
                self.Position / radius * cfg.BowlCompensation;
            if (margin < safety && radial.sqrMagnitude > 0f)
            {
                float outward = Vector2.Dot(intent, radial);
                if (outward > 0f) intent -= radial * outward;
            }
            float reserve = Mathf.Lerp(cfg.LowReserveInput, 1f,
                Mathf.Clamp01(self.Rpm / Mathf.Max(1f, cfg.FullControlRpm)));
            float max = Mathf.Clamp01(reserve * (fullEffort ? 1f : cfg.PatrolInput));
            return Vector2.ClampMagnitude(intent, max);
        }

        private static bool Active(TopState state) => !state.Burst && !state.Out &&
            state.Rpm > BattleTuning.StopRpm && !float.IsInfinity(state.Rpm);
        private static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
        private static float Skill(Difficulty difficulty) =>
            difficulty == Difficulty.Easy ? 0f : difficulty == Difficulty.Hard ? 1f : .5f;
        private static float AimError(AiBehaviorConfig cfg, Difficulty difficulty) =>
            Mathf.Lerp(cfg.EasyAimError, cfg.HardAimError, Skill(difficulty));
        private static int StrikeLimit(AiBehaviorConfig cfg, Difficulty difficulty) =>
            difficulty == Difficulty.Easy ? cfg.EasyStrikes : difficulty == Difficulty.Hard ? cfg.HardStrikes : cfg.NormalStrikes;
        private static float Sample(Agent agent, Vector2 range) => Mathf.Lerp(range.x, range.y, Next(agent));
        private static float Jitter(Agent agent, float value, AiBehaviorConfig cfg) =>
            Mathf.Max(.05f, value * (1f + (Next(agent) * 2f - 1f) * cfg.TimingJitter));
        private static float Next(Agent agent)
        {
            // Per-slot xorshift32, independent of Unity's global/render random state.
            uint x = agent.Random;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            agent.Random = x;
            return (x >> 8) * (1f / 16777216f);
        }
    }
}
