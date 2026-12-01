using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class BattleInputMigrationTests
    {
        private string storage;
        private Type inputType, actionType, keyType;
        private object input;
        private const string Legacy = "Launch=Q;AimLeft=A;AimRight=D;TiltUp=W;TiltDown=S;Pause=F10;SpeedUp=UpArrow;SpeedDown=DownArrow;Restart=R;Return=Enter";

        [SetUp]
        public void Setup()
        {
            storage = "BeybladeCombat.Tests.BattleKeyboard." + Guid.NewGuid().ToString("N");
            inputType = GameApi.Type("CombatInput");
            actionType = GameApi.Type("CombatAction");
            keyType = inputType.GetMethod("GetKey").ReturnType;
        }

        [TearDown]
        public void Cleanup()
        {
            PlayerPrefs.DeleteKey(storage);
            PlayerPrefs.Save();
        }

        private void Load() => input = Activator.CreateInstance(inputType, storage);
        private object Action(string name) => Enum.Parse(actionType, name);
        private string Binding(string action) => GameApi.Call(input, "GetKey", Action(action)).ToString();
        private bool Bind(string action, string key)
        {
            object[] args = { Action(action), Enum.Parse(keyType, key), null };
            return (bool)inputType.GetMethod("TryRebind").Invoke(input, args);
        }

        [Test]
        public void LegacyMapPreservesAllOldBindingsAndAppendsBattleDefaults()
        {
            PlayerPrefs.SetString(storage, Legacy);
            Load();
            foreach (var entry in Legacy.Split(';'))
            {
                var pair = entry.Split('=');
                Assert.That(Binding(pair[0]), Is.EqualTo(pair[1]), pair[0]);
            }
            Assert.That(Binding("BattleLeft"), Is.EqualTo("LeftArrow"));
            Assert.That(Binding("BattleRight"), Is.EqualTo("RightArrow"));
            Assert.That(Binding("BattleUp"), Is.EqualTo("UpArrow"));
            Assert.That(Binding("BattleDown"), Is.EqualTo("DownArrow"));
            Assert.That(PlayerPrefs.GetString(storage).Split(';').Length, Is.EqualTo(14));
            Assert.That(Bind("BattleLeft", "A"), Is.True);
            Load();
            Assert.That(Binding("BattleLeft"), Is.EqualTo("A"));
            Assert.That(Binding("AimLeft"), Is.EqualTo("A"));
            Assert.That(Binding("Pause"), Is.EqualTo("F10"));
        }

        [Test]
        public void BattleContextRejectsConflictsButDoesNotReserveLegacyGameplayKeys()
        {
            Load();
            Assert.That(Bind("BattleLeft", "RightArrow"), Is.False);
            Assert.That(Bind("BattleLeft", "Space"), Is.True);
            Assert.That(Binding("Launch"), Is.EqualTo("Space"));
            Assert.That(Binding("Pause"), Is.EqualTo("Space"));
            Assert.That(Bind("BattleRight", "Space"), Is.False);
            foreach (string reserved in new[] { "Tab", "LeftCtrl", "RightCtrl", "LeftShift", "RightShift", "Escape", "F3" })
                Assert.That(Bind("BattleRight", reserved), Is.False, reserved);
            Assert.That(Bind("BattleRight", "F10"), Is.True);
            GameApi.Call(input, "ResetDefaults");
            Assert.That(Binding("BattleLeft"), Is.EqualTo("LeftArrow"));
            Assert.That(Binding("BattleRight"), Is.EqualTo("RightArrow"));
            Assert.That(PlayerPrefs.HasKey(storage), Is.False);
        }

        [Test]
        public void IncompleteOrDuplicateLegacyMapIsNotPartiallyMigrated()
        {
            foreach (string malformed in new[]
            {
                Legacy.Replace("AimLeft=A", "AimLeft=D"),
                Legacy.Replace("AimLeft=A", "BattleLeft=A"),
                Legacy.Replace("AimLeft=A", "AimRight=A"),
                Legacy.Replace(";AimLeft=A", "")
            })
            {
                PlayerPrefs.SetString(storage, malformed);
                Load();
                Assert.That(Binding("Launch"), Is.EqualTo("Space"));
                Assert.That(Binding("BattleLeft"), Is.EqualTo("LeftArrow"));
                Assert.That(PlayerPrefs.GetString(storage), Is.EqualTo(malformed));
            }
        }
    }
}
