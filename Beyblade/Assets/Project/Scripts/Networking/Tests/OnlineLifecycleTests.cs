#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class OnlineLifecycleTests
    {
        static Type Api(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static object FieldObject(string type, params (string field, object value)[] fields)
        {
            object instance = Activator.CreateInstance(Api(type));
            foreach (var field in fields) instance.GetType().GetField(field.field).SetValue(instance, field.value);
            return instance;
        }
        static object Direction(string value) => Enum.Parse(Api("SpinDirection"), value);
        static object Top(string direction) => FieldObject("TopSpec",
            ("Mass", .04f), ("Radius", .035f), ("CenterOfMass", .012f),
            ("Grip", 1f), ("Attack", 1f), ("Defense", 1f), ("Stamina", 1f),
            ("Balance", 1f), ("BurstResistance", 1f), ("Direction", Direction(direction)));
        static object Launch(string direction) => FieldObject("LaunchSignature",
            ("Rpm", 1150f), ("Angle", 5f), ("Aim", 0f), ("Quality", .8333333f),
            ("Direction", Direction(direction)));
        static object Battle(bool finish)
        {
            var stadium = FieldObject("StadiumSpec", ("Radius", .48f), ("WallHeight", .055f),
                ("Friction", 1f), ("Banking", 9f), ("Restitution", .62f), ("EscapeSpeed", 2.1f));
            var match = Activator.CreateInstance(Api("BattleMatch"),
                new object[] { Top("Right"), Top("Left"), stadium, Launch("Right"), Launch("Left"), .05f });
            if (finish) match.GetType().GetMethod("Step").Invoke(match, new object[] { .1f });
            Assert.That((bool)match.GetType().GetProperty("Finished").GetValue(match), Is.EqualTo(finish));
            return match;
        }
        static object Completion(object match, int round, int blade = 1) =>
            Activator.CreateInstance(Api("OnlineCompletedMatch"),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { match, round, blade, 2, 3, Direction("Right"), 4, 5, 6, Direction("Left"), 7 }, null);
        static void SetPrivate(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        static T Get<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        static void Retain(Component session, object record) => session.GetType()
            .GetMethod("RetainCompletedHostMatch", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(session, new[] { record });
        static bool Consume(Component session, out object completed)
        {
            object[] args = { null };
            bool result = (bool)session.GetType().GetMethod("TryConsumeCompletedHostMatch").Invoke(session, args);
            completed = args[0]; return result;
        }
        static Task Leave(Component session) => (Task)session.GetType().GetMethod("LeaveAsync").Invoke(session, null);

        [Test]
        public void UnfinishedMatchCannotBecomeCompletion()
        {
            var error = Assert.Throws<TargetInvocationException>(() => Completion(Battle(false), 1));
            Assert.That(error.InnerException, Is.TypeOf<ArgumentException>());
        }

        [Test]
        public async Task HostCompletionSurvivesLeaveWithOriginalMetadataAndIsConsumedOnce()
        {
            var go = new GameObject("Lifecycle tests");
            try
            {
                var session = go.AddComponent(Api("OnlineSession"));
                // Exercise the actual session-owned handoff, not a simulated Fusion connection.
                SetPrivate(session, "_admitted", true);
                var match = Battle(true);
                var completion = Completion(match, 9, 11);
                Retain(session, completion);
                Retain(session, completion);
                Assert.That(Get<int>(session, "PendingCompletedHostMatches"), Is.EqualTo(1));
                await Leave(session);
                Assert.That(Get<bool>(session, "IsConnected"), Is.False);
                Assert.That(Consume(session, out var record), Is.True);
                Assert.That(record, Is.SameAs(completion));
                Assert.That(Get<object>(record, "Match"), Is.SameAs(match));
                Assert.That(Get<int>(record, "Round"), Is.EqualTo(9));
                Assert.That(Get<int>(record, "BladeA"), Is.EqualTo(11));
                Assert.That(Get<int>(record, "StadiumIndex"), Is.EqualTo(7));
                Assert.That(Get<object>(record, "DirectionB").ToString(), Is.EqualTo("Left"));
                Assert.That(Consume(session, out record), Is.False);
                Assert.That(record, Is.Null);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public async Task BufferIsBoundedFifoAndRejectsGuestOrigin()
        {
            var go = new GameObject("Lifecycle buffer tests");
            try
            {
                var session = go.AddComponent(Api("OnlineSession"));
                SetPrivate(session, "_admitted", true);
                SetPrivate(session, "_guest", true);
                Retain(session, Completion(Battle(true), 0));
                Assert.That(Get<int>(session, "PendingCompletedHostMatches"), Is.Zero);
                SetPrivate(session, "_guest", false);
                // Six actual simulated completions, no network state fabricated in the matches.
                for (int round = 1; round <= 6; round++) Retain(session, Completion(Battle(true), round));
                Assert.That(Get<int>(session, "PendingCompletedHostMatches"), Is.EqualTo(4));
                Assert.That(Get<int>(session, "DroppedCompletedHostMatches"), Is.EqualTo(2));
                await Leave(session);
                for (int round = 3; round <= 6; round++)
                {
                    Assert.That(Consume(session, out var record), Is.True);
                    Assert.That(Get<int>(record, "Round"), Is.EqualTo(round));
                }
                Assert.That(Consume(session, out _), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public async Task ConcurrentLeaveCallsAwaitSameCleanupAndRejectNewStart()
        {
            var go = new GameObject("Lifecycle cancellation tests");
            var pendingStart = new TaskCompletionSource<bool>();
            using var cancellation = new CancellationTokenSource();
            try
            {
                var session = go.AddComponent(Api("OnlineSession"));
                SetPrivate(session, "_startTask", pendingStart.Task);
                SetPrivate(session, "_startCancellation", cancellation);
                var first = Leave(session);
                var second = Leave(session);
                Assert.That(second, Is.SameAs(first));
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(cancellation.IsCancellationRequested, Is.True);
                Assert.That(Get<bool>(session, "IsLeaving"), Is.True);
                var join = (Task<bool>)session.GetType().GetMethod("JoinAsync").Invoke(session, new object[] { "in@room" });
                Assert.That(await join, Is.False);
                pendingStart.SetResult(false);
                await first;
                await second;
                SetPrivate(session, "_startCancellation", null);
                Assert.That(Get<bool>(session, "IsLeaving"), Is.False);
                Assert.That(Get<string>(session, "Status"), Is.EqualTo("Offline"));
            }
            finally
            {
                pendingStart.TrySetResult(false);
                Object.DestroyImmediate(go);
            }
        }
    }
}
#endif
