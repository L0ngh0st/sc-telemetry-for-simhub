// What turns live in docs/TUTORIAL.md: the sections the pages link to, the stages it plays and the pages it opens, in every language.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class TutorialTests
    {
        static readonly string[] Places = { "Dash Studio", "Ambient lights", "ShakeIt Bass Shakers", "ShakeIt Motors", "Arduino",
            "\u2302  Start here", "\u25B6  Demo", "\u25C9  Live status", "\u2692  Build your own", "Recorded flight", "All the properties", "Tested features" };

        /// The part of the file SimHub shows: what follows the group for GitHub only.
        static string Shown()
        {
            using (var text = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("TUTORIAL.md")))
            {
                string all = text.ReadToEnd().Replace("\r", "");
                int hidden = all.IndexOf("<!-- Not shown in SimHub -->", StringComparison.Ordinal);
                return all.Substring(all.IndexOf("\n## ", hidden, StringComparison.Ordinal));
            }
        }

        static HashSet<string> Anchors()
        {
            // As TutorialPage.Anchor and GitHub make them.
            return new HashSet<string>(Regex.Matches(Shown(), @"^### (.+)$", RegexOptions.Multiline).Cast<Match>()
                .Select(m => Regex.Replace(m.Groups[1].Value.ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-')));
        }

        static IEnumerable<string> Bold(string text) { return Regex.Matches(text, @"\*\*([^*]+)\*\*").Cast<Match>().Select(m => m.Groups[1].Value); }

        static string Name(string place) { return place.Substring(place.IndexOf("  ", StringComparison.Ordinal) < 0 ? 0 : 3); }

        [Fact]
        public void Every_section_the_pages_link_to_exists()
        {
            HashSet<string> anchors = Anchors();
            foreach (FieldInfo section in typeof(Sections).GetFields()) Assert.Contains((string)section.GetValue(null), anchors);
            foreach (Match link in Regex.Matches(Shown(), @"\]\(#([^)]+)\)")) Assert.Contains(link.Groups[1].Value, anchors);
        }

        [Fact]
        public void Every_fold_is_closed()
        {
            Assert.Equal(Regex.Matches(Shown(), "^<details><summary>.+</summary>$", RegexOptions.Multiline).Count, Regex.Matches(Shown(), "^</details>$", RegexOptions.Multiline).Count);
        }

        [Fact]
        public void Every_stage_the_tutorial_names_can_be_played()
        {
            int found = 0;
            foreach (string bold in Bold(Shown()))
            {
                Match stage = Regex.Match(bold, @"^(\d+)\. (.+)$");
                if (!stage.Success) continue;
                found++;
                Assert.Equal(DemoStages.StageName(int.Parse(stage.Groups[1].Value) - 1), stage.Groups[2].Value);
            }
            Assert.True(found > 10);
        }

        [Theory]
        [InlineData("de")]
        [InlineData("es")]
        [InlineData("fr")]
        [InlineData("it")]
        public void A_translation_keeps_what_can_be_clicked(string code)
        {
            Dictionary<string, string> words = Words.Read(code);
            string shown = Regex.Replace(Shown(), @"\s+", " ");
            foreach (KeyValuePair<string, string> pair in words)
            {
                if (pair.Key.IndexOf("**", StringComparison.Ordinal) < 0 || !shown.Contains(pair.Key)) continue;
                string[] before = Bold(pair.Key).ToArray(), after = Bold(pair.Value).ToArray();
                for (int i = 0; i < DemoStages.StageCount; i++)
                    Assert.Equal(before.Count(b => b == (i + 1) + ". " + DemoStages.StageName(i)), after.Count(b => b == (i + 1) + ". " + words[DemoStages.StageName(i)]));
                foreach (string place in Places)
                    Assert.True(before.Count(b => b == Name(place)) <= after.Count(b => b == Name(words[place])), code + ", " + place + ": " + pair.Value);
            }
        }
    }
}
