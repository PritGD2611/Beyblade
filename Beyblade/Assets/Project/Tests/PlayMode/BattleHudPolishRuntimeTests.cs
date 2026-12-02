using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class BattleHudPolishRuntimeTests
    {
        static Type Resolve(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).First(t=>t!=null);
        static object Call(Component instance,string name,params object[] args)
        {
            var m=instance.GetType().GetMethods(BindingFlags.Public|BindingFlags.Instance)
                .Single(x=>x.Name==name&&x.GetParameters().Length==args.Length&&
                    x.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(x=>x));
            return m.Invoke(instance,args);
        }

        [UnityTest]
        public IEnumerator ExactTelemetryAndStaticModesPreserveLiveActionContract()
        {
            var root=new GameObject("Battle HUD polish test");
            try
            {
                var hud=root.AddComponent(Resolve("BeybladeCombat.GameHud"));
                string dispatched=null;
                Call(hud,"Initialize",(Action<string>)(label=>dispatched=label));
                var topType=Resolve("BeybladeCombat.TopState");
                object State(float rpm,float stability,float stress)
                {
                    object top=Activator.CreateInstance(topType);
                    topType.GetField("Rpm").SetValue(top,rpm);
                    topType.GetField("Stability").SetValue(top,stability);
                    topType.GetField("BurstStress").SetValue(top,stress);
                    return top;
                }
                var textType=Resolve("UnityEngine.UI.Text");
                var imageType=Resolve("UnityEngine.UI.Image");
                string Label(Transform target)=>(string)textType.GetProperty("text").GetValue(target.GetComponent(textType));
                object a=State(900,.9f,.1f), b=State(800,.8f,.2f);
                Call(hud,"ShowBattle",a,b,1f,"LIVE");
                var player=root.GetComponentsInChildren<RectTransform>(false).Single(x=>x.name=="PLAYER 01");
                var fill=(RectTransform)player.Find("STABILITY/Bar/Fill");
                Assert.AreEqual(.9f,fill.anchorMax.x,.0001f);
                Canvas.ForceUpdateCanvases();
                foreach(string meter in new[]{"STABILITY","BURST STRESS"})
                foreach(string part in new[]{"Label","Value"})
                {
                    var rect=(RectTransform)player.Find(meter+"/"+part);
                    var label=rect.GetComponent(textType);
                    Assert.Greater(rect.rect.height,20f,"Meter text needs a complete line box.");
                    var generator=textType.GetProperty("cachedTextGenerator").GetValue(label);
                    int vertices=(int)generator.GetType().GetProperty("vertexCount").GetValue(generator);
                    Assert.Greater(vertices,4,meter+"/"+part+" must render visible glyphs.");
                }
                Call(hud,"ShowBattleActions","Toggle telemetry","Main menu");
                Assert.IsTrue((bool)Call(hud,"MoveLiveActionFocus",1));
                Assert.IsTrue((bool)Call(hud,"ActivateFocusedLiveAction"));
                Assert.AreEqual("Toggle telemetry",dispatched);
                yield return null;
                a=State(450,.15f,.93f);
                Call(hud,"ShowBattle",a,b,2f,"LIVE");
                Assert.AreEqual("450 RPM",Label(player.Find("Spin speed")));
                Assert.AreEqual("15%",Label(player.Find("STABILITY/Value")));
                Assert.AreEqual("93%",Label(player.Find("BURST STRESS/Value")));
                Assert.That(fill.anchorMax.x,Is.GreaterThan(.15f).And.LessThanOrEqualTo(.9f));
                Assert.IsTrue(((Behaviour)player.Find("Low stability warning").GetComponent(imageType)).enabled);
                Call(hud,"SetPresentationReducedMotion",true);
                Call(hud,"ShowBattle",a,b,2f,"LIVE");
                Assert.AreEqual(.15f,fill.anchorMax.x,.0001f);
                Call(hud,"SetPresentationReducedMotion",false);
                a=State(350,.62f,.4f);
                Call(hud,"ShowBattle",a,b,1f,"REPLAY PAUSED");
                Assert.AreEqual(.62f,fill.anchorMax.x,.0001f);
                Assert.AreEqual("62%",Label(player.Find("STABILITY/Value")));
                Assert.IsFalse(((Behaviour)player.Find("Low stability warning").GetComponent(imageType)).enabled);
                Call(hud,"SetAccessibility",1.25f,true);
                a=State(250,.22f,.7f);
                Call(hud,"ShowBattle",a,b,3f,"LAB PAUSED");
                Assert.AreEqual(.22f,fill.anchorMax.x,.0001f);
                Assert.AreEqual("22%",Label(player.Find("STABILITY/Value")));
                var panel=player.GetComponent(imageType);
                Color color=(Color)imageType.GetProperty("color").GetValue(panel);
                Assert.AreEqual(1f,color.a);
                Assert.Less(color.r,.03f);
                Canvas.ForceUpdateCanvases();
                Assert.That(player.rect.height,Is.LessThan(200f));
            }
            finally {Object.Destroy(root);}
            yield return null;
        }
    }
}
