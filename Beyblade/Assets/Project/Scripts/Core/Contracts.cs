using System;
using UnityEngine;

namespace BeybladeCombat
{
    public enum SpinDirection { Right = 1, Left = -1 }
    public enum PartKind { Blade, Ratchet, Tip }
    public enum Difficulty { Easy, Normal, Hard }
    public enum MatchMode { Practice, SinglePlayer, Career, Online }
    public enum FinishReason { None, SpinOut, RingOut, Burst, Timeout, Draw, Disconnect }

    /// <summary>Mass in kg, radius and centre of mass height in metres; other properties are dimensionless multipliers.</summary>
    [Serializable] public struct TopSpec
    {
        public float Mass, Radius, CenterOfMass, Grip, Attack, Defense, Stamina, Balance, BurstResistance;
        public SpinDirection Direction;
    }
    /// <summary>Lengths in metres, banking in degrees and escape speed in m/s.</summary>
    [Serializable] public struct StadiumSpec
    {
        public float Radius, WallHeight, Friction, Banking, Restitution, EscapeSpeed;
    }
    /// <summary>Validated initial launch conditions. Aim and tilt are degrees, quality is normalized.</summary>
    [Serializable] public struct LaunchSignature
    {
        public float Rpm, Angle, Aim, Quality;
        public SpinDirection Direction;
    }
    /// <summary>Authoritative snapshot; RPM is magnitude, direction belongs to TopSpec.</summary>
    [Serializable] public struct TopState
    {
        public Vector2 Position, Velocity;
        public float Rpm, AngularMomentum, Energy, Stability, Wobble, BurstStress, Rotation, ScrapingTime;
        public bool Burst, Out;
        // Height above the local stadium surface (m), vertical velocity (m/s).
        public float Height, VerticalVelocity;
        public bool Grounded;
        // Dimensionless gyro support, cumulative rotational energy spent on control (J),
        // most recent landing impulse (N.s), and cumulative landing count.
        public float GyroSupport, ControlEnergySpent, LandingImpulse;
        public int LandingCount;
        // Authoritative contact telemetry and short-lived steering/momentum state.
        public float LastHitImpulse, RpmDecayPerSecond, TimeAlive, StaggerSeconds, HitMomentum;
    }
    public struct Impact
    {
        public Vector2 Point;
        public Vector2 Normal;
        public bool Critical;
        public float Impulse;
        public int A, B;
        // AttackerSlot is -1 for walls or contested collisions.
        public int AttackerSlot;
        public float NormalImpulse, RpmLossA, RpmLossB;
    }
}
