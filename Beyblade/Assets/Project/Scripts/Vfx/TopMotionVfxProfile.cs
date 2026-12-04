using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Visual-only tuning in world units. No effect writes to combat state.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Top Motion Profile")]
    public sealed class TopMotionVfxProfile : ScriptableObject
    {
        [SerializeField, Range(1.5f, 3f)] internal float TrailSeconds = 2.25f;
        [SerializeField, Range(.01f, .1f)] internal float SampleDistance = .025f;
        [SerializeField, Range(1f, 10f)] internal float FullSpeed = 5f;
        [SerializeField, Range(.01f, .2f)] internal float TrailWidth = .105f;
        [SerializeField, Range(0f, 2f)] internal float MomentumGlow = .85f;
        [SerializeField, Range(2f, 35f)] internal float TrailRadiusLimit = 24f;
        [SerializeField, Range(.01f, .2f)] internal float TrailLift = .11f;
        [SerializeField, Range(.01f, .15f)] internal float SpinWidth = .065f;
        [SerializeField, Range(.1f, 1f)] internal float AuraOpacity = .32f;
        [SerializeField, Range(.05f, .8f)] internal float FatigueThreshold = .38f;
        [SerializeField, Range(.1f, 10f)] internal float DashSpeed = 2.5f;
        [SerializeField, Range(.5f, 5f)] internal float JetLength = 2.4f;
        [SerializeField, Range(.1f, 5f)] internal float ScrapeSpeed = 1.2f;
        [SerializeField, Range(2f, 24f)] internal float SparkRate = 14f;
        [SerializeField, Range(.02f, .15f)] internal float SparkLength = .085f;
        [SerializeField, Range(.01f, .12f)] internal float RingWidth = .065f;
        [SerializeField, Range(1f, 4f)] internal float HdrGain = 3.1f;
    }
}
