using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    /// <summary>
    /// Drives the actual runtime HUD and InputSystemUIInputModule. The callback
    /// observes dispatched action strings; native display transactions are
    /// independently verified by the standalone DisplayStateRegression.
    /// </summary>
    public sealed class DisplayGamepadNavigationTests
    {
        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        GameObject root;
        Component hud, events;
        Gamepad pad;
        Keyboard keyboard;
        Type buttonType, textType;
        readonly List<string> dispatched = new List<string>();

        object Call(string method, params object[] args) =>
            hud.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(hud, args);
        static object Read(object target, string property) => target.GetType().GetProperty(property).GetValue(target);
        Component Button(string caption) => root.GetComponentsInChildren(buttonType, false).Single(b =>
            b.GetComponentsInChildren(textType, false).Any(t => (string)Read(t, "text") == caption));
        void Focused(string caption) => Assert.That(Read(events, "currentSelectedGameObject"),
            Is.SameAs(Button(caption).gameObject), "EventSystem selection: " + caption);
        bool Enabled(string caption) => (bool)Button(caption).GetType().GetMethod("IsInteractable").Invoke(Button(caption), null);

        IEnumerator PadPress(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            Assert.That(pad[button].isPressed, Is.True, "Gamepad press delivered: " + button);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Assert.That(pad[button].isPressed, Is.False, "Gamepad release delivered: " + button);
        }

        IEnumerator KeyboardPress(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            Assert.That(keyboard[key].isPressed, Is.True, "Keyboard press delivered: " + key);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(keyboard[key].isPressed, Is.False, "Keyboard release delivered: " + key);
        }

        [UnityTest]
        public IEnumerator RefreshRateStepperReportsBusyRatherThanMissingAlternatives()
        {
            var game = Resolve("BeybladeCombat.CombatGame");
            var actions = (string[])game.GetField("DisplayMenuActions", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var reason = game.GetMethod("RefreshRateDisabledReason", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(reason, Is.Not.Null);
            root = new GameObject("Refresh rate reason test HUD");
            try
            {
                hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
                buttonType = Resolve("UnityEngine.UI.Button");
                textType = Resolve("UnityEngine.UI.Text");
                Call("Initialize", (Action<string>)(_ => { }));
                Call("Show", "Display settings", "Display readback", actions);
                Call("ShowDisplaySteppers");
                void CheckRow(FullScreenMode mode, bool busy, int count, string expected)
                {
                    // Exercise the production availability/reason policy, then
                    // its real HUD presentation without changing native modes.
                    string actual = (string)reason.Invoke(null, new object[] { mode, busy, count });
                    Assert.That(actual, Is.EqualTo(expected));
                    string value = mode == FullScreenMode.ExclusiveFullScreen ? "180 Hz" : "Desktop controlled";
                    Call("UpdateDisplaySteppers", "Display readback",
                        new[] { mode.ToString(), "1920×1080", value, "Monitor", "Off", "Unlimited", "Adaptive (Hor+)" },
                        new[] { !busy, !busy, actual == null, !busy, !busy, !busy, !busy },
                        new[] { "", "", actual, "", "", "", "" }, !busy, !busy);
                    Assert.That(Enabled("Refresh rate -"), Is.EqualTo(expected == null));
                    Assert.That(Enabled("Refresh rate +"), Is.EqualTo(expected == null));
                    var label = root.GetComponentsInChildren(textType, false)
                        .Single(t => t.gameObject.name == "Refresh rate value");
                    Assert.That((string)Read(label, "text"),
                        Is.EqualTo("Refresh rate\n" + value + (expected == null ? "" : "\n" + expected)));
                }
                CheckRow(FullScreenMode.ExclusiveFullScreen, false, 2, null);
                CheckRow(FullScreenMode.ExclusiveFullScreen, true, 2, "Applying display settings.");
                CheckRow(FullScreenMode.ExclusiveFullScreen, false, 2, null);
                CheckRow(FullScreenMode.ExclusiveFullScreen, false, 1, "No alternative refresh rate for this resolution.");
                CheckRow(FullScreenMode.FullScreenWindow, false, 2, "Refresh selection requires Exclusive Fullscreen.");
            }
            finally
            {
                if (root) { root.SetActive(false); Object.Destroy(root); }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GamepadMovesSkipsDisabledRowsScrollsAndSubmitsRealDisplayButtons()
        {
            dispatched.Clear();
            var originalSettings = InputSystem.settings;
            var testSettings = Object.Instantiate(originalSettings);
            bool originalBackground = Application.runInBackground;
            var originalKeyboard = Keyboard.current;
            var originalPad = Gamepad.current;
            InputActionAsset uiActions = null;
            ReadOnlyArray<InputDevice>? originalDevices = null;
            try
            {
                // The graphical Editor need not own foreground focus in native
                // PlayMode automation. Use a transient copy, never the project asset.
                testSettings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                testSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                Application.runInBackground = true;
                InputSystem.settings = testSettings;
                pad = InputSystem.AddDevice<Gamepad>("DisplayNavigationTestPad");
                keyboard = InputSystem.AddDevice<Keyboard>("DisplayNavigationTestKeyboard");
                Assert.That(pad.enabled && keyboard.enabled, Is.True);

                root = new GameObject("Isolated display navigation test HUD");
                hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
                buttonType = Resolve("UnityEngine.UI.Button");
                textType = Resolve("UnityEngine.UI.Text");
                Call("Initialize", (Action<string>)(action => dispatched.Add(action)));
                var eventType = Resolve("UnityEngine.EventSystems.EventSystem");
                events = root.GetComponentInChildren(eventType);
                Assert.That(events, Is.Not.Null, "HUD owns a real EventSystem in the isolated scene.");
                Assert.That(eventType.GetProperty("current").GetValue(null), Is.SameAs(events));
                var module = events.GetComponent(Resolve("UnityEngine.InputSystem.UI.InputSystemUIInputModule"));
                Assert.That(module, Is.Not.Null);
                Assert.That(((Behaviour)module).isActiveAndEnabled, Is.True);
                uiActions = (InputActionAsset)Read(module, "actionsAsset");
                Assert.That(uiActions, Is.Not.Null, "Real UI module assigned its default action asset.");
                // Scope default UI bindings to the two test devices; physical
                // hardware must not move focus during this test.
                originalDevices = uiActions.devices;
                uiActions.devices = new InputDevice[] { pad, keyboard };

                var game = Resolve("BeybladeCombat.CombatGame");
                var actions = (string[])game.GetField("DisplayMenuActions", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                // Present the real HUD with a borderless draft and disabled
                // resolution/refresh/monitor controls (one monitor). Deliberately
                // long diagnostics guarantee a scroll range at any test viewport.
                string body = "ACTUAL • Fullscreen Window (borderless)\n" +
                    string.Join("\n", Enumerable.Repeat("Display status and navigation diagnostic.", 28));
                Call("Show", "Display settings", body, actions);
                Call("ShowDisplaySteppers");
                Call("UpdateDisplaySteppers", body,
                    new[] { "Fullscreen Window (borderless)", "Native", "Desktop controlled", "One monitor", "Off", "Unlimited", "Adaptive (Hor+)" },
                    new[] { true, false, false, false, true, true, true },
                    new[] { "", "Native resolution", "Desktop controlled", "Only one monitor", "", "", "" },
                    true, true);
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                Focused("Display mode -");
                Assert.That(Enabled("Resolution +") || Enabled("Refresh rate +") || Enabled("Monitor +"), Is.False);

                var scroll = (Component)hud.GetType().GetField("scroll", Instance).GetValue(hud);
                var viewport = (RectTransform)hud.GetType().GetField("viewport", Instance).GetValue(hud);
                float start = (float)Read(scroll, "verticalNormalizedPosition");
                yield return PadPress(GamepadButton.DpadRight);
                Focused("Display mode +");
                yield return PadPress(GamepadButton.South);
                Assert.That(dispatched, Is.EqualTo(new[] { "Display mode +" }));

                yield return PadPress(GamepadButton.DpadDown);
                Focused("VSync +"); // Three disabled rows must be skipped.
                yield return PadPress(GamepadButton.DpadDown);
                Focused("FPS cap +");
                yield return PadPress(GamepadButton.DpadDown);
                Focused("Camera framing +");
                yield return PadPress(GamepadButton.DpadDown);
                Focused("Apply display settings");
                Canvas.ForceUpdateCanvases();
                Assert.That((float)Read(scroll, "verticalNormalizedPosition"), Is.LessThan(start),
                    "Real EventSystem navigation scrolls the selected control into view.");
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, Button("Apply display settings").transform);
                Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(viewport.rect.yMin - 4f));
                Assert.That(bounds.max.y, Is.LessThanOrEqualTo(viewport.rect.yMax + 4f));
                yield return PadPress(GamepadButton.South);
                Assert.That(dispatched, Is.EqualTo(new[] { "Display mode +", "Apply display settings" }));

                // This is the production modal presentation, not a substitute
                // UI or mocked event module. Native mode verification belongs
                // to standalone tests, since the Editor rejects mode changes.
                Call("ShowDisplayConfirmation", 15);
                yield return null;
                Focused("Revert");
                yield return PadPress(GamepadButton.DpadLeft);
                Focused("Keep");
                Call("ShowDisplayConfirmation", 14);
                Focused("Keep"); // Countdown refresh must not steal selection.
                yield return PadPress(GamepadButton.South);
                Assert.That(dispatched.Last(), Is.EqualTo("Keep"));
                Assert.That(dispatched.Count, Is.EqualTo(3));
                Call("HideDisplayConfirmation");
                yield return null;
                Focused("Apply display settings");

                Call("ShowDisplayConfirmation", 15);
                yield return null;
                Focused("Revert");
                yield return PadPress(GamepadButton.South);
                Assert.That(dispatched.Last(), Is.EqualTo("Revert"));
                Assert.That(dispatched.Count, Is.EqualTo(4));
                Call("HideDisplayConfirmation");
                yield return null;
                Focused("Apply display settings");

                // Shared UI input bindings must still accept plain keyboard
                // movement and submit (Alt+Enter is tested separately).
                Call("ShowDisplayConfirmation", 15);
                yield return null;
                Focused("Revert");
                yield return KeyboardPress(Key.LeftArrow);
                Focused("Keep");
                yield return KeyboardPress(Key.Enter);
                Assert.That(dispatched, Is.EqualTo(new[] { "Display mode +", "Apply display settings", "Keep", "Revert", "Keep" }));
                Call("HideDisplayConfirmation");
                Focused("Apply display settings");
            }
            finally
            {
                // Disable the owned UI before restoring its shared default asset.
                if (root) root.SetActive(false);
                if (uiActions) uiActions.devices = originalDevices;
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                if (originalPad != null && originalPad.added) originalPad.MakeCurrent();
                if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
                InputSystem.settings = originalSettings;
                Application.runInBackground = originalBackground;
                Object.Destroy(testSettings);
                if (root) Object.Destroy(root);
            }
            yield return null;
        }
    }
}
