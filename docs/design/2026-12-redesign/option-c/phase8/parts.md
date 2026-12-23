# Phase 8, package parts (wave 1): one look, the old frame and the old branches gone

Branch `redesign/c-phase8-parts`, cut from `redesign/c-phase8` at e563616. Item 5 of `BUILD-PHASE8.md`.

## 1. State

Done for the files this package owns. The frame (`Layout/MainLayout.razor`) writes only option C's frame, and every
two-way part in `Components/Ui`, `Components/Layout` and `Components/Pages` draws only option C, except the
runtime package's files, which wave 2 does (section 5). Nothing changed for the user: the base and the branch images
show the same elements with the same computed styles on every route of `routes.json`, in the calm fleet and in
`attention`, on the sign-in page with admin login on, on Error and Not found, under the takeover banner, and in the 38
dialogs compared (section 3, "Proof").

Commits: daeb33d (the deletions and the test rewrites), fb05874 (old scoped styles, the rest of the tests),
3cac871 (a fix found by the image comparison, below), 11982c9 (the test that catches it), and the notes commit.

Checks on the branch image (`mirbadllm-demo:p8-parts`, my container `mirbadllm-p8-parts` on 8093, calm fleet):

- `contrast.py --no-others`: 10,168 text nodes on 86 routes in two themes, 0 under the floor.
- `keys.py`: 186 of 186 checks passed.
- `shellwidth.py`: the top bar fits at every width.
- `check.py --no-others`: 0 problems on 86 rebuilt routes.
- Build: 0 warnings, 0 errors. Whole test project on fb05874: 7,117 tests, 7,102 passed, 15 skipped, 0 failed
  (base e563616: 7,138, 7,123 passed, 15 skipped). The 21 fewer tests are listed in section 3, "Tests". The final run
  is in section 5.

Screenshots at 1366 dark in this folder: `parts-overview-1366.png`, `parts-nodes-1366.png`, `parts-node-1366.png`,
`parts-node-drain-dialog-1366.png`, `parts-empty-state-1366.png`, `parts-not-found-1366.png`. They look as before;
they show no token or password.

## 2. What another package may rely on

- `UiKit` is still in the product: only the runtime package's files read it (`ModelEditor/FieldHelp`, `GgufPicker`,
  `GpuPicker`, `LlamaCppSection`, `MlxSection`, `MoveModelDialog`, `PlacementSection`, `RecipeTargetReport`,
  `RuntimePicker`, `UnplaceModelDialog`, and `Ui/ModelHeader.razor`). `CPage`, `CScope` and `ModelHeader` still
  cascade `UiKit.C`, and `InstallModel.razor` still passes `Kit="UiKit.C"` to `RecipeTargetReport`. Once wave 2 has
  removed those readers, `UiKit.cs`, the two `CascadingValue`s and that attribute can go.
- No part outside those files has a `Kit` parameter any more. A part rendered with no scope (a test, a layout island)
  draws option C.
- `ConfirmDialog.DangerFill` stays, with no effect, because `ModelEditor.razor` passes it twice. Wave 2 deletes the
  parameter with those two uses.
- `NodeSelector` is now a static class (`Ui/NodeSelector.cs`): `DefaultQueryKey`, `Option`, `From`, `FromQuery`,
  `Resolve`, `StateSuffix`. Dashboard, Monitoring and NodeServices use it as before.
- `MemoryHeadroom` is now an internal static class (`Ui/MemoryHeadroom.cs`): `Tolerance`, `Disagreement(BarMath)` and
  `BarMath`, which Node detail's headroom bar uses.
- `PageHeader` has no `BackHref`/`BackLabel`, `EmptyState` no `HeadingLevel`/`Inline`, `StatTile` no
  `Trend`/`TrendWindow`/`ShowTrend`/`TrendEmptyText`, `Pager` no `Visible` and no `Pager.Window`, `LineChart` no
  `Height`. Only the old branches read them; every caller that passed one was changed (multi-line grep; Razor reports an
  unknown parameter only at run time).
- `wwwroot/js/shell.js` no longer has the tab fades (`.tabs-list`) or the count-up (`[data-count-up] .tile-number`).

## 3. Decisions, and what was deleted with its proof

### How a branch was proved never taken

A part drew the old look only when no `UiKit.C` reached it. That value is cascaded by `CPage` and `CScope`, and a
cascading value does not cross a render-mode boundary, so I checked three places:

1. Every routable page has `@rendermode InteractiveServer` and its markup inside `<CPage>…</CPage>` (script over
   every page: the only markup outside is `<PageTitle>` and the `@if` around `CPage` in `KitSample` and `ModelEditor`).
   Every part used outside the `CPage` range of a page is inside a `RenderFragment` of `@code`, and each such fragment
   is invoked from inside `CPage`. No `SectionContent` or `DynamicComponent` is used.
2. Sign-in (`Login.razor`, `EmptyLayout`), Error and Not found have a `CPage` root.
3. What `App.razor` and the layout render outside a page (SubNav, the banners, TopBarLive, ActivityPanel,
   FindPalette, ShortcutsDialog, the toasts): only `MaintenanceBanner` and `TakeoverBanner` render a two-way part
   (`ConfirmDialog`), and both wrapped it in `<CascadingValue Value="UiKit.C">`. The other islands write `c-ui`
   themselves and use no two-way part.

The frame's old branch was taken when `NavMap.Find(...).Rebuilt` was false. Every routable page carries
`[RebuiltPage]` except `Monitoring.razor`, which only redirects to the Overview in `OnInitialized` and draws nothing.

### Proof that nothing changed (images of e563616 and of this branch, both on 8093, one at a time)

- `oldpages.py` over the 86 routes of `routes.json`, calm fleet: 84 pages with the same elements and the same
  computed styles. Home and `/monitoring` differ only in the colour of the model dots (the models are ordered by live
  traffic) and the activity bars' fill (live figures); same element count, no class change.
- The same in `DEMO_STATES=attention`: the same result, the same two pages, for the same reason.
- `DEMO_STATES=password`: `/login`, `/Error`, `/not-found` and `/` (which shows sign-in): identical, 0.00 % of
  pixels.
- `DEMO_STATES=takeover`: `/`, `/nodes`, `/models`, `/jobs` with the takeover banner: same elements and styles
  (home's dots as above).
- 41 dialogs and drawers, `attention`: on 14 routes every visible `aria-haspopup="dialog"` control in `main` opened
  (Drain, Rotate certificate, Approve, Reject, Stop, Start, Restart, Move, Unplace, Retry, Re-run, Run benchmark, Add
  key, Add token, Download, Archive, Turn on automatic updates, the Overview's model drawer, Needs you) and recorded
  as `oldpages.py` records a page. 41 on each side; 38 pairs compared, same elements and styles in each. Three
  Overview drawers opened a different model on each side (the rows follow live traffic) and were not paired.

This comparison found one fault, fixed in 3cac871: `AgentUpdatesCallout` had `@if (C) { … } else if (…) { … }`, and
unwrapping it left the `else if` block as text and markup, so Nodes showed the old "Auto-update agents" list under
option C's line. A script found no other `else` left after markup in any file I changed, and the comparison of every
route came out clean after the fix. `Callout_ListsTheOutdatedAgentsOnArrival_WithOrWithoutAScope` now fails if a
second list is drawn.

### Deleted files (all `git rm`)

Proof for each: no `<Name` in any `.razor` file after the old branches were gone, no `typeof(Name)` or `Name.` use in
`.cs`/`.razor` (grep), the build, and the browser pass above.

| File | Only user before |
|---|---|
| `Ui/NodeSelector.razor` and `.css` | none in markup; its code moved to `NodeSelector.cs` |
| `Ui/BrandLogo.razor` | none (the top bar draws its own brand) |
| `Ui/NodeCard.razor` and `.css`, `Ui/NodeGroup.razor` and `.css` | none in markup |
| `Ui/RingGauge.razor` and `.css`, `Ui/LoadPips.razor` and `.css` | NodeCard, NodeGroup |
| `Ui/MemoryHeadroom.razor` and `.css` | NodeGroup; the math moved to `MemoryHeadroom.cs` |
| `Ui/Legend.razor`, `Ui/LegendItem.cs` | MemoryHeadroom |
| `Ui/BarList.razor`, `Ui/BarItem.cs`, `Ui/ColumnHelp.razor` | the old branch of BenchmarkResultView |
| `Ui/Sparkline.razor` | the old branch of StatTile |
| `Ui/TagList.razor` | none in markup |
| `Ui/Drawer.razor.css`, `Ui/NodeActionDialogs.razor.css`, `Ui/NodeRowMenu.razor.css` | every rule targeted the old markup (`.side-panel*`, `.ss-dialog*` under `.node-actions`, `button.row-menu-item`, `.node-actions-main/-danger`, `.node-actions .btn`) |
| `tests/…/Web/Fixtures/memory-headroom-unified.html` | the two MemoryHeadroom markup tests |

### Old branches deleted (the `@if (C) … else …` or `C ? … : …`, the `Kit` parameter and `bool C`)

`Ui/`: AgentUpdatePanel, AgentUpdatesCallout, BenchmarkCompare, BenchmarkResultView, ConfirmDialog, Drawer,
EmptyState, JobProgressPanel, JoinCommandView, NodeActionDialogs, NodeRowMenu, PageHeader, Pager, PendingNodeFacts,
ReleaseSummary, RowMenu, StartJobDialog, StatTile, StateBadge, Tabs, TokenPicker. `Widgets/LineChart.razor` (its one
user is the Overview). `Layout/MainLayout.razor` (the `<div class="main c-oldframe"><div class="page">` frame and the
`c-notices` without `--c`). The `<CascadingValue Value="UiKit.C">` wrappers in `Ui/ModelLifecycle`,
`Ui/ApplyChangesDialog`, `Layout/MaintenanceBanner`, `Layout/TakeoverBanner` and `Pages/ProfilePasswordChange` (no
excluded reader sits below them). Callers' attributes removed: `HeadingLevel`/`Inline` on EmptyState in ApiKeys,
BenchmarkLibrary, McpSetup, NodeDetail (8), Releases, Restore, SavedRuns, Tokens and ReviewOutput; `DangerFill` in
Scenarios (2). Scoped rules of the old markup removed from `AgentUpdatePanel.razor.css` (`.agent-update-section`,
`.section-head`, `.section-note`, `.agent-update-controls`, `.agent-update-stages*`, `.agent-update-step`,
`.agent-update-operation*`, `.agent-update .agent-update-commands`) and `JoinCommandView.razor.css` (`.segmented`,
`.join-block`, `.join-code`, `.join-token-row`): grep found none of these classes in any markup.

Small changes that come with it, none visible: NodeActionDialogs' confirm label always names the object and Reject's
cancel reads "Keep the request" (both were already so in option C); StartJobDialog lost `ConfirmAsync` and
`ScopedNodeAsync`, which only the old branch called.

### Tests

Every test of the old markup now checks the same promise in option C's markup (the list is in `git diff e563616 --
tests`). Tests removed with no one-to-one replacement, 21 fewer in all, each of a deleted component or method:

- `PagerTests.Window_KeepsFirstLastAndNeighbours_WithGaps` (theory): `Pager.Window` is gone; option C has no page
  numbers. `Hidden_WhenEverythingFitsOnOnePage` became `OnOnePage_StillStatesTheRange_AndOffersNoMove`.
- `UiComponentTests`: the RingGauge (2), LoadPips and NodeCard tests (components deleted; their rows are 133 and 136
  below), the Sparkline test, and four StatTile trend tests folded into
  `StatTile_WithValue_ShowsUnitAndDetail_AndNoTrendSlot`.
- `DashboardGroupingTests`: the two MemoryHeadroom markup tests became
  `MemoryBar_SplitsModelsOtherAndReserve_AndSaysWhenTheReadingsDisagree`, on the math Node detail uses.
- `NodeSelectorTests`: the three tests of the deleted selector markup became
  `Services_FiveNodes_OneLabelledSelect_NamesTheState_AndKeepsTheOtherParametersInTheUrl` (the one selector option C
  has); one node and no selector was already `Services_OneNode_HasNoSelector_AndUsesTheRegisteredManager`.

## 4. Coverage

Rows of `phase1/coverage.md` (`_src/cov/10-shell-overview.tsv`) for the frame and for the parts this package changed.
"Same" means the comparison in section 3 found the page or dialog unchanged, so the row's earlier check still holds.

| # | Row | State | How checked now |
|---|---|---|---|
| 1–15, 29–43, 59, 119 | the top bar, the second bar, its readouts and chips, banners' order, the tip slot, profile icon | met | Same on all 86 routes, calm and `attention`; `shellwidth.py` passed; `keys.py` 186/186. Test `TakeoverBannerTests.TheLayoutHostsTheBannerOnEveryPageAndItWrapsAtPhoneWidth` now reads the banner above `<main>` and `@Body` (no `.page` div). |
| 44–58 | recovery, takeover and maintenance banners, their dialogs | met | Takeover seen and same in `takeover`; MaintenanceBanner and TakeoverBanner lost only their cascade wrapper. Their tests pass. |
| 110–127 | sign-in, profile, Error, Not found | met | Same with admin login on (`password`), and Error and Not found in calm and `attention`. |
| 128 | PageHeader: optional back link, focusable H1, subtitle and actions | met | Same. The back link parameters are gone: option C never drew them and no caller passed one. |
| 129 | ConfirmDialog | met | 38 dialogs same. `CPartsTests.ConfirmDialog_WithoutAScope_ShowsARefusalInOptionCsDialog`. |
| 130 | Drawer | met | The Overview's model drawer same. `CPartsTests.Drawer_WithoutAScope_IsOptionCsDrawerOverAScrim`. |
| 131 | RowMenu | met | `keys.py` "kept: the row menus' keyboard" passed; Nodes and Models same. |
| 132 | NodeFilter | met | Not touched (it has no old branch). |
| 133 | NodeCard and NodeGroup | met | Deleted: nothing drew them (the Overview's node rows replaced them in phase 1). |
| 134 | AgentUpdatePanel | met | Same on Node detail; tests rewritten to option C (`AgentUpdatePanelTests`, `ReleaseNotesUiTests`). |
| 135 | EmptyState | met | Same (`parts-empty-state-1366.png`); `CPartsTests.WithoutAScope_ASharedPartDrawsOptionC`. |
| 136 | RingGauge and LoadPips | met | Deleted: only NodeCard and NodeGroup used them. |
| 137 | Legend and BarList | met | Deleted: their users were MemoryHeadroom's markup and BenchmarkResultView's old branch. The Overview's legend is LineChart's own. |
| 138 | LineChart | met | Same on the Overview; `OverviewWidgetsTests.LineChart_OutsideAScope_DrawsTheSamePlot`, `MonitoringHostChartsTests`, `LineChartTests` on option C's markup. |

Phase 0's parts (BUILD-PHASE0 section 2): PageHeader, Pager, Tabs, RowMenu, Drawer, StatTile, StateBadge,
EmptyState and ConfirmDialog now draw only option C; `CPartsTests.WithoutAScope_ASharedPartDrawsOptionC` renders five
of them with no scope and finds option C's markup.

## 5. For the lead

- **check.py** `--no-others` on the image of 3cac871, calm fleet: 0 problems on 86 rebuilt routes (every route at
  400, 1366 and 1920 in both themes, its tabs and switches pressed and its dialogs opened).
- **Final test run** on 4b95af3: build 0 warnings, 0 errors; 7,117 tests, 7,102 passed, 15 skipped, 0 failed
  (13 min). My container is stopped; the images `mirbadllm-demo:p8-parts` and `mirbadllm-demo:p8-parts-base` are
  left for you to delete.
- **Wave 2 (css or runtime)**: remove the old branches of the runtime files listed in section 2, then `UiKit.cs`, the
  cascade in `CPage`, `CScope` and `ModelHeader`, `Kit="UiKit.C"` in `InstallModel.razor:219`, and
  `ConfirmDialog.DangerFill` with its two uses in `ModelEditor.razor`.
- **Dead rules in `c.css`** (not mine to edit): `.c-oldframe` (about lines 608 and 611) and
  `.c-notices:not(.c-notices--c)` (about line 668); no markup writes them now. `App.razor`'s body style
  `--ss-statusbar-h` was for the old frame.
- `NavPlace.Rebuilt` and `RebuiltPageAttribute` (NavMap is yours) are no longer read by the product; tests still use
  them.
- **app.css classes only the deleted markup wrote** (no remaining `.razor`, `.cs` or `.js` file writes them; I did
  not edit app.css): bar-fill, bar-fill--secondary, bar-label, bar-list, bar-row, bar-track, bar-value, bench-facts,
  brand-lockup, brand-mark, brand-word, btn-danger-fill, callout-title, chart-area, chart-area-edge, chart-bounds,
  chart-empty, chart-head, chart-help, chart-hover, chart-line, chart-line--1, chart-line--2, chart-line--dotted,
  chart-note, chart-plot, chart-title, chip--busy, chip--inline, code-block, compare-head, confirm-field, delta,
  empty--inline, empty-actions, headroom, headroom-bar, headroom-head, headroom-seg, headroom-seg--models,
  headroom-seg--other, headroom-seg--reserve, headroom-title, headroom-total, help-popover-text, icon-btn,
  info-btn--th, is-current, job-candidate-why, job-progress-head, job-times, kv--wide, legend-item, legend-value,
  loading-line, page-header-actions, page-header-back, page-header-subtitle, page-header-text, pager-bar, pager-btn,
  pager-gap, pager-num, pager-pages, pager-range, pager-size, panel--scroll-x, panel-body, qa-details, qa-list,
  qa-question, quiet-note, release-dot, release-group-title, release-lines, release-pr, row-menu, row-menu-list,
  row-menu-trigger, section-head, section-note, section-tight, sparkline, sparkline-empty, sparkline-line,
  state-elapsed, svc-error, swatch, swatch--block, swatch--dashed, swatch--dotted, swatch--outline, table-legend,
  tabs--line, tabs--segmented, tabs-bar, tabs-list, tabs-panel, tabs-tab, tabs-tab-count, tabs-tab-label, tag-chip,
  tag-chip--more, tag-list, th-help, tile-detail, tile-foot, tile-label, tile-number, tile-number--empty, tile-unit,
  tile-value, token-picker-manage.
  Bootstrap classes only the deleted markup wrote: form-select-sm, table-sm.
  The script leaves out a class that is also an ordinary word in some string. A class-attribute grep adds these,
  which the deleted markup wrote, app.css defines and no remaining markup writes: main, page, empty, tile, pager,
  tabs, state, chart, page-header, job-progress, bench-result. Still written by markup outside the runtime files, in markup that has no
  branch: `num` (AgentUpdatePanel, AgentUpdatesCallout, JoinCommandView, ModelLifecycle, NodeActionDialogs,
  PendingNodeFacts), `muted` (ModelLifecycle), `visually-hidden` (ApiKeys, Tokens), `skip-link` and `dismiss`
  (MainLayout), `live-stamp*` (LiveStamp), `theme-icon-*` (TopBar).
- Not checked: the light theme in the image comparison (it ran dark only; `check.py` and `contrast.py` cover light on
  the branch); dialogs behind a row menu (Nodes' "⋯" items) were not opened by my dialog script, only the same
  dialogs from Node detail's inline buttons; states other than calm, `attention`, `password` and `takeover`.
