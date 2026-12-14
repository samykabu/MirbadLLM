# Phase 4 package: scenarios

## 1. What it is and where it stands

Evaluate › Scenarios (`/scenarios`, `Pages/Scenarios.razor`, today "Benchmark scenario designer") rebuilt as option C's
`scenarios` screen, with `Ui/ScenarioRubric.razor` as the design's criteria card. Done: built, tested (bUnit), seen in
the browser at 400, 1366 and 1920 px, dark and light, `check.py`, `contrast.py` and `keys.py` clean, screenshots in
this folder. Nothing in orchestration changed.

Files:

- `src/MirbadLLM.Web/Components/Pages/Scenarios.razor` (rewritten), `Scenarios.razor.css` (new, layout only),
  `Scenarios.razor.js` (new, 10 lines: turns enhanced navigation off while the form has unsaved changes, see 3.2)
- `src/MirbadLLM.Web/Components/Ui/ScenarioRubric.razor` (rewritten), `ScenarioRubric.razor.css` (new, layout only)
- `tests/MirbadLLM.UnitTests/Web/ScenariosPageTests.cs` (new, 20 tests)
- `tests/MirbadLLM.UnitTests/Benchmarking/ModelJobServiceTests.cs`: `StudioSavesImageRevisionAndOffersVisionTensorFold`
  rendered the old page by its button words; it now drives the new page (first use › the invoice example › add a PNG ›
  Save as revision 1) and checks the same promise (a revision with an image input is saved). The only file outside
  the package touched.
- Screenshots (1366 dark, `library` demo, "Landing page for a bakery" open): `scenarios-scenarios-1366.png`,
  `-unsaved.png`, `-leave.png` (the unsaved-changes question), `-archive.png`, `-refused.png`.

## 2. What another package may rely on

- Route `/scenarios`, `@attribute [RebuiltPage]`, root `<CPage TestId="scenarios">`. Move `/scenarios` from `others`
  to `rebuilt` in `tools/ui-check/routes.json` (I checked with a copy of the file that does so; the file is unchanged).
- No address carries a scenario; the page opens the scenario saved last. Nothing links into it beyond `/scenarios`.
- `data-testid`s: `scenario-list`, `scenario-row-<id N>`, `scenario-row-new`, `scenario-revisions`,
  `revision-row-<n>`, `revision-open-<n>`, `revision-jobs-<n>`, `scenario-editor`, `scenario-name`, `scenario-id`,
  `scenario-state`, `scenario-new`, `scenario-run`, `scenario-archive`, `scenario-example`, `scenario-brief`,
  `scenario-title`, `scenario-description`, `scenario-prompt`, `scenario-<field>-error`, `scenario-inputs`,
  `inputs-count`, `inputs-empty`, `input-row-<name>`, `input-remove-<name>`, `input-picker`, `input-picker-why`,
  `input-picked`, `input-pdf-mode`, `input-page`, `input-range`, `input-add`, `input-clear`, `input-error`,
  `scenario-expected`, `scenario-expected-json`, `scenario-rubric`, `rubric-count`, `rubric-preset`, `rubric-add`,
  `rubric-row-<n>`, `rubric-remove-<n>`, `rubric-empty`, `rubric-error`, `scenario-savebar`, `scenario-changes`,
  `scenario-save`, `scenario-save-why`, `scenario-discard`, `scenario-save-result`, `scenario-run-after-save`,
  dialogs `scenario-leave-dialog`, `scenario-archive-dialog`, `scenario-example-dialog` (each with `-confirm`,
  `-cancel`), first use `scenarios-empty`, `scenarios-first-new`, `scenarios-first-example`, `scenarios-error`,
  `scenarios-read-again`, `scenarios-stamp`. The old page had no `data-testid`.
- `ScenarioRubric`: `Value`, `ValueChanged`, new `Error` (a plain sentence shown under the table); constants
  `ScenarioRubric.Max` (8), `NameMax` (80), `TextMax` (200). Only Scenarios uses it.
- `Scenarios.Problems/ExpectedProblem/RubricProblem/AddPrecheck/AddProblem/ReadAs` are `internal static` helpers for
  the tests; nothing else should call them.

## 3. Decisions and differences from the design

### 3.1 The jobs that used a revision (5.9, BT-09)

A job records the revisions it runs in its plan: `ScenarioJob.Plan.Revisions` (`ScenarioBatches.cs:6,11`). The page
reads the job records once on load (`BenchmarkStore.ScenarioJobsAsync`, one small JSON per job, no outputs) and lists,
per revision, each job that planned it as a link to the job (`ObjectLinks.Job`), named by its start time
(`UiFormat.ShortDate`), newest first; "not run" when none. A job that planned the revision counts even if it stopped
before reaching it (the plan is what the job stores). Runs saved before jobs existed (an execution with no job record)
are not counted: they have no job to open. The list row's "last run" is the newest such job.

Not built: the scenario bar's "3 jobs used it" button. No address lists the jobs of one scenario (All jobs has no
filter by scenario), so the link would open every job under a count that names only some; the revision table carries
the same jobs, each one a link.

### 3.2 Unsaved edits (5.10): what is covered, exactly

The form compares itself with the revision it was opened from (title, description, prompt, input files, expected
fields, criteria; a picked file not yet added also counts). While it differs:

- Opening another scenario (list), another revision (table) or a new form (New scenario) asks first: "<name> has n
  unsaved changes", the fields that changed, "Stay and keep editing" / "Discard and open". Covered by tests.
- Loading the example always asks (5.12) and says the form is replaced when it has changes.
- Archive always asks and its dialog names the unsaved changes as lost.
- A navigation made through Blazor's `NavigationManager` is held by `NavigationLock` and gets the same question with
  "Discard and leave". Covered by a test.
- A link of the console's two bars: the app uses per-page interactivity, so those links go through enhanced
  navigation, which `NavigationLock` does not see (checked in the browser: the page left silently). While the form
  has changes, `Scenarios.razor.js` puts `data-enhance-nav="false"` on `<body>`; the link then loads its page in full
  and the browser asks its own question (beforeunload). Seen in the browser: dirty › click "Reviews" › the browser
  asked, dismissing kept the form; a clean form leaves without a question; Discard removes the attribute.
- Reload, closing the tab, typing an address: the browser's own question (`ConfirmExternalNavigation`). Seen.
- **Not covered: the browser's Back and Forward buttons.** Enhanced navigation handles them without unloading the page
  and without `NavigationLock`; seen in the browser: Back leaves with no question. Covering it needs a history hook
  in `shell.js` (lead's file) or global interactivity.

The browser decides the words of its own question; the page's question is used wherever Blazor lets the page ask.
The design's third button "Save as revision 4, then open" is not built: `ConfirmDialog` has two buttons, and a save
from inside the dialog would need its refusals shown there. Save from the save bar, then open.

### 3.3 Save (5.13, 5.14, XC-04, XC-06)

- The save bar shows while the form has changes, on a new form, and after a save or a refusal (it is gone on a clean,
  saved form, as in the design's "No changes" state). It says what changed and the revision a save adds.
- Save is off with its reason printed beside it (`ActionButton.DisabledReason`): a picked file not added ("Add
  <file> under Input files, or clear it"), a file being read, and a new form whose brief is not filled in. On a saved
  scenario Save is on, so emptying a field gives the refused state.
- A refused save: the page checks the form against the store's own rules first (`Problems`, mirroring
  `SaveReviewedRevisionAsync`, `ValidateExpected`, `ValidateRubric`), marks each field (`c-is-invalid`,
  `aria-invalid`, `aria-describedby` to its message), moves the focus to the first one, and the save bar says "Not
  saved: n fields need a fix. Title, … Your changes are kept." The design's field names are links; here the focus
  moves to the first field (a hash link would leave the page under `<base href="/">`). A refusal the page did not
  foresee (store backstop) or a disk failure gets a plain sentence; the framework's text never shows.
- Success: "Revision n saved at 14:22 · e03b77c1. Jobs that already ran keep revision n-1." beside a "Run in a suite"
  link; the form stays on the scenario, now on the new revision.

### 3.4 Limits (5.15, missed 17): each figure from the code

Title 90, description 400, prompt 7,000 with a live count in each label (`Scenarios.cs:76`); 4 files and distinct
names (`:79`) as "n of 4" and the card note, the picker off at 4 with the reason; 4 MiB (`ScenarioInputs.MaxBytes`)
in the note and the picker label; a portable name up to 96 characters as the picker's hint (`ValidName`); page 1 to
10,000 (`:83`); up to 4,096 cells (`:129`); the range field keeps the code's 150-character limit as `maxlength` (not
printed); expected fields: "1 to 32 named fields · 4,096 characters at most" in the label and "A field name is up to
80 characters" in the hint (`:41-44`). The design and missed.md 17 say each *value* may be 4,096 characters; the code
limits the whole object to 4,096, so the page says that. Criteria: "n of 8", 80 and 200 under the column names
(`ScenarioReviews.cs:23-26`). `ThePrintedLimits_AreTheStoresLimits` saves at each limit and checks the store refuses
one past it, so a change in the store fails the test.

### 3.5 Other differences and choices

- The page opens the scenario saved last (the old page opened an empty "New scenario"). The design draws a scenario
  open; nothing is saved by opening.
- The built-in scenarios (written by the master at start) are in the list like any other and can be archived, as
  today. They are dated the container's start, so in the demo they sit at the top.
- The revision's short id is the first 8 hex digits of its id. The demo's fixed ids start with zeros, so the demo
  shows "revision 3 · 00000000"; real ids are random.
- Input files read as: Document text, Rendered image (vision models), Worksheet, Document (DOCX), Image; selection
  "page n", the range, or "whole file".
- Adding a file: the page says count, duplicate name, size and name refusals itself before reading; the product's
  own sentences from `ScenarioInputs` pass through ("Cannot read this PDF page. Check the page number and password
  protection."); a framework exception (a broken DOCX/XLSX fails in the zip reader) becomes "the file could not be
  read…"; a file the browser lost reads "Pick it again". A refused file stays picked so the page or range can be fixed.
- The file picker stays in the page (hidden) while a file is picked: Blazor reads the file from that element when it
  is added. Replacing it (as a first cut did) crashed the circuit on Add input; seen and fixed.
- Removing an input file or a criterion is reported by a toast (the row is gone); adding a file too.
- The phone layout of the criteria follows the design (head hidden, each criterion a block of four inputs).

## 4. Coverage

Rows of `_src/cov/40-library.tsv` by line number. "test" names a test in `ScenariosPageTests` unless said otherwise.

| Line | Row | State | How checked |
|---|---|---|---|
| 17 | title, back link, subtitle | met | Title "Scenarios" (test IsARebuiltPage…); sub-menu entry seen at 1366; the subtitle's sense is the first-use text (test FirstUse…) |
| 18 | status message at the top for every outcome | met | outcome in the save bar (tests Save_Adds…, ARefusedSave…), under the field (ARefusedSave…), add-file error under the picked file (seen), toasts for add/remove (read in code, seen) |
| 19 | Revision select of every revision of every scenario | met | list + revisions table with jobs (tests IsARebuilt…, RevisionsAreNumbered…); asks first (UnsavedEdits…) |
| 20 | Use invoice extraction preset | met | "Load the invoice example…" and "Start from the invoice example", dialog (TheExample…, FirstUse…, studio test) |
| 21 | Title/Description/Prompt limits, required | met | live counts seen; required: ARefusedSave…, TheFieldChecks…; limits: ThePrintedLimits… |
| 22 | attachments note | met | "n of 4", "4 MiB each · distinct names", "kept private with the revision" (seen; APickedFile… checks the count) |
| 23 | file picker, off while adding | met | picker with types and size in the label; off at 4 files or while reading, with the reason (read in code; seen) |
| 24 | PDF: Read as, Page | met | seen in the browser with a picked PDF (both fields in a row, "1 to 10,000") |
| 25 | XLSX range | met | seen with a picked XLSX ("Worksheet and range", "up to 4,096 cells"); a broken XLSX gives the plain sentence, not the zip reader's text (seen) |
| 26 | Add input, message | met | APickedFile… (row added); the message is a toast "Input added: … Save a revision to use it." (seen) |
| 27 | input list with Remove | met | table File / Read as / Selection / Remove (APickedFile…, InputModes_AreWords) |
| 28 | rubric intro | met | "n of 8" and the note (TheRubric…; seen) |
| 29 | per-criterion inputs and Remove | met | table row per criterion, limits under the column names (seen; TheRubric… checks the remove name) |
| 30 | Add criterion off at 8, game rubric when empty | met | TheRubric… |
| 31 | Expected answer fields and its explanation | met | label limits, hint, JSON error under the field (ARefusedSave…, TheFieldChecks…) |
| 32 | files-in-JSON note | met | Brief card footer (seen) |
| 33 | Save private revision, off with no reason | met | ABlankNewForm…, APickedFile… (reasons), Save_Adds… (outcome) |
| 34 | Archive preset (no question) | met | Archive… asks and names revisions, kept, lost, cannot be undone (Archive_AsksFirst…); seen |
| 35 | Open job runner | met | "Run in a suite" in the scenario bar and after a save (Save_Adds… checks the link) |

Findings:

| Finding | State | How checked |
|---|---|---|
| BT-09 (40-library.tsv:4) | met | list, numbered revisions with jobs, unsaved question (tests RevisionsAreNumbered…, UnsavedEdits…, LeavingThePage…); Back/Forward not covered (3.2) |
| SD-01 (40-library.tsv:10) | met | Archive_AsksFirst…; seen (`-archive.png`) |
| XC-03 (00-cross.tsv:3), my part | met | Archive and the example ask first (tests) |
| XC-04 (:4), my part | met | outcome in the save bar, stays on the scenario; first refused field gets the focus (tests); links replaced by the focus (3.3) |
| XC-06 (:6), my part | met | Save, the picker and Add criterion off only with a visible reason; check.py "dead" clean |
| XC-09 (:9), my part | met | kit fields, table, dialogs, state badges; dates `UiFormat.ShortDate` (seen "9 Dec 10:30") |
| XC-01, XC-05, XC-08, XC-11, XC-12 (every screen) | met | sub-menu place (seen); plain failure text, no exception text (tests AddingAFile…, read in code); height below; check.py "wide" clean at 1366/1920, units in column heads; states are icon + word |

missed.md section 5: 1 and 11 (archive cannot be undone here, suites) met (Archive test); 2 (example starts a new
scenario, names what starts empty) met (TheExample…); 16 (empty field marked) met; 17 (limits) met, with the
per-value difference in 3.4; 18 (mode words) met; 19 (reason beside Save) met.

Height (KIT rule 1, 1366x768): 1.00x for the scenario that opens first in the demo (no criteria); 1.07x (818 px) for
"Landing page for a bakery" with three criteria; 1.14x (876) with the save bar; 1.19x (914) with a refused save and two
field messages. 1920x1080: 1.00x. The editor needs the height when a scenario has criteria; the save bar is sticky.

Checks run (container `mirbadllm-p4-scenarios` on 8093, with a copy of `routes.json` that has `/scenarios` in
`rebuilt`): `check.py --only scenarios --no-others` and `contrast.py` with `DEMO_STATES=library`, calm (no state),
`attention` and `library,jobs`: 0 problems, 0 under the contrast floor each time (check.py opens the Archive dialog
and closes it with Esc; nothing changed). `keys.py`: 186 of 186. Playwright: 400/1366/1920, dark and light; the
keyboard through the page (sub-menu › New scenario › list rows › Run in a suite › Archive… › fields › rubric buttons;
Enter opens a row, Enter on another row with changes opens the question with focus on "Stay and keep editing", Esc
keeps the form); the dirty, leave, archive, refused, new, example and picked-PDF states.

## 5. For the lead

- Move `/scenarios` to `rebuilt` in `routes.json`.
- No `c.css` rule wanted.
- `Scenarios.razor.js` is a page-owned module (like `Logs.razor.js`); it only sets and clears `data-enhance-nav` on
  `<body>`. If the lead prefers one place for "hold the page while a form has changes" (Model settings may need the
  same), it belongs in `shell.js` with a history hook that would also cover Back and Forward.
- Last full run on this branch (9611741 code): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings 0 errors;
  `dotnet test tests/MirbadLLM.UnitTests` 6,597 total, 6,584 passed, 13 skipped, 0 failed. An earlier full run here
  had `LogsTests.LeavingThePage_ClosesItsStream` fail (not in this package; it passed in the last run, so it looks
  flaky).
