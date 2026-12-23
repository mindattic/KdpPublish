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
///   once the manifest loads (e.g. <c>KdpPublish.exe MXG,NXR</c>). The only mode that can publish.</item>
/// <item>Anything else, such as a misspelled switch or one missing its book, starts no mode:
///   <see cref="Problem"/> says why, and the desk opens as with no arguments.</item>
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
    /// <summary>Why the command line starts no mode, for the panel log; null when it is fine.</summary>
    public string? Problem { get; init; }

    /// <summary>A one-off diagnostic run: the desk's shelf watch stays off and the pane is left to it.</summary>
    public bool IsDiagnostic => CrawlCategories != null || ProbeCategoriesNodeCode != null || Diagnose != null || ScanBookshelf;

    public static LaunchMode Parse(IReadOnlyList<string> args)
    {
        if (args.Contains("--tour")) return new LaunchMode { Tour = true };

        // Only a plain code list may start the pass, so a switch anywhere else, whole or misspelled, starts nothing.
        if (args.Skip(1).FirstOrDefault(LooksLikeSwitch) is { } stray)
            return Refuse($"'{stray}' can't follow '{args[0]}'");

        if (args.Count > 2 && args[0] == "--crawl-categories")
        {
            var rest = args.Skip(2).ToArray();
            int? maxDepth = null;
            if (rest.Length > 0 && int.TryParse(rest[0], out var d)) { maxDepth = d; rest = rest.Skip(1).ToArray(); }
            if (rest.Length == 0) return Refuse("'--crawl-categories' needs a category to start from");
            return new LaunchMode { CrawlCategories = (args[1], maxDepth, rest) };
        }
        if (args.Count > 1 && args[0] == "--probe-categories")
            return new LaunchMode { ProbeCategoriesNodeCode = args[1] };
        if (args.Count > 1 && args[0] == "--diagnose")
            return new LaunchMode { Diagnose = (args[1], args.Count > 2 ? args[2] : "content") };
        if (args.Count > 0 && args[0] == "--scan-bookshelf")
            return new LaunchMode { ScanBookshelf = true };

        var codes = args.Count > 0 ? args[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        if (codes?.FirstOrDefault(code => !char.IsLetterOrDigit(code[0])) is { } notACode)
            return Refuse(args[0] is "--crawl-categories" or "--probe-categories" or "--diagnose"
                ? $"'{args[0]}' needs {(args[0] == "--crawl-categories" ? "a book code and a category to start from" : "a book code")}"
                : $"'{notACode}' is neither a known switch nor a book code");
        return new LaunchMode { AutoRunCodes = codes is { Length: > 0 } ? codes : null };
    }

    /// <summary>Dashes a word processor or web page may have put in place of <c>--</c> count too.</summary>
    private static bool LooksLikeSwitch(string arg) => arg.Length > 0 && arg[0] is ('-' or '\u2013' or '\u2014' or '/');

    private static LaunchMode Refuse(string why) => new() { Problem = $"⚠ Nothing was started from the command line: {why}." };
}
