using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Presentation-only HUD timing and opacity limits; contact tiers come from ImpactVfxProfile.</summary>
    [CreateAssetMenu(menuName="Beyblade/VFX/Impact HUD Feedback Profile")]
    public sealed class ImpactHudFeedbackProfile : ScriptableObject
    {
        [SerializeField,Range(.25f,1f)] float _tagLife=.68f;
        [SerializeField,Range(.1f,.3f)] float _edgeLife=.19f;
        [SerializeField,Range(.4f,1.2f)] float _cooldown=.8f;
        [SerializeField,Range(0,.35f)] float _mediumEdgeAlpha=.16f;
        [SerializeField,Range(0,.35f)] float _heavyEdgeAlpha=.28f;
        public float TagLife=>Mathf.Clamp(_tagLife,.25f,1f);
        public float EdgeLife=>Mathf.Clamp(_edgeLife,.1f,.3f);
        public float Cooldown=>Mathf.Max(TagLife,Mathf.Clamp(_cooldown,.4f,1.2f));
        public float EdgeAlpha(ImpactTier tier)=>Mathf.Clamp(tier==ImpactTier.Heavy?_heavyEdgeAlpha:_mediumEdgeAlpha,0,.35f);
    }
}
