// The packet that tells SimHub the game is running, and the definition it must match.
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class GamePacketTests
    {
        static JObject Definition()
        {
            using (var text = new StreamReader(typeof(GamePacketTests).Assembly.GetManifestResourceStream("StarCitizen.simdef")))
                return JObject.Parse(text.ReadToEnd());
        }

        [Fact]
        public void Every_value_is_where_SimHub_reads_it()
        {
            byte[] p = GamePacket.Build(11, 22, 33, 4.5, true, 360);
            Assert.Equal(GamePacket.Length, p.Length);
            Assert.Equal(GamePacket.GameSignature, BitConverter.ToUInt32(p, 0));
            Assert.Equal(GamePacket.TelemetrySignature, BitConverter.ToUInt32(p, 4));
            Assert.Equal(11UL, BitConverter.ToUInt64(p, 12));
            Assert.Equal(33UL, BitConverter.ToUInt64(p, 21));
            Assert.Equal(1, p[29]);      // running
            Assert.Equal(0, p[30]);      // not paused
            Assert.Equal(22UL, BitConverter.ToUInt64(p, 31));
            Assert.Equal(1, p[40]);      // the player is in control
            Assert.Equal(4.5, BitConverter.ToDouble(p, 43));
            Assert.Equal(360f, BitConverter.ToSingle(p, 55));
        }

        [Fact]
        public void The_last_packet_says_the_game_stopped()
        {
            byte[] p = GamePacket.Build(11, 22, 34, 5.0, false, 0);
            Assert.Equal(GamePacket.Length, p.Length);
            Assert.Equal(0, p[29]);
        }

        [Fact]
        public void The_definition_is_the_one_the_packet_was_made_for()
        {
            JObject d = Definition();
            Assert.Equal(GamePacket.GameId, (string)d["UniqueId"]);
            Assert.Equal(GamePacket.GameTitle, (string)d["Name"]);
            Assert.Equal(GamePacket.Port, (int)d["DefaultUDPPort"]);
            Assert.Equal(1, (int)d["TelemetryDefinition"]["LayoutMajorVersion"]);
            Assert.Equal(0, (int)d["TelemetryDefinition"]["LayoutMinorVersion"]);
            // Other fields need other signatures: run tools/simdef_signatures.ps1, then change GamePacket and this line.
            Assert.Equal(new[] { "SpeedKmh" }, d["TelemetryDefinition"]["Fields"].Select(f => (string)f["FieldType"]));
        }
    }
}
