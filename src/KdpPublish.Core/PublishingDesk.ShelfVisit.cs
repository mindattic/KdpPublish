namespace KdpPublish.Core;

/// <summary>The read of the live bookshelf page each time the KDP pane lands on it with no run going.</summary>
public sealed partial class PublishingDesk
{
    /// <summary>
    /// On an idle bookshelf visit: switch to 50 rows per page (so nearly every book is on one
    /// page), then read each ebook row's real status and refresh the table from it. Skipped while a
    /// run is active — the operator searches this same page and must not have it changed under it.
    /// </summary>
    public async Task ReadVisitedShelfAsync()
    {
        if (Browser == null || IsRunning || ShelfScanBusy) return;
        ShelfScanBusy = true;
        try
        {
            await Task.Delay(1500);   // the bookshelf table renders after the page has loaded
            if (IsRunning) return;
            if (await EnsureFiftyPerPageAsync()) await Task.Delay(3500);
            if (IsRunning) return;
            if (await ScanShelfAsync()) await RefreshManifestAsync();
        }
        catch (Exception ex)
        {
            Say($"⚠ Bookshelf read failed: {ex.Message}");
        }
        finally { ShelfScanBusy = false; }
    }

    /// <summary>True when it changed the page size (the table then reloads). Opening the AUI
    /// dropdown first is what makes its option links clickable — confirmed live 2026-10-04.</summary>
    private async Task<bool> EnsureFiftyPerPageAsync()
    {
        // The pager renders well after the page has loaded on a cold start — confirmed live: at a
        // fixed 1.5 s it wasn't there yet and the step silently did nothing. Wait for it.
        for (var i = 0; i < 20; i++)
        {
            // A run can start mid-wait (ReadVisitedShelfAsync only checks between steps); the operator
            // drives this same page, so never change its page size under it.
            if (IsRunning) return false;
            var present = await RequireBrowser().EvalAsync(
                "document.getElementById('refreshedbookshelftable-records-per-page-dropdown') ? 'yes' : 'no'", CancellationToken.None);
            if (present.Contains("yes")) break;
            await Task.Delay(500);
        }
        // Through the dropdown's native <select> (value + change event), not by clicking the
        // popover's option link: confirmed live 2026-10-04 that this works without opening the
        // popover, while the click route silently did nothing on a cold start. Retried, and
        // verified against the button's own label, because Amazon's handler may not be bound yet.
        const string SetFifty = """
            (function () {
                var b = document.getElementById('refreshedbookshelftable-records-per-page-dropdown');
                var s = document.getElementById('refreshedbookshelftable-records-per-page-dropdown-option');
                if (!b || !s) return 'missing';
                if (/50 Per Page/.test(b.textContent)) return 'done';
                s.value = '50';
                s.dispatchEvent(new Event('change', { bubbles: true }));
                return 'set';
            })()
            """;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (IsRunning) return false;
            var result = await RequireBrowser().EvalAsync(SetFifty, CancellationToken.None);
            if (result.Contains("done")) return attempt > 0;
            if (result.Contains("missing")) return false;
            await Task.Delay(1500);
            var now = await RequireBrowser().EvalAsync(
                "(document.getElementById('refreshedbookshelftable-records-per-page-dropdown') || {}).textContent || ''", CancellationToken.None);
            if (now.Contains("50 Per Page"))
            {
                Say("Bookshelf set to 50 per page.");
                return true;
            }
        }
        Say("⚠ Couldn't switch the bookshelf to 50 per page — reading the rows that are showing.");
        return false;
    }

    /// <summary>
    /// Reads every ebook row on the bookshelf. Each row's action links carry KDP's own JSON
    /// (data-link-parameters: titleId, asin, stage LIVE/NOT_LIVE, liveState CURRENTLY_LIVE/
    /// HAS_BEEN_LIVE/NOT_LIVE), and the row shows the status label a person sees ("Live", "Draft",
    /// "In review", "Live Updates publishing"). Print-format rows are ignored.
    /// </summary>
    private async Task<bool> ScanShelfAsync()
    {
        // One parser for this and the once-a-minute background read (BackgroundShelfRefreshAsync).
        // It walks each title set, so rows without edit links (In review, Publishing) count too.
        var rows = await ReadLiveShelfAsync();
        if (rows.Count == 0) return false;
        ApplyShelfRows(rows);
        MarkShelfChecked();
        Say($"Read {rows.Count} ebook(s) off the KDP bookshelf: {rows.Count(r => r.Label == "Live")} Live, " +
            $"{rows.Count(r => r.Label == "Draft")} Draft, {rows.Count(r => r.Label is not ("Live" or "Draft"))} other.");
        return true;
    }
}
