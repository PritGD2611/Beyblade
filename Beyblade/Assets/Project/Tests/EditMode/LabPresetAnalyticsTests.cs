using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    // Tests the public match contract with the lab's current preset geometry, not the UI.
    public sealed class LabPresetAnalyticsTests
    {
        const float Tick = 1f / 240f;
        const float Timeout = 3f;

        static float F(object obj, string field) => GameApi.Get<float>(obj, field);
        static int I(object obj, string field) => GameApi.Get<int>(obj, field);
        static object State(object sim, string side) => GameApi.Get(sim, side);
        static void Near(float actual, float expected, string name)
            => Assert.That(actual, Is.EqualTo(expected).Within(Mathf.Max(.00001f, Mathf.Abs(expected) * .00001f)), name);

        static object Launch(float rpm, float aim, float tilt, float quality, string direction)
            => GameApi.Make("LaunchSignature", ("Rpm", rpm), ("Aim", aim), ("Angle", tilt),
                ("Quality", quality), ("Direction", GameApi.Enum("SpinDirection", direction)));

        sealed class Contacts
        {
            public readonly List<object> Events = new List<object>();
            public readonly List<float> Times = new List<float>();
            public object Sim;
            public void Receive<T>(T impact)
            {
                Events.Add(impact);
                Times.Add(F(Sim, "Elapsed"));
            }
        }

        // Independently integrate observed tick endpoints, and derive contact statistics
        // from the public simulation event rather than the replay or report.
        sealed class ObservedTop
        {
            readonly object initial;
            object previous;
            double stabilityIntegral;
            float distance, peakRpm, peakLanding;
            public ObservedTop(object state)
            {
                initial = previous = state;
                peakRpm = F(state, "Rpm");
                peakLanding = F(state, "LandingImpulse");
            }
            public void Observe(object next, float dt)
            {
                distance += Vector2.Distance(GameApi.Get<Vector2>(previous, "Position"),
                    GameApi.Get<Vector2>(next, "Position"));
                stabilityIntegral += .5 * (F(previous, "Stability") + F(next, "Stability")) * dt;
                peakRpm = Mathf.Max(peakRpm, F(next, "Rpm"));
                peakLanding = Mathf.Max(peakLanding, F(next, "LandingImpulse"));
                previous = next;
            }
            public void Verify(object report, Contacts contacts, int slot, float elapsed)
            {
                float start = F(initial, "Energy"), now = F(previous, "Energy");
                float spent = F(previous, "ControlEnergySpent");
                Near(F(report, "InitialEnergy"), start, "initial energy");
                Near(F(report, "FinalEnergy"), now, "energy now");
                Near(F(report, "EnergyRetention"), start > 0f ? now / start : 0f, "retention");
                Near(F(report, "ControlEnergySpent"), spent, "steering expenditure");
                Near(F(report, "Efficiency"), start + spent > 0f ? now / (start + spent) : 0f, "control-adjusted retention");
                Near(F(report, "FinalRpm"), F(previous, "Rpm"), "RPM now");
                Near(F(report, "PeakRpm"), peakRpm, "peak RPM");
                Near(F(report, "DistanceTravelled"), distance, "observed planar distance");
                Near(F(report, "AverageStability"), elapsed > 0f ? (float)(stabilityIntegral / elapsed) : F(initial, "Stability"), "time-weighted stability");
                Near(F(report, "ScrapingTime"), F(previous, "ScrapingTime"), "cumulative scraping");
                Assert.That(I(report, "LandingCount"), Is.EqualTo(I(previous, "LandingCount")));
                Near(F(report, "PeakLandingImpulse"), peakLanding, "peak landing impulse");
                int top = 0, wall = 0;
                float peak = 0f;
                foreach (var e in contacts.Events)
                {
                    if (I(e, "A") != slot && I(e, "B") != slot) continue;
                    if (I(e, "B") < 0) wall++; else top++;
                    peak = Mathf.Max(peak, Mathf.Abs(F(e, "Impulse")));
                }
                Assert.That(I(report, "TopContacts"), Is.EqualTo(top));
                Assert.That(I(report, "WallContacts"), Is.EqualTo(wall));
                Assert.That(I(report, "CollisionCount"), Is.EqualTo(top + wall));
                Near(F(report, "PeakImpulse"), peak, "peak reported impulse");
            }
        }

        static void VerifyReport(object match, Contacts contacts, ObservedTop a, ObservedTop b)
        {
            object report = GameApi.Get(match, "Report");
            float elapsed = F(contacts.Sim, "Elapsed");
            Near(F(report, "Duration"), elapsed, "report clock");
            Assert.That(GameApi.Get(report, "Reason"), Is.EqualTo(GameApi.Get(match, "Reason")));
            Assert.That(I(report, "Winner"), Is.EqualTo(I(match, "Winner")));
            int top = 0, wall = 0;
            float peak = 0f;
            foreach (var e in contacts.Events)
            {
                if (I(e, "B") < 0) wall++; else top++;
                peak = Mathf.Max(peak, Mathf.Abs(F(e, "Impulse")));
            }
            Assert.That(I(report, "TopContacts"), Is.EqualTo(top));
            Assert.That(I(report, "WallContacts"), Is.EqualTo(wall));
            Assert.That(I(report, "CollisionCount"), Is.EqualTo(contacts.Events.Count));
            Near(F(report, "PeakImpulse"), peak, "global peak");
            a.Verify(GameApi.Get(report, "A"), contacts, 0, elapsed);
            b.Verify(GameApi.Get(report, "B"), contacts, 1, elapsed);
        }

        static void VerifyInitial(object sim, string side, Vector2 spawn, float rpm, float aim, float tilt, float quality, string spin)
        {
            var s = State(sim, side);
            Assert.That(GameApi.Get<Vector2>(s, "Position"), Is.EqualTo(spawn));
            Near(F(s, "Rpm"), rpm, "launch RPM");
            Assert.That(Mathf.Sign(F(s, "AngularMomentum")), Is.EqualTo(spin == "Left" ? -1f : 1f));
            Near(F(s, "Wobble"), tilt * .42f, "launch tilt");
            Near(F(s, "Stability"), Mathf.Clamp01(.76f + quality * .24f - tilt * .008f), "launch quality/tilt stability");
            Assert.That(GameApi.Get<bool>(s, "Grounded"), Is.False);
            Near(F(s, "Height"), .003f + .006f * tilt / 65f + .003f * (1f - quality), "launch height");
            Vector2 inward = -spawn.normalized;
            float angle = aim * Mathf.Deg2Rad;
            Vector2 expected = new Vector2(inward.x * Mathf.Cos(angle) - inward.y * Mathf.Sin(angle),
                inward.x * Mathf.Sin(angle) + inward.y * Mathf.Cos(angle));
            Assert.That(Vector2.Distance(GameApi.Get<Vector2>(s, "Velocity").normalized, expected), Is.LessThan(.00001f));
        }

        static void AssertFieldsEqual(object left, object right)
        {
            foreach (var f in left.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                Assert.That(f.GetValue(left), Is.EqualTo(f.GetValue(right)), f.Name);
        }

        static void VerifyEnergy(object spec, object state)
        {
            double mass = F(spec, "Mass"), radius = F(spec, "Radius");
            double omega = F(state, "Rpm") * Math.PI / 30.0;
            double vertical = F(state, "VerticalVelocity");
            double expected = .5 * .55 * mass * radius * radius * omega * omega
                + .5 * mass * (GameApi.Get<Vector2>(state, "Velocity").sqrMagnitude + vertical * vertical)
                + mass * 9.81 * F(state, "Height");
            Near(F(state, "Energy"), (float)expected, "rotational + planar/vertical kinetic + height energy");
        }

        // Three actual lab spawn formulas; fourth is a separate outward-launch wall
        // fixture (aim=180 is intentionally outside the lab UI's +/-45-degree range).
        [TestCase(0, 0f, 8f, .85f, "Right", 1000f, 1000f, .85f)]
        [TestCase(1, -15f, 25f, 1f, "Left", 1250f, 1150f, .5f)]
        [TestCase(2, 35f, 2f, .5f, "Left", 900f, 1250f, 1f)]
        [TestCase(3, 180f, 25f, 1f, "Right", 1250f, 1000f, .85f)]
        public void RepeatedPresetsMatchTickForTickAndExposeLiveMeasuredReport(int preset, float aim,
            float tilt, float quality, string spin, float rpmA, float rpmB, float qualityB)
        {
            object specA = GameApi.Top(spin), specB = GameApi.Top();
            object stadium = GameApi.Stadium();
            float radius = F(stadium, "Radius");
            float separation = preset == 1 ? (F(specA, "Radius") + F(specB, "Radius")) * .65f : radius * .55f;
            Vector2 pa = new Vector2(-separation, preset == 2 ? radius * .22f : 0f);
            Vector2 pb = new Vector2(separation, preset == 2 ? radius * .22f : 0f);
            if (preset == 3) pa = new Vector2(-.42f, 0f);
            object launchA = Launch(rpmA, aim, tilt, quality, spin);
            object launchB = Launch(rpmB, 0f, 8f, qualityB, "Right");
            object Create() => GameApi.New("BattleMatch", specA, specB, stadium, launchA, launchB, pa, pb, Timeout);
            object first = Create(), repeat = Create();
            object sim = GameApi.Get(first, "Simulation"), simRepeat = GameApi.Get(repeat, "Simulation");
            VerifyInitial(sim, "A", pa, rpmA, aim, tilt, quality, spin);
            VerifyInitial(sim, "B", pb, rpmB, 0f, 8f, qualityB, "Right");
            if (preset == 2) Assert.That(Vector2.Dot(pa.normalized, pb.normalized), Is.GreaterThan(-.99f));

            var a = new ObservedTop(State(sim, "A"));
            var b = new ObservedTop(State(sim, "B"));
            var contacts = new Contacts { Sim = sim };
            var ev = sim.GetType().GetEvent("Collided");
            var handler = Delegate.CreateDelegate(ev.EventHandlerType, contacts,
                typeof(Contacts).GetMethod(nameof(Contacts.Receive)).MakeGenericMethod(GameApi.Type("Impact")));
            ev.AddEventHandler(sim, handler);
            try
            {
                VerifyReport(first, contacts, a, b);
                object initialReport = GameApi.Get(first, "Report");
                int runningChecks = 0;
                // A fixed piecewise-constant steering script; B neutral, as in the lab.
                for (int chunk = 0; chunk < 24 && !GameApi.Get<bool>(first, "Finished"); chunk++)
                {
                    Vector2 control = chunk < 4 ? new Vector2(.25f, .2f) :
                        chunk < 12 ? new Vector2(-.15f, .3f) : Vector2.zero;
                    GameApi.Call(sim, "SetControl", 0, control);
                    GameApi.Call(simRepeat, "SetControl", 0, control);
                    for (int tick = 0; tick < 30 && !GameApi.Get<bool>(first, "Finished"); tick++)
                    {
                        float before = F(sim, "Elapsed");
                        GameApi.Step(first, Tick);
                        float advanced = F(sim, "Elapsed") - before;
                        Assert.That(advanced, Is.EqualTo(Tick).Within(.000001f));
                        a.Observe(State(sim, "A"), advanced);
                        b.Observe(State(sim, "B"), advanced);
                        if (chunk == 0 && tick == 0)
                        {
                            // Report is already live while the sampled replay has not advanced.
                            VerifyReport(first, contacts, a, b);
                            Assert.That(F(GameApi.Get(first, "Replay"), "Duration"), Is.Zero);
                            Assert.That(F(GameApi.Get(first, "Report"), "Duration"), Is.GreaterThan(0f));
                        }
                    }
                    GameApi.Step(repeat, .125f);
                    AssertFieldsEqual(State(sim, "A"), State(simRepeat, "A"));
                    AssertFieldsEqual(State(sim, "B"), State(simRepeat, "B"));
                    VerifyReport(first, contacts, a, b);
                    VerifyEnergy(specA, State(sim, "A"));
                    VerifyEnergy(specB, State(sim, "B"));
                    AssertFieldsEqual(GameApi.Get(first, "Report"), GameApi.Get(repeat, "Report"));
                    if (!GameApi.Get<bool>(first, "Finished")) runningChecks++;
                    if (chunk == 3 && !GameApi.Get<bool>(first, "Finished"))
                    {
                        var live = GameApi.Get(first, "Report");
                        var liveA = GameApi.Get(live, "A");
                        Console.WriteLine($"Preset {preset} RUNNING t={F(live, "Duration"):F4}s contacts={I(live, "CollisionCount")} " +
                            $"landings A={I(liveA, "LandingCount")} energy A={F(liveA, "FinalEnergy"):F6} J " +
                            $"spent={F(liveA, "ControlEnergySpent"):F6} J retained={F(liveA, "EnergyRetention"):F5} adjusted={F(liveA, "Efficiency"):F5}");
                    }
                }
                Assert.That(runningChecks, Is.GreaterThan(0), "must observe a genuinely running match");
                Assert.That(GameApi.Get<bool>(first, "Finished"), Is.True);
                Assert.That(GameApi.Get<bool>(repeat, "Finished"), Is.True);
                Assert.That(F(initialReport, "Duration"), Is.Zero, "retained report is a value copy");
                Assert.That(I(initialReport, "CollisionCount"), Is.Zero);
                object report = GameApi.Get(first, "Report"), reportA = GameApi.Get(report, "A"), reportB = GameApi.Get(report, "B");
                Assert.That(I(reportA, "LandingCount") + I(reportB, "LandingCount"), Is.GreaterThan(0));
                Assert.That(F(reportA, "ControlEnergySpent"), Is.GreaterThan(0f));
                Assert.That(F(reportB, "ControlEnergySpent"), Is.Zero);
                if (preset == 0 || preset == 1) Assert.That(I(report, "TopContacts"), Is.GreaterThan(0));
                if (preset == 3) Assert.That(I(report, "WallContacts"), Is.GreaterThan(0));

                var replay = GameApi.Get(first, "Replay");
                var other = GameApi.Get(repeat, "Replay");
                var frames = (Array)GameApi.Call(replay, "ToArray");
                var repeatFrames = (Array)GameApi.Call(other, "ToArray");
                Assert.That(frames.Length, Is.EqualTo(repeatFrames.Length));
                for (int i = 0; i < frames.Length; i++) AssertFieldsEqual(frames.GetValue(i), repeatFrames.GetValue(i));
                var events = (Array)GameApi.Call(replay, "ToCollisionArray");
                var repeatedEvents = (Array)GameApi.Call(other, "ToCollisionArray");
                Assert.That(events.Length, Is.EqualTo(contacts.Events.Count));
                Assert.That(events.Length, Is.EqualTo(repeatedEvents.Length));
                for (int i = 0; i < events.Length; i++)
                {
                    AssertFieldsEqual(events.GetValue(i), repeatedEvents.GetValue(i));
                    Assert.That(F(events.GetValue(i), "Time"), Is.EqualTo(contacts.Times[i]));
                    AssertFieldsEqual(GameApi.Get(events.GetValue(i), "Impact"), contacts.Events[i]);
                }
                AssertFieldsEqual(State(sim, "A"), GameApi.Get(frames.GetValue(frames.Length - 1), "A"));
                AssertFieldsEqual(State(sim, "B"), GameApi.Get(frames.GetValue(frames.Length - 1), "B"));
                Console.WriteLine($"Preset {preset}: running checkpoints={runningChecks}; duration={F(report, "Duration"):F4}s; " +
                    $"top/wall={I(report, "TopContacts")}/{I(report, "WallContacts")}; landings={I(reportA, "LandingCount")}/{I(reportB, "LandingCount")}; " +
                    $"A energy={F(reportA, "InitialEnergy"):F6}->{F(reportA, "FinalEnergy"):F6} J; " +
                    $"spent={F(reportA, "ControlEnergySpent"):F6} J; retention={F(reportA, "EnergyRetention"):F5}; adjusted={F(reportA, "Efficiency"):F5}");
            }
            finally { ev.RemoveEventHandler(sim, handler); }
        }
    }
}
