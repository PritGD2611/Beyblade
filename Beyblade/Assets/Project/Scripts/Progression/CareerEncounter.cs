using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Optional fixed local career encounter. Separate from tournament
    /// progression. The encounter reward is a once-only bonus for an actual
    /// victory satisfying every enabled objective; ordinary match rewards are
    /// independent. A null objective means victory alone qualifies.</summary>
    [Serializable]
    public sealed class CareerEncounterDefinition
    {
        public string Id, Name;
        [Min(1)] public int MinimumTier = 1;
        public TournamentRoundDefinition Round;
        public MatchObjective Objective;
        public string ObjectiveDescription;
        [Min(0)] public int RewardCoins, RewardExperience;

        /// <summary>Fresh definitions, including nested objects, on every call.</summary>
        public static CareerEncounterDefinition[] Defaults() => new[]
        {
            Encounter("circuit_guard", "Circuit Guard", 1, 110, 80,
                Difficulty.Easy, "standard", "blade_aegis", "ratchet_standard", "tip_ball", SpinDirection.Right,
                "A defensive right-spin rival on a shallow bowl. Match its direction and preserve spin through repeated clashes.",
                "Win with at least two top-to-top contacts.",
                new MatchObjective { MinimumTopContacts=2 }),
            Encounter("rift_pursuit", "Rift Pursuit", 1, 130, 95,
                Difficulty.Normal, "attack", "blade_aegis", "ratchet_feather", "tip_needle", SpinDirection.Left,
                "A left-spin defensive endurance rival in a low-rim arena. Prioritize launch timing and controlled movement.",
                "Win after at least 8 seconds with launch quality of at least 90%.",
                new MatchObjective { MinimumDuration=8f, MinimumQuality=.90f }),
            Encounter("vortex_reserve", "Vortex Reserve", 2, 150, 110,
                Difficulty.Normal, "bank", "blade_zephyr", "ratchet_standard", "tip_ball", SpinDirection.Right,
                "A mobile right-spin endurance rival on a high bank. Maintain your remaining spin rather than chasing every contact.",
                "Win with at least 500 RPM remaining.",
                new MatchObjective { MinimumFinalRpm=500f }),
            Encounter("prism_trial", "Prism Trial", 3, 190, 140,
                Difficulty.Hard, "standard", "blade_nova", "ratchet_anchor", "tip_ball", SpinDirection.Left,
                "A reinforced left-spin rival. High-quality timing and restrained steering help preserve your energy over a longer duel.",
                "Win after at least 15 seconds while spending no more than 0.006 J on steering.",
                new MatchObjective { MinimumDuration=15f, LimitControlEnergy=true, MaximumControlEnergy=.006f })
        };

        static CareerEncounterDefinition Encounter(string id, string name, int tier, int coins, int xp,
            Difficulty difficulty, string stadium, string blade, string ratchet, string tip, SpinDirection direction,
            string brief, string description, MatchObjective objective)
        {
            objective.CareerOnly = true;
            objective.StadiumId = stadium;
            return new CareerEncounterDefinition
            {
                Id=id, Name=name, MinimumTier=tier, RewardCoins=coins, RewardExperience=xp,
                Objective=objective, ObjectiveDescription=description,
                Round=new TournamentRoundDefinition
                {
                    Name=name, Difficulty=difficulty, StadiumId=stadium, OpponentId=blade,
                    OpponentRatchetId=ratchet, OpponentTipId=tip, OpponentDirection=direction, Brief=brief
                }
            };
        }
    }
}
