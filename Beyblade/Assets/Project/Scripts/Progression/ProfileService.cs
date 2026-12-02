using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Local progression. All mutations are committed to disk before publication.</summary>
    public sealed partial class ProfileService
    {
        const int SchemaVersion = 3;
        const int MaximumValue = 1000000000;
        const int MaximumIds = 100000;
        const int HistoryLimit = 100;
        const long MaximumSaveBytes = 64L * 1024L * 1024L;
        static readonly object Gate = new object();
        static readonly string[] StarterIds =
        {
            "blade_ember", "blade_aegis", "blade_zephyr", "ratchet_standard",
            "tip_flat", "tip_ball", "tip_needle"
        };

        readonly string path;
        readonly RewardRules rules;
        ProfileData data;

        public string LastError { get; private set; }
        public bool IsReadOnly { get; private set; }
        public bool RecoveredFromBackup { get; private set; }
        public int Balance => data.Balance;
        public int Experience => data.Experience;
        public int Level => rules.LevelFor(data.Experience);
        public int Wins => data.Wins;
        public int Losses => data.Losses;
        public int CareerWins => data.CareerWins;
        public int CareerLosses => data.CareerLosses;
        public int CareerTier => rules.TierFor(data.CareerWins);
        public string[] Inventory => data.Owned.ToArray();
        public string[] Achievements => data.Achievements.ToArray();
        public string[] Equipped => (string[])data.Equipped.Clone();
        public SpinDirection EquippedDirection => data.EquippedDirection;
        public string EquippedCosmetic => data.EquippedCosmetic ?? "";
        public SupiTransaction[] Transactions => data.Transactions.ConvertAll(entry =>
            JsonUtility.FromJson<SupiTransaction>(JsonUtility.ToJson(entry))).ToArray();
        public MatchRecord[] History => data.History.ConvertAll(entry =>
            JsonUtility.FromJson<MatchRecord>(JsonUtility.ToJson(entry))).ToArray();
        public ProfileSettings Settings => data.Settings.CopyNormalized();

        public ProfileService() : this(Path.Combine(Application.persistentDataPath, "profile-v1.json"),
            Resources.Load<RewardRules>("RewardRules")) { }

        /// <summary>Explicit file path permits isolated tests and independent profiles.</summary>
        public ProfileService(string savePath, RewardRules rewardRules = null)
        {
            if (string.IsNullOrWhiteSpace(savePath)) throw new ArgumentException("A save path is required.", nameof(savePath));
            path = Path.GetFullPath(savePath);
            rules = rewardRules != null ? rewardRules : ScriptableObject.CreateInstance<RewardRules>();
            lock (Gate)
            {
                data = LoadCurrent() ?? NewProfile();
            }
        }

        public bool Owns(string id) => ValidId(id) && data.Owned.Contains(id);

        /// <summary>Cost must come from the trusted local content catalog, not an arbitrary UI input.</summary>
        public bool Purchase(string id, int cost)
        {
            if (!ValidId(id) || cost < 0 || cost > MaximumValue) return false;
            return Transact(next =>
            {
                if (next.Owned.Contains(id) || next.Balance < cost || next.Owned.Count >= MaximumIds) return false;
                ChangeBalance(next, -cost, "Purchase", id);
                next.Owned.Add(id);
                return true;
            });
        }

        public bool Equip(string blade, string ratchet, string tip, SpinDirection direction)
        {
            if (!Enum.IsDefined(typeof(SpinDirection), direction)) return false;
            var ids = new[] {blade, ratchet, tip};
            return Transact(next =>
            {
                foreach (var id in ids) if (!ValidId(id) || !next.Owned.Contains(id)) return false;
                next.Equipped = ids;
                next.EquippedDirection = direction;
                return true;
            });
        }

        public bool EquipCosmetic(string id)
        {
            if (id == null || (id.Length != 0 && !ValidId(id))) return false;
            return Transact(next =>
            {
                if (id.Length != 0 && !next.Owned.Contains(id)) return false;
                next.EquippedCosmetic = id;
                return true;
            });
        }

        /// <summary>One-time, catalog-defined starter inventory. Repeated calls are harmless.</summary>
        public bool EnsureStarterItems(IEnumerable<string> ids)
        {
            if (ids == null) return false;
            var items = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                if (!ValidId(id)) return false;
                items.Add(id);
                if (items.Count > MaximumIds) return false;
            }
            if (items.Count == 0) return false;
            return Transact(next =>
            {
                if (next.StarterItemsGranted) return items.IsSubsetOf(next.Owned);
                foreach (string id in items)
                    if (!next.Owned.Contains(id)) next.Owned.Add(id);
                if (next.Owned.Count > MaximumIds) return false;
                next.StarterItemsGranted = true;
                return true;
            });
        }

        /// <summary>For completed, locally simulated single-player matches only.</summary>
        public bool RecordMatch(string matchId, bool win, float quality, bool burst) =>
            RecordMatch(matchId, win, quality, burst, MatchMode.SinglePlayer);

        /// <summary>Online and practice matches never alter local progression.</summary>
        public bool RecordMatch(string matchId, bool win, float quality, bool burst, MatchMode mode) =>
            RecordMatch(matchId, win, quality, burst, mode, 0);

        public bool RecordMatch(string matchId, bool win, float quality, bool burst, MatchMode mode, float stability)
        {
            if (!ValidId(matchId) || float.IsNaN(quality) || float.IsInfinity(quality) ||
                (mode != MatchMode.SinglePlayer && mode != MatchMode.Career)) return false;
            quality = Mathf.Clamp01(quality);
            return Transact(next => RecordMatchCore(next, matchId, win, quality, burst, mode, stability));
        }

        bool RecordMatchCore(ProfileData next, string matchId, bool win, float quality, bool burst, MatchMode mode, float stability,
            int count = 0, int placement = 0, int knockouts = 0)
        {
                if (!ValidPlacementEvidence(win, count, placement, knockouts)) return false;
                if (next.ProcessedMatches.Contains(matchId) || next.ProcessedMatches.Count >= MaximumIds) return false;
                int before = next.Balance;
                int coins = rules.PlacementCoins(win, quality, burst, count, placement, knockouts);
                int xp = rules.PlacementExperience(win, quality, burst, count, placement, knockouts);
                if (win) next.Wins++;
                else next.Losses++;
                if (mode == MatchMode.Career)
                {
                    if (win)
                    {
                        int previousTier = rules.TierFor(next.CareerWins);
                        next.CareerWins++;
                        if (rules.TierFor(next.CareerWins) > previousTier)
                            coins += RewardRules.Bounded(rules.CareerTierBonus);
                    }
                    else next.CareerLosses++;
                }
                coins = Math.Min(coins, MaximumValue - next.Balance);
                xp = Math.Min(xp, MaximumValue - next.Experience);
                ChangeBalance(next, coins, "Match reward", matchId);
                next.WinStreak = win ? next.WinStreak + 1 : 0;
                if (win && burst) next.BurstWins++;
                if (win && quality >= .90f) next.PrecisionWins++;
                if (quality >= .95f) next.PerfectLaunches++;
                if (win && stability >= .95f && !float.IsInfinity(stability)) next.StableWins++;
                if (win) Unlock(next, "First victory");
                if (quality >= .95f) Unlock(next, "Perfect launch");
                if (next.WinStreak >= 10) Unlock(next, "Ten-win streak");
                if (next.CareerWins >= 3) Unlock(next, "Circuit contender");
                if (next.BurstWins >= 5) Unlock(next, "Burst specialist");
                if (win && stability >= .95f) Unlock(next, "Stability master");
                coins = next.Balance - before;
                next.Experience += xp;
                next.ProcessedMatches.Add(matchId);
                next.History.Add(new MatchRecord
                {
                    MatchId = matchId, CompletedUtc = DateTime.UtcNow.ToString("O"),
                    Mode = mode, Win = win, Quality = quality, Burst = win && burst,
                    Coins = coins, Experience = xp, CompetitorCount = count, Placement = placement, Knockouts = knockouts
                });
                if (next.History.Count > HistoryLimit) next.History.RemoveAt(0);
                return true;
        }

        static bool ValidPlacementEvidence(bool win, int count, int placement, int knockouts)
        {
            if (count == 0) return placement == 0 && knockouts == 0;
            return count >= 2 && count <= 8 && placement >= 0 && placement <= count &&
                win == (placement == 1) && knockouts >= 0 && knockouts < count;
        }

        public bool UpdateSettings(ProfileSettings settings)
        {
            if (settings == null) return false;
            ProfileSettings snapshot = settings.CopyNormalized();
            if (!ValidSettings(snapshot)) return false;
            return Transact(next =>
            {
                next.Settings = snapshot;
                return true;
            });
        }

        public void Save() => TrySave();
        public bool TrySave() => Transact(_ => true);

        ProfileData NewProfile()
        {
            var profile = new ProfileData {StarterItemsGranted = true, Owned = new List<string>(StarterIds)};
            ChangeBalance(profile, RewardRules.Bounded(rules.StartingBalance), "Opening balance", "Starter grant");
            return profile;
        }

        static void ChangeBalance(ProfileData p, int amount, string type, string reason)
        {
            int previous = p.Balance;
            p.Balance += amount;
            p.Transactions.Add(new SupiTransaction {Id = Guid.NewGuid().ToString("N"), Type=type,
                Reason=reason, TimestampUtc=DateTime.UtcNow.ToString("O"), Amount=amount,
                PreviousBalance=previous, NewBalance=p.Balance});
        }

        void Unlock(ProfileData p, string achievement)
        {
            if (p.Achievements.Contains(achievement)) return;
            p.Achievements.Add(achievement);
            ChangeBalance(p, Math.Min(RewardRules.Bounded(rules.AchievementCoins), MaximumValue-p.Balance),
                "Achievement reward", achievement);
        }

        bool Transact(Func<ProfileData, bool> mutate)
        {
            lock (Gate)
            {
                // Re-read under the process-wide lock to avoid overwriting another instance's progress.
                ProfileData current = LoadCurrent();
                if (IsReadOnly) return false;
                if (current != null) data = current;
                else if (data.Revision != 0)
                {
                    LastError = "Previously saved profile disappeared; refusing to recreate it automatically.";
                    return false;
                }
                ProfileData next = Clone(data);
                if (!mutate(next)) return false;
                if (next.Revision == int.MaxValue)
                {
                    LastError = "Profile revision limit reached.";
                    return false;
                }
                next.Revision++;
                if (!Validate(next))
                {
                    LastError = "Profile validation failed.";
                    return false;
                }
                try
                {
                    WriteAtomic(next);
                    data = next;
                    LastError = null;
                    return true;
                }
                catch (Exception ex) when (IsStorageError(ex))
                {
                    LastError = ex.Message;
                    Debug.LogWarning("Profile save failed: " + ex.Message);
                    return false;
                }
            }
        }

        ProfileData LoadCurrent()
        {
            IsReadOnly = false;
            RecoveredFromBackup = false;
            LastError = null;
            bool primaryExists = File.Exists(path);
            bool backupExists = File.Exists(path + ".bak");
            if (!primaryExists && !backupExists) return null;

            try
            {
                if (primaryExists) return ReadValidated(path);
            }
            catch (UnsupportedProfileException ex)
            {
                IsReadOnly = true;
                LastError = ex.Message;
                return null;
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                LastError = ex.Message;
            }

            if (backupExists)
            {
                try
                {
                    ProfileData backup = ReadValidated(path + ".bak");
                    RecoveredFromBackup = true;
                    return backup;
                }
                catch (Exception ex) when (IsStorageError(ex) || ex is UnsupportedProfileException)
                {
                    LastError = ex.Message;
                }
            }

            IsReadOnly = true;
            LastError = "No valid profile could be loaded. Existing files were preserved. " + LastError;
            return null;
        }

        static ProfileData ReadValidated(string file)
        {
            if (new FileInfo(file).Length > MaximumSaveBytes) throw new InvalidDataException("Profile is too large.");
            var envelope = JsonUtility.FromJson<ProfileEnvelope>(File.ReadAllText(file, Encoding.UTF8));
            if (envelope == null || envelope.Version <= 0) throw new InvalidDataException("Invalid profile envelope.");
            if (envelope.Version > SchemaVersion) throw new UnsupportedProfileException("Profile was written by a newer game version.");
            if (string.IsNullOrEmpty(envelope.Payload) || !string.Equals(Hash(envelope.Payload), envelope.Checksum, StringComparison.Ordinal))
                throw new InvalidDataException("Profile checksum failed.");
            var result = JsonUtility.FromJson<ProfileData>(envelope.Payload);
            if (result != null && result.Version > SchemaVersion)
                throw new UnsupportedProfileException("Profile payload uses a newer schema.");
            if (result != null && result.Version == 1 && envelope.Version == 1)
            {
                result.Version = 2;
                result.Achievements = new List<string>();
                result.Transactions = new List<SupiTransaction>();
                result.Equipped = new[] {"blade_ember","ratchet_standard","tip_flat"};
                result.EquippedDirection = SpinDirection.Right;
                int opening = result.Balance;
                result.Balance = 0;
                ChangeBalance(result, opening, "Opening balance", "Migrated prior balance");
            }
            if (result != null && result.Version == 2 && envelope.Version <= 2)
            {
                result.Version = SchemaVersion;
                result.EquippedCosmetic = "";
                result.Tournament = new TournamentRun();
                result.ClaimedChallenges = new List<string>();
                // Older history is bounded; recover only qualifying launches that are known.
                if (result.History != null)
                    foreach (var match in result.History)
                        if (match != null && match.Quality >= .95f) result.PerfectLaunches++;
                if (result.Achievements != null && result.Achievements.Contains("Perfect launch"))
                    result.PerfectLaunches = Math.Max(1, result.PerfectLaunches);
                if (result.Achievements != null && result.Achievements.Contains("Stability master"))
                    result.StableWins = 1;
                if (result.Settings != null)
                {
                    result.Settings.QualityLevel = -1;
                    result.Settings.ResolutionWidth = result.Settings.ResolutionHeight = 0;
                    result.Settings.DisplayMode = -1;
                }
            }
            // Additive schema v3 settings: missing HUD scale deserializes as zero in
            // older saves; normalize to 1 without changing unrelated settings.
            result?.Settings?.NormalizeAccessibility();
            if (result != null && result.ObjectiveCounters == null)
                result.ObjectiveCounters = new List<ObjectiveCounter>();
            NormalizeTournamentChampionships(result);
            NormalizeEncounterClears(result);
            if (!Validate(result)) throw new InvalidDataException("Profile contents are invalid.");
            return result;
        }

        void WriteAtomic(ProfileData next)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string payload = JsonUtility.ToJson(next);
            string json = JsonUtility.ToJson(new ProfileEnvelope
            {
                Version = SchemaVersion, Payload = payload, Checksum = Hash(payload)
            });
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            if (bytes.LongLength > MaximumSaveBytes) throw new InvalidDataException("Profile exceeds size limit.");
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                {
                    // Preserve the last good backup during recovery; never replace it with a corrupt primary.
                    File.Replace(temporary, path, RecoveredFromBackup ? null : path + ".bak");
                }
                else File.Move(temporary, path);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception ex) when (IsStorageError(ex)) { Debug.LogWarning("Could not remove temporary profile: " + ex.Message); }
            }
        }

        static ProfileData Clone(ProfileData value) => JsonUtility.FromJson<ProfileData>(JsonUtility.ToJson(value));
        static string Hash(string payload)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "");
        }

        static bool IsStorageError(Exception ex) => ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
            ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException;

        static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && id == id.Trim() &&
            !ContainsControl(id);

        static bool ContainsControl(string value)
        {
            foreach (char c in value) if (char.IsControl(c)) return true;
            return false;
        }

        static bool Unit(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0 && value <= 1;
        static bool ValidSettings(ProfileSettings s) => s != null && Unit(s.MasterVolume) && Unit(s.MusicVolume) &&
            Unit(s.EffectsVolume) && Enum.IsDefined(typeof(Difficulty), s.Difficulty) &&
            s.HudScale >= 1f && s.HudScale <= 1.25f &&
            s.QualityLevel >= -1 && s.QualityLevel <= 255 &&
            s.DisplayMode >= -1 && s.DisplayMode <= 3 &&
            ((s.ResolutionWidth == 0 && s.ResolutionHeight == 0) ||
             (s.ResolutionWidth > 0 && s.ResolutionWidth <= 32768 &&
              s.ResolutionHeight > 0 && s.ResolutionHeight <= 32768));
        static bool Bounded(int value) => value >= 0 && value <= MaximumValue;

        static bool Validate(ProfileData p)
        {
            if (p == null || p.Version != SchemaVersion || p.Revision < 0 || !Bounded(p.Balance) ||
                !Bounded(p.Experience) || !Bounded(p.Wins) || !Bounded(p.Losses) ||
                p.CareerWins < 0 || p.CareerWins > p.Wins || p.CareerLosses < 0 || p.CareerLosses > p.Losses ||
                !ValidSettings(p.Settings) || p.Owned == null || p.ProcessedMatches == null || p.History == null ||
                p.Owned.Count > MaximumIds || p.ProcessedMatches.Count > MaximumIds || p.History.Count > HistoryLimit ||
                (long)p.Wins + p.Losses != p.ProcessedMatches.Count ||
                p.History.Count != Math.Min(HistoryLimit, p.ProcessedMatches.Count)) return false;
            var owned = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in p.Owned) if (!ValidId(id) || !owned.Add(id)) return false;
            if (p.Achievements == null || p.Transactions == null || p.Transactions.Count == 0 ||
                p.Equipped == null || p.Equipped.Length != 3 ||
                !Enum.IsDefined(typeof(SpinDirection), p.EquippedDirection) ||
                p.WinStreak < 0 || p.WinStreak > p.Wins || p.BurstWins < 0 || p.BurstWins > p.Wins) return false;
            foreach (var id in p.Equipped) if (!owned.Contains(id)) return false;
            if (!string.IsNullOrEmpty(p.EquippedCosmetic) && !owned.Contains(p.EquippedCosmetic)) return false;
            var unlocked = new HashSet<string>(StringComparer.Ordinal);
            foreach (var achievement in p.Achievements) if (!ValidId(achievement) || !unlocked.Add(achievement)) return false;
            int balance = 0;
            var transactionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var transaction in p.Transactions)
            {
                if (transaction == null || !ValidId(transaction.Id) || !transactionIds.Add(transaction.Id) ||
                    !ValidId(transaction.Type) || !ValidId(transaction.Reason) ||
                    !DateTime.TryParseExact(transaction.TimestampUtc, "O", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind, out _) ||
                    transaction.PreviousBalance != balance || !Bounded(transaction.NewBalance) ||
                    (long)balance + transaction.Amount != transaction.NewBalance) return false;
                balance = transaction.NewBalance;
            }
            if (balance != p.Balance) return false;
            var processed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in p.ProcessedMatches) if (!ValidId(id) || !processed.Add(id)) return false;
            int offset = p.ProcessedMatches.Count - p.History.Count;
            for (int i = 0; i < p.History.Count; i++)
            {
                MatchRecord entry = p.History[i];
                if (entry == null || entry.MatchId != p.ProcessedMatches[offset + i] ||
                    !ValidPlacementEvidence(entry.Win, entry.CompetitorCount, entry.Placement, entry.Knockouts) ||
                    (entry.Mode != MatchMode.SinglePlayer && entry.Mode != MatchMode.Career) ||
                    !Unit(entry.Quality) || !Bounded(entry.Coins) || !Bounded(entry.Experience) ||
                    (entry.Burst && !entry.Win) || !DateTime.TryParseExact(entry.CompletedUtc, "O",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out _))
                    return false;
            }
            return ValidateTournamentData(p, processed) && ValidateEncounterClears(p, processed);
        }

        sealed class UnsupportedProfileException : Exception
        {
            public UnsupportedProfileException(string message) : base(message) { }
        }
    }
}
