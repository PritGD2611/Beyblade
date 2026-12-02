using System;
using System.Reflection;
using NUnit.Framework;

namespace BeybladeCombat.Tests
{
    public sealed class VfxQualitySettingsTests
    {
        static Type Settings=>Type.GetType("BeybladeCombat.Vfx.VfxQualitySettings, Assembly-CSharp",true);
        static Type TierType=>Type.GetType("BeybladeCombat.Vfx.VfxQualityTier, Assembly-CSharp",true);
        static object Read(string name)=>Settings.GetProperty(name).GetValue(null);
        static void SetTier(string name)=>Settings.GetMethod("SetTier").Invoke(null,new[]{Enum.Parse(TierType,name)});
        static void SetPost(bool enabled)=>Settings.GetMethod("SetPostFx").Invoke(null,new object[]{enabled});
        static uint Revision=>(uint)Read("Revision");
        object priorTier;
        bool priorPost;

        [SetUp]
        public void Capture()
        {
            priorTier=Read("Tier");priorPost=(bool)Read("PostFxEnabled");
        }

        [TearDown]
        public void Restore()
        {
            Settings.GetMethod("SetTier").Invoke(null,new[]{priorTier});
            SetPost(priorPost);
        }

        [TestCase("Low",4,.4f)]
        [TestCase("Medium",8,.7f)]
        [TestCase("High",12,1f)]
        [TestCase("Ultra",18,1.4f)]
        public void TierSelectsExactBudgets(string tier,int count,float scale)
        {
            SetTier(tier);
            Assert.AreEqual(tier,Read("Tier").ToString());
            Assert.AreEqual(count,Settings.GetMethod("Budget").Invoke(null,new object[]{4,8,12,18}));
            Assert.AreEqual(scale,Settings.GetMethod("Scale").Invoke(null,new object[]{.4f,.7f,1f,1.4f}));
        }

        [Test]
        public void ChangesAreIdempotentInvalidTierIgnoredAndPostFxIndependent()
        {
            SetTier("High");SetPost(true);
            uint before=Revision;
            int calls=0;
            Action handler=()=>calls++;
            var changed=Settings.GetEvent("Changed");
            changed.AddEventHandler(null,handler);
            try
            {
                SetTier("High");SetPost(true);
                Settings.GetMethod("SetTier").Invoke(null,new[]{Enum.ToObject(TierType,-1)});
                Settings.GetMethod("SetTier").Invoke(null,new[]{Enum.ToObject(TierType,4)});
                Assert.AreEqual(before,Revision);
                Assert.AreEqual(0,calls);
                SetTier("Low");
                Assert.AreEqual(unchecked(before+1u),Revision);
                Assert.AreEqual(true,Read("PostFxEnabled"));
                SetPost(false);
                Assert.AreEqual("Low",Read("Tier").ToString());
                SetTier("Ultra");
                Assert.AreEqual(false,Read("PostFxEnabled"));
                SetPost(false);SetTier("Ultra");
                Assert.AreEqual(unchecked(before+3u),Revision);
                Assert.AreEqual(3,calls);
            }
            finally {changed.RemoveEventHandler(null,handler);}
        }
    }
}
