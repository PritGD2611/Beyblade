using UnityEngine;
using UnityEngine.Rendering;

namespace BeybladeCombat.Vfx
{
    /// <summary>Stage-local bounded, heat-colored particles driven only by authoritative scraping.</summary>
    internal sealed class TopContactSparks : MonoBehaviour
    {
        internal const int MaxParticlesPerSlot = 12;
        const int MaxPerObservation = 2;
        const float MaxSampleDelta = .25f;

        sealed class Slot
        {
            internal ParticleSystem System;
            internal float PreviousScrape, Credit;
            internal bool HasSample;
            internal uint Sequence;
        }

        readonly Slot[] _slots = { new Slot(), new Slot() };
        Material _material;
        TopContactSparkProfile _profile;
        bool _ownsProfile, _reducedMotion, _initialized;
        VfxQualityTier _appliedTier;
        int _particleBudget;
        int _observationBudget;
        float _rateScale;

        /// <summary>Allocate one reusable particle system per top, shared material and editable profile.</summary>
        internal void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _appliedTier=VfxQualitySettings.Tier;
            ReadQualityBudget();
            var shader = Resources.Load<Shader>("BCSTopContactSpark");
            if (!shader || !shader.isSupported) return;
            _profile = Resources.Load<TopContactSparkProfile>("Vfx/TopContactSparkProfile");
            _ownsProfile = !_profile;
            if (_ownsProfile) _profile = ScriptableObject.CreateInstance<TopContactSparkProfile>();
            _material = new Material(shader) { name = "Top scrape sparks (stage owned)" };
            _material.SetFloat("_Gain", _profile.HdrGain);

            var heat = new Gradient();
            heat.SetKeys(new[] {
                new GradientColorKey(new Color(1f, .97f, .83f), 0f),
                new GradientColorKey(new Color(1f, .45f, .07f), .33f),
                new GradientColorKey(new Color(.22f, .035f, .008f), 1f)
            }, new[] {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(.85f, .32f),
                new GradientAlphaKey(0f, 1f)
            });

            for (int i = 0; i < _slots.Length; i++)
            {
                var node = new GameObject("Ground scrape sparks " + i);
                node.transform.SetParent(transform, false);
                node.layer = gameObject.layer;
                node.SetActive(false);
                var system = node.AddComponent<ParticleSystem>();
                _slots[i].System = system;
                system.useAutoRandomSeed = false;
                system.randomSeed = (uint)(7919 + i);
                var main = system.main;
                main.playOnAwake = false;
                main.loop = true;
                main.useUnscaledTime = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = _particleBudget;
                main.startSpeed = 0f;
                main.startLifetime = .18f;
                main.startSize = _profile.Size;
                main.startColor = Color.white;
                main.gravityModifier = .30f;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = system.emission;
                emission.enabled = false;
                var shape = system.shape;
                shape.enabled = false;
                var color = system.colorOverLifetime;
                color.enabled = true;
                color.color = heat;

                var renderer = node.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = _material;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.4f;
                renderer.velocityScale = .06f;
                renderer.cameraVelocityScale = 0f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.maxParticleSize = .012f;
                node.SetActive(true);
                system.Play(false);
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

        void ReadQualityBudget()
        {
            _particleBudget=VfxQualitySettings.Budget(4,8,MaxParticlesPerSlot,18);
            _observationBudget=VfxQualitySettings.Budget(1,1,MaxPerObservation,3);
            _rateScale=VfxQualitySettings.Scale(.4f,.7f,1f,1.4f);
        }

        void RefreshQuality()
        {
            if(!_initialized||_appliedTier==VfxQualitySettings.Tier)return;
            _appliedTier=VfxQualitySettings.Tier;
            ReadQualityBudget();
            foreach(var slot in _slots)
            {
                // Preserve the authoritative scrape high-water mark: changing cosmetics
                // cannot replay already-spent contact time.
                slot.Credit=0;
                if(!slot.System)continue;
                slot.System.Clear(false);
                var main=slot.System.main;
                main.maxParticles=_particleBudget;
            }
        }
        void Update()=>RefreshQuality();

        /// <summary>Consume a copied state and its ground point in render-world coordinates. The scrape counter
        /// is cumulative solver time; duplicates or backwards samples cannot manufacture contact.</summary>
        internal void Observe(int slot, TopState state, Vector3 groundPosition, bool live)
        {
            RefreshQuality();
            if ((uint)slot >= (uint)_slots.Length) return;
            var track = _slots[slot];
            if (!track.System) return;
            if (!live || _reducedMotion || !isActiveAndEnabled || state.Out || state.Burst ||
                !Finite(state.ScrapingTime) || state.ScrapingTime < 0f || !Finite(groundPosition))
            {
                Reset(track);
                return;
            }

            if (!track.HasSample)
            {
                track.PreviousScrape = state.ScrapingTime;
                track.HasSample = true;
                return;
            }

            float delta = state.ScrapingTime - track.PreviousScrape;
            if (delta < 0f)
            {
                // Keep the high-water mark until Clear/new stage; re-ordered network samples
                // and their subsequent duplicates cannot spend the same scrape time twice.
                track.Credit = 0f;
                if (track.System.particleCount > 0) track.System.Clear(false);
                return;
            }
            track.PreviousScrape = state.ScrapingTime;
            float speed = state.Velocity.magnitude;
            if (!state.Grounded || !Finite(speed) || !Finite(state.Rpm) || !Finite(state.Stability) ||
                speed < _profile.MinimumSpeed || state.Rpm < _profile.MinimumRpm || delta > MaxSampleDelta)
            {
                track.Credit = 0f;
                return;
            }
            if (delta <= 0f) return;

            // The delta proves a real grounded scrape; speed and stability only tune its presentation.
            float intensity = Mathf.Clamp01(.4f * Mathf.InverseLerp(_profile.MinimumSpeed, 1.2f, speed) +
                                            .6f * (1f - Mathf.Clamp01(state.Stability)));
            track.Credit += delta * _profile.Rate * _rateScale * Mathf.Lerp(.6f, 1f, intensity);
            int count = Mathf.Min(_observationBudget, Mathf.FloorToInt(track.Credit));
            if (count == 0) return;
            // Drop excess on slow frames rather than catching up with a fabricated shower.
            track.Credit -= Mathf.Floor(track.Credit);
            count = Mathf.Min(count, _particleBudget - track.System.particleCount);
            if (count <= 0) return;
            if (!track.System.isPlaying) track.System.Play(false);

            Vector3 backward = -new Vector3(state.Velocity.x, 0f, state.Velocity.y).normalized;
            Vector3 tangent = Vector3.Cross(Vector3.up, backward);
            for (int i = 0; i < count; i++)
            {
                uint sequence = ++track.Sequence;
                // A local deterministic cosmetic sequence; never touches Unity's global RNG.
                float jitter = ((sequence * 37u) % 101u) / 100f;
                float side = ((sequence * 53u) % 97u) / 96f * 2f - 1f;
                var emit = new ParticleSystem.EmitParams
                {
                    position = groundPosition + Vector3.up * .045f,
                    velocity = backward * Mathf.Lerp(.55f, 1.35f, intensity) +
                               tangent * (side * .65f) + Vector3.up * Mathf.Lerp(.65f, 1.05f, jitter),
                    startLifetime = Mathf.Lerp(.13f, .22f, jitter),
                    startSize = _profile.Size * Mathf.Lerp(.75f, 1.15f, jitter),
                    startColor = Color.white,
                    randomSeed = sequence
                };
                track.System.Emit(emit, 1);
            }
        }

        static void Reset(Slot slot)
        {
            // The next valid snapshot is a baseline, never an emission. Clearing before
            // replay seek, pause, result or a new round prevents stale history catch-up.
            slot.HasSample = false;
            slot.Credit = 0f;
            if (slot.System && slot.System.particleCount > 0) slot.System.Clear(false);
        }

        /// <summary>Suppress and remove particles immediately for accessibility.</summary>
        internal void SetReducedMotion(bool enabled)
        {
            if (_reducedMotion == enabled) return;
            _reducedMotion = enabled;
            Clear();
        }

        /// <summary>Clear both pools and sample history at a presentation lifecycle boundary.</summary>
        internal void Clear()
        {
            foreach (var slot in _slots) Reset(slot);
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            if (_material) Destroy(_material);
            if (_ownsProfile && _profile) Destroy(_profile);
        }
    }
}
