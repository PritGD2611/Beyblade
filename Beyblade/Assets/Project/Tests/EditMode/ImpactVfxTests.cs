using System;
using System.Linq.Expressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class ImpactVfxTests
    {
        static Type ProfileType=>Type.GetType("BeybladeCombat.Vfx.ImpactVfxProfile, Assembly-CSharp",true);
        static Type ControllerType=>Type.GetType("BeybladeCombat.Vfx.ImpactVfxController, Assembly-CSharp",true);

        [TestCase(-1f,"None")]
        [TestCase(.00299f,"None")]
        [TestCase(.003f,"Light")]
        [TestCase(.02499f,"Light")]
        [TestCase(.025f,"Medium")]
        [TestCase(.07499f,"Medium")]
        [TestCase(.075f,"Heavy")]
        [TestCase(.14f,"Heavy")]
        [TestCase(float.NaN,"None")]
        [TestCase(float.PositiveInfinity,"None")]
        public void AuthoredProfileClassifiesBoundaries(float impulse,string expected)
        {
            var profile=Resources.Load("Vfx/ImpactVfxProfile",ProfileType);
            Assert.NotNull(profile);
            Assert.AreEqual(expected,ProfileType.GetMethod("Classify").Invoke(profile,new object[]{impulse}).ToString());
            float strength=(float)ProfileType.GetMethod("Strength").Invoke(profile,new object[]{impulse});
            Assert.That(strength,Is.InRange(0f,1f));
            if(expected=="None")Assert.AreEqual(0f,strength);
            if(impulse==.14f)Assert.AreEqual(1f,strength);
        }

        [Test]
        public void FixedPoolClassifiesPublishesAndCleansUp()
        {
            var shader=Resources.Load<Shader>("BCSImpactWave");
            Assert.NotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            if(!shader.isSupported)Assert.Ignore("Graphical acceptance must validate shader device support.");
            var stage=new GameObject("Impact controller test");
            try
            {
                var c=stage.AddComponent(ControllerType);
                ControllerType.GetMethod("Initialize").Invoke(c,null);
                int Count(string name)=>(int)ControllerType.GetProperty(name).GetValue(c);
                void Clear()=>ControllerType.GetMethod("Clear").Invoke(c,null);
                void Tick(float dt)=>ControllerType.GetMethod("Tick").Invoke(c,new object[]{dt});
                void Reduced(bool value)=>ControllerType.GetMethod("SetReducedMotion").Invoke(c,new object[]{value});
                var trigger=ControllerType.GetMethod("Trigger",new[]{typeof(Vector3),typeof(Vector3),typeof(float),typeof(Color),typeof(Color),typeof(bool)});
                string Trigger(float impulse,bool wall=false,Vector3? point=null)=>
                    trigger.Invoke(c,new object[]{point??Vector3.up,Vector3.zero,impulse,Color.cyan,new Color(1,.58f,.12f),wall}).ToString();

                Assert.IsTrue((bool)ControllerType.GetProperty("Ready").GetValue(c));
                int capacity=Count("Capacity");
                Assert.AreEqual(8,capacity);
                int children=stage.transform.childCount;
                Assert.AreEqual(capacity*3,children);
                int heavyEvents=0,lightEvents=0,mediumEvents=0;
                void Subscribe(string name,Action callback)
                {
                    var e=ControllerType.GetEvent(name);
                    Assert.NotNull(e);
                    var argument=Expression.Parameter(e.EventHandlerType.GetMethod("Invoke").GetParameters()[0].ParameterType);
                    var lambda=Expression.Lambda(e.EventHandlerType,Expression.Invoke(Expression.Constant(callback)),argument).Compile();
                    e.AddEventHandler(c,lambda);
                }
                Subscribe("OnImpactLight",()=>lightEvents++);
                Subscribe("OnImpactMedium",()=>mediumEvents++);
                Subscribe("OnImpactHeavy",()=>heavyEvents++);
                Assert.AreEqual("None",Trigger(float.NaN));
                Assert.AreEqual("None",Trigger(.1f,false,new Vector3(float.NaN,0,0)));
                Assert.AreEqual(0,Count("ActiveCount"));
                Assert.AreEqual("Heavy",Trigger(.075f));
                Assert.AreEqual(1,heavyEvents);
                Assert.AreEqual(1,Count("ActiveFlashCount"));
                Assert.AreEqual(1,Count("ActiveVerticalCount"));
                Trigger(.075f);
                Assert.AreEqual(1,Count("ActiveCount"),"Repeated substep contact must coalesce visually.");
                Assert.AreEqual(2,heavyEvents,"Audio hooks still observe the original contacts.");
                for(int i=0;i<capacity*3;i++)Trigger(.1f,false,new Vector3((i+1)*.2f,1f,0f));
                Assert.AreEqual(capacity,Count("ActiveCount"));
                Assert.AreEqual(1,Count("ActiveFlashCount"),"A same-frame burst must retain only one core.");
                Assert.That(Count("ActiveVerticalCount"),Is.InRange(1,2));
                Assert.AreEqual(2+capacity*3,heavyEvents);
                Trigger(.003f);
                Trigger(.025f);
                Assert.AreEqual(1,lightEvents);
                Assert.AreEqual(1,mediumEvents);
                Assert.AreEqual(capacity,Count("ActiveCount"),"Light/medium overflow cannot evict heavy cues.");
                Assert.AreEqual(children,stage.transform.childCount);
                Tick(.06f);
                Assert.AreEqual(0,Count("ActiveFlashCount"));
                Tick(.5f);
                Assert.AreEqual(0,Count("ActiveCount"));
                Trigger(.1f,true);
                Assert.AreEqual(0,Count("ActiveVerticalCount"),"Wall hits use the compact floor/core variant.");
                Assert.AreEqual(1,Count("ActiveFlashCount"));
                Reduced(true);
                Assert.AreEqual(0,Count("ActiveCount"));
                Trigger(.1f);
                Assert.AreEqual(1,Count("ActiveCount"));
                Assert.AreEqual(0,Count("ActiveFlashCount"));
                Assert.AreEqual(0,Count("ActiveVerticalCount"));
                Clear();
                Assert.AreEqual(0,Count("ActiveCount"));
                stage.SetActive(false);
                Assert.AreEqual("None",Trigger(.1f));
                c.GetType().GetMethod("ReleaseResources").Invoke(c,null);
                Assert.AreEqual(0,stage.transform.childCount);
                Object.DestroyImmediate(c);
            }
            finally { Object.DestroyImmediate(stage); }
        }
    }
}
