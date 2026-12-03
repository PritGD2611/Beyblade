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
    // The test asmdef cannot directly reference Assembly-CSharp. Exercise public
    // presentation/audio APIs via reflection and use the real imported catalog.
    public sealed class SeventhPassInspectionTests
    {
        Scene original, scene;
        GameObject[] previousCameras=Array.Empty<GameObject>();
        Color ambient;
        float volume;
        Camera camera;
        Component arena,audio;
        Object catalog;

        static Type GameType(string name)
        {
            var type=AppDomain.CurrentDomain.GetAssemblies()
                .Select(a=>a.GetType("BeybladeCombat."+name,false)).FirstOrDefault(t=>t!=null);
            Assert.That(type,Is.Not.Null,name);
            return type;
        }
        static object Get(object obj,string name)
        {
            var field=obj.GetType().GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if(field!=null)return field.GetValue(obj);
            var property=obj.GetType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance);
            Assert.That(property,Is.Not.Null,name);
            return property.GetValue(obj);
        }
        static object Call(object obj,string name,params object[] args)
        {
            var method=obj.GetType().GetMethods(BindingFlags.Public|BindingFlags.Instance)
                .SingleOrDefault(m=>m.Name==name&&m.GetParameters().Length==args.Length&&
                    m.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(x=>x));
            Assert.That(method,Is.Not.Null,name);
            return method.Invoke(obj,args);
        }
        static object Make(string name,params (string,object)[] values)
        {
            var instance=Activator.CreateInstance(GameType(name));
            foreach(var entry in values)instance.GetType().GetField(entry.Item1).SetValue(instance,entry.Item2);
            return instance;
        }
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            original=SceneManager.GetActiveScene();
            ambient=RenderSettings.ambientLight;volume=AudioListener.volume;
            scene=SceneManager.CreateScene("SeventhInspection_"+Guid.NewGuid().ToString("N"));
            Assert.That(SceneManager.SetActiveScene(scene),Is.True);
            previousCameras=GameObject.FindGameObjectsWithTag("MainCamera");
            foreach(var old in previousCameras)old.tag="Untagged";
            var camObj=new GameObject("Inspection test camera",typeof(Camera));
            camObj.tag="MainCamera";camera=camObj.GetComponent<Camera>();camera.aspect=5f/3f;
            if(!Object.FindAnyObjectByType<AudioListener>())camObj.AddComponent<AudioListener>();
            new GameObject("Inspection test light",typeof(Light)).GetComponent<Light>().type=LightType.Directional;
            catalog=Resources.Load("CombatCatalog",GameType("CombatCatalog"));
            Assert.That(catalog!=null,Is.True);
            var root=new GameObject("Inspection test presentation");
            arena=root.AddComponent(GameType("ArenaPresentation"));Call(arena,"Initialize",catalog);
            audio=root.AddComponent(GameType("BattleAudio"));Call(audio,"Initialize");
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(original.IsValid()&&original.isLoaded)SceneManager.SetActiveScene(original);
            foreach(var old in previousCameras)if(old)old.tag="MainCamera";
            if(scene.IsValid()&&scene.isLoaded)
            {
                var unload=SceneManager.UnloadSceneAsync(scene);
                if(unload!=null)yield return unload;
            }
            RenderSettings.ambientLight=ambient;AudioListener.volume=volume;
        }
        object Def(string field,string id)=>((Array)Get(catalog,field)).Cast<object>().Single(x=>(string)Get(x,"Id")==id);
        Array Parts(params string[] ids)
        {
            var list=Array.CreateInstance(GameType("TopPart"),ids.Length);
            for(int i=0;i<ids.Length;i++)list.SetValue(Def("Parts",ids[i]),i);
            return list;
        }
        void Build(string stadium="attack")=>Call(arena,"Build",Def("Stadiums",stadium),
            Parts("blade_ember","ratchet_standard","tip_ball"),Parts("blade_aegis","ratchet_anchor","tip_flat"));
        Transform Stage=>arena.transform.Find("Arena Presentation");
        Transform A=>Stage.Find("Player");
        Transform B=>Stage.Find("Opponent");
        object State(Vector2 p,float rpm=900,bool burst=false,bool outside=false)=>Make("TopState",
            ("Position",p),("Rpm",rpm),("Grounded",true),("Burst",burst),("Out",outside));
        void Phase(string phase,int winner=-1)=>Call(arena,"SetCameraPhase",Enum.Parse(GameType("ArenaCameraPhase"),phase),winner);
        void Inspect(bool enabled,int slot=-1)=>Call(arena,"SetResultInspection",enabled,slot);
        bool Active=>(bool)Get(arena,"ResultInspectionActive");
        static Vector3[] PartPositions(Transform root)=>root.Cast<Transform>().Select(t=>t.localPosition).ToArray();
        static Quaternion[] PartRotations(Transform root)=>root.Cast<Transform>().Select(t=>t.localRotation).ToArray();

        void AssertFit(params Transform[] roots)
        {
            foreach(var root in roots)
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                var b=renderer.bounds;
                for(int x=-1;x<=1;x+=2)
                for(int y=-1;y<=1;y+=2)
                for(int z=-1;z<=1;z+=2)
                {
                    Vector3 p=camera.WorldToViewportPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));
                    Assert.That(p.z,Is.GreaterThan(camera.nearClipPlane),renderer.name);
                    Assert.That(p.x,Is.InRange(.17f,.83f),renderer.name+" x");
                    Assert.That(p.y,Is.InRange(.17f,.83f),renderer.name+" y");
                }
            }
        }

        void AssertRimFit()
        {
            var spec=Get(arena,"_stadium");
            float radius=(float)Get(spec,"Radius")*10f;
            float height=(float)Call(arena,"DebugSurfaceHeight",radius)+(float)Get(spec,"WallHeight")*10f;
            for(int i=0;i<48;i++)
            {
                float angle=i*2*Mathf.PI/48;
                var p=camera.WorldToViewportPoint(new Vector3(radius*Mathf.Cos(angle),height,radius*Mathf.Sin(angle)));
                Assert.That(p.z,Is.GreaterThan(camera.nearClipPlane));
                Assert.That(p.x,Is.InRange(.08f,.92f),"Rim x");
                Assert.That(p.y,Is.InRange(.08f,.92f),"Rim y");
            }
        }

        [UnityTest]
        public IEnumerator IndexedInspectionFitsRecordedRookieClusterAndOutlyingRootsWhilePaused()
        {
            // Terminal coordinates from Candidate5's real failed Rookie final
            // replay ff6763d8f6e44cf4894e67c419268e08 (bank, four competitors).
            var stadium=Def("Stadiums","bank");
            var parts=new[]{
                Parts("blade_zephyr","ratchet_feather","tip_needle"),
                Parts("blade_nova","ratchet_standard","tip_ball"),
                Parts("blade_aegis","ratchet_standard","tip_flat"),
                Parts("blade_zephyr","ratchet_standard","tip_ball")};
            var loadouts=Array.CreateInstance(parts[0].GetType(),parts.Length);
            for(int i=0;i<parts.Length;i++)loadouts.SetValue(parts[i],i);
            Call(arena,"Build",stadium,loadouts);
            yield return null;
            Phase("Battle");
            var states=Array.CreateInstance(GameType("TopState"),4);
            states.SetValue(State(new Vector2(-.0023560375f,.037202638f),1857.484375f),0);
            states.SetValue(State(new Vector2(.018553494f,.044626404f),0),1);
            states.SetValue(State(new Vector2(-.003206028f,-.057429809f),0),2);
            states.SetValue(State(new Vector2(.001941249f,-.034680638f),0),3);
            var eliminated=new[]{false,true,true,true};
            Call(arena,"Render",states,eliminated);
            Phase("Results",0);
            Call(arena,"SetReducedMotion",true);
            Call(arena,"SetPresentationPaused",true);
            var roots=new[]{A,B,Stage.Find("Competitor 3"),Stage.Find("Competitor 4")};
            Assert.That(roots.All(r=>r!=null),Is.True);
            foreach(float aspect in new[]{16f/9f,.75f,32f/9f})
            {
                camera.aspect=aspect;
                Inspect(true);
                Assert.That(Active,Is.True);
                Assert.That(Get(arena,"ResultInspectionSlot"),Is.EqualTo(-1));
                // Check actual projection synchronously, before any LateUpdate.
                AssertFit(roots);
                AssertRimFit();
                float wideHeight=camera.transform.position.y;
                Inspect(true,3);
                Assert.That(Get(arena,"ResultInspectionSlot"),Is.EqualTo(3));
                AssertFit(roots[3]);
                Assert.That(camera.transform.position.y,Is.LessThan(wideHeight),"Single-slot focus retains its closer framing");
                Inspect(true);
                AssertRimFit();
            }
            // Exercise a real visual ring-out root beyond the arena, not a
            // fabricated victory: keep the supplied terminal position intact.
            states.SetValue(State(new Vector2(.72f,-.17f),0,outside:true),3);
            Call(arena,"Render",states,eliminated);
            camera.aspect=16f/9f;
            var positions=roots.Select(r=>r.position).ToArray();
            Inspect(true);
            AssertFit(roots);
            AssertRimFit();
            Assert.That(roots.Select(r=>r.position),Is.EqualTo(positions),"Inspection never moves recorded roots");
            yield return null;
            AssertFit(roots);
            AssertRimFit();
            Assert.That(roots.Select(r=>r.position),Is.EqualTo(positions));
            Inspect(false);
            Assert.That(Active,Is.False);
            Call(arena,"SetPresentationPaused",false);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator FinalInspection_FramesActualBurstAndRingOutGeometry_AndResets()
        {
            Build();yield return null;
            Phase("Battle");
            var a=State(new Vector2(-.36f,-.1f),0,burst:true);
            var b=State(new Vector2(.52f,.12f),0,outside:true);
            Call(arena,"Render",a,b);
            Vector3 rootA=A.position,rootB=B.position;
            // No inspection without an actual Results phase.
            Inspect(true);Assert.That(Active,Is.False);
            Phase("Results",0);
            Inspect(true);
            Assert.That(Active,Is.True);
            Assert.That((int)Get(arena,"ResultInspectionSlot"),Is.EqualTo(-1));
            Assert.That(A.position,Is.EqualTo(rootA));Assert.That(B.position,Is.EqualTo(rootB));
            Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>().enabled,Is.True);
            Assert.That(Stage.Find("Slot B marker").GetComponent<LineRenderer>().enabled,Is.True);
            var markers=Stage.Find("Slot B marker");
            Assert.That(markers.position.y,Is.EqualTo(B.position.y+.025f).Within(.001f));
            AssertFit(A,B);
            AssertRimFit();
            var meshIds=A.GetComponentsInChildren<MeshFilter>().Concat(B.GetComponentsInChildren<MeshFilter>())
                .Select(f=>f.sharedMesh).ToArray();
            Assert.That(meshIds.All(m=>m!=null),Is.True);
            var partPositions=PartPositions(A);var rotations=PartRotations(A);
            Vector3 wide=camera.transform.position;Quaternion orientation=camera.transform.rotation;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Vector3.Distance(camera.transform.position,wide),Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(camera.transform.rotation,orientation),Is.LessThan(.01f));
            CollectionAssert.AreEqual(partPositions,PartPositions(A));
            CollectionAssert.AreEqual(rotations,PartRotations(A));
            // An explicit selection works with reduced motion; it does not animate.
            Call(arena,"SetReducedMotion",true);Inspect(true,1);
            Assert.That((int)Get(arena,"ResultInspectionSlot"),Is.EqualTo(1));
            AssertFit(B);
            Assert.That(Vector3.Distance(wide,camera.transform.position),Is.GreaterThan(.1f));
            camera.aspect=.75f;Inspect(true);yield return null;AssertFit(A,B);AssertRimFit();
            CollectionAssert.AreEqual(meshIds,A.GetComponentsInChildren<MeshFilter>().Concat(B.GetComponentsInChildren<MeshFilter>())
                .Select(f=>f.sharedMesh).ToArray());
            Inspect(false);
            Assert.That(Active,Is.False);
            Assert.That(Stage.Find("Slot A marker").GetComponent<LineRenderer>().enabled,Is.False);
            Assert.That(Stage.Find("Slot B marker").GetComponent<LineRenderer>().enabled,Is.False);
            Inspect(true);Phase("Replay");Assert.That(Active,Is.False);
            Phase("Results",0);Inspect(true);Call(arena,"SetVisible",false);
            Assert.That(Active,Is.False);
            Call(arena,"SetVisible",true);Inspect(true);Build("bank");yield return null;
            Assert.That(Active,Is.False);Assert.That((int)Get(arena,"ResultInspectionSlot"),Is.EqualTo(-1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ReplayAndReducedMotion_AreIndependentOfSeekHistoryAndWallClock()
        {
            Build();yield return null;
            var alive=State(new Vector2(-.1f,.02f));
            var broken=State(new Vector2(-.2f,.1f),0,burst:true);
            var rival=State(new Vector2(.2f,.02f));
            Phase("Battle");Call(arena,"Render",alive,rival);
            var assembled=PartPositions(A);
            Call(arena,"Render",broken,rival);
            Call(arena,"SetReducedMotion",true);
            var separated=PartPositions(A);
            Assert.That(separated.Zip(assembled,(x,y)=>Vector3.Distance(x,y)).Max(),Is.GreaterThan(.2f));
            Call(arena,"SetReducedMotion",false);
            yield return null;
            CollectionAssert.AreEqual(separated,PartPositions(A),"Disabling reduced motion must not rewind a settled burst");
            Phase("Replay");
            Call(arena,"SetReplayTime",8f);Call(arena,"Render",broken,rival);
            yield return null;
            var pos=camera.transform.position;var rot=camera.transform.rotation;var poses=PartPositions(A);
            Call(arena,"SetReplayTime",0f);Call(arena,"Render",alive,rival);
            yield return null;
            CollectionAssert.AreEqual(assembled,PartPositions(A));
            Call(arena,"SetReplayTime",8f);Call(arena,"Render",broken,rival);yield return null;
            CollectionAssert.AreEqual(poses,PartPositions(A));
            Assert.That(Vector3.Distance(camera.transform.position,pos),Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(camera.transform.rotation,rot),Is.LessThan(.01f));
            Call(arena,"SetReplayPaused",true);
            var impact=Make("Impact",("Point",Vector2.zero),("Impulse",.17f),("A",0),("B",1));
            Call(arena,"Impact",impact);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Vector3.Distance(camera.transform.position,pos),Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(camera.transform.rotation,rot),Is.LessThan(.01f));
            CollectionAssert.AreEqual(poses,PartPositions(A));
            Assert.That(arena.transform.Cast<Transform>().Any(t=>t!=Stage&&t.gameObject.activeSelf),Is.False);
            Call(arena,"SetReplayPaused",false);Call(arena,"Impact",impact);
            Assert.That(arena.transform.Cast<Transform>().Any(t=>t!=Stage&&t.gameObject.activeSelf),Is.True);
            Call(arena,"SetReplayTime",7f); // direct backward seek clears transient effects
            Assert.That(arena.transform.Cast<Transform>().Any(t=>t!=Stage&&t.gameObject.activeSelf),Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        AudioSource Voice(string field)=>(AudioSource)Get(audio,field);
        AudioClip Clip(string field)=>(AudioClip)Get(audio,field);
        [UnityTest]
        public IEnumerator ReplayAudio_ClearsLiveTails_PausesCollisionOnly_AndRestartsLive()
        {
            var spin=Voice("_spin");var cue=Voice("_source");var contact=Voice("_contactVoice");
            var landing=Voice("_landingVoice");var ui=Voice("_uiVoice");var music=Voice("_music");
            var live=State(Vector2.zero);
            Call(audio,"Launch");Call(audio,"UpdateMotion",live,live);
            Assert.That(spin.volume,Is.GreaterThan(0));
            Call(audio,"Impact",.15f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            Call(audio,"EnterReplay");
            Assert.That((bool)Get(audio,"ReplayMode"),Is.True);
            Assert.That(spin.volume,Is.Zero);
            Assert.That(spin.isPlaying||cue.isPlaying||contact.isPlaying||landing.isPlaying,Is.False);
            Assert.That(music.clip,Is.EqualTo(Clip("_menuMusic")));
            // Live methods cannot restart gameplay audio while replaying.
            Call(audio,"ResumeSpin");Call(audio,"Launch");Call(audio,"UpdateMotion",live,live);
            Call(audio,"Finish",0,0,false);
            Assert.That(spin.volume,Is.Zero);Assert.That(cue.isPlaying,Is.False);
            Call(audio,"Impact",.06f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_impact")));
            Call(audio,"SetReplayPaused",true);
            Assert.That((bool)Get(audio,"ReplayPaused"),Is.True);
            Assert.That(contact.isPlaying,Is.False);
            contact.clip=null;Call(audio,"Impact",.15f);
            Assert.That(contact.clip==null,Is.True,"Paused replay ignores recorded collisions");
            Call(audio,"UiClick");Assert.That(ui.clip,Is.EqualTo(Clip("_click")));
            Call(audio,"SetReplayPaused",true);
            Call(audio,"SetReplayPaused",false);Call(audio,"Impact",.15f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            Call(audio,"StopTransientEffects"); // seek preserves replay mode
            Assert.That((bool)Get(audio,"ReplayMode"),Is.True);
            Assert.That(contact.isPlaying,Is.False);
            Call(audio,"ExitReplay");
            Assert.That((bool)Get(audio,"ReplayMode"),Is.False);
            Assert.That((bool)Get(audio,"ReplayPaused"),Is.False);
            Call(audio,"Launch");Call(audio,"UpdateMotion",live,live);
            Assert.That(cue.clip,Is.EqualTo(Clip("_launch")));
            Assert.That(music.clip,Is.EqualTo(Clip("_battleMusic")));
            Assert.That(spin.volume,Is.GreaterThan(0));
            Assert.That(audio.GetComponents<AudioSource>().Length,Is.EqualTo(6));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
