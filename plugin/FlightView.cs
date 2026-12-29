// The body of the Recorded flight page: the line of time, one line per effect, and why the chosen effect plays or stays silent.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// What a recorded flight plays: its line of time, then one line per effect with the moments it plays. One cursor runs
    /// through them all.
    sealed class FlightView
    {
        /// A play this short, in seconds, still lights its line long enough to be seen.
        const double Hold = 0.5;
        /// The labels are all as wide, so the bars and the cursor line up.
        const double LabelWidth = 290;

        sealed class Row
        {
            public Track Track;
            public TrackBar Bar;
            public TextBlock Dot, Name, Switch;
        }

        public readonly Border View;
        readonly double length;
        readonly TextBlock time, values, note, loopText;
        readonly TrackBar progress;
        readonly Button loopOff;
        readonly List<Row> rows = new List<Row>();
        /// For each output, the line that names the profile SimHub has loaded, and its switches when they can be read.
        readonly Dictionary<string, TextBlock> profiles = new Dictionary<string, TextBlock>();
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
        Border panel;
        CurveBar curve;
        TextBlock now, flightLine, simHubLine, hint;

        /// The player chose a moment, in seconds.
        public event Action<double> Picked;
        /// The player set or removed the part that repeats.
        public event Action LoopChanged;

        /// The part that repeats, or null.
        public Loop Loop { get { return loopFrom == null || loopTo == null ? null : new Loop(loopFrom.Value, loopTo.Value); } }

        public FlightView(Track[] tracks, double length)
        {
            this.length = length;
            var stack = new StackPanel();
            time = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            progress = Pickable(new TrackBar(null, length, 14));
            stack.Children.Add(Line(time, progress));
            stack.Children.Add(Small(T("Click on a bar, or drag along it, to play from that moment. Click on the name of an effect to see why it plays or stays silent.")));

            var loop = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            loop.Children.Add(Act(T("Loop from here"), () => SetLoop(position, loopTo > position ? loopTo : null)));
            loop.Children.Add(Act(T("Loop to here"), () => SetLoop(loopFrom < position ? loopFrom : 0.0, position)));
            loop.Children.Add(loopOff = Act(T("Stop looping"), () => SetLoop(null, null)));
            loop.Children.Add(loopText = new TextBlock { FontSize = 13, Foreground = PageStyle.Soft, VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(loop);

            values = new TextBlock { FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Soft, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            stack.Children.Add(values);
            AddOutput(stack, T("Bass shakers"), tracks, Timeline.Shakers);
            AddOutput(stack, T("Motor shakers"), tracks, Timeline.Motors);
            AddOutput(stack, T("Lights"), tracks, Timeline.Lights);
            note = Small("");
            note.Margin = new Thickness(0, 16, 0, 0);
            stack.Children.Add(note);
            View = TelemetryPage.Card(stack);
            ShowSwitches(output => null);
            ShowLoop();
            Show(0, false);
        }

        static TextBlock Small(string text)
        {
            return new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Muted, Margin = new Thickness(0, 6, 0, 0) };
        }

        static Button Act(string text, Action act)
        {
            Button button = TelemetryPage.SmallButton(text, PageStyle.Idle);
            button.Click += (s, e) => act();
            return button;
        }

        static DockPanel Line(FrameworkElement label, FrameworkElement bar)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            label.Width = LabelWidth;
            label.VerticalAlignment = bar.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(label, Dock.Left);
            row.Children.Add(label);
            row.Children.Add(bar);
            return row;
        }

        /// The effects of one output that play in this flight, then the names of those that do not.
        void AddOutput(StackPanel into, string title, Track[] tracks, string output)
        {
            into.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 14, 0, 2) });
            var profile = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Muted, Margin = new Thickness(0, 0, 0, 2) };
            profiles[output] = profile;
            into.Children.Add(profile);
            Track[] all = tracks.Where(track => track.Output == output).ToArray();
            foreach (Track track in all.Where(track => track.Stretches.Length > 0))
            {
                // The same dots as on the stage cards: full while it plays.
                var dot = new TextBlock { FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 13, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                var name = new TextBlock { Text = track.Name, FontSize = 14, TextDecorations = TextDecorations.Underline, VerticalAlignment = VerticalAlignment.Center };
                var state = new TextBlock { FontSize = 13, Foreground = PageStyle.Amber, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                // Without a background, only the letters take the click.
                var label = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand };
                label.Children.Add(dot);
                label.Children.Add(name);
                label.Children.Add(state);
                TrackBar bar = Pickable(new TrackBar(track.Stretches, length, 12));
                DockPanel line = Line(label, bar);
                label.MouseLeftButtonUp += (s, e) => Choose(track, into, line);
                into.Children.Add(line);
                rows.Add(new Row { Track = track, Bar = bar, Dot = dot, Name = name, Switch = state });
            }
            Track[] silent = all.Where(track => track.Stretches.Length == 0).ToArray();
            if (silent.Length == 0) return;
            TextBlock names = Small("");
            // The names take the place of {0}, each one a link.
            string[] around = T("Not in this flight: {0}").Split(new[] { "{0}" }, 2, StringSplitOptions.None);
            names.Inlines.Add(new Run(around[0]));
            for (int i = 0; i < silent.Length; i++)
            {
                Track track = silent[i];
                var link = new Hyperlink(new Run(track.Name)) { Foreground = PageStyle.Soft };
                link.Click += (s, e) => Choose(track, into, names);
                if (i > 0) names.Inlines.Add(new Run(", "));
                names.Inlines.Add(link);
            }
            if (around.Length > 1) names.Inlines.Add(new Run(around[1]));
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
            loopOff.Visibility = loopFrom == null ? Visibility.Collapsed : Visibility.Visible;
            loopText.Text = loopFrom == null ? "" : loopTo == null ? T("From {0}: now choose its end.", Tenths(loopFrom.Value)) : T("Repeats from {0} to {1}.", Tenths(loopFrom.Value), Tenths(loopTo.Value));
            progress.Mark(loopFrom, loopTo);
        }

        /// Seconds as minutes, seconds and tenths: 75.25 gives 1:15.2.
        static string Tenths(double seconds)
        {
            int tenths = (int)(seconds * 10 + 0.001);
            return TelemetryPage.Minutes(tenths / 10) + "." + tenths % 10;
        }

        /// Opens the panel of an effect under its name, or closes it when it was open.
        void Choose(Track track, StackPanel into, UIElement under)
        {
            if (panel != null) ((Panel)panel.Parent).Children.Remove(panel);
            panel = null;
            chosen = chosen == track ? null : track;
            if (chosen == null) return;
            panel = Panel(track);
            into.Children.Insert(into.Children.IndexOf(under) + 1, panel);
            ShowReasons();
            Place(position, playing);
        }

        Border Panel(Track track)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = track.Name, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            stack.Children.Add(Reason(track.When, PageStyle.Soft));
            stack.Children.Add(flightLine = Reason("", PageStyle.Soft));
            stack.Children.Add(simHubLine = Reason("", PageStyle.Soft));
            stack.Children.Add(hint = Reason(T("If you feel or see nothing, check the device and its output in SimHub."), PageStyle.Muted));

            var label = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            label.Children.Add(new TextBlock { Text = track.Value, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            label.Children.Add(now = new TextBlock { FontSize = 13, Foreground = PageStyle.AccentLight });
            if (track.Curve.Sent && track.Unit.Length > 0)
                label.Children.Add(new TextBlock { Text = T("From {0} to {1} in this flight", track.Show(track.Curve.Lowest), track.Show(track.Curve.Highest)), FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Muted });
            string limits = string.Join(", ", new[] { track.Above, track.Below }.Where(limit => limit != null).Select(limit => track.Show(limit.Value)));
            if (limits.Length > 0) label.Children.Add(new TextBlock { Text = T("Dashed line, its limit: {0}", limits), FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = PageStyle.Amber });
            curve = Pickable(new CurveBar(track, length, 84));
            DockPanel line = Line(label, curve);
            // Shorter by the panel's own edge and margins, so its cursor lines up with the others.
            label.Width = LabelWidth - PanelLeft - PanelSpace - label.Margin.Right;
            line.Margin = new Thickness(0, 8, 0, 0);
            if (track.Curve.Sent) stack.Children.Add(line);
            if (track.Stretches.Length > 0)
            {
                Button loop = Act(T("Loop this effect"), () => LoopEffect(track));
                loop.HorizontalAlignment = HorizontalAlignment.Left;
                loop.Margin = new Thickness(0, 8, 0, 0);
                stack.Children.Add(loop);
            }
            // No room on the right: the bars above end there.
            return new Border { BorderBrush = PageStyle.Accent, BorderThickness = new Thickness(PanelLeft, 0, 0, 0), Padding = new Thickness(PanelSpace, 4, 0, 6), Margin = new Thickness(0, 6, 0, 8), Child = stack };
        }

        const double PanelLeft = 2, PanelSpace = 12;

        static TextBlock Reason(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = colour, Margin = new Thickness(0, 4, 0, 0) };
        }

        /// Repeats the play under the cursor or the next one, with a second before and after, and goes there.
        void LoopEffect(Track track)
        {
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
            if (!sent) Say(flightLine, false, T("The game never sent this value in this flight."));
            else if (plays) Say(flightLine, true, T("In the flight: it plays at this moment."));
            else if (track.Stretches.Length > 0) Say(flightLine, false, T("In the flight: nothing sets it off at this moment. It plays {0} times in all.", track.Stretches.Length));
            else if (track.Above != null || track.Below != null) Say(flightLine, false, T("In the flight: it never reaches its limit."));
            else Say(flightLine, false, T("In the flight: nothing ever sets it off."));

            Switches read;
            switches.TryGetValue(track.Output, out read);
            bool? on = read?.IsOn(track);
            double? gain = read?.Gain(track);
            bool ready = false;
            if (read == null) Say(simHubLine, false, T("In SimHub: the plugin cannot read whether it is on."));
            else if (on == null) Say(simHubLine, false, T("In SimHub: the loaded profile does not hold this effect."));
            else if (on == false) Say(simHubLine, false, T("In SimHub: it is switched off or muted, or its group is."));
            else if (read.Muted) Say(simHubLine, false, T("In SimHub: it is on, but the whole output is muted."));
            else if (gain <= 0) Say(simHubLine, false, T("In SimHub: it is on, but its gain is 0."));
            else
            {
                ready = true;
                Say(simHubLine, true, gain == null ? T("In SimHub: it is on.") : T("In SimHub: it is on, at {0} % of its full strength.", gain.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
            }
            hint.Visibility = ready && plays ? Visibility.Visible : Visibility.Collapsed;

            double low, high;
            if (!track.Curve.At(at, out low, out high)) now.Text = T("Nothing at this moment");
            else if (track.Unit.Length == 0) now.Text = high > 0 ? T("on") : T("off");
            else now.Text = track.Show(low) == track.Show(high) ? track.Show(high) : track.Show(low) + " - " + track.Show(high);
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
                row.Dot.Text = on ? "\u25CF" : "\u25CB";
                row.Dot.Foreground = on ? PageStyle.AccentLight : PageStyle.Muted;
                row.Name.Foreground = on ? Brushes.White : PageStyle.Soft;
            }
            if (chosen == null) return;
            curve.Show(position, playing);
            ShowReasons();
        }

        /// Marks the effects that SimHub will not play. 'read' gives the switches of one output, or null when they are not known.
        public void ShowSwitches(Func<string, Switches> read)
        {
            bool known = false;
            off.Clear();
            foreach (var output in profiles)
            {
                Switches found = switches[output.Key] = read(output.Key);
                known |= found != null;
                output.Value.Text = found == null ? "" : found.Muted ? T("Profile in SimHub: {0} (muted)", found.Profile) : T("Profile in SimHub: {0}", found.Profile);
                output.Value.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
                foreach (Row row in rows.Where(row => row.Track.Output == output.Key))
                {
                    bool? on = found?.IsOn(row.Track);
                    bool silent = found != null && (found.Muted || on != true);
                    if (silent) off.Add(row.Track);
                    row.Switch.Text = found == null || on == true ? "" : on == false ? T("off") : T("not in this profile");
                    row.Bar.Opacity = silent ? 0.35 : 1;
                }
            }
            // "Should": the plugin knows what SimHub is set to play, not whether a lamp or a shaker is connected.
            note.Text = known
                ? T("Each bar shows when an effect should play. A pale bar is an effect that SimHub does not play: switch it on in its profile.")
                : T("Each bar shows when an effect should play. You feel or see it only if that effect is switched on in SimHub.");
            ShowReasons();
        }

        /// The ship's values where the cursor is. They stay once the flight stopped, as the cursor does.
        public void ShowValues(string text)
        {
            values.Text = text;
            values.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
