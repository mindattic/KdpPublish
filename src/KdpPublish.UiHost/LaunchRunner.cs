using KdpPublish.Core;

namespace KdpPublish.UiHost;

/// <summary>
/// Starts the command line's <see cref="LaunchMode"/> when Main asks, which it does once per launch, after the KDP page
/// was attached. Never by itself: a restarted UiHost has the same arguments, and an auto-run started twice could publish
/// twice. Main may also have found a UiHost an earlier launch left running, so it sends the arguments it was given, and
/// others than this UiHost's own start nothing.
/// </summary>
public sealed class LaunchRunner(
    IReadOnlyList<string> args, LaunchMode mode, PublishingDesk desk, DeskThread thread, DeskStatePublisher publisher,
    Func<IKdpBrowserView, DeskDiagnostics> diagnostics)
{
    private int asked;

    /// <summary>Runs a diagnostic mode to its end, or starts the pass on the launch's books and returns. True when the
    /// app should close: a diagnostic wrote its file and nothing else is going.</summary>
    public async Task<bool> RunAsync(IReadOnlyList<string> launchArgs)
    {
        if (mode.Tour || launchArgs.Count == 0) return false;
        if (!launchArgs.SequenceEqual(args) || Interlocked.Exchange(ref asked, 1) != 0)
        {
            publisher.Post($"⚠ '{string.Join(' ', launchArgs)}' was not started: the desk was still running from an earlier launch. " +
                "Close KdpPublish and start it again.");
            return false;
        }
        if (mode.IsDiagnostic) return await thread.RunAsync(DiagnoseAsync);
        if (mode.AutoRunCodes is { } codes) _ = AutoRunAsync(codes);
        return false;
    }

    private async Task<bool> DiagnoseAsync()
    {
        try
        {
            if (desk.Browser is not { } browser) throw new InvalidOperationException("the KDP page isn't connected");
            desk.Post($"Requested via command line: {string.Join(' ', args)}");
            if (!await diagnostics(browser).RunAsync(mode))
                throw new InvalidOperationException("the KDP store has no titleId for that book");
        }
        catch (Exception ex)
        {
            desk.Post($"⚠ {args[0]} stopped: {ex.Message}.");
            return false;
        }
        desk.Post($"{args[0]} is done.");
        // Closing would cut off a pass started by hand meanwhile.
        return !desk.IsRunning;
    }

    private async Task AutoRunAsync(string[] codes)
    {
        var loaded = await publisher.Loaded;
        await thread.RunAsync(() =>
        {
            if (loaded)
            {
                desk.Post($"Auto-run requested via command line: {string.Join(", ", codes)}");
                _ = desk.RunReconcilePassAsync(codes.ToHashSet());
            }
            else desk.Post($"⚠ The auto-run of {string.Join(", ", codes)} was not started: the book list didn't load.");
            return Task.CompletedTask;
        });
    }
}
