// The colour of the HUD, worked out by the plugin: the theme's, turning red with the damage.
using System.Text;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class ThemesTests
    {
        // The expected colours come from the formula the HUD used up to 0.6.0.
        [Theory]
        [InlineData("default", false, 0.0, "2EC4B6")]
        [InlineData("default", true, 0.0, "BFFFF5")]
        [InlineData("drake", false, 0.0, "8BD450")]
        [InlineData("drake", true, 0.0, "DCF2CA")]
        [InlineData("drake", false, 0.5, "EFC586")]
        [InlineData("drake", false, 1.0, "E5484D")]
        [InlineData("drake", true, 1.0, "F7C8CA")]
        [InlineData("someone else", false, 0.0, "2EC4B6")]
        public void The_colour_follows_the_theme_and_turns_red(string theme, bool bright, double damage, string expected)
        {
            Assert.Equal(expected, Themes.Colour(theme, bright, damage));
        }

        static Feed After(string json)
        {
            var feed = new Feed(() => 0);
            feed.Accept(Encoding.UTF8.GetBytes(json));
            return feed;
        }

        static string Ship(double hull, bool low)
        {
            return "{\"vehicle\":{\"state\":{\"name\":\"X\",\"health\":1.0}},\"derived\":{\"hull_ratio\":"
                + hull.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"hull_low\":" + (low ? "true" : "false") + "}}";
        }

        [Fact]
        public void Damage_grows_only_while_the_hull_is_low()
        {
            Assert.Equal(0.0, new Feed(() => 0).Damage);
            Assert.Equal(0.0, After(Ship(0.9, false)).Damage);
            Assert.Equal(1.0, After(Ship(0.0, true)).Damage);
            Assert.InRange(After(Ship(0.2, true)).Damage, 0.6, 0.63);
            // A limit set above the default still gives a tint that shows.
            Assert.InRange(After(Ship(0.6, true)).Damage, 0.1, 0.2);
        }

        [Fact]
        public void An_explosion_is_full_damage()
        {
            Assert.Equal(1.0, After("{\"derived\":{\"dead\":true}}").Damage);
        }
    }
}
