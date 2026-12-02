using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BeybladeCombat.Vfx
{
    public enum VfxRenderProfile { Battle, Menu, Cinematic }

    /// <summary>Creates original URP profiles; authored Resources assets can override these defaults.</summary>
    public static class VfxVolumeProfiles
    {
        public static VolumeProfile Create(VfxRenderProfile kind)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "VFX " + kind;
            bool menu = kind == VfxRenderProfile.Menu;
            bool cinematic = kind == VfxRenderProfile.Cinematic;
            var bloom = profile.Add<Bloom>(false);
            bloom.threshold.Override(menu ? .92f : 1.05f);
            bloom.intensity.Override(cinematic ? .78f : menu ? .22f : .42f);
            bloom.scatter.Override(cinematic ? .68f : .54f);
            bloom.clamp.Override(cinematic ? 12f : 8f);
            bloom.maxIterations.Override(menu ? 3 : 5);
            bloom.highQualityFiltering.Override(false);
            profile.Add<Tonemapping>(false).mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(false);
            color.postExposure.Override(cinematic ? -.55f : menu ? .06f : .12f);
            color.contrast.Override(cinematic ? 18f : menu ? 5f : 8f);
            color.saturation.Override(cinematic ? -9f : 4f);
            var vignette = profile.Add<Vignette>(false);
            vignette.intensity.Override(cinematic ? .36f : menu ? .10f : .15f);
            vignette.smoothness.Override(.52f);
            // Expensive or discomfort-inducing effects are explicitly off in every
            // baseline profile. Cinematic/impact controllers can opt in later.
            profile.Add<ChromaticAberration>(false).intensity.Override(0f);
            profile.Add<DepthOfField>(false).mode.Override(DepthOfFieldMode.Off);
            profile.Add<MotionBlur>(false).intensity.Override(0f);
            profile.Add<FilmGrain>(false).intensity.Override(0f);
            return profile;
        }
    }

    /// <summary>Owns camera-scoped global volumes and restores exactly the camera state it acquired.
    /// Battle stays at weight one while a higher-priority cinematic volume blends over it.</summary>
    public sealed class VolumeBlender : MonoBehaviour
    {
        UniversalAdditionalCameraData _cameraData;
        Volume _baseVolume, _cinematicVolume, _impactVolume;
        VolumeProfile _baseOwned, _cinematicOwned, _impactOwned;
        bool _attached, _requested = true, _oldPost, _addBit;
        int _layer;
        AntialiasingMode _oldAa;
        AntialiasingQuality _oldQuality;
        float _target, _blendSeconds = .25f;
        const float ImpactDuration = .18f;
        const float ImpactInterval = .28f;
        float _impactRemaining, _impactCooldown, _impactPeak;
        bool _menu;
        bool _postActive;

        public bool IsAttached => _attached;
        public float CinematicWeight => _cinematicVolume ? _cinematicVolume.weight : 0f;
        public float ImpactWeight => _impactVolume ? _impactVolume.weight : 0f;

        /// <summary>Initialize once on a presentation owner, never on the simulation.</summary>
        public void Initialize(Camera camera, int layer, VfxRenderProfile profile)
        {
            if (_cameraData || !camera || !camera.allowHDR ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
            _cameraData = camera.GetUniversalAdditionalCameraData();
            _layer = layer;
            _menu = profile == VfxRenderProfile.Menu;
            _baseVolume = MakeVolume(profile, 100f, 1f, out _baseOwned);
            if (!_menu)
            {
                _cinematicVolume = MakeVolume(VfxRenderProfile.Cinematic, 101f, 0f, out _cinematicOwned);
                _impactVolume = MakeImpactVolume();
            }
            Attach();
        }

        Volume MakeVolume(VfxRenderProfile kind, float priority, float weight, out VolumeProfile owned)
        {
            var node = new GameObject("VFX volume - " + kind);
            node.layer = _layer;
            node.transform.SetParent(transform, false);
            var volume = node.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = weight;
            volume.enabled = false;
            var authored = Resources.Load<VolumeProfile>("Vfx/" + kind + "Volume");
            owned = authored ? null : VfxVolumeProfiles.Create(kind);
            volume.sharedProfile = authored ? authored : owned;
            return volume;
        }

        Volume MakeImpactVolume()
        {
            var node = new GameObject("VFX volume - Impact");
            node.layer = _layer;
            node.transform.SetParent(transform, false);
            var volume = node.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 102f;
            volume.weight = 0f;
            volume.enabled = false;
            _impactOwned = ScriptableObject.CreateInstance<VolumeProfile>();
            _impactOwned.name = "VFX transient impact";
            // Override only these two parameters. A zero weight restores the
            // underlying authored volume exactly, including during a blend.
            _impactOwned.Add<ChromaticAberration>(false).intensity.Override(.12f);
            _impactOwned.Add<Vignette>(false).intensity.Override(.42f);
            volume.sharedProfile = _impactOwned;
            return volume;
        }

        /// <summary>Brief, bounded heavy-contact post pulse. Impulse is in N·s.</summary>
        public void PulseImpact(float impulse)
        {
            if (!_attached || !_postActive || !_impactVolume || _impactCooldown > 0f ||
                float.IsNaN(impulse) || float.IsInfinity(impulse) || impulse < .075f) return;
            _impactPeak = Mathf.Lerp(.28f, .65f, Mathf.InverseLerp(.075f, .14f, impulse));
            _impactRemaining = ImpactDuration;
            _impactCooldown = ImpactInterval;
            _impactVolume.weight = _impactPeak;
        }

        /// <summary>Cancel the post pulse immediately at any presentation boundary.</summary>
        public void ClearImpact()
        {
            _impactPeak = _impactRemaining = _impactCooldown = 0f;
            if (_impactVolume) _impactVolume.weight = 0f;
        }

        void AdvanceImpact(float dt)
        {
            if (!_impactVolume) return;
            _impactCooldown = Mathf.Max(0f, _impactCooldown - dt);
            if (_impactRemaining <= 0f) return;
            _impactRemaining = Mathf.Max(0f, _impactRemaining - dt);
            float envelope = _impactRemaining / ImpactDuration;
            _impactVolume.weight = _impactPeak * envelope * envelope;
        }

        /// <summary>Enable or disable post-processing without affecting any other camera.</summary>
        public void SetPresentationEnabled(bool enabled)
        {
            _requested = enabled;
            if (enabled) Attach(); else Detach();
        }

        /// <summary>Request a bounded unscaled blend. No timing or game-state side effects.</summary>
        public void SetCinematic(bool active, float seconds = .25f)
        {
            if (!_attached || !_postActive || !_cinematicVolume) return;
            _target = active ? 1f : 0f;
            _blendSeconds = float.IsNaN(seconds) || float.IsInfinity(seconds) ? .25f : Mathf.Clamp(seconds, 0f, 2f);
            if (_blendSeconds == 0f) _cinematicVolume.weight = _target;
        }

        /// <summary>Cancel a cinematic immediately at a presentation lifecycle boundary.</summary>
        public void ResetCinematic()
        {
            _target = 0f;
            if (_cinematicVolume) _cinematicVolume.weight = 0f;
        }

        void Update()
        {
            if (!_attached || !_postActive) return;
            AdvanceImpact(Time.unscaledDeltaTime);
            if (!_cinematicVolume || _cinematicVolume.weight == _target) return;
            _cinematicVolume.weight = Mathf.MoveTowards(_cinematicVolume.weight, _target,
                Time.unscaledDeltaTime / Mathf.Max(.001f, _blendSeconds));
        }

        void Attach()
        {
            if (_attached || !_requested || !_cameraData || !_baseVolume || !isActiveAndEnabled) return;
            int bit = 1 << _layer;
            _addBit = (_cameraData.volumeLayerMask.value & bit) == 0;
            _oldPost = _cameraData.renderPostProcessing;
            _oldAa = _cameraData.antialiasing;
            _oldQuality = _cameraData.antialiasingQuality;
            _attached = true;
            ApplyQuality();
        }

        void ApplyQuality()
        {
            if (!_attached || !_cameraData) return;
            bool enabled = VfxQualitySettings.PostFxEnabled &&
                VfxQualitySettings.Tier != VfxQualityTier.Low;
            _postActive = enabled;
            if (!enabled)
            {
                ResetCinematic();
                ClearImpact();
            }
            _baseVolume.enabled = enabled;
            if (_cinematicVolume) _cinematicVolume.enabled = enabled;
            if (_impactVolume) _impactVolume.enabled = enabled;
            int bit = 1 << _layer;
            if (enabled) _cameraData.volumeLayerMask = _cameraData.volumeLayerMask.value | bit;
            else if (_addBit) _cameraData.volumeLayerMask = _cameraData.volumeLayerMask.value & ~bit;
            _cameraData.renderPostProcessing = enabled;
            _cameraData.antialiasing = _oldAa;
            _cameraData.antialiasingQuality = _oldQuality;
            // The preview already has supported MSAA on its render texture.
            // Only the live camera needs SMAA; existing AA choices remain intact.
            if (enabled && !_menu && _oldAa == AntialiasingMode.None)
            {
                _cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _cameraData.antialiasingQuality = VfxQualitySettings.Tier == VfxQualityTier.Medium
                    ? AntialiasingQuality.Low : AntialiasingQuality.Medium;
            }
        }

        void Detach()
        {
            ResetCinematic();
            ClearImpact();
            if (_baseVolume) _baseVolume.enabled = false;
            if (_cinematicVolume) _cinematicVolume.enabled = false;
            if (_impactVolume) _impactVolume.enabled = false;
            if (!_attached) return;
            if (_cameraData)
            {
                if (_addBit) _cameraData.volumeLayerMask = _cameraData.volumeLayerMask.value & ~(1 << _layer);
                _cameraData.renderPostProcessing = _oldPost;
                _cameraData.antialiasing = _oldAa;
                _cameraData.antialiasingQuality = _oldQuality;
            }
            _attached = false;
            _postActive = false;
        }

        void OnEnable()
        {
            VfxQualitySettings.Changed += ApplyQuality;
            Attach();
        }
        void OnDisable()
        {
            VfxQualitySettings.Changed -= ApplyQuality;
            Detach();
        }

        static void Release(Volume volume, VolumeProfile owned)
        {
            if (volume) volume.sharedProfile = null;
            if (!owned) return;
            foreach (var component in owned.components) if (component) Destroy(component);
            Destroy(owned);
        }

        void OnDestroy()
        {
            Detach();
            Release(_baseVolume, _baseOwned);
            Release(_cinematicVolume, _cinematicOwned);
            Release(_impactVolume, _impactOwned);
        }
    }
}
