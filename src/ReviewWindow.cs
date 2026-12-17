using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ChessPresence;

internal sealed class ReviewWindow : Form
{
    const string Origin = "https://review.invalid/";
    readonly WebView2 view = new() { Dock = DockStyle.Fill, AllowExternalDrop = false };
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(25) };

    public static void OpenReview() => Process.Start(Application.ExecutablePath, "--review");

    public ReviewWindow(bool test,string? automatic=null)
    {
        Text = "Análise de partidas • Stockfish 19";
        Size = new Size(1220, 850);
        MinimumSize = new Size(880, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(22, 25, 29);
        if (test) { Opacity = 0; ShowInTaskbar = false; Environment.ExitCode = 1; }
        Controls.Add(view);
        FormClosed += (_, _) => http.Dispose();
        Shown += async (_, _) => {
            try {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(ChessWindow.Data, "Review"));
                await view.EnsureCoreWebView2Async(env);
                var core = view.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("review.invalid", Path.Combine(AppContext.BaseDirectory, "Review"), CoreWebView2HostResourceAccessKind.Deny);
                core.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith(Origin, StringComparison.Ordinal);
                core.NewWindowRequested += (_, e) => e.Handled = true;
                core.WebMessageReceived += async (_, e) => {
                    if (!e.Source.StartsWith(Origin, StringComparison.Ordinal)) return;
                    var msg = e.TryGetWebMessageAsString();
                    if (msg=="ready" && automatic!=null) {
                        core.PostWebMessageAsString(automatic);
                        automatic=null;
                        return;
                    }
                    if (test && msg.StartsWith("test:")) {
                        if (Environment.GetCommandLineArgs().Contains("--snapshot")) {
                            await Task.Delay(450);
                            await using var output=File.Create(Path.Combine(AppContext.BaseDirectory,"review-preview.png"));
                            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,output);
                        }
                        Console.WriteLine(msg);
                        Environment.ExitCode = msg == "test:ok" ? 0 : 1;
                        Close();
                        return;
                    }
                    if (!Regex.IsMatch(msg, @"^[a-zA-Z0-9_-]{1,50}/20\d\d/(0[1-9]|1[0-2])$")) return;
                    try {
                        using var response = await http.GetAsync("https://api.chess.com/pub/player/" + msg.Insert(msg.IndexOf('/'), "/games"));
                        var result = response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : "{}";
                        if (!IsDisposed) core.PostWebMessageAsString(result);
                    } catch (Exception) { if (!IsDisposed) core.PostWebMessageAsString("{}"); }
                };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ChessPresence/1.0");
                var archive = Environment.GetCommandLineArgs().Contains("--archive");
                core.Navigate(Origin + "index.html" + (test ? archive ? "?test-archive" : "?test" : ""));
                if (test) { await Task.Delay(60000); if (!IsDisposed) Close(); }
            } catch (Exception ex) {
                if (test) Console.WriteLine(ex);
                else if (!IsDisposed) MessageBox.Show(ex.Message);
                Close();
            }
        };
    }
}
