using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

public class ModRulesTests
{
    static List<string> Check(string body) => ModRules.Check(new[] { ("fixture.cs", "class Mod { " + body + " }") });

    [Theory, Trait("Req", "HOST-05")]
    [InlineData("void F(object o) { o.GetType().GetField(\"x\"); }")]
    [InlineData("void F() { typeof(GameThing).GetMethod(\"x\").Invoke(null, null); }")]
    [InlineData("void F(GameThing t) { t.Type.GetProperty(\"x\"); }")]          // receiver unknown to the check
    [InlineData("void F(System.Reflection.FieldInfo f) { f.GetValue(null); }")]
    public void ReflectionFails(string body) => Assert.NotEmpty(Check(body));

    [Fact, Trait("Req", "HOST-05")]
    public void PatchingLibraryFails() =>
        Assert.NotEmpty(ModRules.Check(new[] { ("fixture.cs", "using HarmonyLib; class Mod { }") }));

    [Theory, Trait("Req", "HOST-05")]
    [InlineData("void F() { try { F(); } catch { } }")]
    [InlineData("void F() { try { F(); } catch (System.Exception e) { System.Console.WriteLine(e); } }")]
    [InlineData("void F(bool b) { try { F(b); } catch { if (b) throw; } }")]   // swallows when b is false
    public void SwallowingCatchFails(string body) => Assert.NotEmpty(Check(body));

    [Theory, Trait("Req", "HOST-05")]
    [InlineData("void F() { try { F(); } catch { throw; } }")]
    [InlineData("void F() { try { F(); } catch (System.Exception e) { ModHost.Fault(this, e); } }")]
    [InlineData("int F(System.Text.Json.JsonElement j) => j.GetProperty(\"x\").GetInt32();")]
    [InlineData("System.Action<GameThing> A; void F(GameThing t) { A?.Invoke(t); A.Invoke(t); }")]
    public void CleanCodePasses(string body) => Assert.Empty(Check(body));

    // Mod code lives in Client/Simitone/Simitone.Mods (the host) and Client/Simitone/Mods/<Name> (the features).
    [Fact, Trait("Req", "HOST-05")]
    public void ModSourcesFollowTheRules()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        Assert.NotNull(d);
        var client = Path.Combine(d.FullName, "Client", "Simitone");
        var files = new[] { "Simitone.Mods", "Mods" }
            .Select(dir => Path.Combine(client, dir)).Where(Directory.Exists)
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p == "bin" || p == "obj" || p.EndsWith(".Tests")))
            .Select(f => (f, File.ReadAllText(f)));
        var found = ModRules.Check(files);
        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found));
    }
}
