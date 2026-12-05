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
    // Exercise actual legacy uGUI text generation at fractional canvas scales,
    // including the 125% virtual matrix failure, rather than synthetic metrics.
    public sealed class DisplayTextMeasurementTests
    {
        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static void Set(Component target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        static T Read<T>(object measurement, string field) => (T)measurement.GetType().GetField(field).GetValue(measurement);
        static object Measure(Component text) => Resolve("BeybladeCombat.OfflineRegression")
            .GetMethod("MeasureLayoutText", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { text });

        [UnityTest]
        public IEnumerator BestFitMatchesFixedFontGeometryAtFractionalCanvasScales()
        {
            var root = new GameObject("Text measurement canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var child = new GameObject("Settings heading", typeof(RectTransform));
                child.transform.SetParent(root.transform, false);
                var rect = child.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(631.6f, 40f);
                var text = child.AddComponent(Resolve("UnityEngine.UI.Text"));
                Set(text, "font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                Set(text, "fontSize", 27);
                Set(text, "fontStyle", FontStyle.Bold);
                Set(text, "text", "02  /  GRAPHICS & GAMEPLAY");
                Set(text, "horizontalOverflow", HorizontalWrapMode.Wrap);
                Set(text, "verticalOverflow", VerticalWrapMode.Truncate);
                Set(text, "resizeTextMinSize", 27);
                Set(text, "resizeTextMaxSize", 27);
                foreach (float scale in new[] { .75f, 1f, 4f / 3f, 5f / 3f, 2f })
                {
                    canvas.scaleFactor = scale;
                    rect.sizeDelta = new Vector2(631.6f, 40f);
                    Set(text, "fontSize", 27);
                    Set(text, "resizeTextMinSize", 27);
                    Set(text, "resizeTextMaxSize", 27);
                    Set(text, "text", "02  /  GRAPHICS & GAMEPLAY");
                    Set(text, "resizeTextForBestFit", false);
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    object fixedSize = Measure(text);
                    Set(text, "resizeTextForBestFit", true);
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    object bestFit = Measure(text);
                    string diagnostic = Read<string>(bestFit, "Diagnostic");
                    Assert.That(Read<bool>(fixedSize, "Overflow"), Is.False, "Fixed heading fits at scale " + scale);
                    Assert.That(Read<bool>(bestFit, "Overflow"), Is.False, diagnostic);
                    Assert.That(Read<bool>(bestFit, "TooSmall"), Is.False, diagnostic);
                    Assert.That(Read<float>(bestFit, "PhysicalFont"), Is.EqualTo(27f * scale).Within(1.1f), diagnostic);
                    Assert.That(Read<float>(bestFit, "Height"), Is.EqualTo(Read<float>(fixedSize, "Height")).Within(2f), diagnostic);
                    // Width includes cumulative character advances; a single
                    // raster-size rounding step can change several pixels.
                    Assert.That(Read<float>(bestFit, "Width"), Is.EqualTo(Read<float>(fixedSize, "Width")).Within(18f), diagnostic);
                    Assert.That(diagnostic, Does.Contain("cachedFit=").And.Contain("glyphBounds="));

                    // Duel RPM line from the first virtual cell. Unlike the
                    // heading this uses the actual variable best-fit range.
                    rect.sizeDelta = new Vector2(666.4f, 41f);
                    Set(text, "fontSize", 34);
                    Set(text, "resizeTextMinSize", 20);
                    Set(text, "resizeTextMaxSize", 34);
                    Set(text, "text", "7,306 RPM");
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    var rpm = Measure(text);
                    diagnostic = Read<string>(rpm, "Diagnostic");
                    Assert.That(Read<bool>(rpm, "Overflow"), Is.False, diagnostic);
                    Assert.That(Read<float>(rpm, "PhysicalFont"), Is.InRange(20f * scale - 1f, 34f * scale + 1f), diagnostic);
                }
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GenuineTruncationOverflowAndSmallFontStillFail()
        {
            var root = new GameObject("Clipping measurement canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.scaleFactor = 5f / 3f;
                var child = new GameObject("Clipping probe", typeof(RectTransform));
                child.transform.SetParent(root.transform, false);
                var rect = child.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(300, 18);
                var text = child.AddComponent(Resolve("UnityEngine.UI.Text"));
                Set(text, "font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                Set(text, "fontSize", 24);
                Set(text, "resizeTextMinSize", 24);
                Set(text, "resizeTextMaxSize", 24);
                Set(text, "resizeTextForBestFit", true);
                Set(text, "text", "First line\nSecond line\nThird line");
                Set(text, "verticalOverflow", VerticalWrapMode.Truncate);
                Set(text, "horizontalOverflow", HorizontalWrapMode.Wrap);
                Canvas.ForceUpdateCanvases();
                yield return null;
                var clipped = Measure(text);
                Assert.That(Read<bool>(clipped, "Overflow"), Is.True, Read<string>(clipped, "Diagnostic"));
                rect.sizeDelta = new Vector2(30, 100);
                Set(text, "text", "A deliberately long horizontal label");
                Set(text, "horizontalOverflow", HorizontalWrapMode.Overflow);
                Canvas.ForceUpdateCanvases();
                yield return null;
                var wide = Measure(text);
                Assert.That(Read<bool>(wide, "Overflow"), Is.True, Read<string>(wide, "Diagnostic"));
                // An explicit logical rich-text size must not be downscaled
                // by the raster-space path. Production HUD labels are plain.
                rect.sizeDelta = new Vector2(300, 35);
                Set(text, "horizontalOverflow", HorizontalWrapMode.Wrap);
                Set(text, "supportRichText", true);
                Set(text, "text", "<size=70>Large</size>");
                Canvas.ForceUpdateCanvases();
                yield return null;
                var rich = Measure(text);
                Assert.That(Read<bool>(rich, "Overflow"), Is.True, Read<string>(rich, "Diagnostic"));
                rect.sizeDelta = new Vector2(300, 100);
                Set(text, "text", "Small font");
                Set(text, "resizeTextForBestFit", false);
                Set(text, "fontSize", 5);
                Canvas.ForceUpdateCanvases();
                yield return null;
                var small = Measure(text);
                Assert.That(Read<bool>(small, "TooSmall"), Is.True, Read<string>(small, "Diagnostic"));
                Assert.That(Read<bool>(small, "Overflow"), Is.False, Read<string>(small, "Diagnostic"));
            }
            finally { Object.Destroy(root); }
            yield return null;
        }
    }
}
