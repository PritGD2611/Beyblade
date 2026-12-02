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
        void Motion(int slot,Vector3 pos,Vector3 surface,float angle,float rpm,Vector2 velocity,bool grounded=true,bool live=true)
            =>Call("RenderSpinMotion",slot,pos,surface,Radius,angle,rpm,1f,velocity,grounded,Tint(slot),live);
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
            Assert.That(All().Length,Is.EqualTo(52));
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
            var tuning=TypeOf("BattleTuning").GetProperty("Current").GetValue(null);
            float reference=(float)tuning.GetType().GetField("ReferenceRpm").GetValue(tuning);
            Spin(0,a,0,reference);
            float fullWidth=cool.widthMultiplier;
            Assert.Greater(fullWidth,wide,"Legacy explicit RPM remains visible below full intensity.");
            Spin(0,a,0,reference*.5f);
            Assert.That(cool.widthMultiplier,Is.GreaterThan(wide).And.LessThan(fullWidth));
            Spin(0,a,0,reference*2f);
            Assert.That(cool.widthMultiplier,Is.EqualTo(fullWidth).Within(.0001f));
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
        public IEnumerator MotionHistory_TracksRealCurvesGroundHeightAndSignedAirSpirals()
        {
            var a=new Vector3(-.20f,.10f,0);
            var b=new Vector3(0,.14f,.12f);
            var c=new Vector3(.15f,.22f,.34f);
            Vector3 Ground(Vector3 p)=>p-Vector3.up*.04f;
            var fast=new Vector2(4,3);
            Motion(0,a,Ground(a),0,1250,fast);
            Motion(1,-a,Ground(-a),0,-1250,fast);
            var air=Slot(0,4);var opposite=Slot(1,4);
            Assert.That(air.gameObject.activeSelf,Is.True);
            Assert.That(air.GetPosition(24).y,Is.GreaterThan(air.GetPosition(0).y));
            Assert.That(air.GetPosition(4).z-a.z,Is.GreaterThan(0));
            Assert.That(opposite.GetPosition(4).z+a.z,Is.LessThan(0));
            Assert.That(Slot(0,2).gameObject.activeSelf,Is.False);
            var airFirst=air.GetPosition(0);
            AdvanceEnergy(.04f);
            Motion(0,b,Ground(b),45,1250,fast);
            AdvanceEnergy(.04f);
            Motion(0,c,Ground(c),90,1250,fast);
            Assert.That(Vector3.Distance(airFirst,air.GetPosition(0)),Is.GreaterThan(.1f));
            var wake=Slot(0,2);var floor=Slot(0,3);
            Assert.That(wake.positionCount,Is.EqualTo(3));
            Assert.That(floor.positionCount,Is.EqualTo(3));
            Assert.That(wake.GetPosition(0),Is.EqualTo(c+Vector3.up*.11f));
            Assert.That(wake.GetPosition(1),Is.EqualTo(b+Vector3.up*.11f));
            Assert.That(wake.GetPosition(2),Is.EqualTo(a+Vector3.up*.11f));
            Assert.That(floor.GetPosition(0),Is.EqualTo(Ground(c)+Vector3.up*.025f));
            Assert.That(floor.GetPosition(1),Is.EqualTo(Ground(b)+Vector3.up*.025f));
            Assert.That(floor.GetPosition(2),Is.EqualTo(Ground(a)+Vector3.up*.025f));
            float fastWidth=wake.widthMultiplier;
            Motion(0,c,Ground(c),90,1250,Vector2.one*.2f);
            Assert.That(wake.widthMultiplier,Is.LessThan(fastWidth));
            Assert.That(wake.positionCount,Is.EqualTo(3),"Repeated samples cannot fill the history");
            var airborne=c+new Vector3(.12f,.16f,.09f);
            float floorAlpha=floor.startColor.a;
            AdvanceEnergy(.06f);
            Motion(0,airborne,Ground(c),130,1250,fast,false);
            Assert.That(floor.positionCount,Is.EqualTo(3));
            Assert.That(floor.GetPosition(0),Is.EqualTo(Ground(c)+Vector3.up*.025f),"Airborne motion must not paint floor");
            Assert.That(floor.startColor.a,Is.LessThan(floorAlpha));
            AdvanceEnergy(.60f);
            Assert.That(floor.gameObject.activeSelf,Is.False);
            Assert.That(wake.gameObject.activeSelf,Is.False);
            Motion(0,c,Ground(c),170,1250,fast);
            Assert.That(floor.gameObject.activeSelf,Is.False,"Landing starts a new ground history");
            Motion(0,c+Vector3.right*.2f,Ground(c)+Vector3.right*.2f,200,1250,fast);
            Assert.That(floor.gameObject.activeSelf,Is.True);
            Motion(0,c+Vector3.right*4,Ground(c)+Vector3.right*4,220,1250,fast);
            Assert.That(floor.gameObject.activeSelf,Is.False,"Seek cannot bridge unrelated poses");
            Assert.That(wake.gameObject.activeSelf,Is.False);
            Motion(0,c,Ground(c),0,1250,fast,live:false);
            Assert.That(Enumerable.Range(0,6).All(i=>!Slot(0,i).gameObject.activeSelf),Is.True);
            Call("SetReducedMotion",true);
            Motion(1,c,Ground(c),0,1250,fast);
            Assert.That(Active().Length,Is.Zero);
            Assert.That(All().Length,Is.EqualTo(52));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator ImpactTiers_UseOneCompactArcAndDirectionalStreaks()
        {
            var pos=new Vector3(1,.3f,.4f);
            var inward=Vector3.left;
            Call("Impact",pos,.00299f,inward,true,0);
            Assert.That(Transient(),Is.Empty);
            Call("Impact",pos,.003f,inward,true,0);
            Assert.That(Transient().Length,Is.EqualTo(1));
            float lightWidth=Transient().Single().widthMultiplier;
            Call("Clear");
            Call("Impact",pos,.02499f,inward,true,0);
            Assert.That(Transient().Length,Is.EqualTo(1));
            Call("Clear");
            Call("Impact",pos,.025f,inward,true,0);
            Assert.That(Transient().Length,Is.EqualTo(5));
            Call("Clear");
            Call("Impact",pos,.07499f,inward,true,0);
            Assert.That(Transient().Length,Is.EqualTo(5));
            Call("Clear");
            Call("Impact",pos,.075f,inward,true,0);
            var wall=Transient();
            Assert.That(wall.Length,Is.EqualTo(9));
            var wallArc=wall.Single(l=>Mathf.Abs(l.GetPosition(0).y-l.GetPosition(24).y)<.0001f);
            Assert.That(wallArc.widthMultiplier,Is.GreaterThan(lightWidth));
            Assert.That(wallArc.widthMultiplier,Is.LessThan(.04f));
            foreach(var line in wall)
                for(int i=0;i<line.positionCount;i++)
                    Assert.That(Vector3.Dot(line.GetPosition(i)-pos,inward),Is.GreaterThanOrEqualTo(-.001f),"Wall accents stay inside the inward half-plane");
            Call("Clear");
            Call("Impact",pos,.075f,Vector3.forward,false,0);
            var clash=Transient();
            Assert.That(clash.Length,Is.EqualTo(11));
            var clashArc=clash.Single(l=>Mathf.Abs(l.GetPosition(0).y-l.GetPosition(24).y)<.0001f);
            var blend=Color.Lerp(Tint(0),Tint(1),.5f);
            Assert.That(clashArc.endColor.r,Is.EqualTo(blend.r).Within(.005f));
            Assert.That(clashArc.endColor.g,Is.EqualTo(blend.g).Within(.005f));
            Assert.That(clashArc.endColor.b,Is.EqualTo(blend.b).Within(.005f));
            Assert.That(clashArc.startColor.a,Is.LessThan(.5f));
            AdvanceEnergy(.26f);
            Assert.That(Transient(),Is.Empty);
            Call("LaunchIgnition",pos,0,Radius);
            Assert.That(Transient().Length,Is.EqualTo(10));
            Call("Clear");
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
            Assert.That(All().Length,Is.EqualTo(52));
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
