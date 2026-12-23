using System.Text.Json;
using System.Text.Json.Nodes;
using AutoWebNav;
using KdpPublish.Core;

namespace KdpPublish.UiHost;

/// <summary>
/// The KDP page of Electron's pane, driven over the app's DevTools port on 127.0.0.1 with AutoWebNav's
/// <see cref="CdpBrowserSurface"/>, as the WPF desk's WebView2KdpBrowser drove its WebView2.
/// <para>
/// One view is one page, attached to by the target id main reported and by nothing else. When that page closes
/// every call fails, so a run can never carry on in a page that replaced it.
/// </para>
/// <para>
/// Main answers the page's alerts, confirms and leave-page questions (<c>dialogs: "accept"</c>); nothing here does.
/// </para>
/// </summary>
public sealed class ElectronKdpView : IKdpBrowserView, IDisposable
{
    /// <summary>What AutoWebNav's page scripts post to when there is no WebView2 (frames.js).</summary>
    private const string RecorderBinding = "__awnHostPost";
    private static readonly TimeSpan PromiseTimeout = TimeSpan.FromMinutes(2);

    private readonly CdpConnection page;
    private readonly CdpBrowserSurface surface;

    private ElectronKdpView(CdpConnection page, CdpBrowserSurface surface)
    {
        this.page = page;
        this.surface = surface;
    }

    public string TargetId => page.TargetId;

    /// <summary>Completes when the page has closed or this was disposed.</summary>
    public Task Completion => Task.WhenAny(page.Completion, surface.Completion);

    public bool IsAttached => !page.Completion.IsCompleted && !surface.Completion.IsCompleted;

    /// <summary>Attaches to the page <paramref name="targetId"/>; throws when there is none by that id.
    /// The callbacks run on the connection's read loop, so they must not wait for the page.</summary>
    /// <param name="recorded">What AutoWebNav's recorder posted, as JSON.</param>
    /// <param name="navigated">The page's new address.</param>
    /// <param name="loaded">The page finished loading.</param>
    public static async Task<ElectronKdpView> AttachAsync(
        int port, string targetId, Action<string> recorded, Action<string> navigated, Action loaded, CancellationToken ct)
    {
        var page = await CdpConnection.ToTargetAsync(port, targetId, (method, args) =>
        {
            switch (method)
            {
                case "Runtime.bindingCalled" when (string?)args["name"] == RecorderBinding && (string?)args["payload"] is { } payload:
                    recorded(payload);
                    break;
                case "Page.frameNavigated" when args["frame"] is JsonObject frame && frame["parentId"] is null:
                    navigated((string?)frame["url"] + (string?)frame["urlFragment"]);
                    break;
                case "Page.loadEventFired":
                    loaded();
                    break;
            }
        }, ct);
        CdpBrowserSurface? surface = null;
        try
        {
            // The recorder needs AutoWebNav's toolkit, so this connection installs it and the surface doesn't.
            await page.SendAsync("Runtime.enable", null, ct);
            await page.SendAsync("Runtime.addBinding", new() { ["name"] = RecorderBinding }, ct);
            await page.AddDocumentScriptsAsync([ToolkitScripts.DocumentStartJs, SessionFlag, ToolkitScripts.RecorderJs], ct);
            surface = await CdpBrowserSurface.ConnectAsync(port, targetId, installToolkit: false, ct: ct);
            // The page is usually loaded already, so it gets the scripts now too, unless an earlier attachment left them.
            await page.SendAsync("Runtime.evaluate", new()
            {
                ["expression"] = $"if (!window.__automataFrames) {{\n{ToolkitScripts.DocumentStartJs}\n}}\n{SessionFlag}\n{ToolkitScripts.RecorderJs}",
            }, ct);
            return new ElectronKdpView(page, surface);
        }
        catch
        {
            surface?.Dispose();
            page.Dispose();
            throw;
        }
    }

    /// <summary>Has the page-side recorder capture without anyone pressing Record.</summary>
    private const string SessionFlag = "window.__awnSessionRecording = true;";

    public string CurrentUrl => surface.CurrentUrl;

    public async Task<bool> IsLoadedAsync(CancellationToken ct) =>
        await surface.EvalAsync("document.readyState", ct) == "complete";

    public async Task NavigateAsync(string url, TimeSpan timeout)
    {
        using var deadline = new CancellationTokenSource(timeout);
        try { await surface.NavigateAsync(url, deadline.Token); }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { /* a slow page goes on loading */ }
    }

    public async Task<string?> EvaluatePromiseAsync(string expression, CancellationToken ct)
    {
        var answer = await page.SendAsync("Runtime.evaluate",
            new() { ["expression"] = expression, ["awaitPromise"] = true, ["returnByValue"] = true }, ct, PromiseTimeout);
        return answer["exceptionDetails"] is null ? (string?)answer["result"]?["value"] : null;
    }

    public Task<string> EvalAsync(string script, CancellationToken ct) => surface.EvalAsync(script, ct);

    /// <summary>KDP's tools name file inputs by CSS selector; the surface takes an element expression.</summary>
    public Task InjectFileAsync(string filePath, string selector, CancellationToken ct) =>
        surface.InjectFileAsync(filePath, $"document.querySelector({JsonSerializer.Serialize(selector)})", ct);

    public Task ClickAtPointAsync(double x, double y, CancellationToken ct) => surface.ClickAtPointAsync(x, y, ct);

    public Task TypeTextAsync(string text, CancellationToken ct) => surface.TypeTextAsync(text, ct);

    /// <summary>Disconnects. The page is main's, and stays open.</summary>
    public void Dispose()
    {
        surface.Dispose();
        page.Dispose();
    }
}
