using System.Diagnostics;
using System.Text.Json;

namespace KdpPublish.Core;

/// <summary>
/// Keeps the panel honest about what actually happened on KDP, and tells the person (KP-T29):
/// <list type="bullet">
/// <item>Once a minute, while no run or shelf scan is going, the bookshelf is re-read in the
///   background (a fetch through the DevTools protocol; the KDP pane is never navigated) and the
///   table is refreshed whenever anything on it changed.</item>
/// <item>Every change in a book's KDP status (Draft -> In review -> Live, an ASIN assigned) and
///   every book's outcome in a run (published, or not and why) is written to the panel log and
///   sent as a push notification through MindAttic.Psst (<c>psst test</c>: a sound at the desk
///   and a text to the owner's phone). Set KDPPUBLISH_NO_PSST=1 to keep it to the log.</item>
/// </list>
/// </summary>
public sealed partial class PublishingDesk
{
    /// <summary>How often the shelf watch re-reads the bookshelf.</summary>
    public TimeSpan ShelfWatchInterval { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>True while a bookshelf read is going, so the watch and a visit's scan never race each
    /// other and the pane is not navigated by hand. Raised as <see cref="NavigationSlice"/>.</summary>
    public bool ShelfScanBusy
    {
        get => shelfScanBusy;
        private set
        {
            if (shelfScanBusy == value) return;
            shelfScanBusy = value;
            Changed?.Invoke(NavigationSlice);
        }
    }

    private bool shelfScanBusy;

    /// <summary>"KDP checked HH:mm" after the last bookshelf read, for the panel header.</summary>
    public string? ShelfCheckedText { get; private set; }

    /// <summary>Each tracked book's last-seen KDP status and ASIN, by Code; null until the first
    /// bookshelf read after the manifest loaded (that read only seeds it, so startup is silent).</summary>
    private Dictionary<string, (string? Label, string? Asin)>? lastShelfStateByCode;

    /// <summary>
    /// Parses KDP's bookshelf from a document — the live page or one fetched in the background
    /// (so textContent, never innerText, which needs layout). One entry per ebook: the title
    /// cell of each title set, widened to the card holding exactly one "Kindle eBook" row.
    /// </summary>
    private const string ShelfParseFunction = """
        function parseShelf(doc) {
            function txt(el) { return (el.textContent || '').replace(/\s+/g, ' '); }
            function count(el) { return (txt(el).match(/Kindle eBook/g) || []).length; }
            var out = [], seen = [];
            var titles = doc.querySelectorAll('[id^="zme-indie-bookshelf-dual-itemset-itemset-metadata-title-"]');
            for (var i = 0; i < titles.length; i++) {
                var card = titles[i];
                while (card.parentElement && count(card) < 1) card = card.parentElement;
                while (card.parentElement && count(card.parentElement) === 1) card = card.parentElement;
                if (count(card) !== 1 || seen.indexOf(card) !== -1) continue;
                seen.push(card);
                var text = txt(card);
                var m = text.match(/Kindle eBook (Live Updates publishing|Live Updates in review|Live|Draft|In [Rr]eview|Publishing|Blocked|Unpublished)/);
                var a = text.match(/ASIN:\s*([A-Z0-9]{10})/);
                var p = {};
                var links = card.querySelectorAll('[data-link-parameters]');
                for (var j = 0; j < links.length; j++) {
                    try {
                        var q = JSON.parse(links[j].getAttribute('data-link-parameters'));
                        if (q && q.titleId && /digital/.test((q.action || '') + (q.id || ''))) { p = q; break; }
                    } catch (e) { }
                }
                out.push({ titleId: p.titleId || '', asin: p.asin || (a ? a[1] : null), title: txt(titles[i]).trim(),
                           label: m ? m[1] : null, stage: p.stage || null, liveState: p.liveState || null });
            }
            return out;
        }
        """;

    private const string LiveShelfScript = "(function () {\n" + ShelfParseFunction + "\nreturn JSON.stringify(parseShelf(document));\n})()";

    /// <summary>
    /// The bookshelf table's own refresh call, asking for 50 rows: a plain GET of /bookshelf
    /// renders KDP's default 10 per page, so the background read would lose every book past the
    /// tenth. Captured live 2026-11-19 from the page-size dropdown (POST /bookshelf/refresh with
    /// this JSON). The rows come back inside &lt;script type="text/html"&gt; templates, which a
    /// DOMParser leaves as text, so those wrappers are stripped before parsing.
    /// </summary>
    private const string FetchShelfScript =
        "fetch('/bookshelf/refresh/ref=xx_xx_cont_xx', { method: 'POST', credentials: 'include'," +
        " headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'XMLHttpRequest' }," +
        " body: JSON.stringify({ action: 'RECORDS_PER_PAGE_CHANGED', pageNumber: 1, recordsPerPage: 50, sortOrder: 'DESCENDING'," +
        " tableId: 'refreshedbookshelftable', filters: [], clientState: { viewVal: 'UNARCHIVED' } }) })" +
        ".then(function (r) { if (!r.ok) throw new Error('HTTP ' + r.status); return r.text(); })" +
        ".then(function (t) {\n" + ShelfParseFunction +
        "\nt = t.replace(/<script type=\"text\\/html\">/g, '').replace(/<\\/script>/g, '');" +
        "\nreturn JSON.stringify(parseShelf(new DOMParser().parseFromString(t, 'text/html'))); })";

    /// <summary>Re-reads the bookshelf every <see cref="ShelfWatchInterval"/> until
    /// <paramref name="ct"/> ends. Started once the KDP pane exists; runs on the caller's context.</summary>
    public async Task StartShelfWatchAsync(CancellationToken ct = default)
    {
        using var timer = new PeriodicTimer(ShelfWatchInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                await BackgroundShelfRefreshAsync();
        }
        catch (OperationCanceledException) { }
    }

    private async Task BackgroundShelfRefreshAsync()
    {
        if (Browser is not { } pane || IsRunning || ShelfScanBusy) return;
        if (!pane.CurrentUrl.StartsWith("https://kdp.amazon.com/", StringComparison.OrdinalIgnoreCase)) return;
        ShelfScanBusy = true;
        try
        {
            var value = await pane.EvaluatePromiseAsync(FetchShelfScript, CancellationToken.None);
            if (value == null) return;   // signed out, offline: try next minute
            var rows = JsonSerializer.Deserialize<List<ShelfRow>>(value, JsonOpts) ?? [];
            if (rows.Count == 0 || IsRunning) return;

            var changed = ApplyShelfRows(rows);
            MarkShelfChecked();
            if (changed) await RefreshManifestAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠ background bookshelf read failed: {ex.Message}");
        }
        finally { ShelfScanBusy = false; }
    }

    /// <summary>Reads the live bookshelf page (the pane is on it). Returns the parsed rows.</summary>
    public async Task<List<ShelfRow>> ReadLiveShelfAsync()
    {
        var json = await RequireBrowser().EvalAsync(LiveShelfScript, CancellationToken.None);
        // EvalAsync hands back the script's string; tolerate it arriving JSON-quoted as well.
        if (json.StartsWith('"')) json = JsonDocument.Parse(json).RootElement.GetString() ?? "[]";
        return JsonSerializer.Deserialize<List<ShelfRow>>(json, JsonOpts) ?? [];
    }

    /// <summary>Stamps <see cref="ShelfCheckedText"/> after a bookshelf read and raises its slice.</summary>
    public void MarkShelfChecked()
    {
        ShelfCheckedText = $"KDP checked {DateTime.Now:HH:mm}";
        Changed?.Invoke(ShelfCheckedSlice);
    }

    /// <summary>
    /// After every table refresh: compares each book's KDP status and ASIN with the last read and
    /// announces what changed. The first read after start-up only seeds the comparison.
    /// </summary>
    private async Task AnnounceShelfChangesAsync()
    {
        if (manifest.Count == 0 || !HasShelf) return;
        var now = new Dictionary<string, (string? Label, string? Asin)>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in manifest)
        {
            var row = ShelfRowFor(e);
            now[e.Code] = (row?.Label, row?.Asin ?? e.Asin);
        }

        var previous = lastShelfStateByCode;
        lastShelfStateByCode = now;
        if (previous == null) return;

        var lines = new List<string>();
        foreach (var e in manifest)
        {
            var (label, asin) = now[e.Code];
            if (!previous.TryGetValue(e.Code, out var was)) continue;
            var parts = new List<string>();
            if (label != null && !string.Equals(label, was.Label, StringComparison.OrdinalIgnoreCase))
                parts.Add($"{was.Label ?? "not on the bookshelf"} -> {label}");
            if (!string.IsNullOrEmpty(asin) && string.IsNullOrEmpty(was.Asin))
                parts.Add($"ASIN {asin} amazon.com/dp/{asin}");
            if (parts.Count > 0) lines.Add($"{e.Title}: {string.Join(", ", parts)}");
        }
        if (lines.Count > 0) await NotifyAsync("KDP: " + string.Join("; ", lines));
    }

    private static string Shorten(string s, int max)
    {
        s = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return s.Length <= max ? s : s[..max] + "...";
    }

    /// <summary>The panel log always; plus a Psst push (sound + text) unless KDPPUBLISH_NO_PSST=1.</summary>
    public async Task NotifyAsync(string message)
    {
        Say("🔔 " + message);
        if (Environment.GetEnvironmentVariable("KDPPUBLISH_NO_PSST") == "1") return;
        try
        {
            var psi = new ProcessStartInfo("psst") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            psi.ArgumentList.Add("test");
            psi.ArgumentList.Add(Shorten(message, 600));
            using var p = Process.Start(psi);
            if (p == null) { Say("⚠ Push notification not sent: psst did not start."); return; }
            var stderr = p.StandardError.ReadToEndAsync();
            _ = p.StandardOutput.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try { await p.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { try { p.Kill(); } catch { } Say("⚠ Push notification timed out (psst)."); return; }
            if (p.ExitCode != 0) Say($"⚠ Push notification failed (psst exit {p.ExitCode}): {Shorten(await stderr, 200)}");
        }
        catch (Exception ex)
        {
            Say($"⚠ Push notification not sent: {ex.Message} (is MindAttic.Psst on PATH?)");
        }
    }
}
