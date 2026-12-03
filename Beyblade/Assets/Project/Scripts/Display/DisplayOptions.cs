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
            var options = monitor.Width > 0 && monitor.Height > 0
                ? BuildResolutions(monitor.Display.resolutions, native)
                : Array.Empty<ResolutionOption>();
            return options.Length != 0 ? options : BuildResolutions(currentMonitorFallback, native);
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
