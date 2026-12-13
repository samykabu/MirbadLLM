# Phase 3, package bench: a model's Benchmark page

Branch `redesign/c-phase3-bench`, worktree `work/c-p3-bench`, preview port 8093. Wave 1.

## 1. What it is and where it stands

The Benchmark page of a model (`/models/{id}/benchmark`) in option C, design screen `model-benchmark`, and the option C
forms of the parts it shares with Tune, Saved runs and the evidence package.

State: done. Built, tests written, seen in the browser on the demo (calm with runs made through the API, `attention`),
`check.py`, `contrast.py` and `keys.py` clean. What is left is in section 5.

Files:

| File | Change |
|---|---|
| `Pages/ModelBenchmark.razor` | rebuilt: `<CPage>`, `[RebuiltPage]`; `ModelBenchmark.razor.css` deleted (its `.job-lede` is gone, no rule needed) |
| `Ui/StartJobDialog.razor` | option C branch; `Action` parameter; `Pause` property; old look unchanged |
| `Ui/JobProgressPanel.razor` | option C branch (a whole card with Cancel… that asks first); `ModelName`, `Title`, `Detail`, `Span` parameters; old look unchanged except the heading uses `ModelName` when given |
| `Ui/BenchmarkResultView.razor` and new `.razor.css` | option C branch with two parts (`Part`: result, checks), `Lead`, `Note`, `Settings`; old look unchanged |
| `Ui/BenchmarkCompare.razor` | option C branch; metric labels in the page's words ("256 tok · N = 1, per stream", "First token p95 at N = 16"); `VerdictOf` for a zero baseline |
| `Ui/AlmanacSubmit.razor` | option C branch: Publish… opens a dialog; `Title`, `ChildContent`, `DisabledReason`, `ShowWithdrawal`, `TestId`; `Plain(Exception, action)`; old look unchanged |
| `Ui/AlmanacWithdrawal.razor` | option C branch: Withdraw… opens a dialog; `PublicationId`, `Title`, `Label`, `TestId`; old look unchanged |
| `Ui/JobPause.cs` (new) | what a job pauses: node or whole API, paused models, exempt models, other nodes, by served name |
| `Ui/ObjectLinks.cs` (shared) | `NodeServices(nodeId)` = `services?node=<id>` (Services opens on that node), with a test |
| `Ui/ColumnHelp.razor`, `Ui/BarList.razor` | not changed: option C puts the unit under each column name and the bar in a column; Tune and Saved runs still use both |
| `Ui/ModelHeader.razor` | not changed (no tab counts, see decision 3) |

Tests: `Web/ModelBenchmarkPageTests.cs` (new, 15), `Web/BenchmarkPartsCTests.cs` (new, 14),
`Web/ModelBenchmarkHistoryTests.cs` (the page tests moved to the new markup; the Saved runs tests unchanged),
`Web/ObjectLinksTests.cs` (the new address).

## 2. What another package may rely on

### The contract for the tune package (BUILD-PHASE3 contract 1)

Tune today passes, and still may pass, exactly what it passed before; nothing was renamed or removed:

    <JobProgressPanel Job="job" Now="_now" OnCancel="CancelAsync" />
    <StartJobDialog @ref="_start" ModelId="@_model.Id" Title="@($"Tune {_model.ServedName}?")" ConfirmLabel="Start tuning"
                    Estimate="..." OnConfirm="StartAsync" TestId="tune-dialog">…</StartJobDialog>
    _start.Show();

On a page that is not rebuilt both draw the old look (checked: Tune's start dialog opens as before on the demo).
Inside `<CPage>` they draw option C. For the rebuilt Tune page pass:

- `JobProgressPanel`:
  - `Job` = the tuning job of this model only (`_job is { Kind: JobKind.Tuning } j && j.ModelId == Id`, Tune's `RunningHere`).
    The page decides which job is its own; the card cancels whatever `OnCancel` does.
  - `Now`, `OnCancel` = Tune's `CancelAsync` (it calls `Jobs.CancelJob(job.JobId)` for `RunningHere` only).
    The card asks first in its own `ConfirmDialog` ("Cancel the tuning run of {name}?", "Keep it running" /
    "Cancel tuning", says the saved settings come back and that a benchmark is cancelled on the Benchmark page),
    then calls `OnCancel`. Without `OnCancel` the card shows no Cancel.
  - `ModelName` = served name; `Title` = "Tune" (the default for a tuning job); `Detail` = what runs, e.g.
    `"Interactive chat · Quick"`; `Span` = 4 (default).
  - The card writes on its own: "Tuning {name} · {Detail}", "Now: {Job.Phase}", "Candidate n of about m: {label}" and
    the candidate's description, a progress bar over candidates ("Candidate 3 of about 7"), the figures Candidate (n of
    about m, k measured), Elapsed (started hh:mm) and Left (about N min, until ~hh:mm, or "finishing / longer than
    estimated"), and the pause callout (node, models that get 503, exempt models, other nodes). The body is a live
    region. The footer says "Cancel tuning stops this tuning run only, after asking."
  - Test ids: `job-progress` (the card), `job-state`, `job-cancel`, `job-cancel-dialog` (+ `-confirm`), `job-live`,
    `job-phase`, `job-candidate`, `job-candidate-description`, `job-step`, `job-elapsed`, `job-left`, `job-left-time`, `job-pause`.
- `StartJobDialog`: `ModelId`, `Title`, `ConfirmLabel`, `Estimate`, `TestId`, `ChildContent` as today, and
  `Action="StartAsync"` where `StartAsync` returns `Task<Outcome?>`: `null` when the tuning run started, or
  `Outcome.Fail("why, in plain words")`; the refusal stays in the dialog (`{TestId}-refusal`). `OnConfirm` still
  works inside a CPage (the dialog then closes). After `Show()` the `Pause` property holds the `JobPause` read for the
  dialog (use it for the toast: "{node} is paused for …"). The dialog writes the pause callout
  (`{TestId}-maintenance`), the GPU check (`-gpu-checking`, `-gpu-idle`, `-gpu-busy` with `-gpu-services` =
  `services?node=<node>`, `-gpu-unknown`), and turns the confirm button into "{ConfirmLabel} anyway" when the GPU is busy.
- When a benchmark holds the model's node, Tune shows its start form with Start off and a footer line naming the job with
  a link, as Benchmark does (`benchmark-held` on this page): `ObjectLinks.ModelJob(job.ModelId, tuning: false)`.

### Publish and withdraw (BUILD-PHASE3 contract 2)

- `AlmanacSubmit` inside CPage/CScope: a `Publish…` button (`TestId`, default `almanac-publish`) that opens a wide
  dialog (`{TestId}-dialog`) with `ChildContent` (what becomes public; a default sentence otherwise), the JSON
  (`{TestId}-json`) with Copy, and "Publish to Model Almanac" (or "Publish as a new revision" after a status check found
  one, with `AllowRevisions`). A refusal stays in the dialog in plain words (`AlmanacSubmit.Plain`). Without a
  credential the button is off: "Pair under Publishing first". `DisabledReason` turns it off with another reason.
  After a publish it is "Open publication". `ShowWithdrawal` (default true) draws `AlmanacWithdrawal` beside it, as
  the old look does; the evidence package's share dialog can keep the default.
- `AlmanacWithdrawal` inside CPage/CScope: "Check publication status" (`{TestId}-check`, only without `PublicationId`)
  with its answer as a result line, and `Withdraw…` (`TestId`, default `almanac-withdraw`) that opens a confirmation
  (`{TestId}-dialog`: "stop working for everyone … cannot be undone", "Keep it public" / "Withdraw publication").
  `PublicationId` (from the local ledger) offers Withdraw… without a check. `AllRevisions` says every revision's link stops.
- On Saved runs (not rebuilt) both look and act as before (checked on the demo).

### Other

- `JobPause.ReadAsync(services, modelId, jobId)` and `JobPause.Of(window, models)`: `Headline`, `Clients`, `Rest`,
  `Footnote`; the summary package may use it to say what a running job pauses.
- `ObjectLinks.NodeServices(nodeId)`.
- The page's test ids: `model-benchmark`, `benchmark-start`, `run-benchmark` (also `data-shortcut="benchmark"`),
  `benchmark-held`, `benchmark-pause-short`, `benchmark-runs`, `benchmark-parts-tab-{result|checks|history|compare}`,
  `benchmark-part-{part}`, `benchmark-history`, `history-row-{runId}`, `view-{runId}`, `compare-{runId}`,
  `withdraw-{runId}`, `benchmark-publish`, `benchmark-published`, `benchmark-dialog`, `benchmark-failed`,
  `benchmark-history-empty`, `benchmark-compare-empty`, `benchmark-not-found`, `benchmark-legend`.

## 3. Decisions and differences from the design

1. **The running card is `JobProgressPanel` itself** (a whole card in option C), so Benchmark and Tune get the same
   card, Cancel confirmation and pause callout from one place. The design draws it as the body of the start card; the
   look is the same (title, Running badge, Cancel… in the header, footer line).
2. **Only this model's benchmark shows as running and is cancelled.** Any other job on the node (a tuning run of this
   model, another model's job) leaves the form in place with Run benchmark… off ("Wait for it, or cancel it on its
   page.") and a footer line "A tuning run on X holds node-a, about N min left." with a link to that job's page.
3. **No counts on the Benchmark and Tune tabs** (phase 2 decision 3 kept). The run count needs every run file of the
   model to be read on all five model pages; the Runs card's History part shows the count instead.
4. **History dates link to this page's Result part** (`models/<id>/benchmark#result`). A link to Saved runs
   (`ObjectLinks.Run`) was followed by Blazor before the click could show the run here. Middle-click opens the page on
   its latest run. Enter and click show that run in Result and move the focus there.
5. **Publish from the Benchmark page publishes the run without the optional evidence** (protocol, prefill sweep,
   coverage) and without a family name, as Saved runs does by default; the dialog says those are added from Saved runs.
   Published runs are read from the local publication ledger (one read), shown as "Published" with Withdraw… in History
   and as a "Published" tag in place of Publish… for the selected run.
6. **Compare across workloads** compares the cases both runs measured and says "Not measured" for the rest (the product's
   rows); no sentence warns that the workloads differ. A zero baseline still gets Same, Better or Worse.
7. **Checks** is one column: the answers table, then tool calls and how to read it. A returned answer longer than 40
   characters is cut in the table and whole in its title and on Saved runs (the demo's fake answers are 200 characters
   and made the page 1.8 windows high).
8. **Pager**: 6 rows by default, 12 and 25 offered (the design's sizes); it was 25.
9. **Failed run**: the callout names the model, the time, the cause (`ModelJobService.FailureCause`, the first "Cause:"
   line or the last line of the stored error) and the settings measured, with Log and Run again…. The product does not
   record the step a run failed at, so the design's "at 256 tokens, N = 8" is not written.
10. **Left out of the design**: the History list shown under the selected part on windows of 1700 x 900 and up (a
    layout nicety; History is one click away), the Checks count "8 of 8" on the switch (`TabItem` takes a number only;
    Answers is in Result), the start dialog's "About 7 min" estimate is the product's estimate ("about 4 min" on the demo).
11. **Scenario results** opens the Evidence Board (`jobs`): it has no filter by model today (NAV-04 partly).
12. **Words**: "Run benchmark…" and "Cancel benchmark…" open dialogs; "Pause … (503)"; noise words Quiet, Noisy, Noise
    unknown; run states Completed, Failed (a cancelled run is not saved by the product, so it never shows).

Heights at 1366 (KIT rule 1): calm, no runs 777 px (1.01x); calm with two runs, Result and History 777 px (1.01x),
Compare 791 px (1.03x), Checks 864 px (1.13x, eight answers of 40 characters, the demo's fake answers), running 768 px; `attention` 831 px (1.08x), the failed model 838 px (1.09x). The extra height
over 768 is the model header's second line (phase 2's part) and the start form's plan list.

## 4. Coverage

Rows of `_src/cov/30-evaluate.tsv` (line number in the file). "Seen" = seen in the browser at 1366 dark on the demo.
Tests named are in `ModelBenchmarkPageTests` (P), `BenchmarkPartsCTests` (C), `ModelBenchmarkHistoryTests` (H).

| # | Row | State | How checked |
|---|---|---|---|
| 1 | Model header, Benchmark tab current | met | seen |
| 2 | Not found with Go to Models | met | P `UnknownModel_SaysSo…`; `check.py` on `models/gone/benchmark` |
| 3 | Lede | met | seen: card note "no restart" and the start dialog's sentence |
| 4 | Run a scenario suite | met | seen (card header) |
| 5 | Error after a refused start | met | in the dialog, which stays open: P `ARefusedStart_IsReportedInTheDialog…` (not producible on the demo) |
| 6 | Workload select (presets + Classic; Embeddings; none for rerankers) | met | seen; H `PresetPicker_*`; reranker read in the code |
| 7 | Workload description list | met | seen (hint, Chat, Long prompt, Answers, Left out); H `PresetPicker_OffersTheGenerationPresets…` (Agents & tools adds Shared prefix and Tool calls) |
| 8 | Embedding description list | met | H `EmbeddingModel_…` (`benchmark-embedding-intro`) |
| 9 | Reranker sentence or unsupported text | met | read in the code (no reranker in the demo or tests) |
| 10 | Classic suite description list | met | read in the code (`benchmark-classic-intro`) |
| 11 | Prefill sweep checkbox | met | seen; the embedding variant says why it is absent (read in the code) |
| 12 | Settings measured and Takes with both wordings | met | seen ("the last run took 1m 05s"); P `NoRunsYet…` ("estimate; nothing measured yet") |
| 13 | "API paused for every model" callout | met | seen: footer "Pauses demo-dgx while it runs (503)."; dialog names the models |
| 14 | Run benchmark off with a reason | met | P `StoppedModel…`, `AnotherJobOnTheNode…`; seen on the failed model in `attention` |
| 15 | Result section: time, duration, settings | met | seen |
| 16 | Failed-run callout | met | P `AFailedRun_SaysWhatFailed…` (no failed run on the demo) |
| 17 | History heading, note, empty state | met | seen ("newest first", "No benchmarks yet" with its next step) |
| 18 | History table | met | seen; H `HistoryRow_…`, `EmbeddingModel_…` |
| 19 | Compare boxes: two at most, off for failed runs, with reasons | met | P `Compare_TakesTwoRuns…` |
| 20 | View moves focus to Result; off without result or error | met | seen by keyboard (Enter on a date: Result selected, focus on its panel); P `ADateInHistory…`; a run without either has its date as plain text (read in the code) |
| 21 | Pager and legend | met | seen; H `History_IsPaged…` |
| 22 | Column help | met | as designed: units under the column names, legend in the footer; H `HistoryTable_PutsTheUnit…` |
| 23 | Live reload every 10 s and at the job's end; the new run selected | met | seen (the run started from the dialog ended and showed in Result); the running card is a live region: C `RunningCard_NamesTheModel…` |
| 24 | Start dialog title, body, confirm | met | seen; P `RunBenchmark_AsksFirst…` |
| 25 | Maintenance line, global or node-scoped | met | seen (node-scoped, with models and demo-pc); C `JobPause_*`, `StartDialog_NamesThePausedNode…`; P (global) |
| 26 | GPU check, four outcomes; Services link carries the node; confirm off while checking | met | seen (no telemetry); C `StartDialog_…` (busy, `services?node=pc`, "Run benchmark anyway"); checking and idle read in the code |
| 27 | Panel heading with served name | met | seen; C `RunningCard_NamesTheModel…` |
| 28 | Phase text; tuning candidate line | met | seen (benchmark); C `RunningCard_ForTuning…` |
| 29 | Progress bar, Elapsed, Left (and the late wording) | met | seen; C; the late wording read in the code and in `UiComponentTests` (old look) |
| 30 | "API: Paused (503)" | met | seen: "demo-dgx is paused; demo-pc keeps serving" with the models |
| 31 | Cancel, one click | met | asks first, own benchmark only: P `OwnBenchmark_CancelAsksFirst…`, C; seen (dialog opened and closed with Esc) |
| 32 | Speculative acceptance | met | C `ResultPart_NoisyRun…` (no speculation on the demo) |
| 33 | Noise: Noisy with reasons, unknown, Quiet with idle GPU | met | Quiet seen; Noisy C; unknown read in the code |
| 34 | Reranker result | met | read in the code |
| 35 | Embedding result | met | H `EmbeddingModel_…`; bar column read in the code |
| 36 | Generation table, every column at 1366 | met | seen; P `Result_ShowsTheWorkloadsMeasurements…` |
| 37 | Bar chart | met | seen (column beside Total) |
| 38 | Result facts, "not part of this workload" | met | seen; P `Result_ShowsTheWorkloads…` |
| 39 | Tool calls and objective answers | met | Checks part: C `ChecksPart_*`; seen |
| 40 | Thinking on | met | read in the code (the demo has no thinking model) |
| 41 | Compare header sentence, hardware and noisy warnings | met | seen ("Same settings … Same hardware (demo-dgx), both runs Quiet."); C `Compare_SaysSame…`; the warnings read in the code (`ProvenanceTests` covers the old look's hardware line) |
| 42 | Compare table with verdicts | met | seen; P `Compare_TakesTwoRuns…`; C `Compare_AZeroBaseline…` |
| 43 | Publish and withdraw a benchmark run | met | P `PublishAndWithdraw_EachGoThroughADialog…`, `Publish_WithoutAPublisherCredential…`; seen off ("Pair under Publishing first": the demo has no credential) |
| 143 | AlmanacSubmit | partly (mine: the dialog form) | C `PublishDialog_ARefusalStays…`, P; the share dialog itself is the evidence package's |
| 144 | AlmanacWithdrawal | partly (mine: the dialog form) | C `WithdrawDialog_…`, P; the share dialog is the evidence package's |

Findings (`_src/findings/30-evaluate.tsv`, `00-cross.tsv`), this screen's part:

| Finding | State | How checked |
|---|---|---|
| MB-01 | met | P `OwnBenchmark_CancelAsksFirst…`, `AnotherJobOnTheNode…` |
| MB-02 | met | seen at 1366 and 1920; `check.py` (no sideways scroll at 1366/1920); on a phone the bar column folds (`c-p2`) |
| MB-03 | met | seen (dialog and running card) |
| MB-04 | partly (this screen met) | seen: kit card, table, state words, callouts, dialogs |
| BT-05 | met on this screen | served names in the running card, dialogs, toasts, held line: C and P (demo served names equal ids) |
| BT-11 | met on this screen | P `PublishAndWithdraw…` |
| CC-01 | partly (this screen met) | Completed, Failed; Quiet, Noisy, Noise unknown; Right, Wrong; Valid, Invalid |
| CC-02 | met on this screen | `check.py` (every empty state has an enabled next step) |
| CC-04 | met on this screen | C (`aria-live="polite"`, role status); refusals are alerts |
| NAV-04 | partly | Scenario results (Evidence Board, no model filter) and Saved runs in the Runs header: seen |
| D-02 | met on this screen | C `StartDialog_…` |
| D-23 | met | as MB-01 |
| XC-03 | partly (this screen met) | start, cancel, publish, withdraw each ask first: P, C |
| XC-11 | partly (this screen met) | `check.py` at 1366 and 1920 |

## 5. For the lead

- Move `/models/fake-coder/benchmark` to `rebuilt` in `tools/ui-check/routes.json`. `models/fake-vision/benchmark`
  (attention) and an unknown model also pass.
- No rule wanted in `c.css`. Layout rules are in `BenchmarkResultView.razor.css` (`c-bm-two`, `c-bm-bar`).
- Demo states that would let more rows be seen: a saved benchmark run (two, for Compare), a failed run, a Noisy run, a
  run with speculation and thinking, an embedding model, and a publisher credential pointing at a stub (Publish and
  Withdraw dialogs are tested, not seen). Runs here were made with `POST /api/models/fake-coder/benchmark` (with
  `?preset=InteractiveChat` for a workload run).
- Tune (wave 2): see section 2. Its page keeps working in its old look with the new parts (seen on the demo, start
  dialog opened and closed).
- Last full run on this branch (commit before this line): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors;
  `dotnet test tests/MirbadLLM.UnitTests` 6,436 tests, 0 failed, 6,423 passed, 13 skipped.
