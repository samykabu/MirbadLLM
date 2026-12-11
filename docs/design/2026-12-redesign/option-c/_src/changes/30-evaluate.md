## 4. Evaluate: benchmark, tune, run a suite, the job

Items 31 to 39, 45 and 46 of option B's `changes.md` are kept; each is named where it applies. Paths are relative
to `src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`
(`src/MirbadLLM.Orchestration/Benchmarking/`). The status words used on all six screens are listed in
`_work/progress/30-evaluate.md`.

### A model's Benchmark and Tune pages

1. **Each page has one Cancel, for its own job, and it asks first** (B 31; MB-01, D-23). Today the Benchmark page
   can show "Cancel tuning", which does nothing (Pages/ModelBenchmark.razor:453-463). When the other kind of job
   holds the model, the page says which one and links to it (`model-benchmark.html`, `model-tune.html`).
2. **The pause is described as it is** (B 32; MB-03). The start dialog and the running panel name the node that
   pauses and the models that answer 503 there, and say that other nodes keep serving
   (Ui/StartJobDialog.razor:13-22; Ui/JobProgressPanel.razor:51).
3. **The Services link in the GPU check opens the busy node** (D-02; Ui/StartJobDialog.razor:36-38).
4. **Served names everywhere a person reads them** (B 45; BT-05).
5. **Every measurement has a column at 1366** (MB-02). First token p95 is no longer hidden below 1500 px.
6. **A benchmark run can be published and withdrawn from the model's Benchmark page, each through a dialog**
   (BT-11). Today both act on one click and live on Saved runs only (Ui/AlmanacSubmit.razor:4-16;
   Ui/AlmanacWithdrawal.razor:5-10). The publish dialog says what becomes public; the withdraw dialog says the
   links stop working and that it cannot be undone.
7. **The tuning plan is on the page before a run starts** (BT-03): candidates and duration in the form, every
   step and candidate in the Plan part, and again in the start dialog. Today it sits two expanders deep
   (Pages/ModelTune.razor:113, :238).
8. **Applying a tuning result asks once, before anything is saved.** One dialog lists what changes and offers
   "Save, apply at next restart" and "Save and restart now". Today the candidate is saved first and the restart
   question follows (Pages/ModelTune.razor:1010-1062).
9. **Past runs is a table with state words; opening a run shows it in the Result part of the same card** (B 46;
   BT-04).
10. **The result of a workload shows what that workload measures**, and names the checks it leaves out.

### Run a suite (the job runner)

11. **Five steps in reading order with a stepper**: What to run, Settings, Targets, Serving impact, Queue. Settings
    sit with the workload because a chosen suite sets them; they are shown locked with the reason
    (Pages/BenchmarkJobs.razor:59).
12. **Context windows are checked while typing** (B 33). Today a letter reaches `int.Parse` and the exception text
    is shown (Pages/BenchmarkJobs.razor:198, :250).
13. **Every control that is off prints its reason, and an empty target list says why and where to fix it** (B 34;
    JR-03, JR-06).
14. **Targets show their state and what the job will do with each** (BT-01): runs as it is, is started and stopped
    by the job, or cannot run with the reason. The row of a target says in advance which window will be skipped
    for it.
15. **Cancel is offered for a running or queued job only and asks first** (B 35; JR-04). A job that needs recovery
    offers Recover, which opens the job at its recovery section.
16. **The runner lists current jobs only** (JR-01). Every job, finished ones included, is the "All jobs" tab of
    the Evidence Board, paged and filtered. Executions are read on the job's page, no longer in a list under the
    form (Ui/ScenarioExecutions.razor).

### The job (Evidence Board)

17. **A job is an object page**: a bar with the job switcher, state, serving restoration, progress and actions,
    and tabs with counts (Trials, Compare, Outputs, Baseline, All jobs), each one window. The title is shown once
    and nothing is collapsed (B 37; EB-04, EB-09).
18. **Every trial is a cell with a written state**: Queued, Running, Done, Failed, Skipped, Not reached. The
    reason is in the cell or in the selected trial under the grid, never in a tooltip (B 38; EB-05, EB-07, EB-08).
    The selected cell is a pressed button (EB-16).
19. **"Needs attention" is split** (EB-03): the job is Failed, Partial, Cancelled or Interrupted, and serving
    restoration has its own word.
20. **Compare lists what can be compared and says what is missing and why** (EB-06). Every row names its job and
    its Inspect opens that job (EB-12, D-25). The compared job is in the link, with Copy link (B 39; EB-13).
21. **On a phone each compared result is a block with the name above its figures** (EB-15).
22. **A baseline-only job says "baseline only" where others count trials** (EB-14).
23. **Sharing a trial is a dialog**: options on the left, the public snapshot on the right, a line that says it
    becomes visible to everyone, and a confirmation before Withdraw (BT-11).
24. **An interrupted job says what to check.** Restoration reads "Not verified" and "Check node-a" opens Services
    for that node. Today it reads "Unverified" with no action (Pages/JobResults.razor:63-66).

### A failed job

25. **The failed job opens on "What failed"** (B 36; EB-01, EB-02): the steps the job took with the one where it
    stopped, then every deployment with its trials, what happened and its serving restoration in separate columns.
    The deployment, the trial, the time and the reason are in the first card.
26. **Next actions fit the cause.** Serving not back: Retry restoration… (the dialog says whether the model fits
    now and what happens if it fails again), the model's logs, Services of that node, start it yourself. When the
    node is busy, Services leads and the retry is described as failing the same way. Missing results: "Re-run 8
    trials…", a new job for the trials without a result, with the waiting time. Re-running part of a job is new;
    today only a whole new job can be queued.
27. **States follow the product's rules**: a model that came back on a node that still needs recovery reads
    "Settled, not verified"; a deployment on a node the job never got to reads "Not reached" with restoration "Not
    needed" (Orchestration/BenchmarkJobResults.cs:266-296).

### Summary (new screen)

28. **Evaluate opens on a Summary**: what runs now, what needs you (one named condition and one action per
    line), and every model with its latest attempt of each kind, failed ones included (NAV-06), each date a link
    to that run (NAV-05) and a link to all results of that model (NAV-04).
