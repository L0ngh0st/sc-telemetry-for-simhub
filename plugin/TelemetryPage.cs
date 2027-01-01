// TelemetryPage - the plugin's own page in SimHub's left-hand menu (the vertical tab bar).
// Five tabs: Start here, Tutorial (TutorialPage.cs), Demo, Live status, Build your own. Refreshes 4 times a second while open.
//
// Demo: a built-in sample feed sent to our own UDP port, so the SCTelemetry.* properties move without the
// game. It drives no motion output and sends nothing to the game. Below it, a recorded flight can be played the same way (Replay.cs).
using SimHub.Plugins;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using static StarCitizenTelemetry.Words;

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
        PropertyPage properties;
        /// The language SimHub runs in, for the Auto choice.
        readonly CultureInfo simHubLanguage;
        Border[] stageBorders;
        TextBlock[] stageTitles;
        /// Each card's three output lines: HUD, lights, bass shakers. Null where nothing reacts.
        Reaction[][] stageReactions;
        ProgressBar[] meters;
        TextBlock banner, replayBanner, sampleBanner;
        TextBlock headerStatus;
        /// The first card of Live status: what is wrong, and what to do.
        TextBlock stateMark, stateTitle, stateAdvice, stateHelp;
        /// The section of the tutorial about what Live status says now, or null.
        string stateSection;
        Border stateCard;
        TextBlock tileConn, tilePps, tileHull, tileShield;
        TextBlock bridgeStatus, bridgeMessage;
        ComboBox demoPick;
        TextBlock replayStatus;
        Button replayButton;
        TextBlock flightName, flightIntro;
        Button flightChoose, flightSample;
        /// In the player strip: the loop's buttons and the line of time. Under it: the effects. All empty until a flight is read.
        ContentControl loopPlace, timePlace, flightPlace;
        FlightView flight;
        /// The least width of a stage card. Below it a line gets too short to read well.
        const double NarrowestCard = 400;
        /// The running demo, or null. The plugin holds it, so it outlives this page.
        DemoSender Demo { get { return plugin.Demo; } }
        /// The recorded flight being played, or null. Held by the plugin too.
        ReplaySender Replay { get { return plugin.Replay; } }
        /// Opens the Tutorial tab at a section, by its anchor. Set once the tabs exist.
        Action<string> openTutorial;

        public TelemetryPage(SCTelemetry plugin, PluginManager pm)
        {
            this.plugin = plugin;
            this.pm = pm;
            simHubLanguage = CultureInfo.CurrentUICulture;
            Build();

            refreshTimer = new DispatcherTimer(TimeSpan.FromSeconds(0.25), DispatcherPriority.Background, (s, e) => Refresh(), Dispatcher);
            refreshTimer.Stop();
            IsVisibleChanged += (s, e) =>
            {
                refreshTimer.IsEnabled = IsVisible;
                if (IsVisible) Refresh();
            };
        }

        /// Everything on the page, in the chosen language. Run again when the player picks another one.
        void Build()
        {
            Use(Pick(plugin.LanguageChoice, simHubLanguage));
            // One sub-tab per job, built in the order players see them. The Tutorial tab builds itself.
            FrameworkElement start = StartTab(), demoTab = DemoTab(), live = LiveTab(), own = BuildYourOwnTab();
            var tutorial = new TutorialPage(TutorialActions(), false);
            var layout = new DockPanel();
            layout.Children.Add(TitleRow());
            AddTabs(layout, tutorial,
                (T("\u2302  Start here"), start),
                (T("\u2630  Tutorial"), tutorial),
                (T("\u25B6  Demo"), demoTab),
                (T("\u25C9  Live status"), live),
                (T("\u2692  Build your own"), own));
            Content = layout;
            // In the new language, at the same section.
            if (tutorialWindow != null) FillTutorialWindow(((TutorialPage)tutorialWindow.Content).Current);
        }

        /// The tutorial in a small window of its own, or null. It stays in front of SimHub, whose pages its steps are about.
        Window tutorialWindow;

        TutorialActions TutorialActions()
        {
            return new TutorialActions
            {
                Play = stage =>
                {
                    if (Demo != null && Demo.Hold == stage) { StopDemo(); return; }
                    demoPick.SelectedIndex = stage + 1;
                    if (Demo == null) StartDemo();
                },
                Playing = () =>
                {
                    // The page stands still while SimHub shows another one.
                    if (!IsVisible) ShowDemo(plugin.CurrentFeed);
                    return Demo == null ? -1 : Demo.Hold;
                },
                Status = () => demoStatus.Text,
                Open = (place, section) => OpenPlace(place, section),
                Has = place => !SimHubPages.ContainsKey(place) || SimHubPage(place) != null,
                PopOut = PopOutTutorial
            };
        }

        void PopOutTutorial(string section)
        {
            if (tutorialWindow == null)
            {
                Window simHub = Window.GetWindow(this);
                tutorialWindow = new Window
                {
                    Owner = simHub,
                    Width = 520, Height = 760, MinWidth = 360, MinHeight = 320,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = PageStyle.Page, Foreground = Brushes.White
                };
                // SimHub's close button only hides SimHub: the small window goes and comes back with it.
                DependencyPropertyChangedEventHandler follow = (s, e) => { if (tutorialWindow != null) tutorialWindow.Visibility = simHub.Visibility; };
                if (simHub != null) simHub.IsVisibleChanged += follow;
                tutorialWindow.Closed += (s, e) =>
                {
                    if (simHub != null) simHub.IsVisibleChanged -= follow;
                    tutorialWindow = null;
                };
                FillTutorialWindow(section);
                tutorialWindow.Show();
            }
            else ((TutorialPage)tutorialWindow.Content).OpenAnchor(section);
            tutorialWindow.Activate();
        }

        void FillTutorialWindow(string section)
        {
            var tutorial = new TutorialPage(TutorialActions(), true);
            tutorialWindow.Title = T("SC Telemetry (unofficial): tutorial");
            tutorialWindow.Content = tutorial;
            tutorial.OpenAnchor(section);
        }

        /// The buttons that install a profile, by the section of the tutorial about it.
        readonly Dictionary<string, FrameworkElement> installPlaces = new Dictionary<string, FrameworkElement>();

        /// Opens a page or sub-page named in the tutorial. From the section of a profile, Start here opens at its button.
        void OpenPlace(Place place, string section)
        {
            if (SimHubPages.ContainsKey(place))
            {
                OpenInSimHub(SimHubPage(place));
                return;
            }
            // From the small window SimHub may show another page.
            if (!IsVisible) OpenInSimHub(plugin);
            selectTab(place == Place.Start ? 0 : place == Place.Demo || place == Place.Recorded ? 2 : place == Place.Live ? 3 : 4);
            if (place == Place.Demo || place == Place.Recorded) ((Action<int>)demoPages.Tag)(place == Place.Demo ? 0 : 1);
            if (place == Place.Own || place == Place.Properties || place == Place.Tested) selectOwn(place == Place.Own ? 0 : place == Place.Properties ? 1 : 2);
            if (place == Place.Start && installPlaces.TryGetValue(section, out FrameworkElement row))
                Dispatcher.BeginInvoke(new Action(() => row.BringIntoView(new Rect(0, -120, 1, 300))), DispatcherPriority.Loaded);
        }

        /// SimHub's own pages, by the plugin of SimHub behind each. Home is not a plugin, so nothing opens it.
        static readonly Dictionary<Place, string> SimHubPages = new Dictionary<Place, string>
        {
            { Place.DashStudio, "SimHub.Plugins.OutputPlugins.GraphicalDash.GraphicalDashPlugin" },
            { Place.AmbientLights, "SimHub.Plugins.SimuLight.SimuLightPlugin" },
            { Place.BassShakers, "SimHub.Plugins.DataPlugins.ShakeItV3.ShakeITBSV3Plugin" },
            { Place.Motors, "SimHub.Plugins.DataPlugins.ShakeItV3.ShakeITMotorsV3Plugin" },
            { Place.Arduino, "SimHub.Plugins.OutputPlugins.Dash.SerialDashPlugin" }
        };

        /// The plugin of SimHub behind a page, or null when the player switched it off or SimHub renamed it.
        object SimHubPage(Place place)
        {
            return pm?.GetPlugins<IPlugin>().FirstOrDefault(one => one.GetType().FullName == SimHubPages[place]);
        }

        /// SimHub's own call to show the page of a plugin. By type at run time, so the plugin needs none of their DLLs.
        void OpenInSimHub(object target)
        {
            if (target == null || pm == null) return;
            try { typeof(PluginManager).GetMethod("ShowPluginUI").MakeGenericMethod(target.GetType()).Invoke(pm, null); }
            catch (Exception problem) { SimHub.Logging.Current.Error("SC Telemetry: could not open a page of SimHub", problem); }
        }

        /// Shows one of the page's tabs; one of the pages of Build your own.
        Action<int> selectTab, selectOwn;
        /// The pages of the Demo tab, with the action that shows one in its Tag.
        StackPanel demoPages;

        /// One line of the language list. ToString is what a screen reader says.
        sealed class LanguageItem
        {
            public string Name { get; set; }
            public ImageSource Flag { get; set; }
            public override string ToString() { return Name; }
        }

        static DataTemplate LanguageRow()
        {
            var row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            var flag = new FrameworkElementFactory(typeof(Image));
            flag.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("Flag"));
            flag.SetValue(HeightProperty, 14.0);
            flag.SetValue(WidthProperty, 21.0);
            flag.SetValue(MarginProperty, new Thickness(0, 0, 8, 0));
            flag.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(flag);
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            name.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(name);
            return new DataTemplate { VisualTree = row };
        }

        /// The language of the page. The names are in their own language, so everybody finds theirs.
        ComboBox LanguagePicker()
        {
            string[] codes = new[] { Auto }.Concat(Codes).ToArray();
            var pick = new ComboBox { Width = 160, MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(pick, "Language");
            pick.ItemTemplate = LanguageRow();
            foreach (string code in codes)
                pick.Items.Add(new LanguageItem { Name = code == Auto ? T("Auto") : NameOf(code), Flag = Flags.Of(code == Auto ? Pick(Auto, simHubLanguage) : code) });
            pick.SelectedIndex = Math.Max(0, Array.IndexOf(codes, plugin.LanguageChoice));
            pick.SelectionChanged += (s, e) =>
            {
                plugin.LanguageChoice = codes[pick.SelectedIndex];
                // Later, not now: the new page replaces this list while it is still handling the click.
                Dispatcher.BeginInvoke(new Action(() => { Build(); Refresh(); }));
            };
            return pick;
        }

        /// Start here: the four steps, the ready-made profiles with the dashboard theme, and motion platforms.
        StackPanel StartTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(importAgain = new ContentControl { Focusable = false });
            importAgainNames = null;
            installRows.Clear();
            installPlaces.Clear();
            if (Unchecked)
            {
                page.Children.Add(Body(T("No native speaker has checked this translation yet.")));
                page.Children.Add(Link(T("Something reads wrong? Tell us on GitHub"), "https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/new/choose"));
            }
            page.Children.Add(WhatsNew());
            var steps = new StackPanel();
            steps.Children.Add(new TextBlock { Text = T("Get started"), FontWeight = FontWeights.Bold, FontSize = 15, Foreground = Brushes.White });
            // The steps that need no game come first: a newcomer sees it work before going into the game.
            string[] lines =
            {
                T("1. Try it without the game: open the Demo tab and press Start demo. Each stage card shows what should happen."),
                T("2. Install a ready-made profile with its button below, then run the demo again to see or feel it."),
                T("3. For live data, in Star Citizen: Options > Comms, FOIP, VR & Head Tracking > Game Telemetry = Yes. Copy the " +
                    "Game Telemetry Passphrase shown there."),
                T("4. The bridge ({0}, in the SimHub folder) starts with SimHub, in the tray. The first time, " +
                    "its window asks for that passphrase. Then check the Live status tab.", BridgeLauncher.ExeName),
            };
            foreach (string line in lines)
                steps.Children.Add(new TextBlock { Text = line, LineHeight = PageStyle.TextLine, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 14 });
            page.Children.Add(Card(steps));
            page.Children.Add(Body(
                T("Unofficial: not made or endorsed by RSI or Cloud Imperium Games. It only reads the game's telemetry; nothing is sent to the game.")));

            page.Children.Add(Heading(T("Ready-made profiles")));
            var profileRows = new StackPanel();
            AddFeatureRow(profileRows, T("Ambient lights: SC Telemetry - ambient warnings"),
                T("Six effects for your lights, each with its own on/off switch. Hit: solid red while the hit warning is on. " +
                "Missile: amber wave, one cycle per second. Quantum: teal fades in while the drive aligns, a slow teal wave while " +
                "it travels, teal fades out as it cools down. Explosion: one white flash, then a fireball that dies to dark, when you die " +
                "or the hull reaches zero. G-force: the lights darken in a hard pull and turn deep red in a hard push, an estimate, " +
                "since the game does not send blackout or redout. Low air: a slow amber wave, then red, when your oxygen runs low out of the ship. Your lights keep their ambient colour the rest of the time."));
            profileRows.Children.Add(Row(Ready.Lights));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.Lights));
            AddFeatureRow(profileRows, T("Light strip: SC Telemetry - light strip"),
                T("The G-force on a row of lights: zero in the middle, G+ one way, G- the other. Teal, then amber, then red. New: nobody has tried it on a real strip yet."));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.StripAndMatrix));
            AddFeatureRow(profileRows, T("Light matrix: SC Telemetry - light matrix 8x8"),
                T("Six warnings on 8 by 8 lights, such as a flag box: missile, low air, hit on the hull, hull low, hit on the shield, and shield down, which starts off. " +
                "New: nobody has tried it on a real matrix yet."));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.StripAndMatrix));
            AddFeatureRow(profileRows, T("ShakeIt Bass Shakers: SC Telemetry - default"),
                T("Nineteen effects in four groups: Movements, Fights feedback, Ship alerts, Quantum travel. " +
                "Ten start on: the two hits, the missile warning, the G-force, the boost, the landing gear, the three of the quantum jump, and the end of the ship. All are at low gain. The levels are not yet checked against live flight data. " +
                "They play only while {0} is the game chosen in SimHub.", GamePacket.GameTitle) + " " +
                T("Gunfire, Stick shaker and Manoeuvre resistance play in the demo only, for now: in our test flights, the game did " +
                "not send the data they need."));
            profileRows.Children.Add(Row(Ready.Shakers));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.Shakers));
            // The one setting of the shakers sits under the profile that follows it.
            profileRows.Children.Add(pitchRow = new PitchRow(plugin, pm));
            AddFeatureRow(profileRows, T("ShakeIt Bass Shakers: SC Telemetry - speaker preview"),
                T("No shakers? The same effects at a higher pitch, for ordinary speakers or headphones. Turn your volume down first."));
            profileRows.Children.Add(Row(Ready.Speakers));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.Shakers));
            AddFeatureRow(profileRows, T("ShakeIt Motors: SC Telemetry - motor shakers"),
                T("For motor shakers, the small vibration motors you fix to your rig or controls: three slow signals that rise and fall. " +
                "One hums as the quantum drive charges, and silence means ready. One fades out as the drive cools down. One grows with the G-force. " +
                "All three start on, at low gain: choose the motor each one drives."));
            profileRows.Children.Add(Row(Ready.Motors));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.Motors));
            AddFeatureRow(profileRows, T("Dashboard: SC Telemetry"),
                T("One HUD that follows your flight: flight, landing, quantum, combat. It draws the ship you fly (88 models) in its maker's colour, " +
                "warns of missiles, shows which side was hit, and turns red as the hull fails. " +
                "On foot or on a spacewalk (EVA), a spaceman takes the ship's place, with your oxygen, health and heartbeat. " +
                "Open it in SimHub, on a second screen or on a phone."));
            profileRows.Children.Add(Row(Ready.Hud));
            profileRows.Children.Add(TutorialLink(T("Step by step, in the tutorial"), Sections.Hud));
            // The dashboard's one setting sits under the dashboard it changes.
            profileRows.Children.Add(new TextBlock
            {
                Text = T("Theme: the main colour and the ship drawing. Amber and red warnings look the same in every theme."),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4),
                Foreground = PageStyle.Soft
            });
            profileRows.Children.Add(ThemePicker());
            profileRows.Children.Add(new TextBlock
            {
                Text = T("Hull and shield always stay in the centre. With Auto, the two columns beside them follow the flight. " +
                    "The keys at the bottom right hold one view; press the key again, or AUTO, to let go. On foot, the HUD shows the spaceman."),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 4),
                Foreground = PageStyle.Soft
            });
            profileRows.Children.Add(ViewPicker());
            page.Children.Add(Card(profileRows));
            page.Children.Add(Body(T("No button under a profile? Its file is in the profiles folder of the download.")));

            page.Children.Add(Heading(T("Motion platforms")));
            page.Children.Add(Body(
                T("Not supported yet. The plugin drives no motion output, and no motion platform profile is included.")));
            return page;
        }

        /// On Start here: the profiles that SimHub has from an earlier release. Empty when there are none.
        ContentControl importAgain;
        /// What it shows now, so that it is built only when it changes.
        string importAgainNames;
        DateTime importAgainRead;

        /// The buttons that install a profile, one under each that has one.
        readonly System.Collections.Generic.List<InstallRow> installRows = new System.Collections.Generic.List<InstallRow>();

        /// The lowest pitch the player can feel.
        PitchRow pitchRow;

        InstallRow Row(Ready what)
        {
            var row = new InstallRow(pm, what);
            installPlaces[what == Ready.Hud ? Sections.Hud : what == Ready.Lights ? Sections.Lights : what == Ready.Motors ? Sections.Motors :
                what == Ready.Shakers ? Sections.Shakers : ""] = row;
            installRows.Add(row);
            return row;
        }

        /// Looks every three seconds while Start here is open: the player imports a profile, comes back and sees its line go.
        void ShowImportAgain()
        {
            if (!importAgain.IsVisible && importAgainNames != null) return;
            if (importAgainNames != null && (DateTime.UtcNow - importAgainRead).TotalSeconds < 3) return;
            importAgainRead = DateTime.UtcNow;
            foreach (InstallRow row in installRows) row.Look();
            var found = new System.Collections.Generic.List<(string Name, string Anchor)>();
            if (OldProfiles.HasOldDashboard(AppDomain.CurrentDomain.BaseDirectory)) found.Add((T("HUD"), Sections.Hud));
            string[] outputs = { Timeline.Lights, Timeline.Strip, Timeline.Matrix, Timeline.Shakers, Timeline.Motors };
            string[] names = { T("Lights"), T("Light strip"), T("Light matrix"), T("Bass shakers"), T("Motor shakers") };
            string[] anchors = { Sections.Lights, Sections.StripAndMatrix, Sections.StripAndMatrix, Sections.Shakers, Sections.Shakers };
            for (int i = 0; i < outputs.Length; i++)
                if (Switches.Read(pm, outputs[i])?.Old == true) found.Add((names[i], anchors[i]));
            string now = string.Join(",", found.Select(one => one.Name));
            if (now == importAgainNames) return;
            importAgainNames = now;
            importAgain.Content = found.Count == 0 ? null : ImportAgain(found);
        }

        FrameworkElement ImportAgain(System.Collections.Generic.List<(string Name, string Anchor)> found)
        {
            var card = new StackPanel();
            card.Children.Add(new TextBlock { Text = T("Update these profiles"), FontWeight = FontWeights.Bold, FontSize = 15, Foreground = PageStyle.Amber });
            card.Children.Add(new TextBlock
            {
                Text = T("SimHub still has them from an earlier version: updating the plugin does not update them. Click Update under each one below, in Ready-made profiles. " +
                    "The light strip and the light matrix have no button: import their new files from the download."),
                FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 4)
            });
            var links = new TextBlock { FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap };
            foreach ((string Name, string Anchor) one in found)
            {
                if (links.Inlines.Count > 0) links.Inlines.Add(new Run("     "));
                links.Inlines.Add(ToTutorial(one.Name, one.Anchor));
            }
            card.Children.Add(links);
            return Card(card);
        }

        /// The news of this version, or a link to it once the player put it away.
        FrameworkElement WhatsNew()
        {
            var place = new StackPanel();
            Action show = null;
            show = () =>
            {
                place.Children.Clear();
                if (plugin.NewsHidden)
                {
                    TextBlock again = LinkLine(T("What's new in {0}", News.For), () => { plugin.NewsHidden = false; show(); });
                    again.HorizontalAlignment = HorizontalAlignment.Right;
                    place.Children.Add(again);
                    return;
                }
                var news = new StackPanel();
                news.Children.Add(new TextBlock { Text = T("What's new in {0}", News.For), FontWeight = FontWeights.Bold, FontSize = 15, Foreground = Brushes.White });
                news.Children.Add(new TextBlock { Text = News.ToDo(), FontWeight = FontWeights.SemiBold, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.AccentLight, Margin = new Thickness(0, 4, 0, 2) });
                (string Version, string[] Added)[] releases = News.Releases();
                AddPart(news, T("New"), releases[0].Added);
                AddPart(news, T("Changed"), News.Changed());
                AddPart(news, T("Fixed"), News.Fixed());
                AddNotesLink(news, releases[0].Version);
                var earlier = new StackPanel { Visibility = Visibility.Collapsed };
                foreach ((string Version, string[] Added) release in releases.Skip(1))
                {
                    earlier.Children.Add(new TextBlock { Text = release.Version, FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(0, 14, 0, 0) });
                    AddLines(earlier, release.Added);
                    AddNotesLink(earlier, release.Version);
                }
                news.Children.Add(earlier);
                var links = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = false };
                TextBlock more = null;
                more = LinkLine(T("Show the earlier releases"), () =>
                {
                    bool open = earlier.Visibility != Visibility.Visible;
                    earlier.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                    ((Run)((Hyperlink)more.Inlines.FirstInline).Inlines.FirstInline).Text = open ? T("Hide the earlier releases") : T("Show the earlier releases");
                });
                links.Children.Add(more);
                TextBlock hide = LinkLine(T("Hide until the next version"), () => { plugin.NewsHidden = true; show(); });
                DockPanel.SetDock(hide, Dock.Right);
                links.Children.Add(hide);
                news.Children.Add(links);
                place.Children.Add(Card(news));
            };
            show();
            return place;
        }

        /// One titled part of the latest release: new, changed or fixed.
        static void AddPart(StackPanel into, string title, string[] lines)
        {
            into.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(0, 12, 0, 0) });
            AddLines(into, lines);
        }

        static void AddLines(StackPanel into, string[] lines)
        {
            foreach (string line in lines)
            {
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                var dot = new TextBlock { Text = "\u2022", FontSize = 14, LineHeight = PageStyle.TextLine, Foreground = PageStyle.AccentLight, Margin = new Thickness(0, 0, 10, 0) };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                row.Children.Add(new TextBlock { Text = line, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
                into.Children.Add(row);
            }
        }

        static void AddNotesLink(StackPanel into, string version)
        {
            TextBlock notes = LinkLine(T("Patch notes of {0} on GitHub", version), () => PageStyle.OpenInBrowser(News.PatchNotes(version)));
            notes.Margin = new Thickness(0, 6, 0, 0);
            into.Children.Add(notes);
        }

        static TextBlock LinkLine(string text, Action click)
        {
            var link = new Hyperlink(new Run(text)) { Foreground = PageStyle.AccentLight };
            link.Click += (s, e) => click();
            return new TextBlock(link) { FontSize = 13 };
        }

        /// The dashboard theme, picked from a list. Choosing one saves it.
        ComboBox ThemePicker()
        {
            string[][] themes = Themes.Choices();
            var themePick = new ComboBox { Width = 320, MinHeight = 32, Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(themePick, T("Dashboard theme"));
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

        /// Whether the columns of the HUD change with the moment. Choosing saves it.
        ComboBox ViewPicker()
        {
            var pick = new ComboBox { Width = 320, MinHeight = 32, Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(pick, T("HUD columns in flight"));
            pick.Items.Add(T("Auto: changes with the moment"));
            pick.Items.Add(T("Flight only: until you press a key"));
            pick.SelectedIndex = plugin.AutoViews ? 0 : 1;
            pick.SelectionChanged += (s, e) => plugin.AutoViews = pick.SelectedIndex == 0;
            return pick;
        }

        /// Demo: two pages of its own, the sample flight and a recorded one. Only one of the two plays at a time.
        StackPanel DemoTab()
        {
            // SimHub can build this page again while a flight plays: open where it is.
            return demoPages = Tabs(new[] { T("Sample flight"), T("Recorded flight") }, new UIElement[] { SampleFlight(), RecordedFlight() }, Replay != null ? 1 : 0, new Thickness(16, 12, 16, 0));
        }

        /// Pages under a row of titles, one shown at a time. Underlined, not pills: the pills above are the page's own tabs.
        /// 'chosen' is told each choice, the first one included. 'marks', when given, receives a mark for each title, to light by its opacity.
        internal static StackPanel Tabs(string[] names, UIElement[] pages, int first, Thickness margin, Action<int> chosen = null, System.Collections.Generic.List<UIElement> marks = null)
        {
            var tab = new StackPanel();
            var bar = new WrapPanel { Margin = margin };
            var titles = new Border[pages.Length];
            var texts = new TextBlock[pages.Length];
            Action<int> select = i =>
            {
                for (int k = 0; k < pages.Length; k++)
                {
                    pages[k].Visibility = k == i ? Visibility.Visible : Visibility.Collapsed;
                    titles[k].BorderBrush = k == i ? PageStyle.Accent : PageStyle.Line;
                    texts[k].Foreground = k == i ? Brushes.White : PageStyle.Soft;
                }
                chosen?.Invoke(i);
            };
            tab.Children.Add(bar);
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                var title = new StackPanel { Orientation = Orientation.Horizontal };
                title.Children.Add(texts[i] = new TextBlock { Text = names[i], FontSize = 15, FontWeight = FontWeights.SemiBold });
                if (marks != null)
                {
                    var mark = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = PageStyle.AccentLight, Margin = new Thickness(7, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0 };
                    title.Children.Add(mark);
                    marks.Add(mark);
                }
                titles[i] = new Border
                {
                    BorderThickness = new Thickness(0, 0, 0, 3),
                    Background = Brushes.Transparent,   // without a background, only the letters take the click
                    Padding = new Thickness(14, 6, 14, 6),
                    Child = title
                };
                OnPress(titles[i], names[i], () => select(index));
                bar.Children.Add(titles[i]);
                tab.Children.Add(pages[i]);
            }
            select(first);
            tab.Tag = select;
            return tab;
        }

        /// The sample flight: what to set up first, the start button, the stage picker, the sample-values banner, the meters and one card per stage.
        StackPanel SampleFlight()
        {
            var page = new StackPanel { Margin = new Thickness(16, 6, 16, 16) };
            page.Children.Add(Body(
                T("Plays a sample flight in {3} stages, {0} seconds in all, so you can watch the HUD, " +
                "the lights and the shakers react without the game. Each card says what should react. It keeps running while you tune effects " +
                "on other SimHub pages, and stops by itself after {1} minutes. Use it with the game closed: live " +
                "game data arrives on the same port, {2}, so the demo stops when it does.",
                DemoStages.SequenceSeconds, DemoSender.MaxMinutes, SCTelemetry.FeedPort, DemoStages.StageCount)));
            page.Children.Add(BeforeYouWatch());
            demoButton = new Button
            {
                Content = T("Start demo"),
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
            demoPick.Items.Add(T("Whole sequence (all {0} stages)", DemoStages.StageCount));
            for (int i = 0; i < DemoStages.StageCount; i++)
                demoPick.Items.Add(T("Repeat one stage: {0}. {1}", i + 1, T(DemoStages.StageName(i))));
            demoPick.SelectedIndex = 0;
            demoPick.SelectionChanged += (s, e) =>
            {
                if (Demo != null) Demo.Hold = demoPick.SelectedIndex - 1;
            };
            page.Children.Add(demoPick);
            demoStatus = Body(T("Demo: stopped"));
            page.Children.Add(demoStatus);
            // Shown only while the demo plays, so nobody mistakes it for live game data.
            banner = Banner(T("SAMPLE VALUES, NOT GAME DATA"));
            page.Children.Add(banner);
            page.Children.Add(Meters());

            stageBorders = new Border[DemoStages.StageCount];
            stageTitles = new TextBlock[DemoStages.StageCount];
            stageReactions = new Reaction[DemoStages.StageCount][];
            // As many cards to a row as fit, and together they fill it.
            // The margin takes back the gap right of the last card.
            var cardGrid = new WrapPanel { Margin = new Thickness(0, 0, -12, 0) };
            cardGrid.SizeChanged += (s, e) =>
            {
                double width = Math.Floor(e.NewSize.Width / Math.Max(1, Math.Floor(e.NewSize.Width / NarrowestCard)));
                if (e.WidthChanged && cardGrid.ItemWidth != width) cardGrid.ItemWidth = width;
            };
            for (int i = 0; i < DemoStages.StageCount; i++)
                cardGrid.Children.Add(stageBorders[i] = StageCard(i));
            page.Children.Add(cardGrid);
            UpdateStageCards(-1);
            // A demo started earlier may still run: SimHub can build this page again when you come back to it.
            if (Demo != null)
            {
                demoPick.SelectedIndex = Demo.Hold + 1;
                demoButton.Content = T("Stop demo");
            }
            return page;
        }

        /// The amber line that says these values are not the game's. Hidden until something plays.
        static TextBlock Banner(string text)
        {
            return new TextBlock
            {
                Text = text,
                Visibility = Visibility.Collapsed,
                Background = PageStyle.Amber,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 8, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Left
            };
        }

        /// A recorded flight: a player first (play, file, time, loop), then what the flight plays.
        StackPanel RecordedFlight()
        {
            var page = new StackPanel { Margin = new Thickness(16, 6, 16, 16) };
            var player = new StackPanel();
            var top = new DockPanel();
            loopPlace = new ContentControl { Focusable = false };
            DockPanel.SetDock(loopPlace, Dock.Right);
            top.Children.Add(loopPlace);
            var buttons = new WrapPanel();
            replayButton = SmallButton("", PageStyle.Accent);
            replayButton.MinWidth = 90;
            replayButton.Click += (s, e) =>
            {
                if (Replay != null) StopReplay();
                else if (flight == null) StartReplay(plugin.Flight);
                // On from the cursor. At the end: again from the start, or from the start of the loop.
                else if (flight.Loop != null) PlayFrom(flight.Loop.From);
                else PlayFrom(flight.Position >= flight.Length - 1 ? 0 : flight.Position);
            };
            buttons.Children.Add(replayButton);
            buttons.Children.Add(flightName = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 12, 0) });
            flightChoose = SmallButton("", PageStyle.Accent);
            flightChoose.Click += (s, e) => ChooseFlight();
            buttons.Children.Add(flightChoose);
            // The demo, always there: it holds what few players have recorded, such as a missile or a failing hull.
            flightSample = SmallButton(T("Sample flight"), PageStyle.Idle);
            flightSample.Click += (s, e) => StartReplay(Recording.Sample);
            buttons.Children.Add(flightSample);
            // Never taken for a real flight.
            sampleBanner = Banner(T("SAMPLE, NOT LIVE"));
            sampleBanner.VerticalAlignment = VerticalAlignment.Center;
            sampleBanner.Margin = new Thickness(4, 0, 8, 0);
            buttons.Children.Add(sampleBanner);
            replayBanner = Banner(T("RECORDED, NOT LIVE"));
            replayBanner.VerticalAlignment = VerticalAlignment.Center;
            replayBanner.Margin = new Thickness(4, 0, 8, 0);
            buttons.Children.Add(replayBanner);
            top.Children.Add(buttons);
            // Tab goes from left to right: the loop is first in the panel only because it is docked.
            foreach (DependencyObject part in new DependencyObject[] { top, buttons, loopPlace })
                System.Windows.Input.KeyboardNavigation.SetTabNavigation(part, System.Windows.Input.KeyboardNavigationMode.Local);
            System.Windows.Input.KeyboardNavigation.SetTabIndex(buttons, 1);
            System.Windows.Input.KeyboardNavigation.SetTabIndex(loopPlace, 2);
            player.Children.Add(top);
            flightIntro = Body(T("Tune your effects on the sample flight, which is the demo with one line per effect, or on a flight you saved with Record, in the bridge window."));
            flightIntro.Margin = new Thickness(0, 10, 0, 0);
            player.Children.Add(flightIntro);
            player.Children.Add(timePlace = new ContentControl { Focusable = false });
            page.Children.Add(Card(player));
            page.Children.Add(flightPlace = new ContentControl { Focusable = false });
            // Only what the player must know: that the file is being read, or why nothing plays. It comes and goes, so it sits
            // under the effects: above them, it would push them away from the mouse.
            replayStatus = Body("");
            replayStatus.Margin = new Thickness(2, 0, 0, 6);
            page.Children.Add(replayStatus);

            var setUp = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Muted, Margin = new Thickness(2, 2, 0, 0) };
            setUp.Inlines.Add(new Run(T("Nothing moves or lights up? Set up:") + "  "));
            setUp.Inlines.Add(ToTutorial(T("HUD"), Sections.Hud));
            setUp.Inlines.Add(new Run("   "));
            setUp.Inlines.Add(ToTutorial(T("Lights"), Sections.Lights));
            setUp.Inlines.Add(new Run("   "));
            setUp.Inlines.Add(ToTutorial(T("Shakers"), Sections.Shakers));
            page.Children.Add(setUp);
            flight = null;
            SayReplay("");
            ShowReplayButton();
            return page;
        }

        /// The line under the effects. Empty, it takes no room.
        void SayReplay(string text)
        {
            replayStatus.Text = text;
            replayStatus.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void PlaceFlight(FlightView view)
        {
            flight = view;
            loopPlace.Content = view?.Loops;
            timePlace.Content = view?.Timeline;
            flightPlace.Content = view?.View;
        }

        /// Asks for the file, in the folder where the bridge saves recordings, and plays it.
        void ChooseFlight()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string recordings = Path.Combine(documents, "SC Telemetry recordings");
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = T("Replay a recorded flight"),
                Filter = T("Recorded flights") + "|*.jsonl.gz;*.jsonl",
                InitialDirectory = Directory.Exists(recordings) ? recordings : documents
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) == true) StartReplay(dialog.FileName);
        }

        void StartReplay(string path)
        {
            if (Demo != null) StopDemo();
            plugin.StartReplay(path);
            // Another flight may have been playing: its label goes, and the new one shows its own once it plays.
            HideFlightLabels();
            PlaceFlight(null);
            SayReplay(T("Reading the flight..."));
            ShowReplayButton();
        }

        /// Goes on from this moment of the flight on the page, in seconds, or starts it again from there once it stopped.
        void PlayFrom(double seconds)
        {
            if (Replay != null && Replay.StoppedBecause == null)
            {
                Replay.PlayFrom(seconds);
                return;
            }
            // The same flight: its effects stay on the page while the file is read again.
            if (Demo != null) StopDemo();
            plugin.StartReplay(plugin.Flight, seconds);
            Replay.Loop = flight?.Loop;
            SayReplay(T("Reading the flight..."));
            ShowReplayButton();
        }

        /// Stops the replay. 'why' is the line shown under the effects.
        void StopReplay(string why = null)
        {
            double reached = Replay != null ? Replay.Position : 0;
            // A flight shorter than one refresh is over before the page showed it.
            ShowFlight();
            plugin.StopReplay();
            // The effects stay on the page, so they can be read once the flight is over.
            flight?.Show(reached, false);
            SayReplay(why ?? "");
            HideFlightLabels();
            ShowReplayButton();
        }

        void HideFlightLabels() { replayBanner.Visibility = sampleBanner.Visibility = Visibility.Collapsed; }

        /// Puts the effects of the flight on the page, once its file is read.
        void ShowFlight()
        {
            if (flight != null || Replay == null || Replay.Tracks == null || Replay.Length <= 0) return;
            PlaceFlight(new FlightView(Replay.Tracks, Replay.Length));
            // A page built again while a part repeats: the new one must show it, and offer to stop it.
            if (Replay.Loop != null) flight.Repeat(Replay.Loop);
            flight.Picked += PlayFrom;
            flight.LoopChanged += () => { if (Replay != null) Replay.Loop = flight.Loop; };
            flight.ShowSwitches(output => Switches.Read(pm, output));
        }

        void ShowReplayButton()
        {
            bool any = plugin.Flight != null, sample = plugin.Flight == Recording.Sample;
            replayButton.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            replayButton.Content = Replay != null ? T("Stop") : T("Play");
            flightName.Visibility = replayButton.Visibility;
            flightName.Text = sample ? T("Sample flight") : any ? Path.GetFileName(plugin.Flight).Replace(".jsonl", "").Replace(".gz", "") : "";
            // While a flight plays, its banner takes this place.
            flightSample.Visibility = Replay != null || sample ? Visibility.Collapsed : Visibility.Visible;
            flightChoose.Content = any ? T("Change...") : T("Choose a flight...");
            flightChoose.Background = any ? PageStyle.Idle : PageStyle.Accent;
            flightChoose.Foreground = any ? Brushes.White : Brushes.Black;
            flightIntro.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        }

        /// Before you watch: the one step each output needs before the demo can move it. Without them a newcomer
        /// runs the demo and sees or feels nothing.
        Border BeforeYouWatch()
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = T("Before you watch"), FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Brushes.White });
            stack.Children.Add(ReadyLine(T("HUD"), T("start it in Dash Studio and place it beside SimHub."), T("Step by step"), Sections.Hud));
            stack.Children.Add(ReadyLine(T("Lights"), T("on the Ambient lights page, click Force enable. Without a game, SimHub keeps them off."),
                T("Step by step"), Sections.Lights));
            stack.Children.Add(ReadyLine(T("Shakers"), T("turn your amplifier down, load our profile, and choose {0} as SimHub's game.", GamePacket.GameTitle), T("Step by step"), Sections.Shakers));
            var card = Card(stack);
            card.Margin = new Thickness(0, 2, 0, 10);
            return card;
        }

        /// One line of Before you watch: the output in bold, what it needs, and a link to its Tutorial section.
        TextBlock ReadyLine(string output, string needs, string linkText, string anchor)
        {
            var line = new TextBlock { FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Soft, Margin = new Thickness(0, 6, 0, 0) };
            line.Inlines.Add(new Bold(new Run(T("{0}:", output) + " ")) { Foreground = Brushes.White });
            line.Inlines.Add(new Run(needs + "  "));
            line.Inlines.Add(ToTutorial(linkText, anchor));
            return line;
        }

        /// Live meters: the values the demo is sending right now.
        WrapPanel Meters()
        {
            var meterRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            string[] meterNames = { T("Speed"), T("G-load"), T("Shield"), T("Hull") };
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

        /// One output's line on a stage card: a dot, the output, and what it should do. While the stage drives that
        /// output the dot fills and the line brightens, so the change does not rest on colour alone.
        sealed class Reaction
        {
            // Segoe UI Symbol draws both dots at one size: in Segoe UI the full one is smaller, and the line would shift.
            readonly TextBlock dot = new TextBlock { FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 13, LineHeight = PageStyle.TextLine, Margin = new Thickness(0, 0, 8, 0) };
            readonly Run name;
            public readonly TextBlock Line;
            /// The dot, and the line beside it: a second line of text starts under the first, not under the dot.
            public readonly DockPanel Row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };

            public Reaction(string output, string text)
            {
                name = new Run(T("{0}:", output) + " ") { FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
                Line = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = PageStyle.TextLine };
                Line.Inlines.Add(name);
                Line.Inlines.Add(new Run(text));
                DockPanel.SetDock(dot, Dock.Left);
                Row.Children.Add(dot);
                Row.Children.Add(Line);
                Show(false);
            }

            public void Show(bool driven)
            {
                dot.Text = driven ? "\u25CF" : "\u25CB";
                dot.Foreground = driven ? PageStyle.AccentLight : PageStyle.Muted;
                name.Foreground = driven ? PageStyle.AccentLight : Brushes.White;
                Line.Foreground = driven ? Brushes.White : PageStyle.Soft;
            }
        }

        /// Adds one output's line to a card. An output that does nothing in this stage says so, and returns null.
        static Reaction AddReaction(StackPanel into, string output, string text)
        {
            var reaction = new Reaction(output, text ?? T("nothing here."));
            if (text == null) reaction.Line.Foreground = PageStyle.Muted;
            into.Children.Add(reaction.Row);
            return text == null ? null : reaction;
        }

        /// One stage's card: its name, what each output should do, and at the bottom the values link and the Try button.
        Border StageCard(int i)
        {
            DemoStage stage = DemoStages.Stage(i);
            var stack = new StackPanel();
            stageTitles[i] = new TextBlock
            {
                Text = (i + 1) + ". " + T(stage.Name),
                FontWeight = FontWeights.Bold,
                FontSize = 16,
                Foreground = Brushes.White
            };
            stack.Children.Add(stageTitles[i]);
            // "Should": the plugin knows what it sends, not whether a lamp is set up or a shaker effect is on.
            stack.Children.Add(new TextBlock { Text = T("Should react"), FontSize = 13, Foreground = PageStyle.Muted, Margin = new Thickness(0, 4, 0, 0) });
            stageReactions[i] = new[]
            {
                AddReaction(stack, T("HUD"), T(stage.Hud)),
                AddReaction(stack, T("Lights"), T(stage.Lights)),
                AddReaction(stack, T("Bass shakers"), stage.Shakers),
                // Few players have these two: a line only where they react.
                stage.Strip == null ? null : AddReaction(stack, T("Light strip"), T(stage.Strip)),
                stage.Matrix == null ? null : AddReaction(stack, T("Light matrix"), T(stage.Matrix))
            };
            // The exact values are for profile makers: hidden behind a small link. SimHub's own Expander style is a
            // full-width teal bar, too loud to repeat on every card.
            var values = new TextBlock
            {
                Text = T(stage.Expected),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                LineHeight = PageStyle.TextLine,
                Foreground = PageStyle.Quiet,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            var toggleText = new Run(T("Show the values sent"));
            var toggle = new Hyperlink(toggleText) { Foreground = PageStyle.Accent };
            toggle.Click += (s, e) =>
            {
                bool show = values.Visibility != Visibility.Visible;
                values.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                toggleText.Text = show ? T("Hide the values sent") : T("Show the values sent");
            };
            var toggleLine = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            toggleLine.Inlines.Add(toggle);
            stack.Children.Add(values);
            var tryButton = new Button
            {
                Content = T("Try this stage"),
                Padding = new Thickness(10, 3, 10, 3)
            };
            tryButton.Click += (s, e) =>
            {
                demoPick.SelectedIndex = i + 1;
                if (Demo == null) ToggleDemo();
            };
            // The footer sits at the card's bottom edge, the button always on the right. Cards of one row share the
            // tallest one's height, so their buttons line up.
            var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 16, 0, 0) };
            DockPanel.SetDock(tryButton, Dock.Right);
            footer.Children.Add(tryButton);
            footer.Children.Add(toggleLine);
            var layout = new DockPanel();
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);
            layout.Children.Add(stack);
            var card = Card(layout);
            card.Padding = new Thickness(18, 16, 18, 16);
            card.Margin = new Thickness(0, 6, 12, 6);
            return card;
        }

        /// Live status: what is wrong and what to do, the bridge, four tiles, then the connection, hull and shields, and quantum drive panels.
        StackPanel LiveTab()
        {
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(Heading(T("Live status")));
            page.Children.Add(StateCard());
            page.Children.Add(BridgeCard());
            var tiles = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            tileConn = Tile(tiles, T("Connection"));
            tilePps = Tile(tiles, T("Frames a second"));
            tileHull = Tile(tiles, T("Hull"));
            tileShield = Tile(tiles, T("Shield"));
            page.Children.Add(tiles);
            // One collapsible panel per block. The fourth, SimHub's own reading, sits on the Build your own tab.
            page.Children.Add(LiveSection(0, T("Connection"), true));
            page.Children.Add(LiveSection(1, T("Hull and shields"), true));
            page.Children.Add(LiveSection(2, T("Quantum drive"), true));
            return page;
        }

        /// One sentence on what stands between the player and the game's data, and one on what to do (Diagnosis.cs).
        Border StateCard()
        {
            stateMark = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, Width = 28, VerticalAlignment = VerticalAlignment.Top };
            stateTitle = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
            stateAdvice = Body("");
            stateAdvice.Foreground = PageStyle.Soft;
            stateAdvice.Margin = new Thickness(0, 4, 0, 0);
            var words = new StackPanel();
            words.Children.Add(stateTitle);
            words.Children.Add(stateAdvice);
            words.Children.Add(stateHelp = new TextBlock { FontSize = 13, Margin = new Thickness(0, 4, 0, 0) });
            var help = new Hyperlink(new Run(T("Step by step, in the tutorial"))) { Foreground = PageStyle.AccentLight };
            help.Click += (s, e) => openTutorial(stateSection);
            stateHelp.Inlines.Add(help);
            var row = new DockPanel();
            DockPanel.SetDock(stateMark, Dock.Left);
            row.Children.Add(stateMark);
            row.Children.Add(words);
            stateCard = Card(row);
            stateCard.BorderThickness = new Thickness(4, 0, 0, 0);
            return stateCard;
        }

        Diagnosis ShowState(Feed feed)
        {
            Diagnosis now = plugin.Diagnose(DemoArrives(feed) || (ReplayArrives(feed) && plugin.Flight == Recording.Sample) ? "demo" : ReplayArrives(feed) ? "replay" : "");
            // A sign as well as a colour: teal works, grey waits, amber needs the player.
            Brush colour = now.Level == Level.Works ? PageStyle.Accent : now.Level == Level.Act ? PageStyle.Amber : PageStyle.Muted;
            stateMark.Text = now.Level == Level.Works ? "\u2713" : now.Level == Level.Act ? "!" : "\u2026";
            stateMark.Foreground = stateCard.BorderBrush = colour;
            stateTitle.Text = now.Title;
            stateAdvice.Text = now.Advice;
            stateSection = now.Section;
            stateHelp.Visibility = now.Section == null ? Visibility.Collapsed : Visibility.Visible;
            return now;
        }

        /// The bridge: whether it runs, starting it with SimHub, opening its window, choosing where it is.
        Border BridgeCard()
        {
            var stack = new StackPanel();
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(new TextBlock { Text = T("Bridge:") + " ", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            bridgeStatus = new TextBlock { FontSize = 14, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
            line.Children.Add(bridgeStatus);
            stack.Children.Add(line);

            var auto = new CheckBox
            {
                Content = T("Start the bridge with SimHub, in the tray, and stop it when SimHub closes"),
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
            var open = SmallButton(T("Open the bridge window"), PageStyle.Accent);
            open.Click += (s, e) =>
            {
                if (plugin.Bridge == null) return;
                bridgeMessage.Text = plugin.Bridge.Start(false) ?? "";
            };
            buttons.Children.Add(open);
            var choose = SmallButton(T("Choose where it is\u2026"), PageStyle.Idle);
            choose.Click += (s, e) =>
            {
                var pick = new Microsoft.Win32.OpenFileDialog
                {
                    Title = T("Where is {0}?", BridgeLauncher.ExeName),
                    Filter = "SC Telemetry bridge|" + BridgeLauncher.ExeName,
                    FileName = BridgeLauncher.ExeName
                };
                if (pick.ShowDialog() == true)
                {
                    plugin.BridgeChoice.Path = pick.FileName;
                    plugin.SaveBridgeChoice();
                    bridgeMessage.Text = T("Saved. The bridge is taken from {0}", pick.FileName);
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
            StackPanel families = FamiliesPage();
            properties = new PropertyPage(pm) { Visibility = Visibility.Collapsed };
            Border[] pills = { Pill(T("The main families")), Pill(T("All the properties")), Pill(T("Tested features")) };
            UIElement[] pages = { families, properties, new TestedPage { Visibility = Visibility.Collapsed } };
            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            Action<int> select = chosen =>
            {
                for (int i = 0; i < pills.Length; i++)
                {
                    pages[i].Visibility = i == chosen ? Visibility.Visible : Visibility.Collapsed;
                    pills[i].Background = i == chosen ? PageStyle.Accent : PageStyle.Idle;
                    ((TextBlock)pills[i].Child).Foreground = PageStyle.TextOn(pills[i].Background);
                }
            };
            for (int i = 0; i < pills.Length; i++)
            {
                int index = i;
                bar.Children.Add(pills[i]);
                OnPress(pills[i], ((TextBlock)pills[i].Child).Text, () => { select(index); Refresh(); });
            }
            select(0);
            selectOwn = select;
            var page = new StackPanel { Margin = new Thickness(16) };
            page.Children.Add(Heading(T("Build your own")));
            page.Children.Add(bar);
            foreach (UIElement part in pages) page.Children.Add(part);
            return page;
        }

        /// The families of values, explained: the first page of Build your own.
        StackPanel FamiliesPage()
        {
            var page = new StackPanel();
            page.Children.Add(Body(
                T("For making your own dashboard, lights or shaker effects from Star Citizen data. Each value below is a SimHub " +
                "property: type SCTelemetry in any SimHub property picker to find it. The ready-made profiles on Start here use the same values.")));
            // One row per family of values, from the most used to the most technical.
            var featureRows = new StackPanel();
            AddFeatureRow(featureRows, T("Ready-made warnings"),
                T("SCTelemetry.derived.*: hull_ratio, hull_low, shield_level, has_shields, hit_shield, hit_hull, hit_damage_shield, " +
                "hit_damage_hull, hit_annunciator_active, missile_warning_active, dead, downed. Worked out by the bridge, ready to bind."));
            AddFeatureRow(featureRows, T("Timed effects"),
                T("SCTelemetry.Explosion, Hit, Jump run once from 0 to 1 (4 s, 1.2 s, 1 s), so an effect lasts longer than the one frame " +
                "that started it. HitHull says the hit reached the hull; HitSide says front, back, left or right. " +
                "GStrain estimates blackout (up to 1) and redout (down to -1) from the G-force, and moves slowly.") + " " +
                T("JumpCharge goes from 0 to 1 while the quantum drive charges, then to 0 when it is ready; JumpArrival runs once when the travel ends (1.2 s); JumpCooldown falls from 1 to 0 over the drive's cooldown. " +
                "GearKick runs once when the landing gear starts to move and once when it locks (0.18 s); GearMoving is 1 in between.") + " " +
                T("BoostKick runs once when the boost starts (0.25 s)."));
            AddFeatureRow(featureRows, T("On foot or in the ship"),
                T("SCTelemetry.Stance: seated, foot, eva (a spacewalk), or empty. StanceChange runs once from 0 to 1 (1.5 s) when it changes. " +
                "SCTelemetry.View: ship, landing, quantum, combat, systems, or empty out of a ship. ViewChange runs once from 0 to 1 (1.2 s) when it changes, ViewFrom says what it was. " +
                "Heartbeat runs from 0 to 1 through each beat of your heart. " +
                "The ship's values stop while you are out of it; SCTelemetry.actor.* goes on: health, oxygen, heart rate, gravity."));
            AddFeatureRow(featureRows, T("Dashboard theme"),
                T("SCTelemetry.Theme: origin, rsi, aegis, anvil, drake, crusader, misc or default. Follows the ship, or the theme picked on Start here."));
            AddFeatureRow(featureRows, T("Every game value"),
                T("SCTelemetry.<path> for every field the game sends, about 20 times a second, for example SCTelemetry.vehicle.state.health. " +
                "Yes or no values read 1 or 0; names, such as a quantum drive state, are text. A list gives .count and its first items .0 to .7."));
            AddFeatureRow(featureRows, T("Connection"),
                T("SCTelemetry.Connected is 1 while data arrives. Use it to dim a dashboard when the game is not sending."));
            AddFeatureRow(featureRows, T("Test with a real flight"),
                T("Click Record in the bridge window and fly. Then play the flight back, in Demo, Recorded flight: every value moves again as it did in the game. " +
                "Loop start and Loop end repeat one part of it while you work on your dashboard or your effect."));
            featureRows.Children.Add(TutorialLink(T("Step by step: Record and replay"), Sections.Record));
            featureRows.Children.Add(TutorialLink(T("Step by step: Make an effect your own"), Sections.OwnEffect));
            featureRows.Children.Add(TutorialLink(T("Step by step: Your own dashboard"), Sections.OwnDashboard));
            page.Children.Add(Card(featureRows));
            page.Children.Add(Body(
                T("Test without the game: the Demo tab moves all of these values. Every name, with its type and its values, is under All the properties, above.")));
            page.Children.Add(Link(T("Where the values come from: Star Citizen telemetry service (SDK documentation)"),
                "https://github.com/cig-oss/starcitizen-sdk/blob/main/docs/telemetry-service.md"));
            page.Children.Add(LiveSection(3, T("Check what SimHub sees"), false));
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
                Text = T("SC Telemetry  {0}   (unofficial community plugin)", SCTelemetry.Version)
            };
            headerStatus = new TextBlock
            {
                FontSize = 13,
                Foreground = PageStyle.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 0, 0),
                Text = T("No data")
            };
            var titleRow = new DockPanel { Margin = new Thickness(12, 10, 12, 0) };
            ComboBox language = LanguagePicker();
            DockPanel.SetDock(language, Dock.Right);
            titleRow.Children.Add(language);
            var mark = new Image { Source = Logo.Mark(), Height = 44, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(mark, Dock.Left);
            titleRow.Children.Add(mark);
            DockPanel.SetDock(title, Dock.Left);
            titleRow.Children.Add(title);
            // Last, so it takes the room that is left: a long message is cut, never the word "unofficial".
            titleRow.Children.Add(headerStatus);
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
                OnPress(pills[i], tabs[i].Name, () => select(index));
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
            select(0);
            selectTab = select;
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
            row.Children.Add(new TextBlock { Text = text, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Foreground = PageStyle.Soft });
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

        internal static Button SmallButton(string text, Brush background)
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
        internal static Border Card(UIElement content)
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
            return new TextBlock { Text = text, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) };
        }

        void ToggleDemo()
        {
            if (Demo == null) StartDemo(); else StopDemo();
        }

        void StartDemo()
        {
            if (Replay != null) StopReplay();
            plugin.StartDemo(demoPick.SelectedIndex - 1);
            demoButton.Content = T("Stop demo");
            demoStatus.Text = T("Demo: starting, checking that sample data arrives...");
        }

        /// Stops the demo. 'why' is the line shown under the button.
        void StopDemo(string why = null)
        {
            plugin.StopDemo();
            demoButton.Content = T("Start demo");
            demoStatus.Text = why ?? T("Demo: stopped");
            UpdateStageCards(-1);
        }

        /// Makes a tab title or a pill work with the mouse and with the keyboard: Tab reaches it, Enter or Space presses it.
        static void OnPress(Border part, string name, Action press)
        {
            part.Cursor = System.Windows.Input.Cursors.Hand;
            part.Focusable = true;
            System.Windows.Automation.AutomationProperties.SetName(part, name);
            part.MouseLeftButtonUp += (s, e) => press();
            part.KeyDown += (s, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Enter && e.Key != System.Windows.Input.Key.Space) return;
                e.Handled = true;
                press();
            };
        }

        static Border Pill(string text)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Background = PageStyle.Idle,
                Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13 }
            };
        }

        internal static TextBlock Link(string text, string url)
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
            Feed feed = plugin.CurrentFeed;
            bool running = DemoArrives(feed);
            // The explosion and the G-force fade outlast their frames: the plugin's own values say whether they still play.
            bool exploding = running && feed.Explosion > 0;
            bool strained = running && feed.GStrain != 0;
            for (int i = 0; i < stageBorders.Length; i++)
            {
                bool on = i == current;
                stageBorders[i].BorderBrush = on ? PageStyle.Accent : null;
                stageBorders[i].BorderThickness = on ? new Thickness(2) : new Thickness(0);
                // On a card with several moments, the NOW line also names the one of the frame it sent: Align, Travel, Low hull...
                DemoFrame last = Demo != null ? Demo.Last : null;
                string phaseTag = on && last != null && last.Stage == i && last.Phase.Length > 0 ? ": " + T(last.Phase) : "";
                stageTitles[i].Text = (i + 1) + ". " + T(DemoStages.StageName(i)) + (on && Demo != null ? "   -  " + T("NOW") + phaseTag : "");
                bool drives = on && running && last != null && last.Stage == i;
                Reaction[] outputs = stageReactions[i];
                outputs[0]?.Show(drives);
                outputs[1]?.Show(drives && (last.LightsOn || exploding || strained));
                outputs[2]?.Show(drives && (DemoStages.Stage(i).ShakersOn(last.U) || exploding));
                outputs[3]?.Show(drives);
                outputs[4]?.Show(drives && !exploding && (last.MatrixOn || feed.Hit > 0));
            }
            banner.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            DemoFrame sent = Demo != null ? Demo.Last : null;
            if (running && sent != null)
            {
                // Out of the ship, the game sends none of these.
                meters[0].Value = sent.Aboard ? sent.Speed : 0;
                meters[1].Value = sent.Aboard ? sent.GForce : 0;
                meters[2].Value = sent.Aboard ? sent.Shield : 0;
                meters[3].Value = sent.Aboard ? sent.Hull : 0;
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
        static string YesNo(double flag) { return flag > 0.5 ? T("yes") : T("no"); }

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
            return value == null ? T("SimHub does not know it") : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// What SimHub needs for the bass shakers: Star Citizen chosen as its game.
        string ShakersText()
        {
            return GameDefinition.IsSelected(pm?.GameName)
                ? T("Ready: Star Citizen is SimHub's game")
                : T("Silent: choose {0} on SimHub's Home page", GamePacket.GameTitle);
        }

        void Refresh()
        {
            Feed feed = plugin.CurrentFeed;
            try
            {
                ShowDemo(feed);
                ShowReplay(feed);
                bridgeStatus.Text = plugin.Bridge == null ? T("The plugin is stopped") : plugin.Bridge.Status();
                ShowTiles(feed, ShowState(feed));
                ShowDetails(feed);
                ShowImportAgain();
                if (pitchRow.IsVisible || plugin.Pitch.Over) pitchRow.Look();
                properties.Refresh();
            }
            catch (Exception problem)
            {
                // This runs on SimHub's own window thread: an error let through here would close SimHub.
                headerStatus.Text = T("Page error: {0}", problem.Message);
            }
        }

        /// The demo's data reaches SimHub: its frames arrive now. Banner, tile, header and status agree on it.
        bool DemoArrives(Feed feed)
        {
            return Demo != null && feed != null && feed.Connected && feed.Text("actor.state.player_name") == DemoFrame.PlayerName;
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
                StopDemo(Demo.StoppedBecause);
                return;
            }
            if (DemoArrives(feed))
            {
                int st = Demo.Stage;
                demoStatus.Text = Demo.Hold >= 0
                    ? T("Demo running: sample data is reaching SimHub. Repeating stage {0}. {1}.", st + 1, T(DemoStages.StageName(st)))
                    : T("Demo running: sample data is reaching SimHub. Now stage {0} of {1}. {2}.", st + 1, DemoStages.StageCount, T(DemoStages.StageName(st)));
                if (!GameDefinition.IsSelected(pm?.GameName))
                    demoStatus.Text += "\n" + T("Bass shakers stay silent: choose {0} on SimHub's Home page, Change active game.", GamePacket.GameTitle);
                UpdateStageCards(st);
            }
            else if (DemoFailed(feed))
            {
                demoStatus.Text = T("Demo failed: no sample data arrived on 127.0.0.1:{0}. Another program may use that port. Stop the demo and check the SimHub log.", SCTelemetry.FeedPort);
            }
        }

        /// The recorded flight reaches SimHub: it plays, and frames arrive now.
        bool ReplayArrives(Feed feed)
        {
            return Replay != null && feed != null && feed.Connected && Replay.Playing;
        }

        void ShowReplay(Feed feed)
        {
            // Also once the flight stopped: the player switches an effect on in SimHub, comes back and sees it.
            if (flight != null && flight.View.IsVisible) flight.ShowSwitches(output => Switches.Read(pm, output));
            if (Replay == null || feed == null) return;
            // It stopped by itself: at its end, for live game data, or for a file it cannot play.
            if (Replay.StoppedBecause != null)
            {
                StopReplay(Replay.StoppedBecause);
                return;
            }
            ShowReplayButton();
            ShowFlight();
            if (!Replay.Playing) return;
            // Nothing at all came through the port since SimHub started.
            if (feed.PacketsTotal == 0 && Replay.SecondsPlaying > 3)
            {
                SayReplay(T("Replay failed: no data arrived on 127.0.0.1:{0}. Another program may use that port.", SCTelemetry.FeedPort));
                return;
            }
            SayReplay(GameDefinition.IsSelected(pm?.GameName) ? "" : T("Bass shakers stay silent: choose {0} on SimHub's Home page, Change active game.", GamePacket.GameTitle));
            (plugin.Flight == Recording.Sample ? sampleBanner : replayBanner).Visibility = Visibility.Visible;
            if (flight == null) return;
            flight.Show(Replay.Position, true);
            // Out of the ship, the game sends none of these.
            flight.ShowValues(feed.Text("vehicle.state.name").Length == 0 ? "" : string.Join("     ",
                feed.Text("vehicle.state.name"),
                T("Speed") + " " + Show(feed.Number("vehicle.state.flight.instruments.speed"), "0") + " m/s",
                T("G-load") + " " + Show(feed.Number("vehicle.state.flight.instruments.g_meter.current"), "0.0"),
                T("Shield") + " " + Percent(feed.Number("derived.shield_level")),
                T("Hull") + " " + Percent(feed.Number("derived.hull_ratio"))));
        }

        /// Seconds as minutes and seconds: 75 gives 1:15.
        internal static string Minutes(double seconds)
        {
            return ((int)seconds / 60) + ":" + ((int)seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// Whether the game reports a ship. Without one, every ship value reads 0.
        static bool InShip(Feed feed) { return feed.Text("vehicle.state.name").Length > 0; }

        void ShowTiles(Feed feed, Diagnosis now)
        {
            bool connected = feed != null && feed.Connected;
            string rate = feed == null ? "0" : Show(feed.PacketsPerSec, "0");
            // The demo only counts as running once its data arrives, as on the Demo tab.
            bool demoArrives = DemoArrives(feed);
            bool replayArrives = ReplayArrives(feed);
            // While the demo runs, the values here are its samples, not the game's: say so.
            tileConn.Text = feed == null ? T("Off") : demoArrives ? T("Demo") : replayArrives ? T("Replay") : connected ? T("Connected") : T("Waiting");
            tilePps.Text = rate;
            // Out of the ship, every ship value reads 0: a dash, not a ship at 0 %. Also a dash when nothing arrives: the feed keeps the
            // last values, and those of a demo, a replay or a closed game would read as the ship of now.
            bool levels = connected && InShip(feed);
            tileHull.Text = levels ? Percent(feed.Number("derived.hull_ratio")) : "-";
            tileShield.Text = levels ? Percent(feed.Number("derived.shield_level")) : "-";
            headerStatus.Text = demoArrives ? T("Demo running, stage {0} of {1}", Demo.Stage + 1, DemoStages.StageCount)
                : DemoFailed(feed) ? T("Demo failed: no sample data")
                : Demo != null ? T("Demo starting")
                : replayArrives ? T("Replay running, {0} of {1}", Minutes(Replay.Position), Minutes(Replay.Length))
                : connected && now.Level != Level.Act ? T("Connected  {0} packets/s", rate) : now.Title;
        }

        /// Fills the panels: connection, health and quantum drive on Live status; SimHub's own reading on Build your own.
        void ShowDetails(Feed feed)
        {
            liveSections[3].Text = Table(
                "SCTelemetry.derived.hull_low", FromSimHub("SCTelemetry.derived.hull_low"),
                "SCTelemetry.vehicle.state.health", FromSimHub("SCTelemetry.vehicle.state.health"));
            if (feed == null)
            {
                liveSections[0].Text = T("The plugin is stopped.");
                liveSections[1].Text = liveSections[2].Text = "";
                return;
            }
            const string drive = "vehicle.state.quantum_travel.";
            liveSections[0].Text = Table(
                T("Receiver"), plugin.ReceiverStatusShown,
                T("Bass shakers"), ShakersText(),
                T("Frames received"), Show(feed.PacketsTotal, "0"),
                T("Frames it could not read"), Show(feed.ParseErrors, "0"));
            if (!feed.Connected)
            {
                liveSections[1].Text = liveSections[2].Text = T("No data yet.");
                return;
            }
            bool ship = InShip(feed);   // out of it, a dash, as on the tiles
            liveSections[1].Text = Table(
                T("Hull"), ship ? Percent(feed.Number("derived.hull_ratio")) : "-",
                T("Hull low"), YesNo(feed.Number("derived.hull_low")),
                T("Shield"), ship ? Percent(feed.Number("derived.shield_level")) : "-",
                T("Shield hit"), YesNo(feed.Number("derived.hit_shield")),
                T("Hull hit"), YesNo(feed.Number("derived.hit_hull")),
                T("Downed"), YesNo(feed.Number("derived.downed")));
            string state = feed.Text(drive + "state").Replace("QUANTUM_TRAVEL_STATE_", "").Replace('_', ' ').ToLowerInvariant();
            liveSections[2].Text = Table(
                T("State"), state.Length == 0 ? "-" : T(state),
                T("Spool"), Percent(feed.Number(drive + "spool_ratio")),
                T("Calibration"), Percent(feed.Number(drive + "calibration_ratio")),
                T("Seconds to arrival"), Show(feed.Number(drive + "eta_seconds"), "0"),
                T("Distance to go"), Show(feed.Number(drive + "remaining_distance_m") / 1000.0, "#,0") + " km");
        }
    }
}
