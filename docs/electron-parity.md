---
layer: plan
status: living
ticket: KP-T114
---
# KdpPublish: WPF to Electron parity record

One row per behaviour of the WPF desk (`KdpPublish.exe`). The owner fills **Result** during a real pass with
`KdpPublish.Electron.exe`. Until it is signed off, `run.ps1` keeps starting the WPF app (SPEC.md, "Electron app").

**The "Electron code" column was read, not run.** Neither app was started and KDP was not touched to write it.

| Value | Meaning |
|---|---|
| Yes | The Electron code does the same. |
| Differs | It does it another way; the row says how. |
| Gap | It is missing or worse; the row names the ticket. |
| Shared | Both apps run the same `src/KdpPublish.Core` code. |

Sources: `MainWindow.xaml`, `MainWindow.xaml.cs`, `MainWindow.Tour.cs`, `wwwroot/panel.html`, `App.xaml.cs` and
`WebView2KdpBrowser.cs`, all under `KdpPublish/`.

## How to sign off

1. Close the WPF app, run `/release` (or `.\run.ps1 -Redeploy`), and open `R:\Apps\KdpPublish\KdpPublish.Electron.exe`.
2. Sign in to KDP. The Electron app keeps its own sign-in, apart from the WPF app's.
3. Do a real publishing pass, and write `pass`, `fail` or `n/a` in **Result** on each row. Note what failed under
   [Notes from the pass](#notes-from-the-pass).
4. For the launch-mode rows, start the exe with the switch. `KdpPublish.Electron.exe CODE1,CODE2` publishes.
5. Fill in [Sign-off](#sign-off). Then `run.ps1`'s `$Override` changes to `Exe = 'KdpPublish.Electron.exe'`, with
   `KdpPublish.exe` still in the menu (KP-T114).

## Window and start-up

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 1 | A 560 px control panel beside the KDP page, which has an address bar over it | Yes | |
| 2 | Opens at 1600 x 1400 at the screen's top left, every time | Differs: top left the first time, then where it was last | |
| 3 | The window title is `KdpPublish - PID: n` | Differs: the title is `KdpPublish` | |
| 4 | Each launch opens its own window | Differs: a second launch brings the open one forward, and says so if it had a switch | |
| 5 | The KDP store is migrated, and imported on first run, while the window opens; the log gives its path and counts, or why it failed | Shared | |
| 6 | A spinner and `— tracked` until the book list has loaded | Gap (KP-T134): `0 tracked` and an empty table | |
| 7 | The KDP page opens on the bookshelf, and the Amazon sign-in lasts across restarts | Yes, in its own profile | |
| 8 | A tour never opens the store; the diagnostic and tour modes start no bookshelf watch | Yes | |

## Header, banner, import and export

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 9 | `n tracked` | Yes | |
| 10 | When KDP's bookshelf was last checked, with a tooltip | Yes | |
| 11 | A banner while KDP's weekly title-creation limit is in force, with the reset time | Yes | |
| 12 | Import JSON merges `tools/kdp` into the KDP store | Differs: asks for the folder first; cancelling does nothing | |
| 13 | Export JSON writes to a new folder under `%LocalAppData%\MindAttic\Prose\kdp-export` | Differs: asks where, offering `kdp-export-<stamp>` | |

## Book table

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 14 | Books grouped by universe (GLMZ, SCRY, SOURCE, EPIC, then others by name), each group with its count | Yes | |
| 15 | Columns: sign-off, code, notes and cover, version, status, last published | Yes | |
| 16 | Held but live: a warning button that marks the book unpublished | Yes | |
| 17 | Confirmed published: a read-only tick, its tooltip saying whether this run checked it | Yes | |
| 18 | Otherwise a toggle that signs the book off or holds it | Yes | |
| 19 | The code's tooltip is the title, plus "not signed off, will be skipped" | Yes | |
| 20 | `vA < vB` only when the published version is behind; the tooltip names the last published file | Yes | |
| 21 | A status pill with a glyph and colour; the tooltip gives the bookshelf's label and the note | Yes, in the kit's colours | |
| 22 | Last published in local time as `2026-10-04 04:28 PM`; the tooltip is the stored value | Yes | |
| 23 | The notes button shows `description.txt`, or says there is none | Yes; Esc closes it too | |
| 24 | The cover button shows `cover.jpg`, "Loading…" first, or says there is none; a late answer for another book is dropped | Yes; Esc closes it too | |

## Run, log and errors

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 25 | Run Sequential Pass, disabled and reading "Running…" during a run, and disabled with no books | Yes | |
| 26 | The pass itself: reads each live file, republishes what is behind, publishes what is signed off | Shared | |
| 27 | At KDP's title limit, the book stops and books needing a new title are skipped until the reset | Shared | |
| 28 | Status changes and run results are logged and pushed through `psst`, unless `KDPPUBLISH_NO_PSST=1` | Shared | |
| 29 | Log lines stamped `[HH:mm:ss]`, copied to the run log during a pass | Yes | |
| 30 | The log jumps to every new line | Differs: follows the newest line until you scroll up | |
| 31 | A panel action that fails is written to the log | Differs: the error shows by the control or row, not in the log | |

## KDP page

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 32 | Address bar: back, forward, reload, Home and a typed address | Yes | |
| 33 | The bar is locked during a run or a bookshelf scan, and a blocked try is written to the log | Differs: locked, and the reason shows at the bar, not in the log | |
| 34 | A new window or tab opens in the same page | Yes; only web addresses | |
| 35 | The page's alerts and confirms are answered OK | Yes | |
| 36 | Each answered dialog's kind and message are written to the log | Gap (KP-T135): only the kind, in Main's own log file | |
| 37 | Each visit to the bookshelf with no run going shows 50 rows and reads every book's real status | Yes | |
| 38 | The bookshelf is re-read every minute with no run going, and after a run | Shared | |
| 39 | A run can load pages, run scripts and await them, click, type and attach files without a file dialog | Differs: the same calls over the app's DevTools port; only a real pass proves them | |

## Observing and recording

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 40 | `awn-observe status kdp` finds the app's `panel` and `board` panes and reports run state, counts and log | Differs: both panes on one port, under the UiHost's PID | |
| 41 | The KDP page session is recorded to Downloads, and written a last time on close | Differs: keeps less (no sign-in page contents; values only on bookshelf and book pages) | |
| 42 | Debug build only: F11 and F10 open the two panes' developer tools | No such keys in the Electron code | |
| 43 | Debug build only: unhandled errors go to `%TEMP%\kdppublish-error.log` | Differs: the app's and the UiHost's own logs | |

## Launch modes

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 44 | `CODE1,CODE2` starts the pass on those books once the list has loaded | Yes; once per launch, after the KDP page is attached | |
| 45 | `--diagnose <CODE> [details\|content\|pricing]` writes a read-only page snapshot to `tools/kdp` | Differs: closes itself once the file is written | |
| 46 | `--scan-bookshelf` writes every row's status to `tools/kdp` | Differs: closes itself once the file is written | |
| 47 | `--probe-categories <CODE>` and `--crawl-categories <CODE> [maxDepth] <level0> …` read the Categories modal | Differs: close themselves once done | |
| 48 | A switch it does not know starts nothing, and the log says why | Shared | |

## Demo mode (`--tour`)

| # | WPF behaviour | Electron code (read, not run) | Result |
|---|---|---|---|
| 49 | Five sample books with covers and notes; never connects to KDP | Yes | |
| 50 | The KDP side says "Demo mode" | Yes; no page is created | |
| 51 | Sign-off, hold, mark unpublished, run, import and export are disabled; notes and cover work | Yes | |
| 52 | The header and log say it is demo mode | Yes | |

## Notes from the pass

_None yet._

## Sign-off

| Owner | Date | Verdict |
|---|---|---|
| | | |
