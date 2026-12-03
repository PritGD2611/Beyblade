using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class DisplayPersistenceTests
    {
        static Type Api => GameApi.Type("DisplayPersistence");
        static object Defaults() => GameApi.Call(Api, "Defaults");
        static object Migrate(object legacy) => Api.GetMethod("MigrateLegacy").Invoke(null, new[] { legacy });
        static object Normalize(object value) => GameApi.Call(Api, "Normalize", value);
        static T Field<T>(object value, string name) => GameApi.Get<T>(value, name);
        static void Set(object value, string name, object data) => value.GetType().GetField(name).SetValue(value, data);
        static void AssertConfig(object value, FullScreenMode mode, int width, int height)
        {
            Assert.That(Field<FullScreenMode>(value, "Mode"), Is.EqualTo(mode));
            Assert.That(Field<int>(value, "Width"), Is.EqualTo(width));
            Assert.That(Field<int>(value, "Height"), Is.EqualTo(height));
        }

        [Test]
        public void FirstLaunchDefaultsToNativeBorderlessWithoutGuessingMonitorSize()
        {
            var defaults = Defaults();
            AssertConfig(defaults, FullScreenMode.FullScreenWindow, 0, 0);
            Assert.That(Field<int>(defaults, "FpsCap"), Is.EqualTo(-1));
            Assert.That(Field<float>(defaults, "RenderScale"), Is.EqualTo(1f));
            Assert.That(Field<uint>(defaults, "RefreshNumerator"), Is.Zero);
            Assert.That(Field<uint>(defaults, "RefreshDenominator"), Is.Zero);
            Assert.That(Field<string>(defaults, "MonitorId"), Is.Null.Or.Empty);
            AssertConfig(Migrate(null), FullScreenMode.FullScreenWindow, 0, 0);
            AssertConfig(Migrate(GameApi.New("ProfileSettings")), FullScreenMode.FullScreenWindow, 0, 0);
        }

        [TestCase(FullScreenMode.Windowed, 1280, 720, FullScreenMode.Windowed, 1280, 720)]
        [TestCase(FullScreenMode.Windowed, 0, 1080, FullScreenMode.Windowed, 0, 0)]
        [TestCase(FullScreenMode.ExclusiveFullScreen, 1920, 1080, FullScreenMode.ExclusiveFullScreen, 1920, 1080)]
        [TestCase(FullScreenMode.ExclusiveFullScreen, 0, 0, FullScreenMode.FullScreenWindow, 0, 0)]
        [TestCase(FullScreenMode.FullScreenWindow, 1440, 1080, FullScreenMode.FullScreenWindow, 0, 0)]
        [TestCase(FullScreenMode.MaximizedWindow, 1280, 1024, FullScreenMode.FullScreenWindow, 0, 0)]
        public void LegacyMigrationPreservesExplicitValidModesAndNeverChangesProfile(
            FullScreenMode legacyMode, int width, int height, FullScreenMode expectedMode, int expectedWidth, int expectedHeight)
        {
            var legacy = GameApi.New("ProfileSettings");
            Set(legacy, "DisplayMode", (int)legacyMode);
            Set(legacy, "ResolutionWidth", width);
            Set(legacy, "ResolutionHeight", height);
            Set(legacy, "MusicVolume", .37f);
            Set(legacy, "QualityLevel", 2);
            Set(legacy, "HighContrast", true);
            Set(legacy, "HudScale", 1.25f);
            var before = JsonUtility.ToJson(legacy);
            var migrated = Migrate(legacy);
            AssertConfig(migrated, expectedMode, expectedWidth, expectedHeight);
            Assert.That(JsonUtility.ToJson(legacy), Is.EqualTo(before));
        }

        [Test]
        public void NormalizeRejectsCorruptValuesWithoutMutatingTheCaller()
        {
            var value = Defaults();
            Set(value, "Mode", (FullScreenMode)999);
            Set(value, "Width", int.MaxValue);
            Set(value, "Height", -1);
            Set(value, "RefreshNumerator", uint.MaxValue);
            Set(value, "RefreshDenominator", 1u);
            Set(value, "FpsCap", 123);
            Set(value, "RenderScale", float.NaN);
            Set(value, "MonitorId", new string('x', 1025));
            Set(value, "VSync", true);
            Set(value, "LockAspect", true);
            var result = Normalize(value);
            AssertConfig(result, FullScreenMode.FullScreenWindow, 0, 0);
            Assert.That(Field<uint>(result, "RefreshNumerator"), Is.Zero);
            Assert.That(Field<uint>(result, "RefreshDenominator"), Is.Zero);
            Assert.That(Field<int>(result, "FpsCap"), Is.EqualTo(-1));
            Assert.That(Field<float>(result, "RenderScale"), Is.EqualTo(1f));
            Assert.That(Field<string>(result, "MonitorId"), Is.Null.Or.Empty);
            Assert.That(Field<bool>(result, "VSync"), Is.True);
            Assert.That(Field<bool>(result, "LockAspect"), Is.True);
            Assert.That(Field<int>(value, "Width"), Is.EqualTo(int.MaxValue));
            Assert.That(Field<int>(value, "FpsCap"), Is.EqualTo(123));
            Assert.That(Field<float>(value, "RenderScale"), Is.NaN);
        }

        [TestCase(-1)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void NormalizeRetainsSupportedCapAndExactRationalRefresh(int cap)
        {
            var value = Defaults();
            Set(value, "Mode", FullScreenMode.ExclusiveFullScreen);
            Set(value, "Width", 1920);
            Set(value, "Height", 1080);
            Set(value, "RefreshNumerator", 60000u);
            Set(value, "RefreshDenominator", 1001u);
            Set(value, "FpsCap", cap);
            Set(value, "MonitorId", "monitor-A");
            var result = Normalize(value);
            AssertConfig(result, FullScreenMode.ExclusiveFullScreen, 1920, 1080);
            Assert.That(Field<uint>(result, "RefreshNumerator"), Is.EqualTo(60000u));
            Assert.That(Field<uint>(result, "RefreshDenominator"), Is.EqualTo(1001u));
            Assert.That(Field<int>(result, "FpsCap"), Is.EqualTo(cap));
            Assert.That(Field<string>(result, "MonitorId"), Is.EqualTo("monitor-A"));
        }

        static bool ReadIsolated(string key, out object configuration, out RectInt window, out string monitor)
        {
            var configType = GameApi.Type("DisplayConfiguration");
            var method = Api.GetMethod("TryLoad", new[] { configType.MakeByRefType(),
                typeof(RectInt).MakeByRefType(), typeof(string).MakeByRefType(), typeof(string) });
            Assert.That(method, Is.Not.Null, "isolated persistence overload");
            var arguments = new object[] { null, null, null, key };
            bool result = (bool)method.Invoke(null, arguments);
            configuration = arguments[0]; window = (RectInt)arguments[1]; monitor = (string)arguments[2];
            return result;
        }

        [Test]
        public void ConfirmedRecordRoundTripsWindowGeometryAndOtherKeysStayUntouched()
        {
            string key = "display.v2.tests." + Guid.NewGuid().ToString("N"), sibling = key + ".unrelated";
            string productionKey = (string)Api.GetField("Key").GetRawConstantValue();
            bool productionExists = PlayerPrefs.HasKey(productionKey);
            string productionBefore = PlayerPrefs.GetString(productionKey, "");
            try
            {
                PlayerPrefs.SetString(sibling, "preserve-me");
                Assert.That(ReadIsolated(key, out var missing, out _, out _), Is.False);
                AssertConfig(missing, FullScreenMode.FullScreenWindow, 0, 0);
                var value = Defaults();
                Set(value, "Mode", FullScreenMode.Windowed);
                Set(value, "Width", 1366); Set(value, "Height", 768);
                Set(value, "RefreshNumerator", 60000u); Set(value, "RefreshDenominator", 1001u);
                Set(value, "MonitorId", "display-A"); Set(value, "VSync", true);
                Set(value, "FpsCap", 144); Set(value, "LockAspect", true);
                var geometry = new RectInt(-1900, 36, 1366, 768);
                GameApi.Call(Api, "Save", value, geometry, "window-A", key);
                Assert.That(ReadIsolated(key, out var saved, out var window, out var monitor), Is.True);
                Assert.That(JsonUtility.ToJson(saved), Is.EqualTo(JsonUtility.ToJson(value)));
                Assert.That(window, Is.EqualTo(geometry)); Assert.That(monitor, Is.EqualTo("window-A"));
                GameApi.Call(Api, "Clear", key);
                Assert.That(ReadIsolated(key, out _, out _, out _), Is.False);
                Assert.That(PlayerPrefs.GetString(sibling), Is.EqualTo("preserve-me"));
                Assert.That(PlayerPrefs.HasKey(productionKey), Is.EqualTo(productionExists));
                Assert.That(PlayerPrefs.GetString(productionKey, ""), Is.EqualTo(productionBefore));
            }
            finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.DeleteKey(sibling); PlayerPrefs.Save(); }
        }

        [TestCase("{invalid")]
        [TestCase("{\"version\":99,\"mode\":3,\"width\":1280,\"height\":720}")]
        public void MalformedOrFutureRecordDoesNotReturnAnAppliedCandidate(string content)
        {
            string key = "display.v2.tests." + Guid.NewGuid().ToString("N");
            try
            {
                PlayerPrefs.SetString(key, content);
                Assert.That(ReadIsolated(key, out var value, out var window, out var monitor), Is.False);
                AssertConfig(value, FullScreenMode.FullScreenWindow, 0, 0);
                Assert.That(window, Is.EqualTo(default(RectInt))); Assert.That(monitor, Is.Null);
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(content), "read does not destroy original evidence");
            }
            finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
        }

        [Test]
        public void CorruptWindowGeometryIsDiscardedWithoutDiscardingValidConfiguration()
        {
            string key = "display.v2.tests." + Guid.NewGuid().ToString("N");
            try
            {
                var value = Defaults();
                Set(value, "Mode", FullScreenMode.Windowed); Set(value, "Width", 1280); Set(value, "Height", 720);
                GameApi.Call(Api, "Save", value, new RectInt(int.MinValue, 0, 1280, 720), "bad-monitor", key);
                Assert.That(ReadIsolated(key, out var saved, out var window, out var monitor), Is.True);
                AssertConfig(saved, FullScreenMode.Windowed, 1280, 720);
                Assert.That(window, Is.EqualTo(default(RectInt))); Assert.That(monitor, Is.Null);
            }
            finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
        }

        static object ManagerRule(string name, params object[] args)
        {
            var method = GameApi.Type("DisplaySettingsManager").GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(null, args);
        }

        [TestCase(0, 0, 305, 136, 305, 136)]
        [TestCase(-1920, -1200, 305, 136, -1615, -1064)]
        [TestCase(1920, 240, 305, 136, 2225, 376)]
        public void NativeWindowOriginUsesMonitorDesktopOffsetWithoutFrameShift(int monitorX, int monitorY,
            int localX, int localY, int expectedX, int expectedY)
        {
            Assert.That(ManagerRule("NativeDesktopOrigin", new Vector2Int(monitorX, monitorY), new Vector2Int(localX, localY)),
                Is.EqualTo(new Vector2Int(expectedX, expectedY)));
        }

        [TestCase("-screen-width")]
        [TestCase("-SCREEN-HEIGHT")]
        [TestCase("-screen-fullscreen")]
        [TestCase("-window-mode")]
        [TestCase("-popupwindow")]
        [TestCase("-monitor")]
        public void ExplicitScreenArgumentPreservesLaunchDisplay(string flag)
        {
            var method = GameApi.Type("DisplaySettingsManager").GetMethod("HasScreenOverride");
            Assert.That(method.Invoke(null, new object[] { new[] { "game.exe", flag } }), Is.True);
            Assert.That(method.Invoke(null, new object[] { new[] { "game.exe", "-logFile", "-reset-display" } }), Is.False);
        }

        [Test]
        public void OnlyGeometryAndExclusiveRefreshAreRisky()
        {
            var confirmed = Defaults();
            Set(confirmed, "Mode", FullScreenMode.ExclusiveFullScreen); Set(confirmed, "Width", 1920); Set(confirmed, "Height", 1080);
            Set(confirmed, "MonitorId", "A"); Set(confirmed, "RefreshNumerator", 60000u); Set(confirmed, "RefreshDenominator", 1001u);
            var candidate = Normalize(confirmed);
            Set(candidate, "FpsCap", 60); Set(candidate, "VSync", true); Set(candidate, "LockAspect", true);
            Assert.That(ManagerRule("Risky", confirmed, candidate), Is.False);
            Set(candidate, "RefreshNumerator", 60u); Set(candidate, "RefreshDenominator", 1u);
            Assert.That(ManagerRule("Risky", confirmed, candidate), Is.True, "59.94 and 60 Hz are different modes");
            candidate = Normalize(confirmed); Set(candidate, "Width", 1280);
            Assert.That(ManagerRule("Risky", confirmed, candidate), Is.True);
            candidate = Normalize(confirmed); Set(candidate, "MonitorId", "B");
            Assert.That(ManagerRule("Risky", confirmed, candidate), Is.True);
        }

        [Test]
        public void VerificationRejectsEngineModeSizeMonitorRefreshAndTimingMismatch()
        {
            var request = Defaults();
            Set(request, "Mode", FullScreenMode.ExclusiveFullScreen); Set(request, "Width", 1920); Set(request, "Height", 1080);
            Set(request, "MonitorId", "A"); Set(request, "RefreshNumerator", 60000u); Set(request, "RefreshDenominator", 1001u);
            Set(request, "VSync", true); Set(request, "FpsCap", 60);
            var snapshot = GameApi.Make("DisplaySnapshot", ("Mode", FullScreenMode.ExclusiveFullScreen),
                ("Width", 1920), ("Height", 1080), ("MonitorId", "A"),
                ("RefreshRate", new RefreshRate { numerator = 60000, denominator = 1001 }), ("VSync", true), ("FpsCap", 60));
            Assert.That(ManagerRule("Matches", snapshot, request), Is.True);
            foreach (var mismatch in new (string field, object incorrect)[] { ("Mode", FullScreenMode.Windowed),
                ("Width", 1280), ("Height", 720), ("MonitorId", "B"),
                ("RefreshRate", new RefreshRate { numerator = 60, denominator = 1 }), ("VSync", false), ("FpsCap", 30) })
            {
                var original = GameApi.Get(snapshot, mismatch.field);
                Set(snapshot, mismatch.field, mismatch.incorrect);
                Assert.That(ManagerRule("Matches", snapshot, request), Is.False, mismatch.field);
                Set(snapshot, mismatch.field, original);
            }
        }
    }
}
