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
    public sealed class DisplayBoundPreviewTests
    {
        static Type GameType(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static Type UiType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEngine.UI." + name, false)).First(t => t != null);
        static T Field<T>(object instance, string name) =>
            (T)instance.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(instance);

        [UnityTest]
        public IEnumerator RealPreviewResizesWithPhysicalUiRectAndKeepsTextureAndGeometry()
        {
            var host = new GameObject("Display preview test");
            var canvasObject = new GameObject("Physical preview test canvas", typeof(RectTransform), typeof(Canvas));
            var quality = GameType("Vfx.VfxQualitySettings");
            var tier = GameType("Vfx.VfxQualityTier");
            var originalTier = quality.GetProperty("Tier").GetValue(null);
            try
            {
                quality.GetMethod("SetTier").Invoke(null, new[] { Enum.Parse(tier, "High") });
                var preview = host.AddComponent(GameType("ModelPreview"));
                var catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
                Assert.NotNull(catalog);
                var model = Field<Array>(catalog, "Parts").Cast<object>()
                    .Where(p => p != null).Select(p => Field<GameObject>(p, "Model")).First(m => m);
                var texture = (RenderTexture)preview.GetType().GetMethod("ShowModel").Invoke(preview, new object[] { model });
                var camera = Field<Camera>(preview, "_camera");
                var stage = Field<Transform>(preview, "_stage");
                var root = Field<Transform>(preview, "_root");
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var frame = new GameObject("Preview frame", typeof(RectTransform)).GetComponent<RectTransform>();
                frame.SetParent(canvasObject.transform, false);
                frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
                frame.sizeDelta = new Vector2(480, 270);
                var imageObject = new GameObject("Preview image", typeof(RectTransform), typeof(CanvasRenderer));
                imageObject.transform.SetParent(frame, false);
                var raw = imageObject.AddComponent(UiType("RawImage"));
                raw.GetType().GetProperty("texture").SetValue(raw, texture);
                var fitter = (Behaviour)imageObject.AddComponent(UiType("AspectRatioFitter"));
                preview.GetType().GetMethod("BindPreview").Invoke(preview, new object[] { raw });
                Assert.IsFalse(fitter.enabled);

                foreach (var size in new[] { new Vector2(480, 270), new Vector2(270, 480), new Vector2(720, 300) })
                {
                    frame.sizeDelta = size;
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    yield return null;
                    Assert.IsTrue(texture.IsCreated());
                    Assert.AreSame(texture, raw.GetType().GetProperty("texture").GetValue(raw));
                    Assert.AreSame(texture, camera.targetTexture);
                    Assert.AreSame(stage, Field<Transform>(preview, "_stage"));
                    Assert.AreSame(root, Field<Transform>(preview, "_root"));
                    Assert.That(texture.width, Is.EqualTo(size.x).Within(1));
                    Assert.That(texture.height, Is.EqualTo(size.y).Within(1));
                    Assert.That(camera.aspect, Is.EqualTo(size.x / size.y).Within(.004f));
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!filter.sharedMesh) continue;
                        var bounds = filter.sharedMesh.bounds;
                        for (int x = -1; x <= 1; x += 2)
                        for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            var point = filter.transform.TransformPoint(bounds.center +
                                Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                            var view = camera.WorldToViewportPoint(point);
                            Assert.That(view.x, Is.InRange(0f, 1f), filter.name);
                            Assert.That(view.y, Is.InRange(0f, 1f), filter.name);
                        }
                    }
                }
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(canvasObject);
                quality.GetMethod("SetTier").Invoke(null, new[] { originalTier });
            }
            yield return null;
        }
    }
}
