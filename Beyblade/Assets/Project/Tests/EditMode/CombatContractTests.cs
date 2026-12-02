using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // The game uses Unity's predefined Assembly-CSharp. A test asmdef cannot
    // reference it directly, so keep reflection at the public-contract boundary.
    internal static class GameApi
    {
        public static Type Type(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BeybladeCombat." + name, false))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "Missing game type: " + name);
            return type;
        }
        public static object Enum(string name, string value) => System.Enum.Parse(Type(name), value);
        public static object New(string name, params object[] args) => Activator.CreateInstance(Type(name), args);
        public static object Get(object target, string name)
        {
            var type = target.GetType();
            var field = type.GetField(name);
            if (field != null) return field.GetValue(target);
            var property = type.GetProperty(name);
            Assert.That(property, Is.Not.Null, type.Name + "." + name);
            return property.GetValue(target);
        }
        public static T Get<T>(object target, string name) => (T)Get(target, name);
        public static object Call(object target, string name, params object[] args)
        {
            var type = target as Type ?? target.GetType();
            var method = type.GetMethod(name, args.Select(a => a.GetType()).ToArray());
            Assert.That(method, Is.Not.Null, type.Name + "." + name);
            return method.Invoke(target is Type ? null : target, args);
        }
        public static object Make(string name, params (string field, object value)[] fields)
        {
            var value = New(name);
            foreach (var field in fields)
                value.GetType().GetField(field.field).SetValue(value, field.value);
            return value;
        }

        public static object Top(string direction = "Right") => Make("TopSpec",
            ("Mass", .04f), ("Radius", .035f), ("CenterOfMass", .012f),
            ("Grip", 1f), ("Attack", 1f), ("Defense", 1f), ("Stamina", 1f),
            ("Balance", 1f), ("BurstResistance", 1f), ("Direction", Enum("SpinDirection", direction)));
        public static object Stadium() => Make("StadiumSpec",
            ("Radius", .48f), ("WallHeight", .055f), ("Friction", 1f), ("Banking", 9f),
            ("Restitution", .62f), ("EscapeSpeed", 2.1f));
        public static object Launch(float rpm, float aim, string direction = "Right") => Make("LaunchSignature",
            ("Rpm", rpm), ("Angle", 5f), ("Aim", aim), ("Quality", .9f),
            ("Direction", Enum("SpinDirection", direction)));
        public static object Battle(string type = "BattleSimulation", float rpmA = 6800f, float rpmB = 6200f)
            => New(type, Top(), Top("Left"), Stadium(), Launch(rpmA, 0), Launch(rpmB, 0, "Left"));
        public static void Step(object battle, float dt = 1f / 120f) => Call(battle, "Step", dt);
    }

    public sealed class CombatContractTests
    {
        const float Dt = 1f / 120f;

        [Test]
        public void Simulation_IdenticalInputsProduceIdenticalSnapshots()
        {
            var first = GameApi.Battle();
            var second = GameApi.Battle();
            for (int i = 0; i < 1200; i++)
            {
                GameApi.Step(first);
                GameApi.Step(second);
                if (i % 120 != 0) continue;
                foreach (string side in new[] { "A", "B" })
                {
                    object a = GameApi.Get(first, side), b = GameApi.Get(second, side);
                    foreach (string field in new[] { "Position", "Velocity", "Rpm", "AngularMomentum",
                        "Energy", "Stability", "Wobble", "BurstStress", "Rotation", "ScrapingTime", "Burst", "Out" })
                        Assert.That(GameApi.Get(a, field), Is.EqualTo(GameApi.Get(b, field)), side + "." + field);
                }
            }
            Assert.That(GameApi.Get<float>(first, "Elapsed"), Is.EqualTo(1200 * Dt).Within(.01f));
        }

        [TestCase(6800f, 6200f)]
        [TestCase(0f, 6800f)]
        [TestCase(15000f, 15000f)]
        public void Simulation_SnapshotsRemainFiniteAndNonnegative(float rpmA, float rpmB)
        {
            var sim = GameApi.Battle(rpmA: rpmA, rpmB: rpmB);
            for (int i = 0; i < 3600; i++)
            {
                GameApi.Step(sim);
                if (i % 60 != 0) continue;
                foreach (string side in new[] { "A", "B" })
                {
                    var state = GameApi.Get(sim, side);
                    foreach (string field in new[] { "Rpm", "Energy", "Stability", "Wobble", "BurstStress", "ScrapingTime" })
                    {
                        float value = GameApi.Get<float>(state, field);
                        Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False, side + "." + field);
                        Assert.That(value, Is.GreaterThanOrEqualTo(0f), side + "." + field);
                    }
                    foreach (string field in new[] { "Position", "Velocity" })
                    {
                        Vector2 v = GameApi.Get<Vector2>(state, field);
                        Assert.That(float.IsNaN(v.x) || float.IsInfinity(v.x) ||
                            float.IsNaN(v.y) || float.IsInfinity(v.y), Is.False, side + "." + field);
                    }
                }
            }
        }

        [Test]
        public void Simulation_HeadOnLaunchProducesPositiveCollisionImpulse()
        {
            var sim = GameApi.Battle();
            var impactEvent = sim.GetType().GetEvent("Collided");
            Assert.That(impactEvent, Is.Not.Null);
            var capture = new ImpactCapture();
            var handler = Delegate.CreateDelegate(impactEvent.EventHandlerType, capture,
                typeof(ImpactCapture).GetMethod(nameof(ImpactCapture.Receive)).MakeGenericMethod(GameApi.Type("Impact")));
            impactEvent.AddEventHandler(sim, handler);
            try
            {
                for (int i = 0; i < 600 && capture.TopContacts == 0; i++) GameApi.Step(sim);
                Assert.That(capture.TopContacts, Is.GreaterThan(0), "Inward launches never contacted.");
                Assert.That(capture.LastImpulse, Is.GreaterThan(0f));
            }
            finally { impactEvent.RemoveEventHandler(sim, handler); }
        }

        sealed class ImpactCapture
        {
            public int TopContacts;
            public float LastImpulse;
            public void Receive<T>(T impact)
            {
                if (GameApi.Get<int>(impact, "B") < 0) return;
                TopContacts++;
                LastImpulse = GameApi.Get<float>(impact, "Impulse");
            }
        }

        [Test]
        public void Simulation_FixedStepPartitionProducesSameState()
        {
            var small = GameApi.Battle();
            var large = GameApi.Battle();
            for (int i = 0; i < 240; i++) GameApi.Step(small, Dt);
            for (int i = 0; i < 60; i++) GameApi.Step(large, Dt * 4);
            Assert.That(GameApi.Get<float>(small, "Elapsed"), Is.EqualTo(GameApi.Get<float>(large, "Elapsed")));
            foreach (string side in new[] { "A", "B" })
            {
                var a = GameApi.Get(small, side);
                var b = GameApi.Get(large, side);
                Assert.That(GameApi.Get<float>(a, "Rpm"), Is.EqualTo(GameApi.Get<float>(b, "Rpm")));
                Assert.That(GameApi.Get<Vector2>(a, "Position"), Is.EqualTo(GameApi.Get<Vector2>(b, "Position")));
            }
        }

        [TestCase(0f, 6800f, "SpinOut", 1)]
        [TestCase(6800f, 0f, "SpinOut", 0)]
        [TestCase(0f, 0f, "Draw", -1)]
        public void Match_AlreadyStoppedTopLosesOrDraws(float rpmA, float rpmB, string reason, int winner)
        {
            var match = GameApi.Battle("BattleMatch", rpmA, rpmB);
            GameApi.Step(match);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True);
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo(reason));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(winner));
        }

        [Test]
        public void Match_OutwardLaunchAcrossLowWallLosesByRingOut()
        {
            var stadium = GameApi.Make("StadiumSpec", ("Radius", .48f), ("WallHeight", 0f),
                ("Friction", 0f), ("Banking", 0f), ("Restitution", .62f), ("EscapeSpeed", .05f));
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), stadium,
                GameApi.Launch(6800f, 180f), GameApi.Launch(1500f, 0f, "Left"));
            for (int i = 0; i < 240 && !GameApi.Get<bool>(match, "Finished"); i++) GameApi.Step(match);
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo("RingOut"));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(1));
            var state = GameApi.Get(GameApi.Get(match, "Simulation"), "A");
            Assert.That(GameApi.Get<bool>(state, "Out"), Is.True);
            Assert.That(GameApi.Get<float>(state, "Rpm"), Is.EqualTo(0f));
        }

        [Test]
        public void Match_TimeoutAwardsHigherRemainingRpm()
        {
            var match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"),
                GameApi.Stadium(), GameApi.Launch(6800f, 0f), GameApi.Launch(6200f, 0f, "Left"), .25f);
            for (int i = 0; i < 120 && !GameApi.Get<bool>(match, "Finished"); i++) GameApi.Step(match);
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo("Timeout"));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(0));
        }

        [Test]
        public void Match_ReachesTerminalResultAndDoesNotChangeAfterFinishing()
        {
            var match = GameApi.Battle("BattleMatch");
            float timeout = GameApi.Get<float>(match, "TimeoutSeconds");
            for (int i = 0; i <= 120 * timeout && !GameApi.Get<bool>(match, "Finished"); i++)
                GameApi.Step(match);
            Assert.That(GameApi.Get<bool>(match, "Finished"), Is.True, "Match did not finish within its configured time limit.");
            string reason = GameApi.Get(match, "Reason").ToString();
            int winner = GameApi.Get<int>(match, "Winner");
            Assert.That(reason, Is.Not.EqualTo("None"));
            Assert.That(winner, Is.InRange(-1, 1));
            if (reason == "Draw") Assert.That(winner, Is.EqualTo(-1));
            float elapsed = GameApi.Get<float>(GameApi.Get(match, "Simulation"), "Elapsed");
            for (int i = 0; i < 120; i++) GameApi.Step(match);
            Assert.That(GameApi.Get(match, "Reason").ToString(), Is.EqualTo(reason));
            Assert.That(GameApi.Get<int>(match, "Winner"), Is.EqualTo(winner));
            Assert.That(GameApi.Get<float>(GameApi.Get(match, "Simulation"), "Elapsed"), Is.EqualTo(elapsed));
        }

        [Test]
        public void Catalog_ProvidesUniqueIdsAndValidAssembly()
        {
            var catalog = GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            var parts = (Array)GameApi.Get(catalog, "Parts");
            var stadiums = (Array)GameApi.Get(catalog, "Stadiums");
            try
            {
                Assert.That(parts.Length, Is.GreaterThanOrEqualTo(3));
                Assert.That(stadiums.Length, Is.GreaterThanOrEqualTo(1));
                Assert.That(parts.Cast<object>().Select(p => GameApi.Get<string>(p, "Id")), Is.Unique);
                Assert.That(stadiums.Cast<object>().Select(s => GameApi.Get<string>(s, "Id")), Is.Unique);
                foreach (object part in parts)
                {
                    Assert.That(GameApi.Get<float>(part, "Mass"), Is.GreaterThan(0f));
                    Assert.That(GameApi.Get<int>(part, "Price"), Is.GreaterThanOrEqualTo(0));
                }
                object blade = FindPart(parts, "Blade"), ratchet = FindPart(parts, "Ratchet"), tip = FindPart(parts, "Tip");
                object direction = GameApi.Enum("SpinDirection", "Left");
                object top = GameApi.Call(catalog, "Assemble", blade, ratchet, tip, direction);
                float mass = GameApi.Get<float>(blade, "Mass") + GameApi.Get<float>(ratchet, "Mass") + GameApi.Get<float>(tip, "Mass");
                Assert.That(GameApi.Get<float>(top, "Mass"), Is.EqualTo(mass).Within(.000001f));
                Assert.That(GameApi.Get<float>(top, "Radius"), Is.EqualTo(GameApi.Get<float>(blade, "Radius")));
                Assert.That(GameApi.Get<float>(top, "CenterOfMass"), Is.GreaterThan(0f));
                Assert.That(GameApi.Get(top, "Direction"), Is.EqualTo(direction));
                var exception = Assert.Throws<TargetInvocationException>(() =>
                    GameApi.Call(catalog, "Assemble", tip, ratchet, blade, direction));
                Assert.That(exception.InnerException, Is.TypeOf<ArgumentException>());
            }
            finally
            {
                foreach (UObject part in parts) UObject.DestroyImmediate(part);
                foreach (UObject stadium in stadiums) UObject.DestroyImmediate(stadium);
                UObject.DestroyImmediate((UObject)catalog);
            }
        }

        static object FindPart(Array parts, string kind) =>
            parts.Cast<object>().First(p => GameApi.Get(p, "Kind").ToString() == kind);
    }
}
