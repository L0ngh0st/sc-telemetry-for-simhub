// The Tutorial tab: shows docs/TUTORIAL.md, which is built into the plugin together with its pictures.
// It understands the parts of Markdown that file uses: ## groups, ### sections, paragraphs, numbered and bulleted lists, tables,
// pictures, bold, italic, code, links, and <details> with a <summary>, a line that opens. Other Markdown shows as plain text.
// A group followed by <!-- Not shown in SimHub --> is for GitHub only.
// Three things come to life here and stay plain bold text on GitHub: a stage of the demo (**3. High G**) plays, the name of a
// page (**Start here**) opens it, and a paragraph that starts with **Check it.** gets a button for each stage it names.
// Each title, paragraph, list item, caption and table cell is translated on its own (lang/tutorial/<code>.json).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// What the tutorial asks of the rest of the page.
    sealed class TutorialActions
    {
        /// Plays one stage of the demo again and again, or stops it when it is the one that plays.
        public Action<int> Play;
        /// The stage that repeats now, or -1. Looks at the demo first, so it is true while the page itself is hidden.
        public Func<int> Playing;
        /// What the demo says about itself: running, failed, or why it stopped.
        public Func<string> Status;
        /// Opens a page of the plugin, from a section of the tutorial.
        public Action<Place, string> Open;
        /// Whether this SimHub has the page.
        public Func<Place, bool> Has;
        /// Shows the section in a window of its own.
        public Action<string> PopOut;
    }

    /// The pages a name in the tutorial can open: ours with their sub-pages, then SimHub's own, from its menu on the left.
    enum Place { Start, Demo, Recorded, Live, Own, Properties, Tested, DashStudio, AmbientLights, BassShakers, Motors, Arduino }

    sealed class TutorialPage : DockPanel
    {
        sealed class Section
        {
            /// In English: the links between sections are made from it.
            public string Title { get; set; }
            public string Group { get; set; }
            public readonly List<string> Lines = new List<string>();
            public override string ToString() { return T(Title); }
        }

        const double TextSize = 14;

        static readonly Regex ListItem = new Regex(@"^(\s*)(\d+\.|-) (.*)$");
        static readonly Regex Picture = new Regex(@"^!\[(.*)\]\((.*)\)$");
        static readonly Regex Inline = new Regex(@"\*\*(?<bold>.+?)\*\*|\*(?<italic>.+?)\*|`(?<code>.+?)`|\[(?<text>.+?)\]\((?<target>.+?)\)|(?<url>https?://\S+)");

        static readonly Regex Stage = new Regex(@"\*\*(\d+)\. (.+?)\*\*");
        const string Check = "**Check it.**", Fold = "<details><summary>", FoldEnd = "</details>";

        readonly List<Section> sections = ReadSections();
        readonly TutorialActions actions;
        readonly Selector menu;
        readonly ScrollViewer reader = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly Dictionary<string, Place> places = Places();
        /// The play buttons of the section on screen, each with its stage, and the line that says what the demo does.
        readonly List<KeyValuePair<Button, int>> players = new List<KeyValuePair<Button, int>>();
        readonly DispatcherTimer look;
        TextBlock playerLine;
        bool played;

        /// 'window': the small window, with a list to open in place of the menu beside the text.
        public TutorialPage(TutorialActions actions, bool window)
        {
            this.actions = actions;
            menu = window ? (Selector)new ComboBox { Margin = new Thickness(16, 12, 16, 0), MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center } : new ListBox
            {
                Width = 230,
                Margin = new Thickness(12, 12, 4, 12),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ItemContainerStyle = MenuItemStyle()
            };
            var view = new ListCollectionView(sections);
            view.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
            menu.ItemsSource = view;
            menu.GroupStyle.Add(new GroupStyle { HeaderTemplate = GroupTitle() });
            menu.FontSize = TextSize;
            ScrollViewer.SetHorizontalScrollBarVisibility(menu, ScrollBarVisibility.Disabled);
            System.Windows.Automation.AutomationProperties.SetName(menu, T("Tutorial sections"));
            menu.SelectionChanged += (s, e) => Show(menu.SelectedItem as Section);
            SetDock(menu, window ? Dock.Top : Dock.Left);
            if (!window)
            {
                // On the right, above the text: where a window has its own buttons.
                Button popOut = TelemetryPage.SmallButton(T("Open in a small window"), PageStyle.Idle);
                popOut.HorizontalAlignment = HorizontalAlignment.Right;
                popOut.Margin = new Thickness(0, 12, 24, 0);
                popOut.ToolTip = T("It stays in front of SimHub while you follow the steps.");
                popOut.Click += (s, e) => actions.PopOut(Current);
                Children.Add(menu);
                SetDock(popOut, Dock.Top);
                Children.Add(popOut);
            }
            else Children.Add(menu);
            Children.Add(reader);

            look = new DispatcherTimer(TimeSpan.FromSeconds(0.25), DispatcherPriority.Background, (s, e) => ShowPlayers(), Dispatcher);
            look.Stop();
            // The pictures are only read once somebody opens the tab.
            IsVisibleChanged += (s, e) =>
            {
                look.IsEnabled = IsVisible;
                if (IsVisible && menu.SelectedIndex < 0) menu.SelectedIndex = 0;
            };
        }

        /// The anchor of the section on screen.
        public string Current { get { return menu.SelectedItem is Section section ? Anchor(section.Title) : ""; } }

        /// The names as the page writes them, in the chosen language. A tab's name starts with its sign and two spaces.
        static Dictionary<string, Place> Places()
        {
            var names = new Dictionary<string, Place>();
            names[T("\u2302  Start here").Substring(3)] = Place.Start;
            names[T("\u25B6  Demo").Substring(3)] = Place.Demo;
            names[T("\u25C9  Live status").Substring(3)] = Place.Live;
            names[T("\u2692  Build your own").Substring(3)] = Place.Own;
            names[T("Recorded flight")] = Place.Recorded;
            names[T("All the properties")] = Place.Properties;
            names[T("Tested features")] = Place.Tested;
            names[T("Dash Studio")] = Place.DashStudio;
            names[T("Ambient lights")] = Place.AmbientLights;
            names[T("ShakeIt Bass Shakers")] = Place.BassShakers;
            names[T("ShakeIt Motors")] = Place.Motors;
            names[T("Arduino")] = Place.Arduino;
            return names;
        }

        static List<Section> ReadSections()
        {
            var list = new List<Section>();
            string group = null;
            using (var text = new StreamReader(Resource("TUTORIAL.md")))
            {
                string line;
                while ((line = text.ReadLine()) != null)
                {
                    if (line.StartsWith("## ", StringComparison.Ordinal)) group = line.Substring(3);
                    // What comes before the first group, and a group for GitHub only, have no place here.
                    else if (line == "<!-- Not shown in SimHub -->") group = null;
                    else if (group == null) continue;
                    else if (line.StartsWith("### ", StringComparison.Ordinal)) list.Add(new Section { Title = line.Substring(4), Group = T(group) });
                    // Text and tables inside a step are indented. Only the lists use the indent.
                    else if (list.Count > 0 && !line.StartsWith("<a id", StringComparison.Ordinal)) list[list.Count - 1].Lines.Add(ListItem.IsMatch(line) ? line : line.Trim());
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
            players.Clear();
            playerLine = null;
            played = false;
            var title = new TextBlock { Text = T(section.Title), FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            // A screen reader goes from title to title.
            MarkAsHeading(title);
            page.Children.Add(title);
            foreach (UIElement block in Blocks(section.Lines)) page.Children.Add(block);
            if (index + 1 < sections.Count) page.Children.Add(NextButton(index + 1));
            // The small window is a surface of its own, so it says it too.
            page.Children.Add(new TextBlock { Text = T("Unofficial: not made or endorsed by RSI or Cloud Imperium Games. It only reads the game's telemetry; nothing is sent to the game."),
                FontSize = 12.5, Foreground = PageStyle.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 20, 0, 0) });
            reader.Content = page;
            reader.ScrollToTop();
            ShowPlayers();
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
            (menu as ListBox)?.ScrollIntoView(menu.SelectedItem);
        }

        /// Windows has this since .NET 4.8.1, one step after the version the plugin is built for: used where it exists.
        static void MarkAsHeading(DependencyObject title)
        {
            System.Reflection.MethodInfo mark = typeof(System.Windows.Automation.AutomationProperties).GetMethod("SetHeadingLevel");
            if (mark != null) mark.Invoke(null, new[] { title, Enum.Parse(mark.GetParameters()[1].ParameterType, "Level1") });
        }

        IEnumerable<UIElement> Blocks(List<string> lines)
        {
            int i = 0;
            while (i < lines.Count)
            {
                string line = lines[i];
                if (line.Length == 0)
                {
                    i++;
                    continue;
                }
                if (line.StartsWith(Fold, StringComparison.Ordinal))
                {
                    int end = lines.IndexOf(FoldEnd, i);
                    yield return FoldBlock(line.Substring(Fold.Length).Replace("</summary>", ""), lines.GetRange(i + 1, end - i - 1));
                    i = end + 1;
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
                // A text right after a fold stands apart from it: it is not one more line that opens.
                int above = i > 1 && lines[i - 2] == FoldEnd ? 14 : 4;
                Match item = ListItem.Match(line);
                string text = item.Success ? item.Groups[3].Value : line;
                // A paragraph or list item goes on until an empty line, or until something else starts.
                for (i++; i < lines.Count && lines[i].Length > 0 && lines[i][0] != '|' && !ListItem.IsMatch(lines[i]) && !Picture.IsMatch(lines[i]); i++)
                    text += " " + lines[i].Trim();
                if (text.StartsWith(Check, StringComparison.Ordinal))
                {
                    yield return CheckBlock(text);
                    continue;
                }
                yield return item.Success ? ItemBlock(item.Groups[2].Value, text, item.Groups[1].Length > 0) : Text(text, new Thickness(0, above, 0, 8));
            }
        }

        /// The look of a fold: an arrow and its title, which wraps. SimHub's own Expander style is a teal bar in capitals that cuts
        /// a long title. HeaderSite is the name WPF looks for, so a screen reader still hears a line that opens and closes.
        static readonly ControlTemplate FoldLook = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate TargetType='Expander' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <StackPanel>
    <ToggleButton x:Name='HeaderSite' Style='{x:Null}' Cursor='Hand' Foreground='{TemplateBinding Foreground}' FontSize='{TemplateBinding FontSize}'
                  AutomationProperties.Name='{Binding Header, RelativeSource={RelativeSource TemplatedParent}}'
                  Content='{Binding Header, RelativeSource={RelativeSource TemplatedParent}}'
                  IsChecked='{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='ToggleButton'>
          <DockPanel Background='Transparent'>
            <Path x:Name='Arrow' DockPanel.Dock='Left' Data='M 0 0 L 5 5 L 0 10' Stroke='#4FD3C7' StrokeThickness='2' Width='10' Height='10'
                  Margin='4,9,12,0' VerticalAlignment='Top' RenderTransformOrigin='0.25,0.5' />
            <TextBlock x:Name='Title' Text='{Binding Content, RelativeSource={RelativeSource TemplatedParent}}' TextWrapping='Wrap' Margin='0,4,4,4' />
          </DockPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Arrow' Property='RenderTransform'><Setter.Value><RotateTransform Angle='90' /></Setter.Value></Setter>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Title' Property='TextDecorations' Value='Underline' /></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter x:Name='ExpandSite' Visibility='Collapsed' />
  </StackPanel>
  <ControlTemplate.Triggers>
    <Trigger Property='IsExpanded' Value='True'><Setter TargetName='ExpandSite' Property='Visibility' Value='Visible' /></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");

        /// A line that opens. What is inside, pictures too, is only made once somebody opens it.
        UIElement FoldBlock(string title, List<string> lines)
        {
            var inside = new StackPanel { Margin = new Thickness(26, 6, 0, 10) };
            var fold = new Expander { Header = T(title), Style = null, Template = FoldLook, FontSize = TextSize, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 0), Content = inside };
            fold.Expanded += (s, e) =>
            {
                if (inside.Children.Count > 0) return;
                foreach (UIElement block in Blocks(lines)) inside.Children.Add(block);
            };
            return fold;
        }

        /// The end of the steps: what should happen, and a button for each stage the text names, if any.
        UIElement CheckBlock(string text)
        {
            var stack = new StackPanel();
            stack.Children.Add(Text(text, new Thickness(0)));
            var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (Match m in Stage.Matches(text))
            {
                int stage = int.Parse(m.Groups[1].Value) - 1;
                Button play = TelemetryPage.SmallButton("", PageStyle.Accent);
                play.Padding = new Thickness(14, 6, 14, 6);
                play.Click += (s, e) => Play(stage);
                buttons.Children.Add(play);
                players.Add(new KeyValuePair<Button, int>(play, stage));
            }
            if (buttons.Children.Count > 0) stack.Children.Add(buttons);
            playerLine = new TextBlock { FontSize = 12.5, Foreground = PageStyle.Soft, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            System.Windows.Automation.AutomationProperties.SetLiveSetting(playerLine, System.Windows.Automation.AutomationLiveSetting.Polite);
            stack.Children.Add(playerLine);
            Border card = TelemetryPage.Card(stack);
            card.Margin = new Thickness(0, 10, 0, 12);
            return card;
        }

        void Play(int stage)
        {
            played = true;
            actions.Play(stage);
            ShowPlayers();
        }

        /// The demo can stop by itself, or from its own page: the buttons follow it.
        void ShowPlayers()
        {
            if (players.Count == 0) return;
            int now = actions.Playing();
            foreach (KeyValuePair<Button, int> player in players)
            {
                string name = (player.Value + 1) + ". " + T(DemoStages.StageName(player.Value));
                string text = player.Value == now ? "\u25A0  " + T("Stop {0}", name) : "\u25B6  " + T("Play {0}", name);
                if (!text.Equals(player.Key.Content)) player.Key.Content = text;
            }
            string status = played ? actions.Status() : "";
            if (playerLine.Text != status) playerLine.Text = status;
            playerLine.Visibility = status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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
                if (m.Groups["bold"].Success) block.Inlines.Add(BoldText(m.Groups["bold"].Value));
                else if (m.Groups["italic"].Success) block.Inlines.Add(new Italic(new Run(m.Groups["italic"].Value)));
                else if (m.Groups["code"].Success) AddCode(block, m.Groups["code"].Value);
                else if (m.Groups["url"].Success) block.Inlines.Add(Link(m.Value, m.Value));
                else block.Inlines.Add(Link(m.Groups["text"].Value, m.Groups["target"].Value));
            }
            block.Inlines.Add(new Run(markdown.Substring(done)));
            return block;
        }

        /// Bold text: a link when it is the name of a page or of a stage of the demo.
        System.Windows.Documents.Inline BoldText(string text)
        {
            Action open = null;
            int dot = text.IndexOf(". ", StringComparison.Ordinal), stage;
            if (places.TryGetValue(text, out Place place) && actions.Has(place)) open = () => actions.Open(place, Current);
            else if (dot > 0 && int.TryParse(text.Substring(0, dot), out stage) && stage >= 1 && stage <= DemoStages.StageCount
                && T(DemoStages.StageName(stage - 1)) == text.Substring(dot + 2)) open = () => Play(stage - 1);
            if (open == null) return new Bold(new Run(text));
            var link = new Hyperlink(new Bold(new Run(text))) { Foreground = PageStyle.AccentLight };
            link.Click += (s, e) => open();
            return link;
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

        /// The name of a group, above its sections.
        static DataTemplate GroupTitle()
        {
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            name.SetValue(TextBlock.FontSizeProperty, 12.5);
            name.SetValue(TextBlock.ForegroundProperty, PageStyle.Muted);
            name.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 10, 0, 4));
            return new DataTemplate { VisualTree = name };
        }

        static Style MenuItemStyle()
        {
            var border = new FrameworkElementFactory(typeof(Border), "Back");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new Thickness(12, 7, 8, 7));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new Binding());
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
