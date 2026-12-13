# Option C build, phase 3: Evaluate (a model's Benchmark and Tune, Run a suite, the Evidence Board, the failed job, the Summary)

Branch `redesign/c-phase3`, cut from `redesign/option-c` at c1cf8d2, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md`, `BUILD-PHASE1.md` and `BUILD-PHASE2.md` first; this phase follows their style decision, uses
their parts, sits inside phase 1's frame and keeps phase 2's model header on Benchmark and Tune.

Status: wave 1 merged (demo, bench, runner); wave 2 running (evidence, tune, summary). Section 1 is kept current by the lead.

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
| evidence | 2 | 8092 | running | `Pages/JobResults.razor` and `.css` (the job, the failed job, All jobs), `Ui/EvidenceBoard.razor`, `Ui/SuiteBaselineResults.razor`, `Ui/ScenarioShare.razor`, `Ui/TrialReviewSummary.razor`, `Ui/ScenarioExecutions.razor`, the re-run of part of a job, their tests | `phase3/evidence.md` |
| tune | 2 | 8093 | running | `Pages/ModelTune.razor` and `.css`, the tuning parts it alone uses, the option C form of `Ui/ApplyChangesDialog.razor` it needs, their tests | `phase3/tune.md` |
| summary | 2 | 8094 | running | the new Summary page (`/evaluate`), its entry in `Layout/NavMap.cs` and the Evaluate goal's link, their tests | `phase3/summary.md` |

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address,
with a test), `Ui/ModelHeader.razor` (bench and tune: the tab's state words), `Ui/ApplyChangesDialog.razor` (tune).
Phase 4's pages (Saved runs, Results library, Scenarios, Reviews, Publishing) keep working and keep their look: a
part they share (`BenchmarkResultView`, `AlmanacSubmit`, `AlmanacWithdrawal`) draws option C only inside `CPage` or
`CScope`, as BUILD-PHASE0 section 2 says.

History: the lead session of 13 Dec 2026 wrote this plan and ran both waves.

Integration after wave 1 (lead): `/models/fake-coder/benchmark` and `/benchmark-jobs` moved to `rebuilt`; `c.css`
gives a failed or running step its mark when the step is a link (the runner's stepper); `ObjectLinks.AllJobs` and
`ObjectLinks.EvaluateSummary` added for wave 2. Hand-over from the runner to the evidence package (`runner.md`): the
job page does not yet show the scenario's base prompt, the note of a Failed, Cancelled or Partial execution, and the
per-field Match / Mismatch list of a trial, so the runner keeps them behind "Execution records" until it does.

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

(Filled in as the packages land.)

## 5. Checks of the whole phase

(Filled in at the end.)

## 6. Coverage and findings

The list is `phase3/coverage.md`.

## 7. Where the build differs from the design

(Filled in at the end.)

## 8. What is left

(Filled in at the end.)
