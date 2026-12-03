using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class IndexedPersistenceRecoveryTests
    {
        const string Historical = "Documentation/QA/Evidence/Windows9PrestigeRefined/IsolatedOfflineData";
        const string OldReplay = "f900d66a962741038cba48b1fd339d5e";
        const string MatchId = "indexed-recovery-integration";
        const string StadiumId = "standard";
        const float Quality = .99f;
        string directory, path, replays;
        object catalog, rules;

        [Serializable]
        sealed class Envelope { public int Version; public string Payload, Checksum; }

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "IndexedPersistenceRecovery-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            replays = Path.Combine(directory, "Replays");
            Directory.CreateDirectory(replays);
            catalog = Resources.Load("CombatCatalog", GameApi.Type("CombatCatalog"));
            rules = Resources.Load("RewardRules", GameApi.Type("RewardRules"));
            Assert.That(catalog, Is.Not.Null);
            Assert.That(rules, Is.Not.Null);
        }

        [TearDown]
        public void Cleanup()
        {
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        static int I(object value, string field) => GameApi.Get<int>(value, field);
        static string S(object value, string field) => GameApi.Get<string>(value, field);
        static object[] Items(object value, string field) => ((Array)GameApi.Get(value, field)).Cast<object>().ToArray();
        static string[] JsonRows(object value, string field) => Items(value, field).Select(x => JsonUtility.ToJson(x)).ToArray();
        object Open() => GameApi.New("ProfileService", path, rules);
        object Library() => GameApi.New("ReplayLibrary", replays, catalog);
        static object Career => GameApi.Enum("MatchMode", "Career");
        static string Hash(string payload)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "");
        }

        static Envelope ReadEnvelope(string file)
        {
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(file));
            Assert.That(envelope, Is.Not.Null, file);
            Assert.That(envelope.Checksum, Is.EqualTo(Hash(envelope.Payload)), file);
            return envelope;
        }

        static object LoadReplay(object library, string id)
        {
            object[] args = { id, null };
            Assert.That(library.GetType().GetMethod("TryLoad").Invoke(library, args), Is.True,
                S(library, "LastError"));
            return args[1];
        }

        static object Measured(object replay)
        {
            object[] args = { null };
            Assert.That(replay.GetType().GetMethod("TryGetMeasuredReport").Invoke(replay, args), Is.True);
            return args[0];
        }

        object Part(string id) => Items(catalog, "Parts").Single(p => S(p, "Id") == id);

        object PlayAndArchive(object profile, int count)
        {
            var specs = Array.CreateInstance(GameApi.Type("TopSpec"), count);
            var launches = Array.CreateInstance(GameApi.Type("LaunchSignature"), count);
            var configs = Array.CreateInstance(GameApi.Type("ReplayTopConfiguration"), count);
            var stadium = GameApi.Get(Items(catalog, "Stadiums").Single(s => S(s, "Id") == StadiumId), "Spec");
            var ai = GameApi.Type("OpponentAI");
            var difficulty = GameApi.Enum("Difficulty", "Normal");
            string[] blades = { "blade_ember", "blade_aegis", "blade_zephyr" };
            string[] tips = { "tip_flat", "tip_ball", "tip_needle" };
            for (int slot = 0; slot < count; slot++)
            {
                var parts = slot == 0 ? GameApi.Get<string[]>(profile, "Equipped") :
                    new[] { blades[slot % blades.Length], "ratchet_standard", tips[(slot - 1) % tips.Length] };
                var spin = slot == 0 ? GameApi.Get(profile, "EquippedDirection") :
                    GameApi.Enum("SpinDirection", slot % 2 == 0 ? "Left" : "Right");
                specs.SetValue(GameApi.Call(catalog, "Assemble", Part(parts[0]), Part(parts[1]), Part(parts[2]), spin), slot);
                configs.SetValue(GameApi.Make("ReplayTopConfiguration", ("BladeId", parts[0]),
                    ("RatchetId", parts[1]), ("TipId", parts[2]), ("Direction", spin)), slot);
            }
            launches.SetValue(GameApi.Make("LaunchSignature", ("Rpm", GameApi.Call(GameApi.Type("BattleTuning"),
                "LaunchRpm", specs.GetValue(0), Quality)), ("Quality", Quality), ("Angle", 8f), ("Aim", 0f),
                ("Direction", GameApi.Get(profile, "EquippedDirection"))), 0);
            for (int slot = 1; slot < count; slot++)
                launches.SetValue(GameApi.Call(ai, "ChooseLaunch", specs.GetValue(slot), specs.GetValue((slot + 1) % count), stadium, difficulty), slot);
            var match = GameApi.New("BattleMatch", specs, stadium, launches);
            for (int slot = 0; slot < count; slot++)
                GameApi.Call(match, "SetSlotPolicy", slot, GameApi.Call(ai, "CreateMultiPolicy", slot, stadium, difficulty),
                    GameApi.Call(ai, "DecisionIntervalTicks", difficulty));
            GameApi.Step(match, GameApi.Get<float>(match, "TimeoutSeconds") + .1f);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            var report = GameApi.Get(match, "Report");
            Assert.That(I(report, "Count"), Is.EqualTo(count));
            Assert.That(I(report, "Winner"), Is.InRange(-1, count - 1));
            Assert.That(I(report, "TopContacts"), Is.GreaterThan(0), "A real contact-bearing match is required.");
            var replay = GameApi.Get(match, "Replay");
            var library = Library();
            Assert.That(GameApi.Call(library, "SaveLocalIndexed", MatchId, Career, StadiumId, configs, replay, launches, ""),
                Is.True, S(library, "LastError"));
            TestContext.WriteLine($"INDEXED_RECOVERY count={count} winner={I(report, "Winner")} seconds={GameApi.Get<float>(report, "Duration"):F3} contacts={I(report, "TopContacts")} placement={GameApi.Call(report, "GetPlacement", 0)} KO={GameApi.Call(report, "GetKnockouts", 0)}");
            return report;
        }

        static bool Record(object profile, string id, object report) =>
            (bool)GameApi.Call(profile, "RecordMatch", id, Quality, Career, report, StadiumId);

        static void VerifyLedger(object profile)
        {
            var ledger = Items(profile, "Transactions");
            Assert.That(ledger.Select(x => S(x, "Id")).Distinct().Count(), Is.EqualTo(ledger.Length));
            int running = 0;
            foreach (var entry in ledger)
            {
                Assert.That(I(entry, "PreviousBalance"), Is.EqualTo(running));
                running += I(entry, "Amount");
                Assert.That(I(entry, "NewBalance"), Is.EqualTo(running));
                Assert.That(running, Is.GreaterThanOrEqualTo(0));
            }
            Assert.That(running, Is.EqualTo(I(profile, "Balance")));
        }

        [TestCase(4, false)]
        [TestCase(8, true)]
        public void HistoricalProfileAndReplaySurviveRealIndexedProgressionAndBackupRecovery(int count, bool semanticCorruption)
        {
            string historicalProfile = Path.Combine(Historical, "profile.json");
            string historicalReplay = Path.Combine(Historical, "Replays", "replay-" + OldReplay + ".json");
            byte[] originalProfile = File.ReadAllBytes(historicalProfile), originalReplay = File.ReadAllBytes(historicalReplay);
            string copiedReplay = Path.Combine(replays, Path.GetFileName(historicalReplay));
            File.Copy(historicalProfile, path);
            File.Copy(historicalReplay, copiedReplay);
            var profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            Assert.That(GameApi.Get<bool>(profile, "RecoveredFromBackup"), Is.False);
            Assert.That(I(profile, "Balance"), Is.EqualTo(8635));
            Assert.That(I(profile, "Experience"), Is.EqualTo(6383));
            Assert.That(Items(profile, "History").Length, Is.EqualTo(26));
            Assert.That(Items(profile, "Transactions").Length, Is.EqualTo(64));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(originalProfile));
            string[] oldRows = JsonRows(profile, "History"), oldLedger = JsonRows(profile, "Transactions");
            string[] inventory = GameApi.Get<string[]>(profile, "Inventory"), equipped = GameApi.Get<string[]>(profile, "Equipped");
            string cup = JsonUtility.ToJson(GameApi.Get(profile, "ActiveTournament"));
            string settings = JsonUtility.ToJson(GameApi.Get(profile, "Settings"));
            string[] lab = Enumerable.Range(0, 3).Select(i =>
            {
                var preset = GameApi.Call(profile, "GetLabPreset", i, catalog);
                Assert.That(preset, Is.Not.Null, "Retained historical lab slot " + i);
                Assert.That(GameApi.Get<float>(preset, "RpmA"), Is.EqualTo(1050f + i * 50f));
                return JsonUtility.ToJson(preset);
            }).ToArray();
            var oldSaved = LoadReplay(Library(), OldReplay);
            var oldMetadata = GameApi.Get(oldSaved, "Metadata");
            Assert.That(I(oldMetadata, "CompetitorCount"), Is.EqualTo(2));
            Assert.That(GameApi.Get<float>(GameApi.Get(oldMetadata, "LaunchA"), "Rpm"), Is.EqualTo(1242.5853f).Within(.01f));
            var oldReport = Measured(GameApi.Get(oldSaved, "Replay"));

            var report = PlayAndArchive(profile, count);
            Assert.That(Record(profile, MatchId, report), Is.True, S(profile, "LastError"));
            Assert.That(Record(profile, MatchId, report), Is.False);
            Assert.That(JsonRows(profile, "History").Take(oldRows.Length), Is.EqualTo(oldRows));
            Assert.That(JsonRows(profile, "Transactions").Take(oldLedger.Length), Is.EqualTo(oldLedger));
            // A second atomic save places the committed match in the last-good backup.
            Assert.That(GameApi.Call(profile, "TrySave"), Is.True, S(profile, "LastError"));
            string backup = path + ".bak";
            byte[] backupBytes = File.ReadAllBytes(backup);
            var good = ReadEnvelope(backup);
            var dataType = GameApi.Type("ProfileData");
            object expected = JsonUtility.FromJson(good.Payload, dataType);
            int expectedRevision = I(expected, "Revision");
            int balance = I(profile, "Balance"), xp = I(profile, "Experience");

            var damaged = ReadEnvelope(path);
            if (semanticCorruption)
            {
                var data = JsonUtility.FromJson(damaged.Payload, dataType);
                var row = ((IList)GameApi.Get(data, "History")).Cast<object>().Single(x => S(x, "MatchId") == MatchId);
                row.GetType().GetField("Placement").SetValue(row, count + 1);
                damaged.Payload = JsonUtility.ToJson(data);
                damaged.Checksum = Hash(damaged.Payload);
            }
            else damaged.Checksum = "invalid-checksum";
            File.WriteAllText(path, JsonUtility.ToJson(damaged));
            byte[] damagedBytes = File.ReadAllBytes(path);

            profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "RecoveredFromBackup"), Is.True);
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            Assert.That(I(profile, "Balance"), Is.EqualTo(balance));
            Assert.That(I(profile, "Experience"), Is.EqualTo(xp));
            var committed = Items(profile, "History").Single(x => S(x, "MatchId") == MatchId);
            int placement = (int)GameApi.Call(report, "GetPlacement", 0);
            Assert.That(I(committed, "CompetitorCount"), Is.EqualTo(count));
            Assert.That(I(committed, "Placement"), Is.EqualTo(I(report, "Winner") < 0 && placement == 1 ? 0 : placement));
            Assert.That(I(committed, "Knockouts"), Is.EqualTo(GameApi.Call(report, "GetKnockouts", 0)));
            Assert.That(Items(profile, "Transactions").Count(x => S(x, "Type") == "Match reward" && S(x, "Reason") == MatchId), Is.EqualTo(1));
            Assert.That(GameApi.Get<string[]>(profile, "Inventory"), Is.EqualTo(inventory));
            Assert.That(GameApi.Get<string[]>(profile, "Equipped"), Is.EqualTo(equipped));
            Assert.That(JsonUtility.ToJson(GameApi.Get(profile, "Settings")), Is.EqualTo(settings));
            Assert.That(JsonUtility.ToJson(GameApi.Get(profile, "ActiveTournament")), Is.EqualTo(cup));
            Assert.That(Enumerable.Range(0, 3).Select(i => JsonUtility.ToJson(GameApi.Call(profile, "GetLabPreset", i, catalog))), Is.EqualTo(lab));
            VerifyLedger(profile);
            Assert.That(Record(profile, MatchId, report), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(damagedBytes));
            Assert.That(File.ReadAllBytes(backup), Is.EqualTo(backupBytes));
            Assert.That(GameApi.Call(profile, "TrySave"), Is.True, S(profile, "LastError"));
            Assert.That(File.ReadAllBytes(backup), Is.EqualTo(backupBytes), "Healing must not replace the good backup with the corrupt primary.");
            var healed = ReadEnvelope(path);
            Assert.That(healed.Version, Is.EqualTo(3));
            expected.GetType().GetField("Revision").SetValue(expected, expectedRevision + 1);
            Assert.That(healed.Payload, Is.EqualTo(JsonUtility.ToJson(expected)), "Every persisted field except revision must survive healing.");
            profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "RecoveredFromBackup"), Is.False);
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            byte[] healedBytes = File.ReadAllBytes(path);
            Assert.That(Record(profile, MatchId, report), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(healedBytes));
            VerifyLedger(profile);

            var library = Library();
            var saved = LoadReplay(library, MatchId);
            Assert.That(I(GameApi.Get(saved, "Metadata"), "CompetitorCount"), Is.EqualTo(count));
            Assert.That(Measured(GameApi.Get(saved, "Replay")).Equals(report), Is.True);
            Assert.That(ReadEnvelope(Path.Combine(replays, "replay-" + MatchId + ".json")).Version, Is.EqualTo(4));
            Assert.That(Measured(GameApi.Get(LoadReplay(library, OldReplay), "Replay")).Equals(oldReport), Is.True);
            Assert.That(File.ReadAllBytes(copiedReplay), Is.EqualTo(originalReplay));
            Assert.That(File.ReadAllBytes(historicalProfile), Is.EqualTo(originalProfile));
            Assert.That(File.ReadAllBytes(historicalReplay), Is.EqualTo(originalReplay));
        }
    }
}
