// What is proven so far, feature by feature: with the demo, with the game's real data, and by a person.
// The page shows it (TestedPage.cs), and agents/status.md holds the same table: tools/check_agents.py fails when the two differ.
// Change a cell only with a proof. Real data needs a recorded flight; a person's word goes in the last column.
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// How far a feature is proven in one way: not at all, in part, or fully.
    enum Proof { No, Part, Yes }

    static class Tested
    {
        public sealed class Cell
        {
            public readonly Proof Proof;
            public readonly string Text;
            public Cell(Proof proof, string text) { Proof = proof; Text = text; }
        }

        public sealed class Row
        {
            public readonly string Feature;
            public readonly Cell Demo, RealData, Person;
            public Row(string feature, Cell demo, Cell realData, Cell person) { Feature = feature; Demo = demo; RealData = realData; Person = person; }
        }

        static Cell Yes() { return new Cell(Proof.Yes, T("Yes")); }
        static Cell NotYet() { return new Cell(Proof.No, T("Not yet")); }
        static Cell InGame() { return new Cell(Proof.Yes, T("In the game")); }
        static Cell WithDemo() { return new Cell(Proof.Part, T("With the demo")); }
        static Cell OnSpeakers() { return new Cell(Proof.Part, T("With the demo, on speakers")); }
        static Cell ThreeShips() { return new Cell(Proof.Part, T("On 3 ships")); }
        static Cell GearOnly() { return new Cell(Proof.Part, T("The landing gear only")); }
        static Cell NoCharge() { return new Cell(Proof.Part, T("All but the charge")); }
        static Cell RumbleOnly() { return new Cell(Proof.Part, T("Speed rumble only")); }
        static Cell QuantumOnly() { return new Cell(Proof.Part, T("The quantum light only")); }
        static Cell OldShakers() { return new Cell(Proof.Part, T("In the game, on real shakers, with the earlier settings")); }
        static Cell ChargeUnfelt() { return new Cell(Proof.Part, T("On speakers. Not felt in the game")); }
        static Cell InPreview() { return new Cell(Proof.Part, T("With the demo, in SimHub's preview")); }
        static Cell LightsReplay() { return new Cell(Proof.Part, T("With the demo and a recorded flight")); }
        static Cell InSimHub() { return new Cell(Proof.Yes, T("In SimHub")); }
        static Cell NotSent() { return new Cell(Proof.No, T("Not sent by the game yet")); }

        public static Row[] Rows()
        {
            return new[]
            {
                new Row(T("HUD: normal flight, with speed, G-force and boost"), Yes(), Yes(), InGame()),
                new Row(T("HUD: the drawing and colour of your ship"), Yes(), ThreeShips(), NotYet()),
                new Row(T("HUD: landing"), Yes(), GearOnly(), InGame()),
                new Row(T("HUD: quantum jump"), Yes(), NoCharge(), InGame()),
                new Row(T("HUD: combat, with hits and missile warnings"), Yes(), NotYet(), WithDemo()),
                new Row(T("HUD: on foot"), Yes(), NotYet(), InGame()),
                new Row(T("HUD: spacewalk (EVA)"), Yes(), NotYet(), InGame()),
                new Row(T("HUD: low air warning"), Yes(), NotYet(), NotYet()),
                new Row(T("HUD: blackout and redout warnings"), Yes(), NotYet(), NotYet()),
                new Row(T("HUD: the contract you track"), Yes(), NotYet(), NotYet()),
                new Row(T("HUD on a tablet or a phone"), NotYet(), NotYet(), NotYet()),
                new Row(T("Ambient lights: all six effects"), Yes(), QuantumOnly(), LightsReplay()),
                new Row(T("Light strip: the G-force gauge"), Yes(), Yes(), InPreview()),
                new Row(T("Light matrix: all six warnings"), Yes(), NotYet(), InPreview()),
                new Row(T("Bass shakers: G-load and Boost push"), Yes(), Yes(), OldShakers()),
                new Row(T("Bass shakers: Landing gear, Quantum launch, Quantum arrival"), Yes(), Yes(), OldShakers()),
                new Row(T("Bass shakers: Quantum charging"), Yes(), NotYet(), ChargeUnfelt()),
                new Row(T("Bass shakers: the ten other effects"), Yes(), RumbleOnly(), OnSpeakers()),
                new Row(T("Bass shakers: Gunfire, Stick shaker, Manoeuvre resistance"), Yes(), NotSent(), OnSpeakers()),
                new Row(T("Bass shakers: the test of your lowest pitch"), NotYet(), NotYet(), NotYet()),
                new Row(T("Motor shakers: all three effects"), Yes(), NoCharge(), NotYet()),
                new Row(T("Replay of a recorded flight"), Yes(), Yes(), InSimHub()),
                new Row(T("Live status: what is wrong, and what to do"), Yes(), NotYet(), NotYet()),
            };
        }
    }
}
