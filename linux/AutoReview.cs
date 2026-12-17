using System.Diagnostics;
using System.Text.Json;
using System.Globalization;

namespace ChessPresence;

internal sealed class AutoReview(Action<string, string> open, CancellationToken shutdown) : IDisposable
{
    readonly long since = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5;
    readonly HashSet<string> seen = [];
    readonly List<Task> pending = [];
    readonly SemaphoreSlim requests = new(1);
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    Process? reader;
    GamePage? playing;

    internal static GamePage? Parse(string line)
    {
        using var doc = JsonDocument.Parse(line);
        var data = doc.RootElement;
        return GamePage.Parse(data[0].GetString()!, data[1].EnumerateArray()
            .Select(pair => (pair[0].GetString()!, pair[1].GetString()!)));
    }

    public async Task Start()
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ChessPresence/1.0");
        try
        {
            reader = Process.Start(new ProcessStartInfo("/usr/bin/python3")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                ArgumentList = { "-I", Path.Combine(AppContext.BaseDirectory, "watch.py") }
            });
            if (reader != null && await reader.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) == "ready")
            {
                Console.WriteLine("Identificação automática ativada via AT-SPI.");
                return;
            }
        }
        catch (Exception e) when (e is TimeoutException or System.ComponentModel.Win32Exception) { }
        StopReader();
        Console.WriteLine("AT-SPI indisponível. Confira os requisitos no README ou use --review.");
    }

    public async Task Observe(CancellationToken token)
    {
        if (reader == null) return;
        try
        {
            while (await reader.StandardOutput.ReadLineAsync(token) is string line)
            {
                if (line == "lobby") { FinishLast(shutdown); continue; }
                var page = Parse(line);
                if (page == null) continue;
                if (playing?.Id != page.Id) FinishLast(shutdown);
                playing = page;
                if (page.Finished) FinishLast(shutdown);
            }
            FinishLast(shutdown);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Console.Error.WriteLine("Leitura interrompida: " + ex.Message); }
    }

    void FinishLast(CancellationToken token)
    {
        var page = playing;
        playing = null;
        if (page != null && seen.Add(page.Id)) pending.Add(Fetch(page, token));
    }

    public Task Drain(CancellationToken token)
    {
        FinishLast(token);
        return Task.WhenAll(pending);
    }

    async Task Fetch(GamePage page, CancellationToken token)
    {
        var date = DateTime.UtcNow;
        var months = new[] { date, date.AddMinutes(-15) }.Select(d => d.ToString("yyyy/MM", CultureInfo.InvariantCulture)).Distinct();
        try
        {
            foreach (var delay in new[] { 0, 6, 15, 30, 60, 90, 120 })
            {
                await Task.Delay(TimeSpan.FromSeconds(delay), token);
                await requests.WaitAsync(token);
                string? payload = null;
                try
                {
                    foreach (var month in months)
                    {
                        var url = $"https://api.chess.com/pub/player/{page.User}/games/{month}";
                        var json = await http.GetStringAsync(url, token);
                        payload = GamePage.FindGame(json, page, since);
                        if (payload != null) break;
                    }
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
                {
                    continue;
                }
                finally { requests.Release(); }
                if (payload == null) continue;
                if (payload.Length > 0 && !token.IsCancellationRequested) open(page.Id, payload);
                return;
            }
            Console.WriteLine("Partida ainda indisponível no histórico. Tente --review mais tarde.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Console.Error.WriteLine("Erro na revisão: " + ex.Message); }
    }

    void StopReader()
    {
        if (reader is { HasExited: false }) reader.Kill();
        reader?.Dispose();
        reader = null;
    }
    public void Dispose() { StopReader(); http.Dispose(); }
}
