using System;
using System.IO;
using System.Linq;
using Xunit;

// Checks the folder Tools/build.ps1 produces. SIMITONE_OUT overrides the location.
// Skips (with the reason) when no build exists, so "quick" never passes silently on a stale tree.
public class OutputTests
{
    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        return d?.FullName;
    }

    static readonly string Out = Environment.GetEnvironmentVariable("SIMITONE_OUT")
        ?? (Root() is string r ? Path.Combine(r, "out", "game") : null);

    static string Need()
    {
        Skip.If(Out == null || !File.Exists(Path.Combine(Out, "Simitone.exe")),
            $"no build at {Out}: run pwsh Tools/build.ps1 first");
        return Out;
    }

    [SkippableFact, Trait("Req", "BLD-01")]
    public void SelfContainedExeAndRuntime()
    {
        var o = Need();
        Assert.True(File.Exists(Path.Combine(o, "Simitone.exe")));
        Assert.True(File.Exists(Path.Combine(o, "coreclr.dll")), "runtime not bundled (publish must be --self-contained)");
        Assert.True(File.Exists(Path.Combine(o, "hostfxr.dll")));
    }

    [SkippableFact, Trait("Req", "BLD-01")]
    public void MonoGameWhereTheLinkerLoadsIt()
    {
        var o = Need();
        // MonogameLinker loads from Monogame\Windows (DX) or Monogame\WindowsGL; missing = crash at start
        Assert.True(File.Exists(Path.Combine(o, "Monogame", "Windows", "MonoGame.Framework.dll")));
        Assert.True(File.Exists(Path.Combine(o, "Monogame", "WindowsGL", "MonoGame.Framework.dll")));
        Assert.False(File.Exists(Path.Combine(o, "MonoGame.Framework.dll")), "root MonoGame.Framework.dll shadows the linker");
    }

    [SkippableTheory, Trait("Req", "BLD-01")]
    [InlineData("FSO.Client.dll")]
    [InlineData("FSO.Common.dll")]
    [InlineData("FSO.Content.dll")]
    [InlineData("FSO.Files.dll")]
    [InlineData("FSO.HIT.dll")]
    [InlineData("FSO.LotView.dll")]
    [InlineData("FSO.SimAntics.dll")]
    [InlineData("FSO.UI.dll")]
    [InlineData("Simitone.Client.dll")]
    public void GameAssembly(string name)
    {
        Assert.True(File.Exists(Path.Combine(Need(), name)), name);
    }

    [SkippableTheory, Trait("Req", "BLD-01")]
    [InlineData("Content/3D")]
    [InlineData("Content/DX/Effects")]
    [InlineData("Content/DX/Fonts")]
    [InlineData("Content/OGL")]
    [InlineData("Content/Fonts")]
    [InlineData("Content/Objects")]
    [InlineData("Content/UI")]
    [InlineData("Content/uigraphics")]
    [InlineData("Content/TS1Patch")]
    [InlineData("Content/MeshReplace")]
    public void ContentFolder(string rel)
    {
        var d = Path.Combine(Need(), rel);
        Assert.True(Directory.Exists(d), rel);
        Assert.NotEmpty(Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories));
    }

    [SkippableFact, Trait("Req", "BLD-01")]
    public void NoServerExecutables()
    {
        var o = Need();
        foreach (var f in new[] { "FSO.Server.Api.Core.exe", "FreeSO.exe", "watchdog.exe", "apphost.exe" })
            Assert.False(File.Exists(Path.Combine(o, f)), f);
    }
}
