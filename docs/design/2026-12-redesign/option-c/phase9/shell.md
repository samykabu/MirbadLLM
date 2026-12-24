# Phase 9, package shell: the second bar, the maintenance notice, the verdict, Service level, Fleet totals

Branch `redesign/c-phase9-shell`, worktree `work/c-p9-shell`, preview port 8092 (stopped). Common changes 2, 3, 4, 5,
6, 7, 8 (the verdict's "Showing …"), 19 (Service level), 26 and 27 of `r3-fable.md` B.1, with r4 fix 1.

## 1. What it is and its state

Done: built, tested, seen in the browser in the calm, busy (`attention,runtimes,imagepin`) and full demo states.

- **Second bar on the Overview** (`Layout/SubNav.razor`): on `/` and `/monitoring` the right end holds Scope, Updated,
  Try a model, Connect a client, Run a model and Add model (the one primary button) in place of the trail. Every other
  page's bar is as it was (same markup, same 36 px).
- **One maintenance notice** (`Layout/MaintenanceNotice.razor`, `Layout/MaintenanceStopDialog.razor`): the sentence and
  buttons of one open window, moved out of `MaintenanceBanner`. The banner draws it on every page but the Overview
  (`MaintenanceBanner.Address`, given by `MainLayout`); the verdict draws it as its first line on the Overview.
- **The verdict** (`Ui/OverviewVerdict.razor` + `.razor.css`, words in `Ui/VerdictWords.cs`).
- **Service level** (`Widgets/ServiceLevelPanel.razor` + new `.razor.css`): three rows in the V3 words, "no latency
  samples", no "TTFT", not stretched.
- **Fleet totals** (`Widgets/FleetStatsPanel.razor` + new `.razor.css`): one line, head and four figures.

Left for the page package: the layout (where the verdict, Service level and Fleet totals sit), and removing the
page's own copies of what the bar now holds (section 5).

## 2. What another package may rely on

### OverviewVerdict (`Components/Ui/OverviewVerdict.razor`)

| Parameter | Type | Meaning |
|---|---|---|
| `Fleet` (required) | `FleetStatus` | The fleet's reading (the page's `_fleet`). Never scoped. |
| `Snapshot` | `LiveSnapshot?` | The reading `Fleet` was built from: models, states and `Windows` (the open maintenance windows). |
| `ScopeName` | `string?` | The scoped node's name; null for the whole fleet. Adds "Showing demo-dgx" with All nodes. |
| `TestId` | `string` | Default `overview-verdict`; every inner test id starts with it. |

- `Level` (public property): the `VerdictLevel` drawn, for the tip that waits on green (common change 9). The page can
  also call `VerdictWords.Level(fleet, snapshot.Windows)`.
- It writes `c-ui c-ovv c-ovv--{ok|warn|bad|idle}` on its own root (a bordered panel; give it the full 12 columns as
  the strip). It renders nothing else around it; the stop dialog follows it as a sibling.
- Test ids: `overview-verdict` (`data-level` = `ok`, `warn`, `bad`, `idle`; `role=status`), `-heading`, `-calm` (green's
  line), `-counts` (the count and node line), `-failed` (the "1 failed" link: the one failed model, else `models`),
  `-nodes`, `-notice` (one per window, `data-kind` = `restore`, `restoration`, `tuning`, `benchmark`), `-scope`,
  `-all-nodes` (href drops `?node=` and keeps the rest). Inside a notice the banner's own ids:
  `maintenance-view` (Open job / View progress), `maintenance-restore`, `maintenance-stop`, `maintenance-paused`,
  `maintenance-node`, `maintenance-exempt`; the dialog is `maintenance-stop-dialog`.

### VerdictWords (`Components/Ui/VerdictWords.cs`, pure)

| Function | Gives |
|---|---|
| `Level(FleetStatus, IReadOnlyList<MaintenanceState> windows)` | `Interrupted` while a window is open; else `NeedsYou` while `AttentionCount > 0`; else `Unknown` when the states were not read; else `Calm` |
| `Heading(VerdictLevel, FleetStatus)` | "Serving interrupted", "1 needs you" / "5 need you", "Model states not read", or `CalmHeading` |
| `CalmHeading(ModelCounts)` | "All 4 models Ready", "1 model Ready", "3 of 4 models Ready" (one starting), "No model is running", "No models yet" |
| `CountParts(ModelCounts, paused, blocked)` / `CountSentence(...)` | "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked)"; also "stopping" and "not reported" when there are any |
| `StoppedHeld(LiveSnapshot?)` | `(Paused, Blocked)`: stopped models an open window lists in `PausedModelIds` (`PausedBy`), stopped models with `ImageChanged` |
| `NodeSentence(FleetStatus)` | "4 online · 1 offline · 1 awaiting approval" (degraded, draining, incompatible, pending takeover named too); "Nodes not read"; "no node yet" (the amber and red verdict leave the node part out when there is no node and none pending, as green does: a single-box install) |
| `NodeLine(FleetStatus)` | "2 nodes online" when every node is online and none waits, else "Nodes: " + `NodeSentence` |
| `MemoryCoverage(reporting, enrolled)` | "4 of 5 nodes report memory", "1 of 1 node reports memory", "no node reports memory" |
| `Showing(name)` | "Showing demo-dgx" |

For the Nodes card note, use `NodeSentence` (or `NodeLine`) and `MemoryCoverage(_fleetMemoryNodes, _scopeNodeCount)`.

### ServiceLevelPanel

Parameters as before: `Bars`, `Note`, `Help`. New:

- `Bar` has an optional sixth field `NoValue`: the status word while `Score` is null (default "not measured").
- `ServiceLevelPanel.BarsFor(int ready, int shouldRun, double? errorBudgetLeft, double errorBudgetPercent,
  double? ttftP95Seconds, double ttftTargetMs)`: the three rows in V3's words ("Ready of not Stopped",
  "target under 2 % failed", "target First token p95 under 1 s", latency's "no latency samples").
- `ServiceLevelPanel.HelpFor(double errorBudgetPercent, double ttftTargetMs)`: the (i) text; `TargetText(ms)`: "1 s",
  "750 ms".
- The card carries `c-ov-fix` (never stretched); its grid is in its own `.razor.css`. Test ids unchanged:
  `service-level` (with `data-tour="overview-service-level"`), `slo-help`, `slo-{availability|errors|latency}`,
  `-bar`, `-value`, `-word`.

### FleetStatsPanel

Parameters unchanged (`Requests`, `TokensToday`, `CrashFree`, `CrashedEver`, `CountingSince`, `Routed`, `Failed`,
`Note`, `Now`). The root is `section.c-card.c-ov-fix.c-ovt` with `data-testid="fleet-stats"`; head and figures are one
flex row that wraps. Give it a full-width place (`c-s12`, or outside a grid in the page's column). Test ids unchanged:
`fleet-requests`, `fleet-tokens-today`, `fleet-failed`, `fleet-crash-free`, each with `-value`, `-unit`, `-detail`;
`.c-note` is `Note` ("whole fleet · never scoped" from the page; "nothing served yet" in the first run).

### SubNav controls (on `/` and `/monitoring` only)

- `nav.c-subnav` gets `c-subnav--ov`; the controls are `div[data-testid=subnav-controls]` (`role=group`,
  "Overview controls").
- Scope (only with two or more nodes; pending nodes count, revoked do not; ordered by name): up to four nodes
  `span.c-seg[data-testid=subnav-scope]` with `subnav-scope-all` ("All nodes · N") and `subnav-scope-{nodeId}`
  (pressing the scoped node again clears the scope); above four `select[data-testid=subnav-scope-select]`
  ("All nodes · 6", "demo-dgx · Online", …) and, while scoped, `button[data-testid=subnav-scope-reset]` ("All nodes").
- `subnav-updated` (a `LiveStamp` on the last `ShellStatus` reading without an error), `subnav-chat`, `subnav-connect`, `subnav-run`,
  `subnav-add-model` (`c-btn--primary`, `data-tour="add-model"`).
- **Hook the page must keep:** Scope only changes the address (`?node=<id>`, removed for All nodes; other query keys
  kept; the history entry is replaced, as the page's own control did). `Dashboard` follows it through
  `[SupplyParameterFromQuery(Name = "node")] NodeQuery` and `OnParametersSet`, which calls `OnScopeSelected`. The bar
  reads the scope back from its `Address` (the layout's), so the page's own scope buttons and the verdict's All
  nodes move the bar too (seen in the browser).

### MaintenanceNotice and MaintenanceStopDialog (`Components/Layout/`)

`MaintenanceNotice`: `Window` (required), `Exempt`, `Stopping`, `OnStop` (`EventCallback<MaintenanceState>`), `Lead`
(words drawn first inside the sentence), `WhyId`. It renders the sentence `span` and the `c-btns` side by side with no
wrapper. Statics: `IsRestore`, `IsRestoration`, `KindOf`, `ExemptOf(window, models)`.
`MaintenanceStopDialog`: `Window`, `Open` / `OpenChanged`, `OnStopped` (the job id). `MaintenanceBanner.Address`: the
layout's address; on the Overview the banner draws nothing (null shows it).

## 3. Decisions and differences from the design

- **The verdict's first line is the product's sentence**, not the mockup's "fake-archive is paused. Its clients get
  503 until the benchmark job restores it." The rule is one reader for both, so the verdict prints the banner's
  facts: "demo-old: a benchmark job has not restored its models yet. fake-archive is paused until the job has put back
  what demo-old served. Clients of a paused model get 503 with a Retry-After. Models on other nodes keep serving. The
  job's page shows the restoration and has Retry serving restoration when it reads Recovery required." It is three
  lines at 1366 (the mockup's is one). A shorter sentence would be a second wording of the same facts; say if the
  owner wants the banner's sentence shortened for both.
- **The verdict keeps every action of the banner**: View progress and Stop (with its confirmation, outside the status
  region) for a running job, Open Restore for recovery mode. The mockup draws only Open job because its fleet has
  only the restoration window.
- **Red** is any open maintenance window (every window pauses at least the model under test). **Amber** is the
  attention list (`FleetStatus.AttentionCount`): a stalled or slow Ready model and a job that needs recovery count, as in
  Needs you. **Unknown** (grey, "Model states not read") when the states were not read and nothing else is wrong:
  green must not say "All 0 models Ready" over a failed read.
- **Green's words** for fleets the spec does not draw: "1 model Ready", "3 of 4 models Ready" while one starts, "No
  model is running", "No models yet". Green's line names starting, stopping and stopped models before the nodes when
  there are any ("12 stopped · 2 nodes online · Nothing needs you"); the calm demo reads exactly "All 4 models Ready ·
  2 nodes online · Nothing needs you".
- **Paused and start blocked** are not FleetStatus counts. `VerdictWords.StoppedHeld` reads them from the same snapshot
  with two rules, among Stopped models only: paused is a model a window lists in `PausedModelIds` (`VerdictWords.PausedBy`,
  the same rule as the Models row; a global or node window pauses nothing it does not list), start blocked is
  `ModelStatus.ImageChanged`. If
  the lists package wants them in `FleetStatus` (its file), the verdict can take them from there.
- **Node words:** "awaiting approval" for a pending node (the spec's word; `StateBadge` says "Pending approval").
- **Scope's segmented buttons** print the state word only for a node that is not Online (`NodeSelector.StateSuffix`,
  the product's rule for node choices); the calm mockup prints "demo-dgx · Online". With the word on every button four
  nodes do not fit the bar at 1366 px. The icon, the title and the accessible name carry "Online". The select prints
  the state of every node, as the mockup does.
- **The mockup's Scope select at 1366** (`shots/v3-dark-1366.png`): label "SCOPE" in the small caps of `c-h3`, a
  200 px select "All nodes · 6" with its caret, 26 px tall, then the clock and "Updated 2s ago". The built one is the
  same (`shell-overview-busy-1366.png`); the select is `c-input` at the bar's 26 px.
- **The bar wraps below 1101 px**, as the mockup's does: three rows at 400 px (Scope; Updated, Try a model, Connect a
  client; Run a model, Add model), the order of the mockup at 400. From 641 to 1100 px the bar scrolls away with the
  page (it is not sticky there) and `--c-bars` is the top bar alone. This is intended (review fix 12): the bar's height
  there depends on what it holds (busy demo: 102 px at 700, 36 px at 1000; three rows with more nodes), CSS cannot know
  it, and `--c-bars` places the fixed connection banner, so a pinned bar would need a script to measure it after every
  change. Pinned, it would also keep 146 px of a 700 px wide window covered (top bar 44 + bar 102). From 1101 px it is
  one sticky row of 36 px, as every other bar. Four nodes with long names can wrap it above 1100 px; the demo never
  does.
- **Updated** is the shell's own reading time (`ShellStatus.At`, the circuit's shared 5 s reading), drawn by
  `LiveStamp` like the page's stamp. A reading that failed (`LiveSnapshot.Error`) does not move it: it keeps the time of
  the last whole reading (review fix 3).
- **Service level:** Availability has no "target" word (as the mockup); Error budget and Latency say "target under …".
  The help now gives the three thresholds and says "first token p95". The latency value is "—" with "no latency
  samples" beside it (the mockup's form; no dash stands alone).
- **Fleet totals** keeps the figure size of the other figures (`c-kpi`, `--ss-fs-400`); the mockup's line uses a
  smaller value. A smaller value needs a font rule in `c.css` (section 5). The label "whole fleet · never scoped" is the
  page's `Note`, as today.
- **Timing of the notice on the Overview:** the banner reads the windows every 2 s; the verdict shows them from the
  page's 5 s reading. Before the first reading (the loading skeleton) the verdict is drawn only when a window is open,
  from `IMaintenanceMode.Active`, with its notice and no counts (review fix 2). On every other page nothing changed.

## 4. Coverage

Rows of `_src/cov/10-shell-overview.tsv` (line number), `_src/findings/*.tsv`, `changes.md` section 1 and the common
changes that concern this package. "Seen" means seen in the browser at 1366 dark unless another width is named.

| Row | State | How checked |
|---|---|---|
| cov 41 Active item highlight | met | the goal and "Fleet now" stay marked on `/`; on `/` the right end holds the controls in place of the trail (common change 6); `ShellPartsTests.EveryRouteTemplate_…` (Overview branch) |
| cov 43 Banner order above every page | met | order unchanged on every page; on `/` the API-paused notice is the verdict's first line; seen on models, nodes, backup (busy and full) |
| cov 51 Notice: a backup is restored | met | `MaintenanceNotice` same text and Open Restore; `SystemMessagesTests` (banner) unchanged and green; verdict draws the same component |
| cov 52 Notice: job pauses the whole API | met | same text; `SystemMessagesTests`, `OverviewVerdictTests.Red_ForARunningJob_…` |
| cov 53 Notice: job pauses one node, exempt models | met | same text; `MaintenanceBannerNodeScopeTests`; verdict passes `ExemptOf` from the snapshot's models |
| cov 54 View progress | met | `Red_ForARunningJob_KeepsViewProgressAndStop_WhichAsksFirst` |
| cov 55 Stop asks first, Stopping… | met | banner: `SystemMessagesTests` (dialog, refusal, Stopping); verdict: same dialog component, `Red_ForARunningJob_…` |
| cov 56 Read every 2 s | partly | banner: unchanged; verdict on the Overview: every 5 s with the page (section 3) |
| cov 60 Header live stamp | met (mine: the bar's Updated) | `subnav-updated`, seen; the page's stamp is the page package's |
| cov 62 All models and Add model | met (mine: Add model) | `TheSecondBar_HoldsTheOverviewsControls_OnTheOverviewOnly`; All models stays in the page (common change 31, lists) |
| cov 66 Query keys node, model, added | met | `?node=` kept and written by the bar; `model` kept beside it (`Scope_ChangesTheAddress_…`) |
| cov 67, 68 Scope: pick a node, again or All nodes to unscope | met | `Scope_ChangesTheAddress_AndPressingTheScopedNodeAgain…`, `Scope_IsASelectAboveFourNodes_WithAllNodesToGoBack`, `ThePage_FollowsTheAddress_WhenTheSecondBarScopesIt`; seen (select, page control, verdict All nodes, reset) |
| cov 81 Served since a date | met | `OverviewWidgetsTests.FleetTotals_PrintEachFigure…` |
| cov 82 Tokens today | met | same test |
| cov 83 Crash-free | met | `FleetTotals_CrashFree_IsAWholeNumberWithItsUnit` |
| cov 84 Error budget left (once, in Service level) | met | `ServiceLevel_HasThreeRows_…` |
| cov 86 Service level: value, word, bar | met | `ServiceLevel_SaysWhereEachLevelStands…`, `ServiceLevel_HasThreeRows_…`; seen |
| cov 87 Streak chips folded | met | the note is the page's (`ServiceNote`), unchanged; Dashboard tests green |
| cov 106 Next links | met (moved) | in the bar: `subnav-chat`, `subnav-connect`, `subnav-run`; the page's copy is for the page package to remove |
| cov 132 NodeFilter rule | met | segmented up to 4 (`NodeFilter.SegmentedMax`), select above; tests above |
| SH-02 five goals, pages in a second bar | met | unchanged; `ShellPartsTests` theory |
| SH-09 sub-menu one row, fits 1366x768 | met at 1101 px and wider; wraps below on `/` | `shellwidth.py` on `/`, models, nodes, backup at 400, 700, 1000, 1101, 1200, 1366, 1920: other routes ok; `/` reports "rows" at 700 (section 5) |
| SH-11, D-14 paused chip | met | untouched (top bar) |
| FL-02 request figures say what they count | met | Fleet totals texts unchanged, tests above |
| FL-20 Fleet totals labelled whole fleet | met | `Note` unchanged; Dashboard tests |
| D-16, XC-10 one Ready count, Failed apart | met | verdict counts are `FleetStatus.Models`; "4 Ready … 12 stopped" adds up to the top bar's 4 / 18 (seen busy) |
| XC-01 every screen has one place | met | unchanged on every page |
| XC-03 stop asks first | met | verdict's Stop opens the same confirmation |
| changes.md 1, item 13 Stop asks first | met | as cov 55 |
| changes.md 1, item 19 Fleet totals | met | as cov 81 to 83 |
| changes.md 1, item 21 one scope control | partly (mine: the bar's control) | the page's ScopeRow still draws a second one until the page package removes it |
| common 2 three levels | met | `TheLevel_IsRed…`, `Red_…`, `Amber_…`, `Green_…`; red and green seen; amber by test only (no demo state is amber: the busy states always hold a window) |
| common 3 / r4 fix 1 count sentence | met | `TheCountSentence_…`; seen busy: "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked)" |
| common 4 node sentence, telemetry label | met | `TheNodeSentence_…`; seen busy: "Nodes: 4 online · 1 offline · 1 awaiting approval"; `MemoryCoverage` for the page |
| common 5 notice is the verdict's first line on Overview only | met | `TheMaintenanceBanner_IsTheVerdictsFirstLineOnTheOverview_…`; seen: no banner on `/`, banner on models, nodes, backup, restore (busy and full) |
| common 6 controls in the bar | met | tests above; seen 400, 1366, 1920, dark and light |
| common 7 Scope select above four nodes | met | tests above; seen select (6 nodes) and segmented (2 nodes) |
| common 8 "Showing demo-dgx", fleet verdict kept | met (mine: the verdict's line) | `UnderAScope_…`, `ThePage_FollowsTheAddress_…`; seen scoped; "2 on demo-dgx · 5 across the fleet" is the lists package's |
| common 19 "First token p95", "no latency samples" (Service level) | met | `ServiceLevel_HasThreeRows_…` (no "TTFT" in the markup); the tile and the rows are other packages' |
| common 26 Service level rows, fixed height | met | as above; 324 x 174 px at 1366 |
| common 27 Fleet totals one line, "whole fleet" | partly | one line when given 12 columns (it wraps in today's 4-column cell, seen); the page package gives it the width |

## 5. For the lead

- **`c.css`**, two sections added at the end, marked "Phase 9": the bar's controls (`.c-subnav--ov`, `.c-subnav-ctl`,
  `.c-subnav-scope`, `.c-subnav-sel`, `.c-subnav-stamp`, the 1100 px and 760 px rules, `--c-bars` on the Overview from
  641 to 1100 px) and the verdict's colours and type (`.c-ovv*`). `CStylesheetTests` passes.
- **Wanted in `c.css`, optional:** a smaller value for Fleet totals' figures (`.c-ovt .c-kpi .c-v { font-size:
  var(--ss-fs-300) }`) to match the mockup's line.
- **`tools/ui-check/shellwidth.py`** reports "rows: the second bar is 103px tall, not 36" on `/` at 700 px. The bar
  wraps there by design (the mockup wraps below 1101 px). Exempt `.c-subnav--ov` below 1101 px, or tell me to make it
  scroll sideways instead. The same run reports the page 36 px wider than the window at 1101 and 1200 px on `/`: the
  Leaderboard table (`c-ov-lb`, lists/page), not the bar.
- **Files outside my row, smallest changes:**
  - `Layout/MainLayout.razor`: `<MaintenanceBanner Address="@_address" …>` (one attribute), so the banner knows it is
    on the Overview.
  - `Pages/Dashboard.razor` (page package's), three changes: (1) `<OverviewVerdict Fleet="_fleet" Snapshot="_snapshot"
    ScopeName="@(Scoped ? SelectedNodeName : null)" />` under the page head in every state but loading, marked as
    temporary: without it the notice would vanish from `/`; (2) `NodeQuery` (`[SupplyParameterFromQuery(Name =
    "node")]`) and `OnParametersSet`, so the page follows the bar's Scope; (3) `ComputeServiceLevels` and `ServiceHelp`
    call `ServiceLevelPanel.BarsFor` and `HelpFor` (the words moved into the panel; the page's `TargetText` stays for
    the readout).
- **The page package must remove** the page's copies of what the bar holds: Add model in the page head (testid
  `add-model`, a second `data-tour="add-model"`), the ScopeRow's node control and its Next links (`overview-next`), and
  the head's "Updated" stamp if V3 has none. Keep `NodeQuery`/`OnParametersSet` or an equivalent.
- **Moved, not deleted:** the banner's sentence markup, Stop dialog and helpers (`IsRestore`, `IsRestoration`,
  `KindOf`, `Left`, `StopAsync`, `AskTitle`, `AskTuning`) moved into `MaintenanceNotice` and `MaintenanceStopDialog`
  with their words unchanged; they were private to the banner (grep over `.razor`, `.cs`, `.js`, `.css`: no other user).
  No CSS rule and no class was removed. The banner's tests run unchanged.
- **Demo:** no demo state is amber (the busy states always hold the paused window). An `attention` state without
  the restoration window would show it; amber is checked by bUnit.
- Routes: none to move in `routes.json`.

## 6. Checks run

| Check | Result |
|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests`, base commit b399465 | 7,200 total, 0 failed, 7,185 passed, 15 skipped |
| `dotnet test tests/MirbadLLM.UnitTests`, this branch (742529b) | 7,224 total, 0 failed, 7,209 passed, 15 skipped (the run before it had 1 failure, a top-bar test that still expected the trail on `/`; fixed in 742529b) |
| `check.py --only /,monitoring --no-others` | calm: 0 problems (951 px at 1366, 1.24x); busy: 0 problems; full state (with models, nodes, backup): 0 problems |
| `check.py --only models,nodes,backup --no-others` | busy: 0 problems |
| `contrast.py --only /,monitoring,models,nodes,backup --no-others` | calm 1,886, busy 3,482, full 4,534 text nodes; 0 under the floor |
| `keys.py` | busy: 186 of 186 |
| `shellwidth.py` (`/`, models, nodes, backup; 400 to 1920) | other routes ok; `/` as in section 5 |
| Browser (Playwright) | `/`, models, nodes, backup at 400, 1366, 1920, dark and light, busy; `/` and models at 400 and 1366 calm; Scope by select, by the page's own buttons, by the verdict's All nodes and by reset; Tab order: Fleet now, Scope, Try a model, Connect a client, Run a model, Add model, then the page; no console error |

Screenshots: `shell-overview-busy-1366.png`, `-busy-light-1366.png`, `-busy-1920.png`, `-busy-400.png`,
`-scoped-1366.png`, `-calm-1366.png`, `-calm-light-1366.png`, `-calm-400.png`, `shell-models-banner-1366.png`,
`shell-backup-banner-light-400.png`, `shell-service-level-1366.png`, `shell-fleet-totals-1366.png`.
