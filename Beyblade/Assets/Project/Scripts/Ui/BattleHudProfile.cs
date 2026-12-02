using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Editable cosmetic HUD tuning; never changes displayed telemetry values.</summary>
    [CreateAssetMenu(menuName="Beyblade/UI/Battle HUD Profile")]
    public sealed class BattleHudProfile : ScriptableObject
    {
        [SerializeField, Range(8f,30f)] float _barResponse=18f;
        [SerializeField, Range(.10f,.45f)] float _warningStability=.28f;
        [SerializeField, Range(1,100)] int _rpmTickThreshold=10;
        [SerializeField, Range(.06f,.25f)] float _rpmTickLifetime=.14f;
        [SerializeField, Range(0,.6f)] float _rpmTintBlend=.42f;
        public float BarResponse=>Mathf.Clamp(_barResponse,8f,30f);
        public float WarningStability=>Mathf.Clamp(_warningStability,.10f,.45f);
        public int RpmTickThreshold=>Mathf.Clamp(_rpmTickThreshold,1,100);
        public float RpmTickLifetime=>Mathf.Clamp(_rpmTickLifetime,.06f,.25f);
        public float RpmTintBlend=>Mathf.Clamp(_rpmTintBlend,0,.6f);
    }
}
