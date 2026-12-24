# Option C build, phase 9: Overview as V3 "Load first"

Branch `redesign/c-phase9`, cut from `redesign/option-c` at 88e20cb (phases 0 to 8 merged, "Merge pull request #96"),
pull request into `redesign/option-c`. Read `BUILD-PHASE0.md` to `BUILD-PHASE8.md` first (BUILD-PHASE1 built the
Overview). This phase does not switch the live console.

Status: all packages merged; review fixes (package fix) running, then the phase checks.

## 1. Plan, packages, file ownership, status

Scope: `work/briefs/build-phase9.md` items 1 to 8. The design record is `phase9/` (copied from the design review):
`r3-fable.md` section B.1 (common changes 1 to 34) and B.2 "V3. Load first", `r3-astra.md`, `r4-astra-check.md`
(six fixes) and `NOTES.md` "Round 5 changes", which override r3 where they differ; the mockups `v3.html` (busy) and
`v3-calm.html` (calm) with `ov.css` and `ov.js`; screenshots in `phase9/shots/`. Where the mockup disables a control
("Mockup only": 5 and 60 min, the other sorts, Sort again, Scope), the product does it for real.

Owner decisions of 24 Dec: V3; ordinary stopped models in a closed, counted section (FL-04 revised; recorded in
`changes.md` item 23 of Overview and in `_src/findings/10-shell-overview.tsv`); all common changes; built before the switch.

Packages, as in phases 1 to 8: branch `redesign/c-phase9-<name>`, worktree `work/c-p9-<name>`, notes in
`phase9/<name>.md`, merged into `redesign/c-phase9` by the lead. Rules for a worker: `work/briefs/phase9-package-common.md`
(outside the repository). Workers run on Opus, at most two at a time, in the foreground; at most two package previews.

| Package | Wave | Port | Common changes | State | Owner of |
|---|---|---|---|---|---|
| Spine | 0 | — | plan, design record, FL-04 | done | this file, `phase9/` design record, `tools/ui-check/routes.json` |
| shell | 1 | 8092 | 2, 3, 4, 5, 6, 7, 8 (the strip's "Showing …"), 19 (Service level), 26, 27 | merged | `Layout/SubNav.razor` (+ `.razor.css`), `Layout/MaintenanceBanner.razor` and any reader extracted from it, `Layout/NavMap.cs` if needed, new `Ui/OverviewVerdict.razor` (+ `.razor.css`) and `Ui/VerdictWords.cs`, `Widgets/ServiceLevelPanel.razor`, `Widgets/FleetStatsPanel.razor`, `wwwroot/c.css` (rules for the sub-menu controls and the verdict only, marked "Phase 9"), their tests |
| lists | 1 | 8093 | 8 (Needs you's scoped count), 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 (rows), 23, 24, 29 (rows), 30 (Models), 31 (card head), plain causes (brief item 4) | merged | `Widgets/ModelTable.razor`, `Widgets/NodeTable.razor`, `Widgets/NeedsYouCard.razor` (+ their `.razor.css`), `Ui/FleetStatus.cs`, `Ui/AttentionWords.cs`, `Ui/AttentionItem*`, `Layout/ActivityPanel.razor`, `Layout/ActivityFeed.cs` (order, whole cause, the In progress source), their tests |
| page | 2 | 8092 | 1, 9, 20, 21, 22, 25, 28, 30 (Load), 32, 33, the V3 layout, calm/loading/first-run/no-history/stale in V3, scoped figures, demo | merged | `Pages/Dashboard.razor` (+ `.razor.css`), `Widgets/SignalChart.razor`, `LineChart.razor`, `TrendLine.razor`, `ModelReadout.razor`, `HelpTip.razor`, any new `Widgets/Load*.razor`, `deploy/demo/*` (seed for the busy and calm Overview only), the Overview tests not owned above |
| fix | 3 | 8092 | the coordinator's review of 24 Dec (14 items) | running | the files of the 14 items (any wave-1/2 file they name), their tests |
| checks | 4 | 8092, then 8090 | — | waiting | lead: the whole test project twice, all UI checks on all routes in the full demo state and Overview calm, `phase9/built/` screenshots, coverage, report |

Why this split: the three cards below the chart (Models, Nodes, Needs you) and the attention order are one set of
files that the shell does not touch; the shell's sub-menu bar, maintenance notice and verdict are Layout files and new
parts the page only places. The page itself (2,166 lines) and the Load card are one unit: the figures move from the
strip into the Load head and are computed in the page. Wave 2 places the parts of wave 1.

A test file that tests the Overview (`DashboardGroupingTests*`, `DashboardTests`, `MonitoringTests`, …) may be changed by
any package whose change breaks one of its tests; the lead resolves the conflicts at the merge.

## 2. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE8 section 2/3 still hold.

1. **Sub-menu bar (shell).** On `/` (and `/monitoring`) the second bar keeps "Fleet now" on the left and, in place of the
   trail, the Overview controls: Scope (a select above four nodes, else the segmented control, the product's NodeFilter
   rule; All nodes, reset and `?node=` links kept), Updated, Try a model (`chat`), Connect a client (`access`), Run a
   model (`models`), Add model (`models/new`, the one primary button). Scope changes the address (`?node=<id>`, All
   nodes drops it); the page keeps reading `?node=`. Every other page's second bar is unchanged; the shell's links,
   focus order and mobile access are unchanged. Shell's notes give the `data-testid`s.
2. **Maintenance notice (shell).** On `/` the maintenance banner is not drawn; its sentence and Open job are the
   verdict's first line. Other pages keep the banner. One reader gives both the sentence; the verdict never shows a
   second copy.
3. **Verdict (shell).** `Ui/OverviewVerdict.razor` takes the fleet's counts (`FleetStatus`), the node rows, the
   maintenance notice and the scope (node name or none) and draws: level (green "All N models Ready", amber "N need
   you", red "Serving interrupted"), the count sentence "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start
   blocked)", the node sentence "Nodes: 4 online · 1 offline · 1 awaiting approval", and under a scope "Showing
   demo-dgx" with All nodes, keeping the fleet's verdict. `VerdictWords` holds the words as pure functions, so the
   page and the Nodes card note use the same node sentence. Shell's notes give the exact parameters.
4. **Service level and Fleet totals (shell).** Same data parameters as today plus what shell's notes add; Service
   level is three rows (target, value, bar, status word), fixed height, "First token p95"; Fleet totals is one
   12-column footer line labelled "whole fleet".
5. **Needs you (lists).** `FleetStatus`'s attention list is in harm order (clients getting errors, failed model, node
   that cannot serve, blocked start, approval); Activity uses the same order and shows the whole cause. `NeedsYouCard`
   draws title, the cause's first sentence whole (plain sentence where the product already has one), the buttons;
   its last line is In progress (starting models with timers, running jobs, downloads; a job already in Needs you is not
   repeated); under a scope its head reads "2 on demo-dgx · 5 across the fleet". Lists' notes give the parameters
   and where the In progress list is read.
6. **Models card (lists).** `ModelTable` is the Models card: head "Models · N · every node" (or the node), Sort with
   all nine sorts, Sort again, All models; groups Running and Not running; failed, starting, paused and start-blocked
   rows always shown; the ordinary stopped rows behind "N stopped · M start on request · Show"; rows keep their order
   between refreshes until Sort again; colour dot only for a model drawn in the chart (a parameter the page fills).
   Paused rows: "Stopped · paused, clients get 503" with Open job; blocked rows: "Stopped · start blocked, image
   refresh required" with Refresh the recipe image (confirmed, never on load). Start keeps the fit check.
7. **Nodes card (lists).** All columns as built; a node with no reading is one line (name, state, button); the memory
   bar fills with "free for a new model".
8. **The page (page)** places 1 to 7 as V3 at 1366, 1920 and 400 px and owns the figures, the window and the chart.

## 3. Status log

- Spine (lead): branch cut at 88e20cb; `phase9/` holds the design record (links fixed to the design folder's `c.css`,
  `theme.css`, `app.js` and the product's brand folder); the owner's FL-04 yes recorded.
- Wave 1 (lead): shell (`phase9/shell.md`) and lists (`phase9/lists.md`) merged without conflict; build 0 errors;
  the whole test project 7,244 tests, 7,229 passed, 15 skipped, 0 failed (base 7,200). Package worktrees removed.
  Left for the page package: the page's own scope row, Add model and Next links (now in the bar), the verdict's place,
  a short first line for the verdict (the shell kept the banner's long sentence), one "paused" rule for the verdict's
  count and the Models row, `Charted`, the Nodes note, the "Leaderboard" leftovers, dead `.c-ov-*` rules.
- Wave 2 (lead): page (`phase9/page.md`) merged without conflict; final run 1 on the merged tree: build 0 warnings,
  7,254 tests, 7,239 passed, 15 skipped, 0 failed. The UI-check pass in the full state was started and stopped when
  the coordinator's review (14 items, read-only review of 8079a9b) arrived; it is re-run after the fixes.
- Package fix: the 14 review items (paused rule back to the models a job lists; verdict while loading; stale
  Updated; markup order below 1100 px; last-known test; node reasons in the first run; Now group from the latest
  reading; discrete nodes in For a new model; single-box node words; not-reported models; GPU legend swatch; sticky bar
  641-1100 px; focus after Start; cancellation token).
