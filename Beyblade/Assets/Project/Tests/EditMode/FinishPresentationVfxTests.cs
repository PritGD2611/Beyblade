using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class FinishPresentationVfxTests
    {
        static Type ProfileType=>Type.GetType("BeybladeCombat.Vfx.FinishVfxProfile, Assembly-CSharp",true);
        static Type ControllerType=>Type.GetType("BeybladeCombat.Vfx.FinishPresentationVfx, Assembly-CSharp",true);
        static Type ReasonType=>Type.GetType("BeybladeCombat.FinishReason, Assembly-CSharp",true);
        static object Reason(string reason)=>Enum.Parse(ReasonType,reason);

        [TestCase(0,"Burst",true)]
        [TestCase(1,"RingOut",true)]
        [TestCase(0,"SpinOut",true)]
        [TestCase(1,"Timeout",true)]
        [TestCase(-1,"Draw",true)]
        [TestCase(-1,"Burst",false)]
        [TestCase(0,"Draw",false)]
        [TestCase(2,"RingOut",false)]
        [TestCase(0,"None",false)]
        public void ProfileValidatesAuthoritativeOutcome(int winner,string reason,bool valid)
        {
            var profile=Resources.Load("Vfx/FinishVfxProfile",ProfileType);
            Assert.NotNull(profile);
            Assert.AreEqual(valid,ProfileType.GetMethod("ValidOutcome").Invoke(null,new[]{(object)winner,Reason(reason)}));
            Assert.That((int)ProfileType.GetProperty("CelebrationPieces").GetValue(profile),Is.InRange(4,32));
            Assert.That((int)ProfileType.GetProperty("BurstPieces").GetValue(profile),Is.InRange(0,16));
        }

        [Test]
        public void PooledCuesRespectTerminalAnchorsOutcomeAndLifecycle()
        {
            foreach(string key in new[]{"BCSImpactWave","BCSAdditiveEnergyRibbon"})
            {
                var shader=Resources.Load<Shader>(key);
                Assert.NotNull(shader);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
                if(!shader.isSupported)Assert.Ignore("Graphical acceptance must verify shader support.");
            }
            var stage=new GameObject("Finish presentation test");
            try
            {
                var c=stage.AddComponent(ControllerType);
                ControllerType.GetMethod("Initialize").Invoke(c,null);
                object Get(string name)=>ControllerType.GetProperty(name).GetValue(c);
                int Count(string name)=>(int)Get(name);
                bool Active()=>(bool)Get("Active");
                void Clear()=>ControllerType.GetMethod("Clear").Invoke(c,null);
                void Tick(float dt)=>ControllerType.GetMethod("Tick").Invoke(c,new object[]{dt});
                Vector3 a=new Vector3(-1.4f,.4f,.2f),b=new Vector3(5.1f,.8f,-.5f);
                void Begin(int winner,string reason,bool reduced=false,Vector3? anchor=null)=>
                    ControllerType.GetMethod("Begin").Invoke(c,new[]{(object)(anchor??a),b,winner,Reason(reason),Color.cyan,reduced});
                Assert.IsTrue((bool)Get("Ready"));
                Assert.AreEqual(3,stage.transform.childCount);
                Assert.AreEqual(48,Count("Capacity"));
                Begin(-1,"Burst");
                Begin(0,"Draw");
                Begin(0,"Burst",false,new Vector3(float.NaN,0,0));
                Assert.IsFalse(Active());
                Assert.AreEqual(0,Count("ActiveCount"));
                Begin(0,"Burst");
                Assert.IsTrue(Active());
                Assert.AreEqual(0,Count("LastWinner"));
                Assert.AreEqual("Burst",Get("LastReason").ToString());
                Assert.AreEqual(a,Get("AnchorA"));
                Assert.AreEqual(b,Get("AnchorB"));
                Assert.AreEqual(b+Vector3.up*.055f,stage.transform.Find("Terminal ring 1").position);
                Assert.Greater(Count("ActivePieceCount"),0);
                Tick(.21f);
                Assert.AreEqual(a+Vector3.up*.055f,stage.transform.Find("Terminal ring 0").position);
                Assert.That(Count("ActivePieceCount"),Is.InRange(1,Count("Capacity")));
                Begin(1,"Timeout");
                Assert.AreEqual(0,Count("LastWinner"));
                Tick(float.NaN);
                Assert.IsTrue(Active());
                Tick(2f);
                Assert.IsFalse(Active());
                Assert.AreEqual(0,Count("ActiveCount"));
                Begin(0,"Burst");
                Assert.IsFalse(Active(),"A duplicate terminal notification cannot restart the effects.");
                Clear();
                Begin(1,"RingOut",true);
                Assert.IsTrue(Active());
                Assert.AreEqual(0,Count("ActivePieceCount"));
                Assert.AreEqual(2,Count("ActiveCount"));
                Vector3 reducedScale=stage.transform.Find("Terminal ring 0").localScale;
                Tick(.1f);
                Assert.AreEqual(reducedScale,stage.transform.Find("Terminal ring 0").localScale);
                Clear();
                Begin(-1,"Draw");
                Assert.AreEqual(2,Count("ActiveCount"));
                Tick(.2f);
                Assert.AreEqual(0,Count("ActivePieceCount"));
                Clear();
                Begin(1,"Timeout");
                Tick(.3f);
                Assert.IsFalse(stage.transform.Find("Terminal ring 1").GetComponent<MeshRenderer>().enabled);
                Assert.Greater(Count("ActivePieceCount"),0);
                Clear();
                Begin(0,"SpinOut");
                float initialRadius=stage.transform.Find("Terminal ring 1").localScale.x;
                Tick(.1f);
                Assert.Less(stage.transform.Find("Terminal ring 1").localScale.x,initialRadius);
                Assert.AreEqual(0,Count("ActivePieceCount"));
                stage.SetActive(false);
                // EditMode does not deliver runtime MonoBehaviour disable callbacks.
                Clear();
                Assert.IsFalse(Active());
                Assert.AreEqual(0,Count("ActiveCount"));
                Begin(0,"Burst");
                Assert.IsFalse(Active());
                Assert.AreEqual(3,stage.transform.childCount);
                c.GetType().GetMethod("ReleaseResources").Invoke(c,null);
                Assert.AreEqual(0,stage.transform.childCount);
                Object.DestroyImmediate(c);
            }
            finally {Object.DestroyImmediate(stage);}
        }
    }
}
