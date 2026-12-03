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
    public sealed class IndexedLiveHudLayoutTests
    {
        const string Timing = "Match step 0.123 ms avg / 1.234 ms peak  |  12.3 us/substep (123456 ticks)\n" +
            "12345 frames | 59.9 FPS | mean 16.69 ms | p95 19.12 ms";
        const string Controls = "Left Arrow/Right Arrow/Up Arrow/Down Arrow steer • steering spends spin energy";
        static readonly string[] Actions = { "Toggle telemetry", "Toggle follow camera", "Main menu" };
        GameObject root;
        Component hud;
        int testWidth, testHeight;
#if UNITY_EDITOR
        const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        object view, group, customSize;
        PropertyInfo selectedSize;
        int previousIndex, customTotalIndex = -1;
        bool selectionCaptured;
#endif
        readonly List<string> dispatched = new List<string>();
        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null ||
                        p.ParameterType.IsInstanceOfType(args[i])).All(x => x)).Invoke(target, args);
        static object Property(object target, string name) => target.GetType().GetProperty(name).GetValue(target);
        static T Field<T>(object value, string name) => (T)value.GetType().GetField(name).GetValue(value);
        static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var lo = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            var hi = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
        RectTransform Panel(string name) => root.GetComponentsInChildren<RectTransform>(false)
            .Single(t => t.name == name);
        Component Text(string name) => root.GetComponentsInChildren(Resolve("UnityEngine.UI.Text"), false)
            .Single(t => t.name == name);
        Component StatusText() => Panel("Match status").Find("Text").GetComponent(Resolve("UnityEngine.UI.Text"));
        Component Button(string caption) => root.GetComponentsInChildren(Resolve("UnityEngine.UI.Button"), false)
            .Single(b => b.GetComponentsInChildren(Resolve("UnityEngine.UI.Text"), false)
                .Any(t => (string)Property(t, "text") == caption));

        static void HitTarget(Component button)
        {
            var events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
            var pointer = Activator.CreateInstance(Resolve("UnityEngine.EventSystems.PointerEventData"), events);
            var rect = (RectTransform)button.transform;
            var position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            pointer.GetType().GetProperty("position").SetValue(pointer, position);
            var graphic = (Component)Property(button, "targetGraphic");
            string diagnostic = button.name + " bounds=" + Bounds(rect) + " pointer=" + position +
                " screen=" + Screen.width + "x" + Screen.height +
                " depth=" + Property(graphic, "depth") + " raycastTarget=" + Property(graphic, "raycastTarget") +
                " cull=" + graphic.GetComponent<CanvasRenderer>().cull;
            var hits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Resolve("UnityEngine.EventSystems.RaycastResult")));
            Call(events, "RaycastAll", pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), diagnostic);
            Assert.That(((GameObject)Property(hits[0], "gameObject")).transform.IsChildOf(button.transform),
                Is.True, "Action hit area must not be blocked by the compact HUD.");
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            dispatched.Clear();
            root = null;
            hud = null;
#if UNITY_EDITOR
            view = group = customSize = null;
            selectedSize = null;
            customTotalIndex = -1;
            selectionCaptured = false;
            if (!Application.isBatchMode)
            {
                // Same fixed-resolution GameView API as DisplayVirtualLayoutTests.
                // Free Aspect depends on the user's Editor docking and may be
                // smaller than any supported gameplay resolution.
                SetGameViewSize(800, 600);
                testWidth = 800;
                testHeight = 600;
                float deadline = Time.realtimeSinceStartup + 10f;
                while ((Screen.width != testWidth || Screen.height != testHeight) &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                AssertActualSize();
            }
            else
#endif
            {
                // Batch/player fixtures cannot rely on GUI GameView APIs.
                // Fail closed below the tested minimum dimensions, instead of
                // silently accepting a sub-minimum readability observation.
                testWidth = Screen.width;
                testHeight = Screen.height;
                Assert.That((testWidth >= 800 && testHeight >= 600) ||
                    (testWidth >= 1024 && testHeight >= 576), Is.True,
                    "Actual non-graphical test dimensions " + testWidth + "x" + testHeight +
                    " must meet the supported 800x600 or 1024x576 minimums");
            }
            Debug.Log("Indexed live HUD fixture actual " + testWidth + "x" + testHeight +
                " batch=" + Application.isBatchMode);
            root = new GameObject("Indexed live HUD layout test");
            hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(hud, "Initialize", (Action<string>)(a => dispatched.Add(a)));
            yield return null;
            AssertActualSize();
        }

        void AssertActualSize()
        {
            Assert.That(Screen.width, Is.EqualTo(testWidth), "Actual HUD fixture Screen.width");
            Assert.That(Screen.height, Is.EqualTo(testHeight), "Actual HUD fixture Screen.height");
        }

#if UNITY_EDITOR
        void SetGameViewSize(int width, int height)
        {
            var sizesType = Resolve("UnityEditor.GameViewSizes");
            var sizeType = Resolve("UnityEditor.GameViewSize");
            var groupType = Resolve("UnityEditor.GameViewSizeGroupType");
            var sizeKind = Resolve("UnityEditor.GameViewSizeType");
            var gameView = Resolve("UnityEditor.GameView");
            var editorWindow = Resolve("UnityEditor.EditorWindow");
            var getWindow = editorWindow.GetMethod("GetWindow", new[] { typeof(Type) });
            Assert.That(getWindow, Is.Not.Null);
            view = getWindow.Invoke(null, new object[] { gameView });
            selectedSize = gameView.GetProperty("selectedSizeIndex", Instance);
            Assert.That(selectedSize, Is.Not.Null);
            previousIndex = (int)selectedSize.GetValue(view);
            selectionCaptured = true;
            var sizes = sizesType.GetProperty("instance", Static).GetValue(null);
            var currentGroup = sizesType.GetProperty("currentGroupType", Instance);
            object platformGroup = currentGroup != null ? currentGroup.GetValue(sizes) :
                Enum.Parse(groupType, "Standalone");
            group = sizesType.GetMethod("GetGroup", Instance).Invoke(sizes, new[] { platformGroup });
            customSize = Activator.CreateInstance(sizeType, Instance, null,
                new[] { Enum.Parse(sizeKind, "FixedResolution"), (object)width, height,
                    "BCS Indexed HUD QA " + Guid.NewGuid().ToString("N") }, null);
            int builtin = (int)group.GetType().GetMethod("GetBuiltinCount", Instance).Invoke(group, null);
            int customIndex = (int)group.GetType().GetMethod("GetCustomCount", Instance).Invoke(group, null);
            group.GetType().GetMethod("AddCustomSize", Instance).Invoke(group, new[] { customSize });
            customTotalIndex = builtin + customIndex;
            selectedSize.SetValue(view, customTotalIndex);
            editorWindow.GetMethod("Focus", Type.EmptyTypes).Invoke(view, null);
        }
#endif

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            try
            {
                if (root) Object.Destroy(root);
                yield return null;
            }
            finally
            {
#if UNITY_EDITOR
                try
                {
                    if (selectionCaptured) selectedSize.SetValue(view, previousIndex);
                }
                finally
                {
                    // Unity 6000.3 expects a combined built-in/custom index.
                    // Verify ownership before deleting the temporary size.
                    if (group != null && customTotalIndex >= 0)
                    {
                        var type = group.GetType();
                        int count = (int)type.GetMethod("GetTotalCount", Instance).Invoke(group, null);
                        Assert.That(customTotalIndex, Is.LessThan(count));
                        var owned = type.GetMethod("GetGameViewSize", Instance).Invoke(group, new object[] { customTotalIndex });
                        Assert.That(owned, Is.SameAs(customSize), "Remove only fixture-owned GameView size");
                        type.GetMethod("RemoveCustomSize", Instance).Invoke(group, new object[] { customTotalIndex });
                        Assert.That((int)type.GetMethod("GetTotalCount", Instance).Invoke(group, null), Is.EqualTo(count - 1));
                        Assert.That(selectedSize.GetValue(view), Is.EqualTo(previousIndex), "Restore previous GameView selection");
                    }
                }
#endif
            }
        }

        void Present(int count, bool telemetry)
        {
            AssertActualSize();
            Type stateType = Resolve("BeybladeCombat.TopState");
            var states = Array.CreateInstance(stateType, count);
            for (int i = 0; i < count; i++)
            {
                var state = Activator.CreateInstance(stateType);
                stateType.GetField("Rpm").SetValue(state, 5000f + 100f * i);
                stateType.GetField("Stability").SetValue(state, .85f);
                stateType.GetField("BurstStress").SetValue(state, .15f);
                stateType.GetField("TimeAlive").SetValue(state, 12f);
                stateType.GetField("RpmDecayPerSecond").SetValue(state, 123f);
                stateType.GetField("LastHitImpulse").SetValue(state, .123f);
                states.SetValue(state, i);
            }
            var names = Enumerable.Range(1, count).Select(i => "Competitor " + i).ToArray();
            Call(hud, "ShowBattle", states, new bool[count], names, 0, 12f,
                telemetry ? Timing : "LIVE  •  F3 telemetry  •  ESC menu", telemetry);
            Call(hud, "ShowTacticalFeedback", new Vector2(1, -1), .125f, Controls);
            Call(hud, "ShowBattleActions", (object)Actions);
        }

        bool Playfield(out Rect rect)
        {
            object[] args = { default(Rect) };
            bool result = (bool)hud.GetType().GetMethod("TryGetIndexedLivePlayfield").Invoke(hud, args);
            rect = (Rect)args[0];
            return result;
        }

        static void Readable(Component text)
        {
            object measurement = Resolve("BeybladeCombat.OfflineRegression")
                .GetMethod("MeasureLayoutText", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { text });
            string diagnostic = Field<string>(measurement, "Diagnostic");
            Assert.That(Field<bool>(measurement, "Overflow"), Is.False, text.name + ": " + diagnostic);
            Assert.That(Field<float>(measurement, "PhysicalFont"), Is.GreaterThanOrEqualTo(10f), text.name + ": " + diagnostic);
        }

        [UnityTest]
        public IEnumerator IndexedLiveBandsLeaveARealCentralLaneAtBothHudScales()
        {
            yield return null;
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, true);
                foreach (int count in new[] { 2, 4, 8 })
                {
                    Call(hud, "SetIndexedLiveLayout", true);
                    Present(count, true);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(Playfield(out Rect telemetryLane), Is.True);
                    Rect safe = Bounds(Panel("Battle screen"));
                    Assert.That(telemetryLane.width, Is.GreaterThan(safe.width * .40f));
                    Assert.That(telemetryLane.height, Is.GreaterThan(safe.height * .35f));
                    Assert.That(safe.Contains(telemetryLane.min) && safe.Contains(telemetryLane.max - Vector2.one), Is.True);
                    Rect tactical = Bounds(Panel("Tactical feedback"));
                    Rect status = Bounds(Panel("Match status"));
                    Assert.That(tactical.width, Is.GreaterThan(safe.width * .9f));
                    Assert.That(tactical.Overlaps(status), Is.False);
                    foreach (string name in new[] { "Match clock", "Remaining status panel", "Match status",
                        "Tactical feedback", "Battle action dock", "Live keyboard navigation" })
                        Assert.That(Bounds(Panel(name)).Overlaps(telemetryLane), Is.False, name);
                    var roster = Panel("Competitor roster");
                    for (int i = 0; i < count; i++)
                    {
                        Rect card = Bounds((RectTransform)roster.Find("Competitor " + (i + 1)));
                        Assert.That(card.Overlaps(telemetryLane) || card.Overlaps(tactical) || card.Overlaps(status),
                            Is.False, "Card " + i);
                    }
                    Assert.That(Property(StatusText(), "text"), Is.EqualTo(Timing));
                    Assert.That(Property(Text("Steering direction"), "text"), Is.EqualTo("STEERING / DOWN RIGHT"));
                    Assert.That((string)Property(Text("Steering energy"), "text"), Does.Contain("0.125 J").Or.Contain("0,125 J"));
                    Assert.That(Property(Text("Steering controls"), "text"), Is.EqualTo(Controls));
                    Readable(StatusText());
                    Readable(Text("Steering direction"));
                    Readable(Text("Steering energy"));
                    Readable(Text("Steering controls"));
                    foreach (string name in new[] { "Match status", "Tactical feedback" })
                    {
                        var image = Panel(name).GetComponent(Resolve("UnityEngine.UI.Image"));
                        Assert.That(((Color)Property(image, "color")).a, Is.EqualTo(1f));
                        Assert.That(Property(image, "raycastTarget"), Is.False);
                    }
                    Present(count, false);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(Playfield(out Rect normalLane), Is.True);
                    Assert.That(normalLane.height, Is.GreaterThan(telemetryLane.height),
                        "One-line status should recover space after telemetry is disabled");
                    Call(hud, "ClearTacticalFeedback");
                    Canvas.ForceUpdateCanvases();
                    Assert.That(Playfield(out Rect noTacticalLane), Is.True);
                    Assert.That(noTacticalLane.height, Is.GreaterThan(normalLane.height));
                }
            }
        }

        [UnityTest]
        public IEnumerator LiveActionDispatchAndPhaseCleanupRetainTheExistingContract()
        {
            yield return null;
            Call(hud, "SetAccessibility", 1.25f, true);
            Call(hud, "SetIndexedLiveLayout", true);
            Present(4, true);
            // Newly created live buttons have no canvas depth until a render
            // cycle processes them (GraphicRaycaster skips depth == -1).
            // Match the settled-frame setup of other HUD pointer fixtures,
            // and refresh tactical data as the real coordinator does.
            yield return null;
            Present(4, true);
            yield return null;
            Present(4, true);
            Canvas.ForceUpdateCanvases();
            Assert.That(Playfield(out _), Is.True);
            foreach (string action in Actions) HitTarget(Button(action));
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
            Assert.That(dispatched, Is.EqualTo(new[] { "Toggle telemetry" }));
            Assert.That(Call(hud, "MoveLiveActionFocus", 1), Is.True);
            Assert.That(Call(hud, "ActivateFocusedLiveAction"), Is.True);
            Assert.That(dispatched.Last(), Is.EqualTo("Toggle follow camera"));

            Call(hud, "SetIndexedLiveLayout", false);
            Canvas.ForceUpdateCanvases();
            Assert.That(Playfield(out Rect cleared), Is.False);
            Assert.That(cleared, Is.EqualTo(default(Rect)));
            Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Tactical feedback"), Is.False);
            Assert.That(Bounds(Panel("Match status")).width,
                Is.LessThan(Bounds(Panel("Battle screen")).width * .5f));

            Call(hud, "SetIndexedLiveLayout", true);
            Present(4, false);
            Call(hud, "Show", "Menu", "", new string[] { "Main menu" });
            Assert.That(Playfield(out _), Is.False);
            Present(4, false);
            Assert.That(Playfield(out _), Is.False, "Indexed replay/default fixture must not inherit the live opt-in.");
        }
    }
}
