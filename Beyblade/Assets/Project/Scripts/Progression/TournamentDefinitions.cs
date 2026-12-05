using System;
using UnityEngine;

namespace BeybladeCombat
{
    public enum TournamentStatus { Active, Eliminated, Champion, Abandoned }
    public enum ChallengeMetric
    {
        Wins, CareerWins, BurstWins, PerfectLaunches, StableWins, TournamentChampionships, Matches,
        RingOutWins, SpinOutWins, EnduranceWins, CleanWins, PrecisionWins, CircuitWins, RiftWins, VortexWins,
        ReportObjective,
        // Append only: existing serialized enum values must remain stable.
        CupTitles, DistinctCupTitles
    }

    [Serializable]
    public sealed class TournamentRoundDefinition
    {
        public string Name;
        public Difficulty Difficulty;
        public string StadiumId;
        // Blade ID from the combat catalog, with the coordinator choosing compatible remaining parts.
        public string OpponentId;
        public string OpponentRatchetId, OpponentTipId;
        public SpinDirection OpponentDirection = SpinDirection.Right;
        public string Brief;
        // Zero is the legacy serialized value: retain the original duel in saved runs.
        [Range(2, 8)] public int CompetitorCount;
        public int EffectiveCompetitorCount => CompetitorCount == 0 ? 2 : Mathf.Clamp(CompetitorCount, 2, 8);
        // Older run snapshots lack these fields. A zero enum value means right spin.
        public SpinDirection RivalDirection => OpponentDirection == SpinDirection.Left ? SpinDirection.Left : SpinDirection.Right;
    }

    [Serializable]
    public sealed class TournamentDefinition
    {
        public string Id, Name;
        [Min(1)] public int MinimumTier = 1;
        public TournamentRoundDefinition[] Rounds;
        [Min(0)] public int RewardCoins, RewardExperience;

        internal static TournamentDefinition[] Defaults() => new[]
        {
            new TournamentDefinition { Id="rookie_cup", Name="Rookie Cup", MinimumTier=1,
                RewardCoins=200, RewardExperience=150, Rounds=new[] {
                    Round("Quarter-final", Difficulty.Easy, "standard", "blade_ember", "ratchet_standard", "tip_flat", SpinDirection.Right, "Attack rival: stay balanced through the opening clash.", 4),
                    Round("Semi-final", Difficulty.Easy, "attack", "blade_aegis", "ratchet_standard", "tip_ball", SpinDirection.Left, "Defensive left-spin rival: try matching spin direction with an endurance build.", 4),
                    Round("Final", Difficulty.Normal, "bank", "blade_nova", "ratchet_standard", "tip_ball", SpinDirection.Right, "Balanced rival: a clean, high-quality endurance launch can win the final.", 4) }},
            new TournamentDefinition { Id="elite_cup", Name="Elite Cup", MinimumTier=2,
                RewardCoins=400, RewardExperience=300, Rounds=new[] {
                    Round("Quarter-final", Difficulty.Normal, "attack", "blade_nova", "ratchet_feather", "tip_ball", SpinDirection.Left, "Mobile left-spin rival.", 4),
                    Round("Semi-final", Difficulty.Hard, "bank", "blade_aegis", "ratchet_anchor", "tip_ball", SpinDirection.Right, "Reinforced right-spin defense: try matching spin with a low-loss endurance build.", 5),
                    Round("Final", Difficulty.Hard, "standard", "blade_ember", "ratchet_anchor", "tip_flat", SpinDirection.Right, "Heavy attack build.", 6) }},
            new TournamentDefinition { Id="rift_cup", Name="Rift Cup", MinimumTier=1,
                RewardCoins=240, RewardExperience=180, Rounds=new[] {
                    Round("Opening clash", Difficulty.Easy, "attack", "blade_zephyr", "ratchet_standard", "tip_ball", SpinDirection.Right, "Endurance rival with a mobile tip: try right spin and a low-loss needle tip.", 4),
                    Round("Rift duel", Difficulty.Normal, "attack", "blade_ember", "ratchet_standard", "tip_flat", SpinDirection.Left, "Aggressive left-spin rival.", 4),
                    Round("Banked showdown", Difficulty.Normal, "bank", "blade_nova", "ratchet_standard", "tip_flat", SpinDirection.Right, "Fast movement on a banked bowl.", 5) }},
            new TournamentDefinition { Id="endurance_cup", Name="Endurance Cup", MinimumTier=2,
                RewardCoins=360, RewardExperience=280, Rounds=new[] {
                    Round("Long game", Difficulty.Normal, "bank", "blade_zephyr", "ratchet_feather", "tip_ball", SpinDirection.Left, "Light endurance rival with a mobile ball tip; a low-loss needle tip rewards careful launch timing.", 4),
                    Round("Guard test", Difficulty.Normal, "standard", "blade_aegis", "ratchet_anchor", "tip_needle", SpinDirection.Right, "Right-spin defense with a low-loss tip: match direction and preserve your spin reserve.", 5),
                    Round("Stamina final", Difficulty.Hard, "bank", "blade_nova", "ratchet_feather", "tip_needle", SpinDirection.Left, "High-stamina left-spin build.", 6) }},
            new TournamentDefinition { Id="masters_cup", Name="Masters Cup", MinimumTier=3,
                RewardCoins=650, RewardExperience=450, Rounds=new[] {
                    Round("Rift trial", Difficulty.Hard, "attack", "blade_aegis", "ratchet_anchor", "tip_ball", SpinDirection.Left, "Reinforced left-spin defense.", 6),
                    Round("Vortex trial", Difficulty.Hard, "bank", "blade_ember", "ratchet_feather", "tip_flat", SpinDirection.Right, "Fast, lightweight attack.", 7),
                    Round("Masters final", Difficulty.Hard, "standard", "blade_nova", "ratchet_anchor", "tip_needle", SpinDirection.Left, "Reinforced left-spin endurance: prioritize launch timing and avoid spending spin on unnecessary steering.", 8) }}
        };

        static TournamentRoundDefinition Round(string name, Difficulty difficulty, string stadium, string opponent,
            string ratchet, string tip, SpinDirection direction, string brief, int count) =>
            new TournamentRoundDefinition { Name=name, Difficulty=difficulty, StadiumId=stadium, OpponentId=opponent,
                OpponentRatchetId=ratchet, OpponentTipId=tip, OpponentDirection=direction, Brief=brief, CompetitorCount=count };
    }

    [Serializable]
    public sealed class TournamentChampionshipRecord
    {
        public string RunId, TournamentId;
    }

    [Serializable]
    public sealed class TournamentRun
    {
        public string RunId, TournamentId, Name;
        public int RoundIndex;
        public TournamentStatus Status;
        public TournamentRoundDefinition[] Rounds;
        public int RewardCoins, RewardExperience;
        public string[] MatchIds = new string[0];
        public TournamentRoundDefinition CurrentRound =>
            Status == TournamentStatus.Active && Rounds != null && RoundIndex >= 0 && RoundIndex < Rounds.Length
                ? Rounds[RoundIndex] : null;
    }

    [Serializable]
    public sealed class ChallengeDefinition
    {
        public string Id, Name, Description;
        public ChallengeMetric Metric;
        public MatchObjective Objective;
        // Explicit cup scope for title milestones. Unknown historical cup IDs
        // and unattributed legacy championships cannot satisfy these criteria.
        public string[] CupIds;
        [Min(1)] public int Target = 1;
        [Min(0)] public int RewardCoins, RewardExperience;

        internal static ChallengeDefinition[] Defaults() => new[]
        {
            Create("five_wins", "Rising star", "Win five offline matches.", ChallengeMetric.Wins, 5, 120, 100),
            Create("perfect_three", "Precision launcher", "Achieve launch quality of at least 95% three times.", ChallengeMetric.PerfectLaunches, 3, 100, 75),
            Create("burst_three", "Burst hunter", "Win three offline matches by burst.", ChallengeMetric.BurstWins, 3, 150, 100),
            Create("stable_three", "Steady spinner", "Win three matches with at least 95% average stability.", ChallengeMetric.StableWins, 3, 120, 100),
            Create("cup_champion", "Cup champion", "Win a three-round career tournament.", ChallengeMetric.TournamentChampionships, 1, 200, 150),
            Create("career_nine", "Circuit veteran", "Win nine career matches.", ChallengeMetric.CareerWins, 9, 220, 160),
            Create("cup_three", "Triple crown", "Win three career tournaments.", ChallengeMetric.TournamentChampionships, 3, 300, 220),
            Create("ringout_three", "Rim rider", "Win three offline matches by ring-out.", ChallengeMetric.RingOutWins, 3, 150, 100),
            Create("spinout_three", "Last spinner", "Win three offline matches by spin-out.", ChallengeMetric.SpinOutWins, 3, 120, 100),
            Create("endurance_two", "Long game", "Win two offline matches lasting at least 15 seconds.", ChallengeMetric.EnduranceWins, 2, 140, 110),
            Create("clean_three", "Clean run", "Win three offline matches lasting at least 3 seconds with no more than 0.25 seconds of scraping.", ChallengeMetric.CleanWins, 3, 160, 120),
            Create("precision_wins", "Precision victor", "Win three offline matches with at least 90% launch quality.", ChallengeMetric.PrecisionWins, 3, 120, 100),
            Create("circuit_two", "Circuit specialist", "Win two offline matches in Circuit stadium.", ChallengeMetric.CircuitWins, 2, 100, 75),
            Create("rift_two", "Rift specialist", "Win two offline matches in Rift stadium.", ChallengeMetric.RiftWins, 2, 100, 75),
            Create("vortex_two", "Vortex specialist", "Win two offline matches in Vortex stadium.", ChallengeMetric.VortexWins, 2, 100, 75),
            Scenario("contact_control", "Contact control", "Win two matches with at least three player contacts and 80% average stability.", 2, 160, 120,
                new MatchObjective { MinimumContacts=3, MinimumStability=.8f }),
            Scenario("rim_precision", "Rim precision", "Win in Rift with at least 90% launch quality and no more than 0.25 seconds scraping.", 1, 150, 100,
                new MatchObjective { StadiumId="attack", MinimumQuality=.9f, LimitScraping=true, MaximumScraping=.25f }),
            Scenario("spin_reserve", "Spin reserve", "Win two matches lasting at least 15 seconds with 300 RPM remaining.", 2, 180, 130,
                new MatchObjective { MinimumDuration=15f, MinimumFinalRpm=300f }),
            Scenario("vortex_marathon", "Vortex marathon", "Win in Vortex after at least 25 seconds with 75% average stability.", 1, 160, 120,
                new MatchObjective { StadiumId="bank", MinimumDuration=25f, MinimumStability=.75f }),
            Scenario("career_pressure", "Career pressure", "Win two career matches with at least 0.05 N·s peak player impact.", 2, 180, 130,
                new MatchObjective { CareerOnly=true, MinimumImpulse=.05f }),
            Scenario("timeout_master", "Last lap", "Win a timeout with at least 300 RPM remaining.", 1, 160, 120,
                new MatchObjective { RequiredFinish=FinishReason.Timeout, MinimumFinalRpm=300f }),
            Scenario("clean_duelist", "Clean duelist", "Win with at least two top-to-top contacts and no wall contacts.", 1, 150, 110,
                new MatchObjective { MinimumTopContacts=2, LimitWallContacts=true }),
            Scenario("energy_conserver", "Energy conserver", "Win after at least 10 seconds with 30% control-adjusted efficiency.", 2, 180, 130,
                new MatchObjective { MinimumDuration=10f, MinimumEfficiency=.30f }),
            Titles("titles_three", "Circuit collector", "Win three different original cups.", 3, 200, 150,
                "rookie_cup", "rift_cup", "elite_cup", "endurance_cup", "masters_cup"),
            Titles("titles_all_five", "Complete circuit", "Win all five original cups.", 5, 350, 250,
                "rookie_cup", "rift_cup", "elite_cup", "endurance_cup", "masters_cup"),
            Defence("rookie_defence", "Rookie title defence", "rookie_cup", "Rookie", 100, 75),
            Defence("rift_defence", "Rift title defence", "rift_cup", "Rift", 120, 90),
            Defence("elite_defence", "Elite title defence", "elite_cup", "Elite", 150, 110),
            Defence("endurance_defence", "Endurance title defence", "endurance_cup", "Endurance", 140, 100),
            Defence("masters_defence", "Masters title defence", "masters_cup", "Masters", 200, 150),
            Scenario("neutral_endurance", "Patient contender", "Win two career matches lasting at least 20 seconds without spending steering energy.", 2, 140, 100,
                new MatchObjective { CareerOnly=true, MinimumDuration=20f, LimitControlEnergy=true, MaximumControlEnergy=0f }),
            Scenario("career_marathon", "Career marathon", "Win a career match lasting at least 40 seconds.", 1, 180, 130,
                new MatchObjective { CareerOnly=true, MinimumDuration=40f })
        };
        static ChallengeDefinition Create(string id, string name, string description, ChallengeMetric metric,
            int target, int coins, int xp) => new ChallengeDefinition { Id=id, Name=name, Description=description,
                Metric=metric, Target=target, RewardCoins=coins, RewardExperience=xp };
        static ChallengeDefinition Scenario(string id, string name, string description, int target, int coins, int xp, MatchObjective objective)
        {
            var result=Create(id,name,description,ChallengeMetric.ReportObjective,target,coins,xp);
            result.Objective=objective;
            return result;
        }
        static ChallengeDefinition Titles(string id, string name, string description, int target, int coins, int xp, params string[] cupIds)
        {
            var result=Create(id,name,description,ChallengeMetric.DistinctCupTitles,target,coins,xp);
            result.CupIds=cupIds;
            return result;
        }
        static ChallengeDefinition Defence(string id, string name, string cupId, string cupName, int coins, int xp)
        {
            var result=Create(id,name,"Win the "+cupName+" Cup twice in separate runs.",ChallengeMetric.CupTitles,2,coins,xp);
            result.CupIds=new[]{cupId};
            return result;
        }
    }

    [Serializable]
    public sealed class ChallengeProgress
    {
        public string Id, Name, Description;
        public ChallengeMetric Metric;
        public int Target, Progress, RewardCoins, RewardExperience;
        public bool Claimed;
        public bool Complete => Progress >= Target;
    }
}
