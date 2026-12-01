using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Authoritative match lifecycle; advance from the host or offline simulation loop.</summary>
    public sealed class BattleMatch
    {
        public const float DefaultTimeoutSeconds = 60f;
        // The simulation stops a top at 35 RPM and publishes zero RPM thereafter.
        public const float SpinOutRpm = 35f;
        public const float TimeoutTieRpm = 25f;

        private readonly MatchAnalytics analytics;
        private double accumulated;
        private Func<BattleSimulation, Vector2> opponentPolicy;
        private int opponentInterval = 1, ticksUntilDecision;
        private bool stepping;

        public BattleSimulation Simulation { get; }
        public FinishReason Reason { get; private set; }
        /// <summary>0 = first top, 1 = second top, -1 = ongoing or drawn.</summary>
        public int Winner { get; private set; } = -1;
        public bool Finished => Reason != FinishReason.None;
        public float TimeoutSeconds { get; }
        public MatchReplay Replay { get; }
        public MatchReport Report => analytics.Snapshot(Simulation.Elapsed, Reason, Winner);

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB)
            : this(a, b, stadium, launchA, launchB, DefaultTimeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            float timeoutSeconds)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB), timeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            Vector2 spawnA, Vector2 spawnB)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB, spawnA, spawnB), DefaultTimeoutSeconds) { }

        public BattleMatch(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB,
            Vector2 spawnA, Vector2 spawnB, float timeoutSeconds)
            : this(new BattleSimulation(a, b, stadium, launchA, launchB, spawnA, spawnB), timeoutSeconds) { }

        private BattleMatch(BattleSimulation simulation, float timeoutSeconds)
        {
            if (float.IsNaN(timeoutSeconds) || float.IsInfinity(timeoutSeconds) || timeoutSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            TimeoutSeconds = timeoutSeconds;
            Simulation = simulation;
            analytics = new MatchAnalytics(Simulation.A, Simulation.B);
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
        {
            if (decisionIntervalTicks < 1) throw new ArgumentOutOfRangeException(nameof(decisionIntervalTicks));
            if (stepping) throw new InvalidOperationException("Cannot replace policy during a match step.");
            if (Finished) return;
            opponentPolicy = policy;
            opponentInterval = decisionIntervalTicks;
            ticksUntilDecision = 0;
            Simulation.SetControl(1, Vector2.zero);
        }

        /// <summary>Advances both tops before evaluating eliminations, so simultaneous finishes draw.</summary>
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
                    if (opponentPolicy != null)
                    {
                        if (ticksUntilDecision == 0)
                        {
                            Simulation.SetControl(1, opponentPolicy(Simulation));
                            ticksUntilDecision = opponentInterval;
                        }
                        ticksUntilDecision--;
                    }
                    accumulated = Math.Max(0d, accumulated - step);
                    TopState previousA = Simulation.A, previousB = Simulation.B;
                    float before = Simulation.Elapsed;
                    Simulation.Step(BattleSimulation.FixedDelta);
                    float elapsed = Simulation.Elapsed;
                    float advanced = elapsed - before;
                    if (advanced > 0f)
                        analytics.RecordStep(previousA, previousB, Simulation.A, Simulation.B, advanced, elapsed);

                    ResolveResult();
                    Replay.Record(Snapshot(), Finished);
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

        private void ResolveResult()
        {
            if (Finished) return;
            TopState a = Simulation.A, b = Simulation.B;
            FinishReason lossA = Elimination(a), lossB = Elimination(b);
            if (lossA != FinishReason.None && lossB != FinishReason.None)
                Finish(FinishReason.Draw, -1);
            else if (lossA != FinishReason.None)
                Finish(lossA, 1);
            else if (lossB != FinishReason.None)
                Finish(lossB, 0);
            else if (Simulation.Elapsed >= TimeoutSeconds)
            {
                float difference = a.Rpm - b.Rpm;
                if (Mathf.Abs(difference) <= TimeoutTieRpm) Finish(FinishReason.Draw, -1);
                else Finish(FinishReason.Timeout, difference > 0f ? 0 : 1);
            }
        }

        private void Finish(FinishReason reason, int winner)
        {
            Reason = reason;
            Winner = winner;
            Simulation.Collided -= RecordCollision;
            if (opponentPolicy != null) Simulation.SetControl(1, Vector2.zero);
            opponentPolicy = null;
        }

        private void RecordCollision(Impact impact)
        {
            analytics.RecordCollision(impact);
            Replay.RecordCollision(Simulation.Elapsed, impact);
        }

        private MatchSnapshot Snapshot()
        {
            return new MatchSnapshot
            {
                Time = Simulation.Elapsed, A = Simulation.A, B = Simulation.B, Reason = Reason, Winner = Winner
            };
        }
    }
}
