# Phase 1, package C: Overview

Branch `redesign/c-phase1-overview`, cut from the spine (7ea22bc), with phase 1 merged in (the frame and the
panels-and-keys package). Files: `Components/Pages/Dashboard.razor` and its `.razor.css`, `Components/Widgets/*`,
their tests, and the "/" entry of `tools/ui-check/routes.json`. `wwwroot/js/overview.js` is deleted (section 2).

## 1. State

The Overview is built as `overview.html` draws it, with its states: normal, scoped to a node, first run, loading,
not read, no history, model added, no traffic, the readout panel and the Start dialog. It was built, tested and
driven in a browser inside the new frame, from the merged tree, on the demo fleet (port 8093).

The build has 0 warnings and 0 errors. The last full run of `dotnet test tests/MirbadLLM.UnitTests` is in the
table below.

| Tree | Tests | Failed | Skipped |
|---|---|---|---|
| 029a4b5, the branch as I found it | 5,899 | 1 | 13 |
| 1fdf332, my first fixes, before the merge | 5,900 | 1 | 13 |
| 7cef057, the merge of phase 1 | 6,037 | 0 | 13 |
| 410d36b, the focus and row key fixes | 6,037 | 0 | 13 |
| 2d8d0c0, the last code commit | 6,037 | 0 | 13 |

The one failure before the merge is `NodesPageTests.Shell_HasANodesLinkUnderFleet_AndTheGnShortcut`. It reads
`MainLayout.razor` for a shortcut line the spine removed, so it fails on the spine too; the keys package rewrote it
and the merge brought that in.

At 1366 px the page needs 823 px (879 px while the one-time tip shows); the design is 903 px. In a 903 px window
the bottom row stretches and the page is exactly one window. At 1920 px it is one window of 1,080 px.

What the demo cannot show was checked by bUnit tests only. Section 4 says which rows those are.

## 2. The earlier work and what became of it

Two sessions worked here before me. f81fe0f is the first one's work in progress, which did not build. f42df8a to
029a4b5 are the second one's: it made the page build, moved the tests to the new markup and added two test files.
Neither left notes. I read `git diff 7ea22bc 029a4b5` part by part against the design, `changes.md` and the page
as it was (`git show 7ea22bc:…`), then ran it.

### Kept as written

- `Dashboard.razor`: the page head with its stamp, the four notices, the loading and first-run shapes, the Scope
  row, the figure strip, the two card rows, the readout and the Start dialog. The scope-following counts, the
  kept reading after a failed read, the Start flow through `ModelLifecycle` and the URL keys `node`, `model` and
  `added` are as the earlier session wrote them.
- The widgets `NeedsYouCard`, `FleetStatsPanel`, `ServiceLevelPanel`, `HelpTip`, `TrendLine`, `ModelTable`,
  `NodeTable`, `SignalChart`, `ModelReadout`, and the option C branch of `LineChart`.
- `Dashboard.razor.css`: layout only, every rule under `.c-ov` with a `c-ov-` class.
- The two new test files, `DashboardGroupingTests.OptionC.cs` and `OverviewWidgetsTests.cs`. I read both. Their
  assertions read real text, addresses and calls; none is empty.

### The tests that changed

No test method was removed. The nine files that test this page have the same number of tests before and after
(`DashboardGroupingTests` and its `Counts`, `Deck`, `Overview`, `Mn132` parts, `DashboardTests`,
`MonitoringHostChartsTests`, `MonitoringTests`, `NodeSelectorTests`). Thirteen were renamed to say what the new
page does. Where an old assertion read an element that is gone, the promise moved:

| Old element | Where the promise is now |
|---|---|
| Signal total (`pulse-total`), Ready and Errors facts | The tiles `kpi-gen`, `kpi-ready`, `kpi-errors` |
| Rail card: memory ring and its title | The node row's memory bar, with every part in its `aria-label` |
| Rail card: counts and beads | `node-group-summary-{id}` ("1 Ready of 2 · 1 failed") |
| `signal-canvas` | `signal-chart`, a server-rendered SVG, and its table for screen readers |
| Run · wait pips | The two numbers in the Leaderboard and in Signal |
| "Not reported by this node" | "not reported" beside the dash |
| Window as native radios | Three buttons, the pressed one is the window |
| Leaderboard sorted by a column head | The Sort select |
| Readout under the Leaderboard | The side panel; Esc closes and focus returns to the row's button |
| "N not running" fold | The open group "Not running · n", each row with its state, cause and action |
| No Start on the Overview (`start-a` absent) | Dropped: change 23 puts Start there, with the fit check |

The merge removed nine tests from `DashboardGroupingTests.cs` and `.Counts.cs`. They are the shell's, and the
frame moved them to `DashboardGroupingTests.Shell.cs` under new names (its notes list each one).

### What was deleted, and where it went

- `wwwroot/js/overview.js`, 449 lines, had two parts. `rail()` kept the page dots and the scroll position of the
  node scope rail in step; it went with the rail, and the Scope control needs no script. `signal()` drew the
  Signal chart on a WebGL canvas with a Canvas 2D fallback, followed the theme, animated the first draw and
  handled a lost context. The chart is now SVG and CSS written by `SignalChart.razor` on the server, with the same
  stack per model, the legend with now, average and peak, the GPU strip and the table. Nothing loads the file any
  more. The draw-in animation is gone.
- `Widgets/NodeScopeRail.razor` and its stylesheet: the "All nodes" card and one card per node with ring, state,
  beads and counts. The Scope control names each node with its state as a word, the node waiting for approval
  included, and the Nodes card has a row per node with the same counts and the memory bars.
- The scoped stylesheets of `FleetStatsPanel`, `ModelTable`, `ServiceLevelPanel` and `SignalChart`: their parts use
  the classes of `c.css`, and what is left is layout in `Dashboard.razor.css`.

### What I changed, and why

1. **A dash never stands alone** (`missed.md` 20, section 3). TTFT says "not measured", Peak "no samples", Disk
   "not reported", Run · wait in Signal "not reported", and the readout's latencies "not measured" in place of
   "— / —".
2. **The scoped node card.** On the node with two GPUs the four chart titles ran into each other at 1920 px. The
   per-GPU chart is now "GPU 0 memory" (its key names the models) and a chart title may wrap. The line "Last 15
   min · node" under the card head repeated the head and is removed.
3. **A model that stopped or failed stayed on the Leaderboard as Ready for up to a minute.** The history counts a
   model's last sample as fresh for 60 s, and the board listed any model with a fresh sample. The Ready tile,
   Needs you and Service level already counted it out, so one screen disagreed with itself. The old page had the
   same rule. The model's state decides now. Seen in the demo after stopping a fake model.
4. **A started model came back to the board without its row attributes.** A "Not running" row and the model's
   board row shared one `@key`, so the browser kept the element when the model became Ready and the row lost its
   `data-testid`. bUnit does not show this; the demo did. The "Not running" rows have their own key.
5. **Focus after a notice goes.** Dismissing the "model added" notice or the start notice, or a Read again that
   succeeds, removed the button that had the focus, and the next Tab started at the top bar. The stamp in the page
   head takes the focus first.
6. **Signal's "now" for a model that stopped.** The legend printed the last rate the model ever had. It now reads
   the newest three steps only, and "—" when the model has no reading there. Seen 15 s after stopping a fake model.

### What I added

- Tests for each change above, and `TheTourAndTheTip_FindTheirAnchorsOnThePage`, which holds the four hooks other
  packages use.
- `phase1/overview-1366.png`.

## 3. Decisions and differences from the design

**`missed.md` 20, "a '—' means the node does not report that value".** The keys package left the tip without
that sentence and left the words to this package. On the Overview every dash now has its reason beside it or in
the line under the figure: "not reported", "not measured", "no samples", "no reading yet", "nothing finished
yet". The tip does not need to explain the dash.

Differences from `overview.html`, each on purpose:

- The tile is "Memory free", not "Host memory free". On a node with discrete GPUs the figure is free VRAM.
- A model that is starting reads "loading; its log shows the progress". The design's "usually 2–5 min" is an
  estimate the product does not have.
- A failed model reads "failed", and a degraded node's button is "Open node" where the design draws "Update".
  Both come from `AttentionWords` (contract 5), so the card and the Activity panel say the same.
- Signal, Service level and the history charts keep an (i) button with the explanation the old page had.
- First run: the right column is the Nodes card with the node's memory parts, not a separate "This host" card, and
  Fleet totals keep four columns.
- A scoped node's download is in its row and in the line under it, not a table row of its own.
- The Start dialog's title ends with a question mark.
- The scoped view at 1366 px is 1,070 px for the unified node and 1,128 px for the node with two GPUs; the
  design's scoped view is 991 px. The extra lines are the product's notes on the demo data: budgets above the
  measured use, one sentence per GPU, and the source of the per-model memory.
- At 400 px the Leaderboard scrolls sideways inside its card, as in the design. The fourth visible column is cut
  at the card's edge until it is scrolled.
- `data-tour="kpis"` is on the figure strip; the design has no such hook and the tour does not use it yet.

Seen when comparing `phase1/overview-1366.png` with the design's `overview-1366.png`:

- The demo has two nodes and four Ready models, so Needs you is its empty state and there is no "Not running"
  group. With one fake model stopped, the group and the Start dialog were seen and match the drawing.
- TTFT reads "— not measured" in every row: the fake engine reports no latency. The design shows figures.
- Service level's note is "15 min": the fake engine reports no finish reasons, so there is no streak to print.
- Node rows have a third line, "budget 72.0 · 0.0 used". It shows only when the budgets exceed the measured use.
- The bottom row is taller than drawn, because the page has fewer rows above it and fills the window.
- The top bar shows the two demo chips and no Ready and Nodes readouts at this width. That is the frame's rule.
- No "System messages" entry under Overview (no route yet) and no "Review aid" strip (a design aid).

## 4. Coverage

"Seen" means I saw it in a browser on the merged tree, port 8093, at the widths named. "By test only" means a
bUnit test holds it and the demo cannot show it. The checks:

- `check.py --url http://127.0.0.1:8093 --only "" --no-others`. An empty `--only` selects every rebuilt route, so
  it checked `/dev/kit`, `/` and `/monitoring`. Route "/" at 400, 1366 and 1920 px, dark and light: 6 states
  pressed and 6 dialogs opened, no clipped text, no overflow, no script error. The run exits 1 for one finding, the
  same on all three routes: the Help menu's "What's new" button has no behaviour. It is the frame's button and
  waits for the messages package.
- `contrast.py`: 1,562 text nodes on the three rebuilt routes, both themes, 0 under the floor.
- `keys.py`: 186 of 186, nine tour steps.
- My own scripts, not in the repository: sizes and overflow at three widths and two themes; scope, window, sort,
  readout and help by keyboard at 1366 px; the Tab order (28 stops in reading order; each has a focus ring, and the
  Sort select marks focus with its border colour, the frame's rule); the added notice; the `/monitoring` redirect;
  stopping and starting one fake model.

Rows of `_src/cov/10-shell-overview.tsv`:

| Row | Met | How checked |
|---|---|---|
| Overview header: title, node count, live stamp | met | Seen |
| Time window 5, 15, 60 min | met | Seen: each button, the cards follow. Off with its reason when there is no history: by test only, `WithoutMonitoring_TheWindowStaysInPlaceSwitchedOff_…` |
| All models and Add model | met | Seen |
| Red notice: not read | met | By test only, `AFailedReading_KeepsTheLastOne_NamesWhatWasNotRead_AndOffersReadAgain` |
| Amber notice: no monitoring | met | By test only, `WithoutMonitoring_…` |
| Green notice after adding a model | met | Seen with `/?added=fake-chat-small`: three links, Dismiss by keyboard, the toast, focus on the page head |
| Query keys node, model, added | met | Seen: all three in the address and read back from it |
| Node scope rail | met as the Scope control | Seen. Ten or more nodes: by test only, `Overview_TenOrMoreNodes_AreAllInTheOneScopeControl` |
| Scope: pick, pick again, All nodes | met | Seen, by keyboard |
| Tiles Generation, Requests, TTFT p95, Failed requests | met | Seen. TTFT naming the slowest Ready model: by test only, `KpiStrip_ShowsFleetNumbersFromHistory_…` |
| Tile "No requests" with its reason | met | By test only, `Kpis_NoReadyModel_SayNoTrafficOnce`, `IdleReadyModel_NoFinishedRequests_SaysNoTrafficOnce` |
| Tiles Memory free and GPU use | met | Seen on two nodes. One node: by test only, `AFailedReading_…` (memory), `KpiStrip_…` (GPU) |
| Trend line in a tile | met | Seen |
| Signal: title and (i) | met | Seen; Esc closes the explanation |
| Signal: total, Ready, Run · wait, In flight, Errors | met | Seen: Run · wait and In flight in Signal, the other three as tiles |
| Signal chart, legend, axis, table | met | Seen; the table for screen readers by test, `SignalChart_StacksTheModels_…` |
| Signal: GPU strip | met | Seen |
| Signal: empty text | met | By test only, `SignalChart_WithNothingToPlot_SaysWhy_…` |
| Fleet totals: Served, Tokens, Crash-free, Failed | met | Seen. Error budget left is in Service level |
| Empty state "No models yet" | met | By test only, `AnEmptyFleet_LeadsWithTheNextStep_BeforeAnyFigure`, `AnEmptyFleetOfSeveralNodes_…` |
| Service level: three levels with value, word and bar | met | Seen: on target, not measured. Watch and below target: by test only, `ServiceLevel_SaysWhereEachLevelStandsInAWord_…` |
| Service level: streak chips | met as the card's note | By test only, `TheZeroErrorStreak_IsTheNoteOfServiceLevel`. Crash-free is in Fleet totals, Ready is a tile (seen) |
| Leaderboard: title and note | met | Seen, whole fleet and scoped |
| Leaderboard columns | met | Seen at 1366 and 1920 px; at 400 px the table scrolls sideways |
| Leaderboard: sort | met as the Sort select | Seen |
| Leaderboard: open the readout, Esc closes | met | Seen by keyboard; focus returns to the row's button |
| Leaderboard: Show all nodes when scoped | met | Seen: "All nodes" in the scoped card and in the Scope control |
| Leaderboard: models not running | met | Seen for Stopped and Starting (one fake model stopped, then started). Failed and Stopping: by test only, `ModelsThatAreNotRunning_AreListed_FailedFirst_…` |
| Leaderboard: empty row | met | By test only, `EmptyHistoryShowsCollectingAndNoModelsEmptyStates` |
| "Select a model" panel | met: there is none | Seen |
| Readout of a model | met | Seen at 1366 and 1920 px |
| Readout actions | met | Seen: Logs, Benchmark, Tune, Open model, Close. The job chip: by test only, `AModelBusyWithABenchmark_SaysSo_…` |
| Readout: why a Ready model has no metrics | met | By test only, `TheReadoutOfAModelWithoutEngineFigures_StaysOpenOverARefresh_…` |
| Nodes: heading and counts | met | Seen |
| Node row: bar, name link, state, notes, reasons | met | Seen for Online. Degraded, Draining, Offline, reasons: by test only, `DegradedAndDrainingNodes_ShowTheirStateAndReasons_…`, `NodeStates_FollowTheCache_…` |
| Node facts: GPU, temperature, power, peak, disk | met | Seen. Downloads: by test only, `Deck_NodePanels_ShowPeakMemory_ModelDisk_AndDownloads` |
| "Not reported by this node" | met as "not reported" | Seen on demo-dgx (GPU use) |
| Node: its Ready models with tok/s | met | Seen in the scoped view ("Ready here") |
| Single node: memory bar | met | Seen in the scoped view, with every part in words. A fleet of one node: by test only, `MemoryBar_PrintsEveryValueInItsLegend` |
| History of a scoped or single node | met | Seen for the unified node (2 charts) and the node with two GPUs (4 charts) |
| Next links | met | Seen |
| `/monitoring` redirects and keeps node and model | met | Seen |

Rows of the same file that the Overview shares with others:

| Row | Met | How checked |
|---|---|---|
| Readouts on one node (free memory and GPU use are tiles) | my part met | By test only: the demo has two nodes |
| Readouts on several nodes (the first tiles carry the same figures) | my part met | Seen: Ready 4 of 4 on the tile; with one model stopped the tile, the board and the node row agree |
| Fleet attention menu (the Needs you card) | met | Seen: the empty state, and the Activity button opens the panel and Esc returns the focus. Items with cause and buttons, scoped with the page: by test only, `NeedsYou_IsTheActivityList_ScopedWithThePage_EachItemWithItsButtons` |
| Tour entry points (the first-run card) | hook met | By test only: `data-tour-start` is on the card's button |
| One-time tip on Overview | hook met | Seen: the tip shows on a first visit (the page is 56 px taller until it is closed); `keys.py` |
| Rail node list (state word and memory per node) | met | Seen for Online; other states by test only, `Overview_OneRowPerNode_WhatNeedsALookFirst_…`, `TwoNodes_UnifiedNodeHasOneBar_…` |
| PageHeader, ConfirmDialog, Drawer, EmptyState | met | Seen: the head, the Start dialog, the readout. EmptyState by test only |
| NodeFilter, NodeCard and NodeGroup | met | Seen as the Scope control and the Nodes rows |
| AgentUpdatePanel (a link from the Overview) | partly | The degraded node's button is "Open node", by test only |
| RingGauge and LoadPips; Legend and BarList; LineChart | met | Seen as numbers with bars, the Signal legend, the scoped charts |

Findings of `_src/findings/10-shell-overview.tsv` and `00-cross.tsv`:

| Finding | Met | How checked |
|---|---|---|
| SH-01, the tour does not open by itself | my part met | `keys.py`; the first-run button by test only |
| SH-03, no badge on Overview | my part met | Seen: the Generation tile |
| SH-04, every node named with its state, pending included | met | Seen for Online; pending by test only, `ScopedToTheNodeThatWaitsForApproval_…` |
| SH-05, the same list as the Activity panel | met | Empty state seen; items by test only |
| FL-01, nothing cut | met | `check.py` at three widths; seen |
| FL-02, each request figure says what it counts | met | Seen; `RequestFigures_SayWhatTheyCount_…` |
| FL-03, first run leads with the next step | met | By test only |
| FL-04, "Not running" always open, each row with its action | met | Seen for Stopped and Starting; Failed by test only |
| FL-05, no "Select a model" panel | met | Seen |
| FL-20, every card follows the scope, Fleet totals do not | met | Seen on both nodes |
| FL-21, one window at 1920 px | met | Seen: 1,080 px |
| FL-22, a node row names its models' failures | met | "1 Ready of 2 · 1 stopped" seen; failed by test only, `ANodeRowWithSeveralFailedModels_…` |
| D-16, one Ready count | met | Seen on the tile, the board and the node rows, also in the minute after a stop (change 3 in section 2) |
| XC-02, a model name opens the model's Overview | my part met | Seen in the Leaderboard and the "Not running" rows; Needs you by test only |
| XC-07, what needs the operator is on screen, nothing folded | met | Seen: Needs you, node state and memory in words, the open "Not running" group |
| XC-08, each figure once, with its window or source | met | Seen: every tile and card head says its window or "since start" |
| XC-10, one definition per count, following the scope | met | Seen, whole fleet and scoped; Failed apart from Stopped by test only, `ANodePanel_NamesFailedModelsApart_NeverAsStopped` |
| XC-01, one place per screen | the frame's | Overview is the first goal; seen |

`changes.md` items 18 to 32 each have a block in `DashboardGroupingTests.OptionC.cs`, headed with the item's
number. `missed.md` section 1: 1 (Availability is "Ready of not Stopped": seen, 3 / 3 with one model stopped), 2
(TTFT names the slowest model: test), 6 (Next links, All models: seen; the traffic tile and no monitoring: tests),
9 (three failure figures, each labelled: seen), 19 (a node's failed models are named apart from stopped: test),
20 (section 3).

## 5. For the lead, when integrating

1. The branch already holds the merge of `origin/redesign/c-phase1` at 104a4f9. One conflict,
   `tools/ui-check/check.py`: both sides added hooks to the list of controls the shell gives behaviour. I kept the
   phase branch's list. The earlier session here had also listed `data-whatsnew-open`; I left it out, so `check.py`
   reports the "What's new" button as dead until the messages package gives it behaviour and adds the hook.
2. Files outside the package that this branch changes, all from the earlier session: `Ui/StatTile.razor` (two
   parameters, `Spark` and `DetailIsName`), and `tools/ui-check/routes.json` ("/" and "/monitoring" under
   `rebuilt`).
3. Contracts kept: `data-tip="overview"` on the time window, `data-tour="overview-headroom"` on the first node
   row's memory cell, `data-tour="overview-service-level"` on the Service level card, `data-tour="add-model"`,
   `data-tour-start` on the first-run button, `data-activity-open` on the Needs you card, and `AttentionWords` for
   every item. One test holds the four tour and tip hooks.
4. Nothing is wanted in `c.css`. The page's own rules are layout.
5. Not checked: a fleet of one node in a browser, a failed model, a degraded or pending node, a job to recover,
   a download, the first-run page, the "not read" and "no history" notices. Package E's way to bring these up
   would let them be seen.
6. Seen and not looked into, because the count is the orchestration's (`FleetStats`): after I stopped and started
   a fake model, Fleet totals read "Crash-free < 1 min · since a crash". The page prints what the store holds.
7. The preview container `mirbadllm-p1-overview` is stopped.
