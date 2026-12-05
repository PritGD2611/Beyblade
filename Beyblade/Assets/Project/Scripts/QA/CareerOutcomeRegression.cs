using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeybladeCombat
{
    // Separate explicit player gate: actual UI and legal launch inputs only.
    // All profile writes are production transactions inside the isolated QA root.
    public sealed partial class OfflineRegression
    {
        IEnumerator CareerOutcomeScenario()
        {
            phase = "outcome resolution and Rookie eligibility";
            var args = Environment.GetCommandLineArgs();
            int wi = Array.FindIndex(args, a => a.Equals("-screen-width", StringComparison.OrdinalIgnoreCase));
            int hi = Array.FindIndex(args, a => a.Equals("-screen-height", StringComparison.OrdinalIgnoreCase));
            int w = 0, h = 0;
            Check(wi >= 0 && wi + 1 < args.Length && hi >= 0 && hi + 1 < args.Length &&
                int.TryParse(args[wi + 1], out w) && int.TryParse(args[hi + 1], out h) &&
                ((w == 1000 && h == 600) || (w == 1920 && h == 1080)), "explicit supported outcome resolution");
            float until = Time.realtimeSinceStartup + 5f;
            while ((Screen.width != w || Screen.height != h) && Time.realtimeSinceStartup < until) yield return null;
            Check(Screen.width == w && Screen.height == h, "actual outcome resolution " + w + "x" + h);
            displayWidth = w; displayHeight = h; displayMode = Screen.fullScreenMode;
            yield return Click("Career");
            yield return Click("Tournaments");
            var rookie = profile.TournamentDefinitions.Single(c => c.Id == "rookie_cup");
            var elite = profile.TournamentDefinitions.Single(c => c.Id == "elite_cup");
            Check(!HasButton("Enter cup: " + elite.Name) && HasButton("Enter cup: " + rookie.Name), "Elite starts locked; Rookie is eligible");
            yield return Click("Enter cup: " + rookie.Name);
            string rookieId = profile.ActiveTournament.RunId;
            for (int i = 0; i < rookie.Rounds.Length; i++)
            {
                phase = "actual Rookie round " + (i + 1);
                var round = profile.ActiveTournament.CurrentRound;
                yield return PlanRound(round, 0, rookie.Id, i);
                yield return ApplyChampionshipPlan();
                yield return Click("Tournament battle");
                CheckCareerReveal();
                yield return Launch(true, championshipPlan.Upright);
                yield return AwaitResult(MatchMode.Career, round.Difficulty);
                var match = Field<BattleMatch>(game, "_match");
                Check(match.Winner == 0 && Field<bool>(game, "_careerResultCommitted"), "actual committed Rookie round victory");
                Check(profile.ActiveTournament.RunId == rookieId && profile.ActiveTournament.RoundIndex == i + 1, "Rookie advances exactly once");
                if (i + 1 < rookie.Rounds.Length) yield return Click("Next tournament round");
            }
            Check(profile.CompletedTournaments == 1 && profile.ActiveTournament.Status == TournamentStatus.Champion &&
                profile.Transactions.Count(t => t.Type == "Tournament reward" && t.Reason == rookieId && t.Amount == rookie.RewardCoins) == 1,
                "earned Rookie title and unique prize unlock Elite");
            CheckCareerTitle(rookie.Name);
            yield return CaptureCareer("01-rookie-earned");
            yield return Click("Main menu");
            yield return Click("Settings");
            yield return Click("Accessibility");
            for (int i = 0; i < 5; i++) yield return Click("HUD scale +");
            yield return Click("Toggle high contrast");
            Check(Mathf.Approximately(profile.Settings.HudScale, 1.25f) && profile.Settings.HighContrast, "outcome gate uses 125 percent high contrast");
            yield return Click("Main menu");
            yield return Click("Career");
            yield return Click("Tournaments");
            Check(HasButton("Enter cup: " + elite.Name), "Elite legitimately unlocked through Rookie wins");
            yield return Click("Enter cup: " + elite.Name);
            string eliteId = profile.ActiveTournament.RunId;
            var eliteRound = profile.ActiveTournament.CurrentRound;
            championshipPlan = new ChampionshipPlan { Parts = new[] { "blade_ember", "ratchet_standard", "tip_flat" }
                .Select(id => catalog.Parts.Single(p => p.Id == id)).ToArray(), Direction = SpinDirection.Right };
            yield return ApplyChampionshipPlan();
            yield return Click("Tournament battle");
            CheckCareerReveal();
            yield return CaptureCareer("02-elite-rival");
            int coins = profile.Balance, xp = profile.Experience, ledger = profile.Transactions.Length;
            int history = profile.History.Length, replays = archive.List().Length;
            byte[] before = File.ReadAllBytes(ProfilePath), backup = File.ReadAllBytes(ProfilePath + ".bak");
            SaveOutcomeCheckpoint("before-blocked-loss");
            phase = "real Elite loss with blocked profile replacement";
            string lossId;
            BattleMatch loss;
            LaunchSignature launch;
            byte[] replayBytes;
            string replayPath;
            using (var blocker = new FileStream(ProfilePath + ".bak", FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                yield return PoorEliteLaunch();
                yield return AwaitResult(MatchMode.Career, eliteRound.Difficulty);
                loss = Field<BattleMatch>(game, "_match");
                lossId = Field<string>(game, "_matchId");
                launch = Field<LaunchSignature>(game, "_launch");
                Check(loss.Winner > 0 && !Field<bool>(game, "_careerResultCommitted") && !string.IsNullOrEmpty(profile.LastError),
                    "actual Elite defeat completed but real profile write failed");
                CheckBlockedOutcome(eliteId, coins, xp, ledger, history, before, backup);
                CheckCareerTitle(null);
                CheckOutcomeText("Persistence status", "CAREER RESULT NOT SAVED");
                CheckOutcomeText("SUPI delta", "0"); CheckOutcomeText("XP delta", "0");
                Check(HasButton("Retry tournament save") && !HasButton("Next tournament round"), "failed write exposes retry instead of advancing bracket");
                // AwaitResult can resume in the same frame that the coordinator
                // creates the canvas graphics; raycast depth is assigned during
                // rendering. Preserve the real capture before testing the hit.
                yield return CaptureCareer("03-elite-loss-save-blocked");
                CheckVisibleAction("Retry tournament save");
                replayPath = Path.Combine(ReplayPath, "replay-" + lossId + ".json");
                Check(archive.List().Length == replays + 1 && archive.TryLoad(lossId, out var recorded) &&
                    recorded.Metadata.Winner == loss.Winner && recorded.Replay.TryGetMeasuredReport(out var measured) && JsonUtility.ToJson(measured) == JsonUtility.ToJson(loss.Report),
                    "failed profile write retains exactly one authentic terminal replay");
                replayBytes = File.ReadAllBytes(replayPath);
                yield return PointerClickVisible("Retry tournament save");
                CheckBlockedOutcome(eliteId, coins, xp, ledger, history, before, backup);
                CheckOutcomeText("Persistence status", "CAREER RESULT NOT SAVED");
                Check(File.ReadAllBytes(replayPath).SequenceEqual(replayBytes), "blocked retry does not rewrite archive");
            }
            SaveOutcomeCheckpoint("after-blocked-retry");
            phase = "replay return and retry original measured Elite loss";
            yield return Click("Replay");
            Check(ScreenName == "Replay", "unsaved result replay entered");
            yield return Click("Return to results");
            Check(ScreenName == "Results" && HasButton("Retry tournament save"), "unsaved result retry survives replay return");
            CheckBlockedOutcome(eliteId, coins, xp, ledger, history, before, backup);
            yield return PointerClickVisible("Retry tournament save");
            var eliminated = profile.ActiveTournament;
            Check(Field<BattleMatch>(game, "_match") == loss && Field<string>(game, "_matchId") == lossId &&
                Field<bool>(game, "_careerResultCommitted"), "retry commits original measured match without another battle");
            Check(eliminated.RunId == eliteId && eliminated.Status == TournamentStatus.Eliminated && eliminated.RoundIndex == 1 &&
                eliminated.MatchIds.SequenceEqual(new[] { lossId }), "committed Elite loss eliminates exactly one round");
            Check(profile.CareerLosses == 1 && profile.CompletedTournaments == 1 && profile.History.Length == history + 1 &&
                profile.History.Count(m => m.MatchId == lossId && !m.Win && m.Mode == MatchMode.Career) == 1 &&
                profile.Transactions.Count(t => t.Type == "Match reward" && t.Reason == lossId) == 1 &&
                profile.Transactions.All(t => t.Type != "Tournament reward" || t.Reason != eliteId), "loss grants ordinary reward once and no title prize");
            Check(profile.Balance > coins && profile.Experience > xp && profile.Transactions.Length == ledger + 1,
                "retry grants exactly one ordinary loss transaction and measured XP");
            CheckOutcomeText("Persistence status", "CAREER RESULT SAVED");
            CheckOutcomeText("SUPI delta", "+" + (profile.Balance - coins));
            CheckOutcomeText("XP delta", "+" + (profile.Experience - xp));
            CheckCareerTitle(null);
            Check(!HasButton("Retry tournament save") && HasButton("Tournaments") && !HasButton("Next tournament round"), "eliminated result has correct continuation actions");
            CheckVisibleAction("Tournaments");
            Check(File.ReadAllBytes(replayPath).SequenceEqual(replayBytes) && archive.List().Length == replays + 1, "successful retry preserves original replay bytes");
            byte[] committedBytes = File.ReadAllBytes(ProfilePath);
            Check(!profile.RecordTournamentRound(eliteId, 0, lossId, launch.Quality, loss.Report, eliteRound.StadiumId) &&
                File.ReadAllBytes(ProfilePath).SequenceEqual(committedBytes), "duplicate actual result rejected without disk mutation");
            Check(new ProfileService(ProfilePath).ActiveTournament.Status == TournamentStatus.Eliminated, "Elite elimination reloads from disk");
            SaveOutcomeCheckpoint("committed-elimination");
            Debug.Log(Prefix + " ELIMINATED run=" + eliteId + " match=" + lossId + " replaySHA256=" + OutcomeHash(replayBytes));
            yield return CaptureCareer("04-elite-loss-committed");
            yield return Click("Tournaments");
            CheckOutcomeBracket(elite.Name, "ELIMINATED", "LOST");
            yield return CaptureCareer("05-elite-eliminated-bracket");

            phase = "legitimate Escape and voluntary Elite abandonment";
            coins = profile.Balance; xp = profile.Experience; ledger = profile.Transactions.Length;
            history = profile.History.Length; replays = archive.List().Length;
            yield return Click("Enter cup: " + elite.Name);
            string abandoned = profile.ActiveTournament.RunId;
            Check(abandoned != eliteId && profile.ActiveTournament.Status == TournamentStatus.Active, "new Elite run is distinct");
            yield return Click("Tournament battle");
            yield return Launch(true);
            var unfinished = Field<BattleMatch>(game, "_match");
            string unfinishedId = Field<string>(game, "_matchId");
            Check(ScreenName == "Battle" && !unfinished.Finished, "actual live match before deliberate Escape");
            yield return KeyPress(Key.Escape);
            Check(ScreenName == "Menu" && !unfinished.Finished && profile.ActiveTournament.RunId == abandoned &&
                profile.ActiveTournament.Status == TournamentStatus.Active && profile.ActiveTournament.RoundIndex == 0,
                "legitimate Escape returns to menu without fabricated result or bracket advance");
            Check(!File.Exists(Path.Combine(ReplayPath, "replay-" + unfinishedId + ".json")) && archive.List().Length == replays,
                "unfinished match has no fabricated terminal archive");
            yield return Click("Career");
            yield return Click("Tournaments");
            Check(HasButton("Abandon tournament"), "active Elite offers actual voluntary abandonment");
            yield return CaptureCareer("06-elite-active-before-abandon");
            yield return Click("Abandon tournament");
            Check(profile.ActiveTournament.RunId == abandoned && profile.ActiveTournament.Status == TournamentStatus.Abandoned &&
                profile.ActiveTournament.RoundIndex == 0 && profile.ActiveTournament.MatchIds.Length == 0, "voluntary abandonment persisted with no invented round");
            Check(profile.Balance == coins && profile.Experience == xp && profile.Transactions.Length == ledger && profile.History.Length == history &&
                profile.CompletedTournaments == 1 && archive.List().Length == replays, "Escape and abandonment grant zero currency XP titles or replay");
            var disk = new ProfileService(ProfilePath);
            Check(disk.ActiveTournament.RunId == abandoned && disk.ActiveTournament.Status == TournamentStatus.Abandoned && disk.CareerLosses == 1 &&
                disk.ChampionshipCount(rookie.Id) == 1 && disk.ChampionshipCount(elite.Id) == 0 && disk.Transactions.Length == ledger,
                "abandoned run reloads with genuine Rookie title and Elite loss retained");
            CheckOutcomeBracket(elite.Name, "ABANDONED", "UNPLAYED");
            Check(!HasButton("Abandon tournament") && HasButton("Enter cup: " + elite.Name), "abandoned bracket permits new entry but not advance");
            SaveOutcomeCheckpoint("committed-abandonment");
            Debug.Log(Prefix + " ABANDONED run=" + abandoned + " unfinishedMatch=" + unfinishedId + " coins=" + coins + " xp=" + xp);
            yield return CaptureCareer("07-elite-abandoned-bracket");
            yield return Click("Main menu");
            Check(ScreenName == "Menu" && !Field<RectTransform>(hud, "careerResults") && !Field<RectTransform>(hud, "careerBracket"), "return cleans Career presentation");
            yield return CaptureCareer("08-return-home");
            Check(careerScreenshots.Count == 8, "eight outcome captures requested");
            until = Time.realtimeSinceStartup + 15f;
            while (careerScreenshots.Any(p => !CompletePrestigePng(p)) && Time.realtimeSinceStartup < until) yield return null;
            foreach (var path in careerScreenshots) CheckPrestigePng(path);
            CheckNormalSettings();
            phase = "outcome complete";
        }

        IEnumerator PoorEliteLaunch()
        {
            yield return Click("Prepare launch");
            yield return HoldUntil(new[] { input.GetKey(CombatAction.TiltUp) }, () => Field<float>(game, "_tilt") >= 24.999f,
                "maximum legal Elite tilt", 3f);
            float end = Time.realtimeSinceStartup + 6f;
            while ((Field<float>(game, "_charge") < .035f || Field<float>(game, "_charge") > .045f) && Time.realtimeSinceStartup < end) yield return null;
            float charge = Field<float>(game, "_charge");
            Check(charge >= .035f && charge <= .045f, "legal poor Elite launch charge displayed");
            yield return KeyPress(input.GetKey(CombatAction.Launch));
            var actual = Field<LaunchSignature>(game, "_launch");
            Check(ScreenName == "Battle" && Mathf.Abs(actual.Quality - Mathf.Clamp01(1 - Mathf.Abs(charge - .8f) / .8f)) < .0001f &&
                actual.Quality >= .043f && actual.Quality <= .057f && Mathf.Abs(actual.Angle - 25f) < .01f && Mathf.Abs(actual.Aim) < .01f,
                "actual keyboard launch committed low quality and maximum legal tilt");
            Debug.Log(Prefix + " ELITE_LAUNCH " + FormattableString.Invariant($"quality={actual.Quality:R} rpm={actual.Rpm:R} tilt={actual.Angle:R} aim={actual.Aim:R}"));
        }

        void CheckBlockedOutcome(string run, int coins, int xp, int ledger, int history, byte[] primary, byte[] backup)
        {
            Check(profile.ActiveTournament.RunId == run && profile.ActiveTournament.Status == TournamentStatus.Active &&
                profile.ActiveTournament.RoundIndex == 0 && profile.ActiveTournament.MatchIds.Length == 0 &&
                profile.Balance == coins && profile.Experience == xp && profile.Transactions.Length == ledger && profile.History.Length == history &&
                profile.CompletedTournaments == 1 && profile.CareerLosses == 0 &&
                File.ReadAllBytes(ProfilePath).SequenceEqual(primary) && File.ReadAllBytes(ProfilePath + ".bak").SequenceEqual(backup),
                "blocked result leaves both profile files, progression and bracket byte-identical");
        }
        void CheckOutcomeText(string name, string expected)
        {
            var card = Field<RectTransform>(hud, "careerResults");
            Check(card && card.GetComponentsInChildren<Text>().Any(t => t.name == name && t.text == expected), "actual outcome text " + name + " = " + expected);
        }
        void CheckOutcomeBracket(string cup, string status, string round)
        {
            var card = Field<RectTransform>(hud, "careerBracket");
            Check(card && card.GetComponentsInChildren<Text>().Any(t => t.name == "Bracket title" && t.text == cup) &&
                card.GetComponentsInChildren<Text>().Any(t => t.name == "Bracket state" && t.text.Contains(status)) &&
                card.GetComponentsInChildren<Text>().Any(t => t.name == "Round index" && t.text.Contains(round)), "actual " + cup + " " + status + " bracket with " + round + " row");
        }
        void SaveOutcomeCheckpoint(string name)
        {
            string dir = Path.Combine(RootPath, "OutcomeCheckpoints", name);
            Directory.CreateDirectory(dir);
            foreach (var suffix in new[] { "", ".bak" }) File.Copy(ProfilePath + suffix, Path.Combine(dir, "profile.json" + suffix));
        }
        static string OutcomeHash(byte[] data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }
    }
}
