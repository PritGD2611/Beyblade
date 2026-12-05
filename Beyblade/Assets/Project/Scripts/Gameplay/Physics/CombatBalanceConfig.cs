using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Authoritative movement, circling charge and hit damage tuning.</summary>
    [CreateAssetMenu(menuName = "Beyblade Combat/Combat Balance")]
    public sealed class CombatBalanceConfig : ScriptableObject
    {
        private static CombatBalanceConfig current;
        public static CombatBalanceConfig Current
        {
            get
            {
                if (!current)
                {
                    current = Resources.Load<CombatBalanceConfig>("CombatBalanceConfig");
                    if (!current)
                    {
                        current = CreateInstance<CombatBalanceConfig>();
                        current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return current;
            }
        }

        [Header("Steering (positive linear work is always paid from spin)")]
        [Range(.1f, 1f)] public float AttackMoveMultiplier = .6f;
        [Range(1f, 2f)] public float DefenseMoveMultiplier = 1.4f;
        [Range(1f, 2f)] public float StaminaMoveMultiplier = 1.15f;
        [Range(.1f, 1f)] public float MovementStatBlendRange = .35f;
        [Min(.01f)] public float MovementSpeedReference = 1f;
        [Range(0f, 1f)] public float MovementSpeedFactor = .5f;

        [Header("Momentum (grounded heading change, degrees and seconds)")]
        [Min(.01f)] public float MomentumMinSpeed = .35f;
        [Min(1f)] public float MomentumTurnDegrees = 270f;
        [Min(0f)] public float MomentumMinTurnRate = 15f;
        [Min(1f)] public float MomentumMaxTurnRate = 180f;
        [Range(1f, 2f)] public float MomentumAttackGain = 1.25f;
        [Range(.1f, 1f)] public float MomentumDefenseGain = .75f;
        [Range(0f, 1f)] public float MomentumDecayPerSecond = .25f;
        [Range(0f, 1f)] public float MomentumStraightDecayPerSecond = .08f;
        [Range(0f, 1f)] public float MomentumHitRetention = .5f;

        [Header("Critical and ordinary hit damage")]
        [Range(1f, 2f)] public float CriticalDamageMultiplier = 1.45f;
        [Range(1f, 2f)] public float CriticalKnockbackMultiplier = 1.25f;
        [Range(0f, 1f)] public float CriticalRecoilMultiplier = .6f;
        [Range(0f, 3f)] public float ReceiverDefenseWeight = 1f;
        [Range(0f, 1f)] public float RecoilShare = .55f;
        [Range(0f, 1f)] public float AttackRecoilMultiplier = .8f;
        [Range(.5f, 1.5f)] public float OppositeSpinDamageMultiplier = .9f;
    }
}
