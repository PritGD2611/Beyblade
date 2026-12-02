using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class MultiCompetitorCareerTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeMultiCareer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            UnityEngine.Object.DestroyImmediate(rules);
            Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);

        static object Report(int playerRank, int knockouts = 0)
        {
            int[] placements = new[] { playerRank }.Concat(Enumerable.Range(1, 4).Where(x => x != playerRank)).ToArray();
            var analytics = GameApi.Make("TopMatchAnalytics", ("AverageStability", .8f));
            var extra = Array.CreateInstance(GameApi.Type("TopMatchAnalytics"), 2);
            extra.SetValue(analytics, 0);
            extra.SetValue(analytics, 1);
            return GameApi.Make("MatchReport", ("Duration", 80f), ("Reason", GameApi.Enum("FinishReason", "SpinOut")),
                ("Winner", Array.IndexOf(placements, 1)), ("A", analytics), ("B", analytics),
                ("ExtraAnalytics", extra), ("Placements", placements),
                ("Knockouts", new[] { knockouts, 0, 0, 0 }));
        }

        static bool Record(object p, string id, object report, string mode = "Career") =>
            (bool)GameApi.Call(p, "RecordMatch", id, .8f, GameApi.Enum("MatchMode", mode), report, "standard");

        [Test]
        public void PlacementAndKnockoutRewardsArePersistentAndIdempotent()
        {
            object p = Open();
            Assert.That(Record(p, "first", Report(1)), Is.True);
            Assert.That(Record(p, "second", Report(2)), Is.True);
            Assert.That(Record(p, "third", Report(3)), Is.True);
            Assert.That(Record(p, "fourth", Report(4)), Is.True);
            Assert.That(Record(p, "third-ko", Report(3, 1)), Is.True);
            Assert.That(Record(p, "third-ko", Report(3, 1)), Is.False);
            Assert.That(Record(p, "online", Report(1), "Online"), Is.False);
            Assert.That(Record(p, "invalid-ko", Report(3, 4)), Is.False);
            p = Open();
            var history = ((Array)GameApi.Get(p, "History")).Cast<object>().ToArray();
            Assert.That(history.Length, Is.EqualTo(5));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(GameApi.Get<int>(history[i], "CompetitorCount"), Is.EqualTo(4));
                Assert.That(GameApi.Get<int>(history[i], "Placement"), Is.EqualTo(i + 1));
                if (i > 0)
                {
                    Assert.That(GameApi.Get<int>(history[i - 1], "Coins"), Is.GreaterThan(GameApi.Get<int>(history[i], "Coins")));
                    Assert.That(GameApi.Get<int>(history[i - 1], "Experience"), Is.GreaterThan(GameApi.Get<int>(history[i], "Experience")));
                }
            }
            Assert.That(GameApi.Get<int>(history[4], "Knockouts"), Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(history[4], "Coins") - GameApi.Get<int>(history[2], "Coins"), Is.EqualTo(12));
            Assert.That(GameApi.Get<int>(history[4], "Experience") - GameApi.Get<int>(history[2], "Experience"), Is.EqualTo(8));
            Assert.That(GameApi.Get<int>(p, "CareerWins"), Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(p, "CareerLosses"), Is.EqualTo(4));
        }

        [Test]
        public void NewCupRoundsUseFourToEightCompetitorsButLegacyRoundRemainsDuel()
        {
            object p = Open();
            var definitions = (Array)GameApi.Get(p, "TournamentDefinitions");
            foreach (var cup in definitions)
                foreach (var round in (Array)GameApi.Get(cup, "Rounds"))
                    Assert.That(GameApi.Get<int>(round, "EffectiveCompetitorCount"), Is.InRange(4, 8));
            var masters = definitions.Cast<object>().Single(x => GameApi.Get<string>(x, "Id") == "masters_cup");
            Assert.That(GameApi.Get<int>(((Array)GameApi.Get(masters, "Rounds")).GetValue(2), "EffectiveCompetitorCount"), Is.EqualTo(8));
            var legacy = GameApi.New("TournamentRoundDefinition");
            Assert.That(GameApi.Get<int>(legacy, "EffectiveCompetitorCount"), Is.EqualTo(2));
            Assert.That(GameApi.Call(p, "StartTournament", "rookie_cup"), Is.True);
            var run = GameApi.Get(p, "ActiveTournament");
            string id = GameApi.Get<string>(run, "RunId");
            Assert.That(GameApi.Call(p, "RecordTournamentRound", id, 0, "round-1", .8f, Report(1, 2), "standard"), Is.True);
            Assert.That(GameApi.Call(p, "RecordTournamentRound", id, 0, "round-1", .8f, Report(1, 2), "standard"), Is.False);
            p = Open();
            run = GameApi.Get(p, "ActiveTournament");
            Assert.That(GameApi.Get<int>(run, "RoundIndex"), Is.EqualTo(1));
            var match = ((Array)GameApi.Get(p, "History")).GetValue(0);
            Assert.That(GameApi.Get<int>(match, "Knockouts"), Is.EqualTo(2));
        }

        [Test]
        public void MultiBotTargetSelectionSpreadsSymmetricEntrants()
        {
            var specs = Array.CreateInstance(GameApi.Type("TopSpec"), 4);
            var launches = Array.CreateInstance(GameApi.Type("LaunchSignature"), 4);
            for (int i = 0; i < 4; i++)
            {
                specs.SetValue(GameApi.Top(), i);
                launches.SetValue(GameApi.Launch(7000f, 0f), i);
            }
            var sim = GameApi.New("BattleSimulation", specs, GameApi.Stadium(), launches);
            var ai = GameApi.Type("OpponentAI");
            var difficulty = GameApi.Enum("Difficulty", "Normal");
            var targets = Enumerable.Range(1, 3).Select(slot =>
                (int)GameApi.Call(ai, "ChooseTarget", sim, slot, difficulty)).ToArray();
            Assert.That(targets.Distinct().Count(), Is.GreaterThan(1));
            for (int i = 0; i < targets.Length; i++)
            {
                Assert.That(targets[i], Is.InRange(0, 3));
                Assert.That(targets[i], Is.Not.EqualTo(i + 1));
                Assert.That(GameApi.Call(ai, "ChooseTarget", sim, i + 1, difficulty), Is.EqualTo(targets[i]));
            }
        }
    }
}
