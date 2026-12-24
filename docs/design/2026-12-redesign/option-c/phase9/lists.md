# Phase 9, package lists: notes

Branch `redesign/c-phase9-lists`, cut from `redesign/c-phase9` at b399465. Preview port 8093. Common changes 8 (Needs
you's scoped count), 10 to 18, 19 (rows), 23, 24, 29 (rows), 30 (Models), 31 (card head), and the plain causes.

## 1. State

Done. The three cards and the Activity panel are built and checked in a browser, calm and busy, plus the lead's full
demo state. Build: 0 warnings. Tests: see section 4 and the report.

What the cards do now:

- **Needs you** lists the whole fleet in harm order: a job that needs recovery (its clients get errors), a failed
  model, another model item, a node that cannot serve, a blocked start (Image changed), a node waiting for approval.
  Each item is its title (link and state words, "· since 22:31" for a failed model), the cause's first sentence whole,
  then its buttons on their own line. A cause longer than about two lines is clamped and ends with "more", which opens
  Activity. The last line is "In progress · N": starting models with their clock and Logs, running jobs, downloads. A
  job already in the list is not repeated there. Under a scope the list stays the fleet's; the head reads "2 on
  demo-dgx · 5 across the fleet" and the node's items carry an "on demo-dgx" tag. With nothing to show the card is one
  line: "Nothing needs you · nothing in progress".
- **Activity** uses the same order and shows the same first sentence followed by the rest of the cause (for a failed
  model, "Engine error: …" when the product's plain sentence differs from the engine's line).
- **Models** (was Leaderboard): head "Models · 18 · every node" (or the node's name, or "this host"), Sort with nine
  sorts, Sort again, All models. No ranks. Rows keep their place between refreshes; a new model takes its sorted place,
  a gone one leaves; Sort again or a new sort re-applies the order. Groups "Running · N" and "Not running · N". Failed,
  starting, stopping, paused and start-blocked rows are always shown, each with its state word and one action (Fix,
  Logs, Open job, Refresh the recipe image). The ordinary stopped models sit behind "10 stopped · 9 start on request ·
  Show" (a button with `aria-expanded`); each has its link, its start policy and Start, which opens the page's fit check.
- **Nodes**: a node with no reading (pending, or not serving with no figure at all) is one line: name, state, Review or
  Open node. Every memory bar fills with "free for a new model" (after the reserve). A node's reasons are printed only
  for a node that is not in Needs you, so a cause is told once.

## 2. Parameters and data-testids for the page package

### NeedsYouCard (`Widgets/NeedsYouCard.razor`)

| Parameter | Type | What the page passes |
|---|---|---|
| `Items` | `IReadOnlyList<AttentionItem>` | `_fleet.Attention`, always the fleet's list, never filtered by scope |
| `NodeId` | `string?` | the scoped node's id, null when not scoped |
| `NodeName` | `string?` | the scoped node's name (falls back to `NodeId`) |
| `Note` | `string?` | "whole fleet" on several nodes, null on one; the head adds "most harmful first" |
| `InProgress` | `IReadOnlyList<ActivityEntry>` | `InProgressLines` (see below) |
| `Now` | `DateTimeOffset?` | the page clock, for the starting clocks |

Testids: `needs-you` (card), `needs-you-count` (badge; only with items and no scope), `needs-you-note`,
`needs-you-scoped` (scoped head), `needs-you-none` (calm head; its title says what would show there),
`needs-you-activity` (button, `data-activity-open`), `needs-you-list`, `needs-you-{kind}-{id}` (li; `data-here="true"`
on the scoped node's items), `needs-you-here-{kind}-{id}` (tag), `needs-you-cause-{kind}-{id}`,
`needs-you-more-{kind}-{id}` (`a href="#activity" data-activity-open`), `needs-you-progress` (the "In progress · N"
words on the first line), `needs-you-progress-{entry key}` (li of each In progress line). `{kind}` is `job`, `model`,
`node` or `image`.

**Where In progress is read.** `ActivityFeed.InProgress` (new, `Layout/ActivityFeed.cs`): Activity's Running entries
without a job that Needs you already names (`suite-{jobId}` and `pause-recover-{jobId}` are dropped for each job item).
The page reads it with the new overload `ActivityFeed.ReadAsync(ServiceProvider, snapshot, _fleet, ct)` (the page's
cancellation stops its wait, review fix 14) right after
`FleetStatus.Build`, and adds one line per node with a running download (`download-{nodeId}`, Open node). That is
`Dashboard.InProgressLines`.

### ModelTable (`Widgets/ModelTable.razor`)

| Parameter | Type | Notes |
|---|---|---|
| `Rows` | `IReadOnlyList<Row>` | Ready models, unchanged record |
| `NotRunning` | `IReadOnlyList<Off>` | `Off` lost `Cause`; gained `PausedHref` (the job that paused it), `ImageChanged`, `StartsOnRequest`, `NotReported` (no state reported: kept out of the closed section, drawn after the held rows with "no state reported" and Start, review fix 10) |
| `Title` | `string` | default "Models" |
| `Note` | `string` | the scope words only: "every node", the node's name, or "this host"; the head adds the count |
| `Charted` | `IReadOnlyCollection<string>?` | ids of the models drawn in the chart; null means "Ready rows with samples" |
| `SelectedId`, `SelectedIdChanged`, `OnStart`, `OnCancelStart`, `WindowLabel`, `EmptyText`, `ShowNode`, `Now` | | unchanged |

Testids kept: `model-table`, `model-sort`, `model-table-all`, `monitoring-no-models`, `model-row-{id}`,
`model-row-state-{id}`, `model-tps-{id}`, `model-load-{id}`, `model-kv-{id}`, `model-ttft-{id}`, `model-req-{id}`,
`model-row-open-{id}`, `model-table-off`, `model-off-{id}`, `model-off-state-{id}`, `model-off-why-{id}` (now the flag or
the policy words), `model-off-fix-{id}`, `model-off-logs-{id}`, `start-{id}`, `cancel-start-{id}`. New:
`model-sort-again`, `model-table-running`, `model-table-stopped-toggle`, `model-table-stopped-count`,
`model-table-stopped` (the closed `tbody`), `model-dot-{id}`, `model-off-job-{id}`, `model-off-refresh-{id}`,
`model-off-act-{id}` (the row's action cell, `tabindex=-1`). `FocusStartedAsync(id)` (public) focuses the row's first
button when the model runs, else that cell: the page calls it when a confirmed Start's dialog has closed, because the
Start button left with the row (review fix 13).

### NodeTable (`Widgets/NodeTable.razor`)

Parameters `Lines`, `Title`, `Note`, `Label`, `Actions`, `ChildContent`, `Now`, `Full`, and `NeedsYouShown` (default
true; review fix 6): false when the page has no Needs you card (the first run), and then every row keeps its reasons. The head's node
sentence is the page's to fill through `Note` (the shell's `VerdictWords` gives it). A one-line row has
`data-short="true"` and keeps `node-group-{key}`, `node-group-link-{key}`, `node-group-state-{key}`; its button is
`node-group-open-{key}`. With Needs you shown, `node-group-reasons-{key}` appears only on an Online, non-draining
node.

## 3. Decisions and differences

- **Harm order.** Every job that needs recovery ranks first (its paused models give 503). Inside a rank the product's
  order stays (stable sort).
- **Paused row.** A stopped model is "paused, clients get 503" only when a maintenance window lists it in
  `PausedModelIds`. Marking every stopped model on a node under a benchmark would flag models nobody paused. The shell's
  verdict counts with the same rule (`VerdictWords.PausedBy`, review fix 1).
- **Refresh the recipe image** in the row and in Needs you is a link to the model page, where `ImageChangedCallout`
  asks first (ConfirmDialog) and runs `MoveService.RefreshRecipeImageAsync`. An in-row dialog would unmount mid-run:
  the refresh drops the pin, so the row leaves the always-shown group. Never runs on load.
- **"more"** opens the Activity panel only; `shell.js` cannot scroll to one item. The two-line test is a character
  count (110) plus a CSS line clamp; the code marks it as a shortcut.
- **Node "offline since"**: the product has only the last contact time, not when the node went offline, so Needs you
  shows none. A failed model shows "since" from `ModelStatus.Since`.
- **Stale node with figures** (Offline but the window still holds readings, e.g. demo-dark) keeps a full row with
  "Last seen … · figures are the last known, not live". Change 24 speaks of a node with no reading; this one has
  readings, and three NodeSelectorTests prove its figures. Its cause is no longer in the row.
- **Count badge.** Shown only with items and no scope. "Nothing needs you" and "2 on demo-dgx · 5 across the fleet"
  say the count, and the badge made check.py report them clipped at 1366 px.
- **Models table width at 1366 px.** The card is 883 px. Header words wrap ("Running · queued", "KV cache") so the
  table's least width is about 750 px, and the name cell keeps 7rem. Long names still wrap to two lines at 1366
  ("demo/qwen3-8b-pinned"); at 1920 they are one line. At 400 px the table scrolls inside its card.
- **"Start policy not reported"** when the model has no on-demand settings, as the brief says.
- **Plain causes, no new system.** Which causes get a plain sentence:
  - failed model: `FailureText.Show` on the engine line (`UiFormat.FailureSummary` picks it, `PlainReason` strips
    exception types and stacks); it knows agent refused or unreachable, untrusted certificate, HTTP/2, TLS, not paired,
    name not found, no route, connection cut, agent HTTP 401/403/404/5xx, disk full, permission denied, Hugging Face
    401/403/404. Anything else shows its own first sentence;
  - job that needs recovery: `BenchmarkJobResults.PlainReason(job.Note)`;
  - node: the first sentence of each of the product's reasons (`NodeDetail` words);
  - blocked start: `ImageChangeWords.Refusal`, "A start is refused until the recipe image is refreshed." (new constant in
    phase 8's `ImageChangeWords.cs`, also used by its `Detail`);
  - approval: the product's own "Waiting for operator approval.".
- **Deletions, each proved unused by search and the browser pass:** the rank number and its markup in `ModelTable`;
  `ModelTable.Off.Cause` (the page no longer fills it); the page's `_attention` field (Needs you takes the fleet list);
  `NodeTable`'s "models" and "other" bar segments and their legend swatches (the bar is one fill now). The page's
  `.c-ov-lb .c-ov-nm`, `.c-ov-where` and `.c-ov-rank` rules in `Dashboard.razor.css` no longer match anything; they
  are the page's file, so I left them (section 5).

### Changes to files that are not mine

- `Pages/Dashboard.razor`: NeedsYouCard call (`Items="_fleet.Attention"`, `NodeId`, `NodeName`, `Note` without "only",
  `InProgress`, `Now`); ModelTable `Note` is the scope words; `_attention` removed; `_inProgress` field read after
  `FleetStatus.Build`; `InProgressLines` property; `OffFor` fills `PausedHref`, `ImageChanged`, `StartsOnRequest` and
  "Start policy not reported", and no longer `Cause`.
- `Ui/ImageChangeWords.cs`: the `Refusal` constant.
- Tests changed because the cards changed: `DashboardGroupingTests` (.cs, .Deck, .OptionC, .Overview, .Shell),
  `FleetStatusTests`, `MonitoringTests`, `NodeSelectorTests`, `ShellPanelsTests`, `NodesPageTests` (the Nodes page's
  "need you" words follow FleetStatus's order, so they now read "1 Degraded · 1 pending"). No test was deleted; each changed
  assertion moved its promise (for example the node's reason is now asserted in Needs you).

### Rules wanted in c.css (shared)

None needed. The card rules are layout-only in the three `.razor.css` files. If the page wants the same name cell in
another table, `.c-mt-nm` (one grid track, `minmax(0, max-content)`) could move to c.css.

## 4. Coverage

Rows of `_src/cov/10-shell-overview.tsv` (line numbers):

| Row | What | State | How checked |
|---|---|---|---|
| 3, 4 | Fleet attention readout becomes the Activity count | met (list side) | keys.py: Activity count equals the panel list, 186 of 186 |
| 5 | Offline node is an item with cause and button | met | test; browser (demo-old, demo-dark) |
| 6 | Degraded node is an item | met; the "agent outdated" item not seen in any demo state | browser (demo-edge) |
| 15 | Activity and Needs you list; jobs and approvals counted; starting model under Running | met | OverviewListsTests, ShellPanelsTests; browser |
| 64 | No history: the Leaderboard card says what it needs | partly: the page's placeholder card is still titled "Leaderboard" | read the page |
| 88 | Card head | met as V3 ("Models · 18 · every node") | test; browser |
| 89 | Columns | met with the V3 names; failed share warning and "since start" kept | tests; browser |
| 90 | Sort select | met, nine sorts, Sort again | tests |
| 91 | Readout button, Esc | met, unchanged | tests |
| 92 | All nodes when scoped | met (Scope, Nodes card); All models once in the Models head | browser |
| 93 | Not running group | met as revised by the owner (FL-04): failed, starting, paused, blocked always shown; ordinary stopped in the closed section; the cause is in Needs you | tests; browser by keyboard |
| 94 | Empty row | met (`monitoring-no-models`) | test |
| 95 to 98 | Readout panel | not touched (page) | |
| 99 | Nodes heading, "n Ready of m" | met; the head sentence is the page's | browser |
| 100 | Node row | met as V3: pending and no-reading nodes are one line; reasons only for nodes not in Needs you | tests; browser |
| 101, 102 | Node facts, "not reported" | met, unchanged | browser |
| 103 | Ready here (scoped) | met, unchanged | browser (scoped shot) |
| 104 | Memory bar | met: fills with free for a new model | test (widths 37.5 %, 47.92 %); browser |
| 105 | Scoped node history in the Nodes card | met, unchanged (page's ChildContent) | browser |
| 130 | Drawer | met: Activity opens from the card and from "more", Esc closes | walk script; keys.py |
| 133 | Node rows | met | browser |
| 134 | Agent update link | not checked: no outdated agent in the demo states used | |
| 135 | Empty Leaderboard card | page's card; title still "Leaderboard" | |
| 136 | Bars and figures | met | browser |

Findings: SH-03, SH-04, SH-05 met (one count, pending node in Needs you, Activity with cause and button). FL-01 met
for these cards: check.py reports no clipped text at 1366 and 1920 in the calm, busy and full states, and no sideways
scroll at 400. FL-02 met ("since start" kept). FL-04 met as revised. FL-20 changed by V3: Needs you stays the fleet's
under a scope and marks the node's items. FL-22 met (node row "1 failed" link kept). XC-02 met (a failed model's cause
in Needs you and Activity). XC-05 met: no exception text reaches the cards (PlainReason, FailureText; tests). XC-07
met for what needs the operator and why.

Common changes: 8 (count words) met; 10, 11, 12, 13, 14 met; 15, 16, 17, 18 met; 19 rows met; 23, 24 met (24 as
read above); 29 rows met (dot only when charted); 30 Models met; 31 met.

## 5. What the lead must do

1. Pass `Charted` from the Load chart's series, so the dots follow the chart and not the default rule.
2. Fill `NodeTable.Note` with the node sentence from `VerdictWords`.
3. Rename the page's placeholder cards ("Leaderboard" in the no-history, loading and scoped-pending cards, and
   `LeaderboardNote`), the tour text in `tour.js` ("press Readout on a leaderboard row") and the tip callout.
4. Check that the shell's "paused" count uses the same rule as the Models row (`PausedModelIds`).
5. Delete the dead `.c-ov-lb .c-ov-nm`, `.c-ov-where` and `.c-ov-rank` rules in `Dashboard.razor.css`.
6. Decide whether a stale node with last-known figures should also be one line (change 24 read strictly); the three
   NodeSelectorTests that prove its figures would then need a live node.
7. The calm Needs you card is one line but the page's column stretches it to the height of the Models card (change 28
   is the page's).

Screenshots, 1366 px dark unless named: `lists-busy-1366.png`, `lists-busy-400.png`, `lists-busy-1920-light.png`,
`lists-scoped-1366.png`, `lists-stopped-open-1366.png`, `lists-start-dialog-1366.png` (fit check, closed with Esc),
`lists-refresh-dialog-1366.png` (on the model page, cancelled), `lists-activity-1366.png`, `lists-calm-1366.png`,
`lists-calm-400-light.png`, `lists-full-1366.png` (the lead's full demo state).
