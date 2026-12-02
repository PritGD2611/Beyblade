using System;
using System.Collections.Generic;

namespace BeybladeCombat
{
    /// <summary>Permanent evidence of a first encounter clear. The match ID refers to a committed career victory.</summary>
    [Serializable]
    public sealed class EncounterClearRecord
    {
        public string EncounterId, MatchId;
    }

    public sealed partial class ProfileService
    {
        /// <summary>Detached, stable first-clear records, independent of the bounded match history.</summary>
        public EncounterClearRecord[] EncounterClearHistory
        {
            get
            {
                lock (Gate)
                    return data.EncounterClears.ConvertAll(record => new EncounterClearRecord
                        { EncounterId = record.EncounterId, MatchId = record.MatchId }).ToArray();
            }
        }

        public bool HasClearedEncounter(string encounterId)
        {
            if (!ValidId(encounterId)) return false;
            lock (Gate)
                return data.EncounterClears.Exists(record => record.EncounterId == encounterId);
        }

        static CareerEncounterDefinition FindEncounter(string encounterId)
        {
            if (!ValidId(encounterId)) return null;
            CareerEncounterDefinition found = null;
            foreach (var definition in CareerEncounterDefinition.Defaults())
            {
                if (definition == null || definition.Id != encounterId) continue;
                // Ambiguous IDs or malformed trusted content must not authorize rewards.
                if (found != null || !ValidId(definition.Id) || !ValidId(definition.Name) ||
                    definition.MinimumTier < 1 || definition.MinimumTier > MaximumIds ||
                    definition.Round == null || !ValidId(definition.Round.StadiumId) ||
                    (definition.Objective != null && !ValidObjective(definition.Objective)) ||
                    (definition.Objective != null && !string.IsNullOrEmpty(definition.Objective.StadiumId) &&
                        definition.Objective.StadiumId != definition.Round.StadiumId) ||
                    !ValidReward(definition.RewardCoins) || !ValidReward(definition.RewardExperience))
                    return null;
                found = definition;
            }
            return found;
        }

        // Only encounter reports use these checks. Existing challenge and match APIs
        // retain their historical summary-report contracts.
        static bool ValidEncounterReport(MatchReport report, string stadiumId)
        {
            if (!ValidScenarioReport(report, stadiumId) || report.Count != 2 || !Unit(report.B.AverageStability) ||
                !FiniteRange(report.B.ScrapingTime, 0f, report.Duration + .01f) ||
                report.CollisionCount < 0 || report.TopContacts < 0 || report.WallContacts < 0 ||
                (long)report.TopContacts + report.WallContacts != report.CollisionCount ||
                !FiniteRange(report.PeakImpulse, 0f, 10000f) ||
                !ValidEncounterTop(report.A, report) || !ValidEncounterTop(report.B, report))
                return false;
            // Every top-to-top impact affects both participants; a wall impact
            // belongs to exactly one. No unclassified contacts count as evidence.
            return report.A.TopContacts == report.TopContacts &&
                report.B.TopContacts == report.TopContacts &&
                (long)report.A.WallContacts + report.B.WallContacts == report.WallContacts;
        }

        static bool ValidEncounterTop(TopMatchAnalytics top, MatchReport report)
        {
            return top.CollisionCount >= 0 && top.CollisionCount <= report.CollisionCount &&
                top.TopContacts >= 0 && top.WallContacts >= 0 &&
                (long)top.TopContacts + top.WallContacts == top.CollisionCount &&
                FiniteRange(top.PeakImpulse, 0f, report.PeakImpulse) &&
                FiniteRange(top.DistanceTravelled, 0f, 1000000f) &&
                FiniteRange(top.PeakRpm, 0f, 1000000f) &&
                FiniteRange(top.FinalRpm, 0f, top.PeakRpm + .01f) &&
                FiniteRange(top.InitialEnergy, 0f, float.MaxValue) &&
                FiniteRange(top.FinalEnergy, 0f, float.MaxValue) &&
                FiniteRange(top.EnergyRetention, 0f, float.MaxValue) &&
                FiniteRange(top.ControlEnergySpent, 0f, float.MaxValue) &&
                FiniteRange(top.Efficiency, 0f, float.MaxValue) &&
                top.LandingCount >= 0 && FiniteRange(top.PeakLandingImpulse, 0f, 10000f);
        }

        /// <summary>Pure evaluation for result presentation, not a reward or tier authorization.</summary>
        public static bool EncounterObjectiveMet(string encounterId, float quality, MatchReport report, string stadiumId)
        {
            var definition = FindEncounter(encounterId);
            return definition != null && Unit(quality) && stadiumId == definition.Round.StadiumId &&
                ValidEncounterReport(report, stadiumId) &&
                MeetsEncounterObjective(definition, report, stadiumId, quality);
        }

        static bool MeetsEncounterObjective(CareerEncounterDefinition definition, MatchReport report,
            string stadiumId, float quality) =>
            report.Winner == 0 && (definition.Objective == null ||
                MeetsObjective(definition.Objective, report, stadiumId, quality, MatchMode.Career));

        public bool RecordEncounterMatch(string encounterId, string matchId, float quality,
            MatchReport report, string stadiumId) =>
            RecordEncounterMatch(encounterId, matchId, quality, report, stadiumId, out _);

        /// <summary>Atomically records a unique career win/loss and optional first-clear bonus.
        /// Draws follow ordinary career UI policy: no progression transaction. Objective misses
        /// and defeats receive ordinary match accounting. NewlyCleared is true only after commit.</summary>
        public bool RecordEncounterMatch(string encounterId, string matchId, float quality,
            MatchReport report, string stadiumId, out bool newlyCleared)
        {
            newlyCleared = false;
            var definition = FindEncounter(encounterId);
            if (definition == null || !ValidId(matchId) || !Unit(quality) ||
                stadiumId != definition.Round.StadiumId || !ValidEncounterReport(report, stadiumId) ||
                report.Reason == FinishReason.Draw) return false;

            bool objectiveMet = MeetsEncounterObjective(definition, report, stadiumId, quality);
            bool firstClear = false;
            bool committed = Transact(next =>
            {
                // Recheck eligibility against the latest committed profile, before this match
                // can increase career tier. Independent encounters never advance an active cup.
                if (rules.TierFor(next.CareerWins) < definition.MinimumTier) return false;
                bool win = report.Winner == 0;
                if (!RecordMatchCore(next, matchId, win, quality, win && report.Reason == FinishReason.Burst,
                    MatchMode.Career, report.A.AverageStability, EvidenceCount(report), PlayerPlacement(report),
                    PlayerKnockouts(report))) return false;
                RecordScenario(next, report, stadiumId, quality, MatchMode.Career);
                if (objectiveMet && !next.EncounterClears.Exists(record => record.EncounterId == encounterId))
                {
                    if (next.EncounterClears.Count >= MaximumIds) return false;
                    next.EncounterClears.Add(new EncounterClearRecord { EncounterId = encounterId, MatchId = matchId });
                    GrantProgressReward(next, definition.RewardCoins, definition.RewardExperience, "Encounter reward", encounterId);
                    firstClear = true;
                }
                return true;
            });
            newlyCleared = committed && firstClear;
            return committed;
        }

        static void NormalizeEncounterClears(ProfileData p)
        {
            // Earlier schema-3 profiles never carried encounter evidence. Do not
            // infer clears from unrelated wins, challenge claims or championships.
            if (p != null && p.EncounterClears == null)
                p.EncounterClears = new List<EncounterClearRecord>();
        }

        static bool ValidateEncounterClears(ProfileData p, HashSet<string> processed)
        {
            if (p.EncounterClears == null || p.EncounterClears.Count > MaximumIds ||
                p.EncounterClears.Count > p.CareerWins) return false;
            var rewards = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in p.Transactions)
                if (entry.Type == "Encounter reward" &&
                    (entry.Amount < 0 || !rewards.Add(entry.Reason))) return false;

            var encounters = new HashSet<string>(StringComparer.Ordinal);
            var matches = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in p.EncounterClears)
            {
                if (record == null || !ValidId(record.EncounterId) || !ValidId(record.MatchId) ||
                    !encounters.Add(record.EncounterId) || !matches.Add(record.MatchId) ||
                    !processed.Contains(record.MatchId) || !rewards.Remove(record.EncounterId))
                    return false;
                var recent = p.History.Find(match => match.MatchId == record.MatchId);
                if (recent != null && (recent.Mode != MatchMode.Career || !recent.Win)) return false;
            }
            // Never accept a reward without a matching first-clear record, or a
            // first-clear record without its ledger entry (including zero-cap rewards).
            return rewards.Count == 0;
        }
    }
}
