using System;
using System.IO;
using System.Linq;
using StarCitizenTelemetry;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class ProfileFileTests
    {
        static readonly string[] Files = { "shakeit.siprofile", "speakers.siprofile", "motors.siprofile", "lights.ledsprofile" };

        /// Two profiles with one id would replace each other in SimHub.
        [Fact]
        public void Every_profile_has_an_id_of_its_own()
        {
            Guid[] ids = Files.Select(ProfileFile.Id).ToArray();
            Assert.Equal(Files.Length, ids.Distinct().Count());
            Assert.DoesNotContain(Guid.Empty, ids);
        }

        /// The id is how an update finds the earlier copy: these are those of the releases so far.
        [Fact]
        public void The_ids_never_change()
        {
            Assert.Equal(Guid.Parse("03962990-e806-5cd1-9cec-2d56c761a3cb"), ProfileFile.Id("shakeit.siprofile"));
            Assert.Equal(Guid.Parse("31747ea1-9f22-45a0-b49b-df22dcfb3322"), ProfileFile.Id("lights.ledsprofile"));
        }

        [Fact]
        public void A_file_that_is_not_there_says_so()
        {
            Assert.Throws<FileNotFoundException>(() => ProfileFile.Text("nothing.siprofile"));
        }

        [Fact]
        public void The_earlier_copy_gets_a_name_that_is_free()
        {
            Assert.Equal("A (earlier)", ProfileFile.KeptName("A", new[] { "A" }));
            Assert.Equal("A (earlier 2)", ProfileFile.KeptName("A", new[] { "A", "a (EARLIER)" }));
            Assert.Equal("A (earlier 3)", ProfileFile.KeptName("A", new[] { "A (earlier)", "A (earlier 2)" }));
        }
    }
}
