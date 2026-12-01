#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;

namespace BeybladeCombat.Tests
{
    public sealed class OnlineRoomCodeTests
    {
        static Type Api => Type.GetType("BeybladeCombat.OnlineRoomCode, Assembly-CSharp", true);
        static bool Parse(string code, out string region, out string room)
        {
            object[] args = { code, null, null };
            bool result = (bool)Api.GetMethod("TryParse").Invoke(null, args);
            region = (string)args[1];
            room = (string)args[2];
            return result;
        }

        static bool Format(string region, string room, out string code)
        {
            object[] args = { region, room, null };
            bool result = (bool)Api.GetMethod("TryFormat").Invoke(null, args);
            code = (string)args[2];
            return result;
        }

        [Test]
        public void QualifiedAndLegacyCodesPreserveRoomCase()
        {
            Assert.That(Parse("IN@Room_Ab-42", out var region, out var room), Is.True);
            Assert.That(region, Is.EqualTo("in"));
            Assert.That(room, Is.EqualTo("Room_Ab-42"));
            Assert.That(Format("IN", room, out var share), Is.True);
            Assert.That(share, Is.EqualTo("in@Room_Ab-42"));
            Assert.That(Parse(share, out region, out room), Is.True);
            Assert.That(region, Is.EqualTo("in"));
            Assert.That(room, Is.EqualTo("Room_Ab-42"));
            Assert.That(Parse(" Room_Ab-42\r\n", out region, out room), Is.True);
            Assert.That(region, Is.Empty);
            Assert.That(room, Is.EqualTo("Room_Ab-42"));
        }

        [Test]
        public void InvalidAndNonAsciiCodesFailClosed()
        {
            foreach (var invalid in new[] { null, "", "@room", "in@", "in@@room", "in@a@b",
                "in@room name", "in @room", "in@ room", "in/cluster@room", "in-@room",
                "1n@room", "ín@room", "in@røom", "in@room１", "in@room\u00a0",
                "in@room!", "in@room\tname", "in@room\0", "a/b", "in@a/b" })
            {
                Assert.That(Parse(invalid, out var region, out var room), Is.False, invalid);
                Assert.That(region, Is.Empty);
                Assert.That(room, Is.Empty);
            }
            Assert.That(Format("in/cluster", "room", out _), Is.False);
            Assert.That(Format("in", "a@b", out _), Is.False);
            var input = Api.GetMethod("IsInputCharacter");
            Assert.That(input.Invoke(null, new object[] { '@' }), Is.True);
            Assert.That(input.Invoke(null, new object[] { 'é' }), Is.False);
        }

        [Test]
        public void LengthLimitsApplyToEachComponent()
        {
            string region = new string('a', 15), room = new string('B', 40);
            Assert.That((int)Api.GetField("MaxLength").GetRawConstantValue(), Is.EqualTo(56));
            Assert.That(Format(region, room, out var code), Is.True);
            Assert.That(code.Length, Is.EqualTo(56));
            Assert.That(Parse(code, out var parsedRegion, out var parsedRoom), Is.True);
            Assert.That(parsedRegion, Is.EqualTo(region));
            Assert.That(parsedRoom, Is.EqualTo(room));
            Assert.That(Parse(region + "a@r", out _, out _), Is.False);
            Assert.That(Parse("in@" + room + "B", out _, out _), Is.False);
            Assert.That(Parse(room + "B", out _, out _), Is.False);
            Assert.That(Parse(room, out _, out _), Is.True);
        }
    }
}
#endif
