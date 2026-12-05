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
    public sealed class MenuVisualThemeTests
    {
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject _root;
        Component _hud, _backdrop;
        Type _buttonType, _textType, _effectType, _glassType;
        object _events;
        readonly List<string> _dispatch = new List<string>();
        static readonly string[] Actions = { "Continue", "Configure", "Main menu" };

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static object Read(object target, string property) =>
            target.GetType().GetProperty(property, Members).GetValue(target);
        static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Members)
                .Single(m => m.Name == method && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p,i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v))
                .Invoke(target, args);

        Component Button(string caption) => _root.GetComponentsInChildren(_buttonType, false)
            .Single(b => b.GetComponentsInChildren(_textType, false).Any(t => (string)Read(t, "text") == caption));
        Component Effect(string caption) => Button(caption).GetComponent(_effectType);
        float Emphasis(Component effect) => (float)Read(effect, "Emphasis");
        void Advance(Component effect, float dt, bool immediate = false) => Call(effect, "Advance", dt, immediate);

        object Pointer()
        {
            var t = Resolve("UnityEngine.EventSystems.PointerEventData");
            object pointer = Activator.CreateInstance(t, _events);
            var button = t.GetProperty("button");
            button.SetValue(pointer, Enum.Parse(button.PropertyType, "Left"));
            return pointer;
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _dispatch.Clear();
            _root = new GameObject("Menu visual theme test");
            _hud = _root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(_hud, "Initialize", (Action<string>)(action => _dispatch.Add(action)));
            Call(_hud, "Show", "Menu visual test", "A readable description.", Actions);
            _buttonType = Resolve("UnityEngine.UI.Button");
            _textType = Resolve("UnityEngine.UI.Text");
            _effectType = Resolve("BeybladeCombat.MenuButtonVfx");
            _glassType = Resolve("BeybladeCombat.MenuButtonGlassGraphic");
            _backdrop = _root.GetComponentInChildren(Resolve("BeybladeCombat.MenuBackdropVfx"), true);
            _events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(_backdrop, Is.Not.Null);
            Assert.That(Read(_backdrop, "Ready"), Is.EqualTo(true));
            Assert.That(_events, Is.Not.Null);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root) Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DecorationKeepsActionsAndNativeFocusWhileAnimatingOnlyAccent()
        {
            Assert.That(_root.GetComponentsInChildren(_buttonType, false).Length, Is.EqualTo(Actions.Length));
            foreach (string action in Actions)
            {
                var button = Button(action);
                Assert.That(button.GetComponent(_effectType), Is.Not.Null);
                var graphic = button.GetComponentInChildren(_glassType, false);
                Assert.That(graphic, Is.Not.Null);
                Assert.That(Read(graphic, "raycastTarget"), Is.EqualTo(false));
                Assert.That(Read(graphic, "maskable"), Is.EqualTo(true));
                Assert.That(Call(button, "IsInteractable"), Is.EqualTo(true));
            }

            var first = Button(Actions[0]);
            var second = Button(Actions[1]);
            var effect = Effect(Actions[1]);
            var targetGraphic = Read(second, "targetGraphic");
            var originalTint = (Color)Read(targetGraphic, "color");
            var originalScale = second.transform.localScale;
            var originalRect = ((RectTransform)second.transform).rect;
            var originalNavigation = Read(second, "navigation");
            var pointer = Pointer();
            Call(_events, "SetSelectedGameObject", first.gameObject);
            Call(effect, "OnPointerExit", pointer);
            Advance(effect, 0f, true);
            float initial = Emphasis(effect);
            Call(effect, "OnPointerEnter", pointer);
            Advance(effect, .025f);
            Assert.That(Emphasis(effect), Is.GreaterThan(initial).And.LessThan(.60f), "Hover ramps rather than jumps");
            Advance(effect, .2f);
            Assert.That(Emphasis(effect), Is.EqualTo(.60f).Within(.001f));
            Call(effect, "OnPointerDown", pointer);
            Advance(effect, .2f);
            Assert.That(Emphasis(effect), Is.EqualTo(1f).Within(.001f));
            Call(effect, "OnPointerUp", pointer);
            Call(effect, "OnPointerExit", pointer);
            Advance(effect, .2f);
            Assert.That(Emphasis(effect), Is.EqualTo(initial).Within(.001f));
            Assert.That((Color)Read(targetGraphic, "color"), Is.EqualTo(originalTint), "Accent does not replace button palette");
            Assert.That(second.transform.localScale, Is.EqualTo(originalScale));
            Assert.That(((RectTransform)second.transform).rect, Is.EqualTo(originalRect));
            Assert.That(Read(second, "navigation"), Is.EqualTo(originalNavigation));
            Assert.That(_dispatch, Is.Empty, "Decorative hover and press cannot dispatch an action");

            Call(_hud, "SetMenuActionAvailability", Actions[1], false, "Unavailable for test");
            Call(effect, "OnPointerEnter", pointer);
            Advance(effect, .2f);
            Assert.That(Emphasis(effect), Is.Zero, "Disabled actions cannot display active emphasis");
            Call(effect, "OnPointerExit", pointer);
            Call(_hud, "SetMenuActionAvailability", Actions[1], true, "");
            Call(_events, "SetSelectedGameObject", first.gameObject);
            var axisType = Resolve("UnityEngine.EventSystems.AxisEventData");
            var axis = Activator.CreateInstance(axisType, _events);
            var moveDir = axisType.GetProperty("moveDir");
            moveDir.SetValue(axis, Enum.Parse(moveDir.PropertyType, "Down"));
            Call(first, "OnMove", axis);
            Assert.That(Read(_events, "currentSelectedGameObject"), Is.SameAs(second.gameObject));
            Advance(effect, .2f);
            Assert.That(Emphasis(effect), Is.EqualTo(.85f).Within(.001f));
            Call(second, "OnSubmit", Activator.CreateInstance(Resolve("UnityEngine.EventSystems.BaseEventData"), _events));
            Assert.That(_dispatch, Is.EqualTo(new[] { Actions[1] }), "One native keyboard submission, one unchanged action");
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ReducedMotionContrastAndArenaExposurePreserveTheBackdropContract()
        {
            var image = _backdrop.GetComponent(Resolve("UnityEngine.UI.Image"));
            var material = (Material)Read(image, "material");
            Assert.That(material.shader.name, Is.EqualTo("BeybladeCombat/UI/Menu Backdrop"));
            Assert.That(Read(_backdrop, "DecorationEnabled"), Is.EqualTo(true));
            Assert.That(Read(_backdrop, "MotionEnabled"), Is.EqualTo(true));
            var effect = Effect(Actions[1]);

            Call(_hud, "SetPresentationReducedMotion", true);
            Assert.That(Read(_backdrop, "MotionEnabled"), Is.EqualTo(false));
            Assert.That(Read(_backdrop, "DecorationEnabled"), Is.EqualTo(true));
            Assert.That(material.GetFloat("_Motion"), Is.Zero);
            Call(_events, "SetSelectedGameObject", Button(Actions[0]).gameObject);
            Call(effect, "OnPointerEnter", Pointer());
            Assert.That(Emphasis(effect), Is.EqualTo(.60f).Within(.001f), "Reduced motion uses immediate states");
            Call(effect, "OnPointerExit", Pointer());

            Call(_hud, "SetAccessibility", 1f, true);
            Assert.That(Read(_backdrop, "DecorationEnabled"), Is.EqualTo(false));
            Assert.That(material.GetFloat("_HighContrast"), Is.EqualTo(1f));
            Assert.That(Emphasis(effect), Is.Zero, "Unfocused high contrast has no decorative overlay");
            Call(_events, "SetSelectedGameObject", Button(Actions[1]).gameObject);
            Advance(effect, 0f);
            Assert.That(Emphasis(effect), Is.EqualTo(.85f).Within(.001f), "High contrast preserves a static visible focus");

            Call(_hud, "SetAccessibility", 1f, false);
            Call(_hud, "SetPresentationReducedMotion", false);
            Assert.That(Read(_backdrop, "MotionEnabled"), Is.EqualTo(true));
            Call(_hud, "SetMenuBackdropMotion", false);
            Assert.That(material.GetFloat("_Decorate"), Is.Zero);
            Assert.That(material.GetFloat("_Motion"), Is.Zero);
            // The effect remains on the original Image and cannot create a second
            // full-screen overlay that masks the arena during result inspection.
            ((Behaviour)image).enabled = false;
            Assert.That(((Behaviour)image).enabled, Is.False);
            Assert.That(_root.GetComponentsInChildren(_backdrop.GetType(), true).Length, Is.EqualTo(1));
            ((Behaviour)image).enabled = true;
            Call(_hud, "SetMenuBackdropMotion", true);
            Assert.That(material.GetFloat("_Decorate"), Is.EqualTo(1f));
            Assert.That(material.GetFloat("_Motion"), Is.EqualTo(1f));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
