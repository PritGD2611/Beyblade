using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class SeventhProfileObjectiveContractTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeObjective7-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules) Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static void Set(object value, string name, object field) => value.GetType().GetField(name).SetValue(value, field);
        static object Report(float duration = 40f, int contacts = 3, int top = 2, int wall = 1,
            float spent = 0f, int winner = 0, string finish = "SpinOut")
            => GameApi.Make("MatchReport", ("Duration", duration), ("Reason", GameApi.Enum("FinishReason", finish)),
                ("Winner", winner), ("CollisionCount", contacts), ("TopContacts", top), ("WallContacts", wall),
                ("A", GameApi.Make("TopMatchAnalytics", ("AverageStability", .9f), ("ScrapingTime", .1f),
                    ("CollisionCount", contacts), ("TopContacts", top), ("WallContacts", wall),
                    ("PeakImpulse", .06f), ("DistanceTravelled", 2f), ("PeakRpm", 1200f), ("FinalRpm", 500f),
                    ("Efficiency", .4f), ("ControlEnergySpent", spent))));
        static bool Record(object profile, string id, object report, string mode = "Career")
            => (bool)GameApi.Call(profile, "RecordMatch", id, .95f, GameApi.Enum("MatchMode", mode), report, "standard");
        static object Challenge(object profile, string id) => ((Array)GameApi.Get(profile, "ChallengeProgress"))
            .Cast<object>().Single(c => GameApi.Get<string>(c, "Id") == id);
        static int Progress(object profile, string id) => GameApi.Get<int>(Challenge(profile, id), "Progress");
        static bool Claim(object profile, string id) => (bool)GameApi.Call(profile, "ClaimChallenge", id);
        static int RewardCount(object profile, string id) => ((Array)GameApi.Get(profile, "Transactions"))
            .Cast<object>().Count(t => GameApi.Get<string>(t, "Type") == "Challenge reward" &&
                GameApi.Get<string>(t, "Reason") == id);

        object InstallChallenge(string id, string metric, int target, object objective = null)
        {
            var definition = GameApi.Make("ChallengeDefinition", ("Id", id), ("Name", "Custom milestone"),
                ("Description", "A configured test milestone."), ("Metric", GameApi.Enum("ChallengeMetric", metric)),
                ("Target", target), ("RewardCoins", 17), ("RewardExperience", 23));
            if (objective != null) Set(definition, "Objective", objective);
            var definitions = Array.CreateInstance(GameApi.Type("ChallengeDefinition"), 1);
            definitions.SetValue(definition, 0);
            Set(rules, "Challenges", definitions);
            return definition;
        }

        [TestCase("ReportObjective")]
        [TestCase("Wins")]
        public void ClaimedStableIdStaysCompleteAfterRulesChange(string metric)
        {
            object objective = metric == "ReportObjective" ? GameApi.Make("MatchObjective", ("MinimumDuration", 20f)) : null;
            var definition = InstallChallenge("changed_claim", metric, 1, objective);
            var profile = Open();
            Assert.That(Record(profile, "win-1", Report()), Is.True);
            Assert.That(Claim(profile, "changed_claim"), Is.True);
            int balance = GameApi.Get<int>(profile, "Balance"), xp = GameApi.Get<int>(profile, "Experience");
            Set(definition, "Target", 5);
            if (objective != null) Set(objective, "MinimumDuration", 55f);
            profile = Open();
            var progress = Challenge(profile, "changed_claim");
            Assert.That(GameApi.Get<bool>(progress, "Claimed"), Is.True);
            Assert.That(GameApi.Get<bool>(progress, "Complete"), Is.True);
            Assert.That(GameApi.Get<int>(progress, "Progress"), Is.EqualTo(5));
            Assert.That(Claim(profile, "changed_claim"), Is.False);
            Assert.That(GameApi.Get<int>(profile, "Balance"), Is.EqualTo(balance));
            Assert.That(GameApi.Get<int>(profile, "Experience"), Is.EqualTo(xp));
            Assert.That(RewardCount(profile, "changed_claim"), Is.EqualTo(1));
        }

        [Test]
        public void CompoundObjectivesRejectUnaccountedContactEvidence()
        {
            var profile = Open();
            // Three purported player contacts, but no matching top or wall contact evidence.
            Assert.That(Record(profile, "phantom", Report(contacts: 3, top: 0, wall: 0)), Is.True);
            Assert.That(Progress(profile, "contact_control"), Is.Zero);
            // A missing wall classification must not satisfy a no-wall objective.
            Assert.That(Record(profile, "unclassified", Report(contacts: 3, top: 2, wall: 0)), Is.True);
            Assert.That(Progress(profile, "clean_duelist"), Is.Zero);
            Assert.That(Progress(profile, "contact_control"), Is.Zero);
            Assert.That(Record(profile, "valid", Report(contacts: 3, top: 3, wall: 0)), Is.True);
            Assert.That(Progress(profile, "clean_duelist"), Is.EqualTo(1));
            Assert.That(Progress(profile, "contact_control"), Is.EqualTo(1));
            Assert.That(Record(profile, "valid", Report(contacts: 3, top: 3, wall: 0)), Is.False);
            profile = Open();
            Assert.That(Progress(profile, "contact_control"), Is.EqualTo(1));
            Assert.That(Progress(profile, "clean_duelist"), Is.EqualTo(1));
        }

        [Test]
        public void NewEnduranceObjectivesRequireCareerVictoryDurationAndExactNeutralSpend()
        {
            var profile = Open();
            Assert.That(Record(profile, "single-player", Report(), "SinglePlayer"), Is.True);
            Assert.That(Record(profile, "practice", Report(), "Practice"), Is.False);
            Assert.That(Record(profile, "online", Report(), "Online"), Is.False);
            Assert.That(Record(profile, "loss", Report(winner: 1)), Is.True);
            Assert.That(Record(profile, "draw", Report(winner: -1, finish: "Draw")), Is.True);
            Assert.That(Record(profile, "short", Report(duration: 19.99f)), Is.True);
            Assert.That(Progress(profile, "neutral_endurance"), Is.Zero);
            Assert.That(Progress(profile, "career_marathon"), Is.Zero);
            Assert.That(Record(profile, "steered", Report(spent: .0001f)), Is.True);
            Assert.That(Progress(profile, "neutral_endurance"), Is.Zero);
            Assert.That(Progress(profile, "career_marathon"), Is.EqualTo(1));
            Assert.That(Record(profile, "exact-boundary", Report(duration: 20f)), Is.True);
            Assert.That(Progress(profile, "neutral_endurance"), Is.EqualTo(1));
            Assert.That(Record(profile, "exact-boundary", Report()), Is.False);
            Assert.That(Record(profile, "second", Report()), Is.True);
            profile = Open();
            Assert.That(Progress(profile, "neutral_endurance"), Is.EqualTo(2));
            int balance = GameApi.Get<int>(profile, "Balance");
            Assert.That(Claim(profile, "neutral_endurance"), Is.True);
            Assert.That(GameApi.Get<int>(profile, "Balance"), Is.EqualTo(balance + 140));
            Assert.That(Claim(Open(), "neutral_endurance"), Is.False);
            Assert.That(RewardCount(Open(), "neutral_endurance"), Is.EqualTo(1));
        }

        [Test]
        public void StaleProfileCannotRepeatClaimOrMatchRewardAndKeepsOtherTransactions()
        {
            var first = Open();
            Assert.That(Record(first, "eligible", Report(contacts: 3, top: 3, wall: 0)), Is.True);
            var stale = Open();
            Assert.That(Claim(first, "clean_duelist"), Is.True);
            Assert.That(GameApi.Call(first, "Purchase", "independent-purchase", 1), Is.True);
            var fresh = Open();
            int balance = GameApi.Get<int>(fresh, "Balance"), xp = GameApi.Get<int>(fresh, "Experience");
            Assert.That(Claim(stale, "clean_duelist"), Is.False);
            Assert.That(Record(stale, "eligible", Report(), "SinglePlayer"), Is.False);
            var reloaded = Open();
            Assert.That(GameApi.Get<int>(reloaded, "Balance"), Is.EqualTo(balance));
            Assert.That(GameApi.Get<int>(reloaded, "Experience"), Is.EqualTo(xp));
            Assert.That(GameApi.Get<int>(reloaded, "Wins"), Is.EqualTo(1));
            Assert.That(GameApi.Call(reloaded, "Owns", "independent-purchase"), Is.True);
            Assert.That(RewardCount(reloaded, "clean_duelist"), Is.EqualTo(1));
        }
    }
}
