using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class VerticalReplayTests
    {
        string directory;
        ScriptableObject catalog;
        object library, topA, topB;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeVerticalReplay-" + Guid.NewGuid().ToString("N"));
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            library = GameApi.New("ReplayLibrary", directory, catalog);
            topA = Configuration("blade_ember", "Right");
            topB = Configuration("blade_aegis", "Left");
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog != null)
            {
                foreach (string field in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (UnityEngine.Object item in (Array)GameApi.Get(catalog, field))
                        if (item != null) UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        static object Configuration(string blade, string direction)
            => GameApi.Make("ReplayTopConfiguration", ("BladeId", blade), ("RatchetId", "ratchet_standard"),
                ("TipId", "tip_ball"), ("Direction", GameApi.Enum("SpinDirection", direction)));

        static object CompletedControlledMatch()
        {
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1250f, 0f), GameApi.Launch(1200f, 0f, "Left"), 3f);
            GameApi.Call(GameApi.Get(match, "Simulation"), "SetControl", 0, new Vector2(.25f, .2f));
            GameApi.Step(match, 3f);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            return match;
        }

        bool Save(string id, object replay, string mode = "Practice")
            => (bool)GameApi.Call(library, "Save", id, GameApi.Enum("MatchMode", mode),
                "standard", topA, topB, replay);

        bool Load(string id, out object saved)
        {
            var args = new object[] { id, null };
            bool loaded = (bool)library.GetType().GetMethod("TryLoad").Invoke(library, args);
            saved = args[1];
            return loaded;
        }

        static object State(object replay, int index, string side)
            => GameApi.Get(((Array)GameApi.Call(replay, "ToArray")).GetValue(index), side);

        [Test]
        public void VerticalAndControlFieldsRoundTripInV3()
        {
            var match = CompletedControlledMatch();
            var original = GameApi.Get(match, "Replay");
            Assert.That(Save("vertical", original), Is.True, GameApi.Get<string>(library, "LastError"));
            Assert.That(Load("vertical", out var saved), Is.True);
            var restored = GameApi.Get(saved, "Replay");
            Assert.That(GameApi.Get<bool>(restored, "HasVerticalState"), Is.True);
            Assert.That(GameApi.Get<bool>(GameApi.Get(saved, "Metadata"), "HasVerticalState"), Is.True);
            var expected = (Array)GameApi.Call(original, "ToArray");
            var actual = (Array)GameApi.Call(restored, "ToArray");
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            Assert.That(GameApi.Get<float>(State(original, 0, "A"), "Height"), Is.GreaterThan(0f));
            Assert.That(GameApi.Get<float>(State(original, expected.Length - 1, "A"), "ControlEnergySpent"), Is.GreaterThan(0f));
            Assert.That(GameApi.Get<int>(State(original, expected.Length - 1, "A"), "LandingCount"), Is.GreaterThan(0));
            for (int i = 0; i < actual.Length; i++)
            foreach (string side in new[] { "A", "B" })
            {
                object a = GameApi.Get(expected.GetValue(i), side);
                object b = GameApi.Get(actual.GetValue(i), side);
                foreach (string field in new[] { "Height", "VerticalVelocity", "GyroSupport", "ControlEnergySpent", "LandingImpulse" })
                    Assert.That(GameApi.Get<float>(b, field),
                        Is.EqualTo(GameApi.Get<float>(a, field)).Within(.00001f), field);
                foreach (string field in new[] { "Grounded", "LandingCount" })
                    Assert.That(GameApi.Get(b, field), Is.EqualTo(GameApi.Get(a, field)), field);
            }
        }

        [Test]
        public void VerticalInterpolationPreservesDiscreteLandingObservation()
        {
            var frames = Array.CreateInstance(GameApi.Type("MatchSnapshot"), 2);
            object start = GameApi.Make("TopState", ("Height", .04f), ("VerticalVelocity", -.5f),
                ("GyroSupport", .8f), ("ControlEnergySpent", .1f), ("LandingImpulse", .02f),
                ("LandingCount", 1), ("Grounded", false));
            object end = GameApi.Make("TopState", ("Height", 0f), ("VerticalVelocity", 0f),
                ("GyroSupport", .6f), ("ControlEnergySpent", .3f), ("LandingImpulse", .04f),
                ("LandingCount", 2), ("Grounded", true));
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 0f), ("A", start), ("B", start)), 0);
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 1f), ("A", end), ("B", end)), 1);
            var replay = Activator.CreateInstance(GameApi.Type("MatchReplay"),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { frames }, null);
            var mid = GameApi.Get(GameApi.Call(replay, "SampleAt", .5f), "A");
            Assert.That(GameApi.Get<float>(mid, "Height"), Is.EqualTo(.02f).Within(.00001f));
            Assert.That(GameApi.Get<float>(mid, "VerticalVelocity"), Is.EqualTo(-.25f).Within(.00001f));
            Assert.That(GameApi.Get<float>(mid, "GyroSupport"), Is.EqualTo(.7f).Within(.00001f));
            Assert.That(GameApi.Get<float>(mid, "ControlEnergySpent"), Is.EqualTo(.2f).Within(.00001f));
            Assert.That(GameApi.Get<int>(mid, "LandingCount"), Is.EqualTo(1));
            Assert.That(GameApi.Get<float>(mid, "LandingImpulse"), Is.EqualTo(.02f));
            Assert.That(GameApi.Get<bool>(mid, "Grounded"), Is.False);
            var terminal = GameApi.Get(GameApi.Call(replay, "SampleAt", 1f), "A");
            Assert.That(GameApi.Get<int>(terminal, "LandingCount"), Is.EqualTo(2));
            Assert.That(GameApi.Get<bool>(terminal, "Grounded"), Is.True);
        }

        [Serializable] sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }

        // Exact v2 shape: no vertical fields or provenance metadata.
        #pragma warning disable 0649
        [Serializable] sealed class V2Payload
        {
            public V2Metadata Metadata;
            public V2Snapshot[] Frames;
            public V2Collision[] Collisions;
        }
        [Serializable] sealed class V2Metadata
        {
            public string Id, CreatedUtc, StadiumId;
            public int Mode, Reason, Winner, FrameCount, CollisionCount;
            public V2Config A, B;
            public float Duration;
            public bool CollisionsTruncated;
        }
        [Serializable] sealed class V2Config
        {
            public string BladeId, RatchetId, TipId, CosmeticId;
            public int Direction;
        }
        [Serializable] struct V2Snapshot
        {
            public float Time;
            public V2State A, B;
            public int Reason, Winner;
        }
        [Serializable] struct V2State
        {
            public Vector2 Position, Velocity;
            public float Rpm, AngularMomentum, Energy, Stability, Wobble, BurstStress, Rotation, ScrapingTime;
            public bool Burst, Out;
        }
        [Serializable] struct V2Collision
        {
            public float Time, Impulse;
            public Vector2 Point;
            public int A, B;
        }
        #pragma warning restore 0649

        static string Hash(string json)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-", "");
        }

        string PathFor(string id) => Path.Combine(directory, "replay-" + id + ".json");

        void Rewrite(string id, int version, string payload)
            => File.WriteAllText(PathFor(id), JsonUtility.ToJson(new Envelope
                { Version = version, Payload = payload, Checksum = Hash(payload) }));

        [Test]
        public void ActualV2ShapePreservesContactsAndMarksMissingVerticalData()
        {
            var original = GameApi.Get(CompletedControlledMatch(), "Replay");
            Assert.That(GameApi.Get<int>(original, "CollisionCount"), Is.GreaterThan(0));
            Assert.That(Save("legacy", original), Is.True);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(PathFor("legacy")));
            var v2 = JsonUtility.FromJson<V2Payload>(envelope.Payload);
            Rewrite("legacy", 2, JsonUtility.ToJson(v2));

            Assert.That(Load("legacy", out var saved), Is.True, GameApi.Get<string>(library, "LastError"));
            var restored = GameApi.Get(saved, "Replay");
            Assert.That(GameApi.Get<bool>(restored, "HasVerticalState"), Is.False);
            Assert.That(GameApi.Get<bool>(GameApi.Get(saved, "Metadata"), "HostAuthoritative"), Is.False);
            Assert.That(GameApi.Get<int>(restored, "CollisionCount"), Is.EqualTo(GameApi.Get<int>(original, "CollisionCount")));
            var collisions = (Array)GameApi.Call(restored, "ToCollisionArray");
            for (int i = 0; i < collisions.Length; i++)
            {
                var item = collisions.GetValue(i);
                Assert.That(GameApi.Get<float>(item, "Time"), Is.EqualTo(v2.Collisions[i].Time).Within(.00001f));
                Assert.That(GameApi.Get<float>(item, "Impulse"), Is.EqualTo(v2.Collisions[i].Impulse).Within(.00001f));
                Assert.That(GameApi.Get<int>(item, "A"), Is.EqualTo(v2.Collisions[i].A));
                Assert.That(GameApi.Get<int>(item, "B"), Is.EqualTo(v2.Collisions[i].B));
            }
            var frames = (Array)GameApi.Call(restored, "ToArray");
            Assert.That(frames.Length, Is.EqualTo(v2.Frames.Length));
            for (int i = 0; i < frames.Length; i++)
            {
                var state = GameApi.Get(frames.GetValue(i), "A");
                Assert.That(GameApi.Get<float>(state, "Rpm"), Is.EqualTo(v2.Frames[i].A.Rpm).Within(.00001f));
                Assert.That(GameApi.Get<float>(state, "Height"), Is.Zero);
                Assert.That(GameApi.Get<float>(state, "ControlEnergySpent"), Is.Zero);
                Assert.That(GameApi.Get<int>(state, "LandingCount"), Is.Zero);
                Assert.That(GameApi.Get<bool>(state, "Grounded"), Is.True);
            }
        }

        [Test]
        public void OnlineArchiveRequiresCompletedMatchEntryPointAndProvenance()
        {
            var match = CompletedControlledMatch();
            var replay = GameApi.Get(match, "Replay");
            Assert.That(Save("untrusted", replay, "Online"), Is.False);
            Assert.That(GameApi.Call(library, "SaveAuthoritativeOnline", "unfinished", "standard",
                topA, topB, GameApi.Battle("BattleMatch")), Is.False);
            Assert.That(GameApi.Call(library, "SaveAuthoritativeOnline", "host", "standard",
                topA, topB, match), Is.True, GameApi.Get<string>(library, "LastError"));
            Assert.That(Load("host", out var saved), Is.True);
            var metadata = GameApi.Get(saved, "Metadata");
            Assert.That(GameApi.Get(metadata, "Mode").ToString(), Is.EqualTo("Online"));
            Assert.That(GameApi.Get<bool>(metadata, "HostAuthoritative"), Is.True);
            Assert.That(GameApi.Call(library, "SaveAuthoritativeOnline", "host", "standard",
                topA, topB, match), Is.False);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(PathFor("host")));
            string invalid = envelope.Payload.Replace("\"HostAuthoritative\":true", "\"HostAuthoritative\":false");
            Assert.That(invalid, Is.Not.EqualTo(envelope.Payload));
            Rewrite("host", 3, invalid);
            Assert.That(Load("host", out _), Is.False);
        }

        [Test]
        public void InvalidVerticalStateFailsEvenWithRecomputedChecksum()
        {
            var replay = GameApi.Get(CompletedControlledMatch(), "Replay");
            Assert.That(Save("badheight", replay), Is.True);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(PathFor("badheight")));
            string invalid = new Regex("\"Height\":[^,}]+").Replace(envelope.Payload, "\"Height\":-1", 1);
            Assert.That(invalid, Is.Not.EqualTo(envelope.Payload));
            Rewrite("badheight", 3, invalid);
            Assert.That(Load("badheight", out _), Is.False);
        }
    }
}
