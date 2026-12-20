using System.Text.Json;
using KdpPublish.Core;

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

            var limit = desk.CreationLimit.Record(text, code);
            try { bookCts.Cancel(); } catch (ObjectDisposedException) { }   // stop the book first; psst can take a while
            await NotifyAsync($"KDP weekly title-creation limit reached while creating {code}. " +
                              $"New titles are paused until {CreationLimit.FormatReset(limit)}; updates to existing titles continue.");
            return true;
        }
        return false;
    }

    /// <summary>The panel header's banner, or none.</summary>
    private Task SendCreationLimitAsync() => TryExecuteScriptAsync(ControlPanel.CoreWebView2,
        $"window.ssPanel.onCreationLimit && window.ssPanel.onCreationLimit({JsonSerializer.Serialize(desk.CreationLimit.Banner())})");
}
