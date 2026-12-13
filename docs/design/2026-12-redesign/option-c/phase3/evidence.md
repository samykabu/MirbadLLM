# Phase 3, package evidence: the Evidence Board as a job page

Branch `redesign/c-phase3-evidence`, worktree `work/c-p3-evidence`, preview port 8092 (container `mirbadllm-p3-evidence`).
Design screens `evidence` and `evidence-failed`. Route `/jobs`.

## 1. What it is and where it stands

State: built, tested, seen in the browser on the `jobs` and `attention,jobs` demo states. Section 6 has the checks;
section 5 what the lead must do.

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
| tests | `Web/EvidenceBoardPageTests.cs` (new, 10), `Benchmarking/JobResultsTests.cs` (5 page tests moved to the new markup), `Web/RunASuiteTests.cs` (the drawer test replaced), `Benchmarking/ModelJobServiceTests.cs` (the share test opens the dialog), `Web/ShellMarkupTests.cs` (`/jobs` is a rebuilt page) |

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
3. **Re-run was built, at the level a job request can express.** A `ScenarioPlan` is scenarios × deployments ×
   windows × repetitions; it cannot name single trials, and with a suite the windows must equal the suite's. So
   "Re-run N trials…" queues the same plan (same scenarios, windows, repetitions, protocol, suite, memory reserve)
   for the deployments that have a trial without a result, without the technical baseline. N is what the job will run
   (`ModelJobService.PlanScenarioTarget`, the runner's helper); the dialog says how many of them already have a result
   here ("Of these, 5 already have a result here: a job runs every window and repetition of its plan on each
   deployment, so it cannot run only the 7 without one."). On the failed demo job that is 12 trials for 7 missing.
   Opening the dialog runs the product's serving-impact check (read only) and names, per node, what the new job
   pauses or what blocks it; Queue is off with the blocker as its reason. Confirming queues with the pauses the dialog
   named as the consent (`QueueScenarioPlanAsync`). It is offered on a finished job only (not live, not interrupted),
   with scenarios. The design's waiting time ("about 9 min") has no source and is not written.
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

To be filled with the checks (section 6).

## 5. For the lead

To be filled.

## 6. Checks run

To be filled.
