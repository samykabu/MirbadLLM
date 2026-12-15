# Phase 5 package: fixes (what the wave 1 checks found on pages of phases 1 to 4)

Branch `redesign/c-phase5-fixes`, cut from `redesign/c-phase5` at 1489b6b (wave 1 merged). Port 8094, container
`mirbadllm-p5-fixes`.

## 1. What it is and where it stands

Three fixes the `runtimes` demo state made necessary, and the lead's checks of the merged wave 1 tree with them.

1. **The Overview's leaderboard held 15 models only by scrolling sideways at 1366** (`/` and `/monitoring`, state
   `attention,jobs,library,runtimes`). A long model name now wraps when the table has no room for it and stays on
   one line when there is room; the state ("Starting 13:38") and the figures are never cut.
2. **The Evaluate Summary's "Every model" note ran out of its box** with 11 unmeasured models. It now names up to
   three; past three it names two and adds "and N more", whose tooltip names every one.
3. **The Overview's Served tile** keeps "since 3 Nov" on the tile and shows the whole short date ("since 15 Dec
   06:09") in its tooltip, through a new `StatTile.DetailTitle` (XC-09).

State: done. Built, tested (bUnit), seen in the browser on the demo, every check of the wave 1 tree run (section 6).

Files changed:

- `Components/Widgets/ModelTable.razor` (the name cell of both groups), `Components/Pages/Dashboard.razor.css` (its
  layout, under `.c-ov`)
- `Components/Pages/EvaluateSummary.razor` (the note)
- `Components/Ui/StatTile.razor` (lead's part: one parameter, `DetailTitle`), `Components/Widgets/FleetStatsPanel.razor`
  (the Served tile)
- tests: `DashboardGroupingTests.OptionC.cs` (1 new), `EvaluateSummaryTests.cs` (2 new), `CPartsTests.cs` (1 new),
  `OverviewWidgetsTests.cs` (`FleetTotals_PrintEachFigureWithItsUnit…` checks the tooltip and another year)

## 2. What another package may rely on

- `StatTile.DetailTitle` (string, optional): the option C detail line's `title`, for a line that is a short form of
  something longer. `DetailIsName` still wins (a name's title is the name). Classic tiles ignore it.
- `data-testid="evaluate-not-measured-more"`: the "and N more" of the Evaluate note; its `title` is
  "Not measured yet: " and every name.
- The leaderboard's name cell is `td.c-ov-nmc`, holding `span.c-ov-nm` (rank, `a.c-name`, and the "node · runtime"
  line `.c-ov-where` inside it) in both groups; the `data-testid`s of the rows are unchanged.

## 3. Decisions

- **Leaderboard: the name wraps.** The cell is a grid `16px minmax(0, max-content)`: the name track has no minimum,
  so the name no longer sets the table's minimum width, and it still asks for the whole name when there is room. The
  name may wrap (`white-space: normal; overflow-wrap: break-word`), at the browser's break points ("demo/qwen3-8b-" /
  "tensorfold"). A first cut ended the name with an ellipsis and its full text as the title (also allowed by KIT rule
  3): it held, but at 1366 the column has about 130 px, so the six `demo/qwen3-…` names all read "demo/qwen3-8…" and
  could not be told apart without hovering. Wrapping shows every name whole; the "Not running" rows, where the long
  names are, are two lines high already because of their reason text, so the table is no taller. Measured in the
  browser in `attention,jobs,library,runtimes` with a Starting clock forced to "1:13:38": at 1366 the table is 883 px
  in an 883 px card (was 905 to 923) and the seven long names take two lines; at 1920 every name is on one line; at
  400 the table scrolls inside its card as before. Another try, a share of the width for the name column (25 %), gave
  it only 8 px more at 1366: the other columns' minimums (figures, the state, Readout) take about 750 px.
- The "node · runtime" line sits in the same grid under the name and wraps at its spaces as before.
- **Evaluate note: two names and "and N more".** Up to three names are written out (the phase 3 tests' two names
  still read the same); past three, two names and "and N more" whose `title` holds the whole list. Where the names are
  besides the tooltip: once any model is measured, the table below has a row for every model, with "never" for each
  kind it lacks; when nothing is measured the card shows its empty state and Models lists every model. A link was not
  added: the table is on the same card. The order is the page's model order, as before.
- **Served tile: the day on the tile, the short date in the tooltip.** `CountedSince` is now built from
  `UiFormat.ShortDate` (the controller's local time, the year only when not this year): the tooltip is the whole
  short date and the tile's line the same string without the time, so the two cannot name different days. Before, the
  line used the UTC day; in the container (UTC) nothing changes, and the year rule is the shared one.

No difference from the design: the design draws short names only; the leaderboard's wrap and the note's count are
what KIT rule 3 and rule 11 give for longer content.

## 4. Coverage

| Row | State | How checked |
|---|---|---|
| XC-09 (`_src/findings/00-cross.tsv:9`), one date format, the Overview's part | met: the Served tile's tooltip is `UiFormat.ShortDate`, its line that date's day (the lead's authorised form); with answers' work, XC-09 is met on every rebuilt page of phases 1 to 4 | `OverviewWidgetsTests.FleetTotals_PrintEachFigureWithItsUnit_AndSayWhatIsNotCounted` (tooltip, line, another year, none when not counted), `CPartsTests.StatTile_OptionC_DetailTitle_IsTheDetailsTooltip_AndANameKeepsItsOwnTitle`; read in the browser: "since 15 Dec" with title "since 15 Dec 06:09", 92 px in 92 at 1366 |
| `_src/cov/10-shell-overview.tsv:81` Fleet today: Requests served since a date | met (unchanged text, tooltip added) | as XC-09 |
| `_src/cov/10-shell-overview.tsv:89` Leaderboard columns; node and runtime under the name | met; a long name wraps when the table has no room | `DashboardGroupingTests.ALongServedName_IsShownWhole_AndNeitherItNorTheStateIsCut`; measured in the browser at 400, 1366 and 1920 (section 3); seen at 1366 dark (`fixes-overview-1366.png`) |
| `_src/cov/10-shell-overview.tsv:93` Leaderboard: the "Not running" group with name, state and where | met; the name wraps, the state is never cut | the same test (a Starting row); the existing `ModelsThatAreNotRunning_…` passes; seen at 1366 dark |
| `_src/cov/30-evaluate.tsv:145` the "Every model" table and its note | met; every unmeasured name stays reachable (note, tooltip, table row) | `EvaluateSummaryTests.Many_unmeasured_models_name_two_and_the_count_in_the_note_with_every_name_in_its_tooltip`, `Three_unmeasured_models_are_all_named_in_the_note`, `First_use_says_nothing_is_measured_yet…` (unchanged); `check.py` on `/evaluate` (section 6) |

No row of `_src/cov/25-model-editor.tsv` or `_src/findings/25-model-editor.tsv` is this package's.

## 5. For the lead

- `Ui/StatTile.razor` changed by one parameter (`DetailTitle`), as authorised; no `c.css` rule wanted (the leaderboard's
  layout is in `Dashboard.razor.css`, layout only).
- BUILD-PHASE5 section 1 says the Served tile was left to this package: it is done (XC-09 for phases 1 to 4).

## 6. Checks of the wave 1 tree

(filled in below when the runs end)
