using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class ProfileService
    {
        public TournamentDefinition[] TournamentDefinitions
        {
            get
            {
                var result = new List<TournamentDefinition>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var definition in rules.Tournaments == null || rules.Tournaments.Length == 0
                    ? TournamentDefinition.Defaults() : rules.Tournaments)
                    if (ValidTournament(definition) && ids.Add(definition.Id))
                        result.Add(Copy(definition));
                return result.ToArray();
            }
        }

        /// <summary>Most recent run, including its terminal result; null if none has begun.</summary>
        public TournamentRun ActiveTournament => string.IsNullOrEmpty(data.Tournament?.RunId)
            ? null : Copy(data.Tournament);
        /// <summary>Number of tournament championships earned.</summary>
        public int CompletedTournaments => data.CompletedTournaments;

        /// <summary>Known championship run IDs and cup IDs; older unattributed wins are not fabricated.</summary>
        public TournamentChampionshipRecord[] TournamentChampionshipHistory =>
            data.TournamentChampionships.ConvertAll(record => new TournamentChampionshipRecord
                { RunId = record.RunId, TournamentId = record.TournamentId }).ToArray();

        public int ChampionshipCount(string tournamentId) => ValidId(tournamentId)
            ? data.TournamentChampionships.FindAll(record => record.TournamentId == tournamentId).Count : 0;

        public int UnattributedChampionshipCount => data.CompletedTournaments - data.TournamentChampionships.Count;

        // Additive v3 migration: the most recent champion can be attributed using
        // its persisted run snapshot; the ledger alone has no historical cup IDs.
        static void NormalizeTournamentChampionships(ProfileData p)
        {
            if (p == null) return;
            if (p.TournamentChampionships == null)
                p.TournamentChampionships = new List<TournamentChampionshipRecord>();
            var run = p.Tournament;
            if (p.TournamentChampionships.Count == 0 && p.CompletedTournaments > 0 &&
                run != null && run.Status == TournamentStatus.Champion &&
                ValidId(run.RunId) && ValidId(run.TournamentId) &&
                HasUniqueTournamentReward(p, run.RunId))
                p.TournamentChampionships.Add(new TournamentChampionshipRecord
                    { RunId = run.RunId, TournamentId = run.TournamentId });
        }

        static bool HasUniqueTournamentReward(ProfileData p, string runId)
        {
            int count = 0;
            if (p.Transactions != null)
                foreach (var entry in p.Transactions)
                    if (entry != null && entry.Type == "Tournament reward" && entry.Reason == runId &&
                        ++count > 1) return false;
            return count == 1;
        }

        public bool StartTournament(string tournamentId)
        {
            if (!ValidId(tournamentId)) return false;
            var definition = Array.Find(TournamentDefinitions, t => t.Id == tournamentId);
            if (definition == null) return false;
            return Transact(next =>
            {
                if (IsActive(next.Tournament) || rules.TierFor(next.CareerWins) < definition.MinimumTier)
                    return false;
                next.Tournament = new TournamentRun
                {
                    RunId = Guid.NewGuid().ToString("N"), TournamentId = definition.Id, Name = definition.Name,
                    Status = TournamentStatus.Active, RoundIndex = 0, Rounds = definition.Rounds,
                    RewardCoins = definition.RewardCoins, RewardExperience = definition.RewardExperience,
                    MatchIds = new string[0]
                };
                return true;
            });
        }

        /// <summary>Atomically records one career match and advances or eliminates the current tournament run.
        /// A draw is treated as a non-win by the caller. Retry with the same run/round/id cannot grant rewards twice.</summary>
        public bool RecordTournamentRound(string runId, int roundIndex, string matchId, bool win,
            float quality, bool burst, float stability)
            => RecordTournamentRoundCore(runId, roundIndex, matchId, win, quality, burst, stability, null, null);

        public bool RecordTournamentRound(string runId, int roundIndex, string matchId, float quality,
            MatchReport report, string stadiumId)
        {
            if (!ValidScenarioReport(report, stadiumId)) return false;
            return RecordTournamentRoundCore(runId, roundIndex, matchId, report.Winner == 0, quality,
                report.Reason == FinishReason.Burst && report.Winner == 0, report.A.AverageStability, report, stadiumId);
        }

        bool RecordTournamentRoundCore(string runId, int roundIndex, string matchId, bool win,
            float quality, bool burst, float stability, MatchReport? report, string stadiumId)
        {
            if (!ValidId(runId) || !ValidId(matchId) || float.IsNaN(quality) || float.IsInfinity(quality) ||
                float.IsNaN(stability) || float.IsInfinity(stability) ||
                roundIndex < 0 || roundIndex >= 3) return false;
            quality = Mathf.Clamp01(quality);
            stability = Mathf.Clamp01(stability);
            return Transact(next =>
            {
                var run = next.Tournament;
                if (!IsActive(run) || run.RunId != runId || run.RoundIndex != roundIndex) return false;
                if (report.HasValue && run.CurrentRound.StadiumId != stadiumId) return false;
                if (report.HasValue && report.Value.Count > 2 &&
                    report.Value.Count != run.CurrentRound.EffectiveCompetitorCount) return false;
                if (!RecordMatchCore(next, matchId, win, quality, burst, MatchMode.Career, stability,
                    report.HasValue ? EvidenceCount(report.Value) : 0,
                    report.HasValue ? PlayerPlacement(report.Value) : 0,
                    report.HasValue ? PlayerKnockouts(report.Value) : 0)) return false;
                if (report.HasValue) RecordScenario(next, report.Value, stadiumId, quality, MatchMode.Career);
                var ids = new string[run.MatchIds.Length + 1];
                Array.Copy(run.MatchIds, ids, run.MatchIds.Length);
                ids[ids.Length - 1] = matchId;
                run.MatchIds = ids;
                run.RoundIndex++;
                if (!win) run.Status = TournamentStatus.Eliminated;
                else if (run.RoundIndex == 3)
                {
                    if (next.TournamentChampionships.Count >= MaximumIds ||
                        next.TournamentChampionships.Exists(record => record.RunId == run.RunId)) return false;
                    run.Status = TournamentStatus.Champion;
                    next.CompletedTournaments++;
                    next.TournamentChampionships.Add(new TournamentChampionshipRecord
                        { RunId = run.RunId, TournamentId = run.TournamentId });
                    GrantProgressReward(next, run.RewardCoins, run.RewardExperience, "Tournament reward", run.RunId);
                }
                return true;
            });
        }

        public bool AbandonTournament(string runId)
        {
            if (!ValidId(runId)) return false;
            return Transact(next =>
            {
                if (!IsActive(next.Tournament) || next.Tournament.RunId != runId) return false;
                next.Tournament.Status = TournamentStatus.Abandoned;
                return true;
            });
        }

        public ChallengeProgress[] ChallengeProgress
        {
            get
            {
                var result = new List<ChallengeProgress>();
                foreach (var challenge in ChallengeDefinitions())
                {
                    bool claimed = data.ClaimedChallenges.Contains(challenge.Id);
                    result.Add(new ChallengeProgress
                    {
                        Id = challenge.Id, Name = challenge.Name, Description = challenge.Description,
                        Metric = challenge.Metric, Target = challenge.Target,
                        // A claimed title milestone stays visibly completed even
                        // when its configured cup scope changes later. This is
                        // display only; the committed title records stay intact.
                        Progress = claimed && IsTitleMetric(challenge.Metric) ? challenge.Target :
                            Math.Min(challenge.Target, CareerChallengeValue(data, challenge)),
                        Claimed = claimed,
                        RewardCoins = challenge.RewardCoins, RewardExperience = challenge.RewardExperience
                    });
                }
                return result.ToArray();
            }
        }

        /// <summary>Claim a configured challenge once per stable ID, after its target is met.</summary>
        public bool ClaimChallenge(string challengeId)
        {
            if (!ValidId(challengeId)) return false;
            var definition = Array.Find(ChallengeDefinitions(), d => d.Id == challengeId);
            if (definition == null) return false;
            return Transact(next =>
            {
                if (next.ClaimedChallenges.Count >= MaximumIds ||
                    next.ClaimedChallenges.Contains(challengeId) ||
                    CareerChallengeValue(next, definition) < definition.Target) return false;
                next.ClaimedChallenges.Add(challengeId);
                GrantProgressReward(next, definition.RewardCoins, definition.RewardExperience, "Challenge reward", challengeId);
                return true;
            });
        }

        static bool IsActive(TournamentRun run) =>
            run != null && !string.IsNullOrEmpty(run.RunId) && run.Status == TournamentStatus.Active;

        static T Copy<T>(T value) => JsonUtility.FromJson<T>(JsonUtility.ToJson(value));

        ChallengeDefinition[] ChallengeDefinitions()
        {
            var result = new List<ChallengeDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in rules.Challenges == null || rules.Challenges.Length == 0
                ? ChallengeDefinition.Defaults() : rules.Challenges)
                if (definition != null && ValidId(definition.Id) && ValidId(definition.Name) &&
                    !string.IsNullOrWhiteSpace(definition.Description) && definition.Description.Length <= 1024 &&
                    Enum.IsDefined(typeof(ChallengeMetric), definition.Metric) &&
                    (definition.Metric == ChallengeMetric.ReportObjective ? ValidObjective(definition.Objective) : definition.Objective == null || IsEmptyObjective(definition.Objective)) &&
                    ValidCupScope(definition) &&
                    definition.Target > 0 && definition.Target <= MaximumIds &&
                    ValidReward(definition.RewardCoins) && ValidReward(definition.RewardExperience) &&
                    ids.Add(definition.Id)) result.Add(Copy(definition));
            return result.ToArray();
        }

        static bool ValidCupScope(ChallengeDefinition definition)
        {
            var ids = definition.CupIds;
            bool single = definition.Metric == ChallengeMetric.CupTitles;
            bool distinct = definition.Metric == ChallengeMetric.DistinctCupTitles;
            if (!single && !distinct) return ids == null || ids.Length == 0;
            if (ids == null || ids.Length == 0 || ids.Length > 32 ||
                (single && ids.Length != 1) ||
                (distinct && definition.Target > ids.Length)) return false;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in ids)
                if (!ValidId(id) || !unique.Add(id)) return false;
            return true;
        }

        static bool IsTitleMetric(ChallengeMetric metric) =>
            metric == ChallengeMetric.CupTitles || metric == ChallengeMetric.DistinctCupTitles;

        static int CareerChallengeValue(ProfileData p, ChallengeDefinition definition)
        {
            if (!IsTitleMetric(definition.Metric))
                return ChallengeValue(p, definition);

            // Derive from committed, validated championship records, not match
            // history (which is bounded) or the unattributed legacy total.
            if (definition.Metric == ChallengeMetric.CupTitles)
                return p.TournamentChampionships.FindAll(record => record.TournamentId == definition.CupIds[0]).Count;
            var scope = new HashSet<string>(definition.CupIds, StringComparer.Ordinal);
            foreach (var record in p.TournamentChampionships)
                scope.Remove(record.TournamentId);
            return definition.CupIds.Length - scope.Count;
        }

        static int MetricValue(ProfileData p, ChallengeMetric metric)
        {
            switch (metric)
            {
                case ChallengeMetric.Wins: return p.Wins;
                case ChallengeMetric.CareerWins: return p.CareerWins;
                case ChallengeMetric.BurstWins: return p.BurstWins;
                case ChallengeMetric.PerfectLaunches: return p.PerfectLaunches;
                case ChallengeMetric.StableWins: return p.StableWins;
                case ChallengeMetric.TournamentChampionships: return p.CompletedTournaments;
                case ChallengeMetric.Matches: return p.ProcessedMatches.Count;
                case ChallengeMetric.RingOutWins: return p.RingOutWins;
                case ChallengeMetric.SpinOutWins: return p.SpinOutWins;
                case ChallengeMetric.EnduranceWins: return p.EnduranceWins;
                case ChallengeMetric.CleanWins: return p.CleanWins;
                case ChallengeMetric.PrecisionWins: return p.PrecisionWins;
                case ChallengeMetric.CircuitWins: return p.CircuitWins;
                case ChallengeMetric.RiftWins: return p.RiftWins;
                case ChallengeMetric.VortexWins: return p.VortexWins;
                default: return 0;
            }
        }

        static void GrantProgressReward(ProfileData p, int coins, int xp, string type, string id)
        {
            ChangeBalance(p, Math.Min(coins, MaximumValue - p.Balance), type, id);
            p.Experience += Math.Min(xp, MaximumValue - p.Experience);
        }

        static bool ValidReward(int amount) => amount >= 0 && amount <= 1000000;
        static bool ValidRounds(TournamentRoundDefinition[] rounds)
        {
            if (rounds == null || rounds.Length != 3) return false;
            foreach (var round in rounds)
                if (round == null || !ValidId(round.Name) || !ValidId(round.StadiumId) ||
                    (round.CompetitorCount != 0 && (round.CompetitorCount < 2 || round.CompetitorCount > 8)) ||
                    !ValidId(round.OpponentId) || !Enum.IsDefined(typeof(Difficulty), round.Difficulty) ||
                    (!string.IsNullOrEmpty(round.OpponentRatchetId) && !ValidId(round.OpponentRatchetId)) ||
                    (!string.IsNullOrEmpty(round.OpponentTipId) && !ValidId(round.OpponentTipId)) ||
                    (round.OpponentDirection != 0 && !Enum.IsDefined(typeof(SpinDirection), round.OpponentDirection)) ||
                    (round.Brief != null && (round.Brief.Length > 512 || ContainsControl(round.Brief))))
                    return false;
            return true;
        }

        static bool ValidTournament(TournamentDefinition d) =>
            d != null && ValidId(d.Id) && ValidId(d.Name) && d.MinimumTier >= 1 &&
            d.MinimumTier <= MaximumIds && ValidRounds(d.Rounds) &&
            ValidReward(d.RewardCoins) && ValidReward(d.RewardExperience);

        static bool ValidateTournamentData(ProfileData p, HashSet<string> processed)
        {
            if (p.PerfectLaunches < 0 || p.PerfectLaunches > p.ProcessedMatches.Count ||
                p.StableWins < 0 || p.StableWins > p.Wins ||
                p.CompletedTournaments < 0 || p.CompletedTournaments > p.CareerWins / 3 ||
                !ValidateScenarioCounters(p) ||
                !ValidateObjectiveCounters(p) ||
                !ValidateChampionshipHistory(p) ||
                p.ClaimedChallenges == null || p.ClaimedChallenges.Count > MaximumIds) return false;
            var claims = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in p.ClaimedChallenges)
                if (!ValidId(id) || !claims.Add(id)) return false;
            var run = p.Tournament;
            if (run == null || string.IsNullOrEmpty(run.RunId))
                return p.CompletedTournaments == 0 && (run == null || run.RoundIndex == 0);
            if (!ValidId(run.RunId) || !ValidId(run.TournamentId) || !ValidId(run.Name) ||
                !ValidRounds(run.Rounds) || !ValidReward(run.RewardCoins) || !ValidReward(run.RewardExperience) ||
                !Enum.IsDefined(typeof(TournamentStatus), run.Status) || run.RoundIndex < 0 || run.RoundIndex > 3 ||
                run.MatchIds == null || run.MatchIds.Length != run.RoundIndex) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < run.MatchIds.Length; i++)
            {
                var id = run.MatchIds[i];
                if (!ValidId(id) || !processed.Contains(id) || !ids.Add(id)) return false;
                var record = p.History.Find(h => h.MatchId == id);
                if (record != null && (record.Mode != MatchMode.Career ||
                    record.Win == (run.Status == TournamentStatus.Eliminated && i == run.MatchIds.Length - 1)))
                    return false;
            }
            switch (run.Status)
            {
                case TournamentStatus.Active:
                case TournamentStatus.Abandoned: return run.RoundIndex < 3;
                case TournamentStatus.Eliminated: return run.RoundIndex > 0;
                case TournamentStatus.Champion: return run.RoundIndex == 3 && p.CompletedTournaments > 0;
                default: return false;
            }
        }

        static bool ValidateChampionshipHistory(ProfileData p)
        {
            if (p.TournamentChampionships == null ||
                p.TournamentChampionships.Count > MaximumIds ||
                p.TournamentChampionships.Count > p.CompletedTournaments) return false;

            // Each known record must correspond to exactly one already committed
            // championship reward; unrelated transactions cannot supply evidence.
            var rewardedRuns = new HashSet<string>(StringComparer.Ordinal);
            var duplicateRewards = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in p.Transactions)
                if (entry.Type == "Tournament reward" && !rewardedRuns.Add(entry.Reason))
                    duplicateRewards.Add(entry.Reason);
            var known = new HashSet<string>(StringComparer.Ordinal);
            var latest = p.Tournament;
            bool latestKnown = false;
            foreach (var record in p.TournamentChampionships)
            {
                if (record == null || !ValidId(record.RunId) || !ValidId(record.TournamentId) ||
                    !known.Add(record.RunId) || !rewardedRuns.Contains(record.RunId) ||
                    duplicateRewards.Contains(record.RunId)) return false;
                if (latest != null && record.RunId == latest.RunId)
                {
                    if (latest.Status != TournamentStatus.Champion ||
                        latest.TournamentId != record.TournamentId) return false;
                    latestKnown = true;
                }
            }
            // Previously valid legacy profiles may lack a unique reward entry for
            // the most recent champion. Keep that total unattributed instead of
            // rejecting the old save or inventing a new reward.
            return latest == null || latest.Status != TournamentStatus.Champion ||
                string.IsNullOrEmpty(latest.RunId) || latestKnown ||
                !rewardedRuns.Contains(latest.RunId) || duplicateRewards.Contains(latest.RunId);
        }
    }
}
