# Phase 2, package "header": notes

Branch `redesign/c-phase2-header`, from `redesign/c-phase2` at 8eda342. Preview port 8092.

## 1. What the package is and its state

The model's header (option C's object bar) on the five pages of one model, the lifecycle dialogs that the header and
the Models list share, the Apply dialog, and one helper that says why a model's control is off.

State: built, tested, pushed. Open points are in section 3 (differences) and section 4 ("partly", "not checked").

Checks, last runs:

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors.
- `dotnet test tests/MirbadLLM.UnitTests`, whole suite, on commit 0ab44d4 (the last change to code or tests): 6,249 tests,
  6,236 passed, 13 skipped, 0 failed. At the start of phase 2 the suite had 6,207 tests.
- Calm fleet, build of the final code: `check.py --only` on the five pages of fake-coder: 0 problems (400, 1366, 1920;
  dark and light; three dialogs opened per page). `contrast.py` on the same routes: 1,068 text nodes, 0 under the
  floor. `keys.py`: 186 of 186.
- Attention fleet (`DEMO_STATES=attention`), build before the last two small changes (a hidden duplicate reason
  removed; the "Stop X" rows of the no-fit state): `check.py --only` on 11 routes of fake-coder, fake-vision (Failed),
  fake-reasoner (Starting), fake-archive (held by a job), fake-embed (Stopped): 0 problems. `contrast.py`: 2,660 text
  nodes, 0 under the floor. The first run of `check.py` found two things, both fixed: the bar was 11 px wider than a
  400 px window, and a Start… button that was off still announced a dialog.
- Height (KIT rule 1): the header is 84 px high at 1366 and 1920 (two rows) and 136 to 216 px at 400 px, where the
  buttons and reasons wrap. The pages under it are not rebuilt; `check.py` prints for fake-coder at 1366: Logs 1.00x,
  Tune 1.03x, Benchmark 1.26x, Overview 1.72x, Settings 4.06x of one window.

Screenshots (1366, dark): `header-settings-calm-1366.png`, `header-failed-1366.png`,
`header-restart-pending-1366.png`, `header-dialog-start-1366.png`, `header-dialog-stop-1366.png`,
`header-dialog-restart-1366.png`, `header-dialog-delete-1366.png`, `header-dialog-apply-1366.png`,
`header-dialog-apply-sent-1366.png`. There is none of the "does not fit" and "refused" states: the demo does not
produce them.

Files changed:

| File | What |
| --- | --- |
| `src/MirbadLLM.Web/Components/Ui/ModelHeader.razor` | Rewritten as the object bar. Its own start and stop code and its "Start anyway?" dialog are gone; it calls `ModelLifecycle`. |
| `src/MirbadLLM.Web/Components/Ui/ModelHeader.razor.css` | Rewritten: layout only, classes `c-mh-*`. The old `.model-header*`, `.model-tabs`, `.model-chip*` rules are gone with their markup. |
| `src/MirbadLLM.Web/Components/Ui/ModelLifecycle.razor` | The Ask calls and their dialog added. The calls that act at once are kept. |
| `src/MirbadLLM.Web/Components/Ui/ApplyChangesDialog.razor` | One option C dialog with states; the plain restart; the separate "Restart anyway?" dialog is gone. |
| `src/MirbadLLM.Web/Components/Ui/ModelControls.cs` | New: `ModelControlFacts`, `ModelControls`, `ModelFitNote`, `ModelLifecycleWords`. |
| `tests/MirbadLLM.UnitTests/Web/ModelWorkspaceTests.cs` | Header tests updated to the new markup and behaviour, new ones added. |
| `tests/MirbadLLM.UnitTests/Web/ModelControlsTests.cs`, `ModelLifecycleTests.cs` | New. |
| `tests/MirbadLLM.UnitTests/Web/ApplyChangesDialogTests.cs` | Updated and extended. |
| `tests/MirbadLLM.UnitTests/Web/ModelEditorApplyTests.cs`, `ModelEditorLlamaCppTests.cs`, `ModelEditorMlxTests.cs`, `ModelTuneApplyTests.cs`, `ModelTuneLegacyApplyTests.cs`, `PlacementEditorTests.cs` | Assertions on the Apply dialog's old markup updated (see section 3). |
| `tests/MirbadLLM.UnitTests/Web/Fixtures/editor-vllm-*.html` | Recorded again (`MIRBADLLM_RECORD_MN226=1`): they contain the header and the Apply dialog. |

Not changed: `Pages/ModelEditor.razor`, `Pages/Models.razor`, `Pages/Dashboard.razor`, `Pages/Logs.razor`,
`Pages/ModelOverview.razor`, `Pages/ModelBenchmark.razor`, `Pages/ModelTune.razor`, `wwwroot/c.css`,
`wwwroot/js/shell.js`, `tools/ui-check/*`, every shared part of `Components/Ui/`.

## 2. What another package may call or rely on

### 2.1 The header

```razor
<ModelHeader ModelId="@Id" Current="overview" StatusChanged="OnHeaderStatus" />
```

- Parameters as before: `ModelId` (required), `Current` (`overview`, `settings`, `logs`, `benchmark`, `tune`),
  `StatusChanged` (`EventCallback<ModelStatus>`, raised when the state it read changes, first on load).
- It reads the cascading `UiKit`. Outside a `CPage` it wraps itself in an element with `c-ui` and renders its own
  `ToastHost`, and it keeps the old gap to the page body (class `c-mh-alone`, `margin-bottom: var(--ss-sp-5)`).
  Inside a `CPage` it renders no `ToastHost` and no margin: the page's row gap spaces it. Nothing to change in the
  header when a page moves into `CPage`. Put it as a direct child of `CPage`, as a row.
- The served name is `h1[data-testid=page-title]` (`tabindex="-1"`). Its text is exactly the served name. Do not add a
  second `h1` or a `PageHeader` on a model's page.
- `public static string ModelHeader.RuntimeLabel(RuntimeKind)` is kept.
- Hooks kept: `data-testid="model-header"`, `page-title`, `model-header-id`, `model-header-state`
  (`data-state`), `model-header-state-elapsed`, `model-header-back` (now "All models" in the switcher, `href="models"`),
  `model-header-node`, `model-header-runtime`, `model-header-budget`, `model-header-job`,
  `model-header-restart-pending`, `model-header-apply`, `model-header-error`, `model-tabs`, `model-tab-{key}`,
  `header-start`, `header-cancel-start`, `header-stop`, `header-stopping`, `header-chat`, `header-chat-disabled`,
  `data-tour="model-actions"`, `data-tour="model-tabs"`.
- Hooks that are new: `model-switch` (the button), `model-switch-menu`, `model-switch-group-{attention|running|stopped|unknown}`,
  `model-switch-{id}`, `model-switch-add`, `model-header-stamp`, `model-header-held`, `model-header-queued`,
  `model-header-unplaced`, `model-header-context`, `model-header-endpoint`, `model-header-error-dismiss`,
  `header-restart`, `header-place`, `header-menu`, `header-menu-menu`, `header-menu-move`, `header-menu-copy`,
  `header-menu-connect`, `header-menu-readout`, `header-menu-delete`, `header-menu-delete-off`, and
  `{id}-why` for the reason of every off button (`header-start-why`, `header-chat-disabled-why`, ...).
- Hooks that are gone with their element: `header-force-start-dialog` and `header-force-start-numbers` (the dialog is
  `ask-start-dialog` of `ModelLifecycle` now).
- The header mounts one `ModelLifecycle`. A page under the header that needs Start, Stop, Restart or Delete of the
  same model should not mount a second one for the same purpose if it can avoid it; if it does, both work (they share
  `ModelStartService`), but each shows only its own `Error`.

### 2.2 ModelLifecycle

```razor
<ModelLifecycle @ref="_lifecycle" Models="_definitions" NodeRows="_nodeRows" ReserveGiB="_reserveGiB"
                Changed="OnLifecycleChangedAsync" Deleted="OnDeleted" />
```

Parameters: `Models` (required; a call for an id that is not in it does nothing), `NodeRows` (optional; when empty
the component reads the model's own node itself for the refusal numbers), `ReserveGiB`, `Changed` (after every
attempt, successful or not), `Deleted` (`EventCallback<string>`, new: after a delete went through, with the id).
`AnswerWait` (property, default 3 s): how long the start dialog waits for the answer before it closes and reports later.

Calls that open a dialog (new). All return when the dialog is open, not when the user decided:

| Call | Dialog (`data-testid`) | What it does |
| --- | --- | --- |
| `Task AskStartAsync(string id)` | `ask-start-dialog` | Title "Start X on NODE?". Fit preview `ask-start-fit` (class `c-fitcheck` with `c-ok`, `c-warn` or `c-bad`). When another model is Starting on the same node: `ask-start-queue` and the confirm button reads "Queue start". Confirm sends the start through the per-node queue. A memory refusal turns the same dialog into "Start X anyway?" with the node's numbers (`ask-start-numbers`), the models that run on the same node and the budget a stop of each frees (`ask-start-room`, each name a link to that model), and a destructive "Start anyway". If the answer takes longer than `AnswerWait` (a queued start), the dialog closes with a toast and the outcome is a later toast; a late memory refusal opens the dialog again in the "does not fit" state. |
| `Task AskStopAsync(string id)` | `ask-stop-dialog` | "Stop X?": 503 until started again, requests in flight now (`ask-stop-inflight`, only when `IRouterStats` is registered), `ask-stop-facts` (Frees: the budget, on its node; Start again: from the last measured start; On demand). For a Starting model the text says the start is cancelled and Cancel reads "Keep starting". |
| `Task AskRestartAsync(string id)` | `ask-restart-dialog` | "Restart X?": the Apply dialog asked plainly (fit preview, time of 503, saved settings that wait are listed). |
| `Task AskApplyAsync(string id)` | `ask-apply-dialog` | "Apply changes to X now?" for a model with "Restart pending" (extra call, so a page needs no Apply dialog of its own). |
| `Task AskDeleteAsync(string id)` | `ask-delete-dialog` | "Delete X?"; on success a toast, `Changed`, then `Deleted`. The caller decides where to go (the header goes to `models`). |

In every ask dialog: `{dialog}-confirm`, `{dialog}-cancel`, `{dialog}-close`; `ask-progress` while the request is on
its way (both buttons are off then); `ask-refusal` (`role="alert"`) for a refusal, with the dialog still open. The
Apply and Restart dialog keeps `apply-changes`, `apply-fit`, `apply-estimate`, `apply-progress`, `apply-error`,
`force-restart-numbers`. The two dialogs are rendered on first use only, so a page that has its own
`apply-dialog` keeps the only one until the user presses a header button.

Outcomes are reported through the `Toasts` service (when registered) and through `Changed`. `Error` holds the last
refusal in plain words after any call, until `ClearError()` or the next attempt.

Calls kept exactly (used by `Pages/Dashboard.razor` and `Pages/Models.razor`): `Task StartAsync(string id)` (acts at
once; a memory refusal opens `force-start-dialog` with `force-start-numbers`), `Task StopAsync(string id)` (acts at
once), `bool IsBusy(string id)`, `bool IsQueued(string id)`, `void CancelStart(string id)`, `string? Error`,
`void ClearError()`.

One difference in the kept calls: `Error` no longer carries the text of a transport exception. A refusal the product
wrote itself (`InvalidOperationException`, `ArgumentException`: "Node X is offline ...", the agent's reason) is kept
word for word behind "Couldn't start X: "; `HttpRequestException`, `IOException`, `TimeoutException` and a cancelled
call read "Couldn't start X: its node did not answer. Check the node under Operate, then try again."; anything else
reads "Couldn't start X: the request failed before its node answered. Try again."

### 2.3 Why a control is off

`ModelControls` (static, `Components/Ui/ModelControls.cs`). Each returns null when the control is on, else the reason
for `ActionButton.DisabledReason`:

```csharp
string? ModelControls.StartOff(ModelControlFacts facts)
string? ModelControls.StopOff(ModelControlFacts facts)
string? ModelControls.RestartOff(ModelControlFacts facts)
string? ModelControls.DeleteOff(ModelControlFacts facts)
string? ModelControls.ChatOff(ModelControlFacts facts)
string? ModelControls.Held(ModelControlFacts facts)          // only the job or holder part
string? ModelControls.StartingBefore(ModelDefinition model, IEnumerable<ModelDefinition> models,
                                     IReadOnlyDictionary<string, ModelStatus>? statuses)   // the name a queued start waits for
```

`ModelControlFacts` (record, all optional): `ModelState? State` (null = not read), `JobKind? Job`,
`OwnershipKind? HeldBy`, `bool Queued`, `string? QueuedBehind`, `bool Busy`, `bool NotPlaced`.

For a Models row: `new ModelControlFacts { State = row.Status?.State, Job = jobKindOrNull, Queued = lifecycle.IsQueued(id),
QueuedBehind = ModelControls.StartingBefore(model, models, statuses), Busy = lifecycle.IsBusy(id) && !lifecycle.IsQueued(id),
NotPlaced = multiNode && model.Placement is null }`.

The reasons: "Needs a state reading", "A benchmark is measuring it", "A tuning run is measuring it", "A move holds
it", "A restore holds it", "A placement change holds it", "A job holds it", "Place it on a node to start it",
"Starts when NAME is Ready", "Queued behind another start on its node", "Its start is sent", "Stopping: wait until
it reads Stopped", "It is already running", "It is stopping already", "It is not running", "It is not running: start
it", "Its last request is not answered yet", "Stop the model first", "Cancel its start first", "Chat opens once the
model is Ready".

`ModelLifecycleWords` (same file): `Task<ModelFitNote?> FitAsync(IServiceProvider, ModelDefinition, CancellationToken)`
(the fit preview: `PlacementFit` on the model's node, else the host's memory probe; null when nothing can be said),
`string Refusal(Exception ex, string name, string action)` (action is "start", "stop" or "restart"),
`string StartTime(TimeSpan? lastStart)`.

### 2.4 ApplyChangesDialog

Kept: `Task OpenAsync(ModelDefinition saved, IReadOnlyList<SettingChange> changes, double ownBudgetGiB)`,
`Task OpenForPendingAsync(ModelDefinition saved)`, `EventCallback<bool> OnFinished`, `static TimeSpan DefaultRestartWait`,
test ids `apply-dialog`, `apply-dialog-confirm`, `apply-dialog-cancel`, `apply-changes`, `apply-estimate`,
`apply-progress`, `apply-error`, `force-restart-numbers`.

New: `Task OpenRestartAsync(ModelDefinition saved)` (the plain restart), `Task<(IReadOnlyList<SettingChange> Changes,
double OwnBudgetGiB)> PendingAsync(ModelDefinition saved)`, parameter `string TestId` (default `apply-dialog`),
test ids `apply-fit`, `apply-none`, `apply-error-open`, `apply-dialog-close`.

Changed: it always draws option C (`dialog.c-ui.c-dlg`), also in Settings and Tune. `apply-changes` is a table
(`thead` Setting, Running, Saved; one `tbody tr` per setting), not a list. The title is "Apply changes to NAME now?".
The memory refusal is a state of the same dialog (`force-restart-numbers` inside `apply-dialog`, confirm reads
"Restart anyway"); `force-restart-dialog` does not exist any more.

## 3. Decisions and differences from the design

Differences from the design, each with its reason:

1. **Restart… is a button in the bar, not an item of the header menu.** The design's part `model-head-8b` draws
   Chat, Restart… and Stop… as three buttons; the task text listed Restart under the menu. I followed the drawing.
2. **No primary button in the header.** The design draws all three plain, and the page under the header keeps its
   own primary action (Save changes, Start tuning, Run benchmark). The old header's Start was primary.
3. **The switcher ends with two rows, "All models" and "Add model", under a group label "Models"**, not with two
   small buttons side by side as in `_src/parts/model-switch.html`. `c.css` styles every link inside `.c-pop.c-sw`
   as a full row, so a button pair there needs a rule in `c.css` (section 5, item 2).
4. **Tabs carry no counts on Benchmark and Tune.** The only source is `BenchmarkStore.ListBenchmarksAsync` and
   `ListTuningAsync`, which read and parse every saved run of the model. That is too much for a header that is on
   five pages. A count method on the store (file count per folder) would make it cheap; the store is not mine.
5. **The runtime chip has no version** ("vLLM", not "vLLM 0.9.2"). The definition has no version field. An image
   tag can carry one (the demo's log names `vllm/vllm-openai:v0.34.0`), but a tag may also be `latest` or a digest,
   so I did not print a version read from it.
6. **Ready shows no "up 3 d · figures 4 s old".** `ModelStatus.Since` does not say what it counts from for a Ready
   model, and the demo's runtime leaves it empty for some states, so an uptime from it could be an invented figure.
   Starting shows its timer, Failed shows "N ago" and the crash note when the state carries them, Stopped says
   whether it starts on demand, Stopping says what it releases.
7. **The Stop dialog does not say "requests in flight are allowed to finish (up to 30 s)".** I found no drain of a
   model's requests on stop in the runtime code (searched `src` for drain and grace). The dialog says how many
   requests are in flight now (`IRouterStats`) and promises nothing about them.
8. **"Frees" in the Stop dialog is the model's budget**, marked "(its budget)". I did not look for a measured
   figure per model.
9. **"Connect a client" opens the Connect page (`access`) without a model chosen.** That page has no `?model=`.
10. **"Move or unplace" and "Place on a node" lead to Settings**, where the Move and Unplace dialogs are today.
    They belong to the overview package; when it has them on the Overview, repoint the two links (section 5).
11. **"Show on the Overview readout" is `./?model=<id>`**, the readout the Models drawer links to today.
12. **Delete's dialog repeats the editor's sentence** (checkpoint folders and image are queued for cleanup, shared
    resources are kept). It gives no size of the checkpoint: no cheap source.
13. **The Apply dialog asks before forcing in the same dialog.** The old second dialog "Restart anyway?" is a state
    of the first one now (numbers of the node, confirm reads "Restart anyway").
14. **A start that waits in the node's queue closes its dialog after 3 s** and reports by toast when the node
    answers. A dialog that stays open for the minutes another model needs to load would block the page.
15. **"What would make room" lists only "Stop X" rows** (the models Ready or Starting on the same node, with their
    budget, each name a link to that model's page where Stop… is). The design also has a row "Wait for X" with
    "Queue the start" and a row "Move … node-c has 21.5 GiB free". The queue is offered in the dialog's first state
    when another model is starting. A move row needs the free memory of every other node; not built.
16. **For up to a second after "Cancel queued start" the Start button reads off with "Its start is sent"**, until the
    start queue has let the request go. Then Start… is on again.
17. **A refusal is announced twice to a screen reader**: the dialog's refusal and the callout under the header both
    carry `role="alert"` and appear together. Left as it is; one of the two could lose the role.
18. **At 400 px the tab row scrolls and the current tab is not scrolled into view** (on Tune the label is cut at the
    right edge until the row is scrolled). It needs a line of script in `shell.js` (section 5).

Decisions that are not differences:

- **Stay with the model (item 15).** The header's Start, Stop, Restart, Apply, Later and Cancel never navigate; the
  outcome is a toast on the page and the header's state. Delete goes to `models`. `Pages/ModelEditor.razor` is not
  changed: the header's actions never run its code. The editor's own Save, Apply and Delete still navigate to `/`
  (seen: after "Later" in the editor's own Apply dialog the browser is on `/`); that is phase 5.
- **The legacy calls of `ModelLifecycle` are kept as they were** (act at once, `force-start-dialog`), so Dashboard
  and Models work unchanged until wave 2 moves them to the Ask calls. The legacy dialog is therefore rendered,
  closed, on every model page too.
- **Refusals.** A sentence the product wrote (`InvalidOperationException`, `ArgumentException`) is shown as it is;
  it names the cause. A transport error is replaced by "its node did not answer"; an unexpected exception by "the
  request failed before its node answered". No exception text of the runtime reaches the page.
- **`.c-mh-*` rules** in `ModelHeader.razor.css` are layout only. One of them works around a name collision in
  `c.css` (section 5, item 1).
- **Held models.** The header reads the ownership record (`IOwnershipStore`) once per refresh. A move, a restore, a
  placement change or a job that holds the model turns Start, Stop, Restart and Delete off with that reason; before,
  the press was refused afterwards with a banner.

## 4. Coverage

"Seen" means I saw it in the browser on the demo (port 8092; calm fleet and `DEMO_STATES=attention`), at 1366 dark
unless a width is named. "Test" names the bUnit test. States the demo cannot produce are by test only, and say so.

Coverage rows (`_src/cov/20-serve.tsv`):

| Row | State | How it was checked |
| --- | --- | --- |
| 3, header's part: Logs has the model header | met | Seen on `/models/fake-coder/logs` and `/models/fake-reasoner/logs`. Start… of fake-embed and Apply… of fake-assistant were pressed through from their Logs pages; the page stayed. |
| 13, header's part: back link to Models | met | Seen: "All models" in the switcher opens `models`. Test `Header_Switcher_ListsEveryModelByState_AndKeepsThePage`. The path "Serve / Models / name" at the right of the second bar is the shell's; seen, not mine. |
| 31, header's part: what the rows need | my part met, the rows are not mine | The Ask calls and `ModelControls` exist for the rows: `ModelLifecycleTests`, `ModelControlsTests`. The Models page still uses the calls that act at once; test `StartAndStop_AtOnce_StillWork_…`, and `ModelsPageTests` and `DashboardGrouping*` pass unchanged. Not seen on Models. |
| 42, header's part: Chat and Readout | met | Seen: Chat in the header of a Ready model; "Show on the Overview readout" in the menu of a Ready model (the link was not followed). Test `Header_RunningModel_Menu_OffersTheReadout_AndSaysWhyDeleteIsOff`. |
| 43 Apply dialog | met | Seen from the header (fake-assistant, fake-embed): title, table Setting / Running / Saved, fit line, time of 503, then "Restart sent" with Later and Restart now off, then the toast on the same page. Seen from Settings: the same dialog in its first state, then Later. Refusals are by test only (the demo refuses nothing): `ApplyChangesDialogTests` (a job, a move, memory, no answer), `ModelTuneLegacyApplyTests` (another model starting, no answer, memory, transport error). |
| 44 "Start X anyway?" | partly | Seen: Start… always opens the fit check ("Fits on demo-dgx: needs 8 GiB, 48 GiB free after the 8 GiB reserve."). By test only: does not fit, with the node's figures, the "Stop X" rows and "Start anyway" in the destructive style (`Header_Start_RefusedForMemory_AsksBeforeForcing_ThenForces`); another start is running, "Queue start" (`AskStart_WhileAnotherModelStartsOnTheNode_…`). Not met: the rows "Wait for X" and "Move" of "What would make room" (section 3, item 15). |
| 92 one header on five pages | partly | Seen on Overview, Settings, Logs, Benchmark, Tune of fake-coder and on pages of fake-vision, fake-reasoner, fake-archive, fake-embed, fake-assistant; 400, 1366, 1920; dark and light. Not met: counts on the Benchmark and Tune tabs (section 3, item 4). |
| 93 back link | met | As row 13. |
| 94 name, id, state with time | met | Seen: name opens the switcher, id in the accent text colour, "Ready", "Failed", "Stopped", "Starting 2:51" counting. Test `Header_Starting_ShowsTheElapsedTimerInPlace`. "Failed" showed no time on the demo (its state carries none); the "N ago" text is in the code, not seen and not tested. |
| 95 key facts | partly | Seen: node (link), runtime, budget, context, endpoint at 1366 and 1920; hidden at 400 by `c.css`. "Not placed" by test only (`Header_ModelOnNoNode_…`). Not met: the runtime's version (section 3, item 5). |
| 96 job chip | met, by test only | `Header_WhileABenchmarkMeasuresTheModel_ShowsTheJobWith503_…` in `ApplyChangesDialogTests.cs`: "Benchmarking · API paused", link to the job's page, "503 until it ends". The demo has no running job on a model. Seen instead: fake-archive, held by a job that needs recovery, reads "A job holds it". The Tuning wording is not tested. |
| 97 Restart pending with Apply | met | Seen: "Restart pending", "1 saved setting waits", Apply… opens the dialog; Later keeps it; Restart now clears it. Test `Header_RestartPending_ShowsHowManySettingsWait_AndApplyOpensTheDialog`. |
| 98 five tabs | met | Seen; test `Header_ShowsServedNameIdStateChipsAndTheCurrentTab`. `keys.py` drives `b` and `t`. |
| 99 error callout under the header | met, by test only | `Header_Stop_Refused_IsAStateOfTheDialog_InPlainWords_AndStaysInTheHeader`: the refusal is in the dialog and in the callout under the header, which stays after the dialog is closed, with Dismiss. The demo refused no start and no stop. |
| 100 Start, Cancel queued start, Stop, Stopping | met | Seen: Start… opens the fit check, Stop… asks first, both through to their outcome; "A job holds it" beside Start… on fake-archive. By test only: queued behind a named model and its cancel (`Header_QueuedStart_…`), stopping (`Header_Stopping_…`), a move (`Header_ModelAMoveHolds_…`, `Header_RunningModelAMoveHolds_…`), not placed (`Header_ModelOnNoNode_…`), every reason (`ModelControlsTests`). |
| 101 Chat | met | Seen: link when Ready; off with "Chat opens once the model is Ready" beside it. Test `Header_StoppedModel_OffersStart_AndChatSaysWhyItIsOff`. |
| 102 Apply and start dialogs, their states | met | Asked, Sent, Fits: seen. Refused by a job, refused for memory, no answer, does not fit, another start is running: by test only (rows 43 and 44). |
| 103 refusal texts | met, by test only | `ModelControlsTests` (`Refusal`), `ApplyChangesDialogTests`, `ModelTuneLegacyApplyTests`, `ModelLifecycleTests`. No exception text of a transport error is shown: `Restart_WhenTheNodeDoesNotAnswer_SaysSoInPlainWords_NeverTheExceptionText`, `StartAndStop_AtOnce_…`. |
| 107 shared ModelLifecycle | met | The header has no start or stop code of its own; it calls the component (`ModelHeader.razor`). Dashboard and Models keep working: their tests pass unchanged. |

changes.md section 2:

| Item | State | How it was checked |
| --- | --- | --- |
| 9 Stop, Restart, Apply, Delete ask first; Start shows its fit check | met in the header | Seen: each dialog opened and was confirmed to its outcome on the demo. The Stop dialog names the requests in flight, what it frees (the budget) and how long a start took last time. |
| 10 plain Restart | met in the header | Seen: "Restart fake-embed?" with the fit line and the 503 time; watched Ready, Stopped, Starting, Ready with the toast. The row menu is the models package's. |
| 11 Delete in the header menu | met | Seen: "Delete: stop the model first" (off, Ready), "Delete: a job holds it" (off), Delete… on a stopped model, confirmed, landed on `models`, the model was gone from the list. Tests `Header_Delete_FromTheMenu_…`, `AskDelete_…`. |
| 12 every reason is text beside the control | met in the header and the dialogs | Seen; `check.py` reports no disabled control without a visible reason on the model's pages. |
| 15 stay with the model | met for the header's actions | Seen: after Start, Stop, Restart, Apply, Later, Cancel the address did not change; Delete went to `models`. The editor's own Save and Apply still go to `/` (phase 5). |
| 16 Apply dialog after Restart now (D-17) | met | Seen: "Restart sent…", Later and Restart now off. Close and Esc are turned off by `ConfirmDialog` while the request runs; I did not press them. Test `RestartNow_ShowsWhatWasSent_AndTurnsLaterAndRestartNowOff_UntilTheNodeAnswers`. Move and Unplace are not mine. |
| 26 a queued start says what it waits for and can be cancelled | met, by test only | `Header_QueuedStart_SaysWhatItWaitsFor_AndIsCancelledOnThePage`, `AskStart_WhileAnotherModelStartsOnTheNode_…`. On the demo fake-reasoner is on another node than the models I started, so nothing queued. |
| 27 the node is named by its id | met in the header | Seen: `demo-dgx`, `demo-pc`, `demo-lab`, `demo-old` in the facts, the switcher, the dialogs and the toasts. |

Findings:

| Finding | State | How it was checked |
| --- | --- | --- |
| MO-20 model id contrast | met | The id uses `--ss-accent-text` (`.c-obar .c-id` in `c.css`). `contrast.py`: 0 text nodes under the floor, both themes, on the model's pages of both fleets (figures in section 1). |
| MO-21, D-17, Apply part | met | Row 43 and item 16. "Restart now" has the confirm style of an action that interrupts serving: seen. |
| XC-02, header's part | met | Every address comes from `ObjectLinks`; `ObjectLinksUsageTests` passes. The switcher opens the same tab of the other model (seen: Benchmark to Benchmark). |
| XC-03, header's part | met | Item 9. |
| XC-04, header's part | met | Outcome as a toast on the page and in the header's state: seen. A refusal in the dialog and under the header: by test only. |
| XC-06, header's part | met | Item 12. |

missed.md section 2: item 2 (crash count): the header prints `UiFormat.CrashNote` beside "Failed" when the state has a
crash record; not seen (the demo's failed model has none) and not tested. Item 7 (Stop is off during a job): met,
`ModelControls.StopOff`, test in `ModelControlsTests` and the benchmark test of row 96.

Page bodies under the header (contract 1): Settings, Benchmark and Tune of fake-coder were recorded before (branch
point) and after, calm fleet, 1366 dark, every element of the body with its class, box and computed style. Same
elements (475, 40, 157), same classes, same styles, same sizes; every element moved up by 78 px because the header is
78 px lower than the old one. One difference on Tune that is not layout: the figure "Takes" read "about 45 min" in
one recording and "about 1 h 24 min" in the other (it is computed from the last measured start).

Not checked: the header inside a `CPage` in the browser (no page of a model is in a `CPage` yet; by test only,
`Header_OnAPageThatIsNotRebuilt_…`); a screen reader; a browser other than Chromium; the Tuning wording of the job
chip; the crash note and "N ago" on a failed model; a late memory refusal of a queued start opening the dialog again.

## 5. What the lead must do when integrating

1. **`c.css`: the class `.c-sw` has two meanings.** It is the legend swatch (`width: 10px; height: 10px;
   margin-right: 5px; background: currentColor`) and, as `.c-pop.c-sw`, the model switcher's list. The swatch rule
   made the list 10 px high. `ModelHeader.razor.css` overrides it for the list (`height: auto; margin-right: 0;
   overflow: auto`). Better in `c.css`: scope the swatch rule (for example `.c-legend .c-sw`) or rename one of the
   two. After that the override in my file can go, except `overflow: auto` (see 2).
2. **`c.css`: the switcher's list.** Two things a shared rule should hold instead of my file: the list scrolls
   inside when the fleet is long (`.c-menu > .c-pop[popover]` sets `overflow: visible`), and it opens under the left
   edge of the name (`position-area: bottom span-right`; a row menu uses `span-left`). The design's foot with two
   small buttons (`.c-foot` in `_src/parts/model-switch.html`) has no rule in `c.css` that keeps the links from
   being drawn as rows; I drew "All models" and "Add model" as two rows. If the buttons are wanted, add the rule
   and change the two links in `ModelHeader.razor`.
3. **Wave 2, Models page.** Move the rows to `AskStartAsync`, `AskStopAsync`, `AskRestartAsync`, `AskDeleteAsync`
   and the reasons to `ModelControls` (section 2.3). When no caller of the legacy `StartAsync(id)` with its
   `force-start-dialog` is left (Dashboard uses it too), the legacy dialog and its code in `ModelLifecycle.razor`
   can be deleted. The delete toast "X deleted. The cleanup of its files is queued." is sent before the header
   navigates to `models`. Today's Models page has no `ToastHost`, so the toast is not seen there. Whether it shows
   once Models is a `CPage` (the `Toasts` service lives as long as the circuit) is not checked.
4. **Wave 2, Overview.** When Move and Unplace are on the Overview, repoint `header-menu-move` and `header-place`
   in `ModelHeader.razor` (both go to Settings today). The header already shows "Moving to X · still serving on Y"
   from the ownership record; the progress and Cancel of a move are the overview package's.
5. **Wave 2, Overview and Logs in `CPage`.** Put `<ModelHeader>` as a direct child of `CPage`. It then renders no
   toast host and no bottom margin of its own. No change in the header.
6. **`tools/ui-check/routes.json`** lists the model's Settings, Benchmark and Tune under "others". Their header is
   option C now and their body is not; I did not move them. `check.py --only` on them reported 0 problems.
7. **Hooks that changed** (anything outside this package that reads them): `header-force-start-dialog` and
   `force-restart-dialog` are gone; `apply-changes` is a table; `.model-header`, `.model-tabs`, `.model-chip` are
   gone. I found no reader outside the tests I updated (`grep` over `src`, `tests`, `tools`).
8. **Tab counts** need a cheap count on `BenchmarkStore` (section 3, item 4). **Runtime version** needs a source
   (item 5).
9. **`shell.js`: scroll the current tab into view** in a `.c-tabs` row that scrolls (400 px, the model's Tune and
   Benchmark tabs). Not done here: the file is the lead's.
10. **Fixtures.** `tests/MirbadLLM.UnitTests/Web/Fixtures/editor-vllm-*.html` were recorded again. A package that
   changes the editor or anything the editor renders must record them again after merging mine.
