# Phase 3, package "summary": Evaluate › Summary

Branch `redesign/c-phase3-summary`, worktree `work/c-p3-summary`, preview port 8094. Design screen `evaluate`
(`_src/pages/evaluate.html`), changes.md 4.28.

(The second worker's harness refused to write this file; the lead committed the text from its report.)

## 1. What the package is and its state

Done. The new page `/evaluate` (`Pages/EvaluateSummary.razor` and `.razor.css`), its reads
(`src/MirbadLLM.Web/EvaluateSources.cs`), "Summary" as the first item of the Evaluate sub-menu (`Layout/NavMap.cs`),
and the Evaluate goal's link (now `evaluate`; `g e` opens it too). Tests: `Web/EvaluateSummaryTests.cs`; shell tests
updated (`NavMapTests`, `ShellMarkupTests`, `ShellPartsTests`, `ShortcutsTests`, `HardeningTests`). `/evaluate` is in
`rebuilt` in `tools/ui-check/routes.json`.

Three cards:

- **Running now:** scenario jobs with a live runner, with progress per deployment, plus single-model benchmark and
  tuning runs.
- **Needs you:** one named condition and one action per line, most urgent first.
- **Every model:** the latest benchmark, tuning run and scenario job of each model, failed ones included.

The page only reads. It starts, cancels and retries nothing; every action is a link to the page that acts.

Commits: 7227d0d, 16b2a2f, e0ce85d, 7afc672 (first worker); 2a6b412, 132d76c, fad3123 (second worker, fixes in
section 3).

## 2. What another package may call or rely on

- **Address:** `ObjectLinks.EvaluateSummary` (`evaluate`) = `NavMap.Evaluate.Href`; sub-menu key `summary`.
- **`EvaluateSources`:** public, virtual `JobsAsync`, `ExecutionsAsync`, `BenchmarksAsync`, `TuningAsync` over
  `BenchmarkStore`. Not registered in `Program.cs`; the page uses a registered one if a test adds it, else
  `new EvaluateSources(store)`.
- **`EvaluateSummary.TrialWords(cells)`:** internal static; a deployment's trials in the runner's words.
- **`data-testid`s:**
  - Page and head: `evaluate`, `evaluate-stamp-counts`, `evaluate-stamp-problem`, `evaluate-read-at`,
    `evaluate-read-again`, `evaluate-new-scenario`, `evaluate-run-suite`.
  - Running now: `evaluate-running`, `evaluate-running-count`, `evaluate-all-jobs`, `evaluate-running-region`,
    `evaluate-running-empty`, `evaluate-last-job`, `evaluate-jobs-error`, `evaluate-running-job-<job id N>`,
    `evaluate-deployment-<model>`, `evaluate-deployment-<model>-trials`, `evaluate-running-run-<model>`.
  - Needs you: `evaluate-needs`, `evaluate-needs-count`, `evaluate-needs-region`, `evaluate-needs-empty`,
    `evaluate-needs-error`, `evaluate-needs-list`; each line an `li` with `evaluate-need-<key>` and `data-kind`
    `recovery` | `job` | `benchmark` | `tuning`, its button `evaluate-need-<key>-action`; keys `recover-<job N>`,
    `job-<job N>`, `bench-<model>`, `tune-<model>`.
  - Every model: `evaluate-models`, `evaluate-library`, `evaluate-saved-runs`, `evaluate-models-region`,
    `evaluate-models-none`, `evaluate-models-empty`, `evaluate-first-benchmark`, `evaluate-models-error`,
    `evaluate-models-table`; per row `evaluate-model-<id>`, `evaluate-bench-<id>`, `evaluate-tune-<id>`,
    `evaluate-job-<id>`, `evaluate-results-<id>`.
- **Links it makes:** `ObjectLinks.Job`, `JobRecover` (`#recover`), `AllJobs`, `Model`, `Run(model, run)`,
  `ModelBenchmark`, `ModelTune`.

**Counts (contract 5):**

- Recovery lines are `ShellStatus.Fleet.AttentionOf(AttentionKind.Job)`, the list the top bar and Activity read
  (`FleetStatus` from `JobRecoveryWatch`).
- Running jobs are the jobs with `ModelJobService.IsScenarioPlanRunning`, the set whose size is `ScenarioPlansRunning`,
  which the top bar counts. While a job runs, the job records are read again on every 5 s refresh.
- So Evaluate's top-bar number = job lines of Running now + recovery lines. The test
  `Running_jobs_and_jobs_that_need_recovery_add_up_to_Evaluates_count_in_the_top_bar` checks it against `TopBarLive`.
  Seen in `attention`: Evaluate 1, Running now 0, one recovery line.
- Running now also lists single-model benchmark and tuning runs, as Activity does (a benchmark a running suite holds
  on its node belongs to the suite's line). Its count is jobs + runs; the top bar counts jobs only. In `running` the
  card shows 1 and the goal shows no number. `RunningCount` is the one line to change for jobs only (an owner
  decision, BUILD-PHASE3 section 4).

## 3. Decisions and differences from the design

**Words** (aligned with the evidence package's `Ui/JobWords.cs` at integration, see BUILD-PHASE3 section 4):

- **Job:** Queued (idle), Running (busy), Completed (ready), Partial (busy, warning), Cancelled (idle), Interrupted
  (busy, warning), Failed (failed). A job saved as Queued or Running with no live runner reads Interrupted.
- **Needs-you job lines:** "<suite> failed", "<suite> completed in part", "<suite> was interrupted", then
  "on <deployment>, <date>" and the outcome's reason (or the job note).
- **Restoration:** only "<node> needs recovery after <job>". No restoration badge on the Summary.
- **Deployments:** Running, Queued, Done; trials as "n of m done · f failed · s skipped · w windows skipped", or
  "baseline only".
- **Benchmark runs:** Running, Completed, Cancelled, Failed; noise Quiet, Noisy, Noise unknown; "never",
  "needs the model Ready".
- **Tuning runs:** Running, Completed, Cancelled, Failed; "no best setting", "baseline stayed best",
  "<winner>, +x% · not applied" or "· applied", "candidate n of m".

**Figures in Every model:** from the latest benchmark run with a result. Columns: 1 client tok/s (N = 1), 16 clients
total tok/s, first token p95 at N = 16. Embedding models show input tok/s and latency p95, marked "input" and
"latency". When the latest attempt failed, the figures are the last good run's, muted and dated (NAV-06).

**Other decisions:**

- **Winner not applied** uses the Overview's rule. The design's "runs the baseline" reads "runs its saved settings".
- **Failed benchmark line:** the action is "Open Benchmark".
- **Empty states:** "No model has been added yet" (with Add model) and "No model has been measured yet" (with
  Benchmark <first Ready model> and Pick another model). "takes about 7 min" is left out.
- **Errors:** each card says what could not be read, in plain words, with Read again. Errors are `role=alert`, the
  stamp says "not read in full", and no exception text is shown. A job's saved note can hold `ex.Message`
  (`ScenarioBatches.cs:509, 537, 821`); it is shown as the job page shows it. Fixing that belongs to Orchestration.
- **Dates:** runs use "12 Dec 16:40 UTC" (`ModelCapabilityPanel.When`). Job names use `JobRecovery.Title`
  ("Ledger suite · 2026-12-12 16:40 UTC"), as in the runner, Activity and the breadcrumb. Unifying
  `UiFormat.RunTime` is a shared change (XC-09).
- **Height at 1366:** 768 (1.00x) in calm, `jobs` and `running`; 917 (1.19x) in `attention`; 998 (1.30x) in
  `attention,jobs`: the pause banner plus about 47 px per model row. At 1920: 1080 (1.00x) in every state.
- **At 400 px** the model table scrolls sideways inside its card.

**Left out, no source in the product:**

1. A suite's time left (a scenario job stores no estimate).
2. Per-deployment median tok/s (the product keeps medians per window only).
3. "did not answer within 5 s".

**Left out by rule or cost:**

4. The "Latest jobs" table at 1700 × 900 and wider (contract 4, NAV-01; its Trials column needs every finished job's
   executions).
5. Failed trial and trial counts in the failed-job line, and "n of m trials done here" in a model's row (both need all
   executions; the page shows the outcome, e.g. "Partial here").
6. "before: <older job>" and "not restored after <job>" in a model's row.
7. "Open job" in the Running now header (the job's name is the link).
8. The model's current error after a failed benchmark.
9. "can start from Stopped" under Tuning.

**Fixed in review (2a6b412, 132d76c, fad3123):** active deployment compared by served name (the Running badge now
shows); trial counts name failed, skipped and windows skipped, and "baseline only"; GPU text in the model's place
("demo-pc GPU 0"); all read failures caught, Read again guarded; space between a run date and its state word; a model
being measured is no longer "not measured yet"; "All jobs" for one job; "completed in part".

## 4. Coverage

**cov `30-evaluate.tsv`:**

- **145, Every model:** met. Test `Every_model_shows_…`; seen in `jobs` (1366 dark, 1920 dark and light) and
  `attention,jobs`.
- **146, Running now and Needs you:** met. The suite line rests on `Running_jobs_…` only (no demo state runs a suite).
  The recovery line was seen in `attention`.
- **147, Tuning column and the winner line:** met. Tests `Every_model_…` and `Needs_you_…`; seen Completed
  ("no best setting") and Running ("candidate 1 of 7").
- **103, Evidence not-found links to the Summary:** shared with evidence. Mine is the address:
  `TheSummary_IsRebuilt_…`.

**Findings:**

| Id | State | How checked |
|---|---|---|
| EB-01 | partly (no trial or trial counts in the line) | `Needs_you_…`; seen |
| EB-03 | met for the Summary | `Needs_you_…` |
| EB-04 | met | read in the code; words aligned at integration |
| JR-02 | partly (no time left, no tok/s) | `Running_jobs_…`, `A_deployments_trials_…` |
| JR-07 | met | seen |
| MB-04 | met | read in the code; seen |
| BT-04 | met | `Every_model_…`; seen |
| CC-01 | met | read in the code |
| CC-02 | met | `First_use_…`, `An_installation_…`; seen in calm |
| CC-04 | met | `First_use_…` (status, polite), `A_store_…` (alert) |
| NAV-01 | partly (per-model jobs link unfiltered) | `Every_model_…` |
| NAV-02 | met | `TheSummary_IsRebuilt_…`, `NavMapTests`; seen |
| NAV-03 | met | read in the code |
| NAV-04 | met | `Every_model_…` |
| NAV-05 | partly (run dates go to Saved runs until phase 4) | `Every_model_…` |
| NAV-06 | met | `Every_model_…`; seen |
| XC-01 | met for Evaluate | `TheSummary_IsRebuilt_…`, `ShortcutsTests`, `HardeningTests` |

**changes.md:** 4.28 met. Section 0: 0.1 and 0.2 met; 0.3 and 0.4: the page acts on nothing; 0.5: no disabled
control; 0.6: counts from `FleetStatus`; 0.7: no sideways scroll at 1366 and wider; 0.8: the `.razor.css` is layout
only.

**missed.md section 4:** no item is about the Summary; its words follow items 1 and 7.

## 5. For the lead

- Use `JobWords` in place of the page's own job words.
- Pass the model to All jobs once it can filter.
- Phase 4's `ObjectLinks.Run` needs no change here.
- A demo state with a running suite would let the suite line be seen.
- No `c.css` rule needed.
- Decide the Running now count (jobs + runs, or jobs only).
- Two date formats share the screen (section 3).

## 6. Checks run

- **Build:** 0 warnings, 0 errors.
- **Full `dotnet test tests/MirbadLLM.UnitTests` on fad3123:** 6,465 total, 6,452 passed, 13 skipped, 0 failed. An
  earlier full run had 1 failure in `ModelWorkspaceTests.Capabilities_OfAFailedModel_…` under parallel docker load; it
  passed 3 of 3 alone and in the final run.
- **Preview on 8094, states calm, `jobs`, `running`, `attention`, `attention,jobs`:** `check.py` 0 problems in each;
  `contrast.py` 0 under the floor in each (102, 308, 264, 376, 460 text nodes); `keys.py` 186 of 186 (calm,
  `running`). The browser checks ran on 132d76c; fad3123 changes one word no demo state shows.
- **Playwright** at 400, 1366 and 1920, dark and light, in calm, `jobs`, `running`, `attention`. Tab order follows
  reading order.
- **Screenshots** (1366 dark, full page): `summary-evaluate-1366.png` (`jobs`), `-first-use.png` (calm),
  `-running.png`, `-attention.png` (`attention,jobs`).
- **Not checked:** a running suite in a browser, error callouts in a browser, screen readers.
