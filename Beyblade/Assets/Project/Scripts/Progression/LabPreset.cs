using System;

namespace BeybladeCombat
{
    /// <summary>Portable laboratory configuration; no inventory or reward authority.</summary>
    [Serializable]
    public sealed class LabPreset
    {
        public const int SlotCount = 3;
        public string BladeA, RatchetA, TipA, BladeB, RatchetB, TipB, StadiumId;
        public SpinDirection DirectionA = SpinDirection.Right, DirectionB = SpinDirection.Right;
        public float RpmA = 1000f, RpmB = 1000f;
        public float QualityA = .85f, QualityB = .85f;
        public float TiltA = 8f, TiltB = 8f;
        public float AimA, AimB;
        // 0 = opposite lanes; 1 = close contact; 2 = offset approach.
        public int Spawn;

        internal LabPreset Copy() => (LabPreset)MemberwiseClone();
    }
}
