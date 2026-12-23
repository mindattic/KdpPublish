using System.Text.Json;
using System.Text.Json.Nodes;
using AutoWebNav;
using MindAttic.Export.Artifacts;

namespace KdpPublish.UiHost;

/// <summary>
/// The session recording the WPF desk kept with AutoWebNav's SessionRecording: every click, typed value, selection,
/// upload and navigation on the KDP page, by the person or by a run, in one
/// <c>KdpPublish-session-&lt;stamp&gt;.autowebnav-recording.json</c> in Downloads, rewritten every 30 seconds while
/// there is something new and once more at the end.
/// <para>
/// It isn't that class because that one needs the WebView2 package and picks its page by address, not target id, and
/// because this one keeps less (<see cref="Redact"/>). Cookies were never recorded and aren't here.
/// </para>
/// </summary>
public sealed class KdpSessionRecording : IDisposable
{
    private const string KdpHost = "kdp.amazon.com";
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(30);
    private static readonly ArtifactOptions FlushOptions = new() { Existing = ExistingArtifact.Overwrite, SanitizeName = false };

    private readonly List<RecorderEvent> events = [];
    private readonly object gate = new();
    private readonly object writing = new();
    private readonly DateTimeOffset startedAt = DateTimeOffset.Now;
    private readonly ILogger<KdpSessionRecording> log;
    private readonly Timer timer;
    private string pageUrl = "";
    private int writtenCount;
    private bool disposed;

    /// <param name="directory">Where the file goes; the account's Downloads folder when null.</param>
    public KdpSessionRecording(ILogger<KdpSessionRecording> log, string? directory = null)
    {
        this.log = log;
        OutputPath = Path.Combine(directory ?? KnownFolders.Downloads,
            ArtifactNames.Timestamped("KdpPublish-session", startedAt.DateTime, RecordingExport.FileExtension));
        timer = new Timer(_ => Flush(), null, FlushInterval, FlushInterval);
    }

    public string OutputPath { get; }

    /// <summary>The page went to <paramref name="url"/>.</summary>
    public void Navigated(string url)
    {
        lock (gate) pageUrl = url;
        Add(new RecorderEvent { Kind = "navigate", Url = url, Ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
    }

    /// <summary>Something AutoWebNav's recorder posted from the page.</summary>
    public void Posted(string json)
    {
        if (Parse(json) is { } posted) Add(posted);
    }

    private void Add(RecorderEvent captured)
    {
        lock (gate)
        {
            if (!disposed && Redact(captured, pageUrl) is { } kept) events.Add(kept);
        }
    }

    /// <summary>
    /// What may be written of <paramref name="captured"/>, or null for nothing. The WPF desk masked password fields and
    /// kept everything else, a one-time code, an account number and a sign-in address with its tokens included. Here:
    /// <list type="bullet">
    /// <item>Off kdp.amazon.com (Amazon's sign-in pages) only which site the page went to.</item>
    /// <item>On KDP, addresses without their query and fragment.</item>
    /// <item>Typed and picked values only on the bookshelf and a book's own pages, never in a password field.</item>
    /// </list>
    /// </summary>
    internal static RecorderEvent? Redact(RecorderEvent captured, string pageUrl)
    {
        // An editor's own frame has no address, so the page it is in decides.
        var address = captured.Url is { } own && !own.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ? own : pageUrl;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var url)) return null;
        var onKdp = url.Scheme == Uri.UriSchemeHttps && url.Host.Equals(KdpHost, StringComparison.OrdinalIgnoreCase);
        if (!onKdp)
        {
            if (captured.Kind != "navigate" || url.Scheme is not ("http" or "https")) return null;
            captured.Url = url.GetLeftPart(UriPartial.Authority) + "/";
            return captured;
        }

        captured.Url = url.GetLeftPart(UriPartial.Path);
        var bookPage = url.AbsolutePath.Contains("/bookshelf", StringComparison.OrdinalIgnoreCase)
            || url.AbsolutePath.Contains("/title-setup/", StringComparison.OrdinalIgnoreCase);
        var hasValue = captured.Kind is "input" or "change" || captured.TargetKind is "option" or "select" or "text";
        if (hasValue && (captured.Masked || !bookPage))
        {
            captured.Masked = true;
            captured.Value = captured.Kind == "key" ? captured.Value : null;
            captured.SelectedText = null;
            // An editable element's text is what was typed into it.
            if (captured.Fingerprint is { } target) target.VisibleText = null;
        }
        return captured;
    }

    /// <summary>The recorder's own message, or null for anything else a page posts.</summary>
    private static RecorderEvent? Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject message) return null;
            if (message["source"] is not JsonValue source || !source.TryGetValue<string>(out var name) || name != "automata-recorder") return null;
            var posted = message.Deserialize<RecorderEvent>(WebNavJson.Options);
            return posted?.Kind is "click" or "input" or "change" or "key" ? posted : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Flush()
    {
        lock (writing)
        {
            RecorderEvent[] snapshot;
            lock (gate)
            {
                if (events.Count == writtenCount) return;
                snapshot = [.. events];
            }
            try
            {
                var steps = RecordingBuilder.Build(snapshot);
                if (steps.Count > 0)
                    ArtifactWriter.WriteTextAsync(Path.GetDirectoryName(OutputPath)!, Path.GetFileName(OutputPath),
                        RecordingExport.Export(steps, startedAt), FlushOptions).GetAwaiter().GetResult();
                writtenCount = snapshot.Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogWarning(ex, "The session recording wasn't written; it is tried again");
            }
        }
    }

    /// <summary>The final write.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        timer.Dispose();
        Flush();
    }
}
