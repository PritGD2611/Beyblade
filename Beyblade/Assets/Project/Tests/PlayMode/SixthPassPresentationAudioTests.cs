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
    // Exercise the production component APIs and real Resources catalog. The test
    // assembly cannot directly reference Assembly-CSharp, so use reflection.
    public sealed class SixthPassPresentationAudioTests
    {
        Scene originalScene, testScene;
        GameObject[] oldCameras = Array.Empty<GameObject>();
        Color previousAmbient;
        float previousVolume;
        Component arena, audio;
        Object catalog;

        static Type TypeOf(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BeybladeCombat." + name, false)).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, name);
            return type;
        }
        static object Get(object obj, string name)
        {
            var field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null) return field.GetValue(obj);
            var prop = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(prop, Is.Not.Null, name);
            return prop.GetValue(obj);
        }
        static object Call(object obj, string name, params object[] args)
        {
            var method = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .SingleOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p,i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(obj,args);
        }
        static object New(string type, params (string,object)[] fields)
        {
            var obj = Activator.CreateInstance(TypeOf(type));
            foreach (var pair in fields) obj.GetType().GetField(pair.Item1).SetValue(obj,pair.Item2);
            return obj;
        }
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalScene = SceneManager.GetActiveScene();
            previousAmbient = RenderSettings.ambientLight;
            previousVolume = AudioListener.volume;
            testScene = SceneManager.CreateScene("SixthPassPresentation_" + Guid.NewGuid().ToString("N"));
            Assert.That(SceneManager.SetActiveScene(testScene), Is.True);
            oldCameras = GameObject.FindGameObjectsWithTag("MainCamera");
            foreach (var old in oldCameras) old.tag = "Untagged";
            var camera = new GameObject("Sixth-pass camera",typeof(Camera));
            camera.tag = "MainCamera";
            if (!Object.FindAnyObjectByType<AudioListener>()) camera.AddComponent<AudioListener>();
            new GameObject("Sixth-pass key",typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            catalog = Resources.Load("CombatCatalog",TypeOf("CombatCatalog"));
            Assert.That(catalog != null,Is.True,"Real serialized catalog required");
            var root = new GameObject("Sixth-pass presentation");
            arena = root.AddComponent(TypeOf("ArenaPresentation"));
            Call(arena,"Initialize",catalog);
            audio = root.AddComponent(TypeOf("BattleAudio"));
            Call(audio,"Initialize");
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (originalScene.IsValid() && originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
            foreach (var old in oldCameras) if (old) old.tag = "MainCamera";
            if (testScene.IsValid() && testScene.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(testScene);
                if (op != null) yield return op;
            }
            RenderSettings.ambientLight = previousAmbient;
            AudioListener.volume = previousVolume;
        }
        object Definition(string field,string id) => ((Array)Get(catalog,field)).Cast<object>()
            .Single(x => (string)Get(x,"Id") == id);
        Array Parts(params string[] ids)
        {
            var list = Array.CreateInstance(TypeOf("TopPart"),ids.Length);
            for(int i=0;i<ids.Length;i++) list.SetValue(Definition("Parts",ids[i]),i);
            return list;
        }
        void Build()
        {
            Call(arena,"Build",Definition("Stadiums","attack"),
                Parts("blade_ember","ratchet_standard","tip_ball"),
                Parts("blade_aegis","ratchet_anchor","tip_flat"));
            Call(arena,"SetLocalSlot",0);
        }
        Transform Stage => arena.transform.Find("Arena Presentation");
        LineRenderer Line(string name) => Stage.Find(name).GetComponent<LineRenderer>();
        object State(Vector2 pos,float rpm=1000,float height=0,int landings=0,float impulse=0,bool grounded=true,bool isOut=false,bool burst=false)
            => New("TopState",("Position",pos),("Rpm",rpm),("Height",height),("Grounded",grounded),
                ("LandingCount",landings),("LandingImpulse",impulse),("Out",isOut),("Burst",burst));
        void Phase(string phase,int winner=-1) => Call(arena,"SetCameraPhase",Enum.Parse(TypeOf("ArenaCameraPhase"),phase),winner);

        [UnityTest]
        public IEnumerator SlotMarkers_ConformToBank_AndDistinguishSlotsWithoutColor()
        {
            Build();
            yield return null;
            var a=Line("Slot A marker");var b=Line("Slot B marker");
            Assert.That(a.enabled&&b.enabled,Is.True,"Slots identifiable during launch setup");
            Assert.That(a.widthMultiplier,Is.GreaterThan(.035f));
            Assert.That(a.sharedMaterial.color,Is.Not.EqualTo(b.sharedMaterial.color));
            var pos=new Vector2(.30f,.07f);
            Call(arena,"Render",State(pos),State(-pos));
            // Each vertex follows the local bowl profile, instead of a flat circle at center height.
            foreach(var line in new[]{a,b})
            {
                for(int i=0;i<line.positionCount;i++)
                {
                    Vector3 world=line.transform.TransformPoint(line.GetPosition(i));
                    float surface=(float)Call(arena,"DebugSurfaceHeight",new Vector2(world.x,world.z).magnitude);
                    Assert.That(world.y,Is.EqualTo(surface+.045f).Within(.001f));
                }
            }
            float Ratio(LineRenderer line)
            {
                Vector3 cardinal=line.GetPosition(0),diag=line.GetPosition(line.positionCount/8);
                return new Vector2(diag.x,diag.z).magnitude/new Vector2(cardinal.x,cardinal.z).magnitude;
            }
            Assert.That(Ratio(a),Is.EqualTo(1).Within(.001f));
            Assert.That(Ratio(b),Is.LessThan(.92f));
            Call(arena,"SetLocalSlot",1);
            Assert.That(Ratio(b),Is.EqualTo(1).Within(.001f));
            Assert.That(Ratio(a),Is.LessThan(.92f));
            Call(arena,"Render",State(pos,isOut:true),State(-pos));
            Assert.That(a.enabled,Is.False);
            Assert.That(b.enabled,Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BaselineCues_LaunchLandingAndResults_AreBoundedAndReplaySafe()
        {
            Build();
            yield return null;
            var a=Line("Slot A contact cue");var b=Line("Slot B contact cue");
            var pa=new Vector2(-.12f,.07f);var pb=new Vector2(.17f,.07f);
            var airborne=State(pa,height:.01f,grounded:false);var rival=State(pb);
            Call(arena,"SetCosmetic",(object)null);
            Call(arena,"LaunchEffects");
            Assert.That(a.enabled&&b.enabled,Is.True,"Launch feedback without purchased cosmetic");
            Call(arena,"Render",airborne,rival);
            Assert.That(a.transform.position.x,Is.EqualTo(pa.x*10).Within(.001f));
            Assert.That(a.transform.position.z,Is.EqualTo(pa.y*10).Within(.001f));
            yield return new WaitForSecondsRealtime(.48f);
            Assert.That(a.enabled||b.enabled,Is.False);
            var landed=State(pa,landings:1,impulse:.018f);
            Call(arena,"Render",landed,rival);
            Assert.That(a.enabled,Is.True);
            Assert.That(b.enabled,Is.False);
            yield return new WaitForSecondsRealtime(.38f);
            Assert.That(a.enabled,Is.False);
            Call(arena,"Render",landed,rival);
            Assert.That(a.enabled,Is.False,"Duplicate landing snapshot cannot trigger feedback");
            Call(arena,"Render",State(pa,landings:0),rival);
            Call(arena,"Render",landed,rival);
            Assert.That(a.enabled,Is.False,"Stale lower counter must not re-arm feedback");
            Call(arena,"SetReducedMotion",true);
            Call(arena,"Render",State(pa,landings:2,impulse:.022f),rival);
            Assert.That(a.enabled,Is.True);
            var points=new Vector3[a.positionCount];
            a.GetPositions(points);
            var width=a.widthMultiplier;
            // Invoking another render must not change the stationary contact cue.
            Call(arena,"Render",State(pa,landings:2,impulse:.022f),rival);
            var after=new Vector3[a.positionCount];a.GetPositions(after);
            CollectionAssert.AreEqual(points,after);
            Assert.That(a.widthMultiplier,Is.EqualTo(width));
            Phase("Replay");
            Call(arena,"SetReplayTime",2f);
            Call(arena,"Render",State(pa,landings:8,impulse:.02f),rival);
            Assert.That(a.enabled||b.enabled,Is.False,"Replay scrubs do not emit live landing cues");
            Phase("Results",1);
            Assert.That(a.enabled,Is.False);
            Assert.That(b.enabled,Is.True,"Result cue belongs to authoritative winner, not local slot");
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(b.enabled,Is.False);
            Phase("Results",1);
            Assert.That(b.enabled,Is.False,"Repeated results display must not restart cue");
            Phase("Battle");
            Phase("Results",-1);
            Assert.That(a.enabled&&b.enabled,Is.True,"Draw has symmetric result cues");
            Call(arena,"SetVisible",false);
            Assert.That(a.enabled||b.enabled,Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        AudioClip Clip(string field)
        {
            var clip=Get(audio,field) as AudioClip;
            Assert.That(clip!=null,Is.True,field);
            return clip;
        }
        AudioSource Voice(string field) => (AudioSource)Get(audio,field);
        static float[] ReadPcm(AudioClip clip)
        {
            Assert.That(clip.frequency,Is.EqualTo(22050),clip.name);
            Assert.That(clip.channels,Is.EqualTo(1));
            var samples=new float[clip.samples*clip.channels];
            Assert.That(clip.GetData(samples,0),Is.True,clip.name);
            Assert.That(samples.All(s=>!float.IsNaN(s)&&!float.IsInfinity(s)&&Mathf.Abs(s)<=1),Is.True,clip.name);
            Assert.That(samples.Max(s=>Mathf.Abs(s)),Is.GreaterThan(.02f),clip.name+" must not be silent");
            return samples;
        }

        [UnityTest]
        public IEnumerator ProceduralClips_RealPcmAndMixerRouting_AndBoundedAudioEvents()
        {
            var fields=new[]{"_impact","_heavyImpact","_landing","_launch","_win","_loss","_draw","_burst","_hum","_menuMusic","_battleMusic","_click"};
            var clips=fields.Select(Clip).ToArray();
            Assert.That(clips.Distinct().Count(),Is.EqualTo(fields.Length));
            var data=clips.Select(ReadPcm).ToArray();
            foreach(int index in new[]{0,1,2,3,4,5,6,7,9,10,11})
            {
                Assert.That(Mathf.Abs(data[index][0]),Is.LessThan(.01f),clips[index].name+" onset");
                Assert.That(Mathf.Abs(data[index][data[index].Length-1]),Is.LessThan(.01f),clips[index].name+" tail");
            }
            Assert.That(Clip("_landing").length,Is.EqualTo(.12f).Within(.001f));
            Assert.That(Clip("_launch").length,Is.EqualTo(.48f).Within(.001f));
            Assert.That(data[2].Take(200).SequenceEqual(data[0].Take(200)),Is.False);
            Assert.That(data[4].Take(5000).SequenceEqual(data[5].Take(5000)),Is.False);
            Assert.That(data[5].Take(5000).SequenceEqual(data[6].Take(5000)),Is.False);
            Assert.That(data[9].Take(22050).SequenceEqual(data[10].Take(22050)),Is.False);
            var cue=Voice("_source");var spin=Voice("_spin");var music=Voice("_music");
            var contact=Voice("_contactVoice");var landing=Voice("_landingVoice");var ui=Voice("_uiVoice");
            Assert.That(audio.GetComponents<AudioSource>().Length,Is.EqualTo(6));
            foreach(var source in new[]{cue,spin,contact,landing,ui})
            {
                Assert.That(source.outputAudioMixerGroup!=null,Is.True);
                Assert.That(source.outputAudioMixerGroup.name,Is.EqualTo("SFX"));
            }
            Assert.That(music.outputAudioMixerGroup!=null,Is.True);
            Assert.That(music.outputAudioMixerGroup.name,Is.EqualTo("Music"));
            Assert.That(spin.loop&&music.loop,Is.True);
            var live=State(Vector2.zero,rpm:5250);var air=State(Vector2.zero,rpm:5250,height:.01f,grounded:false);
            var dead=State(Vector2.zero,rpm:7000,isOut:true);
            Call(audio,"Launch");
            Assert.That(cue.clip,Is.EqualTo(Clip("_launch")));
            Assert.That(music.clip,Is.EqualTo(Clip("_battleMusic")));
            Assert.That(spin.volume,Is.Zero,"No stale spin volume before first motion sample");
            Call(audio,"UpdateMotion",live,live);
            float normal=spin.volume;
            Assert.That(normal,Is.GreaterThan(0));
            Call(audio,"UpdateMotion",live,dead);
            Assert.That(spin.volume,Is.EqualTo(normal*.5f).Within(.001f));
            Assert.That(spin.pitch,Is.EqualTo(1f).Within(.001f),"Eliminated RPM not mixed into pitch");
            Call(audio,"UpdateMotion",air,dead);
            Assert.That(spin.volume,Is.EqualTo(normal*.5f*.65f).Within(.001f));
            Call(audio,"UpdateMotion",dead,dead);
            Assert.That(spin.volume,Is.Zero);
            Call(audio,"Impact",.15f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            float deadline=(float)Get(audio,"_nextImpact");
            for(int i=0;i<30;i++) Call(audio,"Impact",.15f);
            Assert.That((float)Get(audio,"_nextImpact"),Is.EqualTo(deadline),"Strong impacts cannot bypass frame cooldown");
            Assert.That(cue.clip,Is.EqualTo(Clip("_launch")));
            var touch=State(Vector2.zero,landings:1,impulse:.02f);
            Call(audio,"UpdateMotion",touch,live);
            Assert.That(landing.clip,Is.EqualTo(Clip("_landing")));
            float landingDeadline=(float)Get(audio,"_nextLanding");
            Call(audio,"UpdateMotion",touch,live);
            Assert.That((float)Get(audio,"_nextLanding"),Is.EqualTo(landingDeadline));
            yield return new WaitForSecondsRealtime(.08f);
            landing.Stop();landing.clip=null;
            Call(audio,"UpdateMotion",live,live);
            Call(audio,"UpdateMotion",touch,live);
            Assert.That(landing.clip==null,Is.True,"Stale snapshots cannot retrigger landing");
            Call(audio,"UpdateMotion",State(Vector2.zero,landings:2,impulse:.02f),live);
            Assert.That(landing.clip,Is.EqualTo(Clip("_landing")));
            Call(audio,"UiClick");
            Assert.That(ui.clip,Is.EqualTo(Clip("_click")));
            float priorGain=landing.volume;
            var settings=New("ProfileSettings",("MasterVolume",.8f),("EffectsVolume",.5f),("MusicVolume",.3f));
            Call(audio,"ApplyVolumes",settings);
            Assert.That(landing.volume,Is.EqualTo(priorGain*.5f).Within(.001f));
            Assert.That(ui.volume,Is.EqualTo(.225f).Within(.001f));
            Assert.That(music.volume,Is.EqualTo(.3f).Within(.001f));
            Assert.That(AudioListener.volume,Is.EqualTo(.8f).Within(.001f));
            Call(audio,"Finish",1,0,true);
            Assert.That(cue.clip,Is.EqualTo(Clip("_loss")));
            Assert.That(contact.clip,Is.EqualTo(Clip("_burst")));
            Assert.That(music.clip,Is.EqualTo(Clip("_menuMusic")));
            Assert.That(spin.volume,Is.Zero);
            Call(audio,"Finish",-1,0,false);
            Assert.That(cue.clip,Is.EqualTo(Clip("_draw")));
            Call(audio,"Finish",1,1,false);
            Assert.That(cue.clip,Is.EqualTo(Clip("_win")));
            Assert.That(audio.GetComponents<AudioSource>().Length,Is.EqualTo(6));
            Call(audio,"StopTransientEffects");
            Assert.That(cue.isPlaying||contact.isPlaying||landing.isPlaying||ui.isPlaying,Is.False);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
