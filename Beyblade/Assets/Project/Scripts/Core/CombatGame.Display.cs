using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        static readonly string[] DisplayMenuActions =
        {
            "Display mode -", "Display mode +", "Resolution -", "Resolution +",
            "Refresh rate -", "Refresh rate +", "Monitor -", "Monitor +",
            "VSync -", "VSync +", "FPS cap -", "FPS cap +",
            "Camera framing -", "Camera framing +",
            "Apply display settings", "Reset display settings", "Back to settings"
        };
        static readonly FullScreenMode[] SelectableDisplayModes =
        {
            FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed
        };
        static readonly int[] DisplayFpsCaps = { 30, 60, 120, 144, -1 };
        DisplaySettingsManager _displayUiManager;
        DisplayConfiguration _displayDraft;
        bool _displayDraftDirty, _displayRefreshPending;
        string _displayDraftNotice;
        int _displayConfirmationSeconds = -1;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        bool _nativeDisplayQaChecked, _nativeDisplayQaReady;
        string _nativeDisplayQaId;
#endif

        static string ModeLabel(FullScreenMode mode) => mode switch
        {
            FullScreenMode.FullScreenWindow => "Fullscreen Window (borderless)",
            FullScreenMode.ExclusiveFullScreen => "Exclusive Fullscreen",
            FullScreenMode.Windowed => "Windowed",
            _ => mode.ToString()
        };
        static string RefreshLabel(RefreshRate rate) => rate.denominator == 0 || rate.numerator == 0
            ? "Unknown" : rate.value.ToString("0.##") + " Hz";
        static string FpsLabel(int cap) => cap <= 0 ? "Unlimited" : cap.ToString();
        static RefreshRate DraftRefresh(DisplayConfiguration configuration) => new RefreshRate
        {
            numerator = configuration.RefreshNumerator, denominator = configuration.RefreshDenominator
        };

        string DisplayStatusSummary()
        {
            var manager = DisplaySettingsManager.Instance;
            if (!manager) return $"{UnityEngine.Screen.width}×{UnityEngine.Screen.height} • {ModeLabel(UnityEngine.Screen.fullScreenMode)}";
            var actual = manager.Actual;
            var chosen = manager.Chosen;
            string difference = chosen.Mode != actual.Mode || chosen.Width != actual.Width || chosen.Height != actual.Height
                ? $"\nChosen: {chosen.Width}×{chosen.Height} • {ModeLabel(chosen.Mode)}"
                : "";
            return $"Actual: {actual.Width}×{actual.Height} • {ModeLabel(actual.Mode)}\n" +
                   $"{RefreshLabel(actual.RefreshRate)} • {DisplayOptions.ClassifyAspect(actual.Width, actual.Height)}" + difference;
        }

        void AttachDisplayUi()
        {
            var manager = DisplaySettingsManager.Instance;
            if (_displayUiManager == manager) return;
            CloseDisplayUi();
            _displayUiManager = manager;
            if (!manager) return;
            manager.DisplayChanged += DisplayUiChanged;
            manager.StateChanged += DisplayUiStateChanged;
            _displayRefreshPending = true;
        }

        void DisplayUiChanged(DisplaySnapshot _) => _displayRefreshPending = true;
        void DisplayUiStateChanged()
        {
            _displayRefreshPending = true;
            // A manager coroutine can finish after this frame's Update. Restore
            // the draft and action availability at the settled state boundary,
            // rather than leaving every stepper disabled until the next frame.
            if (_displayUiManager && !_displayUiManager.IsApplying &&
                !_displayUiManager.AwaitingConfirmation && IsDisplayMenu)
                RefreshDisplaySettings();
        }

        void CloseDisplayUi()
        {
            if (_displayUiManager)
            {
                _displayUiManager.DisplayChanged -= DisplayUiChanged;
                _displayUiManager.StateChanged -= DisplayUiStateChanged;
            }
            _displayUiManager = null;
            if (_hud) _hud.HideDisplayConfirmation();
        }

        bool IsDisplayMenu => _screen == ScreenMode.Settings && _hud && _hud.IsDisplaySettingsMenu;
        void OpenDisplaySettings()
        {
            AttachDisplayUi();
            if (!_displayUiManager)
            {
                Show(ScreenMode.Settings, "Display settings", "Display service is unavailable.", "Back to settings");
                return;
            }
            _displayDraft = _displayUiManager.Chosen;
            _displayDraftDirty = false;
            _displayDraftNotice = null;
            Show(ScreenMode.Settings, "Display settings", DisplayDetailText(), DisplayMenuActions);
            _hud.ShowDisplaySteppers();
            RefreshDisplaySettings();
        }

        string MonitorName(string id)
        {
            if (_displayUiManager)
                foreach (var monitor in _displayUiManager.Monitors)
                    if (monitor.Id == id)
                    {
                        var native = _displayUiManager.GetNativeResolution(id);
                        return $"{monitor.Name} ({native.width}×{native.height} native)";
                    }
            return "Unknown monitor";
        }

        string DisplayDetailText()
        {
            var actual = _displayUiManager.Actual;
            string dpi = actual.Dpi > 0 ? $"{actual.Dpi:0.#} DPI ({actual.Dpi / 96f:P0})" : "Unknown DPI";
            string actualFps = actual.VSync ? FpsLabel(actual.FpsCap) + " (VSync takes priority)" : FpsLabel(actual.FpsCap);
            string status = _displayUiManager.Status;
            return $"ACTUAL • {ModeLabel(actual.Mode)}\n" +
                $"{actual.Width}×{actual.Height} • {DisplayOptions.ClassifyAspect(actual.Width, actual.Height)} • {RefreshLabel(actual.RefreshRate)}\n" +
                $"{MonitorName(actual.MonitorId)} • {dpi}\n" +
                $"VSync {(actual.VSync ? "On" : "Off")} • FPS cap {actualFps}\n" +
                $"Render scale {actual.RenderScale:P0} • nominal {Mathf.RoundToInt(actual.Width * actual.RenderScale)}×{Mathf.RoundToInt(actual.Height * actual.RenderScale)}\n" +
                (_displayDraftDirty ? "Pending selection — Apply to request the changes.\n" : "") +
                (string.IsNullOrEmpty(status) ? "" : status + "\n") +
                (string.IsNullOrEmpty(_displayDraftNotice) ? "" : _displayDraftNotice + "\n") +
                (string.IsNullOrEmpty(_input?.BindingMigrationNotice) ? "" : _input.BindingMigrationNotice + "\n") +
                "F11 / Alt+Enter: toggle fullscreen. Use the left/right buttons to select values.";
        }

        ResolutionOption DraftResolution(IReadOnlyList<ResolutionOption> options)
        {
            foreach (var option in options)
                if (option.Width == _displayDraft.Width && option.Height == _displayDraft.Height) return option;
            return default;
        }

        static string RefreshRateDisabledReason(FullScreenMode mode, bool busy, int refreshCount)
        {
            if (mode != FullScreenMode.ExclusiveFullScreen) return "Refresh selection requires Exclusive Fullscreen.";
            if (busy) return "Applying display settings.";
            return refreshCount > 1 ? null : "No alternative refresh rate for this resolution.";
        }

        void RefreshDisplaySettings()
        {
            if (!_displayUiManager || !_hud) return;
            if (!IsDisplayMenu)
            {
                if (_screen == ScreenMode.Settings && _arena && _profile != null)
                {
                    var settings = _profile.Settings;
                    string camera = _arena.DynamicCamera ? "Dynamic" : "Classic top-down";
                    _hud.RefreshSettingsDisplaySummary(
                        $"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]} • VFX {BeybladeCombat.Vfx.VfxQualitySettings.Tier}\n" +
                        $"{DisplayStatusSummary()}\nCamera shake: {(settings.CameraShake ? "On" : "Off")} • AI: {_difficulty}\nCamera: {camera} (session only)");
                }
                return;
            }
            if (!_displayDraftDirty) _displayDraft = _displayUiManager.Chosen;
            bool busy = _displayUiManager.IsApplying || _displayUiManager.AwaitingConfirmation;
            if (_displayDraftDirty && !busy) ReconcileDraftMonitor();
            var options = _displayUiManager.GetResolutions(_displayDraft.MonitorId);
            var resolution = DraftResolution(options);
            bool nativeMode = _displayDraft.Mode == FullScreenMode.FullScreenWindow;
            string native = nativeMode ? "Native — " : "";
            string size = $"{native}{_displayDraft.Width}×{_displayDraft.Height}";
            if (!nativeMode && resolution.IsNative) size += " (Native)";
            string resolutionReason = nativeMode ? "Borderless uses the monitor's desktop resolution." :
                busy ? "Applying display settings." : "No alternative supported resolution.";
            bool resolutionEnabled = !busy && !nativeMode && options.Count > 1;
            string refreshReason = RefreshRateDisabledReason(_displayDraft.Mode, busy, resolution.RefreshRates?.Length ?? 0);
            bool refreshEnabled = refreshReason == null;
            _hud.UpdateDisplaySteppers(DisplayDetailText(), new[]
            {
                ModeLabel(_displayDraft.Mode), size + " • " + DisplayOptions.ClassifyAspect(_displayDraft.Width, _displayDraft.Height),
                _displayDraft.Mode == FullScreenMode.ExclusiveFullScreen ? RefreshLabel(DraftRefresh(_displayDraft)) : "Desktop controlled",
                MonitorName(_displayDraft.MonitorId), _displayDraft.VSync ? "On" : "Off",
                FpsLabel(_displayDraft.FpsCap) + (_displayDraft.VSync ? " (VSync priority)" : ""),
                _displayDraft.LockAspect ? "Lock 16:9 (letterbox)" : "Adaptive (Hor+)"
            }, new[]
            {
                !busy, resolutionEnabled, refreshEnabled,
                !busy && _displayUiManager.Monitors.Count > 1, !busy, !busy, !busy
            }, new[]
            {
                "Applying display settings.", resolutionReason,
                refreshReason,
                busy ? "Applying display settings." : _displayUiManager.Monitors.Count == 0
                    ? "No monitor is available." : "Only one monitor is available.",
                "Applying display settings.", "Applying display settings.", "Applying display settings."
            }, !busy && _displayDraftDirty, !busy);
        }

        // A monitor may be unplugged while a user is editing an unapplied
        // draft. Do not leave an impossible target selected with disabled
        // monitor arrows; retain the remaining choices and explain the fallback.
        void ReconcileDraftMonitor()
        {
            var monitors = _displayUiManager.Monitors;
            if (monitors.Count == 0) return;
            foreach (var monitor in monitors)
                if (monitor.Id == _displayDraft.MonitorId) return;

            var replacement = monitors[0];
            foreach (var monitor in monitors)
                if (monitor.Id == _displayUiManager.Actual.MonitorId) { replacement = monitor; break; }

            _displayDraft.MonitorId = replacement.Id;
            _displayDraftNotice = "The selected monitor is no longer available. Selected " + replacement.Name + ".";
            if (_displayDraft.Mode == FullScreenMode.FullScreenWindow) SelectDraftNative();
            else if (_displayDraft.Mode == FullScreenMode.ExclusiveFullScreen)
            {
                var options = _displayUiManager.GetResolutions(replacement.Id);
                if (options.Count == 0)
                {
                    _displayDraft.Mode = FullScreenMode.FullScreenWindow;
                    SelectDraftNative();
                    _displayDraftNotice += " Exclusive modes are unavailable; selected native borderless.";
                }
                else SelectDraftResolution(DisplayOptions.NearestResolution(options, _displayDraft.Width, _displayDraft.Height));
            }
        }

        static int StepIndex(int index, int count, int direction)
        {
            if (count <= 0) return -1;
            if (index < 0) return direction > 0 ? 0 : count - 1;
            return (index + direction + count) % count;
        }

        void SelectDraftResolution(ResolutionOption option)
        {
            if (option.Width <= 0 || option.Height <= 0) return;
            _displayDraft.Width = option.Width;
            _displayDraft.Height = option.Height;
            var rate = DisplayOptions.NearestRefresh(option.RefreshRates, DraftRefresh(_displayDraft));
            _displayDraft.RefreshNumerator = rate.numerator;
            _displayDraft.RefreshDenominator = rate.denominator;
        }

        void SelectDraftNative()
        {
            var native = _displayUiManager.GetNativeResolution(_displayDraft.MonitorId);
            _displayDraft.Width = native.width;
            _displayDraft.Height = native.height;
            _displayDraft.RefreshNumerator = native.refreshRateRatio.numerator;
            _displayDraft.RefreshDenominator = native.refreshRateRatio.denominator;
        }

        static bool SameDisplayRate(RefreshRate left, RefreshRate right) =>
            left.denominator != 0 && right.denominator != 0 &&
            (ulong)left.numerator * right.denominator == (ulong)right.numerator * left.denominator;

        bool StepDisplayValue(string action)
        {
            int direction = action.EndsWith(" +", StringComparison.Ordinal) ? 1 : -1;
            var options = _displayUiManager.GetResolutions(_displayDraft.MonitorId);
            var monitors = _displayUiManager.Monitors;
            int index;
            switch (action)
            {
                case "Display mode -": case "Display mode +":
                    index = StepIndex(Array.IndexOf(SelectableDisplayModes, _displayDraft.Mode), SelectableDisplayModes.Length, direction);
                    // Avoid offering an exclusive mode if the target exposes no supported modes.
                    if (SelectableDisplayModes[index] == FullScreenMode.ExclusiveFullScreen && options.Count == 0)
                        index = StepIndex(index, SelectableDisplayModes.Length, direction);
                    _displayDraft.Mode = SelectableDisplayModes[index];
                    if (_displayDraft.Mode == FullScreenMode.FullScreenWindow) SelectDraftNative();
                    else if (_displayDraft.Mode == FullScreenMode.ExclusiveFullScreen)
                    {
                        SelectDraftNative();
                        SelectDraftResolution(DisplayOptions.NearestResolution(options, _displayDraft.Width, _displayDraft.Height));
                    }
                    else if (_displayUiManager.Confirmed.Mode == FullScreenMode.Windowed)
                    {
                        _displayDraft.Width = _displayUiManager.Confirmed.Width;
                        _displayDraft.Height = _displayUiManager.Confirmed.Height;
                    }
                    else
                    {
                        var remembered = _displayUiManager.RememberedWindowSize;
                        _displayDraft.Width = remembered.x;
                        _displayDraft.Height = remembered.y;
                    }
                    break;
                case "Resolution -": case "Resolution +":
                    if (_displayDraft.Mode == FullScreenMode.FullScreenWindow || options.Count < 2) return false;
                    index = -1;
                    for (int i = 0; i < options.Count; i++)
                        if (options[i].Width == _displayDraft.Width && options[i].Height == _displayDraft.Height) { index = i; break; }
                    SelectDraftResolution(options[StepIndex(index, options.Count, direction)]);
                    break;
                case "Refresh rate -": case "Refresh rate +":
                    if (_displayDraft.Mode != FullScreenMode.ExclusiveFullScreen) return false;
                    var rates = DraftResolution(options).RefreshRates;
                    if (rates == null || rates.Length < 2) return false;
                    index = -1;
                    for (int i = 0; i < rates.Length; i++)
                        if (SameDisplayRate(rates[i], DraftRefresh(_displayDraft))) { index = i; break; }
                    var rate = rates[StepIndex(index, rates.Length, direction)];
                    _displayDraft.RefreshNumerator = rate.numerator;
                    _displayDraft.RefreshDenominator = rate.denominator;
                    break;
                case "Monitor -": case "Monitor +":
                    if (monitors.Count < 2) return false;
                    index = -1;
                    for (int i = 0; i < monitors.Count; i++) if (monitors[i].Id == _displayDraft.MonitorId) { index = i; break; }
                    var target = monitors[StepIndex(index, monitors.Count, direction)];
                    _displayDraft.MonitorId = target.Id;
                    _displayDraftNotice = null;
                    if (_displayDraft.Mode == FullScreenMode.FullScreenWindow) SelectDraftNative();
                    else if (_displayDraft.Mode == FullScreenMode.ExclusiveFullScreen)
                    {
                        var targetOptions = _displayUiManager.GetResolutions(target.Id);
                        if (targetOptions.Count == 0)
                        {
                            _displayDraft.Mode = FullScreenMode.FullScreenWindow;
                            SelectDraftNative();
                            _displayDraftNotice = "The target monitor exposes no exclusive modes. Selected native borderless.";
                        }
                        else
                        {
                            var targetNative = _displayUiManager.GetNativeResolution(target.Id);
                            SelectDraftResolution(DisplayOptions.NearestResolution(targetOptions, targetNative.width, targetNative.height));
                        }
                    }
                    break;
                case "VSync -": case "VSync +": _displayDraft.VSync = !_displayDraft.VSync; break;
                case "FPS cap -": case "FPS cap +":
                    _displayDraft.FpsCap = DisplayFpsCaps[StepIndex(Array.IndexOf(DisplayFpsCaps, _displayDraft.FpsCap), DisplayFpsCaps.Length, direction)];
                    break;
                case "Camera framing -": case "Camera framing +": _displayDraft.LockAspect = !_displayDraft.LockAspect; break;
                default: return false;
            }
            _displayDraftDirty = true;
            RefreshDisplaySettings();
            return true;
        }

        static bool AltEnterHeld(Keyboard keyboard) => keyboard != null && keyboard.altKey.isPressed && keyboard.enterKey.isPressed;
        bool HandleDisplayAction(string action)
        {
            AttachDisplayUi();
            if (AltEnterHeld(Keyboard.current)) return true;
            var manager = _displayUiManager;
            if (manager && manager.AwaitingConfirmation)
            {
                if (action == "Keep") { if (_audio) _audio.UiClick(); manager.Keep(); }
                else if (action == "Revert") { if (_audio) _audio.UiClick(); manager.Revert(); }
                return true; // Reject all underlying HUD actions while confirmation is active.
            }
            if (action == "Keep" || action == "Revert") return true;
            if (action == "Display settings") { if (_audio) _audio.UiClick(); OpenDisplaySettings(); return true; }
            if (action == "Back to settings") { if (_audio) _audio.UiClick(); _displayDraftDirty = false; Settings(); return true; }
            if (!IsDisplayMenu || !manager) return false;
            if (Array.IndexOf(DisplayMenuActions, action) < 0) return false;
            if (manager.IsApplying) return true;
            if (_audio) _audio.UiClick();
            if (action == "Apply display settings")
            {
                if (_displayDraftDirty)
                {
                    _displayDraftDirty = false;
                    _displayDraftNotice = null;
                    manager.Apply(_displayDraft);
                }
            }
            else if (action == "Reset display settings")
            {
                _displayDraftDirty = false;
                _displayDraftNotice = null;
                manager.ResetDefaults();
            }
            else StepDisplayValue(action);
            _displayRefreshPending = true;
            return true;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Observe the actual coordinator input path in the external Win32 QA
        // player only. Never queue input or alter normal focus/toggle behavior.
        void ObserveNativeDisplayQaInput(Keyboard keyboard, DisplaySettingsManager manager, bool modal)
        {
            if (!_nativeDisplayQaChecked)
            {
                _nativeDisplayQaChecked = true;
                if (!OfflineRegression.IsRequested && !OnlineSmokeDriver.IsRequested)
                {
                    var arguments = Environment.GetCommandLineArgs();
                    int flag = Array.FindIndex(arguments, a => a.Equals("-display-native-qa", StringComparison.OrdinalIgnoreCase));
                    int id = Array.FindIndex(arguments, a => a.Equals("-display-native-qa-id", StringComparison.OrdinalIgnoreCase));
                    if (flag >= 0 && id >= 0 && id + 1 < arguments.Length &&
                        Guid.TryParseExact(arguments[id + 1], "N", out var guid))
                        _nativeDisplayQaId = guid.ToString("N");
                }
            }
            if (_nativeDisplayQaId == null || keyboard == null) return;

            bool current = keyboard == Keyboard.current && keyboard.added && keyboard.enabled;
            bool idle = !manager.IsApplying && !modal && !_hud.DisplayConfirmationVisible;
            if (!_nativeDisplayQaReady && Application.isFocused && _screen == ScreenMode.Menu &&
                current && idle && !keyboard.f11Key.isPressed)
            {
                _nativeDisplayQaReady = true;
                Debug.Log("DISPLAY_NATIVE_QA READY id=" + _nativeDisplayQaId + " frame=" + Time.frameCount +
                    " focused=" + Application.isFocused + " screen=" + _screen + " keyboard=" + keyboard.deviceId +
                    " layout=" + keyboard.layout + " enabled=" + keyboard.enabled + " idle=" + idle);
            }
            if (keyboard.f11Key.wasPressedThisFrame)
            {
                bool accepted = !modal && !manager.IsApplying &&
                    !(AltEnterHeld(keyboard) && keyboard.enterKey.wasPressedThisFrame);
                Debug.Log("DISPLAY_NATIVE_QA F11_EDGE id=" + _nativeDisplayQaId + " frame=" + Time.frameCount +
                    " focused=" + Application.isFocused + " screen=" + _screen + " keyboard=" + keyboard.deviceId +
                    " current=" + current + " enabled=" + keyboard.enabled + " held=" + keyboard.f11Key.isPressed +
                    " applying=" + manager.IsApplying + " modal=" + modal + " accepted=" + accepted);
            }
        }
#endif

        // The engine owns native Alt+Enter when Allow Fullscreen Switch is enabled.
        // Calling ToggleFullscreen for the same chord would race the engine.
        bool UpdateDisplayUi(Keyboard keyboard)
        {
            AttachDisplayUi();
            var manager = _displayUiManager;
            if (!manager || !_hud) return false;
            bool modal = manager.AwaitingConfirmation;
            if (modal)
            {
                int seconds = Mathf.CeilToInt(manager.SecondsRemaining);
                if (!_hud.DisplayConfirmationVisible || seconds != _displayConfirmationSeconds)
                {
                    _displayConfirmationSeconds = seconds;
                    _hud.ShowDisplayConfirmation(seconds);
                }
                _hud.MaintainDisplayConfirmationFocus();
            }
            else if (_hud.DisplayConfirmationVisible)
            {
                _hud.HideDisplayConfirmation();
                _displayConfirmationSeconds = -1;
            }
            if (_displayRefreshPending)
            {
                _displayRefreshPending = false;
                RefreshDisplaySettings();
            }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ObserveNativeDisplayQaInput(keyboard, manager, modal);
#endif
            if (keyboard == null) return false;
            if (modal && keyboard.escapeKey.wasPressedThisFrame) { manager.Revert(); return true; }
            if (AltEnterHeld(keyboard) && keyboard.enterKey.wasPressedThisFrame) return true;
            if (keyboard.f11Key.wasPressedThisFrame)
            {
                if (!modal && !manager.IsApplying)
                {
                    _displayDraftDirty = false;
                    manager.ToggleFullscreen();
                }
                return true;
            }
            return false;
        }
    }
}
