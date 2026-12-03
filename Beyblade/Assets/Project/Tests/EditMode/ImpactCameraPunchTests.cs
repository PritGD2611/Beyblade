using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class ImpactCameraPunchTests
    {
        static readonly Type CinematicsType = Type.GetType("BeybladeCombat.ArenaCinematics, Assembly-CSharp", true);
        static readonly Type PhaseType = Type.GetType("BeybladeCombat.ArenaCameraPhase, Assembly-CSharp", true);
        static void Call(object owner, string name, params object[] args) =>
            CinematicsType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public).Invoke(owner, args);
        static void Tick(object owner, Camera camera, float dt, bool reduced = false, bool shake = true) =>
            Call(owner, "Tick", camera, Vector3.zero, Vector3.zero, 0, reduced, shake, dt);

        [Test]
        public void HeavyPunchIsBoundedAndClearRestoresPoseWithoutAnotherTick()
        {
            var node = new GameObject("Test visual camera", typeof(Camera));
            try
            {
                var camera = node.GetComponent<Camera>();
                // These assertions measure authored 16:9 punch amplitude, not
                // the current Editor Game view's independent aspect setting.
                camera.aspect = 16f / 9f;
                var owner = Activator.CreateInstance(CinematicsType, true);
                Call(owner, "Reset", 4.8f);
                Call(owner, "SetPhase", Enum.Parse(PhaseType, "Battle"), -1);
                Tick(owner, camera, 0f);
                var baseline = camera.transform.position;
                var baselineRotation = camera.transform.rotation;
                float fov = camera.fieldOfView, timeScale = Time.timeScale;

                Call(owner, "Impact", float.NaN);
                Call(owner, "Impact", float.PositiveInfinity);
                Call(owner, "Impact", .012f);
                Tick(owner, camera, 0f);
                Assert.AreEqual(baseline, camera.transform.position);
                Assert.AreEqual(fov, camera.fieldOfView);

                Call(owner, "Impact", 100f);
                Tick(owner, camera, 0f);
                Assert.That(Vector3.Distance(baseline, camera.transform.position), Is.InRange(.15f, .16001f));
                Assert.That(camera.fieldOfView - fov, Is.InRange(1.19f, 1.20001f));
                Assert.That(Quaternion.Angle(baselineRotation, camera.transform.rotation), Is.LessThan(.001f));
                Call(owner, "ClearShake");
                Assert.AreEqual(baseline, camera.transform.position);
                Assert.AreEqual(fov, camera.fieldOfView);
                Assert.AreEqual(timeScale, Time.timeScale);
            }
            finally { Object.DestroyImmediate(node); }
        }

        [Test]
        public void RepeatedContactsDoNotExtendPulseAndMotionPolicyClearsIt()
        {
            var node = new GameObject("Test visual camera", typeof(Camera));
            try
            {
                var camera = node.GetComponent<Camera>();
                camera.aspect = 16f / 9f;
                var owner = Activator.CreateInstance(CinematicsType, true);
                Call(owner, "Reset", 4.8f);
                Call(owner, "SetPhase", Enum.Parse(PhaseType, "Battle"), -1);
                Tick(owner, camera, 0f);
                float fov = camera.fieldOfView;
                var baseline = camera.transform.position;
                Call(owner, "Impact", .075f);
                Tick(owner, camera, 0f);
                Assert.That(camera.fieldOfView - fov, Is.InRange(.5f, .7f));
                Tick(owner, camera, .09f);
                Assert.That(camera.fieldOfView - fov, Is.InRange(.12f, .18f));
                Call(owner, "Impact", .14f);
                Tick(owner, camera, .10f);
                Assert.That(camera.fieldOfView, Is.EqualTo(fov).Within(.0001f));
                Assert.That(Vector3.Distance(baseline, camera.transform.position), Is.LessThan(.0001f));

                Call(owner, "Impact", .14f);
                Tick(owner, camera, 0f);
                Assert.Greater(camera.fieldOfView, fov);
                Tick(owner, camera, 0f, shake: false);
                Assert.AreEqual(fov, camera.fieldOfView);
                Call(owner, "Impact", .14f);
                Tick(owner, camera, 0f, reduced: true);
                Assert.AreEqual(fov, camera.fieldOfView);

                Call(owner, "Impact", .14f);
                Tick(owner, camera, 0f);
                Call(owner, "SetPhase", Enum.Parse(PhaseType, "Replay"), -1);
                Assert.AreEqual(fov, camera.fieldOfView);
                Call(owner, "Impact", .14f);
                Tick(owner, camera, 0f);
                Assert.AreEqual(43f, camera.fieldOfView);
            }
            finally { Object.DestroyImmediate(node); }
        }
    }
}
