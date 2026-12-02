using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Authored visual response for one modular part, independent of the combat catalog.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Top Visual Theme")]
    public sealed class TopVfxTheme : ScriptableObject
    {
        [SerializeField, Range(0f, 3f)] float _accentGain = 1.6f;
        [SerializeField, Range(0f, 2f)] float _rimGain = .75f;
        [SerializeField, Range(0f, .25f)] float _metallicLift = .08f;
        [SerializeField, Range(0f, .25f)] float _smoothnessLift = .06f;
        [SerializeField, Range(0f, 1f)] float _coreGain = .35f;
        [SerializeField, Range(.25f, 2f)] float _fullGlowReferenceScale = 1f;
        [SerializeField, Range(.05f, 1f)] float _fatigueStability = .38f;
        [SerializeField, Range(0f, .15f)] float _fatigueFlicker = .08f;
        public float AccentGain => _accentGain;
        public float RimGain => _rimGain;
        public float MetallicLift => _metallicLift;
        public float SmoothnessLift => _smoothnessLift;
        public float CoreGain => _coreGain;

        /// <summary>Bounded normalized spin, fatigue, and restrained deterministic pulse.
        /// Static presentation keeps the fatigue color while suppressing flicker.</summary>
        public Vector3 Evaluate(float rpm, float stability, float stress, float rotation, bool terminal, bool staticMotion)
        {
            if (terminal) return new Vector3(0f, 0f, 1f);
            float reference = Mathf.Max(1f, Finite(BattleTuning.Current.ReferenceRpm, 7000f));
            float spin = Mathf.Clamp01(Finite(rpm, 0f) / (reference * Mathf.Clamp(_fullGlowReferenceScale,.25f,2f)));
            float fatigue = Mathf.Max(
                1f - Mathf.Clamp01(Finite(stability, 1f) / Mathf.Max(.05f, _fatigueStability)),
                Mathf.InverseLerp(.68f, 1f, Finite(stress, 0f))) * Mathf.Clamp01(spin * 5f);
            // Only the narrow accent is modulated. Never oscillate the identifying rim.
            float pulse = staticMotion ? 1f :
                1f - Mathf.Clamp(_fatigueFlicker, 0f, .15f) * fatigue *
                (.5f + .5f * Mathf.Sin(Mathf.Repeat(Finite(rotation, 0f), 360f) * Mathf.Deg2Rad));
            return new Vector3(spin, fatigue, pulse);
        }

        static float Finite(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        /// <summary>Loads the authored part theme, or returns a safe owned fallback.</summary>
        public static TopVfxTheme Resolve(int part, out bool owned)
        {
            var key = part == 0 ? "Blade" : part == 1 ? "Ratchet" : "Tip";
            var theme = Resources.Load<TopVfxTheme>("Vfx/Top" + key + "Theme");
            owned = !theme;
            return theme ? theme : CreateInstance<TopVfxTheme>();
        }
    }
}
