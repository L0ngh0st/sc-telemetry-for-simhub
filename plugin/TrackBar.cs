// The line of time of the Recorded flight page: a track, the moments that count on it, and a cursor where the flight is.
using System;
using System.Windows;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    sealed class TrackBar : FrameworkElement
    {
        /// Thinner than this, in pixels, a short kick in a long flight could not be seen.
        const double Thinnest = 3;

        readonly Stretch[] stretches;
        readonly double length;
        double position;
        bool playing;

        /// 'stretches' are the moments an effect plays, or null for the flight's own progress. Times are in seconds.
        public TrackBar(Stretch[] stretches, double length, double height)
        {
            this.stretches = stretches;
            this.length = Math.Max(0.001, length);
            Height = height;
            SnapsToDevicePixels = true;
        }

        /// Where the flight is, in seconds, and whether it plays: once it stopped, no moment lights up.
        public void Show(double position, bool playing)
        {
            if (position == this.position && playing == this.playing) return;
            this.position = position;
            this.playing = playing;
            InvalidateVisual();
        }

        double X(double seconds) { return Math.Max(0.0, Math.Min(1.0, seconds / length)) * ActualWidth; }

        protected override void OnRender(DrawingContext draw)
        {
            draw.DrawRoundedRectangle(PageStyle.Idle, null, new Rect(0, 0, ActualWidth, ActualHeight), 3, 3);
            if (stretches == null)
            {
                draw.DrawRoundedRectangle(PageStyle.Accent, null, new Rect(0, 0, X(position), ActualHeight), 3, 3);
            }
            else
            {
                foreach (Stretch stretch in stretches)
                {
                    double from = X(stretch.From), width = Math.Max(Thinnest, X(stretch.To) - from);
                    // What plays now stands out from what has played and what comes.
                    bool now = playing && position >= stretch.From && position <= stretch.To;
                    draw.DrawRectangle(now ? PageStyle.AccentLight : PageStyle.AccentDark, null, new Rect(Math.Min(from, ActualWidth - width), 0, width, ActualHeight));
                }
            }
            draw.DrawRectangle(Brushes.White, null, new Rect(Math.Min(X(position), ActualWidth - 2), 0, 2, ActualHeight));
        }
    }
}
