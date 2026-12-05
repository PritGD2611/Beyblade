using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class MatchCinematicBannerTests
    {
        GameObject _root;
        Component _banner;
        static Type Resolve(string name)=>AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>a.GetType(name,false)).First(t=>t!=null);
        object Call(string name,params object[] args)=>_banner.GetType().GetMethod(name).Invoke(_banner,args);
        object EnumValue(string type,string value)=>Enum.Parse(Resolve("BeybladeCombat."+type),value);
        void Phase(string phase,int local=0,int winner=-1,string reason="None",bool reduced=false)
            =>Call("SetPhase",EnumValue("ArenaCameraPhase",phase),local,winner,EnumValue("FinishReason",reason),reduced);
        bool Active=>(bool)_banner.GetType().GetProperty("Active").GetValue(_banner);
        [UnityTest]
        public IEnumerator TerminalPoolDisablesAndReleasesRuntimeChildren()
        {
            var root=new GameObject("Terminal pool runtime lifecycle");
            var finish=root.AddComponent(Resolve("BeybladeCombat.Vfx.FinishPresentationVfx"));
            try
            {
                var type=finish.GetType();
                type.GetMethod("Initialize").Invoke(finish,null);
                type.GetMethod("Begin").Invoke(finish,new object[]{Vector3.left,Vector3.right,0,EnumValue("FinishReason","Burst"),Color.cyan,false});
                Assert.IsTrue((bool)type.GetProperty("Active").GetValue(finish));
                root.SetActive(false);
                Assert.IsFalse((bool)type.GetProperty("Active").GetValue(finish));
                Assert.AreEqual(0,(int)type.GetProperty("ActiveCount").GetValue(finish));
                var children=root.transform.Cast<Transform>().ToArray();
                Assert.AreEqual(3,children.Length);
                Object.Destroy(finish);yield return null;yield return null;
                Assert.IsTrue(children.All(t=>t==null));
            }
            finally {Object.Destroy(root);}
        }
        string Headline=>(string)_banner.GetType().GetProperty("Headline").GetValue(_banner);
        string Detail=>(string)_banner.GetType().GetProperty("Detail").GetValue(_banner);
        CanvasGroup Group=>_root.GetComponentInChildren<CanvasGroup>(true);
        RectTransform Panel=>_root.GetComponentsInChildren<RectTransform>(true).Single(r=>r.name=="Announcement");

        void AssertAnnouncementGeometry(bool edge)
        {
            // The responsive announcement reserves physical space for readable
            // text instead of forcing a fixed normalized strip on short views.
            int width=Mathf.Max(1,Screen.width),height=Mathf.Max(1,Screen.height);
            Rect safe=Screen.safeArea;
            float left=Mathf.Clamp(safe.xMin,0,width),right=Mathf.Clamp(safe.xMax,0,width);
            float bottom=Mathf.Clamp(safe.yMin,0,height),top=Mathf.Clamp(safe.yMax,0,height);
            if(right<=left||top<=bottom){left=bottom=0;right=width;top=height;}
            float safeHeight=top-bottom;
            var min=Vector2.Scale(Panel.anchorMin,new Vector2(width,height));
            var max=Vector2.Scale(Panel.anchorMax,new Vector2(width,height));
            Assert.That(min.x,Is.GreaterThanOrEqualTo(left-.01f));
            Assert.That(max.x,Is.LessThanOrEqualTo(right+.01f));
            Assert.That(min.y,Is.GreaterThanOrEqualTo(bottom-.01f));
            Assert.That(max.y,Is.LessThanOrEqualTo(top+.01f));
            Assert.That((min.x+max.x)*.5f,Is.EqualTo((left+right)*.5f).Within(.01f));
            Assert.That(max.x-min.x,Is.GreaterThan(0f));
            if(edge)
            {
                Assert.That(top-max.y,Is.EqualTo(Mathf.Max(2f,safeHeight*.007f)).Within(.01f),
                    "Intro and result announcements remain at the safe area's top edge");
                Assert.That(max.y-min.y,Is.EqualTo(Mathf.Max(28f,safeHeight*.048f)).Within(.01f),
                    "The edge strip reserves readable physical height");
            }
            else
            {
                Assert.That((min.y+max.y)*.5f,Is.EqualTo(bottom+safeHeight*.625f).Within(.01f),
                    "Live announcements stay in the open arena band");
                Assert.That(max.y-min.y,Is.EqualTo(Mathf.Max(64f,safeHeight*.09f)).Within(.01f));
            }
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _root=new GameObject("Match banner tests");
            _banner=_root.AddComponent(Resolve("BeybladeCombat.Vfx.MatchCinematicBanner"));
            Call("Initialize");yield return null;
        }
        [UnityTearDown]
        public IEnumerator Teardown()
        {if(_root)Object.Destroy(_root);yield return null;}

        [UnityTest]
        public IEnumerator RealPhases_ExpireWithoutInventedCountdown_AndRepeatIsIdempotent()
        {
            float timeScale=Time.timeScale;
            Assert.That(Active,Is.False);
            Phase("Intro");Assert.That(Headline,Is.EqualTo("MATCH INTRO"));
            AssertAnnouncementGeometry(true);
            Phase("Launch");Assert.That(Headline,Is.EqualTo("READY"));
            AssertAnnouncementGeometry(false);
            Call("Tick",10f);Assert.That(Active,Is.False,"Waiting for launch never produces GO");
            Phase("Launch");Assert.That(Active,Is.False,"Repeated phase does not rearm expired message");
            Phase("Battle");Assert.That(Headline,Is.EqualTo("GO!"));
            Call("Tick",.60f);Phase("Battle");Call("Tick",.30f);
            Assert.That(Active,Is.False,"Repeated GO cannot extend its lifetime");
            Phase("Results",0,0);Assert.That(Active,Is.False,"No fabricated result without reason");
            Phase("Results",1,1,"Burst");Assert.That(Headline,Is.EqualTo("VICTORY"));
            Assert.That(Detail,Is.EqualTo("BURST FINISH"));
            AssertAnnouncementGeometry(true);
            Phase("Replay");Assert.That(Active,Is.False);
            Phase("Results",1,0,"RingOut");Assert.That(Headline,Is.EqualTo("DEFEAT"));
            Assert.That(Detail,Is.EqualTo("RING OUT"));
            Phase("Results",0,-1,"Draw");Assert.That(Headline,Is.EqualTo("DRAW"));
            Call("Clear");Assert.That(Active,Is.False);
            Assert.That(Time.timeScale,Is.EqualTo(timeScale));
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BattleAnnouncementUsesCompactHudGapAndRetainsDetail()
        {
            Phase("Launch");
            var launchMin=Panel.anchorMin;
            Phase("Battle");
            Assert.That(Headline,Is.EqualTo("GO!"));
            Assert.That(Detail,Is.EqualTo("MATCH LIVE"));
            Assert.That(Panel.anchorMin,Is.Not.EqualTo(launchMin),"Direct launch-to-battle transition must relayout");
            int width=Mathf.Max(1,Screen.width),height=Mathf.Max(1,Screen.height);
            var display=Resolve("BeybladeCombat.DisplayOptions");
            Rect safe=(Rect)display.GetMethod("SafeAreaAnchors").Invoke(null,new object[]{Screen.safeArea,width,height});
            Rect pixels=(Rect)display.GetMethod("CentralSafeArea").Invoke(null,
                new object[]{new Rect(safe.x*width,safe.y*height,safe.width*width,safe.height*height),2f});
            var min=Vector2.Scale(Panel.anchorMin,new Vector2(width,height));
            var max=Vector2.Scale(Panel.anchorMax,new Vector2(width,height));
            float scale=Mathf.Min(Mathf.Max(.75f,Mathf.Sqrt(pixels.width/1920f*pixels.height/1080f))*1.25f,
                Mathf.Min(pixels.width/1000f,pixels.height/720f));
            Assert.That(min.x,Is.EqualTo(pixels.x+pixels.width*.38f).Within(.02f));
            Assert.That(max.x,Is.EqualTo(pixels.x+pixels.width*.62f).Within(.02f));
            Assert.That(max.y,Is.EqualTo(pixels.yMax-132*scale).Within(.02f));
            Assert.That(max.y-min.y,Is.EqualTo(Mathf.Max(30,44*scale)).Within(.02f));
            Assert.That(max.y,Is.LessThan(pixels.yMax-124*scale),"Stay below the indexed remaining strip");
            Assert.That(min.y,Is.GreaterThan(pixels.y+pixels.height*.70f),"Keep the central playfield clear");
            var headline=Panel.Find("Announcement headline") as RectTransform;
            var detail=Panel.Find("Announcement detail") as RectTransform;
            Assert.That(headline.anchorMax.x,Is.LessThan(detail.anchorMin.x),"Single row, separate readable labels");
            var textType=Resolve("UnityEngine.UI.Text");
            foreach(var label in new[]{headline,detail})
                Assert.That((int)textType.GetProperty("fontSize").GetValue(label.GetComponent(textType)),Is.GreaterThanOrEqualTo(12));
            Call("Tick",.60f);Phase("Battle");Call("Tick",.30f);
            Assert.That(Active,Is.False,"Relayout and repeated phase do not extend GO");
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BattleReservationMatchesPhysicalStripAndSurvivesCosmeticExpiry()
        {
            object[] bounds={default(Rect)};
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.False);
            Phase("Launch");
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.False);
            Phase("Battle",reduced:true);
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.True);
            Rect reserved=(Rect)bounds[0];
            Vector2 size=new Vector2(Screen.width,Screen.height);
            Assert.That(reserved.min,Is.EqualTo(Vector2.Scale(Panel.anchorMin,size)));
            Assert.That(reserved.max,Is.EqualTo(Vector2.Scale(Panel.anchorMax,size)));
            Assert.That(reserved.width,Is.GreaterThan(0));
            Assert.That(reserved.height,Is.GreaterThan(0));
            Call("Tick",1f);
            Assert.That(Active,Is.False);
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.True);
            Assert.That(bounds[0],Is.EqualTo(reserved));
            Phase("Results",0,0,"SpinOut");
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.False);
            Phase("Battle");Call("Clear");
            Assert.That(Call("TryGetBattleReservedScreenBounds",bounds),Is.False);
            Assert.That(bounds[0],Is.EqualTo(default(Rect)));
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ManagedTestbedClearsWholeOutputAndRestoresCameraOnExit()
        {
            var root=new GameObject("Testbed clear policy");
            var managerType=Resolve("BeybladeCombat.DisplaySettingsManager");
            var instance=managerType.GetProperty("Instance");
            var previous=instance.GetValue(null);
            var setter=instance.GetSetMethod(true);
            var manager=root.AddComponent(managerType);
            // Only provide the manager identity: do not initialize it or
            // modify any real display setting, preference, or native window.
            ((Behaviour)manager).enabled=false;
            var arena=root.AddComponent(Resolve("BeybladeCombat.ArenaPresentation"));
            var arenaType=arena.GetType();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var stage=new GameObject("Isolated testbed stage").transform;
            stage.SetParent(root.transform,false);
            var cameraNode=new GameObject("Isolated arena camera",typeof(Camera));
            cameraNode.transform.SetParent(root.transform,false);
            var camera=cameraNode.GetComponent<Camera>();
            camera.enabled=false;camera.depth=3;camera.rect=new Rect(0,0,1,1);
            arenaType.GetField("_stage",flags).SetValue(arena,stage);
            arenaType.GetField("_camera",flags).SetValue(arena,camera);
            var set=arenaType.GetMethod("SetTestbedViewport");
            var update=arenaType.GetMethod("UpdateAspectViewport",flags);
            var clearField=arenaType.GetField("_letterboxClear",flags);
            var original=camera.rect;
            try
            {
                setter.Invoke(null,new object[]{manager});
                set.Invoke(arena,new object[]{true});
                Assert.That((bool)arenaType.GetProperty("TestbedViewportActive").GetValue(arena),Is.True);
                Assert.That(camera.rect,Is.Not.EqualTo(original),"Real testbed uses a partial viewport");
                var clear=(Camera)clearField.GetValue(arena);
                Assert.That(clear,Is.Not.Null,"Every managed split, including ordinary .62, needs a clear");
                Assert.That(clear.enabled,Is.True);
                Assert.That(clear.rect,Is.EqualTo(new Rect(0,0,1,1)));
                Assert.That(clear.cullingMask,Is.Zero);
                Assert.That(clear.clearFlags,Is.EqualTo(CameraClearFlags.SolidColor));
                Assert.That(clear.backgroundColor,Is.EqualTo(Color.black));
                Assert.That(clear.depth,Is.LessThan(camera.depth));
                Assert.That(clear.targetDisplay,Is.EqualTo(camera.targetDisplay));
                Assert.That(clear.targetTexture,Is.Null);
                update.Invoke(arena,null);
                Assert.That(clearField.GetValue(arena),Is.SameAs(clear),"Refresh reuses the existing clear camera");
                Assert.That(clear.enabled,Is.True);
                set.Invoke(arena,new object[]{false});
                Assert.That(camera.rect,Is.EqualTo(original));
                Assert.That(clear.enabled,Is.False,"No background camera leak after testbed exit");
            }
            finally
            {
                set.Invoke(arena,new object[]{false});
                setter.Invoke(null,new[]{previous});
                Object.Destroy(root);
            }
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator NoninteractiveOverlay_ReusesGraphics_AndReducedMotionIsStatic()
        {
            var canvas=_root.GetComponentInChildren<Canvas>(true);
            Assert.That(canvas.renderMode,Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(Group.blocksRaycasts,Is.False);Assert.That(Group.interactable,Is.False);
            Type raycaster=Resolve("UnityEngine.UI.GraphicRaycaster");
            Assert.That(_root.GetComponentsInChildren(raycaster,true),Is.Empty);
            Type graphic=Resolve("UnityEngine.UI.Graphic");
            foreach(var component in _root.GetComponentsInChildren(graphic,true))
                Assert.That((bool)graphic.GetProperty("raycastTarget").GetValue(component),Is.False);
            int count=_root.GetComponentsInChildren<RectTransform>(true).Length;
            Call("Initialize");
            Phase("Battle",reduced:true);Assert.That(Group.alpha,Is.EqualTo(1f));
            Call("Tick",.78f);Assert.That(Group.alpha,Is.EqualTo(1f));
            Call("Tick",.10f);Assert.That(Active,Is.False);
            for(int i=0;i<8;i++){Call("Clear");Phase("Launch");Phase("Battle");Phase("Results",0,0,"SpinOut");}
            Assert.That(_root.GetComponentsInChildren<RectTransform>(true).Length,Is.EqualTo(count));
            _root.SetActive(false);Assert.That(Active,Is.False);
            _root.SetActive(true);Assert.That(Active,Is.False);
            yield return null;LogAssert.NoUnexpectedReceived();
        }
    }
}

namespace BeybladeCombat.Tests
{
    // Native integration test: real coordinator dispatch and keyboard focus.
    public sealed class CameraModeSettingsTests
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const string Toggle = "Toggle camera mode";
        static readonly string[] Actions =
        {
            "Volume +", "Volume -", "Music +", "Music -", "SFX +", "SFX -",
            "Change difficulty", "Cycle graphics quality", "Display settings",
            "Toggle camera shake", Toggle, "VFX quality", "Accessibility", "Keyboard controls", "Main menu"
        };

        GameObject _root, _freshArenaRoot;
        Component _game, _arena, _hud;
        ScriptableObject _rules;
        object _profile, _events;
        Type _buttonType, _textType, _baseEventType;
        string _directory, _path;
        byte[] _original, _backup;
        DateTime _originalWrite, _backupWrite;
        string _settings;

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static object Property(object target, string name) =>
            target.GetType().GetProperty(name, Members).GetValue(target);
        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Members)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v))
                .Invoke(target, args);
        static void Inject(object target, string name, object value) =>
            target.GetType().GetField(name, Members).SetValue(target, value);

        Component Add(string type) => _root.AddComponent(Resolve("BeybladeCombat." + type));
        bool Dynamic => (bool)Property(_arena, "DynamicCamera");
        GameObject Selected => (GameObject)Property(_events, "currentSelectedGameObject");
        Component[] Buttons() => _root.GetComponentsInChildren(_buttonType, false);
        Component Button(string action) => Buttons().Single(b =>
            b.GetComponentsInChildren(_textType, false).Any(t => (string)Property(t, "text") == action));

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _directory = Path.Combine(Application.temporaryCachePath, "CameraModeSettings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "profile.json");
            _rules = ScriptableObject.CreateInstance(Resolve("BeybladeCombat.RewardRules"));
            _profile = Activator.CreateInstance(Resolve("BeybladeCombat.ProfileService"), _path, _rules);
            // Two actual commits establish both primary and backup files, so an accidental
            // UpdateSettings call cannot pass merely because the saved values stayed equal.
            var settings = Property(_profile, "Settings");
            settings.GetType().GetField("MusicVolume").SetValue(settings, .31f);
            settings.GetType().GetField("CameraShake").SetValue(settings, false);
            Assert.That(Call(_profile, "UpdateSettings", settings), Is.True);
            Assert.That(Call(_profile, "TrySave"), Is.True);
            _original = File.ReadAllBytes(_path);
            _backup = File.ReadAllBytes(_path + ".bak");
            _originalWrite = File.GetLastWriteTimeUtc(_path);
            _backupWrite = File.GetLastWriteTimeUtc(_path + ".bak");
            _settings = JsonUtility.ToJson(Property(_profile, "Settings"));

            _root = new GameObject("Isolated camera settings coordinator");
            if (!Object.FindFirstObjectByType<AudioListener>()) _root.AddComponent<AudioListener>();
            _game = Add("CombatGame");
            // Start would open the user's default profile and initialize networking.
            // Disable its automatic lifecycle before the first frame; all settings
            // actions below still run the production coordinator and HUD.
            ((Behaviour)_game).enabled = false;
            _arena = Add("ArenaPresentation");
            _hud = Add("GameHud");
            var preview = Add("ModelPreview");
            var audio = Add("BattleAudio");
            Call(audio, "Initialize");
            foreach (var voice in _root.GetComponents<AudioSource>()) voice.mute = true;

            Inject(_game, "_profile", _profile);
            Inject(_game, "_arena", _arena);
            Inject(_game, "_hud", _hud);
            Inject(_game, "_preview", preview);
            Inject(_game, "_audio", audio);
            Inject(_game, "_input", Activator.CreateInstance(Resolve("BeybladeCombat.CombatInput"),
                "Beyblade.CameraModeTest." + Guid.NewGuid().ToString("N")));
            Inject(_game, "_difficulty", Property(_profile, "Settings").GetType()
                .GetField("Difficulty").GetValue(Property(_profile, "Settings")));
            var dispatch = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), _game,
                _game.GetType().GetMethod("HandleAction", Members));
            Call(_hud, "Initialize", dispatch);
            _buttonType = Resolve("UnityEngine.UI.Button");
            _textType = Resolve("UnityEngine.UI.Text");
            _baseEventType = Resolve("UnityEngine.EventSystems.BaseEventData");
            _events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(_events, Is.Not.Null);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root) Object.Destroy(_root);
            if (_freshArenaRoot) Object.Destroy(_freshArenaRoot);
            if (_rules) Object.Destroy(_rules);
            yield return null;
            if (_directory != null && Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        void AssertDashboard(string mode)
        {
            var dashboard = _root.GetComponentsInChildren<RectTransform>(false)
                .Single(t => t.name == "Settings dashboard");
            var graphics = dashboard.GetComponentsInChildren<RectTransform>(false)
                .Single(t => t.name == "Settings card 1");
            var summaries = graphics.GetComponentsInChildren(_textType, false)
                .Select(t => (string)Property(t, "text"));
            Assert.That(summaries.Any(t => t.Contains("Camera: " + mode + " (session only)")), Is.True,
                "The visible graphics card must show the actual session mode");
            Assert.That(Button(Toggle).transform.IsChildOf(graphics), Is.True);
            Assert.That(Buttons().Length, Is.EqualTo(Actions.Length));

            // Check the entire explicit directional chain, including all pre-existing actions.
            for (int i = 0; i < Actions.Length; i++)
            {
                var button = Button(Actions[i]);
                Assert.That(Call(button, "IsInteractable"), Is.True, Actions[i]);
                Assert.That(((RectTransform)button.transform).rect.height, Is.GreaterThan(30f), Actions[i]);
                var nav = Property(button, "navigation");
                Assert.That(Property(nav, "mode").ToString(), Is.EqualTo("Explicit"), Actions[i]);
                Assert.That(Property(nav, "selectOnUp"), Is.EqualTo(i > 0 ? Button(Actions[i - 1]) : null), Actions[i]);
                Assert.That(Property(nav, "selectOnDown"),
                    Is.EqualTo(i + 1 < Actions.Length ? Button(Actions[i + 1]) : null), Actions[i]);
            }
        }

        void MoveDown(Component button)
        {
            var type = Resolve("UnityEngine.EventSystems.AxisEventData");
            object move = Activator.CreateInstance(type, _events);
            var direction = type.GetProperty("moveDir");
            direction.SetValue(move, Enum.Parse(direction.PropertyType, "Down"));
            Call(button, "OnMove", move);
        }

        void Submit(Component button) =>
            Call(button, "OnSubmit", Activator.CreateInstance(_baseEventType, _events));

        void AssertProfileUntouched()
        {
            Assert.That(JsonUtility.ToJson(Property(_profile, "Settings")), Is.EqualTo(_settings));
            CollectionAssert.AreEqual(_original, File.ReadAllBytes(_path), "Primary save bytes");
            CollectionAssert.AreEqual(_backup, File.ReadAllBytes(_path + ".bak"), "Backup save bytes");
            Assert.That(File.GetLastWriteTimeUtc(_path), Is.EqualTo(_originalWrite), "No primary rewrite");
            Assert.That(File.GetLastWriteTimeUtc(_path + ".bak"), Is.EqualTo(_backupWrite), "No backup rewrite");
            var reloaded = Activator.CreateInstance(Resolve("BeybladeCombat.ProfileService"), _path, _rules);
            Assert.That(JsonUtility.ToJson(Property(reloaded, "Settings")), Is.EqualTo(_settings),
                "A new profile instance reads the original settings");
        }

        [UnityTest]
        public IEnumerator CameraModeToggleUsesRealDispatchAndRetainsFocusWithoutSaving()
        {
            Assert.That(Dynamic, Is.True, "Default camera mode for a new session");
            Call(_game, "Settings");
            AssertDashboard("Dynamic");
            Assert.That(Selected, Is.EqualTo(Button(Actions[0]).gameObject));

            // Navigate by real Selectable.OnMove calls from the first settings action.
            int index = Array.IndexOf(Actions, Toggle);
            for (int i = 0; i < index; i++)
            {
                Assert.That(Selected, Is.EqualTo(Button(Actions[i]).gameObject));
                MoveDown(Button(Actions[i]));
            }
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject));
            Submit(Button(Toggle));
            Assert.That(Dynamic, Is.False);
            AssertDashboard("Classic top-down");
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus restored on rebuilt button");
            AssertProfileUntouched();
            yield return null;
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus survives the next UI frame");

            // Reopening settings uses the same arena's current preference.
            Call(_game, "Settings");
            AssertDashboard("Classic top-down");
            Assert.That(Dynamic, Is.False);
            Assert.That(Selected, Is.EqualTo(Button(Actions[0]).gameObject));
            _freshArenaRoot = new GameObject("Fresh camera session");
            var freshArena = _freshArenaRoot.AddComponent(Resolve("BeybladeCombat.ArenaPresentation"));
            Assert.That(Property(freshArena, "DynamicCamera"), Is.True, "A new session is independent of the old selection");
            AssertProfileUntouched();

            // Use the actual keyboard navigation and submit again, rather than setting the mode directly.
            for (int i = 0; i < index; i++) MoveDown(Button(Actions[i]));
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject));
            Submit(Button(Toggle));
            Assert.That(Dynamic, Is.True);
            AssertDashboard("Dynamic");
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus restored again");
            AssertProfileUntouched();
            yield return null;
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Second toggle focus survives a UI frame");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
