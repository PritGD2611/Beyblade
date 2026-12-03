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
                    yield return Click("Apply display settings");
                    deadline = Time.realtimeSinceStartup + 15f;
                    while (!stateManager.AwaitingConfirmation && stateManager.IsApplying && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    if (stateManager.AwaitingConfirmation)
                    {
                        yield return WaitDisplayConfirmation(FullScreenMode.ExclusiveFullScreen);
                        var exclusive = stateManager.Chosen;
                        CheckStateActual(exclusive, "exclusive candidate");
                        Check(stateManager.Confirmed.Equals(fullscreen), "exclusive candidate not committed");
                        CheckSaved(fullscreen, "exclusive pending record");
                        yield return Capture("state-05-exclusive-confirmation");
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

                phase = "non-risky frame pacing and native reset";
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
            Check(actual.VSync == expected.VSync && actual.FpsCap == expected.FpsCap &&
                actual.VSync == (QualitySettings.vSyncCount > 0) && actual.FpsCap == Application.targetFrameRate,
                context + " actual engine pacing");
            if (expected.Mode == FullScreenMode.ExclusiveFullScreen && expected.RefreshDenominator != 0)
                Check(actual.RefreshRate.denominator != 0 &&
                    (ulong)actual.RefreshRate.numerator * expected.RefreshDenominator ==
                    (ulong)expected.RefreshNumerator * actual.RefreshRate.denominator,
                    context + " actual exclusive refresh");
        }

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
