using System;
using UnityEngine;

namespace BeybladeCombat
{
    public enum BattleArchetype { Attack, Defense, Stamina, Balance }

    [Serializable]
    public struct BattleSpinProfile
    {
        [Range(1000f, 16000f)] public float MinRpm, MaxRpm;
        [Range(1f, 100f)] public float GroundLossRpmPerSecond;
        [Range(0f, 100f)] public float AirLossRpmPerSecondAtReference;

        public BattleSpinProfile(float min, float max, float ground, float air)
        {
            MinRpm = min; MaxRpm = max;
            GroundLossRpmPerSecond = ground; AirLossRpmPerSecondAtReference = air;
        }
    }

    [Serializable]
    public struct BattleContactProfile
    {
        [Range(.2f, 2f)] public float Drive, KnockbackTaken, DamageTaken, Recoil, Reflect;
        public BattleContactProfile(float drive, float knockback, float damage, float recoil, float reflect)
        {
            Drive = drive; KnockbackTaken = knockback; DamageTaken = damage; Recoil = recoil; Reflect = reflect;
        }
    }

    /// <summary>Shared authoritative balance configuration. RPM losses represent
    /// opposing torque divided by inertia; actual energy is still calculated from inertia.</summary>
    [CreateAssetMenu(menuName = "Beyblade Combat/Battle Tuning")]
    public sealed class BattleTuning : ScriptableObject
    {
        private static BattleTuning current;
        public static BattleTuning Current
        {
            get
            {
                if (!current)
                {
                    current = Resources.Load<BattleTuning>("BattleTuning");
                    if (!current)
                    {
                        current = CreateInstance<BattleTuning>();
                        current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return current;
            }
        }

        [Header("Launch and spin loss")]
        public BattleSpinProfile Attack = new BattleSpinProfile(6500f, 7500f, 35f, 12f);
        public BattleSpinProfile Defense = new BattleSpinProfile(6000f, 7000f, 32f, 10f);
        public BattleSpinProfile Stamina = new BattleSpinProfile(7500f, 8000f, 34f, 10f);
        public BattleSpinProfile Balance = new BattleSpinProfile(6500f, 7500f, 35f, 10f);
        [Range(1000f, 16000f)] public float ReferenceRpm = 7000f;
        [Range(8000f, 20000f)] public float MaxExplicitRpm = 16000f;
        public float MaxLaunchRpm => Mathf.Max(Mathf.Max(Attack.MaxRpm, Defense.MaxRpm),
            Mathf.Max(Stamina.MaxRpm, Balance.MaxRpm));
        public float MinLaunchRpm => Mathf.Min(Mathf.Min(Attack.MinRpm, Defense.MinRpm),
            Mathf.Min(Stamina.MinRpm, Balance.MinRpm));
        // Shared terminal threshold for match, simulation, archives and network snapshots.
        public const float StopRpm = 35f;
        [Range(90f, 600f)] public float MatchTimeoutSeconds = 300f;
        // Attribute a burst/ring-out to the most recent opponent contact within this interval.
        [Range(0f, 10f)] public float KnockoutCreditSeconds = 3f;
        [Range(0f, 1f)] public float GripLossExponent = .25f;
        [Range(0f, 1f)] public float StaminaLossExponent = .35f;
        [Range(0f, 3f)] public float AirRadiusExponent = .5f;
        [Range(.1f, 2f)] public float SurfaceFrictionOffset = .45f;
        [Range(.5f, 2f)] public float MaxLaunchTravelSpinFactor = 1.12f;
        [Range(100f, 8000f)] public float LaunchTravelReferenceRpm = 1000f;
        [Range(.5f, 8f)] public float MaxLaunchTravel = 4f;
        [Range(0f, .1f)] public float ScrapeTorque = .032f;
        [Range(0f, 5f)] public float ScrapeDrag = 2.5f;

        [Header("Gyro and steering")]
        [Range(.001f, .15f)] public float GyroMinimumSeconds = .028f;
        [Range(.02f, .5f)] public float GyroSupportBandSeconds = .152f;
        [Range(0f, 2f)] public float StabilityRecoveryBase = .12f;
        [Range(0f, 2f)] public float StabilityRecoveryBalance = .16f;
        [Range(0f, 2f)] public float UnsupportedInstability = .45f;
        [Range(.1f, 5f)] public float SteeringAcceleration = 1.15f;
        [Range(0f, 2f)] public float SteeringSlipLoss = .12f;
        [Range(0f, .5f)] public float SteeringStabilityLoss = .045f;
        [Range(0f, 1f)] public float BurstRecoveryPerSecond = .16f;

        [Header("Blade contacts")]
        public BattleContactProfile AttackContact = new BattleContactProfile(1.55f, 1f, 1f, .22f, .2f);
        public BattleContactProfile DefenseContact = new BattleContactProfile(.95f, .65f, .65f, .48f, .85f);
        public BattleContactProfile StaminaContact = new BattleContactProfile(.65f, 1f, .78f, .55f, .2f);
        public BattleContactProfile BalanceContact = new BattleContactProfile(1f, .9f, .9f, .4f, .35f);
        [Range(0f, 1f)] public float ContactRestitution = .42f;
        [Range(0f, 2f)] public float ContactSpinKick = .28f;
        // A brief blade engagement couples only part of each rotor's stored
        // energy into the normal rebound; friction and damage act separately.
        [Range(0f, 1f)] public float ContactMaxSpinEnergyTransfer = .4f;
        [Range(0f, .5f)] public float ContactFriction = .07f;
        [Range(0f, .2f)] public float ContactCooldownSeconds = .085f;
        [Range(0f, .1f)] public float ContactHeightTolerance = .012f;
        [Range(0f, .01f)] public float ContactEventMinimum = .0005f;
        [Range(1f, 1.5f)] public float ContactVisualRadiusMultiplier = 1.28f;
        [Range(0f, .01f)] public float ContactReleaseMargin = .002f;
        [Range(.1f, 5f)] public float ContactPressureSpeed = 1f;
        [Range(.1f, 2f)] public float ContactUnstickSeconds = .65f;
        [Range(0f, .5f)] public float ContactUnstickSpeed = .12f;
        [Range(.5f, 1f)] public float CleanHitShare = .65f;
        [Range(0f, 200f)] public float ContactRpmLossPerShock = 38f;
        [Range(0f, 1f)] public float ContactDamageSpinFloor = .65f;
        [Range(0f, 1f)] public float ContactHighSpinBurstFactor = .45f;
        [Range(0f, .2f)] public float ContactStabilityPerShock = .062f;
        [Range(0f, .2f)] public float ContactBurstPerShockSquared = .04f;
        [Range(0f, 10f)] public float ContactStaggerThreshold = 1.65f;
        [Range(0f, 1f)] public float ContactStaggerPerShock = .065f;
        [Range(0f, 1f)] public float ContactMaxStagger = .35f;
        [Range(0f, 1f)] public float StaggerControlMultiplier = .2f;
        [Range(0f, 1f)] public float ContactMomentumGain = .18f;
        [Range(0f, 1f)] public float ContactMomentumDecay = .12f;
        [Range(0f, 1f)] public float ContactMomentumDrive = .18f;
        [Range(0f, .5f)] public float ContactHopEnergyFraction = .04f;

        public BattleContactProfile GetContactProfile(TopSpec spec)
        {
            switch (Classify(spec))
            {
                case BattleArchetype.Attack: return AttackContact;
                case BattleArchetype.Defense: return DefenseContact;
                case BattleArchetype.Stamina: return StaminaContact;
                default: return BalanceContact;
            }
        }

        [Header("Archetype classification (assembled part stats)")]
        [Range(1f, 2f)] public float AttackThreshold = 1.22f;
        [Range(1f, 2f)] public float DefenseThreshold = 1.22f;
        [Range(1f, 2f)] public float StaminaThreshold = 1.12f;
        [Range(.8f, 1.2f)] public float StaminaAttackCeiling = 1.05f;
        [Range(.5f, 1f)] public float StaminaLowAttackThreshold = .95f;

        public static BattleArchetype GetArchetype(TopSpec spec) => Current.Classify(spec);

        public BattleArchetype Classify(TopSpec spec)
        {
            if (spec.Attack >= AttackThreshold && spec.Attack >= spec.Defense)
                return BattleArchetype.Attack;
            if (spec.Defense >= DefenseThreshold)
                return BattleArchetype.Defense;
            if ((spec.Stamina >= StaminaThreshold && spec.Attack <= StaminaAttackCeiling) ||
                (spec.Attack <= StaminaLowAttackThreshold && spec.Stamina > spec.Attack))
                return BattleArchetype.Stamina;
            return BattleArchetype.Balance;
        }

        public BattleSpinProfile GetProfile(TopSpec spec)
        {
            switch (Classify(spec))
            {
                case BattleArchetype.Attack: return Attack;
                case BattleArchetype.Defense: return Defense;
                case BattleArchetype.Stamina: return Stamina;
                default: return Balance;
            }
        }

        /// <summary>One shared launch mapping for player timing and deterministic AI.</summary>
        public static float LaunchRpm(TopSpec spec, float quality)
        {
            var profile = Current.GetProfile(spec);
            if (float.IsNaN(quality) || float.IsInfinity(quality)) quality = .5f;
            return Mathf.Lerp(profile.MinRpm, profile.MaxRpm, Mathf.Clamp01(quality));
        }

        /// <summary>Magnitude of continuous spin loss, before contact, steering and scraping.
        /// Floor loss responds to surface friction and tip grip; air loss grows with RPM squared.</summary>
        public float SpinLossRate(TopSpec spec, StadiumSpec arena, float rpm, bool grounded)
        {
            var profile = GetProfile(spec);
            float staminaFactor = Mathf.Pow(Mathf.Max(.2f, spec.Stamina), StaminaLossExponent);
            float surfaceFactor = (SurfaceFrictionOffset + Mathf.Max(0f, arena.Friction)) /
                (SurfaceFrictionOffset + 1f);
            float floor = grounded ? profile.GroundLossRpmPerSecond * surfaceFactor *
                Mathf.Pow(Mathf.Max(.2f, spec.Grip), GripLossExponent) / staminaFactor : 0f;
            float normalizedSpin = rpm / Mathf.Max(1f, ReferenceRpm);
            float air = profile.AirLossRpmPerSecondAtReference * normalizedSpin * normalizedSpin *
                Mathf.Pow(Mathf.Max(.015f, spec.Radius) / .035f, AirRadiusExponent) / staminaFactor;
            return Mathf.Max(0f, floor + air);
        }
    }
}
