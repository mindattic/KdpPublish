namespace KdpPublish.Core;

/// <summary>
/// What the desk was started to do, from its command line. One parser for every front end:
/// <list type="bullet">
/// <item><c>--tour</c>: sample books only, never connects to KDP.</item>
/// <item><c>--crawl-categories &lt;NodeCode&gt; [maxDepth] &lt;level0&gt; [level1] [...]</c>: a one-off,
///   read-only documentation pass (see CategoryTreeCrawler) that walks every Subcategory branch and
///   Placement leaf under the given starting path on KDP's live Categories modal, using the given
///   (already-published) book's Details page purely as a place to open that modal. Never saves
///   anything on KDP. Saves the result to the KDP store and exports it to
///   tools/kdp/category-tree-&lt;slug&gt;.json.</item>
/// <item><c>--probe-categories &lt;NodeCode&gt;</c>: opens that modal once and dumps what it finds.</item>
/// <item><c>--diagnose &lt;CODE&gt; [details|content|pricing]</c>: a one-off, read-only DOM snapshot of
///   a book's KDP page, for a tool that silently stops advancing (e.g. Save and Continue stuck on
///   the Content step), against the real live DOM instead of guessing from the operator log.</item>
/// <item><c>--scan-bookshelf</c>: reads the REAL per-book status KDP's own bookshelf page displays
///   for every row. Our local PublicationStatus is bookkeeping and can drift from reality for a
///   book published by some other path — confirmed live 2026-10-04: VATD showed "Unpublished"
///   locally while the real KDP dashboard showed it Live.</item>
/// <item>Otherwise a comma-separated NodeCode list as the first argument auto-starts the same
///   reconcile pass the panel's "Run Sequential Pass" button triggers, scoped to just those codes,
///   once the manifest loads (e.g. <c>KdpPublish.exe MXG,NXR</c>).</item>
/// </list>
/// The diagnostic modes write to tools/kdp and stdout; see <see cref="DeskDiagnostics"/>.
/// </summary>
public sealed record LaunchMode
{
    public bool Tour { get; init; }
    public string[]? AutoRunCodes { get; init; }
    public (string NodeCode, int? MaxDepth, string[] StartPath)? CrawlCategories { get; init; }
    public string? ProbeCategoriesNodeCode { get; init; }
    public (string NodeCode, string Step)? Diagnose { get; init; }
    public bool ScanBookshelf { get; init; }

    /// <summary>A one-off diagnostic run: the desk's shelf watch stays off and the pane is left to it.</summary>
    public bool IsDiagnostic => CrawlCategories != null || ProbeCategoriesNodeCode != null || Diagnose != null || ScanBookshelf;

    public static LaunchMode Parse(IReadOnlyList<string> args)
    {
        if (args.Contains("--tour")) return new LaunchMode { Tour = true };

        if (args.Count > 1 && args[0] == "--crawl-categories")
        {
            var rest = args.Skip(2).ToArray();
            int? maxDepth = null;
            if (rest.Length > 0 && int.TryParse(rest[0], out var d)) { maxDepth = d; rest = rest.Skip(1).ToArray(); }
            return new LaunchMode { CrawlCategories = (args[1], maxDepth, rest) };
        }
        if (args.Count > 1 && args[0] == "--probe-categories")
            return new LaunchMode { ProbeCategoriesNodeCode = args[1] };
        if (args.Count > 1 && args[0] == "--diagnose")
            return new LaunchMode { Diagnose = (args[1], args.Count > 2 ? args[2] : "content") };
        if (args.Count > 0 && args[0] == "--scan-bookshelf")
            return new LaunchMode { ScanBookshelf = true };

        var codes = args.Count > 0 ? args[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        return new LaunchMode { AutoRunCodes = codes is { Length: > 0 } ? codes : null };
    }
}
