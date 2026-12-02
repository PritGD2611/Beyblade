using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Per-top measurements over actual simulated time. Distances are metres, RPM is magnitude.</summary>
    [Serializable]
    public struct TopMatchAnalytics
    {
        public float PeakRpm;
        public float FinalRpm;
        public float DistanceTravelled;
        public float AverageStability;
        public float ScrapingTime;
        public int CollisionCount;
        public float PeakImpulse;
        public float InitialEnergy, FinalEnergy;
        /// <summary>Final/initial total simulated energy. Transfers between tops can exceed one.</summary>
        public float EnergyRetention;
        /// <summary>Cumulative rotational energy consumed by the shared steering mechanism, joules.</summary>
        public float ControlEnergySpent;
        /// <summary>Control-adjusted retention score: final energy / (initial energy + steering expenditure).
        /// Not thermodynamic efficiency; steering expenditure comes from the initial reserve.</summary>
        public float Efficiency;
        public int TopContacts, WallContacts, LandingCount;
        public float PeakLandingImpulse;
        public float TimeAlive;
    }

    /// <summary>A value snapshot of current match statistics, safe to retain after the match.</summary>
    [Serializable]
    public struct MatchReport : IEquatable<MatchReport>
    {
        public float Duration;
        public FinishReason Reason;
        public int Winner;
        public int CollisionCount;
        public float PeakImpulse;
        public int TopContacts, WallContacts;
        public TopMatchAnalytics A, B;
        public TopMatchAnalytics[] ExtraAnalytics;
        public int[] Placements, Knockouts;
        public FinishReason[] EliminationReasons;

        public int Count => 2 + (ExtraAnalytics?.Length ?? 0);
        public TopMatchAnalytics GetAnalytics(int slot)
        {
            CheckSlot(slot);
            return slot == 0 ? A : slot == 1 ? B : ExtraAnalytics[slot - 2];
        }
        public TopMatchAnalytics GetTop(int slot) => GetAnalytics(slot);
        public int GetPlacement(int slot)
        {
            CheckSlot(slot);
            return Placements != null && Placements.Length != 0 ? Placements[slot] :
                Reason == FinishReason.None ? 0 : Winner < 0 || Winner == slot ? 1 : 2;
        }
        public int GetKnockouts(int slot)
        {
            CheckSlot(slot);
            return Knockouts != null && Knockouts.Length != 0 ? Knockouts[slot] : 0;
        }
        public FinishReason GetEliminationReason(int slot)
        {
            CheckSlot(slot);
            return EliminationReasons != null && EliminationReasons.Length != 0
                ? EliminationReasons[slot] : FinishReason.None;
        }
        public MatchReport Copy()
        {
            MatchReport copy = this;
            copy.ExtraAnalytics = CopyArray(ExtraAnalytics);
            copy.Placements = CopyArray(Placements);
            copy.Knockouts = CopyArray(Knockouts);
            copy.EliminationReasons = CopyArray(EliminationReasons);
            return copy;
        }
        private static T[] CopyArray<T>(T[] values) => values == null || values.Length == 0
            ? Array.Empty<T>() : (T[])values.Clone();

        // Unity's JsonUtility may deserialize omitted/empty arrays as empty arrays.
        // Equality compares measured values, not ownership of the backing arrays.
        public bool Equals(MatchReport other) =>
            Duration.Equals(other.Duration) && Reason == other.Reason && Winner == other.Winner &&
            CollisionCount == other.CollisionCount && PeakImpulse.Equals(other.PeakImpulse) &&
            TopContacts == other.TopContacts && WallContacts == other.WallContacts &&
            A.Equals(other.A) && B.Equals(other.B) &&
            EqualArray(ExtraAnalytics, other.ExtraAnalytics) &&
            EqualArray(Placements, other.Placements) && EqualArray(Knockouts, other.Knockouts) &&
            EqualArray(EliminationReasons, other.EliminationReasons);

        public override bool Equals(object obj) => obj is MatchReport other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = Mix(hash, Duration.GetHashCode());
                hash = Mix(hash, (int)Reason);
                hash = Mix(hash, Winner);
                hash = Mix(hash, CollisionCount);
                hash = Mix(hash, PeakImpulse.GetHashCode());
                hash = Mix(hash, TopContacts);
                hash = Mix(hash, WallContacts);
                hash = Mix(hash, A.GetHashCode());
                hash = Mix(hash, B.GetHashCode());
                hash = HashArray(hash, ExtraAnalytics);
                hash = HashArray(hash, Placements);
                hash = HashArray(hash, Knockouts);
                return HashArray(hash, EliminationReasons);
            }
        }
        private static int Mix(int hash, int value) => unchecked(hash * 31 + value);
        private static bool EqualArray<T>(T[] a, T[] b)
        {
            int count = a?.Length ?? 0;
            if (count != (b?.Length ?? 0)) return false;
            var comparer = EqualityComparer<T>.Default;
            for (int i = 0; i < count; i++)
                if (!comparer.Equals(a[i], b[i])) return false;
            return true;
        }
        private static int HashArray<T>(int hash, T[] values)
        {
            int count = values?.Length ?? 0;
            hash = Mix(hash, count);
            var comparer = EqualityComparer<T>.Default;
            for (int i = 0; i < count; i++) hash = Mix(hash, comparer.GetHashCode(values[i]));
            return hash;
        }
        private void CheckSlot(int slot)
        {
            if ((uint)slot >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }

    internal sealed class MatchAnalytics
    {
        private struct Accumulator
        {
            public TopMatchAnalytics Values;
            public double StabilityIntegral;
            public double AliveSeconds;

            public void Initialize(TopState state)
            {
                Values.PeakRpm = Values.FinalRpm = state.Rpm;
                Values.AverageStability = state.Stability;
                Values.ScrapingTime = Mathf.Max(0f, state.ScrapingTime);
                Values.InitialEnergy = state.Energy;
                RecordEnergy(state);
            }

            public void RecordStep(TopState previous, TopState current, float duration)
            {
                Values.PeakRpm = Mathf.Max(Values.PeakRpm, current.Rpm);
                Values.FinalRpm = current.Rpm;
                Values.DistanceTravelled += Vector2.Distance(previous.Position, current.Position);
                StabilityIntegral += 0.5 * (previous.Stability + current.Stability) * duration;
                AliveSeconds += duration;
                Values.TimeAlive = (float)AliveSeconds;
                Values.AverageStability = AliveSeconds > 0d ? (float)(StabilityIntegral / AliveSeconds) :
                    duration > 0f ? current.Stability : Values.AverageStability;
                // Handles both cumulative scraping duration and a timer that resets after contact.
                float scrapeDelta = current.ScrapingTime >= previous.ScrapingTime
                    ? current.ScrapingTime - previous.ScrapingTime : current.ScrapingTime;
                Values.ScrapingTime += Mathf.Clamp(scrapeDelta, 0f, duration);
                RecordEnergy(current);
            }

            private void RecordEnergy(TopState state)
            {
                Values.FinalEnergy = state.Energy;
                Values.ControlEnergySpent = state.ControlEnergySpent;
                Values.EnergyRetention = Values.InitialEnergy > 0f ? state.Energy / Values.InitialEnergy : 0f;
                float denominator = Values.InitialEnergy + Values.ControlEnergySpent;
                Values.Efficiency = denominator > 0f ? state.Energy / denominator : 0f;
                Values.LandingCount = state.LandingCount;
                Values.PeakLandingImpulse = Mathf.Max(Values.PeakLandingImpulse, state.LandingImpulse);
            }

            public void RecordCollision(float impulse, bool wall)
            {
                Values.CollisionCount++;
                Values.PeakImpulse = Mathf.Max(Values.PeakImpulse, impulse);
                if (wall) Values.WallContacts++;
                else Values.TopContacts++;
            }
        }

        private readonly Accumulator[] slots;
        private int collisionCount;
        private int topContacts, wallContacts;
        private float peakImpulse;

        public MatchAnalytics(BattleSimulation simulation)
        {
            slots = new Accumulator[simulation.Count];
            for (int i = 0; i < slots.Length; i++) slots[i].Initialize(simulation.GetState(i));
        }

        public void RecordStep(int slot, TopState previous, TopState current, float duration)
        {
            slots[slot].RecordStep(previous, current, duration);
        }

        public void RecordCollision(Impact impact)
        {
            float impulse = Mathf.Abs(impact.Impulse);
            collisionCount++;
            peakImpulse = Mathf.Max(peakImpulse, impulse);
            bool wall = impact.B < 0;
            if (wall) wallContacts++;
            else topContacts++;
            if ((uint)impact.A < (uint)slots.Length) slots[impact.A].RecordCollision(impulse, wall);
            if ((uint)impact.B < (uint)slots.Length && impact.B != impact.A)
                slots[impact.B].RecordCollision(impulse, wall);
        }

        public MatchReport Snapshot(float elapsed, FinishReason reason, int winner,
            int[] placements, int[] knockouts, FinishReason[] eliminationReasons)
        {
            TopMatchAnalytics[] extra = slots.Length > 2 ? new TopMatchAnalytics[slots.Length - 2] :
                Array.Empty<TopMatchAnalytics>();
            for (int i = 0; i < extra.Length; i++) extra[i] = slots[i + 2].Values;
            return new MatchReport
            {
                Duration = elapsed, Reason = reason, Winner = winner,
                CollisionCount = collisionCount, PeakImpulse = peakImpulse,
                TopContacts = topContacts, WallContacts = wallContacts,
                A = slots[0].Values, B = slots[1].Values, ExtraAnalytics = extra,
                Placements = (int[])placements.Clone(), Knockouts = (int[])knockouts.Clone(),
                EliminationReasons = (FinishReason[])eliminationReasons.Clone()
            };
        }
    }
}
