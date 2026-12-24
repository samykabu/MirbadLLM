# Phase 3, package evidence: the Evidence Board as a job page

Branch `redesign/c-phase3-evidence`, worktree `work/c-p3-evidence`, preview port 8092 (container `mirbadllm-p3-evidence`).
Design screens `evidence` and `evidence-failed`. Route `/jobs`.

## 1. What it is and where it stands

State: done. Built, tested, seen in the browser on the `jobs` and `attention,jobs` demo states, `check.py`,
`contrast.py` and `keys.py` clean. The first session stopped at an account limit after commit 2bdd541 (unchecked); a
second session checked that commit, fixed the counts of none and one in What to do next and the Cancel and Re-run
dialogs, added the tests, completed section 4 and re-ran every check of section 6 on the final code. Section 6 has
the checks; section 5 what the lead must do.

The Evidence Board is option C's job object page (`<CPage>`, `[RebuiltPage]`): a job bar (switcher, short id, the
job's outcome and its serving restoration as two badges, the progress stamp as a live region, the actions) and tabs
with counts. A job that failed, stopped part way, was interrupted or needs recovery opens on **What failed**; a
baseline-only job opens on **Baseline**; every other job on **Trials**. Then Compare, Outputs, Baseline (when the job
took one) and **All jobs**, the one list of every job.

Files:

| File | Change |
|---|---|
| `Pages/JobResults.razor` and `.css` | rebuilt: job bar, tabs, What failed, What to do next (`id="recover"`), All jobs, the Cancel, Retry restoration and Re-run dialogs |
| `Ui/JobTrials.razor` and `.css` (new) | the Trials tab: the grid of trial cells and the selected trial |
| `Ui/JobWords.cs` (new) | the status words of a job, a restoration, a trial; short ids; `4K·2` labels |
| `Ui/EvidenceBoard.razor` and `.css` | rebuilt: the Compare and Outputs tabs (`Part`), choices kept in the address |
| `Ui/SuiteBaselineResults.razor` and `.css` | rebuilt: the Baseline tab |
| `Ui/ScenarioShare.razor` | rebuilt: "Share this trial…" opens a wide dialog |
| `Ui/TrialReviewSummary.razor` | a line for a key-value list ("2 reviewers · accuracy 4.5") |
| `Ui/ScenarioExecutions.razor` | deleted: no caller left (section 3, decision 9) |
| `Ui/AlmanacSubmit.razor` (bench's, shared) | one addition: `Embedded` draws only the snapshot pane of a caller's dialog; `PublishLabel` and `PublishFromDialogAsync()` for the caller's confirm button. The other two looks are unchanged |
| `Pages/BenchmarkJobs.razor` (runner's, shared) | removed the "Execution records" button, drawer, `OpenRecordsAsync` and its three fields; nothing else |
| `phase3/runner.md` | one line under decision 13 |
| tests | `Web/EvidenceBoardPageTests.cs` (new, 11), `Benchmarking/JobResultsTests.cs` (5 page tests moved to the new markup), `Web/RunASuiteTests.cs` (the drawer test replaced), `Benchmarking/ModelJobServiceTests.cs` (the share test opens the dialog), `Web/ShellMarkupTests.cs` (`/jobs` is a rebuilt page) |

No change to `Orchestration`: the re-run queues through the product's existing `PreviewScenarioPlanAsync` and
`QueueScenarioPlanAsync` (decision 3).

## 2. What another package may rely on

- **Addresses.** `ObjectLinks.Job(id)` opens a job; `#trials`, `#compare`, `#outputs`, `#baseline`, `#all`, `#failed`
  open that tab (tab buttons `tab-<name>`, panel `tabpanel-<name>`); `#recover` opens What failed with the card
  `id="recover"`. `jobs#all` (no job) opens All jobs on the newest job. The page reads its address parameters `job`,
  `scenario`, `trial`, `compare`; `EvidenceBoard` reads `revision`, `window`, `node` and `repetition` from the same
  address. Inspect and "Inspect trial and files" lead to `jobs?job=<that job>&scenario=…&trial=…#trials`.
- **Words.** `JobWords.State(group)`, `JobWords.Restoration(group)`, `JobWords.Restoration(RestorationState, stale)`,
  `JobWords.Trial(state)` return the word, tone and icon; the Summary may use them so the words agree.
  `JobWords.NeedsAttention(group)` is the rule of "Needs you" in the switcher and of the What failed tab.
- **Test ids.** Bar: `job-bar`, `job-switch`, `job-switch-menu`, `job-switch-<key>`, `job-id`, `job-outcome`,
  `job-restoration`, `job-stamp`, `job-run-again`, `job-cancel`, `job-retry`, `job-check-node`, `job-no-cancel`,
  `job-rerun`, `job-tabs`, `job-tab-<tab>`, `job-tab-<tab>-count`, `job-panel-<tab>`, `job-suite`, `job-plan`,
  `job-nodes`. Dialogs: `job-cancel-dialog`, `job-retry-dialog` (`job-retry-fit`, `job-retry-fit-unknown`),
  `job-rerun-dialog` (`job-rerun-node`), `share-dialog`. What failed: `failed-steps`, `failed-table`,
  `failed-<model>`, `failed-note`, `recover`, `recover-serving`, `recover-missing`, `recover-retry`, `recover-logs`,
  `recover-services`, `recover-start`, `recover-rerun`. Trials: `jobs-tree`, `trials-note`, `trials-plan`,
  `model-<model>`, `trial-<scenarioKey>-<window>-<repetition>`, `restoration-<model>`, `publication-<scenarioKey>`,
  `trial-detail`, `trial-title`, `trial-state`, `trial-publication`, `trial-facts`, `trial-reason`, `trial-note`,
  `trial-fields`, `trial-prompt`, `trial-response`, `trial-checks`, `trial-review`, `share-open`. Compare and
  Outputs: `evidence-board`, `evidence-row`, `compare-link`, `compare-copy`, `compare-missing`, `compare-empty`,
  `output-column`, `output-reason`, `outputs-prompt`, `outputs-count`. Baseline: `baseline`, `baseline-row`,
  `baseline-cache`. All jobs: `jobs-groups`, `jobs-find`, `jobs-state`, `jobs-suite`, `jobs-count`, `job-<key>`,
  `job-why-<key>`, `job-restoration-<key>`, `jobs-standalone-link`, `jobs-pager`, `jobs-clear`. States: `jobs-loading`,
  `jobs-error`, `jobs-empty`, `jobs-not-found`.
- **AlmanacSubmit `Embedded`** (for any later share dialog): put it in the dialog body, give the dialog's confirm
  button `PublishLabel` and `Action="() => submit.PublishFromDialogAsync()"`.

## 3. Decisions and differences from the design

1. **Status words** follow `_work/progress/30-evaluate.md`. A job that lost its runner while restoring reads
   Interrupted and "Restoration: Not verified" with "Check <node>" (Services of that node), as changes.md 4.24 says.
   The runner's Current jobs calls the same job "Needs recovery" (its `RestorationWord` puts the recovery list first);
   the lead should pick one (section 5).
2. **What failed** is shown for a job whose outcome is Failed, Partial or Interrupted, or whose serving set is not
   back. A Cancelled job that is back opens on Trials (it is the operator's choice, not a failure). Its count is the
   number of deployments not finished or not back, including a model the job paused without testing it
   (`Roster.Unverified`, missed.md 4.8: "not under test"). The steps are the deployments in the job's order (node,
   then id) with "Restore serving, <node>" after each node the job touched; the step where the job stopped is
   `aria-current="step"`. The product does not record when a trial failed, so the design's "at 13:41" is not written.
   The footer of What to do next says what happens to the job's finished results, with the count in words that fit
   it: none ("No trial of this job finished, so it has no result to compare or share."), one, or several. The
   interrupted and recovery jobs reach it with none.
3. **Re-run was built, at the level a job request can express.** A `ScenarioPlan` is scenarios × deployments ×
   windows × repetitions; it cannot name single trials, and with a suite the windows must equal the suite's. So
   "Re-run N trials…" queues the same plan (same scenarios, windows, repetitions, protocol, suite, memory reserve)
   for the deployments that have a trial without a result, without the technical baseline. N is what the job will run
   (`ModelJobService.PlanScenarioTarget`, the runner's helper); the dialog says how many of them already have a result
   here ("Of these, 5 already have a result here: a job runs every window and repetition of its plan on each
   deployment, so it cannot run only the 7 without one."). On the failed demo job that is 12 trials for 7 missing.
   Opening the dialog runs the product's serving-impact check (read only) and names, per node, what the new job
   pauses or what blocks it; Queue is off with the blocker as its reason. Confirming queues with the pauses the dialog
   named as the consent (`QueueScenarioPlanAsync`). It is offered on a finished job with scenarios: not
   while a runner is live and not on a stale job (saved Running, runner gone). A job saved Interrupted is finished and
   offers it, as the `attention` job `…d3a001` does. The design's waiting time ("about 9 min") has no source and is
   not written.
4. **Retry restoration…** keeps `RetryScenarioRecoveryAsync`, is offered where the product offered it (job record
   "Recovery required", no live runner), asks first, and is the bar's primary button. Its dialog asks the product's
   fit preview (`PlacementFit`, as the Overview and the editor do) for each deployment not back and prints its own
   sentence with Fits now / Does not fit now / not known; when it does not fit, it says a retry now fails the same
   way and links Services on that node. Without a fit preview it says it is not known. No figure is made up.
   The design's "Node busy" variant where Services leads the card is not drawn: the card always offers Services.
5. **Cancel remaining trials…** only while a runner is live (and "Cancel job…" for a queued job); the dialog is the
   runner's text. Nothing runs, cancels, retries, previews or queues on load.
6. **Trial cells.** Every planned trial is a `c-ocard` button with its written state and the decode rate (Done) or its
   label; the selected one is `aria-pressed="true"` and opens under the grid. A whole window is one wide cell
   (`colspan`). On load the failed trial is selected, else the running one, else the first done. An execution that
   recorded no trial at all (a refused start) gets one cell across the row, "no trial recorded", whose pane gives its
   state, note and base prompt. More than 9 columns wrap the cells inside one column, so a large plan never scrolls
   sideways. The reason is in the selected trial (not in the cell): the product's reasons are long sentences.
7. **The selected trial** has three columns: the facts (decode and elapsed, first token, tokens in · cached · out,
   finish, contention, quality score, "n of m matched", review, the window's done of planned with median and range,
   the execution's note, restoration), the prompt (the trial prompt starts with the scenario's base prompt; input
   files are listed under it) and the response, and the field checks as Field / Check with Match or Mismatch.
   **Expected and Got are not drawn:** the product stores only the field name and pass/fail (`AnswerCheck`).
   Long prompts and responses scroll inside their box. The per-file Download list of the design is not drawn; the
   files are in the share dialog's zip, as before.
8. **Publication words.** "No publication recorded here" stays (the ledger proves only what it recorded); "Published"
   when it did. The Published column is "x of y" done trials, linked to Publishing, with the published trials named.
9. **Execution records** (the runner's hand-over): the base prompt, the note of a Failed, Cancelled or Partial
   execution and the Match / Mismatch list are on the job page, so the runner's drawer and `ScenarioExecutions` are
   gone. Standalone records stay: a row of All jobs and an entry of its Suite filter, with the explanation in the
   footer ("scenario sweeps saved without a job, including records older than jobs, so they have no plan and no
   serving restoration"); `jobs?job=standalone` opens them as a job page.
10. **Compare** lists only results with a finished trial at the window; a callout "Not in this comparison" names each
    other deployment and why (no trial at this window, window skipped with its reason, still to run, every trial
    failed with its reason, not reached). With nothing to compare the card is an empty state with Trials. Every row has
    a Job column ("this job" or the other job's time linked to it, with its short id) and its Inspect opens that job
    ("Inspect in 11 Dec"). The chart is first token (right) against decode (up), numbered as the table, a dashed ring
    for the compared job. The address (`compare`, `revision`, `window`, `node`) is printed with Copy link, which copies
    the absolute address. Under 700 px each result is a block (the design's `.eb-cmp` rules).
11. **Outputs** has its own tab with a Trial select (window · repetition), the prompt once, a column per deployment
    (this job and the compared one) with timing, tokens, fields, quality, review and the output; a missing output
    gives its reason. The Trial choice is in the address (`repetition`).
12. **Baseline** is one table, a block per deployment and window with its state (Done, Failed with its error, Pending
    while the job runs, Not measured), and the prompt-cache trials of the selected block beside it. A workload preset
    measures four client levels, so with six blocks the table scrolls inside its card (30 rem); the design drew two.
13. **All jobs**: search (title, deployment, id), State (Running or queued, Failed, Partial, Interrupted, Cancelled,
    Completed, Needs recovery, each with its count), Suite (each suite, Technical baseline, Without a suite,
    Standalone records), the pager (8, 16, 25). Columns Job, State, Trials with the "why" line (EB-01: running trial,
    the failed trial and its reason, not reached, cancelled, no live runner), Serving restoration with "x of y
    settled", Published of done trials. A baseline-only job reads "baseline only · N measurements, no trials to count".
14. **The switcher** lists Running, Needs you, the five newest finished and the standalone records, then All jobs and
    Run a suite. **Run again** opens Run a suite (the runner has no address for a suite, so it does not preselect).
15. **Short ids** are the last 8 hex digits (job, suite, revision), as the runner decided: the first 8 are shared by the
    built-in scenarios and by the demo's jobs.
16. **Share this trial…** is one wide dialog: options on the left (the same seven ticks and two fields), the snapshot
    on the right with "goes to <destination>", Copy, and the callout "Publishing makes this snapshot visible to
    everyone" (or "No publisher credential on this installation", or "Published with the options selected now" with
    Open publication), then Check publication status and Withdraw… (bench's `AlmanacWithdrawal`, which asks first and
    says the links stop working and that it cannot be undone). The dialog's own button publishes; a refusal stays in
    the dialog. Publish is off with its reason without a credential, while inputs are read, and over the size limit.
    The zip of private files is in the footer. The design's review-aid states are real states here.
17. Left out of the design: the design's "about 1 min each" and the per-trial running time ("38 s so far"), the job's
    end time and duration in the stamp ("ended 13:52 · ran 52 min"): the product stores none of them per trial or per
    job. The stamp is "N of M trials", with "read Ns ago" while the job runs.

## 4. Coverage

Rows of `_src/cov/30-evaluate.tsv` by line number. "Seen" = seen in the browser at 1366 dark on the demo (`jobs`, and
`attention,jobs` for the recovery job). Tests: E = `Web/EvidenceBoardPageTests`, J = `Benchmarking/JobResultsTests`,
R = `Web/RunASuiteTests`, M = `ModelJobServiceTests.SharingAndRemovingAnOriginalKeepsOneWithdrawalReceipt`,
S = `ShellMarkupTests.TheEvidenceBoard_IsRebuilt…`.

| # | Row | State | How checked |
|---|---|---|---|
| 95 | Runner: one panel per saved job (evidence side: every job, finished ones too, is under All jobs, paged) | met for my part (the runner's Current jobs is runner's) | E `AllJobs_IsTheOneListOfJobs…`; seen |
| 97 | Runner: Retry serving restoration (evidence side: the job opens at `#recover`, where the retry asks first) | met for my part | E `AFailedJob…` (`#recover`), `ADeploymentBack…` (asks first) |
| 99 | Runner "Private executions" (note, base prompt, medians, trial lines, prompt, output limit, Match/Mismatch, review, response, share) | met (runner side removed; job side mine) | R `Execution_records_are_read_on_the_job_page…`, E `TheSelectedTrial_ShowsTheBasePrompt…`; seen (prompt, response, finish, window medians) |
| 100 | Header, subtitle, "Run a job" | met: the job bar carries the title, the sub-menu keeps Evidence Board; "Run again" opens Run a suite | seen; S |
| 101 | Loading | met: "Loading saved results…" in a Region | read in the code (the first render is too quick to see) |
| 102 | Empty "No benchmark results yet" | met: "No job has run yet" with Run a suite and Scenarios | J `The_page_shows_an_honest_empty_state…` (no demo state has no job) |
| 103 | Not found | met: names the id, All jobs and Summary | read in the code; `check.py` cannot reach it without an address; not seen |
| 104 | Job history cards, URL selects | met: All jobs tab (table, search, State and Suite filters, pager) and the switcher | E `AllJobs_IsTheOneListOfJobs…`; seen |
| 105 | settled x/y, publication x/y in a tooltip | met: "x of y settled" under the word; Published of done trials as a column | seen; E `ABaselineOnlyJob…` (row text) |
| 106 | Standalone records with explanation | met: All jobs row, Suite filter entry, footer link with the explanation | J `The_page_drills…`, E `AllJobs…`; not seen (no standalone record in the demo) |
| 107 | Job header panel (title, outcome, restoration, note, recovery note, plan line) | met: bar (title, id, two badges, stamp, chips); note in What failed's footer; recovery note in What to do next; plan in the Trials header and the plan chip | seen; J `The_page_says_which…` (note) |
| 108 | Stale "Interrupted", restoration "Unverified" | met: Interrupted, "Restoration: Not verified", "Check <node>", "No Cancel: nothing runs this job." | E `AnInterruptedJob…` (no demo state keeps a stale job) |
| 109 | Message line | met: stamp and Trials note are live regions; outcomes are toasts or dialog refusals | E `ARunningJob…` (role, toast) |
| 110 | Cancel remaining trials, one click | met: only with a live runner, asks first | E `ARunningJob_CancelAsksFirst…` (no running job in the demo) |
| 111 | Retry serving restoration, one click | met: primary in the bar and in What to do next, asks first, fit line from the product's preview | E `ADeploymentBack…`; seen in `attention,jobs` (dialog opened, not confirmed) |
| 112 | Compare with another run of this suite, not in the URL | met: "Compare with", in the address as `compare`, Copy link | J `Suite_comparison…`; seen (select with the two other runs) |
| 113 | URL job, scenario, trial, revision, window, node | met, plus `compare` and `repetition` | J `Evidence_board_compares…` |
| 114 | Technical baseline tables, error, Pending, No measurement | met: one table, a block per deployment and window with its state | J `Suite_comparison…`, E `ABaselineOnlyJob…`; seen |
| 115 | Prompt-cache trials expander | met: open card beside, of the selected block | seen |
| 116 | Filters revision, node, window | met: Scenario, Window, Node (more than one), Compare with | J `Evidence_board_compares…`; seen |
| 117 | Status lines when nothing to compare | met: "Not in this comparison" callout with each reason; empty state with Trials | J `Evidence_board_compares…` (callout); empty state read in the code |
| 118 | Scatter chart with numbered markers | met: numbered as the table, link to the trial, dashed ring for the compared job | seen |
| 119 | Matrix columns, Inspect | met, plus Job column; other job's Inspect opens that job | J both compare tests; seen |
| 120 | Compare outputs toggle, Trial select | met: Outputs tab, Trial select, prompt once | J `Evidence_board_compares…`, `Suite_comparison…`; seen |
| 121 | Output cards (prompt, decode, first token, legacy timing, tokens, quality, field checks, output, Inspect) | met; field checks "n of m matched" | J `Suite_comparison…`; seen (no legacy run or checks in the demo) |
| 122 | Rubric review summary | met: Review line of each output and of the selected trial | read in the code (no rubric scenario in the demo or tests) |
| 123 | No output reason | met: the cell's reason or "No output recorded for this trial." | read in the code; seen on the failed job's Outputs at 4K·2 |
| 124 | Trial records per deployment | met: Trials grid, a row per deployment (and scenario) | seen; J `The_page_drills…` |
| 125 | Restoration track and labels | met: one word per state in a column; steps in What failed | E `ADeploymentBack…`, `AnInterruptedJob…`; seen (Restored, Settled not verified, Not needed, With the operator) |
| 126 | Publication track and note | met: Published column, trial's publication line, what a publication holds in the share dialog | J `The_page_drills…` |
| 127 | Scenario name button, median decode | met: scenario in the Trials header (or the row when several), Median column with per-window medians | seen; E (several scenarios) |
| 128 | Trial chips with tooltip, whole window | met: cell buttons with written states, no tooltip, one wide cell | E `EveryTrialIsACell…`; seen (Done, Failed, Not reached) |
| 129 | Three "not reached" reasons | met | E `EveryTrialIsACell…` (two), `AnInterruptedJob…` (no live runner); seen ("The job stopped before this trial.") |
| 130 | Jump button on narrow screens | met by design: the trial opens under the grid at every width | seen at 400 |
| 131 | Inspector scenario, model, node, window lines | met: selected trial title, node and runtime, Window line | seen |
| 132 | Trial detail facts | met; expected fields as Field / Check (Match, Mismatch); no Expected/Got (decision 7) | E `TheSelectedTrial…`; seen |
| 133 | Trial prompt and Response expanders | met: open | seen; R |
| 134 | Review this output | met: button in the head (rubric scenarios) | read in the code |
| 135 | "Publishing opens once this execution has finished." | met: Share off with that sentence and the trials still to run | read in the code (no running job in the demo) |
| 136 | Restoration note of the deployment | met: Restoration line of the selected trial | seen |
| 137 | Placeholder "Select a scenario" | met by design: a trial is always selected | E `EveryTrialIsACell…` (failed one on load) |
| 138 | Share toggle, inline block | met: wide dialog, options left, snapshot right | E `SharingATrial…`; seen (dialog opened) |
| 139 | Download private files (.zip) | met: footer of the dialog | read in the code (the demo's outputs have no files) |
| 140 | Public record text, conclusion 512, family 120 | met | E `SharingATrial…`; seen |
| 141 | Seven ticks | met | M, J `The_page_drills…` (all unticked); seen |
| 142 | Size-limit error, "Preparing selected inputs…" | met: alert with the way out, Publish off with its reason | read in the code; M covers the tick path |
| 143 | AlmanacSubmit (shared with bench): snapshot open, visible-to-everyone line, Open publication, new revision, no credential | met for the share dialog (Embedded) | E `SharingATrial…` (no credential, credential, refusal stays); seen (no credential) |
| 144 | AlmanacWithdrawal (shared): check status, Withdraw asks first | met for the share dialog (bench's part, embedded) | E `SharingATrial…` (check present); the confirmation is bench's test |
| 146 | Jobs running, queued, needing recovery (All jobs side) | met: rows of All jobs with their state, switcher groups Running and Needs you | E `AllJobs…`; seen in `attention,jobs` |

Findings (`_src/findings/30-evaluate.tsv` by id; `00-cross.tsv`), this screen's part:

| Finding | State | How checked |
|---|---|---|
| EB-01 | met: What failed first, stepper with the stop, the table names deployment, trial and reason (no time: not recorded); the same "why" in All jobs | E `AFailedJob…`; seen |
| EB-02 | partly: What to do next has a group per cause with Retry, logs, Services, start it yourself, Re-run, logs of the failed deployment; dialogs before retry and re-run; the footer says what happens to the finished results. The busy-node ordering (Services first) is not drawn | E `ADeploymentBack…`, `ReRun…`, `WhatToDoNext_SaysWhatHappensToTheFinishedResults…`; seen |
| EB-03 | met: outcome and restoration words apart; All jobs filters by each | E `AllJobs…`, `AFailedJob…` |
| EB-04 | met: badges in the bar on load, same words in All jobs and the switcher (runner differs for a stale job: section 5) | seen |
| EB-05 | met | E `EveryTrialIsACell…`; seen |
| EB-06 | met | J `Evidence_board_compares…`; seen |
| EB-07 | met | E |
| EB-08 | met: reason in the selected trial and in What failed; no tooltip | E (`[title]` absent) |
| EB-09 | met: title once; restoration and publication one column each; each tab one window at 1366 (1.00x to 1.02x) | `check.py` heights; seen |
| EB-10 | met | seen; E |
| EB-11 | met: "title · last-8 id" in the Trials header, Compare and Outputs toolbars | seen |
| EB-12, D-25 | met | J `Suite_comparison…` |
| EB-13 | met | J both compare tests |
| EB-14 | met | E `ABaselineOnlyJob…`; seen |
| EB-15 | met | seen at 400 (Compare) |
| EB-16 | met | J `The_page_drills…`; seen |
| JR-01 | met: All jobs is the one list | E `AllJobs…` |
| JR-02 | partly: the bar shows progress and the Trials note the trial running now; no progress bar | E `ARunningJob…` |
| JR-04 | met: Cancel only with a live runner, asks first; the reason when no runner | E `ARunningJob…`, `AnInterruptedJob…` |
| JR-07 | met: "job", "trials", "All jobs", "Run a suite" | seen |
| MB-04 | met on this screen | seen |
| BT-05 | met: served names in rows, titles, dialogs, toasts | seen; E |
| BT-11 | met on this screen | E `SharingATrial…` |
| CC-01 | met: Match / Mismatch, "n of m matched" | E `TheSelectedTrial…` |
| CC-02 | met: no jobs, no match, nothing to compare, baseline only, each with a next step | J empty; E All jobs; `check.py` |
| CC-04 | met: stamp and Trials note `role=status aria-live=polite`; refusals alerts | E `ARunningJob…` |
| NAV-01 | met | seen |
| NAV-02 | met: crumb Evaluate / Evidence Board / the job | seen; S |
| NAV-03 | met | seen |
| D-02 | met: Services links carry the node (What to do next, retry dialog, Check node) | E |
| XC-05 | partly: the page's own failures name the object and the cause and show no exception text; but a failed trial's reason is the text the product stored, and for an HTTP error that includes the runtime's response body (seen on `…d3b002`: "Trial 4K·2 failed: The model returned HTTP 503: {"error":{"message":"The fake model is still loading",…}}.") | read in the code; seen at 1366 dark |
| XC-07 | met: nothing collapsed | seen |
| XC-12 | partly (this screen met): states are icon plus word, no tooltip value, the selected trial pressed; contrast measured on the default states only | `contrast.py` |

Rests on tests or code only: no job, not found, loading, a running job (Cancel, "Publishing opens once…"), a stale
job, Settled not verified on an online node, a rubric review, a legacy timing, files in an output, the size limit,
standalone records, a failed baseline, field checks (the demo's trials have none).

## 5. For the lead

- **routes.json**: move `/jobs` and the five job addresses (`jobs?job=…d3b001` to `…d3b004`, and `…d3a001` in
  `attention`) to `rebuilt`. `check.py --only` passes on all of them in both states (section 6).
- **Runner links** (`BenchmarkJobs.razor`, two places): `jobs` can become `ObjectLinks.AllJobs` now that All jobs is a
  tab (`#all`). Not changed here: the brief allowed only the drawer's removal in that file.
- **One word for an interrupted job's restoration.** The job page says "Not verified" (changes.md 4.24); the runner's
  Current jobs says "Needs recovery" for the same stale job, because its `RestorationWord` asks the recovery list
  first. `JobWords.Restoration(group)` is the job page's rule; the runner could call it.
- **Shared change to check**: `AlmanacSubmit` gained `Embedded`, `PublishLabel` and `PublishFromDialogAsync()`; the
  Benchmark page and Saved runs do not pass `Embedded` and look and act as before (their tests pass).
- **shell.js**: the old hook "Inspect can point to the current URL after the operator manually collapses trial
  records" (`.jobs-workspace`) has no element left; it can go.
- **No c.css rule wanted.** Layout rules are in `JobResults.razor.css`, `JobTrials.razor.css`, `EvidenceBoard.razor.css`,
  `SuiteBaselineResults.razor.css`, `ScenarioShare.razor.css`.
- **Demo wishes**, so more rows can be seen: a standalone record, a scenario with expected fields (Match / Mismatch),
  a rubric review, an output with files, a stale job (saved Running, no runner), a running job.
- **Summary package**: `JobWords` gives the same words; `JobWords.NeedsAttention` is the job page's "Needs you".
- **Product finding**: the demo's failed job is "Failed" although `fake-coder`'s run went on after its failed trial;
  the stepper marks fake-coder as where the job stopped (the last deployment with records before one not reached).

## 6. Checks run

Previews built from this branch on port 8092 (`DEMO_STATES=jobs`, then `attention,jobs`), stopped at the end. The
rows below are the second session's runs on the final code (commit 3f182bd and after), except the keyboard row,
which is the first session's.

| Check | State | Result |
|---|---|---|
| `check.py --only jobs,jobs?job=…d3b001,…d3b002,…d3b003,…d3b004,benchmark-jobs --no-others` (400, 1366, 1920, dark and light, every tab pressed, every dialog opened) | `jobs` | 0 problems on 6 routes (run before the dialog count fix; that fix changes dialog text only, and the `attention,jobs` run below covers the same routes after it) |
| the same plus `jobs?job=…d3a001` | `attention,jobs` | 0 problems on 7 routes |
| `contrast.py`, same routes | `jobs`; `attention,jobs` | 1,498; 1,954 text nodes, 0 under the floor |
| `keys.py` | `attention,jobs` | 184 of 184 (the two notes are the Tune page's) |
| Keyboard by script at 1366 (first session) | `attention,jobs` | arrows move and select the tabs; Enter on a trial cell presses it and opens its trial, the focus stays on the cell; the switcher opens, arrows move through it, Esc closes it |
| What to do next footer, by Playwright at 1366 dark | `jobs`; `attention,jobs` | `…d3b002`: "The 11 finished results stay…"; `…d3a001`: "No trial of this job finished, so it has no result to compare or share." |
| Re-run dialog of `…d3a001`, by Playwright at 1366 dark | `attention,jobs` | "This job has no result to keep, and the new job is listed under All jobs."; the offline node does not answer the check, so Queue is off; Esc closes it |
| Nothing acted: the saved jobs after every run of `check.py` (which opens the Cancel, Retry and Re-run dialogs) and the dialog script | both | All jobs still lists 5 jobs in `attention,jobs` (the four demo jobs and `…d3a001`, still "Recovery required"); no job queued, nothing retried |
| `dotnet build tests/MirbadLLM.UnitTests` | final code | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` (whole project, no filter) | final code | 6,465 tests: 6,452 passed, 13 skipped, 0 failed (13 min 35 s) |

Heights at 1366 (KIT rule 1): every tab of every demo job is 768 px (1.00x), except the completed job's Trials at
782 px (1.02x, the selected trial's three columns) and, in `attention`, 835 px (1.09x) and the cancelled job 783 px:
the attention banner above the page. Run a suite after the drawer's removal: 942 px calm, 959 px `attention`, as the
runner measured.

Seen in the browser at 1366 dark by the first session: the completed job (Trials, Compare, Outputs, Baseline, All jobs, the share dialog),
the failed job (What failed, Trials, the Re-run dialog), the baseline-only and cancelled jobs, the recovery job and
its Retry dialog (`attention,jobs`; not confirmed), the list in `attention,jobs`. At 400 dark: Compare (each result
a block). At 1366 light: the failed job's Outputs. Not looked at by eye: 1920 and the light theme of the other tabs
(`check.py` and `contrast.py` measured them). Seen by the second session at 1366 dark: the failed job's What failed
(`…d3b002`), the recovery job's What failed and its Re-run dialog (`…d3a001`).

Screenshots (1366 dark, this folder): `evidence-evidence-1366.png` (Trials), `-compare`, `-outputs`, `-baseline`,
`-all`, `-baseline-only`, `-cancelled`, `-share-dialog`; `evidence-evidence-failed-1366.png` (What failed),
`-trials`, `-rerun-dialog`, `-recovery` (`…d3a001`, retaken on the final code), `-retry-dialog`; `evidence-attention-jobs-1366.png`.

Not checked: a real retry, cancel or re-run in the browser (the demo has no running job, and a retry or a queued job
would change the demo's records). Cancel and Re-run are confirmed in bUnit tests; Retry's confirm (the product's
`RetryScenarioRecoveryAsync`, unchanged) is not exercised by a test of this page, only its dialog. A screen reader;
browsers other than Chromium.
