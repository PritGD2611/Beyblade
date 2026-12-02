using System;
using System.Collections.Generic;

namespace BeybladeCombat
{
    [Serializable]
    public sealed class ProfileSettings
    {
        public float MasterVolume = 1f;
        public float MusicVolume = 0.75f;
        public float EffectsVolume = 1f;
        public Difficulty Difficulty = Difficulty.Normal;
        public bool CameraShake = true;
        public int QualityLevel = -1;
        public int ResolutionWidth, ResolutionHeight;
        public int DisplayMode = -1;
        public float HudScale = 1f;
        public bool HighContrast;
        public bool ReducedMotion;

        internal void NormalizeAccessibility()
        {
            HudScale = float.IsNaN(HudScale) || float.IsInfinity(HudScale)
                ? 1f : Math.Max(1f, Math.Min(1.25f, HudScale));
        }

        internal ProfileSettings CopyNormalized()
        {
            var copy = (ProfileSettings)MemberwiseClone();
            copy.NormalizeAccessibility();
            return copy;
        }
    }

    [Serializable]
    public sealed class MatchRecord
    {
        public string MatchId;
        public string CompletedUtc;
        public MatchMode Mode;
        public bool Win;
        public bool Burst;
        public float Quality;
        public int Coins;
        public int Experience;
        // Additive v3 match evidence. Zero count means a legacy result without
        // measured placements; zero placement means a draw without a unique rank.
        public int CompetitorCount, Placement, Knockouts;
    }

    [Serializable]
    public sealed class SupiTransaction
    {
        public string Id, Type, Reason, TimestampUtc;
        public int Amount, PreviousBalance, NewBalance;
    }

    [Serializable]
    internal sealed class ProfileData
    {
        public int Version = 3;
        public int Revision;
        public int Balance;
        public int Experience;
        public int Wins;
        public int Losses;
        public int CareerWins;
        public int CareerLosses;
        public int WinStreak, BurstWins;
        public int PerfectLaunches, StableWins, CompletedTournaments;
        // Additive v3 fields: old profiles have no evidence for these objectives and start at zero.
        public int RingOutWins, SpinOutWins, EnduranceWins, CleanWins, PrecisionWins;
        public int CircuitWins, RiftWins, VortexWins;
        public List<ObjectiveCounter> ObjectiveCounters = new List<ObjectiveCounter>();
        public TournamentRun Tournament = new TournamentRun();
        public List<TournamentChampionshipRecord> TournamentChampionships = new List<TournamentChampionshipRecord>();
        public List<string> ClaimedChallenges = new List<string>();
        public List<string> Achievements = new List<string>();
        public List<SupiTransaction> Transactions = new List<SupiTransaction>();
        public string[] Equipped = new[] {"blade_ember","ratchet_standard","tip_flat"};
        public SpinDirection EquippedDirection = SpinDirection.Right;
        public string EquippedCosmetic = "";
        public bool StarterItemsGranted;
        public List<string> Owned = new List<string>();
        public List<string> ProcessedMatches = new List<string>();
        public List<MatchRecord> History = new List<MatchRecord>();
        public ProfileSettings Settings = new ProfileSettings();
        // Additive schema-3 field. Missing/empty entries represent unused lab slots.
        public LabPreset[] LabPresets = Array.Empty<LabPreset>();
        // Additive schema-3 first-clear evidence; absence means no encounters cleared.
        public List<EncounterClearRecord> EncounterClears = new List<EncounterClearRecord>();
    }

    [Serializable]
    internal sealed class ProfileEnvelope
    {
        public int Version;
        public string Payload;
        public string Checksum;
    }
}
