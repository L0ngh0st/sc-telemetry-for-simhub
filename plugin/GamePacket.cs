// One packet in SimHub's own "external game" format: how SimHub learns that a game is running.
// StarCitizen.simdef describes the game to SimHub, and the packet must match it.
// No SimHub, no socket: tested in plugin.Tests.
using System.IO;

namespace StarCitizenTelemetry
{
    static class GamePacket
    {
        // The game in StarCitizen.simdef.
        public const string GameId = "5c7e1e5a-9d3b-4f2a-8c61-3a7d2b5e9f10";
        public const string GameTitle = "Star Citizen (SC Telemetry, unofficial)";
        public const int Port = 61711;

        // SimHub computes these from the definition and refuses packets that do not carry them.
        // After any change to StarCitizen.simdef, read them again with tools/simdef_signatures.ps1.
        public const uint GameSignature = 0x876C0FCC;
        public const uint TelemetrySignature = 0xF2525435;
        public const int Length = 59;

        /// emitter: any number that stays the same for one sender. session: a new number each time the data starts.
        /// counter: 1, 2, 3... for each packet. seconds: time since the session started.
        /// running: false in the last packet, to say that the game stopped.
        public static byte[] Build(ulong emitter, ulong session, ulong counter, double seconds, bool running, double speedKmh)
        {
            var packet = new MemoryStream(Length);
            // BinaryWriter writes little-endian, without gaps: what SimHub reads.
            using (var w = new BinaryWriter(packet))
            {
                w.Write(GameSignature);
                w.Write(TelemetrySignature);
                w.Write((ushort)1);     // layout version, major
                w.Write((ushort)0);     // layout version, minor
                w.Write(emitter);
                w.Write((byte)0);       // packet id
                w.Write(counter);
                w.Write((byte)(running ? 1 : 0));
                w.Write((byte)0);       // not paused
                w.Write(session);
                w.Write((byte)0);       // not a replay
                w.Write((byte)1);       // the player is in control
                w.Write((byte)0);       // no AI in control
                w.Write((byte)0);       // not a spectator
                w.Write(seconds);
                w.Write((uint)0);       // physics jumps: none
                // The fields of StarCitizen.simdef, in its order.
                w.Write((float)speedKmh);
            }
            return packet.ToArray();
        }
    }
}
