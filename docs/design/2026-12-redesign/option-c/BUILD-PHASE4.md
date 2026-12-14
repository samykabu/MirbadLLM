# Option C build, phase 4: Library (Results library, Scenarios, Reviews, Saved runs, Publishing), plus three owner decisions on phase 3

Branch `redesign/c-phase4`, cut from `redesign/option-c` at 5ef467a, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE3.md` first; this phase follows their style decision, uses their parts and sits inside
phase 1's frame.

Status: waves 1 and 2 merged and integrated; wave 3 (jobs) running.

## 1. Plan and where it stands

Scope: `changes.md` section 5, every row of `_src/cov/40-library.tsv` (76) and `_src/findings/40-library.tsv` (10),
the rows of `_src/findings/00-cross.tsv` that name these screens, `missed.md` section 5, and the owner decisions of
`work/briefs/build-phase4.md`:

- Saved runs gets **Delete** (overrides changes.md 5.31): new backend work in the product's own store, a confirmation
  that names the run and what goes with it (its trials; whether it was published, and that the publication ledger
  keeps a record pointing at a run that is gone, said in words), audited like the other destructive actions.
- Publishing gets **Pair again…** and **Unpair…**, each with a confirmation (5.35).
- **A run id in the Saved runs address** (5.30, NAV-05): `benchmark-history/<model>?run=<run id>`.
- **Two more publication words** on the Results library: "Not checked" and a dash (5.5).
- **A filter by model** on All jobs (`/jobs#all`) and on the Results library (NAV-01, NAV-04).
- Phase 3 decisions: the Summary's "Running now" counts jobs only; Start tuning and Run benchmark are off with the
  reason and a link to the job while a recovery job holds the model; no exception message reaches a page or a saved
  job note (a plain sentence is saved, the exception goes to the server log, old records are cleaned through one
  shared helper).

Packages, as in phases 1 to 3. Each has its own branch `redesign/c-phase4-<name>` and worktree `work/c-p4-<name>`,
writes its notes to `phase4/<name>.md` and is merged into `redesign/c-phase4` by the lead. The rules every package
worker follows are `work/briefs/phase4-package-common.md` (outside the repository, next to the phase briefs). Workers
run on Opus, at most three at a time, in the foreground.

Three waves. Wave 1 builds what the others stand on: the demo state that fills the library, Saved runs (the run
address, Delete, the option C publish and withdraw on the page) and Publishing (pairing, Unpair, the ledger list).
Wave 2 builds the Results library (it links to Saved runs' run address and reads the publication words), Scenarios
and Reviews on the demo's scenarios. Wave 3 makes the three phase 3 decisions and the filter by model on All jobs,
in the job pages wave 2 does not touch.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | — | done (this commit) | this file, `tools/ui-check/*`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), `Ui/ObjectLinks.cs` (`Run` now carries `?run=`), `Ui/PublicationWords.cs` (new, the publication vocabulary), `phase4/coverage.md` | this file |
| demo | 1 | 8092 | merged (c151409) | `deploy/demo/*`, `deploy/Dockerfile` (demo stage only, if needed), `tools/ui-check/preview.sh` and `.ps1`, `tools/ui-check/README.md` (its demo part), `tests/.../Deploy/DeployArtifactsTests*.cs` (demo tests) | `phase4/demo.md` |
| saved | 1 | 8093 | merged (f6740c1) | `Pages/SavedRuns.razor` and `.css`, the delete of a saved run in `Orchestration/Benchmarking/BenchmarkStore.cs` (and an admin endpoint only if other saved-run actions have one), `Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor` (their option C form on Saved runs), `Ui/BenchmarkResultView.razor` only as Saved runs needs it, their tests | `phase4/saved.md` |
| publishing | 1 | 8094 | merged (5a2824f) | `Pages/AlmanacSettings.razor` and `.css`, `Orchestration/Benchmarking/AlmanacPublisher.cs` (Unpair, Pair again), `PublicationLedger.cs` and `Web/.../PublicationLedgerUi*` (reading the list), their tests | `phase4/publishing.md` |
| library | 2 | 8092 | merged (108314a) | `Pages/BenchmarkLibrary.razor` and `.css`, its tests | `phase4/library.md` |
| scenarios | 2 | 8093 | merged (066cff0) | `Pages/Scenarios.razor` and `.css`, `Ui/ScenarioRubric.razor`, the parts only it uses, their tests | `phase4/scenarios.md` |
| reviews | 2 | 8094 | merged (19f3d6d) | `Pages/ScenarioReviews.razor` and `.css`, `Ui/ReviewOutput.razor`, `Ui/TrialReviewSummary.razor` (only as Reviews needs it; the job page uses it too), their tests | `phase4/reviews.md` |
| jobs | 3 | 8092 | running | the three phase 3 decisions: `Pages/EvaluateSummary.razor` (Running now), `Pages/ModelBenchmark.razor` and `Pages/ModelTune.razor` (off while a recovery job holds the model), `Orchestration/Benchmarking/ScenarioBatches.cs` and any other place that saves an exception's message as a note or reason, the shared cleanup next to `BenchmarkJobResults.PlainReason`; the filter by model on All jobs (`Pages/JobResults.razor`, `Ui/EvidenceBoard.razor` as needed); their tests | `phase4/jobs.md` |

Integration after wave 1 (lead): both saved and publishing added `AlmanacPublisher.PublicationLink(Guid)`; one is
kept. The withdraw dialog of `Ui/AlmanacWithdrawal.razor` said "you can publish again as a new record"; it now says
Model Almanac can refuse to publish the run again, as Publishing's dialog and missed.md 5 item 4 do.
`UiFormat.ShortDate` ("9 Dec 21:40", the year when not this year) is the library's date (XC-09, RV-04), moved from
Publishing so wave 2 uses the same; Saved runs keeps `UiFormat.RunTime` like Benchmark and Tune (phase 3 left XC-09's
one format for later). `routes.json`: `/benchmark-history`, `/benchmark-history/fake-coder`, two run addresses of the
`library` demo, `/benchmark-history/fake-retired` (a removed model) and `/almanac-publisher` moved to `rebuilt`.

Integration after wave 2 (lead): `ObjectLinks` conflict (library added `ResultsLibrary`, reviews added `Review`;
both kept). `check.py` skips a disabled switch when pressing switches (library; a disabled switch still needs its
visible reason). `routes.json`: `/benchmarks`, `/benchmarks?model=fake-coder`, `/scenarios`, `/scenario-reviews`, the
three review addresses of the `library` demo and one of a trial that does not exist moved to `rebuilt`. A Logs test
(`LogsTests.LeavingThePage_ClosesItsStream`, `…AnOpenStreamWithNoLine…`) failed once in three full runs (lead,
scenarios, reviews) and passed on its own each time; not a file of this phase.

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address,
with a test), `Program.cs` (an endpoint or a service registration), the audit service (one new action name).
Pages of later phases keep working and keep their look: a part shared with them draws option C only inside `CPage` or
`CScope` (BUILD-PHASE0 section 2).

## 2. Routes

Today's routes stay. Rebuilt in this phase and moved to `rebuilt` in `tools/ui-check/routes.json` by the lead when
the package is merged: `/benchmarks`, `/scenarios`, `/scenario-reviews`, `/benchmark-history`,
`/benchmark-history/fake-coder`, a run address `/benchmark-history/fake-coder?run=<id>` from the demo, `/almanac-publisher`.

## 3. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE3 section 3 still hold (scope, rebuilt pages, hooks, the model header, `ObjectLinks`, job
addresses, demo states).

1. **The run address.** `ObjectLinks.Run(modelId, runId)` is `benchmark-history/<model>?run=<run id>` (changed by the
   lead before wave 1; every caller already uses it). Saved runs selects that run on arrival, whether it is a
   benchmark or a tuning run, and says so plainly when the id names no run of the model (removed, or deleted). A tab
   of the selected run is `#<tab>` (`#result`, `#publish`), as BUILD-PHASE2 section 1's hook opens it.
2. **The publication words (spine).** One helper, `Ui/PublicationWords.cs`: `PublicationWords.Of(PublicationState)`
   gives the `StateWord` (word, tone, icon) of Checking, Published, Not published here, Withdrawn, Not checked (Model
   Almanac did not answer) and a dash (no publisher credential); `PublicationWords.Reason(state)` the one line that
   says why for the last two. Saved runs, the Results library, Publishing and the job pages use it with
   `<StateBadge Text=… Tone=… Icon=…>`. A package that needs a change to it lists the change in its notes.
3. **Delete (saved).** `BenchmarkStore` deletes one saved benchmark or tuning run of a model. The confirmation names
   the run, says that its trials and figures go with it, and, when the ledger holds a publication for it, says that
   the publication stays on Model Almanac (withdraw it first to take it down) and that Publishing keeps its record.
   The page then shows the run gone (the row is gone, an outcome says so). Audited as the other destructive actions
   are. Nothing deletes on load.
4. **Pairing (publishing).** `AlmanacPublisher` gains an Unpair (deletes the saved token the credential lives in) and
   Pair again (Unpair, then pair with a new invitation, in one confirmed step or two; the publishing package decides
   and writes why). With a credential from the configuration both are absent and the card says why. The ledger list
   reads `PublicationLedger`; Check status and Withdraw use the existing calls.
5. **Model Almanac is never called** from a test, a check or the demo. The demo fakes it (demo package, section 2 of
   its notes says how); no real credential is touched.
6. **Demo state `library` (demo, merged).** `DEMO_STATES=library`, alone or with `attention` and `jobs`; `unpaired`
   (no credential: pair on the page against the fake portal to get a saved token) and `noportal` (no portal origin).
   A fake Model Almanac (`deploy/demo/portal.pl`) answers on `http://127.0.0.1:9900` inside the container in every
   demo state, so nothing reaches the real portal. `library` makes saved runs with fixed ids on `fake-coder`,
   `fake-assistant` and the removed model `fake-retired` (Published, Withdrawn, Not published here, Not checked),
   five scenarios (three revisions with review criteria, a PDF with expected fields, a sheet, an archived one, an image
   brief), two finished review jobs (`…d4b001`, `…d4b002`) with an HTML, a text and an image output, a saved rating
   and a blind preference. Every id and address: `phase4/demo.md` section 2.
7. **Filters by model.** The Results library filters by model with `benchmarks?model=<id>` (library); All jobs with
   `jobs?model=<id>#all` (jobs). Each package adds its address to `ObjectLinks` with a test, and the Summary's and
   the model pages' "n jobs" / "Scenario results" links use them (jobs package, wave 3).

## 4. Decisions

Filled in as the packages land.

## 5. Checks of the whole phase

Filled in at the end.

## 6. Coverage and findings

The list is `phase4/coverage.md`.

## 7. Where the build differs from the design

Filled in as the packages land.

## 8. What is left

Filled in at the end.
