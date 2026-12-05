using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Art direction and bounded emission budgets for collision particles.</summary>
    [CreateAssetMenu(menuName = "Beyblade/VFX/Impact Particles")]
    public sealed class ImpactParticleProfile : ScriptableObject
    {
        [SerializeField, Range(1, 5)] int _lightSparks = 3;
        [SerializeField, Range(4, 10)] int _mediumSparks = 7;
        [SerializeField, Range(8, 16)] int _heavySparks = 12;
        [SerializeField, Range(1f, 4f)] float _sparkGain = 2.6f;
        [SerializeField, Range(8f, 24f)] float _gravity = 16f;
        [SerializeField, Range(.2f, .6f)] float _restitution = .34f;
        [SerializeField, Range(.05f, .35f)] float _dustOpacity = .22f;
        [SerializeField] Color _hot = new Color(1f, .98f, .82f);
        [SerializeField] Color _warm = new Color(1f, .42f, .065f);
        [SerializeField] Color _cold = new Color(.26f, .035f, .008f);
        [SerializeField] Color _dust = new Color(.52f, .47f, .42f);

        internal int Count(float impulse) => impulse < .025f ? Mathf.Clamp(_lightSparks, 1, 5) :
            impulse < .075f ? Mathf.Clamp(_mediumSparks, 4, 10) : Mathf.Clamp(_heavySparks, 8, 16);
        internal float Gain => Mathf.Clamp(_sparkGain, 1f, 4f);
        internal float Gravity => Mathf.Clamp(_gravity, 8f, 24f);
        internal float Restitution => Mathf.Clamp(_restitution, .2f, .6f);
        internal float DustOpacity => Mathf.Clamp(_dustOpacity, .05f, .35f);
        internal Color Hot => _hot;
        internal Color Warm => _warm;
        internal Color Cold => _cold;
        internal Color Dust => _dust;
    }
}
