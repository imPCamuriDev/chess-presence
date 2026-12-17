using ChessPresence;
using DiscordRPC;
using DiscordRPC.IO;
using System.Collections.Concurrent;
using System.Text.Json;

void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"OK {name}");
}
Check(ChessWindow.Allowed("https://www.chess.com/play/online"), "Chess.com");
var profile=("Avatar de Jogador Jogador","https://www.chess.com/member/jogador");
var review=("Revisão da partida","https://www.chess.com/analysis/game/live/42?tab=review");
var page=GamePage.Parse("https://www.chess.com/game/42",[profile,review])!;
Check(page==new GamePage("jogador","42",true),"perfil e revisão");
Check(GamePage.Parse("https://www.chess.com/game/live/43",[profile,review])?.Finished==false,"partida em andamento");
Check(GamePage.Parse("https://www.chess.com/game/42",[profile,("Avatar de outro","https://www.chess.com/member/outro")])==null,"perfil ambíguo");
const string archive="""{"games":[{"url":"https://www.chess.com/game/live/42","end_time":100,"rules":"chess","white":{"username":"Jogador"},"black":{"username":"oponente"},"pgn":"1. e4 e5 1-0"}]}""";
Check(GameWatch.FindGame(archive,page,99)?.Contains("1-0")==true,"partida concluída");
Check(GameWatch.FindGame(archive,page,101)=="","partida anterior");
Check(GameWatch.FindGame(archive,page with {User="visitante"},99)=="","partida de terceiros");
Check(GameWatch.FindGame(archive,page with {Id="43"},99)==null,"aguardar publicação");
Check(GameWatch.FindGame(archive.Replace("1-0","*"),page,99)==null,"sem resultado");
Check(BrowserSession.GameTitle("Jogar online - Chess.com") &&
    !BrowserSession.GameTitle("Nova guia - Brave"), "Título da janela");
foreach (var url in new[] { "http://chess.com", "https://chess.com.evil.org", "https://chess.com@evil.org", "file:///C:/", "javascript:void(0)", "https://chess.com:8000" })
    Check(!ChessWindow.Allowed(url), url);
const string id = "123456789012345678";
Check(Presence.Valid(id) && !Presence.Valid("abc") && !Presence.Valid("18446744073709551616"), "ID");
var pipe = new Fake();
using var rpc = new DiscordRpcClient(id, -1, null, true, pipe);
rpc.Initialize();
rpc.SetPresence(Presence.Payload(Presence.Describe("/pt/game/live/12345"), DateTime.UtcNow));
var json = await pipe.Message.Task.WaitAsync(TimeSpan.FromSeconds(6));
using var doc = JsonDocument.Parse(json);
var activity = doc.RootElement.GetProperty("args").GetProperty("activity");
Check(doc.RootElement.GetProperty("cmd").GetString() == "SET_ACTIVITY" &&
    activity.GetProperty("details").GetString() == "Partida de xadrez" &&
    activity.GetProperty("timestamps").GetProperty("start").GetInt64() > 0 &&
    !json.Contains("/game/"), "Discord RPC");

class Fake : INamedPipeClient
{
    public TaskCompletionSource<string> Message = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentQueue<PipeFrame> frames = new();
    public DiscordRPC.Logging.ILogger Logger { get; set; }
    public bool IsConnected { get; private set; }
    public int ConnectedPipe => 0;
    public bool Connect(int pipe) => IsConnected = true;
    public bool ReadFrame(out PipeFrame frame) => frames.TryDequeue(out frame);
    public bool WriteFrame(PipeFrame frame)
    {
        if ((int)frame.Opcode == 0)
            frames.Enqueue(new PipeFrame((Opcode)1, new { cmd = "DISPATCH", evt = "READY", data = new {
                v = 1, config = new { cdn_host = "example.org" }, user = new { id = "123456789012345678", username = "Test", discriminator = "1234" }
            }}));
        else if (frame.Message.Contains("SET_ACTIVITY")) Message.TrySetResult(frame.Message);
        return true;
    }
    public void Close() => IsConnected = false;
    public void Dispose() => Close();
}
