using UnityEngine;

namespace BeybladeCombat.Vfx
{
    /// <summary>Cosmetic Power Surge timing and observational trigger configuration.</summary>
    [CreateAssetMenu(menuName="Beyblade/VFX/Special Move Profile")]
    public sealed class SpecialMoveProfile : ScriptableObject
    {
        [SerializeField] bool _automatic=true;
        [SerializeField, Min(.075f)] float _minimumImpulse=.16f;
        [SerializeField, Min(1f)] float _cooldown=25f;
        [SerializeField] bool _lowDetail;
        [SerializeField] float _setupEnd=.4f,_chargeEnd=1.2f,_eruptionEnd=1.8f,_revealStart=2f,_releaseStart=3.2f,_duration=3.8f;
        [SerializeField] float _lightningStart=1.4f,_lightningEnd=2.4f;
        public bool Automatic=>_automatic;
        public float MinimumImpulse=>Mathf.Clamp(_minimumImpulse,.075f,1f);
        public float Cooldown=>Mathf.Clamp(_cooldown,5f,120f);
        public bool LowDetail=>_lowDetail;
        public float SetupEnd=>Mathf.Clamp(_setupEnd,.15f,.8f);
        public float ChargeEnd=>Mathf.Clamp(_chargeEnd,SetupEnd+.2f,2f);
        public float EruptionEnd=>Mathf.Clamp(_eruptionEnd,ChargeEnd+.2f,2.8f);
        public float RevealStart=>Mathf.Clamp(_revealStart,EruptionEnd+.08f,3.2f);
        public float ReleaseStart=>Mathf.Clamp(_releaseStart,RevealStart+.3f,5f);
        public float Duration=>Mathf.Clamp(_duration,ReleaseStart+.2f,6f);
        public float LightningStart=>Mathf.Clamp(_lightningStart,ChargeEnd,EruptionEnd);
        public float LightningEnd=>Mathf.Clamp(_lightningEnd,LightningStart+.1f,ReleaseStart);
        public bool Accepts(float impulse,bool wall)=>Automatic&&!wall&&!float.IsNaN(impulse)&&!float.IsInfinity(impulse)&&impulse>=MinimumImpulse;
        /// <summary>Normalized, clamped interval for visual choreography.</summary>
        public static float Progress(float elapsed,float start,float end)=>Mathf.Clamp01((elapsed-start)/Mathf.Max(.001f,end-start));
    }
}
