using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Versioned display preferences, independent of the progression save schema.</summary>
    public static class DisplayPersistence
    {
        public const string Key = "display.v2.confirmed";

        [Serializable]
        private sealed class Record
        {
            public int version = 2;
            public int mode, width, height, fpsCap;
            public uint refreshNumerator, refreshDenominator;
            public string monitorId;
            public bool vSync, lockAspect;
            public float renderScale;
            public int windowX, windowY, windowWidth, windowHeight;
            public string windowMonitorId;
        }

        /// <summary>Safe native borderless defaults; dimensions are resolved on the selected monitor.</summary>
        public static DisplayConfiguration Defaults() => new DisplayConfiguration
        {
            Mode = FullScreenMode.FullScreenWindow, FpsCap = -1, RenderScale = 1
        };

        /// <summary>Imports only legacy display fields, without changing the source profile.</summary>
        public static DisplayConfiguration MigrateLegacy(ProfileSettings legacy)
        {
            var result = Defaults();
            if (legacy == null) return result;
            if (legacy.DisplayMode == (int)FullScreenMode.Windowed)
            {
                result.Mode = FullScreenMode.Windowed;
                result.Width = legacy.ResolutionWidth;
                result.Height = legacy.ResolutionHeight;
            }
            else if (legacy.DisplayMode == (int)FullScreenMode.ExclusiveFullScreen &&
                     legacy.ResolutionWidth > 0 && legacy.ResolutionHeight > 0)
            {
                result.Mode = FullScreenMode.ExclusiveFullScreen;
                result.Width = legacy.ResolutionWidth;
                result.Height = legacy.ResolutionHeight;
            }
            return Normalize(result);
        }

        /// <summary>Validates stored values without access to the current monitor or Unity screen state.</summary>
        public static DisplayConfiguration Normalize(DisplayConfiguration value)
        {
            if (value.Mode != FullScreenMode.Windowed && value.Mode != FullScreenMode.FullScreenWindow &&
                value.Mode != FullScreenMode.ExclusiveFullScreen)
                value.Mode = FullScreenMode.FullScreenWindow;
            if (value.Width <= 0 || value.Height <= 0 || value.Width > 32768 || value.Height > 32768)
                value.Width = value.Height = 0;
            if (value.RefreshNumerator == 0 || value.RefreshDenominator == 0 ||
                (double)value.RefreshNumerator / value.RefreshDenominator > 10000)
                value.RefreshNumerator = value.RefreshDenominator = 0;
            if (value.FpsCap != -1 && value.FpsCap != 30 && value.FpsCap != 60 &&
                value.FpsCap != 120 && value.FpsCap != 144) value.FpsCap = -1;
            if (string.IsNullOrEmpty(value.MonitorId) || value.MonitorId.Length > 1024)
                value.MonitorId = null;
            // The project does not currently expose a render-scale control.
            value.RenderScale = 1;
            return value;
        }

        /// <summary>Reads the single committed record; invalid or absent records are distinguished by HasKey.</summary>
        public static bool TryLoad(out DisplayConfiguration configuration, out RectInt window, out string windowMonitorId)
            => TryLoad(out configuration, out window, out windowMonitorId, Key);

        /// <summary>Reads an explicitly isolated record for standalone QA or persistence tests.</summary>
        public static bool TryLoad(out DisplayConfiguration configuration, out RectInt window, out string windowMonitorId, string key)
        {
            configuration = Defaults();
            window = default;
            windowMonitorId = null;
            if (string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key)) return false;
            try
            {
                var record = JsonUtility.FromJson<Record>(PlayerPrefs.GetString(key));
                if (record == null || record.version != 2) return false;
                configuration = Normalize(new DisplayConfiguration
                {
                    Mode = (FullScreenMode)record.mode, Width = record.width, Height = record.height,
                    RefreshNumerator = record.refreshNumerator, RefreshDenominator = record.refreshDenominator,
                    MonitorId = record.monitorId, VSync = record.vSync, FpsCap = record.fpsCap,
                    RenderScale = record.renderScale, LockAspect = record.lockAspect
                });
                if (record.windowWidth > 0 && record.windowWidth <= 32768 &&
                    record.windowHeight > 0 && record.windowHeight <= 32768 &&
                    Math.Abs((long)record.windowX) <= 65536 && Math.Abs((long)record.windowY) <= 65536)
                {
                    window = new RectInt(record.windowX, record.windowY, record.windowWidth, record.windowHeight);
                    windowMonitorId = record.windowMonitorId;
                }
                return true;
            }
            catch (ArgumentException) { return false; }
        }

        /// <summary>Writes confirmed settings and window geometry together, never a pending candidate.</summary>
        public static void Save(DisplayConfiguration configuration, RectInt window, string windowMonitorId)
            => Save(configuration, window, windowMonitorId, Key);

        /// <summary>Writes a confirmed record under an explicitly isolated preference key.</summary>
        public static void Save(DisplayConfiguration configuration, RectInt window, string windowMonitorId, string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("A preference key is required.", nameof(key));
            configuration = Normalize(configuration);
            var record = new Record
            {
                mode = (int)configuration.Mode, width = configuration.Width, height = configuration.Height,
                refreshNumerator = configuration.RefreshNumerator, refreshDenominator = configuration.RefreshDenominator,
                monitorId = configuration.MonitorId, vSync = configuration.VSync, fpsCap = configuration.FpsCap,
                renderScale = configuration.RenderScale, lockAspect = configuration.LockAspect,
                windowX = window.x, windowY = window.y, windowWidth = window.width, windowHeight = window.height,
                windowMonitorId = windowMonitorId
            };
            PlayerPrefs.SetString(key, JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }

        /// <summary>Clears only the versioned display record; the profile and other preferences are untouched.</summary>
        public static void Clear()
            => Clear(Key);

        /// <summary>Clears only the supplied display preference record.</summary>
        public static void Clear(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("A preference key is required.", nameof(key));
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
