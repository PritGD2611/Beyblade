#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // Runtime code is in Assembly-CSharp; a test asmdef cannot reference that
    // predefined assembly directly. Resolve the public API just like other tests.
    public sealed class OnlineCompatibilityTests
    {
        static Type RuntimeType(string name) =>
            Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static Object Create() => (Object)RuntimeType("CombatCatalog").GetMethod("CreateStarter").Invoke(null, null);
        static Array Items(Object catalog, string field) => (Array)catalog.GetType().GetField(field).GetValue(catalog);
        static string Fingerprint(Object catalog) => (string)RuntimeType("OnlineCompatibility")
            .GetMethod("ComputeFingerprint").Invoke(null, new object[] { catalog });
        static byte[] Digest(Object catalog) => (byte[])RuntimeType("OnlineCompatibility")
            .GetMethod("ComputeDigest", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { catalog });
        static bool Admits(byte[] expected, byte[] actual) => (bool)RuntimeType("OnlineCompatibility")
            .GetMethod("TokenMatches", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { expected, actual });
        static void DestroyCatalog(Object catalog)
        {
            foreach (string field in new[] { "Parts", "Stadiums", "Cosmetics" })
                foreach (Object item in Items(catalog, field)) if (item) Object.DestroyImmediate(item);
            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void FingerprintIsStableAcrossIndependentCatalogsAndCulture()
        {
            var a = Create(); var b = Create();
            var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                string first = Fingerprint(a);
                Assert.That(first, Does.Match("^[0-9a-f]{64}$"));
                Assert.That(Fingerprint(a), Is.EqualTo(first));
                Assert.That(Admits(Digest(a), Digest(b)), Is.True);
                Assert.That(Admits(Digest(a), null), Is.False);
                Assert.That(Admits(Digest(a), new byte[31]), Is.False);
                System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
                Assert.That(Fingerprint(b), Is.EqualTo(first));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
                DestroyCatalog(a); DestroyCatalog(b);
            }
        }

        [Test]
        public void GameplayFieldsAndOrderedIndicesChangeFingerprint()
        {
            var catalog = Create();
            try
            {
                string baseline = Fingerprint(catalog);
                var hostToken = Digest(catalog);
                var parts = Items(catalog, "Parts");
                var part = parts.GetValue(0);
                var mass = part.GetType().GetField("Mass");
                float old = (float)mass.GetValue(part);
                mass.SetValue(part, old * 1.1f);
                Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline));
                Assert.That(Admits(hostToken, Digest(catalog)), Is.False);
                mass.SetValue(part, old);
                Assert.That(Fingerprint(catalog), Is.EqualTo(baseline));

                var stadiums = Items(catalog, "Stadiums");
                var stadium = stadiums.GetValue(0);
                var specField = stadium.GetType().GetField("Spec");
                var oldSpec = specField.GetValue(stadium);
                var changedSpec = specField.GetValue(stadium);
                var radius = changedSpec.GetType().GetField("Radius");
                radius.SetValue(changedSpec, (float)radius.GetValue(changedSpec) * 1.1f);
                specField.SetValue(stadium, changedSpec);
                Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline));
                Assert.That(Admits(hostToken, Digest(catalog)), Is.False);
                specField.SetValue(stadium, oldSpec);
                Assert.That(Fingerprint(catalog), Is.EqualTo(baseline));

                Swap(parts); Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline));
                Assert.That(Admits(hostToken, Digest(catalog)), Is.False);
                Swap(parts); Assert.That(Fingerprint(catalog), Is.EqualTo(baseline));
                Swap(stadiums); Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline));
                Assert.That(Admits(hostToken, Digest(catalog)), Is.False);
                Swap(stadiums); Assert.That(Fingerprint(catalog), Is.EqualTo(baseline));
                Assert.That(Admits(hostToken, Digest(catalog)), Is.True);
            }
            finally { DestroyCatalog(catalog); }
        }

        [Test]
        public void MissingOrMalformedCatalogFailsClosed()
        {
            var catalog = Create();
            try
            {
                var part = Items(catalog, "Parts").GetValue(0);
                part.GetType().GetField("Mass").SetValue(part, float.NaN);
                var error = Assert.Throws<TargetInvocationException>(() => Fingerprint(catalog));
                Assert.That(error.InnerException, Is.TypeOf<ArgumentException>());
            }
            finally { DestroyCatalog(catalog); }
        }

        [Test]
        public void EverySerializedTuningFloatAffectsProtocolFiveFingerprint()
        {
            var catalog = Create();
            var tuning = RuntimeType("BattleTuning").GetProperty("Current").GetValue(null);
            try
            {
                string baseline = Fingerprint(catalog);
                int tested = 0;
                foreach (var field in tuning.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object old = field.GetValue(tuning);
                    if (field.FieldType == typeof(float))
                    {
                        try
                        {
                            field.SetValue(tuning, (float)old + .001f);
                            Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline), field.Name);
                            tested++;
                        }
                        finally { field.SetValue(tuning, old); }
                    }
                    else if (field.FieldType.IsValueType)
                    {
                        foreach (var nested in field.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                        {
                            if (nested.FieldType != typeof(float)) continue;
                            var changed = field.GetValue(tuning);
                            nested.SetValue(changed, (float)nested.GetValue(changed) + .001f);
                            try
                            {
                                field.SetValue(tuning, changed);
                                Assert.That(Fingerprint(catalog), Is.Not.EqualTo(baseline), field.Name + "." + nested.Name);
                                tested++;
                            }
                            finally { field.SetValue(tuning, old); }
                        }
                    }
                }
                Assert.That(tested, Is.GreaterThan(30));
                Assert.That(Fingerprint(catalog), Is.EqualTo(baseline));
            }
            finally { DestroyCatalog(catalog); }
        }

        [Test]
        public void LaunchStrengthIsBoundToResolvedArchetype()
        {
            var catalog = Create();
            try
            {
                var loadoutType = RuntimeType("OnlineLoadout");
                var stock = loadoutType.GetMethod("Stock", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { catalog });
                object[] resolve = { catalog, Activator.CreateInstance(RuntimeType("TopSpec")) };
                Assert.That(loadoutType.GetMethod("TryResolve").Invoke(stock, resolve), Is.True);
                var spec = resolve[1];
                const float quality = .8f;
                float rpm = (float)RuntimeType("BattleTuning").GetMethod("LaunchRpm").Invoke(null, new[] { spec, (object)quality });
                var validate = RuntimeType("OnlineLaunchRules").GetMethod("TryValidateForSpec");
                object[] Request(float proposed, float q) => new[] { (object)proposed, 8f, 0f, q, spec,
                    Activator.CreateInstance(RuntimeType("LaunchSignature")) };
                var valid = Request(rpm, quality);
                Assert.That(validate.Invoke(null, valid), Is.True);
                Assert.That(valid[5].GetType().GetField("Rpm").GetValue(valid[5]), Is.EqualTo(rpm));
                Assert.That(validate.Invoke(null, Request(rpm + 20, quality)), Is.False);
                Assert.That(validate.Invoke(null, Request(1250f, quality)), Is.False);
                Assert.That(validate.Invoke(null, Request(float.NaN, quality)), Is.False);
                Assert.That(validate.Invoke(null, Request(rpm, 2f)), Is.False);
            }
            finally { DestroyCatalog(catalog); }
        }

        [Test]
        public void SnapshotRoundTripPreservesIndexedCombatTelemetry()
        {
            var state = Activator.CreateInstance(RuntimeType("TopState"));
            foreach (var pair in new[] { ("Rpm", 7000f), ("LastHitImpulse", .37f), ("RpmDecayPerSecond", 42f),
                ("TimeAlive", 55f), ("StaggerSeconds", .18f), ("HitMomentum", .6f) })
                state.GetType().GetField(pair.Item1).SetValue(state, pair.Item2);
            var snapshotType = RuntimeType("NetworkTopSnapshot");
            var snapshot = snapshotType.GetMethod("From").Invoke(null, new[] { state });
            Assert.That(snapshotType.GetMethod("ToState").Invoke(snapshot, null), Is.EqualTo(state));
        }

        static void Swap(Array array)
        {
            var first = array.GetValue(0);
            array.SetValue(array.GetValue(1), 0);
            array.SetValue(first, 1);
        }
    }
}
#endif
