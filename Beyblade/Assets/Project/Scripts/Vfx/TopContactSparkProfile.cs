using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Presentation-only tuning for small grounded scrape sparks.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Top Contact Sparks")]
    public sealed class TopContactSparkProfile : ScriptableObject
    {
        [SerializeField, Range(4f, 24f)] float _sparksPerScrapeSecond = 18f;
        [SerializeField, Range(.01f, .3f)] float _minimumSpeed = .035f;
        [SerializeField, Range(50f, 600f)] float _minimumRpm = 180f;
        [SerializeField, Range(1f, 4f)] float _hdrGain = 2.8f;
        [SerializeField, Range(.025f, .065f)] float _size = .045f;

        internal float Rate => Mathf.Clamp(_sparksPerScrapeSecond, 4f, 24f);
        internal float MinimumSpeed => Mathf.Clamp(_minimumSpeed, .01f, .3f);
        internal float MinimumRpm => Mathf.Clamp(_minimumRpm, 50f, 600f);
        internal float HdrGain => Mathf.Clamp(_hdrGain, 1f, 4f);
        internal float Size => Mathf.Clamp(_size, .025f, .065f);
    }
}
