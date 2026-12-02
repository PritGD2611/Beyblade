#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class OnlineDepartureTests
    {
        static Type Api(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static object NewDispatch() => Activator.CreateInstance(Api("OnlineReadyDispatch"), true);
        static bool Dispatch(object gate, bool wanted, bool confirmed, float now,
            int round = 2, int loadout = 4, int arena = 7) =>
            (bool)gate.GetType().GetMethod("TryDispatch").Invoke(gate,
                new object[] { wanted, confirmed, round, loadout, arena, now });

        [Test]
        public void GuestReadinessSuppressesDuplicateAndConfirmedRequestsButAllowsRetry()
        {
            object gate = NewDispatch();
            Assert.That(Dispatch(gate, false, false, 0), Is.False);
            Assert.That(Dispatch(gate, true, false, 0), Is.True);
            Assert.That(Dispatch(gate, true, false, .01f), Is.False);
            Assert.That(Dispatch(gate, true, false, .74f), Is.False);
            Assert.That(Dispatch(gate, true, false, .75f), Is.True);
            Assert.That(Dispatch(gate, true, true, .8f), Is.False);
            Assert.That(Dispatch(gate, false, true, .81f), Is.True);
            Assert.That(Dispatch(gate, false, true, .82f), Is.False);
            Assert.That(Dispatch(gate, false, false, .83f), Is.False);
        }

        [Test]
        public void GuestReadinessAllowsOppositeIntentBeforeConfirmation()
        {
            var gate = NewDispatch();
            Assert.That(Dispatch(gate, true, false, 10), Is.True);
            Assert.That(Dispatch(gate, false, false, 10.01f), Is.True);
            Assert.That(Dispatch(gate, false, false, 10.02f), Is.False);
            // If the older ready confirmation arrives before unready, the newer
            // unready request is still bounded rather than resent every frame.
            // A new deliberate ready request may be sent after an observed unready.
            Assert.That(Dispatch(gate, true, false, 10.03f), Is.True);
        }

        [Test]
        public void GuestReadinessDoesNotCarrySuppressionIntoNewRoundOrRevision()
        {
            var gate = NewDispatch();
            Assert.That(Dispatch(gate, true, false, 0), Is.True);
            Assert.That(Dispatch(gate, true, false, .01f, round: 3), Is.True);
            Assert.That(Dispatch(gate, true, false, .02f, round: 3, loadout: 5), Is.True);
            Assert.That(Dispatch(gate, true, false, .03f, round: 3, loadout: 5, arena: 8), Is.True);
            Assert.That(Dispatch(gate, true, false, .04f, round: 3, loadout: 5, arena: 8), Is.False);
        }

        [Test]
        public void SharedRoundCleanupErasesCommittedLaunchesAndAllQueuedIntents()
        {
            var go = new GameObject("Unspawned network round cleanup test");
            try
            {
                // Only ordinary private C# intent fields are accessed; no networked
                // state is fabricated or read outside a spawned Fusion object.
                var state = go.AddComponent(Api("OnlineMatchState"));
                var type = state.GetType();
                FieldInfo Field(string name) => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                object launch = Activator.CreateInstance(Api("LaunchSignature"));
                launch.GetType().GetField("Rpm").SetValue(launch, 1150f);
                object direction = Enum.Parse(Api("SpinDirection"), "Right");
                object loadout = Activator.CreateInstance(Api("OnlineLoadout"), new object[] { 1, 2, 3, direction });
                Array Values(string name) => (Array)Field(name).GetValue(state);
                for (int i = 0; i < 8; i++)
                {
                    Values("_launches").SetValue(launch, i);
                    Values("_pendingLaunch").SetValue(launch, i);
                    Values("_pendingLoadout").SetValue(loadout, i);
                    Values("_pendingReady").SetValue(i % 2 == 0, i);
                    Values("_pendingRematch").SetValue(true, i);
                }
                Field("_pendingStadium").SetValue(state, 2);
                Field("_pendingStart").SetValue(state, true);
                type.GetMethod("ClearRoundRequests", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(state, null);
                var neutral = Activator.CreateInstance(Api("LaunchSignature"));
                for (int i = 0; i < 8; i++)
                {
                    Assert.That(Values("_launches").GetValue(i), Is.EqualTo(neutral));
                    foreach (string name in new[] { "_pendingLaunch", "_pendingLoadout", "_pendingReady" })
                        Assert.That(Values(name).GetValue(i), Is.Null, name);
                    Assert.That(Values("_pendingRematch").GetValue(i), Is.False);
                }
                Assert.That(Field("_pendingStadium").GetValue(state), Is.Null);
                Assert.That(Field("_pendingStart").GetValue(state), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(4, true)]
        [TestCase(8, true)]
        [TestCase(9, false)]
        public void RoomCapacityValidation(int capacity, bool expected)
        {
            Assert.That(Api("OnlineMatchState").GetMethod("ValidCapacity").Invoke(null, new object[] { capacity }),
                Is.EqualTo(expected));
        }
    }
}
#endif
