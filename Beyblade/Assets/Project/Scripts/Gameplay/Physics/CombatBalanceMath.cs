using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Allocation-free balance formulas shared by the authoritative fixed-step simulation.</summary>
    public static class CombatBalanceMath
    {
        private static float AttackLean(TopSpec spec, CombatBalanceConfig config) =>
            Mathf.Clamp01((spec.Attack - Mathf.Max(1f, spec.Defense)) /
                Mathf.Max(.001f, config.MovementStatBlendRange));

        private static float DefenseLean(TopSpec spec, CombatBalanceConfig config) =>
            Mathf.Clamp01((spec.Defense - Mathf.Max(1f, spec.Attack)) /
                Mathf.Max(.001f, config.MovementStatBlendRange));

        /// <summary>Continuous movement cost from assembled stats, with neutral Balance at 1.</summary>
        public static float MovementMultiplier(TopSpec spec, CombatBalanceConfig config)
        {
            float attack = AttackLean(spec, config), defense = DefenseLean(spec, config);
            float stamina = Mathf.Clamp01((spec.Stamina - 1f) /
                Mathf.Max(.001f, config.MovementStatBlendRange)) * (1f - Mathf.Max(attack, defense));
            return Mathf.Max(.1f, 1f + attack * (config.AttackMoveMultiplier - 1f) +
                defense * (config.DefenseMoveMultiplier - 1f) + stamina * (config.StaminaMoveMultiplier - 1f));
        }

        /// <summary>Speed-adjusted control cost. The positive-work floor prevents free acceleration.</summary>
        public static float SteeringCost(float positiveWork, float baseSlip, float speed, TopSpec spec,
            CombatBalanceConfig config)
        {
            positiveWork = Mathf.Max(0f, positiveWork);
            float speedFactor = 1f + config.MovementSpeedFactor *
                Mathf.Clamp01(speed / Mathf.Max(.001f, config.MovementSpeedReference));
            return Mathf.Max(positiveWork, (positiveWork + Mathf.Max(0f, baseSlip) * speedFactor) *
                MovementMultiplier(spec, config));
        }

        /// <summary>Charge from continuous motion and bounded heading change, never from an impact impulse.</summary>
        public static void AdvanceMomentum(ref TopState state, TopSpec spec, Vector2 previousVelocity,
            float dt, CombatBalanceConfig config)
        {
            if (dt <= 0f) return;
            float minSpeed = Mathf.Max(.001f, config.MomentumMinSpeed);
            if (!state.Grounded || previousVelocity.sqrMagnitude < minSpeed * minSpeed ||
                state.Velocity.sqrMagnitude < minSpeed * minSpeed)
            {
                state.HitMomentum = Mathf.Max(0f, state.HitMomentum - config.MomentumDecayPerSecond * dt);
                return;
            }

            float cross = previousVelocity.x * state.Velocity.y - previousVelocity.y * state.Velocity.x;
            float turn = Mathf.Abs(Mathf.Atan2(cross, Vector2.Dot(previousVelocity, state.Velocity))) * Mathf.Rad2Deg;
            if (turn < config.MomentumMinTurnRate * dt)
            {
                // A charged top may run straight into its target; incomplete charge leaks slowly.
                if (state.HitMomentum < 1f)
                    state.HitMomentum = Mathf.Max(0f, state.HitMomentum - config.MomentumStraightDecayPerSecond * dt);
                return;
            }

            float gain = Mathf.Lerp(1f, config.MomentumAttackGain, AttackLean(spec, config)) *
                Mathf.Lerp(1f, config.MomentumDefenseGain, DefenseLean(spec, config));
            state.HitMomentum = Mathf.Clamp01(state.HitMomentum + gain *
                Mathf.Min(turn, Mathf.Max(0f, config.MomentumMaxTurnRate) * dt) /
                Mathf.Max(1f, config.MomentumTurnDegrees));
        }

        /// <summary>Relative damage resistance, normalized to one for a neutral defender.</summary>
        public static float ReceiverResistance(TopSpec spec, CombatBalanceConfig config)
            => (1f + Mathf.Max(0f, config.ReceiverDefenseWeight)) /
                (1f + Mathf.Max(0f, config.ReceiverDefenseWeight) * Mathf.Max(.2f, spec.Defense));

        /// <summary>Recoil as a fraction of outgoing damage, lower for Attack-leaning tops.</summary>
        public static float RecoilMultiplier(TopSpec spec, CombatBalanceConfig config)
            => Mathf.Clamp01(config.RecoilShare) * Mathf.Lerp(1f, config.AttackRecoilMultiplier, AttackLean(spec, config));
    }
}
