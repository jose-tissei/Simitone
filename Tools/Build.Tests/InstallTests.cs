using System;
using System.Diagnostics;
using System.IO;
using Xunit;

// Tools/install.ps1 writes only into a folder that is empty or its own, so the other installs stay untouched (BLD-05).
public class InstallTests
{
    static (int Code, string Output) Install(string game, string target)
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        var p = new ProcessStartInfo("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-File", Path.Combine(d.FullName, "Tools", "install.ps1"), "-Game", game, "-Target", target, "-NoShortcut" })
            p.ArgumentList.Add(a);
        using var run = Process.Start(p);
        var err = run.StandardError.ReadToEndAsync();
        var output = run.StandardOutput.ReadToEnd();
        run.WaitForExit();
        return (run.ExitCode, output + err.Result);
    }

    [Fact, Trait("Req", "BLD-05")]
    public void InstallsIntoItsOwnFolderOnly()
    {
        var tmp = Directory.CreateTempSubdirectory("simitone-install-").FullName;
        try
        {
            var game = Directory.CreateDirectory(Path.Combine(tmp, "game")).FullName;
            File.WriteAllText(Path.Combine(game, "Simitone.exe"), "build one");

            var other = Directory.CreateDirectory(Path.Combine(tmp, "other-install")).FullName;
            File.WriteAllText(Path.Combine(other, "keep.txt"), "mine");
            var refused = Install(game, other);
            Assert.NotEqual(0, refused.Code);
            Assert.Equal("mine", File.ReadAllText(Path.Combine(other, "keep.txt")));
            Assert.False(File.Exists(Path.Combine(other, "Simitone.exe")));

            var own = Path.Combine(tmp, "own");
            var first = Install(game, own);
            Assert.True(first.Code == 0, first.Output);
            File.WriteAllText(Path.Combine(game, "Simitone.exe"), "build two, longer");
            var again = Install(game, own);
            Assert.True(again.Code == 0, again.Output);
            Assert.Equal("build two, longer", File.ReadAllText(Path.Combine(own, "Simitone.exe")));
        }
        finally { Directory.Delete(tmp, true); }
    }
}
