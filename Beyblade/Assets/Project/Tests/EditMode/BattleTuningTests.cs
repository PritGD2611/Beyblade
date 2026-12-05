using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class BattleTuningTests
    {
        static object Build(string bladeId, string ratchetId, string tipId)
        {
            object catalog = GameApi.Call(GameApi.Type("CombatCatalog"), "Load");
            var parts = ((Array)GameApi.Get(catalog, "Parts")).Cast<object>().ToArray();
            object Part(string id) => parts.Single(p => GameApi.Get<string>(p, "Id") == id);
            return GameApi.Call(catalog, "Assemble", Part(bladeId), Part(ratchetId), Part(tipId),
                GameApi.Enum("SpinDirection", "Right"));
        }

        static float Rpm(object top, float quality) =>
            (float)GameApi.Call(GameApi.Type("BattleTuning"), "LaunchRpm", top, quality);

        [TestCase("blade_ember", "Attack", 6500f, 7500f)]
        [TestCase("blade_aegis", "Defense", 6000f, 7000f)]
        [TestCase("blade_zephyr", "Stamina", 7500f, 8000f)]
        [TestCase("blade_nova", "Balance", 6500f, 7500f)]
        public void LaunchRange_IsTypeSpecificAcrossModularParts(string blade, string type,
            float minimum, float maximum)
        {
            foreach (string ratchet in new[] { "ratchet_standard", "ratchet_anchor", "ratchet_feather" })
            foreach (string tip in new[] { "tip_flat", "tip_ball", "tip_needle" })
            {
                object top = Build(blade, ratchet, tip);
                Assert.That(GameApi.Call(GameApi.Type("BattleTuning"), "GetArchetype", top).ToString(),
                    Is.EqualTo(type), ratchet + "/" + tip);
                Assert.That(Rpm(top, 0f), Is.EqualTo(minimum));
                Assert.That(Rpm(top, .5f), Is.EqualTo((minimum + maximum) * .5f));
                Assert.That(Rpm(top, 1f), Is.EqualTo(maximum));
            }
        }

        static object Solo(object top, float quality)
        {
            // Opponent is already stopped; a wide flat floor isolates continuous spin decay.
            var arena = GameApi.Make("StadiumSpec", ("Radius", 2f), ("WallHeight", .3f),
                ("Friction", 1f), ("Banking", 0f), ("Restitution", .1f), ("EscapeSpeed", 8f));
            object launch = GameApi.Make("LaunchSignature", ("Rpm", Rpm(top, quality)),
                ("Angle", 0f), ("Aim", 0f), ("Quality", quality),
                ("Direction", GameApi.Enum("SpinDirection", "Right")));
            return GameApi.New("BattleSimulation", top, GameApi.Top(), arena, launch, GameApi.Launch(0f, 0f));
        }

        [TestCase("blade_ember", "tip_flat", 120, 180)]
        [TestCase("blade_aegis", "tip_ball", 120, 300)]
        [TestCase("blade_zephyr", "tip_needle", 180, 300)]
        [TestCase("blade_nova", "tip_ball", 120, 300)]
        public void CalmSpinout_MeetsDurationBand(string blade, string tip, int minimum, int maximum)
        {
            object top = Build(blade, "ratchet_standard", tip);
            object sim = Solo(top, .75f);
            float previous = Rpm(top, .75f);
            for (int seconds = 1; seconds <= maximum; ++seconds)
            {
                GameApi.Step(sim, 1f);
                object state = GameApi.Get(sim, "A");
                float rpm = GameApi.Get<float>(state, "Rpm");
                Assert.That(rpm, Is.InRange(0f, previous), "RPM must decay monotonically");
                Assert.That(GameApi.Get<bool>(state, "Out"), Is.False);
                Assert.That(GameApi.Get<bool>(state, "Burst"), Is.False);
                if (rpm == 0f)
                {
                    Assert.That(seconds, Is.InRange(minimum, maximum));
                    return;
                }
                previous = rpm;
            }
            Assert.Fail("Did not spin out by " + maximum + " seconds");
        }

        [Test]
        public void ContinuousSteering_StillHasSpinAfterThirtySeconds()
        {
            object top = Build("blade_ember", "ratchet_standard", "tip_flat");
            var arena = GameApi.Make("StadiumSpec", ("Radius", 2f), ("WallHeight", .3f),
                ("Friction", 1f), ("Banking", 9f), ("Restitution", .1f), ("EscapeSpeed", 8f));
            object sim = GameApi.New("BattleSimulation", top, GameApi.Top(), arena,
                GameApi.Launch(Rpm(top, .75f), 0f), GameApi.Launch(0f, 0f));
            // Always steer back toward the centre to avoid spending energy running into a wall.
            for (int tick = 0; tick < 30 * 20; ++tick)
            {
                object state = GameApi.Get(sim, "A");
                Vector2 position = GameApi.Get<Vector2>(state, "Position");
                Vector2 inward = position.sqrMagnitude > 1e-6f ? -position.normalized : Vector2.right;
                GameApi.Call(sim, "SetControl", 0, inward);
                GameApi.Step(sim, .05f);
            }
            object finalState = GameApi.Get(sim, "A");
            Assert.That(GameApi.Get<float>(finalState, "Rpm"), Is.GreaterThan(4000f));
            Assert.That(GameApi.Get<float>(finalState, "ControlEnergySpent"), Is.GreaterThan(0f));
            Assert.That(GameApi.Get<float>(finalState, "Stability"), Is.GreaterThan(.4f));
        }
    }
}
