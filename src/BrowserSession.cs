using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ChessPresence;

// Chromium can hand the URL to an existing process. Track the new HWND instead.
internal sealed class BrowserSession : Form
{
    const string Home = "https://www.chess.com/play/online";
    readonly EventWaitHandle show = new(false, EventResetMode.AutoReset, @"Local\ChessPresence.Show");
    readonly NotifyIcon tray = new();
    readonly ContextMenuStrip menu = new();
    readonly ToolStripMenuItem status = new("Configurar Discord");
    readonly System.Windows.Forms.Timer timer = new() { Interval = 750 };
    readonly Presence presence;
    nint game;
    uint pid;
    bool closing;

    public BrowserSession()
    {
        ShowInTaskbar = false;
        Opacity = 0;
        WindowState = FormWindowState.Minimized;
        Text = "Chess.com • Discord";
        presence = new Presence(this, status);
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Text = "Chess.com · abrindo navegador";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ActivateGame();
        menu.Items.Add("Mostrar Chess.com", null, (_, _) => ActivateGame());
        menu.Items.Add("Analisar partidas", null, (_, _) => ReviewWindow.OpenReview());
        var auto = new ToolStripMenuItem("Analisar automaticamente após jogar") {
            CheckOnClick = true, Checked = !File.Exists(GameWatch.PauseFile)
        };
        auto.Click += (_, _) => {
            if (auto.Checked) File.Delete(GameWatch.PauseFile);
            else File.WriteAllText(GameWatch.PauseFile, "");
        };
        menu.Items.Add(auto);
        menu.Items.Add(status);
        status.Click += (_, _) => presence.Configure();
        status.TextChanged += (_, _) => {
            tray.Text = "Chess.com · " + status.Text;
            Console.WriteLine(status.Text);
        };
        menu.Items.Add("Encerrar integração", null, (_, _) => Close());
        Shown += async (_, _) => {
            Hide();
            tray.Visible = true;
            try { await Launch(); }
            catch (Exception ex) when (!closing) {
                MessageBox.Show(ex.Message, "Chess.com");
                Close();
            }
        };
        timer.Tick += (_, _) => {
            GetWindowThreadProcessId(game, out var current);
            if (current != pid || !IsWindowVisible(game)) Close();
            else if (show.WaitOne(0)) ActivateGame();
        };
        FormClosed += (_, _) => {
            closing = true;
            timer.Dispose();
            presence.Dispose();
            tray.Dispose();
            menu.Dispose();
            show.Dispose();
        };
    }

    static string Browser()
    {
        var path = new StringBuilder(1024);
        uint size = (uint)path.Capacity;
        // ASSOCF_IS_PROTOCOL, ASSOCSTR_EXECUTABLE
        if (AssocQueryStringW(0x1000, 2, "https", "open", path, ref size) == 0 &&
            Path.GetFileName(path.ToString()).ToLowerInvariant() is "brave.exe" or "chrome.exe" or "msedge.exe")
            return path.ToString();
        throw new InvalidOperationException("Use Brave, Chrome ou Edge como padrão ou inicie com --embedded.");
    }

    static HashSet<nint> Windows()
    {
        var handles = new HashSet<nint>();
        EnumWindows((handle, _) => { handles.Add(handle); return true; }, 0);
        return handles;
    }

    internal static bool GameTitle(string title) =>
        title.Contains("chess.com", StringComparison.OrdinalIgnoreCase);

    async Task Launch()
    {
        Directory.CreateDirectory(ChessWindow.Data);
        var exe = Browser();
        var existing = Windows();
        using var process = Process.Start(new ProcessStartInfo(exe) {
            UseShellExecute = false, ArgumentList = { "--app=" + Home }
        });
        var until = Stopwatch.StartNew();
        while (!closing && until.Elapsed < TimeSpan.FromSeconds(45))
        {
            foreach (var handle in Windows().Except(existing))
            {
                if (!IsWindowVisible(handle)) continue;
                var buffer = new StringBuilder(512);
                GetClassNameW(handle, buffer, buffer.Capacity);
                if (buffer.ToString() != "Chrome_WidgetWin_1") continue;
                GetWindowTextW(handle, buffer, buffer.Capacity);
                if (!GameTitle(buffer.ToString())) continue;
                GetWindowThreadProcessId(handle, out var candidate);
                try {
                    using var browser = Process.GetProcessById((int)candidate);
                    if (!string.Equals(browser.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) continue;
                }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { continue; }
                game = handle;
                pid = candidate;
                Console.WriteLine($"Janela vinculada: {Path.GetFileName(exe)}");
                tray.Text = "Chess.com · Configurar Discord";
                presence.Load();
                timer.Start();
                Process.Start(Application.ExecutablePath, $"--watch {game}")?.Dispose();
                return;
            }
            await Task.Delay(250);
        }
        if (!closing) throw new TimeoutException("Não encontrei a janela do Chess.com. Confira sua conexão e o perfil do navegador.");
    }

    void ActivateGame()
    {
        if (game == 0) return;
        if (IsIconic(game)) ShowWindow(game, 9);
        SetForegroundWindow(game);
    }

    delegate bool WindowCallback(nint window, nint data);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int AssocQueryStringW(uint flags, uint kind, string association, string verb, StringBuilder output, ref uint length);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, nint data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int GetWindowTextW(nint window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int GetClassNameW(nint window, StringBuilder text, int capacity);
}
