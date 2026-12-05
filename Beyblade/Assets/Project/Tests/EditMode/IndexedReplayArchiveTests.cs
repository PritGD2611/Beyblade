using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class IndexedReplayArchiveTests
    {
        private string directory;
        private ScriptableObject catalog;
        private object library;

        [Serializable]
        private sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "IndexedReplay-" + Guid.NewGuid().ToString("N"));
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            library = GameApi.New("ReplayLibrary", directory, catalog);
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog != null)
            {
                foreach (string name in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (UnityEngine.Object item in (Array)GameApi.Get(catalog, name))
                        if (item != null) UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        static Array Slots(string type, int count, Func<int, object> make)
        {
            var array = Array.CreateInstance(GameApi.Type(type), count);
            for (int i = 0; i < count; i++) array.SetValue(make(i), i);
            return array;
        }
        static void Set(object obj, string field, object value) =>
            obj.GetType().GetField(field).SetValue(obj, value);
        static object Report(object replay)
        {
            object[] args = { null };
            Assert.That(replay.GetType().GetMethod("TryGetMeasuredReport").Invoke(replay, args), Is.True);
            return args[0];
        }
        static float Float(object obj, string field) => GameApi.Get<float>(obj, field);
        static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }

        private object SaveMatch(int count, bool online, string id)
        {
            var specs = Slots("TopSpec", count, i => GameApi.Top());
            var launches = Slots("LaunchSignature", count, i => GameApi.Launch(6800f + i * 100f, 0f));
            var configurations = Slots("ReplayTopConfiguration", count, i =>
                GameApi.Make("ReplayTopConfiguration", ("BladeId", i % 2 == 0 ? "blade_ember" : "blade_aegis"),
                    ("RatchetId", "ratchet_standard"), ("TipId", "tip_ball"),
                    ("Direction", GameApi.Enum("SpinDirection", "Right"))));
            var match = GameApi.New("BattleMatch", specs, GameApi.Stadium(), launches);
            GameApi.Step(match, .125f);
            for (int i = 0; i < count - 1; i++) GameApi.Call(match, "Disconnect", i);
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(count - 1));
            var replay = GameApi.Get(match, "Replay");
            bool saved = online
                ? (bool)GameApi.Call(library, "SaveAuthoritativeOnlineIndexed", id, "standard", configurations, match)
                : (bool)GameApi.Call(library, "SaveLocalIndexed", id, GameApi.Enum("MatchMode", "Career"),
                    "standard", configurations, replay, launches, "");
            Assert.That(saved, Is.True, GameApi.Get<string>(library, "LastError"));
            return replay;
        }

        private bool Load(string id, out object saved)
        {
            object[] args = { id, null };
            bool result = (bool)library.GetType().GetMethod("TryLoad").Invoke(library, args);
            saved = args[1];
            return result;
        }

        [TestCase(4, false)]
        [TestCase(8, false)]
        [TestCase(4, true)]
        [TestCase(8, true)]
        public void IndexedArchiveRoundTripsEverySlotAndIsolatedCopies(int count, bool online)
        {
            object original = SaveMatch(count, online, "indexed");
            library = GameApi.New("ReplayLibrary", directory, catalog);
            Assert.That(Load("indexed", out var saved), Is.True, GameApi.Get<string>(library, "LastError"));
            var metadata = GameApi.Get(saved, "Metadata");
            var restored = GameApi.Get(saved, "Replay");
            Assert.That(GameApi.Get<int>(metadata, "Winner"), Is.EqualTo(count - 1));
            Assert.That(GameApi.Get<int>(metadata, "CompetitorCount"), Is.EqualTo(count));
            Assert.That(GameApi.Get<bool>(metadata, "HostAuthoritative"), Is.EqualTo(online));
            Assert.That(GameApi.Get<int>(restored, "CompetitorCount"), Is.EqualTo(count));
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(Path.Combine(directory, "replay-indexed.json")));
            Assert.That(envelope.Version, Is.EqualTo(4));
            var originalFrames = (Array)GameApi.Call(original, "ToArray");
            var loadedFrames = (Array)GameApi.Call(restored, "ToArray");
            Assert.That(loadedFrames.Length, Is.EqualTo(originalFrames.Length));
            for (int frame = 0; frame < loadedFrames.Length; frame++)
                for (int slot = 0; slot < count; slot++)
                {
                    var expected = GameApi.Call(originalFrames.GetValue(frame), "GetState", slot);
                    var actual = GameApi.Call(loadedFrames.GetValue(frame), "GetState", slot);
                    Assert.That(Float(actual, "Rpm"), Is.EqualTo(Float(expected, "Rpm")).Within(.01f));
                    Assert.That(Vector2.Distance(GameApi.Get<Vector2>(actual, "Position"),
                        GameApi.Get<Vector2>(expected, "Position")), Is.LessThan(.00001f));
                }
            var report = Report(restored);
            var originalReport = Report(original);
            Assert.That(GameApi.Get<int>(report, "Count"), Is.EqualTo(count));
            for (int slot = 0; slot < count; slot++)
            {
                Assert.That(GameApi.Call(report, "GetPlacement", slot), Is.EqualTo(count - slot));
                Assert.That(GameApi.Call(report, "GetKnockouts", slot), Is.EqualTo(0));
                var analytics = GameApi.Call(report, "GetTop", slot);
                var expected = GameApi.Call(originalReport, "GetTop", slot);
                Assert.That(Float(analytics, "TimeAlive"), Is.EqualTo(Float(expected, "TimeAlive")).Within(.00001f));
                Assert.That(Float(analytics, "TimeAlive"), Is.EqualTo(Float(metadata, "Duration")).Within(.00001f));
                Assert.That(Float(analytics, "FinalRpm"), Is.EqualTo(Float(expected, "FinalRpm")).Within(.01f));
            }
            var duplicate = Report(restored);
            Assert.That(report.Equals(duplicate), Is.True);
            Assert.That(report.GetHashCode(), Is.EqualTo(duplicate.GetHashCode()));
            var extra = (Array)GameApi.Get(report, "ExtraAnalytics");
            extra.SetValue(Activator.CreateInstance(GameApi.Type("TopMatchAnalytics")), extra.Length - 1);
            Assert.That(report.Equals(duplicate), Is.False);
            var alteredPlacement = Report(restored);
            GameApi.Get<int[]>(alteredPlacement, "Placements")[count - 1] = 99;
            Assert.That(alteredPlacement.Equals(duplicate), Is.False);
            var alteredKnockouts = Report(restored);
            GameApi.Get<int[]>(alteredKnockouts, "Knockouts")[count - 1] = 1;
            Assert.That(alteredKnockouts.Equals(duplicate), Is.False);
            var alteredReason = Report(restored);
            ((Array)GameApi.Get(alteredReason, "EliminationReasons")).SetValue(
                GameApi.Enum("FinishReason", "Burst"), 0);
            Assert.That(alteredReason.Equals(duplicate), Is.False);
            Assert.That(Report(restored).Equals(duplicate), Is.True);
            var last = loadedFrames.GetValue(loadedFrames.Length - 1);
            var lastStates = (Array)GameApi.Get(last, "ExtraStates");
            lastStates.SetValue(Activator.CreateInstance(GameApi.Type("TopState")), lastStates.Length - 1);
            var again = GameApi.Call(restored, "SampleRecordedAt", Float(metadata, "Duration"));
            Assert.That(Float(GameApi.Call(again, "GetState", count - 1), "Rpm"), Is.GreaterThan(0f));
        }

        [TestCase("frame-count")]
        [TestCase("winner-slot")]
        [TestCase("report-count")]
        [TestCase("collision-slot")]
        public void ChecksummedMalformedIndexedArchivesAreRejected(string corruption)
        {
            SaveMatch(4, false, "broken");
            string path = Path.Combine(directory, "replay-broken.json");
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            var payloadType = GameApi.Type("ReplayLibrary").GetNestedType("Payload", BindingFlags.NonPublic);
            object payload = JsonUtility.FromJson(envelope.Payload, payloadType);
            var metadata = GameApi.Get(payload, "Metadata");
            var frames = (Array)GameApi.Get(payload, "Frames");
            var last = frames.GetValue(frames.Length - 1);
            if (corruption == "frame-count")
            {
                Set(last, "ExtraStates", Array.CreateInstance(GameApi.Type("TopState"), 1));
                frames.SetValue(last, frames.Length - 1);
            }
            else if (corruption == "winner-slot")
            {
                Set(metadata, "Winner", 4);
                Set(last, "Winner", 4);
                frames.SetValue(last, frames.Length - 1);
            }
            else if (corruption == "report-count")
            {
                var report = GameApi.Get(payload, "MeasuredReport");
                Set(report, "Placements", new[] { 4, 3, 2 });
                Set(payload, "MeasuredReport", report);
            }
            else
            {
                var collisions = Array.CreateInstance(GameApi.Type("ReplayCollisionEvent"), 1);
                collisions.SetValue(GameApi.Make("ReplayCollisionEvent",
                    ("Time", Float(metadata, "Duration")), ("Impulse", .01f),
                    ("A", 4), ("B", 0), ("Point", Vector2.zero)), 0);
                Set(payload, "Collisions", collisions);
                Set(metadata, "CollisionCount", 1);
                Set(metadata, "CollisionsTruncated", false);
            }
            envelope.Payload = JsonUtility.ToJson(payload);
            envelope.Checksum = Hash(envelope.Payload);
            File.WriteAllText(path, JsonUtility.ToJson(envelope));
            Assert.That(Load("broken", out _), Is.False);
        }

        [Test]
        public void StructuralReportEqualityTreatsAbsentAndEmptyArraysAlike()
        {
            var old = GameApi.New("MatchReport");
            var normalized = GameApi.Call(old, "Copy");
            Assert.That(old.Equals(normalized), Is.True);
            Assert.That(old.GetHashCode(), Is.EqualTo(normalized.GetHashCode()));
            Assert.That(GameApi.Call(normalized, "GetPlacement", 1), Is.EqualTo(0));
            Assert.That(GameApi.Call(normalized, "GetKnockouts", 1), Is.EqualTo(0));
            Assert.That(GameApi.Call(normalized, "GetEliminationReason", 1).ToString(), Is.EqualTo("None"));
            Set(normalized, "Placements", new[] { 1, 2 });
            Assert.That(old.Equals(normalized), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SimultaneousDeparturesResolveTogether(bool everyone)
        {
            var match = GameApi.New("BattleMatch", Slots("TopSpec", 4, i => GameApi.Top()),
                GameApi.Stadium(), Slots("LaunchSignature", 4, i => GameApi.Launch(7000f, 0f)));
            GameApi.Step(match, .125f);
            var before = GameApi.Get(match, "Report");
            // Invalid mixed batches cannot partly eliminate a valid slot.
            Assert.Throws<TargetInvocationException>(() => GameApi.Call(match, "DisconnectMany", new[] { 0, 4 }));
            Assert.That(GameApi.Get<int>(match, "RemainingCount"), Is.EqualTo(4));
            GameApi.Call(match, "DisconnectMany", everyone ? new[] { 2, 0, 3, 1, 0 } : new[] { 2, 0, 1, 0 });
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(everyone ? -1 : 3));
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo(everyone ? "Draw" : "Disconnect"));
            Assert.That(GameApi.Get<int>(match, "RemainingCount"), Is.EqualTo(everyone ? 0 : 1));
            var report = GameApi.Get(match, "Report");
            for (int i = 0; i < 4; i++)
            {
                Assert.That(GameApi.Call(report, "GetPlacement", i), Is.EqualTo(everyone || i == 3 ? 1 : 2));
                Assert.That(GameApi.Call(report, "GetKnockouts", i), Is.EqualTo(0));
                Assert.That(Float(GameApi.Call(report, "GetTop", i), "TimeAlive"),
                    Is.EqualTo(Float(GameApi.Call(before, "GetTop", i), "TimeAlive")));
            }
            Assert.That(Report(GameApi.Get(match, "Replay")).Equals(report), Is.True);
        }
    }
}
