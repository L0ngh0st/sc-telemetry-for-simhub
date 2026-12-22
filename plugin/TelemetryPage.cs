// TelemetryPage - the plugin's own page in SimHub's left-hand menu (the vertical tab bar).
// Five tabs: Start here, Tutorial (TutorialPage.cs), Demo, Live status, Build your own. Refreshes 4 times a second while open.
//
// Demo: a built-in sample feed sent to our own UDP port, so the SCTelemetry.* properties move without the
// game. It drives no motion output and sends nothing to the game.
using SimHub.Plugins;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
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
        readonly TextBlock demoStatus;
        readonly Button demoButton;
        readonly DispatcherTimer refreshTimer;
        DemoSender demo;
        Border[] stageBorders;
        TextBlock[] stageTitles;
        ProgressBar[] meters;
        TextBlock banner;
        TextBlock headerStatus;
        TextBlock tileConn, tilePps, tileHull, tileShield;
        TextBlock bridgeStatus, bridgeMessage;
        ComboBox demoPick;
        long demoBase;
        DateTime demoStart;
        /// Opens the Tutorial tab at a section, by its anchor. Set once the tabs exist.
        Action<string> openTutorial;

        public TelemetryPage(SCTelemetry plugin, PluginManager pm)
        {
            this.plugin = plugin;
            this.pm = pm;

            // One sub-tab per job. The Tutorial tab builds itself.
            var startPage = new StackPanel { Margin = new Thickness(16) };
            var demoPage = new StackPanel { Margin = new Thickness(16) };
            var livePage = new StackPanel { Margin = new Thickness(16) };
            var featuresPage = new StackPanel { Margin = new Thickness(16) };
            var page = startPage;

            var steps = new StackPanel();
            steps.Children.Add(new TextBlock { Text = "Get started", FontWeight = FontWeights.Bold, FontSize = 15, Foreground = Brushes.White });
            steps.Children.Add(new TextBlock { Text = "1. In Star Citizen: Options > Comms, FOIP, VR & Head Tracking > Game Telemetry = Yes.", Margin = new Thickness(0, 6, 0, 2), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            steps.Children.Add(new TextBlock { Text = "2. Try it without the game: open the Demo tab and press Start demo. Each stage card shows what should happen.", Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            steps.Children.Add(new TextBlock { Text = "3. Import a ready-made profile (listed below), then run the demo again to see or feel it.", Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            steps.Children.Add(new TextBlock { Text = "4. For live data: the bridge (" + BridgeLauncher.ExeName + ", in the SimHub folder) starts with SimHub, in the tray. Check the Live status tab.", Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            foreach (var child in steps.Children)
            {
                var tb = child as TextBlock;
                if (tb != null && tb.FontSize < 15) tb.FontSize = 14;
            }
            page.Children.Add(Card(steps));
            page.Children.Add(Body(
                "Unofficial: not made or endorsed by RSI or Cloud Imperium Games. It only reads the game's telemetry; nothing is sent to the game."));

            page.Children.Add(Heading("Ready-made profiles"));
            var profileRows = new StackPanel();
            AddFeatureRow(profileRows, "Ambient lights: SC Telemetry - ambient warnings",
                "Four effects for an LED strip, each with its own on/off switch. Hit: solid red while the hit warning is on. " +
                "Missile: amber wave, one cycle per second. Quantum: teal fades in while the drive aligns, a slow teal wave while " +
                "it travels, teal fades out as it cools down. Explosion: one white flash, then a fireball that dies to dark, when you die " +
                "or the hull reaches zero. The strip keeps its ambient light the rest of the time.");
            profileRows.Children.Add(TutorialLink("How to import it: Tutorial, 4. Ambient lights", "4-ambient-lights"));
            AddFeatureRow(profileRows, "ShakeIt Bass Shakers: SC Telemetry - default (all effects off)",
                "Fourteen effects in three groups: Movements, Fights feedback, Ship alerts. Every effect starts off and at low gain. " +
                "Switch on one at a time. The levels are not yet checked against live flight data.");
            profileRows.Children.Add(TutorialLink("How to import it: Tutorial, 5. Bass shakers", "5-bass-shakers-shakeit"));
            AddFeatureRow(profileRows, "Dashboard: SC Telemetry",
                "A ship HUD with five tabs: Main, Systems, Quantum, Flight, Combat. It draws the ship you fly (88 models) in its maker's colour, " +
                "warns of missiles, shows which side was hit, and turns red as the hull fails. Open it in SimHub, on a second screen or on a phone.");
            profileRows.Children.Add(TutorialLink("How to import it: Tutorial, 3. HUD", "3-hud-dash-studio"));
            // The dashboard's one setting sits under the dashboard it changes.
            profileRows.Children.Add(new TextBlock
            {
                Text = "Theme: the main colour and the ship drawing. Amber and red warnings look the same in every theme.",
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4),
                Foreground = new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6))
            });
            string[][] themes = Themes.Choices();
            var themePick = new ComboBox { Width = 320, MinHeight = 32, Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(themePick, "Dashboard theme");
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
            profileRows.Children.Add(themePick);
            page.Children.Add(Card(profileRows));
            page.Children.Add(Body("The profile files are in the profiles folder of the download."));

            page.Children.Add(Heading("Motion platforms"));
            page.Children.Add(Body(
                "Not supported yet. The plugin drives no motion output, and no motion platform profile is included."));

            page = demoPage;
            page.Children.Add(Heading("Demo"));
            page.Children.Add(Body(
                "Plays a sample flight in ten stages, " + DemoSender.SequenceSeconds + " seconds in all, so you can watch the HUD, " +
                "the lights and the shakers react without the game. Each card says what to watch. Use it with the game closed: live game " +
                "data and the demo arrive on the same port, " + SCTelemetry.FeedPort + ", and mix."));
            demoButton = new Button
            {
                Content = "Start demo",
                Padding = new Thickness(14, 5, 14, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = PillSelected,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            demoButton.Click += (s, e) => ToggleDemo();
            page.Children.Add(demoButton);
            demoPick = new ComboBox { Width = 320, Margin = new Thickness(0, 6, 0, 2), HorizontalAlignment = HorizontalAlignment.Left };
            demoPick.Items.Add("Whole sequence (all 10 stages)");
            for (int i = 0; i < DemoSender.StageCount; i++)
                demoPick.Items.Add("Test only: " + (i + 1) + ". " + DemoSender.StageName(i));
            demoPick.SelectedIndex = 0;
            demoPick.SelectionChanged += (s, e) =>
            {
                if (demo != null) demo.Hold = demoPick.SelectedIndex - 1;
            };
            page.Children.Add(demoPick);
            demoStatus = Body("Demo: stopped");
            page.Children.Add(demoStatus);
            // Sample-values banner: shown only while the demo runs, so nobody mistakes it for game data.
            banner = new TextBlock
            {
                Text = "SAMPLE VALUES, NOT GAME DATA",
                Visibility = Visibility.Collapsed,
                Background = Frozen(Color.FromRgb(0xF2, 0xB1, 0x34)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 8, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            page.Children.Add(banner);

            // Live meters: the values the demo is sending right now.
            var meterRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            string[] meterNames = { "Speed", "G-load", "Shield", "Hull" };
            double[] meterMax = { 300, 2.5, 1, 1 };
            meters = new ProgressBar[meterNames.Length];
            for (int m = 0; m < meterNames.Length; m++)
            {
                var cell = new StackPanel { Margin = new Thickness(0, 0, 18, 6) };
                cell.Children.Add(new TextBlock { Text = meterNames[m], Foreground = Brushes.White, FontSize = 12 });
                meters[m] = new ProgressBar { Width = 150, Height = 10, Minimum = 0, Maximum = meterMax[m], Foreground = PillSelected };
                cell.Children.Add(meters[m]);
                meterRow.Children.Add(cell);
            }
            page.Children.Add(meterRow);

            // One card per stage: name, what to feel, expected values, and a Try button.
            stageBorders = new Border[DemoSender.StageCount];
            stageTitles = new TextBlock[DemoSender.StageCount];
            var cardGrid = new WrapPanel();
            for (int i = 0; i < DemoSender.StageCount; i++)
            {
                int index = i;
                var stack = new StackPanel();
                var stageTitle = new TextBlock
                {
                    Text = (i + 1) + ". " + DemoSender.StageName(i),
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = Brushes.White
                };
                stageTitles[i] = stageTitle;
                stack.Children.Add(stageTitle);
                stack.Children.Add(new TextBlock
                {
                    Text = DemoSender.StageHint(i),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6)),
                    Margin = new Thickness(0, 4, 0, 4)
                });
                // The exact values are for profile makers: hidden behind a small link. SimHub's own Expander style is a
                // full-width teal bar, too loud to repeat on ten cards.
                var values = new TextBlock
                {
                    Text = DemoSender.StageExpected(i),
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8E, 0x95, 0x9E)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0),
                    Visibility = Visibility.Collapsed
                };
                var toggleText = new Run("Show the values sent");
                var toggle = new Hyperlink(toggleText) { Foreground = PillSelected };
                toggle.Click += (s, e) =>
                {
                    bool show = values.Visibility != Visibility.Visible;
                    values.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                    toggleText.Text = show ? "Hide the values sent" : "Show the values sent";
                };
                var toggleLine = new TextBlock { FontSize = 12 };
                toggleLine.Inlines.Add(toggle);
                stack.Children.Add(toggleLine);
                stack.Children.Add(values);
                var tryButton = new Button
                {
                    Content = "Try this stage",
                    Padding = new Thickness(10, 3, 10, 3),
                    Margin = new Thickness(0, 6, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                tryButton.Click += (s, e) =>
                {
                    demoPick.SelectedIndex = index + 1;
                    if (demo == null) ToggleDemo();
                };
                stack.Children.Add(tryButton);
                stageBorders[i] = Card(stack);
                stageBorders[i].Width = 330;
                stageBorders[i].Margin = new Thickness(0, 6, 10, 6);
                cardGrid.Children.Add(stageBorders[i]);
            }
            page.Children.Add(cardGrid);
            UpdateStageCards(-1);

            page = livePage;
            page.Children.Add(Heading("Live status"));
            page.Children.Add(BridgeCard());
            var tiles = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            tileConn = Tile(tiles, "Connection");
            tilePps = Tile(tiles, "Frames a second");
            tileHull = Tile(tiles, "Hull");
            tileShield = Tile(tiles, "Shield");
            page.Children.Add(tiles);
            // One collapsible category per block. The last one, SimHub's own reading, sits on the Build your own tab.
            string[] liveTitles = { "Connection", "Hull and shields", "Quantum drive", "Check what SimHub sees" };
            bool[] liveOpen = { true, true, true, false };
            Expander simHubCheck = null;
            for (int i = 0; i < liveSections.Length; i++)
            {
                liveSections[i] = new TextBlock
                {
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 13,
                    TextWrapping = TextWrapping.NoWrap,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                var panel = new Expander
                {
                    Header = liveTitles[i],
                    IsExpanded = liveOpen[i],
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 8, 0, 0),
                    Content = Card(liveSections[i])
                };
                if (i == 3) simHubCheck = panel; else page.Children.Add(panel);
            }

            page = featuresPage;
            page.Children.Add(Heading("Build your own"));
            page.Children.Add(Body(
                "For making your own dashboard, lights or shaker effects from Star Citizen data. Each value below is a SimHub " +
                "property: type SCTelemetry in any SimHub property picker to find it. The ready-made profiles on Start here use the same values."));
            // One row per family of values, from the most used to the most technical.
            var featureRows = new StackPanel();
            AddFeatureRow(featureRows, "Ready-made warnings",
                "SCTelemetry.derived.*: hull_ratio, hull_low, shield_level, has_shields, hit_shield, hit_hull, hit_damage_shield, " +
                "hit_damage_hull, hit_annunciator_active, missile_warning_active, dead, downed. Worked out by the bridge, ready to bind.");
            AddFeatureRow(featureRows, "Timed effects",
                "SCTelemetry.Explosion, Hit, Jump run once from 0 to 1 (4 s, 1.2 s, 1 s), so an effect lasts longer than the one frame " +
                "that started it. HitHull says the hit reached the hull; HitSide says front, back, left or right.");
            AddFeatureRow(featureRows, "Dashboard theme",
                "SCTelemetry.Theme: origin, rsi, aegis, anvil, drake, crusader, misc or default. Follows the ship, or the theme picked on Start here.");
            AddFeatureRow(featureRows, "Every game value",
                "SCTelemetry.<path> for every field the game sends, about 20 times a second, for example SCTelemetry.vehicle.state.health. " +
                "Yes or no values read 1 or 0; names, such as a quantum drive state, are text. A list gives .count and its first items .0 to .7.");
            AddFeatureRow(featureRows, "Connection",
                "SCTelemetry.Connected is 1 while data arrives. Use it to dim a dashboard when the game is not sending.");
            page.Children.Add(Card(featureRows));
            page.Children.Add(Body(
                "Test without the game: the Demo tab moves all of these values. Every name, with its type, is in docs\\PROPERTIES.md of the download."));
            page.Children.Add(Link("Where the values come from: Star Citizen telemetry service (SDK documentation)",
                "https://github.com/cig-oss/starcitizen-sdk/blob/main/docs/telemetry-service.md"));
            page.Children.Add(simHubCheck);

            // Rounded pill buttons in the style of ATSR-Hub's sub-tabs, one page shown at a time.
            var tutorial = new TutorialPage();
            var views = new FrameworkElement[] { startPage, tutorial, demoPage, livePage, featuresPage };
            var names = new[] { "\u2302  Start here", "\u2630  Tutorial", "\u25B6  Demo", "\u25C9  Live status", "\u2692  Build your own" };
            var pills = new Border[views.Length];
            var scrolls = new ScrollViewer[views.Length];
            var body = new Grid();
            Action<int> select = null;
            select = i =>
            {
                for (int k = 0; k < views.Length; k++)
                {
                    scrolls[k].Visibility = k == i ? Visibility.Visible : Visibility.Collapsed;
                    pills[k].Background = k == i ? PillSelected : PillIdle;
                }
            };
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 10, 10, 4) };
            for (int i = 0; i < views.Length; i++)
            {
                int index = i;
                pills[i] = Pill(names[i]);
                pills[i].MouseLeftButtonUp += (s, e) => select(index);
                bar.Children.Add(pills[i]);
                scrolls[i] = new ScrollViewer
                {
                    Content = views[i],
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    // The tutorial scrolls its own text, so its list of sections stays in view.
                    VerticalScrollBarVisibility = views[i] == tutorial ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
                    Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed
                };
                body.Children.Add(scrolls[i]);
            }
            select(0);
            openTutorial = anchor =>
            {
                select(Array.IndexOf(views, tutorial));
                tutorial.OpenAnchor(anchor);
            };
            var title = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Text = "SC Telemetry  " + SCTelemetry.Version + "   (unofficial community plugin)"
            };
            headerStatus = new TextBlock
            {
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xA8)),
                VerticalAlignment = VerticalAlignment.Center,
                Text = "No data"
            };
            var titleRow = new DockPanel { Margin = new Thickness(12, 10, 12, 0) };
            DockPanel.SetDock(headerStatus, Dock.Right);
            titleRow.Children.Add(headerStatus);
            var mark = new Image { Source = Logo.Mark(), Height = 44, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(mark, Dock.Left);
            titleRow.Children.Add(mark);
            titleRow.Children.Add(title);
            var layout = new DockPanel();
            DockPanel.SetDock(titleRow, Dock.Top);
            DockPanel.SetDock(bar, Dock.Top);
            layout.Children.Add(titleRow);
            layout.Children.Add(bar);
            layout.Children.Add(body);
            Content = layout;

            refreshTimer = new DispatcherTimer(TimeSpan.FromSeconds(0.25), DispatcherPriority.Background, (s, e) => Refresh(), Dispatcher);
            refreshTimer.Stop();
            IsVisibleChanged += (s, e) =>
            {
                refreshTimer.IsEnabled = IsVisible;
                if (IsVisible) Refresh();
            };
            Unloaded += (s, e) => StopDemo();
        }

        /// A dark rounded panel around a block of content, the same look as the sub-tab pills.
        static void AddFeatureRow(StackPanel into, string label, string text)
        {
            var row = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
            row.Children.Add(new TextBlock { Text = label, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            row.Children.Add(new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6)) });
            into.Children.Add(row);
        }

        /// The bridge: whether it runs, starting it with SimHub, opening its window, choosing where it is.
        Border BridgeCard()
        {
            var stack = new StackPanel();
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(new TextBlock { Text = "Bridge: ", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            bridgeStatus = new TextBlock { FontSize = 14, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
            line.Children.Add(bridgeStatus);
            stack.Children.Add(line);

            var auto = new CheckBox
            {
                Content = "Start the bridge with SimHub, in the tray, and stop it when SimHub closes",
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
            var open = SmallButton("Open the bridge window", PillSelected);
            open.Click += (s, e) =>
            {
                if (plugin.Bridge == null) return;
                bridgeMessage.Text = plugin.Bridge.Start(false) ?? "";
            };
            buttons.Children.Add(open);
            var choose = SmallButton("Choose where it is\u2026", PillIdle);
            choose.Click += (s, e) =>
            {
                var pick = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Where is " + BridgeLauncher.ExeName + "?",
                    Filter = "SC Telemetry bridge|" + BridgeLauncher.ExeName,
                    FileName = BridgeLauncher.ExeName
                };
                if (pick.ShowDialog() == true)
                {
                    plugin.BridgeChoice.Path = pick.FileName;
                    plugin.SaveBridgeChoice();
                    bridgeMessage.Text = "Saved. The bridge is taken from " + pick.FileName;
                }
            };
            buttons.Children.Add(choose);
            stack.Children.Add(buttons);
            bridgeMessage = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xA8)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            stack.Children.Add(bridgeMessage);
            var card = Card(stack);
            card.Margin = new Thickness(0, 6, 0, 10);
            return card;
        }

        /// A link that opens one section of the Tutorial tab.
        TextBlock TutorialLink(string text, string anchor)
        {
            var tb = new TextBlock { FontSize = 13, Margin = new Thickness(0, 0, 0, 10) };
            var link = new Hyperlink(new Run(text)) { Foreground = PillSelected };
            link.Click += (s, e) => { if (openTutorial != null) openTutorial(anchor); };
            tb.Inlines.Add(link);
            return tb;
        }

        static Button SmallButton(string text, Brush background)
        {
            return new Button
            {
                Content = text,
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 8, 0),
                Background = background,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        /// A small value tile for the Live status tab; returns the TextBlock that shows the value.
        static TextBlock Tile(WrapPanel into, string label)
        {
            var value = new TextBlock { Text = "-", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xA8)) });
            stack.Children.Add(value);
            var tile = Card(stack);
            tile.Width = 170;
            tile.Margin = new Thickness(0, 0, 10, 0);
            into.Children.Add(tile);
            return value;
        }

        static Border Card(UIElement content)
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x26, 0x28, 0x2C)),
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
            if (demo == null) StartDemo(); else StopDemo();
        }

        void StartDemo()
        {
            demoBase = plugin.CurrentFeed == null ? 0 : plugin.CurrentFeed.PacketsTotal;
            demoStart = DateTime.UtcNow;
            demo = new DemoSender(SCTelemetry.FeedPort);
            demo.Hold = demoPick.SelectedIndex - 1;
            demo.Start();
            demoButton.Content = "Stop demo";
            demoStatus.Text = "Demo: starting, checking that sample data arrives...";
        }

        /// Frames per second above which the demo (20 a second) is not alone on the port.
        const double LiveMixRate = 30;

        static readonly Brush PillSelected =Frozen(Color.FromRgb(0x1F, 0xA8, 0x9E));
        static readonly Brush PillIdle = Frozen(Color.FromRgb(0x3A, 0x3D, 0x42));

        static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        static Border Pill(string text)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = PillIdle,
                Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13 }
            };
        }

        static TextBlock Link(string text, string url)
        {
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) };
            var link = new Hyperlink(new Run(text)) { NavigateUri = new Uri(url) };
            link.RequestNavigate += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception) { }
                e.Handled = true;
            };
            tb.Inlines.Add(link);
            return tb;
        }

        void StopDemo()
        {
            if (demo != null) demo.Stop();
            demo = null;
            demoButton.Content = "Start demo";
            demoStatus.Text = "Demo: stopped";
            UpdateStageCards(-1);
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
                stageBorders[i].BorderBrush = on ? PillSelected : null;
                stageBorders[i].BorderThickness = on ? new Thickness(2) : new Thickness(0);
                // On the quantum card, the NOW line also names the sub-phase (Align, Travel, Cool down).
                string phaseTag = on && demo != null && i == 1 && demo.QuantumPhase.Length > 0 ? ": " + demo.QuantumPhase : "";
                stageTitles[i].Text = (i + 1) + ". " + DemoSender.StageName(i) + (on && demo != null ? "   -  NOW" + phaseTag : "");
            }
            banner.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            if (running)
            {
                meters[0].Value = demo.LastSpeed;
                meters[1].Value = demo.LastGForce;
                meters[2].Value = demo.LastShield;
                meters[3].Value = demo.LastHull;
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
        static string YesNo(double flag) { return flag > 0.5 ? "yes" : "no"; }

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
            return value == null ? "SimHub does not know it" : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        void Refresh()
        {
            Feed feed = plugin.CurrentFeed;
            try
            {
                ShowDemo(feed);
                bridgeStatus.Text = plugin.Bridge == null ? "The plugin is stopped" : plugin.Bridge.Status();
                ShowTiles(feed);
                ShowDetails(feed);
            }
            catch (Exception problem)
            {
                // This runs on SimHub's own window thread: an error let through here would close SimHub.
                headerStatus.Text = "Page error: " + problem.Message;
            }
        }

        /// The demo's data reaches SimHub: ten packets since it started. Banner, tile, header and status agree on it.
        bool DemoArrives(Feed feed)
        {
            return demo != null && feed != null && feed.PacketsTotal - demoBase >= 10;
        }

        /// The demo runs but nothing of it arrived in three seconds.
        bool DemoFailed(Feed feed)
        {
            return demo != null && !DemoArrives(feed) && (DateTime.UtcNow - demoStart).TotalSeconds > 3;
        }

        void ShowDemo(Feed feed)
        {
            if (demo == null || feed == null) return;
            if (DemoArrives(feed))
            {
                int st = demo.Stage;
                string mode = demo.Hold >= 0 ? "Holding stage " + (st + 1) + " on repeat (test only). " : "Now stage " + (st + 1) + " of " + DemoSender.StageCount + ". ";
                demoStatus.Text = "Demo running: sample data is reaching SimHub. " + mode + DemoSender.StageName(st) + ".";
                // The demo sends 20 frames a second; more means the game's live data arrives too, through the bridge.
                if (feed.PacketsPerSec > LiveMixRate)
                    demoStatus.Text += "\nLive game data is arriving too, and it mixes with the demo. Stop the demo while you play.";
                UpdateStageCards(st);
            }
            else if (DemoFailed(feed))
            {
                demoStatus.Text = "Demo failed: no sample data arrived on 127.0.0.1:" + SCTelemetry.FeedPort +
                    ". Another program may use that port. Stop the demo and check the SimHub log.";
            }
        }

        void ShowTiles(Feed feed)
        {
            bool connected = feed != null && feed.Connected;
            string rate = feed == null ? "0" : Show(feed.PacketsPerSec, "0");
            // The demo only counts as running once its data arrives, as on the Demo tab.
            bool demoArrives = DemoArrives(feed);
            // While the demo runs, the values here are its samples, not the game's: say so.
            tileConn.Text = feed == null ? "Off" : demoArrives ? "Demo" : connected ? "Connected" : "Waiting";
            tilePps.Text = rate;
            tileHull.Text = feed == null ? "-" : Percent(feed.Number("derived.hull_ratio"));
            tileShield.Text = feed == null ? "-" : Percent(feed.Number("derived.shield_level"));
            headerStatus.Text = demoArrives ? "Demo running, stage " + (demo.Stage + 1) + " of " + DemoSender.StageCount
                : DemoFailed(feed) ? "Demo failed: no sample data"
                : demo != null ? "Demo starting"
                : connected ? "Connected  " + rate + " packets/s" : "No data";
        }

        /// Fills the panels: connection, health and quantum drive on Live status; SimHub's own reading on Build your own.
        void ShowDetails(Feed feed)
        {
            liveSections[3].Text = Table(
                "SCTelemetry.derived.hull_low", FromSimHub("SCTelemetry.derived.hull_low"),
                "SCTelemetry.vehicle.state.health", FromSimHub("SCTelemetry.vehicle.state.health"));
            if (feed == null)
            {
                liveSections[0].Text = "The plugin is stopped.";
                liveSections[1].Text = liveSections[2].Text = "";
                return;
            }
            const string drive = "vehicle.state.quantum_travel.";
            liveSections[0].Text = Table(
                "Receiver", feed.Status,
                "Frames received", Show(feed.PacketsTotal, "0"),
                "Frames it could not read", Show(feed.ParseErrors, "0"));
            liveSections[1].Text = Table(
                "Hull", Percent(feed.Number("derived.hull_ratio")),
                "Hull low", YesNo(feed.Number("derived.hull_low")),
                "Shield", Percent(feed.Number("derived.shield_level")),
                "Shield hit", YesNo(feed.Number("derived.hit_shield")),
                "Hull hit", YesNo(feed.Number("derived.hit_hull")),
                "Downed", YesNo(feed.Number("derived.downed")));
            string state = feed.Text(drive + "state").Replace("QUANTUM_TRAVEL_STATE_", "").Replace('_', ' ').ToLowerInvariant();
            liveSections[2].Text = Table(
                "State", state.Length == 0 ? "-" : state,
                "Spool", Percent(feed.Number(drive + "spool_ratio")),
                "Calibration", Percent(feed.Number(drive + "calibration_ratio")),
                "Seconds to arrival", Show(feed.Number(drive + "eta_seconds"), "0"),
                "Distance to go", Show(feed.Number(drive + "remaining_distance_m") / 1000.0, "#,0") + " km");
        }
    }

    /// Sends a 20 Hz sample feed to our own UDP port: ten stages in a loop, five seconds each and
    /// twenty for the quantum jump, or one stage held on repeat. The JSON has the same shape as the bridge's.
    sealed class DemoSender
    {
        readonly int port;
        readonly Stopwatch clock = Stopwatch.StartNew();
        System.Threading.Timer timer;
        UdpClient client;
        long sequence;
        public volatile int Stage;
        /// -1 = run the whole sequence; 0..9 = hold one stage on repeat (test only).
        public volatile int Hold = -1;
        /// Last values sent, so the page can show the meters move.
        public double LastSpeed, LastGForce, LastShield, LastHull;
        /// Sub-phase of the quantum jump (stage 2) right now: "Align", "Travel", "Cool down", or "" outside stage 2.
        public volatile string QuantumPhase = "";

        static readonly string[] Expected =
        {
            "speed 0 to 200, G-load 1.0 to 1.3, stick resistance 0.2",
            "Align 0 to 6 s: spool 0 to 1, boost 0.5. Travel 6 to 14 s: boost 1.0, eta counting down from 8. Cool down 14 to 20 s: spool 1 to 0.",
            "missile warning on, speed 250",
            "stick resistance 0.1 to 0.9, G-load 1.0 to 2.5",
            "two one-frame hits: front and hull at 0 s (shield 0.5, hull 0.8), left shield at 2 s (shield 0.4). Hit warning on for 4 s",
            "gunfire bursts at 0.6",
            "shield 0.5 down to 0.15",
            "hull 0.3, hull-low on",
            "hull 0.3 down to 0 in 4 s, hit warning on, stick shaker 1.0, then the explosion",
            "downed at 0 s, dead at 3.5 s, one frame each: the explosion runs 0 to 1 in 4 s"
        };

        public static string StageExpected(int i) { return i >= 0 && i < StageCount ? Expected[i] : ""; }

        public const int StageCount = 10;
        const double StageSeconds = 5.0;
        /// The bridge's default hull-low limit (sc_official_bridge.HULL_LOW). check_paths.py compares the two.
        const double HullLow = 0.40;
        /// When the pilot dies in the Death stage. Later than the end of the Ship destruction explosion (4 s from 4 s
        /// into the stage before), or the plugin would fold the death into that explosion and play none.
        const double DeadAt = 3.5;
        const double AlignSeconds = 6.0, TravelSeconds = 8.0, CoolSeconds = 6.0;
        const double JumpSeconds = AlignSeconds + TravelSeconds + CoolSeconds;
        public const int SequenceSeconds = (int)((StageCount - 1) * StageSeconds + JumpSeconds);
        int lastHold = -1;
        // Where the previous frame was, so a one-frame event is sent exactly once, as the bridge does.
        int prevStage = -1;
        double prevU;

        /// The quantum jump has three phases to watch, so it lasts longer than the other stages.
        static double Length(int stage) { return stage == 1 ? JumpSeconds : StageSeconds; }

        static readonly string[] Names =
        {
            "Take-off", "Quantum jump", "Enemy alert", "Flight moves", "Hit taken", "Hit given",
            "Low shield", "Low hull", "Ship destruction", "Death"
        };

        // What to watch with the ready-made profiles. Shaker effects are named as in the ShakeIt profile; all start off.
        static readonly string[] Hints =
        {
            "HUD: the speed climbs from rest. Shakers: Speed rumble and G-load grow. The lights keep your ambient colour.",
            "Align (6 s): the HUD ring fills, the strip fades in teal. Travel (8 s): one white flash on the HUD, the centre counts " +
                "down, a slow teal wave on the strip, Boost push on the shakers. Cool down (6 s): the teal fades out.",
            "HUD: amber brackets pulse. Strip: an amber wave, one per second. Shakers: Missile warning.",
            "Shakers: Manoeuvre resistance and G-load swing back and forth. The HUD's G-load moves with them.",
            "HUD: the front lights up, then the left. Strip: solid red while the hit warning lasts, 4 s. " +
                "Shakers: Hull hit, then Shield hit, and Hit warning.",
            "Shakers: Gunfire, in short bursts.",
            "HUD: the shield falls to 15 percent. Shakers: Shield drop grows as the shield falls.",
            "HUD: hull at 30 percent, and the whole HUD turns red. Shakers: Hull low pulse, steady.",
            "HUD: the hit warning flashes and the hull runs to 0, then the ship explodes. Strip: red for the hit warning, then one " +
                "white flash, a fireball, then dark. Shakers: Stick shaker at full, and Hit warning.",
            "Downed, then dead at 3.5 s: the explosion plays again. Shakers: Downed, a short jolt, then Dead, fading over 4 s."
        };

        public static string StageName(int i) { return i >= 0 && i < StageCount ? Names[i] : "Starting"; }
        public static string StageHint(int i) { return i >= 0 && i < StageCount ? Hints[i] : ""; }


        public DemoSender(int port)
        {
            this.port = port;
        }

        public void Start()
        {
            client = new UdpClient();
            timer = new System.Threading.Timer(_ => Send(), null, 0, 50);
        }

        public void Stop()
        {
            try { if (timer != null) timer.Dispose(); } catch (Exception) { }
            try { if (client != null) client.Close(); } catch (Exception) { }
            timer = null;
            client = null;
        }

        void Send()
        {
            UdpClient c = client;
            if (c == null) return;
            int hold = Hold;
            // A stage picked by hand starts from its beginning.
            if (hold != lastHold) { lastHold = hold; clock.Restart(); }
            int st = Math.Max(0, hold);
            double u = clock.Elapsed.TotalSeconds % (hold >= 0 ? Length(hold) : SequenceSeconds);    // seconds into the stage
            if (hold < 0)
                while (st < StageCount - 1 && u >= Length(st)) u -= Length(st++);
            double w = clock.Elapsed.TotalSeconds;     // wall time, for oscillations and bursts
            Stage = st;
            // The time of the previous frame in this stage; before the start when the stage just began or looped.
            double before = st == prevStage && u >= prevU ? prevU : -1.0;
            prevStage = st; prevU = u;
            // True on the one frame that reaches 'at' seconds into the stage.
            Func<double, bool> reached = at => before < at && u >= at;

            // Defaults: a healthy ship, at rest, no warnings.
            double speed = 0, gForce = 1.0, boostOut = 0, spool = 0, resX = 0, gunfire = 0, shaker = 0;
            double hull = 1.0, shield = 1.0, actorHealth = 100;
            bool boostOn = false, missile = false, hit = false, dead = false, downed = false;
            double hitShield = 0, hitHull = 0;
            string annunciator = "ANNUNCIATOR_STATE_NOMINAL";
            // Quantum drive: OFF on take-off, IDLE otherwise; stage 2 walks through every phase.
            string qState = st == 0 ? "OFF" : "IDLE";
            double calib = 0, eta = 0, remain = 0;
            string phase = "";

            switch (st)
            {
                case 0: // Take-off: speed rises from rest, G-load builds
                    speed = 200 * u / StageSeconds;
                    gForce = 1.0 + 0.3 * u / StageSeconds;
                    resX = 0.2;
                    break;
                case 1: // Quantum jump, all phases: align, travel, cool down
                    speed = 300;
                    boostOn = true;
                    if (u < AlignSeconds)
                    {
                        qState = "ALIGNING"; phase = "Align";
                        spool = u / AlignSeconds; calib = spool; boostOut = 0.5;
                    }
                    else if (u < AlignSeconds + TravelSeconds)
                    {
                        qState = "TRAVELING"; phase = "Travel";
                        spool = 1.0; calib = 1.0; boostOut = 1.0;
                        eta = AlignSeconds + TravelSeconds - u; remain = eta * 20000.0;
                    }
                    else
                    {
                        qState = "COOLDOWN"; phase = "Cool down";
                        spool = Math.Max(0.0, 1.0 - (u - AlignSeconds - TravelSeconds) / CoolSeconds); boostOut = 0.2;
                    }
                    shaker = spool > 0.8 ? 0.3 : 0;
                    break;
                case 2: // Enemy alert: missile warning on
                    speed = 250; gForce = 1.1;
                    missile = true;
                    resX = 0.3;
                    break;
                case 3: // Flight moves: stick resistance and G-load swing
                    speed = 250;
                    resX = 0.5 + 0.4 * Math.Sin(w * 2 * Math.PI / 2.5);
                    gForce = 1.0 + 1.5 * (0.5 + 0.5 * Math.Sin(w * 2 * Math.PI / 2.5));
                    break;
                case 4: // Hit taken, twice: from the front through to the hull, then on the left shield at 2 s
                    speed = 250; gForce = 1.2;
                    shield = u < 2.0 ? 0.5 : 0.4; hull = 0.8;
                    // Each hit lasts one frame, as from the bridge; the plugin makes it last.
                    bool first = reached(0.0), second = reached(2.0);
                    hit = first || second;
                    hitShield = first ? 0.5 : second ? 0.1 : 0;
                    hitHull = first ? 0.2 : 0;
                    if (u < 4.0) annunciator = "ANNUNCIATOR_STATE_MAJOR_FLASHING";
                    break;
                case 5: // Hit given: gunfire bursts
                    speed = 250; shield = 0.5; hull = 0.8;
                    gunfire = (w * 2.0) % 1.0 < 0.3 ? 0.6 : 0;
                    break;
                case 6: // Low shield: shields fall from 50 to 15 percent
                    speed = 250; hull = 0.8;
                    shield = 0.5 - 0.35 * (u / StageSeconds);
                    break;
                case 7: // Low hull: hull at 30 percent
                    speed = 200; shield = 0.15;
                    hull = 0.3;
                    break;
                case 8: // Ship destruction: hull runs to zero, stick shaker full
                    speed = 200 * (1 - u / StageSeconds);
                    shield = 0;
                    hull = Math.Max(0, 0.3 * (1 - u / 4.0));   // zero at 4 s: the explosion starts
                    shaker = 1.0;
                    annunciator = "ANNUNCIATOR_STATE_MAJOR_FLASHING";
                    break;
                case 9: // Death: downed, then dead
                    speed = 0; shield = 0; hull = 0;
                    actorHealth = 0;
                    // One frame each, as from the bridge.
                    downed = reached(0.0);
                    dead = reached(DeadAt);
                    break;
            }
            // The bridge's rule (sc_official_bridge.ACTIVE_ANNUNCIATOR_STATES): a minor or major hit light is an active warning.
            bool hitActive = annunciator.Contains("_MINOR_") || annunciator.Contains("_MAJOR_");
            LastSpeed = speed; LastGForce = gForce; LastShield = shield; LastHull = hull;
            // Name the quantum sub-phase for the Demo page's quantum card ("" outside the jump).
            QuantumPhase = phase;
            bool hullLow = hull < HullLow;
            string json = "{"
                + "\"header\":{\"sequence\":\"" + (++sequence) + "\",\"game_time_unix_ms\":\"0\"},"
                + "\"game\":{\"state\":\"GAME_STATE_IN_GAME\",\"menu_open\":false},"
                + "\"vehicle\":{\"state\":{\"name\":\"DEMO\",\"health\":" + N(hull)
                + ",\"shields\":{\"level\":" + N(shield) + ",\"faces\":[" + N(st == 4 ? shield * 0.4 : shield) + "," + N(shield)
                + "," + N(st == 4 && u >= 2.0 ? 0.1 : shield) + "," + N(shield) + "]}"
                + ",\"annunciators\":{\"hit\":\"" + annunciator + "\"" + Panel(st, missile) + "}"
                + ",\"power\":" + Power(st != 8 && st != 9)
                + ",\"master_mode\":{\"mode\":\"VEHICLE_MASTER_MODE_" + (st == 1 ? "NAVIGATION" : "SCM") + "\"}"
                + ",\"flight\":{\"instruments\":{\"speed\":" + N(speed)
                + ",\"heading\":" + N(w * 6 % 360) + ",\"hydrogen_fuel\":0.82,\"quantum_fuel\":0.64"
                + ",\"g_meter\":{\"current\":" + N(gForce) + ",\"max\":2.5}"
                + ",\"boost\":{\"engaged\":" + B(boostOn) + ",\"output\":" + N(boostOut)
                + ",\"reserves\":" + N(1 - 0.5 * boostOut) + "}}}"
                + ",\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_" + qState + "\""
                + ",\"spool_ratio\":" + N(spool) + ",\"calibration_ratio\":" + N(calib)
                + (qState == "TRAVELING" ? ",\"eta_seconds\":" + N(eta) + ",\"remaining_distance_m\":" + N(remain) : "")
                + "}"
                + "}},"
                + "\"actor\":{\"vitals\":{\"health\":{\"current\":" + N(actorHealth) + ",\"max\":100}}},"
                + "\"force_feedback\":{\"angular\":{\"x\":{\"resistance\":" + N(resX) + "}},"
                + "\"gunfire\":" + N(gunfire) + ",\"stick_shaker\":" + N(shaker) + "},"
                + "\"derived\":{\"hull_ratio\":" + N(hull)
                + ",\"hull_low\":" + B(hullLow)
                + ",\"shield_level\":" + N(shield) + ",\"has_shields\":true"
                + ",\"hit_shield\":" + B(hit)
                + ",\"hit_hull\":" + B(hitHull > 0)
                + ",\"hit_damage_shield\":" + N(hitShield)
                + ",\"hit_damage_hull\":" + N(hitHull)
                + ",\"hit_annunciator_active\":" + B(hitActive)
                + ",\"missile_warning_active\":" + B(missile)
                + ",\"dead\":" + B(dead) + ",\"downed\":" + B(downed) + "}"
                + "}";
            byte[] data = Encoding.UTF8.GetBytes(json);
            try { c.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, port)); }
            catch (Exception) { }
        }

        /// The ship's warning panel, apart from the hit light: calm, with the lights that fit the stage.
        static string Panel(int st, bool missile)
        {
            const string ok = "ANNUNCIATOR_STATE_NOMINAL", minor = "ANNUNCIATOR_STATE_MINOR_ON", major = "ANNUNCIATOR_STATE_MAJOR_ON";
            bool lost = st == 8 || st == 9;
            var sb = new StringBuilder();
            foreach (string code in new[] { "pwr", "wpn", "thr", "cool", "qdrv", "radr", "prox" })
                sb.Append(",\"" + code + "\":\"" + (lost ? major : st == 7 && code == "pwr" ? minor : ok) + "\"");
            sb.Append(",\"shld\":\"" + (lost || st == 7 ? major : st == 4 || st == 6 ? minor : ok) + "\"");
            sb.Append(",\"misl\":\"" + (missile ? "ANNUNCIATOR_STATE_MAJOR_FLASHING" : ok) + "\"");
            return sb.ToString();
        }

        /// Every power group on, or every one off.
        static string Power(bool on)
        {
            string[] groups = { "powerplants", "engines", "weapons", "coolers", "life_support", "gravity_generators",
                                "sensors", "shield_generators", "shield_emitters" };
            return "{\"" + string.Join("\":" + B(on) + ",\"", groups) + "\":" + B(on) + "}";
        }

        static string N(double v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
        static string B(bool v) { return v ? "true" : "false"; }
    }
}
