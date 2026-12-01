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
    public sealed class NinthPassHomeHudTests
    {
        private GameObject root;
        private Component hud;
        private Type buttonType, textType;
        private object events;
        private readonly List<string> dispatched = new List<string>();
        private static readonly string[] Actions = { "Play", "Practice", "Simulation lab", "Career",
            "Multiplayer", "Configure", "Shop", "Inventory", "Statistics", "Replays", "Settings", "Exit" };

        private static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        private static object Read(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x))
                .Invoke(obj, args);

        [SetUp]
        public void Setup()
        {
            dispatched.Clear();
            root = new GameObject("Home showcase HUD test");
            hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(hud, "Initialize", (Action<string>)(action => dispatched.Add(action)));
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

        private Component[] Buttons() => root.GetComponentsInChildren(buttonType, false);
        private Component Button(string caption) => Buttons().Single(b => b.GetComponentsInChildren(textType, false)
            .Any(t => (string)Read(t, "text") == caption));
        private RectTransform Region(string name) => root.GetComponentsInChildren<RectTransform>(false)
            .Single(t => t.name == name);
        private void Submit(Component button) => Call(button, "OnSubmit",
            Activator.CreateInstance(Resolve("UnityEngine.EventSystems.BaseEventData"), events));
        private void Raycast(Component button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            object pointer = Activator.CreateInstance(Resolve("UnityEngine.EventSystems.PointerEventData"), events);
            pointer.GetType().GetProperty("position").SetValue(pointer,
                RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
            var results = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(
                Resolve("UnityEngine.EventSystems.RaycastResult")));
            Call(events, "RaycastAll", pointer, results);
            Assert.That(results.Count, Is.GreaterThan(0), button.name);
            Assert.That(((GameObject)Read(results[0], "gameObject")).transform.IsChildOf(button.transform), Is.True);
        }

        [UnityTest]
        public IEnumerator LiveHomePreservesExactActionsAndNavigableRaycastableControlsAtBothScales()
        {
            var texture = new Texture2D(32, 24);
            const string profile = "LEVEL 4 • 125 SUPI\n3 wins / 2 losses • 300 XP";
            const string garage = "Original blade\nCore / Rush\nRight spin • 42 g\nAttack 1.25 • Defense 0.90\nStamina 1.10 • Balance 1.05\n3/17 parts owned";
            try
            {
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    Call(hud, "SetAccessibility", scale, scale > 1f);
                    Call(hud, "Show", "BEYBLADE / COMBAT SIMULATOR", "Real profile status", Actions);
                    var originals = Actions.ToDictionary(a => a, Button);
                    Call(hud, "ShowHomeShowcase", texture, "Original blade", profile, garage);
                    yield return null;
                    yield return null;
                    Assert.That(Buttons().Length, Is.EqualTo(Actions.Length));
                    var raw = Region("Home live preview texture").GetComponent(Resolve("UnityEngine.UI.RawImage"));
                    Assert.That(Read(raw, "texture"), Is.SameAs(texture));
                    Assert.That(Region("Home live preview texture").rect.width, Is.GreaterThan(180f));
                    Assert.That((string)Read(Region("Profile values").GetComponent(textType), "text"), Is.EqualTo(profile));
                    Assert.That((string)Read(Region("Garage values").GetComponent(textType), "text"), Is.EqualTo(garage));
                    foreach (string action in Actions)
                    {
                        var button = Button(action);
                        Assert.That(button, Is.SameAs(originals[action]), action);
                        var rect = ((RectTransform)button.transform).rect;
                        Assert.That(rect.width, Is.GreaterThan(75f), action);
                        Assert.That(rect.height, Is.GreaterThan(35f), action);
                        Raycast(button);
                    }
                    var play = Button("Play");
                    Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(play.gameObject));
                    Color background = (Color)Read(Read(play, "targetGraphic"), "color");
                    Assert.That(background.r, Is.GreaterThan(.8f));
                    Assert.That(background.r, Is.GreaterThan(background.b + .3f));
                    var mode = Activator.CreateInstance(Resolve("UnityEngine.EventSystems.AxisEventData"), events);
                    var dir = mode.GetType().GetProperty("moveDir");
                    dir.SetValue(mode, Enum.Parse(dir.PropertyType, "Down"));
                    Call(play, "OnMove", mode);
                    Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Practice").gameObject));
                    // Every button is reachable from the initial focus through its native explicit links.
                    var seen = new HashSet<Component>();
                    var todo = new Queue<Component>();
                    todo.Enqueue(play);
                    while (todo.Count > 0)
                    {
                        var button = todo.Dequeue();
                        if (!seen.Add(button)) continue;
                        var nav = Read(button, "navigation");
                        foreach (string direction in new[] { "selectOnUp", "selectOnDown", "selectOnLeft", "selectOnRight" })
                            if (Read(nav, direction) is Component next && !seen.Contains(next)) todo.Enqueue(next);
                    }
                    Assert.That(seen.Count, Is.EqualTo(Actions.Length), "All home actions reachable by keyboard/gamepad");
                    foreach (var action in Actions)
                    {
                        int count = dispatched.Count;
                        Submit(Button(action));
                        Assert.That(dispatched.Count, Is.EqualTo(count + 1));
                        Assert.That(dispatched.Last(), Is.EqualTo(action));
                    }
                    Call(hud, "Show", "Settings", "Original settings body", new[] { "Main menu" });
                    yield return null;
                    Assert.That(Buttons().Length, Is.EqualTo(1));
                    Assert.That(root.GetComponentsInChildren(Resolve("UnityEngine.UI.RawImage"), false).Length, Is.Zero);
                    Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "Home showcase"), Is.False);
                    Raycast(Button("Main menu"));
                    Assert.That(texture, Is.Not.Null, "Caller-owned preview not destroyed");
                }
            }
            finally { Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator ShopPricesAndFirstInspectionAreVisibleWithPinnedReturnAtBothScales()
        {
            var names = Enumerable.Range(1, 15).Select(i => "Catalog item " + i).ToArray();
            var actions = names.Select(n => "Inspect: " + n)
                .Concat(new[] { "Inventory", "Main menu" }).ToArray();
            string body = "Balance: 100 SUPI (gameplay only)\nPurchase recorded.\n" +
                string.Join("\n", names.Select((name, i) => name + " — " + (120 + i * 10) + " SUPI"));
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "SUPI exchange", body, actions);
                yield return null;
                yield return null;
                Assert.That(Buttons().Length, Is.EqualTo(actions.Length));
                Assert.That(hud.GetType().GetField("currentBody", BindingFlags.NonPublic | BindingFlags.Instance)
                    .GetValue(hud), Is.EqualTo(body));
                var first = Button(actions[0]);
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(first.gameObject));
                Assert.That(first.GetComponentsInChildren(textType, false)
                    .Any(t => (string)Read(t, "text") == "120 SUPI"), Is.True);
                Raycast(first);
                Raycast(Button("Inventory"));
                Raycast(Button("Main menu"));
                Call(hud, "RestoreMenuActionFocus", actions[names.Length - 1]);
                yield return null;
                yield return null;
                var last = Button(actions[names.Length - 1]);
                Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(last.gameObject));
                Raycast(last);
                Raycast(Button("Main menu"));
                int before = dispatched.Count;
                Submit(last);
                Assert.That(dispatched.Count, Is.EqualTo(before + 1));
                Assert.That(dispatched.Last(), Is.EqualTo(actions[names.Length - 1]));
                Call(hud, "Show", "Career circuit", "Current level", new[] { "Start career match", "Main menu" });
                yield return null;
                Assert.That(Buttons().Length, Is.EqualTo(2));
                Assert.That(root.GetComponentsInChildren<RectTransform>(false)
                    .Any(t => t.name == "Actual shop price"), Is.False);
                Raycast(Button("Start career match"));
            }
        }
    }
}
