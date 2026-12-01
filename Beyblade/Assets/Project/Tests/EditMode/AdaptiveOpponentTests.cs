using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class AdaptiveOpponentTests
    {
        sealed class PolicyProbe
        {
            public readonly List<float> Times = new List<float>();
            public Vector2 Decide<T>(T simulation)
            {
                Times.Add(GameApi.Get<float>(simulation, "Elapsed"));
                return new Vector2(.3f, -.4f);
            }
        }

        static object Match(float timeout = 2f)
            => GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1250f, 90f), GameApi.Launch(1200f, 90f, "Left"), timeout);

        static Delegate InstallProbe(object match, PolicyProbe probe, int interval)
        {
            var method = match.GetType().GetMethod("SetOpponentPolicy");
            var policy = Delegate.CreateDelegate(method.GetParameters()[0].ParameterType, probe,
                typeof(PolicyProbe).GetMethod(nameof(PolicyProbe.Decide)).MakeGenericMethod(GameApi.Type("BattleSimulation")));
            method.Invoke(match, new object[] { policy, interval });
            return policy;
        }

        static void AssertStateEqual(object first, object second)
        {
            foreach (string side in new[] { "A", "B" })
            {
                var a = GameApi.Get(first, side);
                var b = GameApi.Get(second, side);
                foreach (var field in a.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                    Assert.That(field.GetValue(a), Is.EqualTo(field.GetValue(b)), side + "." + field.Name);
            }
        }

        [TestCase("Easy", 48)]
        [TestCase("Normal", 24)]
        [TestCase("Hard", 8)]
        public void PolicyCadenceIsFixedTickAndPartitionInvariant(string difficulty, int interval)
        {
            Assert.That(GameApi.Call(GameApi.Type("OpponentAI"), "DecisionIntervalTicks",
                GameApi.Enum("Difficulty", difficulty)), Is.EqualTo(interval));
            var first = Match();
            var second = Match();
            var a = new PolicyProbe();
            var b = new PolicyProbe();
            InstallProbe(first, a, interval);
            InstallProbe(second, b, interval);

            GameApi.Step(first, .5f);
            for (int i = 0; i < 4; i++) GameApi.Step(second, .125f);
            Assert.That(GameApi.Get<bool>(first, "Finished"), Is.False);
            Assert.That(a.Times.Count, Is.EqualTo(1 + (120 - 1) / interval));
            Assert.That(a.Times, Is.EqualTo(b.Times));
            for (int i = 0; i < a.Times.Count; i++)
                Assert.That(a.Times[i], Is.EqualTo(i * interval / 240f).Within(.00001f));
            AssertStateEqual(GameApi.Get(first, "Simulation"), GameApi.Get(second, "Simulation"));
        }

        [Test]
        public void PolicyUsesExactlyTheSameSteeringAsManualInputAndDoesNotOverrideSlotA()
        {
            var controlled = Match();
            var manual = Match();
            var probe = new PolicyProbe();
            var policy = InstallProbe(controlled, probe, 8);
            var simA = GameApi.Get(controlled, "Simulation");
            var simB = GameApi.Get(manual, "Simulation");
            Vector2 playerInput = new Vector2(-.2f, .4f);
            Vector2 opponentInput = new Vector2(.3f, -.4f);
            GameApi.Call(simA, "SetControl", 0, playerInput);
            GameApi.Call(simB, "SetControl", 0, playerInput);
            GameApi.Call(simB, "SetControl", 1, opponentInput);
            GameApi.Step(controlled, .5f);
            GameApi.Step(manual, .5f);
            AssertStateEqual(simA, simB);
            Assert.That(GameApi.Get<Vector2>(simA, "ControlA"), Is.EqualTo(playerInput));
            Assert.That(GameApi.Get<float>(GameApi.Get(simA, "B"), "ControlEnergySpent"), Is.GreaterThan(0f));

            // Clearing policy releases slot B and stops future evaluations.
            controlled.GetType().GetMethod("SetOpponentPolicy").Invoke(controlled, new object[] { null, 1 });
            Assert.That(GameApi.Get<Vector2>(simA, "ControlB"), Is.EqualTo(Vector2.zero));
            int calls = probe.Times.Count;
            GameApi.Call(simA, "SetControl", 1, Vector2.right);
            GameApi.Step(controlled, .125f);
            Assert.That(probe.Times.Count, Is.EqualTo(calls));
            Assert.That(GameApi.Get<Vector2>(simA, "ControlB"), Is.EqualTo(Vector2.right));
        }

        static object State(Vector2 position, Vector2 velocity, float rpm, float stability = .95f)
            => GameApi.Make("TopState", ("Position", position), ("Velocity", velocity),
                ("Rpm", rpm), ("Stability", stability), ("Grounded", true), ("GyroSupport", .9f));

        static Vector2 Choose(object self, object opponent, object state, object rival, string difficulty = "Hard")
            => (Vector2)GameApi.Call(GameApi.Type("OpponentAI"), "ChooseControl", self, opponent,
                GameApi.Stadium(), GameApi.Enum("Difficulty", difficulty), state, rival);

        [Test]
        public void AdaptiveStrategyRecoversAtWallPressuresAndConservesAccordingToState()
        {
            var attacker = GameApi.Top();
            attacker.GetType().GetField("Attack").SetValue(attacker, 1.8f);
            attacker.GetType().GetField("Grip").SetValue(attacker, 1.3f);
            var endurance = GameApi.Top();
            endurance.GetType().GetField("Stamina").SetValue(endurance, 1.8f);
            endurance.GetType().GetField("Grip").SetValue(endurance, .5f);
            var rival = State(new Vector2(-.22f, 0f), Vector2.zero, 1000f);
            var atWall = State(new Vector2(.43f, 0f), Vector2.right, 1000f);
            Vector2 correction = Choose(attacker, endurance, atWall, rival);
            Assert.That(correction.x, Is.LessThan(-.1f));
            Assert.That(correction.magnitude, Is.LessThanOrEqualTo(1.000001f));

            var centered = State(Vector2.zero, Vector2.zero, 1200f);
            Vector2 pressure = Choose(attacker, endurance, centered, rival);
            Assert.That(pressure.x, Is.LessThan(-.1f));
            Assert.That(Choose(endurance, attacker, centered, rival), Is.EqualTo(Vector2.zero));
            var closeRival = State(new Vector2(-.09f, 0f), Vector2.right, 1000f);
            var weak = State(Vector2.zero, Vector2.zero, 240f, .3f);
            Assert.That(Choose(attacker, endurance, weak, closeRival).x, Is.GreaterThan(.1f));
        }

        [Test]
        public void AdaptivePolicyReplaysIdenticalInputsAndReportsMeasuredEnergyAndContactBreakdown()
        {
            var first = Match();
            var second = Match();
            object ai = GameApi.Type("OpponentAI");
            var self = GameApi.Top("Left");
            var rival = GameApi.Top();
            var difficulty = GameApi.Enum("Difficulty", "Hard");
            foreach (var match in new[] { first, second })
            {
                var policy = GameApi.Call(ai, "CreateAdaptivePolicy", self, rival, GameApi.Stadium(), difficulty);
                match.GetType().GetMethod("SetOpponentPolicy").Invoke(match, new[] { policy, (object)8 });
            }
            GameApi.Step(first, 2f);
            for (int i = 0; i < 16; i++) GameApi.Step(second, .125f);
            Assert.That(GameApi.Get<bool>(first, "Finished"), Is.True);
            AssertStateEqual(GameApi.Get(first, "Simulation"), GameApi.Get(second, "Simulation"));
            var replay = GameApi.Get(first, "Replay");
            var frames = (Array)GameApi.Call(replay, "ToArray");
            var firstFrame = frames.GetValue(0);
            var final = frames.GetValue(frames.Length - 1);
            var report = GameApi.Get(first, "Report");
            Assert.That(GameApi.Get<int>(report, "TopContacts") + GameApi.Get<int>(report, "WallContacts"),
                Is.EqualTo(GameApi.Get<int>(report, "CollisionCount")));
            foreach (string side in new[] { "A", "B" })
            {
                var stats = GameApi.Get(report, side);
                var start = GameApi.Get(firstFrame, side);
                var end = GameApi.Get(final, side);
                float initial = GameApi.Get<float>(start, "Energy");
                float remaining = GameApi.Get<float>(end, "Energy");
                float control = GameApi.Get<float>(end, "ControlEnergySpent");
                Assert.That(initial, Is.GreaterThan(0f));
                Assert.That(GameApi.Get<float>(stats, "InitialEnergy"), Is.EqualTo(initial));
                Assert.That(GameApi.Get<float>(stats, "FinalEnergy"), Is.EqualTo(remaining));
                Assert.That(GameApi.Get<float>(stats, "ControlEnergySpent"), Is.EqualTo(control));
                Assert.That(GameApi.Get<float>(stats, "EnergyRetention"), Is.EqualTo(remaining / initial).Within(.000001f));
                Assert.That(GameApi.Get<float>(stats, "Efficiency"), Is.EqualTo(remaining / (initial + control)).Within(.000001f));
                Assert.That(GameApi.Get<int>(stats, "LandingCount"), Is.EqualTo(GameApi.Get<int>(end, "LandingCount")));
                Assert.That(GameApi.Get<int>(stats, "TopContacts") + GameApi.Get<int>(stats, "WallContacts"),
                    Is.EqualTo(GameApi.Get<int>(stats, "CollisionCount")));
            }
        }

        [Test]
        public void ExplicitSpawnConstructorPreservesPositions()
        {
            Vector2 a = new Vector2(0f, .2f);
            Vector2 b = new Vector2(0f, -.2f);
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1000f, 0f), GameApi.Launch(1000f, 0f, "Left"), a, b);
            var sim = GameApi.Get(match, "Simulation");
            Assert.That(GameApi.Get<Vector2>(GameApi.Get(sim, "A"), "Position"), Is.EqualTo(a));
            Assert.That(GameApi.Get<Vector2>(GameApi.Get(sim, "B"), "Position"), Is.EqualTo(b));
        }
    }
}
