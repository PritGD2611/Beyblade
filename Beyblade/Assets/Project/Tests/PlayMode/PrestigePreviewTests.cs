using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // Exercises actual catalog mesh references, not stand-in top primitives.
    // Geometry/framing and lifecycle checks do not depend on a screenshot golden image.
    public sealed class PrestigePreviewTests
    {
        GameObject host;
        Component preview;

        static Type GameType(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BeybladeCombat." + name, false)).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, name);
            return type;
        }

        static T Field<T>(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, name);
            return (T)field.GetValue(target);
        }

        object Call(string name, params object[] args)
        {
            var method = preview.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .SingleOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v));
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(preview, args);
        }

        void Initialize()
        {
            host = new GameObject("Prestige preview test");
            preview = host.AddComponent(GameType("ModelPreview"));
        }

        static Array CatalogAssembly(out object catalog)
        {
            catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
            Assert.That(catalog, Is.Not.Null, "Actual published catalog required.");
            var parts = Field<Array>(catalog, "Parts");
            var selected = Array.CreateInstance(GameType("TopPart"), 3);
            string[] kinds = { "Blade", "Ratchet", "Tip" };
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                var part = parts.Cast<object>().FirstOrDefault(p =>
                    Field<object>(p, "Kind").ToString() == kind && Field<GameObject>(p, "Model") != null);
                Assert.That(part, Is.Not.Null, kind);
                selected.SetValue(part, i);
            }
            return selected;
        }

        static void CheckFraming(Camera camera, Transform stage)
        {
            foreach (var filter in stage.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!filter.sharedMesh) continue;
                var bound = filter.sharedMesh.bounds;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = filter.transform.TransformPoint(bound.center +
                        Vector3.Scale(bound.extents, new Vector3(x, y, z)));
                    var p = camera.WorldToViewportPoint(corner);
                    Assert.That(p.x, Is.InRange(.001f, .999f), filter.name + " horizontal clipping");
                    Assert.That(p.y, Is.InRange(.001f, .999f), filter.name + " vertical clipping");
                    Assert.That(p.z, Is.GreaterThan(camera.nearClipPlane));
                    Assert.That(p.z, Is.LessThan(camera.farClipPlane));
                }
            }
        }

        [UnityTest]
        public IEnumerator AssemblyShowcaseKeepsRealMeshHierarchyAndFramesDifferentAspects()
        {
            Initialize();
            try
            {
                var parts = CatalogAssembly(out var catalog);
                // The imported pedestal is optional; the procedural mesh fallback must also work.
                var pedestal = Field<GameObject>(catalog, "ShowcasePedestal");
                Call("SetShowcase", pedestal, false);
                var texture = (RenderTexture)Call("ShowParts", parts);
                Assert.That(texture.width, Is.GreaterThanOrEqualTo(1024));
                Assert.That(texture.height, Is.GreaterThanOrEqualTo(768));
                var root = Field<Transform>(preview, "_root");
                var stage = Field<Transform>(preview, "_stage");
                var camera = Field<Camera>(preview, "_camera");
                Assert.That(root.gameObject.activeInHierarchy, Is.True);
                Assert.That(root.childCount, Is.EqualTo(3));
                Assert.That(stage.Find("Showcase pedestal"), Is.Not.Null);
                Assert.That(stage.Find("Segmented holographic rings"), Is.Not.Null);
                Assert.That(stage.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(3));
                Assert.That(stage.GetComponentsInChildren<Light>(true).All(l => l.renderingLayerMask == 2), Is.True);
                Assert.That(stage.GetComponentInChildren<ReflectionProbe>(true).intensity, Is.GreaterThan(1f));
                var ringRenderer = stage.Find("Pedestal perimeter trace").GetComponent<MeshRenderer>();
                Assert.That(ringRenderer.sharedMaterial.GetColor("_EmissionColor").maxColorComponent, Is.LessThan(.6f));
                Assert.That(ringRenderer.transform.localScale.x, Is.LessThan(.8f));
                float height = 0;
                for (int i = 2; i >= 0; i--)
                {
                    var part = parts.GetValue(i);
                    var holder = root.GetChild(2 - i);
                    Assert.That(holder.name, Is.EqualTo(Field<string>(part, "DisplayName")));
                    Assert.That(holder.localPosition.y, Is.EqualTo(height).Within(.0001f));
                    var source = Field<GameObject>(part, "Model");
                    var expected = source.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(m => m).ToArray();
                    var actual = holder.GetComponentsInChildren<MeshFilter>(false).Select(f => f.sharedMesh).Where(m => m).ToArray();
                    Assert.That(expected.Length, Is.GreaterThan(0));
                    CollectionAssert.AreEquivalent(expected, actual);
                    CollectionAssert.AreEquivalent(
                        source.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials),
                        holder.GetComponentsInChildren<MeshRenderer>(false).SelectMany(r => r.sharedMaterials),
                        "Imported material references survive studio-only property overrides.");
                    float authoredRadius = Field<float>(part, "AuthoredVisualRadius");
                    if (authoredRadius > 0f)
                    {
                        float expectedScale = Field<float>(part, "Radius") / authoredRadius;
                        Assert.That(holder.localScale.x, Is.EqualTo(expectedScale).Within(.0001f),
                            "Authored radial envelope, not axis-aligned extent, determines physical fit.");
                        Assert.That(holder.localScale.z, Is.EqualTo(expectedScale).Within(.0001f));
                    }
                    height += Field<float>(part, "Height");
                }

                // 100/125% UI scales preserve fit; also verify substantially wider and
                // narrower physical targets with unchanged shared texture reference.
                foreach (float aspect in new[] { 4f / 3f, 1.65f, 2.4f, .72f })
                {
                    Call("SetPreviewAspect", aspect);
                    Assert.That(camera.targetTexture, Is.SameAs(texture));
                    Assert.That(camera.aspect, Is.EqualTo(texture.width / (float)texture.height).Within(.001f));
                    Assert.That(camera.aspect, Is.EqualTo(aspect).Within(.004f));
                    for (int i = 0; i < 8; i++)
                    {
                        // Exercise the full yaw envelope without waiting for a full revolution.
                        var yaw = preview.GetType().GetField("_yaw", BindingFlags.NonPublic | BindingFlags.Instance);
                        var phase = preview.GetType().GetField("_phase", BindingFlags.NonPublic | BindingFlags.Instance);
                        var pose = preview.GetType().GetMethod("Pose", BindingFlags.NonPublic | BindingFlags.Instance);
                        yaw.SetValue(preview, i * 45f);
                        phase.SetValue(preview, i % 2 == 0 ? Mathf.PI * .5f : Mathf.PI * 1.5f);
                        pose.Invoke(preview, null);
                        CheckFraming(camera, stage);
                    }
                }
                Call("SetReducedMotion", true);
                var rotation = root.rotation;
                var position = root.position;
                yield return null;
                yield return null;
                Assert.That(Quaternion.Angle(rotation, root.rotation), Is.LessThan(.01f));
                Assert.That(Vector3.Distance(position, root.position), Is.LessThan(.0001f));
                Call("SetHighContrast", true);
                Assert.That(camera.backgroundColor.r, Is.LessThan(.02f));
                Call("SetReducedMotion", false);
                float end = Time.realtimeSinceStartup + 2f;
                while (Quaternion.Angle(rotation, root.rotation) < .25f && Time.realtimeSinceStartup < end)
                    yield return null;
                Assert.That(Quaternion.Angle(rotation, root.rotation), Is.GreaterThanOrEqualTo(.25f));
                Call("Hide");
                Assert.That(camera.enabled, Is.False);
                Assert.That(stage.gameObject.activeInHierarchy, Is.False);
            }
            finally { if (host) Object.Destroy(host); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OrdinaryPreviewAndFallbackDoNotLeakSceneComponentsOrCameraSettings()
        {
            Initialize();
            GameObject source = null;
            GameObject mainObject = null;
            try
            {
                var main = Camera.main;
                if (!main)
                {
                    mainObject = new GameObject("Preview test main camera", typeof(Camera));
                    mainObject.tag = "MainCamera";
                    main = mainObject.GetComponent<Camera>();
                }
                int mask = main.cullingMask;
                var clear = main.clearFlags;
                var ambient = RenderSettings.ambientLight;
                var parts = CatalogAssembly(out _);
                Call("SetShowcase", null, false);
                var rt = (RenderTexture)Call("ShowParts", parts);
                var stage = Field<Transform>(preview, "_stage");
                Assert.That(stage.Find("Showcase pedestal").Find("Lower alloy disc"), Is.Not.Null);
                var ring = stage.Find("Pedestal perimeter trace").GetComponent<MeshFilter>().sharedMesh;
                var ringMaterial = stage.Find("Pedestal perimeter trace").GetComponent<MeshRenderer>().sharedMaterial;
                var assembly = Field<Transform>(preview, "_root");
                Call("Hide");
                Assert.That(Call("ShowParts", parts.Clone()), Is.SameAs(rt));
                Assert.That(Field<Transform>(preview, "_root"), Is.SameAs(assembly),
                    "A menu-only refresh reuses the existing live assembly.");
                Assert.That(assembly.gameObject.activeInHierarchy, Is.True);
                var probe = stage.GetComponentInChildren<ReflectionProbe>(true);
                Assert.That(probe, Is.Not.Null);
                Assert.That(probe.mode, Is.EqualTo(ReflectionProbeMode.Custom));
                var environment = probe.customBakedTexture as Cubemap;
                Assert.That(environment, Is.Not.Null);
                Assert.That(environment.width, Is.EqualTo(32));
                Assert.That(environment.mipmapCount, Is.GreaterThan(1));
                // In a graphics-enabled runner confirm the actual offscreen camera
                // produced mesh pixels, not a uniform background render.
                yield return null;
                yield return null;
                yield return null;
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    var small = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32);
                    var previous = RenderTexture.active;
                    var pixels = new Texture2D(64, 64, TextureFormat.RGB24, false);
                    try
                    {
                        Graphics.Blit(rt, small);
                        RenderTexture.active = small;
                        pixels.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                        pixels.Apply();
                        var colors = pixels.GetPixels32();
                        var background = colors[0];
                        int changed = colors.Count(c => Mathf.Abs(c.r - background.r) +
                            Mathf.Abs(c.g - background.g) + Mathf.Abs(c.b - background.b) > 25);
                        Assert.That(changed, Is.GreaterThan(40), "Preview RT contains rendered mesh detail.");
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        RenderTexture.ReleaseTemporary(small);
                        Object.Destroy(pixels);
                    }
                }
                Assert.That(stage.GetComponentsInChildren<Light>(true).All(l => !l.enabled), Is.True);
                Assert.That(stage.GetComponentsInChildren<MeshRenderer>(false).All(r => r.forceRenderingOff), Is.True);
                Assert.That(main.cullingMask, Is.EqualTo(mask));
                Assert.That(main.clearFlags, Is.EqualTo(clear));
                Assert.That(RenderSettings.ambientLight, Is.EqualTo(ambient));

                // A source object with scene-only components must clone only its mesh.
                source = GameObject.CreatePrimitive(PrimitiveType.Cube);
                source.name = "Ordinary source";
                source.transform.position = new Vector3(4, 2, 1);
                var strayCamera = source.AddComponent<Camera>(); strayCamera.enabled = false;
                var strayLight = source.AddComponent<Light>(); strayLight.enabled = false;
                source.AddComponent<AudioSource>().enabled = false;
                source.SetActive(false);
                Assert.That(Call("ShowModel", source), Is.SameAs(rt));
                var ordinary = Field<Transform>(preview, "_root");
                stage = Field<Transform>(preview, "_stage");
                Assert.That(stage.Find("Showcase pedestal"), Is.Null);
                Assert.That(stage.GetComponentInChildren<ReflectionProbe>(true).customBakedTexture, Is.SameAs(environment),
                    "Studio cubemap is reused across selections, not regenerated per frame.");
                Assert.That(ordinary.GetComponentsInChildren<MeshFilter>(false).Single().sharedMesh,
                    Is.SameAs(source.GetComponent<MeshFilter>().sharedMesh));
                Assert.That(ordinary.GetComponentsInChildren<Collider>(true).Length, Is.Zero);
                Assert.That(ordinary.GetComponentsInChildren<Camera>(true).Length, Is.Zero);
                Assert.That(ordinary.GetComponentsInChildren<Light>(true).Length, Is.Zero);
                Assert.That(ordinary.GetComponentsInChildren<AudioSource>(true).Length, Is.Zero);
                CheckFraming(Field<Camera>(preview, "_camera"), stage);

                Call("ShowParts", parts);
                var rebuilt = Field<Transform>(preview, "_stage");
                Assert.That(rebuilt.Find("Pedestal perimeter trace").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(ring));
                Assert.That(rebuilt.Find("Pedestal perimeter trace").GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(ringMaterial));

                // Explicit normal assembly mode and single part stay distinct from showcase.
                Call("ShowParts", parts, false);
                Assert.That(Field<Transform>(preview, "_stage").Find("Showcase pedestal"), Is.Null);
                var single = Array.CreateInstance(GameType("TopPart"), 1);
                single.SetValue(parts.GetValue(0), 0);
                Call("ShowParts", single);
                Assert.That(Field<Transform>(preview, "_root").childCount, Is.EqualTo(1));
                Assert.That(Field<Transform>(preview, "_stage").Find("Showcase pedestal"), Is.Null);
                Assert.That(main.cullingMask, Is.EqualTo(mask));
                Call("Hide");
            }
            finally
            {
                if (source) Object.Destroy(source);
                if (mainObject) Object.Destroy(mainObject);
                if (host) Object.Destroy(host);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator QualityChangesReduceRealStudioWorkWithoutReplacingTheAssembly()
        {
            var quality = GameType("Vfx.VfxQualitySettings");
            var tier = GameType("Vfx.VfxQualityTier");
            var oldTier = quality.GetProperty("Tier").GetValue(null);
            var oldPost = (bool)quality.GetProperty("PostFxEnabled").GetValue(null);
            void SetTier(string name) => quality.GetMethod("SetTier").Invoke(null, new[] { Enum.Parse(tier, name) });
            Initialize();
            try
            {
                SetTier("High");
                var parts = CatalogAssembly(out _);
                var rt = (RenderTexture)Call("ShowParts", parts);
                var root = Field<Transform>(preview, "_root");
                var stage = Field<Transform>(preview, "_stage");
                var camera = Field<Camera>(preview, "_camera");
                var orbit = stage.Find("Studio orbit motes").GetComponent<MeshFilter>();
                var cone = stage.Find("Studio soft light cone").GetComponent<MeshRenderer>();
                var reflection = stage.Find("Studio reflection approximation").GetComponent<MeshRenderer>();
                var burst = stage.Find("Studio equipment swap burst").GetComponent<MeshRenderer>();
                var high = orbit.sharedMesh;
                int highWidth = rt.width, highHeight = rt.height;
                Assert.That(high.vertexCount, Is.EqualTo(64));
                Assert.That(cone.enabled, Is.True);
                Assert.That(reflection.enabled, Is.True);

                SetTier("Low");
                var low = orbit.sharedMesh;
                Assert.That(low.vertexCount, Is.EqualTo(16));
                Assert.That(cone.enabled, Is.False);
                Assert.That(reflection.enabled, Is.False);
                Assert.That(burst.enabled, Is.False);
                Assert.That(rt.width, Is.LessThan(highWidth));
                Assert.That(rt.height, Is.LessThan(highHeight));
                Assert.That(rt.antiAliasing, Is.EqualTo(1));
                Assert.That(camera.targetTexture, Is.SameAs(rt));
                Assert.That(Field<Transform>(preview, "_root"), Is.SameAs(root));
                Assert.That(Field<Transform>(preview, "_stage"), Is.SameAs(stage));
                Assert.That(root.childCount, Is.EqualTo(3));

                SetTier("Medium");
                Assert.That(orbit.sharedMesh.vertexCount, Is.EqualTo(32));
                Assert.That(cone.enabled, Is.False);
                SetTier("Ultra");
                Assert.That(orbit.sharedMesh.vertexCount, Is.EqualTo(96));
                Assert.That(cone.enabled, Is.True);
                SetTier("High");
                Assert.That(orbit.sharedMesh, Is.SameAs(high));
                Assert.That(rt.width, Is.EqualTo(highWidth));
                Assert.That(rt.height, Is.EqualTo(highHeight));
                Call("Hide");
                SetTier("Low");
                Assert.That(Call("ShowParts", parts.Clone()), Is.SameAs(rt));
                Assert.That(Field<Transform>(preview, "_root"), Is.SameAs(root));
                Assert.That(orbit.sharedMesh, Is.SameAs(low));
                Assert.That(rt.width, Is.LessThan(highWidth));
                CheckFraming(camera, stage);
                Call("Hide");
            }
            finally
            {
                if (host) { host.SetActive(false); Object.Destroy(host); }
                quality.GetMethod("SetTier").Invoke(null, new[] { oldTier });
                quality.GetMethod("SetPostFx").Invoke(null, new object[] { oldPost });
            }
            yield return null;
        }
    }
}
