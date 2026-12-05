using System;
using UnityEngine;

namespace BeybladeCombat.Vfx
{
    public enum VfxQualityTier { Low, Medium, High, Ultra }

    /// <summary>Session-local presentation budgets. Does not alter simulation, time or save data.</summary>
    public static class VfxQualitySettings
    {
        public static VfxQualityTier Tier { get; private set; } = VfxQualityTier.High;
        public static bool PostFxEnabled { get; private set; } = true;
        public static uint Revision { get; private set; }
        public static event Action Changed;

        public static void SetTier(VfxQualityTier tier)
        {
            if ((uint)tier > (uint)VfxQualityTier.Ultra || Tier == tier) return;
            Tier = tier;
            NotifyChanged();
        }

        // Independent user switch; individual tiers may still simplify the enabled stack.
        public static void SetPostFx(bool enabled)
        {
            if (PostFxEnabled == enabled) return;
            PostFxEnabled = enabled;
            NotifyChanged();
        }

        public static float Scale(float low, float medium, float high, float ultra)
        {
            switch (Tier)
            {
                case VfxQualityTier.Low: return low;
                case VfxQualityTier.Medium: return medium;
                case VfxQualityTier.Ultra: return ultra;
                default: return high;
            }
        }

        public static int Budget(int low, int medium, int high, int ultra)
        {
            switch (Tier)
            {
                case VfxQualityTier.Low: return low;
                case VfxQualityTier.Medium: return medium;
                case VfxQualityTier.Ultra: return ultra;
                default: return high;
            }
        }

        static void NotifyChanged()
        {
            unchecked { Revision++; }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            Tier = VfxQualityTier.High;
            PostFxEnabled = true;
            Revision = 0;
            Changed = null;
        }
    }
}
