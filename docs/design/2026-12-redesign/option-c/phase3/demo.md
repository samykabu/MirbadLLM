# Phase 3, package demo: demo states for Evaluate

Branch `redesign/c-phase3-demo`, cut from `redesign/c-phase3` at ca03243. Files: `deploy/demo/demo.sh`,
`deploy/Dockerfile` (one line, see 3), `tools/ui-check/preview.sh` and `preview.ps1` (the wait), `tools/ui-check/README.md`
(its demo part), `tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Release.cs`. Nothing under `src/` changed.

## 1. State

Done. Two new words for `DEMO_STATES`:

    DEMO_STATES=jobs tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs tools/ui-check/preview.sh
    DEMO_STATES=running tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States jobs

`jobs` goes with the calm fleet and with `attention`, `takeover` and `password`; `running` too, and with `jobs`. Both
are refused with `empty`. Without them the demo starts as before: no job records, no saved runs.

Start times measured here (container start to the health file): calm 17 s, `attention` 31 s, `jobs` 2 min 8 s,
`attention,jobs` 2 min 17 s, `running` 18 s. The health file is still written last.

## 2. What each state shows, and the addresses

| State | Page | What it shows |
|---|---|---|
| `jobs` | `/models/fake-coder/benchmark` | Three saved runs: two completed (real, today, with the prefix-cache sweep; Compare works) and one Failed, yesterday, "fake-coder stopped being Ready (state: Failed)." |
| `jobs` | `/models/fake-coder/tune` | One finished Quick tuning run (real, Balanced, Completed): Baseline, Max num seqs 8, 16, 32, all Rejected ("Tool-call check failed: No tool call…"), no winner. Notes: MTP skipped, saved settings restored. |
| `jobs` | `/jobs` | Four jobs, newest first: Failed (yesterday), Completed (2 days), Baseline only (3 days), Cancelled (4 days). With `attention`, the job that needs recovery comes first. |
| `jobs` | `/jobs?job=00000000000000000000000000d3b001` | **Completed**, "Ledger suite", plan 4K and 8K, 3 repetitions. `fake-coder` (demo-dgx), `fake-assistant` and `fake-chat-small` (demo-pc): 18 of 18 trials done, technical baseline for each model at both windows (6 tables), Compare results, Compare outputs, trial records. Restoration Verified; the board reads demo-pc's two "restored and verified" and demo-dgx's `fake-coder` "settled, not verified" (the product does not keep per-node verification for an earlier node; `BenchmarkJobResults.JobRestoration`). |
| `jobs` | `/jobs?job=00000000000000000000000000d3b002` | **Failed**, "Ledger suite". `fake-chat-large` Completed 6/6; `fake-coder` Partial 5/6, trial 4K·2 Failed: "The model returned HTTP 503: {"error":{"message":"The fake model is still loading",…}}"; note "fake-coder is still loaded after its stop, so the remaining deployments were not started."; demo-pc not reached: `fake-chat-small` 6 trials Not run, restoration Not needed. Restoration Verified on demo-dgx. 11 of 18 trials. |
| `jobs` | `/jobs?job=00000000000000000000000000d3b003` | **Baseline only** ("Benchmark job", title "Technical baseline"): `fake-chat-small` at 8K, no scenario, 0/0 trials. Restoration Verified. |
| `jobs` | `/jobs?job=00000000000000000000000000d3b004` | **Cancelled**, "Ledger suite": `fake-coder` 2 of 6 trials, the rest Not run; demo-pc not reached; restoration "Operator takeover" with the note "fake-coder changed since the reservation. Its current deployment was left with the operator." (the board: "1 with the operator · 1 unchanged"). |
| `jobs` | the suite | `00000000000000000000000000d3b100`, "Ledger suite": Reconcile two ledgers, 4K and 8K, 3 repetitions. Completed, Failed and Cancelled share it, so "Compare with another run of this suite" lists the other two. |
| `jobs` | top bar, Activity | Unchanged from the calm fleet: Ready 4/4, Nodes 2/2, "Nothing needs you", no goal count. No job is running and none needs recovery, which is the product's rule (`JobRecovery.MayNeedRecovery`). |
| `attention,jobs` | top bar, Activity | As `attention` alone: Ready 4/8, Nodes 3/4, "4 need you", Serve 1, Evaluate 1, Operate 2. Evaluate's 1 is the job that needs recovery (`/jobs?job=00000000000000000000000000d3a001`), which agrees with the rule "a job that needs recovery counts"; the four `jobs` jobs add nothing. |
| `running` | `/models/fake-coder/tune` | A Full tuning run in progress ("Candidate 1 of about 7"), Cancel tuning, the pause banner "demo-dgx paused for tuning" with View progress and Stop tuning, the chip "demo-dgx paused". A run lasts about 6 min (3 with `jobs`); when it ends the next starts, so past runs pile up. |
| `running` | `/models/fake-coder/benchmark` | The page while its node is held by the tuning run. |

Screenshots, 1366 dark, in this folder: `demo-jobs-jobs.png` (list open), `demo-jobs-job-completed.png`,
`demo-jobs-job-failed.png`, `demo-jobs-job-baseline.png`, `demo-jobs-job-cancelled.png`, `demo-jobs-benchmark.png`,
`demo-jobs-tune.png`, `demo-jobs-overview.png`, `demo-attention-jobs-jobs.png`, `demo-attention-jobs-job-recovery.png`,
`demo-running-tune.png`, `demo-running-benchmark.png`, `demo-running-overview.png`.

What the states cannot show, and why:

- **A tuning winner, or an Accepted candidate.** The classic goals reject every candidate on the fake model's missing
  tool call (`TuningScorer`); the workload presets need a 5 % gain in the confirmation stage, and the fake runtime
  runs at the same speed whatever the settings. A winner is left to a bUnit test of the Tune page.
- **"Needs recovery" with "Settled, not verified" on an online node, kept.** The product retries a job's restoration
  every 30 s on a reconciled node and succeeds on the fake runtime, so such a record turns "Verified" within a minute.
  The stable case is `attention`'s job on the Offline node demo-old. (A real job run here does reach it for about
  30 s: see 3.)
- **A running scenario job.** Only a live runner makes a job Running; a record saved as Running reads Interrupted.
  Queue one on `/benchmark-jobs` by hand (it takes about 2 min with `jobs`).
- **A running benchmark** in a state: run `curl -X POST http://127.0.0.1:<port>/api/models/fake-coder/benchmark`
  (about 20 s with `jobs`, 1 min without).
- **Publication of the demo jobs.** Their trials carry no provenance (see 3), so nothing there can be published.

## 3. How it is produced, and decisions

Real, through the product's API (the calls the Benchmark and Tune pages make), at start, two nodes side by side:
demo-dgx: benchmark `fake-coder` twice (`?prefillSweep=true`), then `POST /api/models/fake-coder/tune {"search":"Quick"}`;
demo-pc: benchmark `fake-assistant` twice and `fake-chat-small` three times. `running` posts a Full tune and posts it
again whenever the node is free.

Written by hand, in the product's formats (`ScenarioSuite`, `ScenarioJob`, `ScenarioExecution`, `BenchmarkRun`), with
fixed ids, because no API produces them: only the job runner page queues a scenario job
(`ModelJobService.QueueScenarioPlanAsync` is called from `BenchmarkJobs.razor` only), and the suite is saved from the
same page. The script reads what it embeds from the running product: the model definitions (`GET /api/models/{id}`),
the config hashes (the capability probe files), the built-in scenario revision, and the results of the real benchmark
runs, which become the jobs' technical baselines (the same measurement a job's baseline takes: the suite with the
prefix-cache sweep, on the same model). The serving-impact lines in the jobs' previews are the ones the page printed
for the same plans on this fleet. Trials carry the fake model's answer and times like those it measures at 4 ms a
token, `qualityScore` "0 · invalid JSON" as the real Ledger grader gives it, no provenance and no fixture hash.

Each job's end state follows the product's code (`ScenarioBatches.RunScenarioBatchAsync`, `RestoreScenarioRosterAsync`,
`BenchmarkJobResults`):

- Failed: a stop that cannot be confirmed (`ScenarioUnloadException`) ends the job on its node, so later nodes are not
  reached; the trial failure is the fake model's own 503 text. Evaluation "Failed" (not "Partial") because the job
  ended at node level, with the note the product writes.
- Cancelled: a cancel during a trial; restoration found the model's saved settings changed and left it with the
  operator ("Operator takeover", the product's note). The current `fake-coder` settings are the calm ones; the record
  does not keep the changed definition.
- The failed benchmark run: the product saves a run when it stops on an error (`RunBenchmarkAsync`); its settings and
  provenance are the first real run's. The fake runtime never leaves Ready on its own.

Decisions:

- **4 ms a token in `jobs`.** All agents get `MIRBADLLM_AGENT_DevFakeRuntime__TokenDelay=00:00:00.004` (the files say
  20 ms). The real runs then take about 100 s instead of about 5 min. Traffic figures on the dashboard are about 5x
  higher in this state; they are fake either way.
- **The health check waits longer.** `deploy/Dockerfile`, demo stage: `--start-period=120s` became `300s` (a
  `attention,jobs` start takes 2 min 17 s, past the old 135 s before "unhealthy"). The calm demo is healthy at 17 s as
  before, so `deploy/release.sh`'s 180 s wait is unaffected. `preview.sh` and `preview.ps1` wait 330 s instead of 240.
  The test checks start period ≤ preview wait.
- **A real scenario job on this fleet ends "Interrupted".** Run from the page with `fake-chat-large`, `fake-coder`
  and `fake-chat-small`, 4K/8K × 3 plus baseline (2 min at 4 ms), it ended Interrupted, "Recovery required", note
  "fake-coder: Model 'fake-chat-large' is still starting. Start 'fake-coder' once it is Ready: vLLM measures memory
  while it loads, so two models starting together both fail on node demo-dgx.", `fake-coder` unverified,
  `fake-chat-large` settled, demo-pc not reached. The automatic retry 30 s later made it "Verified". So restoring two
  originals of one node races their starts. This is product behaviour, outside this package; reported in 5.

## 4. Coverage

This package owns no screen. The rows it serves are the ones other packages check against these states: the
Evidence Board's finished, failed, baseline-only and cancelled jobs, Benchmark's run list and Compare, Tune's finished
run and running panel. Each of the states in section 2 was seen in the browser at 1366 dark on port 8092 (old pages
for the job screens in this branch). The `jobs` state's refusals and documentation are checked by
`DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState`.

## 5. For the lead

- Use `DEMO_STATES=jobs` (or `attention,jobs`) for evidence, bench, tune and summary; `running` for the running
  panels of Tune; it holds demo-dgx, so Benchmark of `fake-coder` cannot run there while it is on.
- `routes.json` may name the job addresses of section 2 once the evidence package lands.
- The restoration race in 3 (last item) is a product finding: a real job that pauses two models of one node ends
  "Recovery required" until the 30 s retry. Worth a look in a later phase.
- With `running`, Activity reads "Nothing needs you" while the tuning run pauses demo-dgx; whether a running job
  should appear there is for the frame.
- Not run against these states: `check.py`, `contrast.py`, `keys.py` (the job screens are rebuilt by other packages);
  the states at 400 and 1920 and in light; `preview.ps1 -States jobs` (only the wait changed).

## 6. Checks run

- Image built from this branch, port 8092: calm, `attention`, `jobs`, `attention,jobs`, `running` started with
  `preview.sh`; top bar and Activity read by test id on each; the pages of section 2 opened and read; no console
  error. Calm has no `scenario-jobs`, `benchmarks` or `tuning` folder; `attention` only its one job.
- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. Full `dotnet test tests/MirbadLLM.UnitTests`, last
  run: 6,407 tests, 6,394 passed, 13 skipped, 0 failed. The run before it, on the same build, had 1 failure whose name
  the output I kept did not show; it did not repeat, so I take it for a timing test under load (other workers ran
  containers and builds on this machine at the time).
