---
codex: 1
project: KdpPublish
code: KP
layer: stories
status: living
updated: 2026-10-12
---
<!-- GENERATED from MindAttic.Tickets/data/Tickets.db by `tickets db render`. Do not edit: this file is rewritten from the database; change stories and tickets with the tickets CLI. -->

# KdpPublish — User Stories
> ✅ done (shipped & tested) · 🟡 partial · ⬜ planned. Every ✅ cites the test.

## Priority backlog
_Nothing recorded yet._

## Tickets
> Permanent log of every change and fix — this repo's ticket system. Rows are append-only: never
> delete or reword one; only move its Status (open → closed / wont-do) and fill in Ref. Status is
> a word, not a glyph, so tickets don't count toward the story index. Keep this section last.

| ID | Date | Type | Status | Summary | Ref |
|---|---|---|---|---|---|
| KP-T1 | 2026-10-12 | docs | closed | Start the permanent ticket log in USER_STORIES.md | — |
| KP-T2 | 2026-10-13 | fix | closed | Repo-root deploy.ps1 (rebuild only when changed, -Force/-Launch), deploy.bat replaces launch.bat, legacy deploy files removed | deploy.ps1 |
| KP-T3 | 2026-10-13 | feature | wont-do | Move to MindAttic.Components.Wpf 5.0.0 and turn on McWindow.DarkTitleBar for its windows | portfolio reset: superseded, already on MindAttic.Components.Wpf 19.0.0 (2c76a52) |
| KP-T4 | 2026-10-14 | chore | open | NUnit tests for bookshelf status mapping: extract MainWindow.StatusFromShelf/ShelfRowFor/heldButLive (MainWindow.xaml.cs) into a testable helper in a new KdpPublish.Tests NUnit project and cover Live->Published vs Outdated (NeedsRepublish), Live Updates publishing/In review/In Review/Publishing->Publishing, Draft vs Draft (was live) on HAS_BEEN_LIVE, null label falls back to manifest PublicationStatus, unknown label passes through, lookup by ASIN (entry Asin then LocalPublishMarker.Asin) before stale titleId, case-insensitive keys, and heldButLive only when not ReadyToPublish and effective status is Published - this drives the panel's status column and held-but-live warning | — |
| KP-T5 | 2026-10-14 | chore | open | NUnit tests for bookshelf scan parsing: extract ScanShelfAsync's JSON handling (MainWindow.xaml.cs) into a pure parser and cover a JSON-quoted string payload being unwrapped, camelCase ShelfRow deserialization, empty array returning no rows (no table refresh), duplicate ASINs keeping the first row, null/empty ASIN rows excluded from the ASIN index, and case-insensitive titleId/ASIN lookup - a bad parse silently wipes KDP ground truth from the table | — |
| KP-T6 | 2026-10-14 | chore | wont-do | NUnit tests for command-line mode parsing: extract App.OnStartup's argument handling (App.xaml.cs) into a parser and cover --crawl-categories CODE [maxDepth] path... (numeric first arg becomes maxDepth, rest is start path), --probe-categories CODE, --diagnose CODE defaulting step to content, --scan-bookshelf, comma-separated auto-run codes trimmed with empties dropped, and too-few-args falling through to a normal launch - wrong parsing launches a live KDP automation in the wrong mode | portfolio reset: test back-fill outside the milestone |
| KP-T7 | 2026-10-14 | chore | wont-do | NUnit tests for run-log event formatting: cover MainWindow.FormatEvent/Truncate (MainWindow.xaml.cs, extract to a static helper) for each OperatorEvent kind (AssistantText, ToolStarted args truncated at 120, ToolCompleted with check/cross and result truncated at 160, Error, Info, unknown fallback) and Truncate's exact-length/no-ellipsis boundary - this text is the durable run log persisted via KdpRunLogService | portfolio reset: test back-fill outside the milestone |
| KP-T8 | 2026-10-15 | chore | closed | Remove duplicate command copies (/quickload, /quicksave) now centralized at the user level (~/.claude/commands) | M.FLOW-T14 |
| KP-T9 | 2026-10-16 | chore | closed | install.ps1 adds this repo's 15 .prose/commands stubs for the shared global commands, so any LLM client finds them | mindattic-agent-standard/install.ps1 run 2026-10-16 |
| KP-T10 | 2026-10-16 | chore | closed | Bug hunt: run an exhaustive /bughunt over the whole repo and fix every real bug found (each fix under its own fix ticket), then hunt again; close this only when a full pass finds nothing | da97b67 |
| KP-T11 | 2026-10-16 | chore | wont-do | Run the full unit test suite and fix every failure (each under its own fix ticket) until it passes; put the passing run in --ref. No test project: close this wont-do saying so | portfolio reset: open-ended suite sweep, out of scope |
| KP-T12 | 2026-10-16 | chore | wont-do | Clean up code and docs: remove dead code, stale comments and outdated or duplicated docs, and simplify where behaviour doesn't change (/simplify); tests stay green | portfolio reset: open-ended clean-up sweep, out of scope |
| KP-T13 | 2026-10-16 | docs | closed | Bring README.md up to date with the code as it is now (what it is, setup, usage, commands, current state), following codex-standard/README-STYLE.md; README.htm regenerated if the repo has one | already done: README rewritten for the R: run menu and current features (757d5ae, d507f5f, 4c689f4) |
| KP-T14 | 2026-10-16 | feature | wont-do | Log to MindAttic.Log (3.0.0): every app/CLI entry point writes to the standalone MindAttic.Log.db Vault assigns this app (VaultPaths.LoggingDbPath, MindAttic.Vault 6.0.0) through Serilog's WriteToMindAtticLog, tagged with its Component; log startup, user actions that change data, failures and unhandled exceptions (UI thread, AppDomain, unobserved tasks); tests point the log at a temp file. Pattern: MindAttic.Workflow WorkflowLog (M.FLOW-T92), MindAttic.Orchestrator OrchestratorLog | portfolio reset: MindAttic.Log adoption is out of scope (portfolio-wide initiative) |
| KP-T15 | 2026-10-16 | docs | closed | Update USER_STORIES.md | — |
| KP-T16 | 2026-10-19 | chore | wont-do | Convert tracked source files to LF line endings via .gitattributes, per HOUSE-LAW-13 (low priority) | — |
| KP-T17 | 2026-10-20 | docs | closed | Publish KdpPublish docs to GitHub Pages via the shared Agency DocFX pipeline: run adopt-docs-site.ps1 (README.md as home page, docs/*.md as articles, API reference only where the code builds in CI), enable Pages with build_type=workflow, set the repo homepage URL, retire tools/build-readme.ps1 and README.htm, confirm the docs Actions run is green and https://mindattic.github.io/KdpPublish/ returns 200. Depends on MAT-T8. | — |
| KP-T18 | 2026-10-20 | chore | closed | Move to MindAttic.Components.Wpf 19.0.0 (Mc->Ma rename): bump the PackageReference and confirm the build; a scan found no Mc-prefixed style/class usages of its own to rename | 2c76a52 |
| KP-T19 | 2026-10-22 | docs | closed | Update USER_STORIES.md | — |
| KP-T20 | 2026-10-24 | docs | closed | Update USER_STORIES.md | — |
| KP-T21 | 2026-11-02 | docs | closed | Adopt MindAttic.Agency docs-site pipeline, publish README to GitHub Pages (HOUSE-LAW-14) | — |
| KP-T22 | 2026-11-02 | fix | closed | Bughunt sweep, two passes: find and fix real bugs across tracked source (user request 2026-11-02) | — |
| KP-T23 | 2026-11-10 | chore | closed | Crash recovery: commit the command-catalog sync (.agent/commands/*.md) and regenerated docs/USER_STORIES.md left uncommitted by the session crash | — |
| KP-T24 | 2026-11-10 | chore | closed | Adopt the shared docs-site pipeline: turn on GitHub Pages | — |
| KP-T25 | 2026-11-17 | docs | closed | Update USER_STORIES.md | — |
| KP-T26 | 2026-11-19 | feature | open | Every GLMZ Series 1 book (23, REN included) on sale on Amazon Kindle via KdpPublish with its ASIN recorded, and each linked from the GLMZ wiki | — |
| KP-T27 | 2026-11-19 | fix | closed | Deploy fails NU1102: vendored MindAttic.Components.Wpf 19.0.0 needs MindAttic.Vault >= 4.0.0, not in lib/local-packages | — |
| KP-T28 | 2026-11-19 | fix | closed | KdpPublish tracks 0 books: vendored Prose.Core 1.0.1 queries Node.Status, which PRS-T320 dropped from the Prose DB ('Invalid column name Status'); repack Prose.Core from current Prose and vendor it | — |
| KP-T29 | 2026-11-19 | feature | closed | KdpPublish's left panel re-reads each book's real KDP status every minute (no pane navigation), and the user gets a push notification whenever a publish succeeds, fails or stalls, or a book changes state on KDP (In review -> Live, ASIN assigned) | — |
| KP-T30 | 2026-11-19 | feature | closed | Detect KDP's weekly new-title creation limit (creation_limit_breached modal), record it until it resets Sunday 00:00 UTC, skip new listings until then, and show/document it | RTR runs 2026-11-19 |
| KP-T31 | 2026-11-19 | fix | closed | Panel statuses tell the truth: Last Published shown in local time (was UTC as local), version column only says < when behind, Live-but-unconfirmed books not called Outdated, shelf re-read right after a run, new-title-limit waits shown | — |
| KP-T32 | 2026-11-22 | feature | wont-do | Add MindAttic.Log 3.0.0 and Serilog WriteToMindAtticLog configured from VaultPaths.LoggingDbPath with Component tag at every app/CLI entry point | portfolio reset: MindAttic.Log adoption is out of scope (portfolio-wide initiative) |
| KP-T33 | 2026-11-22 | feature | wont-do | Log startup, data-changing user actions, failures, and unhandled exceptions (UI thread, AppDomain, unobserved tasks) | portfolio reset: MindAttic.Log adoption is out of scope (portfolio-wide initiative) |
| KP-T34 | 2026-11-22 | feature | wont-do | Make tests point the log at a temp file and cover the logging setup | portfolio reset: MindAttic.Log adoption is out of scope (portfolio-wide initiative) |
| KP-T35 | 2026-11-22 | chore | open | Confirm The Cabal (CYB3) state on the KDP bookshelf; if it is still the saved draft (titleId A3CNJ9EVMJY4XU), submit it from its Pricing page and run prose --kdp-mark-published for it | — |
| KP-T36 | 2026-11-22 | chore | open | Once every Series 1 book has its ASIN in Prose, run the GLMZ wiki sync and verify each Series 1 Book: page and the main page link to its Amazon Kindle listing on https://mindattic.com/glmz/ | — |
| KP-T37 | 2026-11-22 | docs | closed | 2026-11-22 morning | — |
| KP-T38 | 2026-11-24 | fix | wont-do | Hunt the whole repo for real bugs with no time limit and fix every confirmed one | portfolio reset: open-ended bughunt, out of scope |
| KP-T39 | 2026-11-26 | fix | closed | Bookshelf label 'Live Updates in review' showed raw instead of Publishing | da97b67 |
| KP-T40 | 2026-11-26 | feature | closed | KdpPublish: adopt (or confirm) the shared run menu over deploy-lib.ps1, run Redeploy, and confirm its exe lands and starts at R:\MindAttic\Apps\KdpPublish\Debug and \Release; repoint anything in the repo still naming an old deploy path. Outcome: both builds exist under R: and launch | already done: 757d5ae, KdpPublish.exe deployed at R:\MindAttic\Apps\KdpPublish\Debug and \Release (26 Nov) |
| KP-T41 | 2026-11-26 | chore | open | Delete the old C:\Apps\KdpPublish deploy now that R:\MindAttic\Apps\KdpPublish runs from both Debug and Release. Outcome: the folder is gone | — |
| KP-T42 | 2026-11-27 | chore | closed | Portfolio reset (MAT-T324): release charter (docs/RELEASE.md, one milestone), bible, and triage of every open ticket into epic>feature>task for: KdpPublish, ePub, Dissertation.ElenchusAtScale, Dissertation.SyntheticExchangeTheory, Dissertation.Tools | e178e84 (KdpPublish), 524aa5e (ElenchusAtScale), d97617c (SyntheticExchangeTheory), 2ddb923 (Dissertation.Tools) |
| KP-T43 | 2026-11-27 | feature | open | New KDP listings run through the automation unattended, the bookshelf status column is NUnit-tested, and only the R: deploy remains | — |
| KP-T44 | 2026-11-27 | feature | open | Put the last Series 1 books on sale (The Cabal, REN, RTR) and record every Series 1 ASIN in Prose | — |
| KP-T45 | 2026-11-27 | feature | open | Each Series 1 book on the GLMZ wiki links to its Amazon Kindle listing | — |
| KP-T46 | 2026-11-27 | feature | open | A new KDP listing passes the Content step without hand finishing, using a Prose.Core build with the React checkbox fix | — |
| KP-T47 | 2026-11-27 | feature | open | The panel's bookshelf status column and held-but-live warning can be trusted: the status mapping and scan parsing behind them are covered by NUnit tests | — |
| KP-T48 | 2026-11-27 | feature | open | KdpPublish installs to and runs only from R:\MindAttic\Apps\KdpPublish through the shared run menu; the old C: install is gone | — |
| KP-T49 | 2026-11-27 | chore | open | Create, fill and submit a new KDP listing for Read the Room (RTR; old listing B0H8KQTD7T is gone) from ePub\MindAttic\GLMZ\RTR, respecting the weekly title limit, then run prose --kdp-mark-published --slug rtr | — |
| KP-T50 | 2026-11-27 | chore | open | Create, fill and submit a new KDP listing for Babineaux's Guide to the Otherworldly (REN) from ePub\MindAttic\GLMZ\REN (category Paranormal & Urban or nearest Fantasy), then run prose --kdp-mark-published for it | — |
| KP-T51 | 2026-11-27 | chore | open | Read the KDP bookshelf and make sure all 23 Series 1 books have Nodes.Asin and PublishUrl (amazon.com/dp/<ASIN>) set in Prose; fix any missing or wrong ones | — |
| KP-T52 | 2026-11-27 | fix | open | When PRS-T1059 lands in Prose, repack Prose.Core into lib/local-packages, bump the PackageReference, redeploy, and confirm a new listing passes the Content step without hand finishing | — |
| KP-T53 | 2026-11-29 | feature | closed | Replace the README-rendered GitHub Page with a marketing brochure (.github/brochure.json, shared Agency generator, MAT-T356) | 5ab32fe |
| KP-T54 | 2026-11-29 | fix | closed | Amazon Ember font files are committed to the repo; licence likely forbids redistribution, remove them | df68a69 |
| KP-T55 | 2026-11-29 | chore | closed | README.md becomes the standard short pointer to the repo's MindAttic docs wiki page; its full content moves to docs/overview.md, the wiki front page (MAT-T355) | — |
| KP-T56 | 2026-11-30 | feature | closed | The repo carries nothing it may not redistribute: the Amazon Ember web fonts are removed and the panel falls back to a free font | children done |
| KP-T57 | 2026-11-30 | feature | closed | Built: the WPF control panel beside a live KDP pane, an LLM operator that runs the publishing pass, and a status column read off KDP itself | built: 801d14d, bf759cb, KP-T29..T31 |
| KP-T58 | 2026-11-30 | feature | closed | Built: control panel (checklist, sign-off, live log) next to a WebView2 pane on kdp.amazon.com, driven by the Prose.Core operator | built: 801d14d, bf759cb |
| KP-T59 | 2026-11-30 | feature | closed | As the owner, I see every tracked book in a checklist panel beside a live KDP browser pane, sign off a run and follow its log | built: 801d14d (KdpPublish/MainWindow.xaml.cs) |
| KP-T60 | 2026-11-30 | feature | closed | As the owner, I start a sequential reconciliation pass from the panel or with KdpPublish.exe CODE1,CODE2 and the operator publishes or republishes each book in turn | built: App.xaml.cs auto-run codes; panel Run Sequential Pass |
| KP-T61 | 2026-11-30 | feature | closed | As the owner or an agent, I can watch a live run through AutoWebNav observation and every session is saved as a recording in Downloads | built: bf759cb, 4dd579d (AutoWebNav observation and recording) |
| KP-T62 | 2026-11-30 | feature | closed | As a maintainer, I can snapshot a book page, scan the bookshelf or crawl KDP categories in read-only modes that never click or type | built: App.xaml.cs --diagnose/--scan-bookshelf/--crawl-categories/--probe-categories |
| KP-T63 | 2026-11-30 | feature | closed | Built: the Status column comes from KDP bookshelf rows matched by ASIN then titleId, re-read every minute and after each run | built: KP-T29, KP-T31, KP-T39, KP-T22 |
| KP-T64 | 2026-11-30 | feature | closed | Built: KDP weekly title-creation limit respected, and every status change and run result pushed to the owner through Psst | built: KP-T30, KP-T29 |
| KP-T65 | 2026-11-30 | feature | closed | As the owner, every KDP status change and every run result reaches me as a panel bell and a Psst alert (KDPPUBLISH_NO_PSST=1 silences it) | built: 4c689f4 (KP-T29) |
| KP-T66 | 2026-11-30 | feature | closed | Built: the app restores from vendored packages, deploys through the shared run menu to R:, and has its brochure and docs | built: 757d5ae, 455f6f5, 5ab32fe, d1846a0 |
| KP-T67 | 2026-11-30 | feature | closed | Built: run.ps1 shared menu deploys Debug and Release to R:\MindAttic\Apps\KdpPublish from vendored packages | built: 757d5ae, 455f6f5 |
| KP-T68 | 2026-11-30 | feature | closed | As the owner, run.bat redeploys Debug and Release to R:\MindAttic\Apps\KdpPublish and runs either copy | built: 757d5ae (MAT-T309), KP-T40 |
| KP-T69 | 2026-11-30 | feature | closed | Built: GitHub Pages brochure from .github/brochure.json and docs/overview.md as the wiki front page, README a pointer | built: 5ab32fe, d1846a0 |
| KP-T70 | 2026-11-30 | feature | closed | As a visitor, I read what KdpPublish is on its brochure page and its full documentation on the MindAttic wiki | built: 5ab32fe (KP-T53), d1846a0 (KP-T55) |
| KP-T71 | 2026-11-30 | feature | open | Every book Prose presses after GLMZ Series 1, in GLMZ or another universe, goes on sale on Kindle through KdpPublish with its ASIN recorded and wiki linked | — |
| KP-T72 | 2026-11-30 | feature | open | GLMZ books pressed after Series 1 (Prose MS-107) are listed on Kindle, ASINs recorded in Prose, and linked from the GLMZ wiki | — |
| KP-T73 | 2026-11-30 | feature | open | As the owner, each GLMZ book Prose presses after Series 1 is listed and submitted on KDP by the operator, respecting the weekly title limit, and its ASIN and PublishUrl are recorded in Prose | — |
| KP-T74 | 2026-11-30 | feature | open | As a reader, every later-season GLMZ Book: page on https://mindattic.com/glmz/ links to its Amazon Kindle listing once it is live | — |
| KP-T75 | 2026-11-30 | feature | open | Books Prose presses for universes other than GLMZ (Prose MS-108) are listed on Kindle with categories and metadata right for their universe | — |
| KP-T76 | 2026-11-30 | feature | open | As the owner, the panel tracks books from every pressed universe (ePub\MindAttic\<universe>\<CODE>) and the operator lists each with its universe's KDP categories and keywords | — |
| KP-T77 | 2026-11-30 | feature | open | As the owner, every live book in every universe has its ASIN and PublishUrl in Prose so its universe wiki can link to it | — |
| KP-T78 | 2026-11-30 | feature | wont-do | KdpPublish 2.0 is finished: the remaining launch-mode and run-log logic is NUnit-covered, the docs match the code, and the owner signs off a full catalog pass | MAT-T468: bucket epic dissolved; its polish-and-release feature KP-T79 now closes epic KP-T71 (MS-144) |
| KP-T79 | 2026-11-30 | feature | open | Fit and finish for 2.0: launch-mode and run-log tests, docs current, owner sign-off of a full catalog pass | — |
| KP-T80 | 2026-11-30 | feature | open | As a maintainer, App.OnStartup's argument handling is a tested parser (--crawl-categories, --probe-categories, --diagnose default step, --scan-bookshelf, auto-run codes, too-few-args), so a bad argument can never start live automation in the wrong mode | replaces wont-do KP-T6 |
| KP-T81 | 2026-11-30 | feature | open | As a maintainer, MainWindow.FormatEvent/Truncate move to a static helper with NUnit tests for every OperatorEvent kind and the truncation boundaries, since that text is the durable run log | replaces wont-do KP-T7 |
| KP-T82 | 2026-11-30 | feature | open | As the owner, docs/overview.md and docs/SPEC.md match the 2.0 app, and I sign off one full catalog pass where every pressed book shows Live with an Amazon link | — |
| KP-T83 | 2026-11-30 | feature | open | KdpPublish announces each book that goes live on Kindle on the shared Relay bus | — |
| KP-T84 | 2026-11-30 | feature | open | As the owner, I want every new Kindle listing announced on Relay, so that the wiki and Prose learn of it without polling | — |
| KP-T85 | 2026-12-03 | chore | closed | Commit the regenerated docs/USER_STORIES.md before the workspace reset (MAT-T541) | bc34b8a |
| KP-T86 | 2026-12-03 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| KP-T87 | 2026-12-03 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
