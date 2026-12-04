using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class TournamentContractTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeTournament-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules != null) UnityEngine.Object.DestroyImmediate(rules);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static object Run(object p) => GameApi.Get(p, "ActiveTournament");
        static string RunId(object p) => GameApi.Get<string>(Run(p), "RunId");
        static string Status(object p) => GameApi.Get(Run(p), "Status").ToString();
        static bool Start(object p, string id = "rookie_cup") => (bool)GameApi.Call(p, "StartTournament", id);
        static bool Round(object p, string run, int index, string id, bool win = true) =>
            (bool)GameApi.Call(p, "RecordTournamentRound", run, index, id, win, .8f, false, .8f);
        static bool Claim(object p, string id) => (bool)GameApi.Call(p, "ClaimChallenge", id);
        static int Balance(object p) => GameApi.Get<int>(p, "Balance");
        static object Challenge(object p, string id)
        {
            foreach (var item in (Array)GameApi.Get(p, "ChallengeProgress"))
                if (GameApi.Get<string>(item, "Id") == id) return item;
            Assert.Fail("Missing challenge " + id);
            return null;
        }

        [Test]
        public void ThreeEliminationsThenChampionship_RetainsAllPlayedRoundsAndOnlyOneBonus()
        {
            object p = Open();
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Assert.That(Start(p), Is.True);
                string run = RunId(p);
                Assert.That(Round(p, run, 0, "retry-" + attempt + "-0"), Is.True);
                Assert.That(Round(p, run, 1, "retry-" + attempt + "-1", attempt == 3), Is.True);
                if (attempt == 3)
                    Assert.That(Round(p, run, 2, "retry-3-2"), Is.True);
                p = Open();
                Assert.That(Status(p), Is.EqualTo(attempt == 3 ? "Champion" : "Eliminated"));
                Assert.That(GameApi.Get<int>(p, "CompletedTournaments"), Is.EqualTo(attempt == 3 ? 1 : 0));
                Assert.That(Round(p, run, 1, "retry-" + attempt + "-1"), Is.False);
            }
            Assert.That(GameApi.Get<int>(p, "CareerWins"), Is.EqualTo(6));
            Assert.That(GameApi.Get<int>(p, "CareerLosses"), Is.EqualTo(3));
            int bonuses = 0;
            foreach (var entry in (Array)GameApi.Get(p, "Transactions"))
                if (GameApi.Get<string>(entry, "Type") == "Tournament reward") bonuses++;
            Assert.That(bonuses, Is.EqualTo(1));
        }

        [Test]
        public void ThreeRoundChampionship_PersistsAndRewardsExactlyOnce()
        {
            object p = Open();
            Assert.That(Run(p), Is.Null);
            Assert.That(Start(p, "elite_cup"), Is.False);
            Assert.That(Start(p), Is.True);
            string run = RunId(p);
            Assert.That(Start(p), Is.False);
            Assert.That(Round(p, run, 1, "early"), Is.False);
            Assert.That(Round(p, run, 0, "r0"), Is.True);
            p = Open();
            Assert.That(RunId(p), Is.EqualTo(run));
            Assert.That(GameApi.Get<int>(Run(p), "RoundIndex"), Is.EqualTo(1));
            Assert.That(Round(p, run, 0, "duplicate"), Is.False);
            Assert.That(Round(p, run, 1, "r0"), Is.False);
            Assert.That(Round(p, run, 1, "r1"), Is.True);
            Assert.That(Round(p, run, 2, "r2"), Is.True);
            p = Open();
            Assert.That(Status(p), Is.EqualTo("Champion"));
            Assert.That(GameApi.Get<int>(p, "CompletedTournaments"), Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(p, "CareerWins"), Is.EqualTo(3));
            Assert.That(GameApi.Get<string[]>(Run(p), "MatchIds"), Is.EqualTo(new[]{"r0","r1","r2"}));
            int coins = Balance(p);
            Assert.That(Round(p, run, 2, "r2"), Is.False);
            Assert.That(Balance(p), Is.EqualTo(coins));
            int bonuses = 0;
            foreach (var entry in (Array)GameApi.Get(p, "Transactions"))
                if (GameApi.Get<string>(entry, "Type") == "Tournament reward")
                {
                    bonuses++;
                    Assert.That(GameApi.Get<int>(entry, "Amount"), Is.EqualTo(200));
                }
            Assert.That(bonuses, Is.EqualTo(1));
            Assert.That(GameApi.Get<bool>(Challenge(p, "cup_champion"), "Complete"), Is.True);
            Assert.That(Claim(p, "cup_champion"), Is.True);
            Assert.That(Balance(p), Is.EqualTo(coins + 200));
            p = Open();
            Assert.That(Claim(p, "cup_champion"), Is.False);
            Assert.That(Start(p, "elite_cup"), Is.True);
        }

        [Test]
        public void EliminationAbandonAndStaleRound_DoNotAdvanceNewRun()
        {
            object p = Open();
            Assert.That(Start(p), Is.True);
            string old = RunId(p);
            Assert.That(Round(p, old, 0, "loss", false), Is.True);
            p = Open();
            Assert.That(Status(p), Is.EqualTo("Eliminated"));
            Assert.That(GameApi.Get<int>(p, "CompletedTournaments"), Is.Zero);
            Assert.That(GameApi.Get<int>(p, "CareerLosses"), Is.EqualTo(1));
            Assert.That(Round(p, old, 1, "after"), Is.False);
            Assert.That(Start(p), Is.True);
            string current = RunId(p);
            Assert.That(current, Is.Not.EqualTo(old));
            Assert.That(Round(p, old, 0, "stale"), Is.False);
            Assert.That((bool)GameApi.Call(p, "AbandonTournament", current), Is.True);
            p = Open();
            Assert.That(Status(p), Is.EqualTo("Abandoned"));
            Assert.That(Round(p, current, 0, "late"), Is.False);
        }

        [Test]
        public void ConfiguredChallenge_UsesOfflineMetricAndClaimsOnce()
        {
            var custom = GameApi.Make("ChallengeDefinition", ("Id","custom"), ("Name","Custom"),
                ("Description","Complete two matches"), ("Metric",GameApi.Enum("ChallengeMetric","Matches")),
                ("Target",2), ("RewardCoins",7), ("RewardExperience",9));
            var definitions = Array.CreateInstance(GameApi.Type("ChallengeDefinition"), 1);
            definitions.SetValue(custom, 0);
            rules.GetType().GetField("Challenges").SetValue(rules, definitions);
            object p = Open();
            Assert.That(Claim(p,"custom"), Is.False);
            Assert.That(GameApi.Call(p, "RecordMatch", "online", true, 1f, false, GameApi.Enum("MatchMode","Online")), Is.False);
            Assert.That(GameApi.Call(p, "RecordMatch", "one", true, 1f, false, GameApi.Enum("MatchMode","SinglePlayer")), Is.True);
            Assert.That(GameApi.Get<int>(Challenge(p,"custom"), "Progress"), Is.EqualTo(1));
            Assert.That(Claim(p,"custom"), Is.False);
            Assert.That(GameApi.Call(p, "RecordMatch", "two", false, .5f, false, GameApi.Enum("MatchMode","Career")), Is.True);
            int coins = Balance(p), xp = GameApi.Get<int>(p,"Experience");
            p = Open();
            Assert.That(Claim(p,"custom"), Is.True);
            Assert.That(Balance(p), Is.EqualTo(coins + 7));
            Assert.That(GameApi.Get<int>(p,"Experience"), Is.EqualTo(xp + 9));
            p = Open();
            Assert.That(GameApi.Get<bool>(Challenge(p,"custom"), "Claimed"), Is.True);
            Assert.That(Claim(p,"custom"), Is.False);
        }

        [Test]
        public void ActiveTournament_RetainsDefinitionSnapshotAndRejectsInvalidDefinitions()
        {
            object p = Open();
            Assert.That(Start(p), Is.True);
            var definition = ((Array)GameApi.Get(p,"TournamentDefinitions")).GetValue(0);
            definition.GetType().GetField("RewardCoins").SetValue(definition, 987);
            var definitions = Array.CreateInstance(GameApi.Type("TournamentDefinition"), 1);
            definitions.SetValue(definition,0);
            rules.GetType().GetField("Tournaments").SetValue(rules, definitions);
            p = Open();
            Assert.That(GameApi.Get<int>(Run(p),"RewardCoins"), Is.EqualTo(200));
            Assert.That(GameApi.Get<int>(((Array)GameApi.Get(p,"TournamentDefinitions")).GetValue(0),"RewardCoins"), Is.EqualTo(987));
            definition.GetType().GetField("Rounds").SetValue(definition, Array.CreateInstance(GameApi.Type("TournamentRoundDefinition"), 2));
            Assert.That(((Array)GameApi.Get(p,"TournamentDefinitions")).Length, Is.Zero);
        }

        [Serializable] sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }

        [Test]
        public void VersionTwoMigration_PreservesLedgerInventoryAndSettings()
        {
            object p = Open();
            Assert.That(GameApi.Call(p,"Purchase","cosmetic",20), Is.True);
            int coins = Balance(p);
            var before = (Array)GameApi.Get(p,"Transactions");
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            envelope.Version = 2;
            envelope.Payload = envelope.Payload.Replace("\"Version\":3","\"Version\":2");
            using (var hash = SHA256.Create())
                envelope.Checksum = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p = Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"), Is.False);
            Assert.That(Balance(p), Is.EqualTo(coins));
            Assert.That(((Array)GameApi.Get(p,"Transactions")).Length, Is.EqualTo(before.Length));
            Assert.That(GameApi.Get<int>(GameApi.Get(p,"Settings"),"QualityLevel"), Is.EqualTo(-1));
            Assert.That(GameApi.Get<string>(p,"EquippedCosmetic"), Is.Empty);
            Assert.That(GameApi.Call(p,"EquipCosmetic","missing"), Is.False);
            Assert.That(GameApi.Call(p,"EquipCosmetic","cosmetic"), Is.True);
            Assert.That(GameApi.Get<string>(Open(),"EquippedCosmetic"), Is.EqualTo("cosmetic"));
            Assert.That(GameApi.Call(p,"EquipCosmetic",""), Is.True);
            Assert.That(GameApi.Get<string>(Open(),"EquippedCosmetic"), Is.Empty);
        }
    }
}
