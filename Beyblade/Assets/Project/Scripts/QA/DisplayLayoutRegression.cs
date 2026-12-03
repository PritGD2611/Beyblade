using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    public sealed partial class OfflineRegression
    {
        // Opt-in layout audit. All screens use the real coordinator and isolated
        // profile, replay archive, and input device from OfflineRegression.
        int layoutIssues, layoutScreens;
        string layoutReport, layoutCaptureFolder;
        Rect layoutSafe;
        const float LayoutTolerance = 2f; // physical pixels

        // Set exclusively by the explicitly selected Editor layout fixture,
        // before the game scene is loaded. Never overrides a normal launch.
        static int editorLayoutWidth, editorLayoutHeight;
        public static bool IsEditorLayoutRequested => Application.isEditor && editorLayoutWidth > 0 && editorLayoutHeight > 0;
        public bool EditorLayoutFinished => finished;
        public bool EditorLayoutSucceeded { get; private set; }
        public static void ConfigureEditorLayout(int width, int height)
        {
            if (!Application.isEditor) throw new InvalidOperationException("Editor-only virtual layout QA");
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (IsEditorLayoutRequested) throw new InvalidOperationException("An Editor layout cell is already configured");
            RunId = Guid.NewGuid().ToString("N");
            editorLayoutWidth = width;
            editorLayoutHeight = height;
        }
        public static void ClearEditorLayout()
        {
            editorLayoutWidth = editorLayoutHeight = 0;
        }

        IEnumerator DisplayLayoutScenario()
        {
            var args = Environment.GetCommandLineArgs();
            int wi = Array.FindIndex(args, a => a.Equals("-screen-width", StringComparison.OrdinalIgnoreCase));
            int hi = Array.FindIndex(args, a => a.Equals("-screen-height", StringComparison.OrdinalIgnoreCase));
            CheckQuiet(IsEditorLayoutRequested || (wi >= 0 && wi + 1 < args.Length && hi >= 0 && hi + 1 < args.Length),
                "layout QA requires explicit -screen-width and -screen-height");
            int requestedWidth = IsEditorLayoutRequested ? editorLayoutWidth : int.Parse(args[wi + 1]);
            int requestedHeight = IsEditorLayoutRequested ? editorLayoutHeight : int.Parse(args[hi + 1]);
            float end = Time.realtimeSinceStartup + 5f;
            while ((Screen.width != requestedWidth || Screen.height != requestedHeight) &&
                Time.realtimeSinceStartup < end) yield return null;
            Directory.CreateDirectory(RootPath);
            layoutReport = Path.Combine(RootPath, "layout.tsv");
            layoutCaptureFolder = Path.Combine(RootPath, "screenshots", Screen.width + "x" + Screen.height);
            Directory.CreateDirectory(layoutCaptureFolder);
            File.WriteAllText(layoutReport, "requested\tactual\tscreen\tseverity\tcheck\telement\tdetail\n");
            layoutRequestedSize = requestedWidth + "x" + requestedHeight;
            displayWidth = Screen.width;
            displayHeight = Screen.height;
            displayMode = Screen.fullScreenMode;
            LayoutRecord("startup", "INFO", "display", "", "requested=" + layoutRequestedSize +
                " actual=" + displayWidth + "x" + displayHeight + " mode=" + displayMode + " safe=" + Screen.safeArea +
                " source=" + (IsEditorLayoutRequested ? "Editor GameView (virtual, not native mode proof)" : "Windows standalone"));
            if (Screen.width != requestedWidth || Screen.height != requestedHeight)
            {
                LayoutRecord("startup", "UNVERIFIED", "engine-size", "", "Engine did not apply requested dimensions; no substitute resolution counted.");
                throw new InvalidOperationException("Requested layout dimensions were not applied");
            }

            yield return AuditLayout("home", "Menu");
            yield return Click("Settings");
            yield return AuditLayout("settings", "Settings");
            yield return Click("Display settings");
            yield return AuditLayout("display-settings", "Settings");
            yield return Click("Back to settings");
            yield return Click("Keyboard controls");
            yield return AuditLayout("keyboard-controls", "InputSettings");
            yield return Click("Settings");
            yield return Click("VFX quality");
            yield return AuditLayout("vfx-settings", "Settings");
            yield return Click("Settings");
            yield return Click("Accessibility");
            yield return AuditLayout("accessibility", "Settings");
            yield return Click("Main menu");
            yield return Click("Shop");
            yield return AuditLayout("shop", "Shop");
            yield return Click("Main menu");
            yield return Click("Inventory");
            yield return AuditLayout("inventory", "Inventory");
            yield return Click("Main menu");
            yield return Click("Career");
            yield return AuditLayout("career", "Career");
            yield return Click("Tournaments");
            yield return AuditLayout("tournaments", "Career");
            yield return Click("Main menu");
            yield return Click("Statistics");
            yield return AuditLayout("statistics", "Statistics");
            yield return Click("Main menu");
            yield return Click("Simulation lab");
            yield return AuditLayout("lab-setup", "LabSetup");
            yield return Click("Main menu");
            yield return Click("Multiplayer");
            for (int i = 0; i < 7 && Field<int>(game, "_onlineCapacity") != 8; i++)
                yield return Click("Room capacity: " + Field<int>(game, "_onlineCapacity"));
            Check(Field<int>(game, "_onlineCapacity") == 8, "eight-slot room capacity selected through real lobby UI");
            yield return AuditLayout("online-capacity-8", "Online");
            LayoutRecord("online-capacity-8", "UNVERIFIED", "connected-roster", "",
                "Disconnected lobby only; actual connected roster requires independent Photon clients.");
            yield return Click("Main menu");

            foreach (int count in new[] { 2, 4, 8 })
            {
                yield return Click("Play");
                for (int i = 0; i < 3 && profile.Settings.Difficulty != Difficulty.Normal; i++)
                    yield return Click("Change difficulty");
                for (int i = 0; i < 7 && Field<int>(game, "_normalCompetitorCount") != count; i++)
                    yield return Click("Competitors: " + Field<int>(game, "_normalCompetitorCount"));
                Check(Field<int>(game, "_normalCompetitorCount") == count, "real setup count " + count);
                yield return AuditLayout("setup-" + count, "Configuration");
                yield return Click("Select stadium");
                if (count == 2) yield return AuditLayout("stadium", "Stadium");
                yield return Click("Confirm arena");
                if (count == 2) yield return AuditLayout("intro", "Intro");
                yield return Click("Prepare launch");
                if (count == 2) yield return AuditLayout("launch", "Launch");
                // Use the same actual on-screen launch action and real match,
                // without requiring a narrow frame-dependent charge band.
                end = Time.realtimeSinceStartup + 8f;
                while ((Field<float>(game, "_charge") < .65f || Field<float>(game, "_charge") > .92f) &&
                    Time.realtimeSinceStartup < end) yield return null;
                CheckQuiet(Field<float>(game, "_charge") >= .65f && Field<float>(game, "_charge") <= .92f,
                    "layout launch charge reached a playable band");
                yield return Click("LAUNCH");
                Check(ScreenName == "Battle", "actual live battle entered");
                var match = Field<BattleMatch>(game, "_match");
                Check(match != null && match.Count == count, "actual battle roster " + count);
                yield return AuditLayout("battle-" + count, "Battle");
                yield return Click("Toggle telemetry");
                yield return AuditLayout("telemetry-" + count, "Battle");
                yield return Click("Toggle telemetry");

                // Layout QA accelerates only elapsed simulation between live and
                // result captures using the same authoritative match step API.
                // Real-time gameplay/performance remains the existing regression's job.
                var timing = Field<SimulationDebugView>(game, "_simulationDebug");
                end = Time.realtimeSinceStartup + 90f;
                while (!match.Finished)
                {
                    CheckQuiet(Time.realtimeSinceStartup < end, "layout match simulation deadline");
                    for (int step = 0; step < 120 && !match.Finished; step++)
                        timing.MeasureStep(match, 1f / 120f);
                    yield return null;
                }
                yield return AwaitResult(MatchMode.SinglePlayer, Difficulty.Normal);
                yield return AuditLayout("result-" + count, "Results");
                yield return Click("Match analytics");
                yield return AuditLayout("analytics-" + count, "Results");
                yield return Click("Results overview");
                yield return Click("Replay");
                yield return Click("Replay pause");
                yield return AuditLayout("replay-paused-" + count, "Replay");
                yield return Click("Return to results");
                yield return Click("Main menu");
            }
            yield return Click("Replays");
            yield return AuditLayout("replay-library", "ReplayLibrary");
            yield return Click(FindAction("Saved replay: "));
            yield return AuditLayout("saved-replay-details", "ReplayLibrary");
            yield return Click("Main menu");

            // The largest supported accessibility setting is audited on key
            // dense pages separately, without touching the normal profile.
            yield return SetQaHudScale(1.25f);
            yield return Click("Settings");
            yield return Click("Accessibility");
            if (!profile.Settings.HighContrast) yield return Click("Toggle high contrast");
            yield return AuditLayout("accessibility-125", "Settings");
            yield return Click("Settings");
            yield return AuditLayout("settings-125", "Settings");
            yield return Click("Display settings");
            yield return AuditLayout("display-settings-125", "Settings");
            yield return Click("Back to settings");
            yield return Click("Main menu");
            yield return AuditLayout("home-125", "Menu");
            yield return Click("Play");
            yield return AuditLayout("setup-125", "Configuration");
            yield return Click("Main menu");
            // Supplemental screens run after the original matrix route so the
            // historical 39 capture labels and their state remain comparable.
            yield return AuditDisplayVfx();
            yield return AuditLockedArena();
            // Keep every historical label and scenario above intact. These
            // additional captures exercise the actual indexed live coordinator
            // with the densest accessibility configuration, including GO.
            yield return AuditAccessibleIndexedLive();
            LayoutRecord("pause", "UNVERIFIED", "screen-absent", "", "No independent live Pause screen in coordinator; replay pause captured instead.");
            Debug.Log(Prefix + " LAYOUT_COMPLETE screens=" + layoutScreens + " issues=" + layoutIssues + " report=" + layoutReport);
            Check(layoutIssues == 0, "layout matrix cell has zero findings (see layout.tsv)");
        }

        string layoutRequestedSize;

        IEnumerator AuditDisplayVfx()
        {
            yield return SetQaHudScale(1f);
            yield return Click("Settings");
            yield return Click("Accessibility");
            if (profile.Settings.HighContrast) yield return Click("Toggle high contrast");
            yield return Click("Settings");
            yield return Click("VFX quality");
            Check(HasButton("VFX testbed"), "layout matrix includes the opt-in VFX testbed");
            yield return Click("VFX High");
            yield return Click("VFX testbed");
            var arena = Field<ArenaPresentation>(game, "_arena");
            var surge = Field<SpecialMoveCinematic>(arena, "_powerSurge");
            Check(arena.TestbedViewportActive && ScreenName == "VfxTestbed", "actual testbed viewport active");
            yield return AuditLayout("extra-vfx-testbed", "VfxTestbed");
            foreach (string variant in new[] { "Astral Wings", "Fire Phoenix", "Storm Dragon" })
            {
                yield return Click("Special Move: " + variant);
                Check(surge.Active && surge.VariantName == variant, "actual testbed Surge " + variant);
                surge.Advance(Mathf.Max(0, 2.65f - surge.Elapsed));
                yield return AuditLayout("extra-surge-" + variant.ToLowerInvariant().Replace(' ', '-'), "VfxTestbed", surge);
                Check(surge.Active, "Surge stayed active through capture: " + variant);
                arena.CancelPowerSurge();
            }
            yield return Click("Return to VFX quality");
            Check(!arena.TestbedViewportActive && !surge.Active, "testbed exit restores arena viewport and ends cinematic");
            yield return Click("Main menu");
        }

        IEnumerator AuditLockedArena()
        {
            // Editor GameView deliberately cannot Apply native manager changes.
            if (IsEditorLayoutRequested)
            {
                LayoutRecord("extra-lock-aspect", "UNVERIFIED", "editor-native-apply", "", "Native display manager rejects Apply in Editor; lock setting requires standalone evidence.");
                yield break;
            }
            var manager = DisplaySettingsManager.Instance;
            Check(manager && !manager.Confirmed.LockAspect, "adaptive baseline retained until supplemental lock test");
            yield return Click("Settings");
            yield return Click("Display settings");
            yield return Click("Camera framing +");
            yield return Click("Apply display settings");
            float deadline = Time.realtimeSinceStartup + 12f;
            while (manager.IsApplying && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!manager.IsApplying && !manager.AwaitingConfirmation && manager.Confirmed.LockAspect,
                "real camera framing lock committed without a geometry change");
            Check(Screen.width == displayWidth && Screen.height == displayHeight, "lock preserves native matrix dimensions");
            yield return Click("Back to settings");
            yield return Click("Main menu");
            yield return Click("Play");
            for (int i = 0; i < 7 && Field<int>(game, "_normalCompetitorCount") != 2; i++)
                yield return Click("Competitors: " + Field<int>(game, "_normalCompetitorCount"));
            Check(Field<int>(game, "_normalCompetitorCount") == 2, "supplemental lock uses real duel setup");
            yield return Click("Select stadium");
            yield return Click("Confirm arena");
            yield return Click("Prepare launch");
            deadline = Time.realtimeSinceStartup + 8f;
            while ((Field<float>(game, "_charge") < .65f || Field<float>(game, "_charge") > .92f) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            CheckQuiet(Field<float>(game, "_charge") >= .65f && Field<float>(game, "_charge") <= .92f,
                "supplemental locked launch charge reached playable band");
            yield return Click("LAUNCH");
            var match = Field<BattleMatch>(game, "_match");
            Check(ScreenName == "Battle" && match != null && match.Count == 2, "actual locked duel");
            yield return AuditLayout("extra-locked-battle", "Battle");
            CheckLockedViewport("extra-locked-battle");
            var timing = Field<SimulationDebugView>(game, "_simulationDebug");
            deadline = Time.realtimeSinceStartup + 90f;
            while (!match.Finished)
            {
                CheckQuiet(Time.realtimeSinceStartup < deadline, "supplemental locked duel deadline");
                for (int step = 0; step < 120 && !match.Finished; step++) timing.MeasureStep(match, 1f / 120f);
                yield return null;
            }
            yield return AwaitResult(MatchMode.SinglePlayer, Difficulty.Normal);
            yield return Click("Replay");
            yield return Click("Replay pause");
            yield return AuditLayout("extra-locked-replay", "Replay");
            CheckLockedViewport("extra-locked-replay");
            yield return Click("Return to results");
            yield return Click("Main menu");
            yield return Click("Settings");
            yield return Click("Display settings");
            yield return Click("Camera framing +");
            yield return Click("Apply display settings");
            deadline = Time.realtimeSinceStartup + 12f;
            while (manager.IsApplying && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!manager.IsApplying && !manager.AwaitingConfirmation && !manager.Confirmed.LockAspect,
                "adaptive framing restored after supplemental captures");
            yield return Click("Back to settings");
            yield return Click("Main menu");
        }

        void CheckLockedViewport(string label)
        {
            var camera = Camera.main;
            Check(camera && camera.pixelRect.height > 0, "actual camera viewport available");
            Rect pixels = camera.pixelRect;
            if (!LayoutContains(new Rect(0, 0, Screen.width, Screen.height), pixels) ||
                Mathf.Abs(pixels.width / pixels.height - 16f / 9f) > .015f)
                LayoutRecord(label, "FAIL", "locked-viewport", "arena camera", "pixelRect=" + pixels);
            else LayoutRecord(label, "PASS", "locked-viewport", "arena camera", "pixelRect=" + pixels);
        }

        IEnumerator AuditAccessibleIndexedLive()
        {
            yield return SetQaHudScale(1.25f);
            yield return Click("Settings");
            yield return Click("Accessibility");
            if (!profile.Settings.HighContrast) yield return Click("Toggle high contrast");
            if (!profile.Settings.ReducedMotion) yield return Click("Toggle reduced motion");
            yield return Click("Main menu");
            Check(profile.Settings.HighContrast && profile.Settings.ReducedMotion &&
                Mathf.Approximately(profile.Settings.HudScale, 1.25f),
                "supplemental live accessibility settings applied through UI");
            yield return AuditAccessibleIndexedMatch(false);
            if (IsEditorLayoutRequested)
            {
                LayoutRecord("extra-indexed-live-125-locked", "UNVERIFIED", "editor-native-apply", "",
                    "Adaptive accessible live match audited; native aspect-lock Apply requires standalone.");
                LayoutRecord("extra-indexed-live-125-adaptive", "UNVERIFIED", "editor-native-hotkey", "F3",
                    "Telemetry toggled by real HUD action in virtual GameView; key delivery requires standalone.");
                yield break;
            }
            var manager = DisplaySettingsManager.Instance;
            Check(manager && !manager.Confirmed.LockAspect, "adaptive framing before indexed lock route");
            yield return SetIndexedAuditLock(true);
            yield return AuditAccessibleIndexedMatch(true);
            yield return SetIndexedAuditLock(false);
        }

        IEnumerator SetIndexedAuditLock(bool locked)
        {
            var manager = DisplaySettingsManager.Instance;
            yield return Click("Settings");
            yield return Click("Display settings");
            yield return Click("Camera framing +");
            yield return Click("Apply display settings");
            float deadline = Time.realtimeSinceStartup + 12f;
            while (manager.IsApplying && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!manager.IsApplying && !manager.AwaitingConfirmation && manager.Confirmed.LockAspect == locked,
                "accessible indexed camera framing committed: locked=" + locked);
            Check(Screen.width == displayWidth && Screen.height == displayHeight, "indexed lock preserves actual dimensions");
            yield return Click("Back to settings");
            yield return Click("Main menu");
        }

        IEnumerator AuditAccessibleIndexedMatch(bool locked)
        {
            string label = "extra-indexed-live-125-" + (locked ? "locked" : "adaptive");
            // The virtual Editor route is a graphical layout check, not native
            // keyboard routing proof. In a background GameView Unity can drop
            // queued F3 even with the virtual keyboard enabled and current.
            // Native standalone must still deliver and release the real edge.
            if (Field<bool>(game, "_debug")) yield return ToggleIndexedAuditTelemetry();
            Check(!Field<bool>(game, "_debug"), "supplemental live telemetry initially off");
            yield return Click("Play");
            for (int i = 0; i < 7 && Field<int>(game, "_normalCompetitorCount") != 8; i++)
                yield return Click("Competitors: " + Field<int>(game, "_normalCompetitorCount"));
            Check(Field<int>(game, "_normalCompetitorCount") == 8, "actual accessible eight-top setup");
            yield return Click("Select stadium");
            yield return Click("Confirm arena");
            yield return Click("Prepare launch");
            float deadline = Time.realtimeSinceStartup + 8f;
            while ((Field<float>(game, "_charge") < .65f || Field<float>(game, "_charge") > .92f) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            CheckQuiet(Field<float>(game, "_charge") >= .65f && Field<float>(game, "_charge") <= .92f,
                "accessible indexed launch charge reached playable band");
            // Invoke the actual launch button once, then capture the first
            // rendered Battle frame. Click() normally waits two extra frames,
            // which could miss the short cosmetic GO announcement on slow GPUs.
            var launchButton = Buttons().SingleOrDefault(b => CaptionMatches(b, "LAUNCH"));
            Check(launchButton != null, "accessible indexed launch action available");
            launchButton.onClick.Invoke();
            yield return AuditLayout(label + "-go", "Battle", indexedLive: true, requireGo: true);
            var arena = Field<ArenaPresentation>(game, "_arena");
            var banner = Field<MatchCinematicBanner>(arena, "_matchBanner");
            Check(banner.TryGetBattleReservedScreenBounds(out Rect goBounds), "GO reservation exists in actual Battle");
            deadline = Time.realtimeSinceStartup + 4f;
            while (banner.Active && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!banner.Active && ScreenName == "Battle", "actual GO announcement expires during live match");
            Check(banner.TryGetBattleReservedScreenBounds(out Rect expiredBounds) && expiredBounds == goBounds,
                "GO reservation retained after cosmetic expiry");
            yield return AuditLayout(label + "-telemetry-off", "Battle", indexedLive: true);
            yield return ToggleIndexedAuditTelemetry();
            Check(Field<bool>(game, "_debug"), "actual telemetry action toggles accessible live telemetry on");
            yield return AuditLayout(label + "-telemetry-on", "Battle", indexedLive: true);
            yield return ToggleIndexedAuditTelemetry();
            Check(!Field<bool>(game, "_debug"), "actual telemetry action toggles accessible live telemetry off");
            // This supplemental route observes real live frames only. Use the
            // existing exit action; never force a winner, edit state, or step
            // the simulation to fabricate a particular pose.
            yield return Click("Main menu");
            Check(ScreenName == "Menu" && !hud.TryGetIndexedLivePlayfield(out _),
                "accessible indexed live HUD reservation cleared on normal exit");
            Check(Field<Rect>(arena, "_indexedLivePlayfield") == default,
                "accessible indexed camera reservation cleared on normal exit");
        }

        IEnumerator ToggleIndexedAuditTelemetry()
        {
            if (IsEditorLayoutRequested)
                yield return Click("Toggle telemetry");
            else
                yield return KeyPress(UnityEngine.InputSystem.Key.F3);
        }

        void AuditIndexedLiveProjection(string label, bool requireGo)
        {
            var match = Field<BattleMatch>(game, "_match");
            var arena = Field<ArenaPresentation>(game, "_arena");
            var camera = Field<Camera>(arena, "_camera");
            var banner = Field<MatchCinematicBanner>(arena, "_matchBanner");
            Check(ScreenName == "Battle" && match != null && !match.Finished && match.Count == 8 &&
                arena.VisualCount == 8 && arena.ReducedMotion && hud.PresentationHighContrast &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), 1.25f),
                "actual live eight-top accessible presentation at " + label);
            Check(camera && hud.TryGetIndexedLivePlayfield(out _), "actual HUD playfield exists at " + label);
            // Independently derive the intersection from the actual camera
            // pixelRect, reported HUD bounds and the actual banner strip.
            hud.TryGetIndexedLivePlayfield(out Rect lane);
            Rect viewport = camera.pixelRect;
            Rect safe = LayoutIntersect(lane, viewport);
            Check(banner && banner.TryGetBattleReservedScreenBounds(out _), "actual GO strip bounds at " + label);
            banner.TryGetBattleReservedScreenBounds(out Rect strip);
            if (strip.xMin < safe.xMax && strip.xMax > safe.xMin)
                safe.yMax = Mathf.Min(safe.yMax, strip.yMin - 6f);
            Check(LayoutContains(Screen.safeArea, lane) && LayoutContains(new Rect(0, 0, Screen.width, Screen.height), viewport) &&
                safe.width >= Mathf.Max(64f, viewport.width * .10f) &&
                safe.height >= Mathf.Max(64f, viewport.height * .10f),
                "usable actual HUD/camera/GO intersection at " + label);
            Check(Field<bool>(arena, "_indexedLiveFitActive") &&
                LayoutContains(Field<Rect>(arena, "_indexedLivePlayfield"), lane) &&
                LayoutContains(lane, Field<Rect>(arena, "_indexedLivePlayfield")),
                "coordinator published actual live rectangle and camera applied it");
            if (label.Contains("-locked-")) CheckLockedViewport(label);
            if (requireGo)
            {
                Check(banner.Active && banner.Headline == "GO!", "actual GO visible in capture");
                Rect actual = LayoutBounds(Field<RectTransform>(banner, "_panel"));
                Check(LayoutContains(strip, actual) && LayoutContains(actual, strip),
                    "GO reservation matches rendered announcement bounds");
            }
            var battle = Field<RectTransform>(hud, "battle");
            var panels = battle.GetComponentsInChildren<RectTransform>(false).Where(r =>
                r.name == "Match clock" || r.name == "Remaining status panel" ||
                r.name == "Match status" || r.name == "Tactical feedback" ||
                r.name == "Battle action dock" || r.name == "Live keyboard navigation" ||
                (r.parent && r.parent.name == "Competitor roster" && r.name.StartsWith("Competitor ", StringComparison.Ordinal))).ToArray();
            Check(panels.Length == 14, "all six HUD bands and eight actual card bounds available");
            foreach (var panel in panels)
            {
                Rect bounds = LayoutBounds(panel);
                if (LayoutPositiveOverlap(lane, bounds))
                    LayoutRecord(label, "FAIL", "indexed-hud-obstruction", LayoutPath(panel), "lane=" + lane + " bounds=" + bounds);
                if (LayoutPositiveOverlap(strip, bounds))
                    LayoutRecord(label, "FAIL", "indexed-go-hud-overlap", LayoutPath(panel), "GO=" + strip + " bounds=" + bounds);
            }
            bool telemetry = Field<bool>(game, "_debug");
            var status = Field<Text>(hud, "battleStatus");
            var timing = Field<SimulationDebugView>(game, "_simulationDebug");
            Check(status.text == (telemetry ? timing.TimingSummary + "\n" + Field<string>(game, "_performanceSummary") :
                "LIVE  •  F3 telemetry  •  ESC menu"), "actual timing metrics/normal status retained exactly");
            var telemetryLabels = battle.GetComponentsInChildren<Text>(false).Where(t => t.name == "Telemetry").ToArray();
            Check(telemetryLabels.Length == 8 && telemetryLabels.All(t => telemetry == !string.IsNullOrWhiteSpace(t.text)),
                "actual eight-slot telemetry visibility matches F3 state");
            LayoutRecord(label, "INFO", "indexed-live-playfield", "arena camera",
                "hud=" + lane + " viewport=" + viewport + " GO=" + strip + " intersection=" + safe);

            bool Inside(Vector3 world)
            {
                Vector3 pixel = camera.WorldToScreenPoint(world);
                return pixel.z > 0f && !float.IsNaN(pixel.x) && !float.IsNaN(pixel.y) &&
                    pixel.x >= safe.xMin - LayoutTolerance && pixel.x <= safe.xMax + LayoutTolerance &&
                    pixel.y >= safe.yMin - LayoutTolerance && pixel.y <= safe.yMax + LayoutTolerance;
            }
            var visuals = Field<Array>(arena, "_indexed");
            int rendererCount = 0, clippedRenderers = 0;
            Check(visuals.Length == 8, "actual indexed visual roster");
            for (int slot = 0; slot < visuals.Length; slot++)
            {
                var root = Field<Transform>(visuals.GetValue(slot), "Root");
                Check(root && root.gameObject.activeInHierarchy, "actual indexed visual root " + slot);
                var meshes = root.GetComponentsInChildren<MeshRenderer>(false)
                    .Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                Check(meshes.Length > 0, "genuine enabled mesh envelope for slot " + slot);
                foreach (var renderer in meshes)
                {
                    rendererCount++;
                    Bounds bounds = renderer.bounds;
                    bool fits = true;
                    for (int corner = 0; corner < 8; corner++)
                        fits &= Inside(new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (corner & 4) == 0 ? bounds.min.z : bounds.max.z));
                    if (!fits)
                    {
                        clippedRenderers++;
                        LayoutRecord(label, "FAIL", "indexed-renderer-clipped", LayoutPath(renderer.transform),
                            "slot=" + slot + " genuine bounds=" + bounds + " intersection=" + safe);
                    }
                }
            }
            float radius = match.Simulation.Arena.Radius * 10f;
            float height = arena.DebugSurfaceHeight(radius) + match.Simulation.Arena.WallHeight * 10f;
            bool rimFits = Enumerable.Range(0, 96).All(i =>
            {
                float angle = i * 2f * Mathf.PI / 96;
                return Inside(new Vector3(radius * Mathf.Cos(angle), height, radius * Mathf.Sin(angle)));
            });
            LayoutRecord(label, rimFits ? "PASS" : "FAIL", "indexed-full-rim", "arena",
                "96 rim samples radius=" + radius + " height=" + height + " intersection=" + safe);
            LayoutRecord(label, clippedRenderers == 0 ? "PASS" : "INFO", "indexed-renderer-envelope", "eight actual tops",
                "enabled meshes checked=" + rendererCount + " clipped=" + clippedRenderers + " eight world AABB corners per mesh");
        }
        static string LayoutClean(string value) => (value ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        void LayoutRecord(string screen, string severity, string check, string element, string detail)
        {
            if (severity == "FAIL") layoutIssues++;
            File.AppendAllText(layoutReport, string.Join("\t", new[] { layoutRequestedSize,
                Screen.width + "x" + Screen.height, screen, severity, check, element, detail }.Select(LayoutClean)) + "\n");
            if (severity != "PASS")
                Debug.Log(Prefix + " LAYOUT " + severity + " " + screen + " " + check + " " + LayoutClean(element) + " " + LayoutClean(detail));
        }

        static string LayoutPath(Transform transform)
        {
            var names = new List<string>();
            for (var node = transform; node; node = node.parent)
                names.Add(node.name + "[" + node.GetSiblingIndex() + "]");
            names.Reverse();
            return string.Join("/", names);
        }

        static Rect LayoutBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = rect.GetComponentInParent<Canvas>();
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static bool LayoutContains(Rect outer, Rect inner) =>
            inner.width > 0 && inner.height > 0 &&
            inner.xMin >= outer.xMin - LayoutTolerance && inner.yMin >= outer.yMin - LayoutTolerance &&
            inner.xMax <= outer.xMax + LayoutTolerance && inner.yMax <= outer.yMax + LayoutTolerance;

        static Rect LayoutIntersect(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin),
            Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));

        Rect LayoutClip(Transform transform)
        {
            Rect area = layoutSafe;
            for (var node = transform.parent; node; node = node.parent)
            {
                var mask = node.GetComponent<RectMask2D>();
                var stencil = node.GetComponent<Mask>();
                if ((mask && mask.isActiveAndEnabled) || (stencil && stencil.isActiveAndEnabled))
                    area = LayoutIntersect(area, LayoutBounds((RectTransform)node));
            }
            return area;
        }

        static bool LayoutPositiveOverlap(Rect a, Rect b)
        {
            var hit = LayoutIntersect(a, b);
            return hit.width > LayoutTolerance && hit.height > LayoutTolerance;
        }

        // Unity's native legacy TextGenerator can report the best-fit size in
        // raster pixels, not the logical fontSize accepted by generation settings.
        // Verify the unit at the actual scale with an unconstrained, fixed-size
        // best-fit probe instead of assuming an Editor/monitor DPI multiplier.
        static bool LayoutBestFitReturnsPixels(TextGenerationSettings settings)
        {
            const int probeSize = 64;
            float scale = settings.scaleFactor;
            if (Mathf.Approximately(scale, 1f)) return false;
            settings.fontSize = probeSize;
            settings.resizeTextForBestFit = true;
            settings.resizeTextMinSize = probeSize;
            settings.resizeTextMaxSize = probeSize;
            settings.generationExtents = new Vector2(4096, 4096);
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.verticalOverflow = VerticalWrapMode.Truncate;
            using (var probe = new TextGenerator())
            {
                if (!probe.Populate("M", settings)) throw new InvalidOperationException("Cannot calibrate layout best-fit units");
                int reported = probe.fontSizeUsedForBestFit;
                float logicalError = Mathf.Abs(reported - probeSize);
                float pixelError = Mathf.Abs(reported - probeSize * scale);
                if (Mathf.Min(logicalError, pixelError) > 1f)
                    throw new InvalidOperationException("Unknown best-fit size units: probe=" + reported + " scale=" + scale);
                return pixelError < logicalError;
            }
        }

        internal struct LayoutTextMeasurement
        {
            public float Width, Height, PhysicalFont;
            public bool Overflow, TooSmall;
            public string Diagnostic;
        }

        internal static LayoutTextMeasurement MeasureLayoutText(Text text)
        {
            var size = text.rectTransform.rect.size;
            var settings = text.GetGenerationSettings(size);
            float scale = Mathf.Max(.001f, settings.scaleFactor);
            float screenPerLocal = LayoutBounds(text.rectTransform).height / size.y;
            int configured = settings.fontSize, cachedFit = text.cachedTextGenerator.fontSizeUsedForBestFit;
            int fit = 0, vertices = 0, visible = 0, lines = 0;
            Rect glyphs = default, extents = default;
            bool pixelFit = false;
            // A masked/offscreen label may have no current cached mesh. Reproduce
            // Text.OnPopulateMesh's actual settings without touching the live text.
            using (var rendered = new TextGenerator())
            {
                rendered.Populate(text.text, settings);
                fit = rendered.fontSizeUsedForBestFit;
                vertices = rendered.vertexCount;
                visible = rendered.characterCountVisible;
                lines = rendered.lineCount;
                extents = rendered.rectExtents;
                var raw = rendered.verts;
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                // Ignore zero-area quads (spaces, newline and the sentinel).
                for (int i = 0; i + 3 < raw.Count; i += 4)
                {
                    Vector2 lo = raw[i].position, hi = lo;
                    for (int j = 1; j < 4; j++)
                    {
                        lo = Vector2.Min(lo, raw[i + j].position);
                        hi = Vector2.Max(hi, raw[i + j].position);
                    }
                    if (hi.x <= lo.x || hi.y <= lo.y) continue;
                    min = Vector2.Min(min, lo);
                    max = Vector2.Max(max, hi);
                }
                if (!float.IsInfinity(min.x)) glyphs = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            float nominalLocalFont = settings.fontSize;
            if (settings.resizeTextForBestFit)
            {
                pixelFit = LayoutBestFitReturnsPixels(settings);
                nominalLocalFont = fit > 0 ? (pixelFit ? fit / scale : fit) : text.resizeTextMinSize;
                if (fit > 0 && pixelFit)
                {
                    if (settings.richText && text.text.IndexOf("<size", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        // Explicit rich-text sizes are logical units and must
                        // retain the native scale. Conservatively round the
                        // recovered base font up rather than shrink a tag.
                        settings.fontSize = Mathf.CeilToInt(fit / scale);
                    }
                    else
                    {
                        // Generate in raster space at scale 1, then convert back
                        // exactly once. Feeding a raster size into the old scaled
                        // generator would multiply the selected font size twice.
                        settings.fontSize = fit;
                        settings.scaleFactor = 1f;
                        settings.generationExtents = size * scale;
                    }
                }
                else settings.fontSize = fit > 0 ? fit : text.resizeTextMinSize;
                settings.resizeTextForBestFit = false;
            }
            // Use the same unbounded preferred measurement as Unity Text's
            // ILayoutElement implementation; truncated rendering cannot conceal
            // required lines or the full width of an Overflow label.
            float physicalFont = nominalLocalFont * screenPerLocal;
            float width, height;
            using (var generator = new TextGenerator())
            {
                height = generator.GetPreferredHeight(text.text, settings) / scale;
                settings.generationExtents = Vector2.zero;
                width = generator.GetPreferredWidth(text.text, settings) / scale;
            }
            return new LayoutTextMeasurement
            {
                Width = width, Height = height, PhysicalFont = physicalFont,
                Overflow = height > size.y * 1.05f + 2f ||
                    (text.horizontalOverflow == HorizontalWrapMode.Overflow && width > size.x * 1.05f + 2f),
                TooSmall = physicalFont < 10f,
                Diagnostic = "configured=" + configured + " bestFit=" + text.resizeTextForBestFit +
                    " range=" + text.resizeTextMinSize + ".." + text.resizeTextMaxSize +
                    " cachedFit=" + cachedFit + " regeneratedFit=" + fit + " pixelFit=" + pixelFit +
                    " ppu=" + scale + " screenPerLocal=" + screenPerLocal + " verts=" + vertices +
                    " visible=" + visible + " lines=" + lines + " rasterExtents=" + extents + " glyphBounds=" + glyphs +
                    " physicalFont=" + physicalFont + " preferredLocal=" + width + "x" + height
            };
        }

        static ScrollRect[] LayoutScrolls(Transform transform) =>
            transform.GetComponentsInParent<ScrollRect>(false)
                .Where(s => s.isActiveAndEnabled && s.content && transform.IsChildOf(s.content)).ToArray();

        static void LayoutReveal(RectTransform rect, ScrollRect[] scrolls)
        {
            // Move each owning scroll just enough to center the target. Nested
            // scrolls are handled from the nearest content to the outermost.
            foreach (var scroll in scrolls)
            {
                var viewport = scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform;
                var view = LayoutBounds(viewport);
                var content = LayoutBounds(scroll.content);
                var target = LayoutBounds(rect);
                scroll.StopMovement();
                if (scroll.vertical && content.height > view.height + LayoutTolerance)
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                        (target.center.y - view.center.y) / (content.height - view.height));
                if (scroll.horizontal && content.width > view.width + LayoutTolerance)
                    scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition +
                        (target.center.x - view.center.x) / (content.width - view.width));
                Canvas.ForceUpdateCanvases();
            }
        }

        bool LayoutRaycast(Selectable control, Rect bounds)
        {
            var events = EventSystem.current;
            if (!events) return false;
            var pointer = new PointerEventData(events) { position = bounds.center };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(control.transform);
        }

        IEnumerator AuditLayout(string label, string expectedScreen, SpecialMoveCinematic activeSurge = null,
            bool indexedLive = false, bool requireGo = false)
        {
            phase = "layout " + label;
            yield return null;
            Canvas.ForceUpdateCanvases();
            Check(ScreenName == expectedScreen, label + " actual coordinator screen " + ScreenName);
            Check(Screen.width == displayWidth && Screen.height == displayHeight, "actual dimensions retained at " + label);
            layoutSafe = Screen.safeArea;
            int before = layoutIssues;
            var controls = hud.GetComponentsInChildren<Selectable>(false)
                .Where(s => s.isActiveAndEnabled && !(s is Scrollbar)).ToArray();
            var texts = hud.GetComponentsInChildren<Text>(false)
                .Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text) && t.color.a > .01f).ToArray();
            if (activeSurge != null)
            {
                var overlay = Field<GameObject>(activeSurge, "_overlay");
                Check(overlay && overlay.activeInHierarchy && activeSurge.View, "actual Surge overlay and render texture visible");
                var group = overlay.GetComponent<CanvasGroup>();
                Check(group && !group.blocksRaycasts && !group.interactable, "Surge overlay noninteractive");
                var frame = overlay.transform.Find("Cinematic frame") as RectTransform;
                Check(frame, "Surge frame exists");
                var frameBounds = LayoutBounds(frame);
                if (!LayoutContains(layoutSafe, frameBounds))
                    LayoutRecord(label, "FAIL", "surge-frame-clipped", LayoutPath(frame), "frame=" + frameBounds + " safe=" + layoutSafe);
                texts = texts.Concat(overlay.GetComponentsInChildren<Text>(false)
                    .Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text) && t.color.a > .01f)).ToArray();
            }
            var scrolls = hud.GetComponentsInChildren<ScrollRect>(false).Where(s => s.isActiveAndEnabled).ToArray();
            var saved = scrolls.Select(s => s.normalizedPosition).ToArray();
            Check(controls.Length > 0, label + " contains active controls");

            // Capture the original screen before moving any scroll.
            yield return new WaitForEndOfFrame();
            if (indexedLive)
            {
                AuditIndexedLiveProjection(label, requireGo);
                if (requireGo)
                {
                    var banner = Field<MatchCinematicBanner>(Field<ArenaPresentation>(game, "_arena"), "_matchBanner");
                    texts = texts.Concat(Field<GameObject>(banner, "_overlay").GetComponentsInChildren<Text>(false)
                        .Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text) && t.color.a > .01f)).ToArray();
                }
            }
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Check(shot && shot.width == displayWidth && shot.height == displayHeight, label + " actual screenshot size");
                File.WriteAllBytes(Path.Combine(layoutCaptureFolder, label + ".png"), shot.EncodeToPNG());
            }
            finally { if (shot) Destroy(shot); }
            foreach (var control in controls)
            {
                var rect = (RectTransform)control.transform;
                var path = LayoutPath(rect);
                var owners = LayoutScrolls(rect);
                var original = LayoutBounds(rect);
                LayoutReveal(rect, owners);
                var bounds = LayoutBounds(rect);
                var clip = LayoutClip(rect);
                if (!LayoutContains(clip, bounds))
                    LayoutRecord(label, "FAIL", "control-clipped", path, "original=" + original + " revealed=" + bounds + " allowed=" + clip);
                else if (control.IsInteractable() && !LayoutRaycast(control, bounds))
                    LayoutRecord(label, "FAIL", "control-unreachable", path, "No topmost raycast hit at " + bounds.center);
                else
                    LayoutRecord(label, "PASS", "control-reachable", path, owners.Length == 0 ? "fixed" : "scrollable");
            }

            // Restore scroll state for sibling geometry, then compare sibling
            // controls and content panels. Background/decorative overlays and
            // parent-child pairs are deliberately excluded.
            for (int i = 0; i < scrolls.Length; i++)
                if (scrolls[i]) { scrolls[i].StopMovement(); scrolls[i].normalizedPosition = saved[i]; }
            Canvas.ForceUpdateCanvases();
            var rects = controls.Select(s => (RectTransform)s.transform).Concat(
                hud.GetComponentsInChildren<RectTransform>(false).Where(r =>
                    (r.name.IndexOf("card", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     r.name.IndexOf("panel", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    r.GetComponent<Graphic>() && r.GetComponentsInChildren<Text>(false).Length > 0))
                .Distinct().ToArray();
            for (int i = 0; i < rects.Length; i++)
                for (int j = i + 1; j < rects.Length; j++)
                {
                    if (rects[i].parent != rects[j].parent) continue;
                    var a = LayoutBounds(rects[i]); var b = LayoutBounds(rects[j]);
                    if (LayoutPositiveOverlap(a, b))
                        LayoutRecord(label, "FAIL", "sibling-overlap", LayoutPath(rects[i]), LayoutPath(rects[j]) + " " + a + " intersects " + b);
                }

            bool loggedBestFit = false;
            foreach (var text in texts)
            {
                var rect = text.rectTransform;
                var size = rect.rect.size;
                if (size.x <= 0 || size.y <= 0)
                {
                    LayoutRecord(label, "FAIL", "text-zero-size", LayoutPath(rect), text.text);
                    continue;
                }
                var measured = MeasureLayoutText(text);
                if (!loggedBestFit && text.resizeTextForBestFit)
                {
                    loggedBestFit = true;
                    LayoutRecord(label, "INFO", "text-metrics", LayoutPath(rect), "local=" + size + " " + measured.Diagnostic);
                }
                if (measured.Overflow)
                    LayoutRecord(label, "FAIL", "text-overflow", LayoutPath(rect), "local=" + size + " preferred=" + measured.Width + "x" + measured.Height + " text=" + text.text + " | " + measured.Diagnostic);
                if (measured.TooSmall)
                    LayoutRecord(label, "FAIL", "text-small", LayoutPath(rect), "rendered font approximately " + measured.PhysicalFont.ToString("F1") + "px (minimum 10px) " + text.text + " | " + measured.Diagnostic);
            }
            foreach (var scroll in scrolls)
            {
                if (!scroll.content) continue;
                var view = LayoutBounds(scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform);
                var content = LayoutBounds(scroll.content);
                if (scroll.vertical && content.height > view.height + LayoutTolerance &&
                    (!scroll.verticalScrollbar || !scroll.verticalScrollbar.gameObject.activeInHierarchy))
                    LayoutRecord(label, "FAIL", "scrollbar-missing", LayoutPath(scroll.transform), "content=" + content.height + " viewport=" + view.height);
            }
            layoutScreens++;
            LayoutRecord(label, "INFO", "screen-complete", "", "controls=" + controls.Length + " texts=" + texts.Length +
                " issues=" + (layoutIssues - before) + " safe=" + layoutSafe);
        }
    }
}
