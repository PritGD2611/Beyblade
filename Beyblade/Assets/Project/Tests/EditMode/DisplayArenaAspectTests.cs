using System;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class DisplayArenaAspectTests
    {
        static readonly Type MathType = Type.GetType("BeybladeCombat.ArenaAspect, Assembly-CSharp", true);
        static float Fov(float baseline, float aspect) =>
            (float)MathType.GetMethod("VerticalFov").Invoke(null, new object[] { baseline, aspect });
        static Rect Fit(Rect rect, float aspect) =>
            (Rect)MathType.GetMethod("LockedViewport").Invoke(null, new object[] { rect, aspect });
        static float Horizontal(float vertical, float aspect) =>
            2f * Mathf.Atan(Mathf.Tan(vertical * .5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;

        [TestCase(5f / 4f)]
        [TestCase(4f / 3f)]
        [TestCase(16f / 10f)]
        [TestCase(.9f)]
        public void NarrowProjectionPreservesAuthoredHorizontalCoverage(float aspect)
        {
            float fov = Fov(43f, aspect);
            Assert.Greater(fov, 43f);
            Assert.That(Horizontal(fov, aspect), Is.EqualTo(Horizontal(43f, 16f / 9f)).Within(.01f));
        }

        [TestCase(16f / 9f)]
        [TestCase(21f / 9f)]
        public void OrdinaryWideProjectionPreservesVerticalComposition(float aspect)
        {
            Assert.AreEqual(43f, Fov(43f, aspect));
        }

        [TestCase(32f / 9f)]
        [TestCase(8f)]
        [TestCase(3f / 4f)]
        [TestCase(.25f)]
        public void ExtremeProjectionIsFiniteAndBounded(float aspect)
        {
            float fov = Fov(43f, aspect);
            Assert.That(fov, Is.InRange(.01f, 80.001f));
            Assert.That(Horizontal(fov, aspect), Is.LessThanOrEqualTo(105.001f));
        }

        [TestCase(5f / 4f)]
        [TestCase(16f / 9f)]
        [TestCase(21f / 9f)]
        [TestCase(32f / 9f)]
        [TestCase(3f / 4f)]
        public void LockFitsCenteredWithoutStretchOrCropping(float aspect)
        {
            var outer = new Rect(.13f, .07f, .72f, .81f);
            Rect fitted = Fit(outer, aspect);
            Assert.That(aspect * fitted.width / fitted.height, Is.EqualTo(16f / 9f).Within(.0001f));
            Assert.That(fitted.center.x, Is.EqualTo(outer.center.x).Within(.0001f));
            Assert.That(fitted.center.y, Is.EqualTo(outer.center.y).Within(.0001f));
            Assert.That(fitted.width, Is.LessThanOrEqualTo(outer.width + .0001f));
            Assert.That(fitted.height, Is.LessThanOrEqualTo(outer.height + .0001f));
            Assert.IsTrue(Mathf.Approximately(fitted.width, outer.width) ||
                Mathf.Approximately(fitted.height, outer.height));
        }

        static void Testbed(Rect safePixels, int width, int height, out Rect camera, out Rect panel)
        {
            object[] args = { safePixels, width, height, null, null };
            MathType.GetMethod("TestbedLayout").Invoke(null, args);
            camera = (Rect)args[3];
            panel = (Rect)args[4];
        }

        [TestCase(1920, 1080)]
        [TestCase(1000, 600)]
        [TestCase(1280, 1024)]
        public void TestbedPreservesOrdinarySideSplit(int width, int height)
        {
            Testbed(new Rect(0, 0, width, height), width, height, out Rect camera, out Rect panel);
            Assert.AreEqual(new Rect(0, 0, .62f, 1), camera);
            Assert.That(panel.xMin, Is.EqualTo(.625f).Within(.0001f));
            Assert.That(panel.xMax, Is.EqualTo(.995f).Within(.0001f));
        }

        [TestCase(2560, 1080)]
        [TestCase(3840, 1080)]
        [TestCase(900, 1200)]
        [TestCase(1024, 1024)]
        public void TestbedCameraAndControlsNeverOverlapWithinCentralSafeArea(int width, int height)
        {
            // Use the same 2:1 central-safe cap as the runtime HUD and arena.
            float safeWidth = Mathf.Min(width, height * 2f);
            var safePixels = new Rect((width - safeWidth) * .5f, 0, safeWidth, height);
            Testbed(safePixels, width, height, out Rect camera, out Rect panel);
            var cameraPixels = new Rect(camera.x * width, camera.y * height, camera.width * width, camera.height * height);
            var panelPixels = new Rect(safePixels.x + panel.x * safePixels.width, safePixels.y + panel.y * safePixels.height,
                panel.width * safePixels.width, panel.height * safePixels.height);
            Assert.IsFalse(cameraPixels.Overlaps(panelPixels), "Camera and controls must use the same physical safe area");
            Assert.That(cameraPixels.xMin, Is.GreaterThanOrEqualTo(safePixels.xMin - .01f));
            Assert.That(cameraPixels.xMax, Is.LessThanOrEqualTo(safePixels.xMax + .01f));
            Assert.That(cameraPixels.yMin, Is.GreaterThanOrEqualTo(safePixels.yMin - .01f));
            Assert.That(cameraPixels.yMax, Is.LessThanOrEqualTo(safePixels.yMax + .01f));
            if (width < height * 1.25f)
            {
                Assert.That(panelPixels.width, Is.GreaterThan(width * .90f));
                Assert.That(cameraPixels.yMin, Is.GreaterThan(panelPixels.yMax));
            }
            else
                Assert.That(panelPixels.xMin, Is.GreaterThan(cameraPixels.xMax));
        }

        [Test]
        public void TestbedHonorsOffsetSafeArea()
        {
            var safe = new Rect(160, 70, 1500, 900);
            Testbed(safe, 1920, 1080, out Rect camera, out Rect panel);
            Assert.That(camera.xMin * 1920, Is.EqualTo(safe.xMin).Within(.01f));
            Assert.That(camera.yMin * 1080, Is.EqualTo(safe.yMin).Within(.01f));
            Assert.That(camera.yMax * 1080, Is.EqualTo(safe.yMax).Within(.01f));
            Assert.That(camera.xMax * 1920, Is.LessThan(safe.xMin + panel.xMin * safe.width));
        }
    }
}
