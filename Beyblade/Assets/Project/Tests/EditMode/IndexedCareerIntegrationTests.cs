using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    // Detached native integration: the exact production catalog, roster, launch
    // mapping and fixed-step AI; no coordinator/UI coverage is implied.
    public sealed class IndexedCareerIntegrationTests
    {
        string directory, profilePath, replayPath;
        object catalog, rules, profile;
        static object AI => GameApi.Type("OpponentAI");
        static object Career => GameApi.Enum("MatchMode", "Career");
        static int I(object o, string name) => GameApi.Get<int>(o, name);
        static string S(object o, string name) => GameApi.Get<string>(o, name);
        static object Direction(string name) => GameApi.Enum("SpinDirection", name);
        static object Find(Array items, string id) => items.Cast<object>().Single(x => S(x, "Id") == id);
        object Open() => GameApi.New("ProfileService", profilePath, rules);
        object Run => GameApi.Get(profile, "ActiveTournament");
        object[] History => ((Array)GameApi.Get(profile, "History")).Cast<object>().ToArray();
        object[] Transactions => ((Array)GameApi.Get(profile, "Transactions")).Cast<object>().ToArray();
        object Part(string id) => Find((Array)GameApi.Get(catalog, "Parts"), id);
        object[] Free(string kind) => ((Array)GameApi.Call(catalog, "PartsOf", GameApi.Enum("PartKind", kind)))
            .Cast<object>().Where(p => I(p, "Price") == 0).ToArray();
        object Spec(string[] parts, object direction) => GameApi.Call(catalog, "Assemble",
            Part(parts[0]), Part(parts[1]), Part(parts[2]), direction);

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "RealIndexedCareer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            profilePath = Path.Combine(directory, "profile.json");
            replayPath = Path.Combine(directory, "replays");
            catalog = Resources.Load("CombatCatalog", GameApi.Type("CombatCatalog"));
            rules = Resources.Load("RewardRules", GameApi.Type("RewardRules"));
            Assert.That(catalog, Is.Not.Null);
            Assert.That(rules, Is.Not.Null);
            profile = Open();
            Assert.That(I(profile, "CareerWins"), Is.Zero);
        }

        [TearDown]
        public void Cleanup()
        {
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        sealed class Played
        {
            public object Match, Report;
            public Array Configurations, Launches;
            public string Stadium, Strategy;
            public float Quality;
            public int Count => I(Report, "Count");
            public int Winner => I(Report, "Winner");
            public int Placement => (int)GameApi.Call(Report, "GetPlacement", 0);
            public int Knockouts => (int)GameApi.Call(Report, "GetKnockouts", 0);
        }

        // For fixed rounds, slot 1 is prescribed. Ordinary Career chooses slot 1
        // from the same catalog-ordered free configurations as CombatGame.Intro.
        // Extra slots and per-slot difficulty exactly mirror PrepareOfflineCompetitors.
        Played Play(object round, int count, string[] player, object direction, float quality, float tilt,
            float aim = 0f, Vector2 steer = default, float pulseSeconds = .5f, string tactic = "neutral")
        {
            Assert.That(count, Is.InRange(2, 8));
            Assert.That(quality, Is.InRange(0f, 1f));
            Assert.That(tilt, Is.InRange(0f, 25f));
            Assert.That(aim, Is.InRange(-45f, 45f));
            foreach (string id in player) Assert.That(GameApi.Call(profile, "Owns", id), Is.True, id);
            string stadiumId = round == null ? "standard" : S(round, "StadiumId");
            object stadium = GameApi.Get(Find((Array)GameApi.Get(catalog, "Stadiums"), stadiumId), "Spec");
            object difficulty = round == null ? GameApi.Enum("Difficulty",
                (new[] { "Easy", "Normal", "Hard" })[Mathf.Clamp(I(profile, "CareerTier") - 1, 0, 2)])
                : GameApi.Get(round, "Difficulty");
            var blades = Free("Blade"); var cores = Free("Ratchet"); var tips = Free("Tip");
            var specs = Array.CreateInstance(GameApi.Type("TopSpec"), count);
            var launches = Array.CreateInstance(GameApi.Type("LaunchSignature"), count);
            var configs = Array.CreateInstance(GameApi.Type("ReplayTopConfiguration"), count);
            var difficulties = new object[count];
            void Add(int slot, string[] parts, object spin, object level)
            {
                specs.SetValue(Spec(parts, spin), slot);
                configs.SetValue(GameApi.Make("ReplayTopConfiguration", ("BladeId", parts[0]),
                    ("RatchetId", parts[1]), ("TipId", parts[2]), ("Direction", spin)), slot);
                difficulties[slot] = level;
            }
            Add(0, player, direction, difficulty);
            object rivalSpin = round == null ? Direction("Right") : GameApi.Get(round, "RivalDirection");
            string[] rivalParts;
            if (round != null)
                rivalParts = new[] { S(round, "OpponentId"), S(round, "OpponentRatchetId"), S(round, "OpponentTipId") };
            else
            {
                var options = (from blade in blades from core in cores from tip in tips
                               select new[] { S(blade, "Id"), S(core, "Id"), S(tip, "Id") }).ToArray();
                var optionsSpecs = Array.CreateInstance(GameApi.Type("TopSpec"), options.Length);
                for (int i = 0; i < options.Length; i++) optionsSpecs.SetValue(Spec(options[i], rivalSpin), i);
                int selected = (int)GameApi.Call(AI, "ChooseConfiguration", optionsSpecs, specs.GetValue(0), stadium, difficulty);
                Assert.That(selected, Is.InRange(0, options.Length - 1));
                rivalParts = options[selected];
            }
            Add(1, rivalParts, rivalSpin, difficulty);
            for (int slot = 2; slot < count; slot++)
            {
                int level = Mathf.Max(0, Convert.ToInt32(difficulty) - (slot % 3 == 0 ? 1 : 0));
                Add(slot, new[] { S(blades[(slot - 1) % blades.Length], "Id"),
                    S(cores[(slot - 2) % cores.Length], "Id"),
                    S(tips[(slot - 2 + (slot - 2) / blades.Length) % tips.Length], "Id") },
                    Direction(slot % 2 == 0 ? "Left" : "Right"), Enum.ToObject(GameApi.Type("Difficulty"), level));
            }
            launches.SetValue(GameApi.Make("LaunchSignature", ("Rpm", GameApi.Call(GameApi.Type("BattleTuning"),
                "LaunchRpm", specs.GetValue(0), quality)), ("Angle", tilt), ("Aim", aim),
                ("Quality", quality), ("Direction", direction)), 0);
            for (int slot = 1; slot < count; slot++)
                launches.SetValue(GameApi.Call(AI, "ChooseLaunch", specs.GetValue(slot), specs.GetValue((slot + 1) % count),
                    stadium, difficulties[slot]), slot);
            var match = count == 2 ? GameApi.New("BattleMatch", specs.GetValue(0), specs.GetValue(1), stadium,
                launches.GetValue(0), launches.GetValue(1)) : GameApi.New("BattleMatch", specs, stadium, launches);
            for (int slot = 1; slot < count; slot++)
            {
                var interval = GameApi.Call(AI, "DecisionIntervalTicks", difficulties[slot]);
                if (count == 2) GameApi.Call(match, "SetOpponentPolicy", GameApi.Call(AI, "CreateAdaptivePolicy",
                    specs.GetValue(1), specs.GetValue(0), stadium, difficulties[slot]), interval);
                else GameApi.Call(match, "SetSlotPolicy", slot, GameApi.Call(AI, "CreateMultiPolicy", slot, stadium,
                    difficulties[slot]), interval);
            }
            var simulation = GameApi.Get(match, "Simulation");
            GameApi.Call(simulation, "SetControl", 0, steer);
            GameApi.Step(match, pulseSeconds);
            GameApi.Call(simulation, "SetControl", 0, Vector2.zero);
            if (tactic != "neutral") TacticalWindow(match, simulation, count, tactic);
            GameApi.Step(match, GameApi.Get<float>(match, "TimeoutSeconds") + .1f);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            var result = new Played { Match = match, Report = GameApi.Get(match, "Report"), Configurations = configs,
                Launches = launches, Stadium = stadiumId, Quality = quality,
                Strategy = string.Join("/", player) + " " + direction + " q=" + quality + " tilt=" + tilt + " aim=" + aim +
                    (steer != Vector2.zero ? " pulse=" + steer + " seconds=" + pulseSeconds : "") +
                    (tactic != "neutral" ? " tactic=" + tactic : "") };
            Assert.That(result.Count, Is.EqualTo(count));
            Assert.That(result.Winner, Is.InRange(-1, count - 1));
            Assert.That(result.Placement, Is.InRange(1, count));
            Assert.That(GameApi.Get<float>(result.Report, "Duration"), Is.GreaterThan(0f));
            if (result.Winner >= 0) Assert.That(result.Placement == 1, Is.EqualTo(result.Winner == 0));
            TestContext.WriteLine($"REAL_CAREER count={count} stadium={stadiumId} {result.Strategy} winner={result.Winner} placement={result.Placement} KO={result.Knockouts} seconds={GameApi.Get<float>(result.Report, "Duration"):F3}");
            return result;
        }

        // A player-equivalent keyboard direction, recomputed at a fixed 250ms
        // cadence from visible positions, velocities and RPM. No extra spin,
        // AI privilege, modified spawn or direct state change. Each window ends
        // after a bounded duration; ordinary spin decay/steering costs apply.
        static Vector2 KeyboardDirection(Vector2 heading)
        {
            if (heading.sqrMagnitude < .000001f) return Vector2.zero;
            float angle = Mathf.Atan2(heading.y, heading.x);
            int octant = Mathf.RoundToInt(angle / (Mathf.PI / 4f));
            float a = octant * Mathf.PI / 4f;
            var v = new Vector2(Mathf.Round(Mathf.Cos(a)), Mathf.Round(Mathf.Sin(a)));
            return v.normalized;
        }

        static void TacticalWindow(object match, object simulation, int count, string tactic)
        {
            bool evade = tactic == "evade-opening";
            bool final = tactic == "pursue-final";
            float start = tactic == "pursue-late" ? 100f : .5f;
            float duration = tactic == "pursue-long" ? 20f : 8f;
            if (final)
            {
                // Wait neutrally for a two-way contest; never skip simulation.
                for (int i = 0; i < 300 && !GameApi.Get<bool>(match, "Finished") &&
                    I(match, "RemainingCount") > 2 && !(bool)GameApi.Call(match, "IsEliminated", 0); i++)
                    GameApi.Step(match, 1f);
            }
            else
            {
                float wait = Mathf.Max(0f, start - GameApi.Get<float>(simulation, "Elapsed"));
                if (wait > 0f) GameApi.Step(match, wait);
            }
            for (int tick = 0; tick < duration * 4 && !GameApi.Get<bool>(match, "Finished") &&
                !(bool)GameApi.Call(match, "IsEliminated", 0); tick++)
            {
                var local = GameApi.Call(simulation, "GetState", 0);
                Vector2 pos = GameApi.Get<Vector2>(local, "Position");
                int target = -1;
                float best = float.NegativeInfinity;
                for (int slot = 1; slot < count; slot++)
                {
                    if ((bool)GameApi.Call(match, "IsEliminated", slot)) continue;
                    var rival = GameApi.Call(simulation, "GetState", slot);
                    float score = evade ? -Vector2.Distance(pos, GameApi.Get<Vector2>(rival, "Position")) :
                        GameApi.Get<float>(rival, "Rpm");
                    if (score > best) { best = score; target = slot; }
                }
                if (target < 0) break;
                var state = GameApi.Call(simulation, "GetState", target);
                Vector2 relative = GameApi.Get<Vector2>(state, "Position") - pos;
                Vector2 velocity = GameApi.Get<Vector2>(state, "Velocity") - GameApi.Get<Vector2>(local, "Velocity");
                Vector2 heading = evade ? -relative.normalized - pos.normalized * .6f : relative + velocity * .18f;
                GameApi.Call(simulation, "SetControl", 0, KeyboardDirection(heading));
                GameApi.Step(match, .25f);
            }
            GameApi.Call(simulation, "SetControl", 0, Vector2.zero);
        }

        static readonly string[] Starter = { "blade_zephyr", "ratchet_standard", "tip_needle" };
        static readonly string[] Feather = { "blade_zephyr", "ratchet_feather", "tip_needle" };

        void EarnTier(int tier)
        {
            // Existing measured Circuit Guard fixture wins across .95–1.0. Every
            // unlock match is simulated fresh and committed through encounter API.
            var encounter = Find((Array)GameApi.Call(GameApi.Type("CareerEncounterDefinition"), "Defaults"), "circuit_guard");
            var round = GameApi.Get(encounter, "Round");
            int required = (tier - 1) * I(rules, "CareerWinsPerTier");
            int remaining = Mathf.Max(0, required - I(profile, "CareerWins"));
            Assert.That(remaining, Is.LessThanOrEqualTo(12));
            Assert.That(GameApi.Call(profile, "Equip", Starter[0], Starter[1], Starter[2], Direction("Right")), Is.True);
            for (int n = 0; n < remaining; n++)
            {
                var played = Play(round, 2, Starter, Direction("Right"), .95f, 8f);
                Assert.That(played.Winner, Is.Zero, "Previously verified legal Circuit Guard unlock strategy must win.");
                Assert.That(GameApi.Call(profile, "RecordEncounterMatch", "circuit_guard", "unlock-" + I(profile, "CareerWins"),
                    played.Quality, played.Report, played.Stadium), Is.True);
            }
            profile = Open();
            Assert.That(I(profile, "CareerTier"), Is.GreaterThanOrEqualTo(tier));
            if (remaining > 0) Assert.That(Transactions.Count(t => S(t, "Type") == "Encounter reward" &&
                S(t, "Reason") == "circuit_guard"), Is.EqualTo(1));
        }

        void BuyFeather()
        {
            var part = Part(Feather[1]);
            Assert.That(I(profile, "Level"), Is.GreaterThanOrEqualTo(I(part, "RequiredLevel")));
            Assert.That(I(profile, "Balance"), Is.GreaterThanOrEqualTo(I(part, "Price")));
            if (!(bool)GameApi.Call(profile, "Owns", Feather[1]))
                Assert.That(GameApi.Call(profile, "Purchase", Feather[1], I(part, "Price")), Is.True);
        }

        void BuyPart(string id)
        {
            var part = Part(id);
            Assert.That(I(profile, "Level"), Is.GreaterThanOrEqualTo(I(part, "RequiredLevel")), id);
            Assert.That(I(profile, "Balance"), Is.GreaterThanOrEqualTo(I(part, "Price")), id);
            if (!(bool)GameApi.Call(profile, "Owns", id))
            {
                int before = I(profile, "Balance");
                Assert.That(GameApi.Call(profile, "Purchase", id, I(part, "Price")), Is.True, id);
                Assert.That(I(profile, "Balance"), Is.EqualTo(before - I(part, "Price")));
            }
            Assert.That(GameApi.Call(profile, "Owns", id), Is.True);
        }

        void ArchiveAndVerify(Played played, string id)
        {
            var library = GameApi.New("ReplayLibrary", replayPath, catalog);
            Assert.That(GameApi.Call(library, "SaveLocalIndexed", id, Career, played.Stadium,
                played.Configurations, GameApi.Get(played.Match, "Replay"), played.Launches, ""), Is.True,
                S(library, "LastError"));
            library = GameApi.New("ReplayLibrary", replayPath, catalog);
            object[] args = { id, null };
            Assert.That(library.GetType().GetMethod("TryLoad").Invoke(library, args), Is.True);
            var metadata = GameApi.Get(args[1], "Metadata");
            Assert.That(I(metadata, "CompetitorCount"), Is.EqualTo(played.Count));
            Assert.That(I(metadata, "Winner"), Is.EqualTo(played.Winner));
            var replay = GameApi.Get(args[1], "Replay");
            object[] measured = { null };
            Assert.That(replay.GetType().GetMethod("TryGetMeasuredReport").Invoke(replay, measured), Is.True);
            Assert.That(measured[0].Equals(played.Report), Is.True, "Archive retains actual measured report for every slot.");
        }

        void VerifyRow(Played played, string id)
        {
            profile = Open();
            Assert.That(GameApi.Get<bool>(profile, "IsReadOnly"), Is.False);
            var row = History.Single(h => S(h, "MatchId") == id);
            Assert.That(GameApi.Get(row, "Mode"), Is.EqualTo(Career));
            Assert.That(I(row, "CompetitorCount"), Is.EqualTo(played.Count));
            Assert.That(I(row, "Placement"), Is.EqualTo(played.Winner < 0 && played.Placement == 1 ? 0 : played.Placement));
            Assert.That(I(row, "Knockouts"), Is.EqualTo(played.Knockouts));
            Assert.That(GameApi.Get<bool>(row, "Win"), Is.EqualTo(played.Winner == 0));
            Assert.That(Transactions.Count(t => S(t, "Type") == "Match reward" && S(t, "Reason") == id), Is.EqualTo(1));
            Assert.That(Transactions.Select(t => S(t, "Id")).Distinct().Count(), Is.EqualTo(Transactions.Length));
        }

        [TestCase("rookie_cup", 4)]
        [TestCase("masters_cup", 8)]
        public void ActualIndexedCareerTournamentAndTierRosterPersistMeasuredOutcome(string cupId, int targetCount)
        {
            var cup = Find((Array)GameApi.Get(profile, "TournamentDefinitions"), cupId);
            EarnTier(I(cup, "MinimumTier"));
            BuyFeather();
            Assert.That(GameApi.Call(profile, "StartTournament", cupId), Is.True);
            string runId = S(Run, "RunId");
            bool targetPlayed = false;
            int wins = 0;
            for (int r = 0; r < 3; r++)
            {
                var round = GameApi.Get(Run, "CurrentRound");
                int count = I(round, "EffectiveCompetitorCount");
                // Bounded predeclared strategies; forecasts are detached, never
                // recorded. Rerun the selected input and persist only its real result.
                var candidates = (from parts in new[] { Starter, Feather }
                                  from spin in new[] { Direction("Left"), Direction("Right") }
                                  from tilt in new[] { 0f, 8f }
                                  select (parts, spin, tilt, aim: 0f)).ToList();
                var forecasts = candidates.Select(c => Play(round, count, c.parts, c.spin, .99f, c.tilt, c.aim)).ToList();
                if (!forecasts.Any(f => f.Winner == 0))
                {
                    // A fixed second tranche, not an unbounded search-to-win.
                    foreach (var spin in new[] { Direction("Left"), Direction("Right") })
                    foreach (float aim in new[] { -15f, 15f, -30f, 30f })
                    {
                        candidates.Add((Feather, spin, 8f, aim));
                        forecasts.Add(Play(round, count, Feather, spin, .99f, 8f, aim));
                    }
                }
                int selected = Enumerable.Range(0, forecasts.Count).OrderBy(i => forecasts[i].Winner == 0 ? 0 : 1)
                    .ThenBy(i => forecasts[i].Placement).ThenBy(i => i).First();
                var choice = candidates[selected];
                Assert.That(GameApi.Call(profile, "Equip", choice.parts[0], choice.parts[1], choice.parts[2], choice.spin), Is.True);
                var actual = Play(round, count, choice.parts, choice.spin, .99f, choice.tilt, choice.aim);
                Assert.That(actual.Report.Equals(forecasts[selected].Report), Is.True, "Deterministic rerun of predeclared legal input.");
                int bandWins = actual.Winner == 0 ? 1 : 0;
                if (actual.Winner == 0)
                    foreach (float q in new[] { .975f, .98f, .985f, .995f, 1f })
                        if (Play(round, count, choice.parts, choice.spin, q, choice.tilt, choice.aim).Winner == 0) bandWins++;
                TestContext.WriteLine($"REAL_CAREER_FORECAST cup={cupId} round={r} attempts={forecasts.Count} wins={forecasts.Count(f => f.Winner == 0)} selected={actual.Strategy} qualityBandWins={(actual.Winner == 0 ? bandWins + "/6" : "not sampled")}");
                targetPlayed |= count == targetCount;
                string id = cupId + "-" + r;
                ArchiveAndVerify(actual, id);
                Assert.That(GameApi.Call(profile, "RecordTournamentRound", runId, r, id, actual.Quality, actual.Report, actual.Stadium), Is.True);
                VerifyRow(actual, id);
                int balance = I(profile, "Balance"), xp = I(profile, "Experience");
                Assert.That(GameApi.Call(profile, "RecordTournamentRound", runId, r, id, actual.Quality, actual.Report, actual.Stadium), Is.False);
                Assert.That(I(profile, "Balance"), Is.EqualTo(balance));
                Assert.That(I(profile, "Experience"), Is.EqualTo(xp));
                Assert.That(I(Run, "RoundIndex"), Is.EqualTo(r + 1));
                if (actual.Winner == 0) wins++;
                string expected = actual.Winner != 0 ? "Eliminated" : r == 2 ? "Champion" : "Active";
                Assert.That(GameApi.Get(Run, "Status").ToString(), Is.EqualTo(expected));
                if (expected != "Active") break;
            }
            bool champion = wins == 3;
            Assert.That(I(profile, "CompletedTournaments"), Is.EqualTo(champion ? 1 : 0));
            Assert.That(GameApi.Call(profile, "ChampionshipCount", cupId), Is.EqualTo(champion ? 1 : 0));
            var rewards = Transactions.Where(t => S(t, "Type") == "Tournament reward" && S(t, "Reason") == runId).ToArray();
            Assert.That(rewards.Length, Is.EqualTo(champion ? 1 : 0));
            if (champion) Assert.That(I(rewards[0], "Amount"), Is.EqualTo(I(cup, "RewardCoins")));
            TestContext.WriteLine($"REAL_CAREER_TOURNAMENT cup={cupId} status={GameApi.Get(Run, "Status")} wins={wins}/3 targetCountPlayed={targetPlayed} championshipVerified={champion}");

            if (!targetPlayed && targetCount == 8)
            {
                // A real elimination is not a Masters title. Earn tier five via
                // actual permitted repeat encounters and verify ordinary 8-slot Career.
                EarnTier(5);
                int count = Mathf.Clamp(3 + I(profile, "CareerTier"), 4, 8);
                Assert.That(count, Is.EqualTo(8));
                Assert.That(GameApi.Call(profile, "Equip", Feather[0], Feather[1], Feather[2], Direction("Left")), Is.True);
                var actual = Play(null, count, Feather, Direction("Left"), .99f, 0f);
                Assert.That(actual.Winner, Is.GreaterThanOrEqualTo(0), "Ordinary draw gives no reward; this fixture must have a terminal winner.");
                const string id = "ordinary-tier-five";
                ArchiveAndVerify(actual, id);
                Assert.That(GameApi.Call(profile, "RecordMatch", id, actual.Quality, Career, actual.Report, actual.Stadium), Is.True);
                VerifyRow(actual, id);
                int balance = I(profile, "Balance"), xp = I(profile, "Experience");
                Assert.That(GameApi.Call(profile, "RecordMatch", id, actual.Quality, Career, actual.Report, actual.Stadium), Is.False);
                Assert.That(I(profile, "Balance"), Is.EqualTo(balance));
                Assert.That(I(profile, "Experience"), Is.EqualTo(xp));
                targetPlayed = true;
                TestContext.WriteLine("REAL_CAREER_8 ordinary-tier-five verified; Masters final not reached, championship NOT verified.");
            }
            Assert.That(targetPlayed, Is.True, "Actual target-count Career result must be simulated and durably recorded.");
        }

        sealed class Attempt
        {
            public string[] Parts;
            public object Spin;
            public float Quality, Tilt, Aim, PulseSeconds;
            public Vector2 Pulse;
            public string Tactic;
        }

        static Attempt TryInput(string[] parts, string spin, float q, float tilt, float aim = 0f,
            Vector2 pulse = default, float seconds = .5f, string tactic = "neutral") =>
            new Attempt { Parts = parts, Spin = Direction(spin), Quality = q, Tilt = tilt, Aim = aim,
                Pulse = pulse, PulseSeconds = seconds, Tactic = tactic };

        Played PlayAttempt(object round, int count, Attempt input, float? quality = null) =>
            Play(round, count, input.Parts, input.Spin, quality ?? input.Quality, input.Tilt, input.Aim,
                input.Pulse, input.PulseSeconds, input.Tactic);

        // A finite, predeclared list of genuinely distinct physical builds and
        // human-equivalent inputs. Venom is the same physics as Zephyr, so use
        // the owned prestige part as a substitute, not as a spurious new stat.
        static System.Collections.Generic.IEnumerable<Attempt> MastersInputs(int round)
        {
            var venom = new[] { "blade_venom", "ratchet_feather", "tip_needle" };
            var defense = new[] { "blade_aegis", "ratchet_anchor", "tip_needle" };
            var defenseBall = new[] { "blade_aegis", "ratchet_anchor", "tip_ball" };
            var attack = new[] { "blade_ember", "ratchet_anchor", "tip_flat" };
            var mobileAttack = new[] { "blade_ember", "ratchet_feather", "tip_flat" };
            var balance = new[] { "blade_tempest", "ratchet_feather", "tip_needle" };
            var balanceBall = new[] { "blade_tempest", "ratchet_anchor", "tip_ball" };
            var anchor = new[] { "blade_zephyr", "ratchet_anchor", "tip_needle" };
            string[] spins = { "Left", "Right" };

            // Previously measured successful six-entrant strategy is first.
            if (round == 0) yield return TryInput(Starter, "Left", .99f, 8f);
            // A perfect or slightly different launch can change actual contact
            // trajectories, but never alters the simulation or result rules.
            foreach (float q in new[] { 1f, .975f, .95f, .9f })
            foreach (string spin in spins)
            {
                yield return TryInput(venom, spin, q, 8f, -15f);
                yield return TryInput(venom, spin, q, 0f);
            }
            foreach (string spin in spins)
            foreach (float tilt in new[] { 16f, 25f })
            foreach (float aim in new[] { 0f, -30f, 30f })
                yield return TryInput(venom, spin, 1f, tilt, aim);

            // Opening pulses alter early traffic, then release to conserve spin.
            foreach (string spin in spins)
            foreach (var pulse in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                yield return TryInput(venom, spin, 1f, 8f, 0f, pulse, .5f);
                yield return TryInput(venom, spin, .99f, 8f, -15f, pulse, 2f);
            }
            // Different physical archetypes, not duplicate prestige visuals.
            foreach (var parts in new[] { anchor, defense, defenseBall, attack, mobileAttack, balance, balanceBall })
            foreach (string spin in spins)
            {
                yield return TryInput(parts, spin, 1f, 8f);
                yield return TryInput(parts, spin, .99f, 16f, 30f);
            }
            // Deliberate, bounded steering attacks/avoidance at fixed cadence.
            foreach (var parts in new[] { venom, anchor, defense, attack, balance })
            foreach (string spin in spins)
            foreach (string tactic in new[] { "evade-opening", "pursue-early", "pursue-late", "pursue-final", "pursue-long" })
                yield return TryInput(parts, spin, 1f, 8f, -15f, tactic: tactic);
        }

        [Test]
        public void MastersChampionshipRequiresThreeActualIndexedVictories()
        {
            const string cupId = "masters_cup";
            var cup = Find((Array)GameApi.Get(profile, "TournamentDefinitions"), cupId);
            EarnTier(I(cup, "MinimumTier"));
            BuyFeather();
            BuyPart("ratchet_anchor");
            BuyPart("blade_tempest");
            BuyPart("blade_venom");
            Assert.That(Spec(Feather, Direction("Left")).Equals(Spec(
                new[] { "blade_venom", "ratchet_feather", "tip_needle" }, Direction("Left"))), Is.True,
                "Prestige endurance blade must not grant privileged combat statistics.");
            Assert.That(GameApi.Call(profile, "StartTournament", cupId), Is.True);
            string runId = S(Run, "RunId");
            var ids = new System.Collections.Generic.List<string>();
            for (int r = 0; r < 3; r++)
            {
                var round = GameApi.Get(Run, "CurrentRound");
                int count = I(round, "EffectiveCompetitorCount");
                Assert.That(count, Is.EqualTo(6 + r));
                Attempt selected = null;
                Played forecast = null;
                int trials = 0;
                // The list is 122/123 inputs maximum; it ends even if none win.
                // Never alter a losing outcome or advance a defeated run.
                foreach (var candidate in MastersInputs(r))
                {
                    var played = PlayAttempt(round, count, candidate);
                    trials++;
                    var local = GameApi.Get(played.Report, "A");
                    float rivalRpm = played.Winner > 0 ? GameApi.Get<float>(GameApi.Call(played.Report,
                        "GetAnalytics", played.Winner), "FinalRpm") : 0f;
                    TestContext.WriteLine($"MASTERS_TRIAL round={r} trial={trials} winner={played.Winner} place={played.Placement} rivalRPM={rivalRpm:F1} contacts={I(local, "TopContacts")} steeringJ={GameApi.Get<float>(local, "ControlEnergySpent"):F6}");
                    if (forecast == null || played.Winner == 0 || played.Placement < forecast.Placement)
                    { selected = candidate; forecast = played; }
                    if (played.Winner == 0) break;
                }
                Assert.That(trials, Is.InRange(1, 123));
                Assert.That(selected, Is.Not.Null);
                Assert.That(GameApi.Call(profile, "Equip", selected.Parts[0], selected.Parts[1], selected.Parts[2], selected.Spin), Is.True);
                var actual = PlayAttempt(round, count, selected);
                Assert.That(actual.Report.Equals(forecast.Report), Is.True, "Exact selected legal strategy reproduces its actual outcome.");
                string id = "strict-masters-" + r;
                ids.Add(id);
                int xpBefore = I(profile, "Experience");
                ArchiveAndVerify(actual, id);
                Assert.That(GameApi.Call(profile, "RecordTournamentRound", runId, r, id, actual.Quality, actual.Report, actual.Stadium), Is.True);
                VerifyRow(actual, id);
                var row = History.Single(h => S(h, "MatchId") == id);
                int expectedCupXp = actual.Winner == 0 && r == 2 ? I(cup, "RewardExperience") : 0;
                Assert.That(I(profile, "Experience") - xpBefore, Is.EqualTo(I(row, "Experience") + expectedCupXp));
                int balance = I(profile, "Balance"), xp = I(profile, "Experience");
                Assert.That(GameApi.Call(profile, "RecordTournamentRound", runId, r, id, actual.Quality, actual.Report, actual.Stadium), Is.False);
                Assert.That(I(profile, "Balance"), Is.EqualTo(balance));
                Assert.That(I(profile, "Experience"), Is.EqualTo(xp));
                TestContext.WriteLine($"MASTERS_ACTUAL round={r} count={count} trials={trials} winner={actual.Winner} placement={actual.Placement} strategy={actual.Strategy} status={GameApi.Get(Run, "Status")}");
                // Preserve the real losing run in the report and fail loudly.
                Assert.That(actual.Winner, Is.Zero, $"Masters round {r} eliminated after {trials} bounded legal forecasts; championship not verified.");
                Assert.That(actual.Placement, Is.EqualTo(1));
                Assert.That(GameApi.Get(Run, "Status").ToString(), Is.EqualTo(r == 2 ? "Champion" : "Active"));
                Assert.That(I(Run, "RoundIndex"), Is.EqualTo(r + 1));
                int bandWins = 0;
                foreach (float q in new[] { .975f, .98f, .985f, .99f, .995f, 1f })
                    if (PlayAttempt(round, count, selected, q).Winner == 0) bandWins++;
                TestContext.WriteLine($"MASTERS_QUALITY_BAND round={r} wins={bandWins}/6 selected={actual.Strategy}");
            }
            profile = Open();
            Assert.That(I(profile, "CompletedTournaments"), Is.EqualTo(1));
            Assert.That(GameApi.Call(profile, "ChampionshipCount", cupId), Is.EqualTo(1));
            Assert.That(GameApi.Get<string[]>(Run, "MatchIds"), Is.EqualTo(ids.ToArray()));
            Assert.That(History.Where(h => ids.Contains(S(h, "MatchId"))).Select(h => I(h, "CompetitorCount")), Is.EqualTo(new[] { 6, 7, 8 }));
            var reward = Transactions.Single(t => S(t, "Type") == "Tournament reward" && S(t, "Reason") == runId);
            Assert.That(I(reward, "Amount"), Is.EqualTo(I(cup, "RewardCoins")));
            TestContext.WriteLine("MASTERS_CHAMPIONSHIP_VERIFIED actual 6/7/8 winners slot0; durable title and unique cup reward.");
        }

        // Controlled physics stress fixture, NOT a stock Career loadout or UI
        // match. Reuse the known physical weak-lock impact setup from
        // PhysicsBalanceTests with two initially stopped slots to isolate actual
        // indexed contact -> burst -> KO accounting. No state/report injection.
        [Test]
        public void IndexedPhysicalBurstCreditsActualKnockoutAndPersistsBonus()
        {
            object spin = Direction("Right");
            object Top(float grip, float attack, float defense, float balance, float resistance) =>
                GameApi.Make("TopSpec", ("Mass", .04f), ("Radius", .035f), ("CenterOfMass", .017f),
                    ("Grip", grip), ("Attack", attack), ("Defense", defense), ("Stamina", 1f),
                    ("Balance", balance), ("BurstResistance", resistance), ("Direction", spin));
            object Launch(float rpm, float angle) => GameApi.Make("LaunchSignature", ("Rpm", rpm),
                ("Angle", angle), ("Aim", 0f), ("Quality", .85f), ("Direction", spin));
            var specs = Array.CreateInstance(GameApi.Type("TopSpec"), 4);
            var launches = Array.CreateInstance(GameApi.Type("LaunchSignature"), 4);
            specs.SetValue(Top(1.35f, 1.35f, 1f, 1f, 1f), 0);
            specs.SetValue(Top(.85f, .8f, .85f, .6f, .35f), 1);
            launches.SetValue(Launch(1250f, 45f), 0);
            launches.SetValue(Launch(1100f, 35f), 1);
            for (int slot = 2; slot < 4; slot++)
            {
                specs.SetValue(Top(1f, 1f, 1f, 1f, 1f), slot);
                launches.SetValue(Launch(0f, 0f), slot);
            }
            float separation = .48f * .63f;
            var spawns = new[] { Vector2.left * separation, Vector2.right * separation,
                Vector2.up * separation, Vector2.down * separation };
            var match = GameApi.New("BattleMatch", specs, GameApi.Stadium(), launches, spawns);
            GameApi.Step(match, 1f);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True, "Existing severe weak-lock contact should finish the match.");
            var report = GameApi.Get(match, "Report");
            Assert.That(I(report, "Count"), Is.EqualTo(4));
            Assert.That(I(report, "Winner"), Is.Zero);
            Assert.That(GameApi.Get(report, "Reason").ToString(), Is.EqualTo("Burst"));
            Assert.That(GameApi.Call(report, "GetEliminationReason", 1).ToString(), Is.EqualTo("Burst"));
            Assert.That(I(GameApi.Get(report, "A"), "TopContacts"), Is.GreaterThan(0));
            Assert.That(GameApi.Call(report, "GetKnockouts", 0), Is.EqualTo(1));
            const string id = "physical-ko";
            Assert.That(GameApi.Call(profile, "RecordMatch", id, .85f, Career, report, "standard"), Is.True);
            profile = Open();
            var row = History.Single(h => S(h, "MatchId") == id);
            Assert.That(I(row, "CompetitorCount"), Is.EqualTo(4));
            Assert.That(I(row, "Placement"), Is.EqualTo(1));
            Assert.That(I(row, "Knockouts"), Is.EqualTo(1));
            int coins = I(rules, "WinCoins") + Mathf.RoundToInt(I(rules, "QualityCoins") * .85f) +
                I(rules, "BurstCoins") + I(rules, "KnockoutCoins");
            int xp = I(rules, "WinExperience") + Mathf.RoundToInt(I(rules, "QualityExperience") * .85f) +
                I(rules, "BurstExperience") + I(rules, "KnockoutExperience");
            Assert.That(I(Transactions.Single(t => S(t, "Type") == "Match reward" && S(t, "Reason") == id), "Amount"), Is.EqualTo(coins));
            Assert.That(I(row, "Experience"), Is.EqualTo(xp));
            int balance = I(profile, "Balance");
            Assert.That(GameApi.Call(profile, "RecordMatch", id, .85f, Career, report, "standard"), Is.False);
            Assert.That(I(profile, "Balance"), Is.EqualTo(balance));
            TestContext.WriteLine($"REAL_INDEXED_KO_STRESS count=4 winner=0 reason=Burst KO=1 reward={coins} xp={xp}; controlled non-catalog fixture");
        }
    }
}
