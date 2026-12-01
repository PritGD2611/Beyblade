using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // Actual production fixed-step landing snapshots and generated AudioClip routing.
    // No listening or audio-device output assumptions.
    public sealed class EighthPassLabAudioTests
    {
        const float Tick=1f/240f;
        GameObject root;
        Component audio;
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
                    m.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(v=>v));
            Assert.That(method,Is.Not.Null,name);
            return method.Invoke(obj,args);
        }
        static object Make(string type,params (string,object)[] fields)
        {
            var value=Activator.CreateInstance(GameType(type));
            foreach(var f in fields)value.GetType().GetField(f.Item1).SetValue(value,f.Item2);
            return value;
        }
        static object Right=>Enum.Parse(GameType("SpinDirection"),"Right");
        static object Simulation()
        {
            // Same physically grounded drop configuration as PhysicsTacticsTests;
            // symmetric launch, separated far enough for both first landings before contact.
            var top=Make("TopSpec",("Mass",.04f),("Radius",.035f),("CenterOfMass",.017f),
                ("Grip",1f),("Attack",1f),("Defense",1f),("Stamina",1f),
                ("Balance",1f),("BurstResistance",2.5f),("Direction",Right));
            var stadium=Make("StadiumSpec",("Radius",2f),("WallHeight",.1f),("Friction",1f),
                ("Banking",0f),("Restitution",.62f),("EscapeSpeed",8f));
            var launch=Make("LaunchSignature",("Rpm",1000f),("Angle",25f),("Aim",0f),
                ("Quality",1f),("Direction",Right));
            return Activator.CreateInstance(GameType("BattleSimulation"),top,top,stadium,launch,launch);
        }
        static object A(object sim)=>Get(sim,"A");
        static object B(object sim)=>Get(sim,"B");
        static int Count(object state)=>(int)Get(state,"LandingCount");
        static int FirstLanding(object sim)=>Math.Max(Count(A(sim)),Count(B(sim)));
        AudioSource Voice(string field)=>(AudioSource)Get(audio,field);
        AudioClip Clip(string field)=>(AudioClip)Get(audio,field);
        void Pause(bool paused,object sim)=>Call(audio,"SetLabPaused",paused,A(sim),B(sim));
        void Observe(object sim)=>Call(audio,"UpdateMotion",A(sim),B(sim));
        bool Paused=>(bool)Get(audio,"LabPaused");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            root=new GameObject("Eighth lab audio test");
            if(!Object.FindAnyObjectByType<AudioListener>())root.AddComponent<AudioListener>();
            audio=root.AddComponent(GameType("BattleAudio"));
            Call(audio,"Initialize");
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(root)Object.Destroy(root);
            yield return null;
        }
        [UnityTest]
        public IEnumerator LabPause_CutsPriorCombatTails_AndSingleStepsObserveOnlyNewLanding()
        {
            var sim=Simulation();
            var spin=Voice("_spin");var cue=Voice("_source");var contact=Voice("_contactVoice");
            var landing=Voice("_landingVoice");var music=Voice("_music");var ui=Voice("_uiVoice");
            Assert.That(FirstLanding(sim),Is.Zero);
            Call(audio,"Launch");Observe(sim);
            Assert.That(spin.volume,Is.GreaterThan(0));
            Call(audio,"Impact",.15f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            Call(audio,"UiClick");var musicClip=music.clip;
            Pause(true,sim);
            Assert.That(Paused,Is.True);
            Assert.That(spin.volume,Is.Zero);
            Assert.That(spin.isPlaying||cue.isPlaying||contact.isPlaying||landing.isPlaying,Is.False);
            Assert.That(ui.clip,Is.EqualTo(Clip("_click")));
            Assert.That(music.clip,Is.EqualTo(musicClip));
            Call(audio,"ResumeSpin");Call(audio,"UpdateSpin",1200f);
            Assert.That(spin.volume,Is.Zero);
            landing.clip=null;
            Observe(sim);Assert.That(landing.clip==null,Is.True,"Unchanged initial pose is silent");
            int ticks=0;
            while(FirstLanding(sim)==0&&ticks<120)
            {
                Call(sim,"Step",Tick);ticks++;
                Observe(sim);
                Assert.That(spin.volume,Is.Zero);
                if(FirstLanding(sim)==0)Assert.That(landing.clip==null,Is.True);
            }
            Assert.That(ticks,Is.LessThan(120),"Actual simulation must land");
            Assert.That((float)Get(sim,"Elapsed"),Is.EqualTo(ticks*Tick).Within(.000001f));
            Assert.That(Mathf.Max((float)Get(A(sim),"LandingImpulse"),(float)Get(B(sim),"LandingImpulse")),Is.GreaterThan(0));
            Assert.That(landing.clip,Is.EqualTo(Clip("_landing")));
            Assert.That(landing.clip.samples,Is.GreaterThan(0));
            float deadline=(float)Get(audio,"_nextLanding");
            Pause(true,sim); // idempotent, does not cut the explicit step's audio
            Observe(sim);
            Assert.That((float)Get(audio,"_nextLanding"),Is.EqualTo(deadline));
            yield return new WaitForSecondsRealtime(.08f);
            landing.Stop();landing.clip=null;
            Observe(sim);Observe(sim);
            Assert.That(landing.clip==null,Is.True,"Repeated paused pose must not retrigger landing after cooldown");
            Call(audio,"Impact",.06f); // explicit single-step collision callback remains permitted
            Assert.That(contact.clip,Is.EqualTo(Clip("_impact")));
            Assert.That(spin.volume,Is.Zero);
            Pause(false,sim);
            Assert.That(Paused,Is.False);
            Assert.That(contact.isPlaying,Is.False,"Resume cuts paused-step tails");
            Observe(sim);
            Assert.That(spin.volume,Is.GreaterThan(0));
            Assert.That(landing.clip==null,Is.True,"No old paused landing on resume");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LabResume_PreservesFirstActualPostResumeLanding_AndAbandonmentResetsMode()
        {
            var probe=Simulation();int landingTick=0;
            while(FirstLanding(probe)==0&&landingTick<120)
            {Call(probe,"Step",Tick);landingTick++;}
            Assert.That(landingTick,Is.InRange(2,119));
            var sim=Simulation();
            // Inspect initial pose: no launch sound or spin; manually advance to
            // immediately before the first genuine landing, then resume.
            Pause(true,sim);
            var landing=Voice("_landingVoice");var spin=Voice("_spin");
            for(int i=1;i<landingTick;i++){Call(sim,"Step",Tick);Observe(sim);}
            Assert.That(FirstLanding(sim),Is.Zero);
            Assert.That(landing.clip==null,Is.True);
            Pause(false,sim);
            Call(sim,"Step",Tick);Observe(sim);
            Assert.That(FirstLanding(sim),Is.GreaterThan(0));
            Assert.That(landing.clip,Is.EqualTo(Clip("_landing")),
                "First newly advanced sample must not be discarded on resume");
            Assert.That(spin.volume,Is.GreaterThan(0));
            Pause(true,sim);Call(audio,"StopTransientEffects");
            Assert.That(Paused,Is.False);
            Call(audio,"EnterReplay");Pause(true,sim);
            Assert.That(Paused,Is.False,"Replay owns its separate pause state");
            Call(audio,"ExitReplay");
            Call(audio,"Launch");Observe(Simulation());
            Assert.That(spin.volume,Is.GreaterThan(0));
            Assert.That(audio.GetComponents<AudioSource>().Length,Is.EqualTo(6));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
