using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class LabComparisonTests
    {
        static object Get(object o, string name) => GameApi.Get(o, name);
        static float F(object o, string name) => GameApi.Get<float>(o, name);
        static int I(object o, string name) => GameApi.Get<int>(o, name);
        static bool B(object o, string name) => GameApi.Get<bool>(o, name);
        static void Set(object o, string name, object value) => o.GetType().GetField(name).SetValue(o, value);

        static object Preset(int spawn = 0)
        {
            var left = GameApi.Enum("SpinDirection", "Left");
            var right = GameApi.Enum("SpinDirection", "Right");
            return GameApi.Make("LabPreset",
                ("BladeA", "blade_ember"), ("RatchetA", "ratchet_standard"), ("TipA", "tip_ball"),
                ("BladeB", "blade_aegis"), ("RatchetB", "ratchet_standard"), ("TipB", "tip_ball"),
                ("StadiumId", "standard"), ("DirectionA", left), ("DirectionB", right),
                ("RpmA", 1250f), ("RpmB", 1150f), ("TiltA", 25f), ("TiltB", 8f),
                ("AimA", -15f), ("AimB", 10f), ("QualityA", 1f), ("QualityB", .5f), ("Spawn", spawn));
        }

        static object Create(object p)
        {
            string spinA = Get(p, "DirectionA").ToString(), spinB = Get(p, "DirectionB").ToString();
            var a = GameApi.Top(spinA);
            var b = GameApi.Top(spinB);
            var arena = GameApi.Stadium();
            float r = F(arena, "Radius");
            int spawn = I(p, "Spawn");
            float x = spawn == 1 ? (F(a, "Radius") + F(b, "Radius")) * .65f : r * .55f;
            float y = spawn == 2 ? r * .22f : 0f;
            object Launch(string side) => GameApi.Make("LaunchSignature",
                ("Rpm", F(p, "Rpm" + side)), ("Angle", F(p, "Tilt" + side)),
                ("Aim", F(p, "Aim" + side)), ("Quality", F(p, "Quality" + side)),
                ("Direction", Get(p, "Direction" + side)));
            return GameApi.New("BattleMatch", a, b, arena, Launch("A"), Launch("B"),
                new Vector2(-x, y), new Vector2(x, y));
        }

        static object Start(object preset, object match) => GameApi.Call(GameApi.Type("LabExperiment"), "Start", preset, match);
        static object Capture(object experiment, object match) => GameApi.Call(experiment, "Capture", match);
        static object Compare(object current, object pinned) => GameApi.Call(GameApi.Type("LabComparison"), "Compare", current, pinned);
        static void VerifyDelta(object d, object current, object pinned, string side)
        {
            var a = Get(Get(current, "Report"), side);
            var b = Get(Get(pinned, "Report"), side);
            foreach (string field in new[] { "InitialEnergy", "FinalEnergy", "EnergyRetention", "Efficiency",
                "ControlEnergySpent", "AverageStability", "FinalRpm", "PeakRpm", "DistanceTravelled",
                "ScrapingTime", "PeakImpulse", "PeakLandingImpulse" })
                Assert.That(F(d, field), Is.EqualTo(F(a, field) - F(b, field)), field);
            foreach (string field in new[] { "TopContacts", "WallContacts", "CollisionCount", "LandingCount" })
                Assert.That(I(d, field), Is.EqualTo(I(a, field) - I(b, field)), field);
            foreach (string field in new[] { "Stability", "Height", "GyroSupport" })
                Assert.That(F(d, field), Is.EqualTo(F(Get(current, "State" + side), field) -
                    F(Get(pinned, "State" + side), field)), field);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void IdenticalPresetAndTickInputsProduceZeroMeasuredDeltas(int spawn)
        {
            var preset = Preset(spawn);
            var a = Create(preset);
            var b = Create(preset);
            var ea = Start(preset, a);
            var eb = Start(preset, b);
            // Same exact neutral input history, different caller frame partitioning.
            for (int i = 0; i < 240; i++) GameApi.Step(a, 1f / 240f);
            for (int i = 0; i < 8; i++) GameApi.Step(b, .125f);
            var current = Capture(ea, a);
            var pinned = Capture(eb, b);
            Assert.That(GameApi.Get<long>(current, "Tick"), Is.EqualTo(240L));
            Assert.That(GameApi.Get<long>(pinned, "Tick"), Is.EqualTo(240L));
            Assert.That(B(current, "Finished"), Is.False);
            var c = Compare(current, pinned);
            Assert.That(B(c, "MatchedElapsed"), Is.True);
            Assert.That(B(c, "SameInputs"), Is.True);
            Assert.That(B(c, "SamePhysics"), Is.True);
            Assert.That(B(c, "BothUnsteered"), Is.True);
            Assert.That(GameApi.Get<string>(c, "DurationWarning"), Is.Empty);
            foreach (string side in new[] { "A", "B" })
            {
                var d = Get(c, side);
                VerifyDelta(d, current, pinned, side);
                foreach (var f in d.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    Assert.That(Convert.ToDouble(f.GetValue(d)), Is.Zero, side + "." + f.Name);
            }
            Assert.That(I(c, "CollisionCountDelta"), Is.Zero);
            Assert.That(F(c, "PeakImpulseDelta"), Is.Zero);
            Assert.That(Get(current, "StateA"), Is.EqualTo(Get(pinned, "StateA")));
            Assert.That(Get(current, "StateB"), Is.EqualTo(Get(pinned, "StateB")));
        }

        [Test]
        public void PinnedObservationIsDetachedAndUnequalElapsedIsExplicitEvenForOneTick()
        {
            var p = Preset();
            var match = Create(p);
            var experiment = Start(p, match);
            // Setup changes after launch cannot rewrite the historical context.
            Set(p, "RpmA", 650f);
            Set(p, "BladeA", "changed");
            GameApi.Step(match, .5f);
            var pinned = Capture(experiment, match);
            var inputCopy = Get(pinned, "Inputs");
            Assert.That(F(inputCopy, "RpmA"), Is.EqualTo(1250f));
            Assert.That(GameApi.Get<string>(inputCopy, "BladeA"), Is.EqualTo("blade_ember"));
            Set(inputCopy, "RpmA", 700f);
            Assert.That(F(Get(pinned, "Inputs"), "RpmA"), Is.EqualTo(1250f));
            var oldReport = Get(pinned, "Report");
            float oldEnergy = F(Get(oldReport, "A"), "FinalEnergy");
            GameApi.Step(match, 1f / 240f);
            var current = Capture(experiment, match);
            var c = Compare(current, pinned);
            Assert.That(B(c, "MatchedElapsed"), Is.False);
            Assert.That(GameApi.Get<string>(c, "DurationWarning"), Does.Contain("Unequal duration").And.Contain("not a matched-time comparison"));
            Assert.That(F(c, "ElapsedDelta"), Is.EqualTo(1f / 240f).Within(.000001f));
            Assert.That(B(c, "SameInputs"), Is.True);
            Assert.That(B(c, "SamePhysics"), Is.True);
            Assert.That(F(pinned, "Elapsed"), Is.EqualTo(.5f).Within(.000001f));
            Assert.That(F(Get(Get(pinned, "Report"), "A"), "FinalEnergy"), Is.EqualTo(oldEnergy));
            VerifyDelta(Get(c, "A"), current, pinned, "A");
            VerifyDelta(Get(c, "B"), current, pinned, "B");
            Assert.That(I(c, "TopContactsDelta"), Is.EqualTo(I(Get(current, "Report"), "TopContacts") - I(oldReport, "TopContacts")));
        }

        [Test]
        public void ChangedLaunchAndSteeringYieldMeasuredSignedDeltasAtMatchedTime()
        {
            var p = Preset(1);
            var baseline = Create(p);
            var eb = Start(p, baseline);
            Set(p, "AimA", 35f);
            Set(p, "TiltA", 2f);
            Set(p, "QualityA", .5f);
            Set(p, "DirectionA", GameApi.Enum("SpinDirection", "Right"));
            Set(p, "Spawn", 2);
            var changed = Create(p);
            var ec = Start(p, changed);
            GameApi.Call(Get(changed, "Simulation"), "SetControl", 0, new Vector2(.25f, .2f));
            GameApi.Step(baseline, 1f);
            GameApi.Step(changed, 1f);
            var current = Capture(ec, changed);
            var pinned = Capture(eb, baseline);
            var c = Compare(current, pinned);
            Assert.That(B(c, "MatchedElapsed"), Is.True);
            Assert.That(B(c, "SameInputs"), Is.False);
            Assert.That(B(c, "SamePhysics"), Is.False);
            Assert.That(B(c, "BothUnsteered"), Is.False);
            Assert.That(F(Get(c, "A"), "ControlEnergySpent"), Is.GreaterThan(0f));
            Assert.That(F(Get(c, "A"), "InitialEnergy"), Is.Not.Zero);
            Assert.That(F(Get(current, "InitialA"), "AngularMomentum"), Is.GreaterThan(0f));
            Assert.That(F(Get(pinned, "InitialA"), "AngularMomentum"), Is.LessThan(0f));
            Assert.That(Get(current, "SpawnA"), Is.Not.EqualTo(Get(pinned, "SpawnA")));
            Assert.That(F(Get(current, "Inputs"), "AimA"), Is.EqualTo(35f));
            Assert.That(F(Get(pinned, "Inputs"), "AimA"), Is.EqualTo(-15f));
            VerifyDelta(Get(c, "A"), current, pinned, "A");
            VerifyDelta(Get(c, "B"), current, pinned, "B");
            var currentReport = Get(current, "Report");
            var pinnedReport = Get(pinned, "Report");
            foreach (string field in new[] { "TopContacts", "WallContacts", "CollisionCount" })
                Assert.That(I(c, field + "Delta"), Is.EqualTo(I(currentReport, field) - I(pinnedReport, field)));
            Assert.That(F(c, "PeakImpulseDelta"), Is.EqualTo(F(currentReport, "PeakImpulse") - F(pinnedReport, "PeakImpulse")));
            // Swapping the comparison reverses every signed measurement, not the source data.
            var reverse = Compare(pinned, current);
            foreach (string side in new[] { "A", "B" })
                foreach (var field in Get(c, side).GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    Assert.That(Convert.ToDouble(field.GetValue(Get(reverse, side))),
                        Is.EqualTo(-Convert.ToDouble(field.GetValue(Get(c, side)))), side + "." + field.Name);
        }

        [Test]
        public void CaptureRejectsWrongMatchAndLateStart()
        {
            var p = Preset();
            var a = Create(p);
            var b = Create(p);
            var e = Start(p, a);
            Assert.That(() => Capture(e, b), Throws.TypeOf<TargetInvocationException>()
                .With.InnerException.TypeOf<ArgumentException>());
            GameApi.Step(a, .125f);
            Assert.That(() => Start(p, a), Throws.TypeOf<TargetInvocationException>()
                .With.InnerException.TypeOf<ArgumentException>());
        }
    }
}
