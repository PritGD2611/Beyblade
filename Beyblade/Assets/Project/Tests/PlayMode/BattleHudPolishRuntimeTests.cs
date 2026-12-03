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
        public IEnumerator DuelTelemetryRetainsContactsBeforeRosterAndBetweenF3Toggles()
        {
            var root=new GameObject("Duel telemetry test");
            try
            {
                var hud=root.AddComponent(Resolve("BeybladeCombat.GameHud"));
                Call(hud,"Initialize",(Action<string>)(_=>{}));
                Call(hud,"ResetIndexedTelemetry");
                var topType=Resolve("BeybladeCombat.TopState");
                var states=Array.CreateInstance(topType,2);
                var names=new[]{"Player","Rival"};
                var eliminated=new bool[2];
                void State(int slot,float rpm)
                {
                    var value=Activator.CreateInstance(topType);
                    topType.GetField("Rpm").SetValue(value,rpm);
                    topType.GetField("Stability").SetValue(value,.9f);
                    states.SetValue(value,slot);
                }
                void Contact(float impulse)
                {
                    var impact=Activator.CreateInstance(Resolve("BeybladeCombat.Impact"));
                    impact.GetType().GetField("Impulse").SetValue(impact,impulse);
                    impact.GetType().GetField("A").SetValue(impact,0);
                    impact.GetType().GetField("B").SetValue(impact,1);
                    Call(hud,"RecordImpact",impact);
                }
                State(0,7200f);State(1,6900f);
                Call(hud,"ShowBattle",states.GetValue(0),states.GetValue(1),1f,"LIVE");
                Contact(.125f);
                Call(hud,"ShowBattle",states,eliminated,names,0,2f,"LIVE",true);
                var roster=root.GetComponentsInChildren<RectTransform>(false).Single(x=>x.name=="Competitor roster");
                var textType=Resolve("UnityEngine.UI.Text");
                string Telemetry(int slot)=>(string)textType.GetProperty("text").GetValue(roster.Find("Competitor "+(slot+1)+"/Telemetry").GetComponent(textType));
                Assert.That(Telemetry(0),Does.Contain(.125f.ToString("F3")+" Ns"));
                Assert.That(Telemetry(1),Does.Contain(.125f.ToString("F3")+" Ns"));
                State(0,7100f);State(1,6850f);
                Call(hud,"ShowBattle",states,eliminated,names,0,3f,"LIVE",true);
                Assert.That(Telemetry(0),Does.Contain("-100 RPM/s"));
                Assert.That(Telemetry(1),Does.Contain("-50 RPM/s"));
                Call(hud,"ShowBattle",states.GetValue(0),states.GetValue(1),3f,"LIVE");
                Contact(.250f);
                State(0,7000f);State(1,6800f);
                Call(hud,"ShowBattle",states,eliminated,names,0,4f,"LIVE",true);
                Assert.That(Telemetry(0),Does.Contain("-100 RPM/s").And.Contain(.250f.ToString("F3")+" Ns").And.Contain("4s"));
                Assert.That(Telemetry(1),Does.Contain("-50 RPM/s"));
            }
            finally{Object.Destroy(root);}
            yield return null;
        }

        [UnityTest]
        public IEnumerator EightSlotRosterShowsSpectatingAndRestoresLegacyCards()
        {
            var root=new GameObject("Indexed HUD test");
            try
            {
                var hud=root.AddComponent(Resolve("BeybladeCombat.GameHud"));
                Call(hud,"Initialize",(Action<string>)(_=>{}));
                var topType=Resolve("BeybladeCombat.TopState");
                var states=Array.CreateInstance(topType,8);
                var gone=new bool[8];
                var names=Enumerable.Range(1,8).Select(i=>"Rival "+i).ToArray();
                for(int i=0;i<8;i++)
                {
                    var state=Activator.CreateInstance(topType);
                    topType.GetField("Rpm").SetValue(state,7500f-i*100);
                    topType.GetField("Stability").SetValue(state,.9f);
                    topType.GetField("BurstStress").SetValue(state,.2f);
                    states.SetValue(state,i);
                }
                Call(hud,"ShowBattle",states,gone,names,6,1f,"LIVE",true);
                yield return null;
                var roster=root.GetComponentsInChildren<RectTransform>(false).Single(x=>x.name=="Competitor roster");
                var textType=Resolve("UnityEngine.UI.Text");
                string Label(Transform target)=>(string)textType.GetProperty("text").GetValue(target.GetComponent(textType));
                Assert.AreEqual("8/8 REMAINING",Label(roster.Find("Remaining competitors")));
                var local=roster.Find("Competitor 7");
                Assert.That(Label(local.Find("Identity")),Does.Contain("YOU"));
                Assert.AreEqual(6900f.ToString("N0")+" RPM",Label(local.Find("RPM")));
                Assert.That(Label(local.Find("Telemetry")),Does.Contain("RPM/s"));
                gone[6]=true;
                Call(hud,"ShowBattle",states,gone,names,6,1.2f,"LIVE",true);
                Assert.That(Label(roster.Find("Remaining competitors")),Does.Contain("7/8 REMAINING").And.Contain("SPECTATING"));
                Assert.AreEqual("ELIMINATED",Label(local.Find("RPM")));
                Assert.Less(local.GetComponent<CanvasGroup>().alpha,1f);
                // High contrast retains an explicit eliminated state rather than
                // fading text into an unreadable panel. 125% text is bounded by
                // the same roster/card geometry.
                Call(hud,"SetAccessibility",1.25f,true);
                Call(hud,"ShowBattle",states,gone,names,6,1.3f,"LIVE",true);
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(1f,local.GetComponent<CanvasGroup>().alpha);
                Assert.AreEqual("ELIMINATED",Label(local.Find("RPM")));
                Assert.That(Label(roster.Find("Remaining competitors")),Does.Contain("SPECTATING"));
                var imageType=Resolve("UnityEngine.UI.Image");
                var panel=local.GetComponent(imageType);
                var color=(Color)imageType.GetProperty("color").GetValue(panel);
                Assert.AreEqual(1f,color.a);
                Assert.Less(color.r,.03f);
                foreach(int slot in Enumerable.Range(1,8))
                {
                    var card=(RectTransform)roster.Find("Competitor "+slot);
                    foreach(string child in new[]{"Identity","RPM","Stability and stress","Telemetry"})
                    {
                        var rect=(RectTransform)card.Find(child);
                        var label=rect.GetComponent(textType);
                        Assert.Greater(rect.rect.height,0f);
                        Assert.Greater(rect.rect.width,0f);
                        var generator=textType.GetProperty("cachedTextGenerator").GetValue(label);
                        Assert.Greater((int)generator.GetType().GetProperty("vertexCount").GetValue(generator),4,
                            "High contrast 125% "+slot+"/"+child+" renders glyphs.");
                        Assert.AreEqual(1,(int)generator.GetType().GetProperty("lineCount").GetValue(generator),
                            "Each indexed metric remains on one line.");
                    }
                }
                Call(hud,"ShowBattle",states.GetValue(0),states.GetValue(1),2f,"LIVE");
                Assert.IsFalse(roster.gameObject.activeSelf);
                Assert.IsTrue(root.GetComponentsInChildren<RectTransform>(false).Any(x=>x.name=="PLAYER 01"));
            }
            finally{Object.Destroy(root);}
            yield return null;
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
                // The readable meter rows now require a taller card. Preserve
                // the compactness invariant relative to the actual safe arena,
                // and check that none of the authored content spills outside it.
                var safeArena=(RectTransform)player.parent;
                Rect BoundsIn(RectTransform target,RectTransform parent)
                {
                    var corners=new Vector3[4];
                    target.GetWorldCorners(corners);
                    var min=parent.InverseTransformPoint(corners[0]);
                    var max=parent.InverseTransformPoint(corners[2]);
                    return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                }
                Rect playerBounds=BoundsIn(player,safeArena);
                Assert.That(playerBounds.height,Is.LessThanOrEqualTo(safeArena.rect.height/3f),
                    "Readable fighter card must leave most of the safe arena free.");
                Assert.That(playerBounds.yMin,Is.GreaterThanOrEqualTo(safeArena.rect.yMin));
                Assert.That(playerBounds.yMax,Is.LessThanOrEqualTo(safeArena.rect.yMax));
                Assert.IsFalse(playerBounds.Overlaps(BoundsIn((RectTransform)safeArena.Find("Match clock"),safeArena)));
                Assert.IsFalse(playerBounds.Overlaps(BoundsIn((RectTransform)safeArena.Find("OPPONENT 02"),safeArena)));
                foreach(string meter in new[]{"STABILITY","BURST STRESS"})
                {
                    var meterRect=(RectTransform)player.Find(meter);
                    foreach(string part in new[]{"Label","Value","Bar"})
                    {
                        var rect=(RectTransform)meterRect.Find(part);
                        Rect bounds=BoundsIn(rect,player);
                        Assert.That(bounds.yMin,Is.GreaterThanOrEqualTo(player.rect.yMin-.01f));
                        Assert.That(bounds.yMax,Is.LessThanOrEqualTo(player.rect.yMax+.01f));
                        if(part=="Bar") continue;
                        Assert.That(rect.rect.height,Is.GreaterThan(20f));
                        var generator=textType.GetProperty("cachedTextGenerator").GetValue(rect.GetComponent(textType));
                        Assert.That((int)generator.GetType().GetProperty("vertexCount").GetValue(generator),Is.GreaterThan(4),
                            "125% high-contrast meter text must still render visible glyphs.");
                    }
                }
            }
            finally {Object.Destroy(root);}
            yield return null;
        }
    }
}
