using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Diagnostics;
using System.Runtime.InteropServices;
#endif

namespace BeybladeCombat
{
    /// <summary>Display option construction and geometry policies, independently testable without a display.</summary>
    public static class DisplayOptions
    {
        public const int MinimumModeWidth = 1280;
        public const int MinimumModeHeight = 720;

        private static readonly (double Ratio, string Label)[] Aspects =
        {
            (32d / 9, "32:9"), (21d / 9, "21:9"), (16d / 9, "16:9"),
            (16d / 10, "16:10"), (4d / 3, "4:3"), (5d / 4, "5:4"), (1, "1:1")
        };

        /// <summary>
        /// Groups real modes by size, keeps distinct rational refresh rates, and marks an exact
        /// desktop size as native. Lower modes are retained only if no usable standard-size mode exists.
        /// </summary>
        public static ResolutionOption[] BuildResolutions(IEnumerable<Resolution> modes, Resolution native)
        {
            var grouped = new Dictionary<(int Width, int Height), List<RefreshRate>>();
            bool hasStandardSize = false;
            if (modes != null)
            {
                foreach (var mode in modes)
                {
                    if (mode.width <= 0 || mode.height <= 0 || !ValidRefresh(mode.refreshRateRatio))
                        continue;
                    var key = (mode.width, mode.height);
                    if (!grouped.TryGetValue(key, out var rates))
                    {
                        rates = new List<RefreshRate>();
                        grouped.Add(key, rates);
                    }
                    var rate = NormalizeRefresh(mode.refreshRateRatio);
                    if (!rates.Exists(existing => CompareRefresh(existing, rate) == 0))
                        rates.Add(rate);
                    if (mode.width >= MinimumModeWidth && mode.height >= MinimumModeHeight)
                        hasStandardSize = true;
                }
            }

            var options = new List<ResolutionOption>(grouped.Count);
            foreach (var entry in grouped)
            {
                var (width, height) = entry.Key;
                if (hasStandardSize && (width < MinimumModeWidth || height < MinimumModeHeight))
                    continue;
                entry.Value.Sort(CompareRefresh);
                options.Add(new ResolutionOption
                {
                    Width = width,
                    Height = height,
                    RefreshRates = entry.Value.ToArray(),
                    IsNative = width == native.width && height == native.height,
                    AspectLabel = ClassifyAspect(width, height)
                });
            }
            options.Sort(CompareSize);
            return options.ToArray();
        }

        /// <summary>Returns a familiar aspect label, or the exact reduced ratio for an uncommon size.</summary>
        public static string ClassifyAspect(int width, int height)
        {
            if (width <= 0 || height <= 0) return "Unknown";
            var ratio = (double)width / height;
            string closestLabel = null;
            double closestError = double.PositiveInfinity;
            foreach (var aspect in Aspects)
            {
                var error = Math.Abs(ratio / aspect.Ratio - 1);
                if (error < closestError)
                {
                    closestError = error;
                    closestLabel = aspect.Label;
                }
            }
            if (closestError <= 0.03) return closestLabel;
            var gcd = Gcd((uint)width, (uint)height);
            var exact = FormattableString.Invariant($"{(uint)width / gcd}:{(uint)height / gcd}");
            return width < height ? $"Portrait ({exact})" : exact;
        }

        /// <summary>Finds the closest supported size, or the default option when no valid size exists.</summary>
        public static ResolutionOption NearestResolution(IReadOnlyList<ResolutionOption> options, int width, int height)
        {
            if (options == null) return default;
            bool validRequest = width > 0 && height > 0;
            ResolutionOption best = default;
            double bestDistance = double.PositiveInfinity;
            foreach (var option in options)
            {
                if (option.Width <= 0 || option.Height <= 0) continue;
                if (!validRequest)
                {
                    if (best.Width == 0 || (option.IsNative && !best.IsNative) ||
                        (option.IsNative == best.IsNative && CompareSize(option, best) > 0))
                        best = option;
                    continue;
                }

                // Log ratios measure proportional rather than absolute pixel differences.
                var dw = Math.Log((double)option.Width / width);
                var dh = Math.Log((double)option.Height / height);
                var da = dw - dh;
                var distance = dw * dw + dh * dh + da * da;
                if (distance < bestDistance ||
                    (distance == bestDistance && CompareSize(option, best) < 0))
                {
                    best = option;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>Chooses a real refresh variant; an unspecified preference selects the highest available.</summary>
        public static RefreshRate NearestRefresh(IReadOnlyList<RefreshRate> rates, RefreshRate preferred)
        {
            if (rates == null) return default;
            bool hasPreference = ValidRefresh(preferred);
            RefreshRate best = default;
            double bestDistance = double.PositiveInfinity;
            foreach (var rate in rates)
            {
                if (!ValidRefresh(rate)) continue;
                var normalized = NormalizeRefresh(rate);
                if (!hasPreference)
                {
                    if (!ValidRefresh(best) || CompareRefresh(normalized, best) > 0) best = normalized;
                    continue;
                }

                if (CompareRefresh(normalized, preferred) == 0) return normalized;
                var distance = Math.Abs(normalized.value - preferred.value);
                if (distance < bestDistance ||
                    (distance == bestDistance && CompareRefresh(normalized, best) > 0))
                {
                    best = normalized;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>Creates a display catalog from a captured layout, falling back to the current display if empty.</summary>
        public static MonitorOption[] BuildMonitors(IReadOnlyList<DisplayInfo> displays, DisplayInfo current)
        {
            var result = new List<MonitorOption>();
            var nameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (displays != null)
            {
                foreach (var display in displays)
                    AddMonitor(result, nameCounts, display);
            }
            if (result.Count == 0)
                AddMonitor(result, nameCounts, current);
            return result.ToArray();
        }

        /// <summary>
        /// Resolves a saved ID, then the current display, then the first valid connected display.
        /// An empty layout returns -1. Display names are not persistent hardware identifiers.
        /// </summary>
        public static int FindMonitorIndex(IReadOnlyList<MonitorOption> monitors, string id, DisplayInfo current)
        {
            if (monitors == null || monitors.Count == 0) return -1;
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < monitors.Count; i++)
                    if (string.Equals(monitors[i].Id, id, StringComparison.Ordinal)) return i;
            }

            // Unity's DisplayInfo equality can distinguish displays with duplicate friendly names.
            for (int i = 0; i < monitors.Count; i++)
                if (monitors[i].Display.Equals(current)) return i;

            // The two native snapshots may straddle a refresh/DPI change. If a friendly
            // name is shared, use uniquely matching geometry before the ambiguous fallback.
            if (current.width > 0 && current.height > 0)
            {
                int geometryMatch = -1;
                for (int i = 0; i < monitors.Count; i++)
                {
                    var display = monitors[i].Display;
                    if (!string.Equals(display.name, current.name, StringComparison.Ordinal) ||
                        display.width != current.width || display.height != current.height ||
                        !display.workArea.Equals(current.workArea)) continue;
                    if (geometryMatch >= 0) { geometryMatch = -1; break; }
                    geometryMatch = i;
                }
                if (geometryMatch >= 0) return geometryMatch;
            }

            int nameMatch = -1;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (!string.Equals(monitors[i].Display.name, current.name, StringComparison.Ordinal))
                    continue;
                if (nameMatch >= 0) return 0; // Ambiguous name; no persistent identity available.
                nameMatch = i;
            }
            return nameMatch >= 0 ? nameMatch : 0;
        }

        /// <summary>
        /// Reads the selected display's supported modes. Supply Screen.resolutions as fallback
        /// only for the actual current monitor; a different monitor must never inherit its modes.
        /// </summary>
        public static ResolutionOption[] EnumerateMonitorResolutions(
            MonitorOption monitor, Resolution native, IEnumerable<Resolution> currentMonitorFallback = null)
        {
            // Unity 6000.3 exposes this property but throws NotSupportedException on
            // the Windows standalone backend. Never let catalog discovery abort startup.
            return ResolveResolutionSources(native,
                monitor.Width > 0 && monitor.Height > 0 ? (Func<IEnumerable<Resolution>>)(() => monitor.Display.resolutions) : null,
                currentMonitorFallback,
                () => EnumerateWindowsModes(monitor));
        }

        /// <summary>Pure injectable source selection; unsupported or empty sources fall through.</summary>
        public static ResolutionOption[] ResolveResolutionSources(Resolution native,
            Func<IEnumerable<Resolution>> perDisplay, IEnumerable<Resolution> currentMonitorFallback,
            Func<IEnumerable<Resolution>> verifiedWindowsFallback)
        {
            var options = TryBuildSource(perDisplay, native);
            if (options.Length != 0) return options;
            options = BuildResolutions(currentMonitorFallback, native);
            return options.Length != 0 ? options : TryBuildSource(verifiedWindowsFallback, native);
        }

        private static ResolutionOption[] TryBuildSource(Func<IEnumerable<Resolution>> source, Resolution native)
        {
            if (source == null) return Array.Empty<ResolutionOption>();
            try { return BuildResolutions(source(), native); }
            catch (NotSupportedException) { return Array.Empty<ResolutionOption>(); }
        }

        private static IEnumerable<Resolution> EnumerateWindowsModes(MonitorOption monitor)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return WindowsModes(monitor);
#else
            return Array.Empty<Resolution>();
#endif
        }

        /// <summary>Only accepts a one-to-one physical geometry match, or an exact GDI device name
        /// with matching geometry. Ambiguity returns -1 rather than borrowing another display's modes.</summary>
        public static int FindWindowsMonitorIndex(MonitorOption monitor, IReadOnlyList<MonitorOption> unityMonitors,
            IReadOnlyList<WindowsMonitorInfo> windowsMonitors)
        {
            if (unityMonitors == null || windowsMonitors == null || monitor.Width <= 0 || monitor.Height <= 0)
                return -1;
            int match = -1, exactName = -1;
            int geometryCount = 0, nameCount = 0;
            for (int i = 0; i < windowsMonitors.Count; i++)
            {
                var candidate = windowsMonitors[i];
                if (!MatchesWindowsGeometry(monitor, candidate)) continue;
                match = i;
                geometryCount++;
                if (string.Equals(monitor.Display.name, candidate.DeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    exactName = i;
                    nameCount++;
                }
            }
            if (nameCount == 1)
            {
                int reverseNames = 0;
                foreach (var unity in unityMonitors)
                    if (MatchesWindowsGeometry(unity, windowsMonitors[exactName]) &&
                        string.Equals(unity.Display.name, windowsMonitors[exactName].DeviceName, StringComparison.OrdinalIgnoreCase))
                        reverseNames++;
                if (reverseNames == 1) return exactName;
            }
            if (geometryCount != 1) return -1;
            int reverseMatches = 0;
            foreach (var unity in unityMonitors)
                if (MatchesWindowsGeometry(unity, windowsMonitors[match])) reverseMatches++;
            return reverseMatches == 1 ? match : -1;
        }

        private static bool MatchesWindowsGeometry(MonitorOption unity, WindowsMonitorInfo windows)
        {
            var work = unity.Display.workArea;
            return !string.IsNullOrEmpty(windows.DeviceName) && unity.Width > 0 && unity.Height > 0 &&
                windows.Bounds.width == unity.Width && windows.Bounds.height == unity.Height &&
                work.width > 0 && work.height > 0 && windows.WorkArea.width > 0 && windows.WorkArea.height > 0 &&
                work.Equals(new RectInt(windows.WorkArea.x - windows.Bounds.x,
                    windows.WorkArea.y - windows.Bounds.y, windows.WorkArea.width, windows.WorkArea.height));
        }

        /// <summary>Returns the uniquely mapped OS primary display, never an assumed list index.</summary>
        public static bool TryGetWindowsPrimaryMonitor(IReadOnlyList<MonitorOption> monitors, out MonitorOption primary)
        {
            primary = default;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var windows = ReadWindowsMonitors();
            if (monitors == null) return false;
            int count = 0;
            foreach (var monitor in monitors)
            {
                int index = FindWindowsMonitorIndex(monitor, monitors, windows);
                if (index < 0 || !windows[index].IsPrimary) continue;
                primary = monitor;
                count++;
            }
            if (count == 1) return true;
            primary = default;
#endif
            return false;
        }

        /// <summary>
        /// Fits an outer window rectangle inside its monitor-local, top-left-origin work area.
        /// With unknown work area no bounds are invented; the original geometry is returned.
        /// </summary>
        public static RectInt ClampWindow(RectInt window, RectInt workArea)
        {
            if (workArea.width <= 0 || workArea.height <= 0) return window;
            int width = Mathf.Clamp(window.width, 1, workArea.width);
            int height = Mathf.Clamp(window.height, 1, workArea.height);
            int x = Mathf.Clamp(window.x, workArea.xMin, workArea.xMax - width);
            int y = Mathf.Clamp(window.y, workArea.yMin, workArea.yMax - height);
            return new RectInt(x, y, width, height);
        }

        /// <summary>
        /// Converts the bottom-left-origin screen safe area in pixels to normalized UI anchors.
        /// Missing or unusable area information falls back to the full viewport.
        /// </summary>
        public static Rect SafeAreaAnchors(Rect safeArea, int screenWidth, int screenHeight)
        {
            var full = new Rect(0, 0, 1, 1);
            if (screenWidth <= 0 || screenHeight <= 0 || !ValidRect(safeArea)) return full;
            float xMin = Mathf.Clamp01(safeArea.xMin / screenWidth);
            float xMax = Mathf.Clamp01(safeArea.xMax / screenWidth);
            float yMin = Mathf.Clamp01(safeArea.yMin / screenHeight);
            float yMax = Mathf.Clamp01(safeArea.yMax / screenHeight);
            return xMin < xMax && yMin < yMax ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : full;
        }

        /// <summary>Centers a maximum-aspect HUD region within an already valid safe-area pixel rectangle.</summary>
        public static Rect CentralSafeArea(Rect safeArea, float maxAspect)
        {
            if (!ValidRect(safeArea) || !Finite(maxAspect) || maxAspect <= 0) return safeArea;
            var maxWidth = safeArea.height * maxAspect;
            if (safeArea.width <= maxWidth) return safeArea;
            return new Rect(safeArea.x + (safeArea.width - maxWidth) * .5f,
                safeArea.y, maxWidth, safeArea.height);
        }

        /// <summary>
        /// Effective Windows window DPI, not physical monitor density. Zero means unavailable.
        /// Call on display/focus changes or on a throttled interval rather than every frame.
        /// </summary>
        public static float EffectiveWindowDpi()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                using (var process = Process.GetCurrentProcess())
                {
                    var window = process.MainWindowHandle;
                    return window == IntPtr.Zero ? 0 : GetDpiForWindow(window);
                }
            }
            catch (DllNotFoundException) { return 0; }
            catch (EntryPointNotFoundException) { return 0; }
            catch (InvalidOperationException) { return 0; }
            catch (System.ComponentModel.Win32Exception) { return 0; }
#else
            return 0;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint GetDpiForWindow(IntPtr window);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NativeMonitorInfo
        {
            public uint Size;
            public NativeRect Bounds, WorkArea;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        }

        // DEVMODEW is 220 bytes (fixed Unicode character arrays and the display union).
        // Only the documented display fields are read; dmSize is mandatory for enumeration.
        [StructLayout(LayoutKind.Explicit, Size = 220)]
        private struct NativeDisplayMode
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(72)] public uint Fields;
            [FieldOffset(168)] public uint BitsPerPixel;
            [FieldOffset(172)] public uint Width;
            [FieldOffset(176)] public uint Height;
            [FieldOffset(184)] public uint Frequency;
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        private delegate bool MonitorCallback(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorCallback callback, IntPtr data);
        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfoW(IntPtr monitor, ref NativeMonitorInfo info);
        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplaySettingsW(string deviceName, int modeNumber, ref NativeDisplayMode mode);
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        private static RectInt ToRect(NativeRect rect) => new RectInt(rect.Left, rect.Top,
            rect.Right - rect.Left, rect.Bottom - rect.Top);

        private static List<WindowsMonitorInfo> ReadWindowsMonitors()
        {
            var result = new List<WindowsMonitorInfo>();
            try
            {
                // Without physical coordinates a match is not reliable. Do not use virtualized geometry.
                IntPtr prior = SetThreadDpiAwarenessContext(new IntPtr(-4));
                if (prior == IntPtr.Zero) return result;
                try
                {
                    bool complete = true;
                    MonitorCallback callback = (handle, hdc, rect, data) =>
                    {
                        var info = new NativeMonitorInfo { Size = (uint)Marshal.SizeOf(typeof(NativeMonitorInfo)) };
                        if (!GetMonitorInfoW(handle, ref info) || string.IsNullOrEmpty(info.DeviceName))
                        {
                            complete = false;
                            return false;
                        }
                        result.Add(new WindowsMonitorInfo { DeviceName = info.DeviceName,
                            Bounds = ToRect(info.Bounds), WorkArea = ToRect(info.WorkArea), IsPrimary = (info.Flags & 1u) != 0 });
                        return true;
                    };
                    if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero) || !complete)
                        result.Clear();
                    GC.KeepAlive(callback);
                }
                finally { SetThreadDpiAwarenessContext(prior); }
            }
            catch (DllNotFoundException) { result.Clear(); }
            catch (EntryPointNotFoundException) { result.Clear(); }
            return result;
        }

        private static IEnumerable<Resolution> WindowsModes(MonitorOption monitor)
        {
            var result = new List<Resolution>();
            if (monitor.Width <= 0 || monitor.Height <= 0) return result;
            try
            {
                var layout = new List<DisplayInfo>();
                Screen.GetDisplayLayout(layout);
                var unity = BuildMonitors(layout, Screen.mainWindowDisplayInfo);
                var windows = ReadWindowsMonitors();
                int index = FindWindowsMonitorIndex(monitor, unity, windows);
                if (index < 0) return result;
                string device = windows[index].DeviceName;
                // Verify that the mapped device's current display mode agrees with the physical bounds.
                var current = new NativeDisplayMode { Size = (ushort)Marshal.SizeOf(typeof(NativeDisplayMode)) };
                if (!EnumDisplaySettingsW(device, -1, ref current) || current.Width != (uint)monitor.Width ||
                    current.Height != (uint)monitor.Height) return result;
                const uint required = 0x00080000 | 0x00100000 | 0x00400000; // DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY
                for (int i = 0; i < 16384; i++)
                {
                    var mode = new NativeDisplayMode { Size = (ushort)Marshal.SizeOf(typeof(NativeDisplayMode)) };
                    if (!EnumDisplaySettingsW(device, i, ref mode)) break;
                    if ((mode.Fields & required) != required || mode.Width == 0 || mode.Width > 32768 ||
                        mode.Height == 0 || mode.Height > 32768 || mode.Frequency <= 1 || mode.BitsPerPixel < 24) continue;
                    result.Add(new Resolution { width = (int)mode.Width, height = (int)mode.Height,
                        refreshRateRatio = new RefreshRate { numerator = mode.Frequency, denominator = 1 } });
                }
            }
            catch (DllNotFoundException) { result.Clear(); }
            catch (EntryPointNotFoundException) { result.Clear(); }
            catch (NotSupportedException) { result.Clear(); }
            return result;
        }
#endif

        private static void AddMonitor(List<MonitorOption> result, Dictionary<string, int> nameCounts, DisplayInfo display)
        {
            if (display.width <= 0 || display.height <= 0) return;
            string name = string.IsNullOrWhiteSpace(display.name) ? "Display" : display.name;
            nameCounts.TryGetValue(name, out var ordinal);
            nameCounts[name] = ordinal + 1;
            // Exclude mutable desktop size, position and refresh from IDs. Duplicate names
            // remain ambiguous after topology changes because Unity exposes no persistent hardware ID.
            string id = name.Length.ToString(CultureInfo.InvariantCulture) + ":" + name + ":" +
                        ordinal.ToString(CultureInfo.InvariantCulture);
            RectInt workArea = display.workArea;
            if (workArea.width <= 0 || workArea.height <= 0)
                workArea = new RectInt(0, 0, display.width, display.height);
            else
            {
                // A monitor-local usable area cannot extend beyond its physical pixel bounds.
                int left = Mathf.Clamp(workArea.xMin, 0, display.width);
                int top = Mathf.Clamp(workArea.yMin, 0, display.height);
                int right = Mathf.Clamp(workArea.xMax, 0, display.width);
                int bottom = Mathf.Clamp(workArea.yMax, 0, display.height);
                workArea = right > left && bottom > top
                    ? new RectInt(left, top, right - left, bottom - top)
                    : new RectInt(0, 0, display.width, display.height);
            }
            result.Add(new MonitorOption
            {
                Id = id,
                Name = name,
                Width = display.width,
                Height = display.height,
                WorkArea = workArea,
                Display = display
            });
        }

        private static int CompareSize(ResolutionOption a, ResolutionOption b)
        {
            int width = a.Width.CompareTo(b.Width);
            return width != 0 ? width : a.Height.CompareTo(b.Height);
        }

        private static bool ValidRefresh(RefreshRate rate) => rate.numerator != 0 && rate.denominator != 0;

        private static RefreshRate NormalizeRefresh(RefreshRate rate)
        {
            uint gcd = Gcd(rate.numerator, rate.denominator);
            return new RefreshRate { numerator = rate.numerator / gcd, denominator = rate.denominator / gcd };
        }

        private static int CompareRefresh(RefreshRate a, RefreshRate b)
        {
            // Products of two uint values fit in an unsigned 64-bit integer without rounding.
            return ((ulong)a.numerator * b.denominator).CompareTo((ulong)b.numerator * a.denominator);
        }

        private static uint Gcd(uint a, uint b)
        {
            while (b != 0)
            {
                uint remainder = a % b;
                a = b;
                b = remainder;
            }
            return a;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool ValidRect(Rect rect) =>
            rect.width > 0 && rect.height > 0 && Finite(rect.xMin) && Finite(rect.xMax) &&
            Finite(rect.yMin) && Finite(rect.yMax);
    }
}
