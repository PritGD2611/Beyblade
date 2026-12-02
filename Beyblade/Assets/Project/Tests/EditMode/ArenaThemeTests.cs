using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class ArenaThemeTests
    {
        [TestCase("standard","Circuit")]
        [TestCase("attack","Rift")]
        [TestCase("bank","Vortex")]
        [TestCase("unknown","Fallback")]
        [TestCase(null,"Fallback")]
        public void ThemeSelectionAndAuthoredValuesAreSafe(string id,string key)
        {
            var type=Type.GetType("BeybladeCombat.Vfx.ArenaVisualTheme, Assembly-CSharp",true);
            Assert.AreEqual(key,type.GetMethod("ResourceKey").Invoke(null,new object[]{id}));
            var theme=Resources.Load("Vfx/"+key+"Theme",type);
            Assert.NotNull(theme);
            Assert.AreEqual(key=="Fallback"?"fallback":id,type.GetProperty("StadiumId").GetValue(theme));
            foreach(string p in new[]{"Metallic","Smoothness","Wear"})
                Assert.That((float)type.GetProperty(p).GetValue(theme),Is.InRange(0f,1f));
            Assert.That((float)type.GetProperty("RingGain").GetValue(theme),Is.InRange(1f,3f));
            var shader=Resources.Load<Shader>("BCSArenaSurface");
            Assert.NotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader),"Arena material shader import must be error-free");
        }
    }
}
