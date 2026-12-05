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
    public sealed class NinthPassVenueTests
    {
        Scene previous, scene;
        GameObject[] mainCameras;
        Camera camera, preview;
        Component cameraData, previewData, arena;
        Object catalog;
        Color ambient;
        static Type GameType(string name) => Type.GetType("BeybladeCombat."+name+", Assembly-CSharp",true);
        static object Get(object obj,string name)
        {
            var t=obj.GetType();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var p=t.GetProperty(name,flags);
            return p!=null?p.GetValue(obj):t.GetField(name,flags).GetValue(obj);
        }
        static object Call(object obj,string name,params object[] args)
        {
            var m=obj.GetType().GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                .Single(x=>x.Name==name&&x.GetParameters().Length==args.Length&&
                    x.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(v=>v));
            return m.Invoke(obj,args);
        }
        static int VolumeMask(Component data) => ((LayerMask)Get(data,"volumeLayerMask")).value;
        static void VolumeMask(Component data,int mask) =>
            data.GetType().GetProperty("volumeLayerMask").SetValue(data,(LayerMask)mask);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previous=SceneManager.GetActiveScene();
            scene=SceneManager.CreateScene("Venue isolated "+Guid.NewGuid().ToString("N"));
            Assert.IsTrue(SceneManager.SetActiveScene(scene));
            ambient=RenderSettings.ambientLight;
            mainCameras=GameObject.FindGameObjectsWithTag("MainCamera");
            foreach(var old in mainCameras)old.tag="Untagged";
            camera=new GameObject("Venue test camera",typeof(Camera)).GetComponent<Camera>();
            camera.tag="MainCamera";
            camera.allowHDR=true;camera.aspect=5f/3f;
            if(!Object.FindAnyObjectByType<AudioListener>())camera.gameObject.AddComponent<AudioListener>();
            preview=new GameObject("Unrendered test equipment preview",typeof(Camera)).GetComponent<Camera>();
            preview.enabled=false;preview.cullingMask=1<<31;
            var dataType=AppDomain.CurrentDomain.GetAssemblies()
                .Select(a=>a.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData"))
                .FirstOrDefault(t=>t!=null);
            Assert.NotNull(dataType,"This project requires the installed URP camera data type");
            cameraData=camera.gameObject.GetComponent(dataType)??camera.gameObject.AddComponent(dataType);
            previewData=preview.gameObject.GetComponent(dataType)??preview.gameObject.AddComponent(dataType);
            dataType.GetProperty("renderPostProcessing").SetValue(cameraData,true);
            VolumeMask(cameraData,1);VolumeMask(previewData,1<<31);
            catalog=Resources.Load("CombatCatalog",GameType("CombatCatalog"));
            Assert.NotNull(catalog);
            arena=new GameObject("Venue test presentation").AddComponent(GameType("ArenaPresentation"));
            Call(arena,"Initialize",catalog);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(mainCameras!=null)foreach(var old in mainCameras)if(old)old.tag="MainCamera";
            if(scene.IsValid()&&scene.isLoaded)
            {
                var op=SceneManager.UnloadSceneAsync(scene);
                if(op!=null)yield return op;
            }
        }

        object Definition(string collection,string id)=>((Array)Get(catalog,collection)).Cast<object>()
            .Single(x=>(string)Get(x,"Id")==id);
        Array Parts(params string[] ids)
        {
            var a=Array.CreateInstance(GameType("TopPart"),ids.Length);
            for(int i=0;i<ids.Length;i++)a.SetValue(Definition("Parts",ids[i]),i);
            return a;
        }
        float Build(string id)
        {
            var stadium=Definition("Stadiums",id);
            Call(arena,"Build",stadium,Parts("blade_ember","ratchet_standard","tip_ball"),
                Parts("blade_aegis","ratchet_anchor","tip_flat"));
            return (float)Get(Get(stadium,"Spec"),"Radius")*10f;
        }
        Transform Stage=>arena.transform.Find("Arena Presentation");
        Transform Venue=>Stage.Find("Arena Venue");
        object State(Vector2 p,float height)
        {
            var state=Activator.CreateInstance(GameType("TopState"));
            var t=state.GetType();
            t.GetField("Position").SetValue(state,p);
            t.GetField("Height").SetValue(state,height);
            t.GetField("Rpm").SetValue(state,900f);
            t.GetField("Stability").SetValue(state,.9f);
            return state;
        }
        void Phase(string phase,int winner=-1)=>Call(arena,"SetCameraPhase",Enum.Parse(GameType("ArenaCameraPhase"),phase),winner);

        [UnityTest]
        public IEnumerator ResultViewportShowsActualWinnerAndRestoresCameraOnEveryExit()
        {
            Build("standard");Phase("Battle");
            Call(arena,"Render",State(new Vector2(.12f,.08f),0),State(new Vector2(-.13f,-.09f),0));
            yield return null;
            Rect original=camera.rect;int mask=camera.cullingMask;float scale=Time.timeScale;
            var a=Stage.Find("Player");var b=Stage.Find("Opponent");var posA=a.position;var posB=b.position;
            Call(arena,"SetResultViewport",true);Assert.IsFalse((bool)Get(arena,"ResultViewportActive"));
            Phase("Results",0);Call(arena,"SetResultViewport",true);yield return null;
            Assert.IsTrue((bool)Get(arena,"ResultViewportActive"));Assert.AreEqual(.43f,camera.rect.width,.001f);
            var center=camera.WorldToViewportPoint(a.position);Assert.Greater(center.z,0);
            Assert.That(center.x,Is.InRange(.1f,.9f));Assert.That(center.y,Is.InRange(.1f,.9f));
            Assert.AreEqual(posA,a.position);Assert.AreEqual(posB,b.position);Assert.AreEqual(scale,Time.timeScale);Assert.AreEqual(mask,camera.cullingMask);
            Call(arena,"SetResultInspection",true,-1);Assert.AreEqual(original,camera.rect);
            Assert.IsFalse((bool)Get(arena,"ResultViewportActive"));Call(arena,"SetResultInspection",false,-1);
            Call(arena,"SetResultViewport",true);Phase("Replay");Assert.AreEqual(original,camera.rect);
            Phase("Results",0);Call(arena,"SetResultViewport",true);Call(arena,"SetVisible",false);
            Assert.AreEqual(original,camera.rect);Assert.IsFalse((bool)Get(arena,"ResultViewportActive"));
            LogAssert.NoUnexpectedReceived();
        }

        object Contact(Vector2 point,float impulse,bool wall=false)
        {
            var value=Activator.CreateInstance(GameType("Impact"));
            var t=value.GetType();
            t.GetField("Point").SetValue(value,point);t.GetField("Impulse").SetValue(value,impulse);
            t.GetField("A").SetValue(value,0);t.GetField("B").SetValue(value,wall?-1:1);
            return value;
        }

        [UnityTest]
        public IEnumerator PowerSurgeRendersOriginalVariantsAndRestoresWithoutSimulationChanges()
        {
            Build("standard");yield return null;Phase("Battle");
            Call(arena,"Render",State(new Vector2(-.12f,.05f),0),State(new Vector2(.13f,-.04f),0));
            yield return null;
            var surge=Get(arena,"_powerSurge");Assert.NotNull(surge);
            var a=Stage.Find("Player");var b=Stage.Find("Opponent");var posA=a.position;var posB=b.position;
            var mainMask=camera.cullingMask;var mainTarget=camera.targetTexture;int volumeMask=VolumeMask(cameraData);float scale=Time.timeScale;
            var captures=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../docs/vfx/QA/Phase5SurgeCaptures"));
            var variant=Call(surge,"ResolveVariant",0,-1);Assert.AreEqual("Fire Phoenix",Get(variant,"Name"));
            Assert.AreEqual("Astral Wings",Get(Call(surge,"ResolveVariant",1,-1),"Name"));
            Assert.IsTrue((bool)Call(arena,"TryPowerSurge",0,1,false));
            Assert.IsTrue((bool)Get(surge,"Active"));Assert.AreEqual(mainMask,camera.cullingMask);Assert.AreEqual(mainTarget,camera.targetTexture);
            Assert.AreEqual(volumeMask,VolumeMask(cameraData));Assert.AreEqual(scale,Time.timeScale);
            var studio=(GameObject)Get(surge,"_stage");var overlay=(GameObject)Get(surge,"_overlay");
            var privateCamera=(Camera)Get(surge,"_camera");var rt=(RenderTexture)Get(surge,"View");
            Assert.AreEqual(1<<29,privateCamera.cullingMask);Assert.AreSame(rt,privateCamera.targetTexture);Assert.IsTrue(rt.IsCreated());
            Assert.AreEqual(0,studio.GetComponentsInChildren<Collider>(true).Length);Assert.AreEqual(0,studio.GetComponentsInChildren<Rigidbody>(true).Length);
            Assert.IsFalse(overlay.GetComponent<CanvasGroup>().blocksRaycasts);
            var cloned=studio.transform.Find("Render-only top 0");
            CollectionAssert.AreEqual(a.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh),cloned.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh));
            int count=studio.GetComponentsInChildren<Transform>(true).Length;
            var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            try
            {
                foreach(var example in new[]{(name:"setup",t:.19f),(name:"charge",t:.95f),(name:"eruption",t:1.48f),(name:"phoenix",t:2.72f),(name:"release",t:3.43f)})
                {
                    float delta=Mathf.Max(0,example.t-(float)Get(surge,"Elapsed"));Call(surge,"Advance",delta);
                    yield return null;yield return null;
                    Assert.IsTrue((bool)Get(surge,"Active"),example.name);
                    RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                    if(System.IO.Directory.Exists(captures))System.IO.File.WriteAllBytes(System.IO.Path.Combine(captures,example.name+".png"),pixels.EncodeToPNG());
                    RenderTexture.active=old;
                    if(example.name=="phoenix"&&System.IO.Directory.Exists(captures))
                    {ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(captures,"phoenix-overlay.png"));yield return null;}
                }
                Call(surge,"Advance",1f);Assert.IsFalse((bool)Get(surge,"Active"));Assert.IsFalse(privateCamera.enabled);Assert.IsFalse(overlay.activeSelf);
                Assert.IsTrue((bool)Call(arena,"TryPowerSurge",1,2,false));Assert.AreSame(rt,Get(surge,"View"));
                Assert.AreEqual(count,studio.GetComponentsInChildren<Transform>(true).Length);
                Call(surge,"Advance",2.65f);yield return null;yield return null;
                Assert.AreEqual("Storm Dragon",Get(surge,"VariantName"));
                RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                if(System.IO.Directory.Exists(captures))System.IO.File.WriteAllBytes(System.IO.Path.Combine(captures,"dragon.png"),pixels.EncodeToPNG());
                RenderTexture.active=old;
                Call(arena,"SetPresentationPaused",true);Assert.IsFalse((bool)Get(surge,"Active"));Assert.IsFalse(studio.activeSelf);
                Call(arena,"SetPresentationPaused",false);
                Assert.IsTrue((bool)Call(arena,"TryPowerSurge",0,0,true));Call(surge,"Advance",2.45f);yield return null;
                Assert.AreEqual("Astral Wings",Get(surge,"VariantName"));
                Call(arena,"SetReducedMotion",true);Assert.IsFalse((bool)Get(surge,"Active"));
                Assert.IsFalse((bool)Call(arena,"TryPowerSurge",0,1,false));Call(arena,"SetReducedMotion",false);
                Assert.IsTrue((bool)Call(arena,"TryPowerSurge",0,1,false));Phase("Replay");Assert.IsFalse((bool)Get(surge,"Active"));
                Phase("Battle");Assert.IsTrue((bool)Call(arena,"TryPowerSurge",0,1,false));Call(arena,"SetVisible",false);
                Assert.IsFalse((bool)Get(surge,"Active"));Assert.AreEqual(scale,Time.timeScale);Assert.AreEqual(posA,a.position);Assert.AreEqual(posB,b.position);
                Assert.AreEqual(mainMask,camera.cullingMask);Assert.AreEqual(mainTarget,camera.targetTexture);
                LogAssert.NoUnexpectedReceived();
            }
            finally{RenderTexture.active=old;Object.Destroy(pixels);}
        }

        [UnityTest]
        public IEnumerator ImpactPresentationIsBoundedAndClearsAtLifecycleBoundaries()
        {
            float radius=Build("standard");yield return null;
            Phase("Battle");
            Call(arena,"Render",State(new Vector2(-.045f,0),0),State(new Vector2(.045f,0),0));
            yield return null;
            var fx=Get(arena,"_impactVfx");var particles=Get(arena,"_impactParticles");
            var post=Get(Get(arena,"_venue"),"Post");
            Assert.IsTrue((bool)Get(fx,"Ready"));
            Assert.IsTrue((bool)Get(particles,"Ready"));
            int objects=Stage.GetComponentsInChildren<Transform>(true).Length;
            float timeScale=Time.timeScale;
            var a=Stage.Find("Player").position;var b=Stage.Find("Opponent").position;
            Call(arena,"Impact",Contact(new Vector2(float.NaN,0),.14f));
            Assert.AreEqual(0,(int)Get(fx,"ActiveCount"));
            var captureDir=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../docs/vfx/QA/Phase4ImpactCaptures"));
            var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
            var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
            var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.aspect=1280f/720f;
                foreach(var example in new[]{(name:"light",impulse:.009f,wall:false),(name:"medium",impulse:.045f,wall:false),
                    (name:"heavy",impulse:.14f,wall:false),(name:"wall",impulse:.11f,wall:true)})
                {
                    Call(arena,"SetPresentationPaused",true);Call(arena,"SetPresentationPaused",false);
                    var point=example.wall?new Vector2(radius*.96f/10f,0):Vector2.zero;
                    Call(arena,"Impact",Contact(point,example.impulse,example.wall));
                    Assert.That((int)Get(fx,"ActiveCount"),Is.GreaterThan(0),example.name);
                    Assert.That((int)Get(particles,"ActiveSparkCount"),Is.GreaterThan(0),example.name);
                    Assert.That((int)Get(particles,"ActiveDustCount"),Is.GreaterThan(0),example.name);
                    if(example.name=="heavy")Assert.That((float)Get(post,"ImpactWeight"),Is.GreaterThan(0f));
                    else Assert.That((float)Get(post,"ImpactWeight"),Is.Zero);
                    yield return null;yield return null;
                    if(System.IO.Directory.Exists(captureDir))
                    {
                        RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureDir,example.name+".png"),pixels.EncodeToPNG());
                        RenderTexture.active=oldActive;
                    }
                }
                for(int i=0;i<64;i++)Call(arena,"Impact",Contact(Vector2.zero,.14f));
                Assert.AreEqual(objects,Stage.GetComponentsInChildren<Transform>(true).Length);
                Assert.That((int)Get(fx,"ActiveCount"),Is.LessThanOrEqualTo((int)Get(fx,"Capacity")));
                Assert.That((int)Get(particles,"ActiveSparkCount"),Is.LessThanOrEqualTo(72));
                Assert.That((int)Get(particles,"ActiveDustCount"),Is.LessThanOrEqualTo(18));
                Assert.AreEqual(a,Stage.Find("Player").position);Assert.AreEqual(b,Stage.Find("Opponent").position);
                Assert.AreEqual(timeScale,Time.timeScale);
                Call(arena,"SetPresentationPaused",true);
                Assert.AreEqual(0,(int)Get(fx,"ActiveCount"));
                Assert.AreEqual(0,(int)Get(particles,"ActiveSparkCount"));
                Assert.AreEqual(0,(int)Get(particles,"ActiveDustCount"));
                Assert.AreEqual(0f,(float)Get(post,"ImpactWeight"));
                Call(arena,"SetPresentationPaused",false);Phase("Replay");Call(arena,"SetReplayTime",2f);
                Call(arena,"Impact",Contact(Vector2.zero,.14f));
                Assert.AreEqual(0f,(float)Get(post,"ImpactWeight"));
                Call(arena,"SetReplayTime",1f);Assert.AreEqual(0,(int)Get(fx,"ActiveCount"));
                Assert.AreEqual(0,(int)Get(particles,"ActiveSparkCount"));
                Phase("Battle");Call(arena,"SetReducedMotion",true);
                Call(arena,"Impact",Contact(Vector2.zero,.14f));
                Assert.AreEqual(0f,(float)Get(post,"ImpactWeight"));
                Assert.AreEqual(0,(int)Get(particles,"ActiveSparkCount"));
                Assert.AreEqual(0,(int)Get(fx,"ActiveFlashCount"));
                Call(arena,"SetVisible",false);Assert.AreEqual(0,(int)Get(fx,"ActiveCount"));
                var controller=(Component)fx;
                var ownedLayers=Stage.Cast<Transform>().Where(t=>t.name.StartsWith("Impact core ")||
                    t.name.StartsWith("Impact floor wave ")||t.name.StartsWith("Impact vertical wave ")).ToArray();
                Assert.That(ownedLayers.Length,Is.GreaterThan(0));
                Object.Destroy(controller);yield return null;yield return null;
                Assert.That(ownedLayers.All(t=>t==null),Is.True,"Runtime controller destruction releases pooled layers");
                LogAssert.NoUnexpectedReceived();
            }
            finally{camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(pixels);}
        }

        object SpinPose(Vector2 position,Vector2 velocity,float rpm,float stability,float rotation,float scraping,bool grounded=true)
        {
            var state=State(position,grounded?0:.035f);
            var t=state.GetType();
            t.GetField("Velocity").SetValue(state,velocity);
            t.GetField("Rpm").SetValue(state,rpm);
            t.GetField("Stability").SetValue(state,stability);
            t.GetField("Rotation").SetValue(state,rotation);
            t.GetField("Grounded").SetValue(state,grounded);
            t.GetField("ScrapingTime").SetValue(state,scraping);
            t.GetField("BurstStress").SetValue(state,1-stability);
            return state;
        }

        [UnityTest]
        public IEnumerator TopPresentationKeepsImportedGeometryAndRespectsBattleLifecycle()
        {
            Build("standard");yield return null;
            var player=Stage.Find("Player");var opponent=Stage.Find("Opponent");
            var playerMeshes=player.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh).ToArray();
            var rivalMeshes=opponent.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh).ToArray();
            var renderers=(Renderer[])Get(arena,"_renderersA");
            Assert.That(renderers.All(r=>r.transform.IsChildOf(player)),Is.True);
            Assert.NotNull(Get(arena,"_topMaterials"));Assert.NotNull(Get(arena,"_contactSparks"));Assert.NotNull(Get(arena,"_teamMarkers"));
            var direction=GameType("SpinDirection");
            Call(arena,"SetSpinDirections",Enum.Parse(direction,"Left"),Enum.Parse(direction,"Right"));
            Assert.AreEqual(-1f,(float)Get(arena,"_spinSignA"));Assert.AreEqual(1f,(float)Get(arena,"_spinSignB"));
            Phase("Battle");
            for(int i=0;i<12;i++)
            {
                Call(arena,"Render",SpinPose(new Vector2(-.20f+i*.008f,.06f+i*.002f),new Vector2(.8f,.2f),1250,.94f,-i*24,0),
                    SpinPose(new Vector2(.18f-i*.006f,-.05f),new Vector2(-.6f,0),630,.22f,i*13,i*.025f));
                yield return null;
            }
            CollectionAssert.AreEqual(playerMeshes,player.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh));
            CollectionAssert.AreEqual(rivalMeshes,opponent.GetComponentsInChildren<MeshFilter>(true).Select(x=>x.sharedMesh));
            var positionA=player.position;var positionB=opponent.position;
            var captureDir=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../docs/vfx/QA/Phase3TopCaptures"));
            if(System.IO.Directory.Exists(captureDir))
            {
                var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
                var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
                var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try
                {
                    camera.targetTexture=rt;camera.aspect=1280f/720f;
                    yield return null;yield return null;
                    RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureDir,"spin-and-fatigue.png"),pixels.EncodeToPNG());
                }
                finally {camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(pixels);}
            }
            Call(arena,"SetPresentationPaused",true);
            Assert.AreEqual(positionA,player.position);Assert.AreEqual(positionB,opponent.position);
            Call(arena,"SetReducedMotion",true);
            Call(arena,"SetPresentationPaused",false);
            Phase("Replay");Call(arena,"SetReplayTime",1f);
            Call(arena,"Render",SpinPose(new Vector2(-.1f,0),Vector2.zero,800,.8f,30,0),SpinPose(new Vector2(.1f,0),Vector2.zero,600,.4f,40,.2f));
            var effects=(Component)Get(arena,"_effects");
            Assert.That(effects.GetComponentsInChildren<LineRenderer>(true).Where(l=>l.name.StartsWith("Energy slot ")).All(l=>!l.gameObject.activeSelf),Is.True);
            Call(arena,"SetVisible",false);Assert.IsFalse(Stage.gameObject.activeInHierarchy);
            var materialController=(Component)Get(arena,"_topMaterials");
            var shader=Resources.Load<Shader>("BCSTopAlloy");
            var clones=player.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials)
                .Where(m=>m&&m.shader==shader).Distinct().ToArray();
            Assert.That(clones.Length,Is.GreaterThan(0));
            Object.Destroy(materialController);
            yield return null;yield return null;
            Assert.That(clones.All(m=>m==null),Is.True,"Runtime destruction releases owned top materials");
            Assert.That(player.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials)
                .All(m=>m&&m.shader!=shader),Is.True,"Runtime cleanup restores original material slots");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AllArenaThemesBindRealMeshesAndBoundSurfaceEffects()
        {
            var shader=Resources.Load<Shader>("BCSArenaSurface");
            Assert.NotNull(shader);Assert.IsTrue(shader.isSupported);
            var colors=new System.Collections.Generic.HashSet<Color>();
            string captures=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../docs/vfx/QA/Phase2ThemeCaptures"));
            foreach(string id in new[]{"standard","attack","bank"})
            {
                Build(id);yield return null;
                var surface=Get(arena,"_surfaceVfx");
                var floor=(Material)Call(surface,"MaterialFor",0);
                Assert.NotNull(floor);Assert.AreSame(shader,floor.shader);
                Assert.IsTrue(colors.Add(floor.GetColor("_Primary")),"Arena palettes must differ");
                var stadium=Definition("Stadiums",id);
                var source=(GameObject)Get(stadium,"Model");
                var bowl=Stage.Find(source.name+"(Clone)");Assert.NotNull(bowl);
                CollectionAssert.AreEquivalent(source.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh),
                    bowl.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh));
                Assert.IsTrue(bowl.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Contains(floor));
                Assert.IsFalse(source.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Any(m=>m&&m.shader==shader));
                Assert.IsFalse(Stage.Find("Player").GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Any(m=>m&&m.shader==shader));
                Phase("Battle");Call(arena,"Render",State(new Vector2(-.12f,.08f),0),State(new Vector2(.14f,-.05f),0));
                for(int i=0;i<10;i++)Call(surface,"Impact",new Vector2(i*.03f,0),.09f);
                Assert.AreEqual(4,(int)Get(surface,"ActiveRipples"));
                Call(surface,"Impact",new Vector2(float.NaN,0),.09f);
                Call(surface,"Tick",0f);
                Assert.That(floor.GetVector("_TopA").w,Is.EqualTo(1f));
                if(System.IO.Directory.Exists(captures))
                {
                    var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
                    var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
                    var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
                    try
                    {
                        camera.targetTexture=rt;camera.aspect=960f/540f;
                        yield return null;yield return null;
                        RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,960,540),0,0);pixels.Apply();
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(captures,id+".png"),pixels.EncodeToPNG());
                    }
                    finally {camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;rt.Release();Object.Destroy(rt);Object.Destroy(pixels);}
                }
                for(int i=0;i<10;i++)Call(surface,"Tick",.1f);
                Assert.AreEqual(0,(int)Get(surface,"ActiveRipples"));
                Call(surface,"Impact",Vector2.zero,.09f);Call(arena,"SetReducedMotion",true);
                Assert.AreEqual(0,(int)Get(surface,"ActiveRipples"));
                Call(surface,"Impact",Vector2.zero,.09f);Assert.AreEqual(0,(int)Get(surface,"ActiveRipples"));
                Call(arena,"SetReducedMotion",false);Phase("Replay");
                Call(surface,"Impact",Vector2.zero,.09f);Assert.AreEqual(0,(int)Get(surface,"ActiveRipples"));
                Call(arena,"SetVisible",false);Assert.AreEqual(0,(int)Get(surface,"ActiveRipples"));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator VenueIsStaticBatchedOutsidePlayfieldAndScopedToStage()
        {
            cameraData.GetType().GetProperty("renderPostProcessing").SetValue(cameraData,false);
            float radius=Build("bank");
            yield return null;
            var venue=Venue;
            Assert.NotNull(venue);
            Assert.That(venue.GetComponentsInChildren<Collider>(true),Is.Empty);
            var filters=venue.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length,Is.EqualTo(4),"Venue should be batched by material, not per LED or seat");
            foreach(var f in filters)
            {
                Assert.NotNull(f.sharedMesh);
                Assert.That(f.sharedMesh.vertexCount,Is.GreaterThan(0).And.LessThan(16000));
                Assert.That(f.gameObject.layer,Is.Zero);
                foreach(var p in f.sharedMesh.vertices)
                {
                    float r=new Vector2(p.x,p.z).magnitude;
                    Assert.That(r,Is.GreaterThan(radius+1f),"Venue may not intrude into the solver bowl");
                    if(p.y>=0)
                    {
                        Assert.That(r,Is.GreaterThan(10f));
                        Assert.That(p.z,Is.GreaterThan(0f),"Tall scenery must be behind the playfield");
                    }
                }
            }
            var lights=venue.GetComponentsInChildren<Light>(true);
            Assert.That(lights.Length,Is.EqualTo(3));
            foreach(var light in lights)
            {
                Assert.That(light.type,Is.EqualTo(LightType.Spot));
                Assert.That(light.cullingMask,Is.EqualTo(1));
                Assert.That(light.range,Is.GreaterThan(radius).And.LessThan(30f));
                Assert.That(light.shadows,Is.EqualTo(LightShadows.None));
                Assert.IsTrue(light.isActiveAndEnabled);
            }
            Assert.That(RenderSettings.ambientLight,Is.EqualTo(ambient));
            var probe=venue.GetComponentInChildren<ReflectionProbe>(true);
            Assert.NotNull(probe);
            Assert.That(probe.mode,Is.EqualTo(UnityEngine.Rendering.ReflectionProbeMode.Custom));
            Assert.That(probe.cullingMask,Is.EqualTo(1));
            Assert.That(probe.size.x,Is.LessThan(20f));
            var reflection=probe.customBakedTexture;
            Assert.That(reflection,Is.TypeOf<Cubemap>());
            Assert.That(VolumeMask(previewData),Is.EqualTo(1<<31));
            bool scopedBloom=venue.Cast<Transform>().Any(t=>t.gameObject.layer==30);
            if(scopedBloom)
            {
                Assert.That(VolumeMask(cameraData),Is.EqualTo(1|(1<<30)));
                Assert.That((bool)Get(cameraData,"renderPostProcessing"),Is.True);
            }
            else Assert.That(VolumeMask(cameraData),Is.EqualTo(1));
            Call(arena,"SetVisible",false);
            Assert.IsFalse(venue.gameObject.activeInHierarchy);
            Assert.That(lights.Any(l=>l.isActiveAndEnabled),Is.False);
            Assert.IsFalse(probe.isActiveAndEnabled);
            Assert.That(VolumeMask(cameraData),Is.EqualTo(1));
            Assert.That((bool)Get(cameraData,"renderPostProcessing"),Is.False);
            Call(arena,"SetVisible",true);
            Assert.That(lights.All(l=>l.isActiveAndEnabled),Is.True);
            if(scopedBloom)Assert.That(VolumeMask(cameraData),Is.EqualTo(1|(1<<30)));
            var oldMeshes=filters.Select(f=>f.sharedMesh).ToArray();
            var oldMaterials=filters.Select(f=>f.GetComponent<MeshRenderer>().sharedMaterial).ToArray();
            Build("attack");
            yield return null;
            yield return null;
            Assert.That(venue==null,Is.True);
            Assert.That(oldMeshes.All(m=>m==null),Is.True);
            Assert.That(oldMaterials.All(m=>m==null),Is.True);
            Assert.That(reflection==null,Is.True);
            Assert.That(arena.transform.Cast<Transform>().Count(t=>t.name=="Arena Presentation"),Is.EqualTo(1));
            Assert.That(VolumeMask(previewData),Is.EqualTo(1<<31));
            Call(arena,"SetVisible",false);
            Assert.That(VolumeMask(cameraData),Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator VenueDoesNotMoveRecordedTopsOrResultInspection()
        {
            Build("standard");yield return null;
            var a=new Vector2(-.21f,.08f);var b=new Vector2(.18f,-.07f);
            var player=Stage.Find("Player");var opponent=Stage.Find("Opponent");
            Phase("Battle");
            Call(arena,"Render",State(a,.02f),State(b,0));
            var expectedA=new Vector3(a.x*10f,(float)Call(arena,"DebugSurfaceHeight",a.magnitude*10f)+.225f,a.y*10f);
            var expectedB=new Vector3(b.x*10f,(float)Call(arena,"DebugSurfaceHeight",b.magnitude*10f)+.025f,b.y*10f);
            Assert.That(Vector3.Distance(expectedA,player.position),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(expectedB,opponent.position),Is.LessThan(.001f));
            Assert.That(player.childCount,Is.EqualTo(3));
            Assert.That(opponent.childCount,Is.EqualTo(3));
            Phase("Results",0);
            Call(arena,"SetResultInspection",true,-1);
            var pos=camera.transform.position;var rot=camera.transform.rotation;
            Call(arena,"SetReducedMotion",true);
            yield return null;yield return null;
            Assert.That(Vector3.Distance(expectedA,player.position),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(expectedB,opponent.position),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(pos,camera.transform.position),Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(rot,camera.transform.rotation),Is.LessThan(.01f));
            foreach(var top in new[]{player,opponent})
            {
                var view=camera.WorldToViewportPoint(top.position);
                Assert.That(view.z,Is.GreaterThan(0));
                Assert.That(view.x,Is.InRange(0f,1f));
                Assert.That(view.y,Is.InRange(0f,1f));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator NaturalLabTerminalBurstAnimatesOnceButExplicitPauseClearsIt()
        {
            Build("standard");yield return null;
            Phase("Battle");
            var a=State(new Vector2(-.02f,0),0);
            var b=State(new Vector2(.02f,0),0);
            Call(arena,"Render",a,b);
            a.GetType().GetField("Burst").SetValue(a,true);
            a.GetType().GetField("Rpm").SetValue(a,0f);
            Call(arena,"SetLabTerminal",true);
            Call(arena,"Render",a,b);
            var effects=(Component)Get(arena,"_effects");
            var ribbons=effects.GetComponentsInChildren<LineRenderer>(true);
            Assert.That(ribbons.Any(r=>r.name.StartsWith("Energy transient ")&&r.gameObject.activeSelf),Is.True,
                "Actual terminal burst should emit once rather than freeze immediately");
            Assert.That(ribbons.Any(r=>r.name.StartsWith("Energy slot ")&&r.gameObject.activeSelf),Is.False);
            yield return new WaitForSecondsRealtime(.07f);
            Assert.That((float)Get(arena,"_burstAgeA"),Is.GreaterThan(0));
            Call(arena,"SetPresentationPaused",true);
            Call(arena,"Render",a,b);
            Assert.That(ribbons.Any(r=>r.name.StartsWith("Energy ")&&r.gameObject.activeSelf),Is.False);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
