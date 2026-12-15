# Option C build, phase 4: Library (Results library, Scenarios, Reviews, Saved runs, Publishing), plus three owner decisions on phase 3

Branch `redesign/c-phase4`, cut from `redesign/option-c` at 5ef467a, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE3.md` first; this phase follows their style decision, uses their parts and sits inside
phase 1's frame.

Status: all three waves merged and integrated (jobs merged at cd6cd65); the lead's checks of the whole phase passed (section 5); pull request #84 open into `redesign/option-c`, CI green at 016b824.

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
| jobs | 3 | 8092 | merged (cd6cd65) | the three phase 3 decisions: `Pages/EvaluateSummary.razor` (Running now), `Pages/ModelBenchmark.razor` and `Pages/ModelTune.razor` (off while a recovery job holds the model), `Orchestration/Benchmarking/ScenarioBatches.cs` and any other place that saves an exception's message as a note or reason, the shared cleanup next to `BenchmarkJobResults.PlainReason`; the filter by model on All jobs (`Pages/JobResults.razor`, `Ui/EvidenceBoard.razor` as needed); their tests | `phase4/jobs.md` |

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

Integration after wave 3 (lead): the jobs package was stopped by an account limit after its first code commit
(7d80e5f) and finished by a new worker on Opus from the pushed branch. Merged without conflict. `routes.json`:
`/jobs?model=fake-coder` and `/models/fake-archive/benchmark` (Run benchmark off for the recovery job in `attention`)
moved to `rebuilt`.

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

Each package's section 3 has the full list with reasons. The ones the owner should know:

1. **Saved runs Delete** (owner decision 1). `BenchmarkStore` deletes one benchmark or tuning run file of a model;
   the model, its other runs and scenario jobs stay. The product's other saved-run actions have admin endpoints, so
   Delete has two: `DELETE /api/models/{id}/benchmarks/{runId}` and `DELETE /api/models/{id}/tuning/{runId}` (204, or
   404 with a body), each writing an audit line under the new action `run.delete`, as the page does. The confirmation
   names the run, says what goes with it and, from the ledger, that an active publication stays on Model Almanac
   (withdraw it first) and that Publishing keeps a record pointing at a run that is gone. Publishing lists such a
   record as "no longer saved on this installation", without a link. Delete sits at the end of the run's tab bar
   (the card header was too wide at 1366). `saved.md` 3.
2. **Pair again is one confirmed step** that replaces the credential only after Model Almanac accepts the new
   invitation; Unpair, then pair, would leave the installation unpaired whenever the new invitation is wrong.
   **Unpair** deletes the saved token and a left-over "pending" token for the same portal. Both are audited under one
   new action, `almanac.unpair`. With a credential from the configuration both are absent and the card says why.
   `publishing.md` 3.1-3.3.
3. **Publication words.** One helper, `Ui/PublicationWords.cs`. The Results library reads statuses on arrival (it has
   no other source) and shows Checking, Published, Not published here, Withdrawn, Not checked and the dash. Saved runs
   and Publishing never call Model Almanac on load: their words come from the local ledger, and a status check is the
   user's button. Publishing keeps "Published since …" when unpaired (the Unpair dialog promises it stays published);
   Check and Withdraw are off then, with the reason.
4. **Filters by model**: `benchmarks?model=<id>` and `jobs?model=<id>#all`, each a select beside the page's other
   filters, with a "no runs/jobs of this model" state. The Summary's, Overview's, Benchmark's and Saved runs' links
   use them.
5. **Phase 3 decisions** (jobs package): "Running now" takes its count from `ShellStatus`, the top bar's source, and
   still lists benchmark and tuning runs under it, uncounted, with a tooltip. "Holds" is the service's rule, now in
   one place (`ModelJobService.RecoveryHoldingAsync`); Run benchmark and Start tuning read "Off: <node> needs
   recovery." and the start card's footer links "Recover <job> first.". A job saves `BenchmarkJobResults.PlainCause`
   (a plain sentence) and logs the exception; old records are cleaned when read by `BenchmarkJobResults.Plain` /
   `PlainReason` (stack lines, inner chains and type names dropped), never rewritten.
6. **The demo fakes Model Almanac in every state** (`deploy/demo/portal.pl` on the container's loopback), so the calm
   demo's Publishing shows the destination `127.0.0.1:9900`. `library` uses a configured credential (a saved token
   cannot be written without the master's Data Protection keys); `unpaired` gives the saved-token path by pairing.

## 5. Checks of the whole phase

Run by the lead on the merged tree (59d6490: the jobs merge cd6cd65 plus the `routes.json` change; later commits add only notes and
screenshots), with the demo image built from it on ports 8092 and 8093, loopback only.

| Check | Result |
|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests`, the whole project | 6,640 tests, 6,627 passed, 13 skipped, 0 failed (6,516 at the start of the phase) |
| `check.py --no-others`, all 42 rebuilt routes (phases 1 to 4), 400, 1366 and 1920 px, dark and light | 0 problems in each of: calm, `attention`, `jobs`, `attention,jobs`, `library`, `attention,jobs,library` |
| `contrast.py --no-others`, same routes | 0 under the floor (text nodes: 5,492 / 8,516 / 8,476 / 10,994 / 8,892 / 12,600) |
| `keys.py` | 186 of 186 in each of the six states |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` (`attention`) | the top bar fits at every width (exit 0) |
| `oldpages.py`, the 11 pages nobody rebuilt, against the owner's phase 3 preview (`attention`) | no style change from this phase; the differences are the fleet's data (the old preview had run 27 hours: `fake-reasoner` no longer Starting, so the Activity panel lists one item fewer; Backup's last run; one model dot on Nodes) |

CI (pull request #84): the Linux job failed four times in a row, each time on one different bUnit test that is timing
sensitive on the slower runner; Windows passed each time. Each was fixed in the test, never in what it checks:
`PublishingPageTests.TheLedger_…` (waits for the filter to apply), `ScenarioReviewsPageTests.ABlindVote_…` (waits for
the focus call that runs after the render), `ModelWorkspaceTests.Capabilities_OfAFailedModel_…` (Find and Click inside
`InvokeAsync`), and the two `LogsTests` named in section 1 (the waiting line is checked right after Ask again; the
cancelled stream's close is awaited). The two Logs tests also failed locally about once in ten runs before the fix and
passed 12 of 12 after. CI green at 016b824; the full suite passed locally on that tree (6,640, 0 failed, 13 skipped).

Page height at 1366 x 768 on this phase's routes (KIT rule 1, target 1.00x, up to 1.25x): Saved runs up to 1.21x
(a benchmark's Result tab with the pause banner, `attention,jobs,library`), the Results library up to 1.18x
(`attention,jobs,library`, 10 rows and the banner), `/models/fake-archive/benchmark` 1.14x; the rest 1.00x to
1.10x; at 1920 x 1080 1.00x everywhere. Pages of phase 3 that are taller: `/evaluate` 1.30x and `/benchmark-jobs`
1.42x in `attention,jobs` (eight model rows and the banner; phase 3's layout, unchanged here).

Not checked by the lead: Model Almanac itself (never called; the demo's fake portal answers), a publish or withdraw
that goes through against the fake portal (tests only, as the packages say), the screens on a real fleet.

## 6. Coverage and findings

The list is `phase4/coverage.md`.

## 7. Where the build differs from the design

Each package's section 3 lists every difference with its reason. In short:

- **Left out, the product has no source** (build-common rule 1): a tuning run's search name ("Quick") and "not
  applied", "Where" (node, GPU, runtime) of a tuning run, "read 2 s ago" stamps, "stopped by an admin", the design's
  figure under a ledger row ("39.6 tok/s"), "1 of 6 trials" under a published scenario run, the library's "did not
  answer within 5 s", the library's "Fit the window" page size.
- **Not built**: the Scenarios bar's "3 jobs used it" (no address lists one scenario's jobs; the revision table links
  each job), the unsaved-changes dialog's third button "Save as revision n, then open" (`ConfirmDialog` has two), the
  two blind preview panes scrolling together (sandboxed documents), the line under an output's tabs (a colour rule).
- **Unsaved changes on Scenarios**: Back and Forward leave without a question (enhanced navigation bypasses
  `NavigationLock`; covering it needs a history hook in `shell.js`). Everything else asks.
- **Moved or added**: Saved runs keeps a Checks tab (the old page showed the answers; coverage row 63); Delete sits at
  the end of the tab bar; one preview control for both blind outputs, in the page head (changes.md 5.20 says one);
  the Reviews output picker is a list (the design's later drawing); Scenarios opens the scenario saved last.
- **Words** follow the behaviour: "Tokens" for "Saved tokens", "Paste a single-use invitation from Model Almanac",
  the expected-fields limit is 4,096 characters for the whole object (the code's rule; the design says per value),
  "402" in the Response text tab's pill (the shared `Tabs` prints an int).
- **Dates**: the library, Publishing and Reviews use `UiFormat.ShortDate` ("9 Dec 21:40", XC-09); Saved runs keeps
  `UiFormat.RunTime` like Benchmark and Tune (phase 3 left XC-09's one format for later).

## 8. What is left

- **XC-05 elsewhere**: exception text still reaches backup restore jobs, Backup, Node detail, the model editor and the
  MCP tools (`phase4/jobs.md` section 1). Those are other phases' screens.
- **XC-09**: Saved runs, Benchmark and Tune use `UiFormat.RunTime`; the library, Publishing and Reviews use
  `UiFormat.ShortDate`. One format is left for a later phase.
- **Scenarios' Back and Forward** leave a form with unsaved changes without a question; covering them needs a history
  hook in `shell.js`.
- The library's and Saved runs' result-line helpers repeat about 20 lines; a later phase can share them.
- `Ui/JobTrials.razor:234` can use `ObjectLinks.Review(...)` (same address, one line).
- Other bUnit tests may still be timing sensitive on the Linux runner; four were fixed in this phase (section 5).
