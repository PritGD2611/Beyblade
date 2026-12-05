using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Authoritative match lifecycle; advance from the host or offline simulation loop.</summary>
    public sealed class BattleMatch
    {
        public const float DefaultTimeoutSeconds = 300f;
        // The simulation stops a top at 35 RPM and publishes zero RPM thereafter.
        public const float SpinOutRpm = 35f;
        public const float TimeoutTieRpm = 25f;

        private readonly MatchAnalytics analytics;
        private double accumulated;
        private readonly Func<BattleSimulation, Vector2>[] policies;
        private readonly int[] policyIntervals, ticksUntilDecision;
        private readonly TopState[] previous;
        private readonly FinishReason[] eliminationReasons;
        private readonly int[] placements, knockouts, lastOpponent;
        private readonly float[] lastContact;
        private int remaining;
        private bool stepping;

        public BattleSimulation Simulation { get; }
        public FinishReason Reason { get; private set; }
        /// <summary>Winning slot, or -1 for ongoing and drawn matches.</summary>
        public int Winner { get; private set; } = -1;
        public bool Finished => Reason != FinishReason.None;
        public float TimeoutSeconds { get; }
        public MatchReplay Replay { get; }
        public int Count => Simulation.Count;
        public int RemainingCount => remaining;
        public bool IsEliminated(int slot) => GetEliminationReason(slot) != FinishReason.None;
        public int GetPlacement(int slot) => placements[CheckSlot(slot)];
        public int GetKnockouts(int slot) => knockouts[CheckSlot(slot)];
        public FinishReason GetEliminationReason(int slot) => eliminationReasons[CheckSlot(slot)];
        public MatchReport Report => analytics.Snapshot(Simulation.Elapsed, Reason, Winner,
            placements, knockouts, eliminationReasons);

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB)
            : this(a, b, stadium, launchA, launchB, BattleTuning.Current.MatchTimeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            float timeoutSeconds)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB), timeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            Vector2 spawnA, Vector2 spawnB)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB, spawnA, spawnB), BattleTuning.Current.MatchTimeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            Vector2 spawnA, Vector2 spawnB, float timeoutSeconds)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB, spawnA, spawnB), timeoutSeconds) { }

        public BattleMatch(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches)
            : this(new BattleSimulation(specs, stadium, launches), BattleTuning.Current.MatchTimeoutSeconds) { }

        public BattleMatch(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches, float timeoutSeconds)
            : this(new BattleSimulation(specs, stadium, launches), timeoutSeconds) { }

        public BattleMatch(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches, Vector2[] spawns)
            : this(new BattleSimulation(specs, stadium, launches, spawns), BattleTuning.Current.MatchTimeoutSeconds) { }

        public BattleMatch(TopSpec[] specs, StadiumSpec stadium, LaunchSignature[] launches, Vector2[] spawns, float timeoutSeconds)
            : this(new BattleSimulation(specs, stadium, launches, spawns), timeoutSeconds) { }

        private BattleMatch(BattleSimulation simulation, float timeoutSeconds)
        {
            if (float.IsNaN(timeoutSeconds) || float.IsInfinity(timeoutSeconds) || timeoutSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            TimeoutSeconds = timeoutSeconds;
            Simulation = simulation;
            policies = new Func<BattleSimulation, Vector2>[Count];
            policyIntervals = new int[Count];
            ticksUntilDecision = new int[Count];
            previous = new TopState[Count];
            eliminationReasons = new FinishReason[Count];
            placements = new int[Count];
            knockouts = new int[Count];
            lastOpponent = new int[Count];
            lastContact = new float[Count];
            for (int i = 0; i < Count; i++) lastOpponent[i] = -1;
            remaining = Count;
            analytics = new MatchAnalytics(Simulation);
            Replay = new MatchReplay(TimeoutSeconds, Snapshot());
            Simulation.Collided += RecordCollision;
            ResolveResult();
            if (Finished)
            {
                Replay.Record(Snapshot(), true);
                Replay.AttachMeasuredReport(Report);
            }
        }

        /// <summary>Optional local slot-B policy, sampled before an authoritative fixed tick.
        /// Intents persist between decisions through the ordinary simulation control API.
        /// Clearing a policy restores neutral slot-B control. Without a policy, external
        /// player/network controls are untouched. Policy must only read simulation state.</summary>
        public void SetOpponentPolicy(Func<BattleSimulation, Vector2> policy, int decisionIntervalTicks = 1)
            => SetSlotPolicy(1, policy, decisionIntervalTicks);

        public void SetSlotPolicy(int slot, Func<BattleSimulation, Vector2> policy, int decisionIntervalTicks = 1)
        {
            CheckSlot(slot);
            if (decisionIntervalTicks < 1) throw new ArgumentOutOfRangeException(nameof(decisionIntervalTicks));
            if (stepping) throw new InvalidOperationException("Cannot replace policy during a match step.");
            if (Finished || IsEliminated(slot)) return;
            policies[slot] = policy;
            policyIntervals[slot] = decisionIntervalTicks;
            ticksUntilDecision[slot] = 0;
            Simulation.SetControl(slot, Vector2.zero);
        }

        public void SetCompetitorPolicy(int slot, Func<BattleSimulation, Vector2> policy, int decisionIntervalTicks = 1)
            => SetSlotPolicy(slot, policy, decisionIntervalTicks);

        private int CheckSlot(int slot)
        {
            if ((uint)slot >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return slot;
        }

        /// <summary>Authoritatively eliminates a departed competitor without awarding a knockout.</summary>
        public void Disconnect(int slot)
            => DisconnectMask(1 << CheckSlot(slot));

        /// <summary>Eliminates simultaneous departures as one batch. Duplicate or already
        /// eliminated slots are ignored; every slot is validated before changing state.</summary>
        public void DisconnectMany(int[] slots)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            int mask = 0;
            foreach (int slot in slots) mask |= 1 << CheckSlot(slot);
            DisconnectMask(mask);
        }

        private void DisconnectMask(int mask)
        {
            if (stepping) throw new InvalidOperationException("Cannot disconnect during a match step.");
            if (Finished || mask == 0) return;
            int departed = 0;
            for (int slot = 0; slot < Count; slot++)
            {
                if ((mask & (1 << slot)) == 0 || IsEliminated(slot)) continue;
                TopState before = Simulation.GetState(slot);
                Simulation.Eliminate(slot);
                analytics.RecordStep(slot, before, Simulation.GetState(slot), 0f);
                eliminationReasons[slot] = FinishReason.Disconnect;
                policies[slot] = null;
                departed++;
            }
            if (departed == 0) return;
            remaining -= departed;
            for (int slot = 0; slot < Count; slot++)
                if (IsEliminated(slot) && placements[slot] == 0) placements[slot] = remaining + 1;
            ResolveResult(FinishReason.Disconnect);
            Replay.Record(Snapshot(), true);
            if (Finished) Replay.AttachMeasuredReport(Report);
        }

        /// <summary>Advances all tops before evaluating eliminations; simultaneous eliminations share placement.</summary>
        public void Step(float dt)
        {
            if (Finished || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            if (stepping) throw new InvalidOperationException("Cannot step recursively.");

            // Advance exactly one physics tick at a time so a large caller frame cannot hide
            // an elimination. Carry fractional time across calls rather than dropping it.
            // Use the nominal integer tick rate in double precision. The float physics
            // delta otherwise makes an exact 60-second input a few microseconds short.
            double step = 1d / Math.Round(1d / BattleSimulation.FixedDelta);
            accumulated = Math.Min(accumulated + dt, (double)TimeoutSeconds + step);
            stepping = true;
            try
            {
                while (!Finished && accumulated + 1e-10 >= step)
                {
                    for (int i = 0; i < Count; i++)
                    {
                        if (IsEliminated(i)) continue;
                        previous[i] = Simulation.GetState(i);
                        if (policies[i] == null) continue;
                        if (ticksUntilDecision[i] == 0)
                        {
                            Simulation.SetControl(i, policies[i](Simulation));
                            ticksUntilDecision[i] = policyIntervals[i];
                        }
                        ticksUntilDecision[i]--;
                    }
                    accumulated = Math.Max(0d, accumulated - step);
                    float before = Simulation.Elapsed;
                    Simulation.Step(BattleSimulation.FixedDelta);
                    float elapsed = Simulation.Elapsed;
                    float advanced = elapsed - before;
                    if (advanced > 0f)
                        for (int i = 0; i < Count; i++)
                            if (!IsEliminated(i)) analytics.RecordStep(i, previous[i], Simulation.GetState(i), advanced);

                    ResolveResult();
                    if (Replay.NeedsSample(elapsed, Finished)) Replay.Record(Snapshot(), Finished);
                    if (Finished) Replay.AttachMeasuredReport(Report);
                }
            }
            finally { stepping = false; }
        }

        private static FinishReason Elimination(TopState state)
        {
            if (state.Burst) return FinishReason.Burst;
            if (state.Out) return FinishReason.RingOut;
            if (state.Rpm <= SpinOutRpm) return FinishReason.SpinOut;
            return FinishReason.None;
        }

        private void ResolveResult(FinishReason lastLoss = FinishReason.None)
        {
            if (Finished) return;
            int eliminatedNow = 0;
            for (int i = 0; i < Count; i++)
            {
                if (IsEliminated(i)) continue;
                FinishReason loss = Elimination(Simulation.GetState(i));
                if (loss == FinishReason.None) continue;
                eliminationReasons[i] = loss;
                eliminatedNow++;
                lastLoss = loss;
                policies[i] = null;
                Simulation.SetControl(i, Vector2.zero);
                if ((loss == FinishReason.Burst || loss == FinishReason.RingOut) && lastOpponent[i] >= 0 &&
                    Simulation.Elapsed - lastContact[i] <= BattleTuning.Current.KnockoutCreditSeconds)
                    knockouts[lastOpponent[i]]++;
            }
            remaining -= eliminatedNow;
            if (eliminatedNow > 0)
                for (int i = 0; i < Count; i++)
                    if (IsEliminated(i) && placements[i] == 0) placements[i] = remaining + 1;

            if (remaining == 0) { Finish(FinishReason.Draw, -1); return; }
            if (remaining == 1)
            {
                for (int i = 0; i < Count; i++)
                    if (!IsEliminated(i))
                    {
                        placements[i] = 1;
                        Finish(lastLoss, i);
                        return;
                    }
            }
            if (Simulation.Elapsed >= TimeoutSeconds) ResolveTimeout();
        }

        private void ResolveTimeout()
        {
            // Stable competition ranking: the top group shares first within the
            // legacy RPM draw margin; subsequent groups use the same anchored rule.
            int rank = 1, winner = -1, firstGroupSize = 0;
            while (rank <= remaining)
            {
                float best = -1f;
                int bestSlot = -1;
                for (int i = 0; i < Count; i++)
                    if (placements[i] == 0 && Simulation.GetState(i).Rpm > best)
                    { best = Simulation.GetState(i).Rpm; bestSlot = i; }
                if (bestSlot < 0) break;
                int groupSize = 0;
                for (int i = 0; i < Count; i++)
                    if (placements[i] == 0 && best - Simulation.GetState(i).Rpm <= TimeoutTieRpm)
                    { placements[i] = rank; groupSize++; }
                if (rank == 1) { winner = bestSlot; firstGroupSize = groupSize; }
                rank += groupSize;
            }
            Finish(firstGroupSize > 1 ? FinishReason.Draw : FinishReason.Timeout,
                firstGroupSize > 1 ? -1 : winner);
        }

        private void Finish(FinishReason reason, int winner)
        {
            Reason = reason;
            Winner = winner;
            Simulation.Collided -= RecordCollision;
            for (int i = 0; i < Count; i++)
            {
                if (policies[i] != null) Simulation.SetControl(i, Vector2.zero);
                policies[i] = null;
            }
        }

        private void RecordCollision(Impact impact)
        {
            analytics.RecordCollision(impact);
            Replay.RecordCollision(Simulation.Elapsed, impact);
            if (impact.B >= 0)
            {
                lastOpponent[impact.A] = impact.B;
                lastOpponent[impact.B] = impact.A;
                lastContact[impact.A] = lastContact[impact.B] = Simulation.Elapsed;
            }
        }

        private MatchSnapshot Snapshot()
        {
            var frame = new MatchSnapshot
            {
                Time = Simulation.Elapsed, A = Simulation.A, B = Simulation.B, Reason = Reason, Winner = Winner
            };
            if (Count > 2)
            {
                frame.ExtraStates = new TopState[Count - 2];
                for (int i = 2; i < Count; i++) frame.ExtraStates[i - 2] = Simulation.GetState(i);
            }
            return frame;
        }
    }
}
