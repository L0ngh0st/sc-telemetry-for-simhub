// The line of time of the Recorded flight page: a track, the moments that count on it, and a cursor where the flight is.
// Click on it, or drag along it, to choose a moment.
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    class TrackBar : FrameworkElement
    {
        /// Thinner than this, in pixels, a short kick in a long flight could not be seen.
        const double Thinnest = 3;

        protected readonly Stretch[] Stretches;
        protected readonly double Length;
        protected double Position;
        bool playing;
        double? markFrom, markTo;

        /// 'stretches' are the moments an effect plays, or null for the flight's own progress. Times are in seconds.
        public TrackBar(Stretch[] stretches, double length, double height)
        {
            Stretches = stretches;
            Length = Math.Max(0.001, length);
            Height = height;
            SnapsToDevicePixels = true;
            Cursor = Cursors.Hand;
        }

        /// The moment under the pointer while the button is down, in seconds; then the one it was let go on.
        public event Action<double> Picking, Picked;
        /// The pointer was taken away before the button was let go: nothing is chosen.
        public event Action PickLost;

        double Seconds(MouseEventArgs e) { return Math.Max(0.0, Math.Min(1.0, e.GetPosition(this).X / Math.Max(1.0, ActualWidth))) * Length; }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (!CaptureMouse()) return;
            e.Handled = true;
            Picking?.Invoke(Seconds(e));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsMouseCaptured) Picking?.Invoke(Seconds(e));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured) return;
            e.Handled = true;
            double seconds = Seconds(e);
            ReleaseMouseCapture();
            Picked?.Invoke(seconds);
        }

        protected override void OnLostMouseCapture(MouseEventArgs e) { PickLost?.Invoke(); }

        /// Where the flight is, in seconds, and whether it plays: once it stopped, no moment lights up.
        public void Show(double position, bool playing)
        {
            if (position == Position && playing == this.playing) return;
            Position = position;
            this.playing = playing;
            InvalidateVisual();
        }

        /// Shows the part that repeats, in seconds. Without an end yet, only its start.
        public void Mark(double? from, double? to)
        {
            markFrom = from;
            markTo = to;
            InvalidateVisual();
        }

        protected double X(double seconds) { return Math.Max(0.0, Math.Min(1.0, seconds / Length)) * ActualWidth; }

        protected void DrawCursor(DrawingContext draw)
        {
            draw.DrawRectangle(Brushes.White, null, new Rect(Math.Max(0.0, Math.Min(X(Position), ActualWidth - 2)), 0, 2, ActualHeight));
        }

        protected override void OnRender(DrawingContext draw)
        {
            draw.DrawRoundedRectangle(PageStyle.Idle, null, new Rect(0, 0, ActualWidth, ActualHeight), 3, 3);
            if (Stretches == null)
            {
                draw.DrawRoundedRectangle(PageStyle.Accent, null, new Rect(0, 0, X(Position), ActualHeight), 3, 3);
                if (markFrom != null)
                {
                    double from = X(markFrom.Value), to = markTo == null ? from + 2 : X(markTo.Value);
                    draw.DrawRectangle(null, new Pen(PageStyle.Amber, 2), new Rect(from, 1, Math.Max(2, to - from), Math.Max(0, ActualHeight - 2)));
                }
            }
            else
            {
                foreach (Stretch stretch in Stretches)
                {
                    double from = X(stretch.From), width = Math.Max(Thinnest, X(stretch.To) - from);
                    // What plays now stands out from what has played and what comes.
                    bool now = playing && Position >= stretch.From && Position <= stretch.To;
                    draw.DrawRectangle(now ? PageStyle.AccentLight : PageStyle.AccentDark, null, new Rect(Math.Min(from, ActualWidth - width), 0, width, ActualHeight));
                }
            }
            DrawCursor(draw);
        }
    }

    /// The value behind one effect, over the flight, with the limits it must pass as dashed lines. Where the effect plays, the back is lit.
    sealed class CurveBar : TrackBar
    {
        /// A break in the value longer than this, in seconds, is a break in the line.
        const double Break = 0.5;

        readonly Track track;

        public CurveBar(Track track, double length, double height) : base(track.Stretches, length, height)
        {
            this.track = track;
        }

        protected override void OnRender(DrawingContext draw)
        {
            draw.DrawRoundedRectangle(PageStyle.Idle, null, new Rect(0, 0, ActualWidth, ActualHeight), 3, 3);
            foreach (Stretch stretch in Stretches)
                draw.DrawRectangle(PageStyle.AccentDark, null, new Rect(X(stretch.From), 0, Math.Max(1, X(stretch.To) - X(stretch.From)), ActualHeight));
            Curve curve = track.Curve;
            if (curve.Sent && ActualWidth > 0)
            {
                double bottom = 0, top = track.Unit == "%" ? 100 : 1;
                foreach (double value in new[] { curve.Lowest, curve.Highest, track.Above ?? 0, track.Below ?? 0 })
                {
                    bottom = Math.Min(bottom, value);
                    top = Math.Max(top, value);
                }
                Func<double, double> y = value => 4 + (top - value) / (top - bottom) * (ActualHeight - 8);
                var limit = new Pen(PageStyle.Amber, 1) { DashStyle = DashStyles.Dash };
                foreach (double? at in new[] { track.Above, track.Below })
                    if (at != null) draw.DrawLine(limit, new Point(0, y(at.Value)), new Point(ActualWidth, y(at.Value)));
                var line = new StreamGeometry();
                using (StreamGeometryContext pen = line.Open())
                {
                    double last = double.NegativeInfinity, low, high;
                    for (int i = 0; i < curve.Count; i++)
                    {
                        if (!curve.Read(i, out low, out high)) continue;
                        double from = i * curve.Slice, x = X(from);
                        if (from - last > Break + curve.Slice) pen.BeginFigure(new Point(x, y(low)), false, false);
                        else pen.LineTo(new Point(x, y(low)), true, false);
                        pen.LineTo(new Point(x, y(high)), true, false);
                        pen.LineTo(new Point(X(from + curve.Slice), y(high)), true, false);
                        last = from;
                    }
                }
                line.Freeze();
                draw.DrawGeometry(null, new Pen(PageStyle.AccentLight, 1.5), line);
            }
            DrawCursor(draw);
        }
    }
}
