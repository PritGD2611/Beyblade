using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class PreviewStudioSwapTests
    {
        static Type GameType(string name) =>
            Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);

        static object Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);

        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);

        [UnityTest]
        public IEnumerator RealEquipmentChangesReuseStudioAssetsAndRespectAccessibility()
        {
            var shader = Resources.Load<Shader>("BCSPreviewStudio");
            Assume.That(shader && shader.isSupported, "Supported graphical URP device required");
            var host = new GameObject("Studio swap test");
            try
            {
                var preview = host.AddComponent(GameType("ModelPreview"));
                var catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
                var parts = ((Array)Field(catalog, "Parts")).Cast<object>()
                    .Where(p => (GameObject)Field(p, "Model") != null).ToArray();
                var assembly = Array.CreateInstance(GameType("TopPart"), 3);
                string[] kinds = { "Blade", "Ratchet", "Tip" };
                for (int i = 0; i < kinds.Length; i++)
                    assembly.SetValue(parts.First(p => Field(p, "Kind").ToString() == kinds[i]), i);
                var alternate = (Array)assembly.Clone();
                alternate.SetValue(parts.First(p => Field(p, "Kind").ToString() == "Blade" &&
                    !ReferenceEquals(p, assembly.GetValue(0))), 0);

                Call(preview, "ShowParts", assembly);
                var studio = Field(preview, "_studioVfx");
                float Remaining() => (float)studio.GetType().GetProperty("SwapRemaining").GetValue(studio);
                Transform Stage() => (Transform)Field(preview, "_stage");
                MeshRenderer Burst() => Stage().Find("Studio equipment swap burst").GetComponent<MeshRenderer>();
                Assert.That(Remaining(), Is.Zero);
                var stage = Stage();
                var orbitMesh = stage.Find("Studio orbit motes").GetComponent<MeshFilter>().sharedMesh;
                var burstMesh = stage.Find("Studio equipment swap burst").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(orbitMesh.vertexCount, Is.EqualTo(16*4));
                Assert.That(burstMesh.vertexCount, Is.EqualTo(12*4));
                Assert.That(stage.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(3));
                Assert.That(stage.GetComponentsInChildren<ParticleSystem>(true), Is.Empty);
                Assert.That(((Transform)Field(preview, "_root")).childCount, Is.EqualTo(3));

                Call(preview, "Hide");
                Call(preview, "ShowParts", (Array)assembly.Clone());
                Assert.That(Stage(), Is.SameAs(stage));
                Assert.That(Remaining(), Is.Zero);
                Call(preview, "Hide");
                Call(preview, "ShowParts", alternate);
                Assert.That(Remaining(), Is.GreaterThan(0f));
                Assert.That(Burst().enabled, Is.True);
                Assert.That(Stage().Find("Studio orbit motes").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(orbitMesh));
                Assert.That(Stage().Find("Studio equipment swap burst").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(burstMesh));
                var imported = (Transform)Field(preview, "_root");
                var original = (GameObject)Field(alternate.GetValue(0), "Model");
                CollectionAssert.AreEquivalent(original.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh),
                    imported.GetChild(2).GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh));
                Call(studio, "Tick", 1f, false);
                Assert.That(Remaining(), Is.Zero);
                Assert.That(Burst().enabled, Is.False);

                Call(preview, "SetHighContrast", true);
                Call(preview, "ShowParts", assembly);
                Assert.That(Remaining(), Is.Zero);
                Call(preview, "SetHighContrast", false);
                Call(preview, "SetReducedMotion", true);
                Call(preview, "ShowParts", alternate);
                Assert.That(Remaining(), Is.Zero);
                var orbit = Stage().Find("Studio orbit motes");
                var rotation = orbit.localRotation;
                yield return null;
                Assert.That(Quaternion.Angle(rotation, orbit.localRotation), Is.LessThan(.001f));
                Call(preview, "SetReducedMotion", false);
                Call(preview, "ShowParts", assembly);
                Assert.That(Remaining(), Is.GreaterThan(0f));
                Call(preview, "Hide");
                Assert.That(Remaining(), Is.Zero);
                Assert.That(Stage().gameObject.activeInHierarchy, Is.False);
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
