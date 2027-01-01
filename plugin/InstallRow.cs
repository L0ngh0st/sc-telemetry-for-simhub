// The button under one ready-made profile on Start here: Install, Update, or a line that says it is there. Installer.cs does the work.
// Every step that changes something is said before the click that does it.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SimHub.Plugins;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    sealed class InstallRow : StackPanel
    {
        readonly PluginManager pm;
        readonly Ready what;
        Installer.State? shown;
        bool shownChosen;
        /// The player is reading the question, or the answer to their click: the row does not change under their eyes.
        bool asking;
        string result;

        public InstallRow(PluginManager pm, Ready what)
        {
            this.pm = pm;
            this.what = what;
            Margin = new Thickness(0, 0, 0, 6);
        }

        /// Reads SimHub again, and changes the row when the answer changed.
        public void Look()
        {
            if (asking) return;
            Installer.State now = Installer.Read(pm, what);
            bool chosen = GameDefinition.IsSelected(pm?.GameName);
            if (now == shown && chosen == shownChosen) return;
            shown = now;
            shownChosen = chosen;
            Show(now, chosen);
        }

        void Show(Installer.State now, bool chosen)
        {
            Children.Clear();
            if (now == Installer.State.Installed) Children.Add(Line("\u2713 " + T("In SimHub"), PageStyle.AccentLight));
            // SimHub remembers one profile per game. Added while another game is chosen, ours would not be the one it loads for Star Citizen.
            else if (now == Installer.State.Missing && what != Ready.Hud && !chosen)
                Children.Add(Line(T("To install it here, first choose {0} on SimHub's Home page.", GamePacket.GameTitle), PageStyle.Amber));
            else if (now != Installer.State.Unknown)
            {
                Button button = TelemetryPage.SmallButton(now == Installer.State.Old ? T("Update") : T("Install"), PageStyle.Accent);
                button.HorizontalAlignment = HorizontalAlignment.Left;
                button.Click += (s, e) => { if (what == Ready.Hud) Do(); else Ask(now == Installer.State.Old); };
                Children.Add(button);
            }
            if (result != null) Children.Add(Line(result, Brushes.White));
        }

        /// What will happen, before it does.
        void Ask(bool old)
        {
            asking = true;
            Children.Clear();
            if (what != Ready.Lights) Children.Add(Line(what == Ready.Speakers
                ? T("Turn your volume down first: some effects are on at once.")
                : T("Turn your amplifier down first: some effects are on at once."), PageStyle.Amber));
            if (old) Children.Add(Line(T("The new profile comes with its own switches and sliders. Yours stays in SimHub, under another name."), Brushes.White));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            Button go = TelemetryPage.SmallButton(old ? T("Update now") : T("Install now"), PageStyle.Accent);
            go.Click += (s, e) => Do();
            Button no = TelemetryPage.SmallButton(T("Cancel"), PageStyle.Idle);
            no.Click += (s, e) => Again();
            buttons.Children.Add(go);
            buttons.Children.Add(no);
            Children.Add(buttons);
            go.Focus();
        }

        void Do()
        {
            result = null;
            try
            {
                if (what == Ready.Hud) Installer.InstallHud(pm, Window.GetWindow(this));
                else
                {
                    string kept = Installer.Install(pm, what);
                    result = kept == null ? T("Done.") : T("Done. Your earlier profile is now called \"{0}\".", kept);
                }
            }
            catch (Exception problem)
            {
                // This runs on SimHub's own window thread: an error let through here would close SimHub.
                SimHub.Logging.Current.Error("SC Telemetry: could not install " + what, problem);
                result = T("SimHub did not take it: {0}. Import the file by hand, as the tutorial shows.", problem.Message.TrimEnd('.'));
            }
            Again();
        }

        void Again()
        {
            asking = false;
            shown = null;
            Look();
        }

        static TextBlock Line(string text, Brush colour)
        {
            return new TextBlock { Text = text, FontSize = 14, LineHeight = PageStyle.TextLine, TextWrapping = TextWrapping.Wrap, Foreground = colour };
        }
    }
}
