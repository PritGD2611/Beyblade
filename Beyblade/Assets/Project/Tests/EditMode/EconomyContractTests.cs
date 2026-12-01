using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class EconomyContractTests
    {
        string directory;
        string path;
        ScriptableObject rules;

        [SetUp]
        public void CreateIsolatedProfile()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules != null) UnityEngine.Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static int Balance(object profile) => GameApi.Get<int>(profile, "Balance");
        static bool Purchase(object profile, string id, int cost) =>
            (bool)GameApi.Call(profile, "Purchase", id, cost);
        static bool Owns(object profile, string id) => (bool)GameApi.Call(profile, "Owns", id);
        static bool Record(object profile, string id, bool win, float quality, bool burst, string mode) =>
            (bool)GameApi.Call(profile, "RecordMatch", id, win, quality, burst, GameApi.Enum("MatchMode", mode));

        [Test]
        public void Purchase_RejectsInvalidAndDuplicateTransactionsAndSurvivesReload()
        {
            object profile = Open();
            int initial = Balance(profile);
            Assert.That(initial, Is.GreaterThan(10));
            Assert.That(Purchase(profile, "expensive", initial + 1), Is.False);
            Assert.That(Purchase(profile, "invalid", -1), Is.False);
            Assert.That(Balance(profile), Is.EqualTo(initial));
            Assert.That(Purchase(profile, "paid-part", 10), Is.True);
            Assert.That(Owns(profile, "paid-part"), Is.True);
            Assert.That(Purchase(profile, "paid-part", 10), Is.False);
            Assert.That(Balance(profile), Is.EqualTo(initial - 10));
            object reloaded = Open();
            Assert.That(Balance(reloaded), Is.EqualTo(initial - 10));
            Assert.That(Owns(reloaded, "paid-part"), Is.True);
            Assert.That(Owns(reloaded, "expensive"), Is.False);
        }

        [Test]
        public void Rewards_AreIdempotentAcrossReloadAndExcludeOnlineAndPractice()
        {
            object profile = Open();
            int initial = Balance(profile);
            Assert.That(Record(profile, "online", true, 1f, true, "Online"), Is.False);
            Assert.That(Record(profile, "practice", true, 1f, true, "Practice"), Is.False);
            Assert.That(Record(profile, "nan", true, float.NaN, true, "SinglePlayer"), Is.False);
            Assert.That(Balance(profile), Is.EqualTo(initial));
            Assert.That(Record(profile, "career-1", true, 1f, true, "Career"), Is.True);
            int earned = Balance(profile);
            Assert.That(earned, Is.GreaterThan(initial));
            Assert.That(GameApi.Get<int>(profile, "Experience"), Is.GreaterThan(0));
            Assert.That(GameApi.Get<int>(profile, "CareerWins"), Is.EqualTo(1));
            profile = Open();
            Assert.That(Record(profile, "career-1", true, 1f, true, "Career"), Is.False);
            Assert.That(Balance(profile), Is.EqualTo(earned));
            Assert.That(GameApi.Get<int>(profile, "Wins"), Is.EqualTo(1));
            Assert.That(((Array)GameApi.Get(profile, "History")).Length, Is.EqualTo(1));
        }

        [Test]
        public void LedgerAndAchievements_ArePersistentAndIdempotent()
        {
            object profile = Open();
            Assert.That(Purchase(profile, "paid-part", 20), Is.True);
            Assert.That(Record(profile, "victory", true, 1f, false, "Career"), Is.True);
            profile = Open();
            var achievements = GameApi.Get<string[]>(profile, "Achievements");
            Assert.That(achievements, Does.Contain("First victory"));
            Assert.That(achievements, Does.Contain("Perfect launch"));
            var ledger = (Array)GameApi.Get(profile, "Transactions");
            Assert.That(ledger.Length, Is.EqualTo(5));
            int balance = Balance(profile);
            Assert.That(Record(profile, "victory", true, 1f, false, "Career"), Is.False);
            Assert.That(Balance(profile), Is.EqualTo(balance));
            Assert.That(((Array)GameApi.Get(profile, "Transactions")).Length, Is.EqualTo(5));
        }

        [Test]
        public void EquippedConfiguration_RequiresOwnershipAndSurvivesReload()
        {
            object profile = Open();
            var left = GameApi.Enum("SpinDirection", "Left");
            Assert.That(GameApi.Call(profile, "Equip", "missing", "ratchet_standard", "tip_ball", left), Is.False);
            Assert.That(GameApi.Call(profile, "Equip", "blade_aegis", "ratchet_standard", "tip_ball", left), Is.True);
            profile = Open();
            Assert.That(GameApi.Get<string[]>(profile, "Equipped"), Is.EqualTo(new[]{"blade_aegis","ratchet_standard","tip_ball"}));
            Assert.That(GameApi.Get(profile, "EquippedDirection").ToString(), Is.EqualTo("Left"));
        }

        [Test]
        public void MultipleInstances_DoNotOverwriteCommittedProgress()
        {
            object first = Open(), second = Open();
            int initial = Balance(first);
            Assert.That(Purchase(first, "first", 10), Is.True);
            Assert.That(Purchase(second, "second", 20), Is.True);
            object saved = Open();
            Assert.That(Balance(saved), Is.EqualTo(initial - 30));
            Assert.That(Owns(saved, "first"), Is.True);
            Assert.That(Owns(saved, "second"), Is.True);
        }

        [Test]
        public void CorruptPrimary_RecoversBackupAndPreservesPriorPurchase()
        {
            object profile = Open();
            int initial = Balance(profile);
            Assert.That(Purchase(profile, "first", 10), Is.True);
            Assert.That(Purchase(profile, "second", 20), Is.True);
            Assert.That(File.Exists(path + ".bak"), Is.True);
            File.WriteAllText(path, "{\"Version\":1,\"Payload\":\"corrupt\",\"Checksum\":\"wrong\"}");
            object recovered = Open();
            Assert.That(GameApi.Get<bool>(recovered, "RecoveredFromBackup"), Is.True);
            Assert.That(Balance(recovered), Is.EqualTo(initial - 10));
            Assert.That(Owns(recovered, "first"), Is.True);
            Assert.That(Owns(recovered, "second"), Is.False);
            Assert.That(Purchase(recovered, "third", 5), Is.True);
            Assert.That(Owns(Open(), "third"), Is.True);
        }
    }
}
