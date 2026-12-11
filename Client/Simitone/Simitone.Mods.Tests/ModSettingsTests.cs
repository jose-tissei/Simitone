using System;
using System.IO;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>What the Options page changes has to still be there next time.</summary>
    [Trait("Req", "OPT-01")]
    public class ModSettingsTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("simitone-settings").FullName;

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public void NothingSavedMeansSimplifiedAndNight()
        {
            var settings = new ModSettings(_folder);
            Assert.False(settings.FullMenu);
            Assert.False(settings.DayTheme);
            Assert.True(settings.SwitchOff);
        }

        [Fact]
        public void ChoicesComeBack()
        {
            var settings = new ModSettings(_folder);
            settings.FullMenu = true;
            settings.DayTheme = true;
            settings.SwitchOff = false;

            var again = new ModSettings(_folder);
            Assert.True(again.FullMenu);
            Assert.True(again.DayTheme);
            Assert.False(again.SwitchOff);
        }

        [Fact]
        public void TheFilesOfThePatchedBuildAreRead()
        {
            File.WriteAllText(Path.Combine(_folder, "conversations.menu"), "full\r\n");
            File.WriteAllText(Path.Combine(_folder, "conversations.theme"), "Day");
            var settings = new ModSettings(_folder);
            Assert.True(settings.FullMenu);
            Assert.True(settings.DayTheme);
        }
    }
}
