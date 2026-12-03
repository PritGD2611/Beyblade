using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class IndexedLivePlayfieldTests
    {
        Scene original,scene;
        GameObject[] previousCameras=Array.Empty<GameObject>();
        Camera camera;
        Component arena;
        Object catalog;
        Color ambient;
        static Type T(string name)=>AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>a.GetType("BeybladeCombat."+name,false)).First(t=>t!=null);
        static object Get(object target,string name)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var field=target.GetType().GetField(name,flags);
            return field!=null?field.GetValue(target):target.GetType().GetProperty(name,flags).GetValue(target);
        }
        static object Call(object target,string name,params object[] args)
        {
            var method=target.GetType().GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)
                .Single(m=>m.Name==name&&m.GetParameters().Length==args.Length&&
                    m.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(x=>x));
            return method.Invoke(target,args);
        }
        object Def(string field,string id)=>((Array)Get(catalog,field)).Cast<object>().Single(x=>(string)Get(x,"Id")==id);
        Array Parts()
        {
            var result=Array.CreateInstance(T("TopPart"),3);
            result.SetValue(Def("Parts","blade_ember"),0);
            result.SetValue(Def("Parts","ratchet_standard"),1);
            result.SetValue(Def("Parts","tip_ball"),2);
            return result;
        }
        object State(Vector2 position,bool outOfBounds=false)
        {
            var s=Activator.CreateInstance(T("TopState"));
            var type=s.GetType();
            type.GetField("Position").SetValue(s,position);
            type.GetField("Rpm").SetValue(s,outOfBounds?0f:5000f);
            type.GetField("Grounded").SetValue(s,true);
            type.GetField("Out").SetValue(s,outOfBounds);
            return s;
        }
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            original=SceneManager.GetActiveScene();
            ambient=RenderSettings.ambientLight;
            scene=SceneManager.CreateScene("IndexedLivePlayfield_"+Guid.NewGuid().ToString("N"));
            Assert.IsTrue(SceneManager.SetActiveScene(scene));
            previousCameras=GameObject.FindGameObjectsWithTag("MainCamera");
            foreach(var old in previousCameras)old.tag="Untagged";
            var node=new GameObject("Live playfield camera",typeof(Camera));
            node.tag="MainCamera";camera=node.GetComponent<Camera>();
            if(!Object.FindAnyObjectByType<AudioListener>())node.AddComponent<AudioListener>();
            catalog=Resources.Load("CombatCatalog",T("CombatCatalog"));
            Assert.IsNotNull(catalog);
            arena=new GameObject("Live playfield arena").AddComponent(T("ArenaPresentation"));
            Call(arena,"Initialize",catalog);
            var parts=Parts();
            var loadouts=Array.CreateInstance(parts.GetType(),8);
            for(int i=0;i<8;i++)loadouts.SetValue(parts,i);
            Call(arena,"Build",Def("Stadiums","bank"),loadouts);
            arena.GetType().GetField("CameraShake").SetValue(arena,false);
            Phase("Battle");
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
            RenderSettings.ambientLight=ambient;
        }
        void Phase(string value,int winner=-1)=>Call(arena,"SetCameraPhase",Enum.Parse(T("ArenaCameraPhase"),value),winner);
        void Playfield(Rect rect)=>Call(arena,"SetIndexedLivePlayfield",rect);
        void Tick(float dt=0f)
        {
            Call(arena,"TickIndexedCamera",dt);
            Call(arena,"LayoutIndexedLabels");
        }
        Transform[] Roots()=>((Array)Get(arena,"_indexed")).Cast<object>().Select(v=>(Transform)Get(v,"Root")).ToArray();
        void Render(float offset=0f,bool outlier=false)
        {
            var states=Array.CreateInstance(T("TopState"),8);
            var eliminated=new bool[8];
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI/4;
                var p=new Vector2(Mathf.Cos(angle)*.39f+offset,Mathf.Sin(angle)*.39f);
                bool outside=i==7&&outlier;
                if(outside){p=new Vector2(.73f,-.18f);eliminated[i]=true;}
                states.SetValue(State(p,outside),i);
            }
            Call(arena,"Render",states,eliminated);
        }
        Rect Relative(float left,float bottom,float right,float top)
        {
            Rect p=camera.pixelRect;
            return Rect.MinMaxRect(p.xMin+left*p.width,p.yMin+bottom*p.height,p.xMin+right*p.width,p.yMin+top*p.height);
        }
        void AssertInside(Vector3 world,Rect safe,string context)
        {
            var p=camera.WorldToScreenPoint(world);
            Assert.That(p.z,Is.InRange(camera.nearClipPlane,camera.farClipPlane),context);
            Assert.That(p.x,Is.InRange(safe.xMin-.02f,safe.xMax+.02f),context+" x");
            Assert.That(p.y,Is.InRange(safe.yMin-.02f,safe.yMax+.02f),context+" y");
        }
        void AssertBodies(Rect safe)
        {
            foreach(var root in Roots())
            {
                AssertInside(root.position,safe,root.name);
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    var b=renderer.bounds;
                    for(int x=-1;x<=1;x+=2)
                    for(int y=-1;y<=1;y+=2)
                    for(int z=-1;z<=1;z+=2)
                        AssertInside(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)),safe,root.name+" mesh");
                }
            }
        }
        void AssertRim(Rect safe)
        {
            var stadium=Get(arena,"_stadium");
            float r=(float)Get(stadium,"Radius")*10f;
            float y=(float)Call(arena,"DebugSurfaceHeight",r)+(float)Get(stadium,"WallHeight")*10f;
            for(int i=0;i<48;i++)
            {
                float a=i*Mathf.PI*2/48;
                AssertInside(new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a)),safe,"actual rim");
            }
        }
        void AssertLabels(Rect safe)
        {
            var placed=(bool[])Get(arena,"_labelPlaced");
            var rects=(Rect[])Get(arena,"_labelRects");
            Assert.That(placed.Count(x=>x),Is.GreaterThan(0),"At least one actual label must remain visible");
            for(int i=0;i<placed.Length;i++)
                if(placed[i])Assert.IsTrue(safe.Contains(rects[i].min)&&safe.Contains(rects[i].max),"label "+i+" overlaps HUD exclusion");
        }
        [UnityTest]
        public IEnumerator FixedAndReducedMotionFitRimAndRealRenderBoundsInsideAsymmetricPlayfield()
        {
            // Emulate a non-full camera viewport (locked-aspect intersection)
            // without changing the operating system window or display settings.
            camera.rect=new Rect(.12f,.06f,.76f,.88f);
            camera.aspect=camera.pixelRect.width/camera.pixelRect.height;
            Call(arena,"SetReducedMotion",true);
            Render(outlier:true);
            var positions=Roots().Select(r=>r.position).ToArray();
            Rect requested=Relative(-.1f,.51f,.86f,.90f);
            Rect actual=Relative(0,.51f,.86f,.90f);
            Playfield(requested);
            Tick();
            AssertBodies(actual);AssertRim(actual);AssertLabels(actual);
            Assert.That(Roots().Select(r=>r.position),Is.EqualTo(positions));
            // Change the HUD bounds abruptly while reduced motion remains on.
            actual=Relative(.17f,.40f,.92f,.83f);
            Playfield(actual);Tick();
            AssertBodies(actual);AssertRim(actual);AssertLabels(actual);
            Call(arena,"SetReducedMotion",false);
            Call(arena,"SetDynamicCamera",false);
            Tick();
            AssertBodies(actual);AssertRim(actual);
            yield return null;
        }
        [UnityTest]
        public IEnumerator DynamicFollowExpandsImmediatelyAndNonLiveOrInvalidRectUsesLegacyFit()
        {
            Call(arena,"SetReducedMotion",false);
            Call(arena,"SetDynamicCamera",true);
            Call(arena,"SetFollowLocal",true);
            Render();
            Rect safe=Relative(.27f,.48f,.73f,.83f);
            Playfield(safe);Tick(.016f);
            AssertBodies(safe);AssertLabels(safe);
            Render(.20f,true);
            // A changed group and asymmetric HUD must fit even with zero
            // smoothing delta, not only after an animation settles.
            safe=Relative(.20f,.55f,.79f,.91f);
            Playfield(safe);Tick();
            AssertBodies(safe);AssertLabels(safe);
            var live=camera.transform.position;
            Playfield(default);Call(arena,"SetFollowLocal",false);Tick();
            var legacy=camera.transform.position;
            Assert.That(Vector3.Distance(live,legacy),Is.GreaterThan(.01f));
            Playfield(new Rect(1,1,1,1));Tick();
            Assert.That(camera.transform.position,Is.EqualTo(legacy));
            Playfield(new Rect(float.NaN,0,100,100));Tick();
            Assert.That(camera.transform.position,Is.EqualTo(legacy));
            foreach(string phase in new[]{"Launch","Replay","Results"})
            {
                Phase(phase,phase=="Results"?0:-1);
                Playfield(default);Call(arena,"SetFollowLocal",false);Tick();
                Vector3 baseline=camera.transform.position;
                Playfield(safe);Call(arena,"SetFollowLocal",false);Tick();
                Assert.That(camera.transform.position,Is.EqualTo(baseline),phase+" must ignore live HUD bounds");
            }
            Call(arena,"SetResultInspection",true,-1);
            Tick();
            AssertRim(camera.pixelRect);
            Call(arena,"SetResultInspection",false,-1);
            yield return null;
        }
    }
}
