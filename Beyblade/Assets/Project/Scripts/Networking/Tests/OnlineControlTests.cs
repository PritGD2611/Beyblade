#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class OnlineControlTests
    {
        static Type Api(string name) => Type.GetType("BeybladeCombat." + name + ", Assembly-CSharp", true);

        static bool Quantize(Vector2 direction, out int x, out int y)
        {
            object[] args = { direction, 0, 0 };
            bool result = (bool)Api("OnlineControlRules").GetMethod("TryQuantize").Invoke(null, args);
            x = (int)args[1]; y = (int)args[2]; return result;
        }

        static bool Decode(int x, int y, out Vector2 direction)
        {
            object[] args = { x, y, Vector2.zero };
            bool result = (bool)Api("OnlineControlRules").GetMethod("TryDecode").Invoke(null, args);
            direction = (Vector2)args[2]; return result;
        }

        [Test]
        public void TacticalInputQuantizationIsFiniteBoundedAndPreservesNeutral()
        {
            Assert.That(Quantize(Vector2.zero, out int x, out int y), Is.True);
            Assert.That(x, Is.Zero); Assert.That(y, Is.Zero);
            Assert.That(Quantize(new Vector2(.5f, -.25f), out x, out y), Is.True);
            Assert.That(Decode(x, y, out var dir), Is.True);
            Assert.That(dir.x, Is.EqualTo(.5f).Within(.01f));
            Assert.That(dir.y, Is.EqualTo(-.25f).Within(.01f));
            Assert.That(Quantize(new Vector2(float.MaxValue, float.MaxValue), out x, out y), Is.True);
            Assert.That(Decode(x, y, out dir), Is.True);
            Assert.That(dir.magnitude, Is.LessThanOrEqualTo(1.000001f));
            Assert.That(dir.x, Is.EqualTo(dir.y).Within(.00001f));
            Assert.That(Quantize(new Vector2(float.NaN, 0), out _, out _), Is.False);
            Assert.That(Quantize(new Vector2(0, float.PositiveInfinity), out _, out _), Is.False);
            Assert.That(Decode(128, 0, out _), Is.False);
            Assert.That(Decode(0, int.MinValue, out _), Is.False);
            Assert.That(Decode(127, 127, out _), Is.False);
            Assert.That(Decode(127, 0, out dir), Is.True);
            Assert.That(dir, Is.EqualTo(Vector2.right));
        }

        [Test]
        public void MailboxRejectsDuplicateOldFutureAndMalformedIntentsAndExpires()
        {
            var type = Api("OnlineControlInbox");
            object inbox = Activator.CreateInstance(type, true);
            var queue = type.GetMethod("TryQueue");
            var sample = type.GetMethod("Sample");
            bool Send(int seq, int x, int y, int sent, int current) =>
                (bool)queue.Invoke(inbox, new object[] { seq, x, y, sent, current, 21 });
            Vector2 Read(int tick) => (Vector2)sample.Invoke(inbox, new object[] { tick, 21 });
            int Sequence() => (int)type.GetProperty("Sequence").GetValue(inbox);
            Assert.That(Read(100), Is.EqualTo(Vector2.zero));
            Assert.That(Send(0, 127, 0, 100, 100), Is.False);
            Assert.That(Send(1, 127, 0, 100, 100), Is.True);
            Assert.That(Send(1, -127, 0, 101, 101), Is.False);
            Assert.That(Send(2, 0, 127, 99, 101), Is.False);
            Assert.That(Send(2, 0, 127, 102, 101), Is.False);
            Assert.That(Send(2, 0, 127, 100, 122), Is.False);
            Assert.That(Send(2, 128, 0, 101, 101), Is.False);
            Assert.That(Sequence(), Is.EqualTo(1));
            Assert.That(Read(121), Is.EqualTo(Vector2.right));
            Assert.That(Read(122), Is.EqualTo(Vector2.zero));
            Assert.That(Send(3, 0, 127, 122, 122), Is.True);
            Assert.That(Read(123), Is.EqualTo(Vector2.up));
            Assert.That(Send(4, 0, 0, 123, 123), Is.True);
            Assert.That(Read(123), Is.EqualTo(Vector2.zero));
            type.GetMethod("Reset").Invoke(inbox, null);
            Assert.That(Sequence(), Is.Zero);
            Assert.That(Send(1, -127, 0, 124, 124), Is.True);
        }

        [Test]
        public void VerticalSnapshotRoundTripsAndInterpolatesContinuousState()
        {
            var topType = Api("TopState");
            var snapshotType = Api("NetworkTopSnapshot");
            object State(float height, float vertical, bool grounded, float support, float energy, float landing, int count)
            {
                object state = Activator.CreateInstance(topType);
                topType.GetField("Height").SetValue(state, height);
                topType.GetField("VerticalVelocity").SetValue(state, vertical);
                topType.GetField("Grounded").SetValue(state, grounded);
                topType.GetField("GyroSupport").SetValue(state, support);
                topType.GetField("ControlEnergySpent").SetValue(state, energy);
                topType.GetField("LandingImpulse").SetValue(state, landing);
                topType.GetField("LandingCount").SetValue(state, count);
                return state;
            }
            object from = State(.02f, -.5f, false, .8f, .1f, .2f, 1);
            object to = State(0f, 0f, true, .6f, .3f, .4f, 2);
            var pack = snapshotType.GetMethod("From");
            object packedA = pack.Invoke(null, new[] { from });
            object packedB = pack.Invoke(null, new[] { to });
            object restored = snapshotType.GetMethod("ToState").Invoke(packedB, null);
            foreach (string field in new[] { "Height", "VerticalVelocity", "Grounded", "GyroSupport",
                "ControlEnergySpent", "LandingImpulse", "LandingCount" })
                Assert.That(topType.GetField(field).GetValue(restored), Is.EqualTo(topType.GetField(field).GetValue(to)));
            object middle = snapshotType.GetMethod("Interpolate").Invoke(null, new[] { packedA, packedB, (object).5f });
            float F(string field) => (float)topType.GetField(field).GetValue(middle);
            Assert.That(F("Height"), Is.EqualTo(.01f).Within(.00001f));
            Assert.That(F("VerticalVelocity"), Is.EqualTo(-.25f).Within(.00001f));
            Assert.That(F("GyroSupport"), Is.EqualTo(.7f).Within(.00001f));
            Assert.That(F("ControlEnergySpent"), Is.EqualTo(.2f).Within(.00001f));
            Assert.That(F("LandingImpulse"), Is.EqualTo(.4f).Within(.00001f));
            Assert.That(topType.GetField("Grounded").GetValue(middle), Is.True);
            Assert.That(topType.GetField("LandingCount").GetValue(middle), Is.EqualTo(2));
        }
    }
}
#endif
