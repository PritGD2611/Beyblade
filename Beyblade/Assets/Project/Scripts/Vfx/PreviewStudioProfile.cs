using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Editable presentation tuning for the private equipment studio.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Preview Studio Profile")]
    public sealed class PreviewStudioProfile : ScriptableObject
    {
        [SerializeField, Range(0f,.45f)] float _reflectionGain = .28f;
        [SerializeField, Range(0f,.4f)] float _coneGain = .22f;
        [SerializeField, Range(0f,1f)] float _orbitGain = .72f;
        [SerializeField, Range(0f,1f)] float _swapGain = .84f;
        [SerializeField, Range(10f,40f)] float _orbitDegreesPerSecond = 30f;
        [SerializeField, Range(.16f,.5f)] float _swapSeconds = .32f;

        internal struct Tuning
        {
            public float Reflection, Cone, Orbit, Swap, OrbitSpeed, SwapSeconds;
        }

        internal static Tuning Resolve()
        {
            var p = Resources.Load<PreviewStudioProfile>("Vfx/PreviewStudioProfile");
            return new Tuning
            {
                Reflection = Safe(p ? p._reflectionGain : .28f, .28f, 0f,.45f),
                Cone = Safe(p ? p._coneGain : .22f, .22f, 0f,.4f),
                Orbit = Safe(p ? p._orbitGain : .72f, .72f, 0f,1f),
                Swap = Safe(p ? p._swapGain : .84f, .84f, 0f,1f),
                OrbitSpeed = Safe(p ? p._orbitDegreesPerSecond : 30f,30f,10f,40f),
                SwapSeconds = Safe(p ? p._swapSeconds : .32f,.32f,.16f,.5f)
            };
        }

        static float Safe(float value,float fallback,float min,float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value,min,max);
    }
}
