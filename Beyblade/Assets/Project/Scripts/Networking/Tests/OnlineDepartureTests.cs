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
                foreach (string name in new[] { "_launchA", "_launchB", "_pendingLaunchA", "_pendingLaunchB" })
                    Field(name).SetValue(state, launch);
                foreach (string name in new[] { "_pendingLoadoutA", "_pendingLoadoutB" })
                    Field(name).SetValue(state, loadout);
                Field("_pendingReadyA").SetValue(state, true);
                Field("_pendingReadyB").SetValue(state, false);
                Field("_pendingStadium").SetValue(state, 2);
                Field("_pendingRematchA").SetValue(state, true);
                Field("_pendingRematchB").SetValue(state, true);
                type.GetMethod("ClearRoundRequests", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(state, null);
                var neutral = Activator.CreateInstance(Api("LaunchSignature"));
                Assert.That(Field("_launchA").GetValue(state), Is.EqualTo(neutral));
                Assert.That(Field("_launchB").GetValue(state), Is.EqualTo(neutral));
                foreach (string name in new[] { "_pendingLaunchA", "_pendingLaunchB", "_pendingLoadoutA",
                    "_pendingLoadoutB", "_pendingReadyA", "_pendingReadyB", "_pendingStadium" })
                    Assert.That(Field(name).GetValue(state), Is.Null, name);
                Assert.That(Field("_pendingRematchA").GetValue(state), Is.False);
                Assert.That(Field("_pendingRematchB").GetValue(state), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
#endif
