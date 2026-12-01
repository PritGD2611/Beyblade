using System;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class PhysicsBalanceTests
    {
        const float Dt = 1f / 240f;

        static object Top(float grip = 1f, float attack = 1f, float defense = 1f,
            float stamina = 1f, float balance = 1f, float resistance = 1f)
            => GameApi.Make("TopSpec", ("Mass", .04f), ("Radius", .035f),
                ("CenterOfMass", .017f), ("Grip", grip), ("Attack", attack),
                ("Defense", defense), ("Stamina", stamina), ("Balance", balance),
                ("BurstResistance", resistance), ("Direction", GameApi.Enum("SpinDirection", "Right")));

        static object Launch(float rpm, float angle = 0f, float quality = 1f)
            => GameApi.Make("LaunchSignature", ("Rpm", rpm), ("Angle", angle),
                ("Aim", 0f), ("Quality", quality), ("Direction", GameApi.Enum("SpinDirection", "Right")));

        // Wide, flat arena and stationary opponent isolate tip and bearing losses.
        static object Solo(object top, float friction = 1f, float angle = 0f, float quality = 1f)
        {
            var arena = GameApi.Make("StadiumSpec", ("Radius", 2f), ("WallHeight", .055f),
                ("Friction", friction), ("Banking", 0f), ("Restitution", .62f), ("EscapeSpeed", 8f));
            return GameApi.New("BattleSimulation", top, Top(), arena, Launch(1000f, angle, quality), Launch(0f));
        }

        static object State(object sim, string side = "A") => GameApi.Get(sim, side);
        static float Value(object sim, string field, string side = "A")
            => GameApi.Get<float>(State(sim, side), field);

        static void Advance(object sim, int seconds)
        {
            for (int i = 0; i < seconds * 60; i++) GameApi.Step(sim, Dt * 4);
        }

        [Test]
        public void FreeSpin_ThousandRpmDecayHasEarlyEnduranceAndLateStop()
        {
            var sim = Solo(Top());
            float last = Value(sim, "Rpm");
            Assert.That(last, Is.EqualTo(1000f));
            float lastMomentum = Value(sim, "AngularMomentum");
            float at20 = 0f, at50 = 0f;
            int stop = 0;
            for (int sec = 1; sec <= 90; sec++)
            {
                Advance(sim, 1);
                float rpm = Value(sim, "Rpm");
                float momentum = Value(sim, "AngularMomentum");
                Assert.That(rpm, Is.InRange(0f, last));
                Assert.That(momentum, Is.InRange(0f, lastMomentum));
                Assert.That(GameApi.Get<bool>(State(sim), "Burst"), Is.False);
                Assert.That(GameApi.Get<bool>(State(sim), "Out"), Is.False);
                if (sec == 20) at20 = rpm;
                if (sec == 50) at50 = rpm;
                if (rpm == 0f) { stop = sec; break; }
                last = rpm;
                lastMomentum = momentum;
            }

            // Illustrative design trajectory: 850 @20s, 400 @50s, stop ~70s.
            // Broad bands admit deliberate tuning without accepting a rapid collapse or infinite spin.
            Assert.That(at20, Is.InRange(700f, 950f));
            Assert.That(at50, Is.InRange(275f, 525f));
            Assert.That(stop, Is.InRange(55, 85));
            Assert.That(Value(sim, "ScrapingTime"), Is.GreaterThan(0f));
            Assert.That(Value(sim, "Energy"), Is.EqualTo(0f));
            Assert.That(GameApi.Get<Vector2>(State(sim), "Velocity"), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Scraping_TiltedLaunchLosesMoreRpmAndScrapesBeforeUprightLaunch()
        {
            var upright = Solo(Top());
            var tilted = Solo(Top(), angle: 60f, quality: .2f);
            Advance(upright, 5);
            Advance(tilted, 5);
            Assert.That(Value(upright, "ScrapingTime"), Is.EqualTo(0f));
            Assert.That(Value(tilted, "ScrapingTime"), Is.GreaterThan(.5f));
            Assert.That(Value(tilted, "Rpm"), Is.LessThan(Value(upright, "Rpm") - 10f));
            Assert.That(Value(tilted, "Stability"), Is.LessThan(Value(upright, "Stability")));
            float scraping = Value(tilted, "ScrapingTime");
            Advance(tilted, 5);
            Assert.That(Value(tilted, "ScrapingTime"), Is.GreaterThanOrEqualTo(scraping));
        }

        [Test]
        public void Configurations_HigherStaminaAndLowerGripRetainMoreSpin()
        {
            var neutral = Solo(Top());
            var stamina = Solo(Top(stamina: 1.5f));
            var lowGrip = Solo(Top(grip: .48f));
            Advance(neutral, 20);
            Advance(stamina, 20);
            Advance(lowGrip, 20);
            float baseline = Value(neutral, "Rpm");
            Assert.That(Value(stamina, "Rpm"), Is.GreaterThan(baseline + 40f));
            Assert.That(Value(lowGrip, "Rpm"), Is.GreaterThan(baseline + 40f));
        }

        [Test]
        public void Stadium_HigherSurfaceFrictionReducesEndurance()
        {
            var low = Solo(Top(), friction: .82f);
            var high = Solo(Top(), friction: 1.2f);
            Advance(low, 20);
            Advance(high, 20);
            Assert.That(Value(low, "Rpm"), Is.GreaterThan(Value(high, "Rpm") + 30f));
        }

        static object ImpactBattle(float resistance)
            => GameApi.New("BattleSimulation", Top(grip: 1.35f, attack: 1.35f),
                Top(grip: .85f, attack: .8f, defense: .85f, balance: .6f, resistance: resistance),
                GameApi.Stadium(), Launch(1250f, 45f, .85f), Launch(1100f, 35f, .85f));

        sealed class FirstContact
        {
            public float Impulse;
            public void Receive<T>(T impact)
            {
                if (GameApi.Get<int>(impact, "B") >= 0 && Impulse == 0f)
                    Impulse = GameApi.Get<float>(impact, "Impulse");
            }
        }

        static float StepUntilContact(object sim)
        {
            var capture = new FirstContact();
            var evt = sim.GetType().GetEvent("Collided");
            Assert.That(evt, Is.Not.Null);
            var handler = Delegate.CreateDelegate(evt.EventHandlerType, capture,
                typeof(FirstContact).GetMethod(nameof(FirstContact.Receive)).MakeGenericMethod(GameApi.Type("Impact")));
            evt.AddEventHandler(sim, handler);
            try
            {
                for (int i = 0; i < 240 && capture.Impulse == 0f; i++) GameApi.Step(sim, Dt);
            }
            finally { evt.RemoveEventHandler(sim, handler); }
            Assert.That(capture.Impulse, Is.GreaterThan(.05f), "Expected a severe top-to-top impact");
            return capture.Impulse;
        }

        [Test]
        public void Burst_LockResistanceChangesOutcomeOfSameImpact()
        {
            var weak = ImpactBattle(.35f);
            var strong = ImpactBattle(2.5f);
            float weakImpulse = StepUntilContact(weak);
            float strongImpulse = StepUntilContact(strong);
            Assert.That(strongImpulse, Is.EqualTo(weakImpulse).Within(.000001f));
            Assert.That(GameApi.Get<bool>(State(weak, "B"), "Burst"), Is.True);
            Assert.That(GameApi.Get<bool>(State(weak), "Burst"), Is.False);
            Assert.That(GameApi.Get<bool>(State(weak, "B"), "Out"), Is.False);
            Assert.That(Value(weak, "BurstStress", "B"), Is.EqualTo(1f));
            Assert.That(Value(weak, "Rpm", "B"), Is.EqualTo(0f));
            Assert.That(GameApi.Get<bool>(State(strong, "B"), "Burst"), Is.False);
            Assert.That(Value(strong, "BurstStress", "B"), Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(Value(strong, "Rpm", "B"), Is.GreaterThan(0f));

            // A burst stays terminal while the other top continues.
            Vector2 position = GameApi.Get<Vector2>(State(weak, "B"), "Position");
            Advance(weak, 1);
            Assert.That(GameApi.Get<bool>(State(weak, "B"), "Burst"), Is.True);
            Assert.That(Value(weak, "Rpm", "B"), Is.EqualTo(0f));
            Assert.That(GameApi.Get<Vector2>(State(weak, "B"), "Position"), Is.EqualTo(position));
        }
    }
}
