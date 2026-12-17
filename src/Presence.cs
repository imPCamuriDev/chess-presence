using DiscordRPC;
using System.Diagnostics;

namespace ChessPresence;

internal sealed class Presence(Form owner, ToolStripItem status) : IDisposable
{
    readonly DateTime started = DateTime.UtcNow;
    DiscordRpcClient? client;
    string id = BuildConfig.ApplicationId;
    readonly string disabled = Path.Combine(ChessWindow.Data, "rpc-disabled");
    string activity = "No Chess.com";

    internal static bool Valid(string value) => value.Length is >= 17 and <= 20 &&
        value.All(char.IsAsciiDigit) && value[0] != '0' && ulong.TryParse(value, out _);

    public void Load()
    {
        if (File.Exists(disabled)) return;
        if (Valid(id)) Connect();
    }

    public void Configure()
    {
        using var dialog = new Form {
            Text = "Discord Rich Presence", ClientSize = new Size(460, 262),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, Font = new Font("Segoe UI", 10)
        };
        var portal = new LinkLabel { Text = "Abrir o portal do Discord no navegador", AutoSize = true, Left = 18, Top = 86 };
        portal.Click += (_, _) => Process.Start(new ProcessStartInfo("https://discord.com/developers/applications") { UseShellExecute = true });
        var input = new TextBox { Left = 18, Top = 150, Width = 420, Text = id, ReadOnly = true };
        var save = new System.Windows.Forms.Button { Text = "Conectar", Left = 316, Top = 204, Width = 122, Height = 35 };
        var disable = new System.Windows.Forms.Button { Text = "Desativar RPC", Left = 18, Top = 204, Width = 145, Height = 35 };
        dialog.Controls.AddRange(new Control[] {
            new Label { Left = 18, Top = 15, Width = 425, Height = 70,
                Text = "O Application ID foi incluído no build. Para alterá-lo, edite o arquivo .env e compile novamente. Mantenha o Discord aberto no computador." },
            portal, new Label { Left = 18, Top = 125, AutoSize = true, Text = "Application ID público (somente números)" },
            input, save, disable
        });
        dialog.AcceptButton = save;
        save.Click += (_, _) => {
            if (!Valid(input.Text.Trim())) {
                MessageBox.Show(dialog, "Confira o ID numérico em General Information.");
                return;
            }
            File.Delete(disabled);
            id = input.Text.Trim();
            Connect();
            dialog.Close();
        };
        disable.Click += (_, _) => {
            File.WriteAllText(disabled, "");
            id = BuildConfig.ApplicationId;
            Dispose();
            status.Text = "Configurar Discord";
            dialog.Close();
        };
        dialog.ShowDialog(owner);
    }

    void Connect()
    {
        Dispose();
        status.Text = "Discord · conectando…";
        var rpc = client = new DiscordRpcClient(id);
        void Report(string message)
        {
            if (!owner.IsDisposed && owner.IsHandleCreated)
                owner.BeginInvoke(() => { if (client == rpc) status.Text = "Discord · " + message; });
        }
        rpc.OnReady += (_, _) => Report("enviando atividade…");
        rpc.OnPresenceUpdate += (_, _) => Report("RPC ativo");
        rpc.OnConnectionFailed += (_, _) => Report("aguardando Discord");
        rpc.OnClose += (_, _) => Report("desconectado · conferir ID");
        rpc.OnError += (_, _) => Report("erro · conferir ID");
        rpc.Initialize();
        Publish();
    }

    internal static string Describe(string path)
    {
        var parts = path.Trim('/').Split('/');
        var section = parts[0].Length == 2 && parts.Length > 1 ? parts[1] : parts[0];
        return section switch {
            "game" or "live" => "Partida de xadrez",
            "puzzles" or "puzzle" => "Resolvendo problemas",
            "analysis" => "Analisando partidas",
            "play" => "Na área de jogo",
            _ => "No Chess.com"
        };
    }

    public void Update(string path)
    {
        var next = Describe(path);
        if (activity == next) return;
        activity = next;
        Publish();
    }

    internal static RichPresence Payload(string details, DateTime start) => new() {
        Details = details, Timestamps = new Timestamps { Start = start }
    };

    void Publish() => client?.SetPresence(Payload(activity, started));

    public void Dispose()
    {
        var previous = client;
        client = null;
        previous?.Dispose();
    }
}
