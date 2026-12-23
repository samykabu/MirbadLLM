# Phase 4: the coverage list

Every row of the tables the phase brief names, its state, and how it was checked: 76 rows of
`_src/cov/40-library.tsv`, 11 of `_src/findings/40-library.tsv`, 13 of `_src/findings/00-cross.tsv`, the 8 owner
decisions of `briefs/build-phase4.md` (five on the design, three on phase 3) and the 40 items of `missed.md` section 5.
None of the three files has a header line: line 1 of `_src/cov/40-library.tsv` is the first row ("Model benchmarks:
title "Model benchmarks", subtitle …"), so its 76 lines are 76 rows, and a row's number is its line number, as in the
package notes. The two findings files have 11 and 13 lines, one finding each. The owner decisions are numbered as in
the brief; the `missed.md` items as in section 5 of that file (1 to 40).

A cell holds the words of section 4 of the package notes in this folder (`demo.md`, `saved.md`, `publishing.md`,
`library.md`, `scenarios.md`, `reviews.md`, `jobs.md`), shortened by a subagent that checked nothing again. Each part
of a cell names its package. A reason for `partly` comes from section 3 of the same note. Where two packages give a
row different states, the cell takes the weaker one and says both.

Lead's checks on the merged tree: see BUILD-PHASE4.md section 5.

## Tally

| Table | Rows | met | partly | not met | not this phase | not listed |
|---|---|---|---|---|---|---|
| `_src/cov/40-library.tsv` | 76 | 76 | 0 | 0 | 0 | 0 |
| `_src/findings/40-library.tsv` | 11 | 11 | 0 | 0 | 0 | 0 |
| `_src/findings/00-cross.tsv` | 13 | 6 | 1 | 0 | 6 | 0 |
| Owner decisions (brief) | 8 | 8 | 0 | 0 | 0 | 0 |
| `missed.md` section 5 | 40 | 40 | 0 | 0 | 0 | 0 |

Phase 8 changed rows of this file: cov-a the cross rows, cov-b rows 10, 13 and 76 (`phase8/cov-a.md` section 4,
`phase8/cov-b.md` section 4). Phase 8 (tidy) recounted every line above from the rows below.

How to read it:

- `met` does not always mean seen in a browser. Many cells say that a part of the row, or all of it, is held by a
  test only or was read in the code. The notes name what the demo cannot produce: a tuning run with a measured winner
  (library rows 9, 10), the library's loading and not-read states, Saved runs' "could not be read" and loading states,
  a publish or a withdrawal that goes through, a successful Pair or Pair again (the containers never paired), a
  refused pairing from the portal, Publishing's ledger read error and its pager past 10 records, and on Reviews the
  refusal and I/O failure sentences, "no finish record", "no review criteria", Skipped and the read error state. Each
  cell says which part rests on a test or on the code.
- The `demo` package owns no screen and lists no row; its `library` state (with `unpaired` and `noportal`) is what the
  library, scenarios and reviews packages checked against. The saved and publishing packages made their states by
  hand on their own containers (a credential in the configuration, an origin on a closed loopback port, ledger files
  written with `docker exec`, a removed model `old-7b` and an unreadable `broken-1b`).
- The coverage table had three `partly` rows, all of one kind: one package rated its own part `partly` and another
  package met the rest (10 and 13: saved's address selects the run, the link is the library's; 76: saved's parts
  and Saved runs' use of them, Publishing's list is the publishing package's). Phase 8 (`phase8/cov-b.md`) checked
  each row whole and marked it met.
- The cross findings (XC) are about every screen of the console. Phase 4 meets them on its own screens only, so the
  seven that name a screen of this phase and that packages list are `partly`, as in phase 3. XC-09 is also `partly`
  in saved's own words (dates are `UiFormat.RunTime`, not "9 Dec 21:40"). Six name no screen of this phase:
  XC-02, XC-10 and XC-13, which no package lists, and XC-08, XC-11 and XC-12, which packages list as met on their own
  screens (the cell says so). XC-01 names no library screen in its screen column, but its text names Saved runs,
  Reviews and Publishing as items of the second bar, so it is counted as naming them.
- `missed.md` items 36 to 40 are what the design did not verify. `met` there means what the notes say: the page draws
  nothing that depends on them (36 to 38), or shows what the product has (39, 40). Item 26 is met by the owner's
  override (Delete is built).
- "Seen" is the note's word. Each note defines it: in a browser at 1366 px dark on the package's own preview, unless
  a width, theme or demo state is named (saved: port 8093; library: port 8092, in `library` unless named; publishing:
  port 8094; reviews: port 8094; scenarios: port 8093; jobs: port 8092).
- Test letters, as in the notes. saved: S = `SavedRunsPageTests`, H = `ModelBenchmarkHistoryTests` (its two Saved runs
  tests), C = `BenchmarkPartsCTests`, D = `SavedRunDeleteTests` (store, audit, API). library: L =
  `BenchmarkLibraryPageTests`, H = `ModelJobServiceTests.BenchmarkLibraryFiltersTheSameFamilyByMeasuredHardware`, O =
  `ObjectLinksTests`. scenarios' tests are in `ScenariosPageTests`, reviews' in `ScenarioReviewsPageTests`,
  publishing's in `PublishingPageTests` and `AlmanacPairingTests`, unless a cell names another class. A long list of
  tests is shortened to the first two plus "and N more".

## Coverage: _src/cov/40-library.tsv

| # | Row | State | How checked |
|---|---|---|---|
| 1 | Model benchmarks: title "Model benchmarks", subtitle | met | library: "Results library" (page and tab title); the subtitle is the Runs card's note; seen. |
| 2 | Model benchmarks: header actions Evidence Board, Review outputs, Run a job | met | library: Run a suite, the one primary; Evidence Board and Reviews are the sub-menu entries; L `EveryRun…` (one primary); seen. reviews: not its row (the sub-menu has Reviews). |
| 3 | Model benchmarks: "Search families and runs" | met | library: Find box first in the Runs card, same fields; L `NoMatch…`; seen (typed "snake"). |
| 4 | Model benchmarks: Publication select | met | library: segmented control with fixed options and counts, off with its reason until settled; L `WhileStatuses…`, `WithACredential…` and 1 more; seen off (Not checked, dash) and on (`?model=fake-coder`). |
| 5 | Model benchmarks: one panel per model family | met | library: Families card, one option card per family that filters; the footer states the rule; "no family set"; L `EveryRun…`, H; seen. |
| 6 | Model benchmarks: hardware buttons per family | met | library: one segmented control over the table with counts and Unrecorded; L `EveryRun…`, H; seen (pressed by `check.py`). |
| 7 | Model benchmarks: "{n} saved · Latest {title} · {time} · {publication}" | met | library: count and "latest <date>" on the family card; the latest run with its publication is the family's first row; seen. |
| 8 | Model benchmarks: "Configured contexts · {list} tokens" | met | library: "context(s) … tokens" on the family card; L `EveryRun…` (no family set line); seen. |
| 9 | Model benchmarks: "Measured tuning run" select | met | library: under Tuning winners, newest preselected, date first; test only, L `TheNewestTuningWinner…` (the demo's tuning runs have no winner). |
| 10 | Model benchmarks: winner sentence and "See measured profiles" | met | phase 8 (cov-b): met as a whole: the winner's link is `ObjectLinks.Run(model, run)` (L `TheNewestTuningWinner…`) and that address selects the tuning run in Saved runs (S `TheRunAddress…`, a tuning run); the demo's tuning runs have no winner, so the sentence rests on the tests; the empty line seen in the full demo state. Before: library: met: the same sentence for every family with a winner, "Open the tuning run" opens it in Saved runs; test only, L `TheNewestTuningWinner…`; the empty line seen. saved: partly (as row 13: its part is the address that selects the run); S `TheRunAddress…` (a tuning run). |
| 11 | Model benchmarks: "Explore deployments and runs (n)" expander and table | met | library: one open table of every family, paged; columns Run, Deployment, Hardware, Result, Headline, Publication; L `EveryRun…`; seen. |
| 12 | Model benchmarks: Result column | met | library: state word with icon, one line of cause or count; L `EveryRun…`; seen (Completed, Failed, Partial in `attention,jobs,library`). |
| 13 | Model benchmarks: row link Run | met | phase 8 (cov-b): met as a whole, seen in the full demo state at 1366 dark: a Tuning row and a Benchmark row of Results library clicked, each opened Saved runs with that run selected (`c-sel`) and its result open; the scenario rows link to their job's Trials. Before: library: met: benchmark and tuning rows open Saved runs with the run selected, scenario rows the job's Trials; L `EveryRun…`; seen (a clicked row opened Saved runs with `?run=20261212T091500Z` selected). saved: partly (its part: the address selects the run; the library's link is the library package's); S `TheRunAddress…`. jobs: not its row; it still opens `jobs?job=…`. |
| 14 | Model benchmarks: publication values | met | library: Checking, Published, Not published here, Withdrawn, Not checked with Check again, the dash with Pair in Publishing; L `WithACredential…`, `WithoutACredential…` and 1 more; seen all but Checking (too short in the demo). |
| 15 | Model benchmarks: empty "No saved benchmarks yet." and "No runs match these filters." | met | library: separate empty and no-match states with next steps; also loading, not read and a model without runs; L `AnEmptyLibrary…`, `NoMatch…` and 2 more; seen no match and `?model=nobody`; loading and not read read in the code and tested (the demo cannot make them). |
| 16 | Model benchmarks: footer link "Publisher settings" | met | library: Publishing in the sub-menu, and "Pair in Publishing" beside the filter when no credential; L `WithoutACredential…`; seen in `library,unpaired`. publishing: not its row; the sub-menu entry exists. |
| 17 | Scenario designer: title, back link "Benchmarks", subtitle | met | scenarios: title "Scenarios" (test `IsARebuiltPage…`); the sub-menu entry seen at 1366; the subtitle's sense is the first-use text (test `FirstUse…`). |
| 18 | Scenario designer: status message at the top for every outcome and error | met | scenarios: outcome in the save bar (tests `Save_Adds…`, `ARefusedSave…`), under the field (`ARefusedSave…`), the add-file error under the picked file (seen), toasts for add and remove (read in the code, seen). |
| 19 | Scenario designer: "Revision" select | met | scenarios: the list plus the revisions table with jobs (tests `IsARebuilt…`, `RevisionsAreNumbered…`); asks first (`UnsavedEdits…`). |
| 20 | Scenario designer: "Use invoice extraction preset" | met | scenarios: "Load the invoice example…" and "Start from the invoice example", with the dialog; `TheExample…`, `FirstUse…`, the studio test. |
| 21 | Scenario designer: Title (90), Description (400), Test prompt (7000); required | met | scenarios: live counts seen; required: `ARefusedSave…`, `TheFieldChecks…`; limits: `ThePrintedLimits…`. |
| 22 | Scenario designer: "Input attachments" note | met | scenarios: "n of 4", "4 MiB each · distinct names", "kept private with the revision"; seen; `APickedFile…` checks the count. |
| 23 | Scenario designer: file picker, off while adding | met | scenarios: the picker with types and size in the label; off at 4 files or while reading, with the reason; read in the code; seen. |
| 24 | Scenario designer: for a PDF "Read PDF as" and "Page" | met | scenarios: seen with a picked PDF (both fields in a row, "1 to 10,000"). |
| 25 | Scenario designer: for an XLSX "Worksheet and range" | met | scenarios: seen with a picked XLSX ("Worksheet and range", "up to 4,096 cells"); a broken XLSX gives the plain sentence, not the zip reader's text (seen). |
| 26 | Scenario designer: "Add input"; message "Input added. …" | met | scenarios: `APickedFile…` (row added); the message is a toast "Input added: … Save a revision to use it." (seen). |
| 27 | Scenario designer: input list "name · mode selection" with Remove | met | scenarios: table File / Read as / Selection / Remove; `APickedFile…`, `InputModes_AreWords`. |
| 28 | Scenario designer: rubric "Human review" intro | met | scenarios: "n of 8" and the note; `TheRubric…`; seen. |
| 29 | Scenario designer: per criterion Criterion and the three anchors, Remove criterion | met | scenarios: a table row per criterion, limits under the column names; seen; `TheRubric…` checks the remove name. |
| 30 | Scenario designer: "Add criterion" (off at 8) and "Use game review rubric" | met | scenarios: `TheRubric…`. |
| 31 | Scenario designer: "Expected answer fields (optional JSON object)" | met | scenarios: limits in the label, the hint, the JSON error under the field; `ARefusedSave…`, `TheFieldChecks…`. |
| 32 | Scenario designer: files-in-JSON note | met | scenarios: Brief card footer; seen. |
| 33 | Scenario designer: "Save private revision" | met | scenarios: `ABlankNewForm…`, `APickedFile…` (reasons), `Save_Adds…` (outcome). |
| 34 | Scenario designer: "Archive preset" (no question) | met | scenarios: "Archive…" asks and names the revisions, what is kept, what is lost, that it cannot be undone; `Archive_AsksFirst…`; seen. |
| 35 | Scenario designer: "Open job runner" link | met | scenarios: "Run in a suite" in the scenario bar and after a save; `Save_Adds…` checks the link. |
| 36 | Review outputs: title, back link "Scenario designer" | met | reviews: page title "Reviews"; Scenario and Job and trial on the prompt card; seen at 1366 dark. |
| 37 | Review outputs: message line for saved and errors | met | reviews: the outcome beside Save and in the preference bar; `Save_IsRefusedBesideTheButton…`, `ABlindVote_…`; seen. The refusal and I/O failure sentences rest on tests only (reviews section 5). |
| 38 | Review outputs: empty "Save a scenario with a human review criterion …" | met | reviews: `NothingToReview_…`; seen in the calm fleet (screenshot `-empty`). |
| 39 | Review outputs: "Review group" select | met | reviews: group table with outputs and awaiting; `APlainVisit_…`; seen. |
| 40 | Review outputs: "Rate an output" and "Start blind comparison" | met | reviews: `BlindComparison_IsOffWithItsReason…`, `ABlindVote_…`; seen (the badge group: off with its reason). |
| 41 | Review outputs: scenario title and collapsed "Task and prompt" | met | reviews: the prompt card open with the trial's prompt; `ALink_OpensExactly…`; seen. |
| 42 | Review outputs: "Execution" select | met | reviews: the "Output of 4K·1" list; `BlindComparison_…` (two rows); seen, keyboard. |
| 43 | Review outputs: "{n} reviewer(s)" / "Awaiting review", mean per criterion | met | reviews: `Save_IsRefused…` (note and mean); seen ("mean 4.0 of 5"). |
| 44 | Review outputs: output panel title "Output" or "Output A" / "Output B" | met | reviews: `ABlindVote_…`; seen. |
| 45 | Review outputs: "Preview size" and open / close, sandboxed frame | met | reviews: `ThePreview_IsClosedOnArrival…`; seen at 390 and 1024 px, at 1366 and 400. |
| 46 | Review outputs: generated images | met | reviews: `AnOutputWithImagesOrText…`; seen (the badge, `…d4c201`). |
| 47 | Review outputs: "Response text" expander | met | reviews: `AnOutputWithImagesOrText…`; seen (`…d4c102`). |
| 48 | Review outputs: "Private rating" form, Reviewer name, note | met | reviews: `Save_IsRefused…`; seen. |
| 49 | Review outputs: anchors 1 / 3 / 5 and a "Score" from the lowest allowed to 5 | met | reviews: `TheLowestScoreIsPerCriterion…`; seen. |
| 50 | Review outputs: Comment (800), "Allow the publisher …", "Save private rating" | met | reviews: `Save_IsRefused…` (comment saved); seen, keyboard drive. |
| 51 | Review outputs: blind mode "Blind preference" | met | reviews: `ABlindVote_…`; seen. |
| 52 | Review outputs: after a blind vote the form is locked and the models shown | met | reviews: `ABlindVote_…`; seen with the keyboard drive (the name stays editable; it saves nothing until the next vote). |
| 53 | Review outputs: a link that matches no reviewable trial opens the first entry | met | reviews: changed as 5.17 (names the trial and why, opens nothing in its place); `ALinkToATrialWithoutOutput…`, `EachReasonALinkStopsWorking…`; seen (screenshot `-gone`). "No finish record", "no review criteria" and Skipped rest on tests only (reviews section 5). |
| 54 | Saved runs: header "Saved runs", back link "Models", subtitle | met | saved: title with a stamp (models, runs); no back link (sub-menu entry); the models list's footer says a removed model keeps its runs; no "read N s ago" (decision 9); S `TheBareAddress…` (stamp); seen. |
| 55 | Saved runs: link "Publisher settings" as a bare paragraph | met | saved: "Pair in Publishing" in the Publish tab when no credential; the Runs footer links Publishing beside the dash's reason; Publishing is the next sub-menu entry; S `Publish_WithoutACredential…`; seen. publishing: not its row. |
| 56 | Saved runs: error "Saved history could not be read. …" | met | saved: a callout with the cause, what to check, "Read again" and Services; read in the code (no demo state and no test can make the data folder unreadable). |
| 57 | Saved runs: "Loading saved runs…" | met | saved: the Runs card's loading region with the same words; read in the code (too short to see). |
| 58 | Saved runs: empty state "No saved runs yet" | met | saved: same title, "Pick a model" (primary) and Results library; S `NoSavedRunAtAll…`. |
| 59 | Saved runs: panel "Models with saved runs", "Registered" or "Archived" | met | saved: the bare address is a table (benchmarks, tuning runs, newest run, published, Registered / "Removed model"); with a model open, the Model picker; S `TheBareAddress…`, H `Saved_runs_discovers_archived_history…`; seen (with `old-7b` made on its container). |
| 60 | Saved runs: "Catalog family override (optional)" | met | saved: field in the Publish tab above the snapshot; a change changes the snapshot at once; S `Publish_AsksFirst…`; seen. |
| 61 | Saved runs: "No readable runs for this model." | met | saved: a callout that names the model, says nothing was changed, offers Benchmark this model and Pick another model; S `AModelWhoseRunsCannotBeRead…`; seen (with `broken-1b` made on its container). |
| 62 | Saved runs: each benchmark run as a collapsed block | met | saved: one row per run (kind and time, workload and settings, state with noise and answers, headline, publication); the kind switch narrows the table; a row's link selects the run; S `TheRunAddress…`; seen. |
| 63 | Saved runs: inside a benchmark run: settings, error text, full result view | met | saved: Result tab and a Checks tab (decision 4) for a run with figures; a failed or cancelled run shows its cause as a callout; S `TheRunAddress…`; seen (a failed run of the demo). |
| 64 | Saved runs: fieldset "Optional public evidence" | met | saved: the same fieldset in the Publish tab; an option the run lacks is named as not offered; S `EvidenceTicks_BelongToOneRun…`; seen. |
| 65 | Saved runs: "Preview export", the JSON, "Destination:", "Download JSON" | met | saved: the snapshot shown at once, the destination in the tab's first line, Download JSON beside the title; no preview step; H `Publication_requires_explicit_click…`; seen. |
| 66 | Saved runs: "Publish to Model Almanac" / "Publishing…" / Published / errors | met | saved: "Publish to Model Almanac…" (primary) opens a confirmation that says what becomes public; Published with "Open publication" and the ledger's date; a refusal stays in the dialog with "Nothing is public." (the design's callout is the dialog's refusal, decision 6); S `Publish_AsksFirst…`, H `Publication_requires…`, C `PublishDialog_ARefusal…`; seen (dialog; Published from a ledger record it wrote). A publish that goes through: tests only. |
| 67 | Saved runs: "To publish, configure a Model Almanac publisher token …" | met | saved: Publish off with "Pair under Publishing first" beside it, and a callout linking Publishing; S `Publish_WithoutACredential…`; seen. |
| 68 | Saved runs: publication check and withdrawal of a benchmark | met | saved: "Check publication status" in the tab's footer (off with "Asking Model Almanac…" while it runs); "Withdraw…" for a published run opens a confirmation with the consequence; C `WithdrawDialog_…`, `StatusCheck_…`; seen (the buttons; the check only against a loopback port that answers nothing). A withdrawal that goes through: tests only. |
| 69 | Saved runs: each tuning run as a collapsed block | met | saved: a row of the same table (goal, candidates tried, best or no winner, gain); the Result tab lists every candidate; not drawn: the search name and "Where" (no source, decision 9); S `ATuningRun_ShowsEveryCandidatesFiguresAndScore`; seen. |
| 70 | Saved runs: a completed tuning run can be published | met | saved: the same Publish tab; "A tuning run has no optional evidence" said; S `Delete_OfAWithdrawnRun…` (tuning ledger); seen (Withdrawn tuning run). |
| 71 | Publisher settings: title, back link "Saved runs" | met | publishing: title "Publishing", sub-menu entry (phase 1), the stamp names the portal and counts published and withdrawn; `IsARebuiltPage_NamedPublishing`, `TheLedger_ListsEveryRecord…`; seen at 1366 dark. |
| 72 | Publisher settings: "Portal destination: …" | met | publishing: "Portal" line; No portal: "not set" / "not a valid address" and a callout naming `MirbadLLM:Almanac:Origin`; `NoPortal_IsItsOwnState…` (both cases); seen at 1366 dark. |
| 73 | Publisher settings, paired: "This installation has a publisher credential. …" | met | publishing: badge Paired, where the credential lives (saved token named, linked to Tokens; or the configuration), "What publishing does" with links; `Pair_Accepted_ReadsPaired…`, `ACredentialFromTheConfiguration…`; seen at 1366 dark (saved token). |
| 74 | Publisher settings, not paired: "Single-use invitation" and "Pair installation" | met | publishing: the same field with its length rule, one sentence on pairing, Pair installation primary; `Pair_AnInvitationOutsideTheLengthRule…`; seen at 1366 dark. |
| 75 | Publisher settings: status message after pairing | met | publishing: "Paired." beside the buttons; refusals at the field in plain words, the invitation stays; tests only, `Pair_ARefusedInvitation_StaysInTheField…`, `Pair_ANetworkFailure…` and 1 more (the container never pairs). |
| 76 | Shared publish and withdraw parts used by Saved runs and the scenario share panel | met | phase 8 (cov-b): met as a whole, seen in the full demo state at 1366 dark: Saved runs' Publish tab (public snapshot, "Publish to Model Almanac…" and its dialog, Open publication, "Check publication status", "Withdraw…" and its dialog, each closed with Esc), the trial's "Share this trial…" dialog on `jobs?job=…d4b001` (the same `AlmanacSubmit`: Publish to Model Almanac, Check publication status, Withdraw publication) and Publishing's list (Open publication, Check status, Withdraw…). Before: saved: partly (its part: the parts and Saved runs' use of them; Publishing's list is the publishing package's); C, S; the job page's share dialog still works (`EvidenceBoardPageTests` pass). publishing: met for its page (the list with Open publication, Check status, Withdraw…); `TheLedger_ListsEveryRecord…`, `Withdraw_AsksFirst…` and 1 more; seen at 1366 dark (list, Withdraw dialog, Not checked). |

## Findings: _src/findings/40-library.tsv

| Finding | Row | State | How checked |
|---|---|---|---|
| BT-06 | One publication vocabulary on every screen of the library and on the job screens | met | library: met (its part); L `WithACredential…`, `WithoutACredential…`; seen. saved: met on this screen: `PublicationWords` everywhere (Published, Not published here, Withdrawn, the dash with its reason); Checking and Not checked are not drawn, nothing is asked on load (decision 5); S `Publish_WithoutACredential…`, `Publish_AsksFirst…`; seen. publishing: met (its part): Published, Withdrawn, Checking, Not checked; no dash on this page (decision 5); `TheLedger…`, `CheckStatus…`; seen. No note speaks of the job screens' words. |
| BT-07 | The publication filter has four fixed options; off with its reason until every row is settled | met | library: L `WhileStatuses…`, `WithACredential…`; seen off and on. |
| BT-08 | Hardware is a segmented control; Run a suite the only primary button | met | library: L `EveryRun…`, H; seen. |
| BT-09 | The scenarios are a list beside the editor, revisions a numbered table; unsaved edits ask first | met | scenarios: the list, numbered revisions with jobs, the unsaved question; `RevisionsAreNumbered…`, `UnsavedEdits…` and 1 more; the browser's Back and Forward are not covered (decision 3.2). |
| BT-10 | Publishing is an entry of the Evaluate sub-menu and uses the kit; … Pair again… and Unpair…; the list | met | publishing: menu entry, kit, length rule at the field, invitation kept, plain reason, no-portal state, where the credential is, Pair again… and Unpair… with confirmations, the list; the tests of rows 71 to 76; seen at 1366 dark in Not paired, Paired, No portal. |
| RV-01 | A link opens exactly the trial it names, or says which and why | met | reviews: `ALinkToATrialWithoutOutput…`, `EachReason…`; seen. |
| RV-02 | "Task and trial prompt" open on arrival, this trial's prompt, the revision | met | reviews: `ALink_OpensExactly…`, `APlainVisit_…`; seen. |
| RV-03 | The two outputs share the row, previews scaled, one control | met | reviews: met (no scroll-together, decision on the preview); `ThePreview_…`, `ABlindVote_…`; seen at 1366 blind desktop; `check.py` no sideways scroll at 1366 and 1920 with the switches pressed. |
| RV-04 | Dates as the console's, groups a table, the empty state | met | reviews: `APlainVisit_…` (ShortDate), `NothingToReview_…`; seen. |
| SD-01 | "Archive…" opens a confirmation that names the scenario and what stays | met | scenarios: `Archive_AsksFirst…`; seen (`-archive.png`). |
| D-24 | No rating form for a trial the link did not name; the card names its trial | met | reviews: `ALinkToATrialWithoutOutput…` (no rating, no Save), `review-for` in `APlainVisit_…`. |

## Findings: _src/findings/00-cross.tsv

| Finding | Row | State | How checked |
|---|---|---|---|
| XC-01 | Every screen has one place: five goals and a second bar | met | scenarios: met (its screen): the sub-menu place; seen. No other note lists it. The text names Saved runs, Reviews and Publishing as second-bar items. Met on this phase's screens only. Phase 8 (cov-a): every screen: `NavMapTests` and `ShellPartsTests.EveryRoutablePage_IsCoveredByTheTemplatesAbove` (every routable page has a place), `shellwidth.py` on all routes in the full demo state; each phase met it on its own screens. |
| XC-02 | A model name opens its Overview from every screen | not this phase | The finding names serve, model, model-failed, node, model-settings, not-found and chat, none a screen of phase 4. No package note lists it. |
| XC-03 | An action asks first when it stops serving, deletes, publishes, withdraws … | met | saved: met: Publish, Withdraw and Delete each ask first and name the run and the consequence; S, C; seen (Delete and Publish dialogs). publishing: met: Withdraw…, Unpair…, Pair again… each open a confirmation; `Unpair_AsksFirst…`, `PairAgain_AsksFirst…` and 1 more; `check.py` opened each dialog and closed it with Esc. scenarios: met (its part): Archive and the example ask first; tests. library: not applicable (no action that publishes, deletes or changes what others see; Check again only reads); read in the code. Reviews does not list it. Met on this phase's screens only. Phase 8 (cov-a): every screen: each phase met it on its screens; `check.py --no-others` opened every dialog of the 88 routes in the full demo state and closed it with Esc, and afterwards the models and nodes were in the states the state set starts with. |
| XC-04 | Every action reports its outcome next to the control or in the save bar | met | saved: met: toasts for publish, withdraw and delete, the row's state or absence after, the check's answer beside its button; S `Delete_Names…`; seen (after a delete). library: met: Check again's answer in place; L `WithACredential…`. scenarios: met (its part): outcome in the save bar, the first refused field gets the focus (the design's field links replaced by the focus, decision 3.3); tests. reviews: met (its part): Save and vote outcomes in place; tests. Publishing does not list it. Met on this phase's screens only. Phase 8 (cov-a): every screen: each phase met it on its own screens (phases 1 to 7), and every screen now belongs to one of them. |
| XC-05 | Failure text: the object, the cause in plain words, the next step | met | jobs: met for the job pages' part (what jobs save, old records' stack and type names); `PlainReasonTests` (all), `ModelJobServiceTests.ANodeThatThrowsSavesAPlainSentence…` and 3 more; not met for other areas: `RestoreJobService`, Backup, NodeDetail, ModelEditor and the MCP tools still show or return exception messages (other phases' screens). saved: met: plain sentences for publish, check, withdraw and delete refusals; C `Plain_…`, `StatusCheck_…`, S `Delete_OfARunAlreadyGone…`. publishing: met: never the exception text; `Pair_ANetworkFailure…` (asserts the framework's text is absent) and 2 more. library: met; L `ARunsFolder…` (asserts the exception's text is absent). scenarios: met; tests `AddingAFile…`, read in the code. Reviews does not list it. Met on this phase's screens only. Phase 8 (cov-a): every screen: the two catch-alls left on phase 1 and 2 screens print plain words now (the takeover banner, `FailureText.Of`; the move dialog's Start, `ModelLifecycleWords.Refusal`, which also names an unreachable agent now: before, "The HTTP/2 server reset the stream…" reached the user); tests `TakeoverBannerTests.ATakeoverThatFailsOnTheMasterSaysTheCauseInPlainWordsWithoutTheExceptionsText`, `PlacementEditorTests.MoveDialog_StartWhenTheTargetNoLongerAnswers_SaysSoInPlainWords`, `ModelControlsTests`. Every other exception message a page prints is a product exception's sentence (read in the code, listed in `phase8/cov-a.md`); a text probe of the 88 routes in the full demo state found no exception text. |
| XC-06 | A disabled control has its reason as visible text next to it | met | saved: met: Publish off with its reason, the check off with "Asking Model Almanac…"; `check.py` (0 problems), S `Publish_WithoutACredential…`. publishing: met: Pair, Check and Withdraw off with the reason; `NoPortal…`, `NotPaired_CheckAndWithdrawAreOff…`; `check.py`. library: met: the publication switch, its reason tied by `aria-describedby`; L `WithoutACredential…`; `check.py` (dead rule). scenarios: met (its part): Save, the picker and Add criterion; `check.py` "dead" clean. reviews: met (its part): Blind comparison off with its reason; `check.py` dead check clean. Met on this phase's screens only. Phase 8 (cov-a): every screen: `check.py --no-others` (no disabled control without a visible reason) 0 problems on the 88 routes in the full demo state. |
| XC-07 | What the user comes to check is on screen on arrival | partly | library: met: every family's results on arrival; L `EveryRun…` (no `details`); seen. saved: met: the selected run's result is open beside the table; seen. No other note lists it. Met on this phase's screens only. Phase 8 (cov-a): every screen: a probe of the 88 routes in the full demo state found two folded parts only: Tune's "Full output" and a node's "Update by hand" when its agent can update itself (phase 6, the design's state). Partly, by decision 5 of phase 3 (`phase3/tune.md`). |
| XC-08 | Each figure appears once per screen, with its window or source | not this phase | The finding names overview, model-settings, model, releases, mcp, job-runner and index, none a screen of phase 4. Listed anyway by scenarios: met on its screen (heights in its section 4). |
| XC-09 | One set of components in one stylesheet; one date format | met | saved: partly: built from the shared parts; dates are `UiFormat.RunTime` as on Benchmark and Tune, not "9 Dec 21:40"; seen. publishing: met: kit parts, one field pattern, one date format; read in the code; `check.py`. library: met: `UiFormat.ShortDate`; seen ("12 Dec 10:00"). scenarios: met (its part): kit fields, table, dialogs, state badges, `UiFormat.ShortDate`; seen ("9 Dec 10:30"). reviews: met (its part): `UiFormat.ShortDate`. Also met on this phase's screens only. Phase 8 (cov-a): every screen: one set of parts (`UiKit` and every old branch gone, Bootstrap removed: `phase8/parts.md`, `phase8/css.md`); one date form: a text probe of the 88 routes in the full demo state found one other form, an offline node's "last contact 2026-12-23 14:27:35Z", which the pages now say as "23 Dec 14:27" (phase 8 review: `NodeDetail.ReasonText` shortens the stamp; the master's reason keeps main's text for the API and MCP; `NodeDetailC.ReasonText_SaysTheMastersTimeStampInTheConsolesDateForm`, `FleetStatusTests`), beside two kept on purpose (a log line's own time, phase 2 decision 7; node history adds seconds, phase 6). |
| XC-10 | One definition per count, used by the top bar, the Overview and Models | not this phase | The finding names overview, serve, operate and system-states, none a screen of phase 4. No package note lists it. |
| XC-11 | No table drops a column or scrolls sideways at 1366 px and wider | not this phase | The finding names serve, model-benchmark, job-runner, node, model-logs and chat, none a screen of phase 4. Listed anyway, met on their own screens: saved (`check.py` 0 problems at 400, 1366, 1920; at 400 the Publication column is left to the run's tab), library (`check.py` at 1366 and 1920; on a phone Hardware is second-priority and the table scrolls in its card; seen at 400), scenarios (`check.py` "wide" clean at 1366 and 1920), reviews (`check.py` at 1366 and 1920, every switch pressed). |
| XC-12 | Every state is an icon plus a word; contrast; announcements | not this phase | The finding names serve, operate, evidence, model and system-states, none a screen of phase 4. Listed anyway, met on their own screens: reviews ("Not available" badge, selected rows `c-sel`, `ResultLine` role status / alert; `contrast.py` 0 under the floor; no screen reader run), scenarios (states are icon plus word). |
| XC-13 | The Capabilities panel and the Recovery banner use the shared card and banner | not this phase | The finding names model and system-states, none a screen of phase 4. No package note lists it. |

## Owner decisions (briefs/build-phase4.md)

| Decision | Row | State | Where built and checked |
|---|---|---|---|
| Design 1 | Saved runs Delete is added | met | saved: `BenchmarkStore.DeleteBenchmark` / `DeleteTuning` (one file; the ledger never touched), audit `run.delete` through `SavedRunDeletion.DeleteAsync`, admin API `DELETE /api/models/{id}/benchmarks/{runId}` and `…/tuning/{runId}` (the other saved-run actions have endpoints); the confirmation names the run, what goes, what stays, an active or withdrawn publication and that Publishing's record then points at a run that is gone (decision 2); D (store, audit, API), S `Delete_Names…`, `Delete_OfARunAlreadyGone…` and 1 more; seen (deleted a failed run by keyboard: toast, row gone, address without `run=`, the audit line; the API answered 204). |
| Design 2 | Pair again… and Unpair… on Publishing, each with a confirmation | met | publishing: `AlmanacPublisher.PairAgainAsync` (replaces the credential only after Model Almanac accepts, decision 1) and `UnpairAsync` (also deletes the "… pending" token, decision 2), audited `almanac.unpair`; `AlmanacPairingTests` (9), `Unpair_AsksFirst…`, `PairAgain_AsksFirst…`; seen (both dialogs; Unpair… done on the page, the audit line written). A successful Pair again: tests only. |
| Design 3 | A run id in the Saved runs address | met | saved: `ObjectLinks.Run` = `benchmark-history/<model>?run=<id>`, a missing id shows `run-missing`; S `TheRunAddress…`. library: rows link to it; seen (a row opened Saved runs with the run selected). |
| Design 4 | Two more publication words on the Results library: "Not checked" and a dash | met | library: Not checked with Check again, the dash with Pair in Publishing (decision 3); L `WithACredential…`, `WithoutACredential…`; seen (Not checked in `library`, the dash in `library,unpaired`). |
| Design 5 | A filter by model on All jobs and on the Results library | met | jobs: `jobs?model=<id>#all` (`ObjectLinks.AllJobsOf`), a Model picker beside State and Suite; `EvidenceBoardPageTests.AllJobs_FiltersByModel_…`, `ObjectLinksTests`; seen (`jobs-all-jobs-filtered-1366.png`, and `jobs?model=fake-embed` read in the browser). library: `benchmarks?model=<id>` (`ObjectLinks.ResultsLibrary`); L `WithAModelInTheAddress…`, `TheModelAddress…`; seen (`?model=fake-coder`, `?model=nobody`, the select changed the address). |
| Phase 3, 1 | The Summary's "Running now" counts jobs only | met | jobs: the count is `ShellStatus.RunningJobs`; benchmark and tuning runs stay listed, not counted (decision 1); `EvaluateSummaryTests.Running_jobs_and_jobs_that_need_recovery_add_up_…` and 1 more; seen (`jobs-evaluate-1366.png`: Running now 0, top bar Evaluate 1). |
| Phase 3, 2 | Start tuning and Run benchmark off while a recovery job holds the model | met | jobs: `ModelJobService.RecoveryHoldingAsync` (the service's rule, decision 2), the reason "Off: <node> needs recovery." and the start card's footer "Recover <job> first." linked to the job (decision 3); the service's refusal stays as the backstop; `ModelBenchmarkPageTests.ARecoveryJobHoldingTheNode_…`, `ModelTunePageTests.ARecoveryJobHoldingTheNode_…`; seen in `attention` (`fake-archive` on demo-old). |
| Phase 3, 3 | No exception message reaches a page or a saved job note | met | jobs: `BenchmarkJobResults.PlainCause(Exception)` is what a job saves (exception to the server log), old records cleaned when read through `PlainReason` in `Build` (never rewritten, decision 4); `PlainReasonTests.A_job_saved_before_the_change_…` and 1 more, the 7d80e5f tests. The job pages are met; `RestoreJobService`, Backup, NodeDetail, ModelEditor and the MCP tools still show exception messages (other phases, as XC-05). |

## missed.md section 5

| Item | Row | State | How checked |
|---|---|---|---|
| 1 | The scenario list has no restore for an archived scenario | met | scenarios: the archive confirmation says it cannot be brought back here; `Archive_AsksFirst…`. |
| 2 | The example starts a new scenario | met | scenarios: names what starts empty; `TheExample…`. |
| 3 | No revision wording on Saved runs or Publishing | met | saved: met (`AllowRevisions` is off); read in the code. publishing: met. |
| 4 | Publishing a withdrawn record again can be refused | met | saved: met: the withdraw confirmation says so ("This snapshot was withdrawn."); seen (dialog text in the code; dialog opened by `check.py`). publishing: met. Lead: the conflict publishing's section 5 names was fixed at the wave 1 integration; `AlmanacWithdrawal.razor:30` now says "Model Almanac can refuse to publish this run again", as Publishing's dialog does (read in the code). |
| 5 | No "last check" and no "paired since" | met | publishing: met. |
| 6 | One failed pairing state, at the field | met | publishing: met; a network failure is plain. |
| 7 | The invitation's length rule; no portal is its own state | met | publishing: met. |
| 8 | Which credential is in use; configuration without Pair again / Unpair | met | publishing: met (link to Tokens). |
| 9 | A plain visit to Reviews opens something | met | reviews: opens the newest group; `APlainVisit_…`. |
| 10 | The trial's prompt, from the catalogue for a built-in scenario | met | reviews: `ALink_OpensExactly…`. |
| 11 | Archive's effect on suites | met | scenarios: the confirmation says both; `Archive_AsksFirst…`. |
| 12 | The publication check is skipped when unpaired | met | library: the dash with one line why and a link to Publishing (rows 4, 14). |
| 13 | The results library has no loading state | met | library: loading state (row 15). |
| 14 | The winner sentence is hidden until a profile is chosen | met | library: the newest is preselected (rows 9, 10); test only. |
| 15 | "Hardware unrecorded" | met | library: "Unrecorded" in the hardware filter (row 6). |
| 16 | Saving needs title, description and prompt; the refusal is the framework's | met | scenarios: the empty field is marked. |
| 17 | Limits the designer never states | met | scenarios: each at its field; the code limits the whole expected object to 4,096 characters, not each value, so the page says that (decision 3.4). |
| 18 | Attached files listed with internal mode words | met | scenarios: words. |
| 19 | Save off with no reason | met | scenarios: the reason beside Save. |
| 20 | Only finished runs with criteria and trials with output are reviewable | met | reviews: said in the empty and gone states; `NothingToReview_…`, the gone page. |
| 21 | The lowest score is 0 for one criterion | met | reviews: `TheLowestScore…`. |
| 22 | A blind vote saves on the click; no way to the next | met | reviews: "Next comparison"; `ABlindVote_…`. |
| 23 | Blind comparison off for one model, with no reason | met | reviews: off with its reason; `BlindComparison_IsOff…`. |
| 24 | The preview starts closed, sandboxed | met | reviews: kept, one control; `ThePreview_…`. |
| 25 | The review summary's blind counts | met | reviews: no blind counts on the review screen; `ABlindVote_…`. |
| 26 | Saved runs has no delete and no compare | met | saved: overridden by the owner: Delete is built (owner decision 1); "Compare…" links to the model's Benchmark page; S, D; seen. |
| 27 | Optional evidence per run, only when the run has it, never carried over | met | saved: S `EvidenceTicks_BelongToOneRun…`. |
| 28 | Changing the family override resets the preview | met | saved: the snapshot shown follows the field; S `Publish_AsksFirst…`. |
| 29 | A snapshot over 256 KiB is refused before sending | met | saved: the publisher's sentence stays in the publish dialog (passes through `Plain`); read in the code. |
| 30 | The five fixed publish errors and the invalid receipt | met | saved: passed through `Plain` as they are, plus "Nothing is public."; C `PublishDialog_ARefusal…`, `Plain_…`. |
| 31 | The ledger of what was published; no page lists it | met | publishing: listed on Publishing. |
| 32 | The public link of a record can be built from its id | met | publishing: Open publication from the id. |
| 33 | A failed pairing leaves a "… pending" token | met | publishing: Unpair deletes it (decision 2). |
| 34 | The withdrawal panel prints raw error text; no dialog | met | publishing: this page's withdraw uses `AlmanacSubmit.Plain`; the panel itself is the saved package's. saved (section 2): a failed check is a result line in plain words, no exception text (missed 34); Withdraw… opens a confirmation (row 68). |
| 35 | The portal address must be https with no path | met | publishing: the No portal callout says it. |
| 36 | What Model Almanac does with a withdrawn run published again | met | publishing: nothing drawn depends on it. |
| 37 | Whether a saved token keeps its creation time | met | publishing: nothing drawn depends on it (no pairing date). |
| 38 | Whether the "Almanac …" token can be deleted on Saved tokens | met | publishing: nothing drawn depends on it. |
| 39 | What makes a model's history unreadable | met | saved: as the design: the state says the fact, no cause; S `AModelWhoseRunsCannotBeRead…`. |
| 40 | The contents of a published snapshot | met | saved: the real `BenchmarkPublicationPreview` JSON is shown, not the design's illustration; seen. |

## Rows no package listed

None. Every row of `_src/cov/40-library.tsv` (1 to 76), every finding of `_src/findings/40-library.tsv`, every owner
decision and every item of `missed.md` section 5 (1 to 40) is in at least one package's notes. The three cross
findings no package lists (XC-02, XC-10, XC-13) name no screen of this phase and are marked `not this phase`, as the
brief asks; XC-08, XC-11 and XC-12 name no screen of this phase either and are marked the same, with what the packages
say of their own screens.
