using System.IO;
using System.Text.Json;
using Prose.Core.Services;

namespace KdpPublish;

/// <summary>
/// KDP's weekly title-creation limit (KP-T30). KDP caps how many brand-new titles an account can
/// create per format per week. Hitting it shows a modal on the new title's first "Save and
/// Continue" (confirmed live 2026-11-19, RTR, right after CYB3 took a new draft):
/// <code>
///   Title creation limit reached
///   You have reached your weekly title creation limit for this format. Your limit resets on
///   Sunday at 12:00 AM UTC.   (help: kdp.amazon.com/en_US/help/topic/G202172740#submissionlimit)
/// </code>
/// KDP does not say what the number is. The modal (#creation_limit_breached) is always in the
/// page's HTML, hidden, so only a VISIBLE one counts.
///
/// The operator's get_page_status could not see this modal (PRS-T1065) and reported "the page
/// did not advance", so the app watches the KDP pane itself while a book is being worked. When
/// the modal shows: the limit is recorded in %LocalAppData%\MindAttic\KdpPublish\
/// title-creation-limit.json with its reset time (the next Sunday 00:00 UTC), that book is stopped,
/// and every book that would need a brand-new title is skipped until the reset — this pass and
/// every later one. Updates to existing titles and drafts KDP already has are not affected.
/// </summary>
public partial class MainWindow
{
    private sealed record CreationLimitState(DateTimeOffset HitAt, DateTimeOffset ResetsAt, string Message, string? Code);

    private static string CreationLimitPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MindAttic", "KdpPublish", "title-creation-limit.json");

    private CreationLimitState? creationLimit;
    private bool creationLimitLoaded;

    /// <summary>The recorded limit while it still applies; clears it once KDP's reset has passed.</summary>
    private CreationLimitState? ActiveCreationLimit()
    {
        if (!creationLimitLoaded)
        {
            creationLimitLoaded = true;
            try
            {
                if (File.Exists(CreationLimitPath))
                    creationLimit = JsonSerializer.Deserialize<CreationLimitState>(File.ReadAllText(CreationLimitPath), JsonOpts);
            }
            catch { creationLimit = null; }
        }
        if (creationLimit != null && DateTimeOffset.UtcNow >= creationLimit.ResetsAt)
        {
            creationLimit = null;
            try { File.Delete(CreationLimitPath); } catch { }
        }
        return creationLimit;
    }

    private void RecordCreationLimit(string message, string? code)
    {
        var now = DateTimeOffset.UtcNow;
        creationLimit = new CreationLimitState(now, NextSundayMidnightUtc(now), message, code);
        creationLimitLoaded = true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CreationLimitPath)!);
            File.WriteAllText(CreationLimitPath, JsonSerializer.Serialize(creationLimit, JsonOpts));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠ couldn't save the title-creation limit: {ex.Message}");
        }
    }

    /// <summary>"Resets on Sunday at 12:00 AM UTC": the first Sunday midnight strictly after <paramref name="from"/>.</summary>
    internal static DateTimeOffset NextSundayMidnightUtc(DateTimeOffset from)
    {
        var day = from.UtcDateTime.Date;
        var days = ((int)DayOfWeek.Sunday - (int)day.DayOfWeek + 7) % 7;
        if (days == 0) days = 7;
        return new DateTimeOffset(day.AddDays(days), TimeSpan.Zero);
    }

    private static string FormatReset(CreationLimitState s) =>
        s.ResetsAt.ToLocalTime().ToString("ddd MMM d, h:mm tt");

    /// <summary>The operator's own rule for a brand-new KDP title (KdpOperatorService.isNewListing):
    /// no ASIN, no titleId, no live link. A book KDP already holds a draft of resumes that draft.</summary>
    private static bool NeedsNewTitle(KdpManifestEntry e) =>
        string.IsNullOrWhiteSpace(e.Asin) && string.IsNullOrWhiteSpace(e.KdpTitleId) && string.IsNullOrWhiteSpace(e.PublishUrl);

    /// <summary>The limit modal's text when KDP is showing it, else null. Checks the original
    /// element and any visible AUI popover/dialog, since AUI may move or wrap it.</summary>
    private const string CreationLimitProbeScript = """
        (function () {
            function vis(el) { var r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; }
            var els = Array.from(document.querySelectorAll('#creation_limit_breached, .a-popover, [role="dialog"], .a-modal-scroller'));
            for (var i = 0; i < els.length; i++) {
                var t = (els[i].textContent || '').replace(/\s+/g, ' ').trim();
                if (vis(els[i]) && /title creation limit/i.test(t)) return t.slice(0, 400);
            }
            return '';
        })()
        """;

    /// <summary>
    /// Watches the KDP pane every two seconds while one book is being worked. On the limit modal:
    /// records it, announces it, and cancels that book (via <paramref name="bookCts"/>). Returns
    /// when the book finishes (false) or the limit is found (true).
    /// </summary>
    private async Task<bool> WatchForCreationLimitAsync(string code, CancellationTokenSource bookCts)
    {
        while (!bookCts.IsCancellationRequested)
        {
            try { await Task.Delay(2000, bookCts.Token); }
            catch (OperationCanceledException) { return false; }

            string text;
            try
            {
                var raw = await KdpBrowser.CoreWebView2.ExecuteScriptAsync(CreationLimitProbeScript);
                text = JsonSerializer.Deserialize<string>(raw) ?? "";
            }
            catch { continue; }   // mid-navigation: try again on the next tick
            if (text.Length == 0) continue;

            RecordCreationLimit(text, code);
            try { bookCts.Cancel(); } catch (ObjectDisposedException) { }   // stop the book first; psst can take a while
            await NotifyAsync($"KDP weekly title-creation limit reached while creating {code}. " +
                              $"New titles are paused until {FormatReset(creationLimit!)}; updates to existing titles continue.");
            return true;
        }
        return false;
    }

    /// <summary>The panel header's banner, or none.</summary>
    private Task SendCreationLimitAsync()
    {
        var limit = ActiveCreationLimit();
        var text = limit == null ? null
            : $"KDP weekly new-title limit reached — new titles paused until {FormatReset(limit)}. Updates still run.";
        return TryExecuteScriptAsync(ControlPanel.CoreWebView2,
            $"window.ssPanel.onCreationLimit && window.ssPanel.onCreationLimit({JsonSerializer.Serialize(text)})");
    }
}
