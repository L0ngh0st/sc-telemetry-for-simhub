// The project's logo. The same shapes are drawn in docs/images/logo.svg, tools/make_icon.ps1 and bridge/bridge_app.py
// (draw_logo): change all four together.
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace StarCitizenTelemetry
{
    static class Logo
    {
        static readonly Geometry Ring = Geometry.Parse("M157.4,24.0A92,92 0 0 1 139.1,198.0 M100.9,198.0A92,92 0 0 1 82.6,24.0");
        static readonly Geometry Spear = Geometry.Parse("M 120,10 135,84 105,84 Z");
        static readonly Geometry Tee = Geometry.Parse("M 46,94 194,94 138,118 120,194 102,118 Z");
        static readonly Color Teal = Color.FromRgb(0x2E, 0xC4, 0xB6);
        static readonly Color White = Color.FromRgb(0xF2, 0xF6, 0xF8);
        static readonly Color Plate = Color.FromRgb(0x0B, 0x11, 0x16);

        /// One colour, with a thicker ring so it stays readable at the size of a menu icon.
        public static ImageSource MenuIcon()
        {
            return Draw(canvas => DrawMark(canvas, Colors.White, Colors.White, 13));
        }

        /// The star and ring in colour, without the words.
        public static ImageSource Mark()
        {
            return Draw(canvas => DrawMark(canvas, Teal, White, 9));
        }

        /// The whole logo on its dark plate.
        public static ImageSource Full()
        {
            return Draw(canvas =>
            {
                canvas.DrawRoundedRectangle(new SolidColorBrush(Plate), null, new Rect(-10, -6, 260, 266), 24, 24);
                DrawMark(canvas, Teal, White, 7);
                var font = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
                var words = new FormattedText("for SimHub", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, 26, new SolidColorBrush(White), 1.0);
                canvas.DrawText(words, new Point(120 - words.Width / 2, 238 - words.Baseline));
            });
        }

        static void DrawMark(DrawingContext canvas, Color accent, Color main, double ringWidth)
        {
            canvas.DrawGeometry(null, new Pen(new SolidColorBrush(accent), ringWidth), Ring);
            canvas.DrawGeometry(new SolidColorBrush(accent), null, Spear);
            canvas.DrawGeometry(new SolidColorBrush(main), null, Tee);
        }

        static ImageSource Draw(System.Action<DrawingContext> paint)
        {
            var drawing = new DrawingGroup();
            using (DrawingContext canvas = drawing.Open()) paint(canvas);
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }
    }
}
