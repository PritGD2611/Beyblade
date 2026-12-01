using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class HudAvailabilityRuntimeTests
    {
        private GameObject root;
        private Component hud;
        private Type buttonType, textType;
        private readonly List<string> dispatched = new List<string>();

        private static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        private static object Read(object instance, string name) => instance.GetType().GetProperty(name).GetValue(instance);
        private static object Call(object instance, string name, params object[] args)
        {
            var method = instance.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            return method.Invoke(instance, args);
        }

        [SetUp]
        public void Setup()
        {
            dispatched.Clear();
            root = new GameObject("HUD availability test");
            hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(hud, "Initialize", (Action<string>)(a => dispatched.Add(a)));
            buttonType = Resolve("UnityEngine.UI.Button");
            textType = Resolve("UnityEngine.UI.Text");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (root) Object.Destroy(root);
            yield return null;
        }

        private Component Button(string caption) => root.GetComponentsInChildren(buttonType, false)
            .Single(b => b.GetComponentsInChildren(textType, false).Any(t => (string)Read(t, "text") == caption));
        private static float Luminance(Color c)
        {
            float Linear(float v) => v <= .04045f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f);
            return .2126f * Linear(c.r) + .7152f * Linear(c.g) + .0722f * Linear(c.b);
        }

        [UnityTest]
        public IEnumerator DisabledMenuActionsRetainLabelReasonSkipFocusAndRejectDispatchAtBothScales()
        {
            Type eventsType = Resolve("UnityEngine.EventSystems.EventSystem");
            Type axisType = Resolve("UnityEngine.EventSystems.AxisEventData");
            Type pointerType = Resolve("UnityEngine.EventSystems.PointerEventData");
            Type raycastType = Resolve("UnityEngine.EventSystems.RaycastResult");
            Type baseEventType = Resolve("UnityEngine.EventSystems.BaseEventData");
            object events = eventsType.GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
            string[] actions = { "Run lab", "Inspect initial pose", "Load preset", "Lab RPM +", "Main menu" };

            void Move(string direction, string expected)
            {
                var selected = (GameObject)Read(events, "currentSelectedGameObject");
                Assert.That(selected, Is.Not.Null);
                object move = Activator.CreateInstance(axisType, events);
                var property = axisType.GetProperty("moveDir");
                property.SetValue(move, Enum.Parse(property.PropertyType, direction));
                Call(selected.GetComponent(buttonType), "OnMove", move);
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button(expected).gameObject));
            }
            object PointerAt(Component button)
            {
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)button.transform;
                object pointer = Activator.CreateInstance(pointerType, events);
                pointerType.GetProperty("position").SetValue(pointer,
                    RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
                var mouse = pointerType.GetProperty("button");
                mouse.SetValue(pointer, Enum.Parse(mouse.PropertyType, "Left"));
                var hits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(raycastType));
                Call(events, "RaycastAll", pointer, hits);
                Assert.That(hits.Count, Is.GreaterThan(0));
                Assert.That(((GameObject)Read(hits[0], "gameObject")).transform.IsChildOf(button.transform), Is.True);
                pointerType.GetProperty("pointerCurrentRaycast").SetValue(pointer, hits[0]);
                return pointer;
            }

            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "Lab setup", string.Join("\n", Enumerable.Repeat("Lab parameters and recorded values", 25)), actions);
                Call(hud, "PinPrimaryActions", 2);
                Call(hud, "SetMenuActionAvailability", "Inspect initial pose", false, "No initial pose");
                Call(hud, "SetMenuActionAvailability", "Load preset", false, "Empty preset slot");
                yield return null;
                yield return null;
                var disabled = Button("Inspect initial pose");
                Assert.That(Call(disabled, "IsInteractable"), Is.False);
                var reason = disabled.GetComponentsInChildren(textType, false)
                    .Single(t => t.name == "Availability reason");
                Assert.That(Read(reason, "text"), Is.EqualTo("Unavailable — No initial pose"));
                Color fg = (Color)Read(reason, "color");
                Color bg = (Color)Read(Read(disabled, "targetGraphic"), "color");
                Assert.That((Luminance(fg) + .05f) / (Luminance(bg) + .05f), Is.GreaterThan(4.5f));
                int count = dispatched.Count;
                var pointer = PointerAt(disabled);
                Call(disabled, "OnPointerDown", pointer);
                Call(disabled, "OnPointerUp", pointer);
                Call(disabled, "OnPointerClick", pointer);
                Call(disabled, "OnSubmit", Activator.CreateInstance(baseEventType, events));
                Call(Read(disabled, "onClick"), "Invoke");
                Assert.That(dispatched.Count, Is.EqualTo(count));

                Call(hud, "RestoreMenuActionFocus", "Run lab");
                Move("Up", "Main menu");
                Move("Up", "Lab RPM +");
                yield return null;
                yield return null;
                PointerAt(Button("Lab RPM +"));
                Call(hud, "SetMenuActionAvailability", "Lab RPM +", false, "Maximum RPM");
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Main menu").gameObject));
                Call(hud, "RestoreMenuActionFocus", "Load preset");
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Main menu").gameObject));
                Call(hud, "SetMenuActionAvailability", "Load preset", true, "");
                Call(hud, "RestoreMenuActionFocus", "Load preset");
                yield return null;
                yield return null;
                var enabled = Button("Load preset");
                Assert.That(Call(enabled, "IsInteractable"), Is.True);
                Assert.That(enabled.GetComponentsInChildren(textType, false).Any(t => t.name == "Availability reason"), Is.False);
                PointerAt(enabled);
                Call(enabled, "OnSubmit", Activator.CreateInstance(baseEventType, events));
                Assert.That(dispatched.Count, Is.EqualTo(count + 1));
                Assert.That(dispatched.Last(), Is.EqualTo("Load preset"));
                Call(hud, "Show", "Next menu", "", actions);
                Assert.That(Call(Button("Lab RPM +"), "IsInteractable"), Is.True, "Rebuilt menu resets availability");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator SixLiveControlsAndFourLineLabMeasurementsHaveSeparateBoundsAtBothScales()
        {
            string[] labels = { "Lab resume", "Lab step", "Lab restart", "Lab setup", "Lab report", "Main menu" };
            string status = "LAB PAUSED • single step = 1/240 s • no rewards\n" +
                "Energy 0.123/0.125 J | stability 90%/93% | wobble 1.2/3.1°\n" +
                "Contacts top/wall 12/34 | peak 0.123 N·s | height 1.2/3.4 mm | gyro 50%/52% | landings 15/16\n" +
                "Energy retained 90%/92% | control-adjusted retention 80%/82%";
            object state = Activator.CreateInstance(Resolve("BeybladeCombat.TopState"));
            var corners = new Vector3[4];
            Rect Bounds(RectTransform rect)
            {
                rect.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            RectTransform Region(string name) => root.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == name);
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "ShowBattle", state, state, 3f, status);
                Call(hud, "ShowBattleActions", (object)labels);
                Call(hud, "ShowTacticalFeedback", Vector2.right, .1f, "Arrows: steer");
                Canvas.ForceUpdateCanvases();
                var banner = Region("Match status");
                var tactical = Region("Tactical feedback");
                var label = banner.GetComponentsInChildren(textType, false).Single();
                Assert.That(Read(label, "text"), Is.EqualTo(status));
                Assert.That(((RectTransform)label.transform).rect.height, Is.GreaterThanOrEqualTo(150f));
                Assert.That(Bounds(banner).Overlaps(Bounds(tactical)), Is.False);
                foreach (string caption in labels)
                {
                    var button = Button(caption);
                    var rect = (RectTransform)button.transform;
                    Assert.That(rect.rect.width, Is.GreaterThan(100f), caption);
                    Assert.That(rect.rect.height, Is.GreaterThan(40f), caption);
                    Assert.That(Bounds(rect).Overlaps(Bounds(banner)), Is.False, caption);
                }
                // Refresh tactical content before yielding so the next frame can test the other scale.
                yield return null;
            }
        }
    }
}
