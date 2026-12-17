using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ChessPresence;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] is "--watch" or "--watch-recent" && nint.TryParse(args[1], out var handle))
        {
            using var unique = new Mutex(true, @"Local\ChessPresence.Watch." + handle, out var firstWatch);
            if (firstWatch && GameWatch.Supported(handle)) Application.Run(new GameWatch(handle,args[0]=="--watch-recent"));
            return;
        }
        if (args.Contains("--review") || args.Contains("--review-test"))
        {
            var automatic = args.Contains("--auto") && Console.IsInputRedirected ? Console.ReadLine() : null;
            Application.Run(new ReviewWindow(args.Contains("--review-test"),automatic));
            return;
        }
        var smoke = args.Contains("--smoke");
        if (smoke || args.Contains("--embedded"))
        {
            Application.Run(new ChessWindow(smoke));
            return;
        }
        using var gate = new Mutex(true, @"Local\ChessPresence.Browser", out var first);
        if (!first)
        {
            using var signal = EventWaitHandle.OpenExisting(@"Local\ChessPresence.Show");
            signal.Set();
            return;
        }
        using var launcher = new BrowserSession();
        Application.Run(launcher);
    }
}

internal sealed class ChessWindow : Form
{
    const string Home = "https://www.chess.com/play/online";
    readonly WebView2 view = new() { Dock = DockStyle.Fill, AllowExternalDrop = false };
    readonly ToolStripButton status = new("Configurar Discord");
    readonly ToolStripLabel notice = new("Carregando…");
    readonly ToolStripButton back = new("← Voltar") { Enabled = false };
    readonly bool smoke;
    readonly Presence presence;
    internal static readonly string Data = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChessPresence");

    public ChessWindow(bool test)
    {
        smoke = test;
        Text = "Chess.com";
        BackColor = Color.FromArgb(38, 37, 34);
        MinimumSize = new Size(800, 560);
        Size = new Size(1250, 850);
        StartPosition = FormStartPosition.CenterScreen;
        if (test) { Opacity = 0; ShowInTaskbar = false; }
        else WindowState = FormWindowState.Maximized;
        presence = new Presence(this, status);
        var bar = new ToolStrip {
            GripStyle = ToolStripGripStyle.Hidden, BackColor = BackColor,
            ForeColor = Color.WhiteSmoke, Padding = new Padding(8, 5, 8, 5),
            Renderer = new DarkRenderer(), Font = new Font("Segoe UI", 10)
        };
        back.Click += (_, _) => view.GoBack();
        status.Alignment = ToolStripItemAlignment.Right;
        status.ForeColor = Color.FromArgb(164, 211, 100);
        status.Click += (_, _) => presence.Configure();
        bar.Items.AddRange(new ToolStripItem[] {
            back, new ToolStripButton("Jogar", null, (_, _) => view.CoreWebView2?.Navigate(Home)),
            new ToolStripButton("Recarregar", null, (_, _) => view.CoreWebView2?.Reload()),
            new ToolStripButton("Analisar partidas", null, (_, _) => ReviewWindow.OpenReview()), notice, status
        });
        Controls.Add(view);
        Controls.Add(bar);
        Shown += async (_, _) => await StartBrowser();
        FormClosed += (_, _) => presence.Dispose();
    }

    sealed class DarkRenderer : ToolStripSystemRenderer
    {
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected)
                e.Graphics.FillRectangle(Brushes.DimGray, 0, 0, e.Item.Width, e.Item.Height);
        }
    }

    internal static bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        (uri.IdnHost == "www.chess.com" || uri.IdnHost == "chess.com");

    async Task StartBrowser()
    {
        try
        {
            var profile = Path.Combine(Data, smoke ? "TestProfile" : "Browser");
            var env = await CoreWebView2Environment.CreateAsync(null, profile);
            if (IsDisposed) return;
            await view.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var core = view.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsWebMessageEnabled = false;
            core.NavigationStarting += (_, e) => {
                e.Cancel = !Allowed(e.Uri);
                notice.Text = e.Cancel ? "Link externo bloqueado" : "Carregando…";
            };
            core.NewWindowRequested += (_, e) => {
                e.Handled = true;
                if (Allowed(e.Uri)) core.Navigate(e.Uri);
                else notice.Text = "Link externo bloqueado";
            };
            core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.HistoryChanged += (_, _) => back.Enabled = core.CanGoBack;
            core.SourceChanged += (_, _) => {
                if (!smoke && Allowed(core.Source)) presence.Update(new Uri(core.Source).AbsolutePath);
            };
            core.NavigationCompleted += async (_, e) => {
                if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                notice.Text = e.IsSuccess ? "" : "Falha ao carregar. Clique em Jogar.";
                if (!smoke) return;
                await Task.Delay(6000);
                if (IsDisposed) return;
                Console.WriteLine($"{e.HttpStatusCode} {core.DocumentTitle} {core.Source}");
                Console.WriteLine(await core.ExecuteScriptAsync("document.body.innerText.slice(0,180)"));
                Close();
            };
            if (!smoke) presence.Load();
            core.Navigate(Home);
        }
        catch (Exception ex) when (!IsDisposed)
        {
            if (smoke) Console.WriteLine(ex);
            else MessageBox.Show(this, ex.Message, "Erro ao iniciar o Chess.com");
            Close();
        }
    }
}
