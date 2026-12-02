using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BeybladeCombat.Tests
{
    public sealed class MultiBeyImpactRuntimeTests
    {
        const float Tick = 1f / 240f;

        static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("BeybladeCombat." + name, false)).First(t => t != null);
        static object Get(object instance, string name)
        {
            var type = instance.GetType();
            return type.GetField(name) != null ? type.GetField(name).GetValue(instance) : type.GetProperty(name).GetValue(instance);
        }
        static object Make(string name, params (string field, object value)[] fields)
        {
            var instance = Activator.CreateInstance(GameType(name));
            foreach (var field in fields) instance.GetType().GetField(field.field).SetValue(instance, field.value);
            return instance;
        }
        static object Spin => Enum.Parse(GameType("SpinDirection"), "Right");
        static object Top(bool attack) => Make("TopSpec", ("Mass", .04f), ("Radius", .035f),
            ("CenterOfMass", .017f), ("Grip", attack ? 1.25f : .65f), ("Attack", attack ? 1.4f : .8f),
            ("Defense", 1f), ("Stamina", attack ? .8f : 1.5f), ("Balance", 1f),
            ("BurstResistance", 2.5f), ("Direction", Spin));
        static object Launch(float angle) => Make("LaunchSignature", ("Rpm", 7000f), ("Angle", angle),
            ("Aim", 0f), ("Quality", 1f), ("Direction", Spin));
        static float Rpm(object state) => (float)Get(state, "Rpm");
        static Vector2 Position(object state) => (Vector2)Get(state, "Position");

        sealed class ContactCapture
        {
            public bool Hit;
            public float Impulse;
            public void Receive<T>(T impact)
            {
                if ((int)Get(impact, "B") < 0 || Hit) return;
                Hit = true; Impulse = (float)Get(impact, "Impulse");
            }
        }
        struct Sample
        {
            public float Distance, AttackLoss, VictimLoss, Impulse;
        }
        static Sample Run(bool attackerIsAttack)
        {
            object stadium = Make("StadiumSpec", ("Radius", 1.5f), ("WallHeight", .15f), ("Friction", 1f),
                ("Banking", 0f), ("Restitution", .62f), ("EscapeSpeed", 8f));
            // Both rims have the same RPM and mass. Slot A initiates a clean inward
            // attack with higher launch tilt; B has an upright, slower launch.
            var sim = Activator.CreateInstance(GameType("BattleSimulation"), Top(attackerIsAttack), Top(!attackerIsAttack),
                stadium, Launch(25f), Launch(0f), new Vector2(-.15f, 0f), new Vector2(.15f, 0f));
            var step = sim.GetType().GetMethod("Step");
            var evt = sim.GetType().GetEvent("Collided");
            var capture = new ContactCapture();
            var handler = Delegate.CreateDelegate(evt.EventHandlerType, capture,
                typeof(ContactCapture).GetMethod(nameof(ContactCapture.Receive)).MakeGenericMethod(GameType("Impact")));
            evt.AddEventHandler(sim, handler);
            object beforeA = null, beforeB = null;
            try
            {
                for (int i = 0; i < 240 && !capture.Hit; i++)
                {
                    beforeA = Get(sim, "A"); beforeB = Get(sim, "B");
                    step.Invoke(sim, new object[] { Tick });
                }
                Assert.That(capture.Hit, Is.True, "Expected actual head-on contact.");
                var afterA = Get(sim, "A"); var afterB = Get(sim, "B");
                float aLoss = Rpm(beforeA) - Rpm(afterA), bLoss = Rpm(beforeB) - Rpm(afterB);
                Vector2 start = Position(afterB);
                // Allow the real post-impact trajectory to run for 150 ms. The wide,
                // flat venue keeps wall rebounds outside this measurement window.
                for (int i = 0; i < 36; i++) step.Invoke(sim, new object[] { Tick });
                float distance = Vector2.Dot(Position(Get(sim, "B")) - start, Vector2.right);
                return new Sample { Distance = distance, AttackLoss = aLoss, VictimLoss = bLoss, Impulse = capture.Impulse };
            }
            finally { evt.RemoveEventHandler(sim, handler); }
        }

        [UnityTest]
        public IEnumerator AttackKnocksStaminaFartherThanReverseAndLosesLessRpmOnCleanHit()
        {
            yield return null;
            var attack = Run(true);
            var reverse = Run(false);
            TestContext.WriteLine($"MULTIBEY_IMPACT attackDisplacement={attack.Distance:F4} reverseDisplacement={reverse.Distance:F4} attackLoss={attack.AttackLoss:F1} victimLoss={attack.VictimLoss:F1} impulse={attack.Impulse:F6}");
            Assert.That(attack.Impulse, Is.GreaterThan(0f));
            Assert.That(reverse.Impulse, Is.GreaterThan(0f));
            Assert.That(attack.Distance, Is.GreaterThan(.07f), "Clean Attack impact should move the victim at least one diameter.");
            Assert.That(attack.Distance, Is.GreaterThan(reverse.Distance));
            Assert.That(attack.AttackLoss, Is.LessThan(attack.VictimLoss));
        }
    }
}
