using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Opt-in standalone smoke test. Never mutates a normal player profile.</summary>
    public sealed partial class OfflineRegression : MonoBehaviour
    {
        static readonly bool OfflineRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-offline-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool VisualRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-visual-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool OutcomeRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-career-outcome-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool MultiRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-multi-bey-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool FastRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-fast-offline-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool StandaloneLayoutRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-display-layout-qa", StringComparison.OrdinalIgnoreCase));
        static readonly bool DisplayStateRequested = Array.Exists(Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-display-state-qa", StringComparison.OrdinalIgnoreCase));
        static bool LayoutRequested => StandaloneLayoutRequested || IsEditorLayoutRequested;
        static bool Requested => OfflineRequested || VisualRequested || OutcomeRequested || MultiRequested || LayoutRequested || DisplayStateRequested;
        static string RunId = Guid.NewGuid().ToString("N");
        public static bool IsRequested => Requested;
        static string QaFolder => IsEditorLayoutRequested ? "DisplayVirtualLayoutQA" : LayoutRequested ? "DisplayLayoutQA" : DisplayStateRequested ? "DisplayStateQA" : MultiRequested ? "MultiBeyQA" : OutcomeRequested ? "CareerOutcomeQA" : VisualRequested ? "VisualQA" : "OfflineQA";
        public static string RootPath => Path.Combine(Application.persistentDataPath, QaFolder, RunId);
        public static string ProfilePath => Path.Combine(RootPath, "profile.json");
        public static string ReplayPath => Path.Combine(RootPath, "Replays");
        public static string InputPreferenceKey => "BeybladeCombat." + QaFolder + "." + RunId;
        static string Prefix => LayoutRequested ? "DISPLAY_LAYOUT_QA" : DisplayStateRequested ? "DISPLAY_STATE_QA" : MultiRequested ? "MULTIBEY_QA" : OutcomeRequested ? "CAREER_OUTCOME_QA" : VisualRequested ? "VISUAL_QA" : "OFFLINE_QA";
        static float BattleDeadlineSeconds => BattleTuning.Current.MatchTimeoutSeconds + 120f;
        static float GlobalDeadlineSeconds => 30f * BattleDeadlineSeconds + 1200f;
        readonly List<string> screenshots = new List<string>();
        readonly List<string> sixthScreenshots = new List<string>();
        readonly List<string> seventhScreenshots = new List<string>();
        readonly List<string> eighthScreenshots = new List<string>();
        readonly List<string> careerScreenshots = new List<string>();
        CombatGame game;
        GameHud hud;
        ProfileService profile;
        ReplayLibrary archive;
        CombatInput input;
        CombatCatalog catalog;
        Keyboard keyboard;
        QaInputIsolation inputIsolation;
        const string QaKeyboardLayout = "BeybladeOfflineQaKeyboard";
        bool qaKeyboardRegistered;
        int assertions;
        bool finished;
        bool subscribedQuit;
        bool isolated, normalInputExists;
        string normalInputValue;
        int displayWidth, displayHeight, graphicsQuality;
        FullScreenMode displayMode;
        string phase = "startup";
        float deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!Requested || Application.isEditor) return;
            var driver = new GameObject("Offline regression");
            DontDestroyOnLoad(driver);
            driver.AddComponent<OfflineRegression>();
        }

        void Start()
        {
            if (!Requested || (Application.isEditor && !IsEditorLayoutRequested)) { Destroy(gameObject); return; }
            deadline = Time.realtimeSinceStartup + GlobalDeadlineSeconds;
            Application.runInBackground = true;
            Application.wantsToQuit += TraceQuitRequest;
            subscribedQuit = true;
            Debug.Log(Prefix + " BEGIN root=" + RootPath);
            if (FastRequested && (OfflineRequested || MultiRequested))
                Debug.Log(Prefix + " ACCELERATED neutral match wait; fixed 240 Hz steps; frame timings not real-time gameplay benchmarks");
            StartCoroutine(RunGuarded());
        }

        void Update()
        {
            if (!finished && Time.realtimeSinceStartup > deadline)
                Finish(false, "Global " + GlobalDeadlineSeconds + "-second watchdog expired during " + phase);
        }

        bool TraceQuitRequest()
        {
            if (!finished)
                Debug.LogError(Prefix + " UNEXPECTED_QUIT frame=" + Time.frameCount + " phase=" + phase +
                    " screen=" + (game ? ScreenName : "startup") + " focus=" + Application.isFocused +
                    " keyboard=" + (Keyboard.current?.deviceId.ToString() ?? "none") + " stack=" + Environment.StackTrace);
            // Never veto an operating-system/user shutdown. Record it as incomplete.
            return true;
        }

        void OnApplicationFocus(bool focused)
        {
            if (Requested && !finished)
                Debug.Log(Prefix + " FOCUS focused=" + focused + " frame=" + Time.frameCount + " phase=" + phase);
        }

        void OnApplicationQuit()
        {
            if (Requested && !finished)
                RecordTerminal(false, "Player quit before the regression driver completed");
        }

        // Explicit stack lets us report nested coroutine exceptions as a process failure.
        IEnumerator RunGuarded()
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(Scenario());
            while (stack.Count != 0 && !finished)
            {
                object current = null;
                bool advanced = false;
                Exception failure = null;
                try
                {
                    advanced = stack.Peek().MoveNext();
                    if (advanced) current = stack.Peek().Current;
                }
                catch (Exception ex) { failure = ex; }
                if (failure != null)
                {
                    Finish(false, failure.ToString());
                    yield break;
                }
                if (!advanced) { stack.Pop(); continue; }
                if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
            if (!finished) Finish(true, "All assertions passed");
        }

        IEnumerator Scenario()
        {
            float startup = Time.realtimeSinceStartup + 30;
            while (!game || Field<GameHud>(game, "_hud") == null)
            {
                game = FindAnyObjectByType<CombatGame>();
                if (Time.realtimeSinceStartup > startup) throw new InvalidOperationException("CombatGame did not initialize");
                yield return null;
            }
            hud = Field<GameHud>(game, "_hud");
            profile = Field<ProfileService>(game, "_profile");
            archive = Field<ReplayLibrary>(game, "_replayLibrary");
            input = Field<CombatInput>(game, "_input");
            catalog = Field<CombatCatalog>(game, "_catalog");

            // No UI action, synthetic key, profile mutation or preference deletion before this gate.
            Check(PathEquals(Field<string>(profile, "path"), ProfilePath), "isolated profile path");
            Check(PathEquals(Field<string>(archive, "directory"), ReplayPath), "isolated replay path");
            Check(Field<string>(input, "preferenceKey") == InputPreferenceKey, "isolated input preference key");
            isolated = true;
            normalInputExists = PlayerPrefs.HasKey(CombatInput.PreferenceKey);
            normalInputValue = PlayerPrefs.GetString(CombatInput.PreferenceKey, "");
            displayWidth = Screen.width; displayHeight = Screen.height;
            displayMode = Screen.fullScreenMode; graphicsQuality = QualitySettings.GetQualityLevel();
            LogHardware();
            CheckQuiet(!OutcomeRequested || (!OfflineRequested && !VisualRequested &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "--bcs-online-qa", StringComparison.OrdinalIgnoreCase))),
                "career outcome QA cannot run alongside another QA mode");
            CheckQuiet(!VisualRequested || (!OfflineRequested &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "--bcs-online-qa", StringComparison.OrdinalIgnoreCase))),
                "visual QA cannot run alongside another QA mode");
            CheckQuiet(!MultiRequested || (!OfflineRequested && !VisualRequested && !OutcomeRequested &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "--bcs-online-qa", StringComparison.OrdinalIgnoreCase))),
                "multi-bey QA cannot run alongside another QA mode");
            CheckQuiet(!LayoutRequested || (!OfflineRequested && !VisualRequested && !OutcomeRequested && !MultiRequested &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "--bcs-online-qa", StringComparison.OrdinalIgnoreCase))),
                "display layout QA cannot run alongside another QA mode");
            CheckQuiet(!DisplayStateRequested || (!OfflineRequested && !VisualRequested && !OutcomeRequested && !MultiRequested && !LayoutRequested &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "--bcs-online-qa", StringComparison.OrdinalIgnoreCase))),
                "display state QA cannot run alongside another QA mode");
            Check(!profile.IsReadOnly && profile.History.Length == 0 && archive.List().Length == 0, "fresh isolated state");
            Check(profile.Inventory.Length >= 7 && profile.Balance > 0, "starter inventory and balance");
            if (!VisualRequested && !OutcomeRequested && !LayoutRequested && !DisplayStateRequested)
            {
                phase = "isolated save migration";
                TestMigration();
            }
            // A simulated QA device has no native backend and must remain available
            // when the automated standalone loses foreground focus. Do not change
            // global InputSettings or production keyboard focus policy.
            InputSystem.RegisterLayout("{\"name\":\"" + QaKeyboardLayout +
                "\",\"extend\":\"Keyboard\",\"runInBackground\":\"enabled\"}");
            qaKeyboardRegistered = true;
            keyboard = (Keyboard)InputSystem.AddDevice(QaKeyboardLayout);
            // The opt-in unattended player owns its input devices. Native desktop
            // keyboard/mouse events must not accidentally abandon a live cup.
            inputIsolation = new QaInputIsolation(keyboard, device =>
                Debug.Log(Prefix + " INPUT isolated device=" + device.deviceId + " layout=" + device.layout));
            Check(inputIsolation.IsIsolated, "external input devices isolated for unattended QA");
            Check(keyboard.canRunInBackground, "QA keyboard layout supports background delivery");
            Debug.Log(Prefix + " INPUT configuration focus=" + Application.isFocused +
                " updateMode=" + InputSystem.settings.updateMode + " backgroundBehavior=" + InputSystem.settings.backgroundBehavior +
                " virtualDevice=" + keyboard.deviceId + " enabled=" + keyboard.enabled);
            yield return null;

            if (DisplayStateRequested)
            {
                yield return DisplayStateScenario();
                yield break;
            }
            if (LayoutRequested)
            {
                yield return DisplayLayoutScenario();
                yield break;
            }
            if (MultiRequested)
            {
                yield return MultiBeyScenario();
                yield break;
            }
            if (OutcomeRequested)
            {
                yield return CareerOutcomeScenario();
                yield break;
            }
            if (VisualRequested)
            {
                yield return VisualPrestigeScenario();
                yield break;
            }
            phase = "UI navigation";
            yield return ValidateNavigation();
            phase = "simulation laboratory";
            yield return ValidateLab();

            phase = "practice and replay";
            int balance = profile.Balance, xp = profile.Experience, history = profile.History.Length, ledger = profile.Transactions.Length;
            var originalStadium = Field<StadiumDefinition>(game, "_stadium");
            var practiceStadium = catalog.Stadiums.First(s => s != originalStadium);
            yield return Click("Practice");
            yield return Click("Select stadium");
            yield return Click("Preview arena: " + practiceStadium.DisplayName);
            Check(Field<StadiumDefinition>(game, "_stadium") == practiceStadium, "stadium selector changes actual selected arena");
            yield return ValidateModelPreview(practiceStadium.Model, "selected stadium");
            yield return PointerClickVisible("Confirm arena");
            Check(ScreenName == "Intro" && Field<StadiumDefinition>(game, "_stadium") == practiceStadium,
                "confirmed stadium retained in actual introduction");
            yield return Launch();
            CheckMatchArena(practiceStadium);
            yield return ValidateTacticalInput();
            yield return AwaitResult(MatchMode.Practice);
            yield return ValidateAnalytics();
            yield return ValidateResultInspection("11-results-inspect-100", 1f);
            Check(profile.Balance == balance && profile.Experience == xp && profile.History.Length == history &&
                profile.Transactions.Length == ledger, "practice grants no SUPI, XP, history or ledger entry");
            string practiceId = Field<string>(game, "_matchId");
            Check(archive.List().Any(r => r.Id == practiceId && r.Mode == MatchMode.Practice), "practice replay archived");
            Check(archive.TryLoad(practiceId, out var practiceReplay), "tactical practice replay reloads");
            Check(practiceReplay.Metadata.HasMeasuredReport && practiceReplay.Replay.HasCollisionTrack &&
                practiceReplay.Replay.TryGetMeasuredReport(out var practiceReport) &&
                JsonUtility.ToJson(practiceReport) == JsonUtility.ToJson(Field<BattleMatch>(game, "_match").Report),
                "saved practice report exactly preserves authoritative terminal measurements");
            var practiceFinal = Field<BattleMatch>(game, "_match").Simulation.A;
            var archivedFinal = practiceReplay.Replay[practiceReplay.Replay.Count - 1].A;
            Check(practiceFinal.ControlEnergySpent > 0 &&
                Mathf.Approximately(archivedFinal.ControlEnergySpent, practiceFinal.ControlEnergySpent) &&
                archivedFinal.LandingCount == practiceFinal.LandingCount &&
                Mathf.Approximately(archivedFinal.Height, practiceFinal.Height) &&
                archivedFinal.Grounded == practiceFinal.Grounded,
                "replay archive preserves actual tactical energy and vertical state");
            yield return Click("Replay");
            Check(ScreenName == "Replay", "immediate replay entered");
            yield return Click("Replay pause");
            Check(Field<bool>(game, "_replayPaused"), "replay pause through HUD");
            yield return Click("Replay faster");
            Check(Mathf.Approximately(Field<float>(game, "_replaySpeed"), 2f), "replay faster through HUD");
            yield return Click("Replay slower");
            Check(Mathf.Approximately(Field<float>(game, "_replaySpeed"), 1f), "replay slower through HUD");
            yield return Click("Replay restart");
            Check(Field<float>(game, "_replayTime") < .2f, "replay restart through HUD");
            yield return Click("Replay resume");
            Check(!Field<bool>(game, "_replayPaused"), "replay resume through HUD");
            yield return KeyPress(input.GetKey(CombatAction.Pause));
            Check(Field<bool>(game, "_replayPaused"), "replay pause via keyboard binding");
            yield return KeyPress(input.GetKey(CombatAction.SpeedUp));
            Check(Field<float>(game, "_replaySpeed") > 1, "replay speed via keyboard binding");
            for (int i = 0; i < 3; i++) yield return KeyPress(input.GetKey(CombatAction.SpeedUp));
            Check(Mathf.Approximately(Field<float>(game, "_replaySpeed"), 4), "replay speed upper clamp");
            for (int i = 0; i < 5; i++) yield return KeyPress(input.GetKey(CombatAction.SpeedDown));
            Check(Mathf.Approximately(Field<float>(game, "_replaySpeed"), .25f), "replay speed lower clamp");
            yield return KeyPress(input.GetKey(CombatAction.Restart));
            Check(Field<float>(game, "_replayTime") < .2f, "paused replay restarted");
            yield return ValidateReplayInspection(false);
            yield return KeyPress(input.GetKey(CombatAction.Return));
            Check(ScreenName == "Results", "replay returns to results");
            phase = "practice rematch";
            var priorMatch = Field<BattleMatch>(game, "_match");
            var priorParts = Field<TopPart[]>(game, "_selected").ToArray();
            var priorDirection = Field<SpinDirection>(game, "_direction");
            Check(archive.TryLoad(practiceId, out var firstPractice) &&
                firstPractice.Metadata.StadiumId == practiceStadium.Id, "selected stadium persisted in first practice archive");
            yield return Click("Rematch");
            Check(ScreenName == "Intro" && Field<MatchMode>(game, "_mode") == MatchMode.Practice &&
                Field<StadiumDefinition>(game, "_stadium") == practiceStadium &&
                Field<TopPart[]>(game, "_selected").SequenceEqual(priorParts) &&
                Field<SpinDirection>(game, "_direction") == priorDirection, "practice rematch retains mode, arena and loadout");
            yield return Launch();
            CheckMatchArena(practiceStadium);
            Check(Field<BattleMatch>(game, "_match") != priorMatch &&
                Field<string>(game, "_matchId") != practiceId, "rematch creates fresh real match and unique ID");
            yield return AwaitResult(MatchMode.Practice);
            yield return ValidateAnalytics();
            string rematchId = Field<string>(game, "_matchId");
            Check(archive.TryLoad(rematchId, out var rematch) && rematch.Metadata.StadiumId == practiceStadium.Id &&
                rematch.Metadata.Mode == MatchMode.Practice && archive.List().Any(r => r.Id == practiceId),
                "completed rematch has independent replay and selected stadium");
            Check(profile.Balance == balance && profile.Experience == xp && profile.History.Length == history &&
                profile.Transactions.Length == ledger, "completed practice rematch has no progression side effects");
            yield return CheckResultConfigure(MatchMode.Practice, practiceStadium);
            yield return Click("Main menu");
            Check(ScreenName == "Menu", "practice rematch returns to main menu");
            yield return Click("Practice");
            yield return Click("Select stadium");
            yield return Click("Preview arena: " + originalStadium.DisplayName);
            yield return Click("Back to configuration");
            Check(Field<StadiumDefinition>(game, "_stadium") == originalStadium, "original stadium restored for existing AI strategy");
            yield return Click("Main menu");

            phase = "shop and equipment";
            var part = catalog.Parts.Where(p => p && p.Price > 0 && p.Price <= profile.Balance &&
                p.RequiredLevel <= profile.Level && !profile.Owns(p.Id)).OrderBy(p => p.Price).FirstOrDefault();
            Check(part != null, "affordable locked catalog part exists");
            balance = profile.Balance;
            yield return Click("Shop");
            yield return Click("Inspect: " + part.DisplayName);
            yield return Click("Confirm purchase");
            Check(profile.Owns(part.Id) && profile.Balance == balance - part.Price, "shop purchase debits exact catalog price");
            var purchase = profile.Transactions.Last();
            Check(purchase.Amount == -part.Price && purchase.PreviousBalance == balance &&
                purchase.NewBalance == profile.Balance && purchase.Reason == part.Id, "purchase ledger reconciles");
            Check(!HasButton("Inspect: " + part.DisplayName), "purchased part removed from shop");
            yield return ValidateBlockedShop();
            yield return Click("Inventory");
            yield return Click("Configure");
            yield return ValidateSelectors();
            string cycle = part.Kind == PartKind.Blade ? "Next blade" : part.Kind == PartKind.Ratchet ? "Next ratchet" : "Next tip";
            int slot = (int)part.Kind;
            for (int i = 0; i < catalog.Parts.Length && Field<TopPart[]>(game, "_selected")[slot].Id != part.Id; i++)
                yield return Click(cycle);
            Check(Field<TopPart[]>(game, "_selected")[slot].Id == part.Id, "owned purchased part selectable");
            yield return Click("Toggle spin direction");
            yield return Click("Save configuration");
            Check(profile.Equipped[slot] == part.Id && profile.EquippedDirection == Field<SpinDirection>(game, "_direction"),
                "configuration saved through UI");
            yield return Click("Main menu");

            phase = "settings and input";
            yield return Click("Settings");
            bool shake = profile.Settings.CameraShake;
            yield return Click("Toggle camera shake");
            Check(profile.Settings.CameraShake != shake, "camera shake setting changed");
            float volume = profile.Settings.MasterVolume;
            yield return Click(volume > .5f ? "Volume -" : "Volume +");
            Check(Mathf.Abs(profile.Settings.MasterVolume - volume) > .05f, "volume changed");
            float music = profile.Settings.MusicVolume, effects = profile.Settings.EffectsVolume;
            yield return Click(music > .5f ? "Music -" : "Music +");
            yield return Click(effects > .5f ? "SFX -" : "SFX +");
            Check(Mathf.Abs(profile.Settings.MusicVolume - music) > .05f &&
                Mathf.Abs(profile.Settings.EffectsVolume - effects) > .05f, "music and effects volumes changed");
            var difficulty = profile.Settings.Difficulty;
            yield return Click("Change difficulty");
            Check(profile.Settings.Difficulty != difficulty, "difficulty changed");
            yield return Click("Accessibility");
            for (int i = 0; i < 7 && HasButton("HUD scale +"); i++) yield return Click("HUD scale +");
            Check(Mathf.Approximately(profile.Settings.HudScale, 1.25f) &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), 1.25f), "HUD scale upper clamp and live application");
            CheckDisabledAction("HUD scale +", "Maximum 125%.");
            bool contrast = profile.Settings.HighContrast, motion = profile.Settings.ReducedMotion;
            yield return Click("Toggle high contrast");
            Check(profile.Settings.HighContrast != contrast && Field<bool>(hud, "highContrast") == profile.Settings.HighContrast,
                "high contrast persisted and applied");
            Check(profile.Settings.HighContrast, "fresh profile high contrast enabled for screenshot");
            yield return Capture("04-high-contrast-125");
            yield return Click("Main menu");
            yield return Click("Play");
            CheckVisibleAction("Start battle");
            CheckVisibleAction("Select stadium");
            yield return Capture("05-setup-high-contrast");
            yield return Click("Main menu");
            yield return Click("Simulation lab");
            CheckVisibleAction("Run lab");
            CheckVisibleAction("Inspect initial pose");
            yield return ValidateLabNavigation("14-lab-launch-inputs-125", 1.25f);
            yield return Capture("08-lab-setup-125", true);
            yield return Click("Inspect initial pose");
            Check(Field<bool>(game, "_labPaused"), "125% lab inspection starts paused");
            yield return Capture("09-lab-inspect-125", true);
            yield return Click("Lab setup");
            yield return Click("Main menu");
            yield return Click("Settings");
            yield return Click("Accessibility");
            for (int i = 0; i < 7 && HasButton("HUD scale -"); i++) yield return Click("HUD scale -");
            Check(Mathf.Approximately(profile.Settings.HudScale, 1f) &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), 1f), "HUD scale lower clamp and live application");
            CheckDisabledAction("HUD scale -", "Minimum 100%.");
            yield return Click("HUD scale +");
            yield return Click("Toggle reduced motion");
            Check(profile.Settings.ReducedMotion != motion &&
                Field<ArenaPresentation>(game, "_arena").ReducedMotion == profile.Settings.ReducedMotion,
                "reduced motion persisted and applied");
            yield return Click("Settings");
            yield return Click("Keyboard controls");
            yield return Click("Rebind: Launch");
            yield return null;
            yield return null;
            yield return KeyPress(Key.L);
            Check(input.GetKey(CombatAction.Launch) == Key.L, "launch rebound through capture UI");
            Check(new CombatInput(InputPreferenceKey).GetKey(CombatAction.Launch) == Key.L, "binding persisted");
            CheckFocusedAction("Rebind: Launch");
            yield return Click("Rebind: BattleRight");
            yield return null;
            yield return null;
            yield return KeyPress(Key.K);
            Check(input.GetKey(CombatAction.BattleRight) == Key.K &&
                new CombatInput(InputPreferenceKey).GetKey(CombatAction.BattleRight) == Key.K,
                "tactical binding changed through capture UI and persisted");
            CheckFocusedAction("Rebind: BattleRight");
            CheckNormalSettings();
            yield return Click("Main menu");

            foreach (Difficulty target in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                phase = "single player AI " + target;
                history = profile.History.Length; balance = profile.Balance; xp = profile.Experience;
                var beforeAi = profile.ChallengeProgress;
                yield return Click("Play");
                if (target == Difficulty.Easy)
                {
                    Check(Field<int>(game, "_normalCompetitorCount") == 4, "fresh Normal defaults to four competitors");
                    for (int i = 0; i < 7; i++)
                    {
                        int count = 2 + (i + 2) % 7;
                        Check(HasButton("Competitors: " + count), "Normal selector supports count " + count);
                        yield return Click("Competitors: " + count);
                    }
                }
                int desiredCount = target == Difficulty.Easy ? 2 : target == Difficulty.Normal ? 4 : 8;
                for (int i = 0; i < 7 && Field<int>(game, "_normalCompetitorCount") != desiredCount; i++)
                    yield return Click("Competitors: " + Field<int>(game, "_normalCompetitorCount"));
                Check(Field<int>(game, "_normalCompetitorCount") == desiredCount, "selected Normal competitors " + desiredCount);
                if (target == Difficulty.Easy && profile.Settings.ReducedMotion)
                    yield return ValidateReducedMotionPreview();
                for (int i = 0; i < 3 && profile.Settings.Difficulty != target; i++)
                    yield return Click("Change difficulty");
                Check(profile.Settings.Difficulty == target && Field<Difficulty>(game, "_difficulty") == target,
                    "AI difficulty selected through configuration: " + target);
                yield return Click("Select stadium");
                yield return Click("Confirm arena");
                Check(Field<string>(hud, "currentBody").Contains(desiredCount + " competitors • " + target),
                    "intro displays selected AI difficulty: " + target);
                if (target == Difficulty.Easy)
                {
                    yield return Click("Main menu");
                    yield return Click("Play");
                    yield return PointerClickVisible("Start battle");
                    Check(ScreenName == "Launch" && Field<MatchMode>(game, "_mode") == MatchMode.SinglePlayer,
                        "visible Start battle shortcut opens real single-player launch");
                }
                yield return Launch();
                if (target == Difficulty.Easy) yield return ValidateTacticalInput();
                yield return AwaitResult(MatchMode.SinglePlayer, target);
                var aiMatch = Field<BattleMatch>(game, "_match");
                Check(aiMatch.Simulation.Count == desiredCount && aiMatch.Report.Count == desiredCount,
                    "Normal actual simulation and report have " + desiredCount + " competitors");
                if (aiMatch.Winner >= 0)
                {
                    Check(profile.History.Length == history + 1 && profile.Balance > balance && profile.Experience > xp,
                        "completed AI match earned offline progression: " + target);
                    Check(profile.History.Last().MatchId == Field<string>(game, "_matchId"), "AI result recorded with correct ID");
                }
                else Check(profile.History.Length == history && profile.Balance == balance, "AI draw follows no-reward policy: " + target);
                CheckScenarioProgress(beforeAi, aiMatch, Field<LaunchSignature>(game, "_launch").Quality,
                    Field<StadiumDefinition>(game, "_stadium").Id);
                yield return ValidateAnalytics();
                if (target == Difficulty.Hard)
                    yield return CheckResultConfigure(MatchMode.SinglePlayer, Field<StadiumDefinition>(game, "_stadium"));
                yield return Click("Main menu");
            }

            phase = "cosmetic shop and inventory";
            yield return ValidateCosmetics();

            phase = "career tournament";
            yield return Click("Career");
            yield return Click("Tournaments");
            var cups = profile.TournamentDefinitions;
            Check(cups.Length >= 5 && cups.Select(c => c.Id).Distinct().Count() == cups.Length, "expanded unique tournament catalog");
            foreach (var definition in cups)
                Check(HasButton("Enter cup: " + definition.Name) == (definition.MinimumTier <= profile.CareerTier),
                    "tournament tier eligibility: " + definition.Id);
            yield return ValidateChampionship(cups.Single(c => c.Id == "rookie_cup"));
            string runId = profile.ActiveTournament.RunId;
            yield return Click("Main menu");
            yield return Click("Career");
            yield return Click("Challenges");
            Check(profile.ChallengeProgress.Length >= 32 &&
                profile.ChallengeProgress.Count(c => c.Metric == ChallengeMetric.ReportObjective) >= 10,
                "expanded challenge catalog");
            CheckTitleProgress(1, 1);
            Check(profile.ChallengeProgress.Any(c => c.Id == "cup_champion" && c.Complete), "earned championship challenge available");
            foreach (var challenge in profile.ChallengeProgress)
                Check(HasButton("Claim: " + challenge.Name) == (challenge.Complete && !challenge.Claimed), "challenge claim eligibility: " + challenge.Id);
            foreach (var challenge in profile.ChallengeProgress.Where(c => c.Complete && !c.Claimed))
            {
                balance = profile.Balance;
                yield return Click("Claim: " + challenge.Name);
                Check(profile.ChallengeProgress.Single(c => c.Id == challenge.Id).Claimed &&
                    profile.Balance == balance + challenge.RewardCoins, "challenge claimed once: " + challenge.Id);
                Check(!HasButton("Claim: " + challenge.Name), "claimed challenge removed from available actions");
            }
            yield return Click("Main menu");
            phase = "post-championship fifth-pass cosmetics";
            yield return ValidateNewCosmetics();
            phase = "ordinary career match";
            yield return ValidateOrdinaryCareer();
            yield return Click("Statistics");
            yield return Click("Achievements");
            yield return CaptureCareer("achievements");
            yield return Click("Statistics");
            yield return Click("Transaction history");
            yield return Click("Main menu");

            phase = "saved replay and persisted profile";
            var diskArchive = new ReplayLibrary(ReplayPath, catalog);
            Check(diskArchive.List().Any(r => r.Id == practiceId), "archive survives new library instance");
            yield return Click("Replays");
            string savedAction = FindAction("Saved replay: ");
            yield return Click(savedAction);
            string selected = Field<string>(game, "_selectedReplayId");
            Check(archive.TryLoad(selected, out var selectedReplay) && selectedReplay.Replay.TryGetMeasuredReport(out _) &&
                Field<string>(hud, "currentBody").Contains("Measured full-match report:") &&
                Field<string>(hud, "currentBody").Contains(selectedReplay.Replay.ExplainFinish()),
                "saved replay details expose measured report and factual outcome");
            int replayCount = archive.List().Length;
            yield return Click("Play saved replay");
            Check(ScreenName == "Replay", "saved replay playback entered");
            yield return Click("Replay pause");
            Check(Field<bool>(game, "_replayPaused"), "archive playback pause through HUD");
            yield return ValidateReplayInspection(true);
            yield return Click("Return to archive");
            Check(ScreenName == "ReplayLibrary", "saved replay returns to archive");
            string selectedAction = Field<Dictionary<string,string>>(game, "_replayActions").Single(kv => kv.Value == selected).Key;
            yield return Click(selectedAction);
            yield return Click("Delete saved replay");
            yield return Click("Confirm replay deletion");
            Check(archive.List().Length == replayCount - 1 && !archive.List().Any(r => r.Id == selected), "archive deletion persisted");
            var disk = new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly && disk.Balance == profile.Balance && disk.Experience == profile.Experience &&
                disk.Inventory.SequenceEqual(profile.Inventory) && disk.Equipped.SequenceEqual(profile.Equipped) &&
                disk.EquippedDirection == profile.EquippedDirection && disk.Achievements.SequenceEqual(profile.Achievements) &&
                disk.Transactions.Length == profile.Transactions.Length && disk.Settings.CameraShake == profile.Settings.CameraShake &&
                Mathf.Approximately(disk.Settings.MasterVolume, profile.Settings.MasterVolume) &&
                Mathf.Approximately(disk.Settings.MusicVolume, profile.Settings.MusicVolume) &&
                Mathf.Approximately(disk.Settings.EffectsVolume, profile.Settings.EffectsVolume) &&
                Mathf.Approximately(disk.Settings.HudScale, profile.Settings.HudScale) &&
                disk.Settings.HighContrast == profile.Settings.HighContrast && disk.Settings.ReducedMotion == profile.Settings.ReducedMotion &&
                disk.Settings.Difficulty == profile.Settings.Difficulty &&
                disk.ActiveTournament.RunId == runId && disk.ActiveTournament.Status == profile.ActiveTournament.Status,
                "profile reload preserves economy, equipment, achievements, settings and tournament");
            var transactions = disk.Transactions;
            Check(transactions.Length > 0 && transactions.Last().NewBalance == disk.Balance &&
                transactions.Select(t => t.Id).Distinct().Count() == transactions.Length &&
                transactions.All(t => (long)t.PreviousBalance + t.Amount == t.NewBalance) &&
                Enumerable.Range(1, transactions.Length - 1).All(i => transactions[i-1].NewBalance == transactions[i].PreviousBalance),
                "ledger chain and unique transaction IDs reconcile");
            CheckNormalSettings();
            yield return VerifyScreenshots();
            for (int presetIndex = 0; presetIndex < LabPreset.SlotCount; presetIndex++)
                Check(SamePreset(profile.GetLabPreset(presetIndex, catalog), disk.GetLabPreset(presetIndex, catalog)),
                    "lab preset survives original complete competitive flow: " + presetIndex);
            yield return Click("Main menu");
            yield return ValidateHigherChampionships();
            Check(sixthScreenshots.Count == 5, "all five sixth-pass visual checkpoints requested");
            yield return VerifyScreenshotFiles(sixthScreenshots);
            yield return ValidateRepeatRookie();
            Check(seventhScreenshots.Count == 7, "all seven seventh-pass visual checkpoints requested");
            yield return VerifyScreenshotFiles(seventhScreenshots);
            CheckNormalSettings();
            yield return ValidateEighthPass();
            Check(eighthScreenshots.Count == 8, "all eight eighth-pass visual checkpoints requested");
            yield return VerifyScreenshotFiles(eighthScreenshots);
            Check(careerScreenshots.Count >= 4, "tenth-pass Career-specific screenshot checkpoints captured");
            yield return VerifyScreenshotFiles(careerScreenshots);
            CheckNormalSettings();
        }

        // Focused release gate: same catalog loadout, arena, Normal difficulty
        // and quality preset across 2/4/8 real UI-started matches. No time-scale
        // changes, injected match state, or detached outcome substitution.
        IEnumerator MultiBeyScenario()
        {
            var args=Environment.GetCommandLineArgs();
            int wi=Array.FindIndex(args,a=>a.Equals("-screen-width",StringComparison.OrdinalIgnoreCase));
            int hi=Array.FindIndex(args,a=>a.Equals("-screen-height",StringComparison.OrdinalIgnoreCase));
            CheckQuiet(wi>=0&&wi+1<args.Length&&hi>=0&&hi+1<args.Length,"multi-bey QA requires explicit resolution");
            int requestedWidth=int.Parse(args[wi+1]),requestedHeight=int.Parse(args[hi+1]);
            float resolutionDeadline=Time.realtimeSinceStartup+5f;
            while((Screen.width!=requestedWidth||Screen.height!=requestedHeight)&&Time.realtimeSinceStartup<resolutionDeadline)yield return null;
            Check(Screen.width==requestedWidth&&Screen.height==requestedHeight,"actual multi-bey resolution "+Screen.width+"x"+Screen.height);
            displayWidth=Screen.width;displayHeight=Screen.height;displayMode=Screen.fullScreenMode;
            yield return ValidateNavigation();
            phase="indexed Normal setup";
            var stadium=Field<StadiumDefinition>(game,"_stadium");
            var loadout=Field<TopPart[]>(game,"_selected").Select(p=>p.Id).ToArray();
            var direction=Field<SpinDirection>(game,"_direction");
            yield return Click("Play");
            Check(Field<int>(game,"_normalCompetitorCount")==4,"Normal defaults to four");
            for(int n=0;n<7;n++)
            {
                int count=2+(n+2)%7;
                Check(HasButton("Competitors: "+count),"selector exposes "+count);
                yield return Click("Competitors: "+count);
            }
            yield return Click("Main menu");
            foreach(int count in new[]{2,4,8})
            {
                phase="indexed Normal "+count;
                yield return Click("Play");
                for(int i=0;i<3&&profile.Settings.Difficulty!=Difficulty.Normal;i++)yield return Click("Change difficulty");
                for(int i=0;i<7&&Field<int>(game,"_normalCompetitorCount")!=count;i++)
                    yield return Click("Competitors: "+Field<int>(game,"_normalCompetitorCount"));
                Check(Field<int>(game,"_normalCompetitorCount")==count&&profile.Settings.Difficulty==Difficulty.Normal,"fixed Normal count/difficulty");
                Check(Field<TopPart[]>(game,"_selected").Select(p=>p.Id).SequenceEqual(loadout)&&Field<SpinDirection>(game,"_direction")==direction,"same local loadout and direction");
                Check(Field<StadiumDefinition>(game,"_stadium")==stadium,"same arena");
                int history=profile.History.Length;
                yield return Click("Start battle");
                if(count==8)yield return Capture("normal-8-launch");
                yield return Launch(true);
                var match=Field<BattleMatch>(game,"_match");
                var arena=Field<ArenaPresentation>(game,"_arena");
                Check(match.Count==count&&arena.VisualCount==count,"actual indexed physics and assembled visuals "+count);
                for(int i=0;i<count;i++)Check(match.Replay[0].GetState(i).Rpm>=6000&&match.Replay[0].GetState(i).Rpm<=8000,"launch RPM in configured band slot "+i);
                while(!match.Finished&&match.Simulation.Elapsed<10f)yield return null;
                var meter=Field<FramePerformanceMeter>(game,"_framePerformance");
                Check(meter.Count>0&&meter.MeanMs>0&&meter.Percentile(.95f)>0,"measured early live frames");
                Debug.Log(Prefix+" PERF "+FormattableString.Invariant($"count={count} elapsed={match.Simulation.Elapsed:F3} alive={match.RemainingCount} frames={meter.Count} fps={meter.MeanFps:F2} meanMs={meter.MeanMs:F3} p95Ms={meter.Percentile(.95f):F3} width={Screen.width} height={Screen.height}"));
                if(!match.Finished)
                {
                    yield return Capture("normal-"+count+"-live");
                    yield return KeyPress(Key.F3);
                    Check(Field<bool>(game,"_debug"),"live telemetry toggled");
                    yield return Capture("normal-"+count+"-telemetry");
                    yield return KeyPress(Key.F3);
                    Check(!Field<bool>(game,"_debug"),"F3 telemetry restored");
                    yield return Click("Toggle follow camera");
                    Check(arena.FollowLocal,"follow-local enabled");
                    yield return Capture("normal-"+count+"-follow");
                    yield return Click("Toggle follow camera");
                    Check(!arena.FollowLocal,"group camera restored");
                }
                while(!match.Finished&&match.Simulation.Elapsed<30f)yield return null;
                Debug.Log(Prefix+" PERF30 "+FormattableString.Invariant($"count={count} elapsed={match.Simulation.Elapsed:F3} alive={match.RemainingCount} frames={meter.Count} fps={meter.MeanFps:F2} meanMs={meter.MeanMs:F3} p95Ms={meter.Percentile(.95f):F3} width={Screen.width} height={Screen.height}"));
                yield return AwaitResult(MatchMode.SinglePlayer,Difficulty.Normal);
                string id=Field<string>(game,"_matchId");
                Check(archive.TryLoad(id,out var saved)&&saved.Metadata.CompetitorCount==count&&saved.Replay.CompetitorCount==count,"indexed replay archive reload");
                Check(saved.Replay.TryGetMeasuredReport(out var recorded)&&recorded.Equals(match.Report),"indexed measured replay report roundtrip");
                if(match.Winner>=0)
                {
                    var row=profile.History.Last();
                    Check(profile.History.Length==history+1&&row.MatchId==id&&row.CompetitorCount==count&&row.Placement==match.GetPlacement(0)&&row.Knockouts==match.GetKnockouts(0),"measured Normal placement and KO persisted");
                }
                else Check(profile.History.Length==history,"draw no reward history");
                yield return Capture("normal-"+count+"-result");
                yield return ValidateAnalytics();
                yield return Click("Replay");
                Check(ScreenName=="Replay"&&arena.VisualCount==count&&Field<TopState[]>(game,"_replayStates").Length==count,"replay shows all indexed visuals");
                yield return Click("Replay pause");
                yield return Click("Replay next 5s");
                Check(Field<float>(game,"_replayTime")>0&&Field<bool>(game,"_replayPaused"),"indexed replay seeks and remains paused");
                yield return Capture("normal-"+count+"-replay");
                yield return Click("Return to results");
                int balanceAfter=profile.Balance, historyAfter=profile.History.Length, ledgerAfter=profile.Transactions.Length;
                int archivesAfter=archive.List().Length;
                Check(HasButton("Rematch"),"Normal rematch remains available at "+count);
                yield return Click("Next arena");
                Check(ScreenName=="Stadium","next arena opens the venue selector");
                var nextStadium=catalog.Stadiums.First(s=>s!=stadium);
                yield return Click("Preview arena: "+nextStadium.DisplayName);
                yield return Click("Confirm arena");
                Check(ScreenName=="Intro"&&Field<StadiumDefinition>(game,"_stadium")==nextStadium&&arena.VisualCount==count,
                    "next arena builds the selected venue at "+count);
                Check(Field<int>(game,"_normalCompetitorCount")==count&&profile.Settings.Difficulty==Difficulty.Normal&&
                    Field<TopPart[]>(game,"_selected").Select(p=>p.Id).SequenceEqual(loadout)&&Field<SpinDirection>(game,"_direction")==direction,
                    "next arena retains count, difficulty and local loadout");
                Check(profile.Balance==balanceAfter&&profile.History.Length==historyAfter&&profile.Transactions.Length==ledgerAfter&&archive.List().Length==archivesAfter,
                    "next arena does not repeat reward or archive");
                if(count==4)
                {
                    yield return Launch(true);
                    var nextMatch=Field<BattleMatch>(game,"_match");
                    Check(nextMatch!=match&&nextMatch.Count==count&&Field<string>(game,"_matchId")!=id,"next arena creates a fresh indexed match");
                    CheckMatchArena(nextStadium);
                    yield return AwaitResult(MatchMode.SinglePlayer,Difficulty.Normal);
                    int rematchHistory=profile.History.Length,rematchLedger=profile.Transactions.Length,rematchBalance=profile.Balance;
                    string previousId=Field<string>(game,"_matchId");
                    yield return Click("Rematch");
                    Check(ScreenName=="Intro"&&arena.VisualCount==count&&Field<StadiumDefinition>(game,"_stadium")==nextStadium,"rematch retains indexed roster and actual selected venue");
                    Check(profile.History.Length==rematchHistory&&profile.Transactions.Length==rematchLedger&&profile.Balance==rematchBalance,"rematch intro never repeats result rewards");
                    yield return Launch(true);
                    var rematch=Field<BattleMatch>(game,"_match");
                    Check(rematch!=nextMatch&&rematch.Count==count&&Field<string>(game,"_matchId")!=previousId,"rematch creates new match identity and roster");
                    CheckMatchArena(nextStadium);
                    yield return AwaitResult(MatchMode.SinglePlayer,Difficulty.Normal);
                    Check(archive.TryLoad(Field<string>(game,"_matchId"),out var rematchReplay)&&rematchReplay.Metadata.CompetitorCount==count,"rematch independently archived");
                    yield return Click("Next arena");
                }
                else
                    yield return Click("Select another stadium");
                yield return Click("Preview arena: "+stadium.DisplayName);
                yield return Click("Main menu");
            }
            phase="indexed Career";
            yield return Click("Career");
            yield return Click("Start career match");
            int careerHistory=profile.History.Length;
            yield return Click("Start battle");
            yield return Launch(true);
            var career=Field<BattleMatch>(game,"_match");
            Check(career.Count>=4&&career.Count<=8,"actual Career roster at least four");
            yield return Capture("career-live");
            yield return AwaitResult(MatchMode.Career);
            string careerId=Field<string>(game,"_matchId");
            Check(archive.TryLoad(careerId,out var careerReplay)&&careerReplay.Metadata.CompetitorCount==career.Count,"Career indexed archive reload");
            if(career.Winner>=0)
            {
                var row=profile.History.Last();
                Check(profile.History.Length==careerHistory+1&&row.MatchId==careerId&&row.Mode==MatchMode.Career&&row.CompetitorCount==career.Count&&row.Placement==career.GetPlacement(0)&&row.Knockouts==career.GetKnockouts(0),"Career measured placement reward committed");
            }
            else Check(profile.History.Length==careerHistory,"Career draw no reward history");
            yield return Capture("career-result");
            yield return ValidateAnalytics();
            phase="indexed accessibility";
            yield return Click("Main menu");
            yield return Click("Settings");
            yield return Click("Accessibility");
            for(int i=0;i<7&&profile.Settings.HudScale<1.249f;i++)yield return Click("HUD scale +");
            if(!profile.Settings.HighContrast)yield return Click("Toggle high contrast");
            if(!profile.Settings.ReducedMotion)yield return Click("Toggle reduced motion");
            Check(profile.Settings.HighContrast&&profile.Settings.ReducedMotion&&Mathf.Approximately(profile.Settings.HudScale,1.25f),"indexed accessibility settings persist");
            yield return Capture("accessibility-125");
            yield return Click("Main menu");
            yield return Click("Play");
            for(int i=0;i<7&&Field<int>(game,"_normalCompetitorCount")!=8;i++)yield return Click("Competitors: "+Field<int>(game,"_normalCompetitorCount"));
            CheckVisibleAction("Start battle");
            CheckVisibleAction("Select stadium");
            yield return Capture("normal-8-accessible-setup");
            yield return Click("Start battle");
            yield return Launch(true);
            var accessible=Field<BattleMatch>(game,"_match");
            var accessibleArena=Field<ArenaPresentation>(game,"_arena");
            Check(accessible.Count==8&&accessibleArena.ReducedMotion&&Field<bool>(hud,"highContrast")&&Mathf.Approximately(Field<float>(hud,"hudScale"),1.25f),"actual eight-top battle applies high contrast, 125% and reduced motion");
            yield return KeyPress(Key.F3);
            Check(Field<bool>(game,"_debug"),"F3 operates with scaled accessible roster");
            while(!accessible.Finished&&accessible.Simulation.Elapsed<10f)yield return null;
            Check(!accessible.Finished,"eight-top accessibility capture remains a live battle");
            yield return Capture("normal-8-accessible-telemetry");
            yield return KeyPress(Key.F3);
            yield return AwaitResult(MatchMode.SinglePlayer,Difficulty.Normal);
            yield return Capture("normal-8-accessible-result");
            Check(Field<BattleMatch>(game,"_match")==accessible&&accessible.Finished&&accessible.Count==8&&
                accessibleArena.ReducedMotion&&Field<bool>(hud,"highContrast")&&
                Mathf.Approximately(Field<float>(hud,"hudScale"),1.25f),
                "completed actual eight-top accessible result ready for inspection");
            yield return ValidateResultInspection("normal-8-accessible-inspect",1.25f,
                "normal-8-accessible-restored",seventh:false);
            var disk=new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly&&disk.History.Length==profile.History.Length&&disk.Balance==profile.Balance&&disk.Experience==profile.Experience,"indexed progression reload");
            Check(disk.Transactions.Select(t=>t.Id).Distinct().Count()==disk.Transactions.Length,"unique ledger transactions");
            yield return VerifyScreenshotFiles(screenshots);
            CheckNormalSettings();
        }

        void CheckNormalSettings()
        {
            Check(PlayerPrefs.HasKey(CombatInput.PreferenceKey) == normalInputExists &&
                PlayerPrefs.GetString(CombatInput.PreferenceKey, "") == normalInputValue,
                "normal keyboard preference untouched");
            Check(Screen.width == displayWidth && Screen.height == displayHeight &&
                Screen.fullScreenMode == displayMode && QualitySettings.GetQualityLevel() == graphicsQuality,
                "display and quality unchanged");
        }

        [Serializable]
        sealed class MigrationEnvelope
        {
            public int Version;
            public string Payload, Checksum;
        }

        static void WriteFixture(string path, int version, string payload)
        {
            string checksum;
            using (var sha = SHA256.Create())
                checksum = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "");
            File.WriteAllText(path, JsonUtility.ToJson(new MigrationEnvelope
            { Version = version, Payload = payload, Checksum = checksum }), new UTF8Encoding(false));
        }

        void TestMigration()
        {
            // Standalone legacy fixtures are independent of current serialization field initializers.
            string directory = Path.Combine(RootPath, "MigrationFixtures");
            Directory.CreateDirectory(directory);
            const string common = "\"Revision\":5,\"Balance\":345,\"Experience\":75,\"Wins\":1,\"Losses\":0," +
                "\"CareerWins\":0,\"CareerLosses\":0,\"StarterItemsGranted\":true," +
                "\"Owned\":[\"blade_ember\",\"blade_aegis\",\"blade_zephyr\",\"ratchet_standard\",\"tip_flat\",\"tip_ball\",\"tip_needle\"]," +
                "\"ProcessedMatches\":[\"legacy-match\"],\"History\":[{\"MatchId\":\"legacy-match\"," +
                "\"CompletedUtc\":\"2026-01-01T00:00:00.0000000Z\",\"Mode\":1,\"Win\":true,\"Burst\":false,\"Quality\":0.98,\"Coins\":90,\"Experience\":75}]," +
                "\"Settings\":{\"MasterVolume\":0.65,\"MusicVolume\":0.4,\"EffectsVolume\":0.8,\"Difficulty\":1,\"CameraShake\":false}";
            const string v2Fields = ",\"Achievements\":[\"First victory\",\"Perfect launch\"]," +
                "\"Transactions\":[{\"Id\":\"legacy-opening\",\"Type\":\"Opening balance\",\"Reason\":\"Legacy\"," +
                "\"TimestampUtc\":\"2026-01-01T00:00:00.0000000Z\",\"Amount\":345,\"PreviousBalance\":0,\"NewBalance\":345}]," +
                "\"Equipped\":[\"blade_aegis\",\"ratchet_standard\",\"tip_ball\"],\"EquippedDirection\":-1";
            foreach (int version in new[] { 1, 2, 3 })
            {
                string path = Path.Combine(directory, "v" + version + ".json");
                string extra = version == 1 ? "" : v2Fields;
                if (version == 3) extra += ",\"PerfectLaunches\":1,\"Tournament\":{},\"ClaimedChallenges\":[],\"EquippedCosmetic\":\"\"";
                WriteFixture(path, version, "{\"Version\":" + version + "," + common + extra + "}");
                var migrated = new ProfileService(path);
                Check(!migrated.IsReadOnly && migrated.Balance == 345 && migrated.Experience == 75 &&
                    migrated.Wins == 1 && migrated.History.Single().MatchId == "legacy-match" &&
                    migrated.Inventory.Length == 7, "v" + version + " legacy profile loads with original progression");
                Check(migrated.Transactions.Length == 1 && migrated.Transactions[0].NewBalance == 345 &&
                    migrated.Transactions[0].PreviousBalance == 0, "v" + version + " ledger reconciles");
                Check(Mathf.Approximately(migrated.Settings.HudScale, 1f) &&
                    !migrated.Settings.HighContrast && !migrated.Settings.ReducedMotion &&
                    Mathf.Approximately(migrated.Settings.MasterVolume, .65f) && !migrated.Settings.CameraShake,
                    "v" + version + " accessibility defaults preserve prior settings");
                Check(migrated.Equipped[0] == (version == 1 ? "blade_ember" : "blade_aegis") &&
                    migrated.EquippedDirection == (version == 1 ? SpinDirection.Right : SpinDirection.Left),
                    "v" + version + " equipment migrated");
                Check(migrated.TrySave(), "v" + version + " migrated save committed");
                Check(JsonUtility.FromJson<MigrationEnvelope>(File.ReadAllText(path)).Version == 3 &&
                    new ProfileService(path).Balance == 345, "v" + version + " current schema round trip");
                Check(!new ProfileService(path).RecordMatch("legacy-match", true, 1f, false, MatchMode.SinglePlayer),
                    "v" + version + " duplicate legacy match remains rejected");
            }
            string futurePath = Path.Combine(directory, "future.json");
            WriteFixture(futurePath, 99, "{\"Version\":99}");
            string original = File.ReadAllText(futurePath);
            var future = new ProfileService(futurePath);
            Check(future.IsReadOnly && !future.TrySave() && File.ReadAllText(futurePath) == original,
                "unsupported future schema preserved read-only");
        }

        void CheckScenarioProgress(ChallengeProgress[] before, BattleMatch match, float quality, string stadium)
        {
            var report = match.Report;
            Check(match.Replay.TryGetMeasuredReport(out var measured) && JsonUtility.ToJson(measured) == JsonUtility.ToJson(report),
                "terminal replay includes exact measured match report");
            bool win = match.Winner == 0;
            var rules = Resources.Load<RewardRules>("RewardRules");
            var definitions = rules != null && rules.Challenges != null && rules.Challenges.Length > 0
                ? rules.Challenges : ChallengeDefinition.Defaults();
            foreach (var old in before)
            {
                bool increment;
                switch (old.Metric)
                {
                    case ChallengeMetric.RingOutWins: increment = win && match.Reason == FinishReason.RingOut; break;
                    case ChallengeMetric.SpinOutWins: increment = win && match.Reason == FinishReason.SpinOut; break;
                    case ChallengeMetric.EnduranceWins: increment = win && report.Duration >= 15; break;
                    case ChallengeMetric.CleanWins: increment = win && report.Duration >= 3 && report.A.ScrapingTime <= .25f; break;
                    case ChallengeMetric.PrecisionWins: increment = win && quality >= .90f; break;
                    case ChallengeMetric.CircuitWins: increment = win && stadium == "standard"; break;
                    case ChallengeMetric.RiftWins: increment = win && stadium == "attack"; break;
                    case ChallengeMetric.VortexWins: increment = win && stadium == "bank"; break;
                    case ChallengeMetric.ReportObjective:
                        var objective = definitions.Single(d => d.Id == old.Id).Objective;
                        increment = !old.Claimed && ObjectiveMet(objective, report, quality, stadium,
                            Field<MatchMode>(game, "_mode"));
                        break;
                    default: continue;
                }
                var next = profile.ChallengeProgress.Single(c => c.Id == old.Id);
                Check(next.Progress == Math.Min(old.Target, old.Progress + (increment ? 1 : 0)),
                    "scenario progress matches real result: " + old.Id);
            }
        }

        static bool ObjectiveMet(MatchObjective objective, MatchReport report, float quality, string stadium, MatchMode mode)
        {
            var local = report.A;
            return report.Winner == 0 &&
                (!objective.CareerOnly || mode == MatchMode.Career) &&
                (string.IsNullOrEmpty(objective.StadiumId) || objective.StadiumId == stadium) &&
                (objective.RequiredFinish == FinishReason.None || objective.RequiredFinish == report.Reason) &&
                quality >= objective.MinimumQuality && report.Duration >= objective.MinimumDuration &&
                local.AverageStability >= objective.MinimumStability &&
                (!objective.LimitScraping || local.ScrapingTime <= objective.MaximumScraping) &&
                local.CollisionCount >= objective.MinimumContacts && local.TopContacts >= objective.MinimumTopContacts &&
                (!objective.LimitWallContacts || local.WallContacts <= objective.MaximumWallContacts) &&
                local.PeakImpulse >= objective.MinimumImpulse && local.DistanceTravelled >= objective.MinimumDistance &&
                local.FinalRpm >= objective.MinimumFinalRpm && local.PeakRpm >= objective.MinimumPeakRpm &&
                local.Efficiency >= objective.MinimumEfficiency &&
                (!objective.LimitControlEnergy || local.ControlEnergySpent <= objective.MaximumControlEnergy);
        }

        void LogHardware()
        {
            Debug.Log(Prefix + " HARDWARE " + FormattableString.Invariant(
                $"screen={Screen.width}x{Screen.height} displayMode={Screen.fullScreenMode} desktop={Screen.currentResolution.width}x{Screen.currentResolution.height} refreshHz={Screen.currentResolution.refreshRateRatio.value:F2} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} targetFps={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} cpu={SystemInfo.processorType} logicalCores={SystemInfo.processorCount} ramMB={SystemInfo.systemMemorySize} gpu={SystemInfo.graphicsDeviceName} vramMB={SystemInfo.graphicsMemorySize} graphicsApi={SystemInfo.graphicsDeviceType} os={SystemInfo.operatingSystem} unity={Application.unityVersion}"));
        }

        IEnumerator Capture(string name, bool sixth = false, bool seventh = false, bool eighth = false)
        {
            string folder = Path.Combine(RootPath, "Screenshots");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".png");
            // Request once and let the current rendered frame finish before changing UI.
            ScreenCapture.CaptureScreenshot(path);
            (eighth ? eighthScreenshots : seventh ? seventhScreenshots : sixth ? sixthScreenshots : screenshots).Add(path);
            Debug.Log(Prefix + " SCREENSHOT requested " + path);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        IEnumerator VerifyScreenshots()
        {
            Check(screenshots.Count == 5, "all five visual checkpoints requested");
            yield return VerifyScreenshotFiles(screenshots);
        }

        IEnumerator CaptureCareer(string name)
        {
            string folder = Path.Combine(RootPath, "CareerScreenshots");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".png");
            Check(!careerScreenshots.Contains(path), "unique Career capture: " + name);
            ScreenCapture.CaptureScreenshot(path);
            careerScreenshots.Add(path);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        IEnumerator VerifyScreenshotFiles(List<string> files)
        {
            float end = Time.realtimeSinceStartup + 10f;
            while (files.Any(path => !File.Exists(path) || new FileInfo(path).Length == 0) &&
                Time.realtimeSinceStartup < end) yield return null;
            foreach (string path in files)
            {
                Check(File.Exists(path) && new FileInfo(path).Length > 0, "screenshot written: " + path);
                Debug.Log(Prefix + " SCREENSHOT bytes=" + new FileInfo(path).Length + " path=" + path);
            }
        }

        IEnumerator ValidateAnalytics()
        {
            var match = Field<BattleMatch>(game, "_match");
            var initial = match.Replay[0];
            var final = match.Replay[match.Replay.Count - 1];
            var report = match.Report;
            int impacts = 0;
            for (int i = 0; i < match.Replay.CollisionCount; i++)
                if (Mathf.Abs(match.Replay.GetCollision(i).Impact.Impulse) >= .05f) impacts++;
            float Retention(TopState start, TopState end) => start.Rpm > 0 ? end.Rpm / start.Rpm : 0;
            yield return Click("Match analytics");
            Check(Field<string>(hud, "currentTitle") == "Match analytics", "analytics screen entered");
            string body = Field<string>(hud, "currentBody");
            Check(body.StartsWith(match.Replay.ExplainFinish(), StringComparison.Ordinal),
                "analytics displays recorded terminal explanation");
            if (report.Count > 2)
            {
                var names=Field<string[]>(game,"_liveNames");
                for(int i=0;i<report.Count;i++)
                {
                    var a=report.GetAnalytics(i);
                    Check(body.Contains($"#{report.GetPlacement(i)}  {names[i]} • {report.GetKnockouts(i)} KO • {a.TimeAlive:F1}s alive") &&
                        body.Contains($"RPM {a.PeakRpm:N0} → {a.FinalRpm:N0} | stability {a.AverageStability:P0} | {a.TopContacts} contacts | {a.ControlEnergySpent:F3} J steering"),
                        "indexed analytics values match authoritative competitor " + i);
                }
                Check(body.Contains(Field<FramePerformanceMeter>(game,"_framePerformance").Summary),"indexed frame metrics shown");
                yield return Click("Results overview");
                Check(ScreenName=="Results"&&HasButton("Match analytics"),"indexed analytics returns to overview");
                yield break;
            }
            Check(body.Contains($"Initial RPM {initial.A.Rpm:F0} / {initial.B.Rpm:F0}") &&
                body.Contains($"retained {Retention(initial.A, final.A):P0} / {Retention(initial.B, final.B):P0}") &&
                body.Contains($"Energy {report.A.InitialEnergy:F3} → {report.A.FinalEnergy:F3} J / {report.B.InitialEnergy:F3} → {report.B.FinalEnergy:F3} J") &&
                body.Contains($"distance {report.A.DistanceTravelled:F2}/{report.B.DistanceTravelled:F2} m") &&
                body.Contains($"Impacts ≥0.05 N·s: {impacts}" + (match.Replay.CollisionsTruncated ? "+ (track capped)" : "")) &&
                body.Contains(Field<FramePerformanceMeter>(game, "_framePerformance").Summary),
                "analytics values match recorded simulation, collisions and frame metrics");
            Check(body.Contains($"Energy retained {report.A.EnergyRetention:P0}/{report.B.EnergyRetention:P0} • steering spent {report.A.ControlEnergySpent:F3}/{report.B.ControlEnergySpent:F3} J") &&
                body.Contains($"Control-adjusted retention {report.A.Efficiency:P0}/{report.B.Efficiency:P0}") &&
                body.Contains($"Top contacts {report.TopContacts} • wall contacts {report.WallContacts}") &&
                body.Contains($"Landings {report.A.LandingCount}/{report.B.LandingCount} • peak landing impulse {report.A.PeakLandingImpulse:F3}/{report.B.PeakLandingImpulse:F3} N·s") &&
                body.Contains($"Average stability {report.A.AverageStability:P0}/{report.B.AverageStability:P0}"),
                "expanded analytics displays energy, control, contact and landing metrics");
            yield return Click("Results overview");
            Check(ScreenName == "Results" && HasButton("Match analytics"), "analytics returned to results overview");
            Check(Field<string>(hud, "currentBody").Contains($"Your final RPM {final.A.Rpm:F0} / rival {final.B.Rpm:F0}"),
                "results overview reports final RPM from replay");
        }

        IEnumerator ValidateCosmetics()
        {
            var cosmetic = catalog.Cosmetics.Where(c => c && !profile.Owns(c.Id) &&
                c.Price <= profile.Balance && c.RequiredLevel <= profile.Level).OrderBy(c => c.Price).FirstOrDefault();
            if (!cosmetic)
            {
                Debug.LogWarning(Prefix + " SKIP cosmetic purchase: no affordable level-eligible cosmetic in catalog");
                yield break;
            }
            yield return PurchaseEquipClearCosmetic(cosmetic);
        }

        IEnumerator ValidateNewCosmetics()
        {
            // Test the actual new catalog assets, not a fallback starter cosmetic.
            var expected = new[] {
                (id: "cosmetic_comet", visual: CosmeticVisual.CometWake, kind: CosmeticKind.Trail),
                (id: "cosmetic_prism", visual: CosmeticVisual.PrismIgnition, kind: CosmeticKind.Launch),
                (id: "cosmetic_aurora", visual: CosmeticVisual.AuroraCoronation, kind: CosmeticKind.Victory)
            };
            Check(profile.ActiveTournament.Status == TournamentStatus.Champion, "new cosmetics tested after earned championship");
            var cosmetics = new List<CosmeticDefinition>();
            foreach (var entry in expected)
            {
                var matches = catalog.Cosmetics.Where(c => c && c.Id == entry.id).ToArray();
                Check(matches.Length == 1 && matches[0].Model != null &&
                    matches[0].EffectiveVisual == entry.visual && matches[0].Kind == entry.kind,
                    "fifth-pass cosmetic asset and effect present: " + entry.id);
                cosmetics.Add(matches[0]);
            }
            int initialBalance = profile.Balance;
            int initialLevel = profile.Level;
            bool affordableInitially = cosmetics.Any(c => !profile.Owns(c.Id) &&
                c.RequiredLevel <= initialLevel && c.Price <= initialBalance);
            int bought = 0;
            foreach (var cosmetic in cosmetics.OrderBy(c => c.Price))
            {
                if (profile.Owns(cosmetic.Id)) continue;
                if (cosmetic.RequiredLevel > profile.Level || cosmetic.Price > profile.Balance)
                {
                    Debug.LogWarning(Prefix + " SKIP fifth-pass cosmetic " + cosmetic.Id +
                        " price=" + cosmetic.Price + " balance=" + profile.Balance +
                        " requiredLevel=" + cosmetic.RequiredLevel + " level=" + profile.Level +
                        (cosmetic.Price > profile.Balance ? " insufficient funds" : "") +
                        (cosmetic.RequiredLevel > profile.Level ? " level locked" : ""));
                    continue;
                }
                yield return PurchaseEquipClearCosmetic(cosmetic);
                bought++;
            }
            if (affordableInitially)
                Check(bought > 0, "at least one eligible affordable fifth-pass cosmetic purchased");
            else
                Debug.LogWarning(Prefix + " SKIP fifth-pass cosmetic purchase minimum: no initially eligible affordable unowned item");
            Check(cosmetics.All(c => profile.Owns(c.Id) || c.Price > profile.Balance || c.RequiredLevel > profile.Level),
                "no affordable eligible fifth-pass cosmetic left untested");
            Debug.Log(Prefix + " FIFTH_PASS_COSMETICS purchased=" + bought + "/" + cosmetics.Count +
                " initialBalance=" + initialBalance + " remainingBalance=" + profile.Balance +
                " level=" + profile.Level + " unowned=" +
                string.Join(",", cosmetics.Where(c => !profile.Owns(c.Id)).Select(c => c.Id)));
        }

        IEnumerator PurchaseEquipClearCosmetic(CosmeticDefinition cosmetic)
        {
            int balance = profile.Balance;
            var equipped = profile.Equipped;
            var direction = profile.EquippedDirection;
            Debug.Log(Prefix + " COSMETIC testing id=" + cosmetic.Id + " price=" + cosmetic.Price + " balance=" + balance);
            yield return Click("Shop");
            yield return Click("Inspect: " + cosmetic.DisplayName);
            yield return Click("Confirm purchase");
            Check(profile.Owns(cosmetic.Id) && profile.Balance == balance - cosmetic.Price, "cosmetic purchase debits exact catalog price");
            var transaction = profile.Transactions.Last();
            Check(transaction.Reason == cosmetic.Id && transaction.Amount == -cosmetic.Price &&
                transaction.PreviousBalance == balance && transaction.NewBalance == profile.Balance, "cosmetic ledger reconciles");
            Check(!HasButton("Inspect: " + cosmetic.DisplayName), "owned cosmetic removed from shop");
            yield return Click("Inventory");
            yield return Click("Equip cosmetic: " + cosmetic.DisplayName);
            var arena = Field<ArenaPresentation>(game, "_arena");
            Check(profile.EquippedCosmetic == cosmetic.Id && Field<CosmeticDefinition>(arena, "_cosmetic") == cosmetic &&
                new ProfileService(ProfilePath).EquippedCosmetic == cosmetic.Id, "cosmetic equipped, applied and persisted");
            Check(profile.Equipped.SequenceEqual(equipped) && profile.EquippedDirection == direction,
                "cosmetic equip preserves gameplay configuration");
            yield return Click("Clear cosmetic");
            var disk = new ProfileService(ProfilePath);
            Check(string.IsNullOrEmpty(profile.EquippedCosmetic) && Field<CosmeticDefinition>(arena, "_cosmetic") == null &&
                string.IsNullOrEmpty(disk.EquippedCosmetic) && disk.Owns(cosmetic.Id) && profile.Owns(cosmetic.Id) &&
                profile.Balance == balance - cosmetic.Price, "cosmetic clear persists without removing ownership or charging again");
            yield return Click("Main menu");
        }

        // Planning operates only on detached matches; the release coordinator's
        // state is never written. The selected loadout must then be played normally.
        sealed class ChampionshipPlan
        {
            public TopPart[] Parts;
            public SpinDirection Direction;
            public bool Upright;
            public int Wins;
            public float Margin;
        }

        ChampionshipPlan championshipPlan;
        const float ChampionshipChargeMin = .79f, ChampionshipChargeMax = .82f;
        // The input driver presses on the first displayed charge in this
        // interval, normally near its lower edge. Sampling only .96 and 1
        // missed legitimate interior losses. Use the actual gauge formula,
        // with denser samples near the first attainable timing edge.
        static readonly float[] ChampionshipForecastCharges =
            { ChampionshipChargeMin, .7904f, .7908f, .7912f, .792f, .795f, .8f, ChampionshipChargeMax };

        IEnumerator PlanRound(TournamentRoundDefinition round, int attempt, string cupId, int roundIndex,
            ChampionshipPlan priorLoss = null)
        {
            // Forecast the current roster even on the first attempt. Historical
            // duel-winning configurations are not evidence of a free-for-all win.
            var stadium = catalog.Stadiums.Single(s => s.Id == round.StadiumId).Spec;
            var rivalParts = new[] { round.OpponentId, round.OpponentRatchetId, round.OpponentTipId }
                .Select(id => catalog.Parts.Single(p => p.Id == id)).ToArray();
            var rival = catalog.Assemble(rivalParts[0], rivalParts[1], rivalParts[2], round.RivalDirection);
            var ranked = new List<(TopPart[] parts, TopSpec spec, float rating)>();
            foreach (var blade in catalog.PartsOf(PartKind.Blade).Where(p => profile.Owns(p.Id)))
            foreach (var ratchet in catalog.PartsOf(PartKind.Ratchet).Where(p => profile.Owns(p.Id)))
            foreach (var tip in catalog.PartsOf(PartKind.Tip).Where(p => profile.Owns(p.Id)))
            {
                var spec = catalog.Assemble(blade, ratchet, tip, SpinDirection.Right);
                float rating = spec.Stamina * spec.Radius * spec.Radius * Mathf.Sqrt(spec.Balance) / Mathf.Sqrt(spec.Grip);
                ranked.Add((new[] { blade, ratchet, tip }, spec, rating));
            }
            Check(ranked.Count > 0, "owned legal championship candidates available");
            var plans = new List<ChampionshipPlan>();
            foreach (var candidate in ranked.OrderByDescending(c => c.rating).Take(attempt == 0 ? 3 : 6))
            foreach (var direction in new[] { SpinDirection.Right, SpinDirection.Left })
            {
                // A retry is a new legal player strategy, not a rewind or
                // another attempt with a known-losing configuration.
                if (priorLoss != null && direction == priorLoss.Direction &&
                    candidate.parts.SequenceEqual(priorLoss.Parts)) continue;
                var spec = candidate.spec;
                spec.Direction = direction;
                var plan = new ChampionshipPlan { Parts = candidate.parts, Direction = direction, Upright = true, Margin = float.PositiveInfinity };
                foreach (float charge in ChampionshipForecastCharges)
                {
                    float quality = Mathf.Clamp01(1f - Mathf.Abs(charge - .8f) / .8f);
                    var launch = new LaunchSignature
                    {
                        Rpm = BattleTuning.LaunchRpm(spec, quality), Quality = quality, Angle = 0, Aim = 0, Direction = direction
                    };
                    var forecast = ForecastChampionshipMatch(round, stadium, spec, rival, launch);
                    while (!forecast.Finished) forecast.Step(1f / 60f);
                    if (forecast.Winner == 0) plan.Wins++;
                    float bestRival = 0;
                    for (int slot = 1; slot < forecast.Simulation.Count; slot++)
                        bestRival = Mathf.Max(bestRival, forecast.Simulation.GetState(slot).Rpm);
                    plan.Margin = Mathf.Min(plan.Margin, forecast.Simulation.A.Rpm - bestRival);
                    yield return null;
                }
                plans.Add(plan);
            }
            var ordered = plans.OrderByDescending(p => p.Wins).ThenByDescending(p => p.Margin).ToArray();
            championshipPlan = ordered[0];
            Debug.Log(Prefix + " CHAMPIONSHIP PLAN " + FormattableString.Invariant(
                $"round={round.Name} build={string.Join("/", championshipPlan.Parts.Select(p => p.Id))} direction={championshipPlan.Direction} forecastWins={championshipPlan.Wins}/{ChampionshipForecastCharges.Length} worstRpmMargin={championshipPlan.Margin:F1} chargeWindow={ChampionshipChargeMin:F3}-{ChampionshipChargeMax:F3} alternateAfterLoss={priorLoss != null}"));
        }

        BattleMatch ForecastChampionshipMatch(TournamentRoundDefinition round, StadiumSpec stadium, TopSpec player,
            TopSpec rival, LaunchSignature launch)
        {
            int count = round.EffectiveCompetitorCount;
            if (count == 2)
            {
                var duel = new BattleMatch(player, rival, stadium, launch,
                    OpponentAI.ChooseLaunch(rival, player, stadium, round.Difficulty));
                duel.SetOpponentPolicy(OpponentAI.CreateAdaptivePolicy(rival, player, stadium, round.Difficulty),
                    OpponentAI.DecisionIntervalTicks(round.Difficulty));
                return duel;
            }
            // Match the starter roster in CombatGame.PrepareOfflineCompetitors.
            // The forecast owns all of its arrays and never mutates the live game.
            var specs = new TopSpec[count];
            var difficulties = new Difficulty[count];
            var launches = new LaunchSignature[count];
            specs[0] = player;
            specs[1] = rival;
            launches[0] = launch;
            difficulties[1] = round.Difficulty;
            var blades = catalog.PartsOf(PartKind.Blade).Where(p => p.Price == 0).ToArray();
            var cores = catalog.PartsOf(PartKind.Ratchet).Where(p => p.Price == 0).ToArray();
            var tips = catalog.PartsOf(PartKind.Tip).Where(p => p.Price == 0).ToArray();
            for (int slot = 2; slot < count; slot++)
            {
                var direction = slot % 2 == 0 ? SpinDirection.Left : SpinDirection.Right;
                if (blades.Length == 0 || cores.Length == 0 || tips.Length == 0)
                {
                    specs[slot] = rival;
                    specs[slot].Direction = direction;
                }
                else
                    specs[slot] = catalog.Assemble(blades[(slot - 1) % blades.Length], cores[(slot - 2) % cores.Length],
                        tips[(slot - 2 + (slot - 2) / Mathf.Max(1, blades.Length)) % tips.Length], direction);
                difficulties[slot] = (Difficulty)Mathf.Max((int)Difficulty.Easy,
                    (int)round.Difficulty - (slot % 3 == 0 ? 1 : 0));
            }
            for (int slot = 1; slot < count; slot++)
                launches[slot] = OpponentAI.ChooseLaunch(specs[slot], specs[(slot + 1) % count], stadium, difficulties[slot]);
            var forecast = new BattleMatch(specs, stadium, launches);
            for (int slot = 1; slot < count; slot++)
                forecast.SetSlotPolicy(slot, OpponentAI.CreateMultiPolicy(slot, stadium, difficulties[slot]),
                    OpponentAI.DecisionIntervalTicks(difficulties[slot]));
            return forecast;
        }

        IEnumerator ApplyChampionshipPlan()
        {
            var chosen = championshipPlan;
            string[] actions = { "Next blade", "Next ratchet", "Next tip" };
            for (int slot = 0; slot < actions.Length; slot++)
            {
                Check(profile.Owns(chosen.Parts[slot].Id), "championship uses owned part: " + chosen.Parts[slot].Id);
                for (int i = 0; i < catalog.Parts.Length && Field<TopPart[]>(game, "_selected")[slot] != chosen.Parts[slot]; i++)
                    yield return Click(actions[slot]);
                Check(Field<TopPart[]>(game, "_selected")[slot] == chosen.Parts[slot], "championship part selected through UI");
            }
            if (Field<SpinDirection>(game, "_direction") != chosen.Direction)
                yield return Click("Toggle spin direction");
            Check(Field<SpinDirection>(game, "_direction") == chosen.Direction, "championship spin selected through UI");
        }

        IEnumerator ValidateChampionship(TournamentDefinition definition)
        {
            int championships = profile.CompletedTournaments;
            ChampionshipPlan priorLoss = null;
            int priorLossRound = -1;
            // Two legitimate attempts maximum. A failed attempt is retained and
            // its elimination is asserted; no rewind or discarded rewards.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                phase = "career championship " + definition.Id + " attempt " + (attempt + 1);
                yield return Click("Enter cup: " + definition.Name);
                Check(profile.ActiveTournament != null && profile.ActiveTournament.Status == TournamentStatus.Active &&
                    profile.ActiveTournament.RoundIndex == 0, "career cup started");
                string runId = profile.ActiveTournament.RunId;
                int roundCount = profile.ActiveTournament.Rounds.Length;
                yield return Click("Main menu");
                yield return Click("Career");
                yield return Click("Tournaments");
                Check(profile.ActiveTournament.RunId == runId && HasButton("Next tournament round"), "active cup resumes from career menu");
                yield return Click("Next tournament round");
                for (int round = 0; round < roundCount; round++)
                {
                    var expectedRound = profile.ActiveTournament.CurrentRound;
                    Check(Field<StadiumDefinition>(game, "_stadium").Id == expectedRound.StadiumId, "round stadium matches definition");
                    CheckCareerDifficulty(expectedRound.Difficulty, true);
                    yield return PlanRound(expectedRound, attempt, definition.Id, round,
                        round == priorLossRound ? priorLoss : null);
                    yield return ApplyChampionshipPlan();
                    var beforeRound = profile.ChallengeProgress;
                    yield return Click("Tournament battle");
                    CheckCareerReveal();
                    var opponent = Field<TopPart[]>(game, "_opponent");
                    Check(opponent[0].Id == expectedRound.OpponentId, "round opponent matches definition");
                    Check(opponent[1].Id == expectedRound.OpponentRatchetId && opponent[2].Id == expectedRound.OpponentTipId,
                        "round exact rival ratchet and tip match definition");
                    yield return Launch(true, championshipPlan.Upright);
                    CheckMatchArena(catalog.Stadiums.Single(s => s.Id == expectedRound.StadiumId));
                    yield return AwaitResult(MatchMode.Career, expectedRound.Difficulty);
                    var match = Field<BattleMatch>(game, "_match");
                    Check(match.Simulation.Count == expectedRound.EffectiveCompetitorCount && match.Report.Count == expectedRound.EffectiveCompetitorCount,
                        "actual career round competitor count matches definition");
                    Check(match.Simulation.SpecB.Direction == expectedRound.RivalDirection, "round rival spin matches definition");
                    var run = profile.ActiveTournament;
                    Check(run != null && run.RunId == runId, "same tournament run retained");
                    string matchId = Field<string>(game, "_matchId");
                    Check(run.MatchIds.Count(id => id == matchId) == 1, "tournament match recorded exactly once");
                    Check(archive.TryLoad(matchId, out var roundReplay) && roundReplay.Metadata.Mode == MatchMode.Career &&
                        roundReplay.Metadata.StadiumId == expectedRound.StadiumId, "actual championship round archived");
                    Check(run.Status == (match.Winner == 0 ? (round == roundCount - 1 ? TournamentStatus.Champion : TournamentStatus.Active)
                        : TournamentStatus.Eliminated), "tournament outcome follows actual simulation result");
                    if (match.Winner != 0) { priorLoss = championshipPlan; priorLossRound = round; }
                    CheckCareerTitle(run.Status == TournamentStatus.Champion ? run.Name : null);
                    if (definition.Id == "elite_cup" && run.Status != TournamentStatus.Active)
                        yield return CaptureCareer("elite-" + run.Status.ToString().ToLowerInvariant() + "-attempt-" + (attempt + 1));
                    CheckScenarioProgress(beforeRound, match, Field<LaunchSignature>(game, "_launch").Quality, expectedRound.StadiumId);
                    yield return ValidateAnalytics();
                    if (run.Status != TournamentStatus.Active) break;
                    Check(run.RoundIndex == round + 1, "next tournament round unlocked");
                    yield return Click("Next tournament round");
                }
                var terminal = profile.ActiveTournament;
                Check(terminal.Status != TournamentStatus.Active, "tournament reached terminal outcome");
                var rewards = profile.Transactions.Where(t => t.Type == "Tournament reward" && t.Reason == runId).ToArray();
                if (terminal.Status == TournamentStatus.Champion)
                {
                    Check(profile.CompletedTournaments == championships + 1 && terminal.MatchIds.Length == roundCount,
                        "complete championship earned by actual round victories");
                    Check(terminal.MatchIds.All(id => profile.History.Any(h => h.MatchId == id && h.Win && h.Mode == MatchMode.Career)),
                        "all championship victories recorded in actual career history");
                    Check(rewards.Length == 1 && rewards[0].Amount == terminal.RewardCoins, "championship reward granted exactly once");
                    var disk = new ProfileService(ProfilePath);
                    Check(disk.CompletedTournaments == profile.CompletedTournaments &&
                        disk.ActiveTournament.Status == TournamentStatus.Champion &&
                        disk.ActiveTournament.MatchIds.SequenceEqual(terminal.MatchIds) &&
                        disk.ActiveTournament.RunId == runId && disk.ActiveTournament.TournamentId == definition.Id &&
                        disk.Transactions.Count(t => t.Type == "Tournament reward" && t.Reason == runId &&
                            t.Amount == terminal.RewardCoins) == 1, "championship survives profile reload");
                    yield break;
                }
                Check(rewards.Length == 0 && profile.CompletedTournaments == championships, "elimination grants no championship reward");
                if (attempt == 0)
                {
                    yield return Click("Main menu");
                    yield return Click("Career");
                    yield return Click("Tournaments");
                }
            }
            Check(false, "full legitimate championship not achieved within two actual cup attempts");
        }

        IEnumerator ValidateHigherChampionships()
        {
            int before = profile.CompletedTournaments;
            Check(before == 1 && profile.ActiveTournament.Status == TournamentStatus.Champion &&
                profile.ActiveTournament.TournamentId == "rookie_cup", "higher cups begin only after verified Rookie and baseline");
            var earned = new List<(string runId, string cupId, int reward, string[] matches)>();
            var rookie = profile.ActiveTournament;
            earned.Add((rookie.RunId, rookie.TournamentId, rookie.RewardCoins, rookie.MatchIds.ToArray()));
            foreach (string cupId in new[] { "rift_cup", "elite_cup", "endurance_cup", "masters_cup" })
            {
                var definition = profile.TournamentDefinitions.Single(c => c.Id == cupId);
                yield return Click("Career");
                yield return Click("Tournaments");
                Check(profile.CareerTier >= definition.MinimumTier && HasButton("Enter cup: " + definition.Name),
                    "higher cup legitimately unlocked: " + cupId);
                Check(Field<string>(hud, "currentBody").Contains("Championships won: " + profile.CompletedTournaments),
                    "tournament menu reports earned championship count");
                foreach (var cup in profile.TournamentDefinitions)
                    Check(Field<string>(hud, "currentBody").Contains(cup.Name + " • Tier " + cup.MinimumTier + " • +" +
                        cup.RewardCoins + " SUPI / " + cup.RewardExperience + " XP • Titles " + earned.Count(e => e.cupId == cup.Id)),
                        "tournament menu reports distinct cup titles: " + cup.Id);
                yield return ValidateChampionship(definition);
                var run = profile.ActiveTournament;
                earned.Add((run.RunId, cupId, run.RewardCoins, run.MatchIds.ToArray()));
                Check(earned.Select(c => c.runId).Distinct().Count() == earned.Count &&
                    profile.CompletedTournaments == before + earned.Count - 1,
                    "separate earned championship increments count: " + cupId);
                CheckTitleProgress(earned.Count, 1);
                if (cupId == "elite_cup")
                {
                    yield return Click("Tournaments");
                    var bracket = Field<RectTransform>(hud,"careerBracket");
                    Check(bracket && bracket.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.name == "Bracket state" && t.text.Contains("CHAMPION")) &&
                        bracket.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.name == "Bracket title" && t.text == run.Name), "Elite terminal bracket displayed on return");
                    yield return CaptureCareer("elite-champion-bracket");
                }
                yield return Click("Main menu");
            }
            phase = "all five championships persisted";
            var disk = new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly && disk.CompletedTournaments == before + 4 &&
                disk.ActiveTournament.Status == TournamentStatus.Champion && disk.ActiveTournament.TournamentId == "masters_cup",
                "all five legitimate championship victories persist");
            Check(earned.Count == 5 && earned.SelectMany(c => c.matches).Count() == earned.SelectMany(c => c.matches).Distinct().Count(),
                "all five cups contain independent actual winning match IDs");
            foreach (var cup in earned)
            {
                Check(disk.Transactions.Count(t => t.Type == "Tournament reward" && t.Reason == cup.runId &&
                    t.Amount == cup.reward) == 1 && cup.matches.All(id => disk.History.Any(h =>
                    h.MatchId == id && h.Mode == MatchMode.Career && h.Win)), "earned cup reward and wins retained: " + cup.cupId);
                Check(disk.ChampionshipCount(cup.cupId) == 1 && disk.TournamentChampionshipHistory.Any(h =>
                    h.RunId == cup.runId && h.TournamentId == cup.cupId), "distinct championship history survives reload: " + cup.cupId);
            }
            Check(disk.TournamentChampionshipHistory.Length == 5 && disk.UnattributedChampionshipCount == 0,
                "all five newly earned titles are attributable");
            var transactions = disk.Transactions;
            Check(disk.Balance == profile.Balance && disk.Experience == profile.Experience &&
                transactions.Length == profile.Transactions.Length && transactions.Last().NewBalance == disk.Balance &&
                transactions.Select(t => t.Id).Distinct().Count() == transactions.Length &&
                transactions.All(t => (long)t.PreviousBalance + t.Amount == t.NewBalance) &&
                Enumerable.Range(1, transactions.Length - 1).All(i => transactions[i-1].NewBalance == transactions[i].PreviousBalance),
                "higher cups preserve final persisted ledger chain and unique transactions");
            yield return Click("Career");
            yield return Click("Tournaments");
            yield return Capture("10-five-championships", true);
            yield return Click("Career");
            yield return Click("Challenges");
            var triple = profile.ChallengeProgress.Single(c => c.Id == "cup_three");
            Check(triple.Complete && HasButton("Claim: " + triple.Name), "three-cup challenge earned through actual championships");
            int balance = profile.Balance;
            yield return Click("Claim: " + triple.Name);
            Check(profile.Balance == balance + triple.RewardCoins &&
                profile.ChallengeProgress.Single(c => c.Id == triple.Id).Claimed &&
                !HasButton("Claim: " + triple.Name), "higher-cup challenge reward claimed exactly once");
            var final = new ProfileService(ProfilePath);
            Check(!final.IsReadOnly && final.Balance == profile.Balance &&
                final.CompletedTournaments == profile.CompletedTournaments &&
                final.ChallengeProgress.Single(c => c.Id == triple.Id).Claimed &&
                final.Transactions.Length == profile.Transactions.Length,
                "higher-cup challenge and economy persist after final claim");
            Check(archive.List().Length <= ReplayLibrary.MaxFiles, "extended campaign respects bounded replay archive");
            for (int slot = 0; slot < LabPreset.SlotCount; slot++)
                Check(SamePreset(disk.GetLabPreset(slot, catalog), final.GetLabPreset(slot, catalog)),
                    "lab slot retained through all higher cups: " + slot);
            yield return Click("Main menu");
        }

        void CheckTitleProgress(int distinct, int rookieTitles)
        {
            var progress = profile.ChallengeProgress;
            Check(progress.Single(c => c.Id == "titles_three").Progress == Math.Min(3, distinct) &&
                progress.Single(c => c.Id == "titles_all_five").Progress == Math.Min(5, distinct),
                "title breadth milestones track distinct cups, not total victories");
            Check(progress.Single(c => c.Id == "rookie_defence").Progress == Math.Min(2, rookieTitles),
                "Rookie defence tracks separate winning runs");
            foreach (string id in new[] { "rift", "elite", "endurance", "masters" })
            {
                var defence = progress.Single(c => c.Id == id + "_defence");
                Check(defence.Progress == Math.Min(defence.Target, profile.ChampionshipCount(id + "_cup")) &&
                    !defence.Complete && !defence.Claimed, "unearned defence remains locked: " + id);
            }
        }

        IEnumerator ClaimNewTitle(string id, int coins, int experience)
        {
            var challenge = profile.ChallengeProgress.Single(c => c.Id == id);
            Check(challenge.Complete && !challenge.Claimed && challenge.RewardCoins == coins &&
                challenge.RewardExperience == experience && HasButton("Claim: " + challenge.Name),
                "new title reward unlocked with exact configured values: " + id);
            int balance = profile.Balance, xp = profile.Experience, count = profile.Transactions.Length;
            yield return Click("Claim: " + challenge.Name);
            Check(profile.Balance == balance + coins && profile.Experience == xp + experience &&
                profile.Transactions.Length == count + 1 && profile.ChallengeProgress.Single(c => c.Id == id).Claimed &&
                !HasButton("Claim: " + challenge.Name), "new title reward claimed exactly once: " + id);
            Check(profile.Transactions.Count(t => t.Type == "Challenge reward" && t.Reason == id && t.Amount == coins) == 1,
                "new title has one exact ledger reward: " + id);
            yield return Click("Career");
            yield return Click("Challenges");
            Check(!HasButton("Claim: " + challenge.Name) && profile.Balance == balance + coins &&
                profile.Experience == xp + experience, "new title cannot be reclaimed on reopening: " + id);
        }

        IEnumerator ValidateRepeatRookie()
        {
            phase = "repeat Rookie title and milestone acceptance";
            var original = profile.TournamentChampionshipHistory;
            Check(original.Length == 5 && original.Select(c => c.RunId).Distinct().Count() == 5 &&
                profile.CompletedTournaments == 5, "repeat starts after all five distinct championships");
            var originalRewardIds = profile.Transactions.Where(t => t.Type == "Tournament reward").Select(t => t.Id).ToArray();
            CheckTitleProgress(5, 1);
            yield return Click("Career");
            yield return Click("Challenges");
            yield return ClaimNewTitle("titles_three", 200, 150);
            yield return ClaimNewTitle("titles_all_five", 350, 250);
            var defence = profile.ChallengeProgress.Single(c => c.Id == "rookie_defence");
            Check(!HasButton("Claim: " + defence.Name), "Rookie defence cannot be claimed before a second victory");
            yield return Click("Main menu");
            float previousScale = profile.Settings.HudScale;
            yield return Click("Settings");
            yield return Click("Accessibility");
            for (int i = 0; i < 7 && HasButton("HUD scale +"); i++) yield return Click("HUD scale +");
            Check(Mathf.Approximately(profile.Settings.HudScale, 1.25f), "repeat Rookie uses 125% HUD for inspection acceptance");
            yield return Click("Main menu");
            yield return Click("Career");
            yield return Click("Tournaments");
            yield return ValidateChampionship(profile.TournamentDefinitions.Single(c => c.Id == "rookie_cup"));
            var repeat = profile.ActiveTournament;
            Check(repeat.Status == TournamentStatus.Champion && !original.Any(c => c.RunId == repeat.RunId) &&
                profile.CompletedTournaments == 6 && profile.ChampionshipCount("rookie_cup") == 2,
                "actual second Rookie championship creates sixth distinct winning run");
            Check(repeat.MatchIds.Length == 3 && repeat.MatchIds.Distinct().Count() == 3 &&
                repeat.MatchIds.All(id => profile.History.Any(h => h.MatchId == id && h.Win && h.Mode == MatchMode.Career)),
                "repeat Rookie earned three new actual recorded wins");
            yield return ValidateResultInspection("16-results-inspect-125", 1.25f);
            CheckTitleProgress(5, 2);
            yield return Click("Main menu");
            yield return Click("Career");
            yield return Click("Challenges");
            yield return ClaimNewTitle("rookie_defence", 100, 75);
            Check(!HasButton("Claim: " + profile.ChallengeProgress.Single(c => c.Id == "titles_three").Name) &&
                !HasButton("Claim: " + profile.ChallengeProgress.Single(c => c.Id == "titles_all_five").Name),
                "repeat title does not reopen distinct title rewards");
            yield return Click("Main menu");
            yield return Click("Settings");
            yield return Click("Accessibility");
            for (int i = 0; i < 7 && profile.Settings.HudScale > previousScale + .001f; i++) yield return Click("HUD scale -");
            Check(Mathf.Approximately(profile.Settings.HudScale, previousScale), "repeat acceptance restores prior HUD scale");
            yield return Click("Main menu");
            var disk = new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly && disk.CompletedTournaments == 6 && disk.ChampionshipCount("rookie_cup") == 2 &&
                disk.ActiveTournament.RunId == repeat.RunId && disk.ActiveTournament.Status == TournamentStatus.Champion &&
                disk.ActiveTournament.MatchIds.SequenceEqual(repeat.MatchIds) &&
                disk.TournamentChampionshipHistory.Length == 6 && disk.UnattributedChampionshipCount == 0 &&
                original.All(c => disk.TournamentChampionshipHistory.Any(h => h.RunId == c.RunId && h.TournamentId == c.TournamentId)),
                "repeat championship and previous distinct titles survive reload");
            var ledger = disk.Transactions;
            Check(originalRewardIds.All(id => ledger.Any(t => t.Id == id)) &&
                ledger.Count(t => t.Type == "Tournament reward" && t.Reason == repeat.RunId && t.Amount == repeat.RewardCoins) == 1 &&
                ledger.Count(t => t.Type == "Tournament reward") == 6 && ledger.Select(t => t.Id).Distinct().Count() == ledger.Length &&
                ledger.All(t => (long)t.PreviousBalance + t.Amount == t.NewBalance) &&
                Enumerable.Range(1, ledger.Length - 1).All(i => ledger[i-1].NewBalance == ledger[i].PreviousBalance) &&
                ledger.Last().NewBalance == disk.Balance && disk.Balance == profile.Balance && disk.Experience == profile.Experience,
                "six championships and title milestone rewards reconcile after reload");
            foreach (string id in new[] { "titles_three", "titles_all_five", "rookie_defence" })
                Check(disk.ChallengeProgress.Single(c => c.Id == id).Claimed &&
                    ledger.Count(t => t.Type == "Challenge reward" && t.Reason == id) == 1,
                    "one-time title claim persisted: " + id);
            for (int slot = 0; slot < LabPreset.SlotCount; slot++)
                Check(SamePreset(profile.GetLabPreset(slot, catalog), disk.GetLabPreset(slot, catalog)),
                    "repeat campaign retains saved lab slot: " + slot);
            Check(archive.List().Length <= ReplayLibrary.MaxFiles, "repeat championship respects replay cap");
        }

        IEnumerator ValidateEighthPass()
        {
            var originalScale = profile.Settings.HudScale;
            var championships = profile.TournamentChampionshipHistory;
            var champion = profile.ActiveTournament;
            var originalRewards = profile.Transactions.Where(t => t.Type == "Tournament reward").Select(t => t.Id).ToArray();
            var savedPresets = Enumerable.Range(0, LabPreset.SlotCount).Select(i => profile.GetLabPreset(i, catalog)).ToArray();
            Check(championships.Length == 6 && profile.CompletedTournaments == 6 &&
                profile.ChampionshipCount("rookie_cup") == 2 && profile.EncounterClearHistory.Length == 0,
                "eighth-pass optional encounters begin only after six actual championship runs");
            var definitions = CareerEncounterDefinition.Defaults();
            Check(definitions.Length >= 4 && definitions.Select(e => e.Id).Distinct().Count() == definitions.Length,
                "named encounter definitions are unique");
            yield return SetQaHudScale(1f);
            yield return ValidateLabComparison(1f, "18-lab-comparison-100");
            var circuit = definitions.Single(e => e.Id == "circuit_guard");
            yield return OpenEncounter(circuit, SpinDirection.Right);
            yield return Capture("19-encounter-setup-100", eighth: true);
            yield return CompleteEncounter(circuit, false, true);
            yield return Capture("20-encounter-clear-100", eighth: true);
            yield return Click("Main menu");

            yield return SetQaHudScale(1.25f);
            yield return ValidateLabComparison(1.25f, "21-lab-comparison-125");
            var rift = definitions.Single(e => e.Id == "rift_pursuit");
            yield return OpenEncounter(rift, SpinDirection.Left);
            yield return Capture("22-encounter-setup-125", eighth: true);
            // Deliberately poor real timing makes the >=90% requirement fail.
            // The underlying winner is not forced or assumed.
            yield return CompleteEncounter(rift, true, false);
            yield return Capture("23-encounter-objective-miss-125", eighth: true);
            yield return Click("Rematch");
            yield return CompleteEncounter(rift, false, true, alreadyIntroduced: true);
            yield return Capture("24-encounter-first-clear-125", eighth: true);
            var firstClear = profile.EncounterClearHistory.Single(e => e.EncounterId == rift.Id);
            yield return Click("Rematch");
            yield return CompleteEncounter(rift, false, true, alreadyIntroduced: true);
            Check(profile.EncounterClearHistory.Single(e => e.EncounterId == rift.Id).MatchId == firstClear.MatchId,
                "repeat encounter victory preserves original first-clear evidence");
            yield return Capture("25-encounter-repeat-clear-125", eighth: true);
            yield return Click("Main menu");
            foreach (var entry in new[] { (id: "vortex_reserve", direction: SpinDirection.Right),
                (id: "prism_trial", direction: SpinDirection.Left) })
            {
                var encounter = definitions.Single(e => e.Id == entry.id);
                yield return OpenEncounter(encounter, entry.direction);
                yield return CompleteEncounter(encounter, false, true);
                yield return Click("Main menu");
            }
            yield return SetQaHudScale(originalScale);
            phase = "eighth-pass encounters and lab persistence";
            var disk = new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly && disk.EncounterClearHistory.Length == 4 &&
                disk.EncounterClearHistory.Select(e => e.MatchId).Distinct().Count() == 4 &&
                disk.EncounterClearHistory.All(e => disk.History.Any(h => h.MatchId == e.MatchId && h.Win && h.Mode == MatchMode.Career)),
                "four first clears persist with unique actual career victories");
            foreach (var encounter in definitions.Where(e => new[] {"circuit_guard", "rift_pursuit", "vortex_reserve", "prism_trial"}.Contains(e.Id)))
                Check(disk.HasClearedEncounter(encounter.Id) &&
                    disk.Transactions.Count(t => t.Type == "Encounter reward" && t.Reason == encounter.Id &&
                        t.Amount == encounter.RewardCoins) == 1, "exact encounter first-clear reward persists once: " + encounter.Id);
            Check(disk.CompletedTournaments == 6 && disk.ActiveTournament.RunId == champion.RunId &&
                disk.ActiveTournament.Status == TournamentStatus.Champion &&
                disk.ActiveTournament.MatchIds.SequenceEqual(champion.MatchIds) &&
                disk.TournamentChampionshipHistory.Length == championships.Length &&
                championships.All(c => disk.TournamentChampionshipHistory.Any(h => h.RunId == c.RunId && h.TournamentId == c.TournamentId)) &&
                originalRewards.All(id => disk.Transactions.Any(t => t.Id == id)),
                "optional encounters preserve all five cups and repeated Rookie championship evidence");
            var transactions = disk.Transactions;
            Check(disk.Balance == profile.Balance && disk.Experience == profile.Experience &&
                transactions.Length == profile.Transactions.Length && transactions.Last().NewBalance == disk.Balance &&
                transactions.Select(t => t.Id).Distinct().Count() == transactions.Length &&
                transactions.All(t => (long)t.PreviousBalance + t.Amount == t.NewBalance) &&
                Enumerable.Range(1, transactions.Length - 1).All(i => transactions[i-1].NewBalance == transactions[i].PreviousBalance),
                "eighth-pass persisted ledger reconciles all ordinary and first-clear rewards");
            for (int slot = 0; slot < LabPreset.SlotCount; slot++)
                Check(SamePreset(savedPresets[slot], disk.GetLabPreset(slot, catalog)),
                    "lab comparison and encounter campaign leave saved preset unchanged: " + slot);
            Check(archive.List().Length <= ReplayLibrary.MaxFiles, "additional encounter matches respect replay retention cap");
        }

        IEnumerator OpenEncounter(CareerEncounterDefinition encounter, SpinDirection direction)
        {
            phase = "named encounter setup " + encounter.Id;
            yield return Click("Career");
            yield return Click("Encounters");
            Check(profile.CareerTier >= encounter.MinimumTier &&
                HasButton("Inspect encounter: " + encounter.Name), "named encounter available at legitimate career tier");
            yield return Click("Inspect encounter: " + encounter.Name);
            Check(Field<string>(hud, "currentBody").Contains(encounter.ObjectiveDescription),
                "encounter inspection describes actual objective");
            yield return Click("Start encounter");
            Check(ScreenName == "Configuration" && Field<MatchMode>(game, "_mode") == MatchMode.Career &&
                Field<StadiumDefinition>(game, "_stadium").Id == encounter.Round.StadiumId &&
                !HasButton("Change difficulty") && !HasButton("Select stadium"),
                "encounter setup locks specified arena and difficulty");
            var starter = new[] { "blade_zephyr", "ratchet_standard", "tip_needle" }
                .Select(id => catalog.Parts.Single(p => p.Id == id)).ToArray();
            championshipPlan = new ChampionshipPlan { Parts = starter, Direction = direction };
            yield return ApplyChampionshipPlan();
            CheckVisibleAction("Encounter battle");
        }

        IEnumerator CompleteEncounter(CareerEncounterDefinition encounter, bool poorTiming, bool expectObjective,
            bool alreadyIntroduced = false)
        {
            phase = "named encounter match " + encounter.Id + (poorTiming ? " objective miss" : " clear");
            var previousMatch = Field<BattleMatch>(game, "_match");
            string previousId = Field<string>(game, "_matchId");
            bool clearedBefore = profile.HasClearedEncounter(encounter.Id);
            var earlierClears = profile.EncounterClearHistory;
            var champion = profile.ActiveTournament;
            var beforeChallenges = profile.ChallengeProgress;
            int balance = profile.Balance, xp = profile.Experience, history = profile.History.Length;
            int wins = profile.CareerWins, losses = profile.CareerLosses;
            if (!alreadyIntroduced) yield return PointerClickVisible("Encounter battle");
            Check(ScreenName == "Intro" || ScreenName == "Launch", "encounter opens actual prescribed match introduction");
            var opponent = Field<TopPart[]>(game, "_opponent");
            var round = encounter.Round;
            Check(opponent.Select(p => p.Id).SequenceEqual(new[] { round.OpponentId, round.OpponentRatchetId, round.OpponentTipId }) &&
                Field<StadiumDefinition>(game, "_stadium").Id == round.StadiumId &&
                Field<MatchMode>(game, "_mode") == MatchMode.Career &&
                Field<TopPart[]>(game, "_selected").SequenceEqual(championshipPlan.Parts) &&
                Field<SpinDirection>(game, "_direction") == championshipPlan.Direction,
                "encounter and rematch retain actual named rival, arena and legal loadout");
            yield return Launch(!poorTiming, poorTiming: poorTiming);
            CheckMatchArena(catalog.Stadiums.Single(s => s.Id == round.StadiumId));
            yield return AwaitResult(MatchMode.Career, round.Difficulty);
            var match = Field<BattleMatch>(game, "_match");
            string id = Field<string>(game, "_matchId");
            float quality = Field<LaunchSignature>(game, "_launch").Quality;
            Check(match != previousMatch && id != previousId && match.Simulation.SpecB.Direction == round.RivalDirection,
                "encounter match uses fresh simulation and prescribed rival direction");
            bool objectiveMet = ObjectiveMet(encounter.Objective, match.Report, quality, round.StadiumId, MatchMode.Career);
            Check(objectiveMet == expectObjective && ProfileService.EncounterObjectiveMet(encounter.Id, quality, match.Report, round.StadiumId) == objectiveMet,
                "real measured encounter outcome matches expected objective: " + encounter.Id);
            if (expectObjective) Check(match.Winner == 0, "encounter victory earned by actual simulation");
            else Check(quality < encounter.Objective.MinimumQuality, "actual low-quality launch misses encounter requirement");
            bool firstClear = objectiveMet && !clearedBefore;
            Check(profile.HasClearedEncounter(encounter.Id) == (clearedBefore || firstClear) &&
                profile.EncounterClearHistory.Length == earlierClears.Length + (firstClear ? 1 : 0) &&
                earlierClears.All(e => profile.EncounterClearHistory.Any(h => h.EncounterId == e.EncounterId && h.MatchId == e.MatchId)),
                "only qualifying first-clear changes encounter evidence");
            if (firstClear)
                Check(profile.EncounterClearHistory.Single(e => e.EncounterId == encounter.Id).MatchId == id,
                    "first clear attributed to actual winning match");
            var bonuses = profile.Transactions.Where(t => t.Type == "Encounter reward" && t.Reason == encounter.Id).ToArray();
            Check(bonuses.Length == (clearedBefore || firstClear ? 1 : 0) &&
                bonuses.All(t => t.Amount == encounter.RewardCoins), "encounter bonus is exact and never repeated");
            if (match.Winner >= 0)
            {
                var record = profile.History.Single(h => h.MatchId == id);
                Check(profile.History.Length == history + 1 && record.Mode == MatchMode.Career && record.Win == (match.Winner == 0) &&
                    Mathf.Approximately(record.Quality, quality) &&
                    profile.CareerWins == wins + (match.Winner == 0 ? 1 : 0) &&
                    profile.CareerLosses == losses + (match.Winner > 0 ? 1 : 0),
                    "encounter records ordinary actual career result once");
                Check(profile.Balance == balance + record.Coins + (firstClear ? encounter.RewardCoins : 0) &&
                    profile.Experience == xp + record.Experience + (firstClear ? encounter.RewardExperience : 0) &&
                    profile.Transactions.Count(t => t.Type == "Match reward" && t.Reason == id) == 1,
                    "ordinary match reward and optional first-clear bonus reconcile exactly");
            }
            else
                Check(profile.Balance == balance && profile.Experience == xp && profile.History.Length == history &&
                    profile.CareerWins == wins && profile.CareerLosses == losses, "encounter draw has no progression");
            CheckScenarioProgress(beforeChallenges, match, quality, round.StadiumId);
            Check(profile.CompletedTournaments == 6 && profile.ActiveTournament.RunId == champion.RunId &&
                profile.ActiveTournament.MatchIds.SequenceEqual(champion.MatchIds), "encounter never advances or replaces completed tournament");
            Check(archive.TryLoad(id, out var replay) && replay.Metadata.Mode == MatchMode.Career &&
                replay.Metadata.StadiumId == round.StadiumId && replay.Replay.TryGetMeasuredReport(out var measured) &&
                JsonUtility.ToJson(measured) == JsonUtility.ToJson(match.Report), "encounter archives actual measured result");
            Check(replay.Metadata.EncounterId==encounter.Id && replay.Metadata.HasLaunchInputs &&
                replay.Metadata.LaunchA.Equals(Field<LaunchSignature>(game,"_launch")) &&
                replay.Metadata.LaunchB.Equals(Field<LaunchSignature>(game,"_launchB")), "encounter archive retains actual launch inputs and stable encounter identity");
            yield return ValidateAnalytics();
            Check(HasButton("Rematch") && HasButton("Encounters"), "encounter results offer rematch and encounter navigation");
            var disk = new ProfileService(ProfilePath);
            Check(!disk.IsReadOnly && disk.Balance == profile.Balance && disk.Experience == profile.Experience &&
                disk.HasClearedEncounter(encounter.Id) == profile.HasClearedEncounter(encounter.Id) &&
                disk.EncounterClearHistory.Select(e => e.MatchId).SequenceEqual(profile.EncounterClearHistory.Select(e => e.MatchId)),
                "encounter result and first-clear evidence persist immediately");
            Debug.Log(Prefix + " ENCOUNTER id=" + encounter.Id + " match=" + id + " objective=" + objectiveMet +
                " firstClear=" + firstClear + " winner=" + match.Winner + " quality=" + quality);
        }

        IEnumerator SetQaHudScale(float target)
        {
            Check(ScreenName == "Menu", "HUD scale changed only through normal settings menu");
            yield return Click("Settings");
            yield return Click("Accessibility");
            for (int i = 0; i < 7 && Mathf.Abs(profile.Settings.HudScale - target) > .001f; i++)
                yield return Click(profile.Settings.HudScale < target ? "HUD scale +" : "HUD scale -");
            Check(Mathf.Approximately(profile.Settings.HudScale, target) &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), target), "eighth-pass HUD scale applied");
            yield return Click("Main menu");
        }

        IEnumerator LabAdvanceSecond(BattleMatch match)
        {
            Check(ScreenName == "LabRunning" && Field<bool>(game, "_labPaused") &&
                Field<BattleMatch>(game, "_labMatch") == match && !match.Finished,
                "one-second lab advance starts with same paused live experiment");
            float before = match.Simulation.Elapsed;
            yield return Click("Lab +1s");
            Check(Field<BattleMatch>(game, "_labMatch") == match && Field<bool>(game, "_labPaused") &&
                Mathf.Abs(match.Simulation.Elapsed - before - 240 * BattleSimulation.FixedDelta) < .0001f,
                "one-second advance executes exactly 240 fixed ticks without resuming");
            float elapsed = match.Simulation.Elapsed;
            yield return null;
            Check(match.Simulation.Elapsed == elapsed, "one-second advance leaves experiment paused");
        }

        IEnumerator OpenMeasuredLabReport(BattleMatch match, LabPreset inputs)
        {
            var before = match.Report;
            var a = match.Simulation.A;
            var b = match.Simulation.B;
            yield return Click("Lab report");
            Check(ScreenName == "LabReport" && Field<BattleMatch>(game, "_labMatch") == match &&
                Field<bool>(game, "_labPaused") && match.Report.Equals(before) &&
                match.Simulation.A.Equals(a) && match.Simulation.B.Equals(b),
                "lab report does not step or replace its live experiment");
            var observation = Field<LabObservation>(game, "_labObservation");
            Check(observation != null && SamePreset(observation.Inputs, inputs) &&
                observation.Report.Equals(before) && observation.StateA.Equals(a) && observation.StateB.Equals(b) &&
                observation.Tick == (long)Math.Round(before.Duration / (double)BattleSimulation.FixedDelta) &&
                observation.InitialA.Equals(match.Replay[0].A) && observation.InitialB.Equals(match.Replay[0].B),
                "lab report captures actual inputs, tick, initial and observed states and measured report");
        }

        IEnumerator ReturnToMeasuredLab(BattleMatch match)
        {
            var before = match.Report;
            var a = match.Simulation.A;
            var b = match.Simulation.B;
            yield return Click("Return to lab");
            Check(ScreenName == "LabRunning" && Field<BattleMatch>(game, "_labMatch") == match &&
                Field<bool>(game, "_labPaused") && match.Report.Equals(before) &&
                match.Simulation.A.Equals(a) && match.Simulation.B.Equals(b),
                "report return restores exact paused experiment without stepping");
        }

        void CheckLabDeltas(LabObservation current, LabObservation pinned, LabComparison comparison)
        {
            Check(comparison != null && JsonUtility.ToJson(comparison.Current.Report) == JsonUtility.ToJson(current.Report) &&
                JsonUtility.ToJson(comparison.Pinned.Report) == JsonUtility.ToJson(pinned.Report) && comparison.Current.Tick == current.Tick &&
                comparison.Pinned.Tick == pinned.Tick, "comparison retains captured current and pinned evidence");
            bool Delta(float value, float now, float then) => Mathf.Abs(value - (now - then)) < .000001f;
            void Top(LabTopDelta delta, TopMatchAnalytics now, TopMatchAnalytics then, TopState state, TopState baseline)
            {
                Check(Delta(delta.FinalRpm, now.FinalRpm, then.FinalRpm) &&
                    Delta(delta.InitialEnergy, now.InitialEnergy, then.InitialEnergy) &&
                    Delta(delta.FinalEnergy, now.FinalEnergy, then.FinalEnergy) &&
                    Delta(delta.EnergyRetention, now.EnergyRetention, then.EnergyRetention) &&
                    Delta(delta.Efficiency, now.Efficiency, then.Efficiency) &&
                    Delta(delta.ControlEnergySpent, now.ControlEnergySpent, then.ControlEnergySpent),
                    "lab comparison signed RPM and energy differences match observations");
                Check(Delta(delta.AverageStability, now.AverageStability, then.AverageStability) &&
                    Delta(delta.Stability, state.Stability, baseline.Stability) &&
                    Delta(delta.Height, state.Height, baseline.Height) &&
                    Delta(delta.GyroSupport, state.GyroSupport, baseline.GyroSupport) &&
                    Delta(delta.DistanceTravelled, now.DistanceTravelled, then.DistanceTravelled) &&
                    Delta(delta.ScrapingTime, now.ScrapingTime, then.ScrapingTime),
                    "lab comparison signed stability, height, travel and scrape differences match observations");
                Check(delta.TopContacts == now.TopContacts - then.TopContacts &&
                    delta.WallContacts == now.WallContacts - then.WallContacts &&
                    delta.CollisionCount == now.CollisionCount - then.CollisionCount &&
                    delta.LandingCount == now.LandingCount - then.LandingCount &&
                    Delta(delta.PeakImpulse, now.PeakImpulse, then.PeakImpulse) &&
                    Delta(delta.PeakLandingImpulse, now.PeakLandingImpulse, then.PeakLandingImpulse),
                    "lab comparison signed contacts and landing differences match observations");
            }
            Top(comparison.A, current.Report.A, pinned.Report.A, current.StateA, pinned.StateA);
            Top(comparison.B, current.Report.B, pinned.Report.B, current.StateB, pinned.StateB);
            Check(comparison.TopContactsDelta == current.Report.TopContacts - pinned.Report.TopContacts &&
                comparison.WallContactsDelta == current.Report.WallContacts - pinned.Report.WallContacts &&
                comparison.CollisionCountDelta == current.Report.CollisionCount - pinned.Report.CollisionCount &&
                Delta(comparison.PeakImpulseDelta, current.Report.PeakImpulse, pinned.Report.PeakImpulse),
                "lab comparison total contact differences match measured reports");
        }

        IEnumerator LoadQaLabPreset(int slot)
        {
            for (int i = 0; i < LabPreset.SlotCount && Field<int>(game, "_labPresetSlot") != slot; i++)
                yield return Click("Cycle preset slot");
            var preset = profile.GetLabPreset(slot, catalog);
            Check(preset != null && Field<int>(game, "_labPresetSlot") == slot, "saved experiment slot selected");
            yield return Click("Load lab preset");
            Check(SamePreset(preset, SnapshotLab()), "experiment loads persisted inputs through UI");
        }

        IEnumerator ValidateLabComparison(float scale, string screenshot)
        {
            phase = "lab measured comparison " + scale.ToString("P0");
            var persisted = ProfileFileSnapshot();
            var archives = ArchivedIds();
            var competitiveMatch = Field<BattleMatch>(game, "_match");
            var selected = Field<TopPart[]>(game, "_selected").ToArray();
            var stadium = Field<StadiumDefinition>(game, "_stadium");
            var mode = Field<MatchMode>(game, "_mode");
            int balance = profile.Balance, xp = profile.Experience, ledger = profile.Transactions.Length;
            yield return Click("Simulation lab");
            yield return LoadQaLabPreset(0);
            var inputs = SnapshotLab();
            yield return Click("Inspect initial pose");
            var match = Field<BattleMatch>(game, "_labMatch");
            Check(match != null && match.Simulation.Elapsed == 0f && Field<bool>(game, "_labPaused"),
                "comparison experiment starts at actual paused initial pose");
            yield return LabAdvanceSecond(match);
            yield return OpenMeasuredLabReport(match, inputs);
            var observed = Field<LabObservation>(game, "_labObservation");
            yield return Click("Pin baseline");
            var pinned = Field<LabObservation>(game, "_labBaseline");
            Check(pinned != null && pinned.Tick == 240 && JsonUtility.ToJson(pinned.Report) == JsonUtility.ToJson(observed.Report) &&
                SamePreset(pinned.Inputs, inputs), "pin stores detached measured one-second baseline");
            yield return ReturnToMeasuredLab(match);
            yield return LabAdvanceSecond(match);
            yield return OpenMeasuredLabReport(match, inputs);
            var later = Field<LabObservation>(game, "_labObservation");
            var unequal = Field<LabComparison>(game, "_labComparison");
            Check(!unequal.MatchedElapsed && unequal.SameInputs && unequal.SamePhysics &&
                unequal.BothUnsteered && later.Tick == 480 && pinned.Tick == 240 &&
                !string.IsNullOrEmpty(unequal.DurationWarning) &&
                Field<string>(hud, "currentBody").Contains(unequal.DurationWarning),
                "unequal-time comparison explicitly warns and retains original pin");
            CheckLabDeltas(later, pinned, unequal);
            yield return ReturnToMeasuredLab(match);
            yield return Click("Lab setup");
            yield return Click("Inspect initial pose");
            var repeated = Field<BattleMatch>(game, "_labMatch");
            Check(repeated != match && repeated.Simulation.Elapsed == 0f, "comparison rerun starts fresh experiment");
            yield return LabAdvanceSecond(repeated);
            yield return OpenMeasuredLabReport(repeated, inputs);
            var same = Field<LabObservation>(game, "_labObservation");
            var sameComparison = Field<LabComparison>(game, "_labComparison");
            Check(sameComparison.MatchedElapsed && sameComparison.SameInputs && sameComparison.SamePhysics &&
                sameComparison.BothUnsteered && JsonUtility.ToJson(same.Report) == JsonUtility.ToJson(pinned.Report) &&
                same.StateA.Equals(pinned.StateA) && same.StateB.Equals(pinned.StateB),
                "same-input neutral rerun reproduces pinned measured state at same tick");
            CheckLabDeltas(same, pinned, sameComparison);
            yield return ReturnToMeasuredLab(repeated);
            yield return Click("Lab setup");
            yield return LoadQaLabPreset(1);
            var otherInputs = SnapshotLab();
            Check(!SamePreset(inputs, otherInputs), "different saved experiment inputs selected");
            yield return Click("Inspect initial pose");
            var different = Field<BattleMatch>(game, "_labMatch");
            yield return LabAdvanceSecond(different);
            yield return OpenMeasuredLabReport(different, otherInputs);
            var comparison = Field<LabComparison>(game, "_labComparison");
            var current = Field<LabObservation>(game, "_labObservation");
            Check(comparison.MatchedElapsed && !comparison.SameInputs && !comparison.SamePhysics &&
                comparison.BothUnsteered && current.Tick == pinned.Tick &&
                JsonUtility.ToJson(current.Report) != JsonUtility.ToJson(pinned.Report), "different preset produces measured matched-time comparison");
            CheckLabDeltas(current, pinned, comparison);
            Check(Mathf.Approximately(Field<float>(hud, "hudScale"), scale), "comparison report rendered at requested scale");
            yield return Capture(screenshot, eighth: true);
            yield return Click("Clear baseline");
            Check(Field<LabObservation>(game, "_labBaseline") == null &&
                Field<LabComparison>(game, "_labComparison") == null, "clear baseline removes session comparison");
            yield return ReturnToMeasuredLab(different);
            yield return Click("Lab setup");
            yield return LoadQaLabPreset(0);
            yield return Click("Main menu");
            Check(ProfileFileSnapshot() == persisted && archives.SequenceEqual(ArchivedIds()) &&
                Field<BattleMatch>(game, "_match") == competitiveMatch &&
                Field<TopPart[]>(game, "_selected").SequenceEqual(selected) &&
                Field<StadiumDefinition>(game, "_stadium") == stadium && Field<MatchMode>(game, "_mode") == mode &&
                profile.Balance == balance && profile.Experience == xp && profile.Transactions.Length == ledger,
                "session-only lab comparisons leave competitive state, profile and archive untouched");
        }

        IEnumerator ValidateNavigation()
        {
            var events = EventSystem.current;
            Check(events != null, "menu EventSystem active");
            var play = Buttons().Single(b => CaptionMatches(b, "Play"));
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)play.transform;
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(play.transform),
                "real HUD raycast hits visible Play button");
            pointer.pointerCurrentRaycast = hits[0];
            var target = hits[0].gameObject;
            var pressed = ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
            Check(pressed == play.gameObject, "pointer down routed to actual Play button");
            ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return null;
            Check(ScreenName == "Configuration" && Field<MatchMode>(game, "_mode") == MatchMode.SinglePlayer,
                "pointer click navigated to single-player configuration");
            Check(catalog.PartsOf(PartKind.Ratchet).Count(p => profile.Owns(p.Id)) == 1,
                "fresh profile has a single owned ratchet");
            CheckDisabledAction("Next ratchet", "Only one owned choice. Earn or buy more in Shop.");
            CheckVisibleAction("Start battle");
            yield return PointerClickVisible("Select stadium");
            Check(ScreenName == "Stadium", "visible stadium selector opens arena setup");
            yield return PointerClickVisible("Confirm arena");
            Check(ScreenName == "Intro", "visible arena confirmation opens opponent introduction");
            CheckVisibleAction("Prepare launch");
            yield return Click("Main menu");
            if (!Application.isFocused)
            {
                Debug.LogWarning(Prefix + " SKIP physical-style keyboard menu navigation: player is not focused");
                yield break;
            }
            Check(events.currentSelectedGameObject != null && events.currentSelectedGameObject.GetComponent<Button>() != null &&
                CaptionMatches(events.currentSelectedGameObject.GetComponent<Button>(), "Play"), "menu keyboard starts on Play");
            yield return KeyPress(Key.DownArrow);
            var selected = events.currentSelectedGameObject;
            Check(selected != null && selected.GetComponent<Button>() != null &&
                CaptionMatches(selected.GetComponent<Button>(), "Practice"), "Down arrow moves focus to Practice");
            yield return KeyPress(Key.Enter);
            Check(ScreenName == "Configuration" && Field<MatchMode>(game, "_mode") == MatchMode.Practice,
                "Enter submits focused Practice button");
            yield return Click("Main menu");
        }

        PointerEventData CheckVisibleAction(string caption)
        {
            var button = Buttons().Single(b => CaptionMatches(b, caption));
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var events = EventSystem.current;
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            if(OutcomeRequested) Debug.Log(Prefix + " RAYCAST action=" + caption + " at=" + pointer.position +
                " hits=" + string.Join(",",hits.Take(4).Select(h=>h.gameObject.name)));
            Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(button.transform),
                "visible unscrolled action raycast: " + caption);
            pointer.pointerCurrentRaycast = hits[0];
            return pointer;
        }

        IEnumerator PointerClickVisible(string caption)
        {
            var pointer = CheckVisibleAction(caption);
            var target = pointer.pointerCurrentRaycast.gameObject;
            var button = Buttons().Single(b => CaptionMatches(b, caption));
            var pressed = ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
            Check(pressed == button.gameObject, "pointer down routed to " + caption);
            ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return null;
        }

        // Local HUD navigation/inspection must not invoke gameplay or mutate
        // the persistent profile, replay archive, or authoritative match.
        string ProfileFileSnapshot() => File.Exists(ProfilePath) ? File.ReadAllText(ProfilePath) : null;
        string[] ArchivedIds() => archive.List().Select(r => r.Id).OrderBy(id => id).ToArray();

        IEnumerator ValidateLabNavigation(string screenshot, float scale)
        {
            Check(Mathf.Approximately(Field<float>(hud, "hudScale"), scale) &&
                Field<bool>(hud, "labNavigationEnabled"), "compact lab navigation enabled at requested HUD scale");
            var before = SnapshotLab();
            var persisted = ProfileFileSnapshot();
            var archives = ArchivedIds();
            var labels = Field<List<string>>(hud, "currentActions").ToArray();
            CheckVisibleAction("Run lab");
            CheckVisibleAction("Inspect initial pose");
            foreach (var group in new[] {
                (label: "Presets", target: "Cycle preset slot"),
                (label: "Loadouts", target: "Cycle lab arena"),
                (label: "Launch inputs", target: "Lab RPM +")
            })
            {
                yield return PointerClickVisible(group.label);
                CheckFocusedAction(group.target);
                CheckVisibleAction(group.target);
                if(group.label=="Launch inputs")CheckVisibleAction("Lab RPM -");
                if(group.label=="Loadouts")CheckVisibleAction("Cycle lab blade");
                CheckVisibleAction("Run lab");
                CheckVisibleAction("Inspect initial pose");
                Check(ScreenName == "LabSetup" && SamePreset(before, SnapshotLab()) &&
                    labels.SequenceEqual(Field<List<string>>(hud, "currentActions")),
                    "lab group jump retains every action and configuration: " + group.label);
            }
            yield return Capture(screenshot, seventh: true);
            yield return PointerClickVisible("Overview");
            CheckFocusedAction("Overview");
            var viewport = Field<RectTransform>(hud, "viewport");
            var body = Field<Text>(hud, "menuBody");
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, body.rectTransform);
            Check(bounds.max.y <= viewport.rect.yMax + 2f && bounds.max.y >= viewport.rect.yMin - 2f &&
                body.text == Field<string>(hud, "currentBody"), "Overview scroll reaches original full lab description");
            yield return PointerClickVisible("Presets");
            CheckFocusedAction("Cycle preset slot");
            CheckVisibleAction("Cycle preset slot");
            Check(SamePreset(before, SnapshotLab()) && persisted == ProfileFileSnapshot() &&
                archives.SequenceEqual(ArchivedIds()), "local lab navigation leaves settings, saves and archive unchanged");
        }

        IEnumerator ValidateResultInspection(string screenshot, float scale, string restoredScreenshot=null, bool seventh=true)
        {
            var match = Field<BattleMatch>(game, "_match");
            var arena = Field<ArenaPresentation>(game, "_arena");
            var stage = Field<Transform>(arena, "_stage");
            var rootA = Field<Transform>(arena, "_a");
            var rootB = Field<Transform>(arena, "_b");
            var beforeA = match.Simulation.A;
            var beforeB = match.Simulation.B;
            var terminalStates = Enumerable.Range(0,match.Count).Select(match.Simulation.GetState).ToArray();
            Transform[] indexedRoots = null;
            if(match.Count>2)
            {
                var visuals=Field<Array>(arena,"_indexed");
                Check(visuals!=null&&visuals.Length==match.Count&&arena.VisualCount==match.Count,
                    "inspection actual indexed presentation matches finished roster");
                indexedRoots=visuals.Cast<object>().Select(v=>Field<Transform>(v,"Root")).ToArray();
                Check(indexedRoots.All(r=>r&&r.gameObject.activeInHierarchy)&&
                    indexedRoots.Distinct().Count()==match.Count,
                    "inspection retains all distinct actual competitor roots");
            }
            float elapsed = match.Simulation.Elapsed;
            var id = Field<string>(game, "_matchId");
            var title = Field<string>(hud, "currentTitle");
            var body = Field<string>(hud, "currentBody");
            var labels = Field<List<string>>(hud, "currentActions").ToArray();
            var persisted = ProfileFileSnapshot();
            var archives = ArchivedIds();
            int balance = profile.Balance, xp = profile.Experience, history = profile.History.Length, ledger = profile.Transactions.Length;
            Check(ScreenName == "Results" && match.Finished && stage.gameObject.activeInHierarchy &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), scale), "actual result arena ready for inspection at requested scale");
            yield return PointerClickVisible("Inspect arena");
            Check(ScreenName == "Results" && Field<bool>(hud, "inspectingArena") && arena.ResultInspectionActive &&
                !Field<RectTransform>(hud, "menuShell").gameObject.activeInHierarchy &&
                !Field<Image>(hud, "menuBackdrop").enabled && stage.gameObject.activeInHierarchy,
                "local inspection hides modal and backdrop and activates terminal arena camera");
            CheckFocusedAction("Return to results view");
            Check(!HasButton("Replay") && !HasButton("Match analytics"), "hidden results actions are not interactable while inspecting");
            var camera = Field<Camera>(arena, "_camera");
            Vector3 a = camera.WorldToViewportPoint(rootA.position), b = camera.WorldToViewportPoint(rootB.position);
            bool InView(Vector3 p) => p.z > 0f && p.x >= 0f && p.x <= 1f && p.y >= 0f && p.y <= 1f;
            Check(InView(a) && InView(b), "inspection camera frames both actual final top roots");
            if(indexedRoots!=null)
            {
                Check(arena.ResultInspectionSlot<0,"inspection uses all-slot indexed framing");
                for(int slot=0;slot<indexedRoots.Length;slot++)
                    Check(InView(camera.WorldToViewportPoint(indexedRoots[slot].position)),
                        "inspection camera frames actual indexed final top root "+slot);
                Check(terminalStates.SequenceEqual(Enumerable.Range(0,match.Count).Select(match.Simulation.GetState)),
                    "indexed inspection preserves every authoritative terminal state");
            }
            float rimRadius=match.Simulation.Arena.Radius*10f;
            float rimHeight=arena.DebugSurfaceHeight(rimRadius)+match.Simulation.Arena.WallHeight*10f;
            Check(Enumerable.Range(0,48).All(i=>{
                float angle=i*2*Mathf.PI/48;
                return InView(camera.WorldToViewportPoint(new Vector3(rimRadius*Mathf.Cos(angle),rimHeight,rimRadius*Mathf.Sin(angle))));
            }),"inspection retains actual arena rim in view");
            yield return Capture(screenshot, seventh: seventh);
            yield return PointerClickVisible("Return to results view");
            Check(ScreenName == "Results" && !Field<bool>(hud, "inspectingArena") && !arena.ResultInspectionActive &&
                Field<RectTransform>(hud, "menuShell").gameObject.activeInHierarchy &&
                Field<Image>(hud, "menuBackdrop").enabled && title == Field<string>(hud, "currentTitle") &&
                body == Field<string>(hud, "currentBody") && labels.SequenceEqual(Field<List<string>>(hud, "currentActions")),
                "return restores original results title, telemetry and all actions");
            CheckFocusedAction("Inspect arena");
            CheckVisibleAction("Replay");
            CheckVisibleAction("Match analytics");
            yield return Capture(restoredScreenshot ?? (scale < 1.1f ? "12-results-restored-100" : "17-results-restored-125"), seventh: seventh);
            Check(Field<BattleMatch>(game, "_match") == match && match.Simulation.Elapsed == elapsed &&
                Field<string>(game, "_matchId") == id && match.Simulation.A.Equals(beforeA) && match.Simulation.B.Equals(beforeB),
                "inspection never advances or replaces authoritative finished match");
            if(indexedRoots!=null)
                Check(match.Count==terminalStates.Length&&terminalStates.SequenceEqual(
                    Enumerable.Range(0,match.Count).Select(match.Simulation.GetState)),
                    "indexed inspection and return preserve every authoritative terminal state");
            Check(profile.Balance == balance && profile.Experience == xp && profile.History.Length == history &&
                profile.Transactions.Length == ledger && persisted == ProfileFileSnapshot() && archives.SequenceEqual(ArchivedIds()),
                "inspection and return leave rewards, profile and archive untouched");
        }

        IEnumerator ValidateReplayInspection(bool saved)
        {
            var playback = Field<MatchReplay>(game, "_playback");
            var persisted = ProfileFileSnapshot();
            var archives = ArchivedIds();
            var liveMatch = Field<BattleMatch>(game, "_match");
            float liveElapsed = liveMatch == null ? 0f : liveMatch.Simulation.Elapsed;
            int balance = profile.Balance, xp = profile.Experience, ledger = profile.Transactions.Length;
            Check(ScreenName == "Replay" && Field<bool>(game, "_archivePlayback") == saved && playback != null,
                "replay inspection uses requested actual recording");
            yield return Click("Replay restart");
            Check(Field<bool>(game, "_replayPaused") && Mathf.Approximately(Field<float>(game, "_replayTime"), 0f),
                "inspection starts from paused replay at zero");
            yield return PointerClickVisible("Replay previous 5s");
            Check(Field<bool>(game, "_replayPaused") && Mathf.Approximately(Field<float>(game, "_replayTime"), 0f),
                "previous seek clamps to zero");
            yield return PointerClickVisible("Replay next 5s");
            float expected = Mathf.Min(5f, playback.Duration);
            Check(Field<bool>(game, "_replayPaused") && Mathf.Abs(Field<float>(game, "_replayTime") - expected) < .001f,
                "next seek pauses at recorded five-second position");
            yield return PointerClickVisible("Replay inspection");
            Check(Field<bool>(game, "_replayInspect") && Field<bool>(game, "_replayPaused") &&
                Mathf.Abs(Field<float>(game, "_replayTime") - expected) < .001f, "inspection shows paused sought recording without stepping");
            if (!saved) yield return Capture("15-replay-inspection", seventh: true);
            var arena = Field<ArenaPresentation>(game, "_arena");
            var sample = playback.SampleAt(expected);
            Check(Field<TopState>(arena, "_lastA").Equals(sample.A) && Field<TopState>(arena, "_lastB").Equals(sample.B),
                "inspection presentation renders authoritative sampled replay states");
            string status = Field<Text>(hud, "battleStatus").text;
            var data = playback.InspectAt(expected);
            Check(status.Contains(data.IsExactSample ? "Recorded state" : $"Interpolated {data.SampleBeforeTime:F2}–{data.SampleAfterTime:F2}s") &&
                status.Contains($"Energy {sample.A.Energy:F3}/{sample.B.Energy:F3} J • wobble {sample.A.Wobble:F1}/{sample.B.Wobble:F1}°") &&
                status.Contains(data.HasVerticalState ?
                    $"height {sample.A.Height*1000:F1}/{sample.B.Height*1000:F1} mm • gyro {sample.A.GyroSupport:P0}/{sample.B.GyroSupport:P0} • landings {sample.A.LandingCount}/{sample.B.LandingCount}" :
                    "Vertical/steering history unavailable"), "replay inspection HUD reflects actual sampling and measured vertical/energy state");
            int tops = 0, walls = 0;
            float peak = 0f;
            for (int i = 0; i < playback.CollisionCount; i++)
            {
                var contact = playback.GetCollision(i);
                if (contact.Time > expected) break;
                if (contact.B == -1) walls++; else tops++;
                peak = Mathf.Max(peak, contact.Impulse);
            }
            Check(status.Contains(data.HasCollisionTrack ?
                $"Recorded top/wall {tops}/{walls}{(data.ContactsLowerBound ? " (lower bounds)" : "")} • peak {peak:F3} N·s" :
                "Contact track unavailable"), "replay inspection HUD contact evidence matches recorded prefix, not fabricated events");
            for (int i = 0; i < Mathf.CeilToInt(playback.Duration / 5f) + 1 && expected < playback.Duration; i++)
            {
                yield return Click("Replay next 5s");
                expected = Mathf.Min(expected + 5f, playback.Duration);
                Check(Mathf.Abs(Field<float>(game, "_replayTime") - expected) < .001f, "seek advances bounded recorded time");
            }
            Check(Mathf.Approximately(Field<float>(game, "_replayTime"), playback.Duration),
                "replay seek clamps exactly to terminal recorded time");
            yield return Click("Replay next 5s");
            Check(Field<bool>(game, "_replayPaused") && Mathf.Approximately(Field<float>(game, "_replayTime"), playback.Duration),
                "seek beyond terminal time remains clamped and paused");
            yield return Click("Replay previous 5s");
            Check(Mathf.Abs(Field<float>(game, "_replayTime") - Mathf.Max(0f, playback.Duration - 5f)) < .001f,
                "backward seek from terminal time uses recording");
            yield return Click("Replay inspection");
            Check(!Field<bool>(game, "_replayInspect") && Field<bool>(game, "_replayPaused"),
                "inspection toggle exits telemetry without resuming");
            yield return Click("Replay restart");
            Check(Mathf.Approximately(Field<float>(game, "_replayTime"), 0f) && Field<MatchReplay>(game, "_playback") == playback,
                "inspection returns to unchanged recording and original restart behavior");
            Check(Field<BattleMatch>(game, "_match") == liveMatch &&
                (liveMatch == null || liveMatch.Simulation.Elapsed == liveElapsed) && profile.Balance == balance &&
                profile.Experience == xp && profile.Transactions.Length == ledger &&
                persisted == ProfileFileSnapshot() && archives.SequenceEqual(ArchivedIds()),
                "replay inspection and seeks do not alter live match, rewards, profile or archive");
        }

        IEnumerator ValidateLab()
        {
            int balance = profile.Balance, experience = profile.Experience, wins = profile.Wins, losses = profile.Losses;
            var transactions = profile.Transactions.Select(t => t.Id).ToArray();
            var history = profile.History.Select(h => h.MatchId).ToArray();
            var owned = profile.Inventory;
            var equipped = profile.Equipped;
            var direction = profile.EquippedDirection;
            var replays = archive.List().Select(r => r.Id).OrderBy(id => id).ToArray();
            var selected = Field<TopPart[]>(game, "_selected").Select(p => p.Id).ToArray();
            yield return Click("Simulation lab");
            Check(ScreenName == "LabSetup", "lab setup opened");
            CheckVisibleAction("Run lab");
            CheckVisibleAction("Inspect initial pose");
            yield return ValidateLabNavigation("13-lab-launch-inputs-100", 1f);
            Check(Mathf.Approximately(Field<float>(game, "_labQuality"), .85f) &&
                Mathf.Approximately(Field<float>(game, "_labRivalQuality"), .85f), "lab defaults to independent 85% launch qualities");
            var initialArena = Field<StadiumDefinition>(game, "_labStadium");
            yield return Click("Cycle lab arena");
            Check(Field<StadiumDefinition>(game, "_labStadium") != initialArena, "lab arena changes independently");
            CheckFocusedAction("Cycle lab arena");
            var locked = catalog.PartsOf(PartKind.Blade).FirstOrDefault(p => !profile.Owns(p.Id));
            Check(locked != null, "unowned blade available for lab isolation test");
            for (int i = 0; i < catalog.Parts.Length && Field<TopPart[]>(game, "_labA")[0] != locked; i++)
                yield return Click("Cycle lab blade");
            Check(Field<TopPart[]>(game, "_labA")[0] == locked && !profile.Owns(locked.Id), "lab can preview locked part without ownership");
            var oldRival = Field<TopPart[]>(game, "_labB")[0];
            yield return Click("Cycle lab opponent");
            Check(Field<TopPart[]>(game, "_labB")[0] != oldRival, "lab rival build changes independently");
            float rpm = Field<float>(game, "_labRpm"), rivalRpm = Field<float>(game, "_labRivalRpm");
            yield return Click("Lab RPM +");
            yield return Click("Rival RPM -");
            Check(Mathf.Approximately(Field<float>(game, "_labRpm"), Mathf.Min(BattleTuning.Current.MaxLaunchRpm, rpm + 50)) &&
                Mathf.Approximately(Field<float>(game, "_labRivalRpm"), Mathf.Max(650, rivalRpm - 50)), "explicit lab RPM controls");
            rpm = Field<float>(game, "_labRpm");
            rivalRpm = Field<float>(game, "_labRivalRpm");
            Check(Mathf.Approximately(Field<float>(game, "_labQuality"), .85f) &&
                Mathf.Approximately(Field<float>(game, "_labRivalQuality"), .85f), "changing lab RPM does not change either quality");
            yield return Click("Cycle lab quality");
            Check(Mathf.Approximately(Field<float>(game, "_labQuality"), 1f) &&
                Mathf.Approximately(Field<float>(game, "_labRivalQuality"), .85f), "player quality cycles without changing rival");
            yield return Click("Cycle rival quality");
            yield return Click("Cycle rival quality");
            Check(Mathf.Approximately(Field<float>(game, "_labQuality"), 1f) &&
                Mathf.Approximately(Field<float>(game, "_labRivalQuality"), .5f), "rival quality cycles independently");
            Check(Mathf.Approximately(Field<float>(game, "_labRpm"), rpm) &&
                Mathf.Approximately(Field<float>(game, "_labRivalRpm"), rivalRpm), "quality changes preserve explicit RPM");
            yield return Click("Lab tilt +");
            yield return Click("Lab aim +");
            yield return Click("Toggle lab spin");
            int spawn = Field<int>(game, "_labSpawn");
            yield return Click("Cycle lab spawns");
            Check(Field<int>(game, "_labSpawn") != spawn, "lab spawn pattern changed");
            for (int i = 0; i < 2 && Field<int>(game, "_labSpawn") != 2; i++)
                yield return Click("Cycle lab spawns");
            Check(Field<int>(game, "_labSpawn") == 2, "offset approach spawn selected");
            yield return Click("Toggle rival spin");
            yield return Click("Rival tilt +");
            yield return Click("Rival tilt +");
            yield return Click("Rival aim -");
            Check(Field<SpinDirection>(game, "_labRivalDirection") == SpinDirection.Left &&
                Mathf.Approximately(Field<float>(game, "_labRivalTilt"), 12f) &&
                Mathf.Approximately(Field<float>(game, "_labRivalAim"), -5f) &&
                Mathf.Approximately(Field<float>(game, "_labTilt"), 10f) &&
                Mathf.Approximately(Field<float>(game, "_labAim"), 5f),
                "rival spin, tilt and aim are independently configurable");
            CheckFocusedAction("Rival aim -");
            yield return ValidateLabPresets();
            CheckVisibleAction("Run lab");
            CheckVisibleAction("Inspect initial pose");
            yield return Capture("06-lab-setup", true);
            yield return Click("Run lab");
            Check(ScreenName == "LabRunning", "lab simulation running");
            yield return Click("Lab pause");
            var lab = Field<BattleMatch>(game, "_labMatch");
            Check(lab != null && Field<bool>(game, "_labPaused"), "lab paused");
            yield return Click("Lab setup");
            yield return Click("Inspect initial pose");
            lab = Field<BattleMatch>(game, "_labMatch");
            Check(ScreenName == "LabRunning" && lab != null && Field<bool>(game, "_labPaused") &&
                lab.Simulation.Elapsed == 0f, "inspect initial pose starts paused at exactly time zero");
            yield return Capture("07-lab-inspect", true);
            var first = lab.Replay[0];
            Check(Mathf.Approximately(first.A.Rpm, Field<float>(game, "_labRpm")) &&
                Mathf.Approximately(first.B.Rpm, Field<float>(game, "_labRivalRpm")), "lab replay initial state matches explicit RPM");
            float expectedStabilityA = Mathf.Clamp01(.76f + .24f * Field<float>(game, "_labQuality") - .008f * Field<float>(game, "_labTilt"));
            float expectedStabilityB = Mathf.Clamp01(.76f + .24f * Field<float>(game, "_labRivalQuality") - .008f * Field<float>(game, "_labRivalTilt"));
            Check(Mathf.Approximately(first.A.Stability, expectedStabilityA) &&
                Mathf.Approximately(first.B.Stability, expectedStabilityB) &&
                Mathf.Approximately(lab.Simulation.A.Stability, expectedStabilityA) &&
                Mathf.Approximately(lab.Simulation.B.Stability, expectedStabilityB),
                "independent lab qualities affect actual initial stability");
            var a = Field<TopPart[]>(game, "_labA");
            var b = Field<TopPart[]>(game, "_labB");
            var arena = Field<StadiumDefinition>(game, "_labStadium").Spec;
            int pattern = Field<int>(game, "_labSpawn");
            float separation = pattern == 1 ? (a[0].Radius + b[0].Radius) * .65f : arena.Radius * .55f;
            var expectedA = new Vector2(-separation, pattern == 2 ? arena.Radius * .22f : 0);
            var expectedB = new Vector2(separation, pattern == 2 ? arena.Radius * .22f : 0);
            Check((first.A.Position - expectedA).magnitude < .001f && (first.B.Position - expectedB).magnitude < .001f &&
                (lab.Simulation.A.Position - expectedA).magnitude < .001f &&
                (lab.Simulation.B.Position - expectedB).magnitude < .001f,
                "lab initial state matches selected spawn positions");
            Check(lab.Simulation.SpecB.Direction == Field<SpinDirection>(game, "_labRivalDirection") &&
                Mathf.Approximately(first.B.Wobble, Field<float>(game, "_labRivalTilt") * .42f),
                "loaded rival spin and tilt reach live initial simulation");
            var inward = -expectedB.normalized;
            float angle = Field<float>(game, "_labRivalAim") * Mathf.Deg2Rad;
            var aimed = new Vector2(inward.x * Mathf.Cos(angle) - inward.y * Mathf.Sin(angle),
                inward.x * Mathf.Sin(angle) + inward.y * Mathf.Cos(angle));
            Check(Vector2.Dot(first.B.Velocity.normalized, aimed) > .9999f,
                "loaded rival aim reaches actual initial velocity");
            float elapsed = lab.Simulation.Elapsed;
            yield return null;
            Check(Mathf.Approximately(lab.Simulation.Elapsed, elapsed), "paused lab does not advance");
            yield return Click("Lab step");
            Check(Mathf.Abs(lab.Simulation.Elapsed - elapsed - BattleSimulation.FixedDelta) < .0001f, "lab advances exactly one fixed substep");
            yield return Click("Lab resume");
            float end = Time.realtimeSinceStartup + 3f;
            while (lab.Simulation.Elapsed <= elapsed + BattleSimulation.FixedDelta && Time.realtimeSinceStartup < end) yield return null;
            Check(lab.Simulation.Elapsed > elapsed + BattleSimulation.FixedDelta, "lab resumes real simulation");
            yield return Click("Lab restart");
            Check(Field<BattleMatch>(game, "_labMatch") != lab, "lab restart creates independent simulation");
            yield return Click("Lab setup");
            Check(ScreenName == "LabSetup" && Field<BattleMatch>(game, "_labMatch") == null, "lab setup disposes old simulation");
            yield return Click("Main menu");
            Check(ScreenName == "Menu" && profile.Balance == balance && profile.Experience == experience &&
                profile.Wins == wins && profile.Losses == losses && profile.Transactions.Select(t => t.Id).SequenceEqual(transactions) &&
                profile.History.Select(h => h.MatchId).SequenceEqual(history) && profile.Inventory.SequenceEqual(owned) &&
                profile.Equipped.SequenceEqual(equipped) && profile.EquippedDirection == direction &&
                Field<TopPart[]>(game, "_selected").Select(p => p.Id).SequenceEqual(selected) &&
                archive.List().Select(r => r.Id).OrderBy(id => id).SequenceEqual(replays),
                "lab leaves progression, inventory, equipment and replay archive untouched");
        }

        void CheckFocusedAction(string caption)
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            Check(selected != null && selected.GetComponent<Button>() != null &&
                CaptionMatches(selected.GetComponent<Button>(), caption), "lab focus retained: " + caption);
        }

        void CheckDisabledAction(string caption, string reason)
        {
            var buttons = hud.GetComponentsInChildren<Button>(false)
                .Where(b => b.isActiveAndEnabled && b.GetComponentsInChildren<Text>(false)
                    .Any(t => t.text == caption || t.text.StartsWith(caption + "\n", StringComparison.Ordinal))).ToArray();
            Check(buttons.Length == 1 && !buttons[0].IsInteractable(), "unavailable action visibly disabled: " + caption);
            Check(buttons[0].GetComponentsInChildren<Text>(false).Any(t => t.text.Contains(reason)),
                "disabled action explains why: " + caption);
        }

        LabPreset SnapshotLab()
        {
            var a = Field<TopPart[]>(game, "_labA");
            var b = Field<TopPart[]>(game, "_labB");
            return new LabPreset
            {
                BladeA = a[0].Id, RatchetA = a[1].Id, TipA = a[2].Id,
                BladeB = b[0].Id, RatchetB = b[1].Id, TipB = b[2].Id,
                StadiumId = Field<StadiumDefinition>(game, "_labStadium").Id,
                DirectionA = Field<SpinDirection>(game, "_labDirection"), DirectionB = Field<SpinDirection>(game, "_labRivalDirection"),
                RpmA = Field<float>(game, "_labRpm"), RpmB = Field<float>(game, "_labRivalRpm"),
                TiltA = Field<float>(game, "_labTilt"), TiltB = Field<float>(game, "_labRivalTilt"),
                AimA = Field<float>(game, "_labAim"), AimB = Field<float>(game, "_labRivalAim"),
                QualityA = Field<float>(game, "_labQuality"), QualityB = Field<float>(game, "_labRivalQuality"),
                Spawn = Field<int>(game, "_labSpawn")
            };
        }

        static bool SamePreset(LabPreset a, LabPreset b) => a != null && b != null &&
            JsonUtility.ToJson(a) == JsonUtility.ToJson(b);

        IEnumerator ValidateLabPresets()
        {
            var saved = new LabPreset[3];
            string independentPath = Path.Combine(RootPath, "LabPresetIndependent", "profile.json");
            var independent = new ProfileService(independentPath);
            Check(!independent.IsReadOnly && Field<int>(game, "_labPresetSlot") == 0,
                "fresh independent lab profile and first slot selected");
            for (int slot = 0; slot < 3; slot++)
            {
                Check(Field<int>(game, "_labPresetSlot") == slot && profile.GetLabPreset(slot, catalog) == null,
                    "fresh lab slot empty: " + slot);
                CheckDisabledAction("Load lab preset", "Save a preset in this slot first.");
                if (slot > 0)
                {
                    yield return Click("Cycle lab ratchet");
                    yield return Click("Cycle rival tip");
                    yield return Click("Lab RPM +");
                    yield return Click("Rival tilt +");
                    yield return Click("Rival aim -");
                    yield return Click("Cycle lab spawns");
                    CheckFocusedAction("Cycle lab spawns");
                }
                saved[slot] = SnapshotLab();
                yield return Click("Save lab preset");
                Check(SamePreset(saved[slot], profile.GetLabPreset(slot, catalog)) &&
                    SamePreset(saved[slot], new ProfileService(ProfilePath).GetLabPreset(slot, catalog)),
                    "explicit lab save matches runtime and disk slot: " + slot);
                Check(HasButton("Load lab preset") && Field<string>(hud, "currentBody").Contains("Preset saved."),
                    "saved lab slot exposes load and feedback");
                for (int previous = 0; previous < slot; previous++)
                    Check(SamePreset(saved[previous], profile.GetLabPreset(previous, catalog)), "saving slot preserves earlier slot");
                yield return Click("Cycle preset slot");
            }
            Check(Field<int>(game, "_labPresetSlot") == 0 && !SamePreset(saved[0], saved[1]) &&
                !SamePreset(saved[1], saved[2]) && !SamePreset(saved[0], saved[2]), "three distinct preset slots and cyclic selection");
            yield return Click("Reset lab inputs");
            var reset = SnapshotLab();
            Check(reset.RpmA == BattleTuning.Current.ReferenceRpm && reset.RpmB == BattleTuning.Current.ReferenceRpm && reset.QualityA == .85f && reset.QualityB == .85f &&
                reset.TiltA == 8 && reset.TiltB == 8 && reset.AimA == 0 && reset.AimB == 0 &&
                reset.DirectionA == SpinDirection.Right && reset.DirectionB == SpinDirection.Right && reset.Spawn == 0 &&
                reset.StadiumId == Field<StadiumDefinition>(game, "_stadium").Id &&
                new[] { reset.BladeA, reset.RatchetA, reset.TipA }.SequenceEqual(Field<TopPart[]>(game, "_selected").Select(p => p.Id)) &&
                new[] { reset.BladeB, reset.RatchetB, reset.TipB }.SequenceEqual(Field<TopPart[]>(game, "_opponent").Select(p => p.Id)),
                "reset restores default inputs and competitive templates without saving");
            yield return ValidateLabLimits();
            yield return Click("Main menu");
            yield return Click("Simulation lab");
            var disk = new ProfileService(ProfilePath);
            var other = new ProfileService(independentPath);
            for (int slot = 0; slot < 3; slot++)
            {
                Check(Field<int>(game, "_labPresetSlot") == slot &&
                    SamePreset(saved[slot], disk.GetLabPreset(slot, catalog)) &&
                    other.GetLabPreset(slot, catalog) == null, "lab preset survives menu/reload and is isolated by profile: " + slot);
                yield return Click("Load lab preset");
                Check(SamePreset(saved[slot], SnapshotLab()) &&
                    Field<string>(hud, "currentBody").Contains("Preset restored."), "UI restores every persisted lab parameter: " + slot);
                CheckFocusedAction("Load lab preset");
                yield return Click("Cycle preset slot");
            }
            // Restore the initial edited setup for the existing live inspection tests.
            yield return Click("Load lab preset");
            Check(SamePreset(saved[0], SnapshotLab()), "first saved scenario restored before real lab run");
        }

        IEnumerator ValidateLabLimits()
        {
            // Test bounded endpoints through actual actions, not direct writes.
            foreach (var limit in new[] {
                (action: "Lab RPM +", field: "_labRpm", value: BattleTuning.Current.MaxLaunchRpm, reason: "Maximum reached."),
                (action: "Rival RPM -", field: "_labRivalRpm", value: 650f, reason: "Minimum reached."),
                (action: "Lab tilt -", field: "_labTilt", value: 0f, reason: "Minimum reached."),
                (action: "Rival tilt +", field: "_labRivalTilt", value: 25f, reason: "Maximum reached."),
                (action: "Lab aim +", field: "_labAim", value: 45f, reason: "Maximum reached."),
                (action: "Rival aim -", field: "_labRivalAim", value: -45f, reason: "Minimum reached.")
            })
            {
                int maxSteps = limit.action.Contains("RPM")
                    ? Mathf.CeilToInt((BattleTuning.Current.MaxLaunchRpm - 650f) / 50f) + 1 : 20;
                for (int i = 0; i < maxSteps && HasButton(limit.action); i++) yield return Click(limit.action);
                Check(Mathf.Approximately(Field<float>(game, limit.field), limit.value),
                    "lab input reaches real bounded endpoint: " + limit.action);
                CheckDisabledAction(limit.action, limit.reason);
            }
            yield return Click("Reset lab inputs");
        }

        IEnumerator CheckResultConfigure(MatchMode mode, StadiumDefinition stadium)
        {
            var parts = Field<TopPart[]>(game, "_selected").ToArray();
            var direction = Field<SpinDirection>(game, "_direction");
            int balance = profile.Balance, history = profile.History.Length, ledger = profile.Transactions.Length;
            yield return Click("Configure");
            Check(ScreenName == "Configuration" && Field<MatchMode>(game, "_mode") == mode &&
                Field<StadiumDefinition>(game, "_stadium") == stadium &&
                Field<TopPart[]>(game, "_selected").SequenceEqual(parts) && Field<SpinDirection>(game, "_direction") == direction,
                "results Configure retains actual mode, arena and loadout: " + mode);
            Check(profile.Balance == balance && profile.History.Length == history && profile.Transactions.Length == ledger,
                "results Configure does not repeat rewards");
            CheckVisibleAction("Start battle");
            if (mode == MatchMode.Career) CheckCareerDifficulty((Difficulty)Mathf.Clamp(profile.CareerTier - 1, 0, 2), false);
        }

        void CheckCareerDifficulty(Difficulty difficulty, bool tournament)
        {
            Check(!HasButton("Change difficulty") && Field<string>(hud, "currentBody").Contains(
                "Difficulty: " + difficulty + " (set by " + (tournament ? "tournament round" : "career tier") + ")"),
                "career setup exposes actual fixed difficulty without ineffective change action");
        }

        void CheckMatchArena(StadiumDefinition stadium)
        {
            var match = Field<BattleMatch>(game, "_match");
            var arena = Field<ArenaPresentation>(game, "_arena");
            Check(Field<StadiumDefinition>(game, "_stadium") == stadium &&
                SameArena(match.Simulation.Arena, stadium.Spec) &&
                SameArena(Field<StadiumSpec>(arena, "_stadium"), stadium.Spec),
                "selected stadium reaches both actual physics and presentation");
        }

        static bool SameArena(StadiumSpec a, StadiumSpec b) =>
            Mathf.Approximately(a.Radius, b.Radius) && Mathf.Approximately(a.WallHeight, b.WallHeight) &&
            Mathf.Approximately(a.Friction, b.Friction) && Mathf.Approximately(a.Banking, b.Banking) &&
            Mathf.Approximately(a.Restitution, b.Restitution) && Mathf.Approximately(a.EscapeSpeed, b.EscapeSpeed);

        Transform PreviewRoot()
        {
            var preview = Field<ModelPreview>(game, "_preview");
            var root = Field<Transform>(preview, "_root");
            var camera = Field<Camera>(preview, "_camera");
            var texture = preview.Texture as RenderTexture;
            Check(root != null && root.gameObject.activeInHierarchy && camera != null && camera.enabled &&
                texture != null && texture.IsCreated() && camera.targetTexture == texture &&
                hud.GetComponentsInChildren<RawImage>(false).Any(i => i.texture == texture && i.isActiveAndEnabled),
                "live preview camera and created render texture bound to HUD");
            return root;
        }

        void CheckPreviewMeshes(GameObject source, Transform instance, string context)
        {
            Check(source != null && instance != null, "actual preview model available: " + context);
            var expected = source.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(m => m != null).ToArray();
            var actual = instance.GetComponentsInChildren<MeshFilter>(false).Where(f => f.sharedMesh != null &&
                f.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled).Select(f => f.sharedMesh).ToArray();
            Check(expected.Length > 0 && expected.Length == actual.Length &&
                expected.GroupBy(m => m).All(group => actual.Count(m => m == group.Key) == group.Count()),
                "preview uses actual imported shared meshes: " + context);
        }

        IEnumerator CheckPreviewRotation(Transform root, string context)
        {
            Quaternion before = root.rotation;
            float end = Time.realtimeSinceStartup + 2f;
            while (root && Quaternion.Angle(before, root.rotation) < .5f && Time.realtimeSinceStartup < end)
                yield return null;
            Check(root && root.gameObject.activeInHierarchy && Quaternion.Angle(before, root.rotation) >= .5f,
                "preview actually rotates over rendered frames: " + context);
        }

        IEnumerator ValidateModelPreview(GameObject model, string context)
        {
            var root = PreviewRoot();
            CheckPreviewMeshes(model, root, context);
            yield return CheckPreviewRotation(root, context);
        }

        void CheckAssemblyPreview(TopPart[] parts)
        {
            var root = PreviewRoot();
            Check(root.childCount == parts.Length, "assembled preview contains exactly three part holders");
            float height = 0f;
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                var holder = root.GetChild(parts.Length - 1 - i);
                Check(holder.name == parts[i].DisplayName && Mathf.Abs(holder.localPosition.y - height) < .0001f,
                    "preview holder matches selected part and stack height: " + parts[i].Id);
                CheckPreviewMeshes(parts[i].Model, holder, parts[i].Id);
                height += parts[i].Height;
            }
        }

        IEnumerator ValidateSelectors()
        {
            var original = Field<TopPart[]>(game, "_selected").ToArray();
            var equipped = profile.Equipped.ToArray();
            var direction = Field<SpinDirection>(game, "_direction");
            int balance = profile.Balance, ledger = profile.Transactions.Length;
            string[] actions = { "Next blade", "Next ratchet", "Next tip" };
            CheckAssemblyPreview(original);
            yield return CheckPreviewRotation(PreviewRoot(), "assembled top");
            for (int slot = 0; slot < actions.Length; slot++)
            {
                var owned = catalog.PartsOf((PartKind)slot).Where(p => profile.Owns(p.Id)).ToArray();
                Check(owned.Length >= 2, "selector has multiple legitimate owned choices: " + actions[slot]);
                for (int step = 0; step < owned.Length; step++)
                {
                    var before = Field<TopPart[]>(game, "_selected").ToArray();
                    var expected = owned[(Array.IndexOf(owned, before[slot]) + 1) % owned.Length];
                    var events = EventSystem.current;
                    var button = Buttons().Single(b => CaptionMatches(b, actions[slot]));
                    events.SetSelectedGameObject(button.gameObject);
                    ExecuteEvents.Execute(button.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
                    yield return null;
                    yield return null;
                    var after = Field<TopPart[]>(game, "_selected");
                    Check(after[slot] == expected && after[slot] != before[slot] && profile.Owns(after[slot].Id) &&
                        Enumerable.Range(0, before.Length).Where(i => i != slot).All(i => after[i] == before[i]),
                        "selector changes only intended slot to next owned part: " + actions[slot]);
                    var focused = events.currentSelectedGameObject;
                    Check(focused != null && focused.GetComponent<Button>() != null &&
                        CaptionMatches(focused.GetComponent<Button>(), actions[slot]),
                        "selector retains focus after rebuilding preview: " + actions[slot]);
                    CheckAssemblyPreview(after);
                }
                Check(Field<TopPart[]>(game, "_selected").SequenceEqual(original), "selector full cycle restores original configuration");
                yield return CheckPreviewRotation(PreviewRoot(), actions[slot]);
            }
            Check(profile.Equipped.SequenceEqual(equipped) && Field<SpinDirection>(game, "_direction") == direction &&
                profile.Balance == balance && profile.Transactions.Length == ledger,
                "preview selection does not buy or save equipment implicitly");
        }

        IEnumerator ValidateReducedMotionPreview()
        {
            CheckAssemblyPreview(Field<TopPart[]>(game, "_selected"));
            var root = PreviewRoot();
            Quaternion before = root.rotation;
            float end = Time.realtimeSinceStartup + .15f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Check(root && root.gameObject.activeInHierarchy && Quaternion.Angle(before, root.rotation) < .01f,
                "reduced motion stops preview auto-rotation while keeping imported meshes visible");
        }

        IEnumerator ValidateBlockedShop()
        {
            var blocked = catalog.Parts.Where(p => p && !profile.Owns(p.Id))
                .Select(p => (id: p.Id, name: p.DisplayName, price: p.Price, level: p.RequiredLevel))
                .Concat(catalog.Cosmetics.Where(c => c && !profile.Owns(c.Id))
                .Select(c => (id: c.Id, name: c.DisplayName, price: c.Price, level: c.RequiredLevel)))
                .Where(item => item.level > profile.Level || item.price > profile.Balance).ToArray();
            Check(blocked.Length > 0, "legitimate blocked shop offer available");
            int balance = profile.Balance, count = profile.Transactions.Length;
            var inventory = profile.Inventory.ToArray();
            foreach (var item in blocked)
            {
                yield return Click("Inspect: " + item.name);
                string body = Field<string>(hud, "currentBody");
                Check(Field<string>(hud, "currentTitle") == item.name && !HasButton("Confirm purchase") &&
                    body.Contains(item.price.ToString()) && body.Contains(item.level.ToString()),
                    "blocked shop offer displays price and level without purchase action: " + item.id);
                if (item.level > profile.Level)
                    Check(body.Contains($"Locked: reach level {item.level} (current {profile.Level})."),
                        "blocked shop displays exact level requirement: " + item.id);
                if (item.price > profile.Balance)
                    Check(body.Contains($"Insufficient SUPI: need {item.price-profile.Balance} more."),
                        "blocked shop displays exact missing SUPI: " + item.id);
                Check(profile.Balance == balance && profile.Transactions.Length == count &&
                    profile.Inventory.SequenceEqual(inventory) && !profile.Owns(item.id),
                    "blocked inspection leaves economy and ownership untouched: " + item.id);
                yield return Click("Shop");
            }
        }

        IEnumerator ValidateOrdinaryCareer()
        {
            var champion = profile.ActiveTournament;
            int championships = profile.CompletedTournaments, balance = profile.Balance, xp = profile.Experience;
            int history = profile.History.Length, wins = profile.CareerWins, losses = profile.CareerLosses;
            var before = profile.ChallengeProgress;
            var stadium = Field<StadiumDefinition>(game, "_stadium");
            var difficulty = (Difficulty)Mathf.Clamp(profile.CareerTier - 1, 0, 2);
            yield return Click("Career");
            yield return Click("Start career match");
            Check(ScreenName == "Configuration" && Field<MatchMode>(game, "_mode") == MatchMode.Career &&
                Field<TournamentRoundDefinition>(game, "_tournamentRound") == null,
                "ordinary career setup is independent of tournament");
            CheckCareerDifficulty(difficulty, false);
            yield return PointerClickVisible("Start battle");
            Check(ScreenName == "Launch", "ordinary career shortcut reaches launch");
            yield return Launch();
            CheckMatchArena(stadium);
            yield return AwaitResult(MatchMode.Career, difficulty);
            var match = Field<BattleMatch>(game, "_match");
            CheckCareerTitle(null);
            yield return CaptureCareer("ordinary-career-debrief");
            string id = Field<string>(game, "_matchId");
            if (match.Winner >= 0)
                Check(profile.History.Length == history + 1 && profile.History.Any(h => h.MatchId == id &&
                    h.Mode == MatchMode.Career && h.Win == (match.Winner == 0)) && profile.Balance > balance &&
                    profile.Experience > xp && profile.CareerWins == wins + (match.Winner == 0 ? 1 : 0) &&
                    profile.CareerLosses == losses + (match.Winner > 0 ? 1 : 0),
                    "ordinary career grants progression according to actual result");
            else
                Check(profile.History.Length == history && profile.Balance == balance && profile.Experience == xp &&
                    profile.CareerWins == wins && profile.CareerLosses == losses, "ordinary career draw grants no progression");
            Check(profile.CompletedTournaments == championships && profile.ActiveTournament.RunId == champion.RunId &&
                profile.ActiveTournament.Status == TournamentStatus.Champion &&
                profile.ActiveTournament.MatchIds.SequenceEqual(champion.MatchIds), "ordinary career leaves completed cup untouched");
            CheckScenarioProgress(before, match, Field<LaunchSignature>(game, "_launch").Quality, stadium.Id);
            Check(archive.TryLoad(id, out var saved) && saved.Metadata.Mode == MatchMode.Career &&
                saved.Metadata.StadiumId == stadium.Id, "ordinary career archived actual result");
            yield return ValidateAnalytics();
            yield return CheckResultConfigure(MatchMode.Career, stadium);
            yield return Click("Main menu");
        }

        IEnumerator BeginBattle(string action)
        {
            yield return Click(action);
            yield return Click("Select stadium");
            yield return Click("Confirm arena");
            yield return Launch();
        }

        IEnumerator Launch(bool championship = false, bool upright = false, bool poorTiming = false)
        {
            if (ScreenName != "Launch") yield return Click("Prepare launch");
            Check(ScreenName == "Launch", "launch screen entered");
            if (!VisualRequested && !OutcomeRequested && !MultiRequested && !LayoutRequested && screenshots.Count == 0) yield return Capture("01-launch");
            if (upright)
            {
                yield return HoldUntil(new[] { input.GetKey(CombatAction.TiltDown) },
                    () => Field<float>(game, "_tilt") <= .001f, "upright launch tilt", 3f);
                Check(Field<float>(game, "_tilt") <= .001f, "upright launch reached by held tilt key");
            }
            float end = Time.realtimeSinceStartup + 5;
            float target = poorTiming ? .19f : championship ? ChampionshipChargeMin : .77f;
            float upper = poorTiming ? .21f : championship ? ChampionshipChargeMax : .82f;
            while ((Field<float>(game, "_charge") < target || Field<float>(game, "_charge") > upper) &&
                Time.realtimeSinceStartup < end) yield return null;
            Check(Field<float>(game, "_charge") >= target && Field<float>(game, "_charge") <= upper, "launch timing gauge advanced");
            float displayedCharge = Field<float>(game, "_charge");
            float displayedTilt = Field<float>(game, "_tilt");
            float displayedAim = Field<float>(game, "_aim");
            yield return KeyPress(input.GetKey(CombatAction.Launch));
            Check(ScreenName == "Battle" || ScreenName == "Results", "keyboard launch started simulation");
            var actual = Field<LaunchSignature>(game, "_launch");
            Debug.Log(Prefix + " LAUNCH " + FormattableString.Invariant(
                $"displayedCharge={displayedCharge:F5} displayedTilt={displayedTilt:F3} displayedAim={displayedAim:F3} actualQuality={actual.Quality:F5} actualRpm={actual.Rpm:F2} actualTilt={actual.Angle:F3} actualAim={actual.Aim:F3}"));
            Check(Mathf.Abs(actual.Quality-Mathf.Clamp01(1-Mathf.Abs(displayedCharge-.8f)/.8f))<.0001f &&
                Mathf.Abs(actual.Angle-displayedTilt)<.0001f && Mathf.Abs(actual.Aim-displayedAim)<.0001f,
                "keyboard commits the displayed launch charge and pose");
            if (championship)
                Check(Field<LaunchSignature>(game, "_launch").Quality >= .95f &&
                    Mathf.Abs(Field<LaunchSignature>(game, "_launch").Angle - (upright ? 0f : 8f)) < .01f &&
                    Mathf.Abs(Field<LaunchSignature>(game, "_launch").Aim) < .01f, "championship launch uses real high-quality timing and planned tilt");
            if (poorTiming)
                Check(actual.Quality >= .23f && actual.Quality <= .27f &&
                    Mathf.Abs(actual.Angle - 8f) < .01f && Mathf.Abs(actual.Aim) < .01f,
                    "intentional objective miss uses real low-quality timing and neutral pose");
            if (!VisualRequested && !OutcomeRequested && !MultiRequested && !LayoutRequested && screenshots.Count == 1 && ScreenName == "Battle") yield return Capture("02-battle");
        }

        IEnumerator ValidateTacticalInput()
        {
            var match = Field<BattleMatch>(game, "_match");
            float end = Time.realtimeSinceStartup + 3f;
            while (!match.Simulation.A.Grounded && !match.Finished && Time.realtimeSinceStartup < end) yield return null;
            Check(!match.Finished && match.Simulation.A.Grounded, "tactical test starts on grounded spinning top");
            float before = match.Simulation.A.ControlEnergySpent;
            float until = match.Simulation.Elapsed + .25f;
            bool accepted = false;
            yield return HoldUntil(new[] { input.GetKey(CombatAction.BattleRight), input.GetKey(CombatAction.BattleUp) },
                () =>
                {
                    Vector2 control = match.Simulation.ControlA;
                    if (control.x > .65f && control.y > .65f && control.magnitude <= 1.001f) accepted = true;
                    return match.Simulation.Elapsed >= until || match.Finished;
                }, "diagonal tactical control", 5f);
            Check(accepted, "diagonal tactical input reaches authoritative simulation with bounded magnitude");
            Check(match.Simulation.A.ControlEnergySpent > before, "tactical input spends actual rotational energy");
            Check(match.Simulation.ControlA.sqrMagnitude < .0001f, "tactical release returns to neutral input");
            Debug.Log(Prefix + " TACTICAL " + FormattableString.Invariant(
                $"spentJ={match.Simulation.A.ControlEnergySpent-before:F6} simulationSeconds={match.Simulation.Elapsed:F3}"));
        }

        IEnumerator HoldUntil(Key[] keys, Func<bool> complete, string description, float timeout)
        {
            CheckQuiet(keys.All(k => !keyboard[k].isPressed), "QA held keys not neutral: " + description);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            float end = Time.realtimeSinceStartup + timeout;
            try
            {
                while (!keys.All(k => keyboard[k].isPressed) && Time.realtimeSinceStartup < end) yield return null;
                CheckQuiet(keys.All(k => keyboard[k].isPressed) && Keyboard.current == keyboard, "QA held input not delivered/current: " + description);
                while (!complete() && Time.realtimeSinceStartup < end) yield return null;
                CheckQuiet(complete(), "QA held input timed out: " + description);
            }
            finally { InputSystem.QueueStateEvent(keyboard, new KeyboardState()); }
            end = Time.realtimeSinceStartup + 3f;
            while (keys.Any(k => keyboard[k].isPressed) && Time.realtimeSinceStartup < end) yield return null;
            CheckQuiet(keys.All(k => !keyboard[k].isPressed), "QA held input release not delivered: " + description);
            yield return null;
            yield return null;
        }

        IEnumerator AwaitResult(MatchMode mode, Difficulty? difficulty = null)
        {
            float end = Time.realtimeSinceStartup + BattleDeadlineSeconds;
            bool spectatorCaptured=false;
            bool fast = FastRequested && (OfflineRequested || MultiRequested);
            var fastMatch = fast ? Field<BattleMatch>(game,"_match") : null;
            var fastTiming = fast ? Field<SimulationDebugView>(game,"_simulationDebug") : null;
            while (ScreenName != "Results")
            {
                if (Time.realtimeSinceStartup > end) throw new TimeoutException("Battle exceeded watchdog: " + mode);
                CheckQuiet(ScreenName == "Battle", "unexpected screen during battle: " + ScreenName);
                if(MultiRequested&&!spectatorCaptured)
                {
                    var live=Field<BattleMatch>(game,"_match");
                    if(live.Count>2&&live.IsEliminated(0)&&!live.Finished&&live.RemainingCount>1)
                    {
                        spectatorCaptured=true;
                        yield return null;
                        if(ScreenName=="Battle"&&!live.Finished)
                        {
                            Check(hud.GetComponentsInChildren<Text>(false).Any(t=>t.text.Contains("SPECTATING")),"actual local elimination shows spectator HUD while rivals continue");
                            yield return Capture((mode==MatchMode.Career?"career":"normal-"+live.Count)+"-spectating-"+Field<string>(game,"_matchId"));
                        }
                    }
                }
                // Only accelerate neutral waiting, after the real launch and live input/capture checks.
                // The normal coordinator still renders and completes the real match and persistence.
                if (fast && fastMatch != null && !fastMatch.Finished &&
                    ReferenceEquals(fastMatch,Field<BattleMatch>(game,"_match")) &&
                    fastMatch.Simulation.ControlA == Vector2.zero)
                {
                    for (int step=0;step<240&&!fastMatch.Finished;step++)
                    {
                        fastTiming.MeasureStep(fastMatch,1f/240f);
                        // Give the spectator HUD its normal frame before advancing further.
                        if (MultiRequested&&!spectatorCaptured&&fastMatch.Count>2&&fastMatch.IsEliminated(0)) break;
                    }
                }
                yield return null;
            }
            var match = Field<BattleMatch>(game, "_match");
            var meter = Field<FramePerformanceMeter>(game, "_framePerformance");
            var timing = Field<SimulationDebugView>(game, "_simulationDebug");
            Check(match.Finished && match.Reason != FinishReason.None && match.Simulation.Elapsed > 0, mode + " simulation completed");
            Check(meter.Count > 0 && meter.MeanMs > 0 && meter.Percentile(.95f) > 0, mode + " frame samples available");
            Check(timing.MeasuredSubsteps > 0 && timing.MeanSubstepMicroseconds > 0 && timing.PeakCallMilliseconds > 0,
                mode + " measured simulation timing available");
            Debug.Log(Prefix + " MATCH " + FormattableString.Invariant(
                $"mode={mode} difficulty={difficulty ?? profile.Settings.Difficulty} winner={match.Winner} reason={match.Reason} simulationSeconds={match.Simulation.Elapsed:F2} frames={meter.Count} meanFps={meter.MeanFps:F2} meanFrameMs={meter.MeanMs:F3} p95FrameMs={meter.Percentile(.95f):F3} substeps={timing.MeasuredSubsteps} meanSubstepUs={timing.MeanSubstepMicroseconds:F3} peakCallMs={timing.PeakCallMilliseconds:F3} competitors={match.Simulation.Count}"));
            if (!VisualRequested && mode == MatchMode.Practice && screenshots.Count < 3)
            {
                Check(screenshots.Count == 2, "practice launch and live battle captured");
                yield return Capture("03-results");
            }
        }

        string ScreenName => Field<object>(game, "_screen").ToString();
        IEnumerable<Button> Buttons() => hud.GetComponentsInChildren<Button>(false)
            .Where(b => b.isActiveAndEnabled && b.IsInteractable());
        static bool CaptionMatches(Button b, string caption) => b.GetComponentsInChildren<Text>(false).Any(t => t.text == caption);
        bool HasButton(string caption) => Buttons().Any(b => CaptionMatches(b, caption));
        string FindAction(string prefix) => Buttons().SelectMany(b => b.GetComponentsInChildren<Text>(false))
            .Select(t => t.text).First(s => s.StartsWith(prefix, StringComparison.Ordinal));

        IEnumerator Click(string caption)
        {
            var button = Buttons().SingleOrDefault(b => CaptionMatches(b, caption));
            Check(button != null, "UI action available: " + caption);
            button.onClick.Invoke();
            yield return null;
            yield return null;
        }

        IEnumerator KeyPress(Key key)
        {
            // Observe the actual queued edge at Input System update time, not a
            // guessed number of render frames. Never retry a delivered press:
            // that could hide double dispatch or a production input regression.
            bool pressed = false, released = false, currentAtPress = false;
            int pressFrame = -1;
            string before = InputDiagnostic(key);
            Action observe = () =>
            {
                if (!pressed && keyboard[key].isPressed && keyboard[key].wasPressedThisFrame)
                {
                    pressed = true;
                    currentAtPress = Keyboard.current == keyboard;
                    pressFrame = Time.frameCount;
                }
                else if (pressed && !keyboard[key].isPressed)
                    released = true;
            };
            CheckQuiet(keyboard.enabled && !keyboard[key].isPressed, "QA key not ready: " + before);
            InputSystem.onAfterUpdate += observe;
            try
            {
                float end = Time.realtimeSinceStartup + 3f;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                while (!pressed && Time.realtimeSinceStartup < end) yield return null;
                CheckQuiet(pressed && currentAtPress, "QA key edge not delivered/current: before=" + before +
                    " after=" + InputDiagnostic(key) + " pressed=" + pressed + " currentAtPress=" + currentAtPress);
                // Keep the key down through the frame in which the coordinator
                // polls wasPressedThisFrame, then release it once.
                yield return null;
                string down = InputDiagnostic(key);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                end = Time.realtimeSinceStartup + 3f;
                while (!released && Time.realtimeSinceStartup < end) yield return null;
                CheckQuiet(released, "QA key release not delivered: " + InputDiagnostic(key));
                yield return null;
                yield return null;
                Debug.Log(Prefix + " INPUT key=" + key + " edgeFrame=" + pressFrame +
                    " before=" + before + " down=" + down + " after=" + InputDiagnostic(key));
            }
            finally
            {
                InputSystem.onAfterUpdate -= observe;
            }
        }

        string InputDiagnostic(Key key)
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            string selectedLabel = selected ? string.Join("/", selected.GetComponentsInChildren<Text>(true).Select(t => t.text)) : "<none>";
            return "frame=" + Time.frameCount + " focus=" + Application.isFocused +
                " virtualEnabled=" + keyboard.enabled + " current=" + (Keyboard.current?.deviceId.ToString() ?? "<none>") +
                " expected=" + keyboard.deviceId + " held=" + keyboard[key].isPressed +
                " screen=" + ScreenName + " replayPaused=" + Field<bool>(game, "_replayPaused") +
                " inputSuppressed=" + input.IsInputSuppressed + " selected=" + selectedLabel;
        }

        static T Field<T>(object instance, string name)
        {
            if (instance == null) throw new InvalidOperationException("Missing object for " + name);
            var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(instance.GetType().Name, name);
            return (T)field.GetValue(instance);
        }

        static bool PathEquals(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
            StringComparison.OrdinalIgnoreCase);
        static void CheckQuiet(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
        }
        void Check(bool condition, string description)
        {
            CheckQuiet(condition, description);
            assertions++;
            Debug.Log(Prefix + " PASS " + description);
        }

        void CleanupInput()
        {
            try { inputIsolation?.Dispose(); }
            finally
            {
                inputIsolation = null;
                try { if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard); }
                finally
                {
                    keyboard = null;
                    if (qaKeyboardRegistered) { qaKeyboardRegistered = false; InputSystem.RemoveLayout(QaKeyboardLayout); }
                }
            }
        }

        void OnDestroy()
        {
            if (subscribedQuit) { Application.wantsToQuit -= TraceQuitRequest; subscribedQuit = false; }
            // Covers unexpected component destruction as well as normal Finish.
            try { CleanupInput(); }
            catch (Exception ex) { Debug.LogError(Prefix + " INPUT cleanup: " + ex); }
        }

        void Finish(bool success, string reason)
        {
            if (finished) return;
            success = RecordTerminal(success, reason);
            if (IsEditorLayoutRequested)
            {
                EditorLayoutSucceeded = success;
                return;
            }
            Application.Quit(success ? 0 : 1);
        }

        bool RecordTerminal(bool success, string reason)
        {
            finished = true;
            try
            {
                CleanupInput();
                if (isolated && PlayerPrefs.HasKey(InputPreferenceKey))
                {
                    PlayerPrefs.DeleteKey(InputPreferenceKey);
                    PlayerPrefs.Save();
                }
            }
            catch (Exception ex) { success = false; reason += " | cleanup: " + ex; }
            string message = Prefix + (success ? " SUCCESS" : " FAILURE") + " assertions=" + assertions +
                " phase=" + phase + " " + reason;
            if (success) Debug.Log(message); else Debug.LogError(message);
            return success;
        }
    }
}
