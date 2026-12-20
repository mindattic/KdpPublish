using Prose.Core.Services.Operator;

namespace KdpPublish.Core;

/// <summary>
/// The KDP pane a front end hosts (the WPF desk's WebView2, the Electron UiHost's browser view):
/// the operator's <see cref="IKdpBrowser"/> plus what the desk itself needs to drive it.
/// </summary>
public interface IKdpBrowserView : IKdpBrowser
{
    /// <summary>Loads <paramref name="url"/> in the pane; completes when the navigation finishes or
    /// <paramref name="timeout"/> passes, whichever is first.</summary>
    Task NavigateAsync(string url, TimeSpan timeout);

    /// <summary>Evaluates <paramref name="expression"/> without navigating, awaiting it when it is a
    /// promise, and returns its string value; null when the expression threw (signed out, offline).</summary>
    Task<string?> EvaluatePromiseAsync(string expression, CancellationToken ct);
}
