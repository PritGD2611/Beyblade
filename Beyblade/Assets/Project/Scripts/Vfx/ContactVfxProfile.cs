using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Presentation-only tuning for ring contact, grinding and critical accent effects.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Contact Profile")]
    public sealed class ContactVfxProfile : ScriptableObject
    {
        [Min(.02f)] public float StaleSeconds = .15f;
        [Min(.02f)] public float FadeSeconds = .20f;
        [Range(1, 6)] public int GrindCapacity = 6;
        [Range(1, 12)] public int BurstCapacity = 8;
        [Min(.01f)] public float SpeedForFullGrind = 1.5f;
        [Min(0)] public float MinimumSparkRate = 15f;
        [Min(0)] public float MaximumSparkRate = 65f;
        [Min(.01f)] public float SparkSize = .055f;
        [Min(.01f)] public float SparkLifetime = .24f;
        [Min(.01f)] public float SparkSpeed = 2.4f;
        [Min(0)] public float SparkGravity = .65f;
        [Min(0)] public float SparkGain = 4f;
        [Min(.01f)] public float SeamLength = .28f;
        [Min(.01f)] public float SeamWidth = .075f;
        [Min(0)] public float SeamGain = 4.5f;
        [Min(.01f)] public float ScorchRadius = .19f;
        [Min(0)] public float ScorchGain = .65f;
        [Min(.01f)] public float LightRange = .9f;
        [Min(0)] public float LightIntensity = 1.6f;
        [Min(.0001f)] public float StartImpulse = .008f;
        [Min(.0001f)] public float StartImpulseMax = .027f;
        [Min(.01f)] public float StartRadius = .49f;
        [Min(.02f)] public float StartLifetime = .23f;
        [Min(0)] public float StartGain = 3.8f;
        [Min(.0001f)] public float HeavyImpulse = .075f;
        [Min(.01f)] public float HeavyRadius = .48f;
        [Min(.01f)] public float CriticalRadius = .68f;
        [Min(.02f)] public float HeavyLifetime = .13f;
        [Min(0)] public float HeavyGain = 7f;
        [Min(0)] public float CriticalGain = 9f;
        [Min(.01f)] public float WallFlareLength = .56f;
    }
}
