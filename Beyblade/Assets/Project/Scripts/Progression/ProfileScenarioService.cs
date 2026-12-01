using System;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class ProfileService
    {
        /// <summary>Records a completed authoritative offline match and its scenario metrics in one transaction.
        /// Side A is the local player. Draws retain the existing non-win accounting convention.</summary>
        public bool RecordMatch(string matchId, float quality, MatchMode mode, MatchReport report, string stadiumId)
        {
            if (!ValidId(matchId) || float.IsNaN(quality) || float.IsInfinity(quality) ||
                (mode != MatchMode.SinglePlayer && mode != MatchMode.Career) ||
                !ValidScenarioReport(report, stadiumId)) return false;
            quality = Mathf.Clamp01(quality);
            return Transact(next =>
            {
                bool win = report.Winner == 0;
                if (!RecordMatchCore(next, matchId, win, quality, win && report.Reason == FinishReason.Burst,
                    mode, report.A.AverageStability)) return false;
                RecordScenario(next, report, stadiumId, quality, mode);
                return true;
            });
        }

        static bool ValidScenarioReport(MatchReport report, string stadiumId)
        {
            if (!ValidId(stadiumId) || !Enum.IsDefined(typeof(FinishReason), report.Reason) ||
                report.Reason == FinishReason.None || !FiniteRange(report.Duration, 0f, 3600f) ||
                !Unit(report.A.AverageStability) ||
                !FiniteRange(report.A.ScrapingTime, 0f, report.Duration + .01f)) return false;
            return report.Reason == FinishReason.Draw ? report.Winner == -1 :
                report.Winner == 0 || report.Winner == 1;
        }

        static bool FiniteRange(float value, float min, float max) => value >= min && value <= max;

        void RecordScenario(ProfileData p, MatchReport report, string stadiumId, float quality, MatchMode mode)
        {
            if (report.Winner != 0) return;
            if (report.Reason == FinishReason.RingOut) p.RingOutWins++;
            if (report.Reason == FinishReason.SpinOut) p.SpinOutWins++;
            if (report.Duration >= 15f) p.EnduranceWins++;
            if (report.Duration >= 3f && report.A.ScrapingTime <= .25f) p.CleanWins++;
            switch (stadiumId)
            {
                case "standard": p.CircuitWins++; break;
                case "attack": p.RiftWins++; break;
                case "bank": p.VortexWins++; break;
            }
            RecordObjectives(p, report, stadiumId, quality, mode);
        }

        static bool ValidateScenarioCounters(ProfileData p)
        {
            foreach (int count in new[] { p.RingOutWins, p.SpinOutWins, p.EnduranceWins, p.CleanWins,
                p.PrecisionWins, p.CircuitWins, p.RiftWins, p.VortexWins })
                if (count < 0 || count > p.Wins) return false;
            return (long)p.RingOutWins + p.SpinOutWins + p.BurstWins <= p.Wins &&
                (long)p.CircuitWins + p.RiftWins + p.VortexWins <= p.Wins;
        }
    }
}
