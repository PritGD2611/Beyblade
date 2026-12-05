using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    // Exercise the real authoritative solver through the same public-contract boundary
    // as CombatContractTests. No state injection and no fabricated outcomes.
    public sealed class MultiBeySimulationQaTests
    {
        const float Frame = 1f / 60f;

        static object Top(float attack, float defense, float stamina, float balance, float grip, string spin = "Right")
            => GameApi.Make("TopSpec", ("Mass", .04f), ("Radius", .035f), ("CenterOfMass", .017f),
                ("Grip", grip), ("Attack", attack), ("Defense", defense), ("Stamina", stamina),
                ("Balance", balance), ("BurstResistance", 1.5f), ("Direction", GameApi.Enum("SpinDirection", spin)));

        static object Build(int kind, string spin = "Right")
        {
            switch (kind % 4)
            {
                case 0: return Top(1.4f, .9f, .8f, 1f, 1.25f, spin);
                case 1: return Top(.85f, 1.45f, 1f, 1.1f, .9f, spin);
                case 2: return Top(.8f, 1f, 1.5f, 1.1f, .65f, spin);
                default: return Top(1f, 1f, 1f, 1f, 1f, spin);
            }
        }

        static float Rpm(int kind) => new[] { 7000f, 6500f, 7800f, 7000f }[kind % 4];
        static object Launch(float rpm, float angle, float aim, string spin = "Right")
            => GameApi.Make("LaunchSignature", ("Rpm", rpm), ("Angle", angle), ("Aim", aim),
                ("Quality", 1f), ("Direction", GameApi.Enum("SpinDirection", spin)));
        static object Arena(float radius, float bank) => GameApi.Make("StadiumSpec", ("Radius", radius),
            ("WallHeight", .1f), ("Friction", 1f), ("Banking", bank), ("Restitution", .62f), ("EscapeSpeed", 8f));
        static object State(object sim, int slot) => GameApi.Call(sim, "GetState", slot);
        static float F(object state, string field) => GameApi.Get<float>(state, field);
        static bool Dead(object state) => F(state, "Rpm") <= 0f || GameApi.Get<bool>(state, "Out") || GameApi.Get<bool>(state, "Burst");

        sealed class Contacts
        {
            public int Count, WallCount, Invalid;
            public int Limit;
            public readonly HashSet<int> Slots = new HashSet<int>();
            public void Receive<T>(T impact)
            {
                int a = GameApi.Get<int>(impact, "A"), b = GameApi.Get<int>(impact, "B");
                float impulse = GameApi.Get<float>(impact, "Impulse");
                if (a < 0 || a >= Limit || b < -1 || b >= Limit || a == b ||
                    float.IsNaN(impulse) || float.IsInfinity(impulse) || impulse <= 0f) Invalid++;
                if (b < 0) { WallCount++; return; }
                Count++; Slots.Add(a); Slots.Add(b);
            }
            public Delegate Attach(object sim)
            {
                var evt = sim.GetType().GetEvent("Collided");
                Assert.That(evt, Is.Not.Null);
                var handler = Delegate.CreateDelegate(evt.EventHandlerType, this,
                    typeof(Contacts).GetMethod(nameof(Receive)).MakeGenericMethod(GameApi.Type("Impact")));
                evt.AddEventHandler(sim, handler);
                return handler;
            }
        }

        [TestCase(0, 120, 180)]
        [TestCase(2, 180, 300)]
        public void CalmSpinOutMeetsTypeDuration(int kind, int minimum, int maximum)
        {
            // A wide flat arena and a stopped dummy isolate ordinary rolling/air losses.
            var sim = GameApi.New("BattleSimulation", Build(kind), Build(3), Arena(2f, 0f),
                Launch(Rpm(kind), 0f, 0f), Launch(0f, 0f, 0f));
            var contact = new Contacts { Limit = 2 }; var handler = contact.Attach(sim);
            float last = F(GameApi.Get(sim, "A"), "Rpm");
            Assert.That(last, Is.EqualTo(Rpm(kind)));
            try
            {
                for (int i = 0; i <= maximum * 4 && last > 0; i++)
                {
                    GameApi.Step(sim, .25f);
                    var state = GameApi.Get(sim, "A");
                    float rpm = F(state, "Rpm");
                    Assert.That(rpm, Is.InRange(0f, last + .001f));
                    Assert.That(GameApi.Get<bool>(state, "Out") || GameApi.Get<bool>(state, "Burst"), Is.False);
                    last = rpm;
                }
                float elapsed = GameApi.Get<float>(sim, "Elapsed");
                TestContext.WriteLine($"MULTIBEY_CALM kind={kind} seconds={elapsed:F2} finalRpm={last:F2} contacts={contact.Count} walls={contact.WallCount}");
                Assert.That(contact.Count + contact.WallCount, Is.Zero, "The endurance fixture must isolate free spin.");
                Assert.That(last, Is.Zero);
                Assert.That(elapsed, Is.InRange((float)minimum, (float)maximum));
            }
            finally { sim.GetType().GetEvent("Collided").RemoveEventHandler(sim, handler); }
        }

        [TestCase(0, "Attack", 6500f, 7500f)]
        [TestCase(1, "Defense", 6000f, 7000f)]
        [TestCase(2, "Stamina", 7500f, 8000f)]
        [TestCase(3, "Balance", 6500f, 7500f)]
        public void LaunchMappingIsTypeSpecificAndMonotonic(int kind, string archetype, float minimum, float maximum)
        {
            var spec = Build(kind);
            var tuning = GameApi.Type("BattleTuning");
            Assert.That(GameApi.Call(tuning, "GetArchetype", spec).ToString(), Is.EqualTo(archetype));
            float previous = 0f;
            for (int i = 0; i <= 20; i++)
            {
                float rpm = (float)GameApi.Call(tuning, "LaunchRpm", spec, i / 20f);
                Assert.That(rpm, Is.InRange(minimum, maximum));
                Assert.That(rpm, Is.GreaterThan(previous));
                previous = rpm;
            }
            Assert.That((float)GameApi.Call(tuning, "LaunchRpm", spec, 0f), Is.EqualTo(minimum));
            Assert.That(previous, Is.EqualTo(maximum));
        }

        [Test]
        public void SustainedSteeringForThirtySecondsLeavesUsableSpin()
        {
            var sim = GameApi.New("BattleSimulation", Build(3), Build(3), Arena(2f, 0f),
                Launch(7000f, 0f, 0f), Launch(0f, 0f, 0f));
            for (int i = 0; i < 120; i++)
            {
                var state = GameApi.Get(sim, "A");
                // Smooth bounded orbit well inside the high-wall test arena.
                Vector2 p = GameApi.Get<Vector2>(state, "Position");
                Vector2 tangent = new Vector2(-p.y, p.x).normalized;
                var control = Vector2.ClampMagnitude(tangent * .55f - p * .65f, 1f);
                GameApi.Call(sim, "SetControl", 0, control);
                GameApi.Step(sim, .25f);
            }
            var final = GameApi.Get(sim, "A");
            TestContext.WriteLine($"MULTIBEY_STEERING finalRpm={F(final, "Rpm"):F2} spentJ={F(final, "ControlEnergySpent"):F6}");
            Assert.That(Dead(final), Is.False);
            Assert.That(F(final, "Rpm"), Is.GreaterThan(1000f));
            Assert.That(F(final, "ControlEnergySpent"), Is.GreaterThan(0f));
        }

        static Array TypedArray(string type, int count, Func<int, object> item)
        {
            var array = Array.CreateInstance(GameApi.Type(type), count);
            for (int i = 0; i < count; i++) array.SetValue(item(i), i);
            return array;
        }

        static object Indexed(int count)
            => GameApi.New("BattleSimulation", TypedArray("TopSpec", count, i => Build(i, i % 2 == 0 ? "Right" : "Left")),
                Arena(.55f, 9f), TypedArray("LaunchSignature", count, i => Launch(Rpm(i), 12f, 0f, i % 2 == 0 ? "Right" : "Left")));

        [TestCase(1)] [TestCase(9)]
        public void IndexedRejectsInvalidCompetitorCount(int count)
        {
            var failure = Assert.Throws<TargetInvocationException>(() => Indexed(count));
            Assert.That(failure.InnerException, Is.TypeOf<ArgumentException>());
        }

        [TestCase(2)] [TestCase(4)] [TestCase(8)]
        public void LastSpinnerWinsEvenWhenNotLegacySlot(int count)
        {
            var match = GameApi.New("BattleMatch", TypedArray("TopSpec", count, i => Build(i)), Arena(.55f, 9f),
                TypedArray("LaunchSignature", count, i => Launch(i == count - 1 ? 7000f : 0f, 0f, 0f)));
            GameApi.Step(match, Frame);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(count - 1));
            Assert.That((int)GameApi.Call(match, "GetPlacement", count - 1), Is.EqualTo(1));
            for (int i = 0; i < count - 1; i++)
            {
                Assert.That((bool)GameApi.Call(match, "IsEliminated", i), Is.True);
                Assert.That((int)GameApi.Call(match, "GetPlacement", i), Is.InRange(2, count));
            }
            var sim = GameApi.Get(match, "Simulation");
            var elapsed = GameApi.Get<float>(sim, "Elapsed");
            GameApi.Step(match, 10f);
            Assert.That(GameApi.Get<float>(sim, "Elapsed"), Is.EqualTo(elapsed));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(count - 1));
        }

        [TestCase(4)] [TestCase(8)]
        public void MultiBotMatchReachesOneConsistentTerminalPlacement(int count)
        {
            var arena = GameApi.Stadium();
            var ai = GameApi.Type("OpponentAI");
            var difficulty = GameApi.Enum("Difficulty", "Normal");
            var specs = TypedArray("TopSpec", count, i => Build(i, i % 2 == 0 ? "Right" : "Left"));
            var launches = TypedArray("LaunchSignature", count, i => GameApi.Call(ai, "ChooseLaunch",
                specs.GetValue(i), specs.GetValue((i + 1) % count), arena, difficulty));
            var match = GameApi.New("BattleMatch", specs, arena, launches);
            for (int i = 0; i < count; i++)
                GameApi.Call(match, "SetSlotPolicy", i, GameApi.Call(ai, "CreateMultiPolicy", i, arena, difficulty),
                    (int)GameApi.Call(ai, "DecisionIntervalTicks", difficulty));
            var sim = GameApi.Get(match, "Simulation");
            var contact = new Contacts { Limit = count }; var handler = contact.Attach(sim);
            try
            {
                GameApi.Step(match, GameApi.Get<float>(match, "TimeoutSeconds") + .1f);
                Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
                int winner = GameApi.Get<int>(match, "Winner");
                Assert.That(winner, Is.InRange(-1, count - 1));
                int firstPlaces = 0;
                var placements = new int[count];
                for (int i = 0; i < count; i++)
                {
                    placements[i] = (int)GameApi.Call(match, "GetPlacement", i);
                    Assert.That(placements[i], Is.InRange(1, count));
                    if (placements[i] == 1) firstPlaces++;
                }
                if (winner >= 0)
                {
                    Assert.That(placements[winner], Is.EqualTo(1));
                    Assert.That(firstPlaces, Is.EqualTo(1));
                }
                else Assert.That(firstPlaces, Is.GreaterThanOrEqualTo(2));
                Assert.That(contact.Count, Is.GreaterThan(0));
                Assert.That(contact.Invalid, Is.Zero);
                TestContext.WriteLine($"MULTIBEY_MATCH count={count} winner={winner} reason={GameApi.Get(match, "Reason")} seconds={GameApi.Get<float>(sim, "Elapsed"):F2} placements={string.Join(",", placements)} contacts={contact.Count}");
            }
            finally { sim.GetType().GetEvent("Collided").RemoveEventHandler(sim, handler); }
        }

        [TestCase(2)] [TestCase(4)] [TestCase(8)]
        public void IndexedSpawnAndMultiContactSoakAreDeterministic(int count)
        {
            var first = Indexed(count); var second = Indexed(count);
            Assert.That(GameApi.Get<int>(first, "Count"), Is.EqualTo(count));
            for (int i = 0; i < count; i++)
            {
                var p = GameApi.Get<Vector2>(State(first, i), "Position");
                Assert.That(p.magnitude + .035f, Is.LessThanOrEqualTo(.55001f));
                for (int j = i + 1; j < count; j++)
                    Assert.That(Vector2.Distance(p, GameApi.Get<Vector2>(State(first, j), "Position")), Is.GreaterThanOrEqualTo(.07f));
            }
            var contact = new Contacts { Limit = count }; var handler = contact.Attach(first);
            var terminal = new bool[count];
            try
            {
                // Simulate a full five-minute budget, sampling once per second. Fixed
                // partitions differ while the exact control schedule remains identical.
                for (int sec = 0; sec < 300; sec++)
                {
                    for (int slot = 0; slot < count; slot++)
                    {
                        var direction = Quaternion.Euler(0, 0, (sec * 37 + slot * 47) % 360) * Vector3.right;
                        var control = (Vector2)direction * .5f;
                        GameApi.Call(first, "SetControl", slot, control);
                        GameApi.Call(second, "SetControl", slot, control);
                    }
                    for (int n = 0; n < 60; n++) GameApi.Step(first, Frame);
                    for (int n = 0; n < 15; n++) GameApi.Step(second, 4 * Frame);
                    for (int slot = 0; slot < count; slot++)
                    {
                        var a = State(first, slot); var b = State(second, slot);
                        foreach (string field in new[] { "Position", "Velocity", "Rpm", "Energy", "Stability", "BurstStress", "Burst", "Out" })
                            Assert.That(GameApi.Get(a, field), Is.EqualTo(GameApi.Get(b, field)), $"{sec}s slot {slot} {field}");
                        foreach (string field in new[] { "Rpm", "Energy", "Stability", "BurstStress" })
                        {
                            float value = F(a, field);
                            Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False);
                            Assert.That(value, Is.GreaterThanOrEqualTo(0f));
                        }
                        Assert.That(F(a, "Stability"), Is.LessThanOrEqualTo(1f));
                        Assert.That(F(a, "BurstStress"), Is.LessThanOrEqualTo(1f));
                        if (terminal[slot]) Assert.That(Dead(a), Is.True, "Eliminated body revived.");
                        terminal[slot] |= Dead(a);
                    }
                }
                TestContext.WriteLine($"MULTIBEY_SOAK count={count} seconds={GameApi.Get<float>(first, "Elapsed"):F2} contacts={contact.Count} participantSlots={contact.Slots.Count} walls={contact.WallCount}");
                Assert.That(contact.Invalid, Is.Zero);
                Assert.That(contact.Count, Is.GreaterThan(0));
                Assert.That(contact.Slots.Count, Is.EqualTo(count), "Every launched body must participate in contact.");
                Assert.That(GameApi.Get<float>(first, "Elapsed"), Is.EqualTo(300f).Within(.01f));
            }
            finally { first.GetType().GetEvent("Collided").RemoveEventHandler(first, handler); }
        }

        [Test]
        public void BotDuelsReportUnselectedAverageDuration()
        {
            var ai = GameApi.Type("OpponentAI");
            var difficulty = GameApi.Enum("Difficulty", "Normal");
            var arena = GameApi.Stadium();
            float total = 0;
            var pairs = new[] { (0, 1), (0, 2), (2, 3), (3, 1) };
            var noContact = new List<string>();
            foreach (var pair in pairs)
            {
                var a = Build(pair.Item1); var b = Build(pair.Item2, "Left");
                var la = GameApi.Call(ai, "ChooseLaunch", a, b, arena, difficulty);
                var lb = GameApi.Call(ai, "ChooseLaunch", b, a, arena, difficulty);
                Assert.That(F(la, "Rpm"), Is.InRange(6000f, 8000f));
                Assert.That(F(lb, "Rpm"), Is.InRange(6000f, 8000f));
                var match = GameApi.New("BattleMatch", a, b, arena, la, lb);
                var sim = GameApi.Get(match, "Simulation");
                var contact = new Contacts { Limit = 2 }; var handler = contact.Attach(sim);
                try
                {
                    // Normal policy decisions every 24 fixed ticks. Both competitors
                    // use actual policy responses through the public control interface.
                    for (int i = 0; i < 3000 && !GameApi.Get<bool>(match, "Finished"); i++)
                    {
                        var sa = GameApi.Get(sim, "A"); var sb = GameApi.Get(sim, "B");
                        GameApi.Call(sim, "SetControl", 0, (Vector2)GameApi.Call(ai, "ChooseControl", a, b, arena, difficulty, sa, sb));
                        GameApi.Call(sim, "SetControl", 1, (Vector2)GameApi.Call(ai, "ChooseControl", b, a, arena, difficulty, sb, sa));
                        GameApi.Step(match, .1f);
                    }
                    float seconds = GameApi.Get<float>(sim, "Elapsed");
                    TestContext.WriteLine($"MULTIBEY_DUEL {pair.Item1}/{pair.Item2} seconds={seconds:F2} contacts={contact.Count} reason={GameApi.Get(match, "Reason")} winner={GameApi.Get<int>(match, "Winner")}");
                    Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
                    if(contact.Count==0)noContact.Add($"{pair.Item1}/{pair.Item2}");
                    total += seconds;
                }
                finally { sim.GetType().GetEvent("Collided").RemoveEventHandler(sim, handler); }
            }
            float average = total / pairs.Length;
            TestContext.WriteLine($"MULTIBEY_DUEL_AVERAGE n={pairs.Length} seconds={average:F2}");
            Assert.That(noContact,Is.Empty,"Every predeclared duel should include real contacts; no-contact pairs: "+string.Join(", ",noContact));
            Assert.That(average, Is.InRange(90f, 180f));
        }
    }
}
