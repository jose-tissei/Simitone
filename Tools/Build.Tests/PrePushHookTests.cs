using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

// Tools/hooks/pre-push lets a push through only when the build and every level pass (TEST-05). The real scripts are
// replaced by a stand-in shell that records what it was asked to run and fails on demand.
public class PrePushHookTests
{
    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        return d.FullName;
    }

    // Git for Windows ships the sh that runs the hooks
    static string Sh()
    {
        if (!OperatingSystem.IsWindows()) return "/bin/sh";
        var git = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
            .Where(p => p.Length > 0 && File.Exists(Path.Combine(p, "git.exe"))).FirstOrDefault();
        for (var d = git == null ? null : new DirectoryInfo(git); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "bin", "sh.exe"))) return Path.Combine(d.FullName, "bin", "sh.exe");
        return null;
    }

    [SkippableTheory, Trait("Req", "TEST-05")]
    [InlineData("none", 0, 0, "build quick vm e2e")]
    [InlineData("build", 1, 1, "build")]
    [InlineData("quick", 1, 1, "build quick")]
    [InlineData("vm", 2, 1, "build quick vm")]      // skipped is not a pass
    [InlineData("e2e", 1, 1, "build quick vm e2e")]
    public void PushNeedsEveryLevel(string failing, int code, int expected, string ran)
    {
        var sh = Sh();
        Skip.If(sh == null, "no sh found next to git");
        var tmp = Directory.CreateTempSubdirectory("simitone-hook-").FullName;
        try
        {
            var log = Path.Combine(tmp, "ran.txt").Replace(Path.DirectorySeparatorChar, '/');
            var fake = Path.Combine(tmp, "pwsh").Replace(Path.DirectorySeparatorChar, '/');
            // arguments: -NoProfile -File <script> [-Level <level>]
            File.WriteAllText(fake, "#!/bin/sh\nif [ \"$3\" = Tools/build.ps1 ]; then step=build; else step=$5; fi\n" +
                $"echo $step >> '{log}'\n[ $step = {failing} ] && exit {code}\nexit 0\n");
            var start = new ProcessStartInfo(sh) { WorkingDirectory = Root(), RedirectStandardOutput = true };
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add($"chmod +x '{fake}'; PWSH='{fake}' sh Tools/hooks/pre-push");
            using var p = Process.Start(start);
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == expected, $"exit {p.ExitCode}: {output}");
            Assert.Equal(ran, string.Join(" ", File.ReadAllLines(log)));
        }
        finally { Directory.Delete(tmp, true); }
    }
}
