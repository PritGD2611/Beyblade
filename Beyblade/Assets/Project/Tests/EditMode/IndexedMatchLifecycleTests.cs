using System;
using NUnit.Framework;

namespace BeybladeCombat.Tests
{
    public sealed class IndexedMatchLifecycleTests
    {
        private static object Match(params float[] rpm)
        {
            var specs = Array.CreateInstance(GameApi.Type("TopSpec"), rpm.Length);
            var launches = Array.CreateInstance(GameApi.Type("LaunchSignature"), rpm.Length);
            for (int i = 0; i < rpm.Length; i++)
            {
                specs.SetValue(GameApi.Top(), i);
                launches.SetValue(GameApi.Launch(rpm[i], 0f), i);
            }
            return GameApi.New("BattleMatch", specs, GameApi.Stadium(), launches);
        }

        [Test]
        public void DisconnectStopsOnlyDepartingSlotAndPreservesMeasurements()
        {
            var match = Match(7000f, 7100f, 7200f, 7300f);
            var sim = GameApi.Get(match, "Simulation");
            GameApi.Step(match, .025f);
            var before = GameApi.Get(match, "Report");
            GameApi.Call(match, "Disconnect", 2);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.False);
            Assert.That(GameApi.Get<int>(match, "RemainingCount"), Is.EqualTo(3));
            Assert.That(GameApi.Call(match, "GetPlacement", 2), Is.EqualTo(4));
            Assert.That(GameApi.Call(match, "GetEliminationReason", 2).ToString(), Is.EqualTo("Disconnect"));
            var state = GameApi.Call(sim, "GetState", 2);
            Assert.That(GameApi.Get<float>(state, "Rpm"), Is.Zero);
            Assert.That(GameApi.Get<float>(state, "Energy"), Is.Zero);
            GameApi.Call(match, "Disconnect", 2);
            GameApi.Step(match, .025f);
            var report = GameApi.Get(match, "Report");
            var departed = GameApi.Call(report, "GetTop", 2);
            Assert.That(GameApi.Get<float>(departed, "TimeAlive"),
                Is.EqualTo(GameApi.Get<float>(GameApi.Call(before, "GetTop", 2), "TimeAlive")));
            Assert.That(GameApi.Get<float>(departed, "FinalRpm"), Is.Zero);
            Assert.That(GameApi.Get<float>(departed, "FinalEnergy"), Is.Zero);
            Assert.That(GameApi.Get<float>(GameApi.Call(report, "GetTop", 3), "TimeAlive"),
                Is.GreaterThan(GameApi.Get<float>(departed, "TimeAlive")));
            for (int i = 0; i < 4; i++) Assert.That(GameApi.Call(report, "GetKnockouts", i), Is.EqualTo(0));
            GameApi.Call(match, "Disconnect", 1);
            GameApi.Call(match, "Disconnect", 0);
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(3));
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo("Disconnect"));
            Assert.That(GameApi.Call(match, "GetPlacement", 3), Is.EqualTo(1));
        }

        [Test]
        public void SimultaneousEliminationsShareRankAndReportsAreIndependent()
        {
            var match = Match(0f, 0f, 0f, 7300f);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(3));
            var report = GameApi.Get(match, "Report");
            Assert.That(GameApi.Get<int>(report, "Count"), Is.EqualTo(4));
            for (int i = 0; i < 3; i++)
                Assert.That(GameApi.Call(report, "GetPlacement", i), Is.EqualTo(2));
            var copy = GameApi.Call(report, "Copy");
            GameApi.Get<int[]>(report, "Placements")[3] = 99;
            Assert.That(GameApi.Call(copy, "GetPlacement", 3), Is.EqualTo(1));
            Assert.That(GameApi.Call(GameApi.Get(match, "Report"), "GetPlacement", 3), Is.EqualTo(1));
        }

        [Test]
        public void AllInitiallyStoppedIsSharedFirstDraw()
        {
            var match = Match(0f, 0f, 0f, 0f);
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo("Draw"));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(-1));
            for (int i = 0; i < 4; i++)
                Assert.That(GameApi.Call(match, "GetPlacement", i), Is.EqualTo(1));
        }
    }
}
