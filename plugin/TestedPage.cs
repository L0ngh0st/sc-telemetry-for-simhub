// The Tested features page, on the Build your own tab: one row per feature, and how far each is proven. The rows are in Tested.cs.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    sealed class TestedPage : StackPanel
    {
        const string ReportUrl = "https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/new/choose";

        public TestedPage()
        {
            Children.Add(PropertyPage.Line(T("What is proven so far, and what still needs a tester. Not yet does not mean broken: nobody has checked it."), PageStyle.Soft));
            var table = new Grid();
            foreach (double width in new[] { 2.4, 1.0, 1.3, 1.5 })
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            PropertyPage.AddRow(table, Title(T("Feature")), Title(T("Demo")), Title(T("Real data from the bridge")), Title(T("Confirmed by a person")));
            foreach (Tested.Row row in Tested.Rows())
                PropertyPage.AddRow(table, Text(row.Feature, Brushes.White), Shown(row.Demo), Shown(row.RealData), Shown(row.Person));
            Children.Add(new Border { Background = PageStyle.Panel, CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 6, 0, 10), Child = table });
            Children.Add(PropertyPage.Line(T("Real data: a recorded flight holds these values, and they read right. A person: somebody saw it, heard it or felt it."), PageStyle.Soft));
            Children.Add(TelemetryPage.Link(T("Tried something that says Not yet? Tell us on GitHub"), ReportUrl));
        }

        static TextBlock Title(string text) { return Text(text, PageStyle.Muted); }

        /// A mark and words, never the colour alone. What is not proven is quiet, not alarming.
        static TextBlock Shown(Tested.Cell cell)
        {
            string mark = cell.Proof == Proof.Yes ? "\u2713  " : cell.Proof == Proof.Part ? "\u25D0  " : "\u25CB  ";
            return Text(mark + cell.Text, cell.Proof == Proof.No ? PageStyle.Muted : PageStyle.AccentLight);
        }

        static TextBlock Text(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 14, Foreground = colour, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 14, 6) };
        }
    }
}
