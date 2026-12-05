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
    public sealed class TopContactSparksTests
    {
        GameObject _root;
        Component _sparks;
        Type _stateType;
        ParticleSystem[] _systems;

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);

        object Call(string name, params object[] args) => _sparks.GetType()
            .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_sparks, args);

        object State(float scraping, bool grounded = true, float speed = 1.1f,
            float rpm = 1600f, bool burst = false, bool gone = false)
        {
            object state = Activator.CreateInstance(_stateType);
            _stateType.GetField("ScrapingTime").SetValue(state, scraping);
            _stateType.GetField("Grounded").SetValue(state, grounded);
            _stateType.GetField("Velocity").SetValue(state, new Vector2(speed, 0));
            _stateType.GetField("Stability").SetValue(state, .15f);
            _stateType.GetField("Rpm").SetValue(state, rpm);
            _stateType.GetField("Burst").SetValue(state, burst);
            _stateType.GetField("Out").SetValue(state, gone);
            return state;
        }

        void Observe(int slot, float scrape, bool grounded = true, float speed = 1.1f,
            float rpm = 1600f, bool live = true, bool burst = false, bool gone = false)
            => Call("Observe", slot, State(scrape, grounded, speed, rpm, burst, gone),
                new Vector3(1f, .2f, -1f), live);

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _stateType = Resolve("BeybladeCombat.TopState");
            _root = new GameObject("Top contact sparks tests");
            _sparks = _root.AddComponent(Resolve("BeybladeCombat.Vfx.TopContactSparks"));
            Call("Initialize");
            yield return null;
            _systems = _root.GetComponentsInChildren<ParticleSystem>(true)
                .OrderBy(p => p.name).ToArray();
            Assert.That(_systems.Length, Is.EqualTo(2), "Both stage-local pools must initialize");
            Assert.That(Resources.Load<Shader>("BCSTopContactSpark").isSupported, Is.True);
            Assert.That(Resources.Load("Vfx/TopContactSparkProfile"), Is.Not.Null);
            Assert.That(_systems.All(p => p.main.maxParticles == 12 && !p.emission.enabled), Is.True);
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            if (_root) Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ObservedContactIsGroundedBoundedAndIdempotent()
        {
            Observe(0, 3f);
            Observe(0, 3f);
            Assert.That(_systems[0].particleCount, Is.Zero, "An initial or repeated snapshot is not a contact");
            Observe(0, 3.1f, grounded: false);
            Observe(0, 3.2f, speed: 0f);
            Observe(0, 3.3f, rpm: 0f);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Observe(0, 3.4f);
            int count = _systems[0].particleCount;
            Assert.That(count, Is.InRange(1, 2));
            Assert.That(_systems[1].particleCount, Is.Zero, "Separate slot pools");
            var particles = new ParticleSystem.Particle[12];
            Assert.That(_systems[0].GetParticles(particles), Is.EqualTo(count));
            Assert.That(Vector3.Distance(particles[0].position, new Vector3(1f, .245f, -1f)),
                Is.LessThan(.001f));
            Assert.That(particles[0].velocity.x, Is.LessThan(0f));
            Assert.That(particles[0].velocity.y, Is.GreaterThan(0f));
            for (int i = 0; i < 30; i++) Observe(0, 3.4f);
            Assert.That(_systems[0].particleCount, Is.EqualTo(count));
            Observe(0, 3.3f);
            Observe(0, 3.4f);
            Assert.That(_systems[0].particleCount, Is.Zero, "Rollback must not re-spend scrape time");
            Observe(0, 5f);
            Assert.That(_systems[0].particleCount, Is.Zero, "Large sample discontinuity cannot catch up");
            for (int i = 1; i <= 120; i++) Observe(0, 5f + i * .1f);
            Assert.That(_systems[0].particleCount, Is.InRange(1, 12));
            Assert.That(_root.transform.childCount, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(_systems[0].particleCount, Is.Zero, "Short-lived pooled particles expire");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PauseReducedMotionTerminalAndClearRemoveContactHistory()
        {
            Observe(0, 0f);
            Observe(1, 0f);
            Observe(0, .1f);
            Observe(1, .1f);
            Assert.That(_systems.All(p => p.particleCount > 0), Is.True);
            Observe(0, .2f, live: false);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Assert.That(_systems[1].particleCount, Is.GreaterThan(0));
            Observe(0, 2f);
            Assert.That(_systems[0].particleCount, Is.Zero, "First live pose after pause rebaselines");
            Observe(1, .2f, burst: true);
            Assert.That(_systems[1].particleCount, Is.Zero);
            Observe(0, 2.1f);
            Assert.That(_systems[0].particleCount, Is.GreaterThan(0));
            Call("SetReducedMotion", true);
            Assert.That(_systems.All(p => p.particleCount == 0), Is.True);
            Observe(0, 3f);
            Observe(0, 3.1f);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Call("SetReducedMotion", false);
            Observe(0, 3.1f);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Observe(0, 3.2f);
            Assert.That(_systems[0].particleCount, Is.GreaterThan(0));
            Observe(0, 3.3f, gone: true);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Observe(0, 0f);
            Observe(0, .1f);
            Call("Clear");
            Assert.That(_systems.All(p => p.particleCount == 0), Is.True);
            Observe(0, .1f);
            Assert.That(_systems[0].particleCount, Is.Zero);
            Observe(0, .2f);
            _root.SetActive(false);
            Assert.That(_systems.All(p => p.particleCount == 0), Is.True);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
