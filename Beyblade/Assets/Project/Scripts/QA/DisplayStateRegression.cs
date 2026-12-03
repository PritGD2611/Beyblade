using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class OfflineRegression
    {
        DisplaySettingsManager stateManager;
        string statePreferenceKey;
        bool productionDisplayExists;
        string productionDisplayValue;

        IEnumerator DisplayStateScenario()
        {
            phase = "display state isolation";
            var args = Environment.GetCommandLineArgs();
            int id = Array.FindIndex(args, a => a.Equals("-display-native-qa-id", StringComparison.OrdinalIgnoreCase));
            CheckQuiet(Array.Exists(args, a => a.Equals("-display-native-qa", StringComparison.OrdinalIgnoreCase)) &&
                id >= 0 && id + 1 < args.Length && Guid.TryParseExact(args[id + 1], "N", out _),
                "state QA requires -display-native-qa -display-native-qa-id with a fresh GUID N");
            statePreferenceKey = "display.v2.qa." + Guid.ParseExact(args[id + 1], "N").ToString("N");
            Check(!PlayerPrefs.HasKey(statePreferenceKey), "fresh isolated native QA preference key");
            productionDisplayExists = PlayerPrefs.HasKey(DisplayPersistence.Key);
            productionDisplayValue = PlayerPrefs.GetString(DisplayPersistence.Key, "");
            stateManager = DisplaySettingsManager.Instance;
            Check(stateManager && stateManager.PreserveLaunchDisplay, "real initialized manager preserves explicit launch geometry");
            Check(!stateManager.IsApplying && !stateManager.AwaitingConfirmation, "startup transaction settled");
            var original = stateManager.Confirmed;
            Check(original.Mode == FullScreenMode.Windowed, "launch state is actual Windowed mode");
            Check(original.Width >= 1024 && original.Height >= 576, "launch window large enough for controls");
            CheckStateActual(original, "initial");
            int stateEvents = 0, geometryEvents = 0;
            Action onState = () => stateEvents++;
            Action<DisplaySnapshot> onGeometry = _ => geometryEvents++;
            stateManager.StateChanged += onState;
            stateManager.DisplayChanged += onGeometry;
            try
            {
                phase = "real Settings draft and explicit Revert";
                yield return Click("Settings");
                yield return Click("Display settings");
                Check(hud.IsDisplaySettingsMenu, "display submenu constructed");
                CheckActualText();
                yield return Click("Display mode +");
                Check(!stateManager.IsApplying && !stateManager.AwaitingConfirmation &&
                    stateManager.Confirmed.Equals(original), "stepping a draft does not mutate engine or confirmed state");
                CheckStateActual(original, "draft only");
                Check(!HasButton("Resolution +"), "native borderless resolution control disabled");
                yield return Click("Apply display settings");
                yield return WaitDisplayConfirmation(FullScreenMode.FullScreenWindow);
                Check(stateManager.Confirmed.Equals(original), "verified risky candidate retains prior confirmed settings");
                Check(!PlayerPrefs.HasKey(statePreferenceKey), "pending candidate has not been persisted");
                var fullscreen = stateManager.Chosen;
                CheckStateActual(fullscreen, "borderless candidate");
                Check(fullscreen.Width == Screen.currentResolution.width && fullscreen.Height == Screen.currentResolution.height,
                    "borderless uses desktop native dimensions");
                CheckActualText();
                yield return Capture("state-01-borderless-confirmation");
                yield return Click("Revert");
                yield return WaitDisplaySettled();
                CheckStateActual(original, "explicit revert");
                Check(stateManager.Confirmed.Equals(original), "explicit Revert restores original confirmed geometry");
                CheckSaved(original, "reverted confirmed record");

                phase = "F11 and Keep";
                yield return KeyPress(Key.F11);
                yield return WaitDisplayConfirmation(FullScreenMode.FullScreenWindow);
                fullscreen = stateManager.Chosen;
                CheckStateActual(fullscreen, "F11 fullscreen");
                CheckSaved(original, "previous record during F11 confirmation");
                yield return Click("Keep");
                yield return WaitDisplaySettled();
                CheckStateActual(fullscreen, "kept borderless");
                CheckSaved(fullscreen, "kept borderless persisted");
                CheckActualText();
                yield return Capture("state-02-kept-borderless");

                phase = "F11 remembered window and real timeout";
                yield return KeyPress(Key.F11);
                yield return WaitDisplayConfirmation(FullScreenMode.Windowed);
                var window = stateManager.Chosen;
                Check(window.Width == original.Width && window.Height == original.Height, "F11 restores remembered window dimensions");
                CheckStateActual(window, "windowed candidate");
                CheckSaved(fullscreen, "unconfirmed window leaves borderless record intact");
                float remaining = stateManager.SecondsRemaining;
                float start = Time.realtimeSinceStartup;
                yield return Capture("state-03-windowed-confirmation");
                float deadline = start + remaining + 10f;
                while ((stateManager.AwaitingConfirmation || stateManager.IsApplying) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Check(!stateManager.AwaitingConfirmation && !stateManager.IsApplying, "real unscaled confirmation timer finished and rollback settled");
                Check(Time.realtimeSinceStartup - start >= remaining - .25f, "timeout did not roll back prematurely");
                CheckStateActual(fullscreen, "automatic timeout rollback");
                CheckSaved(fullscreen, "timeout retained confirmed record");
                yield return Capture("state-04-auto-reverted-borderless");

                phase = "exclusive mode on enumerated monitor";
                if (stateManager.GetResolutions(stateManager.Actual.MonitorId).Count > 0)
                {
                    yield return Click("Display mode +");
                    var initialExclusiveDraft = Field<DisplayConfiguration>(game, "_displayDraft");
                    Check(initialExclusiveDraft.Mode == FullScreenMode.ExclusiveFullScreen, "UI chose exclusive mode from actual enumerated options");
                    var modes = stateManager.GetResolutions(initialExclusiveDraft.MonitorId);
                    bool supportsAlternateRate = modes.Any(m => m.RefreshRates != null && m.RefreshRates.Length > 1);
                    bool selectedAlternateRate = false;
                    if (supportsAlternateRate)
                    {
                        for (int i = 0; i < modes.Count && !HasButton("Refresh rate +"); i++)
                            yield return Click("Resolution +");
                        Check(HasButton("Refresh rate +"), "actual supported resolution exposes alternate refresh options");
                        var beforeRate = Field<DisplayConfiguration>(game, "_displayDraft");
                        yield return Click("Refresh rate +");
                        var afterRate = Field<DisplayConfiguration>(game, "_displayDraft");
                        Check(!SameStateRate(beforeRate.RefreshNumerator, beforeRate.RefreshDenominator,
                            afterRate.RefreshNumerator, afterRate.RefreshDenominator), "real UI selected a different rational refresh rate");
                        Check(modes.Any(m => m.Width == afterRate.Width && m.Height == afterRate.Height && m.RefreshRates != null &&
                            m.RefreshRates.Any(rate => SameStateRate(rate.numerator, rate.denominator,
                                afterRate.RefreshNumerator, afterRate.RefreshDenominator))), "selected refresh is an enumerated mode");
                        selectedAlternateRate = true;
                    }
                    else
                    {
                        Check(!HasButton("Refresh rate +") && !HasButton("Refresh rate -"), "refresh steppers disabled without alternate supported rates");
                        Debug.LogWarning(Prefix + " UNVERIFIED alternate refresh selection: no resolution with multiple enumerated rates");
                    }
                    var requestedExclusive = Field<DisplayConfiguration>(game, "_displayDraft");
                    yield return Click("Apply display settings");
                    deadline = Time.realtimeSinceStartup + 15f;
                    while (!stateManager.AwaitingConfirmation && stateManager.IsApplying && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    if (stateManager.AwaitingConfirmation)
                    {
                        yield return WaitDisplayConfirmation(FullScreenMode.ExclusiveFullScreen);
                        var exclusive = stateManager.Chosen;
                        CheckStateActual(exclusive, "exclusive candidate");
                        Check(exclusive.Width == requestedExclusive.Width && exclusive.Height == requestedExclusive.Height &&
                            SameStateRate(exclusive.RefreshNumerator, exclusive.RefreshDenominator,
                                requestedExclusive.RefreshNumerator, requestedExclusive.RefreshDenominator), "engine applied selected exclusive size and refresh without substitution");
                        Check(stateManager.Confirmed.Equals(fullscreen), "exclusive candidate not committed");
                        CheckSaved(fullscreen, "exclusive pending record");
                        yield return Capture("state-05-exclusive-confirmation");
                        if (selectedAlternateRate) yield return Capture("state-extra-selected-refresh");
                        yield return Click("Revert");
                        yield return WaitDisplaySettled();
                        CheckStateActual(fullscreen, "exclusive Revert");
                        CheckSaved(fullscreen, "exclusive revert record");
                    }
                    else
                    {
                        Check(!stateManager.IsApplying && stateManager.Status.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0,
                            "unapplied exclusive request honestly reports failure");
                        CheckStateActual(fullscreen, "failed exclusive recovered previous mode");
                        CheckSaved(fullscreen, "failed exclusive retained previous record");
                        Debug.LogWarning(Prefix + " UNVERIFIED exclusive fullscreen: " + stateManager.Status);
                    }
                }
                else Debug.LogWarning(Prefix + " UNVERIFIED exclusive fullscreen: no enumerated modes");

                phase = "actual monitor selection";
                // The manager's transition coroutine clears IsApplying and
                // queues StateChanged before the coordinator's next Update
                // refreshes the actual display stepper interactability. The
                // exclusive rejection path above did not previously wait for
                // this UI frame (the successful Revert path already does).
                Debug.Log(Prefix + " UI_SETTLE after exclusive applying=" + stateManager.IsApplying +
                    " refreshPending=" + Field<bool>(game, "_displayRefreshPending") +
                    " monitorPlus=" + HasButton("Monitor +"));
                yield return WaitDisplaySettled();
                Check(hud.IsDisplaySettingsMenu && !Field<bool>(game, "_displayRefreshPending") &&
                    !Field<bool>(game, "_displayDraftDirty") &&
                    Field<DisplayConfiguration>(game, "_displayDraft").Equals(stateManager.Chosen),
                    "display menu consumed rollback state and displays the settled draft");
                if (stateManager.Monitors.Count > 1)
                {
                    Check(HasButton("Monitor +"), "monitor stepper enabled on multiple connected monitors");
                    yield return Click("Monitor +");
                    var target = Field<DisplayConfiguration>(game, "_displayDraft");
                    Check(target.MonitorId != fullscreen.MonitorId && stateManager.Monitors.Any(m => m.Id == target.MonitorId),
                        "UI selects a different actually enumerated monitor");
                    var nativeTarget = stateManager.GetNativeResolution(target.MonitorId);
                    Check(nativeTarget.width > 0 && nativeTarget.height > 0 && target.Width == nativeTarget.width &&
                        target.Height == nativeTarget.height, "borderless draft uses target monitor native size");
                    CheckStateActual(fullscreen, "monitor draft has not moved window");
                    CheckSaved(fullscreen, "monitor draft has not committed");
                    yield return Click("Apply display settings");
                    deadline = Time.realtimeSinceStartup + 20f;
                    while (!stateManager.AwaitingConfirmation && stateManager.IsApplying && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    if (stateManager.AwaitingConfirmation)
                    {
                        yield return WaitDisplayConfirmation(FullScreenMode.FullScreenWindow);
                        var moved = stateManager.Chosen;
                        Check(moved.MonitorId == target.MonitorId && stateManager.Actual.MonitorId == target.MonitorId,
                            "native engine reports selected monitor");
                        Check(moved.Width == nativeTarget.width && moved.Height == nativeTarget.height,
                            "selected physical monitor uses its actual native resolution");
                        var selectedMonitor = stateManager.Monitors.Single(m => m.Id == target.MonitorId);
                        Check(Screen.mainWindowDisplayInfo.Equals(selectedMonitor.Display), "Unity main window display matches enumerated target");
                        CheckStateActual(moved, "monitor candidate");
                        CheckSaved(fullscreen, "monitor candidate still unconfirmed");
                        yield return Capture("state-extra-monitor-confirmation");
                        yield return Click("Revert");
                        yield return WaitDisplaySettled();
                        CheckStateActual(fullscreen, "monitor rollback");
                        CheckSaved(fullscreen, "monitor rollback preserved committed record");
                    }
                    else
                    {
                        Check(!stateManager.IsApplying && stateManager.Status.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0,
                            "unapplied monitor request honestly reports failure");
                        CheckStateActual(fullscreen, "failed monitor transfer restored original monitor");
                        CheckSaved(fullscreen, "failed monitor transfer retained previous record");
                        Debug.LogWarning(Prefix + " UNVERIFIED monitor switching: " + stateManager.Status);
                    }
                }
                else
                {
                    Check(!HasButton("Monitor +") && !HasButton("Monitor -"), "monitor steppers disabled without alternate monitor");
                    Debug.LogWarning(Prefix + " UNVERIFIED monitor switching: no second connected monitor");
                }

                phase = "non-risky frame pacing and native reset";
                // A rejected monitor move also queues a final UI refresh.
                yield return WaitDisplaySettled();
                yield return Click("VSync +");
                yield return Click("FPS cap +");
                yield return Click("Apply display settings");
                yield return WaitDisplaySettled();
                Check(!stateManager.AwaitingConfirmation, "timing-only changes commit without geometry confirmation");
                Check(stateManager.Confirmed.VSync != fullscreen.VSync && stateManager.Confirmed.FpsCap != fullscreen.FpsCap,
                    "actual VSync and FPS cap changed through UI");
                CheckStateActual(stateManager.Confirmed, "frame pacing");
                CheckSaved(stateManager.Confirmed, "frame pacing persisted");
                yield return Click("Reset display settings");
                yield return WaitDisplaySettled();
                var reset = stateManager.Confirmed;
                Check(reset.Mode == FullScreenMode.FullScreenWindow && reset.Width == Screen.currentResolution.width &&
                    reset.Height == Screen.currentResolution.height && reset.FpsCap == -1 && !reset.VSync,
                    "reset restores safe native borderless defaults");
                CheckStateActual(reset, "reset");
                CheckSaved(reset, "reset persisted isolated defaults");
                CheckActualText();
                yield return Capture("state-06-reset-native");
                Check(stateEvents > 0 && geometryEvents > 0, "manager emitted real state and display changes");
                Check(PlayerPrefs.HasKey(DisplayPersistence.Key) == productionDisplayExists &&
                    PlayerPrefs.GetString(DisplayPersistence.Key, "") == productionDisplayValue,
                    "production display preference untouched");
                Debug.Log(Prefix + " STATE_COMPLETE key=" + statePreferenceKey + " stateEvents=" + stateEvents +
                    " displayEvents=" + geometryEvents + " actual=" + Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode);
            }
            finally
            {
                if (stateManager)
                {
                    stateManager.StateChanged -= onState;
                    stateManager.DisplayChanged -= onGeometry;
                }
            }
        }

        IEnumerator WaitDisplayConfirmation(FullScreenMode mode)
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while ((!stateManager.AwaitingConfirmation || !hud.DisplayConfirmationVisible) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Check(stateManager.AwaitingConfirmation && !stateManager.IsApplying, "verified candidate waits for confirmation: " + mode);
            Check(hud.DisplayConfirmationVisible && HasButton("Keep") && HasButton("Revert"), "actual Keep/Revert modal visible");
            Check(stateManager.Chosen.Mode == mode && stateManager.Actual.Mode == mode && Screen.fullScreenMode == mode,
                "requested mode applied to real Unity screen: " + mode);
            Check(stateManager.SecondsRemaining > 10f && stateManager.SecondsRemaining <= 15f, "15-second confirmation countdown active");
        }

        IEnumerator WaitDisplaySettled()
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while ((stateManager.IsApplying || stateManager.AwaitingConfirmation || hud.DisplayConfirmationVisible) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Check(!stateManager.IsApplying && !stateManager.AwaitingConfirmation && !hud.DisplayConfirmationVisible,
                "display transaction settled and modal dismissed");
        }

        void CheckStateActual(DisplayConfiguration expected, string context)
        {
            var actual = stateManager.Actual;
            Check(actual.Mode == expected.Mode && actual.Width == expected.Width && actual.Height == expected.Height &&
                actual.Mode == Screen.fullScreenMode && actual.Width == Screen.width && actual.Height == Screen.height,
                context + " actual Unity mode and dimensions: " + actual.Mode + " " + actual.Width + "x" + actual.Height);
            Check(actual.MonitorId == expected.MonitorId, context + " actual monitor identity");
            Check(actual.VSync == expected.VSync && actual.FpsCap == expected.FpsCap &&
                actual.VSync == (QualitySettings.vSyncCount > 0) && actual.FpsCap == Application.targetFrameRate,
                context + " actual engine pacing");
            if (expected.Mode == FullScreenMode.ExclusiveFullScreen && expected.RefreshDenominator != 0)
                Check(actual.RefreshRate.denominator != 0 &&
                    (ulong)actual.RefreshRate.numerator * expected.RefreshDenominator ==
                    (ulong)expected.RefreshNumerator * actual.RefreshRate.denominator,
                    context + " actual exclusive refresh");
        }

        static bool SameStateRate(uint a, uint b, uint c, uint d) => b != 0 && d != 0 && (ulong)a * d == (ulong)c * b;

        void CheckSaved(DisplayConfiguration expected, string context)
        {
            Check(DisplayPersistence.TryLoad(out var saved, out _, out _, statePreferenceKey) && saved.Equals(expected),
                context + " verified isolated committed configuration");
        }

        void CheckActualText()
        {
            string size = stateManager.Actual.Width + "×" + stateManager.Actual.Height;
            var texts = hud.GetComponentsInChildren<Text>(false).Select(t => t.text).ToArray();
            Check(texts.Any(t => t.Contains("ACTUAL") && t.Contains(size)), "display submenu shows actual engine dimensions");
        }
    }
}
