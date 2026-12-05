using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>
    /// Explicit editor-only diagnostic. No profile, scene, tuning or fixture
    /// mutation. Run only after the final collision configuration is compiled.
    /// Search selects legal input candidates; measured reports are never edited.
    /// </summary>
    public static class CareerFixtureCalibration
    {
        [Serializable]
        public sealed class Input
        {
            public string Blade, Ratchet, Tip;
            public SpinDirection Direction;
            public float Aim, Tilt, Quality, Charge;
            public Vector2 Steer;
            public float SteerSeconds;
        }

        [Serializable]
        public sealed class Trial
        {
            public Input Input;
            public int Winner, Placement, Knockouts, Contacts;
            public FinishReason Reason;
            public float Duration, FinalRpm, ControlEnergy, AverageStability;
            public bool ObjectiveMet;
        }

        [Serializable]
        public sealed class SearchResult
        {
            public string Scenario, Target, Roster;
            public int Count, Attempts, Simulations, Wins, Losses, Draws, Budget;
            public bool Found, Confirmed;
            public Trial Baseline;
            public Trial[] SelectedSamples;
            public Trial RepeatedSample;
        }

        static CombatCatalog Catalog() => Resources.Load<CombatCatalog>("CombatCatalog")
            ?? throw new InvalidOperationException("Serialized combat catalog unavailable.");

        static TournamentDefinition[] Cups()
        {
            var configured = Resources.Load<RewardRules>("RewardRules");
            if (configured != null && configured.Tournaments != null && configured.Tournaments.Length != 0)
                return configured.Tournaments;
            // The default factory is internal to the runtime assembly. Use the
            // same public RewardRules initializer, without saving an asset.
            var defaults = ScriptableObject.CreateInstance<RewardRules>();
            try { return defaults.Tournaments; }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
        }

        static TopPart Part(CombatCatalog catalog, string id) =>
            catalog.Parts.Single(p => p && p.Id == id);

        static TopSpec Assemble(CombatCatalog c, string blade, string ratchet, string tip, SpinDirection direction) =>
            c.Assemble(Part(c, blade), Part(c, ratchet), Part(c, tip), direction);

        // Mirrors CombatGame.Intro + PrepareOfflineCompetitors/CreateOfflineMatch
        // for fixed rounds as of this calibration helper. If production changes,
        // recheck this roster before treating candidate evidence as a UI fixture.
        static BattleMatch CreateMatch(CombatCatalog catalog, TournamentRoundDefinition round, int count, Input input)
        {
            StadiumSpec arena = catalog.Stadiums.Single(s => s && s.Id == round.StadiumId).Spec;
            var specs = new TopSpec[count];
            var difficulties = new Difficulty[count];
            var launches = new LaunchSignature[count];
            specs[0] = Assemble(catalog, input.Blade, input.Ratchet, input.Tip, input.Direction);
            difficulties[0] = difficulties[1] = round.Difficulty;
            var blades = catalog.PartsOf(PartKind.Blade).Where(p => p.Price == 0).ToArray();
            var cores = catalog.PartsOf(PartKind.Ratchet).Where(p => p.Price == 0).ToArray();
            var tips = catalog.PartsOf(PartKind.Tip).Where(p => p.Price == 0).ToArray();
            var rivalOptions = (from blade in catalog.PartsOf(PartKind.Blade)
                                from core in catalog.PartsOf(PartKind.Ratchet)
                                from tip in catalog.PartsOf(PartKind.Tip)
                                where blade.Id == round.OpponentId &&
                                    (string.IsNullOrEmpty(round.OpponentRatchetId) ? core.Price == 0 : core.Id == round.OpponentRatchetId) &&
                                    (string.IsNullOrEmpty(round.OpponentTipId) ? tip.Price == 0 : tip.Id == round.OpponentTipId)
                                select catalog.Assemble(blade, core, tip, round.RivalDirection)).ToArray();
            int selected = OpponentAI.ChooseConfiguration(rivalOptions, specs[0], arena, round.Difficulty);
            if (selected < 0) throw new InvalidOperationException("Fixed rival content missing.");
            specs[1] = rivalOptions[selected];
            for (int slot = 2; slot < count; slot++)
            {
                specs[slot] = catalog.Assemble(blades[(slot - 1) % blades.Length],
                    cores[(slot - 2) % cores.Length],
                    tips[(slot - 2 + (slot - 2) / blades.Length) % tips.Length],
                    slot % 2 == 0 ? SpinDirection.Left : SpinDirection.Right);
                difficulties[slot] = (Difficulty)Mathf.Max((int)Difficulty.Easy,
                    (int)round.Difficulty - (slot % 3 == 0 ? 1 : 0));
            }
            launches[0] = new LaunchSignature { Rpm = BattleTuning.LaunchRpm(specs[0], input.Quality),
                Angle = input.Tilt, Aim = input.Aim, Quality = input.Quality, Direction = input.Direction };
            for (int slot = 1; slot < count; slot++)
                launches[slot] = OpponentAI.ChooseLaunch(specs[slot], specs[count == 2 ? 0 : (slot + 1) % count],
                    arena, difficulties[slot]);
            var match = count == 2
                ? new BattleMatch(specs[0], specs[1], arena, launches[0], launches[1])
                : new BattleMatch(specs, arena, launches);
            for (int slot = 1; slot < count; slot++)
            {
                var policy = count == 2
                    ? OpponentAI.CreateAdaptivePolicy(specs[1], specs[0], arena, difficulties[1])
                    : OpponentAI.CreateMultiPolicy(slot, arena, difficulties[slot]);
                match.SetSlotPolicy(slot, policy, OpponentAI.DecisionIntervalTicks(difficulties[slot]));
            }
            return match;
        }

        static Trial Play(CombatCatalog catalog, TournamentRoundDefinition round, int count, Input input, string encounterId)
        {
            var match = CreateMatch(catalog, round, count, input);
            if (input.SteerSeconds > 0)
            {
                match.Simulation.SetControl(0, input.Steer);
                match.Step(input.SteerSeconds);
                match.Simulation.SetControl(0, Vector2.zero);
            }
            match.Step(match.TimeoutSeconds + .1f);
            if (!match.Finished) throw new InvalidOperationException("Match did not finish inside its configured timeout.");
            MatchReport report = match.Report;
            return new Trial { Input = input, Winner = report.Winner, Reason = report.Reason,
                Placement = report.GetPlacement(0), Knockouts = report.GetKnockouts(0),
                Contacts = report.A.TopContacts, Duration = report.Duration, FinalRpm = report.A.FinalRpm,
                ControlEnergy = report.A.ControlEnergySpent, AverageStability = report.A.AverageStability,
                ObjectiveMet = !string.IsNullOrEmpty(encounterId) &&
                    ProfileService.EncounterObjectiveMet(encounterId, input.Quality, report, round.StadiumId) };
        }

        static Input Make(string blade, string ratchet, string tip, SpinDirection direction, float aim,
            float tilt, float quality, Vector2 steer) => new Input { Blade = blade, Ratchet = ratchet, Tip = tip,
                Direction = direction, Aim = aim, Tilt = tilt, Quality = quality, Charge = .8f * quality,
                Steer = steer, SteerSeconds = steer == Vector2.zero ? 0f : .5f };

        static bool Accept(Trial trial, string target, bool activeSteering) =>
            (!activeSteering || trial.ControlEnergy > 0f) &&
            (target == "win" ? trial.Winner == 0 : target == "loss" ? trial.Winner > 0 :
                target == "clear" ? trial.ObjectiveMet :
                target == "miss" ? trial.Winner == 0 && !trial.ObjectiveMet && trial.Duration >= 8f : false);

        static bool Same(Trial a, Trial b) => a.Winner == b.Winner && a.Reason == b.Reason &&
            a.Placement == b.Placement && a.Knockouts == b.Knockouts && a.Contacts == b.Contacts &&
            a.Duration == b.Duration && a.FinalRpm == b.FinalRpm && a.ControlEnergy == b.ControlEnergy &&
            a.AverageStability == b.AverageStability && a.ObjectiveMet == b.ObjectiveMet;

        // Aim/tilt stay within ordinary launch UI bounds; a pulse is a legal
        // cardinal key held for 0.5s and then released. Search prioritizes the
        // historical build and small changes before considering other free parts.
        static IEnumerable<Input> Candidates(CombatCatalog catalog, TournamentRoundDefinition round, string ratchet,
            float quality, bool activeSteering, bool allowOtherFreeBuilds, bool poor)
        {
            string preferredBlade = poor ? "blade_ember" : "blade_zephyr";
            string preferredTip = poor ? "tip_flat" : "tip_needle";
            var builds = new List<(string blade, string tip)> { (preferredBlade, preferredTip) };
            if (allowOtherFreeBuilds)
                foreach (var blade in catalog.PartsOf(PartKind.Blade).Where(p => p.Price == 0))
                    foreach (var tip in catalog.PartsOf(PartKind.Tip).Where(p => p.Price == 0))
                        if (blade.Id != preferredBlade || tip.Id != preferredTip) builds.Add((blade.Id, tip.Id));
            var directions = new[] { poor ? SpinDirection.Right : SpinDirection.Left, round.RivalDirection,
                SpinDirection.Right, SpinDirection.Left }.Distinct().ToArray();
            var controls = activeSteering ? new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right } :
                new[] { Vector2.zero };
            // Interleave candidate builds rather than exhausting one huge grid.
            foreach (float tilt in new[] { 8f, 25f, 0f, 16f })
                foreach (float aim in new[] { 0f, -15f, 15f, -30f, 30f, -45f, 45f })
                    foreach (var build in builds)
                        foreach (var direction in directions)
                            foreach (var control in controls)
                                yield return Make(build.blade, ratchet, build.tip, direction, aim, tilt, quality, control);
        }

        static SearchResult Search(CombatCatalog catalog, string scenario, TournamentRoundDefinition round,
            int count, string ratchet, float quality, string target, bool activeSteering,
            bool allowOtherFreeBuilds, int maxTrials, float[] sampleQualities, string encounterId = null)
        {
            if (maxTrials < 1 || maxTrials > 512) throw new ArgumentOutOfRangeException(nameof(maxTrials));
            if (!(quality >= 0f && quality <= 1f) || sampleQualities.Any(q => !(q >= 0f && q <= 1f)))
                throw new ArgumentOutOfRangeException(nameof(quality));
            // The only permitted paid core is the one already purchased by
            // historical tests. No extra currency or level is assumed.
            var core = Part(catalog, ratchet);
            if (core.Kind != PartKind.Ratchet || (core.Price != 0 &&
                (ratchet != "ratchet_anchor" || core.RequiredLevel > 1 ||
                 core.Price > (Resources.Load<RewardRules>("RewardRules")?.StartingBalance ?? 500))))
                throw new ArgumentException("Use a free core or the affordable historical anchor core.");
            var result = new SearchResult { Scenario = scenario, Target = target,
                Roster = count == 2 ? "legacy duel" : "indexed career roster", Count = count, Budget = maxTrials };
            bool poor = target == "loss" || target == "miss";
            foreach (var input in Candidates(catalog, round, ratchet, quality, activeSteering, allowOtherFreeBuilds, poor).Take(maxTrials))
            {
                Trial trial = Play(catalog, round, count, input, encounterId);
                result.Attempts++;
                result.Simulations++;
                if (result.Baseline == null) result.Baseline = trial;
                if (trial.Winner == 0) result.Wins++;
                else if (trial.Winner > 0) result.Losses++;
                else result.Draws++;
                if (!Accept(trial, target, activeSteering)) continue;
                var samples = new List<Trial> { trial };
                bool all = true;
                foreach (float q in sampleQualities.Distinct().Where(q => q != quality))
                {
                    var varied = Make(input.Blade, input.Ratchet, input.Tip, input.Direction,
                        input.Aim, input.Tilt, q, input.Steer);
                    var sample = Play(catalog, round, count, varied, encounterId);
                    result.Simulations++;
                    samples.Add(sample);
                    if (!Accept(sample, target, activeSteering)) { all = false; break; }
                }
                if (!all) continue;
                result.Found = true;
                result.SelectedSamples = samples.ToArray();
                result.RepeatedSample = Play(catalog, round, count, input, encounterId);
                result.Simulations++;
                result.Confirmed = Same(trial, result.RepeatedSample);
                break;
            }
            return result;
        }

        // Public entry points for the lead's existing Editor evaluation path.
        // Example: RunCup("rookie_cup", 2, false, "ratchet_standard", .95f, false, true, 80)
        public static string RunCup(string cupId, int roundIndex, bool indexed, string ratchet,
            float quality, bool activeSteering, bool allowOtherFreeBuilds, int maxTrials = 80,
            string target = "win", bool verifyHighQualityBand = false)
        {
            var catalog = Catalog();
            var round = Cups().Single(c => c.Id == cupId).Rounds[roundIndex];
            if (target != "win" && target != "loss") throw new ArgumentException("Expected win or loss.");
            return JsonUtility.ToJson(Search(catalog, cupId + "/" + roundIndex, round,
                indexed ? round.EffectiveCompetitorCount : 2, ratchet, quality, target,
                activeSteering, allowOtherFreeBuilds, maxTrials, verifyHighQualityBand ?
                    new[] { .95f, .96f, .97f, .98f, .99f, 1f } : Array.Empty<float>()), true);
        }

        public static string RunEncounter(string encounterId, string ratchet, float quality, bool activeSteering,
            bool allowOtherFreeBuilds, string target, int maxTrials = 80)
        {
            if (target != "clear" && target != "loss" && target != "miss")
                throw new ArgumentException("Expected clear, loss or miss.");
            var encounter = CareerEncounterDefinition.Defaults().Single(e => e.Id == encounterId);
            return JsonUtility.ToJson(Search(Catalog(), encounterId, encounter.Round, 2, ratchet,
                quality, target, activeSteering, allowOtherFreeBuilds, maxTrials,
                target == "clear" ? new[] { .95f, .96f, .97f, .98f, .99f, 1f } : Array.Empty<float>(), encounterId), true);
        }

        // Re-run an exact published fixture (including the old failing inputs)
        // without searching or substituting the requested input.
        public static string Measure(string cupOrEncounter, int roundIndex, bool indexed, string blade,
            string ratchet, string tip, SpinDirection direction, float aim, float tilt, float quality, Vector2 steer)
        {
            if (!(aim >= -45f && aim <= 45f && tilt >= 0f && tilt <= 25f && quality >= 0f && quality <= 1f) ||
                !(steer == Vector2.zero || steer == Vector2.up || steer == Vector2.down ||
                  steer == Vector2.left || steer == Vector2.right)) throw new ArgumentException("Illegal player input.");
            var catalog = Catalog();
            var encounter = CareerEncounterDefinition.Defaults().FirstOrDefault(e => e.Id == cupOrEncounter);
            var round = encounter?.Round ?? Cups().Single(c => c.Id == cupOrEncounter).Rounds[roundIndex];
            return JsonUtility.ToJson(Play(catalog, round, indexed ? round.EffectiveCompetitorCount : 2,
                Make(blade, ratchet, tip, direction, aim, tilt, quality, steer), encounter?.Id), true);
        }
    }
}
