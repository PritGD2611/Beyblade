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
    public sealed class ReplayInspectionTests
    {
        static float F(object o, string field) => GameApi.Get<float>(o, field);
        static int I(object o, string field) => GameApi.Get<int>(o, field);
        static bool B(object o, string field) => GameApi.Get<bool>(o, field);
        static object Inspect(object replay, float time) => GameApi.Call(replay, "InspectAt", time);
        static bool Report(object replay, out object report)
        {
            object[] args = { null };
            bool found = (bool)replay.GetType().GetMethod("TryGetMeasuredReport").Invoke(replay, args);
            report = args[0];
            return found;
        }

        static object FinishedMatch()
        {
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1250f, 0f), GameApi.Launch(1200f, 0f, "Left"), 3f);
            GameApi.Call(GameApi.Get(match, "Simulation"), "SetControl", 0, new Vector2(.25f, .2f));
            GameApi.Step(match, 3f);
            Assert.That(B(match, "Finished"), Is.True);
            return match;
        }

        static void CompareFields(object expected, object actual)
        {
            foreach (var field in expected.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object a = field.GetValue(expected), b = field.GetValue(actual);
                if (a is float f)
                    Assert.That((float)b, Is.EqualTo(f).Within(Math.Max(.00001f, Math.Abs(f) * .00001f)), field.Name);
                else if (field.FieldType == GameApi.Type("TopMatchAnalytics"))
                    CompareFields(a, b);
                else if (field.FieldType.IsArray)
                {
                    // JsonUtility may restore an absent optional array as empty.
                    // Compare every element when present, preserving the full indexed report.
                    var left = a as Array;
                    var right = b as Array;
                    int length = left?.Length ?? 0;
                    Assert.That(right?.Length ?? 0, Is.EqualTo(length), field.Name + " length");
                    for (int i = 0; i < length; i++)
                    {
                        if (field.FieldType.GetElementType() == GameApi.Type("TopMatchAnalytics"))
                            CompareFields(left.GetValue(i), right.GetValue(i));
                        else
                            Assert.That(right.GetValue(i), Is.EqualTo(left.GetValue(i)), field.Name + "[" + i + "]");
                    }
                }
                else
                    Assert.That(b, Is.EqualTo(a), field.Name);
            }
        }

        [Test]
        public void CompletedReportIsMeasuredNotReconstructedAndAbsentWhileRunning()
        {
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1250f, 0f), GameApi.Launch(1200f, 0f, "Left"), 3f);
            var replay = GameApi.Get(match, "Replay");
            GameApi.Step(match, .5f);
            Assert.That(B(match, "Finished"), Is.False);
            Assert.That(Report(replay, out _), Is.False);
            Assert.That(F(GameApi.Get(match, "Report"), "Duration"), Is.GreaterThan(0f));
            GameApi.Step(match, 3f);
            Assert.That(Report(replay, out var measured), Is.True);
            CompareFields(GameApi.Get(match, "Report"), measured);
            // Public retrieval is a copy, not a mutable report reference.
            measured.GetType().GetField("Duration").SetValue(measured, -100f);
            Assert.That(Report(replay, out var again), Is.True);
            CompareFields(GameApi.Get(match, "Report"), again);
            var instant = GameApi.Battle("BattleMatch", 0f, 1200f);
            Assert.That(Report(GameApi.Get(instant, "Replay"), out var initialReport), Is.True);
            Assert.That(F(initialReport, "Duration"), Is.Zero);
            CompareFields(GameApi.Get(instant, "Report"), initialReport);
        }

        [Test]
        public void InspectionUsesInclusiveContactPrefixAndDoesNotAdvanceCursor()
        {
            var replay = GameApi.Get(FinishedMatch(), "Replay");
            var events = (Array)GameApi.Call(replay, "ToCollisionArray");
            Assert.That(events.Length, Is.GreaterThan(0));
            float duration = F(replay, "Duration");
            var cursor = GameApi.Call(replay, "CreateCollisionCursor", 0f);
            var atStart = Inspect(replay, -1f);
            Assert.That(B(atStart, "IsExactSample"), Is.True);
            Assert.That(B(atStart, "HasCollisionTrack"), Is.True);
            Assert.That(B(atStart, "HasLastImpact"), Is.False);
            Assert.That(F(GameApi.Get(atStart, "Snapshot"), "Time"), Is.Zero);
            var frames = (Array)GameApi.Call(replay, "ToArray");
            float t1 = F(frames.GetValue(1), "Time");
            var mid = Inspect(replay, t1 * .5f);
            Assert.That(B(mid, "IsExactSample"), Is.False);
            Assert.That(F(mid, "SampleBeforeTime"), Is.Zero);
            Assert.That(F(mid, "SampleAfterTime"), Is.EqualTo(t1));
            float firstTime = F(events.GetValue(0), "Time");
            foreach (float time in new[] { firstTime, duration, 10000f, firstTime })
            {
                var observed = Inspect(replay, time);
                int top = 0, wall = 0, last = -1;
                float peak = 0;
                for (int i = 0; i < events.Length; i++)
                {
                    var e = events.GetValue(i);
                    if (F(e, "Time") > time) break;
                    last = i;
                    if (I(e, "B") == -1) wall++; else top++;
                    peak = Mathf.Max(peak, F(e, "Impulse"));
                }
                Assert.That(I(observed, "TopContacts"), Is.EqualTo(top));
                Assert.That(I(observed, "WallContacts"), Is.EqualTo(wall));
                Assert.That(F(observed, "PeakImpulse"), Is.EqualTo(peak));
                Assert.That(B(observed, "HasLastImpact"), Is.EqualTo(last >= 0));
                Assert.That(B(observed, "ContactsLowerBound"), Is.False);
                if (last >= 0) CompareFields(events.GetValue(last), GameApi.Get(observed, "LastImpact"));
            }
            Assert.That(F(cursor, "Time"), Is.Zero);
            Assert.That(((Array)GameApi.Call(cursor, "AdvanceTo", duration)).Length, Is.EqualTo(events.Length));
        }

        [Test]
        public void CappedTrackIsOnlyLowerBoundAtAndAfterLastStoredTick()
        {
            var frames = Array.CreateInstance(GameApi.Type("MatchSnapshot"), 2);
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 0f)), 0);
            frames.SetValue(GameApi.Make("MatchSnapshot", ("Time", 1f)), 1);
            var replay = Activator.CreateInstance(GameApi.Type("MatchReplay"),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { frames }, null);
            int cap = (int)replay.GetType().GetField("CollisionCapacity").GetRawConstantValue();
            var record = replay.GetType().GetMethod("RecordCollision", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i <= cap; i++)
                record.Invoke(replay, new[] { (object).5f, GameApi.Make("Impact", ("Point", Vector2.zero),
                    ("Impulse", (float)i), ("A", 0), ("B", -1)) });
            Assert.That(B(Inspect(replay, .499f), "ContactsLowerBound"), Is.False);
            var boundary = Inspect(replay, .5f);
            Assert.That(B(boundary, "ContactsLowerBound"), Is.True);
            Assert.That(I(boundary, "WallContacts"), Is.EqualTo(cap));
            Assert.That(F(GameApi.Get(boundary, "LastImpact"), "Impulse"), Is.EqualTo(cap - 1));
            Assert.That(B(Inspect(replay, 1f), "ContactsLowerBound"), Is.True);
        }

        [Test]
        public void ExplanationDistinguishesSimultaneousEliminationFromTimeoutDraw()
        {
            var eliminated = GameApi.Battle("BattleMatch", 0f, 0f);
            var spinout = GameApi.Battle("BattleMatch", 0f, 1200f);
            Assert.That((string)GameApi.Call(GameApi.Get(eliminated, "Replay"), "ExplainFinish"),
                Does.Contain("Both tops"));
            Assert.That((string)GameApi.Call(GameApi.Get(spinout, "Replay"), "ExplainFinish"),
                Does.Contain("Top A").And.Contain("35 RPM"));
            object TimeLimit(float rpmB) => GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"),
                GameApi.Stadium(), GameApi.Launch(1250f, 0f), GameApi.Launch(rpmB, 0f, "Left"), .02f);
            var draw = TimeLimit(1250f);
            var win = TimeLimit(1000f);
            Assert.That((string)GameApi.Call(GameApi.Get(draw, "Replay"), "ExplainFinish"), Does.Contain("No terminal"));
            GameApi.Step(draw, .125f);
            GameApi.Step(win, .125f);
            Assert.That(GameApi.Get(draw, "Reason").ToString(), Is.EqualTo("Draw"));
            Assert.That(GameApi.Get(win, "Reason").ToString(), Is.EqualTo("Timeout"));
            Assert.That((string)GameApi.Call(GameApi.Get(draw, "Replay"), "ExplainFinish"), Does.Contain("25 RPM draw margin"));
            Assert.That((string)GameApi.Call(GameApi.Get(win, "Replay"), "ExplainFinish"), Does.Contain("top A").And.Contain("remaining RPM"));
        }

        [Serializable] sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }
        static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }
        static string WithoutExtension(string payload)
        {
            // Original v3 had these same frames and collision fields but no measurement extension.
            string old = Regex.Replace(payload, ",\"CollisionTrackStatus\":[0-9]+", "");
            old = Regex.Replace(old, ",\"HasMeasuredReport\":(?:true|false)", "");
            int report = old.LastIndexOf(",\"MeasuredReport\":", StringComparison.Ordinal);
            Assert.That(report, Is.GreaterThan(0));
            return old.Substring(0, report) + "}";
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ArchiveRoundTripAndOriginalV3RemainCompatible(bool online)
        {
            var directory = Path.Combine(Path.GetTempPath(), "ReplayInspection-" + Guid.NewGuid().ToString("N"));
            var catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            try
            {
                var library = GameApi.New("ReplayLibrary", directory, catalog);
                var a = GameApi.Make("ReplayTopConfiguration", ("BladeId", "blade_ember"),
                    ("RatchetId", "ratchet_standard"), ("TipId", "tip_ball"), ("Direction", GameApi.Enum("SpinDirection", "Right")));
                var b = GameApi.Make("ReplayTopConfiguration", ("BladeId", "blade_aegis"),
                    ("RatchetId", "ratchet_standard"), ("TipId", "tip_ball"), ("Direction", GameApi.Enum("SpinDirection", "Left")));
                var match = FinishedMatch();
                var original = GameApi.Get(match, "Replay");
                bool saved = online ?
                    (bool)GameApi.Call(library, "SaveAuthoritativeOnline", "test", "standard", a, b, match) :
                    (bool)GameApi.Call(library, "Save", "test", GameApi.Enum("MatchMode", "Career"), "standard", a, b, original);
                Assert.That(saved, Is.True, GameApi.Get<string>(library, "LastError"));
                var path = Path.Combine(directory, "replay-test.json");
                var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
                Assert.That(envelope.Version, Is.EqualTo(3));
                var load = library.GetType().GetMethod("TryLoad");
                object[] args = { "test", null };
                object Load()
                {
                    args[1] = null;
                    Assert.That(load.Invoke(library, args), Is.True, GameApi.Get<string>(library, "LastError"));
                    return GameApi.Get(args[1], "Replay");
                }
                var restored = Load();
                Assert.That(Report(restored, out var measured), Is.True);
                CompareFields(GameApi.Get(match, "Report"), measured);
                Assert.That(B(GameApi.Get(args[1], "Metadata"), "HostAuthoritative"), Is.EqualTo(online));

                void Rewrite(int version, string payload)
                {
                    File.WriteAllText(path, JsonUtility.ToJson(new Envelope
                        { Version = version, Payload = payload, Checksum = Hash(payload) }));
                }
                // Modify only the report, leaving the valid frames/events intact and recompute the checksum.
                int reportStart = envelope.Payload.LastIndexOf(",\"MeasuredReport\":", StringComparison.Ordinal);
                Assert.That(reportStart, Is.GreaterThan(0));
                string report = envelope.Payload.Substring(reportStart);
                string invalid = new Regex("\"FinalEnergy\":[^,}]+").Replace(report, "\"FinalEnergy\":-1", 1);
                Assert.That(invalid, Is.Not.EqualTo(report));
                Rewrite(3, envelope.Payload.Substring(0, reportStart) + invalid);
                args[1] = null;
                Assert.That(load.Invoke(library, args), Is.False);

                string old = WithoutExtension(envelope.Payload);
                Assert.That(old, Does.Not.Contain("\"HasMeasuredReport\""));
                Rewrite(3, old);
                restored = Load();
                Assert.That(Report(restored, out _), Is.False);
                Assert.That(B(restored, "HasVerticalState"), Is.True);
                Assert.That(B(restored, "HasCollisionTrack"), Is.True);
                Assert.That(I(restored, "CollisionCount"), Is.EqualTo(I(original, "CollisionCount")));
                if (!online)
                {
                    Rewrite(2, old);
                    restored = Load();
                    Assert.That(B(restored, "HasVerticalState"), Is.False);
                    Assert.That(B(restored, "HasCollisionTrack"), Is.True);
                    Assert.That(Report(restored, out _), Is.False);
                    int collisions = old.LastIndexOf(",\"Collisions\":", StringComparison.Ordinal);
                    Assert.That(collisions, Is.GreaterThan(0));
                    Rewrite(1, old.Substring(0, collisions) + "}");
                    restored = Load();
                    Assert.That(B(restored, "HasCollisionTrack"), Is.False);
                    Assert.That(B(Inspect(restored, F(restored, "Duration")), "HasCollisionTrack"), Is.False);
                    Assert.That(Report(restored, out _), Is.False);
                    // A legacy v1 saved under the current writer must not acquire fictional zero-contact history.
                    Assert.That(GameApi.Call(library, "Save", "resaved", GameApi.Enum("MatchMode", "Career"),
                        "standard", a, b, restored), Is.True);
                    args[0] = "resaved";
                    Assert.That(B(Load(), "HasCollisionTrack"), Is.False);
                }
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
