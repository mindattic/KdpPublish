---
layer: plan
status: living
ticket: KP-T128
---
# KdpPublish: Electron port, callers and inventory

The desk `KdpPublish.exe` (project `KdpPublish/KdpPublish.csproj`: a WPF window holding two WebView2 panes, the control
panel `wwwroot/panel.html` on `https://kdppublish.local/` and the live KDP browser pane under a kit `AddressBar`)
becomes `KdpPublish.Electron.exe` with its backend `resources\backend\KdpPublish.UiHost.exe` (MAT-T732,
`mindattic-agent-standard/docs/ELECTRON-STANDARD.md`). It is a shape-B app: the panel's own HTML/JS moves over during
the shell swap, and the WebView2 messages below become contract calls. The KDP pane becomes a main-process web view
driven over the Bridge (`kdp.*` requests, KP-T119/KP-T120).

Searched on 2026-12-19: the workspace `D:\Projects\MindAttic` with `rg --no-ignore-vcs` (build output, `node_modules`,
ticket dumps, generated portfolio/waterfall docs and `_recovery` scratch left out), `R:\Apps` shortcuts,
`%APPDATA%\MindAttic` and `%LOCALAPPDATA%\MindAttic` (Launcher settings, Scheduler jobs), Auto.GamePlay's TourGroup.

## Callers

| Caller | Where | What it uses | Verdict |
|---|---|---|---|
| Auto.GamePlay TourGroup entry `KdpPublish` | `Auto.GamePlay/tours/mindattic.tourgroup.json:640-661` | `kind: "app"`, `exe: "KdpPublish.exe"`, `args: ["--tour"]`, `softwareRender: true`, stops `▤`, `modal-close`, `🖼` (table below) | **repointed** after the parity check (KP-T112): `kind: "electron"`, `exe: "KdpPublish.Electron.exe"`, `softwareRender` dropped, the two glyph stops renamed to the new ids (a task in Auto.GamePlay, filed with the Release feature KP-T111) |
| Start-menu shortcut `R:\Apps\MindAttic Apps\KdpPublish.lnk` | target `R:\Apps\KdpPublish\KdpPublish.exe`, made by `mindattic-agent-standard/shared/refresh-shortcuts.ps1:64` from run.ps1's `Exe` | the exe name | **kept** on the WPF app until the parity check (KP-T112); regenerated once run.ps1's override says `Exe = 'KdpPublish.Electron.exe'` |
| run.ps1 override | `run.ps1:44` | `Exe = 'KdpPublish.exe'` | **kept** until the parity check (KP-T112), then `Exe = 'KdpPublish.Electron.exe'`. `.agent/publish.json` is `kind: electron` with `beside` `KdpPublish/KdpPublish.csproj`, so a redeploy ships both apps (KP-T123) |
| Auto.WebNav Live Observation (`awn-observe`) | `KdpPublish/MainWindow.xaml.cs:46,91-92,131,153`; `Auto.WebNav/AutoWebNav.WebView2/LiveObservation.cs:44-59`; `Auto.WebNav/docs/overview.md:131` | app name `KdpPublish` in `%LOCALAPPDATA%\MindAttic\AutoWebNav\instances\*.json`, panes `panel` (CDP 9368) and `board` (CDP 9369), window title `KdpPublish - PID: n`, `window.__awnObserve` (`panel.html:344-356`) | **kept**: the UiHost registers the same app and pane names, both panes on the app's one DevTools port (`KdpPane.cs`), and the panel keeps `window.__awnObserve` (`useLiveObservation.ts`). The PID listed is the UiHost's; the window title stays `KdpPublish` (KP-T120) |
| Auto.WebNav session recording | `KdpPublish/MainWindow.xaml.cs:52,187`; `MindAttic.Export/MindAttic.Export/Artifacts/ArtifactWriter.cs:211` | `KdpPublish-session-<stamp>.autowebnav-recording.json` in Downloads | **kept**: `KdpSessionRecording.cs` in the UiHost writes it, same name and format, and keeps less ("The session recording" below; KP-T120) |
| MindAttic.Psst | `KdpPublish/MainWindow.ShelfWatch.cs:250-271` | the app runs `psst` (outbound) unless `KDPPUBLISH_NO_PSST=1` | **kept**: the UiHost runs it, the variable keeps its name |
| KDP store and repo files | `KdpPublish/App.xaml.cs:57`, `MainWindow.xaml.cs:245,324,471` (`KdpManifestService.FindRepoRoot`, `tools/kdp/*.json`) | Prose.Core `KdpStore` (machine-local SQLite) and dumps under the repo's `tools/kdp/` | **kept**: Core code, hosted by the UiHost |
| WebView2 user data | `KdpPublish/MainWindow.xaml.cs:128,150`, `MainWindow.Tour.cs:38-40` | `%LOCALAPPDATA%\MindAttic\KdpPublish\ControlPanelWebView2`, `\WebView2` (the Amazon sign-in), `\TourWebView2` | **kept** for the WPF app until it is deleted. The Electron KDP view uses its own persistent partition, so the owner signs in to KDP once more there; nothing else reads these folders |
| MindAttic.Launcher | `MindAttic.Launcher/MindAttic.Launcher/Services/ProjectCompanionService.cs:75` | a comment naming KdpPublish's deploy layout | **kept**: no code path |
| Convergence.Game run.ps1 | `Convergence.Game/tools/run.ps1:6` | a comment naming KdpPublish's run.ps1 as a model | **kept**: no code path |
| mindattic.com project page | `MindAttic.Web/mindattic.com/projects/projects.json:212-217`, `projects/kdppublish/index.htm` | title and GitHub link, no exe | **kept** |

Not found anywhere: named pipes, mutexes (WPF allows several desks; Electron adds the kit's single-instance lock, and
a second `KdpPublish.Electron.exe CODE1,CODE2` starts no pass in the first and says so), an `x://` protocol, app-bus source names,
MindAttic.Scheduler jobs, Orchestrator or live Launcher settings entries. No **shim** is needed: no compiled binary
names `KdpPublish.exe`.

## Command-line switches

Core's `LaunchMode` parses them for both apps, and each opens the window in a mode; none is headless. In Electron
(KP-T121) Main starts the UiHost with them, without Chromium's own switches (`src/main/launchArgs.ts`), and asks it to run
the mode with `kdppublish.launch.run` (`LaunchRunner`) once the KDP page is attached.

| Mode | On KDP | On this computer | Exit |
|---|---|---|---|
| `CODE1,CODE2` | **publishes and republishes** the signed-off books among them | KDP store, run log | stays open |
| `--diagnose`, `--scan-bookshelf`, `--probe-categories` | reads | a file in `tools/kdp` | WPF stays open; Electron closes with 0 once the file is written |
| `--crawl-categories` | reads; opens the Categories modal and picks in it, never saves | the KDP store's category tree and a file in `tools/kdp` | as above |
| `--tour` | never connects | nothing | stays open |
| none, or a switch that isn't known | reads the bookshelf | | stays open |

- **Once per launch:** Main asks one time, whatever comes of it. A restarted UiHost has the same arguments but isn't
  asked; a UiHost left over from an earlier launch refuses.
- **A second launch** runs nothing in the open desk: a message says to close it first. In WPF each launch had its own window.
- **Unknown switches:** the WPF app took a first argument it didn't know as book codes, so `MXG,--diagnose` published
  MXG. Now any switch that isn't known, or that follows a code list, starts nothing, and the panel log says why (both apps).
- **`--tour` anywhere** on the line turns every other mode off.

| Switch | Where | What it does | Electron |
|---|---|---|---|
| `--tour` | `App.xaml.cs:51-55`, `MainWindow.Tour.cs` | five sample books, the KDP pane shows a local "Demo mode" page, every action but cover preview is disabled; never connects to KDP | `launchInfo().tour`, `MINDATTIC_TOUR=1` for the UiHost, which serves the same sample books (KP-T124 stays green) |
| `CODE1,CODE2` (argv[0]) | `App.xaml.cs:110-111`, `MainWindow.xaml.cs:538-552` | auto-runs the sequential pass for those codes once the manifest loads | forwarded |
| `--diagnose <CODE> [details\|content\|pricing]` | `App.xaml.cs:85-90` | read-only DOM snapshot of a book's KDP page to `tools/kdp/diagnose-*.json` | forwarded |
| `--scan-bookshelf` | `App.xaml.cs:98-102` | reads every bookshelf row's real status to `tools/kdp/bookshelf-scan-*.json` | forwarded |
| `--crawl-categories <CODE> [maxDepth] <level0> [level1 ...]` | `App.xaml.cs:65-73` | read-only walk of KDP's Categories modal, saved to the store and `tools/kdp/category-tree-<slug>.json` | forwarded |
| `--probe-categories <CODE>` | `App.xaml.cs:74-78` | read-only probe of the Categories modal | forwarded |

Environment: `KDPPUBLISH_NO_PSST=1` (`MainWindow.ShelfWatch.cs:254`). Debug-only keys: F11 panel dev tools, F10 KDP
pane dev tools (`MainWindow.xaml.cs:113-117`); Electron's dev build has its own.

## Ids a tour names

The panel is already HTML (`KdpPublish/wwwroot/panel.html`), so its ids carry over as they are. The two glyph-only
row buttons have no id and are clicked by their glyph text; they get stable ids.

| Stop | Element | Kept as |
|---|---|---|
| `▤` | first row's notes button (`panel.html:199-203`, text `▤`, title `View description.txt`, no id) | new id `notes-<CODE>` per row (tour stop `notes-LTH`); accessible name `View description.txt` |
| `🖼` | first row's cover button (`panel.html:204-208`, text `🖼`, title `Preview cover.jpg`, no id) | new id `cover-<CODE>` per row (tour stop `cover-LTH`); accessible name `Preview cover.jpg` |
| `modal-close` | `#modal-close` (`panel.html:49`) | same id |

Other ids the script uses and that stay: `counts`, `shelf-checked`, `creation-limit`, `loading`, `main-body`,
`btn-import-json`, `btn-export-json`, `rows`, `btn-start`, `log`, `modal-backdrop`, `modal-title`, `modal-body`.
The KDP pane's `BoardAddressBar` (`MainWindow.xaml:26`) is a kit `AddressBar`; no stop, test or doc names it or
`ControlPanel` / `KdpBrowser`.

## Windows and views

| File | Lines | Notes |
|---|---|---|
| `KdpPublish/MainWindow.xaml` | 34 | two columns: `ControlPanel` WebView2 (560 px) and the KDP pane (`BoardAddressBar` over `KdpBrowser`); title `KdpPublish` (shown as `KdpPublish - PID: n`), `Width="1600" Height="1400"`, `Left="0" Top="0"`, no min size |
| `KdpPublish/App.xaml` | 11 | merges `MindAttic.Components.Wpf` `Theme.xaml` |
| `KdpPublish/wwwroot/panel.html` | 362 | header counts and shelf check, creation-limit banner, Import/Export JSON, the checklist table, Run Sequential Pass, log, notes/cover modal |
| `KdpPublish/wwwroot/app.css` | 145 | own styles; moves to the kit's CSS class contract and tokens |

`createApp({ window: { width: 1600, height: 1400 } })`, title `KdpPublish`. WPF sets no minimum, so none is set; the
panel column stays 560 px wide beside the KDP view.

## Panel to host messages (become contract calls)

The panel posts `{ action, ... }` with `window.chrome.webview.postMessage` (`panel.html:62`); `OnControlPanelMessage`
(`MainWindow.xaml.cs:522-582`) dispatches them, or `OnTourMessageAsync` (`MainWindow.Tour.cs:60`) in `--tour`.

| `action` | Sent from | Payload | Host side |
|---|---|---|---|
| `ready` | `panel.html:358` | none | opens the store, pushes the manifest, starts a command-line auto-run |
| `run-pass` | `panel.html:262` | none | `RunReconcilePassAsync` (`:890`) |
| `mark-unpublished` | `panel.html:119` | `codes` | `MarkUnpublishedAsync` (`:1022`) |
| `get-cover` | `panel.html:294` | `code` | `SendCoverImageAsync` (`:865`) |
| `sign-off`, `hold` | `panel.html:145` | `codes` | `SetSignOffAsync` (`:604`) |
| `import-json` | `panel.html:256` | none | `ImportJsonAsync` (`:615`) |
| `export-json` | `panel.html:259` | none | `ExportJsonAsync` (`:625`) |

## Host to panel calls (become state, results and events)

The host runs `window.ssPanel.<fn>(...)` through `TryExecuteScriptAsync` (`MainWindow.xaml.cs:838`).

| Function | Pushed from | Becomes |
|---|---|---|
| `onManifest(json)` | `MainWindow.xaml.cs:823`, `MainWindow.Tour.cs:84` | state path `kdppublish.manifest` |
| `onLog(line)` | `MainWindow.xaml.cs:1044`, `MainWindow.Tour.cs:85,96` | state path `kdppublish.log` (appended) |
| `onRunState(bool)` | `MainWindow.xaml.cs:1048` | state path `kdppublish.run` |
| `onShelfChecked(text)` | `MainWindow.ShelfWatch.cs:162-163` | state path `kdppublish.shelf` |
| `onCreationLimit(text)` | `MainWindow.CreationLimit.cs:141-142` | state path `kdppublish.limit` |
| `onTour()` | `MainWindow.Tour.cs:83` | dropped: the renderer reads `launchInfo().tour` |
| `onCoverImage(code, dataUri)` | `MainWindow.xaml.cs:880`, `MainWindow.Tour.cs:91-92` | the result of the cover call |

## The KDP pane over the Bridge

`src/KdpPublish.Electron/contract.ts` (KP-T99) declares the calls and state paths above. The Bridge protocol has no
host-to-Main requests, so the planned `kdp.navigate` / `kdp.url` requests to Main are not in the contract: the UiHost
drives the KDP view over CDP (KP-T120), publishes its address and lock as state path `kdppublish.kdp`. The pane is
the kit's `EmbeddedBrowser` (KP-T118): Main owns the page (`createApp({ browsers: { kdp } })`, partition `persist:kdp`),
keeps it over the right column, and its address bar navigates it directly. The bar refuses while `kdppublish.kdp` has a
`blockedReason`: a run or a bookshelf scan, as the WPF `AddressBar.NavigationGuard` (`MainWindow.xaml.cs:70-73,155-157`).
The host republishes it when the page is attached or closes, moves or loads, and when a run or a scan starts or ends.

A page that asks for a new window gets it in the pane, and its alerts, confirms and leave-page questions are answered OK
and logged by Main (`popups: "pane"`, `dialogs: "accept"`), as the WPF pane's `NewWindowRequested` and
`ScriptDialogOpening` handlers. A tour never opens the page.

## DevTools port (KP-T120)

The UiHost drives the KDP page over Chromium's DevTools port (CDP), so `KdpPublish.Electron` **has the port open for the
whole run**: Chromium can only open it at startup.

- **Port:** 9369 (the WPF KDP pane's), or a free one when another program has it (`src/main/debugPort.ts`). A
  `--remote-debugging-port` on the command line wins. A tour opens none and drives nothing.
- **Reach:** 127.0.0.1 only. `--remote-allow-origins` is never set, so Chromium refuses a WebSocket from a web page
  (403). It has no password: any program on this computer can reach the KDP page, signed in as the owner, and the app's
  own page. The WPF app is as open, on 9368 and 9369.
- **Which page:** Main names the page by its target id and the port (`kdppublish.kdp.opened`, `src/main/kdpPage.ts`)
  when it opens and when a UiHost connects. `KdpPane` attaches to that id only, never by address or by "the first page".
  When the port or the page isn't there the panel log says why, the desk has no browser, so no run starts, and Main
  tries again every 10 seconds.
- **One view, one page:** when the page closes every call of that view fails, so a run stops rather than carry on in a
  page that replaced it.
- **One thing at a time:** `DeskThread` runs the desk's work one piece at a time, as the WPF window's UI thread did.

### The session recording

AutoWebNav's `SessionRecording` picks its page by address and needs the WebView2 package, so the UiHost has its own over
the same recorder script, step builder and file format.

| | WPF | Electron |
|---|---|---|
| Cookies, page contents | never | never |
| Password fields | masked | masked |
| Amazon's sign-in pages: email, one-time codes, clicks | recorded | only that the page went to that site |
| Addresses | whole, with sign-in tokens in the query | KDP's without query and fragment; other sites' name only |
| Typed and picked values on KDP | recorded | only on the bookshelf and `title-setup` pages; masked elsewhere (account, bank, tax) |
