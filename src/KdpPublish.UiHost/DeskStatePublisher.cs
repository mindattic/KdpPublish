using System.Text.Json;
using System.Text.Json.Nodes;
using KdpPublish.Contract;
using KdpPublish.Core;
using MindAttic.Components.Electron.Host;

namespace KdpPublish.UiHost;

/// <summary>
/// Publishes the desk's state paths (the WPF panel's window.ssPanel calls) from its
/// <see cref="PublishingDesk.Changed"/> and <see cref="PublishingDesk.Log"/> events, and loads the
/// store and manifest at start as the panel's "ready" message did. A tour publishes the sample
/// books instead and never opens the KDP store.
/// </summary>
public sealed class DeskStatePublisher(IElectronState state, PublishingDesk desk, DeskThread thread, LaunchMode mode, ILogger<DeskStatePublisher> logger)
    : IHostedService
{
    public const string NotConnected = "KDP pane not connected.";
    public const string TourNotConnected = "Demo mode: sample books only, not connected to Amazon KDP.";

    private readonly List<string> lines = new();
    private readonly TaskCompletionSource<bool> loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the first load of the book list is over: whether it worked. Never in a tour.</summary>
    public Task<bool> Loaded => loaded.Task;

    /// <summary>Why the KDP pane's address bar is locked right now (the WPF NavigationGuard); never null
    /// until the pane is connected.</summary>
    private string? KdpBlockedReason() =>
        mode.Tour ? TourNotConnected
        : desk.IsRunning ? "Navigation is locked while a reconciliation run is in progress."
        : desk.ShelfScanBusy ? "Navigation is locked while the bookshelf is being scanned."
        : desk.Browser == null ? NotConnected
        : null;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        desk.Log += AppendLog;
        desk.Changed += OnChanged;

        state.Set(KdpPublishStatePaths.Log, new KdppublishLogState([]));
        state.Set(KdpPublishStatePaths.Run, new KdppublishRunState(false));
        state.Set(KdpPublishStatePaths.Shelf, new KdppublishShelfState(""));
        PublishKdp();

        if (mode.Tour)
        {
            PublishManifest(TourBooks.Rows());
            state.Set(KdpPublishStatePaths.Limit, new KdppublishLimitState(null));
            AppendLog($"Demo mode: {TourBooks.Count} sample books, not connected to KDP.");
        }
        else
        {
            state.Set(KdpPublishStatePaths.Manifest, new KdppublishManifestState([]));
            state.Set(KdpPublishStatePaths.Limit, new KdppublishLimitState(desk.CreationLimit.Banner()));
            _ = thread.RunAsync(LoadAsync);
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        desk.Log -= AppendLog;
        desk.Changed -= OnChanged;
        return Task.CompletedTask;
    }

    /// <summary>A line of the host's own for the panel log, through the desk so a run's log mirrors it.</summary>
    public void Post(string line)
    {
        if (mode.Tour) AppendLog(line);
        else desk.Post(line);
    }

    private async Task LoadAsync()
    {
        try
        {
            await desk.EnsureStoreAsync();
            await desk.RefreshManifestAsync();
            loaded.TrySetResult(true);
        }
        catch (Exception ex)
        {
            desk.Post($"⚠ Loading the manifest failed: {ex.Message}");
            loaded.TrySetResult(false);
        }
        if (mode.Problem is { } problem) desk.Post(problem);
    }

    private void OnChanged(string slice)
    {
        switch (slice)
        {
            case PublishingDesk.ManifestSlice:
                PublishManifest(desk.ManifestRows);
                break;
            case PublishingDesk.LimitSlice:
                state.Set(KdpPublishStatePaths.Limit, new KdppublishLimitState(desk.CreationLimit.Banner()));
                break;
            case PublishingDesk.RunStateSlice:
                state.Set(KdpPublishStatePaths.Run, new KdppublishRunState(desk.IsRunning));
                PublishKdp();
                break;
            case PublishingDesk.NavigationSlice:
                PublishKdp();
                break;
            case PublishingDesk.ShelfCheckedSlice:
                state.Set(KdpPublishStatePaths.Shelf, new KdppublishShelfState(desk.ShelfCheckedText ?? ""));
                break;
        }
    }

    /// <summary>The page's address and whether the address bar may move it.</summary>
    public void PublishKdp() =>
        state.Set(KdpPublishStatePaths.Kdp, new KdppublishKdpState(desk.Browser?.CurrentUrl ?? "", KdpBlockedReason()));

    private void PublishManifest(JsonArray rows)
    {
        try
        {
            var entries = rows.Deserialize<List<KdppublishManifestStateEntriesItem>>(PublishingDesk.JsonOpts) ?? [];
            state.Set(KdpPublishStatePaths.Manifest, new KdppublishManifestState(entries));
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "The manifest rows did not match the contract.");
        }
    }

    private void AppendLog(string line)
    {
        var stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
        Console.WriteLine(stamped);
        lock (lines)
        {
            lines.Add(stamped);
            state.Set(KdpPublishStatePaths.Log, new KdppublishLogState(lines.ToArray()));
        }
    }
}
