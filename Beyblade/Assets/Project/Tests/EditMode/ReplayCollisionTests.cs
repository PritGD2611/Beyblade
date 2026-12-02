using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class ReplayCollisionTests
    {
        sealed class Capture
        {
            public readonly List<object> Impacts = new List<object>();
            public readonly List<float> Times = new List<float>();
            public object Simulation;
            public void Receive<T>(T impact)
            {
                Impacts.Add(impact);
                Times.Add(GameApi.Get<float>(Simulation, "Elapsed"));
            }
        }

        static object RecordMatch()
        {
            var match = GameApi.Battle("BattleMatch");
            var sim = GameApi.Get(match, "Simulation");
            var capture = new Capture { Simulation = sim };
            var ev = sim.GetType().GetEvent("Collided");
            var handler = Delegate.CreateDelegate(ev.EventHandlerType, capture,
                typeof(Capture).GetMethod(nameof(Capture.Receive)).MakeGenericMethod(GameApi.Type("Impact")));
            ev.AddEventHandler(sim, handler);
            try { GameApi.Step(match, GameApi.Get<float>(match, "TimeoutSeconds")); }
            finally { ev.RemoveEventHandler(sim, handler); }
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            Assert.That(capture.Impacts.Count, Is.GreaterThan(0));
            var replay = GameApi.Get(match, "Replay");
            var events = (Array)GameApi.Call(replay, "ToCollisionArray");
            Assert.That(events.Length, Is.EqualTo(capture.Impacts.Count));
            for (int i = 0; i < events.Length; i++)
            {
                var entry = events.GetValue(i);
                Assert.That(GameApi.Get<float>(entry, "Time"), Is.EqualTo(capture.Times[i]));
                foreach (string field in new[] { "Point", "Impulse", "A", "B" })
                    Assert.That(GameApi.Get(GameApi.Get(entry, "Impact"), field),
                        Is.EqualTo(GameApi.Get(capture.Impacts[i], field)));
            }
            return replay;
        }

        [Test]
        public void AuthoritativeEventsMatchAndCursorEmitsOnlyCrossedEvents()
        {
            var replay = RecordMatch();
            var events = (Array)GameApi.Call(replay, "ToCollisionArray");
            float first = GameApi.Get<float>(events.GetValue(0), "Time");
            float end = GameApi.Get<float>(replay, "Duration");
            var cursor = GameApi.Call(replay, "CreateCollisionCursor", 0f);
            var firstBatch = (Array)GameApi.Call(cursor, "AdvanceTo", first);
            Assert.That(firstBatch.Length, Is.GreaterThan(0));
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", first)).Length, Is.Zero);
            var secondBatch = (Array)GameApi.Call(cursor, "AdvanceTo", end);
            Assert.That(firstBatch.Length + secondBatch.Length, Is.EqualTo(events.Length));
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", end)).Length, Is.Zero);
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", first)).Length, Is.Zero);
            GameApi.Call(cursor, "Seek", end);
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", end)).Length, Is.Zero);
            GameApi.Call(cursor, "Seek", 0f);
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", end)).Length, Is.EqualTo(events.Length));
        }

        [Test]
        public void CollisionTrackIsBoundedAndPreservesEqualTimeOrder()
        {
            var frames = Array.CreateInstance(GameApi.Type("MatchSnapshot"), 2);
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 0f)), 0);
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 1f)), 1);
            var replay = Activator.CreateInstance(GameApi.Type("MatchReplay"),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { frames }, null);
            var record = replay.GetType().GetMethod("RecordCollision", BindingFlags.Instance | BindingFlags.NonPublic);
            int capacity = (int)replay.GetType().GetField("CollisionCapacity").GetRawConstantValue();
            for (int i = 0; i <= capacity; i++)
                record.Invoke(replay, new[] { (object).5f, GameApi.Make("Impact",
                    ("Point", Vector2.zero), ("Impulse", (float)i), ("A", 0), ("B", -1)) });
            Assert.That(GameApi.Get<int>(replay, "CollisionCount"), Is.EqualTo(capacity));
            Assert.That(GameApi.Get<bool>(replay, "CollisionsTruncated"), Is.True);
            var range = (Array)GameApi.Call(replay, "GetCollisions", 0f, .5f);
            Assert.That(range.Length, Is.EqualTo(capacity));
            Assert.That(GameApi.Get<float>(range.GetValue(capacity - 1), "Impulse"), Is.EqualTo(capacity - 1));
            Assert.That(((Array)GameApi.Call(replay, "GetCollisions", .5f, 1f)).Length, Is.Zero);
        }

        [Serializable] sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }

        // Use the real legacy DTO shape (no collision fields), including actual saved frames.
        [Serializable] sealed class LegacyMetadata
        {
            public string Id, CreatedUtc, StadiumId;
            public int Mode, Winner, FrameCount, Reason;
            public float Duration;
            public LegacyTop A, B;
        }
        [Serializable] sealed class LegacyTop
        {
            public string BladeId, RatchetId, TipId, CosmeticId;
            public int Direction;
        }

        static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }

        [Test]
        public void ArchiveRoundTripAndLegacyVersionPreserveSnapshots()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ReplayCollision-" + Guid.NewGuid().ToString("N"));
            var catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            try
            {
                var library = GameApi.New("ReplayLibrary", directory, catalog);
                var a = GameApi.Make("ReplayTopConfiguration", ("BladeId", "blade_ember"),
                    ("RatchetId", "ratchet_standard"), ("TipId", "tip_ball"), ("Direction", GameApi.Enum("SpinDirection", "Right")));
                var b = GameApi.Make("ReplayTopConfiguration", ("BladeId", "blade_aegis"),
                    ("RatchetId", "ratchet_standard"), ("TipId", "tip_ball"), ("Direction", GameApi.Enum("SpinDirection", "Left")));
                var replay = RecordMatch();
                Assert.That(GameApi.Call(library, "Save", "collision", GameApi.Enum("MatchMode", "Career"),
                    "standard", a, b, replay), Is.True, GameApi.Get<string>(library, "LastError"));
                var args = new object[] { "collision", null };
                var load = library.GetType().GetMethod("TryLoad");
                Assert.That(load.Invoke(library, args), Is.True);
                var restored = GameApi.Get(args[1], "Replay");
                var expected = (Array)GameApi.Call(replay, "ToCollisionArray");
                var actual = (Array)GameApi.Call(restored, "ToCollisionArray");
                Assert.That(actual.Length, Is.EqualTo(expected.Length));
                for (int i = 0; i < actual.Length; i++)
                {
                    foreach (string field in new[] { "Time", "Impulse" })
                        Assert.That(GameApi.Get<float>(actual.GetValue(i), field),
                            Is.EqualTo(GameApi.Get<float>(expected.GetValue(i), field)).Within(.00001f));
                    Assert.That(Vector2.Distance(GameApi.Get<Vector2>(actual.GetValue(i), "Point"),
                        GameApi.Get<Vector2>(expected.GetValue(i), "Point")), Is.LessThan(.00001f));
                    foreach (string field in new[] { "A", "B" })
                        Assert.That(GameApi.Get<int>(actual.GetValue(i), field), Is.EqualTo(GameApi.Get<int>(expected.GetValue(i), field)));
                }

                string path = Path.Combine(directory, "replay-collision.json");
                var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
                Assert.That(envelope.Version, Is.EqualTo(3));
                // Remove the appended collision array, and replace metadata with the original v1 fields.
                string payload = envelope.Payload;
                int start = payload.IndexOf("\"Metadata\":", StringComparison.Ordinal) + "\"Metadata\":".Length;
                int frames = payload.IndexOf(",\"Frames\":", StringComparison.Ordinal);
                int collisions = payload.IndexOf(",\"Collisions\":", StringComparison.Ordinal);
                Assert.That(frames, Is.GreaterThan(start));
                Assert.That(collisions, Is.GreaterThan(frames));
                var metadata = JsonUtility.FromJson<LegacyMetadata>(payload.Substring(start, frames - start));
                envelope.Version = 1;
                envelope.Payload = payload.Substring(0, start) + JsonUtility.ToJson(metadata) +
                    payload.Substring(frames, collisions - frames) + "}";
                envelope.Checksum = Hash(envelope.Payload);
                File.WriteAllText(path, JsonUtility.ToJson(envelope));
                args[1] = null;
                Assert.That(load.Invoke(library, args), Is.True);
                restored = GameApi.Get(args[1], "Replay");
                Assert.That(GameApi.Get<int>(restored, "CollisionCount"), Is.Zero);
                Assert.That(GameApi.Get<int>(restored, "Count"), Is.EqualTo(GameApi.Get<int>(replay, "Count")));
            }
            finally
            {
                foreach (string field in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (UnityEngine.Object item in (Array)GameApi.Get(catalog, field))
                        if (item != null) UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(catalog);
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }
    }
}
