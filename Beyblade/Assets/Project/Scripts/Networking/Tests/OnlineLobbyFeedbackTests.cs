#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class OnlineLobbyFeedbackTests
    {
        static Type Api(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);
        static object Phase(string value) => Enum.Parse(Api("OnlineMatchPhase"), value);
        static object NewFeedback() => Activator.CreateInstance(Api("OnlineLobbyFeedback"), true);
        static string Observe(object feedback, string phase, int round, int revision, bool present = true) =>
            (string)feedback.GetType().GetMethod("Observe").Invoke(feedback,
                new object[] { Phase(phase), round, revision, present });
        const string Timeout = "Launch timed out. Ready up again for a fresh round.";

        [Test]
        public void ObservedTimeoutNoticePersistsUntilNextPhase()
        {
            var feedback = NewFeedback();
            Assert.That(Observe(feedback, "Ready", 2, 3), Is.Empty);
            Assert.That(Observe(feedback, "Launching", 2, 3), Is.Empty);
            Assert.That(Observe(feedback, "Ready", 3, 3), Is.EqualTo(Timeout));
            Assert.That(Observe(feedback, "Ready", 3, 3), Is.EqualTo(Timeout));
            Assert.That(Observe(feedback, "Ready", 3, 4), Is.EqualTo(Timeout));
            Assert.That(Observe(feedback, "Launching", 3, 4), Is.Empty);
        }

        [Test]
        public void ReplacementOrSkippedSnapshotsDoNotInventTimeout()
        {
            var feedback = NewFeedback();
            Observe(feedback, "Launching", 2, 3);
            Assert.That(Observe(feedback, "Ready", 3, 4), Is.Empty);
            Observe(feedback, "Launching", 3, 4);
            Assert.That(Observe(feedback, "Ready", 5, 4), Is.Empty);
            Observe(feedback, "Launching", 5, 4);
            Assert.That(Observe(feedback, "Disconnected", 5, 4, false), Is.Empty);
            Assert.That(Observe(feedback, "Ready", 6, 5), Is.Empty);
            Assert.That(Observe(NewFeedback(), "Ready", 6, 5), Is.Empty);
        }

        [Test]
        public void HostExplicitTimeoutIsVisibleWithoutPreviousRender()
        {
            var feedback = NewFeedback();
            feedback.GetType().GetMethod("RecordTimeout").Invoke(feedback, new object[] { 7, 9 });
            Assert.That(Observe(feedback, "Ready", 7, 9), Is.EqualTo(Timeout));
            Assert.That(Observe(feedback, "WaitingForPlayers", 8, 9, false), Is.Empty);
        }

        [Test]
        public void ReadinessRejectsStaleRevisionsAndUnconfirmedSelections()
        {
            var method = Api("OnlineLobbyRules").GetMethod("CanQueueReady");
            bool Ready(bool ready, int loadout, int arena, bool pendingPart = false, bool pendingArena = false) =>
                (bool)method.Invoke(null, new object[] { ready, loadout, arena, 4, 7, pendingPart, pendingArena });
            Assert.That(Ready(true, 4, 7), Is.True);
            Assert.That(Ready(true, 3, 7), Is.False);
            Assert.That(Ready(true, 4, 6), Is.False);
            Assert.That(Ready(false, 3, 7), Is.False);
            Assert.That(Ready(false, 4, 6), Is.False);
            Assert.That(Ready(true, 4, 7, pendingPart: true), Is.False);
            Assert.That(Ready(true, 4, 7, pendingArena: true), Is.False);
            Assert.That(Ready(false, 4, 7, pendingPart: true), Is.True);
        }

        [Test]
        public void OneShotRequestsRejectPendingOrAlreadyAcceptedSubmission()
        {
            var method = Api("OnlineLobbyRules").GetMethod("CanQueueOnce");
            bool Can(bool accepted, bool pending) => (bool)method.Invoke(null, new object[] { accepted, pending });
            Assert.That(Can(false, false), Is.True);
            Assert.That(Can(false, true), Is.False);
            Assert.That(Can(true, false), Is.False);
            Assert.That(Can(true, true), Is.False);
        }

        [Test]
        public async Task MissingPreviousRegionFailsClosedAndKeepsRetryContext()
        {
            var go = new GameObject("Offline rejoin validation");
            try
            {
                var session = go.AddComponent(Api("OnlineSession"));
                var type = session.GetType();
                type.GetProperty("LastRoomName").GetSetMethod(true).Invoke(session, new object[] { "PreviousRoom" });
                type.GetField("_lastRegion", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, "");
                Assert.That((bool)type.GetProperty("CanReconnect").GetValue(session), Is.True);
                Assert.That(await (Task<bool>)type.GetMethod("ReconnectAsync").Invoke(session, null), Is.False);
                Assert.That((string)type.GetProperty("Status").GetValue(session),
                    Does.Contain("Previous room region is unavailable").And.Contain("You can retry rejoining or choose another room."));
                Assert.That((string)type.GetProperty("LastRoomName").GetValue(session), Is.EqualTo("PreviousRoom"));
                Assert.That((bool)type.GetProperty("CanReconnect").GetValue(session), Is.True);
                Assert.That((bool)type.GetProperty("IsStarting").GetValue(session), Is.False);
                Assert.That(type.GetProperty("Runner").GetValue(session), Is.Null);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
#endif
