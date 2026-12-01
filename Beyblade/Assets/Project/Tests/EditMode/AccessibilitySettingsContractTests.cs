using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class AccessibilitySettingsContractTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeAccessibility-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules != null) UnityEngine.Object.DestroyImmediate(rules);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static object Settings(object p) => GameApi.Get(p, "Settings");
        static void Set(object s, string name, object value) => s.GetType().GetField(name).SetValue(s, value);
        static bool Update(object p, object s) => (bool)GameApi.Call(p, "UpdateSettings", s);
        static void Check(object s, float scale, bool contrast, bool motion)
        {
            Assert.That(GameApi.Get<float>(s, "HudScale"), Is.EqualTo(scale));
            Assert.That(GameApi.Get<bool>(s, "HighContrast"), Is.EqualTo(contrast));
            Assert.That(GameApi.Get<bool>(s, "ReducedMotion"), Is.EqualTo(motion));
        }

        [Test]
        public void Accessibility_DefaultsAndRoundTripAreIndependentCopies()
        {
            object p = Open(), s = Settings(p);
            Check(s, 1f, false, false);
            Set(s, "HudScale", 1.25f);
            Set(s, "HighContrast", true);
            Set(s, "ReducedMotion", true);
            Set(s, "MusicVolume", .3f);
            Check(Settings(p), 1f, false, false);
            Assert.That(Update(p, s), Is.True);
            Set(s, "HudScale", 1f);
            Set(s, "HighContrast", false);
            Check(Settings(p), 1.25f, true, true);
            object reloaded = Settings(Open());
            Check(reloaded, 1.25f, true, true);
            Assert.That(GameApi.Get<float>(reloaded, "MusicVolume"), Is.EqualTo(.3f));
            Set(reloaded, "ReducedMotion", false);
            Check(Settings(Open()), 1.25f, true, true);
        }

        [TestCase(0f, 1f)]
        [TestCase(5f, 1.25f)]
        [TestCase(1.125f, 1.125f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(float.NegativeInfinity, 1f)]
        public void HudScale_NormalizesWithoutMutatingCaller(float input, float expected)
        {
            object p = Open(), s = Settings(p);
            Set(s, "HudScale", input);
            Set(s, "HighContrast", true);
            Assert.That(Update(p, s), Is.True);
            Assert.That(GameApi.Get<float>(s, "HudScale"), Is.EqualTo(input));
            Check(Settings(Open()), expected, true, false);
        }

        [Serializable] sealed class Envelope { public int Version = 3; public string Payload, Checksum; }

        [Test]
        public void LegacyV3MissingFields_MigratesWithoutResettingExistingProfile()
        {
            object p = Open(), s = Settings(p);
            Set(s, "MusicVolume", .4f);
            Set(s, "CameraShake", false);
            Set(s, "QualityLevel", 2);
            Assert.That(Update(p, s), Is.True);
            Assert.That(GameApi.Call(p, "Purchase", "legacy-item", 20), Is.True);
            int balance = GameApi.Get<int>(p, "Balance");
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            foreach (string field in new[] {"HudScale", "HighContrast", "ReducedMotion"})
                envelope.Payload = Regex.Replace(envelope.Payload, ",?\"" + field + "\":(?:[0-9.]+|true|false)", "");
            using (var sha = SHA256.Create())
                envelope.Checksum = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-", "");
            File.WriteAllText(path, JsonUtility.ToJson(envelope));
            p = Open();
            Assert.That(GameApi.Get<bool>(p, "IsReadOnly"), Is.False);
            s = Settings(p);
            Check(s, 1f, false, false);
            Assert.That(GameApi.Get<float>(s, "MusicVolume"), Is.EqualTo(.4f));
            Assert.That(GameApi.Get<bool>(s, "CameraShake"), Is.False);
            Assert.That(GameApi.Get<int>(s, "QualityLevel"), Is.EqualTo(2));
            Assert.That(GameApi.Get<int>(p, "Balance"), Is.EqualTo(balance));
            Assert.That(GameApi.Call(p, "Owns", "legacy-item"), Is.True);
            Set(s, "ReducedMotion", true);
            Assert.That(Update(p, s), Is.True);
            Check(Settings(Open()), 1f, false, true);
        }
    }
}
