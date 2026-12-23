using KdpPublish.Contract;
using KdpPublish.Core;

namespace KdpPublish.UiHost;

/// <summary>The contract's methods (contract.ts in the Electron app), each the WPF panel's WebView2 message it
/// replaces, over the <see cref="PublishingDesk"/>. In a tour only the cover answers; the rest are disabled.</summary>
public sealed class AppMethods(PublishingDesk desk, DeskThread thread, KdpPane pane, DeskStatePublisher publisher, LaunchRunner launch, LaunchMode mode)
    : IKdpPublishMethods
{
    public Task<KdppublishRunStartResult> RunStartAsync(KdppublishRunStartParams parameters, CancellationToken cancellationToken)
    {
        if (TourDisabled("run")) return Task.FromResult(new KdppublishRunStartResult(false));
        return thread.RunAsync(() =>
        {
            var started = !desk.IsRunning && desk.Browser != null;
            // Fired and forgotten as the panel's run-pass was: it says in the log why it could not start.
            _ = desk.RunReconcilePassAsync(parameters.Codes is { Count: > 0 } codes ? codes.ToHashSet() : null);
            return Task.FromResult(new KdppublishRunStartResult(started));
        });
    }

    public async Task<KdppublishKdpOpenedResult> KdpOpenedAsync(KdppublishKdpOpenedParams parameters, CancellationToken cancellationToken)
    {
        await pane.OpenedAsync(parameters.TargetId, (int?)parameters.DebugPort);
        return new KdppublishKdpOpenedResult();
    }

    public async Task<KdppublishLaunchRunResult> LaunchRunAsync(KdppublishLaunchRunParams parameters, CancellationToken cancellationToken) =>
        new(await launch.RunAsync(parameters.Args));

    public async Task<KdppublishBooksMarkUnpublishedResult> BooksMarkUnpublishedAsync(KdppublishBooksMarkUnpublishedParams parameters, CancellationToken cancellationToken)
    {
        if (!TourDisabled("mark unpublished")) await thread.RunAsync(() => desk.MarkUnpublishedAsync(parameters.Codes.ToHashSet()));
        return new KdppublishBooksMarkUnpublishedResult();
    }

    public Task<KdppublishBooksSignOffResult> BooksSignOffAsync(KdppublishBooksSignOffParams parameters, CancellationToken cancellationToken) =>
        SetSignOffAsync(parameters.Codes, ready: true, "sign off", changed => new KdppublishBooksSignOffResult(changed));

    public Task<KdppublishBooksHoldResult> BooksHoldAsync(KdppublishBooksHoldParams parameters, CancellationToken cancellationToken) =>
        SetSignOffAsync(parameters.Codes, ready: false, "hold", changed => new KdppublishBooksHoldResult(changed));

    public async Task<KdppublishBooksCoverResult> BooksCoverAsync(KdppublishBooksCoverParams parameters, CancellationToken cancellationToken)
    {
        if (mode.Tour) return new KdppublishBooksCoverResult(TourBooks.CoverDataUri(parameters.Code));
        var bytes = await thread.RunAsync(() => desk.GetCoverAsync(parameters.Code));
        return new KdppublishBooksCoverResult(bytes == null ? null : "data:image/jpeg;base64," + Convert.ToBase64String(bytes));
    }

    public async Task<KdppublishStoreImportJsonResult> StoreImportJsonAsync(KdppublishStoreImportJsonParams parameters, CancellationToken cancellationToken)
    {
        if (TourDisabled("import JSON")) return new KdppublishStoreImportJsonResult("Demo mode: import is disabled.");
        return new KdppublishStoreImportJsonResult(await thread.RunAsync(() => desk.ImportJsonAsync(parameters.FromDir)));
    }

    public async Task<KdppublishStoreExportJsonResult> StoreExportJsonAsync(KdppublishStoreExportJsonParams parameters, CancellationToken cancellationToken)
    {
        if (TourDisabled("export JSON")) return new KdppublishStoreExportJsonResult("", "Demo mode: export is disabled.");
        var (folder, summary) = await thread.RunAsync(() => desk.ExportJsonAsync(parameters.ToDir));
        return new KdppublishStoreExportJsonResult(folder, summary);
    }

    private async Task<T> SetSignOffAsync<T>(IReadOnlyList<string> codes, bool ready, string action, Func<long, T> result)
    {
        if (TourDisabled(action)) return result(0);
        return result(await thread.RunAsync(() => desk.SetSignOffAsync(codes.ToHashSet(), ready)));
    }

    /// <summary>True in a tour, after saying in the log that <paramref name="action"/> is disabled.</summary>
    private bool TourDisabled(string action)
    {
        if (!mode.Tour) return false;
        publisher.Post($"Demo mode: '{action}' is disabled.");
        return true;
    }
}
