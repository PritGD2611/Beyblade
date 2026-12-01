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
    public sealed class ArenaEnergyVfxTests
    {
        GameObject root;
        Component effects;
        const float Radius=.37f;
        static Type TypeOf(string name)
        {
            var t=AppDomain.CurrentDomain.GetAssemblies()
                .Select(a=>a.GetType("BeybladeCombat."+name,false)).FirstOrDefault(x=>x!=null);
            Assert.That(t,Is.Not.Null,name);
            return t;
        }
        object Call(string method,params object[] args)
        {
            var m=effects.GetType().GetMethods(BindingFlags.Public|BindingFlags.Instance)
                .SingleOrDefault(x=>x.Name==method&&x.GetParameters().Length==args.Length&&
                    x.GetParameters().Select((p,i)=>args[i]==null||p.ParameterType.IsInstanceOfType(args[i])).All(v=>v));
            Assert.That(m,Is.Not.Null,method);
            return m.Invoke(effects,args);
        }
        bool Ready=>(bool)effects.GetType().GetProperty("EnergyEffectsReady").GetValue(effects);
        Color Tint(int slot)=>(Color)effects.GetType().GetMethod("SlotTint",BindingFlags.Public|BindingFlags.Static)
            .Invoke(null,new object[]{slot});
        void Spin(int slot,Vector3 pos,float angle,float rpm,float stability=1,bool live=true)
            =>Call("RenderSpinEffects",slot,pos,Radius,angle,rpm,stability,Tint(slot),live);
        LineRenderer[] All()=>root.GetComponentsInChildren<LineRenderer>(true)
            .Where(l=>l.name.StartsWith("Energy ",StringComparison.Ordinal)).ToArray();
        LineRenderer[] Active()=>All().Where(l=>l.gameObject.activeSelf).ToArray();
        LineRenderer Slot(int slot,int ribbon)=>All().Single(l=>l.name=="Energy slot "+slot+" ribbon "+ribbon);
        LineRenderer[] Transient()=>Active().Where(l=>l.name.StartsWith("Energy transient ",StringComparison.Ordinal)).ToArray();
        void AdvanceEnergy(float seconds)
        {
            var energy=effects.GetType().GetField("_energy",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(effects);
            energy.GetType().GetMethod("Advance",BindingFlags.Instance|BindingFlags.Public).Invoke(energy,new object[]{seconds});
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            root=new GameObject("Energy VFX tests");
            effects=root.AddComponent(TypeOf("ArenaEffects"));
            var catalog=Resources.Load("CombatCatalog",TypeOf("CombatCatalog"));
            Assert.That(catalog!=null,Is.True,"Use actual imported Resources catalog");
            Call("Initialize",catalog);
            yield return null;
            Assert.That(Ready,Is.True,"Resources shader must be present and supported");
            Assert.That(All().Length,Is.EqualTo(46));
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(root)Object.Destroy(root);
            yield return null;
        }
        [UnityTest]
        public IEnumerator SlotArcs_UseAuthoritativePoseRpmStabilityAndMotion_AndClearHistory()
        {
            var a=new Vector3(-1,.32f,.2f);var b=new Vector3(1,.15f,-.1f);
            Spin(0,a,0,1250);Spin(1,b,30,900);
            Assert.That(Active().Length,Is.EqualTo(4));
            var cool=Slot(0,0);var warm=Slot(1,0);
            Assert.That(cool.sharedMaterial.shader.name,Is.EqualTo("BeybladeCombat/Additive Energy Ribbon"));
            Assert.That(cool.sharedMaterial.GetFloat("_Gain"),Is.GreaterThan(1));
            Assert.That(warm.startColor.r,Is.GreaterThan(warm.startColor.b));
            Assert.That(cool.startColor.b,Is.GreaterThan(cool.startColor.r));
            Assert.That(warm.sharedMaterial,Is.SameAs(cool.sharedMaterial));
            Vector3 center=a+Vector3.up*.11f;
            for(int i=0;i<cool.positionCount;i++)
            {
                Vector3 d=cool.GetPosition(i)-center;
                Assert.That(d.y,Is.EqualTo(0).Within(.001f));
                Assert.That(d.magnitude,Is.EqualTo(Radius*1.22f).Within(.002f),
                    "Arcs must remain outside the blade");
            }
            var first=cool.GetPosition(0);float wide=cool.widthMultiplier;
            Spin(0,a,90,400);
            Assert.That(Vector3.Distance(cool.GetPosition(0),first),Is.GreaterThan(.1f));
            Assert.That(cool.widthMultiplier,Is.LessThan(wide));
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.False,"Stationary pose has no wake");
            Spin(0,a,90,400,.2f);
            Assert.That(Mathf.Abs(Vector3.Distance(cool.GetPosition(4),center)-Radius*1.22f),Is.GreaterThan(.002f));
            var next=a+new Vector3(.12f,0,0);
            Spin(0,next,95,1000);
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.True);
            Assert.That(Slot(0,2).GetPosition(24).x,Is.LessThan(next.x-Radius));
            Vector3 wakeEnd=Slot(0,2).GetPosition(24);
            Spin(0,next,95,1000);
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.True,"Repeated fixed-step sample must not flicker");
            Assert.That(Slot(0,2).GetPosition(24),Is.EqualTo(wakeEnd));
            Spin(0,next,100,1000);
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.False,"A fresh stationary pose clears the wake");
            Spin(0,next+Vector3.right*4,100,1000);
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.False,"Discontinuous seek must not streak across bowl");
            Spin(0,next,110,0);
            Assert.That(Enumerable.Range(0,3).All(i=>!Slot(0,i).gameObject.activeSelf),Is.True);
            Assert.That(Slot(1,0).gameObject.activeSelf,Is.True);
            Spin(1,b,30,900,live:false);
            Assert.That(Active().Length,Is.Zero);
            Spin(1,b+Vector3.right*.15f,40,900);
            Assert.That(Slot(1,2).gameObject.activeSelf,Is.False,"Pause cleared motion history");
            Spin(1,new Vector3(float.NaN,0,0),40,900);
            Assert.That(Active().Length,Is.Zero);
            Call("Clear");
            Assert.That(Active().Length,Is.Zero);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator Transients_AreStrengthScaledBoundedAndExpire_WithReducedMotionSuppression()
        {
            Vector3 pos=new Vector3(.2f,.3f,.1f);
            int children=root.transform.childCount;
            Assert.That(Active().Length,Is.Zero);
            Call("Impact",pos,.004f,Vector3.forward,true,0);
            Assert.That(Transient().Length,Is.EqualTo(1));
            float weakWidth=Transient().Single().widthMultiplier;
            Assert.That(Transient().Single().startColor.b,Is.GreaterThan(Transient().Single().startColor.r));
            Call("SetLocalSlot",1);
            Assert.That(Active().Length,Is.Zero,"Changing local view clears prior-color effects");
            Assert.That((Color)Call("TintForSlot",1),Is.EqualTo(Tint(0)));
            Assert.That((Color)Call("TintForSlot",0),Is.EqualTo(Tint(1)));
            Call("Impact",pos,.004f,Vector3.forward,true,1);
            Assert.That(Transient().Single().startColor.b,Is.GreaterThan(Transient().Single().startColor.r));
            Call("SetLocalSlot",0);
            Call("Clear");
            Call("Impact",pos,.14f,Vector3.forward,false,1);
            Assert.That(Transient().Length,Is.GreaterThan(2));
            Assert.That(Transient().Any(l=>l.startColor.b>l.startColor.r),Is.True);
            Assert.That(Transient().Any(l=>l.startColor.r>l.startColor.b),Is.True);
            Assert.That(Transient().Max(l=>l.widthMultiplier),Is.GreaterThan(weakWidth*2));
            Assert.That(Transient().Any(l=>Vector3.Distance(l.GetPosition(0),l.GetPosition(24))>.5f),Is.True,
                "Strong contact includes legible streaks");
            Call("Clear");
            Call("LaunchIgnition",pos,0,Radius);
            Call("LaunchIgnition",-pos,1,Radius);
            Assert.That(Transient().Length,Is.EqualTo(20));
            var first=Transient().First();
            var initial=first.GetPosition(0);
            AdvanceEnergy(.04f);
            Assert.That(Vector3.Distance(first.GetPosition(0),initial),Is.GreaterThan(0));
            AdvanceEnergy(.17f);
            Assert.That(Transient().Length,Is.Zero,"Ignition residue expires within .21 seconds");
            Call("LaunchIgnition",pos+Vector3.left*2,0,Radius);
            Call("LaunchIgnition",pos+Vector3.right*2,1,Radius);
            Call("Impact",pos,.035f,Vector3.forward,false,0);
            Assert.That(Transient().All(l=>Vector3.Distance(l.GetPosition(0),pos)<.65f),Is.True,
                "Meaningful contact replaces distant ignition residue");
            Assert.That(Transient().Length,Is.GreaterThan(2));
            for(int i=0;i<60;i++)
            {
                Call("Impact",pos,.14f,Vector3.forward,false,i%2);
                Call("Burst",pos,i%2);
                Call("VictoryCelebration",pos,i%2,Radius);
            }
            Assert.That(Transient().Length,Is.EqualTo(40),"Transient pool must reuse fixed capacity");
            Assert.That(All().Length,Is.EqualTo(46));
            Assert.That(root.transform.childCount,Is.EqualTo(children));
            yield return new WaitForSecondsRealtime(.85f);
            Assert.That(Transient().Length,Is.Zero);
            Spin(0,pos,0,1000);
            Call("LaunchIgnition",pos,0,Radius);
            Call("SetReducedMotion",true);
            Assert.That(Active().Length,Is.Zero);
            Spin(0,pos,0,1250);Spin(1,-pos,0,1250);
            Call("Impact",pos,.14f,Vector3.forward,false,0);
            Call("LaunchIgnition",pos,0,Radius);
            Call("Burst",pos,1);
            Call("VictoryCelebration",pos,1,Radius);
            Assert.That(Active().Length,Is.Zero,"Reduced motion suppresses all additive bursts and spin movement");
            Call("SetReducedMotion",false);
            Spin(0,pos,0,1000);Call("VictoryCelebration",pos,0,Radius);
            Assert.That(Active().Length,Is.GreaterThan(0));
            Call("Clear");
            Assert.That(Active().Length,Is.Zero);
            Spin(0,pos+Vector3.right*.15f,15,1000);
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.False,"Scrub clear resets wake history");
            root.SetActive(false);
            Assert.That(Active().Length,Is.Zero,"Disable clears pooled renderers");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
