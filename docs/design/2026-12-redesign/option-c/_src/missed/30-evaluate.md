## 4. Evaluate: benchmark, tune, run a suite, the job

Read for this area: `Pages/ModelBenchmark.razor`, `Pages/ModelTune.razor`, `Pages/BenchmarkJobs.razor`,
`Pages/JobResults.razor`, `Ui/EvidenceBoard.razor`, `Ui/SuiteBaselineResults.razor`, `Ui/ScenarioShare.razor`,
`Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, `Ui/TrialReviewSummary.razor`, `Ui/StartJobDialog.razor`,
`Ui/JobProgressPanel.razor`, `Ui/BenchmarkResultView.razor`, `Ui/BenchmarkCompare.razor`,
`Ui/ApplyChangesDialog.razor`, and in `src/MirbadLLM.Orchestration/Benchmarking/`: `BenchmarkJobResults.cs`,
`ScenarioBatches.cs`, `ScenarioJobs.cs`, `WorkloadProfiles.cs`, `SearchPlanner.cs`, `TuningSupport.cs`. Paths
below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or `Orchestration/`.

### Option B shows it wrongly

1. **B's failed job says the two measured models are "back and verified Ready".** The product does not verify a
   deployment that came back while another one on its node still needs recovery: it reads "Settled, not
   verified" with the note "Not listed as needing recovery, but not verified: another deployment on the node
   still needs recovery." (Orchestration/Benchmarking/BenchmarkJobResults.cs:290-294). C shows that word until
   the retry succeeds (`evidence-failed.html`, review aid "Restored after a retry").
2. **B's benchmark result mixes workloads.** It shows an Interactive chat run with tool calls, a shared prefix
   and N = 4 and 8 levels. A workload preset measures 256 and 1,024 output tokens at N = 1 and 16, one cold long
   prompt and the mixed workload; the N = 1/4/8/16 ladder belongs to the Classic suite only
   (Pages/ModelBenchmark.razor:66-109; Orchestration/Benchmarking/WorkloadProfiles.cs:60-125). C shows what the
   chosen workload measures and writes "not part of this workload" for the rest (`model-benchmark.html`).
3. **B's "Not supported" tuning example is a model on MLX.** The tuner supports MLX. The refusals are NIM,
   TensorFold, a task that cannot be tuned and rerankers (Pages/ModelTune.razor:26-37;
   Orchestration/Benchmarking/TuningSupport.cs:18-36). C shows the NIM sentence and lists the others
   (`model-tune.html`, "model: Not tunable").
4. **B says the runner's settings "override" a chosen suite.** With a suite chosen the Run settings fieldset is
   disabled; the suite's values are used (Pages/BenchmarkJobs.razor:59). C shows them locked with the reason and
   the way to change them (`job-runner.html#why-jr-lock`).
5. **B draws the start form and the running panel side by side.** In the product the running panel takes the
   form's place, and on Tune the live "Measured so far" table takes the result's place
   (Pages/ModelBenchmark.razor:34-42; Pages/ModelTune.razor:56-66). C follows the product.

### The review or the map names one place, the code has more

6. **A job takes its nodes in order and stops at a node that is not settled.** Targets are ordered by node, then
   id (Orchestration/Benchmarking/ScenarioBatches.cs:126); a failed scenario run ends the job (:394, :424, :448).
   So after a failure on node-a the deployment on node-c is "Not reached: the job stopped on node-a before
   node-c" and its restoration is Not needed (BenchmarkJobResults.cs:266-283). EB-05 and the map describe "not
   reached" inside one deployment only. C draws both cases (`evidence-failed.html#p-failed`, `#p-trials`).
7. **A second way to end Interrupted.** When a restoration does not settle and nodes remain, the job is saved as
   Interrupted with the note "Serving restoration paused the remaining nodes." (ScenarioBatches.cs:443-447). The
   map knows Interrupted only as "no live runner". C names it in the footer of What failed; it is not drawn as a
   state of its own.
8. **A job restores the serving set it found on the node, which can include models it never measured**
   (BenchmarkJobResults.cs:284-296: "Not paused or relaunched by the job; another deployment on the node still
   needs recovery."). The sample in KIT.md (example-planner-3b not back on node-a) is such a model; C marks it
   "not under test".
9. **Three reasons a trial has no result**, not one: "The job stopped before this trial.", "No live runner: the
   job was interrupted before this trial." and "No record: the execution ended before this trial."
   (BenchmarkJobResults.cs:128, :222). All three are written on the trial panes.
10. **The context-windows field throws.** The value goes to `int.Parse`; a letter gives the raw exception text
    in the status line (Pages/BenchmarkJobs.razor:198, :250). B's item 33 names it; the review does not. C checks
    while typing (`job-runner.html#err-jr-win`).
11. **Applying a tuning candidate saves before it asks.** The candidate is written first, then the restart
    question appears (Pages/ModelTune.razor:1010-1062). C asks once, before anything is saved
    (`model-tune.html#dlg-tu-apply`).

### Not in the map

12. **A whole window can be skipped**: "Skipped: unsupported context or insufficient room for output.", recorded
    as repetition 0 and shown as "whole window" (Orchestration/Benchmarking/ScenarioJobs.cs:166;
    Pages/JobResults.razor:213). C draws it as one wide cell and says so in the runner's plan.
13. **Scenario-level refusals**: "This scenario requires a vision model.", "The latest vision probe failed. …",
    "Start the model before running a scenario." (a stopped model is accepted when the job may start it) and
    "The running configuration differs from the saved model. Reconcile it before a context sweep."
    (ScenarioJobs.cs:140-149). Written on the Skipped pane of both job screens.
14. **Baseline-only jobs hide the suite, the protocol tick and the repetitions** (Pages/BenchmarkJobs.razor:18-26,
    60-68). Drawn as the "Baseline only" state of the runner.
15. **Search has no Quick on llama.cpp, MLX and SGLang**, and Quick varies two settings only
    (Pages/ModelTune.razor:122-135; Orchestration/Benchmarking/SearchPlanner.cs). Tuning may start from a stopped
    model (Pages/ModelTune.razor:146, :527).
16. **Noise has three states**: Quiet, Noisy with reasons, and unknown when there is no telemetry
    (Ui/BenchmarkResultView.razor:11-38). The map lists a "Noisy chip".
17. **The start dialog has two pause texts**, global and scoped to the node, and a 5 s GPU check with four
    outcomes (Ui/StartJobDialog.razor:13-50).
18. **Stale job restoration reads "Unverified"** and offers no action (Pages/JobResults.razor:63-66). C writes
    "Not verified" and adds "Check node-a", a link to Services for that node.

### Not verified

- Whether a single trial that times out makes the scenario run Failed (and stops the job) or Partial. The
  sample follows KIT.md: the job failed at 4K·2.
- Whether the retry of a restoration is offered on a stale job. C does not offer it there.
