using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class ImpactHudFeedbackTests
    {
        GameObject _root;
        Component _feedback;
        static Type Resolve(string name)=>AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>a.GetType(name,false)).First(t=>t!=null);
        object Call(string method,params object[] args)=>_feedback.GetType().GetMethod(method).Invoke(_feedback,args);
        T Property<T>(string name)=>(T)_feedback.GetType().GetProperty(name).GetValue(_feedback);
        bool Active=>Property<bool>("Active");
        string Label=>Property<string>("Label");
        void Observe(float impulse,bool wall=false,int slot=0)=>Call("Observe",impulse,wall,slot);
        void Tick(float dt,bool reduced=false,bool contrast=false)=>Call("Tick",dt,reduced,contrast);
        RectTransform Rect(string name)=>_root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name==name);
        Color GraphicColor(string name)
        {
            var type=Resolve("UnityEngine.UI.Graphic");var graphic=Rect(name).GetComponent(type);
            return (Color)type.GetProperty("color").GetValue(graphic);
        }
        [UnitySetUp]
        public IEnumerator Setup()
        {
            _root=new GameObject("Impact HUD test");_feedback=_root.AddComponent(Resolve("BeybladeCombat.Vfx.ImpactHudFeedback"));
            Call("Initialize");yield return null;
        }
        [UnityTearDown]
        public IEnumerator Teardown(){if(_root)Object.Destroy(_root);yield return null;}

        [UnityTest]
        public IEnumerator ActualContactTiers_UseBoundedSingleTagAndEdgePulse()
        {
            float timeScale=Time.timeScale;
            Assert.That(Resources.Load("Vfx/ImpactHudFeedbackProfile",Resolve("BeybladeCombat.Vfx.ImpactHudFeedbackProfile")),Is.Not.Null);
            Observe(float.NaN);Observe(float.PositiveInfinity);Observe(-1);Observe(.02499f);Observe(.14f,false,-1);
            Assert.That(Active,Is.False);
            Observe(.025f,true,0);Assert.That(Label,Is.EqualTo("IMPACT"));
            Assert.That(Property<int>("ActiveSlot"),Is.Zero);
            Assert.That(GraphicColor("Left edge core").a,Is.EqualTo(.16f).Within(.001f));
            Assert.That(GraphicColor("Right edge core").a,Is.Zero);
            Tick(.10f);float faded=GraphicColor("Left edge core").a;
            Assert.That(faded,Is.GreaterThan(0).And.LessThan(.16f));
            Observe(.075f,false,1);Assert.That(Label,Is.EqualTo("CRITICAL"));
            Assert.That(Property<int>("ActiveSlot"),Is.Zero,"Upgrade does not relocate or rearm the existing feedback");
            Assert.That(GraphicColor("Left edge core").a,Is.EqualTo(faded));
            Tick(.10f);Assert.That(GraphicColor("Left edge core").a,Is.Zero);
            for(int i=0;i<100;i++)Observe(.14f,false,1);
            Tick(.49f);Assert.That(Active,Is.False,"Repeated hits cannot extend a tag indefinitely");
            Observe(.14f);Assert.That(Active,Is.False,"Cooldown outlasts the visible label");
            Tick(.12f);Observe(.075f,false,1);
            Assert.That(Label,Is.EqualTo("CRITICAL"));Assert.That(Property<int>("ActiveSlot"),Is.EqualTo(1));
            Assert.That(GraphicColor("Left edge core").a,Is.EqualTo(.28f).Within(.001f));
            Assert.That(GraphicColor("Right edge core").a,Is.EqualTo(.28f).Within(.001f));
            Assert.That(Rect("Impact tag").anchorMin.x,Is.GreaterThan(.8f));
            Assert.That(Time.timeScale,Is.EqualTo(timeScale));
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SettingsAndLifecycle_ClearAndReuseNoninteractiveSafeRegions()
        {
            var canvas=_root.GetComponentInChildren<Canvas>(true);
            Assert.That(canvas.renderMode,Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            foreach(var g in _root.GetComponentsInChildren<CanvasGroup>(true))
            {Assert.That(g.interactable,Is.False);Assert.That(g.blocksRaycasts,Is.False);}
            Assert.That(_root.GetComponentsInChildren(Resolve("UnityEngine.UI.GraphicRaycaster"),true),Is.Empty);
            Type graphic=Resolve("UnityEngine.UI.Graphic");
            foreach(var g in _root.GetComponentsInChildren(graphic,true))
                Assert.That((bool)graphic.GetProperty("raycastTarget").GetValue(g),Is.False);
            int count=_root.GetComponentsInChildren<RectTransform>(true).Length;
            Call("Initialize");Observe(.14f,true,1);Tick(0,false,true);
            Assert.That(GraphicColor("Impact label"),Is.EqualTo(Color.white));
            Assert.That(GraphicColor("Tag backing"),Is.EqualTo(Color.black));
            Assert.That(GraphicColor("Right edge core").a,Is.LessThanOrEqualTo(.16f));
            foreach(string name in new[]{"Left edge core","Left edge feather","Right edge core","Right edge feather","Impact tag"})
            {
                var r=Rect(name);
                Assert.That(r.anchorMin.y,Is.GreaterThan(.43f));Assert.That(r.anchorMax.y,Is.LessThan(.69f));
                Assert.That(r.anchorMax.x-r.anchorMin.x,Is.LessThan(.16f));
            }
            Tick(0,true);Assert.That(Active,Is.False);Observe(.14f);Assert.That(Active,Is.False);
            Tick(0,false);Observe(.14f);Assert.That(Active,Is.True);
            Call("SetEnabled",false);Assert.That(Active,Is.False);Observe(.14f);Assert.That(Active,Is.False);
            Call("SetEnabled",true);Observe(.14f);Assert.That(Active,Is.True);
            for(int i=0;i<10;i++){Call("Clear");Observe(.14f,false,i%2);}
            Assert.That(_root.GetComponentsInChildren<RectTransform>(true).Length,Is.EqualTo(count));
            _root.SetActive(false);Assert.That(Active,Is.False);
            _root.SetActive(true);Assert.That(Active,Is.False);
            yield return null;LogAssert.NoUnexpectedReceived();
        }
    }
}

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

namespace BeybladeCombat.Tests
{
    public sealed class PreviewStudioSwapTests
    {
        static Type GameType(string name) =>
            Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);

        static object Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);

        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);

        [UnityTest]
        public IEnumerator RealEquipmentChangesReuseStudioAssetsAndRespectAccessibility()
        {
            var shader = Resources.Load<Shader>("BCSPreviewStudio");
            Assume.That(shader && shader.isSupported, "Supported graphical URP device required");
            var host = new GameObject("Studio swap test");
            try
            {
                var preview = host.AddComponent(GameType("ModelPreview"));
                var catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
                var parts = ((Array)Field(catalog, "Parts")).Cast<object>()
                    .Where(p => (GameObject)Field(p, "Model") != null).ToArray();
                var assembly = Array.CreateInstance(GameType("TopPart"), 3);
                string[] kinds = { "Blade", "Ratchet", "Tip" };
                for (int i = 0; i < kinds.Length; i++)
                    assembly.SetValue(parts.First(p => Field(p, "Kind").ToString() == kinds[i]), i);
                var alternate = (Array)assembly.Clone();
                alternate.SetValue(parts.First(p => Field(p, "Kind").ToString() == "Blade" &&
                    !ReferenceEquals(p, assembly.GetValue(0))), 0);

                Call(preview, "ShowParts", assembly);
                var studio = Field(preview, "_studioVfx");
                float Remaining() => (float)studio.GetType().GetProperty("SwapRemaining").GetValue(studio);
                Transform Stage() => (Transform)Field(preview, "_stage");
                MeshRenderer Burst() => Stage().Find("Studio equipment swap burst").GetComponent<MeshRenderer>();
                Assert.That(Remaining(), Is.Zero);
                var stage = Stage();
                var orbitMesh = stage.Find("Studio orbit motes").GetComponent<MeshFilter>().sharedMesh;
                var burstMesh = stage.Find("Studio equipment swap burst").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(orbitMesh.vertexCount, Is.EqualTo(16*4));
                Assert.That(burstMesh.vertexCount, Is.EqualTo(12*4));
                Assert.That(stage.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(3));
                Assert.That(stage.GetComponentsInChildren<ParticleSystem>(true), Is.Empty);
                Assert.That(((Transform)Field(preview, "_root")).childCount, Is.EqualTo(3));

                Call(preview, "Hide");
                Call(preview, "ShowParts", (Array)assembly.Clone());
                Assert.That(Stage(), Is.SameAs(stage));
                Assert.That(Remaining(), Is.Zero);
                Call(preview, "Hide");
                Call(preview, "ShowParts", alternate);
                Assert.That(Remaining(), Is.GreaterThan(0f));
                Assert.That(Burst().enabled, Is.True);
                Assert.That(Stage().Find("Studio orbit motes").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(orbitMesh));
                Assert.That(Stage().Find("Studio equipment swap burst").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(burstMesh));
                var imported = (Transform)Field(preview, "_root");
                var original = (GameObject)Field(alternate.GetValue(0), "Model");
                CollectionAssert.AreEquivalent(original.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh),
                    imported.GetChild(2).GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh));
                Call(studio, "Tick", 1f, false);
                Assert.That(Remaining(), Is.Zero);
                Assert.That(Burst().enabled, Is.False);

                Call(preview, "SetHighContrast", true);
                Call(preview, "ShowParts", assembly);
                Assert.That(Remaining(), Is.Zero);
                Call(preview, "SetHighContrast", false);
                Call(preview, "SetReducedMotion", true);
                Call(preview, "ShowParts", alternate);
                Assert.That(Remaining(), Is.Zero);
                var orbit = Stage().Find("Studio orbit motes");
                var rotation = orbit.localRotation;
                yield return null;
                Assert.That(Quaternion.Angle(rotation, orbit.localRotation), Is.LessThan(.001f));
                Call(preview, "SetReducedMotion", false);
                Call(preview, "ShowParts", assembly);
                Assert.That(Remaining(), Is.GreaterThan(0f));
                Call(preview, "Hide");
                Assert.That(Remaining(), Is.Zero);
                Assert.That(Stage().gameObject.activeInHierarchy, Is.False);
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
