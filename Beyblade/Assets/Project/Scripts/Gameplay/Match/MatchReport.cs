using System;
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
    }

    /// <summary>A value snapshot of current match statistics, safe to retain after the match.</summary>
    [Serializable]
    public struct MatchReport
    {
        public float Duration;
        public FinishReason Reason;
        public int Winner;
        public int CollisionCount;
        public float PeakImpulse;
        public int TopContacts, WallContacts;
        public TopMatchAnalytics A, B;
    }

    internal sealed class MatchAnalytics
    {
        private struct Accumulator
        {
            public TopMatchAnalytics Values;
            public double StabilityIntegral;

            public void Initialize(TopState state)
            {
                Values.PeakRpm = Values.FinalRpm = state.Rpm;
                Values.AverageStability = state.Stability;
                Values.ScrapingTime = Mathf.Max(0f, state.ScrapingTime);
                Values.InitialEnergy = state.Energy;
                RecordEnergy(state);
            }

            public void RecordStep(TopState previous, TopState current, float duration, float elapsed)
            {
                Values.PeakRpm = Mathf.Max(Values.PeakRpm, current.Rpm);
                Values.FinalRpm = current.Rpm;
                Values.DistanceTravelled += Vector2.Distance(previous.Position, current.Position);
                StabilityIntegral += 0.5 * (previous.Stability + current.Stability) * duration;
                Values.AverageStability = elapsed > 0f ? (float)(StabilityIntegral / elapsed) : current.Stability;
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

        private Accumulator a, b;
        private int collisionCount;
        private int topContacts, wallContacts;
        private float peakImpulse;

        public MatchAnalytics(TopState initialA, TopState initialB)
        {
            a.Initialize(initialA);
            b.Initialize(initialB);
        }

        public void RecordStep(TopState previousA, TopState previousB, TopState currentA, TopState currentB,
            float duration, float elapsed)
        {
            a.RecordStep(previousA, currentA, duration, elapsed);
            b.RecordStep(previousB, currentB, duration, elapsed);
        }

        public void RecordCollision(Impact impact)
        {
            float impulse = Mathf.Abs(impact.Impulse);
            collisionCount++;
            peakImpulse = Mathf.Max(peakImpulse, impulse);
            bool wall = impact.B < 0;
            if (wall) wallContacts++;
            else topContacts++;
            if (impact.A == 0 || impact.B == 0) a.RecordCollision(impulse, wall);
            if (impact.A == 1 || impact.B == 1) b.RecordCollision(impulse, wall);
        }

        public MatchReport Snapshot(float elapsed, FinishReason reason, int winner)
        {
            return new MatchReport
            {
                Duration = elapsed, Reason = reason, Winner = winner,
                CollisionCount = collisionCount, PeakImpulse = peakImpulse,
                TopContacts = topContacts, WallContacts = wallContacts,
                A = a.Values, B = b.Values
            };
        }
    }
}
