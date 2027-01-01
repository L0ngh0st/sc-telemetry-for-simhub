// Under the bass shaker profile on Start here: the lowest pitch the player can feel, chosen from a list or found with a test (PitchTest.cs).
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using SimHub.Plugins;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    sealed class PitchRow : StackPanel
    {
        readonly SCTelemetry plugin;
        readonly PluginManager pm;
        readonly ComboBox pick;
        /// The button, the question, or the step that plays.
        readonly StackPanel below = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
        TextBlock step;
        /// The player is reading the question: it does not change under their eyes.
        bool asking;
        /// What stops the test now, as shown. Null at first, empty when nothing does.
        string shown;
        string result;

        public PitchRow(SCTelemetry plugin, PluginManager pm)
        {
            this.plugin = plugin;
            this.pm = pm;
            Children.Add(new TextBlock
            {
                Text = T("Some shakers give nothing under a certain pitch. Choose the lowest one you can feel, or let the test find it: every effect then plays at that pitch or above."),
                FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Foreground = PageStyle.Soft
            });
            pick = new ComboBox { Width = 320, MinHeight = 32, Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(pick, T("Lowest pitch you can feel"));
            foreach (int pitch in PitchTest.Choices) pick.Items.Add(pitch == PitchTest.Lowest ? T("{0} Hz: the effects as they come", pitch) : pitch + " Hz");
            Select();
            pick.SelectionChanged += (s, e) =>
            {
                if (pick.SelectedIndex >= 0) plugin.LowestPitch = PitchTest.Choices[pick.SelectedIndex];
                // What an earlier test said is no longer true. Look() draws the row again.
                result = shown = null;
            };
            Children.Add(pick);
            Children.Add(below);
        }

        void Select() { pick.SelectedIndex = System.Array.IndexOf(PitchTest.Choices, plugin.LowestPitch); }

        /// Four times a second while the page is open.
        public void Look()
        {
            if (plugin.Pitch.Over)
            {
                plugin.Pitch.Stop();
                Found(PitchTest.Lowest, T("You felt every step: the effects play as they come."));
            }
            else if (plugin.Pitch.Running)
            {
                // The page may have been built again meanwhile, as when the language changes.
                if (step == null) ShowSteps();
                int now = plugin.Pitch.StepNow;
                step.Text = now == 0 ? T("Get ready\u2026") : T("Step {0} of {1}: {2} Hz", now, PitchTest.Steps, plugin.Pitch.Pitch);
            }
            else if (!asking) ShowButton();
        }

        /// Why the test cannot play now, or empty. Without this it would run in silence, and the player would blame their shakers.
        string Obstacle()
        {
            if (!GameDefinition.IsSelected(pm?.GameName)) return T("For the test, first choose {0} on SimHub's Home page.", GamePacket.GameTitle);
            Switches loaded = Switches.Read(pm, Timeline.Shakers);
            if (loaded == null || !loaded.CanTestPitch) return T("For the test, load SC Telemetry - default of this version in ShakeIt Bass Shakers. Its effect Lowest pitch test must be on.");
            if (loaded.Muted) return T("For the test, switch the sound of ShakeIt Bass Shakers back on.");
            if (plugin.CurrentFeed == null || plugin.CurrentFeed.Connected) return T("For the test, close the game, and stop the demo or the recorded flight.");
            return "";
        }

        void ShowButton()
        {
            string obstacle = Obstacle();
            if (obstacle == shown) return;
            shown = obstacle;
            step = null;
            below.Children.Clear();
            if (result != null) below.Children.Add(Line(result, Brushes.White));
            if (obstacle != "") { below.Children.Add(Line(obstacle, PageStyle.Soft)); return; }
            Button find = TelemetryPage.SmallButton(T("Find it with a test"), PageStyle.Accent);
            find.HorizontalAlignment = HorizontalAlignment.Left;
            find.Click += (s, e) => Ask();
            below.Children.Add(find);
        }

        void Ask()
        {
            asking = true;
            result = null;
            below.Children.Clear();
            below.Children.Add(Line(T("Turn your amplifier down first."), PageStyle.Amber));
            below.Children.Add(Line(T("The test plays {0} steps, from {1} Hz down to {2}, with two buzzes each. Click as soon as you feel nothing.",
                PitchTest.Steps, PitchTest.Highest, PitchTest.Lowest), Brushes.White));
            Button go = TelemetryPage.SmallButton(T("Start the test"), PageStyle.Accent);
            go.Click += (s, e) =>
            {
                asking = false;
                // Something may have started since the question.
                if (Obstacle() != "") { Again(); return; }
                plugin.Pitch.Start();
                ShowSteps();
                Look();
            };
            Button no = TelemetryPage.SmallButton(T("Cancel"), PageStyle.Idle);
            no.Click += (s, e) => Again();
            below.Children.Add(Side(go, no));
            go.Focus();
        }

        void ShowSteps()
        {
            shown = null;
            below.Children.Clear();
            step = Line("", Brushes.White);
            AutomationProperties.SetLiveSetting(step, AutomationLiveSetting.Polite);
            below.Children.Add(step);
            Button nothing = TelemetryPage.SmallButton(T("I feel nothing"), PageStyle.Accent);
            nothing.Click += (s, e) =>
            {
                int? lowest = plugin.Pitch.Missed();
                if (lowest == null) { result = T("Nothing at {0} Hz either, so nothing was changed. Look at the amplifier and at the sound output: Tutorial, 5. Bass shakers.", PitchTest.Highest); Again(); }
                else Found(lowest.Value, T("Your lowest pitch is now {0} Hz. Every effect plays at that pitch or above.", lowest.Value));
            };
            Button stop = TelemetryPage.SmallButton(T("Stop the test"), PageStyle.Idle);
            stop.Click += (s, e) => { plugin.Pitch.Stop(); Again(); };
            below.Children.Add(Side(nothing, stop));
            nothing.Focus();
        }

        void Found(int pitch, string text)
        {
            plugin.LowestPitch = pitch;
            Select();
            result = text;
            Again();
        }

        void Again()
        {
            asking = false;
            shown = null;
            ShowButton();
        }

        static StackPanel Side(params Button[] buttons)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            foreach (Button one in buttons) row.Children.Add(one);
            return row;
        }

        static TextBlock Line(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = colour };
        }
    }
}
