namespace KdpPublish.UiHost;

/// <summary>
/// Runs the desk's work one piece at a time, as the WPF window's UI thread did: calls, page loads and the shelf
/// watch arrive on any thread here, and the desk's "is a run going?" checks and its book tables count on nothing
/// else running between two awaits. Awaited work lets the next piece in, so a run doesn't block a sign-off.
/// </summary>
public sealed class DeskThread
{
    private readonly TaskFactory factory = new(new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);

    public Task RunAsync(Func<Task> work) => factory.StartNew(work).Unwrap();

    public Task<T> RunAsync<T>(Func<Task<T>> work) => factory.StartNew(work).Unwrap();
}
