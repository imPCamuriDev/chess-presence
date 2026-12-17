using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ChessPresence;
using DiscordRPC;
using Microsoft.Extensions.FileProviders;

using System.Collections.Concurrent;

await Review(args.Contains("--check"), args.Contains("--review"), !args.Contains("--no-auto"));

static async Task Play(Action<string, string> openReview, bool automatic, CancellationToken token)
{
    const string home = "https://www.chess.com/play/online";
    using var watcher = new AutoReview(openReview, token);
    if (automatic) await watcher.Start();
    using var monitoring = CancellationTokenSource.CreateLinkedTokenSource(token);
    var reading = watcher.Observe(monitoring.Token);
    var old = Windows();
    Open(home, automatic);
    using var rpc = new DiscordRpcClient(BuildConfig.ApplicationId);
    rpc.OnReady += (_, _) => Console.WriteLine("Discord conectado.");
    rpc.OnError += (_, _) => Console.Error.WriteLine("Confira o Application ID e o Discord.");
    rpc.Initialize();
    rpc.SetPresence(new RichPresence { Details = "No Chess.com", Timestamps = new Timestamps { Start = DateTime.UtcNow } });
    Console.WriteLine("Chess.com aberto. Use Ctrl+C para encerrar o RPC.");
    string? window = null;
    try
    {
        for (int i = 0; i < 20 && old != null; i++)
        {
            await Task.Delay(1000, token);
            window = Windows()?.Except(old).FirstOrDefault();
            if (window != null) break;
        }
        if (window == null) await Task.Delay(Timeout.Infinite, token);
        else while (Output("xdotool", "getwindowname", window) != null) await Task.Delay(2000, token);
    }
    catch (OperationCanceledException) { }
    rpc.ClearPresence();
    monitoring.Cancel();
    await reading;
    await watcher.Drain(token);
}

static string? Output(string executable, params string[] argv)
{
    var info = new ProcessStartInfo(executable) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var arg in argv) info.ArgumentList.Add(arg);
    try
    {
        using var p = Process.Start(info)!;
        var stdout = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode == 0 ? stdout.Trim() : null;
    }
    catch (System.ComponentModel.Win32Exception) { return null; }
}

static string[]? Windows()
{
    if (Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") != "x11") return null;
    var ids = Output("xdotool", "search", "--onlyvisible", "--name", @"chess\.com");
    return (ids ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}

static void Open(string url, bool accessible = false)
{
    var desktop = Output("xdg-settings", "get", "default-web-browser") ?? "";
    string[] options = desktop switch
    {
        var d when d.Contains("brave") => ["brave-browser", "brave"],
        var d when d.Contains("chromium") => ["chromium", "chromium-browser"],
        var d when d.Contains("google-chrome") => ["google-chrome", "google-chrome-stable"],
        var d when d.Contains("microsoft-edge") => ["microsoft-edge", "microsoft-edge-stable"],
        _ => []
    };
    foreach (var browser in options)
    {
        try
        {
            var info = new ProcessStartInfo(browser);
            if (accessible) info.ArgumentList.Add("--force-renderer-accessibility");
            info.ArgumentList.Add("--app=" + url);
            Process.Start(info)?.Dispose();
            return;
        }
        catch (System.ComponentModel.Win32Exception) { }
    }
    Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { url } })?.Dispose();
}

static async Task Review(bool check, bool manual, bool automatic)
{
    var builder = WebApplication.CreateBuilder();
    builder.Logging.ClearProviders();
    builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0));
    await using var app = builder.Build();
    var key = "/" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    var games = new ConcurrentDictionary<string, string>();
    app.MapGet(key + "/finished/{id}", (string id) => games.TryGetValue(id, out var payload)
        ? Results.Text(payload, "application/json") : Results.NotFound());
    using var files = new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory, "Review"));
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files, RequestPath = key });
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("ChessPresence/1.0");
    app.MapGet(key + "/archive/{user}/{year}/{month}", async (string user, string year, string month) =>
    {
        if (!Regex.IsMatch($"{user}/{year}/{month}", @"\A[a-zA-Z0-9_-]{1,50}/20[0-9]{2}/(0[1-9]|1[0-2])\z"))
            return Results.BadRequest();
        try
        {
            var data = await http.GetStringAsync($"https://api.chess.com/pub/player/{user}/games/{year}/{month}");
            return Results.Text(data, "application/json");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            return Results.StatusCode(502);
        }
    });
    await app.StartAsync();
    var url = app.Urls.Single() + key + "/";
    if (check)
    {
        var page = AutoReview.Parse("""["https://www.chess.com/game/42",[["Avatar de TestUser","https://www.chess.com/member/TestUser"],["Review","https://www.chess.com/analysis/game/live/42"]]]""");
        const string sample = """{"games":[{"url":"https://www.chess.com/game/live/42","end_time":100,"rules":"chess","white":{"username":"TestUser"},"black":{"username":"Rival"},"pgn":"1. e4 e5 1-0"}]}""";
        if (page != new GamePage("TestUser", "42", true) || GamePage.FindGame(sample, page, 101) != "" ||
            GamePage.FindGame(sample.Replace("1-0", "*"), page, 99) != null) throw new InvalidDataException();
        games["42"] = GamePage.FindGame(sample, page, 99)!;
        if (!(await http.GetStringAsync(url + "finished/42")).Contains("TestUser")) throw new InvalidDataException();
        foreach (var file in new[] { "index.html", "review.js", "stockfish-19-lite-single.wasm", "chess.js" })
            using (await http.GetStreamAsync(url + file)) { }
        Console.WriteLine("Revisão local OK.");
        await app.StopAsync();
        return;
    }
    if (manual) Open(url + "index.html");
    else
    {
        await Play((id, payload) =>
        {
            games[id] = payload;
            Console.WriteLine("Partida concluída. Abrindo análise.");
            Open(url + "index.html?auto=" + id);
        }, automatic, app.Lifetime.ApplicationStopping);
        if (games.IsEmpty || app.Lifetime.ApplicationStopping.IsCancellationRequested)
        {
            await app.StopAsync();
            return;
        }
    }
    Console.WriteLine("Revisão local. Use Ctrl+C para encerrar.");
    await app.WaitForShutdownAsync();
}
