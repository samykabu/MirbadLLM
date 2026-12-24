# Option C build, phase 3: Evaluate (a model's Benchmark and Tune, Run a suite, the Evidence Board, the failed job, the Summary)

Branch `redesign/c-phase3`, cut from `redesign/option-c` at c1cf8d2, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md`, `BUILD-PHASE1.md` and `BUILD-PHASE2.md` first; this phase follows their style decision, uses
their parts, sits inside phase 1's frame and keeps phase 2's model header on Benchmark and Tune.

Status: all six packages merged and integrated; checks of the whole phase in section 5; pull request into
`redesign/option-c` (section 8). Section 1 is kept current by the lead.

## 1. Plan and where it stands

Scope: `changes.md` section 4, every row of `_src/cov/30-evaluate.tsv` (147) and `_src/findings/30-evaluate.tsv`
(45), the rows of `_src/findings/00-cross.tsv` that name these screens, `missed.md` section 4. Status words:
`_work/progress/30-evaluate.md` (lead's worktree only).

The work is split into packages, as in phases 1 and 2. Each package has its own branch `redesign/c-phase3-<name>`
and worktree `work/c-p3-<name>`, writes its notes to `phase3/<name>.md` and is merged into `redesign/c-phase3` by
the lead. The rules every package worker follows are `work/briefs/phase3-package-common.md` (outside the
repository, next to the phase briefs). Workers run on Opus, at most three at a time, in the foreground.

Two waves. Wave 1 builds what wave 2 stands on: the demo states (finished, failed and baseline-only jobs, saved
benchmark and tuning runs), the shared job dialogs (start, progress, publish) and the runner. Wave 2 builds the
Evidence Board on the demo's jobs, Tune on wave 1's dialogs, and the Summary on both.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | 8095 | done | this file, `tools/ui-check/*`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*` (except the Summary entry, below), the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), `phase3/coverage.md` | this file |
| demo | 1 | 8092 | merged (d0ce217) | `deploy/demo/*`, `tools/ui-check/preview.sh` and `.ps1`, `tools/ui-check/README.md` (its demo part), `tests/.../Deploy/DeployArtifactsTests*.cs` (demo tests) | `phase3/demo.md` |
| bench | 1 | 8093 | merged (44c3368) | `Pages/ModelBenchmark.razor` and `.css`, `Ui/StartJobDialog.razor`, `Ui/JobProgressPanel.razor`, `Ui/BenchmarkResultView.razor`, `Ui/BenchmarkCompare.razor`, `Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, `Ui/ColumnHelp.razor`, `Ui/BarList.razor`, their tests | `phase3/bench.md` |
| runner | 1 | 8094 | merged (9d2b9d5) | `Pages/BenchmarkJobs.razor` and `.css`, its tests | `phase3/runner.md` |
| evidence | 2 | 8092 | merged | `Pages/JobResults.razor` and `.css` (the job, the failed job, All jobs), `Ui/EvidenceBoard.razor`, `Ui/SuiteBaselineResults.razor`, `Ui/ScenarioShare.razor`, `Ui/TrialReviewSummary.razor`, `Ui/ScenarioExecutions.razor`, the re-run of part of a job, their tests | `phase3/evidence.md` |
| tune | 2 | 8093 | merged | `Pages/ModelTune.razor` and `.css`, the tuning parts it alone uses, the option C form of `Ui/ApplyChangesDialog.razor` it needs, their tests | `phase3/tune.md` |
| summary | 2 | 8094 | merged | the new Summary page (`/evaluate`), its entry in `Layout/NavMap.cs` and the Evaluate goal's link, their tests | `phase3/summary.md` |

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address,
with a test), `Ui/ModelHeader.razor` (bench and tune: the tab's state words), `Ui/ApplyChangesDialog.razor` (tune).
Phase 4's pages (Saved runs, Results library, Scenarios, Reviews, Publishing) keep working and keep their look: a
part they share (`BenchmarkResultView`, `AlmanacSubmit`, `AlmanacWithdrawal`) draws option C only inside `CPage` or
`CScope`, as BUILD-PHASE0 section 2 says.

History: the lead session of 13 Dec 2026 wrote this plan and ran both waves; it was stopped by an account limit while
wave 2 ran, leaving unchecked WIP commits on evidence and tune and no notes for summary. The second lead session
(14 Dec) ran one Opus worker per wave 2 package to check and finish it (tune's WIP had a bug: the node was never read
when the first render was the loading card; fixed in b0306f7), committed summary's notes from its worker's report
(that worker's harness refused the .md file), merged the three packages and integrated (below).

Integration after wave 1 (lead): `/models/fake-coder/benchmark` and `/benchmark-jobs` moved to `rebuilt`; `c.css`
gives a failed or running step its mark when the step is a link (the runner's stepper); `ObjectLinks.AllJobs` and
`ObjectLinks.EvaluateSummary` added for wave 2. Hand-over from the runner to the evidence package (`runner.md`): the
job page does not yet show the scenario's base prompt, the note of a Failed, Cancelled or Partial execution, and the
per-field Match / Mismatch list of a trial, so the runner keeps them behind "Execution records" until it does.

Integration after wave 2 (lead, 572d573): the evidence package built those three parts and removed the runner's
drawer; Run a suite reads an interrupted job's restoration as Not verified and its state as Interrupted in the failed
tone, as the job page (`JobWords`) and the design do, and the Summary uses the same tone; a failed trial's saved
"HTTP nnn: {json}" error shows the body's own message (`BenchmarkJobResults.PlainReason`, XC-05); Run a suite's All
jobs links open `jobs#all`; the old `.jobs-workspace` hook left `shell.js`; the Overview's Last benchmark table (phase 2)
lets its column names wrap, because with the `jobs` demo's saved runs it scrolled sideways in the narrow card of a
model on two nodes; `/models/fake-coder/tune`, `/models/fake-archive/tune`, `/jobs` and the five demo job addresses
moved to `rebuilt`. Merge conflict: `ShellMarkupTests.cs` (both packages added a test at the same place; both kept).

## 2. Routes

Today's routes stay. New: `/evaluate`, the Summary (Evaluate › Summary), which becomes the Evaluate goal's link
(summary package). Rebuilt in this phase and moved to `rebuilt` in `tools/ui-check/routes.json` by the lead when
the package is merged: `/models/fake-coder/benchmark`, `/models/fake-coder/tune`, `/benchmark-jobs`, `/jobs`, the
demo's jobs as `/jobs?job=<id>`, `/evaluate`.

## 3. Contracts between the packages

BUILD-PHASE1 section 3 and BUILD-PHASE2 section 3 still hold (scope, rebuilt pages, hooks, the model header, the
lifecycle dialogs, `ObjectLinks`, shared files).

1. **Start and progress of a model's job (bench).** `StartJobDialog` and `JobProgressPanel` keep the parameters
   Benchmark and Tune pass today and draw option C inside `CPage`. The dialog names the node that pauses and the
   models that answer 503 there, and says the other nodes keep serving (changes.md 4.2); its GPU check's Services
   link opens the busy node (4.3). The panel's Cancel asks first and cancels only the page's own kind of job (4.1).
   The bench package writes in `phase3/bench.md` the parameters the tune package passes.
2. **Publish and withdraw (bench).** `AlmanacSubmit` and `AlmanacWithdrawal` act through dialogs inside `CPage` or
   `CScope` (4.6, 4.23); on Saved runs (not rebuilt) they look and act as today until phase 4. The evidence
   package's share dialog uses them.
3. **Job addresses.** A job opens with `ObjectLinks.Job(id)`; a tab of the job is `#<tab>` (BUILD-PHASE2: a link
   to `#name` opens the tab `tab-<name>`). Fixed by the lead after wave 1: the tabs are `trials`, `compare`,
   `outputs`, `baseline`, `all` and, on a failed job, `failed`; the "What to do next" card of a job that needs
   recovery has the id `recover` (`ObjectLinks.JobRecover(id)`, used by the runner); every job is
   `ObjectLinks.AllJobs` (`jobs#all`). The Summary is `ObjectLinks.EvaluateSummary` (`evaluate`).
4. **Job history has one home** (4.16): the "All jobs" tab of the Evidence Board (evidence). The runner lists
   current jobs only (runner). The runner stops drawing `ScenarioExecutions` only for what the job page shows;
   the evidence package moves the rest to the job page.
5. **One count of jobs.** Running jobs and jobs that need recovery come from `FleetStatus` / `JobRecoveryWatch`;
   the top bar, Activity and the Summary agree (build-phase3 item 3).
6. **Demo states (demo).** The words and what each shows are in `phase3/demo.md` section 2. `jobs` (with the calm
   fleet or `attention`) adds four finished jobs with fixed ids: Completed `00000000000000000000000000d3b001`,
   Failed `…d3b002`, Baseline only `…d3b003`, Cancelled `…d3b004` (address `/jobs?job=<id>`), two saved benchmark
   runs and a failed one on `fake-coder`, and a finished tuning run on `fake-coder` (no winner: the fake runtime
   makes no tool calls). `running` keeps a tuning run of `fake-coder` going. `attention` keeps its job that needs
   recovery, `…d3a001`.

## 4. Decisions

Each package's decisions are in section 3 of its notes. Those that concern the phase as a whole:

1. **No counts on the Benchmark and Tune tabs** (phase 2 decision 3 kept, build-phase3 item 2). A count needs every
   run file of the model read on each page of the model; none is cheap from what the product stores (bench decision 3,
   tune decision 6).
2. **One count of jobs.** The top bar's Evaluate number = jobs with a live runner + jobs that need recovery
   (`FleetStatus` / `JobRecoveryWatch`). Run a suite's "N running or queued", Activity and the Summary's recovery lines
   read the same sources; a test renders the Summary beside the top bar and checks the sum. The Summary's "Running now"
   card also lists single-model benchmark and tuning runs, as Activity does, so its count can be higher than the top
   bar's (owner decision 1, section 8).
3. **Job history has one home**: the "All jobs" tab of the job page (`jobs#all`). Run a suite lists current jobs only;
   the Summary links to All jobs and does not draw the design's "Latest jobs" table.
4. **One word per job state** (`Ui/JobWords.cs`): an interrupted job is Interrupted (failed tone) and its restoration
   "Not verified" with "Check <node>" (changes.md 4.24), on the job page, in Run a suite and on the Summary.
5. **Nothing acts on load.** Start, Cancel, Retry, Re-run and Queue keep the product's calls and ask first; the demo's
   jobs and runs were the same before and after every `check.py` run, which opens each dialog and closes it.
6. **Re-run** of part of a job queues the same plan for the deployments with a trial without a result (a
   `ScenarioPlan` cannot name single trials); evidence decision 3.
7. **A failed trial's reason** shows the runtime's own message, not its raw response body; the saved record keeps the
   raw text.

## 5. Checks of the whole phase

Run on the merged tree with the demo image built from it, on loopback (ports 8092-8095; the owner's preview on 8090 was
left running until the end). Each package's own checks are in section 6 of its notes.

| Check | Tree | Result |
|---|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | 8a30edb | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests`, the whole project | 0e1e1ab + integration (before 572d573) | 6,507 tests, 0 failed, 13 skipped |
| the same | 572d573 | 6,516 tests, 0 failed, 13 skipped |
| the same | 8a30edb | 6,516 tests, 0 failed, 13 skipped |
| `check.py`, all 26 rebuilt routes, 400 / 1366 / 1920, dark and light, tabs pressed, dialogs opened | 572d573 | 0 problems in calm, `jobs`, `running`, `attention,jobs` |
| `contrast.py`, same routes | 572d573 | 0 under the floor (4,252 / 5,850 / 5,358 / 7,802 text nodes) |
| `keys.py` | 572d573 | 186 of 186 in each of the four states |
| `check.py` and `contrast.py` on `/jobs`, the five job addresses, `/benchmark-jobs`, `/evaluate` | 8a30edb | 0 problems, 0 under the floor, in `jobs` and `attention,jobs` |
| `oldpages.py --root .page`, Saved runs, Results library, Scenarios, Reviews, Publishing, Add model, Model settings, Nodes, Services; phase 2 preview (8090, `attention`) against this tree (`attention`) | 8a30edb | same structure and styles, except Nodes: one model dot and one list differ, from the two fleets' data (the 8090 preview had run 16 h; no Nodes file changed in this phase) |
| Nothing acted on load | 572d573 | the demo's jobs and runs were the same after every `check.py` run (it opens the Cancel, Retry, Re-run, Start and Apply dialogs and closes them with Esc) |

The first full `check.py` (before 572d573) found one problem: the Overview's Last benchmark table (phase 2) scrolled
sideways in the narrow card with the `jobs` demo's saved runs; fixed in 572d573.

Height at 1366 (KIT rule 1, `attention,jobs`, the tallest state): Benchmark 831 (1.08x), Tune 883 (1.15x), Run a suite
959 (1.25x), the job pages 768 to 835 (up to 1.09x), All jobs 768, the Summary 998 (1.30x: the pause banner and eight
model rows; 768 in the calm fleet, `jobs` and `running`). The Overview of phase 1 (`/`) is 1,458 (1.90x) in this
state; it is not a page of this phase.

Screenshots of each rebuilt screen at 1366 dark, next to its design: `phase3/lead-<screen>-1366.png` and
`phase3/design-<screen>-1366.png` (the design's own screenshot, copied from `_work/shots-c`).

## 6. Coverage and findings

The list is `phase3/coverage.md`.

## 7. Where the build differs from the design

Each package lists its differences in section 3 of its notes. The main ones:

- **Figures the product has no source for are left out** (build-common rule 1): a suite's time left, a
  per-deployment median across windows, the time a trial failed ("at 13:41"), the search a tuning run used ("· Quick"),
  whether a winner was ever applied (Tune says "Current" / "not current"), "did not answer within 5 s".
- **Left out by rule**: the Summary's "Latest jobs" table and the History list under Benchmark's selected part on wide
  windows (job history has one home, All jobs); counts on the Benchmark and Tune tabs (decision 1).
- **Re-run N trials** re-runs the deployments with missing trials, not the single trials (decision 6).
- **Recover** in Run a suite is a default button, not primary (one primary per view).
- **MLX targets** do not appear in Run a suite: the product's filter excludes MLX for scenarios.
- **Filters by model** on All jobs and the Results library do not exist yet: "n jobs" and "Scenario results" open
  them unfiltered (NAV-01, NAV-04 partly). Run dates go to Saved runs until phase 4 puts the run id in its address
  (NAV-05).
- **Words follow the product** where they disagree with the drawing (for example "runs its saved settings" for "runs
  the baseline").

## 8. What is left

Pull request: https://github.com/samykabu/MirbadLLM/pull/83 (open, not merged). CI on 1eacd3f, which holds all the
code: Build and test (Linux), Build and test (Windows), Deploy artifacts (lint) and Changed files succeeded; macOS and
the deploy job are skipped by the workflow. On 847a754 (notes only) Build and test (Windows) failed once:
`EvidenceBoardPageTests.AllJobs_IsTheOneListOfJobs_PagedAndFiltered` read the list before the State filter's
re-render; its two filter assertions now wait for the render (passed 5 of 5 runs locally). CI result of the final
commit: in `work/briefs/phase3-report.md`.

Decisions for the owner:

1. **The Summary's "Running now" count** includes single-model benchmark and tuning runs (as Activity lists them); the
   top bar's Evaluate number counts scenario jobs only. Keep both, or count jobs only on the card (one line,
   `RunningCount`).
2. **Start tuning and Run benchmark while a recovery job holds the model**: both are offered; the service refuses and
   the dialog says why. They could be off up front with the reason (one line on each page).
3. **A job's saved note can hold an exception message** (`ScenarioBatches.cs` 509, 537, 821; an outcome's reason at
   335). The job page, Run a suite and the Summary show it as saved. Changing what the runner saves is Orchestration
   work, outside this redesign.
4. **The demo's failed job reads Failed** although `fake-coder`'s run went on after its failed trial (evidence
   section 5): the product's rule, kept.

Left for later phases: filters by model on All jobs and the Results library (phase 4), the run id in Saved runs'
address (phase 4), one date format for runs and jobs (XC-09), demo states for a running suite, a stale job, a rubric
review, field checks and files in an output (several rows rest on tests only, `coverage.md`).
