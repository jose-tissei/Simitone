using System;
using System.Diagnostics;
using System.IO;
using Xunit;

// Tools/install.ps1 writes only into a folder that is empty or its own, so the other installs stay untouched (BLD-05).
public class InstallTests
{
    static (int Code, string Output) Install(string game, string target, string from = null, string settings = null)
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        var p = new ProcessStartInfo("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-File", Path.Combine(d.FullName, "Tools", "install.ps1"), "-Game", game, "-Target", target, "-NoShortcut",
            // never the real old install or the player's settings
            "-From", from ?? Path.Combine(target, "..", "no-old-install"), "-SettingsDir", settings ?? Path.Combine(target, "..", "no-settings") })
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

    [Fact, Trait("Req", "RET-02")]
    public void BringsTheSetupAlongAndLeavesTheOldInstallAlone()
    {
        var tmp = Directory.CreateTempSubdirectory("simitone-install-").FullName;
        try
        {
            string Put(string file, string text)
            {
                var path = Path.Combine(tmp, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text);
                return path;
            }
            Put("game/Simitone.exe", "build");
            Put("game/Content/shipped.txt", "part of the build"); // a real build always has Content
            Put("old/laya/hf/model.bin", "weights");
            Put("old/Content/spritecards.txt", "radio");
            Put("old/Simitone.Windows.exe", "old build");
            Put("docs/config.ini", "[config]");
            Put("docs/conversations.theme", "day");
            Put("docs/spritecards.user.txt", "2d radio");
            Put("docs/mods.log", "noise");
            var old = Path.Combine(tmp, "old");
            var docs = Path.Combine(tmp, "docs");
            var own = Path.Combine(tmp, "own");
            var oldFiles = Directory.GetFiles(old, "*", SearchOption.AllDirectories);

            var first = Install(Path.Combine(tmp, "game"), own, old, docs);
            Assert.True(first.Code == 0, first.Output);
            Assert.Equal("weights", File.ReadAllText(Path.Combine(own, "laya", "hf", "model.bin")));
            Assert.Equal("radio", File.ReadAllText(Path.Combine(own, "Content", "spritecards.txt")));
            var backup = Path.Combine(docs, "backup-before-source");
            Assert.Equal("day", File.ReadAllText(Path.Combine(backup, "conversations.theme")));
            Assert.Equal("[config]", File.ReadAllText(Path.Combine(backup, "config.ini")));
            Assert.Equal("2d radio", File.ReadAllText(Path.Combine(backup, "spritecards.user.txt")));
            Assert.False(File.Exists(Path.Combine(backup, "mods.log")));
            Assert.Equal("day", File.ReadAllText(Path.Combine(docs, "conversations.theme")));
            Assert.Equal(oldFiles, Directory.GetFiles(old, "*", SearchOption.AllDirectories));
            Assert.Equal("old build", File.ReadAllText(Path.Combine(old, "Simitone.Windows.exe")));

            // again, without the old install: nothing brought along is lost and the first copy of the settings stays
            Put("own/Content/spritecards.txt", "edited");
            Put("docs/conversations.theme", "night");
            var again = Install(Path.Combine(tmp, "game"), own, settings: docs);
            Assert.True(again.Code == 0, again.Output);
            Assert.True(File.Exists(Path.Combine(own, "laya", "hf", "model.bin")));
            Assert.Equal("edited", File.ReadAllText(Path.Combine(own, "Content", "spritecards.txt")));
            Assert.Equal("day", File.ReadAllText(Path.Combine(backup, "conversations.theme")));
        }
        finally { Directory.Delete(tmp, true); }
    }
}
