using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Prose.Core.Kdp;
using Prose.Core.Services;
using Prose.Core.Services.Operator;

namespace KdpPublish.Core;

/// <summary>
/// The publishing desk without its window: the manifest the panel's table shows (with what KDP's
/// own bookshelf and this session's pass say about each book), sign-off, covers, JSON
/// import/export, the reconcile pass and the shelf watch. A front end (the WPF desk, the Electron
/// UiHost) hands it the KDP pane as <see cref="Browser"/>, listens to <see cref="Changed"/> and
/// <see cref="Log"/>, and shows them.
/// </summary>
public sealed partial class PublishingDesk(IServiceProvider services, Func<Task> storeReady)
{
    public static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Slice names raised by <see cref="Changed"/>.</summary>
    public const string ManifestSlice = "manifest";
    public const string LimitSlice = "limit";
    public const string RunStateSlice = "run-state";
    public const string ShelfCheckedSlice = "shelf-checked";
    public const string NavigationSlice = "navigation";

    /// <summary>A slice of the desk's state changed: <see cref="ManifestSlice"/>, <see cref="LimitSlice"/>,
    /// <see cref="RunStateSlice"/> (<see cref="IsRunning"/>), <see cref="ShelfCheckedSlice"/>
    /// (<see cref="ShelfCheckedText"/>) or <see cref="NavigationSlice"/> (<see cref="Browser"/> or
    /// <see cref="ShelfScanBusy"/>: whether the pane may be navigated by hand).</summary>
    public event Action<string>? Changed;

    /// <summary>A line for the panel log (unstamped).</summary>
    public event Action<string>? Log;

    private List<KdpManifestEntry> manifest = new();
    private Dictionary<string, ShelfRow> shelfByTitleId = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, ShelfRow> shelfByAsin = new(StringComparer.OrdinalIgnoreCase);
    private ILookup<string, ShelfRow> shelfByTitle = Array.Empty<ShelfRow>().ToLookup(r => r.Title);
    private string? lastShelfSignature;

    public IReadOnlyList<KdpManifestEntry> Manifest => manifest;

    /// <summary>The table rows the panel renders: each manifest entry plus what the bookshelf and the pass say.</summary>
    public JsonArray ManifestRows { get; private set; } = new();

    /// <summary>What the sequential reconciliation pass actually read off KDP's Content page for
    /// each book it visited, keyed by Code — ground truth for the panel's checkmark, for this
    /// session only. See KdpReconcileService.</summary>
    public Dictionary<string, KdpReconcileService.GroundTruthResult> GroundTruthByCode { get; } = new(StringComparer.OrdinalIgnoreCase);

    public CreationLimit CreationLimit { get; } = new();

    /// <summary>True once a bookshelf read has placed any book.</summary>
    public bool HasShelf => shelfByTitleId.Count + shelfByAsin.Count > 0;

    private T Get<T>() where T : notnull => services.GetRequiredService<T>();

    /// <summary>Raises <see cref="Log"/>, mirrored first to the durable run log while a pass runs,
    /// so a terminal or DB query can follow a run even if the panel update hangs.</summary>
    private void Say(string line)
    {
        if (currentRunId is Guid rid && runLog != null)
            _ = runLog.LogAsync(rid, line);
        Log?.Invoke(line);
    }

    /// <summary>A front end's own line for the panel log, mirrored to the run log like the desk's.</summary>
    public void Post(string line) => Say(line);

    /// <summary>Waits for the KDP store's startup migration / first-run import and reports what it
    /// holds, or why it failed, in the panel log.</summary>
    public async Task EnsureStoreAsync()
    {
        try
        {
            await storeReady();
            var status = await Get<KdpStore>().GetStatusAsync();
            var firstRun = status.Imports.FirstOrDefault(i => i.Kind == KdpImportKind.FirstRun);
            Say($"KDP store {KdpPaths.ResolveDbPath()} — {status.Counts}." +
                (firstRun == null ? " (First-run JSON import not done yet: tools/kdp/title-ids.json not found.)" : ""));
        }
        catch (Exception ex)
        {
            Say($"⚠ KDP store failed to open: {ex.Message}");
        }
    }

    /// <summary>The panel's Sign Off / Hold buttons — the human publish gate that creating or
    /// deleting a book's .publish marker file used to be.</summary>
    public async Task<int> SetSignOffAsync(IReadOnlySet<string> codes, bool ready)
    {
        if (codes.Count == 0) return 0;
        var changed = await Get<KdpStore>().SetSignOffAsync(codes.ToHashSet(), ready, "kdppublish");
        Say($"{(ready ? "Signed off" : "Held back")} {changed} book(s): {string.Join(", ", codes)}");
        await RefreshManifestAsync();
        return changed;
    }

    /// <summary>
    /// The "Mark Unpublished" panel action: clears PublicationStatus/KdpPublishedAt for every given
    /// code, then refreshes the manifest so those rows show as needing a republish. Lets the person
    /// force a redo of a book the pass would otherwise skip via the version pre-check.
    /// </summary>
    public async Task MarkUnpublishedAsync(IReadOnlySet<string> codes)
    {
        var count = await Get<KdpMarkPublishedService>().UnmarkPublishedAsync(codes.ToHashSet());
        Say($"Marked {count} book(s) unpublished: {string.Join(", ", codes)}");
        await RefreshManifestAsync();
    }

    /// <summary>"Import JSON": merges <paramref name="fromDir"/> or tools/kdp (title-ids.json, category trees, logs, and any
    /// publish-markers/ folder an export left there) into the KDP store — the same as
    /// <c>prose --kdp-import</c>.</summary>
    public async Task<string> ImportJsonAsync(string? fromDir = null)
    {
        var from = fromDir ?? KdpPaths.ResolveToolsDir();
        var counts = await Get<KdpJsonTransfer>().ImportAsync(new KdpImportRequest { FromDir = from });
        var summary = $"Imported JSON from {from}: {counts}.";
        Say(summary);
        await RefreshManifestAsync();
        return summary;
    }

    /// <summary>"Export JSON": writes the KDP store out as JSON in the original shapes to a new
    /// folder under %LocalAppData%, or to <paramref name="toDir"/> — the same as <c>prose --kdp-export</c>.</summary>
    public async Task<(string Folder, string Summary)> ExportJsonAsync(string? toDir = null)
    {
        var to = toDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MindAttic", "Prose", "kdp-export", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var counts = await Get<KdpJsonTransfer>().ExportAsync(new KdpExportRequest { ToDir = to });
        var summary = $"Exported JSON to {to}: {counts}.";
        Say(summary);
        return (to, summary);
    }

    /// <summary>
    /// The book's cover.jpg for the panel's preview, or null. Fetched on demand rather than baked
    /// into the manifest: covers run ~1-1.5MB each and the manifest refreshes after every book in a run.
    /// </summary>
    public async Task<byte[]?> GetCoverAsync(string code)
    {
        var entry = manifest.FirstOrDefault(e => e.Code == code);
        if (entry == null) return null;
        var coverPath = Path.Combine(entry.FolderPath, "cover.jpg");
        return File.Exists(coverPath) ? await File.ReadAllBytesAsync(coverPath) : null;
    }

    /// <summary>Takes a fresh bookshelf read as the table's ground truth. True when it differs
    /// from the previous read (so the table needs re-rendering).</summary>
    public bool ApplyShelfRows(List<ShelfRow> rows)
    {
        var signature = JsonSerializer.Serialize(rows.OrderBy(r => r.Title, StringComparer.Ordinal).ThenBy(r => r.TitleId, StringComparer.Ordinal));
        var changed = signature != lastShelfSignature;
        lastShelfSignature = signature;

        shelfByTitleId = rows.Where(r => !string.IsNullOrEmpty(r.TitleId))
            .GroupBy(r => r.TitleId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        shelfByAsin = rows.Where(r => !string.IsNullOrEmpty(r.Asin)).GroupBy(r => r.Asin!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        shelfByTitle = rows.ToLookup(r => TitleKey(r.Title));
        return changed;
    }

    /// <summary>"Neon & Rust: A GLMZ Novella | Rook #2" and "Neon & Rust" are the same book.</summary>
    private static string TitleKey(string title) =>
        title.Split(':', '|')[0].Trim().ToLowerInvariant();

    /// <summary>A same-titled row, preferring the most-published one (KDP keeps old drafts of a
    /// title alongside its live listing).</summary>
    private ShelfRow? ShelfRowByTitle(string title) =>
        shelfByTitle[TitleKey(title)].OrderBy(r => r.Label switch
        {
            "Live" or "Live Updates publishing" or "Live Updates in review" => 0,
            "In review" or "In Review" or "Publishing" => 1,
            _ => 2,
        }).FirstOrDefault();

    /// <summary>The book's row on the bookshelf: by ASIN first (stable for a published book), then
    /// by titleId — the KDP store's titleId has been seen to go stale (TWD/TWU/PXL, 2026-10-04).</summary>
    public ShelfRow? ShelfRowFor(KdpManifestEntry e)
    {
        var asin = e.Asin ?? e.LocalPublishMarker?.Asin;
        if (!string.IsNullOrEmpty(asin) && shelfByAsin.TryGetValue(asin, out var byAsin)) return byAsin;
        if (!string.IsNullOrEmpty(e.KdpTitleId) && shelfByTitleId.TryGetValue(e.KdpTitleId, out var byId)) return byId;
        // In review / Publishing rows have no edit links, so no titleId: place them by title.
        return string.IsNullOrWhiteSpace(e.Title) ? null : ShelfRowByTitle(e.Title);
    }

    /// <summary>The table's status from what KDP itself shows, when the book is on the bookshelf;
    /// otherwise the manifest's own computation. "Live" with a newer version on disk is still
    /// "Outdated" — live, but behind.</summary>
    public static string StatusFromShelf(ShelfRow row, KdpManifestEntry e) => row.Label switch
    {
        "Live" => e.NeedsRepublish ? "Outdated" : "Published",
        "Live Updates publishing" or "Live Updates in review" or "In review" or "In Review" or "Publishing" => "Publishing",
        "Draft" when row.LiveState == "HAS_BEEN_LIVE" => "Draft (was live)",
        "Draft" => "Draft",
        null => e.PublicationStatus,
        var other => other,
    };

    /// <summary>Rebuilds the manifest and its table rows, raises the manifest and limit slices, then
    /// announces what KDP's status changes were.</summary>
    public async Task RefreshManifestAsync()
    {
        manifest = await Get<KdpManifestService>().BuildAsync(KdpManifestService.FindRepoRoot());
        // Each entry plus what the bookshelf says: publicationStatus is replaced by KDP's own
        // status when the book was found there, and kdpStatus carries KDP's raw label.
        var limit = CreationLimit.Active();
        var rows = new JsonArray();
        foreach (var e in manifest)
        {
            var node = JsonSerializer.SerializeToNode(e, JsonOpts)!.AsObject();
            GroundTruthByCode.TryGetValue(e.Code, out var ground);
            if (ShelfRowFor(e) is { } row)
            {
                var status = StatusFromShelf(row, e);
                string? note = null;
                // Live, and the manifest calls it Outdated only because no publish of ours was ever
                // confirmed (no marker): nobody knows which version is up. Say so instead of
                // asserting Outdated; a pass reads the live file and settles it (KP-T31).
                if (status == "Outdated" && e.LocalPublishMarker?.PublishedAtUtc == null && ground == null)
                {
                    status = "Live (unchecked)";
                    note = "Live on KDP, but which version is up was never confirmed. The next pass reads the live file and republishes only if it is behind.";
                }
                // This session's pass read the live file off KDP: that beats any local bookkeeping.
                if (ground != null && row.Label == "Live")
                {
                    status = ground.MatchesExpected ? "Published" : "Outdated";
                    note = $"KDP's live file: {ground.Filename} (checked {ground.CheckedAt.ToLocalTime():h:mm tt}).";
                }
                node["publicationStatus"] = status;
                node["statusNote"] = note;
                node["kdpStatus"] = row.Label;
                node["kdpLiveState"] = row.LiveState;
                node["shelfTitleId"] = row.TitleId;
            }
            else if (limit != null && e.ReadyToPublish && CreationLimit.NeedsNewTitle(e) && e.PublicationStatus != "WorkInProgress")
            {
                node["publicationStatus"] = "Waiting (title limit)";
                node["statusNote"] = $"Needs a brand-new KDP title, and KDP's weekly title-creation limit was reached. Paused until {CreationLimit.FormatReset(limit)}.";
            }

            // Ground truth from this session's sequential pass, if it's visited this book yet —
            // what drives the panel's read-only checkmark (see KdpReconcileService).
            if (ground != null)
            {
                node["kdpGroundTruthFilename"] = ground.Filename;
                node["kdpGroundTruthLastModified"] = ground.LastModifiedText;
                node["kdpGroundTruthCheckedAt"] = ground.CheckedAt;
                node["kdpGroundTruthMatchesExpected"] = ground.MatchesExpected;
            }

            // A book that's held (never signed off, or explicitly Held) but still shows as live is
            // exactly the case the sequential pass flags rather than acting on. Keyed off the
            // computed publicationStatus the status pill shows (not PublishUrl, which Mark
            // Unpublished deliberately never clears), so Mark Unpublished after a manual takedown
            // clears this flag too. "Outdated" is live too (StatusFromShelf: Live + NeedsRepublish).
            var effectiveStatus = node["publicationStatus"]?.GetValue<string>() ?? e.PublicationStatus;
            node["heldButLive"] = !e.ReadyToPublish && effectiveStatus is "Published" or "Outdated" or "Live (unchecked)";

            rows.Add(node);
        }
        ManifestRows = rows;
        Changed?.Invoke(ManifestSlice);
        Changed?.Invoke(LimitSlice);
        Say($"Loaded manifest — {manifest.Count} tracked, {manifest.Count(e => e.NeedsRepublish)} outdated.");
        await AnnounceShelfChangesAsync();
    }
}
