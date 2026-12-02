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
                    mode, report.A.AverageStability, EvidenceCount(report), PlayerPlacement(report),
                    PlayerKnockouts(report))) return false;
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
            if (report.Count < 2 || report.Count > 8 ||
                (report.Reason == FinishReason.Draw ? report.Winner != -1 :
                    report.Winner < 0 || report.Winner >= report.Count)) return false;
            // Older summary reports lack indexed evidence. Only duels may use
            // that shape; multi-way rewards require all ranks and KO counts.
            if (report.Placements == null && report.Knockouts == null)
                return report.Count == 2;
            if (report.Placements?.Length != report.Count || report.Knockouts?.Length != report.Count)
                return false;
            int totalKnockouts = 0;
            var rankCounts = new int[report.Count + 1];
            for (int slot = 0; slot < report.Count; slot++)
            {
                int rank = report.GetPlacement(slot), knockouts = report.GetKnockouts(slot);
                if (rank < 1 || rank > report.Count || knockouts < 0 || knockouts >= report.Count ||
                    (report.Winner >= 0 && (rank == 1) != (slot == report.Winner)))
                    return false;
                rankCounts[rank]++;
                totalKnockouts += knockouts;
            }
            // Competition ranking allows simultaneous eliminations, e.g. 1,2,3,3.
            // Reject gaps and duplicate first place in a non-draw.
            if (report.Winner < 0 && rankCounts[1] < 2) return false;
            int nextRank = 1;
            for (int rank = 1; rank <= report.Count; rank++)
            {
                if (rankCounts[rank] == 0) continue;
                if (rank != nextRank) return false;
                nextRank += rankCounts[rank];
            }
            return totalKnockouts <= report.Count - (report.Winner >= 0 ? 1 : 0) &&
                ValidPlacementEvidence(report.Winner == 0, EvidenceCount(report), PlayerPlacement(report),
                    PlayerKnockouts(report));
        }

        static int EvidenceCount(MatchReport report) => report.Placements == null ? 0 : report.Count;
        static int PlayerPlacement(MatchReport report)
        {
            if (report.Placements == null) return 0;
            int rank = report.GetPlacement(0);
            return report.Winner < 0 && rank == 1 ? 0 : rank;
        }
        static int PlayerKnockouts(MatchReport report) => report.Knockouts == null ? 0 : report.GetKnockouts(0);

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
