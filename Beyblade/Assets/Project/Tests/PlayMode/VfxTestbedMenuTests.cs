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
    public sealed class VfxTestbedMenuTests
    {
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags StaticMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        static readonly string[] Expected =
        {
            "Return to VFX quality", "Light impact", "Medium impact", "Heavy impact", "Wall hit", "Sparks",
            "Special Move: Astral Wings", "Special Move: Fire Phoenix", "Special Move: Storm Dragon",
            "Burst", "KO", "Victory", "Toggle quality tier", "Toggle post FX", "Toggle camera mode"
        };

        GameObject _root;
        Component _hud;
        Type _buttonType, _textType;
        readonly List<string> _dispatch = new List<string>();

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static object Read(object target, string property) =>
            target.GetType().GetProperty(property, Members).GetValue(target);
        static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Members)
                .Single(m => m.Name == method && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v))
                .Invoke(target, args);

        Component[] Buttons() => _root.GetComponentsInChildren(_buttonType, false);
        Component Button(string caption) => Buttons().Single(b =>
            b.GetComponentsInChildren(_textType, false).Any(t => (string)Read(t, "text") == caption));

        [Test]
        public void ReleaseAccessRequiresExactOptInAndActionsAreComplete()
        {
            var game = Resolve("BeybladeCombat.CombatGame");
            var gate = game.GetMethod("VfxTestbedAllowed", StaticMembers);
            bool Allowed(bool editor, bool development, params string[] args) =>
                (bool)gate.Invoke(null, new object[] { editor, development, args });

            Assert.That(Allowed(false, false, "Beyblade.exe"), Is.False);
            Assert.That(Allowed(false, false, "Beyblade.exe", "-not-vfxTestbed"), Is.False);
            Assert.That(Allowed(false, false, "Beyblade.exe", "-vfxTestbed=false"), Is.False);
            Assert.That(Allowed(false, false, "Beyblade.exe", "-vfxTestbed"), Is.True);
            Assert.That(Allowed(true, false), Is.True);
            Assert.That(Allowed(false, true), Is.True);
            CollectionAssert.AreEqual(Expected, (string[])game.GetField("VfxTestbedActions", StaticMembers).GetValue(null));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root) Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealHudSplitRetainsEveryActionAndRestoresGenericLayout()
        {
            _dispatch.Clear();
            _root = new GameObject("Testbed HUD contract");
            _hud = _root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            _buttonType = Resolve("UnityEngine.UI.Button");
            _textType = Resolve("UnityEngine.UI.Text");
            Call(_hud, "Initialize", (Action<string>)(action => _dispatch.Add(action)));
            Call(_hud, "Show", "VFX testbed", "DEVELOPER PREVIEW — NO MATCH OR REWARDS", Expected);
            // Establish the same measured canvas dimensions used by the ordinary
            // resize-aware menu restoration, rather than sampling its pre-layout anchors.
            yield return null;
            Canvas.ForceUpdateCanvases();
            Call(_hud, "RestoreMenuShell");
            var shell = _root.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == "Menu panel");
            var menu = _root.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == "Menu screen");
            var backdrop = menu.GetComponent(Resolve("UnityEngine.UI.Image"));
            var originalMin = shell.anchorMin;
            var originalMax = shell.anchorMax;
            var originalColor = (Color)Read(backdrop, "color");

            Call(_hud, "SetVfxTestbedLayout", true);
            Call(_hud, "PinPrimaryActions", 1);
            Canvas.ForceUpdateCanvases();
            // The original side split remains the landscape contract. A tall
            // safe area stacks controls below the arena; measure the actual
            // safe parent rather than assuming a particular Editor Game View.
            var safe = (RectTransform)shell.parent;
            Assert.That(safe.rect.width, Is.GreaterThan(0f));
            Assert.That(safe.rect.height, Is.GreaterThan(0f));
            bool stacked = safe.rect.width / safe.rect.height < 1.25f;
            Rect expectedPanel = stacked ? Rect.MinMaxRect(.025f,.025f,.975f,.515f)
                : Rect.MinMaxRect(.625f,.025f,.995f,.975f);
            Rect arenaPane = stacked ? new Rect(0,.54f,1,.46f) : new Rect(0,0,.62f,1);
            Assert.That(shell.anchorMin.x, Is.EqualTo(expectedPanel.xMin).Within(.0001f));
            Assert.That(shell.anchorMax.x, Is.EqualTo(expectedPanel.xMax).Within(.0001f));
            Assert.That(shell.anchorMin.y, Is.EqualTo(expectedPanel.yMin).Within(.0001f));
            Assert.That(shell.anchorMax.y, Is.EqualTo(expectedPanel.yMax).Within(.0001f));
            var corners = new Vector3[4];
            shell.GetWorldCorners(corners);
            var min = safe.InverseTransformPoint(corners[0]);
            var max = safe.InverseTransformPoint(corners[2]);
            Rect actualPane = Rect.MinMaxRect((min.x-safe.rect.xMin)/safe.rect.width,
                (min.y-safe.rect.yMin)/safe.rect.height,(max.x-safe.rect.xMin)/safe.rect.width,
                (max.y-safe.rect.yMin)/safe.rect.height);
            Assert.That(actualPane.xMin, Is.EqualTo(expectedPanel.xMin).Within(.0001f));
            Assert.That(actualPane.xMax, Is.EqualTo(expectedPanel.xMax).Within(.0001f));
            Assert.That(actualPane.yMin, Is.EqualTo(expectedPanel.yMin).Within(.0001f));
            Assert.That(actualPane.yMax, Is.EqualTo(expectedPanel.yMax).Within(.0001f));
            Assert.IsFalse(actualPane.Overlaps(arenaPane), "Controls must not cover the arena pane.");
            Assert.That((Color)Read(backdrop, "color"), Is.EqualTo(Color.clear));
            Assert.That(Buttons().Length, Is.EqualTo(Expected.Length));

            var originals = Expected.ToDictionary(a => a, Button);
            var events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
            Call(_hud, "RestoreMenuActionFocus", "Light impact");
            Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Light impact").gameObject));

            var reached = new HashSet<Component>();
            var pending = new Queue<Component>();
            pending.Enqueue(Button("Light impact"));
            while (pending.Count > 0)
            {
                var button = pending.Dequeue();
                if (!reached.Add(button)) continue;
                var navigation = Read(button, "navigation");
                foreach (var direction in new[] { "selectOnUp", "selectOnDown", "selectOnLeft", "selectOnRight" })
                    if (Read(navigation, direction) is Component next && !reached.Contains(next)) pending.Enqueue(next);
            }
            Assert.That(reached.Count, Is.EqualTo(Expected.Length), "All controls including pinned return are keyboard reachable");

            Call(_hud, "SetVfxTestbedBody", "Heavy impact sample: 0.140 N·s");
            foreach (var action in Expected)
            {
                Assert.That(Button(action), Is.SameAs(originals[action]));
                Assert.That(Call(Button(action), "IsInteractable"), Is.True);
            }
            Assert.That(Read(events, "currentSelectedGameObject"), Is.SameAs(Button("Light impact").gameObject));
            var dataType = Resolve("UnityEngine.EventSystems.BaseEventData");
            Call(Button("Light impact"), "OnSubmit", Activator.CreateInstance(dataType, events));
            Assert.That(_dispatch, Is.EqualTo(new[] { "Light impact" }));
            Call(_hud, "SetVfxTestbedLayout", false);
            Assert.That(shell.anchorMin, Is.EqualTo(originalMin));
            Assert.That(shell.anchorMax, Is.EqualTo(originalMax));
            Assert.That((Color)Read(backdrop, "color"), Is.EqualTo(originalColor));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
