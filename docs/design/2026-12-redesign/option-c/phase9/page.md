# Phase 9, package page: notes

Branch `redesign/c-phase9-page`, cut from `redesign/c-phase9` after wave 1 (shell and lists merged, 5365010). Preview
port 8092, container `mirbadllm-p9-page`. The task: rebuild the Overview (`/`) as V3 "Load first" on the shell's
second bar and verdict and the lists' cards.

## 1. State

Done. The page is built, tested and seen in a browser in the busy, calm and full demo states. Build: 0 warnings.
Tests: full `dotnet test tests/MirbadLLM.UnitTests` at the end: 7,254 total, 7,239 passed, 0 failed, 15 skipped (the
base had 7,244). New tests: `DashboardGroupingTests.V3.cs` (8), the two tip tests, two `SignalChart`/readout checks.

The page now, top to bottom (1366 px):

- **H1** "Overview", visually hidden (`c-sr`), kept as the page's one heading; it takes the focus when the "model
  added" notice is dismissed. The page head (title, node count, stamp, All models, Add model) is gone: the verdict is
  the first line, the second bar has Updated, Try a model, Connect a client, Run a model, Add model.
- **Verdict** (12 columns, `OverviewVerdict Short="true"`): red "Serving interrupted" with each window in one
  sentence (`MaintenanceNotice Short`) and its buttons, amber "N need you", green "All N models Ready · Nothing needs
  you". The second line is the count sentence and the node line (red and amber). Under `?node=` it starts with
  "Showing demo-dgx · All nodes" and the counts carry a "whole fleet" tag.
- **Row 3**: **Load** (8 columns) beside **Needs you** (4). Load holds six figures in two groups, "Now · latest
  reading" (Generation, Requests, Busiest GPU, For a new model) and "Last 15 min" with the 5 / 15 / 60 control in its
  head (Failed requests, First token p95); then "Running · queued 0 · 0 · In flight at router 2"; the chart at a fixed
  230 px on the full scale of the window, with a dashed "readings begin" mark where the window reaches back before the
  first reading; the GPU strips inside the plot on the chart's time axis; under it the legend with now, avg and peak
  per model and per GPU; the screen-reader table is kept.
- **Row 4**: **Models** (12 columns, lists' `ModelTable`, with `Charted`).
- **Row 5**: **Nodes** (8) beside **Service level** (4).
- **Row 6**: **Fleet totals** (12).
- **Calm** (nothing needs you and no window open): Needs you is one line and Service level sits under it, beside
  Load; Nodes takes 12 columns. `data-layout="calm|busy"` on `overview-v3` says which.
- **1100 px and narrower**: one column in the order verdict, Needs you, Load, Models, Nodes, Service level, Fleet
  totals. **760 px and narrower**: the figures go two by two, the chart is 120 px.
- **Markup order is that reading order** (review fix 4): the cards are flat cells of one 12-column grid, `c-ov-o1` to
  `c-ov-o6` (Needs you, Load, Models, Nodes, Service level, Fleet totals), in the loaded page and in the skeleton. From
  1101 px each cell has an explicit `grid-column` and `grid-row`; calm uses `grid-template-rows: auto 1fr` so Load spans
  rows 1 and 2 and Service level sits right under Needs you. No CSS `order` is left. 1366 and 1920 px look as before.
- Every cell is its own stack (`align-items: start` on the grid); no card is stretched to its neighbour.

Measured (Playwright, `document.documentElement.scrollHeight`):

| State, width | This build | Mockup |
|---|---|---|
| busy, 1366 dark | 1,776 px | 1,856 px (its file has two review-aid lines, about 80 px) |
| busy, 1366 light | 1,776 px | 1,856 px |
| busy, 1920 dark | 1,741 px | 1,832 px (with the review aid) |
| busy, 400 dark | 3,677 px, no sideways scroll | 3,675 px |
| calm, 1366 dark | 1,438 px (with the one-time tip) | 1,473 px |
| scoped `?node=demo-dgx`, 1366 | 1,770 px | not drawn |
| full state, 1366 dark | 2,449 px (seven Needs you items, three in progress, ten nodes) | not drawn |
| first run (`empty`), 1366 | 768 px | not drawn |

The first 768 px at 1366 (busy) hold the verdict, all six figures, the whole plot with both GPU strips and its
legend's first lines, and all five Needs you items with In progress starting at 728 px.

## 2. What another package may rely on

- **Page addresses** kept: `?node=` (the page follows the address; the second bar's Scope writes it), `?model=` (the
  Readout panel), `?added=` (the "model added" notice), `/monitoring` redirects here with `node` and `model`.
- **`data-testid`s** (new or moved): `overview-title` (the hidden H1), `overview-v3` with `data-layout`, `overview-loading`
  and `overview-reading` (loading), `fleet-pulse` (the Load card), `load-scope` (the node tag in its head when scoped),
  `kpi-strip` (`data-tour="kpis"`), `figures-now`, `figures-window` (each a `section` with an aria-label naming the
  scope), `kpi-gen`, `kpi-req`, `kpi-traffic`, `kpi-gpu`, `kpi-memory`, `kpi-errors`, `kpi-ttft` (each with `-value`,
  `-unit`, `-detail`, `-trend`), `window-selector` (`data-tip="overview"` only while the verdict is green),
  `window-5|15|60`, `pulse-run-wait`, `pulse-in-flight`, `signal-begin-mark`, `signal-begin`, `signal-gpu-legend`,
  `model-table-all` (All models in the Models card's head, every state), `leaderboard-no-history`,
  `leaderboard-pending` (kept names). Removed: `page-title`, `overview-stamp`, `overview-node-count`,
  `dashboard-updated`, `all-models`, `add-model` (the second bar has `subnav-add-model`), `scope-row`, `scope-track`,
  `node-option-*` (on the Overview), `overview-next`, `next-models`, `kpi-ready`.
- **`Dashboard.LargestForNewModel(IEnumerable<NodeGroupView>)`** (public static): the largest single place after its
  reserve, `(GiB, "node" or "node GPU i")`, skipping nodes that are not live; the Nodes card's bar rule. A Discrete
  node that reports no GPU is skipped (review fix 8): its host RAM is not where a model runs.
- **`VerdictWords.PausedBy(windows, model)`**: the one paused rule (section 3).
- **`NodeTable.NeedsYouShown`**, **`ModelTable.FocusStartedAsync`**, `model-off-act-{id}`: lists.md.
- **`MaintenanceNotice.Short`** and **`OverviewVerdict.Short`** (bool): one sentence per window, same buttons.
- **`SignalChart.BeginFraction`** (double?): where readings begin on the axis, null when they fill it.
- **Test helper** `tests/.../Web/OverviewScope.cs`: `OverviewScope.To(cut, node)` scopes the page the way the second
  bar does; `OverviewScope.Showing(cut)` reads the verdict's "Showing …".

## 3. Decisions, and where the build differs from the mockup

Decisions:

- **One paused rule** (item 4, changed by review fix 1): paused is a stopped model a window lists in
  `PausedModelIds`, the models the job stopped (`VerdictWords.PausedBy`). The verdict's "(N paused)" and the Models
  card's "paused, clients get 503" both use it. A global or node window pauses nothing it does not list, so ordinary
  stopped models stay in the closed section with Start; a stopped model under test keeps a disabled Start with "A job
  is measuring it" (the router's `MaintenanceScope.WindowFor` still decides who gets 503 while a model runs). Tests:
  `OnePausedRule_TheVerdictCountsWhatTheModelsCardFlags`, `ModelsThatAreNotRunning_…` (global window).
- **First token p95 for the window**: engines keep no histogram per window, so the figure is the highest per-sample
  p95 of any model in the window (and the latest), with that model's name.
- **The window** changes the two windowed figures, the chart, the strips and Service level. The "Now" figures keep
  their values; their sparklines (shown from 1,700 px only) draw the window's trend. Fleet totals and the Models
  card's Requests stay "since start".
- **No traffic**: the Now group shows one "Traffic · No requests" figure (two columns wide) in place of Generation and
  Requests; the window's two figures stay with a dash and what they count, because the window can hold traffic the
  latest reading does not. The choice reads the latest reading only (generation, requests, a measured error rate), so
  the 5 / 15 / 60 control never swaps the Now tiles (review fix 7).
- **Service level's note** says "no failure in the window" from the router's finished requests when no engine reports
  finish reasons (the fake engines do not), as the mockup shows.
- **All models once**: the head of the Models card in every state; the "No history" empty state lost its own "Open
  Models" button (it keeps Open Services).
- **Readout words**: the side panel says "Running · queued" and "First token" like the page (`ModelReadout.razor`).
- **The tip** (`data-tip="overview"`) is on the window control only while the verdict is green: tour.js shows a tip
  when its anchor appears, so the tip waits until nothing needs the operator.

Differences from `v3.html` / `v3-calm.html`, each with its reason:

1. The 5 / 15 / 60 control heads the "Last 15 min" group, not the Load card's head: the task says the control heads
   the windowed group, and it keeps the control beside the figures it changes.
2. The figures are two sunken `c-figs` groups (the house component), not one bordered strip of six cells.
3. The GPU legend has one row per GPU, name and figures with no colour swatch (the strips have no series colour;
   review fix 11); the mockup joins rows with the same figures ("demo-pc GPU 0, GPU 1").
4. Nodes card note: "4 online · 1 offline · 1 awaiting approval · 4 of 5 nodes report memory · scope a node for its
   history"; the mockup has the coverage only. The task (item 9) asks for `NodeSentence` and `MemoryCoverage` there.
5. Node order in the Nodes card and the cause texts in Needs you are the lists package's (pending node first, then
   offline, then by name); the mockup puts demo-old first.
6. At 400 px the six figures come before the chart; the mockup draws the chart first. Moving it with CSS `order` would
   put the window control's tab stop before a chart it sits under; the DOM order is also the reading order.
7. At 400 px the Models table scrolls inside its card (lists' table); the mockup draws a card per row.
8. The chart's top is a round number over the window's highest stacked total (1,000 or 500 in the demo); the
   mockup's capture had a spike to 5,000.
9. The one-time tip shows above the verdict on a green fleet (calm); the mockup draws no tip.

Left out because the product does not have it (common change 34): event marks on the chart, an affected-client count,
a recovery time, a fit promise.

## 4. Coverage

`_src/cov/10-shell-overview.tsv`: the rows of the Overview and the rows that pointed at the Overview's parts. The
TSV's last column of every row marked "moved" now says where the part is (this branch rewrote 38 of them), and the
matching rows of `phase1/coverage.md` end with "Phase 9 (page): …".

| Row | State | How checked |
|---|---|---|
| 3 Readouts on one node (moved: Busiest GPU, For a new model) | met | seen 1366 dark; `FleetTiles_SumFreeMemoryOverNodes_AndNameTheBusiestGpu` |
| 4 Readouts on several nodes (moved: verdict, Generation) | met | seen; `TheVerdict_IsThePagesFirstLine_…` |
| 24 One-time tip (moved: new words, waits for green) | met | `TheTip_WaitsWhileTheVerdictIsNotGreen`, `TheTip_WaitsWhileAWindowInterruptsTheFleet`, `TourScriptTests`; seen on calm 1366 |
| 30 Rail Overview badge (moved) | met | seen: no badge; Generation figure |
| 59 One-time tip slot | met | seen calm 1366 |
| 60 Overview header (moved: hidden H1, verdict, second bar) | met | `UntilTheFirstReading_…` (one H1, `c-sr`), `TheModelAddedNotice_…` (focus), seen |
| 61 Time window (moved: windowed group head) | met | `TheWindow_ChangesTheWindowedFiguresOnly_TheNowGroupStays`, `WindowSelector_IsAGroupOfThreeButtons_…`, `WithoutMonitoring_…`; seen 5 and 60 min at 1366 |
| 62 All models and Add model (moved) | met | `Overview_ListsNoModelCards_AndLinksToAllModels`, `Overview_OneRowPerNode_…`; seen |
| 63 Red callout, not read | met | `AFailedReading_KeepsTheLastOne_…` (by test only: the demo cannot fail a read) |
| 64 Amber callout, no history | met | `WithoutMonitoring_TheWindowStaysInPlaceSwitchedOff_…` (by test only) |
| 65 Green callout after adding | met | `TheModelAddedNotice_…`; seen `/?added=fake-coder` (section 5) |
| 66 Query keys (moved) | met | `Monitoring_TwoNodes_ShowsTheScopeControl_AndTheNodeFromTheUrl`, `ThePage_FollowsTheAddress_…`, `MonitoringTests` redirect tests |
| 67 Node scope rail (moved: second bar) | met (shell's part) | `Overview_TenOrMoreNodes_AnyOfThemCanBeTheScope`; the select is the shell's |
| 68 Scope (moved) | met | `Deck_ScopingToANode_…`, `NeedsYou_IsTheActivityList_ScopedWithThePage_…`; seen `?node=demo-dgx` |
| 69 KPI Generation (moved) | met | `KpiStrip_ShowsFleetNumbersFromHistory_…`; seen |
| 70 KPI Requests (moved) | met | `RequestFigures_SayWhatTheyCount_…`; seen |
| 71 KPI TTFT p95 (moved: First token p95, window) | met | `KpiStrip_…` ("slowest: … · target under 1 s"); seen "no latency samples" |
| 72 KPI Error rate (moved) | met | `RequestFigures_…`, `RendersRouterCountersPerModel_…`; seen |
| 73 KPI Traffic (moved) | met | `IdleReadyModel_NoFinishedRequests_SaysNoTrafficOnce`, `Kpis_NoReadyModel_SayNoTrafficOnce` (by test only) |
| 74 KPI Memory free and GPU (moved) | met | `FleetTiles_…`, `ForANewModel_IsTheLargestPlaceAfterItsReserve_…`, `Deck_ScopingToANode_…`; seen |
| 75 KPI trend line (moved: from 1,700 px) | met | seen at 1920 (sparklines), 1366 (none); `FleetTrend_AlignsOnTheConfiguredSamplingInterval` |
| 76 Signal title and (i) (moved: Load) | met | seen; keyboard reaches `signal-help` |
| 77 Signal facts (moved) | met | `Monitoring_UnifiedNodeWithoutGpuReadings_ExplainsTheDashes` (`pulse-run-wait`); seen |
| 78 Signal chart (moved: 230 px, full scale, readings begin) | met | `SignalChart_MarksWhereReadingsBegin_…`, `SignalChart_StacksTheModels_…`; seen |
| 79 GPU heat strip (moved: in the plot) | met | `SignalChart_MarksWhereReadingsBegin_…`; seen |
| 80 Signal empty text | met | `SignalChart_WithNothingToPlot_…`, `ScopedToTheNodeThatWaitsForApproval_…` |
| 81 to 84 Fleet today | met (shell's card) | seen Fleet totals at 1366; shell's tests |
| 85 Empty state 'No models yet' | met | `AnEmptyFleet_LeadsWithTheNextStep_BeforeAnyFigure`; seen in `empty` (section 5) |
| 86 Service level bars | met | `Deck_ShowsTheFleetCounters_AndServiceLevels_…`; seen |
| 87 Service level streak chips (moved) | met | `TheZeroErrorStreak_IsTheNoteOfServiceLevel`, `ServiceLevel_SaysACleanWindow_FromTheRouter_…`; seen |
| 88 Leaderboard title (moved: Models) | met | `Deck_ScopingToANode_…` ("2 · Office PC"); seen |
| 89 Leaderboard columns (renamed) | met | lists' tests; seen at 1366, 1920 |
| 90 Sort (Sort again) | met | `TheModelsCard_KeepsItsRowsInPlaceAcrossARefresh_UntilSortAgain`; seen Sort again at 1366 |
| 91 Readout | met | seen: Readout opens the side panel, Esc closes |
| 92 Show all nodes when scoped (moved) | met | `Monitoring_PickingNodes_…` (verdict's All nodes, the card's clear) |
| 93 Not running (closed Stopped section) | met | `ModelsThatAreNotRunning_AreListed_FailedFirst_…`; seen open and closed |
| 94 Empty row | met | lists' tests |
| 95 to 98 Readout | met | `MonitoringTests` readout tests, `Readout_OfAnEmbeddingModel_…`; seen |
| 99 to 105 Nodes | met (lists' card, page's note and history) | `Overview_OneRowPerNode_…` (node sentence), `Monitoring_DiscreteNode_…`; seen |
| 106 Next links (moved: second bar) | met (shell's part) | `Overview_VitalsComeFirst_…` (none on the page), shell's tests |
| 107 /monitoring | met | `MonitoringTests` redirect tests |
| 128, 132, 133, 135 to 138 components | met | seen; words follow the moves |

Overview findings (`_src/findings/10-shell-overview.tsv`):

| Id | State | How checked |
|---|---|---|
| SH-01 tour from Help, first run | met | `TheTourAndTheTip_FindTheirAnchorsOnThePage`; `keys.py` |
| SH-09 sub-menu one row | partly (shell's) | `shellwidth.py` on `/`: one row from 1,101 px; it wraps below by design ("rows" problems at 700 and 1,000 px, section 5) |
| FL-01 nothing cut | met | `check.py` (section 5) |
| FL-02 request figures say what they count | met | `RequestFigures_…` |
| FL-03 first run | met | `AnEmptyFleet_…`; seen in `empty` |
| FL-04 Not running | met, revised | the owner's FL-04 revision (closed Stopped section): `ModelsThatAreNotRunning_…`; seen |
| FL-05 readout as a side panel | met | seen |
| FL-20 everything follows the scope | met | `Deck_ScopingToANode_…`; seen `?node=demo-dgx` |
| FL-21 1920 is one window | not met, replaced | V3 (r4, NOTES round 5) is 1,832 px at 1920 in its own mockup; this build is 1,741 px |
| FL-22 a node row shows its failures | met | lists' tests; seen "2 Ready of 8 · 1 failed · 5 stopped" |
| CC-03 | met | as SH-09 |

## 5. For the lead

- **Files outside this package**, smallest changes:
  - `Layout/MaintenanceNotice.razor` (shell's): `Short` parameter, one sentence per kind of window; the buttons moved
    into one `Buttons` fragment used by both forms (same test ids). The banner's long text is unchanged.
  - `Ui/OverviewVerdict.razor` (shell's): `Short` parameter, passed to the notice.
  - `Ui/VerdictWords.cs` (shell's): `PausedBy`, used by `StoppedHeld`.
  - `Widgets/ModelReadout.razor`: the words "Running · queued" and "First token".
  - `tests/.../DashboardGroupingTests.SubNavScope.cs` (shell's test): the page's scope is read from the verdict.
  - `_src/cov/10-shell-overview.tsv`, `phase1/coverage.md`: the "moved" words.
  - `tools/ui-check/check.py` (lead's): the "clip" check skips `.c-sr` elements. The Overview's H1 is visually hidden
    (a 1 px box by design) and was reported as cut text on `/` and `/monitoring`; nothing drawn on screen is skipped.
- **Deleted, and how it was proved unused**: in `Dashboard.razor` the fragments and members `ScopeRow`,
  `ReadyDetail`, `MemoryFreeValue`, `MemoryDetail`, `LeaderboardNote` (renamed `ModelsNote`); in
  `Dashboard.razor.css` the rules for `.c-ov-scope`, `.c-ov-nodes` (flex-wrap, from the old scope buttons),
  `.c-ov-nextl`, `.c-ov-kwrap`, `.c-ov-k …`, `.c-ov-rank`, `.c-ov-lb .c-ov-nm`, `.c-ov-lb .c-ov-where`,
  `.c-ov-lb .c-spark`, and the old `.c-ov-plot` flex rule. Proof: grep over `src` (`.razor`, `.cs`, `.js`, `.css`)
  finds none of these classes outside the removed lines; the rules are scoped to `Dashboard` (`::deep` under `.c-ov`), so
  no other page can use them; and a browser pass over every route of `routes.json` in the full state found no element
  with any of these classes (section 5, "Checks").
- **Wanted in `c.css`**: none.
- **For the lists package**: in the Nodes card at 1366 the memory figure "120.0" touches the end of its bar on a
  unified node in the first-run layout (`page-first-run-1366.png`); the busy and calm layouts are fine.
- **Demo**: no change to `deploy/demo` or `DevSeed.cs`.
- **`shellwidth.py` on `/`**: the page is no longer wider than the window at 1,101 and 1,200 px (the old Leaderboard
  was). The second bar's "rows" problem at 700 and 1,000 px is the shell's wrap below 1,101 px (shell.md section 5).

### Checks

All on the preview at 127.0.0.1:8092 (container `mirbadllm-p9-page`, stopped at the end).

| Check | State | Result |
|---|---|---|
| `check.py`, every route of `routes.json` (88) | full | 2 problems before the `.c-sr` change: `h1.c-sr "Overview"` clipped on `/` and `/monitoring`; after it, `/monitoring` (the same page) re-run: ok |
| `check.py --only /` | calm, first run | ok, ok |
| `contrast.py`, every route, two themes | full | 28,056 text nodes, 0 under the floor |
| `contrast.py --only /`, two themes | calm | 534 text nodes, 0 under the floor |
| `keys.py` | full | 184 of 184; it notes the Overview has no tip host (the verdict is red there: by design) |
| `keys.py` | calm | 186 of 186 (the tip shows and stays dismissed) |
| `shellwidth.py --routes all --widths 400,1366,1920` | full | every route ok, as it is and stressed |
| `shellwidth.py` on `/`, 1,050 to 1,260 px by 10, and 1,101, 1,200 | calm, busy | ok: the page is not wider than the window |
| `shellwidth.py` on `/` at 700 and 1,000 px | calm | "rows": the second bar wraps below 1,101 px (the shell's, by design) |
| removed classes, every route (Playwright: `.c-ov-scope, .c-ov-nextl, .c-ov-kwrap, .c-ov-k, .c-ov-rank, .c-ov-nm, .c-ov-where`, `scope-row`, `overview-next`) | full | 88 routes, none found |

Seen in the browser (Playwright screenshots, compared side by side with `shots/v3-*.png`):

- busy at 1366 dark and light, 1920 dark, 400 dark; calm at 1366 dark and light, 400 dark; full at 1366 dark.
- `?node=demo-dgx`: "Showing demo-dgx · All nodes", the counts tagged "whole fleet", Needs you "2 on demo-dgx · 5
  across the fleet", the Load card tagged demo-dgx, "Figures now, demo-dgx", Models "8 · demo-dgx", the Nodes card
  the node with its history.
- Window 5 and 60: the group head reads "Last 5 min" / "Last 60 min", Failed requests and the chart's axis follow
  ("−60 min").
- Sort again re-orders the rows (they had kept their places while the speeds changed).
- The closed Stopped section opens with Show.
- Readout opens the side panel with "Running · queued" and "First token"; Esc closes it.
- Start of a stopped model opens the fit-check dialog; Esc closes it, the focus goes back to the Start button, nothing
  was sent.
- `/?added=fake-coder`: the notice under the verdict with Go to Models, Tune it, Benchmark.
- First run (`DEMO_STATES=empty`) at 1366 and 400.
- Keyboard at 1366: after the bars, Tab reaches the verdict's link and buttons, then Needs you, then the Load card's
  (i) and the three window buttons (markup order since review fix 4); every stop has a visible focus ring.

Not seen in a browser (the demo cannot produce them), by test only: the loading state, a failed read (red notice),
no monitoring history, a start error, a stopped model under test.

Screenshots in this folder: `page-busy-1366.png`, `page-busy-light-1366.png`, `page-busy-1920.png`,
`page-busy-400.png`, `page-calm-1366.png`, `page-calm-light-1366.png`, `page-calm-400.png`, `page-full-1366.png`,
`page-scoped-1366.png`, `page-window-60-1366.png`, `page-stopped-open-1366.png`, `page-readout-1366.png`,
`page-start-dialog-1366.png`, `page-added-1366.png`, `page-first-run-1366.png`, `page-first-run-400.png`.
The busy, scoped, window, stopped and start-dialog shots were taken before the last two code changes (the readout's
words and Service level's "no failure in the window" from the router); the calm, readout and first-run shots after.
