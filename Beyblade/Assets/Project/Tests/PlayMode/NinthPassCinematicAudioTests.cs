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
    // Validate the actual generated PCM and voice routing, not subjective listening.
    public sealed class NinthPassCinematicAudioTests
    {
        GameObject root;
        Component audio;
        float originalVolume;
        static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>a.GetType("BeybladeCombat."+name,false)).First(t=>t!=null);
        static object Get(object target,string field) => target.GetType().GetField(field,
            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
        static object Call(object target,string name,params object[] args)
        {
            var m=target.GetType().GetMethods(BindingFlags.Instance|BindingFlags.Public)
                .Single(x=>x.Name==name&&x.GetParameters().Length==args.Length&&
                    x.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(v=>v));
            return m.Invoke(target,args);
        }
        static object Make(string type,params (string,object)[] fields)
        {
            var value=Activator.CreateInstance(GameType(type));
            foreach(var f in fields)value.GetType().GetField(f.Item1).SetValue(value,f.Item2);
            return value;
        }
        AudioClip Clip(string name)=>(AudioClip)Get(audio,name);
        AudioSource Voice(string name)=>(AudioSource)Get(audio,name);
        static float[] Pcm(AudioClip clip)
        {
            Assert.That(clip,Is.Not.Null);
            Assert.That(clip.frequency,Is.EqualTo(22050));
            Assert.That(clip.channels,Is.EqualTo(1));
            var data=new float[clip.samples];
            Assert.That(clip.GetData(data,0),Is.True);
            Assert.That(data.All(s=>!float.IsNaN(s)&&!float.IsInfinity(s)),Is.True);
            return data;
        }
        // Hann-windowed single-frequency projection, sufficient to verify the
        // intended partials rather than making a claim about perceptual quality.
        static double Band(float[] data,float hz,float start,float length)
        {
            int from=Mathf.RoundToInt(start*22050), n=Mathf.RoundToInt(length*22050);
            double real=0,imag=0;
            for(int i=0;i<n;i++)
            {
                double phase=2*Math.PI*hz*i/22050;
                double sample=data[from+i]*(.5-.5*Math.Cos(2*Math.PI*i/(n-1)));
                real+=sample*Math.Cos(phase);imag+=sample*Math.Sin(phase);
            }
            return (real*real+imag*imag)/(n*n);
        }
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalVolume=AudioListener.volume;
            root=new GameObject("Cinematic audio tests");
            if(!Object.FindAnyObjectByType<AudioListener>())root.AddComponent<AudioListener>();
            audio=root.AddComponent(GameType("BattleAudio"));
            Call(audio,"Initialize");
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            AudioListener.volume=originalVolume;
            if(root)Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GeneratedCues_HaveDistinctPartialStructureAndHeadroom()
        {
            string[] names={"_impact","_heavyImpact","_landing","_launch","_burst","_win","_loss","_draw","_hum"};
            float[] limits={.42f,.42f,.32f,.38f,.42f,.36f,.36f,.36f,.20f};
            for(int i=0;i<names.Length;i++)
            {
                var data=Pcm(Clip(names[i]));
                float peak=data.Max(s=>Mathf.Abs(s));
                Assert.That(peak,Is.InRange(.02f,limits[i]+.0001f),names[i]);
                if(names[i]!="_hum")
                {
                    Assert.That(Mathf.Abs(data[0]),Is.LessThan(.001f),names[i]);
                    Assert.That(Mathf.Abs(data[data.Length-1]),Is.LessThan(.01f),names[i]);
                }
            }
            var light=Pcm(Clip("_impact"));var heavy=Pcm(Clip("_heavyImpact"));
            Assert.That(Band(light,1730,0,.04f),Is.GreaterThan(Band(light,145,0,.04f)*3));
            Assert.That(Band(heavy,145,0,.04f),Is.GreaterThan(Band(heavy,1730,0,.04f)*3));
            var burst=Pcm(Clip("_burst"));
            Assert.That(Band(burst,1860,.158f,.034f),Is.GreaterThan(Band(burst,1860,.112f,.034f)*3),
                "Late fragment onset is distinct from initial snap");
            var spin=Pcm(Clip("_hum"));
            Assert.That(spin.Length,Is.EqualTo(11025));
            Assert.That(Band(spin,360,0,.5f),Is.GreaterThan(.00001));
            Assert.That(Band(spin,862,0,.5f),Is.GreaterThan(.000001));
            // The loop's periodic analytic components continue through the
            // boundary, rather than an arbitrary noise reset.
            float seam=spin[0]-spin[spin.Length-1];
            float adjacent=spin[1]-spin[0];
            Assert.That(Mathf.Abs(seam-adjacent),Is.LessThan(.005f));
            Assert.That(Pcm(Clip("_win")).Take(5000).SequenceEqual(Pcm(Clip("_loss")).Take(5000)),Is.False);
            Assert.That(Pcm(Clip("_loss")).Take(5000).SequenceEqual(Pcm(Clip("_draw")).Take(5000)),Is.False);
            // Independent initialization must generate identical authored PCM.
            var other=new GameObject("Deterministic audio copy");
            try
            {
                var instance=other.AddComponent(GameType("BattleAudio"));
                Call(instance,"Initialize");
                CollectionAssert.AreEqual(spin,Pcm((AudioClip)Get(instance,"_hum")));
                CollectionAssert.AreEqual(burst,Pcm((AudioClip)Get(instance,"_burst")));
            }
            finally{Object.Destroy(other);}
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        static object State(float rpm,Vector2 position,Vector2 velocity,bool outside=false,bool grounded=true)
            =>Make("TopState",("Rpm",rpm),("Position",position),("Velocity",velocity),
                ("Grounded",grounded),("Out",outside));
        void Motion(object a,object b)=>Call(audio,"UpdateMotion",a,b);

        [UnityTest]
        public IEnumerator WhooshRespondsToMotionWithinGainBudget_AndRespectsExistingLifecycle()
        {
            var spin=Voice("_spin");var contact=Voice("_contactVoice");var cue=Voice("_source");
            var dead=State(7000,Vector2.right,new Vector2(5,0),outside:true);
            var still=State(5250,new Vector2(-.3f,0),Vector2.zero);
            var moving=State(5250,new Vector2(-.3f,0),new Vector2(2.5f,0));
            Call(audio,"Launch");Motion(still,dead);
            float quiet=spin.volume;
            Assert.That(spin.pitch,Is.EqualTo(1).Within(.001f));
            Assert.That(spin.panStereo,Is.LessThan(0));
            Motion(moving,dead);
            Assert.That(spin.volume,Is.GreaterThan(quiet));
            Assert.That(spin.volume,Is.LessThanOrEqualTo(.25f*.5f));
            Assert.That(spin.pitch,Is.EqualTo(1).Within(.001f),"Motion must not fake RPM");
            Motion(State(5250,new Vector2(.3f,0),new Vector2(2.5f,0)),dead);
            Assert.That(spin.panStereo,Is.GreaterThan(0));
            Motion(State(5250,new Vector2(float.NaN,0),new Vector2(float.NaN,0)),dead);
            Assert.That(spin.volume,Is.EqualTo(quiet).Within(.001f));
            Assert.That(spin.panStereo,Is.Zero);
            Call(audio,"Impact",.15f);
            Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            Call(audio,"SetLabPaused",true,moving,dead);
            Assert.That(spin.volume,Is.Zero);Assert.That(spin.panStereo,Is.Zero);
            Motion(moving,dead);
            Assert.That(spin.volume,Is.Zero);
            Call(audio,"SetLabPaused",false,moving,dead);Motion(moving,dead);
            Assert.That(spin.volume,Is.GreaterThan(0));
            Call(audio,"EnterReplay");Motion(moving,dead);
            Assert.That(spin.volume,Is.Zero);Assert.That(spin.panStereo,Is.Zero);
            Call(audio,"SetReplayPaused",true);contact.clip=null;
            Call(audio,"Impact",.15f);Assert.That(contact.clip==null,Is.True);
            Call(audio,"SetReplayPaused",false);
            Call(audio,"Impact",.15f);Assert.That(contact.clip,Is.EqualTo(Clip("_heavyImpact")));
            Call(audio,"ExitReplay");Call(audio,"Launch");Motion(moving,dead);
            var settings=Make("ProfileSettings",("MasterVolume",.8f),("EffectsVolume",.4f),("MusicVolume",.3f));
            float prior=spin.volume;
            Call(audio,"ApplyVolumes",settings);
            Assert.That(spin.volume,Is.EqualTo(prior*.4f).Within(.001f));
            Call(audio,"Finish",0,0,true);
            Assert.That(spin.volume,Is.Zero);Assert.That(spin.panStereo,Is.Zero);
            Assert.That(contact.clip,Is.EqualTo(Clip("_burst")));
            Assert.That(cue.clip,Is.EqualTo(Clip("_win")));
            Assert.That(root.GetComponents<AudioSource>().Length,Is.EqualTo(6));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
