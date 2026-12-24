// TelemetryPage - the plugin's own page in SimHub's left-hand menu (the vertical tab bar).
// Five tabs: Start here, Tutorial (TutorialPage.cs), Demo, Live status, Build your own. Refreshes 4 times a second while open.
// All texts come from the language files (locales/*.ini, read through Loc). The language selector sits in the header:
// changing it saves the choice in SimHub's plugin settings and builds the page again in the new language.
//
// Demo: a built-in sample feed sent to our own UDP port, so the SCTelemetry.* properties move without the
// game. It drives no motion output and sends nothing to the game.
using SimHub.Plugins;
using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace StarCitizenTelemetry
{
    public class TelemetryPage : UserControl
    {
        readonly SCTelemetry plugin;
        readonly PluginManager pm;
        readonly TextBlock[] liveSections = new TextBlock[4];
        TextBlock demoStatus;
        Button demoButton;
        readonly DispatcherTimer refreshTimer;
        Border[] stageBorders;
        TextBlock[] stageTitles;
        ProgressBar[] meters;
        TextBlock banner;
        TextBlock headerStatus;
        TextBlock tileConn, tilePps, tileHull, tileShield;
        TextBlock bridgeStatus, bridgeMessage;
        ComboBox demoPick;
        /// Which of the five sub-tabs is open. Kept when the page is built again after a language change.
        int shownTab;
        /// The running demo, or null. The plugin holds it, so it outlives this page.
        DemoSender Demo { get { return plugin.Demo; } }
        /// Opens the Tutorial tab at a section, by its anchor. Set once the tabs exist.
        Action<string> openTutorial;

        public TelemetryPage(SCTelemetry plugin, PluginManager pm)
        {
            this.plugin = plugin;
            this.pm = pm;
            BuildUi();

            refreshTimer = new DispatcherTimer(TimeSpan.FromSeconds(0.25), DispatcherPriority.Background, (s, e) => Refresh(), Dispatcher);
            refreshTimer.Stop();
            IsVisibleChanged += (s, e) =>
            {
                refreshTimer.IsEnabled = IsVisible;
                if (IsVisible) Refresh();
            };
        }

        /// Builds the whole page in the language chosen in the plugin settings. Called from the constructor and again
        /// after the language selector changes, so every tab (including the Tutorial) starts in the new language.
        /// The demo belongs to the plugin, so it keeps running across the rebuild.
        void BuildUi()
        {
            // One sub-tab per job, built in the order players see them. The Tutorial tab builds itself.
            FrameworkElement start = StartTab(), demoTab = DemoTab(), live = LiveTab(), own = BuildYourOwnTab();
            var tutorial = new TutorialPage();
            var layout = new DockPanel();
            layout.Children.Add(TitleRow());
            AddTabs(layout, tutorial,
                (Loc.T("page.tab.start"), start),
                (Loc.T("page.tab.tutorial"), tutorial),
                (Loc.T("page.tab.demo"), demoTab),
                (Loc.T("page.tab.live"), live),
                (Loc.T("page.tab.build"), own));
            Content = layout;
        }

        /// Start here: the four steps, the ready-made profiles with the dashboard theme, and motion platforms.
        StackPanel StartTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            var steps = new StackPanel();
            steps.Children.Add(new TextBlock { Text = Loc.T("page.start.heading"), FontWeight = FontWeights.Bold, FontSize = 15, Foreground = Brushes.White });
            // The steps that need no game come first: a newcomer sees it work before going into the game.
            string[] lines =
            {
                Loc.T("page.start.step1"),
                Loc.T("page.start.step2"),
                Loc.T("page.start.step3"),
                Loc.T("page.start.step4", BridgeLauncher.ExeName),
            };
            foreach (string line in lines)
                steps.Children.Add(new TextBlock { Text = line, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 14 });
            page.Children.Add(Card(steps));
            page.Children.Add(Body(Loc.T("page.unofficial")));

            page.Children.Add(Heading(Loc.T("page.profiles.heading")));
            var profileRows = new StackPanel();
            AddFeatureRow(profileRows, Loc.T("page.profiles.ambient.title"), Loc.T("page.profiles.ambient.text"));
            profileRows.Children.Add(TutorialLink(Loc.T("page.profiles.ambient.link"), "4-ambient-lights"));
            AddFeatureRow(profileRows, Loc.T("page.profiles.shakeit.title"), Loc.T("page.profiles.shakeit.text", GamePacket.GameTitle));
            profileRows.Children.Add(TutorialLink(Loc.T("page.profiles.shakeit.link"), "5-bass-shakers-shakeit"));
            AddFeatureRow(profileRows, Loc.T("page.profiles.dashboard.title"), Loc.T("page.profiles.dashboard.text"));
            profileRows.Children.Add(TutorialLink(Loc.T("page.profiles.dashboard.link"), "3-hud-dash-studio"));
            // The dashboard's one setting sits under the dashboard it changes.
            profileRows.Children.Add(new TextBlock
            {
                Text = Loc.T("page.profiles.theme.note"),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4),
                Foreground = PageStyle.Soft
            });
            profileRows.Children.Add(ThemePicker());
            page.Children.Add(Card(profileRows));
            page.Children.Add(Body(Loc.T("page.profiles.files")));

            page.Children.Add(Heading(Loc.T("page.motion.heading")));
            page.Children.Add(Body(Loc.T("page.motion.text")));
            return page;
        }

        /// The dashboard theme, picked from a list. Choosing one saves it.
        ComboBox ThemePicker()
        {
            string[][] themes = Themes.Choices();
            var themePick = new ComboBox { Width = 320, MinHeight = 32, Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(themePick, Loc.T("page.profiles.theme.automation"));
            for (int i = 0; i < themes.Length; i++)
            {
                themePick.Items.Add(themes[i][1]);
                if (themes[i][0] == plugin.ThemeChoice) themePick.SelectedIndex = i;
            }
            if (themePick.SelectedIndex < 0) themePick.SelectedIndex = 0;
            themePick.SelectionChanged += (s, e) =>
            {
                if (themePick.SelectedIndex >= 0) plugin.ThemeChoice = themes[themePick.SelectedIndex][0];
            };
            return themePick;
        }

        /// Demo: what to set up first, the start button, the stage picker, the sample-values banner, the meters and one card per stage.
        StackPanel DemoTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(Heading(Loc.T("page.demo.heading")));
            page.Children.Add(Body(Loc.T("page.demo.intro", DemoStages.SequenceSeconds, DemoSender.MaxMinutes, SCTelemetry.FeedPort)));
            page.Children.Add(BeforeYouWatch());
            demoButton = new Button
            {
                Content = Loc.T("page.demo.start"),
                Padding = new Thickness(14, 5, 14, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            PageStyle.Colour(demoButton, PageStyle.Accent);
            demoButton.Click += (s, e) => ToggleDemo();
            page.Children.Add(demoButton);
            demoPick = new ComboBox { Width = 320, Margin = new Thickness(0, 6, 0, 2), HorizontalAlignment = HorizontalAlignment.Left };
            demoPick.Items.Add(Loc.T("page.demo.whole", DemoStages.StageCount));
            for (int i = 0; i < DemoStages.StageCount; i++)
                demoPick.Items.Add(Loc.T("page.demo.test_only", i + 1, DemoStages.StageName(i)));
            demoPick.SelectedIndex = 0;
            demoPick.SelectionChanged += (s, e) =>
            {
                if (Demo != null) Demo.Hold = demoPick.SelectedIndex - 1;
            };
            page.Children.Add(demoPick);
            demoStatus = Body(Loc.T("page.demo.stopped"));
            page.Children.Add(demoStatus);
            // Sample-values banner: shown only while the demo runs, so nobody mistakes it for game data.
            banner = new TextBlock
            {
                Text = Loc.T("page.demo.banner"),
                Visibility = Visibility.Collapsed,
                Background = PageStyle.Amber,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 8, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            page.Children.Add(banner);
            page.Children.Add(Meters());

            stageBorders = new Border[DemoStages.StageCount];
            stageTitles = new TextBlock[DemoStages.StageCount];
            var cardGrid = new WrapPanel();
            for (int i = 0; i < DemoStages.StageCount; i++)
                cardGrid.Children.Add(stageBorders[i] = StageCard(i));
            page.Children.Add(cardGrid);
            UpdateStageCards(-1);
            // A demo started earlier may still run: SimHub can build this page again when you come back to it.
            if (Demo != null)
            {
                demoPick.SelectedIndex = Demo.Hold + 1;
                demoButton.Content = Loc.T("page.demo.stop");
            }
            return page;
        }

        /// Before you watch: the one step each output needs before the demo can move it. Without them a newcomer
        /// runs the demo and sees or feels nothing.
        Border BeforeYouWatch()
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = Loc.T("page.demo.before.heading"), FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Brushes.White });
            stack.Children.Add(ReadyLine(Loc.T("page.demo.before.hud.label"), Loc.T("page.demo.before.hud.needs"),
                Loc.T("page.demo.before.hud.link"), "3-hud-dash-studio"));
            stack.Children.Add(ReadyLine(Loc.T("page.demo.before.lights.label"), Loc.T("page.demo.before.lights.needs"),
                Loc.T("page.demo.before.lights.link"), "4-ambient-lights"));
            stack.Children.Add(ReadyLine(Loc.T("page.demo.before.shakers.label"), Loc.T("page.demo.before.shakers.needs", GamePacket.GameTitle),
                Loc.T("page.demo.before.shakers.link"), "5-bass-shakers-shakeit"));
            var card = Card(stack);
            card.Margin = new Thickness(0, 2, 0, 10);
            return card;
        }

        /// One line of Before you watch: the output in bold, what it needs, and a link to its Tutorial section.
        TextBlock ReadyLine(string output, string needs, string linkText, string anchor)
        {
            var line = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Soft, Margin = new Thickness(0, 6, 0, 0) };
            line.Inlines.Add(new Bold(new Run(output + ": ")) { Foreground = Brushes.White });
            line.Inlines.Add(new Run(needs + "  "));
            line.Inlines.Add(ToTutorial(linkText, anchor));
            return line;
        }

        /// Live meters: the values the demo is sending right now.
        WrapPanel Meters()
        {
            var meterRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            string[] meterNames = { Loc.T("page.demo.meter.speed"), Loc.T("page.demo.meter.gload"), Loc.T("page.demo.meter.shield"), Loc.T("page.demo.meter.hull") };
            double[] meterMax = { 300, 2.5, 1, 1 };
            meters = new ProgressBar[meterNames.Length];
            for (int m = 0; m < meterNames.Length; m++)
            {
                var cell = new StackPanel { Margin = new Thickness(0, 0, 18, 6) };
                cell.Children.Add(new TextBlock { Text = meterNames[m], Foreground = Brushes.White, FontSize = 12 });
                meters[m] = new ProgressBar { Width = 150, Height = 10, Minimum = 0, Maximum = meterMax[m], Foreground = PageStyle.Accent };
                cell.Children.Add(meters[m]);
                meterRow.Children.Add(cell);
            }
            return meterRow;
        }

        /// One stage's card: its name, what to watch, the values sent behind a small link, and a Try button.
        Border StageCard(int i)
        {
            DemoStage stage = DemoStages.Stage(i);
            var stack = new StackPanel();
            stageTitles[i] = new TextBlock
            {
                Text = Loc.T("page.demo.stage_title", i + 1, stage.Name),
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                Foreground = Brushes.White
            };
            stack.Children.Add(stageTitles[i]);
            stack.Children.Add(new TextBlock
            {
                Text = stage.Hint,
                TextWrapping = TextWrapping.Wrap,
                Foreground = PageStyle.Soft,
                Margin = new Thickness(0, 4, 0, 4)
            });
            // The exact values are for profile makers: hidden behind a small link. SimHub's own Expander style is a
            // full-width teal bar, too loud to repeat on ten cards.
            var values = new TextBlock
            {
                Text = stage.Expected,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                Foreground = PageStyle.Quiet,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
                Visibility = Visibility.Collapsed
            };
            var toggleText = new Run(Loc.T("page.demo.show_values"));
            var toggle = new Hyperlink(toggleText) { Foreground = PageStyle.Accent };
            toggle.Click += (s, e) =>
            {
                bool show = values.Visibility != Visibility.Visible;
                values.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                toggleText.Text = show ? Loc.T("page.demo.hide_values") : Loc.T("page.demo.show_values");
            };
            var toggleLine = new TextBlock { FontSize = 12 };
            toggleLine.Inlines.Add(toggle);
            stack.Children.Add(toggleLine);
            stack.Children.Add(values);
            var tryButton = new Button
            {
                Content = Loc.T("page.demo.try_stage"),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            tryButton.Click += (s, e) =>
            {
                demoPick.SelectedIndex = i + 1;
                if (Demo == null) ToggleDemo();
            };
            stack.Children.Add(tryButton);
            var card = Card(stack);
            card.Width = 330;
            card.Margin = new Thickness(0, 6, 10, 6);
            return card;
        }

        /// Live status: the bridge, four tiles, then the connection, hull and shields, and quantum drive panels.
        StackPanel LiveTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(Heading(Loc.T("page.live.heading")));
            page.Children.Add(BridgeCard());
            var tiles = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            tileConn = Tile(tiles, Loc.T("page.live.tile.connection"));
            tilePps = Tile(tiles, Loc.T("page.live.tile.pps"));
            tileHull = Tile(tiles, Loc.T("page.live.tile.hull"));
            tileShield = Tile(tiles, Loc.T("page.live.tile.shield"));
            page.Children.Add(tiles);
            // One collapsible panel per block. The fourth, SimHub's own reading, sits on the Build your own tab.
            page.Children.Add(LiveSection(0, Loc.T("page.live.section.connection"), true));
            page.Children.Add(LiveSection(1, Loc.T("page.live.section.health"), true));
            page.Children.Add(LiveSection(2, Loc.T("page.live.section.quantum"), true));
            return page;
        }

        /// The bridge: whether it runs, starting it with SimHub, opening its window, choosing where it is.
        Border BridgeCard()
        {
            var stack = new StackPanel();
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(new TextBlock { Text = Loc.T("page.bridge.label") + " ", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            bridgeStatus = new TextBlock { FontSize = 14, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
            line.Children.Add(bridgeStatus);
            stack.Children.Add(line);

            var auto = new CheckBox
            {
                Content = Loc.T("page.bridge.auto"),
                IsChecked = plugin.BridgeChoice.StartWithSimHub,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 8, 0, 0)
            };
            auto.Click += (s, e) =>
            {
                plugin.BridgeChoice.StartWithSimHub = auto.IsChecked == true;
                plugin.SaveBridgeChoice();
            };
            stack.Children.Add(auto);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var open = SmallButton(Loc.T("page.bridge.open"), PageStyle.Accent);
            open.Click += (s, e) =>
            {
                if (plugin.Bridge == null) return;
                bridgeMessage.Text = plugin.Bridge.Start(false) ?? "";
            };
            buttons.Children.Add(open);
            var choose = SmallButton(Loc.T("page.bridge.choose"), PageStyle.Idle);
            choose.Click += (s, e) =>
            {
                var pick = new Microsoft.Win32.OpenFileDialog
                {
                    Title = Loc.T("page.bridge.choose.title", BridgeLauncher.ExeName),
                    Filter = Loc.T("page.bridge.choose.filter", BridgeLauncher.ExeName),
                    FileName = BridgeLauncher.ExeName
                };
                if (pick.ShowDialog() == true)
                {
                    plugin.BridgeChoice.Path = pick.FileName;
                    plugin.SaveBridgeChoice();
                    bridgeMessage.Text = Loc.T("page.bridge.choose.saved", pick.FileName);
                }
            };
            buttons.Children.Add(choose);
            stack.Children.Add(buttons);
            bridgeMessage = new TextBlock { FontSize = 12, Foreground = PageStyle.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            stack.Children.Add(bridgeMessage);
            var card = Card(stack);
            card.Margin = new Thickness(0, 6, 0, 10);
            return card;
        }

        /// A collapsible panel around liveSections[i], the text that ShowDetails fills.
        Expander LiveSection(int i, string title, bool open)
        {
            liveSections[i] = new TextBlock
            {
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            return new Expander
            {
                Header = title,
                IsExpanded = open,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 8, 0, 0),
                Content = Card(liveSections[i])
            };
        }

        /// Build your own: every family of SCTelemetry values, where they come from, and what SimHub itself reads.
        StackPanel BuildYourOwnTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(Heading(Loc.T("page.build.heading")));
            page.Children.Add(Body(Loc.T("page.build.intro")));
            // One row per family of values, from the most used to the most technical.
            var featureRows = new StackPanel();
            AddFeatureRow(featureRows, Loc.T("page.build.warnings.title"), Loc.T("page.build.warnings.text"));
            AddFeatureRow(featureRows, Loc.T("page.build.timed.title"), Loc.T("page.build.timed.text"));
            AddFeatureRow(featureRows, Loc.T("page.build.theme.title"), Loc.T("page.build.theme.text"));
            AddFeatureRow(featureRows, Loc.T("page.build.values.title"), Loc.T("page.build.values.text"));
            AddFeatureRow(featureRows, Loc.T("page.build.connection.title"), Loc.T("page.build.connection.text"));
            page.Children.Add(Card(featureRows));
            page.Children.Add(Body(Loc.T("page.build.footer")));
            page.Children.Add(Link(Loc.T("page.build.source_link"),
                "https://github.com/cig-oss/starcitizen-sdk/blob/main/docs/telemetry-service.md"));
            page.Children.Add(LiveSection(3, Loc.T("page.live.section.simhub"), false));
            return page;
        }

        /// The title row: the logo and the plugin's name, and on the right the one-line status.
        DockPanel TitleRow()
        {
            var title = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Text = Loc.T("page.title", SCTelemetry.Version)
            };
            headerStatus = new TextBlock
            {
                FontSize = 13,
                Foreground = PageStyle.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Text = Loc.T("page.header.no_data")
            };
            var titleRow = new DockPanel { Margin = new Thickness(12, 10, 12, 0) };
            var mark = new Image { Source = Logo.Mark(), Height = 44, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(mark, Dock.Left);
            titleRow.Children.Add(mark);
            titleRow.Children.Add(title);

            // Header right: the live summary and the language selector. The selector is on every tab, saves the
            // choice in SimHub's plugin settings ("Language") and rebuilds the page in the chosen language at once.
            string[] languageCodes = Loc.Choices;
            var languagePick = new ComboBox { Width = 170, MinHeight = 26, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(languagePick, Loc.T("language.label"));
            for (int i = 0; i < languageCodes.Length; i++)
            {
                languagePick.Items.Add(Loc.LanguageName(languageCodes[i]));
                if (string.Equals(languageCodes[i], Loc.Choice, StringComparison.OrdinalIgnoreCase)) languagePick.SelectedIndex = i;
            }
            if (languagePick.SelectedIndex < 0) languagePick.SelectedIndex = 0;
            languagePick.SelectionChanged += (s, e) =>
            {
                if (languagePick.SelectedIndex < 0) return;
                string code = languageCodes[languagePick.SelectedIndex];
                if (string.Equals(code, Loc.Choice, StringComparison.OrdinalIgnoreCase)) return;
                plugin.LanguageChoice = code;
                BuildUi();
            };
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(headerStatus);
            right.Children.Add(new TextBlock
            {
                Text = Loc.T("language.label"),
                FontSize = 13,
                Foreground = PageStyle.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            });
            right.Children.Add(languagePick);
            DockPanel.SetDock(right, Dock.Right);
            titleRow.Children.Add(right);
            DockPanel.SetDock(titleRow, Dock.Top);
            return titleRow;
        }

        /// The sub-tabs: rounded pill buttons in the style of ATSR-Hub's, one page shown at a time. Adds the pill bar and
        /// the pages to the layout, and sets openTutorial.
        void AddTabs(DockPanel layout, TutorialPage tutorial, params (string Name, FrameworkElement View)[] tabs)
        {
            var pills = new Border[tabs.Length];
            var scrolls = new ScrollViewer[tabs.Length];
            var body = new Grid();
            Action<int> select = i =>
            {
                shownTab = i;
                for (int k = 0; k < tabs.Length; k++)
                {
                    scrolls[k].Visibility = k == i ? Visibility.Visible : Visibility.Collapsed;
                    pills[k].Background = k == i ? PageStyle.Accent : PageStyle.Idle;
                    ((TextBlock)pills[k].Child).Foreground = PageStyle.TextOn(pills[k].Background);
                }
            };
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 10, 10, 4) };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                pills[i] = Pill(tabs[i].Name);
                pills[i].MouseLeftButtonUp += (s, e) => select(index);
                bar.Children.Add(pills[i]);
                scrolls[i] = new ScrollViewer
                {
                    Content = tabs[i].View,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    // The tutorial scrolls its own text, so its list of sections stays in view.
                    VerticalScrollBarVisibility = tabs[i].View == tutorial ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
                    Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed
                };
                body.Children.Add(scrolls[i]);
            }
            select(Math.Min(shownTab, tabs.Length - 1));
            openTutorial = anchor =>
            {
                select(Array.FindIndex(tabs, tab => tab.View == tutorial));
                tutorial.OpenAnchor(anchor);
            };
            DockPanel.SetDock(bar, Dock.Top);
            layout.Children.Add(bar);
            layout.Children.Add(body);
        }

        /// One row of a card: a bold label and its explanation.
        static void AddFeatureRow(StackPanel into, string label, string text)
        {
            var row = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
            row.Children.Add(new TextBlock { Text = label, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            row.Children.Add(new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Foreground = PageStyle.Soft });
            into.Children.Add(row);
        }

        /// A link on its own line that opens one section of the Tutorial tab.
        TextBlock TutorialLink(string text, string anchor)
        {
            var tb = new TextBlock { FontSize = 13, Margin = new Thickness(0, 0, 0, 10) };
            tb.Inlines.Add(ToTutorial(text, anchor));
            return tb;
        }

        /// The link itself, to place inside a line of text.
        Hyperlink ToTutorial(string text, string anchor)
        {
            var link = new Hyperlink(new Run(text)) { Foreground = PageStyle.Accent };
            link.Click += (s, e) => { if (openTutorial != null) openTutorial(anchor); };
            return link;
        }

        static Button SmallButton(string text, Brush background)
        {
            var button = new Button
            {
                Content = text,
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 8, 0),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            PageStyle.Colour(button, background);
            return button;
        }

        /// A small value tile for the Live status tab; returns the TextBlock that shows the value.
        static TextBlock Tile(WrapPanel into, string label)
        {
            var value = new TextBlock { Text = "-", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = PageStyle.Muted });
            stack.Children.Add(value);
            var tile = Card(stack);
            tile.Width = 170;
            tile.Margin = new Thickness(0, 0, 10, 0);
            into.Children.Add(tile);
            return value;
        }

        /// A dark rounded panel around a block of content, the same look as the sub-tab pills.
        static Border Card(UIElement content)
        {
            return new Border
            {
                Background = PageStyle.Panel,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 6, 0, 10),
                Child = content
            };
        }

        static TextBlock Heading(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontWeight = FontWeights.Bold,
                FontSize = 15,
                Margin = new Thickness(0, 16, 0, 6),
                TextWrapping = TextWrapping.Wrap
            };
        }

        static TextBlock Body(string text)
        {
            return new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) };
        }

        void ToggleDemo()
        {
            if (Demo == null) StartDemo(); else StopDemo();
        }

        void StartDemo()
        {
            plugin.StartDemo(demoPick.SelectedIndex - 1);
            demoButton.Content = Loc.T("page.demo.stop");
            demoStatus.Text = Loc.T("page.demo.starting");
        }

        /// Stops the demo. 'why' is the line shown under the button.
        void StopDemo(string why = null)
        {
            plugin.StopDemo();
            demoButton.Content = Loc.T("page.demo.start");
            demoStatus.Text = why ?? Loc.T("page.demo.stopped");
            UpdateStageCards(-1);
        }

        /// The sentence under the demo button for a DemoSender.StopReason value, in the chosen language.
        /// DemoSender keeps its English sentences (the tests pin their start); only the page translates them.
        static string StopReasonText(string reason)
        {
            if (reason == null) return null;
            if (reason.StartsWith("Demo stopped: live game data", StringComparison.Ordinal)) return Loc.T("page.demo.stop.live");
            if (reason.StartsWith("Demo stopped after ", StringComparison.Ordinal)) return Loc.T("page.demo.stop.timeout", DemoSender.MaxMinutes);
            return reason;
        }

        static Border Pill(string text)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = PageStyle.Idle,
                Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13 }
            };
        }

        static TextBlock Link(string text, string url)
        {
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) };
            // Light teal, as in the tutorial: WPF's own link blue reads at 2.8 to 1 on the dark page.
            var link = new Hyperlink(new Run(text)) { NavigateUri = new Uri(url), Foreground = PageStyle.AccentLight };
            link.RequestNavigate += (s, e) =>
            {
                PageStyle.OpenInBrowser(e.Uri.AbsoluteUri);
                e.Handled = true;
            };
            tb.Inlines.Add(link);
            return tb;
        }

        /// Highlights the running stage card, shows the banner and moves the meters.
        void UpdateStageCards(int current)
        {
            if (stageBorders == null) return;
            // Only count as running once real packets arrive, so the banner never shows before data.
            bool running = DemoArrives(plugin.CurrentFeed);
            for (int i = 0; i < stageBorders.Length; i++)
            {
                bool on = i == current;
                stageBorders[i].BorderBrush = on ? PageStyle.Accent : null;
                stageBorders[i].BorderThickness = on ? new Thickness(2) : new Thickness(0);
                // On the quantum card, the NOW line also names the sub-phase (align, travel, cooldown) of the frame it sent.
                DemoFrame last = Demo != null ? Demo.Last : null;
                string phaseTag = on && last != null && last.Stage == i && last.Phase.Length > 0 ? ": " + Loc.T("demo.phase." + last.Phase) : "";
                stageTitles[i].Text = on && Demo != null
                    ? Loc.T("page.demo.stage_now", i + 1, DemoStages.StageName(i), phaseTag)
                    : Loc.T("page.demo.stage_title", i + 1, DemoStages.StageName(i));
            }
            banner.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            DemoFrame sent = Demo != null ? Demo.Last : null;
            if (running && sent != null)
            {
                meters[0].Value = sent.Speed;
                meters[1].Value = sent.GForce;
                meters[2].Value = sent.Shield;
                meters[3].Value = sent.Hull;
            }
            else
            {
                foreach (var m in meters) m.Value = 0;
            }
        }

        static string Show(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        static string Percent(double ratio) { return Show(ratio * 100.0, "0") + " %"; }
        static string YesNo(double flag) { return flag > 0.5 ? Loc.T("page.yes") : Loc.T("page.no"); }

        /// Lines up labels and values: label, value, label, value...
        static string Table(params string[] cells)
        {
            int width = cells.Where((cell, i) => i % 2 == 0).Max(label => label.Length) + 2;
            var lines = new StringBuilder();
            for (int i = 0; i < cells.Length; i += 2) lines.Append(cells[i].PadRight(width)).AppendLine(cells[i + 1]);
            return lines.ToString();
        }

        /// The value as SimHub itself hands it to profiles and dashboards.
        string FromSimHub(string property)
        {
            object value = pm?.GetPropertyValue(property);
            return value == null ? Loc.T("page.value.unknown") : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// What SimHub needs for the bass shakers: Star Citizen chosen as its game.
        string ShakersText()
        {
            return GameDefinition.IsSelected(pm?.GameName)
                ? Loc.T("page.shakers.ready")
                : Loc.T("page.shakers.silent", GamePacket.GameTitle);
        }

        void Refresh()
        {
            Feed feed = plugin.CurrentFeed;
            try
            {
                ShowDemo(feed);
                bridgeStatus.Text = plugin.Bridge == null ? Loc.T("page.bridge.stopped") : plugin.Bridge.Status();
                ShowTiles(feed);
                ShowDetails(feed);
            }
            catch (Exception problem)
            {
                // This runs on SimHub's own window thread: an error let through here would close SimHub.
                headerStatus.Text = Loc.T("page.error", problem.Message);
            }
        }

        /// The demo's data reaches SimHub: its frames arrive now. Banner, tile, header and status agree on it.
        bool DemoArrives(Feed feed)
        {
            return Demo != null && feed != null && feed.Connected && feed.Text("vehicle.state.name") == DemoFrame.VehicleName;
        }

        /// The demo runs but nothing of it arrived in three seconds.
        bool DemoFailed(Feed feed)
        {
            return Demo != null && !DemoArrives(feed) && Demo.SecondsRunning > 3;
        }

        void ShowDemo(Feed feed)
        {
            if (Demo == null || feed == null) return;
            // It stopped by itself: live game data arrived, or it ran too long.
            if (Demo.StoppedBecause != null)
            {
                StopDemo(StopReasonText(Demo.StoppedBecause));
                return;
            }
            if (DemoArrives(feed))
            {
                int st = Demo.Stage;
                demoStatus.Text = Demo.Hold >= 0
                    ? Loc.T("page.demo.running_hold", st + 1, DemoStages.StageName(st))
                    : Loc.T("page.demo.running_now", st + 1, DemoStages.StageCount, DemoStages.StageName(st));
                if (!GameDefinition.IsSelected(pm?.GameName))
                    demoStatus.Text += "\n" + Loc.T("page.demo.warn.shakers", GamePacket.GameTitle);
                UpdateStageCards(st);
            }
            else if (DemoFailed(feed))
            {
                demoStatus.Text = Loc.T("page.demo.failed", SCTelemetry.FeedPort);
            }
        }

        void ShowTiles(Feed feed)
        {
            bool connected = feed != null && feed.Connected;
            string rate = feed == null ? "0" : Show(feed.PacketsPerSec, "0");
            // The demo only counts as running once its data arrives, as on the Demo tab.
            bool demoArrives = DemoArrives(feed);
            // While the demo runs, the values here are its samples, not the game's: say so.
            tileConn.Text = feed == null ? Loc.T("page.tile.off") : demoArrives ? Loc.T("page.tile.demo") : connected ? Loc.T("page.tile.connected") : Loc.T("page.tile.waiting");
            tilePps.Text = rate;
            // Before the first frame every value reads 0: a dash, not a ship at 0 %.
            bool levels = feed != null && feed.HasFrame;
            tileHull.Text = levels ? Percent(feed.Number("derived.hull_ratio")) : "-";
            tileShield.Text = levels ? Percent(feed.Number("derived.shield_level")) : "-";
            headerStatus.Text = demoArrives ? Loc.T("page.header.demo_running", Demo.Stage + 1, DemoStages.StageCount)
                : DemoFailed(feed) ? Loc.T("page.header.demo_failed")
                : Demo != null ? Loc.T("page.header.demo_starting")
                : connected ? Loc.T("page.header.connected", rate) : Loc.T("page.header.no_data");
        }

        /// Fills the panels: connection, health and quantum drive on Live status; SimHub's own reading on Build your own.
        void ShowDetails(Feed feed)
        {
            liveSections[3].Text = Table(
                "SCTelemetry.derived.hull_low", FromSimHub("SCTelemetry.derived.hull_low"),
                "SCTelemetry.vehicle.state.health", FromSimHub("SCTelemetry.vehicle.state.health"));
            if (feed == null)
            {
                liveSections[0].Text = Loc.T("page.details.stopped");
                liveSections[1].Text = liveSections[2].Text = "";
                return;
            }
            const string drive = "vehicle.state.quantum_travel.";
            liveSections[0].Text = Table(
                Loc.T("page.details.receiver"), plugin.ReceiverStatus,
                Loc.T("page.details.shakers"), ShakersText(),
                Loc.T("page.details.frames_received"), Show(feed.PacketsTotal, "0"),
                Loc.T("page.details.frames_unreadable"), Show(feed.ParseErrors, "0"));
            if (!feed.HasFrame)
            {
                liveSections[1].Text = liveSections[2].Text = Loc.T("page.details.no_data_yet");
                return;
            }
            liveSections[1].Text = Table(
                Loc.T("page.details.hull"), Percent(feed.Number("derived.hull_ratio")),
                Loc.T("page.details.hull_low"), YesNo(feed.Number("derived.hull_low")),
                Loc.T("page.details.shield"), Percent(feed.Number("derived.shield_level")),
                Loc.T("page.details.hit_shield"), YesNo(feed.Number("derived.hit_shield")),
                Loc.T("page.details.hit_hull"), YesNo(feed.Number("derived.hit_hull")),
                Loc.T("page.details.downed"), YesNo(feed.Number("derived.downed")));
            string stateCode = feed.Text(drive + "state");
            string state = "";
            const string statePrefix = "QUANTUM_TRAVEL_STATE_";
            if (stateCode.StartsWith(statePrefix, StringComparison.Ordinal))
            {
                // Known states are shown in the chosen language; an unknown one keeps the game's name, cleaned up.
                string key = "page.quantum.state." + stateCode.Substring(statePrefix.Length).ToLowerInvariant();
                string translated = Loc.T(key);
                state = translated == key ? stateCode.Substring(statePrefix.Length).Replace('_', ' ').ToLowerInvariant() : translated;
            }
            liveSections[2].Text = Table(
                Loc.T("page.details.state"), state.Length == 0 ? "-" : state,
                Loc.T("page.details.spool"), Percent(feed.Number(drive + "spool_ratio")),
                Loc.T("page.details.calibration"), Percent(feed.Number(drive + "calibration_ratio")),
                Loc.T("page.details.eta"), Show(feed.Number(drive + "eta_seconds"), "0"),
                Loc.T("page.details.distance"), Show(feed.Number(drive + "remaining_distance_m") / 1000.0, "#,0") + " km");
        }
    }
}
