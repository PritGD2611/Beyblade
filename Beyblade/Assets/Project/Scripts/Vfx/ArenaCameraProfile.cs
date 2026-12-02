using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Designer-tunable live camera composition; all values are presentation only.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Arena Camera Profile")]
    public sealed class ArenaCameraProfile : ScriptableObject
    {
        [SerializeField, Range(.7f, 1.6f)] float _height = 1.04f;
        [SerializeField, Range(1.15f, 2f)] float _back = 1.48f;
        [SerializeField, Range(.2f, .85f)] float _midpointFollow = .64f;
        [SerializeField, Range(.2f, .8f)] float _maxFollow = .56f;
        [SerializeField, Range(30f, 55f)] float _fov = 43f;
        [SerializeField, Range(0f, 4f)] float _speedFov = 2.5f;
        [SerializeField, Range(5f, 50f)] float _fullBreathSpeed = 25f;
        [SerializeField, Range(2f, 10f)] float _followRate = 5f;
        [SerializeField, Range(.07f, .2f)] float _horizontalMargin = .10f;
        [SerializeField, Range(.22f, .32f)] float _verticalMargin = .26f;

        // Resolve to plain values once per arena. Missing/malformed assets use
        // safe defaults, without allocating an owned ScriptableObject.
        internal struct Tuning
        {
            public float Height, Back, MidpointFollow, MaxFollow, Fov, SpeedFov,
                FullBreathSpeed, FollowRate, HorizontalMargin, VerticalMargin;
        }

        internal static Tuning Resolve()
        {
            var p = Resources.Load<ArenaCameraProfile>("Vfx/ArenaCameraProfile");
            return new Tuning
            {
                Height = Clamp(p ? p._height : 1.04f, 1.04f, .7f, 1.6f),
                Back = Clamp(p ? p._back : 1.48f, 1.48f, 1.15f, 2f),
                MidpointFollow = Clamp(p ? p._midpointFollow : .64f, .64f, .2f, .85f),
                MaxFollow = Clamp(p ? p._maxFollow : .56f, .56f, .2f, .8f),
                Fov = Clamp(p ? p._fov : 43f, 43f, 30f, 55f),
                SpeedFov = Clamp(p ? p._speedFov : 2.5f, 2.5f, 0f, 4f),
                FullBreathSpeed = Clamp(p ? p._fullBreathSpeed : 25f, 25f, 5f, 50f),
                FollowRate = Clamp(p ? p._followRate : 5f, 5f, 2f, 10f),
                HorizontalMargin = Clamp(p ? p._horizontalMargin : .10f, .10f, .07f, .2f),
                VerticalMargin = Clamp(p ? p._verticalMargin : .26f, .26f, .22f, .32f)
            };
        }

        static float Clamp(float value, float fallback, float min, float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
    }
}
