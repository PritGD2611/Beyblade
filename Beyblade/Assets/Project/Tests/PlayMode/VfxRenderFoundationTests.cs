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
    public sealed class VfxRenderFoundationTests
    {
        static Type TypeOf(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(fullName, false)).First(t => t != null);
        static object Get(object value, string name) => value.GetType().GetProperty(name).GetValue(value);
        static void Set(object value, string name, object newValue) => value.GetType().GetProperty(name).SetValue(value, newValue);
        static object Call(object value, string name, params object[] args) => value.GetType()
            .GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(value, args);

        static Type QualityType => TypeOf("BeybladeCombat.Vfx.VfxQualitySettings");
        static Type TierType => TypeOf("BeybladeCombat.Vfx.VfxQualityTier");
        static void SetTier(string name) => QualityType.GetMethod("SetTier").Invoke(null,
            new[] { Enum.Parse(TierType, name) });
        static void SetPost(bool value) => QualityType.GetMethod("SetPostFx").Invoke(null, new object[] { value });

        [UnityTest]
        public IEnumerator QualitySwitchDisablesOwnedPostAndRestoresExternalCameraState()
        {
            var cameraObject = new GameObject("Quality camera", typeof(Camera));
            var owner = new GameObject("Quality volume owner");
            var oldTier = QualityType.GetProperty("Tier").GetValue(null);
            bool oldPost = (bool)QualityType.GetProperty("PostFxEnabled").GetValue(null);
            try
            {
                SetTier("High");
                SetPost(true);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.allowHDR = true;
                var dataType = TypeOf("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                var data = cameraObject.GetComponent(dataType) ?? cameraObject.AddComponent(dataType);
                Set(data, "volumeLayerMask", (LayerMask)5);
                Set(data, "renderPostProcessing", true);
                var oldAa = Get(data, "antialiasing");
                var oldQuality = Get(data, "antialiasingQuality");
                var blender = owner.AddComponent(TypeOf("BeybladeCombat.Vfx.VolumeBlender"));
                Call(blender, "Initialize", camera, 30, Enum.Parse(TypeOf("BeybladeCombat.Vfx.VfxRenderProfile"), "Battle"));
                Assert.That(Get(blender, "IsAttached"), Is.True);
                Call(blender, "SetCinematic", true, 0f);
                Call(blender, "PulseImpact", .14f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.GreaterThan(0f));
                SetTier("Low");
                Assert.That(Get(data, "renderPostProcessing"), Is.False);
                Assert.That(((LayerMask)Get(data, "volumeLayerMask")).value, Is.EqualTo(5));
                Assert.That((float)Get(blender, "CinematicWeight"), Is.Zero);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                Call(blender, "PulseImpact", .14f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                SetTier("Medium");
                Assert.That(Get(data, "renderPostProcessing"), Is.True);
                SetPost(false);
                Assert.That(Get(data, "renderPostProcessing"), Is.False);
                SetTier("Ultra");
                Assert.That(Get(data, "renderPostProcessing"), Is.False);
                SetPost(true);
                Assert.That(Get(data, "renderPostProcessing"), Is.True);
                SetTier("Low");
                owner.SetActive(false);
                Assert.That(Get(data, "renderPostProcessing"), Is.True, "Restore the prior camera state even after Low.");
                Assert.That(((LayerMask)Get(data, "volumeLayerMask")).value, Is.EqualTo(5));
                Assert.That(Get(data, "antialiasing"), Is.EqualTo(oldAa));
                Assert.That(Get(data, "antialiasingQuality"), Is.EqualTo(oldQuality));
            }
            finally
            {
                owner.SetActive(false);
                Object.Destroy(owner);
                Object.Destroy(cameraObject);
                QualityType.GetMethod("SetTier").Invoke(null, new[] { oldTier });
                SetPost(oldPost);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator VolumeBlendIsCameraLocalAndRestoresPriorState()
        {
            var cameraObject = new GameObject("VFX test camera", typeof(Camera));
            var previewObject = new GameObject("VFX test preview", typeof(Camera));
            var owner = new GameObject("VFX test volume owner");
            try
            {
                var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.allowHDR = true;
                var preview = previewObject.GetComponent<Camera>(); preview.enabled = false;
                var dataType = TypeOf("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                var data = cameraObject.GetComponent(dataType) ?? cameraObject.AddComponent(dataType);
                var previewData = previewObject.GetComponent(dataType) ?? previewObject.AddComponent(dataType);
                Set(data, "volumeLayerMask", (LayerMask)5); Set(data, "renderPostProcessing", false);
                Set(previewData, "volumeLayerMask", (LayerMask)(1 << 31)); Set(previewData, "renderPostProcessing", false);
                var originalAa = Get(data, "antialiasing"); var originalQuality = Get(data, "antialiasingQuality");
                var blender = owner.AddComponent(TypeOf("BeybladeCombat.Vfx.VolumeBlender"));
                Call(blender, "Initialize", camera, 30, Enum.Parse(TypeOf("BeybladeCombat.Vfx.VfxRenderProfile"), "Battle"));
                Assert.That(Get(blender, "IsAttached"), Is.True);
                Assert.That(((LayerMask)Get(data, "volumeLayerMask")).value, Is.EqualTo(5 | (1 << 30)));
                Assert.That(Get(data, "renderPostProcessing"), Is.True);
                Assert.That(((LayerMask)Get(previewData, "volumeLayerMask")).value, Is.EqualTo(1 << 31));
                Assert.That(Get(previewData, "renderPostProcessing"), Is.False);
                float scale = Time.timeScale;
                Call(blender, "SetCinematic", true, 0f);
                Assert.That((float)Get(blender, "CinematicWeight"), Is.EqualTo(1f));
                Call(blender, "SetCinematic", false, .02f);
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That((float)Get(blender, "CinematicWeight"), Is.EqualTo(0f));
                Call(blender, "PulseImpact", .074f);
                Call(blender, "PulseImpact", float.NaN);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                Call(blender, "PulseImpact", 10f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.EqualTo(.65f).Within(.0001f));
                // Advance the real pulse envelope by explicit unscaled deltas,
                // avoiding frame-rate dependent timing assertions.
                Call(blender, "AdvanceImpact", .09f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.EqualTo(.1625f).Within(.0001f));
                Call(blender, "PulseImpact", 10f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.EqualTo(.1625f).Within(.0001f));
                Call(blender, "AdvanceImpact", .10f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                Call(blender, "AdvanceImpact", .10f);
                Call(blender, "PulseImpact", .075f);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.EqualTo(.28f).Within(.0001f));
                Call(blender, "ClearImpact");
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                Call(blender, "PulseImpact", 10f);
                Call(blender, "SetCinematic", true, 0f);
                owner.SetActive(false);
                Assert.That(Get(blender, "IsAttached"), Is.False);
                Assert.That((float)Get(blender, "CinematicWeight"), Is.Zero);
                Assert.That((float)Get(blender, "ImpactWeight"), Is.Zero);
                Assert.That(((LayerMask)Get(data, "volumeLayerMask")).value, Is.EqualTo(5));
                Assert.That(Get(data, "renderPostProcessing"), Is.False);
                Assert.That(Get(data, "antialiasing"), Is.EqualTo(originalAa));
                Assert.That(Get(data, "antialiasingQuality"), Is.EqualTo(originalQuality));
                Assert.That(Time.timeScale, Is.EqualTo(scale));
                owner.SetActive(true);
                Assert.That(Get(blender, "IsAttached"), Is.True);
                Call(blender, "SetPresentationEnabled", false);
                Assert.That(((LayerMask)Get(data, "volumeLayerMask")).value, Is.EqualTo(5));
                Assert.That(Get(data, "renderPostProcessing"), Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(owner); Object.Destroy(cameraObject); Object.Destroy(previewObject); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AtmosphereIsBoundedAndRespectsStaticPresentation()
        {
            var owner = new GameObject("VFX test atmosphere");
            try
            {
                var effect = owner.AddComponent(TypeOf("BeybladeCombat.Vfx.ArenaAtmosphere"));
                Call(effect, "Initialize", 4.5f, false);
                var ps = owner.GetComponentInChildren<ParticleSystem>(true);
                Assert.That(ps, Is.Not.Null, "Atmosphere shader must be supported in graphical PlayMode");
                Assert.That(ps.main.maxParticles, Is.EqualTo(24));
                Assert.That(ps.main.useUnscaledTime, Is.True);
                Assert.That(ps.useAutoRandomSeed, Is.False);
                Assert.That(owner.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(owner.GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(1));
                Assert.That(ps.isPlaying, Is.True);
                Call(effect, "SetStatic", true);
                Assert.That(ps.particleCount, Is.Zero);
                Assert.That(ps.isPlaying, Is.False);
                owner.SetActive(false); owner.SetActive(true);
                Assert.That(ps.isPlaying, Is.False);
                Call(effect, "SetStatic", false);
                Assert.That(ps.isPlaying, Is.True);
                yield return null;
                owner.SetActive(false);
                Assert.That(ps.particleCount, Is.Zero);
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }
    }
}
