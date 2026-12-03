using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // This assembly cannot reference Assembly-CSharp directly. Reflection also
    // avoids adding package references to the shared test asmdef.
    public sealed class HudAccessibilityRuntimeTests
    {
        private GameObject root;
        private Component hud;
        private readonly List<string> dispatched = new List<string>();
        private Type buttonType, textType, outlineType;
        private static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        private static Type GameType(string name) => Resolve("BeybladeCombat." + name);
        private static object Read(object instance, string name) =>
            instance.GetType().GetProperty(name).GetValue(instance);
        private static object Call(object instance, string name, params object[] args)
        {
            var method = instance.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            return method.Invoke(instance, args);
        }

        [SetUp]
        public void SetUp()
        {
            dispatched.Clear();
            root = new GameObject("Isolated HUD accessibility test");
            hud = root.AddComponent(GameType("GameHud"));
            Call(hud, "Initialize", (Action<string>)(action => dispatched.Add(action)));
            buttonType = Resolve("UnityEngine.UI.Button");
            textType = Resolve("UnityEngine.UI.Text");
            outlineType = Resolve("UnityEngine.UI.Outline");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (root) Object.Destroy(root);
            yield return null;
        }

        private void Battle()
        {
            object state = Activator.CreateInstance(GameType("TopState"));
            Call(hud, "ShowBattle", state, state, 1f, "LIVE");
        }

        private Component Button(string label) =>
            root.GetComponentsInChildren(buttonType, false).Single(b =>
                b.GetComponentsInChildren(textType, false).Any(t => (string)Read(t, "text") == label));
        private string Label(string name) =>
            (string)Read(root.GetComponentsInChildren(textType, false).Single(t => t.name == name), "text");
        private bool Focused(Component button) =>
            ((Behaviour)button.GetComponent(outlineType)).enabled;
        private static float Lum(Color c)
        {
            float Linear(float v) => v <= .04045f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f);
            return .2126f * Linear(c.r) + .7152f * Linear(c.g) + .0722f * Linear(c.b);
        }

        [UnityTest]
        public IEnumerator SetupPrimaryActionsStayOutsideScrollAtHighContrastAndResetOnMenu()
        {
            Call(hud, "SetAccessibility", 1.25f, true);
            Call(hud, "Show", "Single-player setup", new string('x', 1800),
                new[] { "Start battle", "Select stadium", "Next blade", "Next tip", "Main menu" });
            var texture = new Texture2D(16, 16);
            try
            {
                Call(hud, "ShowPreview", texture, "ASSEMBLED TOP");
                Call(hud, "PinPrimaryActions", 2);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var start = Button("Start battle");
                var stadium = Button("Select stadium");
                var blade = Button("Next blade");
                var menu = Button("Main menu");
                Assert.That(start.transform.parent, Is.SameAs(stadium.transform.parent));
                Assert.That(start.transform.parent, Is.Not.SameAs(blade.transform.parent));
                Assert.That(start.transform.parent.name, Is.EqualTo("Pinned result actions"));
                var corners = new Vector3[4];
                foreach (var button in new[] { start, stadium })
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    foreach (Vector3 corner in corners)
                    {
                        Vector2 pixel = RectTransformUtility.WorldToScreenPoint(null, corner);
                        Assert.That(pixel.x, Is.InRange(0f, (float)Screen.width));
                        Assert.That(pixel.y, Is.InRange(0f, (float)Screen.height));
                    }
                }
                Assert.That(Read(Read(start, "navigation"), "selectOnRight"), Is.SameAs(stadium));
                Assert.That(Read(Read(start, "navigation"), "selectOnUp"), Is.SameAs(menu));
                Assert.That(Read(Read(menu, "navigation"), "selectOnDown"), Is.SameAs(start));
                Call(Read(start, "onClick"), "Invoke");
                Assert.That(dispatched, Is.EqualTo(new[] { "Start battle" }));
                Call(hud, "Show", "Menu", "", new[] { "Play", "Practice" });
                yield return null;
                Assert.That(Button("Play").transform.parent, Is.SameAs(Button("Practice").transform.parent));
                Assert.That(Button("Play").transform.parent.name, Is.EqualTo("Content"));
            }
            finally { Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator SetupDirectionalNavigationScrollsEveryActionIntoPointerReachAtBothScales()
        {
            // Exercise native Selectable move/submit events and real Canvas raycasts,
            // not just the serialized navigation links. This fixture owns its HUD and
            // dispatch recorder; standalone QA separately verifies coordinator transitions.
            string[] actions = { "Start battle", "Select stadium", "Next blade", "Next ratchet",
                "Next tip", "Toggle spin direction", "Save configuration", "Change difficulty", "Main menu" };
            Type eventsType = Resolve("UnityEngine.EventSystems.EventSystem");
            Type axisType = Resolve("UnityEngine.EventSystems.AxisEventData");
            Type pointerType = Resolve("UnityEngine.EventSystems.PointerEventData");
            Type raycastType = Resolve("UnityEngine.EventSystems.RaycastResult");
            Type baseEventType = Resolve("UnityEngine.EventSystems.BaseEventData");
            object events = eventsType.GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
            var texture = new Texture2D(16, 16);
            void Move(string direction, string expected)
            {
                var selected = (GameObject)Read(events, "currentSelectedGameObject");
                Assert.That(selected, Is.Not.Null);
                object move = Activator.CreateInstance(axisType, events);
                var dir = axisType.GetProperty("moveDir");
                dir.SetValue(move, Enum.Parse(dir.PropertyType, direction));
                Call(selected.GetComponent(buttonType), "OnMove", move);
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button(expected).gameObject),
                    "Move " + direction + " to " + expected);
            }
            void PointerClick(string caption)
            {
                Canvas.ForceUpdateCanvases();
                var button = Button(caption);
                var rect = (RectTransform)button.transform;
                object pointer = Activator.CreateInstance(pointerType, events);
                pointerType.GetProperty("position").SetValue(pointer,
                    RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
                var mouseButton = pointerType.GetProperty("button");
                mouseButton.SetValue(pointer, Enum.Parse(mouseButton.PropertyType, "Left"));
                var hits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(raycastType));
                Call(events, "RaycastAll", pointer, hits);
                Assert.That(hits.Count, Is.GreaterThan(0), caption + " has a raycast target");
                var hit = (GameObject)Read(hits[0], "gameObject");
                Assert.That(hit.transform.IsChildOf(button.transform), Is.True,
                    caption + " is not clipped or covered");
                pointerType.GetProperty("pointerCurrentRaycast").SetValue(pointer, hits[0]);
                int before = dispatched.Count;
                Call(button, "OnPointerDown", pointer);
                Call(button, "OnPointerUp", pointer);
                Call(button, "OnPointerClick", pointer);
                Assert.That(dispatched.Count, Is.EqualTo(before + 1));
                Assert.That(dispatched.Last(), Is.EqualTo(caption));
            }
            try
            {
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    Call(hud, "SetAccessibility", scale, scale > 1f);
                    Call(hud, "Show", "Single-player setup", string.Join("\n", Enumerable.Repeat(
                        "Current arena, selected parts and tactical attributes.", 24)), actions);
                    Call(hud, "ShowPreview", texture, "ASSEMBLED TOP");
                    Call(hud, "PinPrimaryActions", 2);
                    yield return null;
                    yield return null;
                    Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Start battle").gameObject));
                    PointerClick("Start battle");
                    Move("Right", "Select stadium");
                    PointerClick("Select stadium");
                    // Up from the fixed dock enters the bottom of the scrolling list.
                    for (int i = actions.Length - 1; i >= 2; i--)
                    {
                        Move("Up", actions[i]);
                        yield return null;
                        yield return null;
                        PointerClick(actions[i]);
                    }
                    // Traverse back down, submitting the selected customization
                    // action through the same native callback used by keyboard input.
                    for (int i = 3; i < actions.Length; i++)
                    {
                        Move("Down", actions[i]);
                        yield return null;
                        yield return null;
                        int before = dispatched.Count;
                        Call(Button(actions[i]), "OnSubmit", Activator.CreateInstance(baseEventType, events));
                        Assert.That(dispatched.Count, Is.EqualTo(before + 1));
                        Assert.That(dispatched.Last(), Is.EqualTo(actions[i]));
                    }
                    Move("Down", "Start battle");
                    PointerClick("Start battle");
                    Call(hud, "Show", "Main menu", "", new[] { "Play", "Practice" });
                    yield return null;
                }
            }
            finally { Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator RebuiltSetupRetainsSelectorFocusAndPointerReachAtBothScales()
        {
            string[] actions = { "Start battle", "Select stadium", "Next blade", "Next ratchet",
                "Next tip", "Toggle spin direction", "Save configuration", "Change difficulty", "Main menu" };
            Type eventsType = Resolve("UnityEngine.EventSystems.EventSystem");
            Type axisType = Resolve("UnityEngine.EventSystems.AxisEventData");
            Type pointerType = Resolve("UnityEngine.EventSystems.PointerEventData");
            Type raycastType = Resolve("UnityEngine.EventSystems.RaycastResult");
            Type baseEventType = Resolve("UnityEngine.EventSystems.BaseEventData");
            object events = eventsType.GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
            var texture = new Texture2D(16, 16);
            int revision = 0;
            void Rebuild(string restore)
            {
                // Match the coordinator's actual ordering, including a changed body
                // and a fresh preview panel, before restoring the selector.
                Call(hud, "Show", "Single-player setup", "Selected configuration " + revision + "\n" +
                    string.Join("\n", Enumerable.Repeat("Current arena, selected parts and tactical attributes.", 24 + revision % 2)), actions);
                Call(hud, "ShowPreview", texture, "ASSEMBLED TOP");
                Call(hud, "PinPrimaryActions", 2);
                if (restore != null) Call(hud, "RestoreMenuActionFocus", restore);
            }
            void Move(string direction, string expected)
            {
                var selected = (GameObject)Read(events, "currentSelectedGameObject");
                Assert.That(selected, Is.Not.Null);
                object move = Activator.CreateInstance(axisType, events);
                var dir = axisType.GetProperty("moveDir");
                dir.SetValue(move, Enum.Parse(dir.PropertyType, direction));
                Call(selected.GetComponent(buttonType), "OnMove", move);
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button(expected).gameObject));
            }
            void AssertRaycast(string caption)
            {
                Canvas.ForceUpdateCanvases();
                var button = Button(caption);
                var rect = (RectTransform)button.transform;
                object pointer = Activator.CreateInstance(pointerType, events);
                pointerType.GetProperty("position").SetValue(pointer,
                    RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
                var hits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(raycastType));
                Call(events, "RaycastAll", pointer, hits);
                Assert.That(hits.Count, Is.GreaterThan(0), caption + " has a raycast target after rebuild");
                Assert.That(((GameObject)Read(hits[0], "gameObject")).transform.IsChildOf(button.transform),
                    Is.True, caption + " is not clipped or covered after rebuild");
            }
            Call(hud, "Initialize", (Action<string>)(action =>
            {
                dispatched.Add(action);
                if (action.StartsWith("Next ", StringComparison.Ordinal))
                {
                    revision++;
                    Rebuild(action);
                }
            }));
            try
            {
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    Call(hud, "SetAccessibility", scale, scale > 1f);
                    Rebuild(null);
                    yield return null;
                    yield return null;
                    Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Start battle").gameObject));
                    for (int i = actions.Length - 1; i >= 2; i--)
                    {
                        Move("Up", actions[i]);
                        yield return null;
                    }
                    for (int i = 2; i <= 4; i++)
                    {
                        string selector = actions[i];
                        if (i > 2) Move("Down", selector);
                        yield return null;
                        yield return null;
                        AssertRaycast(selector);
                        for (int repeat = 0; repeat < 2; repeat++)
                        {
                            var before = Button(selector);
                            int count = dispatched.Count, oldRevision = revision;
                            Call(before, "OnSubmit", Activator.CreateInstance(baseEventType, events));
                            yield return null;
                            yield return null;
                            var replacement = Button(selector);
                            Assert.That(replacement, Is.Not.SameAs(before), "Show really rebuilt the selector");
                            Assert.That(revision, Is.EqualTo(oldRevision + 1));
                            Assert.That(dispatched.Count, Is.EqualTo(count + 1));
                            Assert.That(dispatched.Last(), Is.EqualTo(selector));
                            Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(replacement.gameObject),
                                selector + " stays focused for the next native submit");
                            AssertRaycast(selector);
                            AssertRaycast("Start battle");
                            AssertRaycast("Select stadium");
                        }
                    }
                    Call(hud, "Show", "Main menu", "", new[] { "Play", "Practice" });
                    yield return null;
                }
            }
            finally { Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator FocusIsVisibleIndependentOfEventSystemAndDispatchesCurrentPooledLabel()
        {
            Call(hud, "Show", "Results", "", new string[] { "Replay" });
            yield return null;
            Battle();
            Call(hud, "ShowBattleActions", "Replay pause", "Replay restart", "Replay slower", "Replay faster", "Return to results");
            var pause = Button("Replay pause");
            Assert.That(Read(Read(pause, "navigation"), "mode").ToString(), Is.EqualTo("None"));
            var events = Resolve("UnityEngine.EventSystems.EventSystem");
            object eventSystem = events.GetProperty("current").GetValue(null);
            Assert.That(Read(eventSystem, "currentSelectedGameObject"), Is.Null);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.False);
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Focused(pause), Is.True);
            Assert.That(Read(eventSystem, "currentSelectedGameObject"), Is.Null);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
            Assert.That(dispatched, Is.EqualTo(new[] { "Replay pause" }));
            Call(hud, "ShowBattleActions", "Replay resume", "Replay restart", "Replay slower", "Replay faster", "Return to results");
            Assert.That(Button("Replay resume"), Is.SameAs(pause));
            Assert.That(Focused(pause), Is.True);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
            Assert.That(dispatched, Is.EqualTo(new[] { "Replay pause", "Replay resume" }));
            Assert.That(Call(hud, "MoveLiveActionFocus", -1), Is.True);
            Assert.That(Focused(Button("Return to results")), Is.True);
            Call(hud, "Show", "Menu", "", new string[] { "Main menu" });
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.False);
            Battle();
            Call(hud, "ShowBattleActions", "Toggle telemetry", "Main menu");
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.False);
            Call(hud, "ShowBattleActions", (object)new[] { "Lab pause", "Lab restart", "Lab setup", "Main menu" });
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Focused(Button("Lab restart")), Is.True);
            Call(hud, "ShowBattleActions", "Lab resume", "Lab step", "Lab restart", "Lab setup", "Main menu");
            Assert.That(Focused(Button("Lab restart")), Is.True);
            Assert.That(Focused(Button("Lab step")), Is.False);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
            Assert.That(dispatched.Last(), Is.EqualTo("Lab restart"));
        }

        [UnityTest]
        public IEnumerator ScaledHighContrastAndTacticalFeedbackRemainReadableAndDoNotLeakIntoReplay()
        {
            Call(hud, "SetAccessibility", 1.25f, true);
            Battle();
            Call(hud, "ShowBattleActions", "Toggle telemetry", "Main menu");
            Call(hud, "ShowTacticalFeedback", new Vector2(1, -1), .125f, "Arrows: steer");
            Assert.That(Label("Steering direction"), Does.Contain("DOWN RIGHT"));
            Assert.That(Label("Steering energy"), Does.Contain("0.125 J").Or.Contain("0,125 J"));
            var b = Button("Toggle telemetry");
            Color background = (Color)Read(Read(b, "targetGraphic"), "color");
            Color foreground = (Color)Read(b.GetComponentsInChildren(textType, false).Single(), "color");
            Assert.That(background.a, Is.EqualTo(1f));
            Assert.That((Lum(foreground) + .05f) / (Lum(background) + .05f), Is.GreaterThan(7f));
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Focused(b), Is.True);
            Canvas.ForceUpdateCanvases();
            var bounds = ((RectTransform)b.transform).rect;
            Assert.That(bounds.width, Is.GreaterThan(80f));
            Assert.That(bounds.height, Is.GreaterThan(40f));
            // A subsequent frame without tactical data must not carry it into replay.
            yield return null;
            Battle();
            Call(hud, "ShowBattleActions", "Replay pause", "Replay restart", "Replay slower", "Replay faster", "Return to archive");
            yield return null;
            Assert.That(root.GetComponentsInChildren(textType, false).Any(t => t.name == "Steering energy"), Is.False);
            foreach (string caption in new[] { "Replay pause", "Replay restart", "Replay slower", "Replay faster", "Return to archive" })
                Assert.That(((RectTransform)Button(caption).transform).rect.width, Is.GreaterThan(80f), caption);
        }

        [Test]
        public void ReservedKeyboardChordNeverUsesGameplaySubmitOrMovementKeys()
        {
            // Process a synthetic input update synchronously. Restore the previously
            // current keyboard and remove only the device owned by this test.
            Type system = Resolve("UnityEngine.InputSystem.InputSystem");
            Type keyboardType = Resolve("UnityEngine.InputSystem.Keyboard");
            Type keyType = Resolve("UnityEngine.InputSystem.Key");
            Type stateType = Resolve("UnityEngine.InputSystem.LowLevel.KeyboardState");
            object previous = keyboardType.GetProperty("current").GetValue(null);
            object keyboard = null;
            var originalSettings = InputSystem.settings;
            var testSettings = Object.Instantiate(originalSettings);
            bool originalRunInBackground = Application.runInBackground;
            var queue = system.GetMethods().Single(m => m.Name == "QueueStateEvent" && m.IsGenericMethodDefinition)
                .MakeGenericMethod(stateType);
            var update = system.GetMethod("Update", Type.EmptyTypes);
            var makeCurrent = keyboardType.GetMethod("MakeCurrent");
            var poll = hud.GetType().GetMethod("PollLiveActionKeyboard", BindingFlags.NonPublic | BindingFlags.Instance);
            string storage = "BeybladeCombat.Tests.HudInput." + Guid.NewGuid().ToString("N");
            object input = Activator.CreateInstance(GameType("CombatInput"), storage);
            object pause = Enum.Parse(GameType("CombatAction"), "Pause");
            object replayReturn = Enum.Parse(GameType("CombatAction"), "Return");
            void Keys(params string[] names)
            {
                var keys = Array.CreateInstance(keyType, names.Length);
                for (int i = 0; i < names.Length; i++) keys.SetValue(Enum.Parse(keyType, names[i]), i);
                var state = Activator.CreateInstance(stateType, new object[] { keys });
                queue.Invoke(null, new[] { keyboard, state, (object)(-1d) });
                update.Invoke(null, null);
                makeCurrent.Invoke(keyboard, null);
                foreach (string name in names)
                    Assert.That(((Keyboard)keyboard)[(Key)Enum.Parse(keyType, name)].isPressed,
                        Is.True, "Synthetic key delivery: " + name);
                poll.Invoke(hud, null);
            }
            try
            {
                // A background Editor routes keyboard events to editor state buffers,
                // even for synthetic devices. Scope the override to this synchronous
                // test so the production asset and other tests retain their policy.
                testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Application.runInBackground = true;
                InputSystem.settings = testSettings;
                keyboard = system.GetMethod("AddDevice", new[] { typeof(string), typeof(string), typeof(string) })
                    .Invoke(null, new object[] { "Keyboard", "HudAccessibilityTestKeyboard", null });
                Battle();
                Call(hud, "ShowBattleActions", "Replay pause", "Replay restart", "Replay slower", "Replay faster", "Return to results");
                Keys("Tab");
                Assert.That(Focused(Button("Replay pause")), Is.True);
                Keys();
                Keys("Space");
                Assert.That(Call(input, "Pressed", pause), Is.True, "Gameplay must still see its pause binding.");
                Keys();
                Keys("Enter");
                Assert.That(Call(input, "Pressed", replayReturn), Is.True, "Gameplay must still see its return binding.");
                Keys();
                Keys("LeftAlt", "Enter");
                Assert.That(Call(input, "Pressed", replayReturn), Is.False, "Alt+Enter belongs to fullscreen.");
                Assert.That(Call(input, "Held", replayReturn), Is.False, "Alt+Enter cannot hold a gameplay action.");
                Keys();
                Keys("RightArrow");
                Assert.That((Vector2)Read(input, "BattleDirection"), Is.EqualTo(Vector2.right));
                Keys();
                Keys("LeftArrow", "UpArrow");
                Vector2 diagonal = (Vector2)Read(input, "BattleDirection");
                Assert.That(diagonal.magnitude, Is.EqualTo(1f).Within(.0001f));
                Assert.That(diagonal.x, Is.LessThan(0f));
                Assert.That(diagonal.y, Is.GreaterThan(0f));
                Keys();
                Keys("LeftArrow", "RightArrow");
                Assert.That((Vector2)Read(input, "BattleDirection"), Is.EqualTo(Vector2.zero));
                Keys();
                Assert.That(dispatched, Is.Empty);
                Keys("LeftShift", "Tab");
                Assert.That(Focused(Button("Return to results")), Is.True);
                Keys();
                Keys("LeftCtrl", "Tab");
                Assert.That(dispatched, Is.EqualTo(new[] { "Return to results" }));
                Keys();
            }
            finally
            {
                if (keyboard != null)
                    system.GetMethods().Single(m => m.Name == "RemoveDevice" && m.GetParameters().Length == 1)
                        .Invoke(null, new[] { keyboard });
                if (previous != null) makeCurrent.Invoke(previous, null);
                InputSystem.settings = originalSettings;
                Application.runInBackground = originalRunInBackground;
                Object.Destroy(testSettings);
                PlayerPrefs.DeleteKey(storage);
            }
        }
    }
}
