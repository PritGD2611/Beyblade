using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Planar blade contact; linear impulses are equal and opposite.
    /// Any rebound energy above the passive normal response is drawn from spin.</summary>
    public static class BattleContactSolver
    {
        private const float RpmToRad = Mathf.PI / 30f;

        public struct Result
        {
            public float Impulse, NormalImpulse, RpmLossA, RpmLossB, DissipatedNormalEnergy;
            // Relative to the supplied pair, or -1 for a contested hit.
            public int Attacker;
        }

        public static Result Resolve(ref TopState a, ref TopState b, TopSpec sa, TopSpec sb,
            Vector2 normal, BattleTuning tuning)
        {
            Vector2 relative = b.Velocity - a.Velocity;
            float closing = -Vector2.Dot(relative, normal);
            if (closing <= 0f) return new Result { Attacker = -1 };
            float rpmA = a.Rpm, rpmB = b.Rpm;
            float invMass = 1f / sa.Mass + 1f / sb.Mass;
            float inertiaA = Inertia(sa), inertiaB = Inertia(sb);
            float energyA = SpinEnergy(a.Rpm, inertiaA), energyB = SpinEnergy(b.Rpm, inertiaB);
            var pa = tuning.GetContactProfile(sa);
            var pb = tuning.GetContactProfile(sb);

            // The centre motion determines who initiates the hit; relative angle
            // distinguishes a direct collision from a tangential graze.
            float approachA = Mathf.Max(0f, Vector2.Dot(a.Velocity, normal));
            float approachB = Mathf.Max(0f, -Vector2.Dot(b.Velocity, normal));
            float shareA = approachA / Mathf.Max(.000001f, approachA + approachB);
            float shareB = 1f - shareA;
            float directness = Mathf.Clamp01(closing / Mathf.Max(.000001f, relative.magnitude));
            float driveA = Drive(a, sa, pa, tuning) * pb.KnockbackTaken;
            float driveB = Drive(b, sb, pb, tuning) * pa.KnockbackTaken;
            float drive = shareA * driveA + shareB * driveB;
            float restitution = Mathf.Clamp01(tuning.ContactRestitution);
            float incomingEnergy = .5f * closing * closing / invMass;
            float passiveRebound = incomingEnergy * restitution * restitution;
            float requestedRestitution = restitution + tuning.ContactSpinKick * drive * directness;
            float desiredExtraEnergy = incomingEnergy * requestedRestitution * requestedRestitution - passiveRebound;

            // Incoming directional drive determines damage exposure; an attacker
            // pays recoil and reflected energy but a clean hit favours its target.
            // Even a slow-spinning blade can strike hard if its centre is moving
            // quickly: the spin floor affects damage only, never energy creation.
            float damageDriveA = Mathf.Max(driveA, pa.Drive * Mathf.Sqrt(tuning.ContactDamageSpinFloor * sa.Attack) * pb.KnockbackTaken);
            float damageDriveB = Mathf.Max(driveB, pb.Drive * Mathf.Sqrt(tuning.ContactDamageSpinFloor * sb.Attack) * pa.KnockbackTaken);
            float exposureA = shareB * damageDriveB + shareA * pa.Recoil * pb.Reflect;
            float exposureB = shareA * damageDriveA + shareB * pb.Recoil * pa.Reflect;
            exposureA *= pa.DamageTaken / Mathf.Sqrt(sa.Defense);
            exposureB *= pb.DamageTaken / Mathf.Sqrt(sb.Defense);
            float weightA = exposureA / Mathf.Max(.000001f, exposureA + exposureB);
            // A finite contact transfers only a fraction of each rotor's spin
            // energy to normal rebound. Do not exhaust either rotor to satisfy
            // a requested kick; the actual rebound follows the available work.
            float transfer = Mathf.Clamp01(tuning.ContactMaxSpinEnergyTransfer);
            float budgetA = energyA * transfer, budgetB = energyB * transfer;
            float extra = Mathf.Clamp(desiredExtraEnergy, 0f, budgetA + budgetB);
            float costA = Mathf.Min(budgetA, extra * weightA);
            float costB = Mathf.Min(budgetB, extra - costA);
            costA = Mathf.Min(budgetA, extra - costB);
            float actualRestitution = Mathf.Sqrt((passiveRebound + costA + costB) / incomingEnergy);
            float jn = (1f + actualRestitution) * closing / invMass;
            a.Rpm = RpmFromEnergy(energyA - costA, inertiaA);
            b.Rpm = RpmFromEnergy(energyB - costB, inertiaB);

            // Coulomb-limited tangential slip exchanges signed angular momentum.
            Vector2 tangent = new Vector2(-normal.y, normal.x);
            float signA = Sign(sa), signB = Sign(sb);
            float wa = signA * a.Rpm * RpmToRad, wb = signB * b.Rpm * RpmToRad;
            float tangentSpeed = Vector2.Dot(relative, tangent) - wa * sa.Radius - wb * sb.Radius;
            float tangentMass = invMass + sa.Radius * sa.Radius / inertiaA + sb.Radius * sb.Radius / inertiaB;
            float friction = tuning.ContactFriction * Mathf.Sqrt(sa.Grip * sb.Grip);
            float jt = Mathf.Clamp(-tangentSpeed / tangentMass, -friction * jn, friction * jn);
            Vector2 impulse = normal * jn + tangent * jt;
            a.Velocity -= impulse / sa.Mass;
            b.Velocity += impulse / sb.Mass;
            a.Rpm = Mathf.Max(0f, signA * (wa - sa.Radius * jt / inertiaA) / RpmToRad);
            b.Rpm = Mathf.Max(0f, signB * (wb - sb.Radius * jt / inertiaB) / RpmToRad);

            float magnitude = impulse.magnitude;
            Damage(ref a, sa, magnitude, exposureA, tuning);
            Damage(ref b, sb, magnitude, exposureB, tuning);
            int attacker = -1;
            if (directness >= tuning.CleanHitShare)
            {
                if (shareA >= tuning.CleanHitShare) attacker = 0;
                else if (shareB >= tuning.CleanHitShare) attacker = 1;
            }
            if (attacker == 0 && rpmA - a.Rpm <= rpmB - b.Rpm)
                a.HitMomentum = Mathf.Clamp01(a.HitMomentum + tuning.ContactMomentumGain * directness);
            else if (attacker == 1 && rpmB - b.Rpm <= rpmA - a.Rpm)
                b.HitMomentum = Mathf.Clamp01(b.HitMomentum + tuning.ContactMomentumGain * directness);
            a.LastHitImpulse = b.LastHitImpulse = magnitude;
            return new Result
            {
                Impulse = magnitude, NormalImpulse = jn, Attacker = attacker,
                RpmLossA = Mathf.Max(0f, rpmA - a.Rpm), RpmLossB = Mathf.Max(0f, rpmB - b.Rpm),
                DissipatedNormalEnergy = Mathf.Max(0f, incomingEnergy - passiveRebound)
            };
        }

        private static float Drive(TopState s, TopSpec spec, BattleContactProfile profile, BattleTuning tuning)
            => profile.Drive * Mathf.Sqrt(Mathf.Max(0f, s.Rpm / tuning.ReferenceRpm) * spec.Attack) *
                (1f + s.HitMomentum * tuning.ContactMomentumDrive);

        private static void Damage(ref TopState s, TopSpec spec, float impulse, float exposure, BattleTuning tuning)
        {
            float shock = impulse / spec.Mass * exposure;
            float support = Mathf.Clamp01(s.Rpm / tuning.ReferenceRpm);
            float instability = shock * tuning.ContactStabilityPerShock *
                Mathf.Lerp(1.35f, .65f, support) / spec.Balance;
            s.Rpm = Mathf.Max(0f, s.Rpm - tuning.ContactRpmLossPerShock * shock);
            s.Stability = Mathf.Clamp01(s.Stability - instability);
            s.Wobble = Mathf.Min(85f, s.Wobble + instability * 45f);
            s.BurstStress = Mathf.Clamp01(s.BurstStress + shock * shock * tuning.ContactBurstPerShockSquared *
                Mathf.Lerp(1.45f, .8f, s.Stability) * Mathf.Lerp(1f, tuning.ContactHighSpinBurstFactor, support) / spec.BurstResistance);
            if (s.BurstStress >= 1f) s.Burst = true;
            if (shock >= tuning.ContactStaggerThreshold)
                s.StaggerSeconds = Mathf.Max(s.StaggerSeconds,
                    Mathf.Min(tuning.ContactMaxStagger, shock * tuning.ContactStaggerPerShock));
        }

        private static float Inertia(TopSpec s) => .55f * s.Mass * s.Radius * s.Radius;
        private static float Sign(TopSpec s) => s.Direction == SpinDirection.Left ? -1f : 1f;
        private static float SpinEnergy(float rpm, float inertia) => .5f * inertia * rpm * rpm * RpmToRad * RpmToRad;
        private static float RpmFromEnergy(float energy, float inertia)
            => Mathf.Sqrt(Mathf.Max(0f, 2f * energy / inertia)) / RpmToRad;
    }
}
