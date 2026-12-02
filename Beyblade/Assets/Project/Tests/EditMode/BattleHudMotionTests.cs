using System;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class BattleHudMotionTests
    {
        static Type Motion=>Type.GetType("BeybladeCombat.BattleHudMotion, Assembly-CSharp",true);
        static float Step(float current,float target,float dt,bool snap,float response=18f)=>
            (float)Motion.GetMethod("Step").Invoke(null,new object[]{current,target,dt,snap,response});

        [Test]
        public void VisualBarsConvergeWithoutOvershootAndSnapExactlyForAccessibility()
        {
            float value=1f;
            for(int i=0;i<90;i++)
            {
                float next=Step(value,.15f,1f/60f,false);
                Assert.That(next,Is.InRange(.15f,value));
                value=next;
            }
            Assert.AreEqual(.15f,value);
            Assert.AreEqual(.84f,Step(.15f,.84f,0,true));
            Assert.AreEqual(0f,Step(.5f,float.NaN,0,true));
            Assert.AreEqual(.5f,Step(.5f,.9f,float.PositiveInfinity,false));
            Assert.Less(Step(0,1,1f/60f,false,8),Step(0,1,1f/60f,false,30));
        }

        [Test]
        public void StressHeatAndProfileAreReadableAndBounded()
        {
            Color Heat(float value,bool contrast)=>(Color)Motion.GetMethod("StressColor").Invoke(null,new object[]{value,contrast});
            Color calm=Heat(0,false),warm=Heat(.55f,false),critical=Heat(1,false);
            Assert.Greater(calm.b,calm.r);
            Assert.Greater(warm.r,warm.b);
            Assert.Less(critical.g,warm.g);
            Assert.AreEqual(Heat(0,true),Heat(1,true));
            var type=Type.GetType("BeybladeCombat.BattleHudProfile, Assembly-CSharp",true);
            var profile=Resources.Load("Vfx/BattleHudProfile",type);
            Assert.NotNull(profile);
            Assert.That((float)type.GetProperty("BarResponse").GetValue(profile),Is.InRange(8f,30f));
            Assert.That((float)type.GetProperty("WarningStability").GetValue(profile),Is.InRange(.1f,.45f));
        }
    }
}
