using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Simulation-time AI engagement, targeting and legal steering parameters.</summary>
    [CreateAssetMenu(menuName = "Beyblade Combat/AI Behavior")]
    public sealed class AiBehaviorConfig : ScriptableObject
    {
        private static AiBehaviorConfig current;
        public static AiBehaviorConfig Current
        {
            get
            {
                if (!current)
                {
                    current = Resources.Load<AiBehaviorConfig>("AiBehaviorConfig");
                    if (!current)
                    {
                        current = CreateInstance<AiBehaviorConfig>();
                        current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return current;
            }
        }

        [Header("Cycle timing (seconds)")]
        [Min(.1f)] public float AttackWindow = 5f;
        [Min(.1f)] public float AttackWindowMultiplier = 1.15f;
        public Vector2 BalanceRest = new Vector2(5f, 10f);
        public Vector2 AttackRest = new Vector2(4f, 7f);
        public Vector2 DefenseRest = new Vector2(8f, 12f);
        public Vector2 StaminaRest = new Vector2(10f, 15f);
        public Vector2 EasyRest = new Vector2(10f, 14f);
        public Vector2 HardRest = new Vector2(5f, 7f);
        [Range(0f, 1f)] public float DifficultyRestBlend = .75f;
        public Vector2 InitialRest = new Vector2(.8f, 5f);
        [Range(0f, .5f)] public float TimingJitter = .25f;
        public Vector2 TargetInterval = new Vector2(1f, 2f);
        public Vector2 DisengageTime = new Vector2(1f, 2f);
        public Vector2 PairCooldown = new Vector2(2f, 4f);
        [Min(.1f)] public float StrikeTimeout = .9f;
        [Min(.1f)] public float CounterDelay = 1f;
        [Min(.1f)] public float MaxContactTime = .65f;
        [Min(.1f)] public float AntiIdleTime = 1.5f;
        [Min(.01f)] public float IdleSpeed = .065f;
        [Min(.1f)] public float GrudgeSeconds = 6f;
        [Range(1, 3)] public int EasyStrikes = 2;
        [Range(1, 3)] public int NormalStrikes = 3;
        [Range(1, 3)] public int HardStrikes = 3;

        [Header("Target scoring")]
        [Min(0f)] public float DistanceWeight = 1f;
        [Min(0f)] public float WeaknessWeight = .35f;
        [Min(0f)] public float GrudgeWeight = .4f;
        [Min(0f)] public float RandomWeight = .18f;
        [Min(0f)] public float ExistingTargetBonus = .3f;
        [Min(0f)] public float AttackerPenalty = .4f;
        [Range(1, 2)] public int MaxSimultaneousAttackers = 2;
        [Range(0f, .5f)] public float HumanStrikeShare = .5f;

        [Header("Movement (metres, seconds, normalized input)")]
        [Min(0f)] public float PatrolSpeed = .36f;
        [Min(0f)] public float ApproachSpeed = .65f;
        [Min(0f)] public float StrikeSpeed = 1.05f;
        [Min(0f)] public float RetreatSpeed = .65f;
        [Range(.1f, .8f)] public float PatrolRadiusFraction = .42f;
        [Min(0f)] public float PatrolRadialGain = 3f;
        [Min(0f)] public float VelocityGain = 2.1f;
        [Min(0f)] public float BowlCompensation = .72f;
        [Range(0f, 1f)] public float PatrolInput = .75f;
        [Range(0f, 1f)] public float RetreatArc = .45f;
        [Range(0f, 1f)] public float WallMarginFraction = .17f;
        [Min(0f)] public float WallPredictionSeconds = .25f;
        [Min(0f)] public float StrikeRange = .065f;
        [Min(0f)] public float AvoidanceRange = .11f;
        [Min(0f)] public float EasyLeadSeconds = .06f;
        [Min(0f)] public float HardLeadSeconds = .28f;
        [Range(0f, 45f)] public float EasyAimError = 18f;
        [Range(0f, 45f)] public float HardAimError = 5f;
        [Min(0f)] public float MinimumStrikeRpm = 650f;
        [Min(0f)] public float FullControlRpm = 1600f;
        [Range(0f, 1f)] public float LowReserveInput = .4f;
        [Range(0f, 1f)] public float MinimumStrikeStability = .32f;
    }
}
