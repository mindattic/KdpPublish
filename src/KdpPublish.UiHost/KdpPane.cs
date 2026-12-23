using AutoWebNav;
using KdpPublish.Core;

namespace KdpPublish.UiHost;

/// <summary>
/// Hands the desk the KDP page main opened: attaches to it when main names it, gives it to the desk as
/// <see cref="PublishingDesk.Browser"/>, reads the bookshelf when the page lands on it, records the session and lists
/// the app for Live Observation (<c>awn-observe status kdp</c>). A tour gets none of it.
/// </summary>
public sealed class KdpPane(
    PublishingDesk desk, DeskThread thread, DeskStatePublisher publisher, KdpSessionRecording recording, LaunchMode mode,
    IHostApplicationLifetime lifetime, ILogger<KdpPane> log) : IDisposable
{
    private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim attaching = new(1, 1);
    private ElectronKdpView? view;
    private InstanceRegistry? registry;
    private string? lastProblem;
    private bool watching;

    /// <summary>Main opened the KDP page, or opened another when it closed, or this backend is a new one. Attaches to
    /// <paramref name="targetId"/> only; throws, and says so in the panel log, when it can't.</summary>
    public async Task OpenedAsync(string targetId, int? port)
    {
        if (mode.Tour) throw new InvalidOperationException("Demo mode: no page is driven.");
        await attaching.WaitAsync();
        try
        {
            if (view is { IsAttached: true } current && current.TargetId == targetId) return;
            await DetachAsync();
            var attached = await AttachAsync(targetId, port);
            view = attached;
            lastProblem = null;
            Observe(port!.Value);
            await thread.RunAsync(() =>
            {
                desk.Browser = attached;
                // The diagnostic modes drive the page themselves.
                if (!watching && !mode.IsDiagnostic) _ = desk.StartShelfWatchAsync(lifetime.ApplicationStopping);
                watching = true;
                return Task.CompletedTask;
            });
            recording.Navigated(attached.CurrentUrl);
            _ = WatchAsync(attached);
        }
        catch (Exception ex)
        {
            // Main tries again; the panel says each reason once.
            if (ex.Message != lastProblem) await thread.RunAsync(() => { desk.Post($"⚠ {ex.Message}"); return Task.CompletedTask; });
            lastProblem = ex.Message;
            throw;
        }
        finally
        {
            attaching.Release();
        }
    }

    private async Task<ElectronKdpView> AttachAsync(string targetId, int? port)
    {
        if (string.IsNullOrEmpty(targetId)) throw new InvalidOperationException("The KDP page can't be driven: Electron didn't say which page it is.");
        if (port is not { } number) throw new InvalidOperationException("The KDP page can't be driven: Electron has no DevTools port open.");
        using var deadline = new CancellationTokenSource(AttachTimeout);
        try
        {
            var attached = await ElectronKdpView.AttachAsync(number, targetId, recording.Posted, OnNavigated, OnLoaded, deadline.Token);
            log.LogInformation("Attached to the KDP page on 127.0.0.1:{Port}", number);
            return attached;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"The KDP page can't be driven over DevTools port 127.0.0.1:{number} ({ex.Message})", ex);
        }
    }

    /// <summary>Takes a page that was already loaded, and lets the desk go of it when it closes.</summary>
    private async Task WatchAsync(ElectronKdpView attached)
    {
        try
        {
            if (await attached.IsLoadedAsync(CancellationToken.None)) OnLoaded();
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException)
        {
            log.LogDebug(ex, "The KDP page didn't say whether it has loaded");
        }
        await attached.Completion;
        await attaching.WaitAsync();
        try
        {
            if (!ReferenceEquals(view, attached)) return;
            await DetachAsync();
        }
        finally
        {
            attaching.Release();
        }
        if (!lifetime.ApplicationStopping.IsCancellationRequested) publisher.Post("⚠ The KDP page closed.");
    }

    private void OnNavigated(string url)
    {
        recording.Navigated(url);
        _ = thread.RunAsync(() => { publisher.PublishKdp(); return Task.CompletedTask; });
    }

    /// <summary>Every idle visit to the bookshelf reads each ebook's real status off it; never during a run.</summary>
    private void OnLoaded() => _ = thread.RunAsync(async () =>
    {
        publisher.PublishKdp();
        if (mode.IsDiagnostic || desk.Browser is not { } pane) return;
        if (Uri.TryCreate(pane.CurrentUrl, UriKind.Absolute, out var url) && url.Host == "kdp.amazon.com"
            && url.AbsolutePath.Contains("/bookshelf", StringComparison.OrdinalIgnoreCase))
            await desk.ReadVisitedShelfAsync();
    });

    /// <summary>Both panes are pages on the one port: awn-observe takes the app's own as <c>panel</c>, the web page as <c>board</c>.</summary>
    private void Observe(int port)
    {
        registry ??= new InstanceRegistry("KdpPublish");
        registry.Register("panel", port);
        registry.Register("board", port);
    }

    private async Task DetachAsync()
    {
        if (view is not { } old) return;
        view = null;
        await thread.RunAsync(() => { desk.Browser = null; return Task.CompletedTask; });
        registry?.Unregister("board");
        old.Dispose();
    }

    /// <summary>Disconnects, leaves the registry, and writes the recording's last steps. The page is main's to close.</summary>
    public void Dispose()
    {
        view?.Dispose();
        registry?.Dispose();
        recording.Dispose();
    }
}
