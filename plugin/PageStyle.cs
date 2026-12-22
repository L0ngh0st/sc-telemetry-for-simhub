// What the two SimHub pages (TelemetryPage, TutorialPage) share: their greys and a safe way to open the browser.
using System;
using System.Diagnostics;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    static class PageStyle
    {
        /// Body text on the dark page.
        public static readonly Brush Soft = Solid(0xB8, 0xBE, 0xC6);
        /// Secondary text: captions, labels, notes.
        public static readonly Brush Muted = Solid(0x9A, 0xA0, 0xA8);
        /// The background of a card or panel.
        public static readonly Brush Panel = Solid(0x26, 0x28, 0x2C);

        /// A brush that never changes, so WPF can share it between threads and elements.
        public static Brush Solid(byte r, byte g, byte b)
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
