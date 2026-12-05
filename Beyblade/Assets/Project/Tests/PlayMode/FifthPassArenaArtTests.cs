using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // The PlayMode asmdef cannot reference Assembly-CSharp directly; exercise its public API
    // through reflection, as ArenaRuntimeSmokeTests does. Use the imported Resources asset,
    // never CreateStarter or a synthetic catalog.
    public sealed class FifthPassArenaArtTests
    {
        const float WorldScale = 10f;
        Scene originalScene, testScene;
        GameObject[] oldCameras = Array.Empty<GameObject>();
        Color previousAmbient;
        bool ambientCaptured;
        Component arena;
        Object catalog;

        static Type GameType(string name)
        {
            var result = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BeybladeCombat." + name, false)).FirstOrDefault(t => t != null);
            Assert.That(result, Is.Not.Null, "Missing production type " + name);
            return result;
        }

        static object Get(object value, string name)
        {
            var type = value.GetType();
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public);
            if (field != null) return field.GetValue(value);
            var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null, type.Name + "." + name);
            return property.GetValue(value);
        }

        static object Call(object value, string name, params object[] args)
        {
            var method = value.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .SingleOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            Assert.That(method, Is.Not.Null, value.GetType().Name + "." + name);
            return method.Invoke(value, args);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            originalScene = SceneManager.GetActiveScene();
            previousAmbient = RenderSettings.ambientLight;
            ambientCaptured = true;
            testScene = SceneManager.CreateScene("FifthPassArenaArt_" + Guid.NewGuid().ToString("N"));
            Assert.That(SceneManager.SetActiveScene(testScene), Is.True);
            oldCameras = GameObject.FindGameObjectsWithTag("MainCamera");
            foreach (var old in oldCameras) old.tag = "Untagged";
            var camera = new GameObject("Fifth-pass test camera", typeof(Camera));
            camera.tag = "MainCamera";
            camera.GetComponent<Camera>().aspect = 16f / 9f;
            new GameObject("Fifth-pass test light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
            Assert.That(catalog != null, Is.True, "Real imported Resources catalog is required.");
            arena = new GameObject("Fifth-pass test arena").AddComponent(GameType("ArenaPresentation"));
            Call(arena, "Initialize", catalog);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (originalScene.IsValid() && originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
            foreach (var old in oldCameras) if (old) old.tag = "MainCamera";
            if (testScene.IsValid() && testScene.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(testScene);
                if (unload != null) yield return unload;
            }
            if (ambientCaptured) RenderSettings.ambientLight = previousAmbient;
            oldCameras = Array.Empty<GameObject>();
            arena = null;
        }

        object Definition(string collection, string id) => ((Array)Get(catalog, collection)).Cast<object>()
            .Single(x => (string)Get(x, "Id") == id);

        Array Parts(params string[] ids)
        {
            var parts = Array.CreateInstance(GameType("TopPart"), ids.Length);
            for (int i = 0; i < ids.Length; i++) parts.SetValue(Definition("Parts", ids[i]), i);
            return parts;
        }

        void Build(string stadium)
        {
            Call(arena, "Build", Definition("Stadiums", stadium),
                Parts("blade_ember", "ratchet_standard", "tip_ball"),
                Parts("blade_aegis", "ratchet_anchor", "tip_flat"));
            Call(arena, "SetLocalSlot", 0);
        }

        Transform Stage => arena.transform.Find("Arena Presentation");
        Transform Player => Stage.Find("Player");
        Transform Opponent => Stage.Find("Opponent");

        GameObject Model(string field)
        {
            var model = Get(catalog, field) as GameObject;
            Assert.That(model != null, Is.True, "Missing imported catalog reference " + field);
            Assert.That(model.GetComponentsInChildren<MeshFilter>(true).Any(f =>
                f.sharedMesh != null && f.sharedMesh.vertexCount > 0), Is.True, "Missing imported mesh " + field);
            return model;
        }

        static Transform[] Instances(Transform parent, GameObject model) => parent.Cast<Transform>()
            .Where(t => t.name == model.name || t.name == model.name + "(Clone)").ToArray();

        static void AssertMeshIdentity(Transform instance, GameObject model)
        {
            var source = model.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
            var actual = instance.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
            Assert.That(source.Length, Is.GreaterThan(0));
            CollectionAssert.AreEquivalent(source, actual, "Instance must use actual imported meshes, not replacement primitives.");
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0));
            foreach (var renderer in renderers)
            {
                Assert.That(renderer.sharedMaterials.Length, Is.GreaterThan(0));
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.That(material != null && material.shader != null, Is.True, "Missing material/shader");
                    // Phase 2 introduces one explicit URP arena shader. Keep the original
                    // stock-shader expectation for every other imported material.
                    if (material.shader.name == "BeybladeCombat/Arena Alloy")
                    {
                        Assert.That(material.shader, Is.EqualTo(Resources.Load<Shader>("BCSArenaSurface")));
                        Assert.That(material.GetTag("RenderPipeline", false), Is.EqualTo("UniversalPipeline"));
                        Assert.That(material.shader.isSupported, Is.True);
                    }
                    else Assert.That(material.shader.name, Does.StartWith("Universal Render Pipeline/"));
                }
            }
        }

        static void Near(Vector3 actual, Vector3 expected, string message, float tolerance = .002f)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(tolerance), message);

        [UnityTest]
        public IEnumerator ImportedStadiumIdentity_OneCorrectPropAtAuthoredScaleAndPivot()
        {
            var fields = new[] { "CircuitRail", "RiftPylon", "VortexFin" };
            var ids = new[] { "standard", "attack", "bank" };
            var bounds = new[] {
                new Vector3(25.300f,.270f,25.300f),
                new Vector3(24.760f,.790f,24.760f),
                new Vector3(25.540f,.650f,24.786f)
            };
            for (int i = 0; i < ids.Length; i++)
            {
                Build(ids[i]);
                yield return null; // old stage is destroyed at frame end
                Assert.That(Stage != null && Stage.gameObject.activeInHierarchy, Is.True);
                Assert.That(arena.transform.Cast<Transform>().Count(t => t.name == "Arena Presentation"), Is.EqualTo(1));
                var dressing = Stage.Find("Arena dressing");
                Assert.That(dressing != null, Is.True, "Missing stage-owned dressing");
                Near(dressing.lossyScale, Vector3.one * WorldScale, "Dressing world scale");
                Assert.That(Stage.GetComponentsInChildren<Transform>(true).Any(t =>
                    t.name.StartsWith("Unassigned", StringComparison.Ordinal) ||
                    t.name == "Debug boundary"), Is.False, "Fallback geometry in authored arena");
                for (int j = 0; j < fields.Length; j++)
                {
                    var model = Model(fields[j]);
                    var instances = Instances(dressing, model);
                    Assert.That(instances.Length, Is.EqualTo(i == j ? 1 : 0),
                        ids[i] + " should contain only its own stadium identity model: " + fields[j]);
                    if (i != j) continue;
                    var instance = instances.Single();
                    Assert.That(instance.gameObject.activeInHierarchy, Is.True);
                    AssertMeshIdentity(instance, model);
                    Near(instance.localPosition, new Vector3(0, -.185f, 0), "Local authored pivot");
                    Near(instance.position, dressing.TransformPoint(new Vector3(0, -.185f, 0)), "World pivot");
                    Near(instance.lossyScale, model.transform.localScale * WorldScale, "No double scaling");
                    Assert.That(Quaternion.Angle(instance.localRotation, model.transform.localRotation),
                        Is.LessThan(.01f), "No extra yaw");
                    var rs = instance.GetComponentsInChildren<Renderer>();
                    var world = rs[0].bounds;
                    foreach (var renderer in rs) world.Encapsulate(renderer.bounds);
                    Near(world.size, bounds[i], "FBX manifest world dimensions", .06f);
                    Assert.That(world.min.y, Is.EqualTo(instance.position.y).Within(.02f), "Base must start at floor pivot");
                }
            }
            LogAssert.NoUnexpectedReceived();
        }

        object State(Vector2 position, float height, bool grounded, bool burst = false, bool isOut = false)
        {
            var result = Activator.CreateInstance(GameType("TopState"));
            foreach (var pair in new (string, object)[] {
                ("Position", position), ("Height", height), ("Grounded", grounded),
                ("Rpm", 1000f), ("Rotation", 30f), ("Stability", .9f), ("Burst", burst), ("Out", isOut)
            })
                result.GetType().GetField(pair.Item1).SetValue(result, pair.Item2);
            return result;
        }

        Transform ActiveEffect(GameObject model)
        {
            var active = Instances(arena.transform, model).Where(t => t.gameObject.activeInHierarchy).ToArray();
            Assert.That(active.Length, Is.EqualTo(1), "Expected one active " + model.name);
            AssertMeshIdentity(active[0], model);
            return active[0];
        }

        void Inactive(params GameObject[] models)
        {
            foreach (var model in models)
                Assert.That(Instances(arena.transform, model).Any(t => t.gameObject.activeInHierarchy),
                    Is.False, "Unexpected active fallback/variant: " + model.name);
        }

        void AssertDefinitionModel(object definition, GameObject model)
        {
            Assert.That(Get(definition, "Model"), Is.EqualTo(model), "Wrong serialized preview model");
            Assert.That(Call(catalog, "CosmeticModel", definition), Is.EqualTo(model), "Wrong catalog selector");
        }

        [UnityTest]
        public IEnumerator CosmeticDefinitions_RouteToDistinctPools_AndRespectReducedMotion()
        {
            Build("standard");
            yield return null;
            var state = State(new Vector2(-.1f, 0), .03f, false);
            var rival = State(new Vector2(.1f, 0), 0, true);
            var comet = Definition("Cosmetics", "cosmetic_comet");
            var prism = Definition("Cosmetics", "cosmetic_prism");
            var aurora = Definition("Cosmetics", "cosmetic_aurora");
            var cometModel = Model("CometWake");
            var prismModel = Model("PrismIgnition");
            var auroraModel = Model("AuroraCoronation");
            var trail = Model("EnergyTrail");
            var halo = Model("SpinHalo");
            var launch = Model("LaunchPulse");
            var crown = Model("VictoryCrown");
            var flash = Model("ImpactFlash");
            AssertDefinitionModel(comet, cometModel);
            AssertDefinitionModel(prism, prismModel);
            AssertDefinitionModel(aurora, auroraModel);
            Assert.That(Instances(arena.transform, cometModel).Length, Is.EqualTo(1));
            Assert.That(Instances(arena.transform, prismModel).Length, Is.EqualTo(2));
            Assert.That(Instances(arena.transform, auroraModel).Length, Is.EqualTo(2));
            int childCount = arena.transform.childCount;

            Call(arena, "SetCosmetic", comet);
            Call(arena, "Render", state, rival);
            var cometEffect = ActiveEffect(cometModel);
            Near(cometEffect.position, Player.position + Vector3.up * .09f, "Comet follows elevated local top");
            Inactive(trail, halo);
            Call(arena, "SetReducedMotion", true);
            Call(arena, "Render", state, rival);
            Inactive(cometModel, trail, halo);
            Call(arena, "SetReducedMotion", false);
            Call(arena, "Render", state, rival);
            ActiveEffect(cometModel);
            Call(arena, "Render", State(new Vector2(-.1f, 0), 0, true, isOut: true), rival);
            Inactive(cometModel, trail, halo);
            Call(arena, "Render", state, rival);

            Call(arena, "SetCosmetic", prism);
            Call(arena, "Render", state, rival);
            Inactive(cometModel, trail, halo);
            Call(arena, "LaunchEffects"); // coordinator passes full CosmeticDefinition, not just Color
            var prismEffect = ActiveEffect(prismModel);
            Near(prismEffect.position, Player.position + Vector3.up * .05f, "Prism launch pivot");
            Inactive(launch, flash, auroraModel);
            for (int i = 0; i < 12; i++) Call(arena, "LaunchEffects");
            Assert.That(arena.transform.childCount, Is.EqualTo(childCount), "Launch pool allocated more objects");
            Assert.That(Instances(arena.transform, prismModel).Length, Is.EqualTo(2));
            Call(arena, "SetReducedMotion", true);
            Inactive(prismModel);
            Call(arena, "LaunchEffects");
            prismEffect = ActiveEffect(prismModel);
            Inactive(launch, flash);
            var p = prismEffect.position; var s = prismEffect.localScale;
            yield return null;
            Near(prismEffect.position, p, "Reduced motion prism stays stationary");
            Near(prismEffect.localScale, s, "Reduced motion prism does not expand");
            yield return new WaitForSecondsRealtime(.35f);
            Inactive(prismModel);
            Call(arena, "SetReducedMotion", false);

            Call(arena, "SetCosmetic", aurora);
            Call(arena, "VictoryEffects");
            var auroraEffect = ActiveEffect(auroraModel);
            Near(auroraEffect.position, Player.position + Vector3.up * .28f, "Aurora victory pivot");
            Inactive(crown, flash, prismModel);
            for (int i = 0; i < 12; i++) Call(arena, "VictoryEffects");
            Assert.That(arena.transform.childCount, Is.EqualTo(childCount), "Victory pool allocated more objects");
            Assert.That(Instances(arena.transform, auroraModel).Length, Is.EqualTo(2));
            Call(arena, "SetReducedMotion", true);
            Inactive(auroraModel);
            Call(arena, "VictoryEffects");
            auroraEffect = ActiveEffect(auroraModel);
            Inactive(crown, flash);
            p = auroraEffect.position; s = auroraEffect.localScale;
            yield return null;
            Near(auroraEffect.position, p, "Reduced motion aurora stays stationary");
            Near(auroraEffect.localScale, s, "Reduced motion aurora does not expand");
            yield return new WaitForSecondsRealtime(.45f);
            Inactive(auroraModel);
            Call(arena, "SetVisible", false);
            Inactive(cometModel, prismModel, auroraModel, trail, halo, launch, crown, flash);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AuthoritativeHeight_RendersAboveBowlAndReturnsToGround_IncludingReplay()
        {
            Build("bank");
            yield return null;
            var a = new Vector2(-.24f, .08f);
            var b = new Vector2(.19f, -.07f);
            Call(arena, "Render", State(a, 0, true), State(b, 0, true));
            var baseA = Player.position; var baseB = Opponent.position;
            float surfaceA = (float)Call(arena, "DebugSurfaceHeight", a.magnitude * WorldScale);
            float surfaceB = (float)Call(arena, "DebugSurfaceHeight", b.magnitude * WorldScale);
            Near(baseA, new Vector3(a.x * WorldScale, surfaceA + .025f, a.y * WorldScale), "Grounded A");
            Near(baseB, new Vector3(b.x * WorldScale, surfaceB + .025f, b.y * WorldScale), "Grounded B");
            var markerA = Stage.Find("Slot A marker").position;
            var markerB = Stage.Find("Slot B marker").position;
            Call(arena, "Render", State(a, .042f, false), State(b, .017f, false));
            Near(Player.position, baseA + Vector3.up * .42f, "A authoritative height in metres");
            Near(Opponent.position, baseB + Vector3.up * .17f, "B authoritative height in metres");
            Near(Stage.Find("Slot A marker").position, markerA, "A marker remains on bowl");
            Near(Stage.Find("Slot B marker").position, markerB, "B marker remains on bowl");
            Call(arena, "SetReplayTime", 1f);
            Call(arena, "Render", State(a, .018f, false), State(b, 0, true));
            Near(Player.position, baseA + Vector3.up * .18f, "Replay height");
            Near(Opponent.position, baseB, "Replay landing");
            Call(arena, "SetReplayTime", 0f);
            Call(arena, "Render", State(a, 0, true), State(b, 0, true));
            Near(Player.position, baseA, "Replay rewind to ground");
            Near(Opponent.position, baseB, "Replay rewind B");
            Call(arena, "ClearReplayTime");
            Call(arena, "Render", State(a, -.02f, false), State(b, 0, true));
            Near(Player.position, baseA, "Negative height cannot sink below bowl");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
