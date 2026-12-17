using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ChessPresence;

internal record GamePage(string User, string Id, bool Finished)
{
    static readonly Regex Profile = new(@"^/(?:[a-z]{2}/)?member/([a-z0-9_-]{1,50})/?$",RegexOptions.IgnoreCase);
    static readonly Regex Live = new(@"^/(?:[a-z]{2}/)?game/(?:live/)?(\d+)/?$");
    static readonly Regex Review = new(@"^/(?:[a-z]{2}/)?analysis/game/(?:live/)?(\d+)/?$");
    static string PathOf(string url) => ChessWindow.Allowed(url) ? new Uri(url).AbsolutePath : "";
    internal static string GameId(string url) => Live.Match(PathOf(url)).Groups[1].Value;

    internal static GamePage? Parse(string url, IEnumerable<(string name,string url)> links)
    {
        string id=GameId(url);
        if (id.Length==0) return null;
        var players=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool finished=false;
        foreach (var link in links)
        {
            var path=PathOf(link.url);
            if (Review.Match(path).Groups[1].Value==id) finished=true;
            var username=Profile.Match(path).Groups[1].Value;
            if (username.Length>0 && link.name.Contains(username,StringComparison.OrdinalIgnoreCase) &&
                link.name.Contains("avatar",StringComparison.OrdinalIgnoreCase)) players.Add(username);
        }
        return players.Count==1 ? new GamePage(players.Single(),id,finished) : null;
    }

    static string Value(AutomationElement element) =>
        element.GetCurrentPropertyValue(ValuePattern.ValueProperty,true) as string ?? "";

    public static GamePage? Read(nint handle)
    {
        var root=AutomationElement.FromHandle(handle);
        var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        if (doc==null) return null;
        var url=Value(doc);
        if (GameId(url).Length==0) return null;
        var links=doc.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink));
        return Parse(url,links.Cast<AutomationElement>().Select(a=>(a.Current.Name,Value(a))));
    }
}

internal sealed class GameWatch : ApplicationContext
{
    internal static readonly string PauseFile = Path.Combine(ChessWindow.Data,"pause-auto");
    readonly HashSet<string> opened = new();
    GamePage? playing;
    readonly long since;
    readonly HttpClient http = new() { Timeout=TimeSpan.FromSeconds(20) };
    readonly SemaphoreSlim requests = new(1);
    int pending;
    bool closed;

    internal static string? FindGame(string json,GamePage page,long since)
    {
        using var doc=JsonDocument.Parse(json);
        foreach(var item in doc.RootElement.GetProperty("games").EnumerateArray()){
            if(GamePage.GameId(item.GetProperty("url").GetString()??"")!=page.Id) continue;
            var end=item.GetProperty("end_time").GetInt64();
            if(end<since || item.GetProperty("rules").GetString()!="chess") return "";
            bool Mine(string color)=>string.Equals(item.GetProperty(color).GetProperty("username").GetString(),page.User,StringComparison.OrdinalIgnoreCase);
            if(!Mine("white") && !Mine("black")) return "";
            var pgn=item.GetProperty("pgn").GetString()??"";
            if(!Regex.IsMatch(pgn,@"(?:^|\s)(1-0|0-1|1/2-1/2)\s*$")) return null;
            return JsonSerializer.Serialize(new {auto=page.User,id=page.Id,pgn,month=DateTimeOffset.FromUnixTimeSeconds(end).ToString("yyyy-MM")});
        }
        return null;
    }

    async void Review(GamePage page)
    {
        if (!opened.Add(page.Id)) return;
        pending++;
        var date=DateTime.UtcNow;
        try {
            foreach(var seconds in new[]{0,6,15,30,60,90,120}){
                await Task.Delay(seconds*1000);
                if(File.Exists(PauseFile)) return;
                try {
                    string? payload=null;
                    await requests.WaitAsync();
                    try {
                        foreach(var month in new[]{date,date.AddMinutes(-15)}.Select(d=>d.ToString("yyyy/MM",System.Globalization.CultureInfo.InvariantCulture)).Distinct()){
                            var json=await http.GetStringAsync($"https://api.chess.com/pub/player/{page.User}/games/{month}");
                            payload=FindGame(json,page,since);
                            if(payload!=null) break;
                        }
                    } finally {requests.Release();}
                    if(payload==null) continue;
                    if(payload.Length==0 || File.Exists(PauseFile)) return;
                    using var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--review --auto"){
                        UseShellExecute=false,RedirectStandardInput=true
                    });
                    if(process!=null){
                        await process.StandardInput.WriteLineAsync(payload);
                        process.StandardInput.Close();
                    }
                    return;
                } catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException) { continue; }
            }
        } catch(Exception ex){ Console.WriteLine(ex.Message); }
        finally { pending--; if(closed && pending==0) ExitThread(); }
    }

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window,out uint pid);
    internal static bool Supported(nint handle)
    {
        GetWindowThreadProcessId(handle,out var pid);
        try {
            using var browser=Process.GetProcessById((int)pid);
            return browser.ProcessName.ToLowerInvariant() is "brave" or "chrome" or "msedge";
        } catch(ArgumentException){return false;}
    }

    public GameWatch(nint handle,bool recent)
    {
        since=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-(recent?600:5);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ChessPresence/1.0");
        GetWindowThreadProcessId(handle,out var pid);
        var timer=new System.Windows.Forms.Timer { Interval=2500 };
        timer.Tick+=async (_,_)=>{
            timer.Stop();
            GetWindowThreadProcessId(handle,out var current);
            if(pid==0 || current!=pid){
                if(playing!=null && !File.Exists(PauseFile)) Review(playing);
                timer.Dispose(); closed=true; if(pending==0) ExitThread();return;
            }
            if(File.Exists(PauseFile)){playing=null;timer.Start();return;}
            try {
                var page=await Task.Run(()=>GamePage.Read(handle));
                if(page!=null && !File.Exists(PauseFile)){
                    if(playing!=null && playing.Id!=page.Id) Review(playing);
                    playing=page.Finished?null:page;
                    if(page.Finished) Review(page);
                }
            } catch(Exception e){Console.WriteLine(e.Message);}
            timer.Start();
        };
        timer.Start();
    }
}
