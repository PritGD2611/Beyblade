using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class PhysicsTacticsTests
    {
        const float Tick = 1f / 240f;

        static object Top(float radius = .035f, float com = .017f, float resistance = 2.5f)
            => GameApi.Make("TopSpec", ("Mass", .04f), ("Radius", radius), ("CenterOfMass", com),
                ("Grip", 1f), ("Attack", 1f), ("Defense", 1f), ("Stamina", 1f),
                ("Balance", 1f), ("BurstResistance", resistance),
                ("Direction", GameApi.Enum("SpinDirection", "Right")));

        static object Launch(float rpm = 1000f, float angle = 0f, float aim = 0f)
            => GameApi.Make("LaunchSignature", ("Rpm", rpm), ("Angle", angle), ("Aim", aim),
                ("Quality", 1f), ("Direction", GameApi.Enum("SpinDirection", "Right")));

        static object Flat(float radius = 2f)
            => GameApi.Make("StadiumSpec", ("Radius", radius), ("WallHeight", .1f),
                ("Friction", 1f), ("Banking", 0f), ("Restitution", .62f), ("EscapeSpeed", 8f));

        static object Solo(float rpm = 1000f, float angle = 0f, object top = null)
            => GameApi.New("BattleSimulation", top ?? Top(), Top(), Flat(), Launch(rpm, angle), Launch(0f));

        static object State(object sim, string slot = "A") => GameApi.Get(sim, slot);
        static T Value<T>(object sim, string name, string slot = "A") => GameApi.Get<T>(State(sim, slot), name);
        static float F(object sim, string name, string slot = "A") => Value<float>(sim, name, slot);
        static void Set(object sim, int slot, Vector2 direction) => GameApi.Call(sim, "SetControl", slot, direction);
        static void Advance(object sim, int ticks)
        {
            for (int i = 0; i < ticks; i++) GameApi.Step(sim, Tick);
        }

        [Test]
        public void Control_SanitizesAndBoundsInputs()
        {
            var sim = Solo();
            Set(sim, 0, new Vector2(float.MaxValue, -float.MaxValue));
            Vector2 control = GameApi.Get<Vector2>(sim, "ControlA");
            Assert.That(control.magnitude, Is.EqualTo(1f).Within(.00001f));
            Assert.That(control.x, Is.EqualTo(-control.y).Within(.00001f));
            Set(sim, 1, new Vector2(.2f, -.3f));
            Assert.That(GameApi.Get<Vector2>(sim, "ControlB"), Is.EqualTo(new Vector2(.2f, -.3f)));
            Set(sim, 0, new Vector2(float.NaN, 1f));
            Assert.That(GameApi.Get<Vector2>(sim, "ControlA"), Is.EqualTo(Vector2.zero));
            var ex = Assert.Throws<TargetInvocationException>(() => Set(sim, 2, Vector2.right));
            Assert.That(ex.InnerException, Is.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Control_SteersAndBrakesWithoutCreatingEnergy()
        {
            var neutral = Solo();
            var steer = Solo();
            var brake = Solo();
            // The launch drop lands before controls take effect.
            Advance(neutral, 30); Advance(steer, 30); Advance(brake, 30);
            Set(steer, 0, Vector2.up);
            Set(brake, 0, Vector2.left);
            float previousEnergy = F(steer, "Energy");
            float previousCost = 0f;
            for (int i = 0; i < 240; i++)
            {
                Advance(neutral, 1); Advance(steer, 1); Advance(brake, 1);
                Assert.That(F(steer, "Energy"), Is.LessThanOrEqualTo(previousEnergy + .000002f));
                float cost = F(steer, "ControlEnergySpent");
                Assert.That(cost, Is.GreaterThanOrEqualTo(previousCost));
                previousEnergy = F(steer, "Energy");
                previousCost = cost;
            }
            Assert.That(Value<Vector2>(steer, "Position").y,
                Is.GreaterThan(Value<Vector2>(neutral, "Position").y + .15f));
            Assert.That(Value<Vector2>(brake, "Velocity").x,
                Is.LessThan(Value<Vector2>(neutral, "Velocity").x - .1f));
            Assert.That(F(steer, "Rpm"), Is.LessThan(F(neutral, "Rpm") - 5f));
            Assert.That(F(steer, "Stability"), Is.LessThan(F(neutral, "Stability")));
            Assert.That(F(brake, "ControlEnergySpent"), Is.GreaterThan(0f));
            Assert.That(F(neutral, "ControlEnergySpent"), Is.EqualTo(0f));

            Set(steer, 0, Vector2.zero);
            float spent = F(steer, "ControlEnergySpent");
            Advance(steer, 120);
            Assert.That(F(steer, "ControlEnergySpent"), Is.EqualTo(spent));
        }

        [Test]
        public void Control_FixedPartitionAndRotationalSymmetry()
        {
            var direct = GameApi.New("BattleSimulation", Top(), Top(), Flat(.48f), Launch(), Launch());
            var partitioned = GameApi.New("BattleSimulation", Top(), Top(), Flat(.48f), Launch(), Launch());
            for (int n = 0; n < 120; n++)
            {
                var direction = new Vector2(n % 3 - 1, (n % 2 == 0 ? .5f : -.5f));
                foreach (object sim in new[] { direct, partitioned })
                {
                    Set(sim, 0, direction);
                    Set(sim, 1, -direction);
                }
                Advance(direct, 4);
                GameApi.Step(partitioned, 4 * Tick);
                foreach (string slot in new[] { "A", "B" })
                    foreach (string field in new[] { "Position", "Velocity", "Rpm", "Energy",
                        "Height", "VerticalVelocity", "Grounded", "LandingCount", "LandingImpulse",
                        "GyroSupport", "ControlEnergySpent", "Stability", "Wobble", "BurstStress", "Burst", "Out" })
                        Assert.That(GameApi.Get(State(direct, slot), field),
                            Is.EqualTo(GameApi.Get(State(partitioned, slot), field)), slot + "." + field);

                Assert.That((Value<Vector2>(direct, "Position") + Value<Vector2>(direct, "Position", "B")).magnitude,
                    Is.LessThan(.0002f));
                Assert.That((Value<Vector2>(direct, "Velocity") + Value<Vector2>(direct, "Velocity", "B")).magnitude,
                    Is.LessThan(.002f));
                Assert.That(F(direct, "Rpm"), Is.EqualTo(F(direct, "Rpm", "B")).Within(.05f));
                Assert.That(F(direct, "ControlEnergySpent"),
                    Is.EqualTo(F(direct, "ControlEnergySpent", "B")).Within(.00001f));
            }
            Assert.That(GameApi.Get<float>(direct, "Elapsed"), Is.EqualTo(GameApi.Get<float>(partitioned, "Elapsed")));
        }

        [Test]
        public void Landing_FiniteDropRecordsImpulseAndDisablesAirborneControl()
        {
            var sim = Solo(1000f, 25f);
            Assert.That(Value<bool>(sim, "Grounded"), Is.False);
            float initialHeight = F(sim, "Height");
            Assert.That(initialHeight, Is.GreaterThan(0f));
            Set(sim, 0, Vector2.up);
            Advance(sim, 1);
            Assert.That(F(sim, "Height"), Is.LessThan(initialHeight));
            Assert.That(F(sim, "VerticalVelocity"), Is.LessThan(0f));
            Assert.That(F(sim, "ControlEnergySpent"), Is.EqualTo(0f));
            Set(sim, 0, Vector2.zero);
            Advance(sim, 60);
            Assert.That(Value<bool>(sim, "Grounded"), Is.True);
            Assert.That(F(sim, "Height"), Is.EqualTo(0f));
            Assert.That(F(sim, "VerticalVelocity"), Is.EqualTo(0f));
            Assert.That(Value<int>(sim, "LandingCount"), Is.EqualTo(1));
            Assert.That(F(sim, "LandingImpulse"), Is.GreaterThan(.005f));
            float impulse = F(sim, "LandingImpulse");
            Advance(sim, 240);
            Assert.That(Value<int>(sim, "LandingCount"), Is.EqualTo(1));
            Assert.That(F(sim, "LandingImpulse"), Is.EqualTo(impulse));
        }

        [Test]
        public void Collision_StrongContactCanHopThenLandWithoutEnergyGain()
        {
            var sim = GameApi.New("BattleSimulation", Top(), Top(), Flat(.48f),
                Launch(1250f, 35f), Launch(1250f, 35f));
            bool hopped = false;
            float initialEnergy = F(sim, "Energy") + F(sim, "Energy", "B");
            for (int i = 0; i < 240; i++)
            {
                Advance(sim, 1);
                float energy = F(sim, "Energy") + F(sim, "Energy", "B");
                Assert.That(energy, Is.InRange(0f, initialEnergy + .0001f));
                if (Value<int>(sim, "LandingCount") >= 1 && !Value<bool>(sim, "Grounded") &&
                    F(sim, "VerticalVelocity") > 0f) hopped = true;
            }
            Assert.That(hopped, Is.True, "A high-impulse contact should lift a surviving top.");
            Assert.That(Value<int>(sim, "LandingCount"), Is.GreaterThanOrEqualTo(2));
            Assert.That(Value<bool>(sim, "Grounded"), Is.True);
        }

        [Test]
        public void Gyro_GeometryAndAngularMomentumAffectSupport()
        {
            var narrow = Solo(330f, top: Top(.025f, .017f));
            var wide = Solo(330f, top: Top(.045f, .017f));
            var high = Solo(330f, top: Top(.035f, .035f));
            var low = Solo(330f, top: Top(.035f, .010f));
            Assert.That(F(wide, "GyroSupport"), Is.GreaterThan(F(narrow, "GyroSupport") + .2f));
            Assert.That(F(low, "GyroSupport"), Is.GreaterThan(F(high, "GyroSupport") + .2f));
            Advance(wide, 240);
            Assert.That(F(wide, "GyroSupport"), Is.InRange(0f, 1f));
        }

        [Test]
        public void Lab_CustomSpawnsValidatedAgainstSanitizedSpecs()
        {
            var top = Top();
            var stadium = Flat(.48f);
            var launch = Launch();
            var a = new Vector2(-.16f, .1f);
            var b = new Vector2(.12f, -.15f);
            var sim = GameApi.New("BattleSimulation", top, top, stadium, launch, launch, a, b);
            Assert.That(Value<Vector2>(sim, "Position"), Is.EqualTo(a));
            Assert.That(Value<Vector2>(sim, "Position", "B"), Is.EqualTo(b));
            Assert.That(GameApi.Get<float>(GameApi.Get(sim, "SpecA"), "Radius"), Is.EqualTo(.035f));
            Assert.That(GameApi.Get<float>(GameApi.Get(sim, "Arena"), "Radius"), Is.EqualTo(.48f));
            foreach (var invalid in new[] { a, new Vector2(.48f, 0), new Vector2(float.NaN, 0) })
            {
                var ex = Assert.Throws<TargetInvocationException>(() =>
                    GameApi.New("BattleSimulation", top, top, stadium, launch, launch, a, invalid));
                Assert.That(ex.InnerException, Is.TypeOf<ArgumentException>());
            }
        }

        [Test]
        public void Terminal_StateCannotBeRevivedByControl()
        {
            var sim = Solo(0f);
            Set(sim, 0, Vector2.one);
            Advance(sim, 240);
            Assert.That(F(sim, "Rpm"), Is.Zero);
            Assert.That(F(sim, "Energy"), Is.Zero);
            Assert.That(F(sim, "ControlEnergySpent"), Is.Zero);
            Assert.That(Value<Vector2>(sim, "Velocity"), Is.EqualTo(Vector2.zero));
            Assert.That(Value<bool>(sim, "Grounded"), Is.True);
        }
    }
}
