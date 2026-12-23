using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MindAttic.Export.Artifacts;
using Prose.Core.Kdp;
using Prose.Core.Services;
using Prose.Core.Services.Operator.KdpTools;

namespace KdpPublish.Core;

/// <summary>
/// The desk's one-off, read-only diagnostic modes (<see cref="LaunchMode"/>): scan the bookshelf,
/// snapshot a book's page, probe or crawl the Categories modal. Each drives the KDP pane it is
/// given, never clicks Save or Publish, and writes what it found to tools/kdp and stdout.
/// </summary>
public sealed class DeskDiagnostics(IServiceProvider services, Func<Task> storeReady, IKdpBrowserView browser)
{
    // Diagnostic dumps (tools/kdp/*.json): the name is computed exactly and a re-run replaces it.
    private static readonly ArtifactOptions DumpArtifact = new() { Existing = ExistingArtifact.Overwrite, SanitizeName = false };

    private static Task WriteDumpAsync(string path, string content) =>
        ArtifactWriter.WriteTextAsync(Path.GetDirectoryName(path)!, Path.GetFileName(path), content, DumpArtifact);

    /// <summary>Runs the diagnostic <paramref name="mode"/> asks for, if any. False when it wrote nothing: no
    /// diagnostic asked for, or the KDP store has no titleId for the book.</summary>
    public Task<bool> RunAsync(LaunchMode mode)
    {
        if (mode.CrawlCategories is { } crawl) return RunCrawlCategoriesAsync(crawl.NodeCode, crawl.StartPath, crawl.MaxDepth);
        if (mode.ProbeCategoriesNodeCode is { } probe) return RunProbeCategoriesAsync(probe);
        if (mode.Diagnose is { } diagnose) return RunDiagnoseAsync(diagnose.NodeCode, diagnose.Step);
        if (mode.ScanBookshelf) return RunScanBookshelfAsync();
        return Task.FromResult(false);
    }

    /// <summary>
    /// Navigates to KDP's own bookshelf page and reads, per row, the REAL status text Amazon
    /// displays (Live, In Review, Draft, Pre-order, etc.) alongside title/ASIN — ground truth,
    /// never our own DB bookkeeping. Read-only: never clicks anything. Written to
    /// tools/kdp/bookshelf-scan-&lt;timestamp&gt;.json.
    /// </summary>
    public async Task<bool> RunScanBookshelfAsync()
    {

        Console.WriteLine("[scan-bookshelf] Navigating to the bookshelf…");
        await browser.NavigateAsync("https://kdp.amazon.com/en_US/bookshelf", TimeSpan.FromSeconds(15));
        await Task.Delay(3000);

        var dump = await browser.EvalAsync(BookshelfScanScript, CancellationToken.None);

        var repoRoot = KdpManifestService.FindRepoRoot();
        var outPath = Path.Combine(repoRoot, "tools", "kdp", $"bookshelf-scan-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        await WriteDumpAsync(outPath, dump);
        Console.WriteLine($"[scan-bookshelf] Wrote {outPath}");
        Console.WriteLine(dump);
        return true;
    }

    private const string BookshelfScanScript = """
    (function() {
        function short(s, n) {
            s = (s || '').trim().replace(/\s+/g, ' ');
            return s.length > n ? s.slice(0, n) + '…' : s;
        }
        var statusWords = /\b(live|in review|draft|pre-?order|publishing|blocked|rejected|archived)\b/i;

        var links = Array.from(document.querySelectorAll('a[id^="digital_edit_content-"]'));
        var rows = links.map(function (el) {
            var raw = el.getAttribute('data-link-parameters');
            var parsed = {};
            try { parsed = JSON.parse(raw) || {}; } catch (e) {}

            // Walk up to the card/row container and pull every short, visible text node that
            // looks like a status word — the exact element/class KDP uses for this chip has
            // drifted before (see ClickButtonTool/GetPageStatusTool remarks), so match by
            // content, not by guessing a selector.
            var card = el.closest('div');
            for (var depth = 0; depth < 6 && card && card.parentElement; depth++) {
                card = card.parentElement;
            }
            var statusTexts = [];
            if (card) {
                Array.from(card.querySelectorAll('*')).forEach(function (node) {
                    var t = (node.textContent || '').trim();
                    if (t.length > 0 && t.length < 40 && statusWords.test(t) && node.children.length === 0) {
                        statusTexts.push(t);
                    }
                });
            }

            return {
                linkTitle: parsed.title || null,
                asin: parsed.asin || parsed.ASIN || null,
                statusTexts: Array.from(new Set(statusTexts)).slice(0, 5),
                cardTextExcerpt: short(card ? card.textContent : '', 300),
            };
        });

        return JSON.stringify({ url: location.href, rowCount: rows.length, rows: rows }, null, 2);
    })()
    """;

    /// <summary>
    /// One-off, read-only DOM snapshot of a book's KDP page — buttons (text/visible/disabled),
    /// checkboxes (text/checked/visible), dialog/modal and banner/alert text (visible or not,
    /// flagged either way), any iframes, and a body-text excerpt. Written to
    /// tools/kdp/diagnose-&lt;CODE&gt;-&lt;step&gt;-&lt;timestamp&gt;.json and echoed to stdout.
    /// Exists so a tool that silently stops advancing (e.g. repeated "Save and Continue" clicks
    /// that never leave the Content step) can be diagnosed against the real live DOM instead of
    /// guessed at from the operator log alone. Never clicks or types anything.
    /// </summary>
    public async Task<bool> RunDiagnoseAsync(string nodeCode, string step)
    {
        var detailsUrl = await ResolveDetailsUrlAsync(nodeCode);
        if (detailsUrl == null) return false;
        var url = detailsUrl.Replace("/details", $"/{step}");

        Console.WriteLine($"[diagnose] Navigating to {url}");
        await browser.NavigateAsync(url, TimeSpan.FromSeconds(15));
        // The nav-completed event fires on the shell document; KDP's SPA content renders after.
        await Task.Delay(3000);

        var dump = await browser.EvalAsync(DiagnoseScript, CancellationToken.None);

        var repoRoot = KdpManifestService.FindRepoRoot();
        var outPath = Path.Combine(repoRoot, "tools", "kdp", $"diagnose-{nodeCode}-{step}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        await WriteDumpAsync(outPath, dump);
        Console.WriteLine($"[diagnose] Wrote {outPath}");
        Console.WriteLine(dump);
        return true;
    }

    private const string DiagnoseScript = """
    (function() {
        function isVisible(el) {
            var r = el.getBoundingClientRect();
            return r.width > 0 && r.height > 0;
        }
        function short(s, n) {
            s = (s || '').trim().replace(/\s+/g, ' ');
            return s.length > n ? s.slice(0, n) + '…' : s;
        }

        var buttons = Array.from(document.querySelectorAll('button, input[type=submit], input[type=button], a'))
            .map(function (el) {
                var text = el.tagName === 'INPUT'
                    ? (el.value || '')
                    : (el.textContent || el.getAttribute('aria-label') || el.getAttribute('title') || '');
                return {
                    tag: el.tagName.toLowerCase(),
                    text: short(text, 80),
                    visible: isVisible(el),
                    disabled: !!el.disabled,
                    id: el.id || null,
                };
            })
            .filter(function (b) { return b.text.length > 0; });

        var checkboxes = Array.from(document.querySelectorAll('input[type=checkbox], [role=checkbox]'))
            .map(function (el) {
                var label = el.closest('label');
                return {
                    checked: el.tagName === 'INPUT' ? el.checked : el.getAttribute('aria-checked'),
                    text: short(label ? label.textContent : (el.parentElement ? el.parentElement.textContent : ''), 100),
                    visible: isVisible(el),
                };
            });

        var dialogs = Array.from(document.querySelectorAll('[role="dialog"], [class*="modal" i], [class*="popover" i]'))
            .map(function (el) { return { visible: isVisible(el), text: short(el.textContent, 300) }; });

        var banners = Array.from(document.querySelectorAll(
            '[class*="alert"], [class*="success"], [class*="error"], [class*="banner"], [role="alert"]'
        )).map(function (el) { return { visible: isVisible(el), text: short(el.textContent, 300) }; });

        var iframes = Array.from(document.querySelectorAll('iframe'))
            .map(function (el) { return { src: el.src, title: el.title, visible: isVisible(el) }; });

        var h1 = document.querySelector('h1, h2');

        // Deep-dive on any unchecked box whose nearby text mentions "confirm" — the specific
        // widget blocking Save and Continue on a republish, per live diagnosis 2026-10-04. Dumps
        // outerHTML, computed clickability, and what document.elementFromPoint actually reports
        // at the click coordinate the automation computes, to catch an overlapping element
        // intercepting the click.
        var confirmBoxes = Array.from(document.querySelectorAll('input[type=checkbox], [role=checkbox]'))
            .filter(function (el) {
                var checked = el.tagName === 'INPUT' ? el.checked : el.getAttribute('aria-checked') === 'true';
                if (checked) return false;
                var ctx = (el.closest('div') ? el.closest('div').textContent : '') || '';
                return /confirm/i.test(ctx);
            })
            .map(function (el) {
                // Mirror KdpFormHelpers.LocateNextScript exactly: scroll into view (same call,
                // same options) THEN read the rect — reproducing whatever timing bug (if any)
                // the production code has, rather than a cleaner diagnostic-only measurement.
                var beforeScroll = el.getBoundingClientRect();
                el.scrollIntoView({ block: 'center', inline: 'center' });
                var rSync = el.getBoundingClientRect(); // read immediately, same as production

                var htmlScrollBehavior = getComputedStyle(document.documentElement).scrollBehavior;
                var bodyScrollBehavior = getComputedStyle(document.body).scrollBehavior;

                var cx = rSync.left + rSync.width / 2, cy = rSync.top + rSync.height / 2;
                var atPointSync = document.elementFromPoint(cx, cy);

                // The checkbox div's OWN rect spans the full row, but an icon-only control
                // commonly renders its actual visual/hit target in a narrow child near the
                // start — check whether clicking THAT child's center actually lands on the
                // checkbox (or one of its descendants) instead of the sibling label text.
                var icon = el.querySelector('svg, [class*="icon" i]') || el.firstElementChild;
                var iconHit = null;
                if (icon) {
                    var ir = icon.getBoundingClientRect();
                    var icx = ir.left + ir.width / 2, icy = ir.top + ir.height / 2;
                    var atIcon = document.elementFromPoint(icx, icy);
                    iconHit = {
                        rect: { x: ir.x, y: ir.y, width: ir.width, height: ir.height },
                        elementAtPoint: atIcon ? {
                            tag: atIcon.tagName.toLowerCase(),
                            isSameElement: atIcon === el,
                            isDescendantOfCheckbox: el.contains(atIcon),
                        } : null,
                    };
                }

                return {
                    tag: el.tagName.toLowerCase(),
                    role: el.getAttribute('role'),
                    outerHTML: short(el.outerHTML, 500),
                    rectBeforeScroll: { x: beforeScroll.x, y: beforeScroll.y, width: beforeScroll.width, height: beforeScroll.height },
                    rectImmediatelyAfterScrollIntoView: { x: rSync.x, y: rSync.y, width: rSync.width, height: rSync.height },
                    scrollBehaviorCss: { html: htmlScrollBehavior, body: bodyScrollBehavior },
                    windowScrollY: window.scrollY,
                    visible: isVisible(el),
                    pointerEvents: getComputedStyle(el).pointerEvents,
                    elementAtClickPointImmediatelyAfterScroll: atPointSync ? {
                        tag: atPointSync.tagName.toLowerCase(),
                        isSameElement: atPointSync === el,
                        outerHTML: short(atPointSync.outerHTML, 300),
                    } : null,
                    iconChildHit: iconHit,
                    parentOuterHTML: short(el.parentElement ? el.parentElement.outerHTML : '', 800),
                };
            });

        return JSON.stringify({
            url: location.href,
            title: document.title,
            heading: h1 ? h1.textContent.trim() : null,
            buttons: buttons,
            checkboxes: checkboxes,
            confirmBoxes: confirmBoxes,
            dialogs: dialogs,
            banners: banners,
            iframes: iframes,
            bodyTextExcerpt: short(document.body.innerText, 4000),
        }, null, 2);
    })()
    """;

    public async Task<bool> RunProbeCategoriesAsync(string nodeCode)
    {
        var detailsUrl = await ResolveDetailsUrlAsync(nodeCode);
        if (detailsUrl == null) return false;

        Console.WriteLine($"[probe-categories] Opening categories modal via {nodeCode}'s Details page…");
        var result = await CategoryTreeCrawler.ProbeAsync(browser, detailsUrl, CancellationToken.None);
        Console.WriteLine("[probe-categories] Result:");
        Console.WriteLine(result);

        var repoRoot = KdpManifestService.FindRepoRoot();
        var outPath = Path.Combine(repoRoot, "tools", "kdp", "category-probe.json");
        await WriteDumpAsync(outPath, result);
        Console.WriteLine($"[probe-categories] Wrote {outPath}");
        return true;
    }

    public async Task<string?> ResolveDetailsUrlAsync(string nodeCode)
    {
        await storeReady();
        var title = await services.GetRequiredService<KdpStore>().GetTitleAsync(nodeCode);
        if (string.IsNullOrWhiteSpace(title?.TitleId))
        {
            Console.WriteLine($"Aborted: no titleId recorded for '{nodeCode}' in the KDP store (prose --kdp-store --code {nodeCode}).");
            return null;
        }
        return $"https://kdp.amazon.com/en_US/title-setup/kindle/{title.TitleId}/details";
    }

    /// <summary>
    /// One-off, read-only documentation pass — see <see cref="CategoryTreeCrawler"/>.
    /// Resolves the given NodeCode's titleId from the KDP store purely to have a Details page to
    /// open the Categories modal on; never touches that book's real category assignment (every
    /// visit reloads the page fresh instead of saving). The tree is saved to the KDP store and
    /// exported to tools/kdp/category-tree-&lt;slug&gt;.json (the committed reference copy).
    /// </summary>
    public async Task<bool> RunCrawlCategoriesAsync(string nodeCode, string[] startPath, int? maxDepth)
    {
        var detailsUrl = await ResolveDetailsUrlAsync(nodeCode);
        if (detailsUrl == null) return false;

        var repoRoot = KdpManifestService.FindRepoRoot();
        Console.WriteLine($"[crawl-categories] Starting: {string.Join(" > ", startPath)} (via {nodeCode}'s Details page, never saved, maxDepth={maxDepth?.ToString() ?? "unbounded"})");

        var tree = await CategoryTreeCrawler.CrawlAsync(
            browser, detailsUrl, startPath, msg => Console.WriteLine($"[crawl-categories] {msg}"), CancellationToken.None, maxDepth);

        var slug = string.Join("-", startPath).ToLowerInvariant().Replace(" ", "-").Replace("&", "and");
        var root = JsonSerializer.Deserialize<KdpCategoryNode>(tree.ToJsonString(), KdpJsonTransfer.CategoryTreeJson)!;
        await services.GetRequiredService<KdpStore>().SaveCategoryTreeAsync(new KdpCategoryTree
        {
            Slug = slug,
            StartPath = startPath.ToList(),
            Crawl = new KdpCrawlInfo { Via = nodeCode, MaxDepth = maxDepth, CrawledAt = DateTimeOffset.UtcNow },
            Tree = root,
        });
        var outPath = Path.Combine(repoRoot, "tools", "kdp", $"{KdpJsonTransfer.CategoryTreePrefix}{slug}.json");
        await WriteDumpAsync(outPath, KdpJsonTransfer.RenderCategoryTree(root));
        Console.WriteLine($"[crawl-categories] Done. Saved '{slug}' to the KDP store and exported {outPath}");
        return true;
    }
}
