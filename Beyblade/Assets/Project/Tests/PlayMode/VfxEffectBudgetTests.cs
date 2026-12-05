using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class VfxEffectBudgetTests
    {
        const BindingFlags Members=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        static Type Vfx(string name)=>Type.GetType("BeybladeCombat.Vfx."+name+", Assembly-CSharp",true);
        static Type Quality=>Vfx("VfxQualitySettings");
        static void Tier(string name)=>Quality.GetMethod("SetTier").Invoke(null,new[]{Enum.Parse(Vfx("VfxQualityTier"),name)});
        static object Get(Component c,string name)=>c.GetType().GetProperty(name,Members).GetValue(c);
        static object Call(Component c,string name,params object[] args)
        {
            foreach(var m in c.GetType().GetMethods(Members))
                if(m.Name==name&&m.GetParameters().Length==args.Length)return m.Invoke(c,args);
            throw new MissingMethodException(c.GetType().Name,name);
        }
        static int Count(Component c,string name)=>(int)Get(c,name);
        GameObject _root;
        object _oldTier;
        bool _oldPost;
        [UnitySetUp]
        public IEnumerator Setup()
        {
            _oldTier=Quality.GetProperty("Tier").GetValue(null);
            _oldPost=(bool)Quality.GetProperty("PostFxEnabled").GetValue(null);
            Tier("High");Quality.GetMethod("SetPostFx").Invoke(null,new object[]{true});
            _root=new GameObject("Quality effect budget tests");yield return null;
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if(_root)Object.Destroy(_root);
            Quality.GetMethod("SetTier").Invoke(null,new[]{_oldTier});
            Quality.GetMethod("SetPostFx").Invoke(null,new object[]{_oldPost});
            yield return null;
        }
        Component Create(string name)
        {var node=new GameObject(name);node.transform.SetParent(_root.transform,false);var c=node.AddComponent(Vfx(name));Call(c,"Initialize");return c;}
        static object Reason(string name)=>Enum.Parse(Type.GetType("BeybladeCombat.FinishReason, Assembly-CSharp",true),name);

        [UnityTest]
        public IEnumerator ContactAndFinishBudgets_TrimActiveEffectsWithoutRebuilding()
        {
            var impact=Create("ImpactVfxController");var particles=Create("ImpactParticles");var finish=Create("FinishPresentationVfx");
            Assert.That((bool)Get(impact,"Ready")&&(bool)Get(particles,"Ready")&&(bool)Get(finish,"Ready"),Is.True);
            int children=_root.GetComponentsInChildren<Transform>(true).Length;
            void Saturate()
            {
                for(int i=0;i<30;i++)
                {
                    var point=new Vector3(i*.2f,.2f,0);
                    Call(impact,"Trigger",point,Vector3.zero,.14f,Color.cyan,Color.yellow,false);
                    Call(particles,"Emit",point,Vector3.forward,.14f,false,0f);
                }
                Call(particles,"Advance",0f);
            }
            Saturate();
            Assert.That(Count(impact,"ActiveCount"),Is.EqualTo(8));
            Assert.That(Count(particles,"ActiveSparkCount"),Is.EqualTo(72));
            Assert.That(Count(particles,"ActiveDustCount"),Is.EqualTo(18));
            Call(finish,"Begin",Vector3.left,Vector3.right,0,Reason("Burst"),Color.cyan,false);
            Call(finish,"Tick",.25f);int high=Count(finish,"ActivePieceCount");Assert.That(high,Is.GreaterThan(0));
            Tier("Medium");Call(impact,"Tick",0f);Call(particles,"Advance",0f);Call(finish,"Tick",0f);
            Assert.That(Count(impact,"ActiveCount"),Is.EqualTo(4));
            Assert.That(Count(impact,"ActiveVerticalCount"),Is.LessThanOrEqualTo(1));
            Assert.That(Count(particles,"ActiveSparkCount"),Is.EqualTo(36));
            Assert.That(Count(particles,"ActiveDustCount"),Is.EqualTo(8));
            Assert.That(Count(finish,"ActivePieceCount"),Is.LessThan(high));
            Tier("Low");Call(impact,"Tick",0f);Call(particles,"Advance",0f);Call(finish,"Tick",0f);
            Assert.That(Count(impact,"ActiveCount"),Is.EqualTo(2));Assert.That(Count(impact,"ActiveVerticalCount"),Is.Zero);
            Assert.That(Count(impact,"ActiveFlashCount"),Is.Zero);
            Assert.That(Count(particles,"ActiveSparkCount"),Is.EqualTo(18));Assert.That(Count(particles,"ActiveDustCount"),Is.Zero);
            Assert.That(Count(finish,"ActivePieceCount"),Is.Zero);
            Saturate();Assert.That(Count(impact,"ActiveCount"),Is.EqualTo(2));Assert.That(Count(particles,"ActiveSparkCount"),Is.EqualTo(18));
            Tier("Ultra");Saturate();Call(finish,"Tick",0f);
            Assert.That(Count(impact,"ActiveCount"),Is.EqualTo(8));Assert.That(Count(particles,"ActiveSparkCount"),Is.EqualTo(72));
            Assert.That(Count(finish,"ActivePieceCount"),Is.EqualTo(high));
            Call(impact,"SetReducedMotion",true);Call(particles,"SetReducedMotion",true);Call(finish,"Clear");
            Call(finish,"Begin",Vector3.left,Vector3.right,0,Reason("Burst"),Color.cyan,true);Saturate();
            Assert.That(Count(impact,"ActiveFlashCount"),Is.Zero);Assert.That(Count(impact,"ActiveVerticalCount"),Is.Zero);
            Assert.That(Count(particles,"ActiveSparkCount"),Is.Zero);Assert.That(Count(particles,"ActiveDustCount"),Is.Zero);
            Assert.That(Count(finish,"ActivePieceCount"),Is.Zero);
            Assert.That(_root.GetComponentsInChildren<Transform>(true).Length,Is.EqualTo(children));
            yield return null;LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SurgeBudget_ReusesPrewarmedRenderTargetAndDisablesPrivatePostFx()
        {
            var a=new GameObject("Source A");a.transform.SetParent(_root.transform,false);
            var b=new GameObject("Source B");b.transform.SetParent(_root.transform,false);
            var c=_root.AddComponent(Vfx("SpecialMoveCinematic"));
            Call(c,"Initialize",a.transform,b.transform,.4f,.4f,"a","b");
            Assert.That((bool)Call(c,"Prepare"),Is.True);
            var view=Get(c,"View");Assert.That(view,Is.Not.Null);
            int children=_root.GetComponentsInChildren<Transform>(true).Length;
            Assert.That((bool)Call(c,"Begin",0,0,false),Is.True);
            Call(c,"Advance",1.48f);int high=Count(c,"ActiveRibbonCount");Assert.That(high,Is.GreaterThan(13));
            Tier("Medium");Call(c,"Advance",0f);Assert.That(Count(c,"ActiveRibbonCount"),Is.LessThanOrEqualTo(27));
            Tier("Low");Call(c,"Advance",0f);Assert.That(Count(c,"ActiveRibbonCount"),Is.LessThanOrEqualTo(13));
            Assert.That(Count(c,"ActiveSpeedLineCount"),Is.Zero);
            var data=c.GetType().GetField("_cameraData",Members).GetValue(c);
            var post=data.GetType().GetProperty("renderPostProcessing");Assert.That((bool)post.GetValue(data),Is.False);
            Tier("High");Call(c,"Advance",0f);Assert.That(Count(c,"ActiveRibbonCount"),Is.EqualTo(high));
            Assert.That((bool)post.GetValue(data),Is.True);
            Quality.GetMethod("SetPostFx").Invoke(null,new object[]{false});Call(c,"Advance",0f);
            Assert.That((bool)post.GetValue(data),Is.False);
            Call(c,"Cancel");Assert.That(Count(c,"ActiveRibbonCount"),Is.Zero);
            Tier("Ultra");Assert.That((bool)Call(c,"Begin",1,0,false),Is.True);
            Assert.That(Get(c,"View"),Is.SameAs(view));
            Assert.That(_root.GetComponentsInChildren<Transform>(true).Length,Is.EqualTo(children));
            Call(c,"Tick",0f,false);Assert.That((bool)Get(c,"Active"),Is.False);
            yield return null;LogAssert.NoUnexpectedReceived();
        }
    }
}
