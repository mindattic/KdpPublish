using System.Text.Json;
using Prose.Core.Kdp;
using Prose.Core.Services;
using Prose.Core.Services.Operator;

namespace KdpPublish.Core;

/// <summary>
/// The "▶ Run Sequential Pass" action and the watch for KDP's weekly title-creation limit
/// (KP-T30). KDP caps how many brand-new titles an account can create per format per week.
/// Hitting it shows a modal on the new title's first "Save and Continue" (confirmed live
/// 2026-11-19, RTR, right after CYB3 took a new draft):
/// <code>
///   Title creation limit reached
///   You have reached your weekly title creation limit for this format. Your limit resets on
///   Sunday at 12:00 AM UTC.   (help: kdp.amazon.com/en_US/help/topic/G202172740#submissionlimit)
/// </code>
/// KDP does not say what the number is. The modal (#creation_limit_breached) is always in the
/// page's HTML, hidden, so only a VISIBLE one counts.
///
/// The operator's get_page_status could not see this modal (PRS-T1065) and reported "the page
/// did not advance", so the desk watches the KDP pane itself while a book is being worked. When
/// the modal shows: the limit is recorded (<see cref="CreationLimit"/>), that book is stopped,
/// and every book that would need a brand-new title is skipped until the reset — this pass and
/// every later one. Updates to existing titles and drafts KDP already has are not affected.
/// </summary>
public sealed partial class PublishingDesk
{
    /// <summary>The KDP pane, once the front end has it; the pass and the shelf watch wait for it.
    /// Raised as <see cref="NavigationSlice"/>.</summary>
    public IKdpBrowserView? Browser
    {
        get => browser;
        set
        {
            if (ReferenceEquals(browser, value)) return;
            browser = value;
            Changed?.Invoke(NavigationSlice);
        }
    }

    private IKdpBrowserView? browser;

    /// <summary>True while a reconcile pass runs (raised as <see cref="RunStateSlice"/>).</summary>
    public bool IsRunning => runCts != null;

    private CancellationTokenSource? runCts;
    private KdpRunLogService? runLog;
    private Guid? currentRunId;

    private IKdpBrowserView RequireBrowser() =>
        Browser ?? throw new InvalidOperationException("KDP browser pane is not ready.");

    /// <summary>The limit modal's text when KDP is showing it, else empty. Checks the original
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
    /// Sweeps the whole roster (or, if <paramref name="onlyCodes"/> is given — the CLI auto-run
    /// convenience — just those codes), in manifest order, via <see cref="KdpReconcileService"/>.
    /// Every signed-off book is visited and either confirmed or fixed every pass.
    /// </summary>
    public async Task RunReconcilePassAsync(IReadOnlySet<string>? onlyCodes = null)
    {
        if (Browser == null)
        {
            Say("⚠ KDP browser pane isn't ready yet — wait for it to finish loading and try again.");
            return;
        }

        // One run at a time: the button only disables after a script round-trip, so a second
        // click could start a second run driving the same browser pane.
        if (runCts != null)
        {
            Say("⚠ A run is already in progress.");
            return;
        }
        runCts = new CancellationTokenSource();
        var finished = false;
        try
        {
            await RunReconcilePassCoreAsync(onlyCodes, runCts.Token);
            finished = true;
        }
        catch (Exception ex)
        {
            // Fired and forgotten by its callers, so an exception here was swallowed silently.
            Say($"⚠ The run stopped: {ex.Message}");
        }
        finally
        {
            // Always leave the panel usable: a manifest or run-log failure used to leave it on
            // "Running…" with Start disabled until the app was restarted.
            if (currentRunId is Guid finishedRun && runLog != null)
            {
                try { await runLog.FinishRunAsync(finishedRun); } catch { /* the run log is advisory */ }
            }
            currentRunId = null;
            runCts.Dispose();
            runCts = null;
            Changed?.Invoke(RunStateSlice);
        }

        // KDP's statuses move right after a run (Draft -> In review): re-read the bookshelf now
        // instead of up to a minute later.
        if (finished) await BackgroundShelfRefreshAsync();
    }

    private async Task RunReconcilePassCoreAsync(IReadOnlySet<string>? onlyCodes, CancellationToken ct)
    {
        Changed?.Invoke(RunStateSlice);

        var toRun = onlyCodes == null ? manifest : manifest.Where(e => onlyCodes.Contains(e.Code)).ToList();

        runLog = Get<KdpRunLogService>();
        currentRunId = runLog.StartRun(KdpManifestService.FindRepoRoot(), toRun.Select(e => e.Code).ToHashSet());

        var reconcileService = Get<KdpReconcileService>();
        var ctx = new KdpOperatorContext { Browser = RequireBrowser() };
        Say($"Starting sequential pass: {toRun.Count} book(s) in the roster.");

        var outcomes = new Dictionary<string, BookOutcome>(StringComparer.OrdinalIgnoreCase);
        var cancelled = false;
        var waitingForLimit = new List<string>();
        // One book at a time (the reconcile service walks its list in order anyway), so KDP's
        // weekly title-creation limit can stop just the book that hit it and the pass can skip
        // every later book that would need a new title (KP-T30).
        foreach (var book in toRun)
        {
            if (ct.IsCancellationRequested) { cancelled = true; break; }

            if (CreationLimit.NeedsNewTitle(book) && CreationLimit.Active() is not null)
            {
                if (book.ReadyToPublish) waitingForLimit.Add(book.Code);
                continue;
            }

            using var bookCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var watch = CreationLimit.NeedsNewTitle(book) ? WatchForCreationLimitAsync(book.Code, bookCts) : Task.FromResult(false);
            var hitLimit = false;
            try
            {
                await foreach (var (code, evt) in reconcileService.RunAsync([book], ctx, GroundTruthByCode, bookCts.Token))
                {
                    Track(outcomes, code, evt);
                    Say(FormatEvent(code, evt));
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // The watcher stopped this book; reported below.
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
                Say("Pass cancelled.");
                break;
            }
            finally
            {
                bookCts.Cancel();   // ends the watcher
                hitLimit = await watch;
            }
            if (hitLimit)
            {
                var problem = "KDP's weekly title-creation limit was reached";
                Track(outcomes, book.Code, new OperatorEvent.Error(problem));
                Say($"{book.Code}: ⚠ {problem} — stopped; it will be created after the reset.");
            }
        }
        if (waitingForLimit.Count > 0 && CreationLimit.Active() is { } l)
            Say($"Waiting for KDP's weekly title-creation limit to reset ({CreationLimit.FormatReset(l)}): " +
                $"{string.Join(", ", waitingForLimit)} need a new title and were skipped.");
        await AnnounceRunOutcomesAsync(outcomes, toRun, cancelled);
        Changed?.Invoke(LimitSlice);

        // Re-pull the manifest once at the end (every book was already visited in sequence above;
        // a per-book refresh isn't needed since the pass itself already reflects each confirm/
        // publish/skip as it goes via the log) so the panel's checkmarks/ground-truth columns
        // reflect this run's results.
        await RefreshManifestAsync();
        Say(KdpRunLogFormat.FinishedMessage);
    }

    /// <summary>
    /// Watches the KDP pane every two seconds while one book is being worked. On the limit modal:
    /// records it, announces it, and cancels that book (via <paramref name="bookCts"/>). Returns
    /// when the book finishes (false) or the limit is found (true).
    /// </summary>
    public async Task<bool> WatchForCreationLimitAsync(string code, CancellationTokenSource bookCts)
    {
        while (!bookCts.IsCancellationRequested)
        {
            try { await Task.Delay(2000, bookCts.Token); }
            catch (OperationCanceledException) { return false; }

            string text;
            try
            {
                text = await RequireBrowser().EvalAsync(CreationLimitProbeScript, bookCts.Token);
                if (text.StartsWith('"')) text = JsonSerializer.Deserialize<string>(text) ?? "";
            }
            catch (OperationCanceledException) { return false; }
            catch { continue; }   // mid-navigation: try again on the next tick
            if (text.Length == 0) continue;

            var limit = CreationLimit.Record(text, code);
            try { bookCts.Cancel(); } catch (ObjectDisposedException) { }   // stop the book first; psst can take a while
            await NotifyAsync($"KDP weekly title-creation limit reached while creating {code}. " +
                              $"New titles are paused until {CreationLimit.FormatReset(limit)}; updates to existing titles continue.");
            return true;
        }
        return false;
    }

    /// <summary>What a run did to one book, gathered from its operator events.</summary>
    private sealed class BookOutcome
    {
        public bool Attempted;
        public bool Published;
        public string? Problem;
        public string? LastText;
    }

    private static void Track(Dictionary<string, BookOutcome> outcomes, string code, OperatorEvent evt)
    {
        if (!outcomes.TryGetValue(code, out var o)) outcomes[code] = o = new BookOutcome();
        switch (evt)
        {
            case OperatorEvent.ToolStarted:
                o.Attempted = true;
                break;
            case OperatorEvent.ToolCompleted c when c.Name == "mark_published" && !c.IsError
                                                   && c.ResultJson.Contains("\"Ok\":true", StringComparison.OrdinalIgnoreCase):
                o.Published = true;
                break;
            case OperatorEvent.Error err:
                o.Problem = err.Message;
                break;
            case OperatorEvent.AssistantText t:
                o.LastText = t.Text;
                break;
        }
    }

    /// <summary>One notification for the whole run: which books went to KDP and which did not, and why.</summary>
    private async Task AnnounceRunOutcomesAsync(Dictionary<string, BookOutcome> outcomes, IReadOnlyList<KdpManifestEntry> roster, bool cancelled)
    {
        var lines = new List<string>();
        foreach (var (code, o) in outcomes)
        {
            if (!o.Attempted && o.Problem == null) continue;   // confirmed or skipped: nothing happened to it
            var title = roster.FirstOrDefault(e => e.Code == code)?.Title ?? code;
            lines.Add(o.Published
                ? $"{title} submitted to KDP"
                : $"{title} NOT published: {Shorten(o.Problem ?? o.LastText ?? "stopped without publishing", 140)}");
        }
        if (cancelled) lines.Add("(pass cancelled)");
        if (lines.Count > 0) await NotifyAsync("KDP run: " + string.Join("; ", lines));
    }

    public static string FormatEvent(string code, OperatorEvent evt) => evt switch
    {
        OperatorEvent.AssistantText t => $"{code}: {t.Text}",
        OperatorEvent.ToolStarted s => $"{code}: → {s.Name}({Truncate(s.ArgsJson, 120)})",
        OperatorEvent.ToolCompleted c => $"{code}: {(c.IsError ? "✗" : "✓")} {c.Name} → {Truncate(c.ResultJson, 160)}",
        OperatorEvent.Error e => $"{code}: ⚠ {e.Message}",
        OperatorEvent.Info i => $"{code}: {i.Message}",
        _ => $"{code}: {evt}",
    };

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
