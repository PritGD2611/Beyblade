using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>All enabled requirements must be met by the same completed local victory.
    /// Zero minimums and None finish are disabled; scraping needs its explicit toggle.</summary>
    [Serializable]
    public sealed class MatchObjective
    {
        public string StadiumId;
        public bool CareerOnly, LimitScraping, LimitWallContacts, LimitControlEnergy;
        public FinishReason RequiredFinish;
        public float MinimumQuality, MinimumDuration, MinimumStability, MaximumScraping;
        public int MinimumContacts, MinimumTopContacts, MaximumWallContacts;
        public float MinimumImpulse, MinimumDistance, MinimumFinalRpm, MinimumPeakRpm;
        public float MinimumEfficiency, MaximumControlEnergy;
    }

    [Serializable]
    internal sealed class ObjectiveCounter
    {
        public string Id, Signature;
        public int Count;
    }

    public sealed partial class ProfileService
    {
        static bool IsEmptyObjective(MatchObjective o) => o == null ||
            (string.IsNullOrEmpty(o.StadiumId) && !o.CareerOnly && !o.LimitScraping &&
             !o.LimitWallContacts && !o.LimitControlEnergy &&
             o.RequiredFinish == FinishReason.None && o.MinimumQuality == 0f &&
             o.MinimumDuration == 0f && o.MinimumStability == 0f && o.MaximumScraping == 0f &&
             o.MinimumContacts == 0 && o.MinimumTopContacts == 0 && o.MaximumWallContacts == 0 &&
             o.MinimumImpulse == 0f && o.MinimumDistance == 0f &&
             o.MinimumFinalRpm == 0f && o.MinimumPeakRpm == 0f &&
             o.MinimumEfficiency == 0f && o.MaximumControlEnergy == 0f);

        static bool ValidObjective(MatchObjective o) => o != null && !IsEmptyObjective(o) &&
            (string.IsNullOrEmpty(o.StadiumId) || ValidId(o.StadiumId)) &&
            Enum.IsDefined(typeof(FinishReason), o.RequiredFinish) && o.RequiredFinish != FinishReason.Draw &&
            Unit(o.MinimumQuality) && Unit(o.MinimumStability) &&
            FiniteRange(o.MinimumDuration, 0f, 3600f) && FiniteRange(o.MaximumScraping, 0f, 3600f) &&
            (o.LimitScraping || o.MaximumScraping == 0f) &&
            o.MinimumContacts >= 0 && o.MinimumContacts <= 1000000 &&
            o.MinimumTopContacts >= 0 && o.MinimumTopContacts <= 1000000 &&
            o.MaximumWallContacts >= 0 && o.MaximumWallContacts <= 1000000 &&
            (o.LimitWallContacts || o.MaximumWallContacts == 0) &&
            Unit(o.MinimumEfficiency) && FiniteRange(o.MaximumControlEnergy, 0f, 10000f) &&
            (o.LimitControlEnergy || o.MaximumControlEnergy == 0f) &&
            FiniteRange(o.MinimumImpulse, 0f, 10000f) && FiniteRange(o.MinimumDistance, 0f, 1000000f) &&
            FiniteRange(o.MinimumFinalRpm, 0f, 1000000f) && FiniteRange(o.MinimumPeakRpm, 0f, 1000000f);

        static string ObjectiveSignature(MatchObjective objective) => Hash(JsonUtility.ToJson(objective));

        static int ChallengeValue(ProfileData p, ChallengeDefinition definition)
        {
            // Claims are permanent by stable ID, even when later content changes
            // the target or objective predicate. Keep completed claims visibly
            // complete without inventing new counter evidence or issuing rewards.
            if (p.ClaimedChallenges.Contains(definition.Id)) return definition.Target;
            if (definition.Metric != ChallengeMetric.ReportObjective) return MetricValue(p, definition.Metric);
            string signature = ObjectiveSignature(definition.Objective);
            var counter = p.ObjectiveCounters.Find(c => c.Id == definition.Id && c.Signature == signature);
            return counter == null ? 0 : counter.Count;
        }

        void RecordObjectives(ProfileData p, MatchReport report, string stadiumId, float quality, MatchMode mode)
        {
            // Only called after a unique winning match has been accepted into the same transaction.
            foreach (var definition in ChallengeDefinitions())
            {
                if (definition.Metric != ChallengeMetric.ReportObjective ||
                    p.ClaimedChallenges.Contains(definition.Id) ||
                    !MeetsObjective(definition.Objective, report, stadiumId, quality, mode)) continue;
                string signature = ObjectiveSignature(definition.Objective);
                var counter = p.ObjectiveCounters.Find(c => c.Id == definition.Id);
                if (counter == null)
                {
                    if (p.ObjectiveCounters.Count >= MaximumIds) continue;
                    counter = new ObjectiveCounter { Id=definition.Id, Signature=signature };
                    p.ObjectiveCounters.Add(counter);
                }
                // A changed predicate cannot inherit progress achieved under different rules.
                if (counter.Signature != signature)
                {
                    counter.Signature = signature;
                    counter.Count = 0;
                }
                counter.Count++;
            }
        }

        static bool MeetsObjective(MatchObjective o, MatchReport r, string stadiumId, float quality, MatchMode mode)
        {
            if (r.Winner != 0 || (o.CareerOnly && mode != MatchMode.Career) ||
                (!string.IsNullOrEmpty(o.StadiumId) && o.StadiumId != stadiumId) ||
                (o.RequiredFinish != FinishReason.None && r.Reason != o.RequiredFinish) ||
                quality < o.MinimumQuality || r.Duration < o.MinimumDuration ||
                r.A.AverageStability < o.MinimumStability || (o.LimitScraping && r.A.ScrapingTime > o.MaximumScraping))
                return false;
            // Use the local top's actual metrics (contacts include wall contacts).
            // Reject non-finite or impossible values before comparing with thresholds.
            return r.A.CollisionCount >= o.MinimumContacts && r.A.CollisionCount <= r.CollisionCount &&
                r.A.TopContacts >= o.MinimumTopContacts && r.A.TopContacts <= r.A.CollisionCount &&
                r.A.WallContacts >= 0 && r.A.WallContacts <= r.A.CollisionCount &&
                (long)r.A.TopContacts + r.A.WallContacts == r.A.CollisionCount &&
                (!o.LimitWallContacts || r.A.WallContacts <= o.MaximumWallContacts) &&
                FiniteRange(r.A.Efficiency, o.MinimumEfficiency, float.MaxValue) &&
                FiniteRange(r.A.ControlEnergySpent, 0f, o.LimitControlEnergy ? o.MaximumControlEnergy : float.MaxValue) &&
                FiniteRange(r.A.PeakImpulse, o.MinimumImpulse, 10000f) &&
                FiniteRange(r.A.DistanceTravelled, o.MinimumDistance, 1000000f) &&
                FiniteRange(r.A.FinalRpm, o.MinimumFinalRpm, 1000000f) &&
                FiniteRange(r.A.PeakRpm, o.MinimumPeakRpm, 1000000f) &&
                r.A.FinalRpm <= r.A.PeakRpm + .01f;
        }

        static bool ValidateObjectiveCounters(ProfileData p)
        {
            if (p.ObjectiveCounters == null || p.ObjectiveCounters.Count > MaximumIds) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var counter in p.ObjectiveCounters)
            {
                if (counter == null || !ValidId(counter.Id) || !ids.Add(counter.Id) ||
                    counter.Count <= 0 || counter.Count > p.Wins ||
                    counter.Signature == null || counter.Signature.Length != 64) return false;
                foreach (char c in counter.Signature)
                    if (!(c >= '0' && c <= '9') && !(c >= 'A' && c <= 'F')) return false;
            }
            return true;
        }
    }
}
