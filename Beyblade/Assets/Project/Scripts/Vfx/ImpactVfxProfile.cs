using UnityEngine;

namespace BeybladeCombat.Vfx
{
    public enum ImpactTier { None, Light, Medium, Heavy }

    /// <summary>Cosmetic contact classification and HDR effect budgets in render-world units.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Impact Profile")]
    public sealed class ImpactVfxProfile : ScriptableObject
    {
        [SerializeField, Min(0.0001f)] float _lightImpulse = .003f;
        [SerializeField, Min(.0001f)] float _mediumImpulse = .025f;
        [SerializeField, Min(.0001f)] float _heavyImpulse = .075f;
        [SerializeField, Min(.0001f)] float _fullImpulse = .14f;
        [SerializeField, Range(1, 12)] int _capacity = 8;
        [SerializeField, Range(.04f, .2f)] float _flashCooldown = .085f;
        [SerializeField] Vector3 _ringRadius = new Vector3(.48f, .78f, 1.18f);
        [SerializeField] Vector3 _ringLifetime = new Vector3(.17f, .25f, .36f);
        [SerializeField] Vector3 _ringGain = new Vector3(1.2f, 2.1f, 3.3f);
        [SerializeField] Vector3 _flashRadius = new Vector3(.095f, .16f, .24f);
        [SerializeField] Vector3 _flashGain = new Vector3(2.5f, 4.5f, 7f);
        [SerializeField, Range(.02f, .08f)] float _flashLifetime = .048f;
        [SerializeField, Range(.1f, .4f)] float _verticalLifetime = .23f;
        [SerializeField, Range(.1f, 1.2f)] float _verticalRadius = .69f;

        public int Capacity => Mathf.Clamp(_capacity,1,12);
        public float FlashCooldown => Mathf.Clamp(_flashCooldown,.04f,.2f);
        public float FlashLifetime => Mathf.Clamp(_flashLifetime,.02f,.08f);
        public float VerticalLifetime => Mathf.Clamp(_verticalLifetime,.1f,.4f);
        public float VerticalRadius => Mathf.Clamp(_verticalRadius,.1f,1.2f);
        public float RingRadius(ImpactTier tier) => Mathf.Clamp(Value(_ringRadius,tier),.1f,1.6f);
        public float RingLifetime(ImpactTier tier) => Mathf.Clamp(Value(_ringLifetime,tier),.08f,.55f);
        public float RingGain(ImpactTier tier) => Mathf.Clamp(Value(_ringGain,tier),0f,5f);
        public float FlashRadius(ImpactTier tier) => Mathf.Clamp(Value(_flashRadius,tier),.02f,.35f);
        public float FlashGain(ImpactTier tier) => Mathf.Clamp(Value(_flashGain,tier),0f,10f);

        /// <summary>Classify a measured impulse in N.s; invalid and negligible contacts are ignored.</summary>
        public ImpactTier Classify(float impulse)
        {
            if (float.IsNaN(impulse) || float.IsInfinity(impulse) ||
                impulse < Mathf.Max(.0001f,_lightImpulse)) return ImpactTier.None;
            float medium = Mathf.Max(_lightImpulse,_mediumImpulse);
            float heavy = Mathf.Max(medium,_heavyImpulse);
            return impulse >= heavy ? ImpactTier.Heavy : impulse >= medium ? ImpactTier.Medium : ImpactTier.Light;
        }

        /// <summary>Bounded visual intensity independent of combat calculations.</summary>
        public float Strength(float impulse) => Classify(impulse) == ImpactTier.None ? 0f :
            Mathf.Clamp01(impulse / Mathf.Max(.0001f, Mathf.Max(_heavyImpulse,_fullImpulse)));

        static float Value(Vector3 v,ImpactTier tier) => tier == ImpactTier.Heavy ? v.z :
            tier == ImpactTier.Medium ? v.y : v.x;
    }
}
