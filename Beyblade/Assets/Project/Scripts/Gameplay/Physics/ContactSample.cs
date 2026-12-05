using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Fixed-step contact observation, independent of damaging blade impacts.</summary>
    public readonly struct ContactSample
    {
        public readonly int A, B;
        public readonly Vector2 Point, Normal, RelativeVelocity;
        public readonly float Pressure, Duration;

        /// <summary>Slots are ascending; B=-1 means wall. Normal points A→B or outward;
        /// relative velocity is B−A (stationary wall), pressure 0..1, duration in seconds.</summary>
        public ContactSample(int a, int b, Vector2 point, Vector2 normal, Vector2 relativeVelocity,
            float pressure, float duration)
        {
            A = a; B = b; Point = point; Normal = normal; RelativeVelocity = relativeVelocity;
            Pressure = pressure; Duration = duration;
        }
    }
}
