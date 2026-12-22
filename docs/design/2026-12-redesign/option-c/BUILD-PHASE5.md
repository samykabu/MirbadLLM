# Option C build, phase 5: the model editor (Model settings and Add model), plus the owner's answers on phase 4

Branch `redesign/c-phase5`, cut from `redesign/option-c` at d0a4c74, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE4.md` first; this phase follows their style decision, uses their parts, sits inside
phase 1's frame and keeps phase 2's model header on Settings.

Status: waves 1, 2 and 3 merged (8fc4775). The finish package (the lead's own: the open items of coverage.md, tests for the unchecked rows, fields.md and coverage.md final, the phase checks) is merged (97d08e0); the phase checks ran on that tree (section 5). The lead was restarted on 15 Dec after a stop for low memory, paused by the owner, and moved between accounts on 22 Dec: at most two workers and two package previews at once.

## 1. Plan and where it stands

Scope: `changes.md` section 3, every row of `_src/cov/25-model-editor.tsv` (269) and `_src/findings/25-model-editor.tsv`
(11), the rows of `_src/findings/00-cross.tsv` that name these screens (XC-02, XC-04, XC-05, XC-08), `missed.md`
section 3, `_work/progress/25-model-editor.md`, every row of `_work/fields25.tsv` (197) and `_work/fields25-new.tsv`
(48), and the owner's answers on phase 4 (`work/briefs/build-phase5.md`):

1. Publishing keeps "Published since …" for an unpaired installation, Check and Withdraw off: kept as built.
2. Back and Forward are covered by the unsaved-changes question on Scenarios and on the model editor: one history
   hook in `shell.js` that both use, with tests.
3. One date format everywhere: the short one ("9 Dec 21:40", the year only when not this year), through one shared
   formatter; Saved runs, Benchmark and Tune move to it; the full time stays in a tooltip where a page shows it today.
   Closes XC-09 for phases 1 to 5.
4. XC-08, XC-11 and XC-12 stay "not this phase" where a phase's screens are not named.

The rule that matters most: **no field is lost**. `phase5/fields.md` has one line per row of both field files and
per field the editor has today that neither file names: where it lives in the rebuilt editor and how it was checked.
Saving must write exactly what the old editor wrote: the parity package records, on the old editor, the model
definition each runtime saves for a full set of inputs, and the same tests must pass on the rebuilt editor.

The work is split into packages, as in phases 1 to 4. Each has its own branch `redesign/c-phase5-<name>` and worktree
`work/c-p5-<name>`, writes its notes to `phase5/<name>.md` and is merged into `redesign/c-phase5` by the lead. The
rules every package worker follows are `work/briefs/phase5-package-common.md` (outside the repository, next to the
phase briefs). Workers run on Opus, at most three at a time, in the foreground.

Three waves. The editor is one page (`Pages/ModelEditor.razor`, about 4,200 lines) for both screens, so the two
screens are rebuilt one after the other, not side by side. Wave 1 builds what the rebuild stands on: the parity
tests and the field list on the old editor, a demo model per runtime, and the owner's two answers (the history hook
the editor will use, and the date format). Wave 2 rebuilds Model settings and, beside it, the editor's own parts
(`Components/ModelEditor/*`). Wave 3 rebuilds Add model on what wave 2 left.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | — | done | this file, `tools/ui-check/*`, `wwwroot/c.css`, `Layout/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), `phase5/coverage.md`, `phase5/fields.md` (final form) | this file |
| parity | 1 | 8092 | merged (f40b8cb) | `tests/MirbadLLM.UnitTests/Web/ModelEditorSaveParityTests.cs` and its fixtures, the first form of `phase5/fields.md`, `data-testid`s added to fields of `Pages/ModelEditor.razor` and `Components/ModelEditor/*` that have none (attributes only, nothing else in those files) | `phase5/parity.md` |
| demo | 1 | 8093 | merged (2fd0ef3) | `deploy/demo/*`, `deploy/Dockerfile` (demo stage only, if needed), `tools/ui-check/preview.sh` and `.ps1`, `tools/ui-check/README.md` (its demo part), `tests/.../Deploy/DeployArtifactsTests*.cs` (demo tests), the agent's fake runtime only if a runtime cannot be shown without it | `phase5/demo.md` |
| answers | 1 | 8094 | merged (8401d71) | `wwwroot/js/shell.js` (the history hook), a new shared part `Ui/LeaveGuard.razor` (or the name its notes give), `Pages/Scenarios.razor` and `.js` (its use of the hook), `Ui/UiFormat.cs` (the one date format), the date lines of `Pages/SavedRuns.razor`, `Pages/ModelBenchmark.razor`, `Pages/ModelTune.razor` and of any other page of phases 1 to 4 that prints a date in another format, their tests | `phase5/answers.md` |
| settings | 2 | 8092 | merged through integrate (e7851dc) | `Pages/ModelEditor.razor` (the edit form: everything `!IsNew` draws, the save bar, the tabs, the failed callout, the Delete card, the loading state) and `.razor.css`, new partial files `Pages/ModelEditor.*.cs` and new field components under `Components/ModelEditor/` it creates, their tests | `phase5/settings.md` |
| parts | 2 | 8093 | merged (afe23ee) | the existing `Components/ModelEditor/*` (`GpuPicker`, `LlamaCppSection`, `MlxSection`, `FieldHelp`, `GgufPicker`, `PlacementSection`, `RuntimePicker`, `UnplaceModelDialog`; `MoveModelDialog` and `RecipeTargetReport` only as Settings needs them, phase 2 gave them option C on the Overview), `ModelFieldHelp.cs`, `SettingChanges.cs` (one name per setting, changes.md B 20), their tests | `phase5/parts.md` |
| fixes | 2 | 8094 | merged (cb08442) | what the wave 1 checks found on pages of phases 1 to 4 with `DEMO_STATES=runtimes`: the Overview's models table at 1366, the Evaluate Summary's "not measured yet" note, the Served tile's date (XC-09); `Ui/StatTile.razor` (a tooltip on the detail line), `Pages/EvaluateSummary.razor`, `Pages/Dashboard.razor` and `Widgets/*` as needed; the lead's checks of the wave 1 tree | `phase5/fixes.md` |
| integrate | 2b | 8092 | merged (e7851dc) | merges `redesign/c-phase5-settings` and wires Model settings to the parts package's option C cards (`LlamaCppSection`, `MlxSection` `Part`, `GpuPicker`, `PlacementSection`, `FieldHelp`); owns `Pages/ModelEditor.razor` (edit form), `Pages/ModelEditor.*.cs`, `LlamaCppSection`, `MlxSection`, `GpuPicker`, `FieldHelp`, `ModelFieldHelp.cs`, `SettingChanges.cs` for this; the Settings heights; their tests | `phase5/integrate.md` |
| demo2 | 2b | 8093 | merged (ccc630e) | `deploy/demo/*`: `DEMO_STATES=attention,runtimes` must start (the `attention` node join is refused with "Too many enroll attempts" after `runtimes` joined its nodes) | `phase5/demo.md` (a section added) |
| new | 3 | 8092 | merged (341c97a) | `Pages/ModelEditor.razor` (the Add model wizard: everything `IsNew` draws), `Pages/ModelEditor.*.cs` partials it creates, the links that open Add model from a node (MO-16: the Nodes menu and the result of approving a node, one link each), their tests | `phase5/new.md` |
| coverage | 3 | — | merged (8fc4775) | `phase5/coverage.md` (first form, from the package notes; the lead finishes it) | this file |
| finish | 4 | — | merged (97d08e0) | `phase5/coverage.md` and `phase5/fields.md` (final form), tests for rows that had none, the small product fixes they found (XC-05 registry write, one row per setting, the task-conflict line for every runtime, Add model link after approving in the Add node dialog), the phase checks | `phase5/coverage.md` For the lead |

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address,
with a test), `Program.cs` (a service registration), `tools/ui-check/routes.json` (the lead moves routes).

Integration after wave 1 (lead): merged without conflict. The parity package added 19 `data-testid`s to the old editor
and 24 tests (Settings with every field changed and with no change, per runtime; Add model per runtime and from a
download, a GGUF repo and a recipe) against 17 fixtures recorded on the old editor; drivers `SettingsDriver` and
`WizardDriver` are the only place a test reaches a field (`phase5/parity.md`). The demo package added the state
`runtimes` (a third node `demo-mac` for MLX, native llama.cpp on `demo-pc`, NIM on `demo-dgx`, seven stopped models
`fake-vllm`, `fake-llamacpp`, `fake-mlx`, `fake-sglang`, `fake-nim`, `fake-tensorfold`, `fake-basalt`); its checks
found two pages of earlier phases that do not hold 15 models (the fixes package). The answers package added
`Ui/LeaveGuard.razor` and the history hook in `shell.js` (Navigation API), moved Scenarios to it, added
`tools/ui-check/leave.py`, and moved every date of phases 1 to 4 to `UiFormat.ShortDate`, except the Overview's Served
tile (fixes package).

Integration of wave 2 (lead): integrate merged without conflict and carries settings; it placed the parts' cards on
Settings and kept every tab within 1.25x at 1366x768 (llama.cpp "Where and what" 1.24x the highest; heights per runtime
and tab in `phase5/integrate.md`). demo2 raises the enroll limit inside the demo only (one attempt per node when more
than five join), so `attention,runtimes` and `attention,jobs,library,runtimes` start. Package branches and worktrees of
waves 1 and 2 are removed. `routes.json`: the Settings of fake-coder, fake-vision and the seven runtime models are
rebuilt; the phase checks run with `DEMO_STATES=attention,jobs,library,runtimes`.

## 2. Routes

Today's routes stay. Rebuilt in this phase and moved to `rebuilt` in `tools/ui-check/routes.json` by the lead when the
package is merged: `/models/fake-coder/settings`, the settings of the demo's model of each runtime, the failed model's
settings in `attention`, `/models/new`.

## 3. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE4 section 3 still hold (scope, rebuilt pages, hooks, the model header, the lifecycle and
Apply dialogs, `ObjectLinks`, job and run addresses, demo states).

1. **Field `data-testid`s (parity).** Every field of the editor has a `data-testid` (`field-<name>`, or the one it
   has today). Settings, parts and new keep every one on the element that takes the value now. The parity tests drive
   the fields only through them.
2. **Save parity (parity).** `ModelEditorSaveParityTests`: per runtime (vLLM, llama.cpp, MLX, SGLang, NIM,
   TensorFold, Basalt) an existing model is opened in Settings, every field of that runtime is given a new value,
   Save is pressed, and the saved `ModelDefinition` is compared field by field with a fixture recorded on the old
   editor; Add model the same for each runtime the wizard can create. How a test reaches a field (open a tab, a step,
   a switch) sits in one helper per screen, so wave 2 and 3 change the helper, never a fixture.
3. **Leaving with unsaved changes (answers).** One part both Scenarios and the editor mount: it asks the page's own
   question for a link, a reload and Back or Forward (the history hook in `shell.js`). Its parameters and how a page
   uses it: `phase5/answers.md` section 2.
4. **Dates (answers).** One formatter for a date in a page (`UiFormat.ShortDate`, the full time in a tooltip where a
   page shows it today). The editor uses it for any date it prints.
5. **Demo models (demo).** `DEMO_STATES=runtimes`, alone or with the other states, adds a stopped model of each
   runtime with a full set of settings, on a node that offers that runtime. Ids and addresses: `phase5/demo.md`.
6. **The editor's parts (parts).** The components under `Components/ModelEditor/` keep their parameters; a package may
   add parameters. Inside `CPage` they draw option C (switches for on/off, the help button on every field, a per-GPU
   budget as an input on the GPU row, the runtime list that names the nodes that run each runtime); anywhere else as
   today. `SettingChanges` names each setting as the form does (one name per setting).
7. **Save, Apply, Restart, Delete, Move and Unplace** keep the product's calls and confirmations and never act on load.

## 4. Decisions

From the package notes (each note's section 3 has the detail and the reason):

1. **The history hook uses the Navigation API** (answers 3.1). Blazor's enhanced navigation pushes history entries with
   no index and registers its `popstate` listener first, so a hook on `popstate` never fires in time; the `navigate`
   event comes first. Back and Forward on Scenarios and Settings ask the page's own question. Not covered: a browser
   without the Navigation API (Back then leaves without a question, as before) and a Back into a page loaded in full
   (the browser's own question). A shortcut ("g m" …) loads the page in full while a guard is dirty, so the browser asks.
   Add model has no guard: the brief names Scenarios and the editor's Settings, and the wizard did not have one.
2. **One date format** (answers 3.3): `UiFormat.ShortDate` ("9 Dec 21:40", the year only when not this year), the full
   time in a `title` where a page showed it. Times of today alone, durations and clocks stay as they are. The
   Overview's Served tile keeps "since 3 Nov" (fixes: the short date clips at 1366 in the tile; the full date is now in
   the tile's tooltip).
3. **Demo**: state `runtimes` adds a stopped model of each of the seven runtimes and a third node `demo-mac` for MLX.
   MLX and native llama.cpp need one Development-only setting of the agent's fake runtime
   (`DevFakeRuntime:ProcessRuntimes`); NIM is offered by configuration only (demo 3). demo2 lets `attention` join its
   nodes after `runtimes` (enroll limit raised inside the demo only).
4. **Save parity is proven by fixtures recorded on the old editor** (parity): 17 fixtures (Settings with every field
   changed and with none, per runtime; Add model per runtime, from a download, a GGUF repo and a recipe). The drivers
   `SettingsDriver` and `WizardDriver` were changed in waves 2 and 3; the fixtures were not (unchanged since f40b8cb).
5. **Switches are check boxes with `role="switch"`** (parts), so forms, keys and the parity drivers keep working. Node
   and runtime choices are buttons with `aria-pressed`. D-26 (only the runtimes the node reports) applies in option C
   only; the classic picker is unchanged.
6. **Settings layout** (integrate): three tabs, Where and what / How it runs / Server and lifecycle. The shared memory
   settings of llama.cpp and MLX sit in Memory and context as the design draws; the rest in the runtime's tuning card.
   Delete uses the page's own dialog and the same product calls, so a refusal is printed in the Delete card (D-10).
7. **Add model** (new): one sticky step bar instead of Back / Next in each step card (Memory and Tuning are several
   cards); Add model is the only submit button and is drawn on Review alone; Tuning is a step for every runtime; NIM has
   no Checkpoint step.
8. **Finish**: four small product fixes found while closing coverage rows, each with a test: a registry write that
   fails for a reason no field holds is said in plain words on Settings and Add model (XC-05, it escaped the handler);
   one row per setting in the save bar and the Apply dialog for an MLX model path and a compilation-config edit
   (cov 269); the task-conflict line shows for every runtime again, under Tags (cov 28; it had been put inside the
   Reasoning effort field, which three runtimes do not have); approving a node in the Add node dialog links to Add model
   on it, as a row approve does (MO-16).

## 5. Checks of the whole phase

Run by the lead on the merged tree 97d08e0 (later commits add notes and screenshots only), with the demo image built
from it on ports 8092 and 8093, loopback only. Logs: `work/briefs/p5-checks/final/` (outside the repository).

| Check | Result |
|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests`, the whole project | see the run below (6,784 tests; 6,640 at the start of the phase) |
| `check.py --no-others`, all 52 rebuilt routes (phases 1 to 5), 400, 1366 and 1920 px, dark and light | 0 problems in `attention,runtimes` and in `attention,jobs,library,runtimes` |
| `contrast.py --no-others`, same routes | 0 under the floor (12,146 and 16,230 text nodes) |
| `keys.py` | 186 of 186 in both states |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` (`attention,jobs,library,runtimes`) | the top bar fits at every width |
| `leave.py` on `/models/fake-llamacpp/settings` and on `/models/fake-vllm/settings` with Back, Forward and a link | 0 problems |
| `leave.py` on Scenarios (the final preview, `attention,jobs,library`) | 0 problems |

Full test runs: on the finish package's tree before the lead's last two fixes, 6,783 tests, 0 failed, 13 skipped. On
the merged tree while two demo containers and the browser checks ran: 6,784, 1 failed
(`ProcessRuntimeDriverTests.LogFiles_OfARunningProcess_AreRotatedByCopyAndTruncate_…`, an agent test this phase did
not touch; its class then passed 5 of 5 runs alone). Rerun on a quiet machine: 6,784, 6,771 passed, 13 skipped,
0 failed.

CI (pull request #86): Linux passed each time. The Windows job failed three times, while Linux passed, on tests that a
live test cluster drives. (1) `ModelEditorLlamaCppTests.VllmModel_OnALlamaCppNode_RendersAndSavesExactlyAsBefore`, twice:
ticking a GPU found the handler id 62, which a render had retired, and bUnit's DOM snapshot kept that id for more than
5 s. The retries of the shared `BunitDispatch` helper all saw it. (2) `PlacementEditorTests.MoveDialog_MovesToTheTickedGpu_…`,
once: it clicked Move before the page had read that the move ended. Neither failed locally. Fixed in the tests only:
`BunitDispatch` retries for up to 5 s with a short pause, and every tenth try re-renders the root with its current
parameters, which rebuilds the snapshot (the editor loads only in `OnInitializedAsync`). The Move test waits for the
button. Commits 4e99eca, 3125f6f, 8461c32. CI green at 8461c32 (Linux, Windows, Deploy artifacts lint). Full suite
locally on 8461c32: 6,784, 6,771 passed, 13 skipped, 0 failed. Why the DOM snapshot stays stale on that runner was not
found.

Page height at 1366 x 768 with the `attention` banner (check.py): Settings 1.06x (fake-coder) to 1.18x (failed
fake-vision), llama.cpp 1.31x, Add model 1.27x; without the banner llama.cpp is 1.24x and Add model 1.08x (integrate 3,
new 3). At 1920 x 1080 every route of this phase is 1.00x. Pages of earlier phases are taller with the 15 models and
five nodes of `runtimes` (Overview 2.37x, Evaluate 1.70x, Run a suite 1.61x): their layout, unchanged here.

Not checked by the lead: a portal recipe read that succeeds, a Vulkan node, a missing GPU and a CPU-only node in the
browser (tests only), the screens on a real fleet, `oldpages.py` (the 8090 preview it compares against was already a
phase 5 tree).

## 6. Coverage and findings

The list is `phase5/coverage.md`; the field list is `phase5/fields.md`.

## 7. Where the build differs from the design

- **Height.** Every Settings tab of every runtime is within 1.25x at 1366x768 (llama.cpp Where and what 1.24x the
  highest); Add model's steps up to 1.24x. With the `attention` banner Add model's first step is 1.27x and
  llama.cpp Settings 1.31x: the frame's banner adds 54 px (integrate 3, new 3).
- **Tuning is a step of Add model for every runtime** (design: vLLM only), so the runtimes' environment, image and
  server fields have a place; NIM has no Checkpoint step.
- **Back / Next sit in one sticky step bar**, not in each step card's footer.
- **Switches are check boxes** drawn as switches (`role="switch"`), not buttons.
- **The Download source's Access token** keeps the saved-token picker without option C style (`TokenPicker`).
- **Defaults are not written into hints** (missed 4): the old editor did not either; limits are stated on their field.
- **The recipe image check** still reads the llama.cpp image for every recipe that is not vLLM (missed 3), as today;
  for the owner.
- **The fit line repeats the node** ("Fits on demo-pc now. Fits on demo-pc: needs …"): `FitCheck` prints its verdict
  and the service's message, which is shown elsewhere too (integrate 3).
- Where the design draws a figure the product does not compute, it is left out; the package notes list each one.

## 8. What is left

- For the owner: `RecipeFits` reads the llama.cpp image for every recipe that is not vLLM (missed 3); defaults written
  into each field's hint (missed 4, new text); B 22 in part (a new model starts from the pinned defaults until a
  checkpoint is read); Add model and llama.cpp Settings over 1.25x only when the `attention` banner shows.
- `TokenPicker` (the Download source's Access token) has no option C style.
- The fit line repeats the node (`FitCheck`).
- Cross findings XC-02, XC-04, XC-05, XC-08 are met on this phase's screens and counted partly; the other phases'
  screens are theirs.
