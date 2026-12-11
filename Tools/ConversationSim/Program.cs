using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConversationSim;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Simitone.Conversations;

var repo = new DirectoryInfo(AppContext.BaseDirectory);
while (repo != null && !File.Exists(Path.Combine(repo.FullName, ".gitmodules"))) repo = repo.Parent;
if (repo == null) throw new InvalidOperationException("run this from inside the repository");
var here = Path.Combine(repo.FullName, "Tools", "ConversationSim");
var bankFile = Path.Combine(repo.FullName, "Client", "Simitone", "Simitone.Conversations", "bank", "bank.json");
var scenarios = Path.Combine(here, "scenarios");
var baselines = Path.Combine(here, "baselines");
var json = new JsonSerializerOptions { IncludeFields = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true };

// Without a running Laya the built-in rules decide, as in the game.
LayaClient laya = null;
var layaUrl = Environment.GetEnvironmentVariable("SIMITONE_LAYA_URL");
if (!string.IsNullOrWhiteSpace(layaUrl))
{
    laya = new LayaClient(new HttpLayaTransport()) { TimeoutMs = 3000 };
    laya.Configure(layaUrl, Environment.GetEnvironmentVariable("SIMITONE_LAYA_KEY"));
}
var started = DateTime.Now;

var builder = WebApplication.CreateBuilder(args);
// only this machine, and only by that name (a web page elsewhere cannot reach it through a made-up host name)
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1";
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.Configure<JsonOptions>(o =>
{
    o.SerializerOptions.IncludeFields = true;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
var app = builder.Build();

// the bank is read on every request: an edited line shows up on the next turn
Simulator Sim(bool withLaya = true) => new Simulator(DialogueBank.Load(bankFile), withLaya ? laya : null);
static string Safe(string name) => new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray()).Trim();

app.MapGet("/", () => Results.Content(File.ReadAllText(Path.Combine(here, "index.html")), "text/html; charset=utf-8"));

// changes when the app was rebuilt or the bank or page was saved: the page then replays what is on screen
app.MapGet("/api/version", () => new
{
    stamp = started.Ticks + "-" + File.GetLastWriteTimeUtc(bankFile).Ticks + "-" + File.GetLastWriteTimeUtc(Path.Combine(here, "index.html")).Ticks,
    built = started.ToString("HH:mm:ss"),
    laya = laya != null,
});

app.MapGet("/api/scenarios", () =>
{
    var all = Scenarios.All().ToList();
    if (Directory.Exists(scenarios))
        foreach (var file in Directory.GetFiles(scenarios, "*.json"))
        {
            var saved = JsonSerializer.Deserialize<Scenario>(File.ReadAllText(file), json);
            all.RemoveAll(s => s.Name == saved.Name);
            all.Add(saved);
        }
    return all;
});

app.MapPost("/api/scenarios", (Scenario scenario) =>
{
    var name = Safe(scenario.Name);
    if (name.Length == 0) return Results.BadRequest("a scenario needs a name");
    scenario.Name = name;
    Directory.CreateDirectory(scenarios);
    File.WriteAllText(Path.Combine(scenarios, name + ".json"), JsonSerializer.Serialize(scenario, json));
    return Results.Ok(new { name });
});

app.MapPost("/api/run", (SimRequest request) => Sim().Run(request));
app.MapPost("/api/offer", (SimRequest request) => Sim().Offer(request));

// what a baseline was measured with, so the page can say when the comparison is not like for like
string Settings(SimRequest r) => JsonSerializer.Serialize(new { r.Scenario, r.Turns, r.Seed }, json);

app.MapPost("/api/batch", (SimRequest request) =>
{
    var current = Sim(false).Batch(request);   // rules only: a thousand questions to Laya would take minutes
    var file = Path.Combine(baselines, Safe(request.Scenario.Name) + ".json");
    var baseline = File.Exists(file) ? JsonSerializer.Deserialize<Baseline>(File.ReadAllText(file), json) : null;
    return new { current, baseline = baseline?.Result, saved = baseline?.Saved, sameSettings = baseline == null || baseline.Settings == Settings(request) };
});

app.MapPost("/api/baseline", (SimRequest request) =>
{
    var name = Safe(request.Scenario.Name);
    if (name.Length == 0) return Results.BadRequest("a scenario needs a name");
    Directory.CreateDirectory(baselines);
    File.WriteAllText(Path.Combine(baselines, name + ".json"), JsonSerializer.Serialize(
        new Baseline { Saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Settings = Settings(request), Result = Sim(false).Batch(request) }, json));
    return Results.Ok();
});

app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine("Conversation simulator: " + string.Join(", ", app.Urls)));
app.Run();

class Baseline
{
    public string Saved, Settings;
    public BatchResult Result;
}
