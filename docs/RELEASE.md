---
layer: release
status: living
---
# KdpPublish — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
KdpPublish is the owner's WPF desktop tool that publishes and republishes MindAttic books on Amazon KDP: a control
panel next to a real WebView2 pane on `kdp.amazon.com`, driven by an LLM tool-calling loop over the Prose.Core KDP
store and AutoWebNav.

## 2. The milestone: KdpPublish GLMZ Series 1 on Kindle {#milestone}
- **Milestone:** MS-39, "KdpPublish GLMZ Series 1 on Kindle"
- **Published means:** an internal tool deployed by `run.ps1` to `R:\MindAttic\Apps\KdpPublish\Debug` and
  `\Release`. What it publishes is public: each GLMZ Series 1 book for sale on Amazon Kindle.
- **The natural stopping point:** every one of the 23 GLMZ Series 1 books (owner's goal on KP-T26, REN included) is
  on sale on Amazon Kindle with its ASIN recorded in Prose and linked from the GLMZ wiki; a new listing goes
  through the automation without being finished by hand; the bookshelf status mapping and parsing that drive the
  panel are covered by NUnit tests; and the old `C:\Apps\KdpPublish` deploy is gone. That is the job the app was
  built for, done once in full, with the tool left trustworthy for later republishes.

## 3. Done when (acceptance checks)
Each line is also a `tickets milestone check` (build | exists | harness | signoff).
1. build — `KdpPublish\KdpPublish.csproj` (and the new `KdpPublish.Tests`) builds clean on main.
2. exists — `R:\MindAttic\Apps\KdpPublish\Release\KdpPublish.exe`.
3. signoff — the owner sees all 23 Series 1 books Live on the KDP bookshelf in the panel, each with an Amazon
   link on https://mindattic.com/glmz/.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 900 | KP-T26 Series 1 on Kindle | The last Series 1 books on sale, ASINs recorded, wiki linked | KP-T44 Remaining listings (990), KP-T45 Wiki Amazon links (980) |
| 800 | KP-T43 Trustworthy publishing tool | New listings run unattended, status column tested, one deploy | KP-T46 New-listing automation (890), KP-T47 Bookshelf status tests (880), KP-T48 Single deploy on R: (870) |

## 5. Out of scope (not before this milestone)
Ideas and systems deliberately left out. A new request that lands here is filed `proposed`, never approved
automatically.
- GLMZ books outside Series 1, and books from other universes — the owner's goal is Series 1.
- Better covers for CYB1–3 and REN (AI placeholders now, owner uploads later) — content work, not this tool.
- MindAttic.Log adoption (KP-T14, KP-T32..T34) — a portfolio-wide initiative; the app already writes a durable
  run log through KdpRunLogService.
- Test back-fill beyond the bookshelf status mapping and scan parsing: command-line parsing (KP-T6) and run-log
  formatting (KP-T7).
- Open-ended sweeps: "run the suite until green" (KP-T11), "/simplify" clean-up (KP-T12), exhaustive bughunt
  (KP-T38). Real bugs are filed one by one under the feature they touch.
- Changes to Prose.Core's KDP logic itself — they belong to Prose; this repo only re-vendors the package.

## 6. Current verified state
- Shared run menu adopted; Debug and Release exes deployed at `R:\MindAttic\Apps\KdpPublish` (757d5ae, 26 Nov).
- Bookshelf status read every minute, Psst alerts on status changes (4c689f4, 368d577, KP-T29).
- KDP's weekly title-creation limit detected, recorded and respected (d507f5f, KP-T30); 'Live Updates in review'
  maps to Publishing (da97b67, KP-T39).
- On MindAttic.Components.Wpf 19.0.0 (2c76a52) and Prose.Core 1.1.0 (455f6f5).
- 20 of 23 Series 1 books were Live or submitted on 2026-11-19 (KP-T26 notes). Left: The Cabal (CYB3, a saved
  draft), Babineaux's Guide to the Otherworldly (REN) and Read the Room (RTR, listing gone, needs a new title).
  The scheduled 2026-11-21 resume failed to start (bad CLI flags), so their state must be re-read from the
  bookshelf first.
- New listings still stall on KDP's React confirm checkbox until Prose fixes PRS-T1059.

## 7. Decision record
- 2026-11-27 — charter drafted from README/AGENTS.md/git log/tickets; Legion vote: **Approve**, 9 of 9 voters (plurality quorum reached, consensus 1.0); dissent: none.
- Triage: 18 open (plus this job ticket KP-T42) → done 2 (KP-T13, KP-T40), duplicate 0, wont-do 10 (KP-T3, T6, T7, T11, T12, T14, T32, T33, T34, T38), kept 6 (KP-T26 became epic 1; KP-T35 reworded to The Cabal; KP-T36, KP-T4, KP-T5, KP-T41); new 10 (epic KP-T43, features KP-T44..T48, tasks KP-T49..T52). KP-T41 moved from MAT-T261 to KP-T48. Tree: 2 epics, 5 features, 9 tasks, all approved; MS-39 active with build, exists and signoff checks.
