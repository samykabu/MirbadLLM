# Phase 3, package "runner": Run a suite

Branch `redesign/c-phase3-runner`, worktree `work/c-p3-runner`, preview port 8094 (container `mirbadllm-p3-runner`).
Design screen `job-runner` (`_src/pages/job-runner.html`). Route `/benchmark-jobs`.

## 1. What the package is and its state

State: done. Built, tested (bUnit and unit tests), seen in the browser at 1366 dark in the calm and `attention`
fleets, `check.py`, `contrast.py` and `keys.py` clean in both. What no demo state shows is listed in section 4 as
resting on tests.

The page is rebuilt in option C (`<CPage>`, `[RebuiltPage]`): a stepper with five steps (What to run, Settings,
Targets, Serving impact, Queue), three cards in reading order (1 What to run with 2 Settings, 3 Targets, 4 Serving
impact and queue) and a Current jobs card under them.

Files:

| File | What |
|---|---|
| `src/MirbadLLM.Web/Components/Pages/BenchmarkJobs.razor` | the page (owned) |
| `src/MirbadLLM.Web/Components/Pages/BenchmarkJobs.razor.css` | new, layout only (owned) |
| `src/MirbadLLM.Orchestration/Benchmarking/ScenarioJobs.cs` | shared, small: a new public `ModelJobService.PlanScenarioTarget` and two records (section 2). No existing behaviour changed. Reason: the brief says the target row must use the product's own rules ("never guess"); the rules (`ScenarioWindowSupported`, `ScenarioWindows`, `ScenarioSettings`) and `ScenarioCatalog` are private or internal to Orchestration |
| `src/MirbadLLM.Web/Components/Ui/ObjectLinks.cs` | shared, one line: `ObjectLinks.JobRecover(Guid)` |
| `tests/MirbadLLM.UnitTests/Web/RunASuiteTests.cs` | new: 8 bUnit tests of the page (14 cases) |
| `tests/MirbadLLM.UnitTests/Benchmarking/ScenarioTargetPlanTests.cs` | new: 3 tests of `PlanScenarioTarget` |
| `tests/MirbadLLM.UnitTests/Benchmarking/JobResultsTests.cs` | `Runner_saves_suite_before_selecting_models_and_reopens_it` updated to the new markup (and now also checks the locked settings) |
| `tests/MirbadLLM.UnitTests/Benchmarking/ModelJobServiceTests.cs` | `BenchmarkJobsRequiresPerRunConsentAndCancelsAfterThePageReconnects` updated: Check again, the blocker per node, the pause tick, the queued row with its count, Cancel… asks first, a cancelled job leaves Current jobs |
| `tests/MirbadLLM.UnitTests/Web/ObjectLinksTests.cs` | one assertion for `JobRecover` |
| `tests/MirbadLLM.UnitTests/Web/ShellMarkupTests.cs` | `/benchmark-jobs` leaves the "old frame" theory; new fact `RunASuite_IsRebuilt_KeepsItsPlaceUnderEvaluate_AndLeavesTheOldFrame` (same pattern as Models and the Playground) |
| `phase3/runner-job-runner-1366*.png` | screenshots (section 4) |

`Ui/ScenarioExecutions.razor` is not edited (evidence package).

## 2. What another package may call or rely on

- **Address of Recover:** `ObjectLinks.JobRecover(id)` = `jobs?job=<id N>#recover`. The evidence package gives its
  recovery section (the "What to do next" card) the id `recover`, or the tab `tab-recover` (the phase 2 hook of
  `shell.js` opens a tab named by the hash). Seen in the browser: Recover leads to
  `/jobs?job=00000000000000000000000000d3a001#recover`.
- **All jobs:** the runner links "All jobs" to `jobs` (the Evidence Board). When the evidence package names the All
  jobs tab, the lead changes the two links (`runner-all-jobs` and the empty state's) to `jobs#<tab>`.
- **`ModelJobService.PlanScenarioTarget(ModelDefinition, ScenarioPlan, IReadOnlyList<ScenarioRevision>)`** returns
  `ScenarioTargetPlan(Runs, Skips, KeepsSettings, Trials, Baselines)`; `ScenarioWindowSkip(Window, Scenario, OverContext)`
  (Scenario null = technical baseline). Same rules as the job; the vision requirement is not part of it (it needs
  the probe evidence at run time). The Summary or the board may use it for a plan.
- **`BenchmarkJobs.ParseWindows(string)`** (internal static): the windows as the job reads them, or the error sentence.
- **`data-testid`s:** `runner-page`, `runner-steps`, `runner-step-{what|settings|targets|impact|queue}`, `runner-what`,
  `runner-mode`, `runner-suite`, `runner-suite-line`, `runner-scenario-list`, `runner-edit-scenarios`,
  `runner-suite-name`, `runner-save-suite`, `runner-save-result`, `runner-windows`, `runner-windows-error`,
  `runner-repetitions`, `runner-protocol`, `runner-reserve`, `runner-settings-locked`, `runner-targets`,
  `runner-target-table`, `runner-node-<node>`, `runner-target-<id>`, `runner-state-<id>`, `runner-does-<id>`,
  `runner-skips-<id>`, `runner-no-targets`, `runner-impact`, `runner-impact-state`, `runner-impact-<node>`,
  `runner-blocker-<node>`, `runner-allow-pauses`, `runner-plan`, `runner-check`, `runner-queue`,
  `runner-check-result`, `runner-queue-result`, `runner-jobs`, `runner-jobs-count`, `runner-jobs-note`,
  `runner-jobs-refresh`, `runner-records`, `runner-all-jobs`, `runner-jobs-empty`, `runner-jobs-table`,
  `runner-job-<key>`, `runner-job-state-<key>`, `runner-job-restoration-<key>`, `runner-job-trials-<key>`,
  `runner-job-outcome-<key>`, `runner-job-open-<key>`, `runner-job-cancel-<key>`, `runner-job-recover-<key>`,
  `runner-job-retry-<key>`, `runner-cancel-dialog`, `runner-retry-dialog`, `runner-records-drawer`.
  An `ActionButton` that is off has `<testid>-why`. Section ids: `jr-what`, `jr-settings`, `jr-targets`, `jr-impact`,
  `jr-jobs`. `?model=<id>` still ticks that target.

## 3. Decisions and differences from the design

1. **Counts.** "N running or queued" is `ModelJobService.ScenarioPlansRunning` (what the top bar's Evaluate count
   reads); "N need recovery" and which jobs are listed for it come from `JobRecoveryWatch` (as `FleetStatus`; the
   page falls back to `JobRecovery.From` on the same rule when no watch is registered, in tests). So the runner agrees
   with the top bar and Activity, including the watch's 15 s cache.
2. **Current jobs** = jobs with a live runner (queued or running) plus jobs that need recovery. A finished or cancelled
   job leaves the list. The trial counts come from `BenchmarkJobResults.Build` (the board's own reading).
3. **Cancel…** only for a live runner whose job reads Queued or Running; it asks first (`ConfirmDialog`, two texts:
   queued, running). A refusal (no live runner any more) stays in the dialog. **Recover** for every job that needs
   recovery. **Retry restoration…** stays where the product offers it today (job record "Recovery required", no live
   runner), asks first, keeps `RetryScenarioRecoveryAsync`; a restoration that is still not back is a refusal in the
   dialog. Nothing runs on load (bUnit test).
4. **Recover is a default button, not primary** as drawn: BUILD-PHASE0 rule 5, one primary per view (Queue job or
   Check serving impact is the primary of the page).
5. **Targets, what the job does** (product rules, `ScenarioBatches.cs` / `ScenarioJobs.cs`): Ready and every window
   keeps its settings, "Tests it as it runs."; Ready otherwise, "Restarts it at each window, then puts it back.";
   Stopped, "Starts it for the test, then stops it."; Failed, off ("Off: it failed and cannot run until it starts
   again. Open it"); Starting or Stopping, off ("Off until it is Ready or Stopped."), because the preflight refuses
   such a deployment ("must be ready or stopped"). A target that is off leaves the plan. State not read: on, "State
   not read: the check reads it." A Ready model with a restart pending says the check refuses it while it runs other
   settings. The node row says what the preflight would refuse for the whole node: a model starting or stopping, a
   job running there, a job waiting for its restoration there.
6. **Skipped windows** are said in advance in the row ("Skips 8K: over its advertised context.", "Skips 4K for
   <scenario>: no room for its output."), from `PlanScenarioTarget`. Not said in advance: a scenario that needs a
   vision model (decided by the probe evidence when the job runs) and scenarios of an archived revision of a suite
   (their titles are not in the page's list).
7. **Plan line** "up to N trials and M baselines · node-a, then node-c": "up to" because of the vision rule above.
   **No duration** ("about 25 min" in the design): the product has no estimate for a suite. **No free memory** on the
   node rows ("38.2 GiB free"): the capacity readings come from the check, in card 4.
8. **Queue** is shown once Check is on (or after a check); while Check is off it would only repeat that the check
   comes first. **Check** says why it is off: busy, no deployment, no target, more than 8 targets, no scenario,
   more than 32 scenarios, windows, repetitions. The product's limits are checked before the click, so its exception
   text is never reached; its own refusal sentences (ArgumentException, InvalidOperationException) are shown after
   "The check could not run:"; anything else is said in plain words.
9. **Context windows** are parsed while typing: digits only, 256 to 2,097,152, up to 8, blanks between commas are
   ignored, duplicates dropped (as `Distinct()` did). The error is under the field (`role=alert`, `aria-invalid`).
   Repetitions out of 1 to 10 are reported the same way.
10. **Scenario ids** are the last 8 hex digits of the revision id. The five built-in scenarios share the first 8
    ("f9548a1d"), so the product's first-8 form printed five equal ids. Suite ids keep the first 8 (as today).
    The evidence package should use the same form for EB-11.
11. **Save suite**: the saved message is a toast and the suite becomes the chosen one (row 78); a refusal is a
    `ResultLine` under the button.
12. **Words**: product restoration words in the area's vocabulary: Verified = Restored, No changes = Not needed,
    Operator takeover = With the operator, Recovery required = Needs recovery, a stale Pending/Restoring = Not
    verified. A stale job (saved Queued/Running, no runner) reads Interrupted. A job is titled by
    `JobRecovery.Title` ("Benchmark job · …" when it has no suite), the shared name of a job; the design's "Technical
    baseline" title is not used.
13. **Execution records.** The Evidence Board today shows, for each execution: title, deployment, state, start
    time (compare table), trials with state and reason, elapsed / first token / tokens / decode / finish reason /
    quality / field-check count, medians and ranges per window, trial prompt, response, Review this output, share.
    It does **not** show: the scenario's base prompt (`Scenario.Prompt`), the execution's note when the execution is
    Failed, Cancelled or Partial (it shows it only for Skipped and Restore required), and the per-field Match/Mismatch
    list in the selected trial (only in the Outputs comparison, as Passed/Failed). So the runner keeps
    `ScenarioExecutions` reachable behind "Execution records" (a drawer, read only when opened) and no longer draws it
    under the form. Hand-over in section 5.
    **Taken over by the evidence package:** the job page shows the base prompt, the execution note and the per-field
    Match / Mismatch list, so the "Execution records" button and drawer, `ScenarioExecutions` and the drawer test are
    removed (`evidence.md`).
14. **Height at 1366**: 942 px calm (1.23x), 959 px in `attention` (1.25x, eight targets), 898 px with one job in the
    list. Card 1 (five built-in scenarios, the save row and the settings) sets the height.
15. **MLX targets**: the product's filter (`ScenarioInputs.Supports`) excludes MLX, so the design's MLX target cannot
    appear.

## 4. Coverage

`_src/cov/30-evaluate.tsv` (rows by line number):

| Row | State | How checked |
|---|---|---|
| 73 header "Benchmark job runner" | met: title "Run a suite"; "one node at a time" is the Targets note | seen 1366 dark; ShellMarkupTests `RunASuite_IsRebuilt_…` |
| 74 Run select, three choices | met | seen; `Runner_saves_suite…` (switches to "both") |
| 75 Scenario suite select, absent for baseline only | met | seen; `Runner_saves_suite…` |
| 76 pinned list and the suite line | met ("1 pinned scenario revision · 512K context · 2 repetitions", "Archived scenario" kept) | `Runner_saves_suite…` (line and list); seen only by hand-picked scenarios (no saved suite in the demo) |
| 77 scenario checkboxes and "Create or edit scenarios" | met: title and revision id; the link is in the Suite label ("edit scenarios") | seen; `Context_windows_…`, `Every_control_…` |
| 78 suite name (90), Save off without name or scenario, saved message | met | `Every_control_…` (both reasons), `Runner_saves_suite…` (saves, suite chosen); seen off |
| 79 targets per node, runtime, any state | met, plus state and what the job does | seen calm and `attention`; `Each_target_shows_…` |
| 80 no eligible deployment | met: empty state, Add model and Models | `An_installation_without_targets_…` (no demo state) |
| 81 `?model=` preselects | met | `A_model_in_the_address_arrives_ticked` |
| 82 settings locked with a suite | met, with reason and the way out | `Runner_saves_suite…` (disabled, `why-jr-lock`, text) |
| 83 suite protocol checkbox, default on, not for baseline | met | seen; `Runner_saves_suite…` (unticked, saved false) |
| 84 context windows, int.Parse | met: checked while typing | `Context_windows_are_checked_while_typing_…`, `Windows_are_read_as_the_job_reads_them` (6 cases); seen |
| 85 repetitions 1 to 10, absent for baseline | met | `Every_control_…` (12 refused); seen |
| 86 baseline explanation | met | read in the code (not pressed in the browser; `check.py` has no switch for a select) |
| 87 memory reserve tick | met | seen |
| 88 Check off without target or scenario | met with reasons | `Every_control_…`, `An_installation_…`; seen |
| 89 serving impact per node, blocker as alert | met | seen (checked state, calm); `BenchmarkJobsRequiresPerRunConsent…` (blocker per node) |
| 90 allow pauses tick when something pauses | met | seen; `BenchmarkJobsRequiresPerRunConsent…` |
| 91 Queue off while busy, blocker, no consent; message | met | `BenchmarkJobsRequiresPerRunConsent…` (each reason, message); seen queued |
| 92 every change clears the preview | met (ClearPreview on every field; a target that turns off clears it too) | read in the code; seen after Queue ("not checked yet") |
| 93 form disabled while a request is in flight | met (fieldsets of cards 1 and 3, "Locked while the nodes answer.") | read in the code; the demo answers too fast to see |
| 94 status line | met: check and queue in card 4, field errors under the field, save and cancel as toasts | tests above; seen |
| 95 one panel per saved job | partly by design: current jobs only (JR-01); every field of the old panel is in the row (title, Open, state, restoration, node and model, note, recovery note, deployment outcomes). All jobs is the evidence package's | `Current_jobs_lists_…`, `BenchmarkJobsRequiresPerRunConsent…`; seen running and recovery |
| 96 Cancel on Queued and Running | met, asks first | `BenchmarkJobsRequiresPerRunConsent…`; seen the dialog (running) |
| 97 Retry serving restoration | met: Recover (`#recover`) and Retry restoration…, asks first | `Current_jobs_lists_…`; seen in `attention` (dialog, Esc, Recover address) |
| 98 View model benchmarks, Refresh | met: Results library in the head, refresh in the jobs header with the age | seen; `BenchmarkJobsRequiresPerRunConsent…` (refresh) |
| 99 Private executions | partly: behind "Execution records" until the job page shows the three missing parts (section 3.13) | `Execution_records_stay_reachable_…`; `check.py` opened the drawer |
| 146 jobs running, queued, needing recovery (runner side) | met for the runner (Current jobs); Summary and All jobs are other packages | as rows 95 to 97 |

Findings (`_src/findings/30-evaluate.tsv`, `00-cross.tsv`), runner side:

| Finding | State | How checked |
|---|---|---|
| EB-01 | partly: the row's "why" is the job's note and each deployment's outcome; the shared "What failed" sentence is the evidence package's | seen `attention` |
| EB-03 | met for the runner (job word and restoration word apart) | `Current_jobs_lists_…` |
| EB-04 | met for the runner (same words as section 3.12) | tests, seen |
| EB-10 | met for the words the job records carry | read in the code (`Restoration`) |
| EB-11 | met: title · id in the suite list | `Runner_saves_suite…` |
| JR-01 | met | `Current_jobs_lists_…`, `No_current_job_…` |
| JR-02 | met: progress bar, done / running / queued, deployment and node with the phase, Cancel… | seen running; `BenchmarkJobsRequiresPerRunConsent…` |
| JR-03 | met | `An_installation_without_targets_…` |
| JR-04 | met | tests above; seen |
| JR-05 | met (`c-jr-w8`, `c-jr-w22`) | seen |
| JR-06 | met: settings lock, Save, targets, Check, Queue | `Every_control_…` (every disabled button tied to its reason); `check.py` |
| JR-07 | met: "Run a suite", "job", "Current jobs", "All jobs" | seen |
| MB-03 | met: per node serves, Pauses (answer 503 while paused), Keeps serving, Capacity | seen checked |
| MB-04 | met | seen |
| BT-01 | met (section 3.5) | `Each_target_shows_…`; seen `attention` |
| BT-02 | met (kit selects; title and revision id) | seen |
| CC-01 | met for the runner | as EB-04 |
| CC-02 | met: no targets, no current job | tests; `check.py` |
| CC-04 | met: impact body and jobs body are `role=status aria-live=polite`; blockers and errors `role=alert` | read in the markup |
| NAV-01, NAV-02, NAV-03 | met for the runner | seen (sub-menu, trail) |
| XC-05 | met: no exception text; failures name the object and the cause | `Context_windows_…` and the Plain() rule |
| XC-06 | met | `check.py` calm and `attention` |
| XC-08 | met: one count per figure; the page is 1.23x / 1.25x | `check.py` heights |
| XC-11 | met at 1366 and 1920; on a phone the jobs table drops Deployment now and Serving restoration | `check.py`; seen 400 |

Rests on tests or code only: no targets (80), the locked settings and the suite line (76, 82: no saved suite in the
demo), a skipped window (no demo model has an advertised context), a Starting or Failed target's off reason in the
calm fleet (seen in `attention`), the form lock while checking (93), a refusal of Cancel or Retry, the queued-job cancel
text.

Tests (final code): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` 6,424 tests, 0 failed, 6,411 passed, 13 skipped.

Checks run (final code, preview on 8094): `check.py --only benchmark-jobs --no-others` calm 0 problems, `attention` 0
problems; `contrast.py` the same, 208 and 332 text nodes, 0 under the floor; `keys.py` calm 186 of 186, `attention`
184 of 184 (the two notes are the Tune page's). The last calm `check.py` run happened while a job queued from the page was still running: it measured the page with the job's row (898 px, 1.17x) and opened and closed its Cancel dialog with Esc (4 dialogs opened), without confirming. Seen at 1366 dark (calm, checked, running, the cancel dialog,
`attention` with the recovery row and the retry dialog), 400 dark and 1920 light (calm); keyboard: Tab order through
card 1, Space ticks a target, Esc closes the retry dialog with focus on Cancel first.

Screenshots (1366 dark): `runner-job-runner-1366.png` (calm), `-checked.png` (serving impact checked),
`-running.png` (a queued job running, full page), `-cancel-dialog.png`, `-recovery.png` (`attention`, full page),
`-retry-dialog.png`.

Demo: the calm fleet has no job; the running state was made on this container from the page itself (one scenario,
fake-coder, the pause allowed, Queue; it ends in seconds). The `jobs` demo state was not available to this package.

## 5. For the lead

- **Hand-over to the evidence package** (row 99): show on the job page (a) the scenario's base prompt, (b) the
  execution's note when it is Failed, Cancelled or Partial (e.g. "Start the model before running a scenario."),
  (c) the per-field Match / Mismatch list of the selected trial. Then remove the "Execution records" button and
  drawer from the runner (`runner-records`, `runner-records-drawer`, `OpenRecordsAsync`), and `ScenarioExecutions`
  has no caller left. Also: give the recovery section the id `recover` (contract 3), and use the last-8 revision id
  (decision 10) if EB-11 is drawn there.
- **All jobs link**: change `jobs` to `jobs#<all jobs tab>` once named (two places in `BenchmarkJobs.razor`).
- **routes.json**: move `/benchmark-jobs` to `rebuilt`.
- **c.css wish**: `.c-stepper .c-fail` and `.c-run` style only `button::before`; this stepper uses links, so a failed
  step shows its number, not "!". Add `a::before` (and `li > div::before`) to those two rules, as `.c-done` has.
- **Demo wish**: a saved suite, and a model with `AdvertisedContext` below a common window, would let rows 76, 82
  and the skipped window be seen.
- **Not built, no source**: the plan's duration, free memory per node in the Targets card, a node's offline state in
  the Targets card (the preflight refuses it when checked).
- Phase 0 note still true: the pause banner's "Stop benchmark…" for a scenario job is the banner's, not this page's.
