using Fusion;
using UnityEngine;

namespace BeybladeCombat
{
    public struct NetworkImpact : INetworkStruct
    {
        public int Sequence;
        public Vector2 Point;
        public float Impulse;
        public int A, B;
        public int AttackerSlot;
        public float NormalImpulse, RpmLossA, RpmLossB;
        public Vector2 Normal;
        public NetworkBool Critical;

        public static NetworkImpact From(int sequence, Impact impact) => new NetworkImpact
        {
            Sequence = sequence, Point = impact.Point, Impulse = impact.Impulse,
            A = impact.A, B = impact.B, AttackerSlot = impact.AttackerSlot,
            NormalImpulse = impact.NormalImpulse, RpmLossA = impact.RpmLossA, RpmLossB = impact.RpmLossB,
            Normal = impact.Normal, Critical = impact.Critical
        };
        public Impact ToImpact() => new Impact { Point = Point, Impulse = Impulse, A = A, B = B,
            AttackerSlot = AttackerSlot, NormalImpulse = NormalImpulse, RpmLossA = RpmLossA, RpmLossB = RpmLossB,
            Normal = Normal, Critical = Critical };
    }

    /// <summary>Full authoritative simulator state, packed into Fusion snapshot words.</summary>
    public struct NetworkTopSnapshot : INetworkStruct
    {
        public Vector2 Position, Velocity;
        public float Rpm, AngularMomentum, Energy, Stability, Wobble, BurstStress, Rotation, ScrapingTime;
        public NetworkBool Burst, Out;
        public float Height, VerticalVelocity, GyroSupport, ControlEnergySpent, LandingImpulse;
        public int LandingCount;
        public NetworkBool Grounded;
        public float LastHitImpulse, RpmDecayPerSecond, TimeAlive, StaggerSeconds, HitMomentum;

        public static NetworkTopSnapshot From(TopState state) => new NetworkTopSnapshot
        {
            Position = state.Position, Velocity = state.Velocity, Rpm = state.Rpm,
            AngularMomentum = state.AngularMomentum, Energy = state.Energy,
            Stability = state.Stability, Wobble = state.Wobble, BurstStress = state.BurstStress,
            Rotation = state.Rotation, ScrapingTime = state.ScrapingTime,
            Burst = state.Burst, Out = state.Out,
            Height = state.Height, VerticalVelocity = state.VerticalVelocity, Grounded = state.Grounded,
            GyroSupport = state.GyroSupport, ControlEnergySpent = state.ControlEnergySpent,
            LandingImpulse = state.LandingImpulse, LandingCount = state.LandingCount,
            LastHitImpulse = state.LastHitImpulse, RpmDecayPerSecond = state.RpmDecayPerSecond,
            TimeAlive = state.TimeAlive, StaggerSeconds = state.StaggerSeconds, HitMomentum = state.HitMomentum
        };

        public TopState ToState() => new TopState
        {
            Position = Position, Velocity = Velocity, Rpm = Rpm,
            AngularMomentum = AngularMomentum, Energy = Energy,
            Stability = Stability, Wobble = Wobble, BurstStress = BurstStress,
            Rotation = Rotation, ScrapingTime = ScrapingTime, Burst = Burst, Out = Out,
            Height = Height, VerticalVelocity = VerticalVelocity, Grounded = Grounded,
            GyroSupport = GyroSupport, ControlEnergySpent = ControlEnergySpent,
            LandingImpulse = LandingImpulse, LandingCount = LandingCount,
            LastHitImpulse = LastHitImpulse, RpmDecayPerSecond = RpmDecayPerSecond,
            TimeAlive = TimeAlive, StaggerSeconds = StaggerSeconds, HitMomentum = HitMomentum
        };

        public static TopState Interpolate(NetworkTopSnapshot from, NetworkTopSnapshot to, float alpha)
        {
            var result = to.ToState();
            result.Position = Vector2.Lerp(from.Position, to.Position, alpha);
            result.Velocity = Vector2.Lerp(from.Velocity, to.Velocity, alpha);
            result.Rpm = Mathf.Lerp(from.Rpm, to.Rpm, alpha);
            result.AngularMomentum = Mathf.Lerp(from.AngularMomentum, to.AngularMomentum, alpha);
            result.Energy = Mathf.Lerp(from.Energy, to.Energy, alpha);
            result.Stability = Mathf.Lerp(from.Stability, to.Stability, alpha);
            result.Wobble = Mathf.Lerp(from.Wobble, to.Wobble, alpha);
            result.BurstStress = Mathf.Lerp(from.BurstStress, to.BurstStress, alpha);
            result.Rotation = Mathf.LerpAngle(from.Rotation, to.Rotation, alpha);
            result.ScrapingTime = Mathf.Lerp(from.ScrapingTime, to.ScrapingTime, alpha);
            result.Height = Mathf.Lerp(from.Height, to.Height, alpha);
            result.VerticalVelocity = Mathf.Lerp(from.VerticalVelocity, to.VerticalVelocity, alpha);
            result.GyroSupport = Mathf.Lerp(from.GyroSupport, to.GyroSupport, alpha);
            result.ControlEnergySpent = Mathf.Lerp(from.ControlEnergySpent, to.ControlEnergySpent, alpha);
            result.RpmDecayPerSecond = Mathf.Lerp(from.RpmDecayPerSecond, to.RpmDecayPerSecond, alpha);
            result.TimeAlive = Mathf.Lerp(from.TimeAlive, to.TimeAlive, alpha);
            result.StaggerSeconds = Mathf.Lerp(from.StaggerSeconds, to.StaggerSeconds, alpha);
            result.HitMomentum = Mathf.Lerp(from.HitMomentum, to.HitMomentum, alpha);
            // Grounded, landing count and last landing impulse belong to the newer snapshot.
            return result;
        }
    }

    public enum OnlineMatchPhase { WaitingForPlayers, Ready, Launching, Running, Finished, Disconnected }

    public static class OnlineLaunchRules
    {
        // Shared wire limits. Client-provided strength is never allowed outside these bounds.
        public static float MinRpm => BattleTuning.Current.MinLaunchRpm;
        public static float MaxRpm => BattleTuning.Current.MaxLaunchRpm;
        public const float MaxAngle = 25f;
        public const float MaxAim = 45f;

        /// <summary>Shared timing mapping for the marker, independent of its travel direction.</summary>
        public static float QualityFromCharge(float charge) => Mathf.Clamp01(1f - Mathf.Abs(charge - LaunchFeedbackConfig.Target) / LaunchFeedbackConfig.Target);

        /// <summary>-1 denotes a legacy signature without a measured marker position.</summary>
        public static bool ValidTiming(float charge, float quality) => charge == -1f ||
            (Finite(charge) && charge >= 0f && charge <= 1f && Mathf.Abs(QualityFromCharge(charge) - quality) <= .0001f);

        public static bool TryValidateForSpec(float rpm, float angle, float aim, float quality,
            TopSpec spec, out LaunchSignature launch)
        {
            SpinDirection direction = spec.Direction;
            launch = default;
            if (!Finite(rpm) || !Finite(angle) || !Finite(aim) || !Finite(quality) ||
                rpm < MinRpm || rpm > MaxRpm || angle < 0f || angle > MaxAngle ||
                Mathf.Abs(aim) > MaxAim || quality < 0f || quality > 1f ||
                (direction != SpinDirection.Right && direction != SpinDirection.Left))
                return false;

            float authoritativeRpm = BattleTuning.LaunchRpm(spec, quality);
            if (Mathf.Abs(rpm - authoritativeRpm) > 1f) return false;
            launch = new LaunchSignature
            {
                Rpm = authoritativeRpm, Angle = angle, Aim = aim,
                Quality = quality, Direction = direction
            };
            return true;
        }

        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
