// What the two SimHub pages (TelemetryPage, TutorialPage) share: their colours and a safe way to open the browser.
using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    static class PageStyle
    {
        // The palette. A colour changed here changes on every page that uses it.

        /// Body text on the dark page.
        public static readonly Brush Soft = Solid(0xB8, 0xBE, 0xC6);
        /// Secondary text: captions, labels, notes.
        public static readonly Brush Muted = Solid(0x9A, 0xA0, 0xA8);
        /// The exact values a demo stage sends, under its card: quieter than Muted.
        public static readonly Brush Quiet = Solid(0x8E, 0x95, 0x9E);
        /// The background of a window of our own. SimHub paints its own behind the page.
        public static readonly Brush Page = Solid(0x1E, 0x1F, 0x22);
        /// The background of a card or panel.
        public static readonly Brush Panel = Solid(0x26, 0x28, 0x2C);
        /// Thin rules: the frame of a picture, the lines of a table.
        public static readonly Brush Line = Solid(0x44, 0x48, 0x4E);
        /// The teal accent, the brand teal of the HUD, the icon and the logo (Logo.cs): the selected tab, the main buttons,
        /// the meters and the running stage. Text on it is Ink, never white (TextOn).
        public static readonly Brush Accent = Solid(0x2E, 0xC4, 0xB6);
        /// Near-black text on the teal accent: 8.7 to 1. White on that teal reads at 2.2 to 1, below the 4.5 to 1 minimum.
        public static readonly Brush Ink = Solid(0x10, 0x12, 0x14);
        /// A darker teal, behind the selected section of the tutorial's menu.
        public static readonly Brush AccentDark = Solid(0x13, 0x6F, 0x69);
        /// A lighter teal, readable as text: links, list numbers and code in the tutorial.
        public static readonly Brush AccentLight = Solid(0x4F, 0xD3, 0xC7);
        /// A tab or button that is not selected.
        public static readonly Brush Idle = Solid(0x3A, 0x3D, 0x42);
        /// The demo's sample-values banner.
        public static readonly Brush Amber = Solid(0xF2, 0xB1, 0x34);

        /// The height of a line of 14 point text: one and a half times the letters, for easy reading.
        public const double TextLine = 21;

        /// The text colour that reads on a background of this palette: Ink on the accent, white on the dark ones.
        public static Brush TextOn(Brush background)
        {
            return background == Accent ? Ink : Brushes.White;
        }

        /// Colours a button so its text reads in both of its states. SimHub's button style turns every button grey
        /// (#454545) under the mouse and keeps the text colour: Ink on that grey reads at 2.2 to 1, white at 9.6 to 1.
        /// So the text turns white while the mouse is over the button, and goes back when it leaves.
        public static void Colour(Button button, Brush background)
        {
            button.Background = background;
            button.Foreground = TextOn(background);
            button.MouseEnter += (s, e) => button.Foreground = Brushes.White;
            button.MouseLeave += (s, e) => button.Foreground = TextOn(background);
        }

        /// A brush that never changes, so WPF can share it between threads and elements.
        static Brush Solid(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        /// Opens a web address in the player's browser. This runs on SimHub's own window thread:
        /// an error let through here would close SimHub, so every error is swallowed.
        public static void OpenInBrowser(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { }
        }
    }
}
