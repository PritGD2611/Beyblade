using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class EncounterPersistenceTests
    {
        string directory, path;
        ScriptableObject rules, catalog;
        const string Guard = "circuit_guard";
        const string Pursuit = "rift_pursuit";
        const string Reserve = "vortex_reserve";
        const string Prism = "prism_trial";

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeEncounter-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog)
            {
                foreach (string collection in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (Object item in (Array)GameApi.Get(catalog, collection))
                        if (item) Object.DestroyImmediate(item);
                Object.DestroyImmediate(catalog);
            }
            if (rules) Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static int Balance(object p) => GameApi.Get<int>(p, "Balance");
        static int XP(object p) => GameApi.Get<int>(p, "Experience");
        static Array Clears(object p) => (Array)GameApi.Get(p, "EncounterClearHistory");
        static bool Cleared(object p, string id) => (bool)GameApi.Call(p, "HasClearedEncounter", id);
        static object[] Bonuses(object p) => ((Array)GameApi.Get(p, "Transactions")).Cast<object>()
            .Where(t => GameApi.Get<string>(t, "Type") == "Encounter reward").ToArray();
        static object[] History(object p) => ((Array)GameApi.Get(p, "History")).Cast<object>().ToArray();
        static int NormalRewardCount(object p, string matchId) => ((Array)GameApi.Get(p, "Transactions")).Cast<object>()
            .Count(t => GameApi.Get<string>(t, "Type") == "Match reward" && GameApi.Get<string>(t, "Reason") == matchId);
        static void Set(object target, string field, object value) => target.GetType().GetField(field).SetValue(target, value);

        // These are deliberately complete deterministic persistence fixtures, not
        // claims that the corresponding gameplay encounter was actually won.
        static object Analytics(float finalRpm, int contacts, float spent)
        {
            float finalEnergy = finalRpm == 0f ? 0f : .05f;
            return GameApi.Make("TopMatchAnalytics", ("AverageStability", .9f), ("ScrapingTime", .1f),
                ("CollisionCount", contacts), ("TopContacts", contacts), ("WallContacts", 0),
                ("PeakImpulse", contacts > 0 ? .06f : 0f), ("DistanceTravelled", 2f),
                ("PeakRpm", 1200f), ("FinalRpm", finalRpm), ("InitialEnergy", .1f),
                ("FinalEnergy", finalEnergy), ("EnergyRetention", finalEnergy / .1f),
                ("Efficiency", finalEnergy / (.1f + spent)), ("ControlEnergySpent", spent),
                ("LandingCount", 1), ("PeakLandingImpulse", .01f));
        }

        static object Report(int contacts = 2, float duration = 20f, float rpm = 600f, float spent = .002f,
            int winner = 0, string reason = "SpinOut")
            => GameApi.Make("MatchReport", ("Duration", duration), ("Reason", GameApi.Enum("FinishReason", reason)),
                ("Winner", winner), ("CollisionCount", contacts), ("TopContacts", contacts), ("WallContacts", 0),
                ("PeakImpulse", contacts > 0 ? .06f : 0f),
                ("A", Analytics(winner == 0 ? rpm : 0f, contacts, spent)),
                ("B", Analytics(winner == 1 ? rpm : 0f, contacts, 0f)));

        static bool Meets(string id, object report, string stadium = "standard", float quality = .95f) =>
            (bool)GameApi.Call(GameApi.Type("ProfileService"), "EncounterObjectiveMet", id, quality, report, stadium);

        static bool Record(object p, string id, string match, object report, out bool newlyCleared,
            string stadium = "standard", float quality = .95f)
        {
            var method = p.GetType().GetMethods().Single(m => m.Name == "RecordEncounterMatch" &&
                m.GetParameters().Length == 6 && m.GetParameters()[5].ParameterType.IsByRef);
            var args = new object[] { id, match, quality, report, stadium, true };
            bool result = (bool)method.Invoke(p, args);
            newlyCleared = (bool)args[5];
            return result;
        }

        static void RecordOrdinaryWin(object p, string match)
            => Assert.That(GameApi.Call(p, "RecordMatch", match, true, .8f, false,
                GameApi.Enum("MatchMode", "Career")), Is.True);

        [Test]
        public void MissLossClearAndRepeatHaveOrdinaryMatchRewardsButOneStableBonus()
        {
            var p = Open();
            Assert.That(Record(p, Guard, "miss", Report(contacts: 1), out bool cleared), Is.True);
            Assert.That(cleared, Is.False);
            Assert.That(Cleared(p, Guard), Is.False);
            Assert.That(Record(p, Guard, "loss", Report(winner: 1), out cleared), Is.True);
            Assert.That(cleared, Is.False);
            Assert.That(Bonuses(p), Is.Empty);
            Assert.That(GameApi.Get<int>(p, "CareerWins"), Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(p, "CareerLosses"), Is.EqualTo(1));

            var stale = Open();
            int beforeXp = XP(p);
            Assert.That(Record(p, Guard, "clear", Report(), out cleared), Is.True);
            Assert.That(cleared, Is.True);
            Assert.That(XP(p) - beforeXp, Is.EqualTo(GameApi.Get<int>(History(p).Last(), "Experience") + 80));
            Assert.That(GameApi.Get<int>(Bonuses(p).Single(), "Amount"), Is.EqualTo(110));
            Assert.That(GameApi.Get<string>(Bonuses(p).Single(), "Reason"), Is.EqualTo(Guard));
            int before = Balance(p);
            Assert.That(Record(stale, Guard, "clear", Report(), out cleared), Is.False);
            Assert.That(cleared, Is.False);
            Assert.That(Record(stale, Pursuit, "clear", Report(), out cleared, "attack"), Is.False);
            Assert.That(cleared, Is.False);
            Assert.That(Balance(Open()), Is.EqualTo(before));

            Assert.That(Record(stale, Guard, "repeat", Report(), out cleared), Is.True);
            Assert.That(cleared, Is.False);
            p = Open();
            Assert.That(GameApi.Call(p, "RecordMatch", "clear", true, .95f, false,
                GameApi.Enum("MatchMode", "Career")), Is.False);
            Assert.That(Cleared(p, Guard), Is.True);
            Assert.That(Cleared(p, Pursuit), Is.False);
            Assert.That(Clears(p).Length, Is.EqualTo(1));
            Assert.That(Bonuses(p).Length, Is.EqualTo(1));
            Assert.That(GameApi.Get<string>(Clears(p).GetValue(0), "MatchId"), Is.EqualTo("clear"));
            Assert.That(GameApi.Get<int>(p, "CareerWins"), Is.EqualTo(3));
            Assert.That(GameApi.Get<int>(p, "CareerLosses"), Is.EqualTo(1));
            foreach (string match in new[] { "miss", "loss", "clear", "repeat" })
                Assert.That(NormalRewardCount(p, match), Is.EqualTo(1), match);

            var detached = Clears(p).GetValue(0);
            Set(detached, "EncounterId", Pursuit);
            Set(detached, "MatchId", "changed");
            Assert.That(Cleared(p, Guard), Is.True);
            Assert.That(Cleared(p, Pursuit), Is.False);
            Assert.That(GameApi.Get<string>(Clears(Open()).GetValue(0), "MatchId"), Is.EqualTo("clear"));
        }

        [Test]
        public void DistinctEncountersHaveIndependentFirstClearRewards()
        {
            var p = Open();
            Assert.That(Record(p, Guard, "guard-win", Report(), out bool cleared), Is.True);
            Assert.That(cleared, Is.True);
            Assert.That(Record(p, Pursuit, "pursuit-win", Report(duration: 8f), out cleared, "attack", .9f), Is.True);
            Assert.That(cleared, Is.True);
            p = Open();
            Assert.That(Cleared(p, Guard), Is.True);
            Assert.That(Cleared(p, Pursuit), Is.True);
            Assert.That(Clears(p).Length, Is.EqualTo(2));
            Assert.That(Bonuses(p).Length, Is.EqualTo(2));
            Assert.That(Bonuses(p).Sum(t => GameApi.Get<int>(t, "Amount")), Is.EqualTo(240));
            Assert.That(Record(p, Pursuit, "pursuit-repeat", Report(), out cleared, "attack"), Is.True);
            Assert.That(cleared, Is.False);
            Assert.That(Bonuses(Open()).Length, Is.EqualTo(2));
        }

        [Test]
        public void LockedTierIsCheckedBeforeRewardsAndActiveCupIsUntouched()
        {
            var p = Open();
            Assert.That(GameApi.Call(p, "StartTournament", "rookie_cup"), Is.True);
            string runId = GameApi.Get<string>(GameApi.Get(p, "ActiveTournament"), "RunId");
            var stale = Open();
            string before = File.ReadAllText(path);
            Assert.That(Meets(Reserve, Report(rpm: 500f), "bank"), Is.True);
            Assert.That(Record(stale, Reserve, "locked", Report(rpm: 500f), out bool cleared, "bank"), Is.False);
            Assert.That(cleared, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));

            for (int i = 0; i < 3; i++) RecordOrdinaryWin(p, "tier-" + i);
            Assert.That(GameApi.Get<int>(p, "CareerTier"), Is.EqualTo(2));
            Assert.That(Record(stale, Reserve, "reserve", Report(rpm: 500f), out cleared, "bank"), Is.True);
            Assert.That(cleared, Is.True);
            p = Open();
            var cup = GameApi.Get(p, "ActiveTournament");
            Assert.That(GameApi.Get<string>(cup, "RunId"), Is.EqualTo(runId));
            Assert.That(GameApi.Get<int>(cup, "RoundIndex"), Is.Zero);
            Assert.That(GameApi.Get<string[]>(cup, "MatchIds"), Is.Empty);
            Assert.That(GameApi.Get<int>(p, "CompletedTournaments"), Is.Zero);
            Assert.That(Cleared(p, Reserve), Is.True);
            Assert.That(Bonuses(p).Length, Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(Bonuses(p)[0], "Amount"), Is.EqualTo(150));
        }

        [Test]
        public void ObjectiveBoundariesAndInvalidReportDoNotGrantFalseClears()
        {
            Assert.That(Meets(Guard, Report(contacts: 1)), Is.False);
            Assert.That(Meets(Guard, Report(contacts: 2)), Is.True);
            Assert.That(Meets(Guard, Report(contacts: 2, winner: 1)), Is.False);
            Assert.That(Meets(Pursuit, Report(duration: 8f), "attack", .9f), Is.True);
            Assert.That(Meets(Pursuit, Report(duration: 7.99f), "attack", .9f), Is.False);
            Assert.That(Meets(Pursuit, Report(duration: 8f), "attack", .899f), Is.False);
            Assert.That(Meets(Reserve, Report(rpm: 499f), "bank"), Is.False);
            Assert.That(Meets(Reserve, Report(rpm: 500f), "bank"), Is.True);
            Assert.That(Meets(Prism, Report(duration: 15f, spent: .006f)), Is.True);
            Assert.That(Meets(Prism, Report(duration: 14.99f, spent: .006f)), Is.False);
            Assert.That(Meets(Prism, Report(duration: 15f, spent: .0061f)), Is.False);

            var p = Open();
            Assert.That(GameApi.Call(p, "TrySave"), Is.True);
            string before = File.ReadAllText(path);
            foreach (string id in new[] { "", "missing", " circuit_guard", "CIRCUIT_GUARD" })
            {
                Assert.That(Record(p, id, "invalid", Report(), out bool cleared), Is.False);
                Assert.That(cleared, Is.False);
            }
            Assert.That(Record(p, Guard, "", Report(), out _, "standard"), Is.False);
            Assert.That(Record(p, Guard, "wrong-arena", Report(), out _, "attack"), Is.False);
            foreach (float quality in new[] { float.NaN, float.PositiveInfinity, -1f, 1.01f })
                Assert.That(Record(p, Guard, "invalid-quality", Report(), out _, quality: quality), Is.False);
            Assert.That(Record(p, Guard, "draw", Report(winner: -1, reason: "Draw"), out bool drawClear), Is.False);
            Assert.That(drawClear, Is.False);
            Assert.That(Record(p, Guard, "unfinished", Report(reason: "None"), out _), Is.False);
            Assert.That(Record(p, Guard, "nan", Report(duration: float.NaN), out _), Is.False);

            var malformed = Report();
            Set(malformed, "TopContacts", 1); // total and participants disagree
            Assert.That(Meets(Guard, malformed), Is.False);
            Assert.That(Record(p, Guard, "malformed", malformed, out _), Is.False);
            malformed = Report();
            object local = GameApi.Get(malformed, "A");
            Set(local, "Efficiency", float.PositiveInfinity);
            Set(malformed, "A", local);
            Assert.That(Record(p, Guard, "infinite", malformed, out _), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));
            Assert.That(Clears(p), Is.Empty);
            Assert.That(Bonuses(p), Is.Empty);
            Assert.That(History(p), Is.Empty);
        }

        [Serializable] sealed class Envelope { public int Version; public string Payload, Checksum; }
        static void WriteEnvelope(string path, Envelope envelope)
        {
            using (var sha = SHA256.Create())
                envelope.Checksum = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-", "");
            File.WriteAllText(path, JsonUtility.ToJson(envelope));
        }

        [Test]
        public void LegacyV3MissingEncounterFieldPreservesCupAndAllLabSlots()
        {
            var p = Open();
            // Persistence fixture only: preserve the existing championship record and claim.
            Assert.That(GameApi.Call(p, "StartTournament", "rookie_cup"), Is.True);
            string run = GameApi.Get<string>(GameApi.Get(p, "ActiveTournament"), "RunId");
            for (int i = 0; i < 3; i++)
                Assert.That(GameApi.Call(p, "RecordTournamentRound", run, i, "legacy-" + i,
                    true, .8f, false, .8f), Is.True);
            Assert.That(GameApi.Call(p, "ClaimChallenge", "cup_champion"), Is.True);
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            for (int slot = 0; slot < 3; slot++)
            {
                var preset = GameApi.Make("LabPreset", ("BladeA", "blade_nova"), ("RatchetA", "ratchet_anchor"),
                    ("TipA", "tip_ball"), ("BladeB", "blade_zephyr"), ("RatchetB", "ratchet_feather"),
                    ("TipB", "tip_needle"), ("StadiumId", "bank"), ("Spawn", slot), ("RpmA", 800f + slot * 100f));
                Assert.That(GameApi.Call(p, "SaveLabPreset", slot, preset, catalog), Is.True);
            }
            int beforeBalance = Balance(p), beforeXp = XP(p);
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            Assert.That(envelope.Version, Is.EqualTo(3));
            Assert.That(envelope.Payload, Does.Contain("\"EncounterClears\""));
            envelope.Payload = Regex.Replace(envelope.Payload, ",\"EncounterClears\"\\s*:\\s*\\[\\]", "");
            Assert.That(envelope.Payload, Does.Not.Contain("\"EncounterClears\""));
            WriteEnvelope(path, envelope);

            p = Open();
            Assert.That(GameApi.Get<bool>(p, "IsReadOnly"), Is.False);
            Assert.That(GameApi.Get<bool>(p, "RecoveredFromBackup"), Is.False);
            Assert.That(Clears(p), Is.Empty);
            Assert.That(Balance(p), Is.EqualTo(beforeBalance));
            Assert.That(XP(p), Is.EqualTo(beforeXp));
            Assert.That(GameApi.Call(p, "ClaimChallenge", "cup_champion"), Is.False);
            Assert.That(Record(p, Guard, "post-migration", Report(), out bool cleared), Is.True);
            Assert.That(cleared, Is.True);
            p = Open();
            Assert.That(Cleared(p, Guard), Is.True);
            Assert.That(GameApi.Get<int>(p, "CompletedTournaments"), Is.EqualTo(1));
            Assert.That(GameApi.Call(p, "ChampionshipCount", "rookie_cup"), Is.EqualTo(1));
            Assert.That(GameApi.Get<string>(GameApi.Get(p, "ActiveTournament"), "RunId"), Is.EqualTo(run));
            for (int slot = 0; slot < 3; slot++)
            {
                object preset = GameApi.Call(p, "GetLabPreset", slot, catalog);
                Assert.That(preset, Is.Not.Null);
                Assert.That(GameApi.Get<int>(preset, "Spawn"), Is.EqualTo(slot));
                Assert.That(GameApi.Get<float>(preset, "RpmA"), Is.EqualTo(800f + slot * 100f));
            }
        }

        [Test]
        public void InconsistentClearEvidenceRecoversLastGoodBackupWithoutDuplicateReward()
        {
            var p = Open();
            Assert.That(Record(p, Guard, "first-clear", Report(), out bool cleared), Is.True);
            Assert.That(cleared, Is.True);
            Assert.That(GameApi.Call(p, "TrySave"), Is.True); // backup now includes first clear
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            // Corrupt just the clear record, not the independently committed ledger.
            string damaged = envelope.Payload.Replace("\"EncounterId\":\"circuit_guard\"", "\"EncounterId\":\"unpaid-encounter\"");
            Assert.That(damaged, Is.Not.EqualTo(envelope.Payload));
            envelope.Payload = damaged;
            WriteEnvelope(path, envelope);
            p = Open();
            Assert.That(GameApi.Get<bool>(p, "RecoveredFromBackup"), Is.True);
            Assert.That(Cleared(p, Guard), Is.True);
            Assert.That(Cleared(p, "unpaid-encounter"), Is.False);
            Assert.That(Bonuses(p).Length, Is.EqualTo(1));
            Assert.That(Record(p, Guard, "retry", Report(), out cleared), Is.True);
            Assert.That(cleared, Is.False);
            Assert.That(Bonuses(Open()).Length, Is.EqualTo(1));
        }
    }
}
