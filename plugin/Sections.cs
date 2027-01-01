// The sections of the tutorial that the pages link to, by their anchor in docs/TUTORIAL.md. A test checks that each exists.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
namespace StarCitizenTelemetry
{
    static class Sections
    {
        public const string Connect = "connect-the-game", Update = "update";
        public const string Hud = "hud-on-a-screen", Lights = "ambient-lights", StripAndMatrix = "light-strip-and-matrix";
        public const string Shakers = "bass-shakers", SilentShakers = "silent-shakers", Motors = "motor-shakers";
        public const string Record = "record-and-replay", OwnEffect = "make-an-effect-your-own", OwnDashboard = "your-own-dashboard";
        public const string Troubleshooting = "troubleshooting";
    }
}
