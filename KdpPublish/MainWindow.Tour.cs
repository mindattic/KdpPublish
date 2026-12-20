using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using KdpPublish.Core;
using Microsoft.Web.WebView2.Core;

namespace KdpPublish;

/// <summary>
/// <c>--tour</c>: a demo the TourGroup can film. The panel shows invented sample books, the KDP
/// pane never loads Amazon (its own WebView2 profile, so the real login is never touched), no
/// account, store path or earnings appear, and every sign-off/publish/import/export is disabled.
/// </summary>
public partial class MainWindow
{
    private async Task InitializeKdpBrowserTourAsync()
    {
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MindAttic", "KdpPublish", "TourWebView2");
        Directory.CreateDirectory(userDataFolder);

        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
        await KdpBrowser.EnsureCoreWebView2Async(env);
        KdpBrowser.CoreWebView2.NewWindowRequested += (_, args) => args.Handled = true;
        KdpBrowser.CoreWebView2.NavigationStarting += (_, args) =>
        {
            if (!args.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) &&
                !args.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) args.Cancel = true;
        };
        KdpBrowser.CoreWebView2.NavigateToString("""
            <html><body style="margin:0;height:100vh;display:flex;align-items:center;justify-content:center;
                background:#1b1d22;color:#c9ccd3;font-family:Segoe UI,sans-serif;text-align:center">
            <div><div style="font-size:28px;margin-bottom:12px">Demo mode</div>
            <div style="font-size:16px;opacity:.8">Sample books only. Not connected to Amazon KDP;<br>
            publishing, sign-off, import and export are disabled.</div></div></body></html>
            """);
    }

    private async Task OnTourMessageAsync(string? action, JsonNode? msg)
    {
        switch (action)
        {
            case "ready":
                var rows = TourBooks.Rows();
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, "window.ssPanel.onTour()");
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, $"window.ssPanel.onManifest({JsonSerializer.Serialize(rows.ToJsonString())})");
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, $"window.ssPanel.onLog({JsonSerializer.Serialize($"[{DateTime.Now:HH:mm:ss}] Demo mode: {TourBooks.Count} sample books, not connected to KDP.")})");
                break;
            case "get-cover":
                var code = msg?["code"]?.GetValue<string>() ?? "";
                var dataUri = TourBooks.CoverDataUri(code);
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2,
                    $"window.ssPanel.onCoverImage({JsonSerializer.Serialize(code)}, {JsonSerializer.Serialize(dataUri)})");
                break;
            default:
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2,
                    $"window.ssPanel.onLog({JsonSerializer.Serialize($"[{DateTime.Now:HH:mm:ss}] Demo mode: '{action}' is disabled.")})");
                break;
        }
    }
}
