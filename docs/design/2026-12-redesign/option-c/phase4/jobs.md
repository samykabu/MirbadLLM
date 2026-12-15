# Phase 4 package "jobs": the three owner decisions on phase 3, and the filter by model on All jobs

Branch `redesign/c-phase4-jobs`, worktree `work/c-p4-jobs`, cut from `redesign/c-phase4` at 4a7c6c7 (waves 1 and 2
merged). Preview port 8092 (container `mirbadllm-p4-jobs`). A first worker made 7d80e5f (the plain cause a job saves)
and stopped on an account limit; a second worker checked it, kept it and finished the package.

## 1. What the package is and where it stands

State: done (built, tested, seen in the browser, pushed). Nothing of the package is left; see "Checked" below.

1. **"Running now" counts jobs only** (owner decision 1 on phase 3). `Pages/EvaluateSummary.razor`: the count is
   `ShellStatus.RunningJobs`, the number the top bar's Evaluate count reads (jobs with a live runner), so the card and
   the top bar agree. A benchmark or tuning run of one model is still listed in the card (nothing removed), not
   counted; the count's title says so ("0 jobs running; 1 benchmark or tuning run of one model listed, not counted").
   The card is empty only when it lists nothing.
2. **Run benchmark and Start tuning are off while a recovery job holds the node** (owner decision 2).
   `ModelJobService.RecoveryHoldingAsync(nodeId)` is the service's own rule, now in one place: a saved scenario job on
   that node with a roster not put back yet (`NodeId == node && Roster is not null`). `BeginAsync` (the refusal "A
   benchmark on <node> is awaiting serving-set recovery.") and the suite preview's blocker use it. The pages read it
   through `JobRecovery.HoldingAsync(jobs, model)` on every load (every 10 s and when a job ends): the button is off
   with `JobRecovery.HeldReason(job)` ("Off: <node> needs recovery.") and the
   start card's footer reads "Recover <job> first." with the job linked (`ObjectLinks.JobRecover(id)`); with no run yet, the empty state's second button is "Open the job". The service's refusal
   stays as the backstop (tested).
3. **No exception message reaches a page or a saved job note** (owner decision 3). 7d80e5f: `BenchmarkJobResults.PlainCause(Exception)`
   is what a job saves (the product's own sentence when MirbadLLM code threw it, else the kind of cause in words); the
   exception goes to the server log (`JobLog.StepFailed`, `JobFailed`, `RestoreFailed`). Every save in
   `ModelJobService`, `ScenarioBatches`, `ScenarioJobs`, `BenchmarkSuite` (tool cases, reranking trials) and
   `LlamaCppTuning` uses it; a search of `src/MirbadLLM.Orchestration/Benchmarking` finds no other `ex.Message`,
   `ex.ToString()` or `{ex}` saved into a record. This package added: the shared cleanup of old records in one place,
   `BenchmarkJobResults.Plain(ScenarioJob)` and `Plain(ScenarioExecution)`, applied inside `BenchmarkJobResults.Build`
   (so the job page, the Evidence Board parts, Run a suite's current jobs, the Summary's running jobs and the attention
   list read cleaned notes, recovery notes, outcome reasons, baseline errors and execution notes; the file is not
   rewritten); `ModelJobService.FailureCause` and `ModelTune.ShortReason` run `PlainReason` first (Benchmark, Tune,
   Saved runs and the Results library show saved run errors and candidate reasons through them); the Summary's "Needs
   you" reasons and its model rows' failed benchmark and tuning errors go through `PlainReason`; Run a suite cleans the
   jobs it reads. The job pages' own catches (Start, Apply, preview, re-run, retry, queue, save suite) show `PlainCause(ex)`
   instead of `ex.Message`, so a framework `InvalidOperationException` no longer reaches the page.
4. **A filter by model on All jobs** (NAV-01, NAV-04). `jobs?model=<id>#all`, built by `ObjectLinks.AllJobsOf(id)`.
   `Pages/JobResults.razor` reads `?model=`; All jobs gets a "Model" picker beside State and Suite ("All models", then
   each model in a job as "Served name · n jobs"; a model in the address with no job is listed as "· no jobs"), the
   count reads "2 jobs with Alpha 8B · newest first", the search, State and Suite filters apply on top, and picking a
   model (or All models) changes the address with `replace` and keeps the tab and the selected job. With no job named,
   the bar opens the newest job with that model. A model with no job: "No job has run <name>" with why (registered:
   none of the n saved jobs has a deployment of it; not registered: no model of that name, no job names it), "Show
   every model" and, for a registered model, "Run a suite". A model whose jobs the other filters hide: "No job with
   <name> matches…", "Clear the filters" and "Show every model".
   Links that now use the filtered addresses: the Summary's "n jobs" of each model row, Benchmark's "Scenario results",
   the Overview's "Scenario jobs" button and its "Scenario jobs" line, and Saved runs' "Scenario runs: Results
   library" under a model's runs (`ObjectLinks.ResultsLibrary(model.Id)`, the library package's method).

Checked:

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests` (whole
  project): see the last line of this file.
- Preview on 8092 in `attention,jobs`, calm and `jobs`: `check.py` and `contrast.py` on `evaluate`, `jobs`,
  `jobs?model=fake-coder`, `models/fake-coder/benchmark`, `models/fake-coder/tune` (and in `attention,jobs` also
  `jobs?model=fake-embed`, `models/fake-archive/benchmark`, `models/fake-archive/tune`): 0 problems, 0 text under the
  contrast floor; `keys.py` 186 of 186 in each state.
- Seen at 1366 dark (screenshots in this folder): `jobs-all-jobs-filtered-1366.png` (All jobs with fake-coder, the
  picker reads "fake-coder · 3 jobs", "3 jobs with fake-coder"), `jobs-evaluate-1366.png` (Running now 0, top bar
  Evaluate 1 = the one recovery line), `jobs-benchmark-recovery-1366.png` and `jobs-tune-recovery-1366.png`
  (`attention`: `fake-archive` on demo-old, held by the recovery job: "Off: demo-old needs recovery.", "Recover
  Benchmark job · … first." linked to the job, the empty state's "Open the job"). `jobs?model=fake-embed` showed "No job
  has run fake-embed" (read in the browser, not kept as a screenshot).
- Heights at 1366 (KIT rule 1): All jobs 1.00x; Tune of fake-archive 1.00x; Benchmark of fake-archive 1.14x; the
  Summary 1.30x in `attention,jobs` (eight model rows; 1.00x in calm and `jobs`), which this package did not change.

## 2. What another package may call or rely on

- `ObjectLinks.AllJobsOf(string modelId)`: `jobs?model=<escaped id>#all`. `ObjectLinks.AllJobs` (`jobs#all`) stays.
- `ModelJobService.RecoveryHoldingAsync(string nodeId, CancellationToken ct = default)`: the saved job that holds the
  node while its serving set awaits recovery, or null. Reads the job store (can throw IOException / JsonException).
- `JobRecovery.HoldingAsync(ModelJobService jobs, ModelDefinition? model)`: the same for a model's node; null when none
  or when the store cannot be read. `JobRecovery.HeldReason(ScenarioJob job)`: the button's reason.
- `BenchmarkJobResults.PlainReason(string?)`: the one cleanup of a saved note, reason or error before a page shows it.
  `BenchmarkJobResults.Plain(ScenarioJob)`, `Plain(ScenarioExecution)`: a record with every note through it
  (`Build` applies them). `BenchmarkJobResults.PlainCause(Exception)`: what a job saves, and what a page shows from a
  caught exception.
- `data-testid`s: `jobs-model` (the picker), `jobs-model-empty`, `jobs-model-clear`; `benchmark-recovery`,
  `tune-recovery` (the footer line with the job link); `run-benchmark-why` / `start-tuning-why` carry the reason (the
  `ActionButton` pattern). `evaluate-running-count` now counts jobs only; its `title` says what is listed and not counted.

## 3. Decisions, and where the build differs from the design

1. **"Running now" keeps listing benchmark and tuning runs.** The owner decision is about the count; removing the
   lines would drop what phase 3 built (Activity lists them too). The count comes from `ShellStatus`, not from the
   card's own list, so a job record the page has not read yet cannot make the two differ.
2. **"Holds" is the service's rule, not the attention list's.** The attention list (`JobRecoveryWatch`) reads the
   Evidence Board's restoration words; the start refusal reads the roster. They can differ (a job whose roster is
   cleared but whose board still reads Needs recovery, or the reverse), and the page must say what the service will do.
   The rule moved into `ModelJobService.RecoveryHoldingAsync`, and the three places that had it inline call it.
3. **The reason is words in the button's reason, the link is in the start card's footer.** `ActionButton.DisabledReason`
   is text; the footer already names a job that holds the node ("A benchmark on … holds …"), so the recovery job is
   named there the same way, linked to `#recover`. A running job on the node still takes precedence (its words come
   first).
4. **Old records are cleaned when read, never rewritten.** `Build` cleans; the store keeps what it saved (a record from
   before still reads; no migration). `PlainReason` drops stack lines, an inner-exception chain and .NET type names;
   it cannot turn an old record's plain exception message (for example "Connection refused") into the new wording.
5. **The model picker is a select, as the Results library's.** The design draws no model filter on All jobs (the owner
   added it). A select beside State and Suite follows the library's `library-model` and the page's own filters. The
   picker lists models that appear in a job (a model in no job reaches the page only from an address).
6. **Pages outside the package touched, each small:** `ModelOverview.razor` (two links), `SavedRuns.razor` (one link),
   `BenchmarkJobs.razor` (clean the jobs it reads; `PlainCause` in three catches), `JobRecoveryWatch.cs` (two helpers),
   `ScenarioBatches.cs` (the preview's blocker calls the shared rule).

## 4. Coverage and findings

No row of `_src/cov/40-library.tsv` belongs to these screens (row 13, the library's link to a scenario run's job,
is the library package's; it still opens `jobs?job=…`).

- NAV-01 (30-evaluate, "each kind has one list… the Summary links to each once"), the filter by model part: **met**.
  `EvidenceBoardPageTests.AllJobs_FiltersByModel_FromTheAddress_ShowsWhichModel_KeepsTheOtherFilters_AndSaysWhenTheModelHasNoJobs`,
  `ObjectLinksTests`; seen in the browser (section 5).
- NAV-04 (30-evaluate, Benchmark's Runs header links to its scenario results; the Summary's "Every result"):
  **met** for the filtered addresses. `EvaluateSummaryTests.Every_model_shows_its_latest_attempt_…` (the jobs link is
  `AllJobsOf`), `ModelWorkspaceTests.Overview_LastBenchmarkAndTuning_…`; Benchmark's link read in the code and seen.
- XC-05 (00-cross, "exception text and internal words never reach the user"), the job pages' part: **met** for what
  jobs save and for old records' stack and type names. `PlainReasonTests` (all), `ModelJobServiceTests.ANodeThatThrowsSavesAPlainSentenceAndLogsTheException`,
  `TuningCorrectnessTests` (two updated), `RemoteJobTests.ABenchmarkOfAModelTheAgentDoesNotRunFailsWithTheAgentsMessage` (updated: the outcome reads the agent's sentence, no longer the raw JSON with `model_not_running`), `EvaluateSummaryTests.A_note_saved_before_jobs_stopped_saving_exception_text_…`.
  Not met for other areas: `RestoreJobService` (backup restore jobs), Backup, NodeDetail, ModelEditor and the MCP tools
  still show or return exception messages; they are other phases' screens.
- Owner decision 1: `EvaluateSummaryTests.Running_jobs_and_jobs_that_need_recovery_add_up_…` (card count = jobs = top
  bar minus the recovery lines) and `…A_benchmark_or_tuning_run_of_a_model_is_listed_under_running_now_but_counted_as_the_top_bar_counts`
  (card 0, top bar no count, the run listed).
- Owner decision 2: `ModelBenchmarkPageTests.ARecoveryJobHoldingTheNode_SwitchesRunBenchmarkOff_…` (reason, link,
  the service's refusal, on again once the roster is cleared), `ModelTunePageTests.ARecoveryJobHoldingTheNode_SwitchesStartTuningOff_…`.
- Owner decision 3: `PlainReasonTests.A_job_saved_before_the_change_reads_through_the_one_shared_cleanup_…`,
  `…A_saved_runs_failure_cause_goes_through_the_same_cleanup`, and the 7d80e5f tests.

## 5. What the lead must do when integrating

- No `c.css` rule wanted: the picker uses `c-input c-jb-auto` like State and Suite.
- `routes.json`: consider adding `/jobs?model=fake-coder#all` (or `jobs?model=fake-coder`; the hash does not reach
  the server) and `/models/fake-archive/benchmark` (in `attention`, Run benchmark is off for the recovery job on
  demo-old) to `rebuilt`.
- The demo's recovery job (`…d3a001`, `attention`) is on the Offline node demo-old; its model `fake-archive` is not
  Ready, so on its Benchmark page the recovery reason shows (it comes before the state reason).
- `BenchmarkJobResults.Build` now copies every job and execution once (a `with` per record with a note). It is called
  on every job page refresh (2 s while a job runs); the cost is small next to reading the files.
- The off button's reason in the start card's footer wraps narrowly beside the button (the footer's off pair, a shared
  part); it reads, but a wider pair would look better. The same happens for "Wait for it, or cancel it on its page."

Last full run (`dotnet test tests/MirbadLLM.UnitTests`, at the notes commit): 6,640 tests, 6,627 passed, 13 skipped,
0 failing. One earlier full run had `LogsTests.AnOpenStreamWithNoLine_WaitsThenSaysNoOutputYet_AndAskAgainOpensItAnew`
fail once; it passed alone (26 of 26 LogsTests) and in the next full run, the flaky test BUILD-PHASE4 already names.
