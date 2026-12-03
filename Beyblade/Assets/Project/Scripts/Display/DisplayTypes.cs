using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>A requested or confirmed display configuration, separate from engine readback.</summary>
    public struct DisplayConfiguration
    {
        public FullScreenMode Mode;
        public int Width;
        public int Height;
        public uint RefreshNumerator;
        public uint RefreshDenominator;
        public string MonitorId;
        public bool VSync;
        public int FpsCap;
        public float RenderScale;
        public bool LockAspect;
    }

    /// <summary>A supported pixel size with its distinct supported refresh rates.</summary>
    public struct ResolutionOption
    {
        public int Width;
        public int Height;
        public RefreshRate[] RefreshRates;
        public bool IsNative;
        public string AspectLabel;
    }

    /// <summary>A connected display and its usable desktop rectangle in monitor-local pixels.</summary>
    public struct MonitorOption
    {
        public string Id;
        public string Name;
        public int Width;
        public int Height;
        public RectInt WorkArea;
        public DisplayInfo Display;
    }

    /// <summary>Physical Win32 monitor geometry, captured with per-monitor DPI awareness.</summary>
    public struct WindowsMonitorInfo
    {
        public string DeviceName;
        public RectInt Bounds;
        public RectInt WorkArea;
        public bool IsPrimary;
    }

    /// <summary>Observed engine state; Dpi is effective window DPI, or zero when unknown.</summary>
    public struct DisplaySnapshot
    {
        public int Width;
        public int Height;
        public FullScreenMode Mode;
        public RefreshRate RefreshRate;
        public Rect SafeArea;
        public string MonitorId;
        public float Dpi;
        public bool VSync;
        public int FpsCap;
        public float RenderScale;
    }
}
