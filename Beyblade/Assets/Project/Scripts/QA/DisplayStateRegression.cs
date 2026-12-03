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
                    var native = stateManager.GetNativeResolution(initialExclusiveDraft.MonitorId);
                    foreach (var mode in modes)
                        Debug.Log(Prefix + " EXCLUSIVE_CATALOG monitor=" + initialExclusiveDraft.MonitorId +
                            " size=" + mode.Width + "x" + mode.Height + " rates=" +
                            string.Join(",", (mode.RefreshRates ?? Array.Empty<RefreshRate>()).Select(r => r.numerator + "/" + r.denominator)));
                    var nativeOption = DisplayOptions.NearestResolution(modes, native.width, native.height);
                    var nativeNearest = DisplayOptions.NearestRefresh(nativeOption.RefreshRates, native.refreshRateRatio);
                    Check(initialExclusiveDraft.Width == nativeOption.Width && initialExclusiveDraft.Height == nativeOption.Height &&
                        SameStateRate(initialExclusiveDraft.RefreshNumerator, initialExclusiveDraft.RefreshDenominator,
                            nativeNearest.numerator, nativeNearest.denominator), "initial exclusive draft selects native-nearest enumerated size and rational refresh");
                    Check(initialExclusiveDraft.MonitorId == fullscreen.MonitorId, "native-nearest exclusive retains original monitor");
                    CheckStateActual(fullscreen, "native-nearest exclusive draft only");
                    CheckSaved(fullscreen, "native-nearest exclusive draft uncommitted");
                    Debug.Log(Prefix + " EXCLUSIVE_NATIVE desktop=" + native.width + "x" + native.height + " @ " +
                        native.refreshRateRatio.numerator + "/" + native.refreshRateRatio.denominator);
                    // Predeclare both experiments from the same captured option, not from the
                    // outcome of the first attempt. Prefer the nearest materially lower rate
                    // (at least 1 Hz apart), or the nearest distinct lower rate if none qualifies.
                    var lowerRates = nativeOption.RefreshRates.Where(r => r.denominator != 0 &&
                        (ulong)r.numerator * nativeNearest.denominator < (ulong)nativeNearest.numerator * r.denominator)
                        .OrderByDescending(r => r.value).ToArray();
                    var lower = lowerRates.FirstOrDefault(r => nativeNearest.value - r.value >= 1.0);
                    if (lower.denominator == 0) lower = lowerRates.FirstOrDefault();
                    if (nativeOption.RefreshRates.Length == 1)
                        Check(!HasButton("Refresh rate +") && !HasButton("Refresh rate -"),
                            "refresh steppers disabled without alternate supported rates at native-nearest size");
                    Debug.Log(Prefix + " EXCLUSIVE_PLAN native-nearest=" + nativeNearest.numerator + "/" + nativeNearest.denominator +
                        " lower-enumerated=" + (lower.denominator != 0 ? lower.numerator + "/" + lower.denominator : "unavailable") +
                        " size=" + nativeOption.Width + "x" + nativeOption.Height);
                    yield return AttemptExclusiveState(fullscreen, initialExclusiveDraft, "native-nearest", "state-05-exclusive-confirmation");

                    if (lower.denominator != 0)
                    {
                        phase = "exclusive lower enumerated refresh";
                        yield return Click("Display mode +");
                        var lowerDraft = Field<DisplayConfiguration>(game, "_displayDraft");
                        Check(lowerDraft.Equals(initialExclusiveDraft), "second exclusive experiment starts from same native-nearest draft");
                        Check(HasButton("Refresh rate +"), "actual supported resolution exposes alternate refresh options");
                        for (int i = 0; i < nativeOption.RefreshRates.Length &&
                            !SameStateRate(lowerDraft.RefreshNumerator, lowerDraft.RefreshDenominator, lower.numerator, lower.denominator); i++)
                        {
                            yield return Click("Refresh rate +");
                            lowerDraft = Field<DisplayConfiguration>(game, "_displayDraft");
                        }
                        Check(lowerDraft.Mode == FullScreenMode.ExclusiveFullScreen && lowerDraft.MonitorId == initialExclusiveDraft.MonitorId &&
                            lowerDraft.Width == initialExclusiveDraft.Width && lowerDraft.Height == initialExclusiveDraft.Height &&
                            SameStateRate(lowerDraft.RefreshNumerator, lowerDraft.RefreshDenominator, lower.numerator, lower.denominator) &&
                            !SameStateRate(lowerDraft.RefreshNumerator, lowerDraft.RefreshDenominator,
                                initialExclusiveDraft.RefreshNumerator, initialExclusiveDraft.RefreshDenominator),
                            "real UI selected a distinct lower enumerated rational refresh at unchanged size and monitor");
                        CheckStateActual(fullscreen, "lower exclusive draft only");
                        CheckSaved(fullscreen, "lower exclusive draft uncommitted");
                        yield return AttemptExclusiveState(fullscreen, lowerDraft, "lower-enumerated", "state-extra-selected-refresh");
                    }
                    else
                    {
                        Debug.LogWarning(Prefix + " UNVERIFIED lower enumerated refresh: no distinct lower rate at native-nearest size");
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

        IEnumerator AttemptExclusiveState(DisplayConfiguration baseline, DisplayConfiguration requested, string experiment, string capture)
        {
            CheckDesktopReadback(baseline, experiment + " desktop before apply");
            Check(stateManager.GetResolutions(requested.MonitorId).Any(m => m.Width == requested.Width && m.Height == requested.Height &&
                m.RefreshRates != null && m.RefreshRates.Any(rate => SameStateRate(rate.numerator, rate.denominator,
                    requested.RefreshNumerator, requested.RefreshDenominator))), experiment + " selected refresh is an enumerated mode");
            Debug.Log(Prefix + " EXCLUSIVE_ATTEMPT experiment=" + experiment + " monitor=" + requested.MonitorId +
                " requested=" + requested.Width + "x" + requested.Height + " @ " + requested.RefreshNumerator + "/" + requested.RefreshDenominator +
                " focus=" + Application.isFocused + " graphics=" + SystemInfo.graphicsDeviceType);
            // A background player cannot establish an exclusive capability verdict.
            if (!Application.isFocused)
                Debug.LogWarning(Prefix + " EXCLUSIVE_INCONCLUSIVE experiment=" + experiment + " reason=player-not-focused-before-apply");
            Check(Application.isFocused, experiment + " foreground focus immediately before apply (unfocused is inconclusive, not capability rejection)");
            yield return Click("Apply display settings");
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!stateManager.AwaitingConfirmation && stateManager.IsApplying && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (stateManager.AwaitingConfirmation)
            {
                yield return WaitDisplayConfirmation(FullScreenMode.ExclusiveFullScreen);
                var exclusive = stateManager.Chosen;
                CheckStateActual(requested, experiment + " exclusive candidate");
                var directRate = Screen.currentResolution.refreshRateRatio;
                Check(SameStateRate(directRate.numerator, directRate.denominator, requested.RefreshNumerator, requested.RefreshDenominator),
                    experiment + " direct Unity currentResolution exclusive rational refresh " + directRate.numerator + "/" + directRate.denominator);
                Check(exclusive.Width == requested.Width && exclusive.Height == requested.Height && exclusive.MonitorId == requested.MonitorId &&
                    SameStateRate(exclusive.RefreshNumerator, exclusive.RefreshDenominator, requested.RefreshNumerator, requested.RefreshDenominator),
                    experiment + " engine applied selected exclusive size and refresh without substitution");
                Check(stateManager.Confirmed.Equals(baseline), experiment + " exclusive candidate not committed");
                CheckSaved(baseline, experiment + " exclusive pending record");
                Debug.Log(Prefix + " EXCLUSIVE_APPLIED experiment=" + experiment + " actual=" + stateManager.Actual.Width + "x" +
                    stateManager.Actual.Height + " @ " + stateManager.Actual.RefreshRate.numerator + "/" + stateManager.Actual.RefreshRate.denominator);
                yield return Capture(capture);
                if (Array.Exists(Environment.GetCommandLineArgs(), a =>
                    a.Equals("-display-observe-exclusive", StringComparison.OrdinalIgnoreCase)))
                    yield return ObserveExclusiveState(baseline, requested, experiment);
                yield return Click("Revert");
                yield return WaitDisplaySettled();
                CheckStateActual(baseline, experiment + " exclusive Revert");
                CheckSaved(baseline, experiment + " exclusive revert record");
                CheckDesktopReadback(baseline, experiment + " desktop after Revert");
                Debug.Log(Prefix + " EXCLUSIVE_ROLLBACK experiment=" + experiment + " result=verified");
            }
            else
            {
                Check(!stateManager.IsApplying && stateManager.Status.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0,
                    experiment + " unapplied exclusive request honestly reports failure");
                CheckStateActual(baseline, experiment + " failed exclusive recovered previous mode");
                CheckSaved(baseline, experiment + " failed exclusive retained previous record");
                CheckDesktopReadback(baseline, experiment + " desktop after rejection");
                Debug.LogWarning(Prefix + " UNVERIFIED exclusive fullscreen: experiment=" + experiment + " " + stateManager.Status);
                Debug.Log(Prefix + " EXCLUSIVE_REJECTED experiment=" + experiment + " rollback=verified actual=" +
                    stateManager.Actual.Mode + " " + stateManager.Actual.Width + "x" + stateManager.Actual.Height + " @ " +
                    stateManager.Actual.RefreshRate.numerator + "/" + stateManager.Actual.RefreshRate.denominator);
                yield return WaitDisplaySettled();
            }
            Check(stateManager.Confirmed.Equals(baseline) && hud.IsDisplaySettingsMenu && !Field<bool>(game, "_displayRefreshPending") &&
                !Field<bool>(game, "_displayDraftDirty") && Field<DisplayConfiguration>(game, "_displayDraft").Equals(stateManager.Chosen),
                experiment + " settled rollback restores baseline and consumes UI draft");
        }

        IEnumerator ObserveExclusiveState(DisplayConfiguration baseline, DisplayConfiguration requested, string experiment)
        {
            const float observationSeconds = 2f;
            // Keep the real 15-second transaction; never extend or restart its timer.
            Check(stateManager.AwaitingConfirmation && stateManager.SecondsRemaining > observationSeconds + 1f,
                experiment + " exclusive observation has sufficient confirmation time remaining");
            float start = Time.realtimeSinceStartup;
            Debug.Log(Prefix + " EXCLUSIVE_OBSERVE_BEGIN experiment=" + experiment + " seconds=" + observationSeconds +
                " remaining=" + stateManager.SecondsRemaining);
            while (true)
            {
                var actual = stateManager.Actual;
                var direct = Screen.currentResolution.refreshRateRatio;
                CheckQuiet(Application.isFocused && stateManager.AwaitingConfirmation && !stateManager.IsApplying &&
                    hud.DisplayConfirmationVisible && stateManager.SecondsRemaining > 0f,
                    experiment + " exclusive observation lost focus or pending confirmation");
                CheckQuiet(actual.Mode == FullScreenMode.ExclusiveFullScreen && Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen &&
                    actual.Width == requested.Width && actual.Height == requested.Height && Screen.width == requested.Width &&
                    Screen.height == requested.Height && actual.MonitorId == requested.MonitorId &&
                    SameStateRate(actual.RefreshRate.numerator, actual.RefreshRate.denominator, requested.RefreshNumerator, requested.RefreshDenominator) &&
                    SameStateRate(direct.numerator, direct.denominator, requested.RefreshNumerator, requested.RefreshDenominator),
                    experiment + " exclusive observation mode, size, monitor or rational refresh changed");
                if (Time.realtimeSinceStartup - start >= observationSeconds) break;
                yield return null;
            }
            Check(Application.isFocused && stateManager.AwaitingConfirmation && !stateManager.IsApplying &&
                hud.DisplayConfirmationVisible && HasButton("Revert") && stateManager.SecondsRemaining > 0f,
                experiment + " exclusive observation retained focus and active confirmation before Revert");
            CheckStateActual(requested, experiment + " observed exclusive candidate");
            Check(stateManager.Confirmed.Equals(baseline), experiment + " observation did not commit candidate");
            CheckSaved(baseline, experiment + " observation retained pending record");
            Debug.Log(Prefix + " EXCLUSIVE_OBSERVE_END experiment=" + experiment + " elapsed=" +
                (Time.realtimeSinceStartup - start) + " remaining=" + stateManager.SecondsRemaining);
        }

        void CheckDesktopReadback(DisplayConfiguration baseline, string context)
        {
            var desktop = Screen.currentResolution;
            var rate = desktop.refreshRateRatio;
            Check(desktop.width == baseline.Width && desktop.height == baseline.Height &&
                SameStateRate(rate.numerator, rate.denominator, baseline.RefreshNumerator, baseline.RefreshDenominator),
                context + " direct Unity currentResolution " + desktop.width + "x" + desktop.height + " @ " + rate.numerator + "/" + rate.denominator);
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
