using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>The game is built from source: nothing in the repository rewrites its assemblies any more (RET-01).</summary>
    [Trait("Req", "RET-01")]
    public class RetiredPipelineTests
    {
        private static string Root()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
            Assert.NotNull(d);
            return d.FullName;
        }

        [Theory]
        [InlineData("Tools/SpriteCardsPatch")]
        [InlineData("Tools/InputHookPatch")]
        [InlineData("Tools/ButtonHoverPatch")]
        [InlineData("Tools/PatchTests")]
        [InlineData("Tools/Conversations/Game/PieOverlay.cs")]
        public void ThePatcherIsGone(string path)
        {
            var full = Path.Combine(Root(), path);
            Assert.False(File.Exists(full) || Directory.Exists(full) && Directory.EnumerateFiles(full, "*.cs").Any(), path + " is back");
        }

        [Fact]
        public void NoProjectReferencesAnAssemblyRewriter()
        {
            var projects = new[] { "Client", "Tools" }
                .SelectMany(top => Directory.EnumerateFiles(Path.Combine(Root(), top), "*.csproj", SearchOption.AllDirectories)).ToList();
            Assert.NotEmpty(projects);
            Assert.DoesNotContain(projects, p => File.ReadAllText(p).Contains("Mono.Cecil", StringComparison.OrdinalIgnoreCase));
        }
    }
}
