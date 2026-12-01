using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class SeventhLabPresetContractTests
    {
        string directory, path;
        ScriptableObject catalog, rules;
        Array originalParts, originalStadiums;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeLab7-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            originalParts = (Array)GameApi.Get(catalog, "Parts");
            originalStadiums = (Array)GameApi.Get(catalog, "Stadiums");
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog)
            {
                foreach (var collection in new[] { originalParts, originalStadiums, (Array)GameApi.Get(catalog, "Cosmetics") })
                    if (collection != null)
                        foreach (Object item in collection)
                            if (item) Object.DestroyImmediate(item);
                Object.DestroyImmediate(catalog);
            }
            if (rules) Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static void Set(object target, string field, object value) => target.GetType().GetField(field).SetValue(target, value);
        object Read(object profile, int slot) => GameApi.Call(profile, "GetLabPreset", slot, catalog);
        bool Save(object profile, int slot, object preset) => (bool)GameApi.Call(profile, "SaveLabPreset", slot, preset, catalog);
        static object Preset(int slot) => GameApi.Make("LabPreset",
            ("BladeA", "blade_nova"), ("RatchetA", "ratchet_anchor"), ("TipA", "tip_ball"),
            ("BladeB", "blade_zephyr"), ("RatchetB", "ratchet_feather"), ("TipB", "tip_needle"),
            ("StadiumId", "bank"), ("DirectionA", GameApi.Enum("SpinDirection", "Left")),
            ("DirectionB", GameApi.Enum("SpinDirection", "Right")),
            ("RpmA", 750f + 100f * slot), ("RpmB", 1250f), ("QualityA", .5f), ("QualityB", 1f),
            ("TiltA", 0f), ("TiltB", 25f), ("AimA", -45f), ("AimB", 45f), ("Spawn", slot));

        static Array Prepend(Array original, object value)
        {
            var expanded = Array.CreateInstance(original.GetType().GetElementType(), original.Length + 1);
            expanded.SetValue(value, 0);
            Array.Copy(original, 0, expanded, 1, original.Length);
            return expanded;
        }

        [Test]
        public void AmbiguousCatalogIdsCannotLoadOrOverwriteValidSlots()
        {
            var profile = Open();
            Assert.That(Save(profile, 0, Preset(0)), Is.True);
            Assert.That(Save(profile, 2, Preset(2)), Is.True);
            string before = File.ReadAllText(path);
            var part = originalParts.Cast<object>().Single(p => GameApi.Get<string>(p, "Id") == "blade_nova");
            var stadium = originalStadiums.Cast<object>().Single(s => GameApi.Get<string>(s, "Id") == "bank");

            Set(catalog, "Parts", Prepend(originalParts, part));
            Assert.That(Read(profile, 0), Is.Null);
            Assert.That(Save(profile, 0, Preset(1)), Is.False);
            Set(catalog, "Parts", originalParts);
            Set(catalog, "Stadiums", Prepend(originalStadiums, stadium));
            Assert.That(Read(profile, 2), Is.Null);
            Assert.That(Save(profile, 2, Preset(1)), Is.False);
            Set(catalog, "Stadiums", originalStadiums);

            // Missing unrelated catalog entries do not invalidate known unique IDs.
            Set(catalog, "Parts", Prepend(originalParts, null));
            Set(catalog, "Stadiums", Prepend(originalStadiums, null));
            Assert.That(Read(profile, 0), Is.Not.Null);
            Assert.That(Read(profile, 2), Is.Not.Null);
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));
            Assert.That(GameApi.Get<int>(Read(Open(), 2), "Spawn"), Is.EqualTo(2));
        }

        [Test]
        public void RepeatPresetSavesAndProgressionTransactionsPreserveAllSlotsAndRewards()
        {
            var profile = Open();
            for (int i = 0; i < 3; i++) Assert.That(Save(profile, i, Preset(i)), Is.True);
            var stale = Open();
            // Use ordinary profile progression, not a real-match verification claim.
            Assert.That(GameApi.Call(profile, "RecordMatch", "repeat-reward", true, .95f, false,
                GameApi.Enum("MatchMode", "Career")), Is.True);
            int balance = GameApi.Get<int>(profile, "Balance"), experience = GameApi.Get<int>(profile, "Experience");
            int transactions = ((Array)GameApi.Get(profile, "Transactions")).Length;
            for (int i = 0; i < 3; i++) Assert.That(Save(stale, 1, Preset(1)), Is.True);
            Assert.That(GameApi.Call(stale, "RecordMatch", "repeat-reward", true, .95f, false,
                GameApi.Enum("MatchMode", "Career")), Is.False);
            var reloaded = Open();
            Assert.That(GameApi.Get<int>(reloaded, "Balance"), Is.EqualTo(balance));
            Assert.That(GameApi.Get<int>(reloaded, "Experience"), Is.EqualTo(experience));
            Assert.That(((Array)GameApi.Get(reloaded, "Transactions")).Length, Is.EqualTo(transactions));
            Assert.That(GameApi.Get<int>(reloaded, "CareerWins"), Is.EqualTo(1));
            for (int i = 0; i < 3; i++)
            {
                object preset = Read(reloaded, i);
                Assert.That(preset, Is.Not.Null);
                Assert.That(GameApi.Get<int>(preset, "Spawn"), Is.EqualTo(i));
                Assert.That(GameApi.Get<float>(preset, "RpmA"), Is.EqualTo(750f + 100f * i));
            }
        }
    }
}
