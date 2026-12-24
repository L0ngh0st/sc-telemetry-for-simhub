// The plugin's language files, without a window or SimHub: parser, English fallback, placeholders and the choice.
using System.Collections.Generic;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class LocalizationTests
    {
        [Fact]
        public void Parser_reads_key_value_comments_and_equals_in_values()
        {
            var map = Loc.Parse("\uFEFF# comment\n; another comment\n\n  demo.key  =  value with = sign  \r\n" +
                                "a line without equals\n=no key here\nkey=first\nkey=second\n");
            Assert.Equal("value with = sign", map["demo.key"]);
            Assert.Equal("second", map["key"]);              // a later duplicate wins
            Assert.Equal(2, map.Count);
            Assert.False(map.ContainsKey("a line without equals"));
            Assert.False(map.ContainsKey(""));
        }

        [Fact]
        public void A_value_may_hold_hashes_semicolons_and_non_ascii_text()
        {
            // '#' and ';' only start a comment at the start of a line; the value is kept as written.
            var map = Loc.Parse("k1=a # b ; c\nk2=Пример с текстом\nk3=\n");
            Assert.Equal("a # b ; c", map["k1"]);
            Assert.Equal("Пример с текстом", map["k2"]);
            Assert.Equal("", map["k3"]);
        }

        [Fact]
        public void Missing_keys_fall_back_to_English_then_to_the_key()
        {
            var english = new Dictionary<string, string> { { "a", "English A" }, { "greet", "Hello {0}" } };
            var russian = new Dictionary<string, string> { { "a", "Русский A" } };
            Assert.Equal("Русский A", Loc.Lookup(russian, english, "a"));
            Assert.Equal("Hello {0}", Loc.Lookup(russian, english, "greet"));
            Assert.Equal("unknown.key", Loc.Lookup(russian, english, "unknown.key"));
            Assert.Equal("English A", Loc.Lookup(null, english, "a"));
            Assert.Equal("", Loc.Lookup(null, null, null));
        }

        [Fact]
        public void Format_fills_placeholders_and_a_broken_template_is_returned_as_written()
        {
            Assert.Equal("Stage 2 of 10", Loc.Format("{0} {1} of {2}", "Stage", 2, 10));
            Assert.Equal("Page error: {1}", Loc.Format("Page error: {1}", "x"));   // index out of range: no throw
            Assert.Equal("brace {", Loc.Format("brace {", "x"));                    // not a valid format: no throw
            Assert.Equal("no arguments", Loc.Format("no arguments", new object[0]));
            Assert.Equal("", Loc.Format(null));
        }

        [Fact]
        public void Choosing_Russian_switches_the_texts_and_unknown_codes_mean_English()
        {
            try
            {
                Assert.Equal("ru", Loc.Use("ru"));
                Assert.Equal("ru", Loc.Language);
                Assert.Equal("ru", Loc.Choice);
                Assert.Equal("Запустить демо", Loc.T("page.demo.start"));
                Assert.Equal("Готово: Star Citizen выбрана игрой в SimHub", Loc.T("page.shakers.ready"));
                Assert.EndsWith("Сейчас этап 2 из 10. Квантовый прыжок.", Loc.T("page.demo.running_now", 2, 10, Loc.T("demo.stage.2.name")));
                Assert.Equal("1. Взлёт", Loc.T("page.demo.stage_title", 1, DemoStages.StageName(0)));
                Assert.Equal("Взлёт", DemoStages.StageName(0));
                Assert.Equal("Выравнивание", Loc.T("demo.phase.align"));
                // Game terms checked against global.ini, see docs/GAME_GLOSSARY.ru.md.
                Assert.Equal("Квантовый двигатель", Loc.T("page.live.section.quantum"));
                Assert.Equal("Заряд", Loc.T("page.details.spool"));
                Assert.Equal("Отказ тела", Loc.T("page.details.downed"));
                Assert.Equal("Перемещение", Loc.T("demo.phase.travel"));
                // Texts added by upstream 0.3.1: Before you watch, the demo's self-stop, and the dash before data.
                Assert.Equal("Перед просмотром", Loc.T("page.demo.before.heading"));
                Assert.Equal("Демо остановлено: поступили живые данные игры, и они смешались бы с демо.", Loc.T("page.demo.stop.live"));
                Assert.Equal("Демо остановлено через 10 минут. Запустите его снова, чтобы продолжить.", Loc.T("page.demo.stop.timeout", DemoSender.MaxMinutes));
                Assert.Equal("Данных пока нет.", Loc.T("page.details.no_data_yet"));
                Assert.Contains("Star Citizen", Loc.T("page.demo.before.shakers.needs", GamePacket.GameTitle));
                Assert.Contains("65 секунд", Loc.T("page.demo.intro", DemoStages.SequenceSeconds, DemoSender.MaxMinutes, 61710));

                // A regional code picks its primary language; a code with no catalog falls back to English.
                Assert.Equal("ru", Loc.Use("RU-ru"));
                Assert.Equal("en", Loc.Use("de"));
                Assert.Equal("en", Loc.Language);
                Assert.Equal("Start demo", Loc.T("page.demo.start"));
            }
            finally
            {
                Loc.Use("en");
            }
        }

        [Fact]
        public void Every_embedded_catalog_has_the_same_keys_and_its_own_name()
        {
            Loc.Use("en");
            Assert.Equal("en", Loc.Languages[0]);
            Assert.Contains("ru", Loc.Languages);
            Assert.Equal(new[] { "en", "ru", "auto" }, Loc.Choices);
            Assert.Equal("English", Loc.LanguageName("en"));
            Assert.Equal("Русский", Loc.LanguageName("ru"));
            Assert.Equal("Auto (Windows)", Loc.LanguageName("auto"));
            Assert.Equal("de", Loc.LanguageName("de"));   // no catalog: the code itself

            string[] english = Loc.Keys("en");
            Assert.Equal(254, english.Length);
            foreach (string code in Loc.Languages)
                Assert.Equal(english, Loc.Keys(code));
        }

        [Fact]
        public void Auto_follows_the_system_and_always_lands_on_a_catalog()
        {
            try
            {
                Loc.Use("auto");
                Assert.Equal("auto", Loc.Choice);
                Assert.Contains(Loc.Language, Loc.Languages);
                Assert.NotEqual("auto", Loc.Language);
            }
            finally
            {
                Loc.Use("en");
            }
        }
    }
}
