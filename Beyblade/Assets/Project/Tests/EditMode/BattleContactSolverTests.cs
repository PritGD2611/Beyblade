using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class BattleContactSolverTests
    {
        private const float Tick = 1f / 240f;

        static object Spec(string kind, float mass = .04f)
        {
            float attack = 1f, defense = 1f, stamina = 1f, grip = 1f;
            switch (kind)
            {
                case "Attack": attack = 1.4f; grip = 1.25f; stamina = .8f; break;
                case "Defense": defense = 1.45f; break;
                case "Stamina": attack = .8f; stamina = 1.5f; grip = .65f; break;
            }
            return GameApi.Make("TopSpec", ("Mass", mass), ("Radius", .035f),
                ("CenterOfMass", .017f), ("Attack", attack), ("Defense", defense),
                ("Stamina", stamina), ("Grip", grip), ("Balance", 1f),
                ("BurstResistance", 2.5f), ("Direction", GameApi.Enum("SpinDirection", "Right")));
        }

        static object State(Vector2 velocity, float rpm)
            => GameApi.Make("TopState", ("Velocity", velocity), ("Rpm", rpm),
                ("Stability", 1f), ("Grounded", true));

        static float F(object item, string field) => GameApi.Get<float>(item, field);
        static Vector2 V(object item) => GameApi.Get<Vector2>(item, "Velocity");
        static object Tuning => GameApi.Type("BattleTuning").GetProperty("Current").GetValue(null);
        static (object a, object b, object hit) Resolve(object a, object b, object sa, object sb)
        {
            var args = new[] { a, b, sa, sb, (object)Vector2.right, Tuning };
            var hit = GameApi.Type("BattleContactSolver").GetMethod("Resolve").Invoke(null, args);
            return (args[0], args[1], hit);
        }

        [Test]
        public void CleanAttackDestabilizesVictimMoreThanReverseWithoutCreatingMomentum()
        {
            var attack = Resolve(State(new Vector2(2.4f, 0f), 7000f), State(new Vector2(-.2f, 0f), 7000f),
                Spec("Attack"), Spec("Stamina"));
            var reverse = Resolve(State(new Vector2(2.4f, 0f), 7000f), State(new Vector2(-.2f, 0f), 7000f),
                Spec("Stamina"), Spec("Attack"));
            Assert.That(GameApi.Get<int>(attack.hit, "Attacker"), Is.EqualTo(0));
            Assert.That(F(attack.hit, "RpmLossA"), Is.LessThan(F(attack.hit, "RpmLossB")));
            Assert.That(F(attack.a, "HitMomentum"), Is.Zero);
            Assert.That(F(attack.b, "StaggerSeconds"), Is.GreaterThan(0f));
            Assert.That(F(attack.b, "Stability"), Is.LessThan(F(attack.a, "Stability")));
            Assert.That(V(attack.b).x, Is.GreaterThan(V(reverse.b).x));
            Assert.That(F(attack.hit, "NormalImpulse"), Is.GreaterThan(F(reverse.hit, "NormalImpulse")));
        }

        [Test]
        public void FullChargeIsConsumedByCriticalAttack()
        {
            var sa=Spec("Attack");var sb=Spec("Balance");
            var normal=Resolve(State(Vector2.right*2f,7000f),State(Vector2.zero,7000f),sa,sb);
            object charged=State(Vector2.right*2f,7000f);
            charged.GetType().GetField("HitMomentum").SetValue(charged,1f);
            var critical=Resolve(charged,State(Vector2.zero,7000f),sa,sb);
            Assert.That(GameApi.Get<bool>(critical.hit,"Critical"),Is.True);
            Assert.That(F(critical.a,"HitMomentum"),Is.Zero);
            Assert.That(F(critical.hit,"NormalImpulse"),Is.GreaterThan(F(normal.hit,"NormalImpulse")));
            Assert.That(F(critical.b,"Stability"),Is.LessThan(F(normal.b,"Stability")));
        }

        [Test]
        public void ArchetypeMovementCostsKeepPhysicalWorkFloor()
        {
            var math=GameApi.Type("CombatBalanceMath");
            var config=GameApi.Type("CombatBalanceConfig").GetProperty("Current").GetValue(null);
            var mult=math.GetMethod("MovementMultiplier");
            float M(string type)=>(float)mult.Invoke(null,new[]{Spec(type),config});
            Assert.That(M("Attack"),Is.InRange(.5f,.7f));
            Assert.That(M("Balance"),Is.EqualTo(1f).Within(.001f));
            Assert.That(M("Stamina"),Is.InRange(1.1f,1.2f));
            Assert.That(M("Defense"),Is.InRange(1.3f,1.5f));
            float paid=(float)math.GetMethod("SteeringCost").Invoke(null,new[]{(object)1f,0f,1f,Spec("Attack"),config});
            Assert.That(paid,Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void CurvedTravelBuildsChargeAndIdleTravelDecaysIt()
        {
            var advance=GameApi.Type("CombatBalanceMath").GetMethod("AdvanceMomentum");
            var config=GameApi.Type("CombatBalanceConfig").GetProperty("Current").GetValue(null);
            var spec=Spec("Attack");
            object state=State(Vector2.up,7000f);
            var args=new[]{state,spec,(object)Vector2.right,1f,config};
            advance.Invoke(null,args);
            float gained=F(args[0],"HitMomentum");
            Assert.That(gained,Is.GreaterThan(0f));
            args[0].GetType().GetField("Velocity").SetValue(args[0],Vector2.zero);
            args[2]=Vector2.up;
            advance.Invoke(null,args);
            Assert.That(F(args[0],"HitMomentum"),Is.LessThan(gained));
        }

        [Test]
        public void DefenseAbsorbsKnockbackAndReflectsSomeShock()
        {
            var defense = Resolve(State(new Vector2(2f, 0f), 7000f), State(Vector2.zero, 7000f),
                Spec("Attack"), Spec("Defense"));
            var stamina = Resolve(State(new Vector2(2f, 0f), 7000f), State(Vector2.zero, 7000f),
                Spec("Attack"), Spec("Stamina"));
            Assert.That(V(defense.b).x, Is.LessThan(V(stamina.b).x));
            Assert.That(F(defense.b, "Stability"), Is.GreaterThan(F(stamina.b, "Stability")));
            Assert.That(F(defense.b, "BurstStress"), Is.LessThan(F(stamina.b, "BurstStress")));
            Assert.That(F(defense.a, "Stability"), Is.LessThan(F(stamina.a, "Stability")));
        }

        [Test]
        public void SpeedSpinAndAngleScaleNormalImpact()
        {
            var sa = Spec("Attack"); var sb = Spec("Balance");
            var slow = Resolve(State(Vector2.right, 7000f), State(Vector2.zero, 7000f), sa, sb);
            var fast = Resolve(State(Vector2.right * 2f, 7000f), State(Vector2.zero, 7000f), sa, sb);
            var glancing = Resolve(State(new Vector2(2f, 5f), 7000f), State(Vector2.zero, 7000f), sa, sb);
            var lowSpin = Resolve(State(Vector2.right * 2f, 1500f), State(Vector2.zero, 1500f), sa, sb);
            Assert.That(F(fast.hit, "NormalImpulse"), Is.GreaterThan(F(slow.hit, "NormalImpulse")));
            Assert.That(F(fast.hit, "NormalImpulse"), Is.GreaterThan(F(glancing.hit, "NormalImpulse")));
            Assert.That(F(fast.hit, "NormalImpulse"), Is.GreaterThan(F(lowSpin.hit, "NormalImpulse")));
            Assert.That(GameApi.Get<int>(glancing.hit, "Attacker"), Is.EqualTo(-1));
        }

        static float Energy(object state, object spec)
        {
            float mass = F(spec, "Mass"), radius = F(spec, "Radius");
            float omega = F(state, "Rpm") * Mathf.PI / 30f;
            return .5f * mass * V(state).sqrMagnitude + .5f * .55f * mass * radius * radius * omega * omega;
        }

        [Test]
        public void SpinFundedReboundConservesPlanarMomentumAndCannotCreateEnergy()
        {
            var sa = Spec("Attack", .035f); var sb = Spec("Balance", .065f);
            var a = State(new Vector2(2.5f, .4f), 7000f);
            var b = State(new Vector2(-.35f, -.6f), 6500f);
            float beforeEnergy = Energy(a, sa) + Energy(b, sb);
            Vector2 beforeMomentum = V(a) * F(sa, "Mass") + V(b) * F(sb, "Mass");
            var hit = Resolve(a, b, sa, sb);
            Vector2 afterMomentum = V(hit.a) * F(sa, "Mass") + V(hit.b) * F(sb, "Mass");
            Assert.That(Vector2.Distance(beforeMomentum, afterMomentum), Is.LessThan(.000001f));
            Assert.That(Energy(hit.a, sa) + Energy(hit.b, sb), Is.LessThanOrEqualTo(beforeEnergy + .00001f));
        }

        sealed class ContactCount
        {
            public int Count;
            public void Receive<T>(T impact)
            {
                if (GameApi.Get<int>(impact, "B") >= 0) Count++;
            }
        }

        // Force the same pair to approach every tick to isolate cooldown from
        // the incidental trajectories of a live match; spin/stress remain real.
        static void Approach(Array states)
        {
            for (int i = 0; i < 2; i++)
            {
                object s = states.GetValue(i);
                var t = s.GetType();
                t.GetField("Position").SetValue(s, Vector2.right * (i == 0 ? -.034f : .034f));
                t.GetField("Velocity").SetValue(s, Vector2.right * (i == 0 ? 1.3f : -.1f));
                t.GetField("Height").SetValue(s, 0f);
                t.GetField("VerticalVelocity").SetValue(s, 0f);
                t.GetField("Grounded").SetValue(s, true);
                states.SetValue(s, i);
            }
        }

        [Test]
        public void PairCooldownPreventsRepeatedDamageAndAllowsNextHit()
        {
            object sim = GameApi.New("BattleSimulation", Spec("Attack"), Spec("Stamina"),
                GameApi.Stadium(), GameApi.Launch(7000f, 0f), GameApi.Launch(7000f, 0f));
            var states = (Array)sim.GetType().GetField("states", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sim);
            var evt = sim.GetType().GetEvent("Collided");
            var count = new ContactCount();
            var handler = Delegate.CreateDelegate(evt.EventHandlerType, count,
                typeof(ContactCount).GetMethod(nameof(ContactCount.Receive)).MakeGenericMethod(GameApi.Type("Impact")));
            evt.AddEventHandler(sim, handler);
            try
            {
                Approach(states);
                GameApi.Step(sim, Tick);
                Assert.That(count.Count, Is.EqualTo(1));
                float stress = F(GameApi.Get(sim, "B"), "BurstStress");
                Assert.That(stress, Is.GreaterThan(0f));
                int interval = Mathf.CeilToInt(F(Tuning, "ContactCooldownSeconds") / Tick);
                for (int i = 1; i < interval; i++)
                {
                    Approach(states);
                    GameApi.Step(sim, Tick);
                    Assert.That(count.Count, Is.EqualTo(1));
                    Assert.That(F(GameApi.Get(sim, "B"), "BurstStress"), Is.LessThanOrEqualTo(stress));
                }
                Approach(states);
                GameApi.Step(sim, Tick);
                Assert.That(count.Count, Is.EqualTo(2));
            }
            finally { evt.RemoveEventHandler(sim, handler); }
        }
    }
}
