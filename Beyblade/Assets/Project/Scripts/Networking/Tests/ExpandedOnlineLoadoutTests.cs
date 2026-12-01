#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class ExpandedOnlineLoadoutTests
    {
        static Type Api(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static readonly Type Loadout = Api("OnlineLoadout");
        static readonly Type Direction = Api("SpinDirection");
        static readonly FieldInfo PartsField = Api("CombatCatalog").GetField("Parts");
        static readonly MethodInfo ResolveMethod = Loadout.GetMethod("TryResolve");
        const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;

        static ScriptableObject Published()
        {
            var catalog = AssetDatabase.LoadAssetAtPath("Assets/Project/Resources/CombatCatalog.asset",
                Api("CombatCatalog")) as ScriptableObject;
            Assert.That(catalog, Is.Not.Null, "Online tests require the published catalog asset");
            Assert.That(Parts(catalog).Length, Is.EqualTo(16));
            return catalog;
        }

        static Array Parts(object catalog) => (Array)PartsField.GetValue(catalog);
        static string Id(Array parts, int index)
        {
            var part = parts.GetValue(index);
            return (string)part.GetType().GetField("Id").GetValue(part);
        }

        static bool Resolve(object catalog, int blade, int ratchet, int tip, int spin, out object spec)
        {
            var choice = Activator.CreateInstance(Loadout, new object[] { blade, ratchet, tip, Enum.ToObject(Direction, spin) });
            var args = new object[] { catalog, null };
            bool accepted = (bool)ResolveMethod.Invoke(choice, args);
            spec = args[1];
            return accepted;
        }

        [Test]
        public void EveryPublishedBladeIsSelectableWithEveryUnderbodyAndDirection()
        {
            var catalog = Published();
            var parts = Parts(catalog);
            // Global indices are noncontiguous: ratchets/tips remain at 4-9.
            foreach (int blade in new[] { 0, 1, 2, 3, 10, 11, 12, 13, 14, 15 })
            for (int ratchet = 4; ratchet <= 6; ratchet++)
            for (int tip = 7; tip <= 9; tip++)
            foreach (int spin in new[] { -1, 1 })
            {
                string label = $"{Id(parts, blade)}/{Id(parts, ratchet)}/{Id(parts, tip)}/{spin}";
                Assert.That(Resolve(catalog, blade, ratchet, tip, spin, out var spec), Is.True, label);
                var expected = catalog.GetType().GetMethod("Assemble").Invoke(catalog, new[] {
                    parts.GetValue(blade), parts.GetValue(ratchet), parts.GetValue(tip), Enum.ToObject(Direction, spin) });
                Assert.That(spec, Is.EqualTo(expected), label);
            }
        }

        [TestCase(-1, 4, 8, 1)]
        [TestCase(16, 4, 8, 1)]
        [TestCase(int.MaxValue, 4, 8, 1)]
        [TestCase(4, 4, 8, 1)]
        [TestCase(9, 4, 8, 1)]
        [TestCase(15, 10, 8, 1)]
        [TestCase(15, 4, 15, 1)]
        [TestCase(15, -1, 8, 1)]
        [TestCase(15, 4, 16, 1)]
        [TestCase(15, 4, 8, 0)]
        [TestCase(15, 4, 8, 2)]
        public void InvalidExpandedChoicesFailSharedClientAndAuthorityValidation(int blade, int ratchet, int tip, int spin)
        {
            Assert.That(Resolve(Published(), blade, ratchet, tip, spin, out _), Is.False);
        }

        [Test]
        public void StockRemainsLegacyAndLegacyAdmissionTokenIsRefused()
        {
            var catalog = Published();
            var stock = Loadout.GetMethod("Stock", InternalStatic).Invoke(null, new object[] { catalog });
            Assert.That(Loadout.GetField("Blade").GetValue(stock), Is.EqualTo(0));
            Assert.That(Loadout.GetField("Ratchet").GetValue(stock), Is.EqualTo(4));
            Assert.That(Loadout.GetField("Tip").GetValue(stock), Is.EqualTo(8));
            Assert.That(Loadout.GetField("Direction").GetValue(stock), Is.EqualTo(Enum.ToObject(Direction, 1)));

            // Clone only the container. The actual published assets are never changed.
            var legacy = Object.Instantiate(catalog);
            try
            {
                Array legacyParts = Array.CreateInstance(Api("TopPart"), 10);
                Array.Copy(Parts(catalog), legacyParts, 10);
                PartsField.SetValue(legacy, legacyParts);
                var compatibility = Api("OnlineCompatibility");
                var digest = compatibility.GetMethod("ComputeDigest", InternalStatic);
                var matches = compatibility.GetMethod("TokenMatches", InternalStatic);
                byte[] current = (byte[])digest.Invoke(null, new object[] { catalog });
                byte[] old = (byte[])digest.Invoke(null, new object[] { legacy });
                Assert.That((bool)matches.Invoke(null, new object[] { current, (byte[])current.Clone() }), Is.True);
                Assert.That((bool)matches.Invoke(null, new object[] { current, old }), Is.False);
                Assert.That((bool)matches.Invoke(null, new object[] { old, current }), Is.False);
                Assert.That(Resolve(legacy, 10, 4, 8, 1, out _), Is.False);
            }
            finally { Object.DestroyImmediate(legacy); }
        }
    }
}
#endif
