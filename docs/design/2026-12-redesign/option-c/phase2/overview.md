# Phase 2, package "overview": notes

Branch `redesign/c-phase2-overview` (the phase branch is merged in at f040862; it is behind `redesign/c-phase2` by
the notes commit 0618d5b only). Preview port 8093, container `mirbadllm-p2-overview`.

## 1. What the package is and its state

A model's Overview (`Pages/ModelOverview.razor`, design screens `model` and `model-failed`) under the header
package's `<ModelHeader>`, the Capabilities panel, the live charts, and what the Overview needs of the Move and
Unplace dialogs.

State: done. Three workers built it; the first two were stopped by account limits. The third checked what the
first two left, fixed what section 3 lists under "found wrong", and wrote the tests and these notes.

Files of the package:

- `Pages/ModelOverview.razor` and `.razor.css`: the page, rebuilt in `CPage`.
- `Ui/ModelCapabilityPanel.razor` and `.razor.css`: the capability table (card) and the grouped list (failed form).
- `Ui/ModelLiveChart.razor` (new): one chart of the Live card.
- `ModelEditor/MoveModelDialog.razor`, `ModelEditor/UnplaceModelDialog.razor`: option C's look and behaviour when
  the cascaded `UiKit` is `C`; unchanged on Settings.
- Tests: `Web/ModelWorkspaceTests.Overview.cs` (new, a second part of `ModelWorkspaceTests`),
  `Web/ModelWorkspaceTests.cs` (five Overview tests updated, the class made `partial`), `Web/PlacementEditorTests.cs`
  (six new tests of the Overview on several nodes).
- Outside the package, one change: `wwwroot/c.css`, four lines of `.c-stepper` (section 5, item 1).

Plan:

- [x] `ModelOverview.razor` in `CPage`: loading, not found, the usual form (Live, Configuration, Capabilities, Last
      benchmark, Tuning, Placement), the failed form (cause, ways to fix it, last log lines, four tabs).
- [x] The Capabilities panel and the chart checked part by part, with tests.
- [x] Move and Unplace dialogs in option C's look on the Overview, unchanged in Settings.
- [x] Tests updated (`ModelWorkspaceTests`), new tests for each state.
- [x] Browser: 400, 1366, 1920, dark and light, calm and attention; `check.py`, `contrast.py`, `keys.py`.
- [x] Screenshots `overview-*-1366.png`, sections 2 to 5 of these notes.

Height (KIT rule 1), measured by `check.py` and by screenshot:

| Screen | 1366 x 768, calm | 1366 x 768, attention (the pause banner is on) | 1920 x 1080 | 400 |
| --- | --- | --- | --- | --- |
| `model` (`/models/fake-coder/overview`) | 787 px, 1.02x | 840 px, 1.09x | 1080 px, 1.00x | 2,784 px, one column |
| `model-failed` (`/models/fake-vision/overview`) | the model does not exist in the calm fleet: "No model called", 768 px | 788 px, 1.03x | 1080 px, 1.00x | 2,115 px, one column |

The first row of the usual form keeps one height (394 px at least) in every state, so the page does not jump when a
model becomes Ready. Inside the page two cards scroll when their content is longer than the row: Capabilities (by
350 px when three results with their sentences are in; section 3, item 7) and Configuration (not in the demo).

## 2. What another package may call or rely on

### 2.1 The page

Route `/models/{Id}/overview`, `[RebuiltPage]`, root `data-testid="model-overview"`.

Anchors another page may link to:

- `models/<id>/overview#fix`: the card "Ways to fix it" (failed form only).
- `models/<id>/overview#placement`: the Placement card (usual form, several nodes only). In the failed form
  Placement is a tab: button `overview-about-tab-placement`, panel `#tabpanel-placement`. The page does not open
  that tab from the address.

`data-testid`s (all kept from the old page where the element still exists; `-value` is the figure of a tile):

- States of the page: `overview-not-found`, `overview-loading`, `overview-error` (+ `overview-error-dismiss`).
- Live card `overview-state`: `overview-window`, `overview-window-5|15|60`; `overview-kpis`, `overview-tok-s`,
  `overview-running-waiting`, `overview-ttft`, `overview-kv`, `overview-failed`; `overview-charts`,
  `overview-chart-speed|ttft|requests|kv` (each with `-empty` when it has no sample); `overview-progress`,
  `overview-progress-restart`, `overview-progress-log`; `overview-starting`, `overview-follow-log`;
  `overview-stopping`; `overview-stopped`; `overview-queued`, `overview-cancel-start`; `overview-unplaced`,
  `overview-place`; `overview-not-read`, `overview-read-again`; footer `overview-router` or `overview-no-metrics`.
- Configuration `overview-config`: `overview-change`, `overview-served-name`, `overview-copy-served-name`,
  `overview-node`, `overview-gpus`, `overview-runtime`, `overview-source`, `overview-on-demand`, `overview-tags`,
  `overview-budget`, `overview-context`, `overview-kv-setting`, `overview-speculative`, `overview-at-once`,
  `overview-image`, `overview-extra-args`, `overview-pending`, `overview-apply`.
- Capabilities `overview-capabilities`: section 2.2.
- Last benchmark `overview-benchmark`: `overview-benchmark-summary`, `-runs`, `-jobs`, `-saved`, `-settings`,
  `-empty`. Tuning `overview-tuning`: `overview-tuning-found`, `-open`, `-text`.
- Placement `overview-placement`: `overview-placement-node`, `overview-placement-node-state`,
  `overview-during-jobs`, `overview-move`, `overview-unplace`, `overview-view-move`, `overview-move-active`,
  `overview-placement-none`, `overview-no-moves`.
- Failed form: `overview-failure`, `overview-failure-nodetail`, `overview-restarting`, `overview-restarting-stop`;
  `overview-fixes`, `overview-fixes-again`, rows `overview-fix-move-<node>`, `overview-fix-gpu-<index>`,
  `overview-fix-stop-<model id>`, `overview-fix-settings`, `overview-fix-start` (+ `overview-fix-start-button`);
  `overview-log`, `overview-failure-logs`, `overview-log-copy`, `overview-log-lines`, `overview-log-empty`;
  `overview-about` with tabs `overview-about-tab-config|capabilities|placement|results` and panels
  `#tabpanel-config` (`overview-config`), `#tabpanel-capabilities`, `#tabpanel-placement` (`overview-placement`),
  `#tabpanel-results` (`overview-results`, with `overview-router`).

Start…, Stop…, Restart… and Apply… on the page open the header package's dialogs through the page's own
`<ModelLifecycle>` (`AskStartAsync`, `AskStopAsync`, `AskRestartAsync`, `AskApplyAsync`); a queued start is cancelled
with `CancelStart`. The page reads the reasons from `ModelControls`.

### 2.2 `Ui/ModelCapabilityPanel.razor`

Parameters: `Model` (required), `State` (`ModelState`), `Span` (the card's columns, default 3), `Bare` (no card and
the tasks grouped by word: the tab of the failed form), `WorksChanged` (`EventCallback<int>`, how many tasks read
Works). It renders nothing when `DeploymentQualificationService` is not registered.

`internal static string When(DateTimeOffset at, DateTimeOffset? now = null)`: a time as KIT rule 11 writes one, in
the controller's local time ("9 Dec 21:40", the year when it differs, " UTC" when the controller's time is UTC).
The Overview uses it for every date it prints.

`data-testid`s: `overview-capabilities` (root); card form: rows `capability-<task>` (`chat`, `toolcalling`,
`coding`, `vision`, `visionjpeg`, `embedding`, `reranking`), the row under a task with what the check said
`capability-<task>-result`, `capability-<name>-state`, `capability-<name>-by`, `automatic-<name>` (name is
`chat`, `tool-calling`, `coding`, `vision`, `vision-jpeg`, `embedding`, `reranking`); grouped form:
`capability-groups`, `capability-group-<works|failed|not-checked|not-offered>` and `-state`, and
`capability-<task>` for each task in a line; both forms: `capability-summary`, `capability-check` (button; a menu
`capability-check-menu` with items `check-<name>-support` when it is on), `capability-check-why` (the reason when it
is off, in the line beside it), `capability-error`, `capability-done`.

### 2.3 `Ui/ModelLiveChart.razor`

Parameters: `Title` (required), `Key`, `Empty`, `Unit`, `Solid`, `Dashed` (lists of `LineChartPoint`), `Now`,
`Window`, `Top`, `TestId`. `internal static double Round(double max)`: the end of the scale. The empty text is at
`{TestId}-empty`. Its layout rules are in `Pages/ModelOverview.razor.css` (`.c-mo-fig`, `.c-mo-charts`), so a
second page that wants the chart must bring its own layout.

### 2.4 The dialogs

`MoveModelDialog`: parameters as before (`Model`, `Nodes`, `Running`, `OnChanged`, `PollInterval`).
`OpenAsync(bool progress = false, string? target = null)`: `target` picks a node when it is one of the offered
ones (new, optional). With `UiKit.C` cascaded it draws `dialog.c-ui.c-dlg.c-dlg--wide`; new hooks there:
`move-dialog-title`, `move-dialog-x`, `move-stepper`, `move-stepper-target|progress|result`, `move-confirm-why`,
`move-cancel-why`. The other `move-*` hooks are the same in both looks.

`UnplaceModelDialog`: parameters and `Open()` as before. With `UiKit.C` the refusal is the `ConfirmDialog`'s own
(`unplace-dialog-refusal`), not `unplace-error`.

## 3. Decisions and differences from the design

Differences from the design, each with its reason:

1. Configuration's note reads "as saved", not "as running": the card shows the saved definition. What waits for a
   restart is said in the card's footer, with Apply….
2. The failure callout reads "X failed on NODE: cause" (the phase 1 wording), not "did not start": the product does
   not know whether a failed model had started.
3. Left out, because the product has no source and `changes.md` does not name one: "Used at start" (memory at
   start), "since <date>" on Placement, the runtime's version, the row "close the programs that hold the GPU" with
   figures of outside use, a computed "lower the context to N" row, the count of scenario jobs that name the model,
   and the sentence that a degraded node does not cause the failure.
4. "Ways to fix it" has these rows, each with a figure of the fit preview or the words "Not known" / "Not computed":
   move to each node that can take the model; another GPU of its node (a node with separate GPUs, a model on one
   GPU); stop a model that runs beside it (computed on unified memory only; on separate GPUs it reads "not computed:
   it depends on the GPUs the two use"); "Give it less to hold, or other GPUs" (Settings; "Not computed", the fit
   check in Settings shows it); start it again as it is. The primary button is "Start…" when the model fits as it
   is (then memory is not the cause), else the first move that fits.
5. Scenario jobs: the button "Scenario jobs" and the line in the Results tab open the Evidence Board (`jobs`). No
   list of jobs by model exists, so no count is shown.
6. Capability results are the product's own sentences ("The runtime returned a valid response to the task
   probe."), not the design's two words. So a result is a row of its own under its task, across the card, and the
   date breaks between day and hour. "by hand" is shown only for a check run from the open page, "auto n/m" only
   where the automatic check's result is the one shown: the stored record does not say who ran a check. A task
   the model is not tagged for reads "Works" when a check of it passed (seen: Embedding of fake-coder after the
   automatic check); it never reads "Failed".
7. With three results in, the Capabilities card at 1366 shows two or three tasks and scrolls inside (350 px). At
   1920 all seven rows are in view. The design's seven lines hold only with two-word results.
8. A result that no longer counts (the model does not run, or runs with other settings) says so in plain words:
   "The last result is not counted: the model is not running, or its running settings were not read." and "The last
   result was measured with other settings." The record's own sentences name the "configuration digest"; they are
   not shown. "Not checked" without a check shows no sentence ("No task probe was recorded" repeats the word).
9. The failed form's Capabilities tab groups the tasks by word (as the design does): one line for each word, with
   the date and "was X before" in brackets after a task.
10. The Live card's footer in the figures form says where the Failed count comes from and what the router has in
    flight, and repeats no figure of the tiles (XC-08). In the other states it is the router's line in full.
11. The page says "Reading the model, its state and its node…" until the first state reading is in, so "Its state
    was not read" and "Not running" are never flashed.
12. The page mounts its own `<ModelLifecycle>` beside the header's (header.md allows it); both use the same start
    queue, so a start queued from the header is shown and cancelled on the page.
13. The steps of the Move dialog (Target, Progress, Result) are not controls: they show where the move is. They
    are `div`s, not links (section 5, item 1).
14. Times: dates by `ModelCapabilityPanel.When`; the last start "took 1:35" by `UiFormat.ElapsedClock`. Two ages
    keep the product's older form, "report of 4s ago" in the fix card's note (`UiFormat.Elapsed`).
15. `Href="jobs"` is written by hand: `ObjectLinks` has no method for the Evidence Board.

Found wrong in the work of the first two workers, and fixed:

- The header and "Its state was not read" were drawn before the first reading (item 11).
- The Live footer repeated the Failed and total figures of the tile (item 10).
- Dates were in the old `RunTime` form; nine places now use KIT's form.
- Capability rows were in the store's order; they are in the design's order. "next try" was shown for a task the
  model does not offer.
- The failed form's Capabilities tab drew the seven-row table and made the page taller than the window (item 9).
- The Configuration tab drew three pairs in a row at 1366 and cut values; two pairs below 1700 px.
- Placement lacked the node's state and "During jobs"; the vLLM image was not said; the fix table lacked the other
  GPU of the node and guessed "its node reported no free memory" for a neighbour on separate GPUs.
- The capability table was wider than its card at 1366 (the date was cut), and the reason "Start the model to
  check" was squeezed to one word a line.
- The Move dialog's steps were links without an address (`check.py`: "no behaviour").
- A chart's scale counted samples older than its window.
- In a state without figures the first row was lower than Configuration needs, so the card was cut.

## 4. Coverage

"Seen" means I saw it in the browser on the demo (port 8093), at 1366 dark unless a width or theme is named; the
calm fleet and `DEMO_STATES=attention` are named where it matters. "Test" names the bUnit test: `MW.` is
`ModelWorkspaceTests`, `PE.` is `PlacementEditorTests`. A state the demo cannot produce is checked by test only,
and the line says so.

Coverage rows (`_src/cov/20-serve.tsv`, numbered by line):

| Row | State | How it was checked |
| --- | --- | --- |
| 1 Logs: ways in, my part (failure callout, Starting state) | met | Seen: "Full log" on the log card of fake-vision, "Follow the log" on fake-reasoner (Starting), "Log of the last run" on fake-archive (Stopped). Tests `MW.Overview_FailedModel_ShowsCauseAndLogLink_AndNoLiveNumbers`, `MW.Overview_Starting_SaysWhatTheRuntimeUsuallyTakes_…`. The links were not followed. |
| 14 `?model=` opens the model's page | not mine | The redirect is the Models page's. The Overview is the page it must open. |
| 34 drawer: the Overview takes its place | met | Seen on fake-coder: Speed, In flight, First token, KV cache, Failed with the count; four charts; window 5, 15, 60 min pressed; Configuration; Placement; the router's line. Tests `MW.Overview_Ready_ShowsFirstTokenAndFailedShare_AndTheFooterRepeatsNoFigure`, `MW.Overview_ChartWindow_IsChosenOnTheCard_AndTheChartsFollowIt`. |
| 39 row click opens the drawer | not mine | The row is the Models page's. |
| 40 links from a row, my part (the failed model opens its failure page) | met | Seen: `/models/fake-vision/overview` is the failed form in the attention fleet. Same address for both forms. |
| 42 drawer actions, my part | met | Seen: Chat, Start…, Stop… are the header's on the page; nothing of the drawer is left to draw. |
| 43 Apply dialog, my part (Apply… on the page) | met, by test only | `MW.Overview_RestartPending_NamesTheSettingsThatWait_AndAppliesThroughTheSharedDialog`: "1 change waits:" with the setting's name, Apply… opens a dialog. No model of the demo had a pending restart when I looked. The dialog is the header package's. |
| 44 "Start X anyway?", my part (Start… in the fix table) | met | Seen: "Start…" is the primary button of fake-vision's fix table ("Fits, 48.0 GiB free now"). Test `MW.Overview_Failed_ShowsTheWholeCause_TheKeptLines_AndTheWaysToFixIt` (it opens a dialog). The dialog was not pressed through from this button. |
| 48 crash note texts, my part (the callout in both forms) | met, by test only | `MW.Overview_CrashedAndStartingAgain_KeepsTheFailedForm_SaysWhichAttempt_AndOffersStop`, `MW.Overview_Failed_AfterTheCrashLimit_SaysRestartsArePaused`. The demo has no crashed model. |
| 49 failure summary rules, my part | met | Seen: the whole cause in the callout of fake-vision, wrapped, not cut. Tests `MW.Overview_Failed_ShowsTheWholeCause_…` (a cause of 200 characters), `MW.Overview_Failed_WithoutDetails_SaysNoneWereReported_AndTheLogCardIsEmpty` ("No details were reported", by test only). |
| 67 ways in | partly, my part met | The page answers at `models/<id>/overview` for both forms. The links on Models, Overview and Connect are other packages'. |
| 68 model header, Overview tab current | met | Seen. Test `MW.Overview_FailedModel_…` (`aria-current="page"`). |
| 69 not found with Go to Models and Add model | met | Seen in the calm fleet at `/models/fake-vision/overview`. Tests `MW.Overview_UnknownModel_ShowsNotFound`, `MW.Overview_UnknownModel_OffersTheListAndAddModel`. |
| 70 loading | met, read in the code | `ModelOverview.razor:41-49`: the busy card until the model and the first state reading are in. Not seen (it lasts under a second on the demo) and no test holds it. |
| 71 state note in the Live card | met | Seen: Starting (fake-reasoner), Not running (fake-archive, fake-embed). By test only: Stopping (`MW.Overview_Stopping_SaysWhatReturns_AndStopped_SaysWhereToStart`), Queued (`MW.Overview_QueuedStart_NamesTheModelItWaitsFor_AndIsCancelledOnThePage`), Not placed (`MW.Overview_ModelOnNoNode_SaysSo_AndWithoutMoves_SendsToSettings`), state not read (`MW.Overview_StateNotRead_SaysSo_AndReadsAgainOnTheButton`). |
| 72 Starting note | met | Seen on fake-reasoner: "vLLM usually takes 2–5 min. No start of this model has been measured yet." Tests `MW.Overview_Starting_SaysWhatTheRuntimeUsuallyTakes_TheLastMeasuredStart_AndLinksTheLog` ("took 1:35"), `MW.Overview_Starting_WithoutAMeasuredStart_SaysSo_AndInventsNoTime` (llama.cpp). |
| 73 the failure page | partly | Seen: cause, fix table with figures, log lines with Full log and Copy, four tabs. Not met: the rows and figures of section 3, item 3. |
| 74 Stalled notice with Restart… and Log | met, by test only | `MW.Overview_StalledModel_SaysSoOnThePage_WithRestartAndTheLog`. The demo has no stalled model. |
| 75 progress issue texts | met, by test only | Same test for "Stalled: …" (without "Stop and start it": the button says it). The "Slow: …" text is the same code path; no test of mine shows it. |
| 76 KPIs | met | Seen. Tests `MW.Overview_ReadyModel_ShowsLiveNumbers_KvCacheOnlyForVllm`, `MW.Overview_Ready_ShowsFirstTokenAndFailedShare_…`, `MW.Overview_Ready_WithoutARequestOrAFinishedOne_ShowsDashes_NotZeros`. |
| 77 footnotes | met | Seen: the Stopped text. By test only: MLX (`MW.Overview_Mlx_SaysWhyTheFiguresAreEmpty`). The SGLang note is read in the code (`ModelOverview.razor:427-430`), no test. |
| 78 Served name with Copy | met | Seen. The press of Copy was not checked in the browser; the code is the old page's. |
| 79 Node and GPUs | met | Seen: "unified memory, no GPU choice (demo-dgx's report)", "GPU 1 (demo-pc's report)" on fake-assistant, "not reported by demo-old yet" on fake-archive. Not placed: `MW.Overview_ModelOnNoNode_…`. |
| 80 Runtime, Budget, Context, Speculative and the joined rows | partly | Seen. Test `MW.Overview_Configuration_ShowsSourceOnDemandTagsAndTheRuntimesOwnRows`. Not met: "Used at start" (section 3, item 3). |
| 81 Pack, Image and Extra args, or At once | met | Seen: "At once 4 requests". Image and Extra args by test only (`MW.Overview_Configuration_OfAContainerRuntime_ShowsItsImageAndExtraArgs_AndNoVllmRow`); Pack is read in the code. |
| 82 Change and the pending line | met | Seen: Change, "No saved change waits for a restart." Test as row 43. |
| 83 Capabilities panel | met | Seen: the table, Works with its result and "auto 1/3", "Not checked" with "next try", the Check… menu opened by `check.py`, "Start the model to check" on fake-reasoner. Tests `MW.OverviewChecksChatOnlyOnClickAndShowsCheckedResult`, `MW.OverviewRefreshesPlannerChat…`, `MW.Capabilities_ListTheTasksInOneOrder_AndAnUntaggedTaskIsNeverFailed`. |
| 84 Last benchmark | met | Seen: the empty text and Go to Benchmark. A run by test only: `MW.Overview_LastBenchmarkAndTuning_ShowTheSavedRuns_TheirCounts_AndWhatWasMeasured` (the demo has no saved run). No count of scenario jobs (section 3, item 5). |
| 85 Placement | partly | Seen: node with its state, During jobs, Move…, Unplace…; "A job holds it" beside Move… on fake-archive. By test only: Moving with View progress (`PE.Overview_Move_CanBeCancelledDuringTheDownload_AndPlacementSaysWhereItIs`), Place… . Not met: "since when". |
| 86 "Moves are not available on this master" | met, by test only | `MW.Overview_ModelOnNoNode_…`. |
| 87 actions | met | Seen: every button and link of the page; `check.py` pressed the states and opened the dialogs. `keys.py` passed (184 checks, attention; 186, calm). |
| 88 seven tasks, four words | met | Seen. Tests `MW.Capabilities_ListTheTasksInOneOrder_…`, `MW.OverviewChecksChatOnlyOnClick…`. |
| 89 "was X before", "auto n/m", "by hand" | met | Seen: "auto 1/3". By test only: "by hand" (`MW.OverviewChecksChatOnlyOnClick…`), "was Works before" (`MW.Capabilities_OfAFailedModel_AreATab_GroupedByWord_…`). |
| 90 the two refusals | partly checked | The sign-in refusal: `MW.OverviewChecksChatOnlyOnClick…`. The two texts of the row are read in the code (`ModelCapabilityPanel.razor`, `CheckAsync`); no test of mine. |
| 91 Check… off while a check runs or not Ready | met | Seen: off with "Start the model to check". Tests `MW.OverviewChecksChatOnlyOnClick…` ("Checking chat…"), `MW.Capabilities_OfAFailedModel_…`. |
| 106 TagList: chips in Configuration | met, by test only | `MW.Overview_Configuration_ShowsSourceOnDemandTagsAndTheRuntimesOwnRows`. The demo's models have no tag ("none" seen). |
| 107 ModelLifecycle, my part | met | The page opens the shared dialogs: tests of rows 43, 44, 74 and `MW.Overview_QueuedStart_…`. |
| 108 Playground: ways in | not mine | Chat is the header's button. |

Rows 92 to 104 are the header package's (`header.md`).

Findings:

| Finding | State | How it was checked |
| --- | --- | --- |
| MO-02 the Overview holds what the drawer showed | met | As row 34. |
| MO-05 nothing under a phone bar | met | Seen at 400, dark and light, both screens: one column, the actions in the header. |
| MO-17 Capabilities is a compact table | partly | Seen. Not met: seven lines (section 3, items 6 and 7). |
| MO-18 GPUs row from the node's report | met | As row 79. |
| MO-19 loading | met, read in the code | As row 70. |
| MO-20 the model id's colour | header's | `contrast.py`: 0 text nodes under the floor on both screens, dark and light, calm and attention. |
| MO-21 Move and Unplace | met | Seen: both dialogs on the Overview (the first step of Move, Unplace with "Stop and unplace"). Tests `PE.Overview_Placement_…AndTheMoveDialogInOptionC`, `PE.Overview_Move_CanBeCancelledDuringTheDownload_…`, `PE.Overview_Move_AfterTheSourceStopIsConfirmed_OffersNoCancel_AndSaysWhy`, `PE.Overview_Move_Refused_KeepsTheReasonInTheDialog_…`, `PE.Overview_Unplace_OfARunningModel_NamesBothEffects_AndARefusalIsTheDialogsOwn`. A move was not run in the browser. |
| MO-29 Not offered, never Failed | met | Seen. Test `MW.Capabilities_ListTheTasksInOneOrder_AndAnUntaggedTaskIsNeverFailed`. |
| D-12 kit parts | met | Read in the code: `Card`, `c-tbl`, `c-st`; two layout rules of its own. |
| D-17 buttons off until answered; refusal in the dialog | met | Read in the code (`disabled="@_busy"` on Move, Cancel, Close) and the tests of MO-21. The "Sending…" moment was not seen. |
| XC-02 one name, one way in | met, my part | Seen: nodes by id, runtime names in KIT's form, "At once". |
| XC-03 an action asks first | met | Stop…, Restart…, Start…, Apply…, Move…, Unplace… all open a dialog (seen for Move and Unplace; tests for the others). Cancel of a queued start acts at once and says so in a toast: it stops nothing that serves. |
| XC-05 failure text | met | Seen: object, cause, next steps as buttons. No exception text: `ReadFixesAsync` and the copy fall back to words. |
| XC-08 each figure once | met | Test `MW.Overview_Ready_…AndTheFooterRepeatsNoFigure`. Heights: section 1. |
| XC-12 states are icon and word; no row is a button | met, my part | Seen. |
| XC-13 no rule of another component's scoped CSS | met | Read in the code: the panel uses `c.css` classes and its own two rules. |

Checks run on the last build:

- `check.py --only models/fake-coder/overview,models/fake-vision/overview --no-others`: calm 0 problems (1366: 787 px and 768 px; 1920: 1.00x);
  attention 0 problems (1366: 840 px and 788 px; 1920: 1.00x).
- `contrast.py`, same routes: 0 under the floor in both fleets (442 text nodes calm, 690 attention).
- `keys.py`: 186 of 186 calm, 184 of 184 attention.
- Settings (`/models/fake-coder`, not rebuilt): Move and Unplace open in the old look, as before. Seen at 1366
  dark.
- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. The whole of `dotnet test
  tests/MirbadLLM.UnitTests`: 6,311 tests, 0 failed, 6,298 passed, 13 skipped (12 min).

## 5. What the lead must do when integrating

1. **`c.css`, changed by this package (four lines of `.c-stepper`):** a step may be a `div` (`.c-stepper li > div`,
   its `::before`, `.c-done > div::before`, and `cursor: default`). The Move dialog's steps are not controls;
   as links without an address `check.py` reported them as dead. If the install or add-model package draws a
   stepper of states, it can use the same form.
2. **Header links.** Repoint `header-menu-move` and `header-place` in `Ui/ModelHeader.razor` (both go to Settings
   today) to `models/<id>/overview#placement`. For a failed model Placement is a tab (section 2.1); the address
   does not open it.
3. **Models page.** Its "Fix" button of a failed row can go to `models/<id>/overview#fix`.
4. **`RecipeTargetReport`.** The Move dialog shows the recipe report in the old look inside option C's dialog for a
   model installed from a recipe. When the install package's `Kit="UiKit.C"` parameter is merged, pass it in
   `MoveModelDialog.razor` (one attribute, in the `C` branch). I did not depend on it.
5. **`ModelCapabilityPanel.When`** is the Overview's date helper. It belongs in `UiFormat` if another page wants
   KIT's date form; `UiFormat.RunTime` writes the older one.
6. **`ObjectLinks`** has no method for the Evidence Board; the page writes `jobs` by hand in two places.
7. **Tests.** `ModelWorkspaceTests` is `partial` now (two files). `tests/…/Web/PlacementEditorTests.cs` gained six
   tests at the end of its page tests; they use its private `PlacementCluster`.
8. **Screenshots:** `phase2/overview-model-1366.png` (calm), `phase2/overview-model-failed-1366.png` (attention).
