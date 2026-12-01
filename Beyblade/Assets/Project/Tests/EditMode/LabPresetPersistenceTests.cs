using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class LabPresetPersistenceTests
    {
        string directory, path;
        ScriptableObject catalog, rules;
        static readonly string[] Fields = {
            "BladeA", "RatchetA", "TipA", "BladeB", "RatchetB", "TipB", "StadiumId",
            "DirectionA", "DirectionB", "RpmA", "RpmB", "QualityA", "QualityB",
            "TiltA", "TiltB", "AimA", "AimB", "Spawn"
        };

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeLab-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog)
            {
                foreach (string collection in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (Object entry in (Array)GameApi.Get(catalog, collection))
                        if (entry) Object.DestroyImmediate(entry);
                Object.DestroyImmediate(catalog);
            }
            if (rules) Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        object Read(object profile, int slot, ScriptableObject content = null) =>
            GameApi.Call(profile, "GetLabPreset", slot, content ?? catalog);
        bool Save(object profile, int slot, object preset) =>
            (bool)GameApi.Call(profile, "SaveLabPreset", slot, preset, catalog);
        static void Set(object preset, string field, object value) => preset.GetType().GetField(field).SetValue(preset, value);
        static object Preset(int spawn = 0) => GameApi.Make("LabPreset",
            ("BladeA", "blade_nova"), ("RatchetA", "ratchet_anchor"), ("TipA", "tip_ball"),
            ("BladeB", "blade_zephyr"), ("RatchetB", "ratchet_feather"), ("TipB", "tip_needle"),
            ("StadiumId", "bank"), ("DirectionA", GameApi.Enum("SpinDirection", "Left")),
            ("DirectionB", GameApi.Enum("SpinDirection", "Right")),
            ("RpmA", 650f), ("RpmB", 1250f), ("QualityA", 0f), ("QualityB", 1f),
            ("TiltA", 0f), ("TiltB", 25f), ("AimA", -45f), ("AimB", 45f), ("Spawn", spawn));

        static void EqualPreset(object actual, object expected)
        {
            Assert.That(actual, Is.Not.Null);
            foreach (string field in Fields)
                Assert.That(GameApi.Get(actual, field), Is.EqualTo(GameApi.Get(expected, field)), field);
        }

        static string EconomySnapshot(object profile)
        {
            // JSON for transaction/history/settings captures contents, not just counts.
            return string.Join("|", new[] { "Balance", "Experience", "Wins", "Losses", "CareerWins", "CareerLosses",
                "EquippedDirection", "EquippedCosmetic" }.Select(f => Convert.ToString(GameApi.Get(profile, f)))
                .Concat(new[] { "Inventory", "Achievements", "Equipped" }.Select(f =>
                    string.Join(",", GameApi.Get<string[]>(profile, f))))
                .Concat(new[] { "Transactions", "History" }.Select(f =>
                    string.Join(",", ((Array)GameApi.Get(profile, f)).Cast<object>().Select(x => JsonUtility.ToJson(x)))))
                .Concat(new[] { JsonUtility.ToJson(GameApi.Get(profile, "Settings")) }));
        }

        [Test]
        public void Slots_RoundTripIndependentlyAndDoNotRequireOwnership()
        {
            var profile = Open();
            string economy = EconomySnapshot(profile);
            Assert.That(GameApi.Call(profile, "Owns", "blade_nova"), Is.False);
            for (int i = 0; i < 3; i++) Assert.That(Read(profile, i), Is.Null);
            Assert.That(Save(profile, 2, Preset(2)), Is.True);
            profile = Open();
            Assert.That(Read(profile, 0), Is.Null);
            Assert.That(Read(profile, 1), Is.Null);
            EqualPreset(Read(profile, 2), Preset(2));

            Assert.That(Save(profile, 0, Preset(0)), Is.True);
            Assert.That(Save(profile, 1, Preset(1)), Is.True);
            profile = Open();
            for (int i = 0; i < 3; i++) EqualPreset(Read(profile, i), Preset(i));
            var replacement = Preset(1);
            Set(replacement, "StadiumId", "attack");
            Set(replacement, "RpmA", 1100f);
            Assert.That(Save(profile, 1, replacement), Is.True);
            profile = Open();
            EqualPreset(Read(profile, 0), Preset(0));
            EqualPreset(Read(profile, 1), replacement);
            EqualPreset(Read(profile, 2), Preset(2));
            Assert.That(EconomySnapshot(profile), Is.EqualTo(economy));
            Assert.That(GameApi.Call(profile, "Owns", "blade_nova"), Is.False);
        }

        [Test]
        public void SavedAndReturnedPresetsAreDetachedCopies()
        {
            var profile = Open();
            var original = Preset(2);
            Assert.That(Save(profile, 0, original), Is.True);
            Set(original, "BladeA", "blade_ember");
            Set(original, "RpmA", 1250f);
            var loaded = Read(profile, 0);
            EqualPreset(loaded, Preset(2));
            Set(loaded, "QualityB", .2f);
            Set(loaded, "TipB", "missing");
            EqualPreset(Read(profile, 0), Preset(2));
            EqualPreset(Read(Open(), 0), Preset(2));
        }

        [Test]
        public void Validation_RejectsInvalidFieldsAndSlotsWithoutDiskChanges()
        {
            var profile = Open();
            Assert.That(Save(profile, 1, Preset(1)), Is.True);
            string saved = File.ReadAllText(path);
            string economy = EconomySnapshot(profile);
            foreach (int slot in new[] { -1, 3, int.MinValue, int.MaxValue })
            {
                Assert.That(Read(profile, slot), Is.Null);
                Assert.That(Save(profile, slot, Preset()), Is.False);
            }
            // GameApi.Call cannot infer an argument type from null.
            var save = profile.GetType().GetMethod("SaveLabPreset");
            Assert.That(save.Invoke(profile, new object[] { 1, null, catalog }), Is.False);
            Assert.That(save.Invoke(profile, new object[] { 1, Preset(), null }), Is.False);
            Assert.That(profile.GetType().GetMethod("GetLabPreset").Invoke(profile, new object[] { 1, null }), Is.Null);

            foreach (var invalid in new (string field, object value)[] {
                ("BladeA", "ratchet_anchor"), ("RatchetB", "tip_needle"), ("TipA", "blade_ember"),
                ("BladeB", "missing"), ("StadiumId", "BANK"), ("TipB", " tip_needle"),
                ("DirectionA", Enum.ToObject(GameApi.Type("SpinDirection"), 0)),
                ("DirectionB", Enum.ToObject(GameApi.Type("SpinDirection"), 2)),
                ("RpmA", float.NaN), ("RpmB", float.PositiveInfinity), ("RpmA", 649f), ("RpmB", 1251f),
                ("QualityA", -0.01f), ("QualityB", 1.01f), ("QualityA", float.NegativeInfinity),
                ("TiltA", -1f), ("TiltB", 26f), ("AimA", -46f), ("AimB", 46f), ("AimB", float.NaN),
                ("Spawn", -1), ("Spawn", 3)
            })
            {
                var preset = Preset();
                Set(preset, invalid.field, invalid.value);
                Assert.That(Save(profile, 1, preset), Is.False, invalid.field);
                Assert.That(GameApi.Get<string>(profile, "LastError"), Is.Not.Empty);
                EqualPreset(Read(profile, 1), Preset(1));
            }
            Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
            Assert.That(EconomySnapshot(profile), Is.EqualTo(economy));
        }

        [Test]
        public void RemovedOrWrongKindCatalogEntryInvalidatesReadWithoutChangingProfile()
        {
            var profile = Open();
            Assert.That(Save(profile, 0, Preset()), Is.True);
            var part = ((Array)GameApi.Get(catalog, "Parts")).Cast<object>()
                .Single(p => GameApi.Get<string>(p, "Id") == "blade_nova");
            string saved = File.ReadAllText(path);
            Set(part, "Kind", GameApi.Enum("PartKind", "Tip"));
            Assert.That(Read(profile, 0), Is.Null);
            Assert.That(Save(profile, 1, Preset()), Is.False);
            Set(part, "Kind", GameApi.Enum("PartKind", "Blade"));
            Set(part, "Id", "removed-nova");
            Assert.That(Read(Open(), 0), Is.Null);
            Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
            Set(part, "Id", "blade_nova");
            EqualPreset(Read(Open(), 0), Preset());
        }

        [Serializable] sealed class Envelope { public int Version; public string Payload, Checksum; }

        static string Checksum(string payload)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "");
        }

        [Test]
        public void LegacySchema3WithoutPresetFieldPreservesProgress()
        {
            var profile = Open();
            Assert.That(GameApi.Call(profile, "Purchase", "legacy-purchase", 10), Is.True);
            Assert.That(Save(profile, 2, Preset(2)), Is.True);
            string economy = EconomySnapshot(profile);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            Assert.That(envelope.Version, Is.EqualTo(3));
            Assert.That(envelope.Payload, Does.Contain("\"LabPresets\""));
            // The field is an array of flat serializable preset objects, with no nested arrays.
            envelope.Payload = Regex.Replace(envelope.Payload, ",\"LabPresets\"\\s*:\\s*\\[[^\\]]*\\]", "");
            Assert.That(envelope.Payload, Does.Not.Contain("\"LabPresets\""));
            envelope.Checksum = Checksum(envelope.Payload);
            File.WriteAllText(path, JsonUtility.ToJson(envelope));

            profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            Assert.That(GameApi.Get<bool>(profile, "RecoveredFromBackup"), Is.False);
            for (int i = 0; i < 3; i++) Assert.That(Read(profile, i), Is.Null);
            Assert.That(EconomySnapshot(profile), Is.EqualTo(economy));
            Assert.That(Save(profile, 1, Preset(1)), Is.True);
            profile = Open();
            EqualPreset(Read(profile, 1), Preset(1));
            Assert.That(Read(profile, 0), Is.Null);
            Assert.That(Read(profile, 2), Is.Null);
            Assert.That(EconomySnapshot(profile), Is.EqualTo(economy));
            Assert.That(JsonUtility.FromJson<Envelope>(File.ReadAllText(path)).Version, Is.EqualTo(3));
        }

        [Test]
        public void InvalidStoredPresetIsIgnoredAndCanBeReplacedWithoutResettingProfile()
        {
            var profile = Open();
            Assert.That(Save(profile, 0, Preset(0)), Is.True);
            Assert.That(Save(profile, 2, Preset(2)), Is.True);
            string economy = EconomySnapshot(profile);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            // Change one persisted slot's launch value while retaining a valid envelope.
            // Replace only the first occurrence, leaving slot 2 intact.
            var regex = new Regex("\"RpmA\"\\s*:\\s*650(?:\\.0+)?(?=,)");
            string invalid = regex.Replace(envelope.Payload, "\"RpmA\":9999", 1);
            Assert.That(invalid, Is.Not.EqualTo(envelope.Payload));
            envelope.Payload = invalid;
            envelope.Checksum = Checksum(invalid);
            File.WriteAllText(path, JsonUtility.ToJson(envelope));

            profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            Assert.That(GameApi.Get<bool>(profile, "RecoveredFromBackup"), Is.False);
            Assert.That(Read(profile, 0), Is.Null);
            EqualPreset(Read(profile, 2), Preset(2));
            Assert.That(Save(profile, 0, Preset(1)), Is.True);
            profile = Open();
            EqualPreset(Read(profile, 0), Preset(1));
            EqualPreset(Read(profile, 2), Preset(2));
            Assert.That(EconomySnapshot(profile), Is.EqualTo(economy));
        }

        [Test]
        public void TransactionsReloadLatestProfileAndRetainOtherSlots()
        {
            var first = Open();
            Assert.That(Save(first, 0, Preset(0)), Is.True);
            var second = Open();
            Assert.That(Save(first, 1, Preset(1)), Is.True);
            Assert.That(GameApi.Call(first, "Purchase", "unrelated-purchase", 10), Is.True);
            string economy = EconomySnapshot(first);
            Assert.That(Save(second, 2, Preset(2)), Is.True);
            var reloaded = Open();
            for (int i = 0; i < 3; i++) EqualPreset(Read(reloaded, i), Preset(i));
            Assert.That(EconomySnapshot(reloaded), Is.EqualTo(economy));
        }

        [Test]
        public void ReadOnlyProfileRefusesPresetWriteAndPreservesExistingFile()
        {
            File.WriteAllText(path, "{\"Version\":999,\"Payload\":\"future\",\"Checksum\":\"future\"}");
            var profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.True);
            string before = File.ReadAllText(path);
            Assert.That(Save(profile, 0, Preset()), Is.False);
            Assert.That(Read(profile, 0), Is.Null);
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));
            Assert.That(File.Exists(path + ".bak"), Is.False);
        }
    }
}
