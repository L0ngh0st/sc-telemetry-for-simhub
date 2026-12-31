// The Tutorial tab: shows docs/TUTORIAL.md, which is built into the plugin together with its pictures.
// It understands the parts of Markdown that file uses: ## sections, paragraphs, numbered and bulleted lists, tables,
// pictures, bold, italic, code and links. Other Markdown shows as plain text.
// Each title, paragraph, list item, caption and table cell is translated on its own (lang/tutorial/<code>.json).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    sealed class TutorialPage : DockPanel
    {
        sealed class Section
        {
            /// In English: the links between sections are made from it.
            public string Title { get; set; }
            public readonly List<string> Lines = new List<string>();
            public override string ToString() { return T(Title); }
        }

        const double TextSize = 14;

        static readonly Regex ListItem = new Regex(@"^(\s*)(\d+\.|-) (.*)$");
        static readonly Regex Picture = new Regex(@"^!\[(.*)\]\((.*)\)$");
        static readonly Regex Inline = new Regex(@"\*\*(?<bold>.+?)\*\*|\*(?<italic>.+?)\*|`(?<code>.+?)`|\[(?<text>.+?)\]\((?<target>.+?)\)|(?<url>https?://\S+)");

        readonly List<Section> sections = ReadSections();
        readonly ListBox menu;
        readonly ScrollViewer reader = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        public TutorialPage()
        {
            menu = new ListBox
            {
                ItemsSource = sections,
                Width = 230,
                Margin = new Thickness(12, 12, 4, 12),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = TextSize,
                ItemContainerStyle = MenuItemStyle()
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(menu, ScrollBarVisibility.Disabled);
            System.Windows.Automation.AutomationProperties.SetName(menu, T("Tutorial sections"));
            menu.SelectionChanged += (s, e) => Show(menu.SelectedItem as Section);
            SetDock(menu, Dock.Left);
            Children.Add(menu);
            Children.Add(reader);

            // The pictures are only read once somebody opens the tab.
            IsVisibleChanged += (s, e) => { if (IsVisible && menu.SelectedIndex < 0) menu.SelectedIndex = 0; };
        }

        static List<Section> ReadSections()
        {
            var list = new List<Section> { new Section { Title = "Introduction" } };
            using (var text = new StreamReader(Resource("TUTORIAL.md")))
            {
                string line;
                while ((line = text.ReadLine()) != null)
                {
                    if (line.StartsWith("## ", StringComparison.Ordinal)) list.Add(new Section { Title = line.Substring(3) });
                    // Text and tables inside a step are indented. Only the lists use the indent.
                    else list[list.Count - 1].Lines.Add(ListItem.IsMatch(line) ? line : line.Trim());
                }
            }
            return list;
        }

        static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        void Show(Section section)
        {
            if (section == null) return;
            var page = new StackPanel { Margin = new Thickness(16, 12, 24, 24), MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };
            int index = sections.IndexOf(section);
            if (index == 0) page.Children.Add(new Image { Source = Logo.Full(), Height = 150, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) });
            page.Children.Add(new TextBlock { Text = index == 0 ? T("SC Telemetry: tutorial") : T(section.Title), FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            foreach (UIElement block in Blocks(section.Lines)) page.Children.Add(block);
            if (index + 1 < sections.Count) page.Children.Add(NextButton(index + 1));
            reader.Content = page;
            reader.ScrollToTop();
        }

        Button NextButton(int index)
        {
            var next = new Button { Content = T("Next: {0}", T(sections[index].Title)), Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 18, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            next.Click += (s, e) => Open(index);
            return next;
        }

        /// Opens the section whose GitHub anchor is given, such as 4-ambient-lights. Does nothing for an unknown one.
        public void OpenAnchor(string anchor)
        {
            int index = sections.FindIndex(section => Anchor(section.Title) == anchor);
            if (index >= 0) Open(index);
        }

        void Open(int index)
        {
            menu.SelectedIndex = index;
            menu.ScrollIntoView(menu.SelectedItem);
        }

        IEnumerable<UIElement> Blocks(List<string> lines)
        {
            int i = 0;
            while (i < lines.Count)
            {
                string line = lines[i];
                // Title, logo and empty lines have their own place in this tab.
                if (line.Length == 0 || line.StartsWith("# ", StringComparison.Ordinal) || line.StartsWith("<img", StringComparison.Ordinal))
                {
                    i++;
                    continue;
                }
                Match picture = Picture.Match(line);
                if (picture.Success)
                {
                    i++;
                    yield return PictureBlock(picture.Groups[2].Value, picture.Groups[1].Value);
                    continue;
                }
                if (line[0] == '|')
                {
                    var rows = new List<string>();
                    while (i < lines.Count && lines[i].StartsWith("|", StringComparison.Ordinal)) rows.Add(lines[i++]);
                    yield return TableBlock(rows);
                    continue;
                }
                Match item = ListItem.Match(line);
                string text = item.Success ? item.Groups[3].Value : line;
                // A paragraph or list item goes on until an empty line, or until something else starts.
                for (i++; i < lines.Count && lines[i].Length > 0 && lines[i][0] != '|' && !ListItem.IsMatch(lines[i]) && !Picture.IsMatch(lines[i]); i++)
                    text += " " + lines[i].Trim();
                // The on-this-page line duplicates the menu.
                if (text.StartsWith("**On this page:**", StringComparison.Ordinal)) continue;
                yield return item.Success ? ItemBlock(item.Groups[2].Value, text, item.Groups[1].Length > 0) : Text(text, new Thickness(0, 4, 0, 8));
            }
        }

        UIElement ItemBlock(string marker, string text, bool nested)
        {
            var row = new DockPanel { Margin = new Thickness(nested ? 32 : 4, 2, 0, 4) };
            var number = new TextBlock { Text = marker == "-" ? "\u2022" : marker, Width = 24, FontSize = TextSize, Foreground = PageStyle.AccentLight };
            SetDock(number, Dock.Left);
            row.Children.Add(number);
            row.Children.Add(Text(text, new Thickness(0)));
            return row;
        }

        UIElement PictureBlock(string name, string caption)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = Resource(name);
            bitmap.EndInit();
            bitmap.Freeze();
            caption = T(caption);
            var image = new Image { Source = bitmap, StretchDirection = StretchDirection.DownOnly, MaxHeight = 620, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            System.Windows.Automation.AutomationProperties.SetName(image, caption);
            var block = new StackPanel { Margin = new Thickness(0, 8, 0, 14) };
            block.Children.Add(new Border { BorderBrush = PageStyle.Line, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Child = image });
            block.Children.Add(new TextBlock { Text = caption, FontSize = 12.5, Foreground = PageStyle.Soft, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            return block;
        }

        UIElement TableBlock(List<string> rows)
        {
            var grid = new Grid();
            int shown = 0;
            foreach (string row in rows)
            {
                string[] cells = row.Trim('|', ' ').Split('|');
                if (cells.All(cell => cell.Trim().Trim('-').Length == 0)) continue;    // the |---|---| line
                while (grid.ColumnDefinitions.Count < cells.Length) grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int c = 0; c < cells.Length; c++)
                {
                    TextBlock text = Text(cells[c].Trim(), new Thickness(10, 6, 10, 6));
                    if (shown == 0) text.FontWeight = FontWeights.Bold;
                    var cell = new Border { BorderBrush = PageStyle.Line, BorderThickness = new Thickness(0, 0, 0, 1), Background = shown == 0 ? PageStyle.Panel : null, Child = text };
                    Grid.SetRow(cell, shown);
                    Grid.SetColumn(cell, c);
                    grid.Children.Add(cell);
                }
                shown++;
            }
            // Short columns, such as a row number, take the width they need. The last one takes the rest.
            for (int c = 0; c < grid.ColumnDefinitions.Count - 1; c++)
            {
                grid.ColumnDefinitions[c].Width = GridLength.Auto;
                grid.ColumnDefinitions[c].MaxWidth = 360;
            }
            return new Border { Margin = new Thickness(0, 6, 0, 14), Child = grid };
        }

        /// One paragraph, list item or table cell, in the chosen language: each is one text in lang/tutorial.
        TextBlock Text(string markdown, Thickness margin)
        {
            markdown = T(markdown);
            var block = new TextBlock { FontSize = TextSize, LineHeight = 21, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = margin };
            int done = 0;
            foreach (Match m in Inline.Matches(markdown))
            {
                block.Inlines.Add(new Run(markdown.Substring(done, m.Index - done)));
                done = m.Index + m.Length;
                if (m.Groups["bold"].Success) block.Inlines.Add(new Bold(new Run(m.Groups["bold"].Value)));
                else if (m.Groups["italic"].Success) block.Inlines.Add(new Italic(new Run(m.Groups["italic"].Value)));
                else if (m.Groups["code"].Success) AddCode(block, m.Groups["code"].Value);
                else if (m.Groups["url"].Success) block.Inlines.Add(Link(m.Value, m.Value));
                else block.Inlines.Add(Link(m.Groups["text"].Value, m.Groups["target"].Value));
            }
            block.Inlines.Add(new Run(markdown.Substring(done)));
            return block;
        }

        static void AddCode(TextBlock block, string code)
        {
            block.Inlines.Add(new Run(code) { FontFamily = new FontFamily("Consolas"), Background = PageStyle.Panel, Foreground = PageStyle.AccentLight });
            // Commands and formulas are there to be pasted somewhere else.
            if (!new[] { "python ", "$env:", "if(" }.Any(start => code.StartsWith(start, StringComparison.Ordinal))) return;
            var copy = new Hyperlink(new Run(T("Copy"))) { Foreground = PageStyle.AccentLight };
            copy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(code);
                    ((Run)copy.Inlines.FirstInline).Text = T("Copied");
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    ((Run)copy.Inlines.FirstInline).Text = T("The clipboard is busy, try again");
                }
            };
            block.Inlines.Add(new Run("  "));
            block.Inlines.Add(copy);
        }

        /// A web address opens the browser, #anchor opens a section. A link to another file of the repo has nothing to
        /// open here, so it stays text.
        System.Windows.Documents.Inline Link(string text, string target)
        {
            Action open;
            int index = target[0] == '#' ? sections.FindIndex(section => Anchor(section.Title) == target.Substring(1)) : -1;
            if (index >= 0) open = () => Open(index);
            else if (target.StartsWith("https://", StringComparison.Ordinal)) open = () => PageStyle.OpenInBrowser(target);
            else return new Run(text);
            var link = new Hyperlink(new Run(text)) { Foreground = PageStyle.AccentLight };
            link.Click += (s, e) => open();
            return link;
        }

        /// GitHub's rule for the anchor of a heading.
        static string Anchor(string title)
        {
            return Regex.Replace(title.ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');
        }

        static Style MenuItemStyle()
        {
            var border = new FrameworkElementFactory(typeof(Border), "Back");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new Thickness(12, 7, 8, 7));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding());
            label.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            border.AppendChild(label);
            var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, PageStyle.Panel, "Back"));
            var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, PageStyle.AccentDark, "Back"));
            template.Triggers.Add(hover);
            template.Triggers.Add(selected);
            var style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 2)));
            return style;
        }
    }
}
