# Phase 4 package "library": the Results library

Branch `redesign/c-phase4-library`, worktree `work/c-p4-library`, cut from `redesign/c-phase4` at 836ee9f. Preview port
8092 (container `mirbadllm-p4-library`, stopped at the end).

## 1. What the package is and where it stands

`Pages/BenchmarkLibrary.razor` (`/benchmarks`, "Model benchmarks" before) rebuilt as the design's `benchmark-library`
screen (changes.md 5.1 to 5.8), with the owner's filter by model (`benchmarks?model=<id>`).

State: done. Built, tested, seen in a browser; `check.py` and `contrast.py` print no problem on my routes in `library`,
`attention,jobs,library` and `library,unpaired`; `keys.py` 186 of 186 in `library` and in `attention,jobs,library`.
Whole unit test project: 6,587 tests, 0 failed, 13 skipped (section 6).

Files: `Pages/BenchmarkLibrary.razor` (rewritten), `Pages/BenchmarkLibrary.razor.css` (new, layout only),
`Ui/ObjectLinks.cs` (one address, see 2), `tests/.../Web/BenchmarkLibraryPageTests.cs` (new), `ObjectLinksTests.cs` and
`ModelJobServiceTests.cs` (the old library test on the new markup), `tools/ui-check/check.py` (one line, see 5).

## 2. What another package may rely on

- **`ObjectLinks.ResultsLibrary(string? modelId = null)`**: `benchmarks`, or `benchmarks?model=<escaped id>`. Tested in
  `ObjectLinksTests` (value and escaping). The jobs package (wave 3) points the Summary's and the model pages' "Scenario
  results" links at it; I changed no other page's link.
- **The page reads `?model=`** (`[SupplyParameterFromQuery(Name = "model")]`) and shows only that model's runs: the
  families, counts, stamp and filters all count that model. Its own control (the Model select of the Runs card) sets it
  with `NavigateTo(..., replace: true)`. A model with no runs (or no such model) shows "No saved runs of <id>" with
  Run a suite, Benchmark/Tune <id> when it is registered, and "Show every model".
- **Row links**: a benchmark or tuning row is `ObjectLinks.Run(model, runId)` (Saved runs selects the run); a scenario
  row is `ObjectLinks.Job(jobKey) + "&scenario=<execution N>#trials"` (the job's Trials tab, scenario picked; a run
  without a saved job goes to `jobs?job=standalone`, as before).
- `data-testid`s (the old page had none): `library` (page), `library-stamp`, `library-run-suite`, `library-loading`,
  `library-empty`, `library-error`, `library-reload`, `library-families`, `library-family-all`,
  `library-family-<family name>`, `library-winners`, `library-winner-<family>` (the select, only with two or more
  winners), `library-winner-sentence`, `library-runs`, `library-find`, `library-model`, `library-publication`
  (+ `library-publication-any|published|notpublishedhere|withdrawn`), `library-publication-why`, `library-check-again`,
  `library-hardware` (+ `library-hardware-all`, `library-hardware-<GPU set or Unrecorded>`), `library-kind`
  (+ `-all|benchmark|tuning|scenario`), `library-table`, rows `library-row` with `library-row-link` and
  `library-row-publication`, `library-no-match`, `library-clear-find`, `library-clear-all`, `library-model-empty`,
  `library-all-models`, `library-pager`.

## 3. Decisions, and where the build differs from the design

1. **One table, families beside it** (5.2, XC-07): Families card (span 3) with "All families" and one option card per
   family (count, "latest <date>", "context(s) … tokens", "no family set" when the model has no Almanac family), newest
   first; Runs card (span 9) with every run of every kind, newest first, 10 rows a page (Pager 10 / 25 / 50). The
   design's "Fit the window" choice and its five extra rows at 1920 × 1080 are not built: the product's Pager has fixed
   sizes, and "fit" would need the window's height on the server.
2. **Filters**: Find (matches family, model id, title, served name, runtime and hardware, as before), Model (owner
   decision), Publication, Hardware, Kind. Hardware and Kind count within the model and family picked; hardware lists
   GPU sets by count and "Unrecorded" last (was "Hardware unrecorded", missed 15). Only the model is in the address;
   the other choices reset when the model changes. The design's two tool rows are one `c-tools` with a line break;
   on a phone each group takes its own line.
3. **Publication** (5.4, 5.5, BT-06, BT-07, missed 12), all words from `PublicationWords`:
   - Read on arrival as before, and no more: no credential, no call (every row reads the dash, the filter's reason says
     "Off: no publisher credential." with "Pair in Publishing"); with a credential, one `FindPublicationAsync` per
     publication source of a row until one is found (a benchmark or tuning run has one source; a scenario run one per
     trial, as before). The checks stop when the page is left (before, they ran on).
   - Found: Published. Not found: Withdrawn when the local ledger recorded a withdrawal of one of its sources, else Not
     published here. The call failed: Not checked. While a row waits: Checking. Under Published and Withdrawn the
     ledger's date ("12 Dec 10:15") when the ledger holds one. The page writes nothing to the ledger (Saved runs' and
     Publishing's status checks do that).
   - The filter has fixed options (Any publication, Published, Not published here, Withdrawn) and is off, with the
     reason tied by `aria-describedby`, until every row it filters is settled: "Off until every run is checked: n of N",
     "Off: no publisher credential. Pair in Publishing", "Off: Model Almanac did not answer for n runs." with
     **Check again**, which asks again for the Not checked rows only. With `?model=` it waits only for that model's
     rows, so `benchmarks?model=fake-coder` has the filter on in the demo while `fake-retired` stays Not checked.
   - The row's word is the `StateBadge` of `PublicationWords` (Saved runs does the same); the design draws "Not
     published here" as plain muted text and Published as a tag. The dash is plain text.
   - The design's "1 of 6 trials" under a published scenario run is not drawn: the page stops at the first published
     trial (as before), and counting them would mean a call per trial.
4. **Headline** (5.6), only where the record holds it: a benchmark's 1-client tok/s ("1 client", or "1 client ·
   input" for embeddings), a completed tuning run's gain against the baseline, a scenario run's median decode tok/s
   **at its smallest window** ("median at 4K", ", 1 trial" when one): the job page never mixes windows in a median,
   so neither does the library. A failed run, a tuning run without a winner or a gain, and a scenario run without a
   timed trial read "—", as the footer says.
5. **Run column**: "Benchmark · <workload>" (Classic suite, a preset's name, or "fixed suite") with "<date> ·
   <speculative setting>" ("no speculation", "MTP × 2"); "Tuning · <goal>" with "<date> · n tried"; a scenario's title
   with "Scenario · <date> · 4K, 8K × 3". Not drawn, the product has no source: a tuning run's search name ("Quick")
   and "not applied", "after the run ends" under a running scenario's publication, "read 2 s ago" in the stamp.
6. **Result column**: the state word with icon (Completed, Failed, Cancelled, Running, Queued, Partial, Interrupted,
   Skipped) and one line: noise and answers of a benchmark or its failure cause in plain words, "<label> best",
   "baseline stayed best" or "no winner" for tuning, "n of N trials" for a scenario run. A failed row has the failed
   tint.
7. **Deployment column**: the served name links to the model's Overview; a model no longer registered is plain text
   with "removed model" under it (the demo's `fake-retired`).
8. **Tuning winners** (5.7, missed 14): under the family list, for the family and hardware picked. The newest winner of
   each family is shown at once with "<label> won the <goal> run on <hardware> at <context> tokens. Open the tuning
   run" (the link is the run's Saved runs address); with two or more winners a select (date first) picks another.
   The goal is its name ("Interactive chat"; the old page printed the enum, "InteractiveChat"). With none: "No tuning
   run of these families has a measured winner yet."
9. **States** (5.8, missed 13): loading (skeleton, "Reading saved runs…"), empty ("No saved runs yet": Run a suite,
   Benchmark and Tune the first registered model, or Add a model when none is), no match (names the filters in force,
   "The filters hide n runs", a button per filter and "Clear every filter"), not read (new: the page catches a data
   folder it cannot read and says so, with Read again and Services; the design's "did not answer within 5 s" is not
   used, the product has no such timeout), and a model without runs (2). Run a suite in the page head is the one
   primary button; the empty state's buttons are plain.
10. **Shared helpers not shared**: the benchmark result line and headline repeat Saved runs' private helpers (about 20
    lines), because they take Saved runs' own row type. A later phase can move both into one place.

## 4. Coverage

How checked: **L** = `BenchmarkLibraryPageTests`, **H** = `ModelJobServiceTests.BenchmarkLibraryFiltersTheSameFamilyByMeasuredHardware`,
**O** = `ObjectLinksTests`. "Seen" = seen on my container (8092) at 1366 dark unless named, in `library` unless named.

`_src/cov/40-library.tsv`, the "Model benchmarks:" rows:

| Row | Subject | State | How checked |
|---|---|---|---|
| 1 | title "Model benchmarks", subtitle | met: "Results library" (page title and tab title), the subtitle is the Runs card's note | seen |
| 2 | header actions Evidence Board, Review outputs, Run a job | met: Run a suite, the one primary; Evidence Board and Reviews are the sub-menu entries | L `EveryRun…` (one primary); seen |
| 3 | search families and runs | met: Find box first in the Runs card, same fields | L `NoMatch…`; seen (typed "snake") |
| 4 | Publication select | met: segmented control with fixed options and counts, off with its reason until settled | L `WhileStatuses…`, `WithACredential…`, `WithAModelInTheAddress…`; seen off (Not checked, dash) and on (`?model=fake-coder`) |
| 5 | one panel per family | met: Families card, one option card per family that filters; footer states the rule; "no family set" | L `EveryRun…`, H; seen |
| 6 | hardware buttons per family | met: one segmented control over the table with counts and Unrecorded | L `EveryRun…`, H; seen (pressed by `check.py`) |
| 7 | "{n} saved · Latest … · {publication}" | met: count and "latest <date>" on the family card; the latest run with its publication is the family's first row | seen |
| 8 | "Configured contexts · {list} tokens" | met: "context(s) … tokens" on the family card | L `EveryRun…` (no family set line); seen |
| 9 | "Measured tuning run" select | met: under Tuning winners, newest preselected, date first | L `TheNewestTuningWinner…` (the demo's tuning runs have no winner: test only) |
| 10 | winner sentence + "See measured profiles" | met: same sentence for every family with a winner, "Open the tuning run" opens it in Saved runs | L `TheNewestTuningWinner…` (test only, as 9); the empty line seen |
| 11 | "Explore deployments and runs" expander and table | met: one open table of every family, paged, columns Run, Deployment, Hardware, Result, Headline, Publication | L `EveryRun…`; seen |
| 12 | Result column | met: state word with icon, one line of cause or count | L `EveryRun…`; seen (Completed, Failed, Partial in `attention,jobs,library`) |
| 13 | row link | met: benchmark and tuning rows open Saved runs with the run selected; scenario rows the job's Trials | L `EveryRun…`; seen (clicked a row: Saved runs opened with `?run=20261212T091500Z` selected) |
| 14 | publication values | met: Checking, Published, Not published here, Withdrawn, Not checked with Check again, the dash with Pair in Publishing | L `WithACredential…`, `WithoutACredential…`, `WhileStatuses…`; seen all but Checking (too short in the demo) |
| 15 | empty and no match | met: separate empty and no-match states with next steps; also loading, not read and a model without runs | L `AnEmptyLibrary…`, `NoMatch…`, `ARunsFolder…`, `TheModelAddress…`; seen no match and `?model=nobody`; loading and not read read in the code and tested (the demo cannot make them) |
| 16 | footer link "Publisher settings" | met: Publishing in the sub-menu, and "Pair in Publishing" beside the filter when no credential | L `WithoutACredential…`; seen in `library,unpaired` |

Findings and cross rows on this screen:

| Finding | State | How checked |
|---|---|---|
| BT-06 one publication vocabulary | met (library part; Saved runs and Publishing are theirs) | L `WithACredential…`, `WithoutACredential…`; seen |
| BT-07 fixed options, off with reason until settled | met | L `WhileStatuses…`, `WithACredential…`; seen off and on |
| BT-08 hardware a segmented control, Run a suite the only primary | met | L `EveryRun…`, H; seen |
| MO-03 the library is a page of Evaluate | met (the menu is phase 1's) | seen (sub-menu) |
| XC-03 ask first | not applicable here: the page has no action that publishes, deletes or changes what others see; Check again only reads | read in the code |
| XC-04 outcome where the user is | met: Check again's answer is the rows' words and the filter line, in place | L `WithACredential…` |
| XC-05 failure text | met: "Saved runs were not read" with the cause in words and the next steps; no exception text | L `ARunsFolder…` (asserts the exception's text is absent) |
| XC-06 a disabled control says why | met: the publication switch is the only disabled control, its reason tied by `aria-describedby` | L `WithoutACredential…`; `check.py` (dead rule) |
| XC-07 every family's results on arrival | met | L `EveryRun…` (no `details`); seen |
| XC-09 one date format | met: `UiFormat.ShortDate` on rows, families, winners and publication dates | seen ("12 Dec 10:00") |
| XC-11 no sideways scroll at 1366+, no dropped column | met: `check.py` at 1366 and 1920; on a phone Hardware is the second-priority column (`c-p2`) and the table scrolls in its card | `check.py`; seen at 400 |

changes.md 5.1 to 5.8 and missed.md section 5 items 12 to 15: met as rows 4, 5, 6, 9 to 15 above say.

## 5. For the lead

- **routes.json**: add `/benchmarks`, `/benchmarks?model=fake-coder` (the filter on, with counts) and, if wanted,
  `/benchmarks?model=fake-retired` (a removed model, Not checked) to `rebuilt`.
- **`tools/ui-check/check.py`, one line (yours)**: `SWITCHES` skips a switch that is `disabled`. The library's
  publication switch is off with its reason in the demo's `library` state (the fake portal answers 503 for
  `fake-retired`), and `check.py` failed with "could not press tab or switch" on each option. A disabled switch is still
  checked by the dead rule (its visible reason). Revert it if you prefer another way, but the design draws that switch
  off.
- **c.css**: nothing wanted. The layout rules are in `BenchmarkLibrary.razor.css` (column shares, one column of family
  cards, the filter line break, the publication group wrapping on a phone).
- **Jobs package (wave 3)**: use `ObjectLinks.ResultsLibrary(modelId)` for the "Scenario results" links.
- **Demo wish**: a `library` tuning run with a measured winner (two, to show the select) and one GPU name on
  `demo-dgx`'s provenance would let the winners and the hardware switch be seen with more than "Unrecorded".
- **Height (KIT rule 1)**: at 1366 × 768, `library` 858 px (1.12x), `library,unpaired` 832 px (1.08x),
  `attention,jobs,library` 906 px (1.18x, with the recovery banner and 10 rows), `?model=fake-coder` 768 px (1.00x);
  1920 × 1080: 1.00x everywhere.

## 6. Checks run

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. Full `dotnet test tests/MirbadLLM.UnitTests`: 6,587 tests, 0 failed, 6,574 passed, 13 skipped.
- `check.py --only benchmarks,benchmarks?model=fake-coder,benchmarks?model=fake-retired,benchmarks?model=nobody
  --no-others` in `library`: 0 problems; the first three in `attention,jobs,library`: 0 problems;
  `benchmarks,benchmarks?model=fake-coder` in `library,unpaired`: 0 problems.
- `contrast.py`, the same routes and states: 0 under the floor (1,092, 1,258 and 716 text nodes).
- `keys.py`: 186 of 186 in `library` and in `attention,jobs,library`.
- Playwright: 1366 dark (each state above), 1920 light, 400 dark; typed in Find to no match and cleared it; Tab through
  the filters (find, model, Check again, every hardware and kind switch, the row links); Enter on a kind switch; the
  Model select (address became `benchmarks?model=fake-assistant`); a row link opened Saved runs with that run selected.
- Screenshots: `library-benchmark-library-1366.png` (`library`), `-1366-model.png` (`?model=fake-coder`),
  `-1366-unpaired.png` (`library,unpaired`).
