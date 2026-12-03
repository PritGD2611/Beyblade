using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class CombatInputTests
    {
        private string storage;
        private Type inputType, actionType, keyType;
        private object input;

        [SetUp]
        public void SetUp()
        {
            storage = "BeybladeCombat.Tests.Keyboard." + Guid.NewGuid().ToString("N");
            inputType = GameApi.Type("CombatInput");
            actionType = GameApi.Type("CombatAction");
            keyType = inputType.GetMethod("GetKey").ReturnType;
            input = NewInput();
        }

        [TearDown]
        public void TearDown()
        {
            if (storage == null) return;
            PlayerPrefs.DeleteKey(storage);
            PlayerPrefs.Save();
        }

        private object NewInput() => Activator.CreateInstance(inputType, storage);
        private object Action(string value) => Enum.Parse(actionType, value);
        private object Key(string value) => Enum.Parse(keyType, value);
        private string Binding(string action) => GameApi.Call(input, "GetKey", Action(action)).ToString();

        private bool Rebind(string action, string key, out string error)
        {
            MethodInfo method = inputType.GetMethod("TryRebind");
            object[] args = { Action(action), Key(key), null };
            bool result = (bool)method.Invoke(input, args);
            error = (string)args[2];
            return result;
        }

        [Test]
        public void DefaultsPreserveExistingLaunchAndReplayControls()
        {
            Assert.That(Binding("Launch"), Is.EqualTo("Space"));
            Assert.That(Binding("AimLeft"), Is.EqualTo("LeftArrow"));
            Assert.That(Binding("AimRight"), Is.EqualTo("RightArrow"));
            Assert.That(Binding("TiltUp"), Is.EqualTo("UpArrow"));
            Assert.That(Binding("TiltDown"), Is.EqualTo("DownArrow"));
            Assert.That(Binding("Pause"), Is.EqualTo("Space"));
            Assert.That(Binding("SpeedUp"), Is.EqualTo("UpArrow"));
            Assert.That(Binding("SpeedDown"), Is.EqualTo("DownArrow"));
            Assert.That(Binding("Restart"), Is.EqualTo("R"));
            Assert.That(Binding("Return"), Is.EqualTo("Enter"));
        }

        [Test]
        public void RebindRejectsSameContextConflictButAllowsIndependentContexts()
        {
            Assert.That(Rebind("AimLeft", "RightArrow", out string conflict), Is.False);
            Assert.That(conflict, Does.Contain("Aim right"));
            Assert.That(Binding("AimLeft"), Is.EqualTo("LeftArrow"));
            Assert.That(Rebind("SpeedUp", "Space", out conflict), Is.False);
            Assert.That(conflict, Does.Contain("Replay pause"));
            Assert.That(Rebind("AimLeft", "R", out _), Is.True);
            Assert.That(Binding("AimLeft"), Is.EqualTo("R"));
            Assert.That(Binding("Restart"), Is.EqualTo("R"));
        }

        [TestCase("Escape")]
        [TestCase("F3")]
        [TestCase("F11")]
        [TestCase("Tab")]
        [TestCase("Backspace")]
        [TestCase("LeftCtrl")]
        [TestCase("LeftShift")]
        [TestCase("None")]
        [TestCase("9999")]
        public void ReservedOrInvalidKeysCannotChangeBinding(string key)
        {
            Assert.That(Rebind("Launch", key, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(Binding("Launch"), Is.EqualTo("Space"));
            Assert.That(PlayerPrefs.HasKey(storage), Is.False);
        }

        [Test]
        public void BindingsPersistAndResetWithoutAffectingOtherPreferences()
        {
            string other = storage + ".other";
            try
            {
                PlayerPrefs.SetString(other, "untouched");
                Assert.That(Rebind("AimLeft", "A", out _), Is.True);
                Assert.That(Rebind("Launch", "Q", out _), Is.True);
                input = NewInput();
                Assert.That(Binding("AimLeft"), Is.EqualTo("A"));
                Assert.That(Binding("Launch"), Is.EqualTo("Q"));
                GameApi.Call(input, "ResetDefaults");
                Assert.That(Binding("Launch"), Is.EqualTo("Space"));
                Assert.That(PlayerPrefs.HasKey(storage), Is.False);
                Assert.That(PlayerPrefs.GetString(other), Is.EqualTo("untouched"));
                input = NewInput();
                Assert.That(Binding("AimLeft"), Is.EqualTo("LeftArrow"));
            }
            finally { PlayerPrefs.DeleteKey(other); }
        }

        [Test]
        public void CorruptOrConflictingStoredMapFallsBackAtomically()
        {
            Assert.That(Rebind("Launch", "Q", out _), Is.True);
            string good = PlayerPrefs.GetString(storage);
            foreach (string corrupt in new[]
            {
                good.Replace("AimLeft=LeftArrow", "AimLeft=RightArrow"),
                good.Replace("AimLeft=LeftArrow", "AimLeft=Escape"),
                good.Replace("AimLeft=LeftArrow;", ""),
                "malformed"
            })
            {
                PlayerPrefs.SetString(storage, corrupt);
                input = NewInput();
                Assert.That(Binding("Launch"), Is.EqualTo("Space"), corrupt);
                Assert.That(Binding("AimLeft"), Is.EqualTo("LeftArrow"), corrupt);
            }
        }

        [Test]
        public void CaptureSuppressesGameplayAndCancellationKeepsOriginalBinding()
        {
            Assert.That(GameApi.Call(input, "BeginRebind", Action("Launch")), Is.True);
            Assert.That(GameApi.Get<bool>(input, "IsCapturing"), Is.True);
            Assert.That(GameApi.Get<bool>(input, "IsInputSuppressed"), Is.True);
            Assert.That(GameApi.Call(input, "BeginRebind", Action("Pause")), Is.False);
            Assert.That(GameApi.Call(input, "Held", Action("Launch")), Is.False);
            Assert.That(GameApi.Call(input, "Pressed", Action("Launch")), Is.False);
            GameApi.Call(input, "CancelRebind");
            Assert.That(GameApi.Get<bool>(input, "IsCapturing"), Is.False);
            Assert.That(GameApi.Get<bool>(input, "IsInputSuppressed"), Is.True);
            Assert.That(GameApi.Call(input, "PollCapture").ToString(), Is.EqualTo("Releasing"));
            Assert.That(Binding("Launch"), Is.EqualTo("Space"));
            Assert.That(PlayerPrefs.HasKey(storage), Is.False);
        }
    }
}
