# Phase 3, package tune: a model's Tune page

Branch `redesign/c-phase3-tune`, worktree `work/c-p3-tune`, preview port 8093. Wave 2.

## 1. What it is and where it stands

The Tune page of a model (`/models/{id}/tune`) in option C, design screen `model-tune`, the twin of the Benchmark page,
and the "ask once before saving" form of the Apply dialog (changes.md 4.8, missed.md 4.11).

State: done. Built, tested (full suite green, section 6), seen in the browser in the `jobs`, `running` and `attention`
demo states, notes written.

The first worker stopped at an account limit after commit 323847a ("WIP … unchecked"). That commit moved the node
reads (plan, deployment check, config hash) and the poll loop from `OnInitializedAsync` to `OnAfterRenderAsync`, keyed
on `firstRender`. That was wrong: when `OnInitializedAsync` yields, the first render is the loading card, `_loaded` is
still false, and the node was never read (Start tuning stayed off for good; 7 of 16 page tests failed). Fixed in
b0306f7: the reads run once after the first render that shows the runs, the poll loop starts once, and a page closed
while the node answers starts no loop (the token is taken before the await, so a disposed `_cts` is never touched).

Files:

| File | Change |
|---|---|
| `Pages/ModelTune.razor` | rebuilt: `<CPage>`, `[RebuiltPage]` |
| `Pages/ModelTune.razor.css` | replaced: layout of the Plan part only (`c-tu-*`) |
| `Ui/ApplyChangesDialog.razor` (shared) | new `OpenBeforeSaveAsync`; `OpenAsync`, `OpenForPendingAsync`, `OpenRestartAsync`, `OnFinished` unchanged |
| `Ui/ObjectLinks.cs` (shared) | new `TuningRun(modelId, runId)` = `models/<id>/tune?run=<runId>`, with a test |
| `Ui/StartJobDialog.razor`, `Ui/JobProgressPanel.razor` | not changed: Tune passes what bench.md section 2 says |
| `Ui/ModelHeader.razor` | not changed (no tab count, no "new" word: decision 6) |
| `tests/.../Benchmarking/Fakes/BenchmarkFakes.cs` | `FakeCluster.ConfigHashThrows` (an unreachable agent) |

Tests: `Web/ModelTunePageTests.cs` (new, 18), `Web/ModelTuneApplyTests.cs` (moved to the new markup; the apply test now
checks the question comes first; three new apply tests), `Web/ModelTuneLegacyApplyTests.cs` (nothing saved while the
dialog asks; a refused save stays in the dialog in plain words), `Web/ApplyChangesDialogTests.cs` (four new tests of the
before-save form), `Web/ObjectLinksTests.cs`.

## 2. What another package may rely on

- **Address of one run:** `ObjectLinks.TuningRun(modelId, runId)` opens the page with that run in Result (query
  `run`; an unknown id falls back to the newest run). The Runs card has the id `results` (`models/<id>/tune#results`).
  The page's part tabs are `result`, `notes`, `plan`, `history` (`tune-parts-tab-<part>`, panel `tabpanel-<part>`).
- **Apply before save** (shared, for any page that applies settings it has not saved yet):
  `ApplyChangesDialog.OpenBeforeSaveAsync(ModelDefinition merged, IReadOnlyList<SettingChange> changes, double
  ownBudgetGiB, bool running, string what, Func<Task<Outcome?>> save)`. `save` returns null when saved, or the refusal,
  which stays in the dialog with nothing changed. A running model gets "Save, apply at next restart"
  (`<TestId>-save-only`, raises `OnFinished(false)`) and "Save and restart now" (saves, then the restart of
  `OpenAsync`, `OnFinished(true)`); a stopped model gets one "Save settings" (`OnFinished(false)`). Cancel saves
  nothing and raises nothing. Test ids added: `apply-stopped`, `apply-later-note`.
- **Test ids of the page:** `model-tune` (root), `tune-loading`, `tune-not-found`, `tune-unavailable`, `tune-start`
  (start form), `start-tuning` (+ `start-tuning-why` when off), `tune-held` (another job holds the node, linked),
  `tune-runs` (`aria-busy` until the node was read), `tune-run-note`, `tune-run-error`, `tune-winner`, `apply-best`,
  `tune-no-winner`, `tune-results`, `candidate-<i>`, `candidate-apply-<i>`, `candidate-current-<i>`, `tune-notes-table`,
  `tune-plan`, `tune-history`, `history-row-<runId>`, `view-<runId>`, `tune-history-empty`, `tune-latest`,
  `tune-dialog` (StartJobDialog), `apply-dialog` (ApplyChangesDialog). The running card is bench's `job-progress`.
- **Hooks:** `data-shortcut="tune"` on Start tuning…, `data-tip="tune"` on the goal select (keys.py uses both).
- **Behaviour another page may count on:** nothing starts, cancels or applies on load; the prerender and the first view
  never wait on the node's agent (an offline node's page shows its runs at once, Start off with "Reading the plan…").

## 3. Decisions, and where the build differs from the design

1. **Node reads after the first view.** The runs come from the store; the plan, the deployment check and the config
   hash ask the node, and an offline node took 10 s to fail. The page renders its runs first (prerender included),
   with the Runs card busy and Start tuning off with "Reading the plan…", then reads the node. Seen: `fake-archive` on
   the offline demo-old shows its page in 0.2 s and the plan after 5.6 s.
2. **The search a run used is not shown** (design: "Interactive chat · Quick" on the Result line and in Past runs).
   A `TuningRun` stores its goal but not its search or ticked steps, so the page shows the goal only.
3. **Applied column reads "Current" or "not current"** (design: "not applied"). The product knows only whether the
   winner's settings are the saved ones (config hash), not whether they were ever applied.
4. **The failed-run callout** names the model and the time, gives the cause (`ModelJobService.FailureCause`) and the
   run's own restore note ("Restored the saved settings; the model is Ready again." or why not), with Log and Tune
   again. It does not name the candidate (design: "at candidate 2, Max num seqs 32"): the run's error does not say
   which candidate it was, and guessing from the last row would be wrong when an earlier candidate failed normally.
   The Log button has no time ("Log at 21:44" in the design): the run keeps no log position.
5. **Full output stays behind "Full output"** in Scores and notes (design: a link "Full output in the log"). The
   reason's cause line is always visible; the raw text (a vLLM traceback) is what the run stored, and the log of that
   candidate's container is usually gone by the time someone reads the run. So the run's own text is kept, folded.
   This is the one fold on the page (XC-07 partly).
6. **No count and no "1 new" on the model header's Tune tab** (BUILD-PHASE2 decision 3, build-phase3 item 2): the
   product does not record which runs a person has seen. Past runs carries the count instead.
7. **The Plan table** puts each phase as a header row with its own sentence and adds "What it tries" per step (the
   product has both texts), instead of a Phase column. Combined steps (KV cache × prefix caching, speculative × CUDA
   graphs) tick their two dimensions under one title.
8. **Not tunable** shows the product's sentence for the model (`TuningSupport.RefusalFor`), Go to Benchmark, Settings
   for TensorFold, and one line naming the runtimes that can be tuned. The design's list of the other reasons is a
   review aid; each reason appears when it applies (bUnit, NIM and TensorFold).
9. **Start tuning is not pre-blocked when a recovery job holds the model** (the header says "A job holds it", as on
   `fake-archive` in `attention`). The product's service refuses the start (`ModelBusyException`, an
   `InvalidOperationException`), and the refusal stays in the start dialog. Benchmark behaves the same. Not clicked
   in the demo, to start nothing; the catch is read in the code.
10. **While a run is active** the Result part shows "Measured so far" with a Running row, and "Latest finished run"
    under it with Apply best… off and its reason. The Runs pager reads "0–0 of 0 candidates" before the first
    candidate ends (the shared Pager's words).
11. **Height at 1366** (KIT rule 1): 830 px (1.08×) with the `jobs` run, 863 px (1.12×) with `attention`'s banner, 768
    while running. Under 1.25×.

## 4. Coverage

`_src/cov/30-evaluate.tsv` (line number, first words), then findings and missed.md. "Test" names a test in
`tests/MirbadLLM.UnitTests/Web/`; "seen" means seen at 1366 dark on port 8093.

| Row | Item | State | How checked |
|---|---|---|---|
| 25 | Start dialog: maintenance line, global or node | met (bench's dialog; Tune passes the model) | bench tests; seen in `running` (pause callout in the card) |
| 26 | Start dialog: GPU idle check, Services link with node | met (bench's) | bench's StartJobDialog tests; Tune passes ModelId only |
| 27 | Progress panel heading, served name | met | seen in `running` ("Tuning fake-coder · Balanced"); test ProgressPanel_ShowsWhatTheCurrentCandidateTriesToAchieve |
| 28 | Progress panel phase, "Candidate n of about m" | met | seen in `running`; same test |
| 29 | Progress bar, Elapsed, Left | met (bench's panel) | seen in `running` |
| 30 | "API paused (503)" names node and models | met | seen in `running` ("demo-dgx is paused; demo-pc keeps serving") |
| 31 | Cancel tuning asks first, only its own job | met | test OwnTuningRun_ShowsWhatIsMeasuredSoFar_ApplyIsOffWithItsReason_AndCancelAsksFirst; seen in `running` (dialog opened, closed with Escape, job still running) |
| 44 | Model header, Tune tab current | met | seen; check.py |
| 45 | Not found, Go to Models | met | test UnknownModel_SaysSo_WithGoToModels |
| 46 | Refused state, nothing else rendered | met (decision 8) | test AModelThatCannotBeTuned_KeepsTheProductsSentence_AndShowsNothingElse |
| 47 | Lede "you apply the winner" | met | seen (card note); dialog sentence in test StartTuning_AsksFirst_… |
| 48 | Error and info callouts where the action was taken | met | tests ARefusedStart_IsReportedInTheDialog_WhichStaysOpen, SaveFailure_StaysInTheDialog_InPlainWords_AndNothingRestarts, ApplyOnAStoppedModel_…; toasts in AfterApplyAsync (read in the code) |
| 49 | "Measured so far" live table, paged | met | seen in `running`; test OwnTuningRun_… |
| 50 | Goal select, description, earlier names | met | tests GoalSelector_IsASelect_…, ARunUnderAnEarlierGoalName_SaysSo_…; Past runs footer seen |
| 51 | Cost: Takes, candidates, pause, restarts | met | seen (form rows and footer); test IsARebuiltPage_… (footer line) |
| 52 | Start tuning off with its reason | met | tests ABenchmarkOnTheNode_IsNamedAndLinked_…, StartTuning_IsOffWithItsReason_WhileTheModelStarts_AndWhenNoStepIsTicked, ASlowNode_DoesNotHoldThePage_… |
| 53 | "Customize the search" expander | met (no expander: Search field + Plan part) | seen; test ThePlanIsOnThePage_BeforeAnythingStarts_AndNothingIsCollapsed |
| 54 | Scoring, guards, re-measure rule | met | test GoalSelector_IsASelect_…_AndThePlanShowsItsScoring |
| 55 | Search Quick / Full / Custom; small tune Full / Custom | met | tests SearchSelector_DefaultsToQuick_…, LlamaCppModel_StartsWithEveryStepTicked_…, SearchCustom_IsARealChoice_… |
| 56 | Method line, max model len and budget never change | met | seen (Plan footer) |
| 57 | Ordered plan with baseline wording, phases, skip reasons | met (decision 7) | tests Plan_CombinedStepTitleLeadsItsRow_…, AStoppedModel_CanStillBeTuned_…; seen |
| 58 | Per-step ticks; per-value ticks in Custom | met | tests CustomSearch_TicksEachValue_…, TickingAStep_UnderQuick_SwitchesToCustom |
| 59 | Candidates fact and the list in order | met | seen; test ThePlanIsOnThePage_… |
| 60 | Takes fact, recomputed while running | met | seen |
| 61 | Result note line | partly: no search (decision 2) | seen; test PastRuns_IsATableWithStateWords_… |
| 62 | Failed-run callout with Log and Tune again | met, without the candidate (decision 4) | test PastRuns_IsATableWithStateWords_AndADateOpensThatRunInResult (cause, restore note, Log, Tune again) |
| 63 | Winner panel and Apply best, nothing-to-apply wordings, legacy note | met | tests AWinner_IsNamedWithItsGain_…, LegacyWinner_SaysWhatItActuallyRan_…, CurrentBadge_IsDrivenBySettingsHash_… |
| 64 | Candidate table: every figure a column; details in Scores and notes | met, full output folded (decision 5) | tests CandidateTable_PutsTheUnitUnderEachColumnName_…, ResultRows_ShowTheDescription_…, FailureReasons_…, ARunUnderAnEarlierGoalName_…_AndNoise; seen |
| 65 | Score bars and run notes | met | seen (Scores and notes); test ResultRows_… |
| 66 | Past runs table, empty state, View, pager | partly: no search column (decision 2); "not current" (decision 3) | tests PastRuns_IsATableWithStateWords_…, NoRunsYet_ShowsTheEmptyStateWithItsNextSteps; seen |
| 67 | Column help: unit under each name, legend | met | test CandidateTable_PutsTheUnitUnderEachColumnName_… |
| 68 | One pager per part | met | tests CandidatesAndPastRuns_ArePaged_WithSeparateUrlKeys, Candidates_ArePaged_InTheSelectedRun |
| 69 | Start dialog repeats the plan | met | test StartTuning_AsksFirst_TheDialogRepeatsThePlan_… |
| 70 | Apply asks once before saving | met | tests ClickingApply_AsksFirst_SavesNothing_…, ClickingApply_ThenCancel_SavesNothing_…, ApplyBest_RestartNow_…, RestartRefusedForMemory_…, ApplyChangesDialogTests BeforeSave_* (4) |
| 71 | Apply off while tuning runs or applies | met | test OwnTuningRun_… (reason beside Apply best…) |
| 72 | Tuning may start from a stopped model | met | test AStoppedModel_CanStillBeTuned_…; seen on `fake-archive` (Stopped, "started with the saved settings") |
| 147 | Latest tuning state on the Summary | summary package's; Tune gives `ObjectLinks.TuningRun` | ObjectLinksTests |

Findings:

| Finding | State | How checked |
|---|---|---|
| MB-01, D-23 | met: one Cancel, its own run, asks first; a benchmark that holds the node is named and linked | tests OwnTuningRun_…, ABenchmarkOnTheNode_IsNamedAndLinked_AndThisPageOffersNoCancelForIt |
| MB-02 | met (Tune's part): first token p95, Answers and Score are columns at 1366 | test CandidateTable_…; seen |
| MB-03 | met (bench's panel and dialog, passed by Tune) | seen in `running` |
| MB-04 | met: kit card, table, state word, callout, dialog | check.py (rebuilt rules) |
| BT-03 | met | test ThePlanIsOnThePage_… ; seen |
| BT-04 | met (Tune's part) | test PastRuns_IsATableWithStateWords_… |
| BT-05 | met: served name in the panel, dialogs, toasts, table labels | tests StartTuning_AsksFirst_…, AWinner_…; seen |
| CC-01 | met: Running, Completed, Failed, Cancelled; Best, Accepted, Rejected, Failed | read in the code (`StatusWord`, `OutcomeBadge`); tests |
| CC-02 | met: "No tuning runs yet" with Start tuning… and Open Plan | test NoRunsYet_…; seen on `fake-archive` |
| CC-04 | met (bench's running panel is a live region; Tune's callouts use `Callout`) | read in the code |
| D-02 | met (bench's GPU check) | bench's tests |
| XC-03 | met: Cancel and Apply ask first | tests above |
| XC-07 | partly: the plan, causes and figures are on screen; the raw output of a candidate is folded (decision 5) | test ThePlanIsOnThePage_…_AndNothingIsCollapsed |

changes.md section 4: 4.1, 4.2, 4.4, 4.7, 4.8 and 4.9 met (rows above); 4.3 is bench's GPU check; 4.5 (MB-02) met;
4.10 is the benchmark's. missed.md section 4: 4.3 met (row 46), 4.5 met (row 49), 4.11 met (row 70), 4.15 met (rows
55 and 72), 4.17 met in bench's dialog.

## 5. For the lead

- Move `/models/fake-coder/tune` to `rebuilt` in `tools/ui-check/routes.json`; `/models/fake-archive/tune` with
  `attention` is worth a line too (the offline node).
- Shared files touched: `Ui/ApplyChangesDialog.razor` (new `OpenBeforeSaveAsync`; the old entry points and texts are
  unchanged, `ApplyChangesDialogTests` green) and `Ui/ObjectLinks.cs` (`TuningRun`). Model settings still uses
  `OpenAsync` / `OpenForPendingAsync` as before.
- No rule wanted in `c.css`.
- Decision 9 (start not pre-blocked while a recovery job holds the model) is the product's behaviour on both
  Benchmark and Tune; if the owner wants it off with a reason, it is one line in each page's blocked-reason chain.
- The demo cannot show a winner or an Accepted candidate (demo.md section 2); winners, Apply and the legacy note rest
  on bUnit tests.

## 6. Checks run

All on port 8093, image `mirbadllm-demo:p3-tune` built from b0306f7 plus the restore-note change (64949d3).

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors.
- `dotnet test tests/MirbadLLM.UnitTests` (whole project, final tree c869dce): 6,482 tests, 6,469 passed, 13 skipped, 0 failed.
- `jobs`: check.py `--only models/fake-coder/tune --no-others`: 0 problems (1366: 830 px, 1.08×; 7 states pressed, 4
  dialogs opened). contrast.py: 322 text nodes, 0 under the floor. keys.py: 186 of 186 checks passed. The tuning
  runs of `fake-coder` (`/api/models/fake-coder/tuning`) were byte-identical before and after check.py and keys.py;
  `/api/tuning` had no current job.
- `attention`: check.py on `models/fake-coder/tune` and `models/fake-archive/tune`: 0 problems; contrast.py: 392 text
  nodes, 0 under the floor; both models' runs unchanged, no tuning job started.
- `running`: check.py and contrast.py on `models/fake-coder/tune`: 0 problems, 266 text nodes, 0 under the floor. The
  running job (`51e339c8…`) was the same and still running after the checks and after opening and closing the
  cancel dialog.
- Prerender: `curl /models/fake-coder/tune` answers in under 0.3 s with the runs, `aria-busy` and "Reading the plan…".
  `fake-archive` (offline node): runs card in 0.2 s, plan in 5.6 s, no page error.
- Playwright: 400, 1366 and 1920 in dark and light, each part: no horizontal scroll, no page or console error.
  Keyboard: Tab order runs header, model tabs, Cancel tuning…, the part tabs (one stop, arrows inside), Benchmarks,
  Settings, the pager.
- Screenshots (1366 dark): `tune-model-tune-1366.png` (Result, `jobs`), `-1366-notes.png`, `-1366-plan.png`,
  `-1366-history.png`, `-1366-running.png`, `-1366-cancel-dialog.png` (`running`).

Not checked: keys.py in `attention` and `running` (run once, in `jobs`); a click on Start tuning in the demo (to start
nothing); Apply in the demo (no winner exists there).

Test totals of the last full run (c869dce): 6,482 total, 6,469 passed, 13 skipped, 0 failed.
