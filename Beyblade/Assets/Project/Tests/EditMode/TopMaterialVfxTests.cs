using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class TopMaterialVfxTests
    {
        static Type ThemeType => Type.GetType("BeybladeCombat.Vfx.TopVfxTheme, Assembly-CSharp", true);
        static Type ControllerType => Type.GetType("BeybladeCombat.Vfx.TopMaterialVfx, Assembly-CSharp", true);
        static Type StateType => Type.GetType("BeybladeCombat.TopState, Assembly-CSharp", true);
        static float ReferenceRpm => GameApi.Get<float>(GameApi.Type("BattleTuning").GetProperty("Current").GetValue(null),"ReferenceRpm");

        [TestCase("Blade")]
        [TestCase("Ratchet")]
        [TestCase("Tip")]
        public void ThemeUsesBoundedReadOnlyPoseResponse(string part)
        {
            var theme = Resources.Load("Vfx/Top" + part + "Theme", ThemeType);
            Assert.NotNull(theme);
            var evaluate = ThemeType.GetMethod("Evaluate");
            Vector3 Response(float rpm, float stability, float stress, float rotation, bool terminal, bool frozen) =>
                (Vector3)evaluate.Invoke(theme, new object[] { rpm, stability, stress, rotation, terminal, frozen });
            Vector3 idle = Response(0,1,0,90,false,false);
            Vector3 healthy = Response(ReferenceRpm,1,0,90,false,false);
            Vector3 fatigue = Response(ReferenceRpm,.1f,.95f,90,false,false);
            Vector3 frozen = Response(ReferenceRpm,.1f,.95f,90,false,true);
            Assert.That(idle, Is.EqualTo(new Vector3(0,0,1)));
            Assert.That(healthy, Is.EqualTo(new Vector3(1,0,1)));
            Assert.That(Response(1250f,1,0,90,false,false).x, Is.EqualTo(1250f/ReferenceRpm).Within(.0001f));
            Assert.That(Response(ReferenceRpm*.5f,1,0,90,false,false).x, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(fatigue.y, Is.GreaterThan(.65f));
            Assert.That(fatigue.z, Is.InRange(.85f,.9999f));
            Assert.That(frozen, Is.EqualTo(new Vector3(fatigue.x,fatigue.y,1)));
            Assert.That(Response(1250,.1f,1,90,true,false), Is.EqualTo(idle));
            Assert.That(Response(float.PositiveInfinity,float.NaN,float.NaN,float.NaN,false,false), Is.EqualTo(idle));
            Assert.That(Response(ReferenceRpm*2,1,0,0,false,false), Is.EqualTo(healthy));
        }

        [Test]
        public void StageMaterialSlotsKeepSourceColorAndRestoreOnRelease()
        {
            var shader = Resources.Load<Shader>("BCSTopAlloy");
            Assert.NotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            // Some headless runners do not expose a supported shader device.
            if (!shader.isSupported) Assert.Ignore("GPU shader support is checked in graphical acceptance.");
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/OriginalMaterials/BCS_Cobalt.mat");
            Assert.NotNull(source);
            Color color = source.GetColor("_BaseColor");
            float metallic = source.GetFloat("_Metallic");
            var stage = new GameObject("Material isolation test");
            try
            {
                var a = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                a.transform.SetParent(stage.transform,false);
                b.transform.SetParent(stage.transform,false);
                var ar = a.GetComponent<MeshRenderer>();
                var br = b.GetComponent<MeshRenderer>();
                ar.sharedMaterial = br.sharedMaterial = source;
                var controller = stage.AddComponent(ControllerType);
                ControllerType.GetMethod("Initialize").Invoke(controller,new object[] { new[] { a.transform },new[] { b.transform } });
                var am = ar.sharedMaterial;
                var bm = br.sharedMaterial;
                Assert.AreNotSame(source,am);
                Assert.AreNotSame(am,bm);
                Assert.AreSame(shader,am.shader);
                // Unity's SetColor/GetColor round-trip may differ by a float ULP
                // when the material color is copied between shader instances.
                Assert.That(Vector4.Distance((Vector4)am.GetColor("_BaseColor"),(Vector4)color),Is.LessThan(.00001f));
                Assert.That(am.GetFloat("_Metallic"),Is.GreaterThanOrEqualTo(metallic));
                Assert.That(am.GetColor("_TeamColor").b,Is.GreaterThan(am.GetColor("_TeamColor").r));
                Assert.That(bm.GetColor("_TeamColor").r,Is.GreaterThan(bm.GetColor("_TeamColor").b));
                ControllerType.GetMethod("SetLocalSlot").Invoke(controller,new object[] { 1 });
                Assert.That(am.GetColor("_TeamColor").r,Is.GreaterThan(am.GetColor("_TeamColor").b));
                Assert.That(bm.GetColor("_TeamColor").b,Is.GreaterThan(bm.GetColor("_TeamColor").r));
                object state = Activator.CreateInstance(StateType);
                StateType.GetField("Rpm").SetValue(state,ReferenceRpm);
                StateType.GetField("Stability").SetValue(state,.1f);
                StateType.GetField("Rotation").SetValue(state,90f);
                ControllerType.GetMethod("Observe").Invoke(controller,new[] {state,Activator.CreateInstance(StateType),(object)1,false});
                Assert.That(am.GetVector("_SpinResponse").x,Is.EqualTo(1f));
                Assert.That(am.GetVector("_SpinResponse").z,Is.LessThan(1f));
                ControllerType.GetMethod("SetStatic").Invoke(controller,new object[] {true});
                Assert.That(am.GetVector("_SpinResponse").z,Is.EqualTo(1f));
                Assert.That(source.GetColor("_BaseColor"),Is.EqualTo(color));
                Assert.That(source.GetFloat("_Metallic"),Is.EqualTo(metallic));
                Assert.That(stage.GetComponentsInChildren<Renderer>().Length,Is.EqualTo(2));
                ControllerType.GetMethod("ReleaseBindings",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(controller,null);
                Assert.AreSame(source,ar.sharedMaterial);
                Assert.AreSame(source,br.sharedMaterial);
                Assert.IsTrue(am == null && bm == null);
                Object.DestroyImmediate(controller);
            }
            finally { Object.DestroyImmediate(stage); }
        }
    }
}
