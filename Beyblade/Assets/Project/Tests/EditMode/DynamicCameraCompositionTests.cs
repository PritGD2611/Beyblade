using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class DynamicCameraCompositionTests
    {
        static readonly Type Rig = Type.GetType("BeybladeCombat.ArenaCinematics, Assembly-CSharp", true);
        static readonly Type Phase = Type.GetType("BeybladeCombat.ArenaCameraPhase, Assembly-CSharp", true);

        static void Call(object rig, string name, params object[] args) =>
            Rig.GetMethod(name, BindingFlags.Public | BindingFlags.Instance).Invoke(rig, args);

        static void Tick(object rig, Camera camera, Vector3 a, Vector3 b, float dt, bool reduced = false) =>
            Call(rig, "Tick", camera, a, b, 0, reduced, true, dt);

        static object CreateRig()
        {
            var rig = Activator.CreateInstance(Rig, true);
            Call(rig, "Reset", 4.8f);
            Call(rig, "ObserveMotion", 0f, 0f, .35f, .42f);
            Call(rig, "SetPhase", Enum.Parse(Phase, "Battle"), -1);
            return rig;
        }

        [Test]
        public void AuthoredProfileLoads()
        {
            var type = Type.GetType("BeybladeCombat.Vfx.ArenaCameraProfile, Assembly-CSharp", true);
            Assert.NotNull(Resources.Load("Vfx/ArenaCameraProfile", type));
        }

        [Test]
        public void DefaultDynamicIsCloserAndLowerThanClassicWithBoundedSpeedBreathing()
        {
            var node = new GameObject("Composition test camera", typeof(Camera));
            try
            {
                var camera = node.GetComponent<Camera>();
                camera.aspect = 16f / 9f;
                var rig = CreateRig();
                Vector3 a = new Vector3(-.5f, 0, 0), b = new Vector3(.5f, 0, 0);
                Tick(rig, camera, a, b, 0f);
                Vector3 dynamicPosition = camera.transform.position;
                float dynamicFov = camera.fieldOfView;
                Call(rig, "ObserveMotion", 25f, 10f, .35f, .42f);
                for (int i = 0; i < 30; i++) Tick(rig, camera, a, b, .1f);
                Assert.That(camera.fieldOfView - dynamicFov, Is.InRange(2.45f, 2.501f));
                Call(rig, "ObserveMotion", float.NaN, float.PositiveInfinity, .35f, .42f);
                for (int i = 0; i < 30; i++) Tick(rig, camera, a, b, .1f);
                Assert.That(camera.fieldOfView, Is.EqualTo(dynamicFov).Within(.001f));

                Call(rig, "SetMode", false);
                Tick(rig, camera, a, b, 0f);
                Assert.That(dynamicPosition.y, Is.LessThan(camera.transform.position.y - 2f));
                Assert.That(dynamicPosition.magnitude, Is.LessThan(camera.transform.position.magnitude - 1f));
                Assert.That(camera.fieldOfView, Is.EqualTo(43f));
                Assert.That(camera.transform.position.y, Is.EqualTo(2.05f * 4.8f).Within(.001f));
            }
            finally { Object.DestroyImmediate(node); }
        }

        [TestCase(16f / 9f)]
        [TestCase(16f / 10f)]
        [TestCase(21f / 9f)]
        [TestCase(9f / 16f)]
        public void EverySmoothingStepFitsBothMovingTopEnvelopesAndHudMargins(float aspect)
        {
            var node = new GameObject("Composition test camera", typeof(Camera));
            try
            {
                var camera = node.GetComponent<Camera>();
                camera.aspect = aspect;
                var rig = CreateRig();
                Tick(rig, camera, Vector3.zero, Vector3.zero, 0f);
                // Abruptly change the authoritative positions to force an
                // immediate safety correction before smoothing can catch up.
                for (int i = 0; i < 96; i++)
                {
                    float angle = i * Mathf.PI / 24f;
                    Vector3 a = new Vector3(Mathf.Cos(angle) * 4.5f, .15f, Mathf.Sin(angle) * 4.5f);
                    Vector3 b = new Vector3(-Mathf.Cos(angle) * 4.3f, i % 3 == 0 ? 1.1f : .25f, -Mathf.Sin(angle) * 4.3f);
                    if (i % 4 == 1) b = new Vector3(a.x * .78f, b.y, a.z * .78f);
                    Call(rig, "ObserveMotion", 18f, 32f, .35f, .42f);
                    if (i % 11 == 0) Call(rig, "Impact", .14f);
                    Tick(rig, camera, a, b, i == 0 ? 0f : .016f);
                    AssertEnvelope(camera, a, .35f);
                    AssertEnvelope(camera, b, .42f);
                    AssertMarkerEnvelope(camera, a, .35f, 2.95f * .35f);
                    AssertMarkerEnvelope(camera, b, .42f, 4.55f * .42f);
                }
            }
            finally { Object.DestroyImmediate(node); }
        }

        static void AssertMarkerEnvelope(Camera camera, Vector3 root, float radius, float height)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 point = root + camera.transform.up * height +
                    camera.transform.right * (.8f * radius * side);
                Vector3 view = camera.WorldToViewportPoint(point);
                Assert.Greater(view.z, camera.nearClipPlane);
                Assert.That(view.x, Is.InRange(.0999f, .9001f));
                Assert.That(view.y, Is.InRange(.2599f, .7401f));
            }
        }

        static void AssertEnvelope(Camera camera, Vector3 root, float radius)
        {
            var center = root + Vector3.up * (.5f * radius);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var point = center + new Vector3(x * 1.35f, y * 1.05f, z * 1.35f) * radius;
                        Vector3 view = camera.WorldToViewportPoint(point);
                        Assert.Greater(view.z, camera.nearClipPlane);
                        Assert.That(view.x, Is.InRange(.0999f, .9001f));
                        Assert.That(view.y, Is.InRange(.2599f, .7401f));
                    }
        }

        [Test]
        public void ReducedMotionAndReplayIgnoreSpeedAndPriorLiveCameraHistory()
        {
            var node = new GameObject("Composition test camera", typeof(Camera));
            try
            {
                var camera = node.GetComponent<Camera>();
                camera.aspect = 16f / 9f;
                var rig = CreateRig();
                Vector3 a = new Vector3(-3f, .2f, 1f), b = new Vector3(4f, .2f, 0f);
                Call(rig, "ObserveMotion", 25f, 25f, .35f, .42f);
                Tick(rig, camera, a, b, .1f, true);
                var staticPosition = camera.transform.position;
                var staticRotation = camera.transform.rotation;
                Tick(rig, camera, b, a, .1f, true);
                Assert.AreEqual(staticPosition, camera.transform.position);
                Assert.That(Quaternion.Angle(staticRotation, camera.transform.rotation), Is.LessThan(.001f));
                Assert.AreEqual(43f, camera.fieldOfView);

                Call(rig, "SetPhase", Enum.Parse(Phase, "Replay"), -1);
                Tick(rig, camera, a, b, .1f);
                var replayPosition = camera.transform.position;
                var replayRotation = camera.transform.rotation;
                Tick(rig, camera, Vector3.one * 2f, Vector3.zero, .1f);
                Call(rig, "SetMode", false);
                Call(rig, "ObserveMotion", 0f, 0f, .35f, .42f);
                Tick(rig, camera, a, b, 0f);
                Assert.AreEqual(replayPosition, camera.transform.position);
                Assert.That(Quaternion.Angle(replayRotation, camera.transform.rotation), Is.LessThan(.001f));
                Assert.AreEqual(43f, camera.fieldOfView);
            }
            finally { Object.DestroyImmediate(node); }
        }
    }
}
