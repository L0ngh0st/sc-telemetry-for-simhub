// The Recorded flight page once a flight is read: the line of time and the loop, for the player strip, then the effects, one tab per output, then why
// the chosen one plays or stays silent. That panel sits under the list and never moves the lines: the player chooses, then reads below.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// What a recorded flight plays. One cursor runs through the line of time, the effects and the curve.
    sealed class FlightView
    {
        /// A play this short, in seconds, still lights its line long enough to be seen.
        const double Hold = 0.5;
        /// The labels are all as wide, so the bars, the curve and the cursor line up.
        const double LabelWidth = 340;
        const double Edge = 3, EdgeSpace = 9;

        sealed class Row
        {
            public Track Track;
            public Border Line;
            public TrackBar Bar;
            public TextBlock Name, Switch;
        }

        /// For the player strip: the buttons of the loop, and the line of time with the ship's values.
        public readonly StackPanel Loops, Timeline;
        /// The effects, and under them the reasons of the chosen one.
        public readonly StackPanel View;
        readonly double length;
        readonly TextBlock time, values, loopText;
        readonly TrackBar progress;
        readonly Button loopEffect;
        readonly List<Row> rows = new List<Row>();
        readonly Dictionary<Track, Hyperlink> links = new Dictionary<Track, Hyperlink>();
        /// One mark per output, beside the name of its tab: lit while one of its effects plays, so the closed tabs still tell it.
        readonly List<UIElement> marks = new List<UIElement>();
        /// The switches of each output, or null when they cannot be read.
        readonly Dictionary<string, Switches> switches = new Dictionary<string, Switches>();
        /// The effects that SimHub does not play: switched off, muted, or not in its loaded profile.
        readonly HashSet<Track> off = new HashSet<Track>();

        double position;
        bool playing;
        /// While the player holds the cursor, the flight does not move it.
        bool held;
        double? loopFrom, loopTo;

        // The chosen effect, and the panel that explains it.
        Track chosen;
        readonly Border panel;
        CurveBar curve;
        TextBlock flightLine, simHubLine;

        /// The player chose a moment, in seconds.
        public event Action<double> Picked;
        /// The player set or removed the part that repeats.
        public event Action LoopChanged;

        /// Where the flight is, in seconds.
        public double Position { get { return position; } }
        public double Length { get { return length; } }
        /// The part that repeats, or null.
        public Loop Loop { get { return loopFrom == null || loopTo == null ? null : new Loop(loopFrom.Value, loopTo.Value); } }

        public FlightView(Track[] tracks, double length)
        {
            this.length = length;
            Loops = new StackPanel { Orientation = Orientation.Horizontal };
            Loops.Children.Add(loopEffect = Act("", () => { if (loopFrom != null) SetLoop(null, null); else LoopEffect(chosen); }));
            Loops.Children.Add(Act(T("Loop start"), () => SetLoop(position, loopTo > position ? loopTo : null)));
            Loops.Children.Add(Act(T("Loop end"), () => SetLoop(loopFrom < position ? loopFrom : 0.0, position)));

            Timeline = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            time = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            progress = Pickable(new TrackBar(null, length, 18));
            Timeline.Children.Add(Line(time, progress));
            var under = new DockPanel { Margin = new Thickness(LabelWidth, 6, 0, 0) };
            loopText = new TextBlock { FontSize = 13, Foreground = PageStyle.Amber, Margin = new Thickness(12, 0, 0, 0) };
            DockPanel.SetDock(loopText, Dock.Right);
            under.Children.Add(loopText);
            // A space, so the page keeps its height when the game sends no values.
            under.Children.Add(values = new TextBlock { Text = " ", FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Soft });
            Timeline.Children.Add(under);

            var list = new StackPanel();
            TextBlock choose = Title(T("Select reviewed effect"));
            choose.Margin = new Thickness(0, 0, 0, 6);
            list.Children.Add(choose);
            string[] outputs = StarCitizenTelemetry.Timeline.Outputs;
            string[] names = { T("Bass shakers"), T("Motor shakers"), T("Lights"), T("Light strip"), T("Light matrix") };
            // One tab per output, so the reasons of the chosen effect stay in sight under a short list.
            Track[][] each = outputs.Select(output => tracks.Where(track => track.Output == output).OrderBy(track => track.Stretches.Length == 0).ToArray()).ToArray();
            var pages = new StackPanel[outputs.Length];
            for (int i = 0; i < outputs.Length; i++)
            {
                pages[i] = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                AddOutput(pages[i], names[i], each[i].Where(track => track.Stretches.Length > 0));
                AddSilent(pages[i], each[i].Where(track => track.Stretches.Length == 0).ToArray());
            }
            View = new StackPanel();
            View.Children.Add(TelemetryPage.Card(list));
            // As high for every effect, so nothing under it moves.
            panel = TelemetryPage.Card(null);
            panel.MinHeight = CurveHeight + panel.Padding.Top + panel.Padding.Bottom + 8;
            View.Children.Add(panel);
            ShowSwitches(output => null);
            // Opens on the first output that this flight plays. A tab opens on its first effect.
            int first = Math.Max(0, Array.FindIndex(each, effects => effects.Any(track => track.Stretches.Length > 0)));
            list.Children.Add(TelemetryPage.Tabs(names, pages, first, new Thickness(0), i => { if (chosen?.Output != outputs[i]) Choose(each[i].FirstOrDefault()); }, marks));
            Show(0, false);
        }

        const double CurveHeight = 84;

        static Button Act(string text, Action act)
        {
            Button button = TelemetryPage.SmallButton(text, PageStyle.Idle);
            button.Click += (s, e) => act();
            return button;
        }

        static DockPanel Line(FrameworkElement label, FrameworkElement bar)
        {
            var row = new DockPanel();
            label.Width = LabelWidth;
            label.VerticalAlignment = bar.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(label, Dock.Left);
            row.Children.Add(label);
            row.Children.Add(bar);
            return row;
        }

        /// One line per effect of this output that plays in this flight.
        void AddOutput(StackPanel into, string title, IEnumerable<Track> tracks)
        {
            foreach (Track each in tracks)
            {
                Track track = each;
                var name = new TextBlock { Text = track.Name, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
                var state = new TextBlock { FontSize = 13, Foreground = PageStyle.Amber, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var label = new StackPanel { Orientation = Orientation.Horizontal };
                label.Children.Add(name);
                label.Children.Add(state);
                TrackBar bar = Pickable(new TrackBar(track.Stretches, length, 14));
                // A click on the bar goes to that moment, and also shows its reasons.
                bar.Picked += seconds => Choose(track);
                DockPanel content = Line(label, bar);
                label.Width = LabelWidth - Edge - EdgeSpace;
                // Without a background, only the letters take the click.
                var line = new Border { BorderThickness = new Thickness(Edge, 0, 0, 0), Padding = new Thickness(EdgeSpace, 3, 0, 3), Background = Brushes.Transparent, Cursor = Cursors.Hand, Focusable = true, Child = content };
                AutomationProperties.SetName(line, title + ", " + track.Name);
                line.MouseLeftButtonUp += (s, e) => Choose(track);
                line.KeyDown += (s, e) =>
                {
                    if (e.Key != Key.Enter && e.Key != Key.Space) return;
                    e.Handled = true;
                    Choose(track);
                };
                into.Children.Add(line);
                rows.Add(new Row { Track = track, Line = line, Bar = bar, Name = name, Switch = state });
            }
        }

        /// The effects of an output that this flight does not play: their number, and their names once it is opened.
        void AddSilent(StackPanel into, Track[] silent)
        {
            int count = silent.Length;
            if (count == 0) return;
            var names = new TextBlock { Visibility = Visibility.Collapsed, FontSize = 13, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Muted, Margin = new Thickness(Edge + EdgeSpace, 6, 0, 0) };
            foreach (Track each in silent)
            {
                Track track = each;
                var link = new Hyperlink(new Run(track.Name));
                link.Click += (s, e) => Choose(track);
                if (names.Inlines.Count > 0) names.Inlines.Add(new Run(", "));
                names.Inlines.Add(link);
                links[track] = link;
            }
            string title = count == 1 ? T("1 effect does not play in this flight") : T("{0} effects do not play in this flight", count);
            Button fold = null;
            fold = Act("\u25B8  " + title, () =>
            {
                bool open = names.Visibility != Visibility.Visible;
                names.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                fold.Content = (open ? "\u25BE  " : "\u25B8  ") + title;
            });
            fold.HorizontalAlignment = HorizontalAlignment.Left;
            fold.Margin = new Thickness(Edge + EdgeSpace, 8, 0, 0);
            into.Children.Add(fold);
            into.Children.Add(names);
        }

        T1 Pickable<T1>(T1 bar) where T1 : TrackBar
        {
            bar.Picking += seconds => { held = true; Place(seconds, false); };
            bar.Picked += seconds =>
            {
                // Out of the part that repeats, the player wants to go on from there.
                if (Loop != null && (seconds < loopFrom || seconds > loopTo)) SetLoop(null, null);
                Show(seconds, false);
                Picked?.Invoke(seconds);
            };
            // Also comes just before Picked: the cursor goes back where the flight is, then to the chosen moment.
            bar.PickLost += () => { held = false; Place(position, false); };
            return bar;
        }

        /// Shows a part that already repeats.
        public void Repeat(Loop part) { SetLoop(part.From, part.To); }

        void SetLoop(double? from, double? to)
        {
            if (from != null && to != null)
            {
                // Never shorter than the sender plays, and never past the end.
                to = Math.Min(length, Math.Max(to.Value, from.Value + Loop.Shortest));
                from = Math.Max(0.0, Math.Min(from.Value, to.Value - Loop.Shortest));
            }
            loopFrom = from;
            loopTo = to;
            ShowLoop();
            LoopChanged?.Invoke();
        }

        void ShowLoop()
        {
            loopEffect.Content = loopFrom == null ? T("Loop this effect") : T("Stop looping");
            loopEffect.IsEnabled = loopFrom != null || (chosen != null && chosen.Stretches.Length > 0);
            loopText.Text = loopFrom == null ? "" : loopTo == null ? T("From {0}: now choose its end.", Tenths(loopFrom.Value)) : T("Repeats from {0} to {1}.", Tenths(loopFrom.Value), Tenths(loopTo.Value));
            progress.Mark(loopFrom, loopTo);
        }

        /// Seconds as minutes, seconds and tenths: 75.25 gives 1:15.2.
        static string Tenths(double seconds)
        {
            int tenths = (int)(seconds * 10 + 0.001);
            return TelemetryPage.Minutes(tenths / 10) + "." + tenths % 10;
        }

        /// Shows the reasons of an effect in the panel under the list.
        void Choose(Track track)
        {
            if (track == null || track == chosen) return;
            chosen = track;
            foreach (Row row in rows)
            {
                row.Line.Background = row.Track == track ? PageStyle.Idle : Brushes.Transparent;
                row.Line.BorderBrush = row.Track == track ? PageStyle.Accent : Brushes.Transparent;
            }
            foreach (var link in links) link.Value.Foreground = link.Key == track ? PageStyle.AccentLight : PageStyle.Soft;
            panel.Child = Reasons(track);
            ShowLoop();
            Place(cursor, playing && !held);
        }

        DockPanel Reasons(Track track)
        {
            var text = new StackPanel();
            text.Children.Add(Title(T("Preview {0}", track.Name)));
            text.Children.Add(Reason(track.When, PageStyle.Soft));
            text.Children.Add(flightLine = Reason("", PageStyle.Soft));
            text.Children.Add(simHubLine = Reason("", PageStyle.Soft));
            text.Margin = new Thickness(0, 0, 12, 0);
            curve = Pickable(new CurveBar(track, length, CurveHeight));
            // Nothing to draw for a value that never came.
            if (!track.Curve.Sent) curve.Visibility = Visibility.Hidden;
            DockPanel line = Line(text, curve);
            text.Width = LabelWidth - text.Margin.Right;
            text.VerticalAlignment = curve.VerticalAlignment = VerticalAlignment.Top;
            return line;
        }

        static TextBlock Title(string text)
        {
            return new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White };
        }

        static TextBlock Reason(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = colour, Margin = new Thickness(0, 4, 0, 0) };
        }

        /// Repeats the play under the cursor or the next one, with a second before and after, and goes there.
        void LoopEffect(Track track)
        {
            if (track == null || track.Stretches.Length == 0) return;
            int next = Array.FindIndex(track.Stretches, stretch => stretch.To >= position);
            Stretch play = track.Stretches[Math.Max(0, next)];
            SetLoop(Math.Max(0.0, play.From - 1), play.To + 1);
            Show(loopFrom.Value, false);
            Picked?.Invoke(loopFrom.Value);
        }

        /// The two reasons an effect can be silent: the flight, at the cursor, and SimHub.
        void ShowReasons()
        {
            if (chosen == null) return;
            Track track = chosen;
            double at = cursor;
            bool plays = track.Plays(at - Hold, at), sent = track.Curve.Sent;
            double low, high;
            string value = "";
            if (track.Curve.At(at, out low, out high) && track.Unit.Length > 0)
                value = " (" + (track.Show(low) == track.Show(high) ? track.Show(high) : track.Show(low) + " - " + track.Show(high)) + ")";
            if (!sent) Say(flightLine, false, T("The game never sent this value in this flight."));
            else if (plays) Say(flightLine, true, T("Flight: it plays now") + value);
            else if (track.Stretches.Length > 0) Say(flightLine, false, T("Flight: nothing sets it off now") + value);
            else if (track.Unit.Length > 0 && track.StaysInLimits)
                Say(flightLine, false, T("Flight: from {0} to {1}, it never reaches its limit", track.Show(track.Curve.Lowest), track.Show(track.Curve.Highest)));
            else Say(flightLine, false, T("Flight: nothing ever sets it off"));

            Switches read;
            switches.TryGetValue(track.Output, out read);
            bool? on = read?.IsOn(track);
            double? gain = read?.Gain(track);
            if (read == null)
            {
                // Not a fault: a strip or a matrix works on many devices, and only an Arduino's profile can be read.
                bool device = track.Output == StarCitizenTelemetry.Timeline.Strip || track.Output == StarCitizenTelemetry.Timeline.Matrix;
                simHubLine.Text = device ? T("SimHub: not found on an Arduino. This page cannot see other devices.") : T("SimHub: its switch cannot be read");
                simHubLine.Foreground = PageStyle.Muted;
            }
            else if (on == null) Say(simHubLine, false, T("SimHub: not in the loaded profile, {0}", read.Profile));
            else if (on == false) Say(simHubLine, false, T("SimHub: switched off or muted, or its group is"));
            else if (read.Muted) Say(simHubLine, false, T("SimHub: on, but the whole output is muted"));
            else if (gain <= 0) Say(simHubLine, false, T("SimHub: on, but its gain is 0"));
            else Say(simHubLine, true, gain == null ? T("SimHub: on") : T("SimHub: on, at {0} % of its full strength", gain.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
        }

        /// A check mark when this is not what keeps the effect silent, a cross when it is.
        static void Say(TextBlock line, bool good, string text)
        {
            line.Text = (good ? "\u2713  " : "\u2717  ") + text;
            line.Foreground = good ? PageStyle.AccentLight : PageStyle.Amber;
        }

        /// Moves the cursor. 'playing' is false once the flight stopped: nothing plays then, wherever the cursor is.
        public void Show(double position, bool playing)
        {
            this.position = position;
            this.playing = playing;
            if (!held) Place(position, playing);
        }

        /// Where the cursor is drawn: on the flight, or under the pointer that drags it.
        double cursor;

        void Place(double position, bool playing)
        {
            cursor = position;
            time.Text = TelemetryPage.Minutes(position) + " / " + TelemetryPage.Minutes(length);
            progress.Show(position, playing);
            foreach (Row row in rows)
            {
                bool on = playing && !off.Contains(row.Track) && row.Track.Plays(position - Hold, position);
                row.Bar.Show(position, playing && !off.Contains(row.Track));
                row.Name.Foreground = on ? Brushes.White : PageStyle.Soft;
            }
            for (int i = 0; i < marks.Count; i++)
                marks[i].Opacity = playing && rows.Any(row => row.Track.Output == StarCitizenTelemetry.Timeline.Outputs[i] && !off.Contains(row.Track) && row.Track.Plays(position - Hold, position)) ? 1 : 0;
            if (curve == null) return;
            curve.Show(position, playing);
            ShowReasons();
        }

        /// Marks the effects that SimHub will not play. 'read' gives the switches of one output, or null when they are not known.
        public void ShowSwitches(Func<string, Switches> read)
        {
            off.Clear();
            foreach (string output in StarCitizenTelemetry.Timeline.Outputs)
            {
                Switches found = switches[output] = read(output);
                foreach (Row row in rows.Where(row => row.Track.Output == output))
                {
                    bool? on = found?.IsOn(row.Track);
                    bool silent = found != null && (found.Muted || on != true);
                    if (silent) off.Add(row.Track);
                    row.Switch.Text = !silent ? "" : on == null ? T("not loaded") : on == false ? T("off") : T("muted");
                    row.Bar.Opacity = silent ? 0.35 : 1;
                }
            }
            ShowReasons();
        }

        /// The ship's values where the cursor is. They stay once the flight stopped, as the cursor does.
        public void ShowValues(string text)
        {
            values.Text = text.Length > 0 ? text : " ";
        }
    }
}
