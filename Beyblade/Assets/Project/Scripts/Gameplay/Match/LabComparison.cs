using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Session-only launch context. Create immediately after constructing the lab match,
    /// using the preset that supplied its launch signatures. No profile or replay writes.</summary>
    public sealed class LabExperiment
    {
        private readonly LabPreset inputs;
        private readonly BattleMatch match;
        public LabPreset Inputs => inputs.Copy();
        public TopSpec SpecA { get; }
        public TopSpec SpecB { get; }
        public StadiumSpec Arena { get; }
        public TopState InitialA { get; }
        public TopState InitialB { get; }
        public Vector2 SpawnA => InitialA.Position;
        public Vector2 SpawnB => InitialB.Position;
        public float TimeoutSeconds { get; }

        private LabExperiment(LabPreset preset, BattleMatch match)
        {
            if (preset == null) throw new ArgumentNullException(nameof(preset));
            this.match = match ?? throw new ArgumentNullException(nameof(match));
            if (match.Simulation.Elapsed != 0f)
                throw new ArgumentException("Capture the experiment at its initial pose.", nameof(match));
            inputs = preset.Copy();
            SpecA = match.Simulation.SpecA;
            SpecB = match.Simulation.SpecB;
            Arena = match.Simulation.Arena;
            InitialA = match.Simulation.A;
            InitialB = match.Simulation.B;
            TimeoutSeconds = match.TimeoutSeconds;
        }

        public static LabExperiment Start(LabPreset preset, BattleMatch match) => new LabExperiment(preset, match);

        /// <summary>Captures a value snapshot at the last completed match tick.
        /// Call from the coordinator between steps, not inside a collision callback.</summary>
        public LabObservation Capture(BattleMatch match)
        {
            if (!ReferenceEquals(this.match, match))
                throw new ArgumentException("The observation must belong to this experiment.", nameof(match));
            return new LabObservation(inputs, SpecA, SpecB, Arena, InitialA, InitialB,
                TimeoutSeconds, match.Simulation.A, match.Simulation.B, match.Report);
        }
    }

    /// <summary>Detached immutable observation. A pinned baseline never retains a live match,
    /// replay cursor, mutable preset, catalog object or profile reference.</summary>
    public sealed class LabObservation
    {
        private readonly LabPreset inputs;
        /// <summary>Launch inputs supplied by the coordinator, not reverse-engineered from final state.</summary>
        public LabPreset Inputs => inputs.Copy();
        public TopSpec SpecA { get; }
        public TopSpec SpecB { get; }
        public StadiumSpec Arena { get; }
        public TopState InitialA { get; }
        public TopState InitialB { get; }
        public TopState StateA { get; }
        public TopState StateB { get; }
        public Vector2 SpawnA => InitialA.Position;
        public Vector2 SpawnB => InitialB.Position;
        public float TimeoutSeconds { get; }
        public MatchReport Report { get; }
        public float Elapsed => Report.Duration;
        public long Tick => (long)Math.Round(Elapsed / (double)BattleSimulation.FixedDelta);
        public bool Finished => Report.Reason != FinishReason.None;

        internal LabObservation(LabPreset inputs, TopSpec specA, TopSpec specB, StadiumSpec arena,
            TopState initialA, TopState initialB, float timeoutSeconds, TopState stateA, TopState stateB, MatchReport report)
        {
            this.inputs = inputs.Copy();
            SpecA = specA; SpecB = specB; Arena = arena;
            InitialA = initialA; InitialB = initialB;
            TimeoutSeconds = timeoutSeconds;
            StateA = stateA; StateB = stateB; Report = report;
        }
    }

    /// <summary>Signed observed differences: current minus pinned. Retention and stability
    /// deltas are fractions (multiply by 100 for percentage points), not relative percentages.</summary>
    public readonly struct LabTopDelta
    {
        public readonly float InitialEnergy, FinalEnergy, EnergyRetention, Efficiency, ControlEnergySpent;
        public readonly float AverageStability, Stability, FinalRpm, PeakRpm, DistanceTravelled, ScrapingTime;
        public readonly float PeakImpulse, PeakLandingImpulse, Height, GyroSupport;
        public readonly int TopContacts, WallContacts, CollisionCount, LandingCount;

        internal LabTopDelta(TopMatchAnalytics current, TopMatchAnalytics pinned, TopState currentState, TopState pinnedState)
        {
            InitialEnergy = current.InitialEnergy - pinned.InitialEnergy;
            FinalEnergy = current.FinalEnergy - pinned.FinalEnergy;
            EnergyRetention = current.EnergyRetention - pinned.EnergyRetention;
            Efficiency = current.Efficiency - pinned.Efficiency;
            ControlEnergySpent = current.ControlEnergySpent - pinned.ControlEnergySpent;
            AverageStability = current.AverageStability - pinned.AverageStability;
            Stability = currentState.Stability - pinnedState.Stability;
            FinalRpm = current.FinalRpm - pinned.FinalRpm;
            PeakRpm = current.PeakRpm - pinned.PeakRpm;
            DistanceTravelled = current.DistanceTravelled - pinned.DistanceTravelled;
            ScrapingTime = current.ScrapingTime - pinned.ScrapingTime;
            PeakImpulse = current.PeakImpulse - pinned.PeakImpulse;
            PeakLandingImpulse = current.PeakLandingImpulse - pinned.PeakLandingImpulse;
            Height = currentState.Height - pinnedState.Height;
            GyroSupport = currentState.GyroSupport - pinnedState.GyroSupport;
            TopContacts = current.TopContacts - pinned.TopContacts;
            WallContacts = current.WallContacts - pinned.WallContacts;
            CollisionCount = current.CollisionCount - pinned.CollisionCount;
            LandingCount = current.LandingCount - pinned.LandingCount;
        }
    }

    /// <summary>Compares two captured reports. Never steps, interpolates, rewinds or estimates
    /// missing measurements. Unequal time comparisons are descriptive, not equivalent trials.</summary>
    public sealed class LabComparison
    {
        public LabObservation Current { get; }
        public LabObservation Pinned { get; }
        public bool MatchedElapsed { get; }
        public bool SameInputs { get; }
        /// <summary>Same actual assembled specifications, arena, initial states and timeout.</summary>
        public bool SamePhysics { get; }
        /// <summary>Neither observation records steering energy spent. This does not prove
        /// identical input history (e.g. input while airborne may expend no energy).</summary>
        public bool BothUnsteered { get; }
        public float ElapsedDelta => Current.Elapsed - Pinned.Elapsed;
        public string DurationWarning { get; }
        public LabTopDelta A { get; }
        public LabTopDelta B { get; }
        public int TopContactsDelta { get; }
        public int WallContactsDelta { get; }
        public int CollisionCountDelta { get; }
        public float PeakImpulseDelta { get; }

        private LabComparison(LabObservation current, LabObservation pinned)
        {
            Current = current ?? throw new ArgumentNullException(nameof(current));
            Pinned = pinned ?? throw new ArgumentNullException(nameof(pinned));
            MatchedElapsed = Math.Abs((double)current.Elapsed - pinned.Elapsed) <= BattleSimulation.FixedDelta * .5;
            DurationWarning = MatchedElapsed ? string.Empty :
                FormattableString.Invariant($"Unequal duration: current {current.Elapsed:F4}s, pinned {pinned.Elapsed:F4}s. Raw deltas are not a matched-time comparison.");
            SameInputs = EqualInputs(current.Inputs, pinned.Inputs);
            SamePhysics = current.SpecA.Equals(pinned.SpecA) && current.SpecB.Equals(pinned.SpecB) &&
                current.Arena.Equals(pinned.Arena) && current.InitialA.Equals(pinned.InitialA) &&
                current.InitialB.Equals(pinned.InitialB) && current.TimeoutSeconds == pinned.TimeoutSeconds;
            BothUnsteered = current.Report.A.ControlEnergySpent == 0f && current.Report.B.ControlEnergySpent == 0f &&
                pinned.Report.A.ControlEnergySpent == 0f && pinned.Report.B.ControlEnergySpent == 0f;
            A = new LabTopDelta(current.Report.A, pinned.Report.A, current.StateA, pinned.StateA);
            B = new LabTopDelta(current.Report.B, pinned.Report.B, current.StateB, pinned.StateB);
            TopContactsDelta = current.Report.TopContacts - pinned.Report.TopContacts;
            WallContactsDelta = current.Report.WallContacts - pinned.Report.WallContacts;
            CollisionCountDelta = current.Report.CollisionCount - pinned.Report.CollisionCount;
            PeakImpulseDelta = current.Report.PeakImpulse - pinned.Report.PeakImpulse;
        }

        public static LabComparison Compare(LabObservation current, LabObservation pinned)
            => new LabComparison(current, pinned);

        private static bool EqualInputs(LabPreset a, LabPreset b) =>
            a.BladeA == b.BladeA && a.RatchetA == b.RatchetA && a.TipA == b.TipA &&
            a.BladeB == b.BladeB && a.RatchetB == b.RatchetB && a.TipB == b.TipB &&
            a.StadiumId == b.StadiumId && a.DirectionA == b.DirectionA && a.DirectionB == b.DirectionB &&
            a.RpmA == b.RpmA && a.RpmB == b.RpmB && a.QualityA == b.QualityA && a.QualityB == b.QualityB &&
            a.TiltA == b.TiltA && a.TiltB == b.TiltB && a.AimA == b.AimA && a.AimB == b.AimB &&
            a.Spawn == b.Spawn;
    }
}
