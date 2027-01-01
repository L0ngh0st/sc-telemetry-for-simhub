// All the properties, on the Build your own tab: every value the plugin gives to SimHub, in groups that fold, with its type,
// the values it can take and what SimHub reads now. The game's values come from Fields.g.cs; the plugin's own are listed here
// (tools/check_paths.py compares them with SCTelemetry.Init).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using SimHub.Plugins;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    sealed class PropertyPage : StackPanel
    {
        /// One property: its name after SCTelemetry., number or text, and the values it takes.
        sealed class Row { public string Name, Values; public bool Number; }

        /// A group of properties that share the start of their name. Inside: its own properties, then smaller groups.
        sealed class Group
        {
            public string Title, Start;
            public Group[] Inside = new Group[0];
            public List<Row> Rows = new List<Row>();
            public int Count { get { return Rows.Count + Inside.Sum(g => g.Count); } }
        }

        const string Prefix = "SCTelemetry.";
        static readonly FontFamily Code = new FontFamily("Consolas, Courier New, monospace");
        readonly PluginManager manager;
        /// Opens or closes each group. It grows while groups open: a group's content is made the first time it opens.
        readonly List<Action<bool>> folds = new List<Action<bool>>();
        readonly List<KeyValuePair<string, TextBlock>> now = new List<KeyValuePair<string, TextBlock>>();

        public PropertyPage(PluginManager manager)
        {
            this.manager = manager;
            Children.Add(Line(T("Every value the plugin gives to SimHub. Its full name is the start shown on the group, then the name in the table: " +
                "type it in any SimHub property picker."), PageStyle.Soft));
            Children.Add(Line(T("Names that start alike are written once: QUANTUM_TRAVEL_STATE_ + OFF, IDLE means QUANTUM_TRAVEL_STATE_OFF or QUANTUM_TRAVEL_STATE_IDLE. " +
                "Now is what SimHub reads at this moment: run the demo to see the values move."), PageStyle.Soft));
            var all = new TextBlock { FontSize = 14, Margin = new Thickness(0, 4, 0, 8) };
            all.Inlines.Add(Click(T("Expand all"), () => FoldAll(true)));
            all.Inlines.Add(new Run("     "));
            all.Inlines.Add(Click(T("Collapse all"), () => FoldAll(false)));
            Children.Add(all);
            foreach (Group group in Groups()) Children.Add(Fold(group, true));
        }

        void FoldAll(bool open)
        {
            for (int i = 0; i < folds.Count; i++) folds[i](open);
        }

        /// The Now column. Only what is on screen is read: called four times a second.
        public void Refresh()
        {
            if (!IsVisible || manager == null) return;
            foreach (var cell in now)
                if (cell.Value.IsVisible) cell.Value.Text = Shown(manager.GetPropertyValue(Prefix + cell.Key));
        }

        static string Shown(object value)
        {
            if (value == null) return "-";
            if (value is double) return ((double)value).ToString("0.####", CultureInfo.InvariantCulture);
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            return text.Length == 0 ? "-" : text;
        }

        static IEnumerable<Group> Groups()
        {
            var groups = new[]
            {
                new Group { Title = T("The plugin's own: timed effects, view, connection"), Start = "" },
                new Group { Title = T("Ready-made warnings"), Start = "derived." },
                new Group
                {
                    Title = T("Ship"), Start = "vehicle.state.", Inside = new[]
                    {
                        new Group
                        {
                            Title = T("Flight"), Start = "vehicle.state.flight.", Inside = new[]
                            {
                                new Group { Title = T("Instruments"), Start = "vehicle.state.flight.instruments." },
                                new Group { Title = T("Gear, VTOL, landed"), Start = "vehicle.state.flight.state." },
                                new Group { Title = T("Flight assists and settings"), Start = "vehicle.state.flight.settings." },
                            }
                        },
                        new Group { Title = T("Shields"), Start = "vehicle.state.shields." },
                        new Group { Title = T("Quantum drive"), Start = "vehicle.state.quantum_travel." },
                        new Group { Title = T("Warning lights"), Start = "vehicle.state.annunciators." },
                        new Group { Title = T("Power"), Start = "vehicle.state.power." },
                        new Group { Title = T("Master mode"), Start = "vehicle.state.master_mode." },
                        new Group { Title = T("Doors"), Start = "vehicle.state.doors." },
                    }
                },
                new Group
                {
                    Title = T("Weapons"), Start = "weapons.", Inside = new[]
                    {
                        new Group { Title = T("Countermeasures"), Start = "weapons.countermeasures." },
                        new Group { Title = T("Aiming settings"), Start = "weapons.settings." },
                    }
                },
                new Group
                {
                    Title = T("You"), Start = "actor.", Inside = new[]
                    {
                        new Group { Title = T("Health, oxygen, heart"), Start = "actor.vitals." },
                        new Group { Title = T("Around you"), Start = "actor.environment." },
                        new Group
                        {
                            Title = T("Seat, role, crime stat"), Start = "actor.state.", Inside = new[]
                            {
                                new Group { Title = T("Place"), Start = "actor.state.location." },
                                new Group { Title = T("Contract"), Start = "actor.state.tracked_contract." },
                            }
                        },
                    }
                },
                new Group
                {
                    Title = T("Force feedback"), Start = "force_feedback.", Inside = new[]
                    {
                        new Group { Title = T("Turning"), Start = "force_feedback.angular." },
                        new Group { Title = T("Moving"), Start = "force_feedback.linear." },
                    }
                },
                new Group
                {
                    Title = T("The game"), Start = "game.", Inside = new[]
                    {
                        new Group { Title = T("Performance and server"), Start = "game.debug." },
                    }
                },
                new Group { Title = T("Frame"), Start = "header." },
                new Group { Title = T("Events"), Start = "events." },
                new Group { Title = T("Turret"), Start = "turret." },
            };
            groups[0].Rows.AddRange(Own());
            var numbers = new HashSet<string>(Fields.Numbers);
            for (int i = 0; i < Fields.Values.GetLength(0); i++)
            {
                string path = Fields.Values[i, 0];
                Group home = Home(groups.Skip(1), path) ?? groups[0];
                home.Rows.Add(new Row { Name = path, Number = numbers.Contains(path), Values = Meaning(Fields.Values[i, 1]) });
            }
            return groups;
        }

        /// The smallest group the path belongs to.
        static Group Home(IEnumerable<Group> groups, string path)
        {
            Group found = groups.FirstOrDefault(g => path.StartsWith(g.Start, StringComparison.Ordinal));
            return found == null ? null : Home(found.Inside, path) ?? found;
        }

        /// The generator's short code for a kind of value, in words.
        static string Meaning(string code)
        {
            switch (code)
            {
                case "yesno": return T("0 or 1");
                case "ratio": return T("0 to 1");
                case "whole": return T("whole number, from 0");
                case "number": return T("any number");
                case "text": return T("any text");
                case "heading": return T("0 to 360 degrees");
                case "percent": return T("0 to 100, in percent");
                case "drug": return T("0 sober, 1 mildly intoxicated, 2 intoxicated, 3 overdosed");
                case "beats": return T("beats a minute");
                case "unixms": return T("milliseconds since 1970, UTC");
                case "bits": return T("bits a second");
                case "fps": return T("frames a second");
            }
            if (code.StartsWith("unit ", StringComparison.Ordinal)) return T("in {0}", code.Substring(5));
            return code;   // the names the game uses, the same in every language
        }

        static Row Number(string name, string values) { return new Row { Name = name, Number = true, Values = values }; }
        static Row Text(string name, string values) { return new Row { Name = name, Values = values }; }

        static Row[] Own()
        {
            return new[]
            {
                Number("Explosion", T("0 to 1 in 4 s, once, when the ship explodes or you die; 0 otherwise")),
                Number("Hit", T("0 to 1 in 1.2 s at each impact; 0 otherwise")),
                Number("HitHull", T("1 when the last impact reached the hull, 0 when the shield stopped it")),
                Text("HitSide", T("front, back, left, right, or empty when the ship does not tell")),
                Number("GStrain", T("an estimate: up to 1 near blackout, down to -1 near redout, 0 in normal flight")),
                Number("Jump", T("0 to 1 in 1 s when a quantum jump starts; 0 otherwise")),
                Number("JumpCharge", T("0 to 1 while the quantum drive charges; 0 once it is ready")),
                Number("JumpArrival", T("0 to 1 in 1.2 s when a quantum travel ends; 0 otherwise")),
                Number("JumpCooldown", T("1 down to 0 over the quantum drive's cooldown; 0 otherwise")),
                Number("GearKick", T("0 to 1 in 0.18 s when the landing gear starts to move, and again when it locks; 0 otherwise")),
                Number("GearMoving", T("1 while the landing gear moves, until the last kick; 0 otherwise")),
                Number("BoostKick", T("0 to 1 in 0.25 s when the boost starts; 0 otherwise")),
                Number("ShakerLowestPitch", T("the lowest pitch you can feel, in Hz, as chosen on Start here: from 25 to 60")),
                Number("ShakerTest", T("1 during a buzz of the lowest pitch test, 0 otherwise")),
                Number("ShakerTestPitch", T("the pitch of that test now, in Hz")),
                Number("Heartbeat", T("0 to 1 through each beat of your heart; 0 without a heart rate")),
                Text("Stance", T("seated, foot, eva (a spacewalk), or empty when the game does not say")),
                Number("StanceChange", T("0 to 1 in 1.5 s when Stance changes; 0 otherwise")),
                Text("View", T("ship, landing, quantum, combat, systems, or empty out of a ship")),
                Text("ViewFrom", T("the view that is leaving, with the same names")),
                Number("ViewChange", T("0 to 1 in 1.2 s when View changes; 0 otherwise")),
                Text("ViewChoice", T("auto, or the view held with a key of the HUD: ship, quantum, combat, systems")),
                Text("Theme", T("origin, rsi, aegis, anvil, drake, crusader, misc or default")),
                Text("Accent", T("the HUD's main colour now, as RRGGBB: the theme's, turning red as the hull fails")),
                Text("AccentBright", T("the light tone of Accent, as RRGGBB")),
                Number("Connected", T("1 while data arrives, 0 otherwise")),
                Number("PacketsPerSec", T("frames received in the last second")),
                Number("PacketsTotal", T("frames received since SimHub started")),
                Number("ParseErrors", T("packets that could not be read")),
                Text("Status", T("what the receiver is doing, in one line, in English")),
                Text("Version", T("the version of the plugin")),
            };
        }

        /// A group: a line to click, and under it the table and the smaller groups.
        FrameworkElement Fold(Group group, bool top)
        {
            var content = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(20, 2, 0, 6) };
            var arrow = new Run("\u25B8  ");
            Action<bool> set = open =>
            {
                if (open && content.Children.Count == 0)
                {
                    if (group.Rows.Count > 0) content.Children.Add(Table(group));
                    foreach (Group smaller in group.Inside) content.Children.Add(Fold(smaller, false));
                    Refresh();
                }
                content.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                arrow.Text = open ? "\u25BE  " : "\u25B8  ";
            };
            folds.Add(set);
            var title = new Span(arrow);
            title.Inlines.Add(new Bold(new Run(group.Title)));
            var click = new Hyperlink(title) { Foreground = Brushes.White, TextDecorations = null, Focusable = true };
            click.Click += (s, e) => set(content.Visibility != Visibility.Visible);
            var line = new TextBlock { FontSize = top ? 15 : 14, TextWrapping = TextWrapping.Wrap };
            line.Inlines.Add(click);
            line.Inlines.Add(new Run("  " + group.Count + "    ") { Foreground = PageStyle.Muted, FontSize = 13 });
            line.Inlines.Add(new Run(Prefix + group.Start) { Foreground = PageStyle.Muted, FontFamily = Code, FontSize = 13 });
            var whole = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            whole.Children.Add(line);
            whole.Children.Add(content);
            if (!top) return whole;
            return new Border { Background = PageStyle.Panel, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 0, 8), Child = whole };
        }

        Grid Table(Group group)
        {
            var table = new Grid { Margin = new Thickness(0, 2, 0, 6) };
            foreach (GridLength width in new[] { new GridLength(3, GridUnitType.Star), new GridLength(80), new GridLength(4, GridUnitType.Star), new GridLength(2, GridUnitType.Star) })
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            AddRow(table, Cell(T("Name"), PageStyle.Muted), Cell(T("Type"), PageStyle.Muted), Cell(T("Values"), PageStyle.Muted), Cell(T("Now"), PageStyle.Muted));
            foreach (Row row in group.Rows)
            {
                TextBlock name = Cell(row.Name.Substring(group.Start.Length), Brushes.White), reads = Cell("-", PageStyle.AccentLight);
                name.FontFamily = reads.FontFamily = Code;
                now.Add(new KeyValuePair<string, TextBlock>(row.Name, reads));
                AddRow(table, name, Cell(row.Number ? T("number") : T("text"), PageStyle.Soft), Cell(row.Values, PageStyle.Soft), reads);
            }
            return table;
        }

        internal static void AddRow(Grid table, params TextBlock[] cells)
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var rule = new Border { BorderBrush = PageStyle.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
            Grid.SetRow(rule, row);
            Grid.SetColumnSpan(rule, cells.Length);
            table.Children.Add(rule);
            for (int i = 0; i < cells.Length; i++)
            {
                Grid.SetRow(cells[i], row);
                Grid.SetColumn(cells[i], i);
                table.Children.Add(cells[i]);
            }
        }

        static TextBlock Cell(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 13, Foreground = colour, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 14, 4), VerticalAlignment = VerticalAlignment.Top };
        }

        internal static TextBlock Line(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = colour, Margin = new Thickness(0, 4, 0, 4) };
        }

        static Hyperlink Click(string text, Action action)
        {
            var link = new Hyperlink(new Run(text)) { Foreground = PageStyle.AccentLight };
            link.Click += (s, e) => action();
            return link;
        }
    }
}
