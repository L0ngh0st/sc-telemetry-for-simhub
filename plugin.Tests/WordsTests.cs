// The page's languages: what is shown for a missing text, which language Auto takes, and every file of lang.
using System.Globalization;
using System.Linq;
using Xunit;

// Words holds one language for the whole program, so no two tests may run at once.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace StarCitizenTelemetry.Tests
{
    // Every test leaves English behind.
    public class WordsTests : System.IDisposable
    {
        public void Dispose() { Words.Use(Words.English); }

        [Fact]
        public void A_text_without_a_translation_shows_in_English_with_its_values()
        {
            Words.Use("fr");
            Assert.Equal("Nobody translated 3 of 4", Words.T("Nobody translated {0} of {1}", 3, 4));
            Assert.Null(Words.T(null));
        }

        [Fact]
        public void Changing_the_language_changes_the_text_and_English_brings_it_back()
        {
            Words.Use("de");
            Assert.NotEqual("Start demo", Words.T("Start demo"));
            Words.Use(Words.English);
            Assert.Equal("Start demo", Words.T("Start demo"));
        }

        [Fact]
        public void Auto_takes_the_language_of_SimHub_or_English()
        {
            Assert.Equal("fr", Words.Pick("auto", new CultureInfo("fr-CA")));
            Assert.Equal("en", Words.Pick("auto", new CultureInfo("ja-JP")));
            Assert.Equal("es", Words.Pick("es", new CultureInfo("fr-FR")));
            Assert.Equal("en", Words.Pick("a language taken out later", new CultureInfo("fr-FR")));
        }

        [Fact]
        public void Only_a_language_no_native_speaker_has_read_says_so()
        {
            foreach (string code in new[] { "de", "es", "it" })
            {
                Words.Use(code);
                Assert.True(Words.Unchecked, code);
                Assert.NotEqual("No native speaker has checked this translation yet.", Words.T("No native speaker has checked this translation yet."));
            }
            foreach (string code in new[] { "fr", "en" })
            {
                Words.Use(code);
                Assert.False(Words.Unchecked, code);
            }
        }

        [Fact]
        public void Every_language_can_be_read_named_and_filled_in()
        {
            Assert.True(Words.Codes.Length > 1);
            foreach (string code in Words.Codes.Skip(1))
            {
                Assert.True(Words.NameOf(code).Length > 1);
                Words.Use(code);
                Assert.Contains("What you need", Words.Read(code).Keys);   // the tutorial came with it
                foreach (string english in Words.Read(code).Keys)
                    Assert.NotEqual("", Words.T(english, 1, 2, 3, 4));   // a broken {placeholder} throws here
            }
        }
    }
}
