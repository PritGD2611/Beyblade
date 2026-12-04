using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Presentation-only rating bands, measured as absolute timing-marker error.</summary>
    [CreateAssetMenu(menuName = "Beyblade Combat/Launch Feedback")]
    public sealed class LaunchFeedbackConfig : ScriptableObject
    {
        public const float Target = .8f;
        [Range(0, 1)] public float PerfectError = .02f, GreatError = .05f, GoodError = .10f, PoorError = .20f;
        [Min(0)] public float ReadoutSeconds = 3f;
        static LaunchFeedbackConfig current;
        public static LaunchFeedbackConfig Current
        {
            get
            {
                if (!current)
                {
                    current = Resources.Load<LaunchFeedbackConfig>("LaunchFeedbackConfig");
                    if (!current) { current = CreateInstance<LaunchFeedbackConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                }
                return current;
            }
        }

        public LaunchRating Rate(float charge)
        {
            float error = Mathf.Abs(charge - Target);
            const float epsilon = .00001f;
            if (error <= PerfectError + epsilon) return LaunchRating.Perfect;
            if (error <= GreatError + epsilon) return LaunchRating.Great;
            if (error <= GoodError + epsilon) return LaunchRating.Good;
            if (error <= PoorError + epsilon) return LaunchRating.Poor;
            return LaunchRating.Miss;
        }
    }

    public enum LaunchRating { Unknown, Perfect, Great, Good, Poor, Miss }

    /// <summary>Actual committed launch marker and resulting physical conditions. Unknown timing stays unknown.</summary>
    public readonly struct LaunchResult
    {
        public readonly float Charge, Quality, Rpm, Stability, RpmBonus, StabilityBonus;
        public readonly LaunchRating Rating;
        // +1 rising, -1 falling, 0 unknown. Below/above target is always defined when timing is known.
        public readonly int TravelDirection;
        public float Target => LaunchFeedbackConfig.Target;
        public float Delta => Charge - Target;
        public bool HasTiming => Rating != LaunchRating.Unknown;
        public string RatingText => Rating.ToString().ToUpperInvariant();

        public LaunchResult(TopSpec spec, LaunchSignature signature, float charge, int travelDirection = 0)
        {
            Quality = Mathf.Clamp01(signature.Quality);
            Rpm = signature.Rpm;
            Stability = InitialStability(Quality, signature.Angle);
            RpmBonus = Rpm - BattleTuning.LaunchRpm(spec, 0f);
            StabilityBonus = Stability - InitialStability(0f, signature.Angle);
            Charge = charge;
            Rating = charge >= 0f && charge <= 1f && !float.IsNaN(charge)
                ? LaunchFeedbackConfig.Current.Rate(charge) : LaunchRating.Unknown;
            TravelDirection = travelDirection;
        }

        /// <summary>Shared launch stability formula; quality and tilt have the same physical bounds as simulation.</summary>
        public static float InitialStability(float quality, float tilt) =>
            Mathf.Clamp01(.76f + Mathf.Clamp01(quality) * .24f - Mathf.Clamp(Mathf.Abs(tilt), 0f, 65f) * .008f);

        public string Compact => HasTiming ? $"Launch {Charge:P0} • {RatingText}" : $"Launch quality {Quality:P0} (timing unavailable)";

        public string Readout
        {
            get
            {
                if (!HasTiming) return Compact;
                string direction = Mathf.Abs(Delta) < .00001f ? "ON TARGET" :
                    TravelDirection == 0 ? (Delta < 0f ? "BELOW" : "ABOVE") :
                    (Delta * TravelDirection < 0f ? "EARLY" : "LATE");
                return $"LAUNCH {Charge:P0} • TARGET {Target:P0} • {Delta * 100f:+0.0;-0.0;0.0} pp {direction} • {RatingText}";
            }
        }

        public string BonusText => $"{Rpm:N0} RPM • {Stability:P0} stability (+{RpmBonus:N0} RPM / +{StabilityBonus * 100f:0.0} pp vs minimum timing quality)";
    }
}
