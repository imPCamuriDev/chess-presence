using System.Text.RegularExpressions;
using System.Text.Json;

namespace ChessPresence;

internal partial record GamePage(string User, string Id, bool Finished)
{
    static readonly Regex Profile = new(@"^/(?:[a-z]{2}/)?member/([a-z0-9_-]{1,50})/?$",RegexOptions.IgnoreCase);
    static readonly Regex Live = new(@"^/(?:[a-z]{2}/)?game/(?:live/)?(\d+)/?$");
    static readonly Regex Review = new(@"^/(?:[a-z]{2}/)?analysis/game/(?:live/)?(\d+)/?$");
    static string PathOf(string url) => Allowed(url) ? new Uri(url).AbsolutePath : "";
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

    internal static bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        (uri.IdnHost == "www.chess.com" || uri.IdnHost == "chess.com");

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
}
