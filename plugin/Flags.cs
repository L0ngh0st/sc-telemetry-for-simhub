// The small flags of the language list. Drawn here: Windows does not draw the flag emoji.
// A language without a flag shows its name only.
using System;
using System.Windows;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    static class Flags
    {
        const double Width = 60, Height = 40;

        /// The flag of a language, or null when there is none.
        public static ImageSource Of(string code)
        {
            switch (code)
            {
                case "en": return Draw(UnitedKingdom);
                case "de": return Draw(c => Rows(c, 0x000000, 0xDD0000, 0xFFCE00));
                case "es": return Draw(c => Rows(c, 0xAA151B, 0xF1BF00, 0xF1BF00, 0xAA151B));
                case "fr": return Draw(c => Columns(c, 0x0055A4, 0xFFFFFF, 0xEF4135));
                case "it": return Draw(c => Columns(c, 0x009246, 0xFFFFFF, 0xCE2B37));
                case "ru": return Draw(c => Rows(c, 0xFFFFFF, 0x0039A6, 0xD52B1E));
                default: return null;
            }
        }

        static void Rows(DrawingContext canvas, params int[] colours)
        {
            double h = Height / colours.Length;
            for (int i = 0; i < colours.Length; i++) canvas.DrawRectangle(Fill(colours[i]), null, new Rect(0, i * h, Width, h));
        }

        static void Columns(DrawingContext canvas, params int[] colours)
        {
            double w = Width / colours.Length;
            for (int i = 0; i < colours.Length; i++) canvas.DrawRectangle(Fill(colours[i]), null, new Rect(i * w, 0, w, Height));
        }

        /// Simplified: at this size the thin red diagonals are centred.
        static void UnitedKingdom(DrawingContext canvas)
        {
            const int blue = 0x012169, white = 0xFFFFFF, red = 0xC8102E;
            Point left = new Point(0, Height / 2), right = new Point(Width, Height / 2), top = new Point(Width / 2, 0), bottom = new Point(Width / 2, Height);
            Point a = new Point(0, 0), b = new Point(Width, Height), c = new Point(Width, 0), d = new Point(0, Height);
            canvas.DrawRectangle(Fill(blue), null, new Rect(0, 0, Width, Height));
            Line(canvas, white, 8, a, b, c, d);
            Line(canvas, red, 3, a, b, c, d);
            Line(canvas, white, 13, left, right, top, bottom);
            Line(canvas, red, 8, left, right, top, bottom);
        }

        static void Line(DrawingContext canvas, int colour, double width, Point a, Point b, Point c, Point d)
        {
            var pen = new Pen(Fill(colour), width);
            canvas.DrawLine(pen, a, b);
            canvas.DrawLine(pen, c, d);
        }

        static Brush Fill(int rgb) { return new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); }

        static ImageSource Draw(Action<DrawingContext> paint)
        {
            var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0, 0, Width, Height), 5, 5) };
            using (DrawingContext canvas = drawing.Append())
            {
                paint(canvas);
                // A thin edge, so white stripes do not melt into a light list.
                canvas.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x70, 0x80, 0x80, 0x80)), 3), new Rect(0, 0, Width, Height), 5, 5);
            }
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }
    }
}
