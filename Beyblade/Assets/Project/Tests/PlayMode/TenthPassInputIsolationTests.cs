using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BeybladeCombat.Tests
{
    public sealed class TenthPassInputIsolationTests
    {
        string prefix;
        Keyboard retained;
        IDisposable isolation;

        [SetUp]
        public void SetUp()
        {
            prefix = "CareerQA_" + Guid.NewGuid().ToString("N");
            retained = InputSystem.AddDevice<Keyboard>(prefix + "Retained");
        }

        [TearDown]
        public void TearDown()
        {
            try { isolation?.Dispose(); }
            finally
            {
                foreach (var device in InputSystem.devices.ToArray().Where(InScope))
                    InputSystem.RemoveDevice(device);
            }
        }

        bool InScope(InputDevice device) => device.name.StartsWith(prefix, StringComparison.Ordinal);
        Type IsolationType => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("BeybladeCombat.QaInputIsolation", false)).First(t => t != null);

        IDisposable Create(Action<InputDevice> report = null) => (IDisposable)Activator.CreateInstance(
            IsolationType, retained, report, (Func<InputDevice, bool>)InScope);

        [Test]
        public void IsolatesEligibleDevicesAndRestoresOnlyThoseItDisabled()
        {
            var external = InputSystem.AddDevice<Keyboard>(prefix + "External");
            var mouse = InputSystem.AddDevice<Mouse>(prefix + "Mouse");
            var gamepad = InputSystem.AddDevice<Gamepad>(prefix + "Pad");
            var joystick = InputSystem.AddDevice<Joystick>(prefix + "Stick");
            var alreadyDisabled = InputSystem.AddDevice<Keyboard>(prefix + "Disabled");
            InputSystem.DisableDevice(alreadyDisabled);
            var outside = InputSystem.devices.Where(d => !InScope(d)).Select(d => (device:d, enabled:d.enabled)).ToArray();
            var background = InputSystem.settings.backgroundBehavior;
            isolation = Create();
            Assert.That(retained.enabled, Is.True);
            foreach (var device in new InputDevice[]{external,mouse,gamepad,joystick,alreadyDisabled})
                Assert.That(device.enabled, Is.False, device.name);
            Assert.That((bool)IsolationType.GetProperty("IsIsolated").GetValue(isolation), Is.True);
            isolation.Dispose();
            isolation.Dispose(); // idempotent cleanup
            foreach (var device in new InputDevice[]{external,mouse,gamepad,joystick,retained})
                Assert.That(device.enabled, Is.True, device.name);
            Assert.That(alreadyDisabled.enabled, Is.False);
            Assert.That(outside.All(d => !d.device.added || d.enabled == d.device.enabled), Is.True);
            Assert.That(InputSystem.settings.backgroundBehavior, Is.EqualTo(background));
        }

        [Test]
        public void HotPlugAndReenableRemainIsolatedUntilCleanup()
        {
            isolation = Create();
            var external = InputSystem.AddDevice<Keyboard>(prefix + "HotPlug");
            Assert.That(external.enabled, Is.False);
            InputSystem.EnableDevice(external);
            Assert.That(external.enabled, Is.False);
            var mouse = InputSystem.AddDevice<Mouse>(prefix + "LateMouse");
            Assert.That(mouse.enabled, Is.False);
            isolation.Dispose();
            Assert.That(external.enabled && mouse.enabled && retained.enabled, Is.True);
            var later = InputSystem.AddDevice<Gamepad>(prefix + "AfterCleanup");
            Assert.That(later.enabled, Is.True, "device-change subscription removed");
        }

        [Test]
        public void ExceptionalSetupRestoresDisabledDeviceAndUnsubscribes()
        {
            var external = InputSystem.AddDevice<Keyboard>(prefix + "External");
            var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() => Create(_ => throw new InvalidOperationException("probe")));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(external.enabled && retained.enabled, Is.True);
            var later = InputSystem.AddDevice<Mouse>(prefix + "Later");
            Assert.That(later.enabled, Is.True);
        }

        [Test]
        public void ExternalEscapeCanBecomeCurrentWithoutIsolationButNotWithIt()
        {
            var external = InputSystem.AddDevice<Keyboard>(prefix + "External");
            InputSystem.QueueStateEvent(external, new KeyboardState(Key.Escape));
            InputSystem.Update();
            Assert.That(Keyboard.current, Is.SameAs(external));
            Assert.That(external.escapeKey.wasPressedThisFrame, Is.True);
            InputSystem.QueueStateEvent(external, new KeyboardState());
            InputSystem.Update();
            isolation = Create();
            InputSystem.QueueStateEvent(retained, new KeyboardState(Key.Space));
            InputSystem.Update();
            Assert.That(Keyboard.current, Is.SameAs(retained));
            Assert.That(retained.spaceKey.wasPressedThisFrame, Is.True);
            InputSystem.QueueStateEvent(external, new KeyboardState(Key.Escape));
            InputSystem.Update();
            Assert.That(Keyboard.current, Is.SameAs(retained));
            Assert.That(external.escapeKey.isPressed, Is.False);
            InputSystem.QueueStateEvent(retained, new KeyboardState(Key.Escape));
            InputSystem.Update();
            Assert.That(retained.escapeKey.wasPressedThisFrame, Is.True, "legitimate Escape remains available");
        }
    }
}
