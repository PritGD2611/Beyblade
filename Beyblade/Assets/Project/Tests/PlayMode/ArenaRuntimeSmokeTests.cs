using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // The production scripts live in Assembly-CSharp. A test asmdef cannot directly
    // reference predefined assemblies, so use reflection at public API boundaries.
    public sealed class ArenaRuntimeSmokeTests
    {
        const string ScenePath = "Assets/Project/Scenes/CombatSimulator.unity";
        Scene originalScene, loadedScene;
        GameObject[] previousMainCameras = Array.Empty<GameObject>();
        Camera camera;
        Component arena;
        Object catalog;
        Behaviour coordinator;
        Color previousAmbient;
        bool ambientCaptured;

        static Type GameType(string name)
        {
            Type type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BeybladeCombat." + name, false)).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "Missing production type " + name);
            return type;
        }

        static object EnumValue(string type, string value) => Enum.Parse(GameType(type), value);
        static object Get(object instance, string name)
        {
            Type type = instance.GetType();
            var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (field != null) return field.GetValue(instance);
            var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null, type.Name + "." + name);
            return property.GetValue(instance);
        }

        static object Call(object instance, string name, params object[] args)
        {
            var method = instance.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .SingleOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            Assert.That(method, Is.Not.Null, instance.GetType().Name + "." + name);
            return method.Invoke(instance, args);
        }

        static object Make(string name, params (string name, object value)[] fields)
        {
            object result = Activator.CreateInstance(GameType(name));
            foreach (var f in fields) result.GetType().GetField(f.name).SetValue(result, f.value);
            return result;
        }

        static GameObject Model(object definition, string field = "Model")
        {
            var model = Get(definition, field) as GameObject;
            Assert.That(model != null, Is.True, "Missing imported art: " + field);
            Assert.That(model.GetComponentsInChildren<MeshFilter>(true).Any(f =>
                f.sharedMesh != null && f.sharedMesh.vertexCount > 0), Is.True,
                "No imported mesh in " + model.name);
            Assert.That(model.GetComponentsInChildren<Renderer>(true).Any(r =>
                r.sharedMaterials.Any(m => m != null)), Is.True, "Missing material in " + model.name);
            return model;
        }

        // sceneLoaded runs after Awake/OnEnable and before Start. CombatGame currently
        // opens its normal profile in Start only; disabling it here avoids that path.
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != ScenePath) return;
            loadedScene = scene;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var behaviour in root.GetComponentsInChildren<Behaviour>(true))
                    if (behaviour.GetType().FullName == "BeybladeCombat.CombatGame")
                    {
                        behaviour.enabled = false;
                        coordinator = behaviour;
                    }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalScene = SceneManager.GetActiveScene();
            previousAmbient = RenderSettings.ambientLight;
            ambientCaptured = true;
            Assert.That(SceneManager.GetSceneByPath(ScenePath).isLoaded, Is.False,
                "Run from the Test Runner's empty scene, not an already started game.");
            SceneManager.sceneLoaded += OnSceneLoaded;
            try
            {
                var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
                Assert.That(load, Is.Not.Null, "CombatSimulator must be enabled in Build Settings.");
                yield return load;
            }
            finally { SceneManager.sceneLoaded -= OnSceneLoaded; }
            Assert.That(loadedScene.isLoaded, Is.True);
            Assert.That(coordinator != null && !coordinator.enabled, Is.True);
            yield return null;
            // Detect any accidental initialization before exercising presentation.
            Assert.That(coordinator.GetType().GetField("_profile", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(coordinator), Is.Null, "The normal profile must never be opened by this fixture.");
            Assert.That(SceneManager.SetActiveScene(loadedScene), Is.True);

            // Give presentation a camera and light owned by this test scene; avoid
            // letting Initialize create unparented objects in the runner's scene.
            previousMainCameras = GameObject.FindGameObjectsWithTag("MainCamera");
            foreach (var obj in previousMainCameras) obj.tag = "Untagged";
            var cameraObject = new GameObject("PlayMode smoke camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            camera = cameraObject.GetComponent<Camera>();
            camera.aspect = 16f / 9f;
            new GameObject("PlayMode smoke light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
            Assert.That(catalog != null, Is.True, "Expected the real serialized Resources catalog, not starter fallback.");
            arena = new GameObject("PlayMode isolated presentation").AddComponent(GameType("ArenaPresentation"));
            Call(arena, "Initialize", catalog);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (originalScene.IsValid() && originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
            foreach (var obj in previousMainCameras) if (obj) obj.tag = "MainCamera";
            if (ambientCaptured) RenderSettings.ambientLight = previousAmbient;
            if (loadedScene.IsValid() && loadedScene.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(loadedScene);
                if (unload != null) yield return unload;
            }
            previousMainCameras = Array.Empty<GameObject>();
            loadedScene = default;
            coordinator = null;
            arena = null;
        }

        object FindPart(string id) => ((Array)Get(catalog, "Parts")).Cast<object>()
            .Single(p => (string)Get(p, "Id") == id);

        Array Parts(string blade, string ratchet, string tip)
        {
            var result = Array.CreateInstance(GameType("TopPart"), 3);
            result.SetValue(FindPart(blade), 0);
            result.SetValue(FindPart(ratchet), 1);
            result.SetValue(FindPart(tip), 2);
            return result;
        }

        object Spec(Array parts, string direction = "Right") => Call(catalog, "Assemble",
            parts.GetValue(0), parts.GetValue(1), parts.GetValue(2), EnumValue("SpinDirection", direction));

        object Launch(float rpm, float angle, string direction = "Right") => Make("LaunchSignature",
            ("Rpm", rpm), ("Angle", angle), ("Aim", 0f), ("Quality", .9f),
            ("Direction", EnumValue("SpinDirection", direction)));

        Transform Stage => arena.transform.Find("Arena Presentation");
        Transform Player => Stage.Find("Player");
        Transform Opponent => Stage.Find("Opponent");
        void Phase(string phase, int winner = -1) => Call(arena, "SetCameraPhase", EnumValue("ArenaCameraPhase", phase), winner);

        void AssertAuthoredHierarchy()
        {
            Assert.That(Stage != null && Stage.gameObject.activeInHierarchy, Is.True);
            Assert.That(Player != null && Opponent != null, Is.True);
            Assert.That(Player.childCount, Is.EqualTo(3));
            Assert.That(Opponent.childCount, Is.EqualTo(3));
            Assert.That(Stage.GetComponentsInChildren<Transform>(true).Any(t =>
                t.name.StartsWith("Unassigned", StringComparison.Ordinal)), Is.False, "Fallback art used.");
            foreach (Transform part in Player)
                Assert.That(part.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null), Is.True);
            Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>() != null, Is.True);
            Assert.That(Stage.Find("Slot B marker").GetComponent<LineRenderer>() != null, Is.True);
        }

        [UnityTest]
        public IEnumerator SceneAndCatalog_OriginalModelsBuildInEveryArena()
        {
            foreach (object part in (Array)Get(catalog, "Parts")) Model(part);
            foreach (string field in new[] { "Launcher", "ArenaEnvironment", "ArenaPodium", "ImpactRing",
                "SparkBurst", "ImpactFlash", "EnergyTrail", "ArenaLightTower", "ArenaBannerPanel",
                "ArenaConsole", "ArenaFloorAccents", "ArenaRimBeacon", "LaunchPulse", "VictoryCrown", "SpinHalo" })
                Model(catalog, field);

            var a = Parts("blade_ember", "ratchet_standard", "tip_ball");
            var b = Parts("blade_aegis", "ratchet_anchor", "tip_flat");
            foreach (object stadium in (Array)Get(catalog, "Stadiums"))
            {
                Model(stadium);
                Call(arena, "Build", stadium, a, b);
                // Old stages are destroyed at frame end, so inspect the new one after yielding.
                yield return null;
                AssertAuthoredHierarchy();
                Assert.That(arena.transform.Cast<Transform>().Count(t => t.name == "Arena Presentation"), Is.EqualTo(1));
                float radius = (float)Get(Get(stadium, "Spec"), "Radius");
                Assert.That(Mathf.Abs(Player.position.x), Is.EqualTo(radius * 10f * .55f).Within(.01f));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EightCompetitorsFitCameraAndRetainActualSurvivors()
        {
            var parts=Parts("blade_ember","ratchet_standard","tip_ball");
            var stadium=((Array)Get(catalog,"Stadiums")).GetValue(0);
            var loadouts=Array.CreateInstance(parts.GetType(),8);
            for(int i=0;i<8;i++)loadouts.SetValue(parts,i);
            Call(arena,"SetLocalSlot",6);
            Call(arena,"Build",stadium,loadouts);
            Assert.AreEqual(8,Get(arena,"VisualCount"));
            Phase("Battle");
            var states=Array.CreateInstance(GameType("TopState"),8);
            var eliminated=new bool[8];
            float radius=(float)Get(Get(stadium,"Spec"),"Radius");
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI/4f;
                states.SetValue(Make("TopState",("Position",new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius*.75f),
                    ("Rpm",7000f),("Stability",.9f),("Grounded",true)),i);
            }
            Call(arena,"Render",states,eliminated);
            yield return null;
            var roots=new Transform[8];
            roots[0]=Player;roots[1]=Opponent;
            for(int i=2;i<8;i++)roots[i]=Stage.Find("Competitor "+(i+1));
            Assert.That(roots.All(x=>x!=null));
            Assert.That(Stage.GetComponentsInChildren<TextMesh>(false).Count(x=>x.name=="Competitor number"),Is.EqualTo(8));
            foreach(var root in roots)
            {
                var p=camera.WorldToViewportPoint(root.position);
                Assert.That(p.x,Is.InRange(.20f,.80f));
                Assert.That(p.y,Is.InRange(.18f,.82f));
                Assert.That(p.z,Is.GreaterThan(camera.nearClipPlane));
            }
            Call(arena,"SetFollowLocal",true);
            yield return null;
            foreach(var root in roots)
            {
                var p=camera.WorldToViewportPoint(root.position);
                Assert.That(p.x,Is.InRange(.20f,.80f));
                Assert.That(p.y,Is.InRange(.18f,.82f));
            }
            eliminated[6]=true;
            Call(arena,"Render",states,eliminated);
            yield return null;
            Assert.IsFalse(Stage.Find("Slot 7 marker").GetComponent<LineRenderer>().enabled);
            Assert.IsTrue(Stage.Find("Slot 8 marker").GetComponent<LineRenderer>().enabled);
            Assert.IsTrue((bool)Get(arena,"FollowLocal"),"Spectator fallback must not discard the selected camera preference.");
            for(int i=0;i<roots.Length;i++)
            {
                if(i==6)continue;
                var p=camera.WorldToViewportPoint(roots[i].position);
                Assert.That(p.x,Is.InRange(.20f,.80f),"Spectator group retains survivor "+i);
                Assert.That(p.y,Is.InRange(.18f,.82f));
            }
            Call(arena,"PresentMatchResult",7,EnumValue("FinishReason","SpinOut"));
            yield return null;
            Call(arena,"SetResultInspection",true,7);
            yield return null;
            Assert.AreEqual(7,Get(arena,"ResultInspectionSlot"));
            Call(arena,"SetLocalSlot",0);
            Call(arena,"Build",stadium,parts,parts);
            yield return null;
            Assert.AreEqual(2,Get(arena,"VisualCount"));
            Assert.That(Stage.GetComponentsInChildren<TextMesh>(true).Count(x=>x.name=="Competitor number"),Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ClusteredIndexedLabelsStaySeparatedAndUseBoundedPixelSize()
        {
            var parts=Parts("blade_ember","ratchet_standard","tip_ball");
            var stadium=((Array)Get(catalog,"Stadiums")).GetValue(0);
            var loadouts=Array.CreateInstance(parts.GetType(),8);
            for(int i=0;i<8;i++)loadouts.SetValue(parts,i);
            Call(arena,"SetLocalSlot",0);
            Call(arena,"Build",stadium,loadouts);
            Phase("Battle");
            var states=Array.CreateInstance(GameType("TopState"),8);
            for(int i=0;i<8;i++)
            {
                var p=new Vector2((i%3-1)*.075f,(i/3-1)*.075f);
                states.SetValue(Make("TopState",("Position",p),("Rpm",7000f),
                    ("Stability",.9f),("Grounded",true)),i);
            }
            Call(arena,"Render",states,new bool[8]);
            yield return null;
            var labels=Stage.GetComponentsInChildren<TextMesh>(false)
                .Where(x=>x.name=="Competitor number").ToArray();
            Assert.AreEqual(8,labels.Length);
            Assert.That(labels.All(x=>x.text.Length==1),"Compact numeric slot identities.");
            var visible=labels.Where(x=>x.GetComponent<MeshRenderer>().enabled).ToArray();
            Assert.That(visible.Length,Is.InRange(3,8),"Prefer placement over omission; bounded fallback is allowed.");
            Assert.AreEqual(visible.Length,Stage.GetComponentsInChildren<LineRenderer>(false)
                .Count(x=>x.name=="Competitor label leader"&&x.enabled));
            Rect ScreenBounds(MeshRenderer renderer)
            {
                var b=renderer.bounds;
                var lo=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                var hi=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                for(int k=0;k<8;k++)
                {
                    var p=camera.WorldToScreenPoint(b.center+Vector3.Scale(b.extents,
                        new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                    lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);
                }
                return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
            }
            var rects=visible.Select(x=>ScreenBounds(x.GetComponent<MeshRenderer>())).ToArray();
            for(int i=0;i<rects.Length;i++)
            {
                Assert.That(rects[i].height,Is.InRange(10f,40f),"Label height remains bounded in pixels.");
                for(int j=0;j<i;j++)Assert.IsFalse(rects[i].Overlaps(rects[j]),"Visible number glyphs must not overlap.");
            }
            LogAssert.NoUnexpectedReceived();
        }

        sealed class ImpactForwarder
        {
            public Component Arena;
            public int Count;
            public void Receive<T>(T impact)
            {
                Count++;
                Call(Arena, "Impact", impact);
            }
        }

        [UnityTest]
        public IEnumerator PracticePresentation_RealBattleContactsResultsAndReplayReset()
        {
            var a = Parts("blade_ember", "ratchet_standard", "tip_ball");
            var b = Parts("blade_zephyr", "ratchet_feather", "tip_needle");
            object stadium = ((Array)Get(catalog, "Stadiums")).GetValue(0);
            Call(arena, "Build", stadium, a, b);
            Call(arena, "SetLocalSlot", 0);
            yield return null;
            AssertAuthoredHierarchy();

            Vector3 introPosition = camera.transform.position;
            Phase("Launch");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Vector3.Distance(camera.transform.position, introPosition), Is.GreaterThan(.1f));
            var match = Activator.CreateInstance(GameType("BattleMatch"), Spec(a), Spec(b, "Left"),
                Get(stadium, "Spec"), Launch(1250f, 8f), Launch(1100f, 8f, "Left"));
            object sim = Get(match, "Simulation");
            var impactEvent = sim.GetType().GetEvent("Collided");
            var capture = new ImpactForwarder { Arena = arena };
            var handler = Delegate.CreateDelegate(impactEvent.EventHandlerType, capture,
                typeof(ImpactForwarder).GetMethod(nameof(ImpactForwarder.Receive)).MakeGenericMethod(GameType("Impact")));
            impactEvent.AddEventHandler(sim, handler);
            try
            {
                Call(arena, "LaunchEffects");
                for (int i = 0; i < 60 * 120 && !(bool)Get(match, "Finished"); i++)
                {
                    Call(match, "Step", 1f / 120f);
                    if (i % 120 != 0 && !(bool)Get(match, "Finished")) continue;
                    object stateA = Get(sim, "A"), stateB = Get(sim, "B");
                    Call(arena, "Render", stateA, stateB);
                    var position = (Vector2)Get(stateA, "Position");
                    Assert.That(Player.position.x, Is.EqualTo(position.x * 10f).Within(.001f));
                    Assert.That(Player.position.z, Is.EqualTo(position.y * 10f).Within(.001f));
                    if (!(bool)Get(match, "Finished"))
                        Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>().enabled, Is.True);
                    yield return null;
                }
                Assert.That((bool)Get(match, "Finished"), Is.True);
                Assert.That(capture.Count, Is.GreaterThan(0), "Practice launch did not produce any contact.");
                Vector3 battlePosition = camera.transform.position;
                Phase("Results", (int)Get(match, "Winner"));
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(float.IsNaN(camera.transform.position.x), Is.False);
                if ((int)Get(match, "Winner") >= 0)
                    Assert.That(Vector3.Distance(camera.transform.position, battlePosition), Is.GreaterThan(.1f));

                // Render the actual first recorded snapshot after the terminal pose.
                object replay = Get(match, "Replay");
                object first = Call(replay, "SampleAt", 0f);
                Phase("Replay");
                Call(arena, "SetReplayTime", 0f);
                Call(arena, "Render", Get(first, "A"), Get(first, "B"));
                yield return null;
                Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>().enabled, Is.True);
                Assert.That(Stage.Find("Slot B marker").GetComponent<LineRenderer>().enabled, Is.True);
                foreach (Transform part in Player)
                    Assert.That(Quaternion.Angle(part.localRotation, Quaternion.identity), Is.LessThan(.01f));
                Call(arena, "SetVisible", false);
                Assert.That(Stage.gameObject.activeSelf, Is.False);
            }
            finally { impactEvent.RemoveEventHandler(sim, handler); }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Cinematics_BurstPartsRestoreAndReducedMotionStopsCameraAndEffects()
        {
            var a = Parts("blade_ember", "ratchet_standard", "tip_ball");
            var b = Parts("blade_aegis", "ratchet_anchor", "tip_flat");
            object stadium = ((Array)Get(catalog, "Stadiums")).GetValue(0);
            Call(arena, "Build", stadium, a, b);
            yield return null;
            var parts = Player.Cast<Transform>().ToArray();
            var bases = parts.Select(p => p.localPosition).ToArray();
            var scales = parts.Select(p => p.localScale).ToArray();
            object active = Make("TopState", ("Position", new Vector2(-.1f, 0)), ("Rpm", 900f), ("Stability", .9f));
            object rival = Make("TopState", ("Position", new Vector2(.1f, 0)), ("Rpm", 900f), ("Stability", .9f));
            object burst = Make("TopState", ("Position", new Vector2(-.1f, 0)), ("Burst", true));
            Phase("Battle");
            Call(arena, "Render", active, rival);
            var impact = Make("Impact", ("Point", Vector2.zero), ("Impulse", .17f), ("A", 0), ("B", 1));
            // A collision should activate authored pooled effects, not allocate additional objects.
            string ringName = Model(catalog, "ImpactRing").name;
            string sparkName = Model(catalog, "SparkBurst").name;
            int pooledChildren = arena.transform.childCount;
            for (int i = 0; i < 40; i++) Call(arena, "Impact", impact);
            Assert.That(arena.transform.childCount, Is.EqualTo(pooledChildren));
            Assert.That(arena.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf &&
                t.name.StartsWith(ringName, StringComparison.Ordinal)), Is.True);
            Assert.That(arena.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf &&
                t.name.StartsWith(sparkName, StringComparison.Ordinal)), Is.True);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(arena.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf &&
                (t.name.StartsWith(ringName, StringComparison.Ordinal) ||
                 t.name.StartsWith(sparkName, StringComparison.Ordinal))), Is.False);
            Call(arena, "Render", burst, rival);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(parts.Zip(bases, (p, start) => Vector3.Distance(p.localPosition, start)).Max(), Is.GreaterThan(.1f));
            Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>().enabled, Is.False);
            for (int i = 0; i < parts.Length; i++) Assert.That(parts[i].localScale, Is.EqualTo(scales[i]));

            Phase("Replay");
            Call(arena, "SetReplayTime", 0f);
            Call(arena, "Render", active, rival);
            yield return null;
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(Vector3.Distance(parts[i].localPosition, bases[i]), Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(parts[i].localRotation, Quaternion.identity), Is.LessThan(.01f));
            }
            Call(arena, "SetReplayTime", 2f);
            Call(arena, "Render", burst, rival);
            yield return null;
            var paused = parts.Select(p => p.localPosition).ToArray();
            yield return new WaitForSecondsRealtime(.2f);
            for (int i = 0; i < parts.Length; i++) Assert.That(parts[i].localPosition, Is.EqualTo(paused[i]));

            Call(arena, "SetReducedMotion", true);
            Phase("Battle");
            Call(arena, "Render", active, rival);
            yield return null;
            Vector3 wide = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            Call(arena, "Impact", impact);
            Phase("Results", 1);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Vector3.Distance(camera.transform.position, wide), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(camera.transform.rotation, rotation), Is.LessThan(.01f));
            // Reduced motion emits no moving sparks or flash; stationary ring may appear.
            Assert.That(arena.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf &&
                (t.name.StartsWith(sparkName, StringComparison.Ordinal) ||
                 t.name.StartsWith(Model(catalog, "ImpactFlash").name, StringComparison.Ordinal))), Is.False);
            Call(arena, "SetVisible", false);
            Assert.That(arena.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf), Is.False);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
