using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class SpecialMoveProfileTests
    {
        static Type TypeOf(string n)=>Type.GetType("BeybladeCombat.Vfx."+n+", Assembly-CSharp",true);
        static object Get(object o,string n)=>o.GetType().GetProperty(n).GetValue(o);
        [TestCase(.159f,false,false)]
        [TestCase(.16f,false,true)]
        [TestCase(.5f,true,false)]
        [TestCase(float.NaN,false,false)]
        [TestCase(float.PositiveInfinity,false,false)]
        public void ConfiguredTriggerUsesOnlyFiniteNonWallImpulses(float impulse,bool wall,bool expected)
        {
            var t=TypeOf("SpecialMoveProfile");var p=Resources.Load("Vfx/SpecialMoveProfile",t);Assert.NotNull(p);
            Assert.AreEqual(expected,t.GetMethod("Accepts").Invoke(p,new object[]{impulse,wall}));
            float last=0;
            foreach(string name in new[]{"SetupEnd","ChargeEnd","EruptionEnd","RevealStart","ReleaseStart","Duration"})
            {float current=(float)Get(p,name);Assert.Greater(current,last);last=current;}
            Assert.AreEqual(3.8f,last,.001f);
            Assert.That((float)Get(p,"LightningStart"),Is.InRange((float)Get(p,"ChargeEnd"),(float)Get(p,"EruptionEnd")));
        }
        [TestCase("FirePhoenix","Phoenix","blade_ember")]
        [TestCase("StormDragon","Dragon","blade_tempest")]
        [TestCase("AstralWings","Wings",null)]
        public void OriginalVariantsAndShaderAreImported(string asset,string shape,string blade)
        {
            var t=TypeOf("SpiritVariant");var variant=Resources.Load("Vfx/"+asset,t);Assert.NotNull(variant);
            Assert.AreEqual(shape,Get(variant,"Shape").ToString());
            Assert.AreEqual(blade!=null,t.GetMethod("Matches").Invoke(variant,new object[]{blade}));
            var shader=Resources.Load<Shader>("BCSSurgeEnergy");Assert.NotNull(shader);Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }
    }
}
