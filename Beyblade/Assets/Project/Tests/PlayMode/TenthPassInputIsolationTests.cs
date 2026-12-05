using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BeybladeCombat.Tests
{
    public sealed class TenthPassInputIsolationTests : InputTestFixture
    {
        string prefix;
        string keyboardLayout;
        Keyboard retained;
        IDisposable isolation;

        [SetUp]
        public override void Setup()
        {
            // Use Unity's isolated input runtime instead of the real Editor's
            // focus-dependent keyboard routing. A temporarily background-disabled
            // device is not an eligible input-isolation setup failure probe.
            base.Setup();
            prefix = "CareerQA_" + Guid.NewGuid().ToString("N");
            keyboardLayout = prefix + "Keyboard";
            isolation = null;
            InputSystem.RegisterLayout("{\"name\":\"" + keyboardLayout +
                "\",\"extend\":\"Keyboard\",\"runInBackground\":\"enabled\"}");
            retained = AddKeyboard("Retained");
            Assert.That(retained.enabled && retained.canRunInBackground, Is.True);
        }

        [TearDown]
        public override void TearDown()
        {
            try { isolation?.Dispose(); }
            finally
            {
                try
                {
                    foreach (var device in InputSystem.devices.ToArray().Where(InScope))
                        InputSystem.RemoveDevice(device);
                    if (keyboardLayout != null) InputSystem.RemoveLayout(keyboardLayout);
                }
                finally
                {
                    isolation = null;
                    base.TearDown();
                }
            }
        }

        Keyboard AddKeyboard(string suffix) => (Keyboard)InputSystem.AddDevice(keyboardLayout, prefix + suffix);
        bool InScope(InputDevice device) => device.name.StartsWith(prefix, StringComparison.Ordinal);
        Type IsolationType => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("BeybladeCombat.QaInputIsolation", false)).First(t => t != null);

        IDisposable Create(Action<InputDevice> report = null) => (IDisposable)Activator.CreateInstance(
            IsolationType, retained, report, (Func<InputDevice, bool>)InScope);

        [Test]
        public void IsolatesEligibleDevicesAndRestoresOnlyThoseItDisabled()
        {
            var external = AddKeyboard("External");
            var mouse = InputSystem.AddDevice<Mouse>(prefix + "Mouse");
            var gamepad = InputSystem.AddDevice<Gamepad>(prefix + "Pad");
            var joystick = InputSystem.AddDevice<Joystick>(prefix + "Stick");
            var alreadyDisabled = AddKeyboard("Disabled");
            InputSystem.DisableDevice(alreadyDisabled);
            // The isolated test runtime starts empty, so explicitly exercise
            // both enabled and disabled devices outside the isolation scope.
            var outsideEnabled = InputSystem.AddDevice<Gamepad>("OutsideScopeEnabled");
            var outsideDisabled = InputSystem.AddDevice<Mouse>("OutsideScopeDisabled");
            InputSystem.DisableDevice(outsideDisabled);
            var outside = InputSystem.devices.Where(d => !InScope(d)).Select(d => (device:d, enabled:d.enabled)).ToArray();
            Assert.That(outsideEnabled.enabled && !outsideDisabled.enabled, Is.True);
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
            var external = AddKeyboard("HotPlug");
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
            var external = AddKeyboard("External");
            Assert.That(external.enabled && retained.enabled, Is.True, "probe starts with eligible enabled devices");
            // Keep ownership even if the expected exception is unexpectedly
            // absent, so a failed assertion cannot leak a device subscription.
            var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() => isolation = Create(_ => throw new InvalidOperationException("probe")));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(external.enabled && retained.enabled, Is.True);
            var later = InputSystem.AddDevice<Mouse>(prefix + "Later");
            Assert.That(later.enabled, Is.True);
        }

        [Test]
        public void ExternalEscapeCanBecomeCurrentWithoutIsolationButNotWithIt()
        {
            var external = AddKeyboard("External");
            Assert.That(external.enabled && retained.enabled, Is.True);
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
