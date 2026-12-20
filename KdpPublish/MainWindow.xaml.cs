using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using AutoWebNav;
using AutoWebNav.WebView2;
using KdpPublish.Core;
using Microsoft.Web.WebView2.Core;

namespace KdpPublish;

/// <summary>
/// Both panes are plain WebView2 + vanilla JS. The control panel (wwwroot/panel.html) was
/// originally BlazorWebView + Razor components, but that combination had an unresolved click/
/// interactivity bug in this hosting setup — extensively diagnosed (SDK choice, package version
/// alignment, TFM/WinRT projections, stale WebView2 profile cache, window-resize "airspace",
/// running two WebView2-based controls in one window, the Razor source generator flag, and
/// finally `autostart="false"` matching the official MAUI Blazor Hybrid template — none of it
/// fixed it, and the last one broke rendering entirely). A raw HTML button with a plain
/// `onclick` in the exact same page worked instantly, proving the bug was specific to Blazor's
/// own event delegation, not the WebView2/WPF hosting. Plain WebView2 + vanilla JS is the
/// pattern already proven twice elsewhere in this app (this file's KdpBrowser pane, and the
/// browser-extension sidebar's kdp-panel.template.js) — using it here too instead of continuing
/// to chase the Blazor bug.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>The manifest, bookshelf ground truth, sign-off, covers and JSON import/export
    /// (KdpPublish.Core); this window shows what it raises.</summary>
    private readonly PublishingDesk desk = new(App.Services, () => App.StoreReady);
    private WebView2KdpBrowser? kdpBrowser;
    /// <summary>Live Observation (AutoWebNav): a CDP port per pane, registered with this PID in
    /// %LocalAppData%\MindAttic\AutoWebNav\instances, so awn-observe (AutoWebNav/tools) can attach
    /// to this running instance and report what it is doing. See README "Observing a live run".</summary>
    private readonly LiveObservation observation = new("KdpPublish");

    /// <summary>Always-on Spectator Mode (AutoWebNav): everything that happens in the KDP pane —
    /// the person's clicks and the automation's — is saved to Downloads as
    /// KdpPublish-session-&lt;timestamp&gt;.autowebnav-recording.json, rewritten as it goes and a final
    /// time when the window closes. Replaced the old Spectator Mode button.</summary>
    private readonly SessionRecording sessionRecording = new("KdpPublish");

    /// <summary>Gates the board address bar's Back/Forward/Reload/typed-navigate/Home — nothing
    /// else stops a manual navigation from racing an in-flight reconciliation run or the idle
    /// bookshelf scan.</summary>
    private string? NavigationBlockReason =>
        desk.IsRunning ? "Navigation is locked while a reconciliation run is in progress."
        : desk.ShelfScanBusy ? "Navigation is locked while the bookshelf is being scanned."
        : null;

    private readonly HashSet<string>? autoRunCodes;
    private bool autoRunTriggered;
    private readonly LaunchMode mode;
    private readonly bool tour;

    /// <summary>Preferred CDP ports (LiveObservation falls back to a free one if taken, and the
    /// registry always records the real one). Distinct from JobHunt's 9366/9367 and Automata's
    /// 9370/9371.</summary>
    private const int PanelDebugPort = 9368;
    private const int BoardDebugPort = 9369;

    public MainWindow(LaunchMode mode)
    {
        InitializeComponent();
        this.mode = mode;
        tour = mode.Tour;
        autoRunCodes = mode.AutoRunCodes?.ToHashSet();

        desk.Log += line => _ = ShowLogAsync(line);
        desk.Changed += slice => _ = OnDeskChangedAsync(slice);

        // "KdpPublish - PID: n" — which running instance an observer is attached to, at a glance.
        Title = observation.WindowTitle;
        Closed += (_, _) =>
        {
            sessionRecording.Dispose();   // final write of the session recording to Downloads
            observation.Dispose();        // leave the instance registry
        };

#if DEBUG
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) ControlPanel.CoreWebView2?.OpenDevToolsWindow();
            if (e.Key == Key.F10) KdpBrowser.CoreWebView2?.OpenDevToolsWindow();
        };
#endif

        _ = InitializeControlPanelAsync();
        _ = tour ? InitializeKdpBrowserTourAsync() : InitializeKdpBrowserAsync();
    }

    private async Task InitializeControlPanelAsync()
    {
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MindAttic", "KdpPublish", "ControlPanelWebView2");
        Directory.CreateDirectory(userDataFolder);

        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder, options: observation.OptionsFor("panel", PanelDebugPort));
        await ControlPanel.EnsureCoreWebView2Async(env);

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        ControlPanel.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "kdppublish.local", wwwroot, CoreWebView2HostResourceAccessKind.Allow);
        ControlPanel.CoreWebView2.WebMessageReceived += OnControlPanelMessage;
        ControlPanel.CoreWebView2.Navigate("https://kdppublish.local/panel.html");
    }

    /// <summary>
    /// A dedicated user-data folder (separate from any installed Chrome/Edge profile) means the
    /// Amazon login persists across app restarts without touching the user's regular browser
    /// profile at all — first run needs a real login, every run after that doesn't.
    /// </summary>
    private async Task InitializeKdpBrowserAsync()
    {
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MindAttic", "KdpPublish", "WebView2");
        Directory.CreateDirectory(userDataFolder);

        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder, options: observation.OptionsFor("board", BoardDebugPort));
        await KdpBrowser.EnsureCoreWebView2Async(env);

        BoardAddressBar.Attach(KdpBrowser.CoreWebView2);
        BoardAddressBar.NavigationGuard = _ => NavigationBlockReason;
        BoardAddressBar.NavigationBlocked += (_, e) => _ = PostLogAsync($"⚠ {e.Reason}");

        // Any "open in new window" request (target="_blank", window.open(), etc.) redirects
        // back into this same pane instead of spawning an untracked standalone popup window —
        // confirmed live: KDP's page opened one of these mid-run (a CreateSpace-transfer link),
        // and by default WebView2 falls back to a separate top-level msedgewebview2 window that
        // neither this app nor the operator loop has any visibility into or control over.
        KdpBrowser.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            KdpBrowser.CoreWebView2.Navigate(args.Uri);
        };

        // Any native alert()/confirm()/beforeunload dialog the KDP page raises would otherwise
        // show as an unattended modal on top of this pane with nobody to click it — and every
        // ExecuteScriptAsync/CDP call the tools issue afterward hangs forever waiting for the
        // blocked renderer, with no timeout anywhere to break it. Confirmed as the real cause of
        // a full-sweep run silently freezing at 0% CPU for 100+ minutes (still "Responding" per
        // Windows since the WPF message pump itself was never blocked, only the renderer's JS
        // thread was). Auto-accepting keeps the automation's own "fully unattended through
        // Publish" design intact instead of depending on a human happening to notice and click it.
        KdpBrowser.CoreWebView2.ScriptDialogOpening += (_, args) =>
        {
            _ = PostLogAsync($"⚠ KDP page raised a {args.Kind} dialog: \"{args.Message}\" — auto-accepting.");
            args.Accept();
        };

        // Always-on session recording of this pane (installToolkit: the KDP pane's own surface
        // doesn't install AutoWebNav's fingerprinting toolkit, and the recorder needs it).
        await sessionRecording.AttachAsync("board", KdpBrowser.CoreWebView2, installToolkit: true);

        // Every idle visit to the bookshelf: 50 rows per page, then read each ebook's real status
        // off it for the table. Never during a run — the operator searches this same page.
        KdpBrowser.CoreWebView2.NavigationCompleted += async (_, args) =>
        {
            if (args.IsSuccess && KdpBrowser.CoreWebView2.Source.Contains("/bookshelf", StringComparison.OrdinalIgnoreCase))
                await RefreshShelfAsync();
        };

        KdpBrowser.CoreWebView2.Navigate("https://kdp.amazon.com/en_US/bookshelf");

        kdpBrowser = new WebView2KdpBrowser(KdpBrowser.CoreWebView2);
        desk.Browser = kdpBrowser;
        // The normal interactive/auto-run window only; the diagnostic modes drive the pane themselves.
        if (mode.IsDiagnostic)
            _ = new DeskDiagnostics(App.Services, () => App.StoreReady, kdpBrowser).RunAsync(mode);
        else
            _ = desk.StartShelfWatchAsync();
    }

    private async void OnControlPanelMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        JsonNode? msg;
        try { msg = JsonNode.Parse(args.WebMessageAsJson); }
        catch { return; }
        var action = msg?["action"]?.GetValue<string>();

        try
        {
            if (tour)
            {
                await OnTourMessageAsync(action, msg);
                return;
            }
            switch (action)
            {
                case "ready":
                    await desk.EnsureStoreAsync();
                    await desk.RefreshManifestAsync();
                    if (autoRunCodes != null && !autoRunTriggered)
                    {
                        autoRunTriggered = true;
                        await PostLogAsync($"Auto-run requested via command line: {string.Join(", ", autoRunCodes)}");
                        // The control panel (this message) and the KDP browser pane initialize
                        // concurrently — the panel usually finishes first, so give the KDP pane
                        // (navigate to bookshelf + WebView2 env creation) a little room to catch
                        // up rather than aborting on a kdpBrowser==null race.
                        for (var i = 0; i < 50 && kdpBrowser == null; i++)
                            await Task.Delay(200);
                        _ = desk.RunReconcilePassAsync(autoRunCodes);
                    }
                    break;
                case "run-pass":
                    _ = desk.RunReconcilePassAsync();
                    break;
                case "mark-unpublished":
                    var unpublishCodes = msg!["codes"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet();
                    await desk.MarkUnpublishedAsync(unpublishCodes);
                    break;
                case "get-cover":
                    var coverCode = msg!["code"]!.GetValue<string>();
                    await SendCoverImageAsync(coverCode);
                    break;
                case "sign-off":
                case "hold":
                    var gateCodes = msg!["codes"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet();
                    await desk.SetSignOffAsync(gateCodes, ready: action == "sign-off");
                    break;
                case "import-json":
                    await desk.ImportJsonAsync();
                    break;
                case "export-json":
                    await desk.ExportJsonAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            await PostLogAsync($"⚠ Control panel message '{action}' failed: {ex.Message}");
        }
    }

    /// <summary>
    /// On an idle bookshelf visit: switch to 50 rows per page (so nearly every book is on one
    /// page), then read each ebook row's real status and refresh the table from it. Skipped while a
    /// run is active — the operator searches this same page and must not have it changed under it.
    /// </summary>
    private async Task RefreshShelfAsync()
    {
        if (kdpBrowser == null || desk.IsRunning || desk.ShelfScanBusy) return;
        desk.ShelfScanBusy = true;
        try
        {
            await Task.Delay(1500);   // the bookshelf table renders after NavigationCompleted
            if (desk.IsRunning) return;
            if (await EnsureFiftyPerPageAsync()) await Task.Delay(3500);
            if (desk.IsRunning) return;
            if (await ScanShelfAsync()) await desk.RefreshManifestAsync();
        }
        catch (Exception ex)
        {
            await PostLogAsync($"⚠ Bookshelf read failed: {ex.Message}");
        }
        finally { desk.ShelfScanBusy = false; }
    }

    /// <summary>True when it changed the page size (the table then reloads). Opening the AUI
    /// dropdown first is what makes its option links clickable — confirmed live 2026-10-04.</summary>
    private async Task<bool> EnsureFiftyPerPageAsync()
    {
        // The pager renders well after NavigationCompleted on a cold start — confirmed live: at a
        // fixed 1.5 s it wasn't there yet and the step silently did nothing. Wait for it.
        for (var i = 0; i < 20; i++)
        {
            // A run can start mid-wait (RefreshShelfAsync only checks between steps); the operator
            // drives this same page, so never change its page size under it.
            if (desk.IsRunning) return false;
            var present = await kdpBrowser!.EvalAsync(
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
            if (desk.IsRunning) return false;
            var result = await kdpBrowser!.EvalAsync(SetFifty, CancellationToken.None);
            if (result.Contains("done")) return attempt > 0;
            if (result.Contains("missing")) return false;
            await Task.Delay(1500);
            var now = await kdpBrowser.EvalAsync(
                "(document.getElementById('refreshedbookshelftable-records-per-page-dropdown') || {}).textContent || ''", CancellationToken.None);
            if (now.Contains("50 Per Page"))
            {
                await PostLogAsync("Bookshelf set to 50 per page.");
                return true;
            }
        }
        await PostLogAsync("⚠ Couldn't switch the bookshelf to 50 per page — reading the rows that are showing.");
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
        // One parser for this and the once-a-minute background read (PublishingDesk.ShelfWatch.cs).
        // It walks each title set, so rows without edit links (In review, Publishing) count too.
        var rows = await desk.ReadLiveShelfAsync();
        if (rows.Count == 0) return false;
        desk.ApplyShelfRows(rows);
        desk.MarkShelfChecked();
        await PostLogAsync($"Read {rows.Count} ebook(s) off the KDP bookshelf: {rows.Count(r => r.Label == "Live")} Live, " +
                           $"{rows.Count(r => r.Label == "Draft")} Draft, {rows.Count(r => r.Label is not ("Live" or "Draft"))} other.");
        return true;
    }

    /// <summary>Shows a slice the desk changed: the manifest table, the creation-limit banner, the
    /// run state or when KDP was last checked.</summary>
    private Task OnDeskChangedAsync(string slice) => slice switch
    {
        // json becomes a JS string ARGUMENT here — encode it as a JS string literal (the page's
        // onManifest does JSON.parse on it), not inline it as a JS object literal.
        PublishingDesk.ManifestSlice => TryExecuteScriptAsync(ControlPanel.CoreWebView2,
            $"window.ssPanel.onManifest({JsonSerializer.Serialize(desk.ManifestRows.ToJsonString())})"),
        PublishingDesk.LimitSlice => TryExecuteScriptAsync(ControlPanel.CoreWebView2,
            $"window.ssPanel.onCreationLimit && window.ssPanel.onCreationLimit({JsonSerializer.Serialize(desk.CreationLimit.Banner())})"),
        PublishingDesk.RunStateSlice => TryExecuteScriptAsync(ControlPanel.CoreWebView2,
            $"window.ssPanel.onRunState({(desk.IsRunning ? "true" : "false")})"),
        PublishingDesk.ShelfCheckedSlice => TryExecuteScriptAsync(ControlPanel.CoreWebView2,
            $"window.ssPanel.onShelfChecked && window.ssPanel.onShelfChecked({JsonSerializer.Serialize(desk.ShelfCheckedText)})"),
        _ => Task.CompletedTask,
    };

    /// <summary>
    /// A hung/orphaned WebView2 browser process (e.g. left behind by a previously force-killed
    /// run — the failure mode that motivated this) can make <c>ExecuteScriptAsync</c> block
    /// forever with zero exception and zero log output, silently freezing an entire automated
    /// run behind a "Running..." button that never clears. Every UI-update call on the run path
    /// goes through this instead of a raw <c>ExecuteScriptAsync</c> so a stuck script call can
    /// never again block progress or hide what happened — it degrades to a console warning and
    /// lets the caller continue.
    /// </summary>
    private static async Task<bool> TryExecuteScriptAsync(CoreWebView2 webView, string script, int timeoutMs = 8000)
    {
        try
        {
            var scriptTask = webView.ExecuteScriptAsync(script);
            var winner = await Task.WhenAny(scriptTask, Task.Delay(timeoutMs));
            if (winner != scriptTask)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠ WebView2 ExecuteScriptAsync timed out after {timeoutMs}ms — continuing without UI update (panel display only; the run itself is unaffected).");
                return false;
            }
            await scriptTask; // observe/propagate a real script exception, if any
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠ WebView2 ExecuteScriptAsync failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>The panel's per-row cover preview, sent as a base64 data URI.</summary>
    private async Task SendCoverImageAsync(string code)
    {
        var bytes = await desk.GetCoverAsync(code);
        string? dataUri = bytes == null ? null : $"data:image/jpeg;base64,{Convert.ToBase64String(bytes)}";
        var jsCode = JsonSerializer.Serialize(code);
        var jsData = JsonSerializer.Serialize(dataUri);
        await ControlPanel.CoreWebView2.ExecuteScriptAsync($"window.ssPanel.onCoverImage({jsCode}, {jsData})");
    }

    /// <summary>A line of this window's own for the panel log; the desk mirrors it to the run log
    /// while a pass runs and raises it back through <see cref="ShowLogAsync"/>.</summary>
    private Task PostLogAsync(string line)
    {
        desk.Post(line);
        return Task.CompletedTask;
    }

    private async Task ShowLogAsync(string line)
    {
        var stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
        Console.WriteLine(stamped);
        var jsArg = JsonSerializer.Serialize(stamped);
        await TryExecuteScriptAsync(ControlPanel.CoreWebView2, $"window.ssPanel.onLog({jsArg})");
    }
}
