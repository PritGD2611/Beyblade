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
    public sealed class HudArenaContextRuntimeTests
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
            root = new GameObject("HUD arena context test");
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
        private RectTransform Region(string name, bool includeInactive = false) =>
            root.GetComponentsInChildren<RectTransform>(includeInactive).Single(t => t.name == name);
        private void Submit(string label) => Call(Button(label), "OnSubmit",
            Activator.CreateInstance(Resolve("UnityEngine.EventSystems.BaseEventData"), events));
        private void Select(string label) => Call(events, "SetSelectedGameObject", Button(label).gameObject);
        private void AssertSelection(string label) =>
            Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button(label).gameObject));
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
            Assert.That(hits.Count, Is.GreaterThan(0), button.name);
            Assert.That(((GameObject)Read(hits[0], "gameObject")).transform.IsChildOf(button.transform), Is.True,
                "Button must not be clipped or obstructed: " + button.name);
        }

        [UnityTest]
        public IEnumerator ArenaInspectionRemovesDimmerAndPanelAndRestoresResultsWithoutDispatch()
        {
            var inspection = new List<bool>();
            string[] actions = { "Rematch", "Replay", "Match analytics", "Configure", "Main menu" };
            var snapshotType = Resolve("BeybladeCombat.MatchSnapshot");
            var frames = Array.CreateInstance(snapshotType, 2);
            object first = Activator.CreateInstance(snapshotType);
            object second = Activator.CreateInstance(snapshotType);
            snapshotType.GetField("Time").SetValue(second, 2f);
            frames.SetValue(first, 0);
            frames.SetValue(second, 1);
            var replayType = Resolve("BeybladeCombat.MatchReplay");
            object replay = replayType.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { frames.GetType() }, null).Invoke(new object[] { frames });
            foreach (float scale in new[] { 1f, 1.25f })
            {
                inspection.Clear();
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "VICTORY", string.Join("\n", Enumerable.Repeat("Recorded match results", 25)), actions);
                Call(hud, "ShowResultsGraph", replay);
                Call(hud, "EnableArenaInspection", (Action<bool>)(active => inspection.Add(active)));
                yield return null;
                yield return null;
                var graph = Region("Recorded RPM history", true);
                var scroll = Region("Scrollable content").GetComponent(Resolve("UnityEngine.UI.ScrollRect"));
                var position = scroll.GetType().GetProperty("verticalNormalizedPosition");
                position.SetValue(scroll, .37f);
                Select("Main menu");
                Move("Down", "Inspect arena");
                yield return null;
                float saved = (float)position.GetValue(scroll);
                AssertRaycast(Button("Inspect arena"));
                Submit("Inspect arena");
                Assert.That(inspection, Is.EqualTo(new[] { true }));
                Assert.That(Region("Menu panel", true).gameObject.activeInHierarchy, Is.False);
                var dimmer = Region("Menu screen").GetComponent(Resolve("UnityEngine.UI.Image"));
                Assert.That(((Behaviour)dimmer).enabled, Is.False);
                Assert.That(graph.gameObject.activeInHierarchy, Is.False);
                AssertSelection("Return to results view");
                // A newly activated Graphic receives its canvas render depth on the
                // next rendered frame. Test the first actual pointer opportunity,
                // not a synthetic second input before the canvas has rendered.
                yield return null;
                AssertRaycast(Button("Return to results view"));
                Submit("Return to results view");
                yield return null;
                Assert.That(inspection, Is.EqualTo(new[] { true, false }));
                Assert.That(((Behaviour)dimmer).enabled, Is.True);
                Assert.That(Region("Recorded RPM history", true), Is.SameAs(graph));
                Assert.That((float)position.GetValue(scroll), Is.EqualTo(saved).Within(.03f));
                AssertSelection("Inspect arena");
                foreach (string action in actions) AssertRaycast(Button(action));
                Assert.That(dispatched, Is.Empty, "Inspection is HUD-local");
                Submit("Inspect arena");
                Call(hud, "Show", "Main menu", "", new[] { "Play" });
                Assert.That(inspection, Is.EqualTo(new[] { true, false, true, false }));
                Assert.That(root.GetComponentsInChildren(buttonType, false).Length, Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator LabGroupShortcutsExposeControlsAndKeepDisabledReasonsAcrossRebuilds()
        {
            string[] actions = { "Run lab", "Inspect initial pose", "Cycle preset slot", "Save lab preset",
                "Load lab preset", "Reset lab inputs", "Cycle lab arena", "Cycle lab blade", "Cycle lab ratchet",
                "Cycle lab tip", "Cycle lab opponent", "Cycle rival ratchet", "Cycle rival tip",
                "Toggle lab spin", "Toggle rival spin", "Lab RPM +", "Lab RPM -", "Rival RPM +",
                "Rival RPM -", "Lab tilt +", "Lab tilt -", "Rival tilt +", "Rival tilt -",
                "Lab aim +", "Lab aim -", "Rival aim +", "Rival aim -", "Cycle lab quality",
                "Cycle rival quality", "Cycle lab spawns", "Main menu" };
            var texture = new Texture2D(16, 16);
            int revision = 0;
            void Rebuild(string restore)
            {
                Call(hud, "Show", "Simulation laboratory", "Revision " + revision + "\n" +
                    string.Join("\n", Enumerable.Repeat("Current launch parameters and part details.", 24)), actions);
                Call(hud, "ShowPreview", texture, "LAB TOP A");
                Call(hud, "PinPrimaryActions", 2);
                Call(hud, "SetMenuActionAvailability", "Load lab preset", false, "Save a preset in this slot first.");
                Call(hud, "SetMenuActionAvailability", "Lab RPM +", false, "Maximum reached.");
                Call(hud, "EnableLabNavigation");
                if (restore != null) Call(hud, "RestoreMenuActionFocus", restore);
            }
            Call(hud, "Initialize", (Action<string>)(action =>
            {
                dispatched.Add(action);
                if (action == "Lab RPM -") { revision++; Rebuild(action); }
            }));
            try
            {
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    Call(hud, "SetAccessibility", scale, scale > 1f);
                    Rebuild(null);
                    yield return null;
                    yield return null;
                    AssertRaycast(Button("Cycle preset slot"));
                    AssertRaycast(Button("Run lab"));
                    Move("Down", "Presets");
                    Submit("Presets");
                    yield return null;
                    AssertSelection("Cycle preset slot");
                    Assert.That(Call(Button("Load lab preset"), "IsInteractable"), Is.False);
                    Assert.That(Button("Load lab preset").GetComponentsInChildren(textType, false)
                        .Any(t => (string)Read(t, "text") == "Unavailable — Save a preset in this slot first."), Is.True);
                    Move("Up", "Presets");
                    Move("Right", "Loadouts");
                    Submit("Loadouts");
                    yield return null;
                    yield return null;
                    AssertSelection("Cycle lab arena");
                    AssertRaycast(Button("Cycle lab arena"));
                    AssertRaycast(Button("Cycle lab blade"));
                    Select("Launch inputs");
                    Submit("Launch inputs");
                    yield return null;
                    yield return null;
                    AssertSelection("Lab RPM -"); // skip disabled upper limit
                    AssertRaycast(Button("Lab RPM -"));
                    AssertRaycast(Button("Rival RPM +"));
                    for (int i = 0; i < 2; i++)
                    {
                        int before = revision, dispatchCount = dispatched.Count;
                        Submit("Lab RPM -");
                        yield return null;
                        yield return null;
                        Assert.That(revision, Is.EqualTo(before + 1));
                        Assert.That(dispatched.Count, Is.EqualTo(dispatchCount + 1));
                        Assert.That(dispatched.Last(), Is.EqualTo("Lab RPM -"));
                        AssertSelection("Lab RPM -");
                        AssertRaycast(Button("Lab RPM -"));
                        AssertRaycast(Button("Inspect initial pose"));
                        Assert.That(Call(Button("Lab RPM +"), "IsInteractable"), Is.False);
                    }
                    Select("Overview");
                    Submit("Overview");
                    yield return null;
                    AssertSelection("Overview");
                    var description = Region("Description");
                    var viewport = Region("Viewport");
                    Rect visible = viewport.rect;
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, description);
                    Assert.That(bounds.max.y, Is.GreaterThan(visible.yMin));
                    Assert.That(bounds.min.y, Is.LessThan(visible.yMax));
                    AssertRaycast(Button("Overview"));
                    Assert.That(root.GetComponentsInChildren(buttonType, false).Length, Is.EqualTo(actions.Length + 4),
                        "Local group shortcuts must not hide original QA/coordinator actions");
                    Call(hud, "Show", "Main menu", "", new[] { "Play" });
                    yield return null;
                }
            }
            finally { Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator EightReplayButtonsStayReachableInTwoRowsAtBothScales()
        {
            object state = Activator.CreateInstance(Resolve("BeybladeCombat.TopState"));
            string[] labels = { "Replay pause", "Replay restart", "Replay slower", "Replay faster",
                "Replay previous 5s", "Replay next 5s", "Replay inspection", "Return to results" };
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "ShowBattle", state, state, 5f, "REPLAY PAUSED\nRecorded sample\nRecorded contacts\nRecorded retention");
                Call(hud, "ShowBattleActions", (object)labels);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var dock = Region("Battle action dock");
                Assert.That(dock.rect.height, Is.GreaterThan(100f));
                var banner = Region("Match status");
                var bannerBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(dock, banner);
                Assert.That(bannerBounds.min.y, Is.GreaterThan(dock.rect.yMax));
                foreach (var caption in labels)
                {
                    var button = Button(caption);
                    var rect = (RectTransform)button.transform;
                    Assert.That(rect.rect.width, Is.GreaterThan(100f), caption);
                    Assert.That(rect.rect.height, Is.GreaterThan(40f), caption);
                    AssertRaycast(button);
                }
                // Each action is visited in logical order, including row transitions.
                foreach (var caption in labels)
                {
                    Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
                    Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
                    Assert.That(dispatched.Last(), Is.EqualTo(caption));
                }
                Call(hud, "Show", "Menu", "", new[] { "Play" });
            }
        }
    }
}
