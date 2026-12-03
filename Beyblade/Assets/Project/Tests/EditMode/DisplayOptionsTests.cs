using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class DisplayOptionsTests
    {
        // The test asmdef cannot reference Assembly-CSharp directly; exercise its public API.
        static object Call(string name, params object[] args)
        {
            var method = GameApi.Type("DisplayOptions").GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null, "Missing DisplayOptions." + name);
            return method.Invoke(null, args);
        }

        static RefreshRate Rate(uint numerator, uint denominator = 1) =>
            new RefreshRate { numerator = numerator, denominator = denominator };

        static Resolution Mode(int width, int height, uint numerator = 60, uint denominator = 1) =>
            new Resolution { width = width, height = height, refreshRateRatio = Rate(numerator, denominator) };

        static Array Build(Resolution[] modes, Resolution native) => (Array)Call("BuildResolutions", modes, native);
        static int Width(object option) => GameApi.Get<int>(option, "Width");
        static int Height(object option) => GameApi.Get<int>(option, "Height");
        static bool Native(object option) => GameApi.Get<bool>(option, "IsNative");
        static string Id(object monitor) => GameApi.Get<string>(monitor, "Id");
        static DisplayInfo Monitor(string name, int width, int height, RectInt area) =>
            new DisplayInfo { name = name, width = width, height = height, workArea = area, refreshRate = Rate(60) };

        [Test]
        public void ResolutionCatalog_PreservesRealFractionalRatesAndExactNativeSize()
        {
            var options = Build(new[]
            {
                Mode(1920, 1080, 120, 2), Mode(1920, 1080, 60000, 1001),
                Mode(1920, 1080, 60), Mode(1920, 1080, 144),
                Mode(1280, 1024), Mode(1280, 720), Mode(800, 600),
                Mode(2560, 1440, 60, 0), Mode(-1, 1080)
            }, Mode(1920, 1080));

            Assert.That(options.Length, Is.EqualTo(3));
            Assert.That(options.Cast<object>().Select(Width), Is.EqualTo(new[] { 1280, 1280, 1920 }));
            Assert.That(options.Cast<object>().Select(Height), Is.EqualTo(new[] { 720, 1024, 1080 }));
            Assert.That(options.Cast<object>().Select(Native), Is.EqualTo(new[] { false, false, true }));
            var native = options.GetValue(2);
            var rates = GameApi.Get<RefreshRate[]>(native, "RefreshRates");
            Assert.That(rates.Length, Is.EqualTo(3));
            Assert.That(rates[0].numerator, Is.EqualTo(60000u));
            Assert.That(rates[0].denominator, Is.EqualTo(1001u));
            Assert.That(rates[1].numerator, Is.EqualTo(60u));
            Assert.That(rates[1].denominator, Is.EqualTo(1u));
            Assert.That(rates[2].numerator, Is.EqualTo(144u));
        }

        [Test]
        public void ResolutionCatalog_RetainsLowerModesOnlyWhenNecessaryAndNeverInventsNative()
        {
            var options = Build(new[] { Mode(800, 600), Mode(1024, 768) }, Mode(1024, 768));
            Assert.That(options.Length, Is.EqualTo(2));
            Assert.That(Native(options.GetValue(1)), Is.True);

            var standard = Build(new[] { Mode(800, 600), Mode(1280, 720) }, Mode(800, 600));
            Assert.That(standard.Length, Is.EqualTo(1));
            Assert.That(Native(standard.GetValue(0)), Is.False);
            Assert.That(Build(new[] { Mode(1920, 1080, 0), Mode(1920, 1080, 60, 0) }, Mode(1920, 1080)).Length, Is.Zero);
            Assert.That(Build(Array.Empty<Resolution>(), Mode(1920, 1080)).Length, Is.Zero);
        }

        [Test]
        public void ResolutionCatalog_FallbackUsesInjectedModesOnlyWhenAvailable()
        {
            var invalid = GameApi.New("MonitorOption");
            var native = Mode(1920, 1080);
            var noFallback = (Array)Call("EnumerateMonitorResolutions", invalid, native, null);
            Assert.That(noFallback.Length, Is.Zero);
            var fallback = (Array)Call("EnumerateMonitorResolutions", invalid, native, new[] { native });
            Assert.That(fallback.Length, Is.EqualTo(1));
            Assert.That(Native(fallback.GetValue(0)), Is.True);
        }

        [Test]
        public void ResolutionCatalog_UnsupportedUnityGetterUsesCurrentModesBeforeWindows()
        {
            var native = Mode(1920, 1080);
            Func<IEnumerable<Resolution>> unsupported = () => throw new NotSupportedException("DisplayInfo.resolutions is currently not supported on this platform.");
            bool windowsCalled = false;
            Func<IEnumerable<Resolution>> windows = () => { windowsCalled = true; return new[] { Mode(2560, 1440) }; };
            var options = (Array)Call("ResolveResolutionSources", native, unsupported,
                new[] { Mode(1920, 1080, 60000, 1001) }, windows);
            Assert.That(options.Length, Is.EqualTo(1));
            Assert.That(Width(options.GetValue(0)), Is.EqualTo(1920));
            Assert.That(GameApi.Get<RefreshRate[]>(options.GetValue(0), "RefreshRates")[0].denominator, Is.EqualTo(1001u));
            Assert.That(windowsCalled, Is.False);
        }

        [Test]
        public void ResolutionCatalog_UnsupportedNoncurrentDisplayUsesOnlyVerifiedWindowsModes()
        {
            var native = Mode(2560, 1440);
            Func<IEnumerable<Resolution>> unsupported = () => throw new NotSupportedException();
            Func<IEnumerable<Resolution>> windows = () => new[] { Mode(2560, 1440, 75), Mode(1920, 1080, 60) };
            var options = (Array)Call("ResolveResolutionSources", native, unsupported, null, windows);
            Assert.That(options.Length, Is.EqualTo(2));
            Assert.That(Native(options.GetValue(1)), Is.True);
            Assert.That(GameApi.Get<RefreshRate[]>(options.GetValue(1), "RefreshRates")[0].numerator, Is.EqualTo(75u));
            Assert.That(((Array)Call("ResolveResolutionSources", native, unsupported, null, null)).Length, Is.Zero);
        }

        [Test]
        public void ResolutionCatalog_SupportedPerDisplaySourceTakesPrecedence()
        {
            var native = Mode(1920, 1080);
            Func<IEnumerable<Resolution>> supported = () => new[] { Mode(1920, 1080, 144) };
            Func<IEnumerable<Resolution>> unused = () => throw new InvalidOperationException("Windows source should not be consulted");
            var options = (Array)Call("ResolveResolutionSources", native, supported, new[] { native }, unused);
            Assert.That(GameApi.Get<RefreshRate[]>(options.GetValue(0), "RefreshRates")[0].numerator, Is.EqualTo(144u));
        }

        static Array WindowsMonitors(params (string name, RectInt bounds, RectInt work, bool primary)[] monitors)
        {
            var result = Array.CreateInstance(GameApi.Type("WindowsMonitorInfo"), monitors.Length);
            for (int i = 0; i < monitors.Length; i++)
            {
                var m = monitors[i];
                result.SetValue(GameApi.Make("WindowsMonitorInfo", ("DeviceName", m.name), ("Bounds", m.bounds),
                    ("WorkArea", m.work), ("IsPrimary", m.primary)), i);
            }
            return result;
        }

        [Test]
        public void WindowsMapping_RequiresUniquePhysicalGeometryAcrossBothLayouts()
        {
            var a = Monitor("Panel A", 1920, 1080, new RectInt(0, 0, 1920, 1032));
            var b = Monitor("Panel B", 2560, 1440, new RectInt(0, 40, 2560, 1400));
            var unity = (Array)Call("BuildMonitors", new[] { a, b }, a);
            var windows = WindowsMonitors(("Device B", new RectInt(-2560, 100, 2560, 1440), new RectInt(-2560, 140, 2560, 1400), false),
                ("Device A", new RectInt(0, 0, 1920, 1080), new RectInt(0, 0, 1920, 1032), true));
            Assert.That(Call("FindWindowsMonitorIndex", unity.GetValue(0), unity, windows), Is.EqualTo(1));
            Assert.That(Call("FindWindowsMonitorIndex", unity.GetValue(1), unity, windows), Is.EqualTo(0));

            var duplicate = (Array)Call("BuildMonitors", new[] { a, a }, a);
            Assert.That(Call("FindWindowsMonitorIndex", duplicate.GetValue(0), duplicate, windows), Is.EqualTo(-1));
            var ambiguous = WindowsMonitors(("Device A", new RectInt(0, 0, 1920, 1080), new RectInt(0, 0, 1920, 1032), true),
                ("Device C", new RectInt(1920, 0, 1920, 1080), new RectInt(1920, 0, 1920, 1032), false));
            Assert.That(Call("FindWindowsMonitorIndex", unity.GetValue(0), unity, ambiguous), Is.EqualTo(-1));
        }

        [Test]
        public void WindowsMapping_ExactDeviceNameCanDisambiguateButNotOverrideGeometry()
        {
            var a = Monitor("Device A", 1920, 1080, new RectInt(0, 0, 1920, 1032));
            var b = Monitor("Device B", 1920, 1080, new RectInt(0, 0, 1920, 1032));
            var unity = (Array)Call("BuildMonitors", new[] { a, b }, a);
            var windows = WindowsMonitors(("Device B", new RectInt(-1920, 0, 1920, 1080), new RectInt(-1920, 0, 1920, 1032), false),
                ("Device A", new RectInt(0, 0, 1920, 1080), new RectInt(0, 0, 1920, 1032), true));
            Assert.That(Call("FindWindowsMonitorIndex", unity.GetValue(0), unity, windows), Is.EqualTo(1));
            var wrong = WindowsMonitors(("Device A", new RectInt(0, 0, 2560, 1440), new RectInt(0, 0, 2560, 1400), true));
            Assert.That(Call("FindWindowsMonitorIndex", unity.GetValue(0), unity, wrong), Is.EqualTo(-1));
        }

        [TestCase(1920, 1080, "16:9")]
        [TestCase(1366, 768, "16:9")]
        [TestCase(1920, 1200, "16:10")]
        [TestCase(1280, 1024, "5:4")]
        [TestCase(1440, 1080, "4:3")]
        [TestCase(2560, 1080, "21:9")]
        [TestCase(3440, 1440, "21:9")]
        [TestCase(5120, 1440, "32:9")]
        [TestCase(900, 1200, "Portrait (3:4)")]
        [TestCase(0, 1080, "Unknown")]
        public void AspectLabels_HandleRealDesktopSizes(int width, int height, string expected) =>
            Assert.That(Call("ClassifyAspect", width, height), Is.EqualTo(expected));

        [Test]
        public void NearestResolution_PrefersExactSizeThenProportionalDistanceAndNativeDefault()
        {
            var options = Build(new[] { Mode(1280, 720), Mode(1440, 1080), Mode(1920, 1080), Mode(2560, 1440) },
                Mode(1920, 1080));
            var exact = Call("NearestResolution", options, 1440, 1080);
            Assert.That(Width(exact), Is.EqualTo(1440));
            Assert.That(Height(exact), Is.EqualTo(1080));
            Assert.That(Width(Call("NearestResolution", options, 1600, 900)), Is.EqualTo(1920));
            Assert.That(Native(Call("NearestResolution", options, 0, 0)), Is.True);
            Assert.That(Width(Call("NearestResolution", Build(Array.Empty<Resolution>(), default), 1920, 1080)), Is.Zero);
        }

        [Test]
        public void NearestRefresh_PreservesFractionalChoiceAndUsesHighestForUnspecified()
        {
            var rates = new[] { Rate(144), Rate(60), Rate(60000, 1001), Rate(60, 0) };
            var fractional = (RefreshRate)Call("NearestRefresh", rates, Rate(120000, 2002));
            Assert.That(fractional.numerator, Is.EqualTo(60000u));
            Assert.That(fractional.denominator, Is.EqualTo(1001u));
            var nearest = (RefreshRate)Call("NearestRefresh", rates, Rate(61));
            Assert.That(nearest.numerator, Is.EqualTo(60u));
            var highest = (RefreshRate)Call("NearestRefresh", rates, default(RefreshRate));
            Assert.That(highest.numerator, Is.EqualTo(144u));
            Assert.That(((RefreshRate)Call("NearestRefresh", Array.Empty<RefreshRate>(), Rate(60))).denominator, Is.Zero);
        }

        [Test]
        public void MonitorIds_IgnoreMutableSizeAndRemainUniqueWithinLayout()
        {
            var a = Monitor("Panel", 1920, 1080, new RectInt(0, 0, 1920, 1040));
            var b = Monitor("Panel", 2560, 1440, new RectInt(0, 40, 2560, 1400));
            var options = (Array)Call("BuildMonitors", new[] { a, b }, b);
            Assert.That(options.Length, Is.EqualTo(2));
            Assert.That(Id(options.GetValue(0)), Is.Not.EqualTo(Id(options.GetValue(1))));
            Assert.That(GameApi.Get<RectInt>(options.GetValue(1), "WorkArea"), Is.EqualTo(b.workArea));
            Assert.That(Call("FindMonitorIndex", options, Id(options.GetValue(1)), a), Is.EqualTo(1));
            Assert.That(Call("FindMonitorIndex", options, "disconnected", b), Is.EqualTo(1));
            // Native layout and current-display readback can straddle a refresh/DPI change.
            var changedCurrent = b;
            changedCurrent.refreshRate = Rate(144);
            changedCurrent.physicalDpi = 120f;
            Assert.That(Call("FindMonitorIndex", options, null, changedCurrent), Is.EqualTo(1));

            a.width = 1600;
            a.height = 900;
            a.workArea = new RectInt(0, 0, 1600, 860);
            var updated = (Array)Call("BuildMonitors", new[] { a, b }, a);
            Assert.That(Id(updated.GetValue(0)), Is.EqualTo(Id(options.GetValue(0))));
        }

        [Test]
        public void MonitorFallback_UsesCurrentOrReportsNoDisplay()
        {
            var current = Monitor("Current", 1920, 1080, default);
            var options = (Array)Call("BuildMonitors", Array.Empty<DisplayInfo>(), current);
            Assert.That(options.Length, Is.EqualTo(1));
            Assert.That(GameApi.Get<RectInt>(options.GetValue(0), "WorkArea"), Is.EqualTo(new RectInt(0, 0, 1920, 1080)));
            Assert.That(Call("FindMonitorIndex", options, "missing", default(DisplayInfo)), Is.EqualTo(0));
            var empty = (Array)Call("BuildMonitors", Array.Empty<DisplayInfo>(), default(DisplayInfo));
            Assert.That(empty.Length, Is.Zero);
            Assert.That(Call("FindMonitorIndex", empty, "missing", default(DisplayInfo)), Is.EqualTo(-1));
        }

        [Test]
        public void MonitorWorkArea_ClipsOutOfBoundsNativeGeometry()
        {
            var current = Monitor("Panel", 1920, 1080, new RectInt(-10, 40, 2000, 1200));
            var options = (Array)Call("BuildMonitors", new[] { current }, current);
            Assert.That(GameApi.Get<RectInt>(options.GetValue(0), "WorkArea"),
                Is.EqualTo(new RectInt(0, 40, 1920, 1040)));
            current.workArea = new RectInt(2000, 0, 100, 100);
            options = (Array)Call("BuildMonitors", new[] { current }, current);
            Assert.That(GameApi.Get<RectInt>(options.GetValue(0), "WorkArea"),
                Is.EqualTo(new RectInt(0, 0, 1920, 1080)));
        }

        [Test]
        public void ClampWindow_UsesOffsetWorkAreaAndFitsEntireOuterWindow()
        {
            var area = new RectInt(80, 40, 1840, 1040);
            Assert.That(Call("ClampWindow", new RectInt(-150, -200, 2500, 1200), area), Is.EqualTo(area));
            Assert.That(Call("ClampWindow", new RectInt(1800, 1050, 1280, 720), area),
                Is.EqualTo(new RectInt(640, 360, 1280, 720)));
            Assert.That(Call("ClampWindow", new RectInt(900, 900, 1024, 576), new RectInt(0, 30, 900, 1170)),
                Is.EqualTo(new RectInt(0, 624, 900, 576)));
        }

        [Test]
        public void SafeAreaAnchors_ClipsViewportWithCorrectBottomLeftOriginAndFallback()
        {
            var anchors = (Rect)Call("SafeAreaAnchors", new Rect(-10, 100, 1810, 1100), 1920, 1200);
            Assert.That(anchors.xMin, Is.EqualTo(0).Within(0.0001));
            Assert.That(anchors.xMax, Is.EqualTo(1800f / 1920).Within(0.0001));
            Assert.That(anchors.yMin, Is.EqualTo(100f / 1200).Within(0.0001));
            Assert.That(anchors.yMax, Is.EqualTo(1).Within(0.0001));
            Assert.That(Call("SafeAreaAnchors", new Rect(2000, 0, 10, 10), 1920, 1080), Is.EqualTo(new Rect(0, 0, 1, 1)));
            Assert.That(Call("SafeAreaAnchors", new Rect(float.NaN, 0, 1, 1), 1920, 1080), Is.EqualTo(new Rect(0, 0, 1, 1)));
        }

        [Test]
        public void CentralSafeArea_CapsUltrawideWithinOffsetSafeAreaWithoutCroppingHeight()
        {
            var region = new Rect(100, 20, 4800, 1400);
            var capped = (Rect)Call("CentralSafeArea", region, 2f);
            Assert.That(capped, Is.EqualTo(new Rect(1100, 20, 2800, 1400)));
            var portrait = new Rect(0, 20, 900, 1160);
            Assert.That(Call("CentralSafeArea", portrait, 2f), Is.EqualTo(portrait));
        }
    }
}
