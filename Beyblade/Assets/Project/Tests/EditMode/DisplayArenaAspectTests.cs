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
    }
}
