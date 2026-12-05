using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class ImpactParticlesTests
    {
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject _root;
        Component _effect;

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);

        object Call(string name, params object[] args) => _effect.GetType()
            .GetMethod(name, Members).Invoke(_effect, args);

        T Property<T>(string name) => (T)_effect.GetType().GetProperty(name, Members).GetValue(_effect);
        int Sparks => Property<int>("ActiveSparkCount");
        int Dust => Property<int>("ActiveDustCount");
        int Bounces => Property<int>("BounceCount");

        static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, Members).GetValue(target);

        object[] Particles(string batch)
        {
            object pool = Field<object>(_effect, batch);
            return Field<Array>(pool, "Particles").Cast<object>()
                .Where(p => Field<float>(p, "Life") > 0f).ToArray();
        }

        void Emit(float impulse, Vector3? position = null, bool wall = false, float floor = 0f)
            => Call("Emit", position ?? new Vector3(.2f, .14f, .1f),
                Vector3.right, impulse, wall, floor);

        void Advance(float dt) => Call("Advance", dt);
        MeshRenderer Renderer(string name) => _root.transform.Find(name).GetComponent<MeshRenderer>();

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _root = new GameObject("Impact particles tests");
            _effect = _root.AddComponent(Resolve("BeybladeCombat.Vfx.ImpactParticles"));
            Call("Initialize");
            yield return null;
            Assert.That(Property<bool>("Ready"), Is.True);
            Assert.That(Resources.Load("Vfx/ImpactParticleProfile"), Is.Not.Null);
            Assert.That(_root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(2));
            Assert.That(_root.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(_root.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            if (_root) Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ImpulseTiersPoolBoundsAndLifecycle()
        {
            Emit(float.NaN); Emit(.001f); Emit(-1f); Emit(float.PositiveInfinity);
            Emit(.14f, new Vector3(float.NaN, 0f, 0f));
            Assert.That(Sparks, Is.Zero);
            Assert.That(Dust, Is.Zero);

            Emit(.012f);
            int light = Sparks;
            int lightDust = Dust;
            Assert.That(light, Is.EqualTo(3));
            Assert.That(lightDust, Is.EqualTo(1));
            Advance(0f);
            Assert.That(Renderer("Impact heat sparks").enabled, Is.True);
            Mesh mesh = Renderer("Impact heat sparks").GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.GetIndexCount(0), Is.EqualTo(6u * (uint)light));

            Call("Clear");
            Assert.That(Renderer("Impact heat sparks").enabled, Is.False);
            Assert.That(Renderer("Impact floor dust").enabled, Is.False);
            Emit(.05f);
            Assert.That(Sparks, Is.EqualTo(7));
            Assert.That(Dust, Is.EqualTo(2));
            Call("Clear");
            Emit(.14f);
            Assert.That(Sparks, Is.EqualTo(12));
            Assert.That(Dust, Is.EqualTo(3));

            for (int i = 0; i < 100; i++) Emit(.14f);
            Assert.That(Sparks, Is.EqualTo(72));
            Assert.That(Dust, Is.EqualTo(18));
            Assert.That(_root.transform.childCount, Is.EqualTo(2));
            Advance(.03f);
            Assert.That(mesh.GetIndexCount(0), Is.EqualTo(72u * 6u));
            Assert.That(Renderer("Impact floor dust").GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0),
                Is.EqualTo(18u * 6u));

            Call("SetReducedMotion", true);
            Assert.That(Sparks, Is.Zero);
            Assert.That(Dust, Is.Zero);
            Emit(.14f);
            Assert.That(Sparks, Is.Zero);
            Call("SetReducedMotion", false);
            Emit(.14f);
            Assert.That(Sparks, Is.GreaterThan(0));
            Advance(.49f);
            Assert.That(Sparks, Is.Zero);
            Assert.That(Dust, Is.Zero);
            Assert.That(Renderer("Impact heat sparks").enabled, Is.False);
            Assert.That(Renderer("Impact floor dust").enabled, Is.False);
            Emit(.14f);
            _root.SetActive(false);
            Assert.That(Sparks, Is.Zero);
            Assert.That(Dust, Is.Zero);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WallScatterAndActualRadialSurfaceBounce()
        {
            const float radius = 3f;
            int samples = 0;
            Func<float, float> surface = r => { samples++; return .09f * r * r; };
            Call("SetSurfaceSampler", surface, radius);
            Vector3 origin = new Vector3(2.5f, surface(2.5f) + .13f, 0f);
            // Intentionally give the wrong horizontal direction: wall tangent derives from real contact radius.
            Emit(.14f, origin, wall: true, floor: -4f);
            var initial = Particles("_sparks");
            Assert.That(initial.Length, Is.EqualTo(12));
            Assert.That(initial.Any(p => Field<Vector3>(p, "Velocity").z > 0f), Is.True);
            Assert.That(initial.Any(p => Field<Vector3>(p, "Velocity").z < 0f), Is.True);
            foreach (var p in initial)
            {
                Vector3 v = Field<Vector3>(p, "Velocity");
                Assert.That(v.x, Is.LessThan(0f), "Inward radial bias");
                Assert.That(Mathf.Abs(v.z), Is.GreaterThan(Mathf.Abs(v.x)), "Mostly tangential scatter");
            }

            int sampleCount = samples;
            for (int frame = 0; frame < 40; frame++)
            {
                Advance(.008f);
                foreach (var p in Particles("_sparks"))
                {
                    Vector3 pos = Field<Vector3>(p, "Position");
                    float r = new Vector2(pos.x, pos.z).magnitude;
                    Assert.That(r, Is.LessThanOrEqualTo(radius + .001f));
                    Assert.That(pos.y, Is.GreaterThanOrEqualTo(.09f * r * r + .024f),
                        "Spark center must stay above the actual visual bowl, not the supplied fallback plane");
                }
            }
            Assert.That(samples, Is.GreaterThan(sampleCount));
            Assert.That(Bounces, Is.GreaterThan(0), "At least one spark physically reaches and bounces on the visual bowl");
            Call("Clear");
            Assert.That(Bounces, Is.Zero);
            Call("SetSurfaceSampler", null, 0f);
            Emit(.14f, new Vector3(.2f, .2f, .1f), floor: .5f);
            Assert.That(Particles("_sparks").All(p => Field<Vector3>(p, "Position").y >= .524f), Is.True,
                "Missing sampler uses contact floor");
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
