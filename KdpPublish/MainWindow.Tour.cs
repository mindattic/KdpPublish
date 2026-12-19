using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;

namespace KdpPublish;

/// <summary>
/// <c>--tour</c>: a demo the TourGroup can film. The panel shows invented sample books, the KDP
/// pane never loads Amazon (its own WebView2 profile, so the real login is never touched), no
/// account, store path or earnings appear, and every sign-off/publish/import/export is disabled.
/// </summary>
public partial class MainWindow
{
    private sealed record TourBook(string Code, string Title, string Universe, int Version, int? PublishedVersion,
        string Status, bool Ready, string? PublishedAt, string Description);

    private static readonly TourBook[] TourBooks =
    [
        new("LTH", "The Lighthouse at Hollow Tide", "sample", 4, 4, "Published", true, "2026-11-02T15:10:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nA keeper who never sleeps, a lamp that never goes out, and a tide that keeps bringing back the same ship."),
        new("BRV", "Brass Ravens of Velmor", "sample", 7, 5, "Published", true, "2026-10-21T18:40:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nClockwork birds carry the city's secrets, until one of them starts delivering the wrong ones."),
        new("QSE", "A Quiet Star Engine", "sample", 2, null, "Draft", true, null,
            "SAMPLE BOOK - fictional title for the demo.\n\nThe last engineer aboard a drifting ark learns the engine has been listening."),
        new("MOS", "Map of Small Storms", "demo", 1, null, "WorkInProgress", false, null,
            "SAMPLE BOOK - fictional title for the demo.\n\nA cartographer charts weather that only exists inside one old house."),
        new("GLD", "The Gilded Orchard", "demo", 3, 3, "Published", true, "2026-09-14T12:05:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nEvery apple in the orchard is worth a fortune, and every one is cursed."),
    ];

    private static readonly string[] TourCoverColors = ["#2b4c7e", "#7e2b4c", "#2b7e5a", "#6b5a2b", "#4c2b7e"];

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
                var rows = new JsonArray();
                foreach (var b in TourBooks)
                {
                    rows.Add(new JsonObject
                    {
                        ["code"] = b.Code,
                        ["title"] = b.Title,
                        ["universe"] = b.Universe,
                        ["version"] = b.Version,
                        ["localPublishMarker"] = b.PublishedVersion is int pv ? new JsonObject { ["version"] = pv, ["file"] = $"{b.Code}-v{pv}.epub" } : null,
                        ["publicationStatus"] = b.Status,
                        ["needsRepublish"] = b.PublishedVersion is int p && p < b.Version,
                        ["readyToPublish"] = b.Ready,
                        ["kdpPublishedAt"] = b.PublishedAt,
                        ["description"] = b.Description,
                        ["heldButLive"] = false,
                    });
                }
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, "window.ssPanel.onTour()");
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, $"window.ssPanel.onManifest({JsonSerializer.Serialize(rows.ToJsonString())})");
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2, $"window.ssPanel.onLog({JsonSerializer.Serialize($"[{DateTime.Now:HH:mm:ss}] Demo mode: {TourBooks.Length} sample books, not connected to KDP.")})");
                break;
            case "get-cover":
                var code = msg?["code"]?.GetValue<string>() ?? "";
                var index = Array.FindIndex(TourBooks, b => b.Code == code);
                var dataUri = index < 0 ? null : TourCoverDataUri(TourBooks[index], TourCoverColors[index % TourCoverColors.Length]);
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2,
                    $"window.ssPanel.onCoverImage({JsonSerializer.Serialize(code)}, {JsonSerializer.Serialize(dataUri)})");
                break;
            default:
                await TryExecuteScriptAsync(ControlPanel.CoreWebView2,
                    $"window.ssPanel.onLog({JsonSerializer.Serialize($"[{DateTime.Now:HH:mm:ss}] Demo mode: '{action}' is disabled.")})");
                break;
        }
    }

    private static string TourCoverDataUri(TourBook book, string color)
    {
        var title = WebUtility.HtmlEncode(book.Title);
        var svg = $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="400" height="600" viewBox="0 0 400 600">
            <rect width="400" height="600" fill="{color}"/>
            <rect x="20" y="20" width="360" height="560" fill="none" stroke="#ffffff55" stroke-width="2"/>
            <foreignObject x="40" y="160" width="320" height="240"><div xmlns="http://www.w3.org/1999/xhtml"
              style="color:#fff;font:bold 34px Georgia,serif;text-align:center">{title}</div></foreignObject>
            <text x="200" y="540" fill="#ffffffaa" font-family="Segoe UI,sans-serif" font-size="18" text-anchor="middle">SAMPLE COVER</text>
            </svg>
            """;
        return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }
}
