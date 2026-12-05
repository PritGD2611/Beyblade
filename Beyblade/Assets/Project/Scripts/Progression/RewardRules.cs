using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Offline rewards only. Put a configured asset at Resources/RewardRules to override defaults.</summary>
    [CreateAssetMenu(fileName = "RewardRules", menuName = "Beyblade/Reward Rules")]
    public sealed class RewardRules : ScriptableObject
    {
        [Min(0)] public int StartingBalance = 500;
        [Min(0)] public int AchievementCoins = 50;
        [Min(0)] public int WinCoins = 90;
        [Min(0)] public int LossCoins = 25;
        [Min(0)] public int QualityCoins = 30;
        [Min(0)] public int BurstCoins = 25;
        [Min(0)] public int WinExperience = 75;
        [Min(0)] public int LossExperience = 30;
        [Min(0)] public int QualityExperience = 20;
        [Min(0)] public int BurstExperience = 15;
        [Min(1)] public int ExperiencePerLevel = 250;
        [Min(1)] public int CareerWinsPerTier = 3;
        [Min(0)] public int CareerTierBonus = 100;
        [Min(0)] public int KnockoutCoins = 12;
        [Min(0)] public int KnockoutExperience = 8;
        public TournamentDefinition[] Tournaments = TournamentDefinition.Defaults();
        public ChallengeDefinition[] Challenges = ChallengeDefinition.Defaults();

        internal int Coins(bool win, float quality, bool burst) =>
            Bounded(win ? WinCoins : LossCoins) + Mathf.RoundToInt(Bounded(QualityCoins) * quality) +
            (win && burst ? Bounded(BurstCoins) : 0);

        internal int Experience(bool win, float quality, bool burst) =>
            Bounded(win ? WinExperience : LossExperience) + Mathf.RoundToInt(Bounded(QualityExperience) * quality) +
            (win && burst ? Bounded(BurstExperience) : 0);

        // Preserve legacy duel economics. Multi-way placement is interpolated
        // between the existing win/loss budgets, with separate measured KO credit.
        internal int PlacementCoins(bool win, float quality, bool burst, int count, int placement, int knockouts) =>
            Coins(win, quality, burst) + PlacementBonus(win, count, placement, WinCoins, LossCoins) +
            (count > 2 ? Bounded(KnockoutCoins) * knockouts : 0);

        internal int PlacementExperience(bool win, float quality, bool burst, int count, int placement, int knockouts) =>
            Experience(win, quality, burst) + PlacementBonus(win, count, placement, WinExperience, LossExperience) +
            (count > 2 ? Bounded(KnockoutExperience) * knockouts : 0);

        static int PlacementBonus(bool win, int count, int placement, int winReward, int lossReward) =>
            !win && count > 2 && placement > 1 && placement < count
                ? Mathf.RoundToInt(Mathf.Max(0, Bounded(winReward) - Bounded(lossReward)) *
                    (count - placement) / (float)(count - 1)) : 0;

        internal static int Bounded(int value) => Mathf.Clamp(value, 0, 1000000);
        internal int LevelFor(int xp) => 1 + xp / Mathf.Clamp(ExperiencePerLevel, 1, 1000000);
        internal int TierFor(int wins) => 1 + wins / Mathf.Clamp(CareerWinsPerTier, 1, 1000000);
    }
}
