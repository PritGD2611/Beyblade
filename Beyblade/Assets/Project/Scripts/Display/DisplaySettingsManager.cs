using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Diagnostics;
using System.Runtime.InteropServices;
#endif

namespace BeybladeCombat
{
    /// <summary>Owns Unity display mutations, verified transitions, and confirmed display preferences.</summary>
    public sealed class DisplaySettingsManager : MonoBehaviour
    {
        public static DisplaySettingsManager Instance { get; private set; }
        public DisplaySnapshot Actual { get; private set; }
        public DisplayConfiguration Chosen { get; private set; }
        public DisplayConfiguration Confirmed { get; private set; }
        public IReadOnlyList<ResolutionOption> Resolutions => _resolutions;
        public IReadOnlyList<MonitorOption> Monitors => _monitors;
        /// <summary>Last confirmed non-maximized window client size, or the safe initial window size.</summary>
        public Vector2Int RememberedWindowSize => _window.width > 0 && _window.height > 0
            ? _window.size : new Vector2Int(1280, 720);
        public bool IsApplying { get; private set; }
        public bool AwaitingConfirmation { get; private set; }
        public bool PreserveLaunchDisplay { get; private set; }
        public float SecondsRemaining => AwaitingConfirmation ? Mathf.Max(0, _deadline - Time.realtimeSinceStartup) : 0;
        public string Status { get; private set; } = "";
        public event Action<DisplaySnapshot> DisplayChanged;
        public event Action StateChanged;

        const float ConfirmationSeconds = 15f;
        const float PollSeconds = .5f;
        const float SettleSeconds = 3f;
        const float WindowSaveDelay = .75f;
        enum Operation { Startup, Candidate, Restore, Reset }

        readonly List<DisplayInfo> _layout = new List<DisplayInfo>();
        readonly List<DisplayInfo> _lastLayout = new List<DisplayInfo>();
        readonly Dictionary<string, Resolution> _desktopModes = new Dictionary<string, Resolution>(StringComparer.Ordinal);
        readonly List<string> _staleMonitorIds = new List<string>();
        MonitorOption[] _monitors = Array.Empty<MonitorOption>();
        ResolutionOption[] _resolutions = Array.Empty<ResolutionOption>();
        string _currentMonitorId, _resolutionMonitorId, _windowMonitorId, _pendingWindowMonitorId;
        RectInt _window, _pendingWindow;
        float _nextPoll, _deadline, _windowSaveAt, _dpi;
        int _frameWidth, _frameHeight;
        bool _initialized, _verified, _windowSavePending, _wasFocused;
        bool _hasVerified, _isolatedPersistence, _headless, _observeSession;
        RectInt _latestNormalWindow;
        string _latestNormalMonitorId;
        bool _latestNormalValid;
        bool _observedMaximized;
        bool _nativeMaximized;
        FullScreenMode _lastMaximizeProbeMode;
        int _lastNormalWidth, _lastNormalHeight;
        Vector2Int _lastNormalPosition;
        string _persistenceKey = DisplayPersistence.Key;
        bool _snapshotInitialized;
        string _attemptFailure, _adjustment;

        /// <summary>Initializes before the HUD is created. Launch overrides and Editor runs never access normal preferences.</summary>
        public void Initialize(ProfileSettings legacy, bool preserveLaunchDisplay)
            => Initialize(legacy, preserveLaunchDisplay, null);

        /// <summary>Native QA may supply an explicit unique display.v2.qa.* key and its own legacy profile.</summary>
        public void Initialize(ProfileSettings legacy, bool preserveLaunchDisplay, string isolatedPersistenceKey)
        {
            if (_initialized) return;
            if (Instance != null && Instance != this)
            {
                UnityEngine.Debug.LogError("DISPLAY duplicate manager");
                enabled = false;
                return;
            }
            Instance = this;
            _initialized = true;
            var arguments = Environment.GetCommandLineArgs();
            _headless = HasFlag(arguments, "-nographics") || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            _isolatedPersistence = !string.IsNullOrWhiteSpace(isolatedPersistenceKey) &&
                isolatedPersistenceKey.StartsWith("display.v2.qa.", StringComparison.Ordinal) &&
                isolatedPersistenceKey.Length > "display.v2.qa.".Length;
            if (_isolatedPersistence)
            {
                _persistenceKey = isolatedPersistenceKey;
                UnityEngine.Debug.Log("DISPLAY native QA persistence key=" + _persistenceKey);
            }
            PreserveLaunchDisplay = _headless || preserveLaunchDisplay || Application.isEditor || HasScreenOverride(arguments) ||
                ((HasFlag(arguments, "-display-native-qa") || !string.IsNullOrEmpty(isolatedPersistenceKey)) && !_isolatedPersistence);
            _observeSession = !preserveLaunchDisplay && !Application.isEditor && !_headless;
            _wasFocused = Application.isFocused;
            if (_headless)
            {
                // Batch online peers have no native window. Avoid monitor enumeration, DPI,
                // swapchain mutations, and all preference reads/writes in this path.
                Actual = new DisplaySnapshot
                {
                    Width = Screen.width, Height = Screen.height, Mode = Screen.fullScreenMode,
                    SafeArea = new Rect(0, 0, Screen.width, Screen.height),
                    VSync = QualitySettings.vSyncCount > 0, FpsCap = Application.targetFrameRate,
                    RenderScale = 1
                };
                Confirmed = Chosen = FromActual(DisplayPersistence.Defaults());
                SetStatus("Headless launch display preserved.");
                return;
            }
            RefreshMonitors(true);
            Observe();
            Confirmed = Chosen = FromActual(DisplayPersistence.Defaults());
            if (PreserveLaunchDisplay)
            {
                _hasVerified = _observeSession;
                if (_observeSession) CaptureConfirmedWindow();
                SetStatus(_isolatedPersistence ? "Launch display preserved; using isolated QA preferences." :
                    "Launch display preserved; display changes are session only.");
                return;
            }

            bool reset = HasFlag(arguments, "-reset-display");
            if (reset) DisplayPersistence.Clear(_persistenceKey);
            DisplayConfiguration desired;
            if (reset)
                desired = DisplayPersistence.Defaults();
            else if (!DisplayPersistence.TryLoad(out desired, out _window, out _windowMonitorId, _persistenceKey))
                desired = PlayerPrefs.HasKey(_persistenceKey) ? DisplayPersistence.Defaults() : DisplayPersistence.MigrateLegacy(legacy);

            if (_window.width <= 0 && desired.Mode == FullScreenMode.Windowed && desired.Width > 0)
            {
                _window = new RectInt(0, 0, desired.Width, desired.Height);
                _windowMonitorId = desired.MonitorId;
            }
            Begin(desired, Operation.Startup, reset ? "Resetting display at startup." : "Applying saved display settings.");
        }

        /// <summary>True when the process received an explicit Unity screen/window launch override.</summary>
        public static bool HasScreenOverride(string[] arguments)
        {
            return HasFlag(arguments, "-screen-width") || HasFlag(arguments, "-screen-height") ||
                   HasFlag(arguments, "-screen-fullscreen") || HasFlag(arguments, "-window-mode") ||
                   HasFlag(arguments, "-popupwindow") || HasFlag(arguments, "-monitor");
        }

        static bool HasFlag(string[] arguments, string flag)
        {
            if (arguments == null) return false;
            foreach (var arg in arguments)
                if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Returns supported options for a monitor being edited, without applying the draft.</summary>
        public IReadOnlyList<ResolutionOption> GetResolutions(string monitorId)
        {
            int index = FindMonitor(monitorId);
            if (index < 0) return Array.Empty<ResolutionOption>();
            var monitor = _monitors[index];
            if (monitor.Id == _resolutionMonitorId) return _resolutions;
            return BuildOptions(monitor);
        }

        /// <summary>Returns the cached desktop mode, retained even during exclusive fullscreen.</summary>
        public Resolution GetNativeResolution(string monitorId)
        {
            if (_headless) return default;
            int index = FindMonitor(monitorId);
            return index >= 0 ? DesktopMode(_monitors[index]) :
                string.IsNullOrEmpty(monitorId) ? Screen.currentResolution : default;
        }

        /// <summary>Changes graphics quality without resetting the user's frame pacing preferences.</summary>
        public void ApplyGraphicsQuality(int level)
        {
            if (!_initialized || _headless || level < 0 || level >= QualitySettings.names.Length) return;
            // Quality changes can reset vSync. Preserve the actual launch pacing even in CLI/QA sessions.
            var timing = IsApplying || AwaitingConfirmation ? Chosen : Confirmed;
            if (QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level);
            ApplyTiming(timing);
            Observe();
        }

        /// <summary>Requests a display change. Dangerous changes must pass readback before confirmation.</summary>
        public void Apply(DisplayConfiguration request)
        {
            if (!_initialized || _headless || IsApplying || AwaitingConfirmation) return;
            if (Application.isEditor)
            {
                SetStatus("Native window mode changes are unavailable in the Editor.");
                return;
            }
            RefreshMonitors(false);
            Observe();
            // A draft that changes only timing or framing must not normalize or resize
            // the existing window (including intentionally oversized CLI test viewports).
            if (!Risky(Chosen, request) || MatchesGeometry(Actual, request))
            {
                ApplyNonGeometry(request);
                return;
            }
            CaptureConfirmedWindow();
            Begin(request, Operation.Candidate, "Applying display settings.");
        }

        void ApplyNonGeometry(DisplayConfiguration request)
        {
            var normalized = DisplayPersistence.Normalize(request);
            var previous = Confirmed;
            ApplyTiming(normalized);
            Observe();
            if (Actual.VSync != normalized.VSync || Actual.FpsCap != normalized.FpsCap)
            {
                ApplyTiming(previous);
                Observe();
                SetStatus("Frame pacing request was not applied; previous settings restored.");
                return;
            }
            // Keep the observed launch geometry; never call SetResolution or MoveMainWindowTo here.
            CaptureConfirmedWindow();
            var confirmed = Confirmed;
            confirmed.VSync = Actual.VSync;
            confirmed.FpsCap = Actual.FpsCap;
            confirmed.LockAspect = normalized.LockAspect;
            Confirmed = Chosen = confirmed;
            _hasVerified = true;
            _adjustment = "";
            SetStatus(SaveConfirmed() ? "Frame pacing and camera framing verified; window unchanged." :
                "Frame pacing and camera framing verified; preferences could not be saved.");
        }

        /// <summary>Commits only the verified candidate currently shown by the engine.</summary>
        public void Keep()
        {
            if (!AwaitingConfirmation || IsApplying) return;
            RefreshMonitors(false);
            Observe();
            if (Chosen.Mode == FullScreenMode.Windowed && !TryWindow(out _)) return;
            if (!Matches(Actual, Chosen))
            {
                Revert();
                return;
            }
            AwaitingConfirmation = false;
            Commit("Display settings kept.");
        }

        /// <summary>Restores the previously confirmed configuration and window geometry.</summary>
        public void Revert()
        {
            if (!AwaitingConfirmation || IsApplying) return;
            AwaitingConfirmation = false;
            Begin(Confirmed, Operation.Restore, "Reverting to previously confirmed display settings.");
        }

        /// <summary>Recovers to safe native borderless defaults without importing legacy settings again.</summary>
        public void ResetDefaults()
        {
            if (!_initialized || _headless || IsApplying || Application.isEditor) return;
            AwaitingConfirmation = false;
            var defaults = DisplayPersistence.Defaults();
            defaults.MonitorId = _currentMonitorId;
            Begin(defaults, Operation.Reset, "Resetting to native borderless display.");
        }

        /// <summary>Toggles borderless and the remembered window geometry. Native Alt+Enter is observed separately.</summary>
        public void ToggleFullscreen()
        {
            if (!_initialized || _headless || IsApplying || AwaitingConfirmation || Application.isEditor) return;
            Observe();
            CaptureConfirmedWindow();
            bool windowed = Actual.Mode == FullScreenMode.Windowed || Actual.Mode == FullScreenMode.MaximizedWindow ||
                (Confirmed.Mode == FullScreenMode.Windowed && IsNativeDecoratedMaximized());
            if (windowed && _observedMaximized) AdoptLatestNormalWindow();
            Begin(ToggleTarget(windowed), Operation.Candidate, "Toggling display mode.");
        }

        DisplayConfiguration ToggleTarget(bool fullscreen)
        {
            var target = Confirmed;
            target.Mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            target.MonitorId = _currentMonitorId;
            target.Width = fullscreen ? 0 : _window.width;
            target.Height = fullscreen ? 0 : _window.height;
            target.RefreshNumerator = target.RefreshDenominator = 0;
            return target;
        }

        void Begin(DisplayConfiguration request, Operation operation, string message)
        {
            RefreshMonitors(false);
            _adjustment = "";
            if (!TryResolve(request, out var resolved, out var reason))
            {
                if (operation == Operation.Candidate)
                {
                    SetStatus(reason);
                    return;
                }
                resolved = SafeDefaults(request.LockAspect);
                resolved.VSync = request.VSync;
                resolved.FpsCap = DisplayPersistence.Normalize(request).FpsCap;
                message += " " + reason;
            }
            if (!string.IsNullOrEmpty(reason)) _adjustment = reason;
            Chosen = resolved;
            RefreshOptions(resolved.MonitorId);
            IsApplying = true;
            AwaitingConfirmation = false;
            _windowSavePending = false;
            SetStatus(message);
            StartCoroutine(Transition(operation));
        }

        IEnumerator Transition(Operation operation)
        {
            bool requiresConfirmation = operation == Operation.Candidate && Risky(Confirmed, Chosen);
            yield return Attempt(Chosen, operation != Operation.Candidate || requiresConfirmation);
            if (_verified)
            {
                IsApplying = false;
                if (requiresConfirmation)
                {
                    AwaitingConfirmation = true;
                    _deadline = Time.realtimeSinceStartup + ConfirmationSeconds;
                    SetStatus(Adjusted("Keep these settings? Reverting in 15 s."));
                }
                else
                {
                    if (operation == Operation.Reset)
                    {
                        _window = default;
                        _windowMonitorId = null;
                        _latestNormalValid = false;
                    }
                    Commit(operation == Operation.Restore ? "Previous display settings restored." :
                           operation == Operation.Reset ? "Native display defaults restored." : "Display settings verified.");
                }
                yield break;
            }

            string failure = _attemptFailure;
            UnityEngine.Debug.LogWarning("DISPLAY request failed: " + failure);
            if (operation == Operation.Candidate)
            {
                if (TryResolve(Confirmed, out var restore, out _))
                {
                    Chosen = restore;
                    SetStatus("Display request failed. Restoring previous settings.");
                    yield return Attempt(Chosen);
                    if (_verified)
                    {
                        IsApplying = false;
                        Commit("Display request failed: " + failure + ". Previous settings restored.");
                        yield break;
                    }
                }
            }

            // A saved mode can disappear when a monitor is disconnected; never retry it indefinitely.
            Chosen = SafeDefaults(Confirmed.LockAspect);
            RefreshOptions(Chosen.MonitorId);
            SetStatus("Display request failed. Recovering to native borderless.");
            yield return Attempt(Chosen);
            IsApplying = false;
            if (_verified)
                Commit("Display request failed: " + failure + ". Native borderless restored.");
            else
            {
                Chosen = Confirmed;
                RefreshOptions(Chosen.MonitorId);
                SetStatus("Display request failed: " + failure + ". Recovery failed: " + _attemptFailure + ". Use Reset display settings.");
            }
        }

        IEnumerator Attempt(DisplayConfiguration request, bool positionWindow = true)
        {
            _verified = false;
            _attemptFailure = "";
            int index = FindMonitor(request.MonitorId);
            if (index >= 0 && _monitors[index].Id != _currentMonitorId)
            {
                var destination = _monitors[index];
                var move = Screen.MoveMainWindowTo(destination.Display, Vector2Int.zero);
                float moveDeadline = Time.realtimeSinceStartup + SettleSeconds;
                while (move != null && !move.isDone && Time.realtimeSinceStartup < moveDeadline)
                    yield return null;
                RefreshMonitors(true);
                if (_currentMonitorId != destination.Id)
                {
                    _attemptFailure = "Monitor move was not applied";
                    yield break;
                }
                // Window decorations scale with the destination monitor's effective DPI.
                // Re-resolve after moving instead of clamping with the origin monitor's DPI.
                RefreshFrameMetrics();
                if (!TryResolve(request, out request, out var adjustment))
                {
                    _attemptFailure = adjustment;
                    yield break;
                }
                Chosen = request;
                if (!string.IsNullOrEmpty(adjustment)) _adjustment = adjustment;
            }

            Observe();
            bool alreadyApplied = MatchesGeometry(Actual, request);
            UnityEngine.Debug.Log("DISPLAY request " + Describe(request));
            ApplyTiming(request);
            var rate = Rate(request);
            if (rate.denominator == 0) rate = new RefreshRate { numerator = 0, denominator = 1 };
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (request.Mode == FullScreenMode.Windowed &&
                (Actual.Mode == FullScreenMode.Windowed || Actual.Mode == FullScreenMode.MaximizedWindow) && !alreadyApplied)
            {
                var window = WindowHandle();
                if (window != IntPtr.Zero && IsZoomed(window)) ShowWindow(window, 9); // SW_RESTORE
            }
#endif
            if (!alreadyApplied)
                Screen.SetResolution(request.Width, request.Height, request.Mode, rate);

            // Unity changes the real window at the end of the frame; require two frames and
            // allow additional time for exclusive mode / monitor transitions to settle.
            yield return null;
            yield return null;
            float end = Time.realtimeSinceStartup + SettleSeconds;
            while (true)
            {
                RefreshMonitors(false);
                Observe();
                if (Matches(Actual, request) && !IsNativeWindowUnavailable()) break;
                if (Time.realtimeSinceStartup >= end)
                {
                    _attemptFailure = "Requested " + Describe(request) + ", actual " + Describe(Actual);
                    yield break;
                }
                yield return null;
            }

            if (request.Mode == FullScreenMode.Windowed && (positionWindow || !alreadyApplied || request.MonitorId != _windowMonitorId))
            {
                index = FindMonitor(request.MonitorId);
                if (index >= 0)
                {
                    var target = _monitors[index];
                    RefreshFrameMetrics();
                    RectInt rect = WindowRectFor(request, target);
                    var move = Screen.MoveMainWindowTo(target.Display, rect.position);
                    float moveDeadline = Time.realtimeSinceStartup + SettleSeconds;
                    while (move != null && !move.isDone && Time.realtimeSinceStartup < moveDeadline)
                        yield return null;
                    if (move != null && !move.isDone)
                    {
                        _attemptFailure = "Window positioning did not complete";
                        yield break;
                    }
                    yield return null;
                    RefreshMonitors(true);
                    Observe();
                    if (!Matches(Actual, request))
                    {
                        _attemptFailure = "Window changed during positioning: " + Describe(Actual);
                        yield break;
                    }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                    if (!TryNativeWindow(out var outer, out var workArea))
                    {
                        _attemptFailure = "Native window geometry is unavailable";
                        yield break;
                    }
                    if (outer.width > workArea.width || outer.height > workArea.height)
                    {
                        // The measured non-client frame can exceed the startup estimate.
                        // Shrink the client by the observed excess, verify, then re-clamp the origin.
                        request.Width -= Mathf.Max(0, outer.width - workArea.width);
                        request.Height -= Mathf.Max(0, outer.height - workArea.height);
                        if (request.Width <= 0 || request.Height <= 0)
                        {
                            _attemptFailure = "Native outer window " + outer + " exceeds desktop work area " + workArea;
                            yield break;
                        }
                        Chosen = request;
                        _adjustment = "Window size was clamped using the measured native frame.";
                        Screen.SetResolution(request.Width, request.Height, request.Mode, rate);
                        yield return null;
                        yield return null;
                        float resizeDeadline = Time.realtimeSinceStartup + SettleSeconds;
                        while (true)
                        {
                            Observe();
                            if (Matches(Actual, request) && TryNativeWindow(out outer, out workArea)) break;
                            if (Time.realtimeSinceStartup >= resizeDeadline)
                            {
                                _attemptFailure = "Clamped window size was not applied";
                                yield break;
                            }
                            yield return null;
                        }
                    }
                    var clamped = DisplayOptions.ClampWindow(new RectInt(rect.position, outer.size), workArea);
                    // Unity's move coordinates can refer to a different non-client frame
                    // origin (e.g. invisible resize borders). The saved geometry uses
                    // GetWindowRect, so verify and correct in that same native space.
                    UnityEngine.Debug.Log("DISPLAY native positioning requested=" + clamped + " initial=" + outer);
                    if (!ContainsRect(workArea, outer) || outer.position != clamped.position)
                    {
                        if (!TrySetNativeWindowOrigin(clamped.position))
                        {
                            _attemptFailure = "Native window position correction could not be applied";
                            yield break;
                        }
                        float correctionDeadline = Time.realtimeSinceStartup + SettleSeconds;
                        yield return null;
                        while (true)
                        {
                            RefreshMonitors(false);
                            Observe();
                            if (TryNativeWindow(out outer, out workArea) && ContainsRect(workArea, outer) &&
                                outer.position == clamped.position && Matches(Actual, request)) break;
                            if (Time.realtimeSinceStartup >= correctionDeadline)
                            {
                                _attemptFailure = "Native window bounds or position did not match the corrected request: requested " +
                                    clamped + ", actual " + outer;
                                yield break;
                            }
                            yield return null;
                        }
                    }
                    UnityEngine.Debug.Log("DISPLAY native outer window " + outer + " within " + workArea);
#else
                    var position = Screen.mainWindowPosition;
                    int tolerance = Mathf.CeilToInt(8 * Mathf.Max(1, _dpi / 96f));
                    if (Mathf.Abs(position.x - rect.x) > tolerance || Mathf.Abs(position.y - rect.y) > tolerance)
                    {
                        _attemptFailure = "Window position requested " + rect.position + ", actual " + position;
                        yield break;
                    }
                    UnityEngine.Debug.Log("DISPLAY window position " + position + " within " + target.WorkArea);
#endif
                }
            }

            _verified = true;
            UnityEngine.Debug.Log("DISPLAY verified " + Describe(Actual));
        }

        bool TryResolve(DisplayConfiguration source, out DisplayConfiguration result, out string reason)
        {
            result = DisplayPersistence.Normalize(source);
            reason = "";
            if (!string.IsNullOrEmpty(result.MonitorId) && !ContainsMonitor(result.MonitorId))
            {
                reason = "The selected monitor is no longer connected.";
                return false;
            }
            int index = FindMonitor(result.MonitorId);
            if (index < 0)
            {
                var desktop = Screen.currentResolution;
                if (result.Mode == FullScreenMode.ExclusiveFullScreen)
                {
                    reason = "No monitor supports exclusive fullscreen.";
                    return false;
                }
                result.MonitorId = null;
                result.Width = result.Mode == FullScreenMode.FullScreenWindow ? desktop.width : (result.Width > 0 ? result.Width : 1280);
                result.Height = result.Mode == FullScreenMode.FullScreenWindow ? desktop.height : (result.Height > 0 ? result.Height : 720);
                SetRate(ref result, desktop.refreshRateRatio);
                return result.Width > 0 && result.Height > 0;
            }

            var monitor = _monitors[index];
            result.MonitorId = monitor.Id;
            var native = DesktopMode(monitor);
            if (result.Mode == FullScreenMode.FullScreenWindow)
            {
                if (source.Width > 0 && source.Height > 0 &&
                    (source.Width != native.width || source.Height != native.height))
                    reason = "Borderless uses the selected monitor's native desktop resolution.";
                result.Width = native.width;
                result.Height = native.height;
                SetRate(ref result, native.refreshRateRatio);
                return true;
            }

            if (result.Mode == FullScreenMode.Windowed)
            {
                int width = result.Width > 0 ? result.Width : _window.width > 0 ? _window.width : 1280;
                int height = result.Height > 0 ? result.Height : _window.height > 0 ? _window.height : 720;
                var frame = FrameSize();
                int requestedWidth = width, requestedHeight = height;
                if (monitor.Id == _currentMonitorId)
                {
                    if (monitor.WorkArea.width > 0) width = Mathf.Min(width, Mathf.Max(1, monitor.WorkArea.width - frame.x));
                    if (monitor.WorkArea.height > 0) height = Mathf.Min(height, Mathf.Max(1, monitor.WorkArea.height - frame.y));
                }
                if (width != requestedWidth || height != requestedHeight)
                    reason = "Window size was clamped to the monitor's usable desktop.";
                result.Width = width;
                result.Height = height;
                SetRate(ref result, native.refreshRateRatio);
                return true;
            }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var options = BuildOptions(monitor);
            var option = DisplayOptions.NearestResolution(options, result.Width, result.Height);
            if (option.Width <= 0 || option.RefreshRates == null || option.RefreshRates.Length == 0)
            {
                reason = "Exclusive fullscreen has no supported modes on this monitor.";
                return false;
            }
            result.Width = option.Width;
            result.Height = option.Height;
            SetRate(ref result, DisplayOptions.NearestRefresh(option.RefreshRates, Rate(result)));
            if ((source.Width > 0 && source.Height > 0 && (source.Width != result.Width || source.Height != result.Height)) ||
                (source.RefreshDenominator != 0 && !SameRate(Rate(source), Rate(result))))
                reason = "The closest supported exclusive resolution and refresh rate were selected.";
            return true;
#else
            reason = "Exclusive fullscreen is not available on this platform.";
            return false;
#endif
        }

        DisplayConfiguration SafeDefaults(bool lockAspect)
        {
            var value = DisplayPersistence.Defaults();
            value.LockAspect = lockAspect;
            value.MonitorId = PrimaryMonitorId() ?? _currentMonitorId;
            if (TryResolve(value, out var resolved, out _)) return resolved;
            value.Width = Mathf.Max(1, Screen.currentResolution.width);
            value.Height = Mathf.Max(1, Screen.currentResolution.height);
            return value;
        }

        void Commit(string status)
        {
            Confirmed = Chosen = FromActual(Chosen);
            if (Confirmed.Mode == FullScreenMode.Windowed)
                CaptureConfirmedWindow();
            Chosen = Confirmed;
            _hasVerified = true;
            RefreshOptions(Confirmed.MonitorId);
            SetStatus(Adjusted(SaveConfirmed() ? status : status + " Preferences could not be saved."));
        }

        bool SaveConfirmed()
        {
            if (PreserveLaunchDisplay && !_isolatedPersistence) return true;
            try
            {
                DisplayPersistence.Save(Confirmed, _window, _windowMonitorId, _persistenceKey);
                return true;
            }
            catch (PlayerPrefsException ex)
            {
                UnityEngine.Debug.LogWarning("DISPLAY preference save failed: " + ex.Message);
                return false;
            }
        }

        void Update()
        {
            if (!_initialized || _headless || Instance != this) return;
            float now = Time.realtimeSinceStartup;
            bool focusChanged = _wasFocused != Application.isFocused;
            _wasFocused = Application.isFocused;
            bool polled = focusChanged || now >= _nextPoll;
            if (polled)
            {
                _nextPoll = now + PollSeconds;
                RefreshMonitors(false);
                _dpi = DisplayOptions.EffectiveWindowDpi();
            }
            Observe();
            if (IsApplying) return;
            if (AwaitingConfirmation)
            {
                // A minimized window cannot provide valid native geometry. Preserve the
                // deadline and revert immediately on restore if it has expired.
                if (IsNativeWindowUnavailable()) return;
                if (now >= _deadline || !Matches(Actual, Chosen))
                    Revert();
                return;
            }
            if ((!_observeSession && !_isolatedPersistence) || Application.isEditor || !_hasVerified) return;

            // A minimized or temporarily unavailable HWND can expose transient screen
            // dimensions even when the mode is unchanged. Do not reconcile or persist
            // those observations. The pending confirmation deadline is handled above.
            if (IsNativeWindowUnavailable()) return;

            CacheNormalWindow(polled);

            if (!string.IsNullOrEmpty(Confirmed.MonitorId) && !ContainsMonitor(Confirmed.MonitorId))
            {
                var fallback = SafeDefaults(Confirmed.LockAspect);
                fallback.VSync = Confirmed.VSync;
                fallback.FpsCap = Confirmed.FpsCap;
                Begin(fallback, Operation.Startup, "Monitor disconnected; recovering to native borderless.");
                return;
            }

            // Windows maximize is a window state, not a fullscreen request. Unity can
            // report MaximizedWindow instead of Windowed when the OS maximizes the HWND.
            // Retain the real engine snapshot while keeping the restored window as the
            // confirmed configuration; never turn an ordinary maximize into borderless.
            if (Confirmed.Mode == FullScreenMode.Windowed && (polled || Actual.Mode != _lastMaximizeProbeMode))
            {
                _lastMaximizeProbeMode = Actual.Mode;
                _nativeMaximized = IsNativeDecoratedMaximized();
            }
            if (Confirmed.Mode == FullScreenMode.Windowed &&
                (Actual.Mode == FullScreenMode.MaximizedWindow || _nativeMaximized))
            {
                if (!_observedMaximized)
                {
                    _observedMaximized = true;
                    AdoptLatestNormalWindow();
                    Chosen = Confirmed;
                    UnityEngine.Debug.Log("DISPLAY native maximize observed raw=" + Describe(Actual) + NativeWindowDiagnostic());
                    SaveConfirmed();
                    SetStatus("Window maximized; restored window geometry retained.");
                }
                return;
            }
            if (_observedMaximized)
            {
                _observedMaximized = false;
                UnityEngine.Debug.Log("DISPLAY native maximize ended raw=" + Describe(Actual) + NativeWindowDiagnostic());
                if (Actual.Mode == FullScreenMode.Windowed)
                    SetStatus("Window restored.");
            }

            // The native Unity Alt+Enter path can change the mode without invoking our API.
            // Adopt the observed direction once; never invert the new mode a second time.
            if (Actual.Mode != Confirmed.Mode)
            {
                if (Actual.Width <= 0 || Actual.Height <= 0 || IsNativeWindowUnavailable()) return;
                UnityEngine.Debug.Log("DISPLAY external mode observed raw=" + Describe(Actual) + NativeWindowDiagnostic());
                if (Confirmed.Mode == FullScreenMode.Windowed) AdoptLatestNormalWindow();
                var external = ToggleTarget(Actual.Mode != FullScreenMode.Windowed);
                Begin(external, Operation.Candidate, "System display mode changed.");
                return;
            }

            if (polled && Confirmed.Mode == FullScreenMode.FullScreenWindow &&
                (Actual.Width != Confirmed.Width || Actual.Height != Confirmed.Height ||
                 Actual.MonitorId != Confirmed.MonitorId))
            {
                var native = Confirmed;
                native.MonitorId = _currentMonitorId;
                Begin(native, Operation.Startup, "Desktop display changed; following native resolution.");
                return;
            }

            if (polled && Confirmed.Mode == FullScreenMode.Windowed)
                ObserveWindow(now);
        }

        void ObserveWindow(float now)
        {
            if (!TryWindow(out var window)) return;
            if (window.Equals(_window) && _currentMonitorId == _windowMonitorId)
            {
                _windowSavePending = false;
                return;
            }
            if (!_windowSavePending || !window.Equals(_pendingWindow) || _currentMonitorId != _pendingWindowMonitorId)
            {
                _pendingWindow = window;
                _pendingWindowMonitorId = _currentMonitorId;
                _windowSaveAt = now + WindowSaveDelay;
                _windowSavePending = true;
                return;
            }
            if (now < _windowSaveAt) return;
            _window = window;
            _windowMonitorId = _currentMonitorId;
            Confirmed = Chosen = FromActual(Confirmed);
            _windowSavePending = false;
            RefreshOptions(Confirmed.MonitorId);
            SaveConfirmed();
            StateChanged?.Invoke();
        }

        void CaptureConfirmedWindow()
        {
            if (Confirmed.Mode != FullScreenMode.Windowed || !TryWindow(out var rect)) return;
            _window = rect;
            _windowMonitorId = _currentMonitorId;
            _latestNormalWindow = rect;
            _latestNormalMonitorId = _currentMonitorId;
            _latestNormalValid = true;
            Confirmed = FromActual(Confirmed);
            _windowSavePending = false;
        }

        void AdoptLatestNormalWindow()
        {
            if (Confirmed.Mode != FullScreenMode.Windowed || !_latestNormalValid) return;
            _window = _latestNormalWindow;
            _windowMonitorId = _latestNormalMonitorId;
            var previous = Confirmed;
            previous.Width = _window.width;
            previous.Height = _window.height;
            previous.MonitorId = _windowMonitorId;
            Confirmed = previous;
            _windowSavePending = false;
            UnityEngine.Debug.Log("DISPLAY adopted last normal window origin=" + _window.position +
                " client=" + _window.size + " monitor=" + _windowMonitorId);
        }

        bool TryWindow(out RectInt window)
        {
            window = default;
            if (Screen.fullScreenMode != FullScreenMode.Windowed || Screen.width <= 0 || Screen.height <= 0) return false;
            var position = Screen.mainWindowPosition;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!TryNativeWindow(out var outer, out _)) return false;
            // Store the engine client size and the real outer monitor-local origin separately.
            position = outer.position;
#endif
            window = new RectInt(position.x, position.y, Screen.width, Screen.height);
            return true;
        }

        void CacheNormalWindow(bool force)
        {
            if (Actual.Mode != FullScreenMode.Windowed || Confirmed.Mode != FullScreenMode.Windowed) return;
            var position = Screen.mainWindowPosition;
            if (!force && _lastNormalWidth == Actual.Width && _lastNormalHeight == Actual.Height &&
                _lastNormalPosition == position) return;
            if (!TryWindow(out var rect)) return;
            _lastNormalWidth = Actual.Width;
            _lastNormalHeight = Actual.Height;
            _lastNormalPosition = position;
            _latestNormalWindow = rect;
            _latestNormalMonitorId = _currentMonitorId;
            _latestNormalValid = true;
        }

        RectInt WindowRectFor(DisplayConfiguration request, MonitorOption monitor)
        {
            var frame = FrameSize();
            var outer = new Vector2Int(request.Width + frame.x, request.Height + frame.y);
            Vector2Int position;
            if (_window.width > 0 && (string.IsNullOrEmpty(_windowMonitorId) || _windowMonitorId == monitor.Id))
                position = _window.position;
            else
                position = new Vector2Int(monitor.WorkArea.x + (monitor.WorkArea.width - outer.x) / 2,
                                          monitor.WorkArea.y + (monitor.WorkArea.height - outer.y) / 2);
            return DisplayOptions.ClampWindow(new RectInt(position, outer), monitor.WorkArea);
        }

        Vector2Int FrameSize()
        {
            if (_frameWidth > 0 && _frameHeight > 0) return new Vector2Int(_frameWidth, _frameHeight);
            float scale = _dpi > 0 ? _dpi / 96f : 1;
            return new Vector2Int(Mathf.CeilToInt(16 * scale), Mathf.CeilToInt(48 * scale));
        }

        void RefreshFrameMetrics()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            IntPtr handle = WindowHandle();
            if (handle != IntPtr.Zero && GetWindowRect(handle, out var outer) && GetClientRect(handle, out var client))
            {
                int width = outer.Right - outer.Left - (client.Right - client.Left);
                int height = outer.Bottom - outer.Top - (client.Bottom - client.Top);
                if (width > 0 && height > 0 && width < 256 && height < 256)
                {
                    _frameWidth = width;
                    _frameHeight = height;
                }
            }
#endif
        }

        static bool IsNativeWindowUnavailable()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            IntPtr handle = WindowHandle();
            return handle == IntPtr.Zero || !IsWindow(handle) || IsIconic(handle);
#else
            return false;
#endif
        }

        static bool IsNativeDecoratedMaximized()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var handle = WindowHandle();
            if (handle == IntPtr.Zero || !IsWindow(handle) || !IsZoomed(handle) || IsIconic(handle)) return false;
            const int caption = 0x00C00000;
            return (GetWindowLong(handle, -16) & caption) == caption; // GWL_STYLE / WS_CAPTION
#else
            return false;
#endif
        }

        static string NativeWindowDiagnostic()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var handle = WindowHandle();
            if (handle == IntPtr.Zero || !IsWindow(handle)) return " hwnd=unavailable";
            return " hwnd=" + handle.ToString("X") + " style=0x" + GetWindowLong(handle, -16).ToString("X8") +
                " zoomed=" + IsZoomed(handle) + " iconic=" + IsIconic(handle);
#else
            return "";
#endif
        }

        static Vector2Int NativeDesktopOrigin(Vector2Int monitorOrigin, Vector2Int localOrigin) => monitorOrigin + localOrigin;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        static bool ContainsRect(RectInt bounds, RectInt rect) => rect.width > 0 && rect.height > 0 &&
            rect.xMin >= bounds.xMin && rect.yMin >= bounds.yMin && rect.xMax <= bounds.xMax && rect.yMax <= bounds.yMax;

        static bool TryNativeWindow(out RectInt outer, out RectInt workArea)
        {
            outer = workArea = default;
            var window = WindowHandle();
            if (window == IntPtr.Zero || !IsWindow(window) || IsIconic(window) || IsZoomed(window) ||
                !GetWindowRect(window, out var rect) || !GetClientRect(window, out var client) ||
                rect.Right <= rect.Left || rect.Bottom <= rect.Top || client.Right <= client.Left || client.Bottom <= client.Top)
                return false;
            var monitor = MonitorFromWindow(window, 2); // MONITOR_DEFAULTTONEAREST
            if (!TryMonitorInfo(monitor, out var info)) return false;
            outer = RelativeRect(rect, info.Monitor);
            workArea = RelativeRect(info.Work, info.Monitor);
            return outer.width > 0 && outer.height > 0 && workArea.width > 0 && workArea.height > 0;
        }

        static RectInt RelativeRect(NativeRect rect, NativeRect monitor) => new RectInt(
            rect.Left - monitor.Left, rect.Top - monitor.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

        static bool TrySetNativeWindowOrigin(Vector2Int monitorLocalOrigin)
        {
            var window = WindowHandle();
            if (window == IntPtr.Zero || !IsWindow(window) || IsIconic(window) || IsZoomed(window) ||
                !TryMonitorInfo(MonitorFromWindow(window, 2), out var info)) return false;
            // SetWindowPos for a top-level HWND uses desktop coordinates, including
            // negative origins on monitors to the left or above the primary display.
            const uint flags = 0x0001 | 0x0004 | 0x0010 | 0x0200; // NOSIZE | NOZORDER | NOACTIVATE | NOOWNERZORDER
            var desktopOrigin = NativeDesktopOrigin(new Vector2Int(info.Monitor.Left, info.Monitor.Top), monitorLocalOrigin);
            return SetWindowPos(window, IntPtr.Zero, desktopOrigin.x, desktopOrigin.y, 0, 0, flags);
        }

        static bool TryMonitorInfo(IntPtr handle, out NativeMonitorInfo info)
        {
            info = new NativeMonitorInfo { Size = Marshal.SizeOf<NativeMonitorInfo>() };
            return handle != IntPtr.Zero && GetMonitorInfo(handle, ref info);
        }

        static IntPtr WindowHandle()
        {
            try
            {
                using (var process = Process.GetCurrentProcess()) return process.MainWindowHandle;
            }
            catch (InvalidOperationException) { return IntPtr.Zero; }
            catch (System.ComponentModel.Win32Exception) { return IntPtr.Zero; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct NativePoint { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NativeMonitorInfo
        {
            public int Size;
            public NativeRect Monitor, Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref NativeMonitorInfo info);
#endif

        void RefreshMonitors(bool force)
        {
            var current = Screen.mainWindowDisplayInfo;
            _layout.Clear();
            Screen.GetDisplayLayout(_layout);
            bool layoutChanged = _layout.Count != _lastLayout.Count;
            if (!layoutChanged)
                for (int i = 0; i < _layout.Count; i++)
                    if (!SameDisplay(_layout[i], _lastLayout[i])) { layoutChanged = true; break; }
            bool changed = force || layoutChanged;
            if (changed)
            {
                _lastLayout.Clear();
                _lastLayout.AddRange(_layout);
                _monitors = DisplayOptions.BuildMonitors(_layout, current);
                _staleMonitorIds.Clear();
                foreach (var id in _desktopModes.Keys)
                    if (!ContainsMonitor(id)) _staleMonitorIds.Add(id);
                foreach (var id in _staleMonitorIds) _desktopModes.Remove(id);
            }

            int index = IdentifyCurrentMonitor(current);
            string currentId = index >= 0 ? _monitors[index].Id : null;
            bool monitorChanged = currentId != _currentMonitorId;
            _currentMonitorId = currentId;
            if (changed || monitorChanged)
            {
                _dpi = DisplayOptions.EffectiveWindowDpi();
                _frameWidth = _frameHeight = 0;
            }

            bool nativeChanged = false;
            foreach (var monitor in _monitors)
            {
                // Exclusive mode may temporarily change the OS desktop mode. Retain its last
                // known native desktop size until the display returns to windowed/borderless.
                if (Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen &&
                    monitor.Id == currentId && _desktopModes.ContainsKey(monitor.Id)) continue;
                var native = new Resolution
                {
                    width = monitor.Width,
                    height = monitor.Height,
                    refreshRateRatio = monitor.Display.refreshRate
                };
                if (monitor.Id == currentId && Screen.fullScreenMode != FullScreenMode.ExclusiveFullScreen &&
                    (native.width <= 0 || native.height <= 0))
                {
                    var desktop = Screen.currentResolution;
                    if (desktop.width > 0 && desktop.height > 0) native = desktop;
                }
                if (!_desktopModes.TryGetValue(monitor.Id, out var prior) || !SameResolution(prior, native))
                {
                    _desktopModes[monitor.Id] = native;
                    changed = true;
                    nativeChanged = true;
                }
            }
            bool optionsChanged = false;
            if (changed || monitorChanged || _resolutionMonitorId == null)
                optionsChanged = RefreshOptions(string.IsNullOrEmpty(Chosen.MonitorId) ? _currentMonitorId : Chosen.MonitorId);

            // Secondary display changes may leave Actual completely unchanged. Notify the
            // settings UI after updating the catalog, but not on an unchanged forced refresh.
            if (layoutChanged || nativeChanged || optionsChanged || monitorChanged)
                StateChanged?.Invoke();
        }

        static bool SameDisplay(DisplayInfo a, DisplayInfo b) => a.Equals(b) && a.name == b.name &&
            a.width == b.width && a.height == b.height && a.workArea.Equals(b.workArea) &&
            SameRate(a.refreshRate, b.refreshRate);

        static bool SameResolution(Resolution a, Resolution b) =>
            a.width == b.width && a.height == b.height && SameRate(a.refreshRateRatio, b.refreshRateRatio);

        static bool SameRate(RefreshRate a, RefreshRate b) => a.denominator == 0 || b.denominator == 0
            ? a.numerator == b.numerator && a.denominator == b.denominator
            : (ulong)a.numerator * b.denominator == (ulong)b.numerator * a.denominator;

        Resolution DesktopMode(MonitorOption monitor)
        {
            if (_desktopModes.TryGetValue(monitor.Id, out var native)) return native;
            return new Resolution { width = monitor.Width, height = monitor.Height, refreshRateRatio = monitor.Display.refreshRate };
        }

        ResolutionOption[] BuildOptions(MonitorOption monitor) =>
            DisplayOptions.EnumerateMonitorResolutions(monitor, DesktopMode(monitor),
                monitor.Id == _currentMonitorId ? Screen.resolutions : null);

        bool RefreshOptions(string monitorId)
        {
            int index = FindMonitor(monitorId);
            string nextId = index < 0 ? null : _monitors[index].Id;
            var next = index < 0 ? Array.Empty<ResolutionOption>() : BuildOptions(_monitors[index]);
            bool changed = nextId != _resolutionMonitorId || !SameOptions(_resolutions, next);
            _resolutionMonitorId = nextId;
            _resolutions = next;
            return changed;
        }

        static bool SameOptions(ResolutionOption[] a, ResolutionOption[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                var left = a[i];
                var right = b[i];
                if (left.Width != right.Width || left.Height != right.Height || left.IsNative != right.IsNative ||
                    left.AspectLabel != right.AspectLabel || left.RefreshRates.Length != right.RefreshRates.Length)
                    return false;
                for (int j = 0; j < left.RefreshRates.Length; j++)
                    if (!SameRate(left.RefreshRates[j], right.RefreshRates[j])) return false;
            }
            return true;
        }

        int FindMonitor(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < _monitors.Length; i++)
                    if (_monitors[i].Id == id) return i;
                return -1;
            }
            for (int i = 0; i < _monitors.Length; i++)
                if (_monitors[i].Id == _currentMonitorId) return i;
            return -1;
        }

        int IdentifyCurrentMonitor(DisplayInfo current)
        {
            int match = -1;
            for (int i = 0; i < _monitors.Length; i++)
            {
                if (!_monitors[i].Display.Equals(current)) continue;
                if (match >= 0) { match = -1; break; }
                match = i;
            }
            if (match >= 0) return match;
            // The engine's current snapshot and layout can straddle a mode change.
            // Only infer identity from a unique name; never label a guessed first display actual.
            for (int i = 0; i < _monitors.Length; i++)
            {
                if (string.IsNullOrEmpty(current.name) || _monitors[i].Display.name != current.name) continue;
                if (match >= 0) return -1;
                match = i;
            }
            return match;
        }

        string PrimaryMonitorId()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var primary = MonitorFromPoint(default, 1); // MONITOR_DEFAULTTOPRIMARY
            if (!TryMonitorInfo(primary, out var info) || (info.Flags & 1) == 0) return null;
            var window = WindowHandle();
            if (window != IntPtr.Zero && MonitorFromWindow(window, 2) == primary && ContainsMonitor(_currentMonitorId))
                return _currentMonitorId;
            // Unity does not expose a Win32 HMONITOR. A device name match is strongest;
            // otherwise only accept unambiguous monitor dimensions and local work area.
            string match = null;
            foreach (var option in _monitors)
                if (string.Equals(option.Name, info.Device, StringComparison.OrdinalIgnoreCase))
                {
                    if (match != null) return null;
                    match = option.Id;
                }
            if (match != null) return match;
            var work = RelativeRect(info.Work, info.Monitor);
            foreach (var option in _monitors)
            {
                if (option.Width != info.Monitor.Right - info.Monitor.Left ||
                    option.Height != info.Monitor.Bottom - info.Monitor.Top || !option.WorkArea.Equals(work)) continue;
                if (match != null) return null;
                match = option.Id;
            }
            return match;
#else
            return null;
#endif
        }

        bool ContainsMonitor(string id)
        {
            foreach (var monitor in _monitors) if (monitor.Id == id) return true;
            return false;
        }

        void Observe()
        {
            var resolution = Screen.currentResolution;
            float renderScale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline
                ? pipeline.renderScale : 1;
            var next = new DisplaySnapshot
            {
                Width = Screen.width, Height = Screen.height, Mode = Screen.fullScreenMode,
                RefreshRate = resolution.refreshRateRatio, SafeArea = Screen.safeArea,
                MonitorId = _currentMonitorId, Dpi = _dpi,
                VSync = QualitySettings.vSyncCount > 0, FpsCap = Application.targetFrameRate,
                RenderScale = renderScale
            };
            var previous = Actual;
            Actual = next;
            if (!_snapshotInitialized || !SameSnapshot(previous, next))
            {
                _snapshotInitialized = true;
                DisplayChanged?.Invoke(next);
            }
        }

        static bool SameSnapshot(DisplaySnapshot a, DisplaySnapshot b) => a.Width == b.Width &&
            a.Height == b.Height && a.Mode == b.Mode && SameRate(a.RefreshRate, b.RefreshRate) &&
            a.SafeArea.Equals(b.SafeArea) && a.MonitorId == b.MonitorId && a.Dpi == b.Dpi &&
            a.VSync == b.VSync && a.FpsCap == b.FpsCap && a.RenderScale == b.RenderScale;

        DisplayConfiguration FromActual(DisplayConfiguration options)
        {
            options.Mode = Actual.Mode;
            options.Width = Actual.Width;
            options.Height = Actual.Height;
            options.MonitorId = Actual.MonitorId;
            SetRate(ref options, Actual.RefreshRate);
            options.VSync = Actual.VSync;
            options.FpsCap = Actual.FpsCap;
            options.RenderScale = Actual.RenderScale;
            return options;
        }

        static bool Risky(DisplayConfiguration a, DisplayConfiguration b) =>
            a.Mode != b.Mode || a.Width != b.Width || a.Height != b.Height || a.MonitorId != b.MonitorId ||
            (b.Mode == FullScreenMode.ExclusiveFullScreen && !SameRate(Rate(a), Rate(b)));

        static bool MatchesGeometry(DisplaySnapshot actual, DisplayConfiguration request) =>
            actual.Mode == request.Mode && actual.Width == request.Width && actual.Height == request.Height &&
            (string.IsNullOrEmpty(request.MonitorId) || actual.MonitorId == request.MonitorId) &&
            (request.Mode != FullScreenMode.ExclusiveFullScreen ||
             request.RefreshDenominator == 0 || SameRate(actual.RefreshRate, Rate(request)));

        static bool Matches(DisplaySnapshot actual, DisplayConfiguration request) =>
            MatchesGeometry(actual, request) && actual.VSync == request.VSync && actual.FpsCap == request.FpsCap;

        static void ApplyTiming(DisplayConfiguration request)
        {
            QualitySettings.vSyncCount = request.VSync ? 1 : 0;
            // VSync takes precedence on desktop; keep the cap value for when VSync is disabled.
            Application.targetFrameRate = request.FpsCap;
        }

        static RefreshRate Rate(DisplayConfiguration configuration) => new RefreshRate
        {
            numerator = configuration.RefreshNumerator, denominator = configuration.RefreshDenominator
        };

        static void SetRate(ref DisplayConfiguration configuration, RefreshRate rate)
        {
            configuration.RefreshNumerator = rate.numerator;
            configuration.RefreshDenominator = rate.denominator;
        }

        static string Describe(DisplayConfiguration request) =>
            request.Mode + " " + request.Width + "x" + request.Height + " @ " +
            request.RefreshNumerator + "/" + request.RefreshDenominator + " monitor=" + request.MonitorId;

        static string Describe(DisplaySnapshot actual) =>
            actual.Mode + " " + actual.Width + "x" + actual.Height + " @ " +
            actual.RefreshRate.numerator + "/" + actual.RefreshRate.denominator + " monitor=" + actual.MonitorId;

        void SetStatus(string message)
        {
            Status = message;
            UnityEngine.Debug.Log("DISPLAY " + message);
            StateChanged?.Invoke();
        }

        string Adjusted(string message) => string.IsNullOrEmpty(_adjustment) ? message : message + " " + _adjustment;

        void OnApplicationQuit()
        {
            if (Instance == this && _initialized && _hasVerified && !IsApplying && !AwaitingConfirmation &&
                (!PreserveLaunchDisplay || _isolatedPersistence))
            {
                RefreshMonitors(false);
                Observe();
                CaptureConfirmedWindow();
                SaveConfirmed();
            }
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
        }
    }
}
