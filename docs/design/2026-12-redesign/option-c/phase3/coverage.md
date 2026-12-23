# Phase 3: the coverage list

Every row of the three tables the phase brief names, its state, and how it was checked: 147 rows of
`_src/cov/30-evaluate.tsv`, 45 of `_src/findings/30-evaluate.tsv` and 13 of `_src/findings/00-cross.tsv`. None of
the three files has a header line: line 1 of `_src/cov/30-evaluate.tsv` is the first row ("Benchmark page: model
header with the Benchmark tab current"), so its 147 lines are 147 rows, and a row's number is its line number, as
in the package notes. The two findings files have 45 and 13 lines, one finding each.

A cell holds the words of section 4 of the package notes in this folder (`bench.md`, `runner.md`, `demo.md`,
`evidence.md`, `tune.md`, `summary.md`), shortened by a subagent that checked nothing again. Each part of a cell names
its package. A reason for `partly` comes from section 3 of the same note. Where two packages give a row different
states, the cell takes the weaker one and says both. The lead's checks of the whole phase are in `BUILD-PHASE3.md`,
section 5.

Lead's checks on the merged tree (572d573 and 8a30edb, previews of the final image in the calm fleet, `jobs`,
`running`, `attention,jobs` and `attention`): `check.py` and `contrast.py` 0 problems on all 26 rebuilt routes (the
phase 1 and 2 routes included) at 400, 1366 and 1920 px, dark and light; `keys.py` 186 of 186 in each state; the
pages nobody rebuilt (`oldpages.py`, against the phase 2 preview) unchanged. Rows the lead changed after integration
say so after "Lead:" in their cell (99, 108, EB-04, EB-10, XC-05).

## Tally

| Table | Rows | met | partly | not met | not this phase | not listed |
|---|---|---|---|---|---|---|
| `_src/cov/30-evaluate.tsv` | 147 | 145 | 2 | 0 | 0 | 0 |
| `_src/findings/30-evaluate.tsv` | 45 | 42 | 3 | 0 | 0 | 0 |
| `_src/findings/00-cross.tsv` | 13 | 6 | 3 | 0 | 4 | 0 |

Phase 8 (cov-a) closed rows of this file and changed their counts above (`phase8/cov-a.md` section 4 lists each row). Phase 8 (tidy) recounted the table from the rows below: it matches. XC-02 moved from "not this phase" to partly: Tune, a screen of this phase, names settings with the planner's words.

How to read it:

- `met` does not always mean seen in a browser. Many cells say that a part of the row, or all of it, is held by a
  test only or was read in the code. The notes name what the demo cannot produce: a reranker, a thinking model,
  speculation, an embedding model's run, a publisher credential (Publish and Withdraw are seen off only), a saved
  suite, a skipped window, a running scenario job, a stale job, standalone records, a rubric review, field checks,
  a legacy timing, files in an output, the size limit, a failed baseline, a tuning winner or an Accepted candidate,
  and the not-found, loading and empty states of the Evidence Board. Each cell says which part rests on a test or on
  the code.
- The `demo` package owns no screen and lists no row; its states (`jobs`, `attention,jobs`, `running`) are what the
  other packages checked against.
- The `partly` rows of the coverage table, by kind: the product has no source for a part the design draws (61, 66:
  a tuning run stores its goal but not its search, and the product knows only whether a winner's settings are the
  saved ones); one package rates its own part `partly` and another package meets the rest (95, 143, 144); 99 was raised to met by
  the lead (the job page took over what the runner's drawer held).
- The `partly` findings, by kind: a part is not drawn or has no source (EB-01, EB-02, JR-02); All jobs and the
  Evidence Board cannot filter by model yet (NAV-01, NAV-04); run dates go to Saved runs until phase 4 (NAV-05);
  bench rates its own screen "partly (this screen met)" while every other package says met (MB-04, CC-01).
- The cross findings (XC) are about every screen of the console. Phase 3 meets them on its own screens only, so the
  eight its packages list are `partly`. Five name no screen of this phase and no package lists them: XC-02, XC-04,
  XC-09, XC-10, XC-13.
- "Seen" is the note's word. Each note defines it: in a browser at 1366 px dark on the package's preview, unless a
  width, theme or demo state is named (evidence: the `jobs` and `attention,jobs` states; tune: port 8093 in `jobs`,
  `running` and `attention`).
- Test letters, as in the notes. bench: P = `ModelBenchmarkPageTests`, C = `BenchmarkPartsCTests`,
  H = `ModelBenchmarkHistoryTests`. evidence: E = `Web/EvidenceBoardPageTests`, J = `Benchmarking/JobResultsTests`,
  R = `Web/RunASuiteTests`, M = `ModelJobServiceTests.SharingAndRemovingAnOriginalKeepsOneWithdrawalReceipt`,
  S = `ShellMarkupTests.TheEvidenceBoard_IsRebuilt…`. A long list of tests is shortened to the first two plus
  "and N more".

## Coverage: _src/cov/30-evaluate.tsv

| # | Row | State | How checked |
|---|---|---|---|
| 1 | Benchmark page: model header with the Benchmark tab current | met | bench: seen. |
| 2 | Benchmark: not-found state "No model called …" with Go to Models | met | bench: test P `UnknownModel_SaysSo…`; `check.py` on `models/gone/benchmark`. |
| 3 | Benchmark: lede "Measure the model as it runs now …" | met | bench: seen: the card note "no restart" and the start dialog's sentence. |
| 4 | Benchmark: "Run a scenario suite" button | met | bench: seen in the card header. |
| 5 | Benchmark: error callout after a refused start | met | bench: the refusal is reported in the dialog, which stays open; test only, P `ARefusedStart_IsReportedInTheDialog…` (not producible on the demo). |
| 6 | Benchmark: Workload select (presets, Classic, Embeddings, none for rerankers) | met | bench: seen; H `PresetPicker_*`; the reranker case read in the code. |
| 7 | Benchmark: workload description list | met | bench: seen (hint, Chat, Long prompt, Answers, Left out); H `PresetPicker_OffersTheGenerationPresets…` (Agents & tools adds Shared prefix and Tool calls). |
| 8 | Benchmark: embedding description list | met | bench: test only, H `EmbeddingModel_…` (`benchmark-embedding-intro`). |
| 9 | Benchmark: reranker sentence, or the "unsupported" text | met | bench: read in the code only (no reranker in the demo or the tests). |
| 10 | Benchmark: Classic suite description list | met | bench: read in the code only (`benchmark-classic-intro`). |
| 11 | Benchmark: prefill sweep checkbox | met | bench: seen; the embedding variant's reason for its absence read in the code. |
| 12 | Benchmark: "Settings measured" and "Takes", both wordings | met | bench: seen ("the last run took 1m 05s"); "estimate; nothing measured yet": test P `NoRunsYet…`. |
| 13 | Benchmark: busy callout "the API is paused for every model" | met | bench: seen: footer "Pauses demo-dgx while it runs (503)."; the dialog names the models. |
| 14 | Benchmark: Run benchmark off with a reason | met | bench: tests P `StoppedModel…`, `AnotherJobOnTheNode…`; seen on the failed model in `attention`. |
| 15 | Benchmark: Result section for the selected run | met | bench: seen. |
| 16 | Benchmark: failed-run callout | met | bench: test only, P `AFailedRun_SaysWhatFailed…` (no failed run on the demo bench used). The step a run failed at is not written: the product does not record it (decision 9). |
| 17 | Benchmark: History heading, note, empty state | met | bench: seen ("newest first", "No benchmarks yet" with its next step). |
| 18 | Benchmark: history table | met | bench: seen; H `HistoryRow_…`, `EmbeddingModel_…`. |
| 19 | Benchmark: compare boxes, two at most, off for failed runs | met | bench: test only, P `Compare_TakesTwoRuns…`. |
| 20 | Benchmark: View moves focus to Result; off without result or error | met | bench: seen by keyboard (Enter on a date selects the run in Result, focus on its panel); P `ADateInHistory…`; a run without either has its date as plain text: read in the code. |
| 21 | Benchmark: history pager and legend line | met | bench: seen; H `History_IsPaged…`. |
| 22 | Benchmark: column help buttons | met | bench: as designed, units under the column names and the legend in the footer; H `HistoryTable_PutsTheUnit…`. |
| 23 | Benchmark: live reload every 10 s and at a job's end; the new run selected | met | bench: seen (a run started from the dialog ended and showed in Result); the running card is a live region: C `RunningCard_NamesTheModel…`. |
| 24 | Benchmark start dialog: title, body, confirm | met | bench: seen; P `RunBenchmark_AsksFirst…`. |
| 25 | Start dialog: maintenance line, global or node-scoped | met | bench: seen (node-scoped, with the models and demo-pc); C `JobPause_*`, `StartDialog_NamesThePausedNode…`; global: P. tune: bench's dialog, Tune passes the model; seen in `running` (pause callout in the card). |
| 26 | Start dialog: GPU idle check, Services link with the node, confirm off while checking | met | bench: seen (no telemetry); C `StartDialog_…` (busy, `services?node=pc`, "Run benchmark anyway"); checking and idle read in the code. tune: bench's tests; Tune passes ModelId only. |
| 27 | Job progress panel: heading with the served name | met | bench: seen; C `RunningCard_NamesTheModel…`. tune: seen in `running` ("Tuning fake-coder · Balanced"); test `ProgressPanel_ShowsWhatTheCurrentCandidateTriesToAchieve`. |
| 28 | Job progress panel: phase text; tuning "Candidate n of about m" | met | bench: seen (benchmark); C `RunningCard_ForTuning…`. tune: seen in `running`; same test as row 27. |
| 29 | Job progress panel: progress bar, Elapsed, Left (and the late wording) | met | bench: seen; C; the late wording read in the code and in `UiComponentTests` (old look). tune: seen in `running`. |
| 30 | Job progress panel: "API: Paused (503)" | met | bench: seen: "demo-dgx is paused; demo-pc keeps serving" with the models. tune: seen in `running`, the same words. |
| 31 | Job progress panel: Cancel, one click | met | bench: asks first, its own benchmark only: P `OwnBenchmark_CancelAsksFirst…`, C; seen (dialog opened and closed with Esc). tune: test `OwnTuningRun_ShowsWhatIsMeasuredSoFar_ApplyIsOffWithItsReason_AndCancelAsksFirst`; seen in `running` (dialog opened, closed with Escape, job still running). |
| 32 | Result view: speculative-decoding acceptance note | met | bench: test only, C `ResultPart_NoisyRun…` (no speculation on the demo). |
| 33 | Result view: Noisy with reasons, Noise unknown, Quiet with idle GPU | met | bench: Quiet seen; Noisy: test C; unknown: read in the code. |
| 34 | Result view, reranker | met | bench: read in the code only. |
| 35 | Result view, embedding | met | bench: test H `EmbeddingModel_…`; the bar column read in the code. |
| 36 | Result view, generating model: table, every column at 1366 | met | bench: seen; P `Result_ShowsTheWorkloadsMeasurements…`. |
| 37 | Result view: bar chart "Aggregate tok/s by concurrency" | met | bench: seen (a column beside Total). |
| 38 | Result view facts (Prefill sweep, Protocol, Workload, …) | met | bench: seen; P `Result_ShowsTheWorkloads…`. |
| 39 | Result view facts: tool calls and objective answers | met | bench: Checks part, C `ChecksPart_*`; seen. |
| 40 | Result view: "With thinking on" figures and note | met | bench: read in the code only (the demo has no thinking model). |
| 41 | Compare: A and B, settings sentence, hardware and noisy warnings | met | bench: seen ("Same settings … Same hardware (demo-dgx), both runs Quiet."); C `Compare_SaysSame…`; the two warnings read in the code (`ProvenanceTests` covers the old look's hardware line). |
| 42 | Compare: table with "better" / "worse" | met | bench: seen; P `Compare_TakesTwoRuns…`; C `Compare_AZeroBaseline…`. |
| 43 | Publish a benchmark run and withdraw it | met | bench: tests P `PublishAndWithdraw_EachGoThroughADialog…`, `Publish_WithoutAPublisherCredential…`; seen off only ("Pair under Publishing first": the demo has no credential). |
| 44 | Tune page: model header with the Tune tab current | met | tune: seen; `check.py`. |
| 45 | Tune: not-found state with Go to Models | met | tune: test only, `UnknownModel_SaysSo_WithGoToModels`. |
| 46 | Tune: refused state, nothing else rendered | met | tune: the product's sentence, Go to Benchmark, Settings for TensorFold (decision 8); test only, `AModelThatCannotBeTuned_KeepsTheProductsSentence_AndShowsNothingElse`. |
| 47 | Tune: lede "… You apply the winner yourself" | met | tune: seen (card note); the dialog sentence in test `StartTuning_AsksFirst_…`. |
| 48 | Tune: error and info callouts | met | tune: tests `ARefusedStart_IsReportedInTheDialog_WhichStaysOpen`, `SaveFailure_StaysInTheDialog_InPlainWords_AndNothingRestarts` and 1 more; the toasts read in the code (`AfterApplyAsync`). |
| 49 | Tune: "Measured so far" while a run is active, paged | met | tune: seen in `running`; test `OwnTuningRun_…`. |
| 50 | Tune: Goal (presets, Embeddings, earlier names) with its description | met | tune: tests `GoalSelector_IsASelect_…`, `ARunUnderAnEarlierGoalName_SaysSo_…`; the Past runs footer seen. |
| 51 | Tune: cost box | met | tune: seen (form rows and footer); test `IsARebuiltPage_…` (footer line). |
| 52 | Tune: Start tuning off with a reason | met | tune: tests only, `ABenchmarkOnTheNode_IsNamedAndLinked_…`, `StartTuning_IsOffWithItsReason_WhileTheModelStarts_AndWhenNoStepIsTicked` and 1 more. |
| 53 | Tune: "Customize the search" expander | met | tune: no expander: a Search field and the Plan part; seen; test `ThePlanIsOnThePage_BeforeAnythingStarts_AndNothingIsCollapsed`. |
| 54 | Tune: scoring and guards sentence, re-measure rule | met | tune: test only, `GoalSelector_IsASelect_…_AndThePlanShowsItsScoring`. |
| 55 | Tune: Search Quick / Full / Custom | met | tune: tests only, `SearchSelector_DefaultsToQuick_…`, `LlamaCppModel_StartsWithEveryStepTicked_…` and 1 more. |
| 56 | Tune: method paragraph; max model len and budget never change | met | tune: seen (Plan footer). |
| 57 | Tune: ordered plan (Baseline wording, phases, skip reasons) | met | tune: each phase a header row (decision 7); tests `Plan_CombinedStepTitleLeadsItsRow_…`, `AStoppedModel_CanStillBeTuned_…`; seen. |
| 58 | Tune: per-step ticks; a tick per value in Custom | met | tune: tests only, `CustomSearch_TicksEachValue_…`, `TickingAStep_UnderQuick_SwitchesToCustom`. |
| 59 | Tune: Candidates fact and "Show candidates" | met | tune: seen; test `ThePlanIsOnThePage_…`. |
| 60 | Tune: Takes fact, recomputed while running | met | tune: seen. |
| 61 | Tune: Results note line (time · goal · status · duration) | partly | tune: no search on the line: a tuning run stores its goal, not its search or ticked steps (decision 2); seen; test `PastRuns_IsATableWithStateWords_…`. Phase 8 (cov-a): partly, by decision 2 of phase 3 (`phase3/tune.md`): a tuning run stores its goal, not its search. |
| 62 | Tune: failed-run callout with the raw error | met | tune: without the candidate (decision 4: the run's error does not say which one); test only, `PastRuns_IsATableWithStateWords_AndADateOpensThatRunInResult` (cause, restore note, Log, Tune again). |
| 63 | Tune: winner panel and Apply best | met | tune: tests only, `AWinner_IsNamedWithItsGain_…`, `LegacyWinner_SaysWhatItActuallyRan_…` and 1 more; the demo cannot show a winner. |
| 64 | Tune: candidate table | met | tune: the full output folded behind "Full output" (decision 5); tests `CandidateTable_PutsTheUnitUnderEachColumnName_…`, `ResultRows_ShowTheDescription_…` and 2 more; seen. |
| 65 | Tune: score bar chart and run notes | met | tune: seen (Scores and notes); test `ResultRows_…`. |
| 66 | Tune: Past tuning runs (empty state, table, View, pager) | partly | tune: no search column (decision 2); the Applied column reads "Current" or "not current", because the product knows only whether the winner's settings are the saved ones (decision 3); tests `PastRuns_IsATableWithStateWords_…`, `NoRunsYet_ShowsTheEmptyStateWithItsNextSteps`; seen. Phase 8 (cov-a): partly, by decisions 2 and 3 of phase 3 (`phase3/tune.md`). |
| 67 | Tune: column help on the candidate table | met | tune: unit under each name, legend; test only, `CandidateTable_PutsTheUnitUnderEachColumnName_…`. |
| 68 | Tune: pagers for live candidates, finished candidates, past runs | met | tune: tests only, `CandidatesAndPastRuns_ArePaged_WithSeparateUrlKeys`, `Candidates_ArePaged_InTheSelectedRun`. |
| 69 | Tune start dialog: title, goal, candidate count, restart warning | met | tune: the dialog repeats the plan; test only, `StartTuning_AsksFirst_TheDialogRepeatsThePlan_…`. |
| 70 | Tune: Apply changes dialog | met | tune: asks once before saving; tests only, `ClickingApply_AsksFirst_SavesNothing_…`, `ClickingApply_ThenCancel_SavesNothing_…` and 3 more, plus `ApplyChangesDialogTests` `BeforeSave_*` (4). |
| 71 | Tune: Apply and Apply best off while a run is active or an apply is in flight | met | tune: test only, `OwnTuningRun_…` (the reason beside Apply best…). |
| 72 | Tune: tuning may start from a stopped model | met | tune: test `AStoppedModel_CanStillBeTuned_…`; seen on `fake-archive` (Stopped, "started with the saved settings"). |
| 73 | Job runner: header and subtitle | met | runner: title "Run a suite"; "one node at a time" is the Targets note; seen; `ShellMarkupTests.RunASuite_IsRebuilt_…`. |
| 74 | Job runner: Run select, three choices | met | runner: seen; `Runner_saves_suite…` (switches to "both"). |
| 75 | Job runner: Scenario suite select, absent for baseline only | met | runner: seen; `Runner_saves_suite…`. |
| 76 | Job runner: pinned scenario list and the suite line | met | runner: test `Runner_saves_suite…` (line and list); seen only with hand-picked scenarios: the suite line rests on the test (no saved suite in the demo). |
| 77 | Job runner: scenario checkboxes and "Create or edit scenarios" | met | runner: title and revision id; the link is in the Suite label ("edit scenarios"); seen; tests `Context_windows_…`, `Every_control_…`. |
| 78 | Job runner: suite name (90), Save off without a name or scenario, saved message | met | runner: tests `Every_control_…` (both reasons), `Runner_saves_suite…` (saves, the suite chosen); seen off. |
| 79 | Job runner: target deployments per node, any state | met | runner: plus the state and what the job does; seen in calm and `attention`; test `Each_target_shows_…`. |
| 80 | Job runner: no eligible deployment | met | runner: empty state with Add model and Models; test only, `An_installation_without_targets_…` (no demo state). |
| 81 | Job runner: `?model=` preselects a target | met | runner: test only, `A_model_in_the_address_arrives_ticked`. |
| 82 | Job runner: Run settings disabled when a suite is chosen | met | runner: with the reason and the way out; test only, `Runner_saves_suite…` (disabled, `why-jr-lock`, text); no saved suite in the demo. |
| 83 | Job runner: suite protocol checkbox, default on | met | runner: seen; `Runner_saves_suite…` (unticked, saved false). |
| 84 | Job runner: context windows input, int.Parse | met | runner: checked while typing; tests `Context_windows_are_checked_while_typing_…`, `Windows_are_read_as_the_job_reads_them` (6 cases); seen. |
| 85 | Job runner: repetitions 1 to 10, absent for baseline only | met | runner: `Every_control_…` (12 refused); seen. |
| 86 | Job runner: baseline explanation | met | runner: read in the code only (not pressed in the browser; `check.py` has no switch for a select). |
| 87 | Job runner: memory reserve checkbox | met | runner: seen. |
| 88 | Job runner: "Check serving impact", off without a target or scenario | met | runner: with its reasons; tests `Every_control_…`, `An_installation_…`; seen. |
| 89 | Job runner: serving impact per node, blocker as alert | met | runner: seen (checked state, calm); `BenchmarkJobsRequiresPerRunConsent…` (blocker per node). |
| 90 | Job runner: "Allow only the listed deployments to pause" | met | runner: seen; `BenchmarkJobsRequiresPerRunConsent…`. |
| 91 | Job runner: "Queue benchmark job", off while busy, with a blocker or without consent; message | met | runner: `BenchmarkJobsRequiresPerRunConsent…` (each reason, the message); seen queued. |
| 92 | Job runner: every change clears the preview | met | runner: `ClearPreview` on every field, and a target that turns off clears it: read in the code; seen after Queue ("not checked yet"). |
| 93 | Job runner: form disabled while a request is in flight | met | runner: fieldsets of cards 1 and 3, "Locked while the nodes answer."; read in the code only (the demo answers too fast to see). |
| 94 | Job runner: status line | met | runner: check and queue in card 4, field errors under the field, save and cancel as toasts; the tests above; seen. |
| 95 | Job runner: one panel per saved job | met | runner: partly by design: current jobs only (JR-01); every field of the old panel is in the row; All jobs is the evidence package's; tests `Current_jobs_lists_…`, `BenchmarkJobsRequiresPerRunConsent…`; seen running and recovery. evidence: met for its part: every job, finished ones too, is under All jobs, paged; E `AllJobs_IsTheOneListOfJobs…`; seen. Phase 8 (cov-a): both parts are built (phase 3 decision 3): Run a suite lists the current jobs, All jobs every saved job with its state, trials, restoration and publication, paged; seen at `/jobs#all` in the full demo state at 1366 dark (7 jobs, "1–7 of 7 jobs"). |
| 96 | Job runner: "Cancel remaining trials" on Queued and Running | met | runner: asks first; `BenchmarkJobsRequiresPerRunConsent…`; seen the dialog (running). The queued-job cancel text and a refused cancel: tests or code only. |
| 97 | Job runner: "Retry serving restoration" | met | runner: Recover (`#recover`) and Retry restoration…, asks first; `Current_jobs_lists_…`; seen in `attention` (dialog, Esc, the Recover address). evidence: the job opens at `#recover`, where the retry asks first; E `AFailedJob…`, `ADeploymentBack…`. |
| 98 | Job runner: "View model benchmarks" and "Refresh results" | met | runner: Results library in the head, refresh in the jobs header with the age; seen; `BenchmarkJobsRequiresPerRunConsent…` (refresh). |
| 99 | Job runner: "Private executions" panel | met | runner (section 4): partly: behind "Execution records" until the job page shows the base prompt, the note of a Failed, Cancelled or Partial execution and the per-field Match / Mismatch list (decision 13); `Execution_records_stay_reachable_…`; `check.py` opened the drawer. evidence: met: those parts are on the job page and the runner's drawer and `ScenarioExecutions` are removed; R `Execution_records_are_read_on_the_job_page…`, E `TheSelectedTrial_ShowsTheBasePrompt…`; seen (prompt, response, finish, window medians); field checks rest on tests (the demo's trials have none). The line added under runner decision 13 records the take-over; runner's section 4 still reads partly. Lead: met on the merged tree: the drawer is gone and the job page shows the prompt, the execution note and the field checks (evidence's tests above); runner's partly predates the take-over. |
| 100 | Evidence Board: header, subtitle, "Run a job" | met | evidence: the job bar carries the title, the sub-menu keeps Evidence Board, "Run again" opens Run a suite; seen; S. |
| 101 | Evidence Board: loading | met | evidence: "Loading saved results…" in a Region; read in the code only (the first render is too quick to see). |
| 102 | Evidence Board: empty panel | met | evidence: "No job has run yet" with Run a suite and Scenarios; test only, J `The_page_shows_an_honest_empty_state…` (no demo state has no job). |
| 103 | Evidence Board: not found | met | evidence: names the id, links All jobs and the Summary; read in the code; `check.py` cannot reach it without an address; not seen. summary: its part is the Summary's address; test `TheSummary_IsRebuilt_…`. |
| 104 | Evidence Board: collapsed "Job history" with one card per job | met | evidence: the All jobs tab (table, search, State and Suite filters, pager) and the switcher; E `AllJobs_IsTheOneListOfJobs…`; seen. |
| 105 | Evidence Board: "settled x/y" and "publication recorded x/y" in a tooltip | met | evidence: "x of y settled" under the word; Published of done trials as a column; seen; E `ABaselineOnlyJob…` (row text). |
| 106 | Evidence Board: "Standalone records" with its explanation | met | evidence: an All jobs row, a Suite filter entry, the footer link with the explanation; tests J `The_page_drills…`, E `AllJobs…`; not seen (no standalone record in the demo). |
| 107 | Evidence Board: job header panel | met | evidence: the bar (title, id, two badges, stamp, chips); the note in What failed's footer; the recovery note in What to do next; the plan in the Trials header and the plan chip; seen; J `The_page_says_which…` (note). |
| 108 | Evidence Board: stale job "Interrupted", restoration "Unverified" | met | evidence: Interrupted, "Restoration: Not verified", "Check <node>", "No Cancel: nothing runs this job."; test only, E `AnInterruptedJob…` (no demo state keeps a stale job). Lead: Run a suite now says the same for such a job ("Not verified", Interrupted in the failed tone): `An_interrupted_job_that_needs_recovery_reads_Not_verified_as_on_its_job_page`. |
| 109 | Evidence Board: message line | met | evidence: the stamp and the Trials note are live regions; outcomes are toasts or dialog refusals; test only, E `ARunningJob…` (role, toast). |
| 110 | Evidence Board: "Cancel remaining trials", one click | met | evidence: only with a live runner, asks first; test only, E `ARunningJob_CancelAsksFirst…` (no running job in the demo). |
| 111 | Evidence Board: "Retry serving restoration", one click | met | evidence: primary in the bar and in What to do next, asks first, a fit line from the product's preview; E `ADeploymentBack…`; seen in `attention,jobs` (dialog opened, not confirmed). |
| 112 | Evidence Board: "Compare with another run of this suite" | met | evidence: "Compare with", in the address as `compare`, Copy link; J `Suite_comparison…`; seen (the select with the two other runs). |
| 113 | Evidence Board: URL query job, scenario, trial, revision, window, node | met | evidence: plus `compare` and `repetition`; test only, J `Evidence_board_compares…`. |
| 114 | Technical baseline panel | met | evidence: one table, a block per deployment and window with its state; J `Suite_comparison…`, E `ABaselineOnlyJob…`; seen. |
| 115 | Technical baseline: "Prompt-cache trials" | met | evidence: an open card beside the table, for the selected block; seen. |
| 116 | Compare results: filters revision, node, window | met | evidence: Scenario, Window, Node (more than one), Compare with; J `Evidence_board_compares…`; seen. |
| 117 | Compare results: status lines when nothing can be compared | met | evidence: the "Not in this comparison" callout with each reason: J `Evidence_board_compares…`; the empty state with Trials: read in the code. |
| 118 | Compare results: scatter chart with numbered markers | met | evidence: numbered as the table, a link to the trial, a dashed ring for the compared job; seen. |
| 119 | Compare results: matrix | met | evidence: plus a Job column; another job's Inspect opens that job; J both compare tests; seen. |
| 120 | Compare results: "Compare outputs" toggle and Trial select | met | evidence: the Outputs tab, Trial select, the prompt once; J `Evidence_board_compares…`, `Suite_comparison…`; seen. |
| 121 | Model outputs: one card per deployment | met | evidence: field checks "n of m matched"; J `Suite_comparison…`; seen; no legacy run and no field checks in the demo. |
| 122 | Model outputs: rubric review summary | met | evidence: the Review line of each output and of the selected trial; read in the code only (no rubric scenario in the demo or the tests). |
| 123 | Model outputs: reason when a trial has no output | met | evidence: the cell's reason or "No output recorded for this trial."; read in the code; seen on the failed job's Outputs at 4K·2. |
| 124 | Trial records: per deployment a block | met | evidence: the Trials grid, a row per deployment (and scenario); seen; J `The_page_drills…`. |
| 125 | Trial records: restoration track and labels | met | evidence: one word per state in a column, the steps in What failed; E `ADeploymentBack…`, `AnInterruptedJob…`; seen (Restored, Settled not verified, Not needed, With the operator). |
| 126 | Trial records: publication track and note | met | evidence: the Published column, the trial's publication line, what a publication holds in the share dialog; test only, J `The_page_drills…`. |
| 127 | Trial records: scenario name button and median decode | met | evidence: the scenario in the Trials header (or the row when several), a Median column with per-window medians; seen; E (several scenarios). |
| 128 | Trial records: trial chips, reason only in a tooltip, "whole window" | met | evidence: cell buttons with written states, no tooltip, one wide cell; E `EveryTrialIsACell…`; seen (Done, Failed, Not reached). |
| 129 | Trial records: the three "not reached" reasons | met | evidence: E `EveryTrialIsACell…` (two), `AnInterruptedJob…` (no live runner); seen ("The job stopped before this trial."). |
| 130 | Trial records: "Show selected trial details" on narrow screens | met | evidence: by design, the trial opens under the grid at every width; seen at 400. |
| 131 | Inspector: scenario, model, node, window lines | met | evidence: the selected trial's title, node and runtime, Window line; seen. |
| 132 | Inspector trial detail | met | evidence: expected fields as Field / Check (Match, Mismatch); no Expected / Got, because the product stores only the field name and pass or fail (decision 7); E `TheSelectedTrial…`; seen. |
| 133 | Inspector: "Trial prompt" and "Response" | met | evidence: shown open; seen; R. |
| 134 | Inspector: "Review this output" | met | evidence: a button in the head (rubric scenarios); read in the code only. |
| 135 | Inspector: "Publishing opens once this execution has finished." | met | evidence: Share off with that sentence and the trials still to run; read in the code only (no running job in the demo). |
| 136 | Inspector: restoration note | met | evidence: the Restoration line of the selected trial; seen. |
| 137 | Inspector placeholder "Select a scenario …" | met | evidence: by design a trial is always selected; E `EveryTrialIsACell…` (the failed one on load). |
| 138 | Share this trial: toggle opening an inline block | met | evidence: a wide dialog, options left, snapshot right; E `SharingATrial…`; seen (dialog opened). |
| 139 | Share this trial: "Download private files (.zip)" | met | evidence: in the dialog's footer; read in the code only (the demo's outputs have no files). |
| 140 | Share this trial: public record text, conclusion 512, family 120 | met | evidence: E `SharingATrial…`; seen. |
| 141 | Share this trial: the checkboxes | met | evidence: M, J `The_page_drills…` (all unticked); seen. |
| 142 | Share this trial: size-limit error and "Preparing selected inputs…" | met | evidence: an alert with the way out, Publish off with its reason; read in the code; M covers the tick path. |
| 143 | AlmanacSubmit | met | bench: partly (its part, the dialog form); C `PublishDialog_ARefusalStays…`, P; the share dialog is the evidence package's. evidence: met for the share dialog (`Embedded`); E `SharingATrial…` (no credential, credential, a refusal stays); seen with no credential. Phase 8 (cov-a): both parts are merged: the dialog form (bench: C `PublishDialog_ARefusalStays…`, P) and the share dialog (evidence: E `SharingATrial…`). |
| 144 | AlmanacWithdrawal | met | bench: partly (its part, the dialog form); C `WithdrawDialog_…`, P; the share dialog is the evidence package's. evidence: met for the share dialog (bench's part, embedded); E `SharingATrial…` (the check present); the confirmation is bench's test. Phase 8 (cov-a): both parts are merged: the dialog form (bench: C `WithdrawDialog_…`, P) and the share dialog (evidence: E `SharingATrial…`). |
| 145 | Latest benchmark figures of a model | met | summary: Every model; test `Every_model_shows_…`; seen in `jobs` (1366 dark, 1920 dark and light) and `attention,jobs`. |
| 146 | Jobs that are running, queued or need recovery | met | runner: Current jobs, as rows 95 to 97. evidence: rows of All jobs with their state, the switcher's groups Running and Needs you; E `AllJobs…`; seen in `attention,jobs`. summary: Running now and Needs you; the suite line rests on test `Running_jobs_…` only (no demo state runs a suite); the recovery line seen in `attention`. |
| 147 | Tune: state of a model's latest tuning run | met | summary: the Tuning column and the winner line; tests `Every_model_…`, `Needs_you_…`; seen Completed ("no best setting") and Running ("candidate 1 of 7"). tune: the row is the summary's; Tune gives `ObjectLinks.TuningRun` (`ObjectLinksTests`). |

## Findings: _src/findings/30-evaluate.tsv

| Finding | Row | State | How checked |
|---|---|---|---|
| EB-01 | What failed opens first on a failed job; stepper; the table names the deployment | partly | evidence: met: What failed first, the stepper with the stop, the table names deployment, trial and reason (no time: not recorded); the same "why" in All jobs; E `AFailedJob…`; seen. runner: partly: the row's "why" is the job's note and each deployment's outcome; the shared "What failed" sentence is the evidence package's; seen in `attention`. summary: partly: no trial or trial counts in the line (they need all executions); `Needs_you_…`; seen. Phase 8 (cov-a): still partly: the runner's row gives the job's note and each deployment's outcome, not the board's sentence, and the Summary's line has no trial (it would need every execution read). |
| EB-02 | "What to do next", one group per cause | partly | evidence: a group per cause with Retry, logs, Services, start it yourself, Re-run, logs of the failed deployment; dialogs before retry and re-run; the footer says what happens to the finished results. Not drawn: the busy-node ordering with Services first (decision 4). E `ADeploymentBack…`, `ReRun…` and 1 more; seen. Phase 8 (cov-a): partly, by decision 4 of phase 3 (`phase3/evidence.md`): the busy-node form with Services first is not drawn. |
| EB-03 | Job states and the restoration badge, each with its own word | met | evidence: outcome and restoration words apart, All jobs filters by each; E `AllJobs…`, `AFailedJob…`. runner: met for the runner; `Current_jobs_lists_…`. summary: met for the Summary; `Needs_you_…`. Tests only. |
| EB-04 | State and restoration badges in the job bar, the same words everywhere | met | evidence: badges in the bar on load, the same words in All jobs and the switcher; seen; the runner differs for a stale job (evidence section 5). runner: met for the runner (its decision 12 words); tests, seen. summary: read in the code; words aligned at integration. Lead: aligned at integration: the runner reads an interrupted job's restoration as Not verified (changes.md 4.24) and Interrupted in the failed tone, as `JobWords` and the design have it; the Summary uses the same tone. Test `An_interrupted_job_that_needs_recovery_reads_Not_verified_as_on_its_job_page`. |
| EB-05 | Every planned trial is a cell with its own word | met | evidence: E `EveryTrialIsACell…`; seen. |
| EB-06 | Compare lists only results that exist; a callout names what is missing | met | evidence: J `Evidence_board_compares…`; seen. |
| EB-07 | No code token is shown | met | evidence: test only, E. |
| EB-08 | A failed trial's reason is text; no tooltip carries a reason | met | evidence: the reason in the selected trial and in What failed, no tooltip; test only, E (`[title]` absent). |
| EB-09 | The job title once; restoration and publication one column each | met | evidence: each tab one window at 1366 (1.00x to 1.02x); `check.py` heights; seen. |
| EB-10 | One term per restoration state | met | evidence: seen; E. runner: met for the words the job records carry; read in the code (`Restoration`). For a stale job the runner says "Needs recovery" and the job page "Not verified" (evidence section 5). Lead: aligned at integration, as EB-04. |
| EB-11 | A scenario is "title · id" once | met | runner: title · id in the suite list; `Runner_saves_suite…`. evidence: "title · last-8 id" in the Trials header and the Compare and Outputs toolbars; seen. |
| EB-12 | Every comparison row has a Job column | met | evidence: test only, J `Suite_comparison…` (with D-25). |
| EB-13 | The compared job is part of the link | met | evidence: test only, J both compare tests. |
| EB-14 | A baseline-only job reads "baseline only …"; no 0/0 | met | evidence: E `ABaselineOnlyJob…`; seen. |
| EB-15 | At phone width each compared result is a block | met | evidence: seen at 400 (Compare). |
| EB-16 | A trial cell is a button with aria-pressed | met | evidence: J `The_page_drills…`; seen. |
| JR-01 | The runner lists current jobs only; All jobs is one list | met | runner: `Current_jobs_lists_…`, `No_current_job_…`. evidence: All jobs is the one list; E `AllJobs…`. Tests only. |
| JR-02 | A running job's row shows counts, a progress bar, the deployment and Cancel… | partly | runner: met: progress bar, done / running / queued, deployment and node with the phase, Cancel…; seen running; `BenchmarkJobsRequiresPerRunConsent…`. evidence: partly: the bar shows progress and the Trials note the trial running now; no progress bar; E `ARunningJob…`. summary: partly: no time left and no tok/s (a scenario job stores no estimate; the product keeps medians per window only); `Running_jobs_…`, `A_deployments_trials_…`. Phase 8 (cov-a): still partly: the Summary has no time left and no tok/s (a scenario job stores no estimate; the product keeps medians per window), and the job bar has no progress bar. |
| JR-03 | Review aid "No targets": an empty state, Queue off with that reason | met | runner: test only, `An_installation_without_targets_…`. |
| JR-04 | Cancel… only on a running or queued job, in a dialog | met | runner: tests above; seen. evidence: Cancel only with a live runner, asks first, the reason when there is no runner; E `ARunningJob…`, `AnInterruptedJob…`. |
| JR-05 | Number and window fields fit their content; three cards across | met | runner: `c-jr-w8`, `c-jr-w22`; seen. |
| JR-06 | Every control that is off has its reason beside it | met | runner: settings lock, Save, targets, Check, Queue; `Every_control_…` (every disabled button tied to its reason); `check.py`. |
| JR-07 | One name per thing: "Run a suite", job, trials, Current jobs, All jobs | met | runner: seen. evidence: seen. summary: seen. |
| MB-01 | Each page has one Cancel naming its own job | met | bench: P `OwnBenchmark_CancelAsksFirst…`, `AnotherJobOnTheNode…`. tune: tests `OwnTuningRun_…`, `ABenchmarkOnTheNode_IsNamedAndLinked_AndThisPageOffersNoCancelForIt`. |
| MB-02 | First token p50 and p95, Answers and Errors are columns at 1366 and 1920 | met | bench: seen at 1366 and 1920; `check.py` (no sideways scroll at 1366 and 1920); on a phone the bar column folds. tune: first token p95, Answers and Score are columns at 1366; test `CandidateTable_…`; seen. |
| MB-03 | The start dialog and the running panel name what pauses | met | bench: seen (dialog and running card). runner: per node serves, Pauses (503), Keeps serving, Capacity; seen checked. tune: bench's panel and dialog; seen in `running`. |
| MB-04 | All six screens use the kit's card, table, state word, callout, dialog | met | bench: partly (this screen met); seen. runner: met; seen. evidence: met on this screen; seen. tune: met; `check.py` (rebuilt rules). summary: met; read in the code; seen. Phase 8 (cov-a): every package met it on its screen, and since phase 8 (parts, css) every part draws only option C; `check.py --no-others` 0 problems on the six screens' routes in the full demo state. |
| BT-01 | Targets grouped by node, with state and what the job does | met | runner: decision 5; `Each_target_shows_…`; seen in `attention`. |
| BT-02 | Run and Suite are the kit's select; a scenario named by title and revision id | met | runner: seen. |
| BT-03 | The plan is on the page before starting | met | tune: test `ThePlanIsOnThePage_…`; seen. |
| BT-04 | Past runs is a table with state words and icons | met | tune: met for its part; test `PastRuns_IsATableWithStateWords_…`. summary: `Every_model_…`; seen. |
| BT-05 | The served name in panels, dialogs, toasts, rows and titles | met | bench: met on this screen; C and P (the demo's served names equal its ids). evidence: seen; E. tune: tests `StartTuning_AsksFirst_…`, `AWinner_…`; seen. |
| BT-11 | Publishing shows the public snapshot first; Withdraw confirms | met | bench: met on this screen; P `PublishAndWithdraw…`. evidence: met on this screen; E `SharingATrial…`. Tests only. |
| CC-01 | One vocabulary | met | bench: partly (this screen met): Completed, Failed; Quiet, Noisy, Noise unknown; Right, Wrong; Valid, Invalid. runner: met for the runner, as EB-04. evidence: Match / Mismatch, "n of m matched"; E `TheSelectedTrial…`. tune: Running, Completed, Failed, Cancelled; Best, Accepted, Rejected, Failed; read in the code (`StatusWord`, `OutcomeBadge`); tests. summary: met; read in the code. Phase 8 (cov-a): each package met it on its screen (bench, runner, evidence, tune, summary); a job's words come from one place, `Ui/JobWords.cs` (phase 3 decision 4). |
| CC-02 | One empty-state pattern | met | bench: met on this screen; `check.py` (every empty state has an enabled next step). runner: no targets, no current job; tests; `check.py`. evidence: no jobs, no match, nothing to compare, baseline only; J empty; E All jobs; `check.py`. tune: "No tuning runs yet" with Start tuning… and Open Plan; test `NoRunsYet_…`; seen on `fake-archive`. summary: `First_use_…`, `An_installation_…`; seen in calm. |
| CC-04 | Progress stamps and status lines are live regions | met | bench: C (`aria-live="polite"`, role status); refusals are alerts. runner: impact and jobs bodies `role=status aria-live=polite`, blockers and errors `role=alert`; read in the markup. evidence: the stamp and Trials note; E `ARunningJob…`. tune: bench's panel; read in the code. summary: `First_use_…` (status, polite), `A_store_…` (alert). Not seen. |
| NAV-01 | Each kind has one list; the Summary links to each once | met | runner: met for the runner; seen. evidence: met; seen. summary: partly: the per-model jobs link is unfiltered; `Every_model_…`. Phase 8 (cov-a): met in phase 4: All jobs filtered by model (`ObjectLinks.AllJobsOf`); `EvidenceBoardPageTests.AllJobs_FiltersByModel_FromTheAddress_…`, `EvaluateSummaryTests.Every_model_shows_its_latest_attempt_…` (the jobs link). |
| NAV-02 | Every screen of the area is an entry of the Evaluate sub-menu | met | runner: seen (sub-menu, trail). evidence: crumb Evaluate / Evidence Board / the job; seen; S. summary: `TheSummary_IsRebuilt_…`, `NavMapTests`; seen. |
| NAV-03 | Fixed words: suite, job, trial, run | met | runner: seen. evidence: seen. summary: read in the code. |
| NAV-04 | The Benchmark Runs header links scenario results and saved runs; the Summary's "Every result" | met | bench: partly: Scenario results opens the Evidence Board, which has no filter by model today (decision 11), and Saved runs, in the Runs header; seen. summary: met; `Every_model_…`. Phase 8 (cov-a): met in phase 4: Benchmark's Scenario results opens `ObjectLinks.AllJobsOf(model)` (`ModelBenchmark.razor:193`); `EvaluateSummaryTests.Every_model_…`; `/jobs?model=fake-coder` passes `check.py`. |
| NAV-05 | Each date in the Summary opens that run | met | summary: partly: run dates go to Saved runs until phase 4; `Every_model_…`. Phase 8 (cov-a): met in phase 4: a date opens that run (`ObjectLinks.Run` puts the run id in the Saved runs address); `EvaluateSummaryTests.Every_model_…` asserts each date's link. |
| NAV-06 | The Summary shows the latest attempt of each kind, failed ones included | met | summary: `Every_model_…`; seen. |
| D-02 | Every Services link carries the node | met | bench: met on this screen; C `StartDialog_…`. evidence: What to do next, the retry dialog, Check node; E. tune: bench's GPU check; bench's tests. Tests only. |
| D-23 | The Benchmark page has no Cancel for a tuning run; it names and links it | met | bench: as MB-01. tune: as MB-01. |
| D-25 | Every comparison row keeps its own job | met | evidence: with EB-12; test only, J `Suite_comparison…`. |

## Findings: _src/findings/00-cross.tsv

| Finding | Row | State | How checked |
|---|---|---|---|
| XC-01 | Every screen has one place: five goals and a second bar | met | summary: met for Evaluate; `TheSummary_IsRebuilt_…`, `ShortcutsTests`, `HardeningTests`. No other note lists it. Met on this phase's screens only. Phase 8 (cov-a): every screen: `NavMapTests` and `ShellPartsTests.EveryRoutablePage_IsCoveredByTheTemplatesAbove` (every routable page has a place), `shellwidth.py` on all routes in the full demo state; each phase met it on its own screens. |
| XC-02 | A model name opens its Overview from every screen | partly | The finding names serve, model, model-failed, node, model-settings, not-found and chat, none a screen of phase 3. No package note lists it. Phase 8 (cov-a): Tune is a screen of this phase: see the phase 8 line in the other files. every screen: links from `ObjectLinks` (`ObjectLinksUsageTests`); runtime names from one function (`LlamaCppEditing.RuntimeName`), and a text probe of the 88 routes in the full demo state found no other spelling; a failed model's cause on its Overview and Settings (phase 2 row 73, phase 5 MO-11). Still partly: Tune names its candidates and its plan with the planner's words ("Max num seqs 8", "max batched tokens") where the editor says "Concurrent requests"; the labels are stored in each tuning run and published, so renaming them is a change to the planner, not a small fix. |
| XC-03 | An action asks first when it stops serving, … | met | bench: partly (this screen met): start, cancel, publish and withdraw each ask first; P, C. tune: met: Cancel and Apply ask first; tests. Runner, evidence and summary do not list it. Met on this phase's screens only. Phase 8 (cov-a): every screen: each phase met it on its screens; `check.py --no-others` opened every dialog of the 88 routes in the full demo state and closed it with Esc, and afterwards the models and nodes were in the states the state set starts with. |
| XC-04 | Every action reports its outcome next to the control or in the save bar | not this phase | The finding names model-settings, scenarios, model-logs, backup, keys, access and mcp, none a screen of phase 3. No package note lists it. |
| XC-05 | Failure text: the object, the cause in plain words, the next step | met | runner: met: no exception text; failures name the object and the cause; `Context_windows_…` and the Plain() rule. evidence: partly: the page's own failures name the object and the cause with no exception text, but a failed trial's reason is the text the product stored, and for an HTTP error that includes the runtime's raw JSON body (seen on `…d3b002`: "Trial 4K·2 failed: The model returned HTTP 503: {"error":{"message":"The fake model is still loading",…}}."); read in the code; seen at 1366 dark. Lead: the raw body is gone: `BenchmarkJobResults.PlainReason` keeps the status and the body's own message ("The model returned HTTP 503: The fake model is still loading."); the saved record keeps the raw text. Tests `PlainReasonTests`. Still partly: the cross row covers other phases' screens, and a job's saved note can hold an exception message (summary section 3), which belongs to Orchestration. Phase 8 (cov-a): every screen: the two catch-alls left on phase 1 and 2 screens print plain words now (the takeover banner, `FailureText.Of`; the move dialog's Start, `ModelLifecycleWords.Refusal`, which also names an unreachable agent now: before, "The HTTP/2 server reset the stream…" reached the user); tests `TakeoverBannerTests.ATakeoverThatFailsOnTheMasterSaysTheCauseInPlainWordsWithoutTheExceptionsText`, `PlacementEditorTests.MoveDialog_StartWhenTheTargetNoLongerAnswers_SaysSoInPlainWords`, `ModelControlsTests`. Every other exception message a page prints is a product exception's sentence (read in the code, listed in `phase8/cov-a.md`); a text probe of the 88 routes in the full demo state found no exception text. |
| XC-06 | A disabled control has its reason as visible text next to it | met | runner: met; `check.py` in calm and `attention`. No other note lists it. Met on this phase's screens only. Phase 8 (cov-a): every screen: `check.py --no-others` (no disabled control without a visible reason) 0 problems on the 88 routes in the full demo state. |
| XC-07 | What the user comes to check is on screen on arrival | partly | tune: partly: the plan, causes and figures are on screen; a candidate's raw output is folded behind "Full output" (decision 5: the run's stored text, a vLLM traceback, kept folded because the container's log is usually gone); test `ThePlanIsOnThePage_…_AndNothingIsCollapsed`. evidence: met: nothing collapsed; seen. Phase 8 (cov-a): every screen: a probe of the 88 routes in the full demo state found two folded parts only: Tune's "Full output" and a node's "Update by hand" when its agent can update itself (phase 6, the design's state). Partly, by decision 5 of phase 3 (`phase3/tune.md`). |
| XC-08 | Each figure appears once per screen, with its window or source | met | runner: met: one count per figure; the page is 1.23x calm, 1.25x `attention`; `check.py` heights. No other note lists it. Met on this phase's screens only. Phase 8 (cov-a): every screen: each figure once in each phase's tests and notes (Settings looked at again in the full state: no figure twice); long lists paged with a stated size (Models, All jobs, Releases, MCP tools: tests of their phases); `check.py` printed the height of all 88 routes at 1366 and 1920 in the full demo state. |
| XC-09 | One set of components in one stylesheet | not this phase | The finding names keys, tokens, profile, install, almanac, scenarios, chat and node, none a screen of phase 3. No package note lists it. |
| XC-10 | One definition per count, used by the top bar, the Overview and Models | not this phase | The finding names overview, serve, operate and system-states, none a screen of phase 3. No package note lists it in section 4. |
| XC-11 | No table drops a column or scrolls sideways at 1366 px and wider | met | bench: partly (this screen met): `check.py` at 1366 and 1920. runner: met at 1366 and 1920; on a phone the jobs table drops Deployment now and Serving restoration; `check.py`; seen at 400. Met on this phase's screens only. Phase 8 (cov-a): every screen: `check.py --no-others` (nothing scrolls sideways inside a card at 1366 and 1920) 0 problems on the 88 routes in the full demo state. |
| XC-12 | Every state is an icon plus a word; contrast; announcements | partly | evidence: partly (this screen met): states are icon plus word, no value only in a tooltip, the selected trial pressed; contrast measured on the default states only; `contrast.py`. Phase 8 (cov-a): `contrast.py --no-others` 0 text nodes under the floor on the 88 routes in both themes, full demo state (each route's default state); a state is an icon and a word on every screen (each phase). Still partly, as the design rated it: no screen reader was run, and the states behind tabs, switches and dialogs were not measured for contrast. |
| XC-13 | The Capabilities panel and the Recovery banner use the shared card and banner | not this phase | The finding names model and system-states, none a screen of phase 3. No package note lists it. |

## Rows no package listed

None. Every row of `_src/cov/30-evaluate.tsv` (1 to 147) and every finding of `_src/findings/30-evaluate.tsv` is in
at least one package's section 4. The five cross findings no package lists (XC-02, XC-04, XC-09, XC-10, XC-13) name no
screen of this phase and are marked `not this phase`, as the brief asks.
