using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class EighthPassHudNavigationTests
    {
        private GameObject root;
        private Component hud;
        private Type buttonType, textType;
        private object events;
        private readonly List<string> dispatched = new List<string>();

        private static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        private static object Read(object instance, string name) => instance.GetType().GetProperty(name).GetValue(instance);
        private static object Call(object instance, string name, params object[] args) =>
            instance.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x))
                .Invoke(instance, args);

        [SetUp]
        public void Setup()
        {
            dispatched.Clear();
            root = new GameObject("Eighth-pass HUD navigation test");
            hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(hud, "Initialize", (Action<string>)(a => dispatched.Add(a)));
            buttonType = Resolve("UnityEngine.UI.Button");
            textType = Resolve("UnityEngine.UI.Text");
            events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (root) Object.Destroy(root);
            yield return null;
        }

        private Component Button(string caption) => root.GetComponentsInChildren(buttonType, false)
            .Single(b => b.GetComponentsInChildren(textType, false).Any(t => (string)Read(t, "text") == caption));
        private RectTransform Region(string name) =>
            root.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == name);
        private void Select(string label) => Call(events, "SetSelectedGameObject", Button(label).gameObject);
        private void AssertSelection(string label) =>
            Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button(label).gameObject));
        private void Submit(string label) => Call(Button(label), "OnSubmit",
            Activator.CreateInstance(Resolve("UnityEngine.EventSystems.BaseEventData"), events));
        private void Move(string direction, string expected)
        {
            var selected = (GameObject)Read(events, "currentSelectedGameObject");
            Type axis = Resolve("UnityEngine.EventSystems.AxisEventData");
            object move = Activator.CreateInstance(axis, events);
            var dir = axis.GetProperty("moveDir");
            dir.SetValue(move, Enum.Parse(dir.PropertyType, direction));
            Call(selected.GetComponent(buttonType), "OnMove", move);
            AssertSelection(expected);
        }

        private void AssertRaycast(Component button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            Type pointerType = Resolve("UnityEngine.EventSystems.PointerEventData");
            object pointer = Activator.CreateInstance(pointerType, events);
            pointerType.GetProperty("position").SetValue(pointer,
                RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
            var hits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(
                Resolve("UnityEngine.EventSystems.RaycastResult")));
            Call(events, "RaycastAll", pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            Assert.That(((GameObject)Read(hits[0], "gameObject")).transform.IsChildOf(button.transform), Is.True);
        }

        [UnityTest]
        public IEnumerator LongResultAndComparisonTextCanBePagedWithPinnedActionsAndInspectionRestoresScroll()
        {
            // The unattended Editor can lose foreground focus. Use the same
            // background-capable synthetic keyboard contract as standalone QA.
            // Editor routing also needs a scoped override when GameView is not focused.
            string layout = "HudMenuPagingTestKeyboard_" + Guid.NewGuid().ToString("N");
            Keyboard previous = Keyboard.current;
            Keyboard keyboard = null;
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditorRouting = settings.editorInputBehaviorInPlayMode;
            bool previousRunInBackground = Application.runInBackground;
            var lateUpdate = hud.GetType().GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
            void Keys(params string[] names)
            {
                var keys = names.Select(name => (Key)Enum.Parse(typeof(Key), name)).ToArray();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.Update();
                keyboard.MakeCurrent();
                Assert.That(Keyboard.current, Is.SameAs(keyboard));
                foreach (var key in new[] { Key.PageUp, Key.PageDown })
                {
                    bool pressed = keys.Contains(key);
                    Assert.That(keyboard[key].isPressed, Is.EqualTo(pressed), "Raw paging key state: " + key);
                    if (pressed)
                        Assert.That(keyboard[key].wasPressedThisFrame, Is.True, "Raw paging key edge: " + key);
                }
                lateUpdate.Invoke(hud, null);
            }
            try
            {
                Application.runInBackground = true;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.RegisterLayout("{\"name\":\"" + layout + "\",\"extend\":\"Keyboard\",\"runInBackground\":\"enabled\"}");
                keyboard = (Keyboard)InputSystem.AddDevice(layout);
                Assert.That(keyboard.enabled && keyboard.canRunInBackground, Is.True,
                    "Paging keyboard must accept synthetic events while the Editor is unfocused");
                var snapshots = Resolve("BeybladeCombat.MatchSnapshot");
                var frames = Array.CreateInstance(snapshots, 2);
                var first = Activator.CreateInstance(snapshots);
                var second = Activator.CreateInstance(snapshots);
                snapshots.GetField("Time").SetValue(second, 3f);
                frames.SetValue(first, 0);
                frames.SetValue(second, 1);
                var replay = Resolve("BeybladeCombat.MatchReplay").GetConstructor(BindingFlags.Instance |
                    BindingFlags.NonPublic, null, new[] { frames.GetType() }, null).Invoke(new object[] { frames });
                var inspection = new List<bool>();
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    inspection.Clear();
                    Call(hud, "SetAccessibility", scale, scale > 1f);
                    Call(hud, "Show", "VICTORY", string.Join("\n", Enumerable.Repeat("Measured result", 35)),
                        new[] { "Rematch", "Replay", "Match analytics", "Configure", "Encounter selection", "Main menu" });
                    Call(hud, "ShowResultsGraph", replay);
                    Call(hud, "EnableArenaInspection", (Action<bool>)(value => inspection.Add(value)));
                    yield return null;
                    yield return null;
                    var scroll = Region("Scrollable content").GetComponent(Resolve("UnityEngine.UI.ScrollRect"));
                    var position = scroll.GetType().GetProperty("verticalNormalizedPosition");
                    float initial = (float)position.GetValue(scroll);
                    AssertSelection("Rematch");
                    Keys("PageDown");
                    float paged = (float)position.GetValue(scroll);
                    Assert.That(paged, Is.LessThan(initial));
                    AssertSelection("Rematch");
                    Keys();
                    Keys("PageUp");
                    Assert.That((float)position.GetValue(scroll), Is.GreaterThan(paged));
                    Keys();

                    // No paging while the coordinator has disabled its input module for capture.
                    var module = ((Component)events).GetComponent(Resolve("UnityEngine.InputSystem.UI.InputSystemUIInputModule")) as Behaviour;
                    Assert.That(module, Is.Not.Null);
                    bool wasEnabled = module.enabled;
                    try
                    {
                        module.enabled = false;
                        float beforeCapture = (float)position.GetValue(scroll);
                        Keys("PageDown");
                        Assert.That((float)position.GetValue(scroll), Is.EqualTo(beforeCapture).Within(.001f));
                        Keys();
                    }
                    finally { module.enabled = wasEnabled; }

                    Keys("PageDown");
                    Keys();
                    Select("Main menu");
                    Move("Down", "Inspect arena");
                    float beforeInspect = (float)position.GetValue(scroll);
                    Submit("Inspect arena");
                    AssertSelection("Return to results view");
                    yield return null;
                    AssertRaycast(Button("Return to results view"));
                    Submit("Return to results view");
                    yield return null;
                    AssertSelection("Inspect arena");
                    Assert.That((float)position.GetValue(scroll), Is.EqualTo(beforeInspect).Within(.03f));
                    Assert.That(inspection, Is.EqualTo(new[] { true, false }));
                    AssertRaycast(Button("Rematch"));
                    AssertRaycast(Button("Main menu"));
                    Assert.That(dispatched, Is.Empty);

                    // Long report uses the normal menu body; the same keyboard
                    // paging reaches its final measurements without losing the return action.
                    Call(hud, "Show", "Lab comparison report", string.Join("\n", Enumerable.Range(0, 55)
                        .Select(i => "Measured comparison row " + i)), new[] { "Return to lab", "Save reference",
                            "Clear reference", "Lab setup", "Main menu" });
                    Call(hud, "PinPrimaryActions", 1);
                    yield return null;
                    yield return null;
                    scroll = Region("Scrollable content").GetComponent(Resolve("UnityEngine.UI.ScrollRect"));
                    position = scroll.GetType().GetProperty("verticalNormalizedPosition");
                    float start = (float)position.GetValue(scroll);
                    Keys("PageDown");
                    Assert.That((float)position.GetValue(scroll), Is.LessThan(start));
                    AssertSelection("Return to lab");
                    Keys();
                    AssertRaycast(Button("Return to lab"));
                }
            }
            finally
            {
                try
                {
                    if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                    InputSystem.RemoveLayout(layout);
                    if (previous != null && previous.added) previous.MakeCurrent();
                }
                finally
                {
                    settings.editorInputBehaviorInPlayMode = previousEditorRouting;
                    settings.backgroundBehavior = previousBackground;
                    Application.runInBackground = previousRunInBackground;
                }
            }
        }

        [UnityTest]
        public IEnumerator EncounterDisabledActionsDoNotStrandFocusAndRemainReachableForReading()
        {
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "Encounter detail", string.Join("\n", Enumerable.Repeat("Encounter conditions and fixed loadout", 30)),
                    new[] { "Start encounter", "Next encounter", "Inspect encounter", "Main menu" });
                Call(hud, "PinPrimaryActions", 1);
                Call(hud, "SetMenuActionAvailability", "Next encounter", false, "No alternative encounter.");
                yield return null;
                yield return null;
                AssertSelection("Start encounter");
                AssertRaycast(Button("Start encounter"));
                Move("Up", "Main menu");
                Move("Up", "Inspect encounter");
                yield return null;
                yield return null;
                AssertRaycast(Button("Inspect encounter"));
                Assert.That(Call(Button("Next encounter"), "IsInteractable"), Is.False);
                Assert.That(Button("Next encounter").GetComponentsInChildren(textType, false)
                    .Any(t => (string)Read(t, "text") == "Unavailable — No alternative encounter."), Is.True);

                // Match the selection loss produced by clicking an unavailable
                // control or the scroll background through the EventSystem.
                Call(events, "SetSelectedGameObject", (object)null);
                yield return null;
                yield return null;
                AssertSelection("Inspect encounter");
                Move("Down", "Main menu");
                Call(hud, "SetMenuActionAvailability", "Main menu", false, "Temporarily unavailable.");
                AssertSelection("Inspect encounter");
                Call(hud, "SetMenuActionAvailability", "Inspect encounter", false, "Temporarily unavailable.");
                AssertSelection("Start encounter");
                yield return null;
                AssertRaycast(Button("Start encounter"));
                int count = dispatched.Count;
                Submit("Next encounter");
                Assert.That(dispatched.Count, Is.EqualTo(count));
                Submit("Start encounter");
                Assert.That(dispatched.Count, Is.EqualTo(count + 1));
                Assert.That(dispatched.Last(), Is.EqualTo("Start encounter"));
                Call(hud, "Show", "Main menu", "", new[] { "Play" });
                yield return null;
            }
        }
    }
}
