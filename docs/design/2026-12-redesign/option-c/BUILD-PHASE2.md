# Option C build, phase 2: Serve (Models, a model, the failed model, Logs, Install from recipe, Playground)

Branch `redesign/c-phase2`, cut from `redesign/option-c` at 169249e, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` and `BUILD-PHASE1.md` first; this phase follows their style decision, uses their parts and sits
inside phase 1's frame.

Status: in work. Section 1 says where each package stands. A session that continues this phase reads section 1,
then the notes of the packages that are not merged, and goes on from there.

## 1. Where it stands

The work is split into packages. Each has its own branch `redesign/c-phase2-<name>` and worktree
`work/c-p2-<name>`, writes its notes to `phase2/<name>.md`, and is merged into `redesign/c-phase2` by the session
that leads the phase. The rules every package worker follows are in `work/briefs/phase2-package-common.md`, outside
the repository, next to the phase briefs. A merged package's branch and worktree are removed.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | 8090 | done | this file, `tools/ui-check/routes.json`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*`, `deploy/demo/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), the two owner decisions on phase 1, `phase2/coverage.md` | this file |
| header | 1 | 8092 | merged (64cc554) | `Ui/ModelHeader.razor` and `.css`, `Ui/ModelLifecycle.razor`, `Ui/ApplyChangesDialog.razor`, the model switcher, the header menu, the Start, Stop, Restart and Delete dialogs, their tests | `phase2/header.md` |
| chat | 1 | 8093 | merged (5af8d9d) | `Pages/Chat.razor` and `.css`, `ChatContentSplitter.cs`, the service that keeps the conversation, `ChatTests.cs` | `phase2/chat.md` |
| install | 1 | 8094 | in work | `Pages/InstallModel.razor`, `ModelEditor/RecipeTargetReport.razor`, their tests | `phase2/install.md` |
| models | 2 | 8092 | in work | `Pages/Models.razor` and `.css`, `Ui/StableNamesCard.razor` and `.css`, `Ui/NodeFilter`, `Ui/TagFilter`, `Ui/TagList`, `Ui/NodeGroupView.cs`, the "status not read" reading of `LiveDataService`, their tests | `phase2/models.md` |
| overview | 2 | 8093 | in work | `Pages/ModelOverview.razor` and `.css` (the model's Overview and its failed form), `Ui/ModelCapabilityPanel.razor`, what the Overview needs of `ModelEditor/MoveModelDialog.razor` and `UnplaceModelDialog.razor`, their tests | `phase2/overview.md` |
| logs | 2 | 8094 | in work (from 13 Dec, after install is finished by the same worker) | `Pages/Logs.razor` and `.css`, its tests | `phase2/logs.md` |

A wave 2 package starts when the header is merged, because Models, the Overview and Logs all sit on the header
and its dialogs; at most three workers run at a time.

History: the first lead session wrote the spine and merged header and chat; it was stopped by an account limit on
13 Dec 2026 with install nearly done and models and overview just begun (each left a WIP commit). The second lead
session kept the plan and the split, and ran three workers: models, overview, and one that finishes install and then
builds logs. What the header offers them is in `phase2/header.md`, section 2.

## 2. Routes

No route is added or moved; the menu map of BUILD-PHASE1 section 2 holds. The routes this phase rebuilds are in
`tools/ui-check/routes.json` under `rebuilt` from the start of the phase: `/models`, `/models/install`,
`/models/fake-coder/overview`, `/models/fake-coder/logs`, `/chat`, and `/models/fake-vision/overview` and
`/models/fake-vision/logs`. `fake-vision` exists only in the `attention` demo state, where it is the failed model;
in the calm fleet those two addresses show the "No model called" state, which is checked the same way.
`/models/new`, `/models/{id}/settings`, `/benchmark` and `/tune` stay under `others`: the model editor is phase 5,
Benchmark and Tune are phase 3. They carry the new header.

## 3. Contracts between the packages

A package may rely on these and must keep its side of them. BUILD-PHASE1 section 3 still holds (scope, rebuilt
pages, hooks, banners, styles).

1. **The header is one component on five pages.** `<ModelHeader ModelId=… Current=… StatusChanged=… />` keeps its
   three parameters and the keys `overview`, `settings`, `logs`, `benchmark`, `tune`. On a rebuilt page it sits
   inside `<CPage>`; on Settings, Benchmark and Tune, which are not rebuilt, it draws itself in option C through
   `<CScope>` and leaves the page body under it as it was. It keeps `data-testid="page-title"` on the model's name,
   `data-tour="model-actions"` and `data-tour="model-tabs"`, and the `data-testid`s that still have an element.
2. **One set of lifecycle dialogs.** `Ui/ModelLifecycle.razor` owns the dialogs that Models and the header share:
   the fit check before a start, the Stop confirmation, Restart and Delete. A page mounts one `<ModelLifecycle>`
   and calls `AskStartAsync(id)`, `AskStopAsync(id)`, `AskRestartAsync(id)` and `AskDeleteAsync(id)`; each opens
   its dialog, and a refusal is a state of that dialog. `StartAsync(id)`, `StopAsync(id)`, `IsBusy`, `IsQueued`,
   `CancelStart`, `Error` and `ClearError` stay for the Overview of phase 1 (`Pages/Dashboard.razor`), which has
   its own start dialog. The header package writes in `phase2/header.md` what each call needs and reports.
3. **Apply.** `ApplyChangesDialog` keeps `OpenAsync`, `OpenForPendingAsync` and `OnFinished`. Model settings and
   Tune (not rebuilt) open it too, so it writes `c-ui` on its own root.
4. **Why a control is off.** One place decides why Start, Stop, Restart, Delete and Chat are off for a model (a
   job measures it, a move holds it, it is queued behind another start, it is stopping, it is not placed, its
   state was not read). The header package puts that in one helper both the header and the Models rows call, and
   names it in its notes.
5. **Links.** `ObjectLinks` for every address of a model, node, job or run. The Playground is opened with
   `chat?model=<served name>`; the chat package keeps that parameter.
6. **Shared files.** `wwwroot/c.css`, `wwwroot/js/shell.js`, `tools/ui-check/*`, `deploy/demo/*`, `Layout/*` and the
   shared parts of `Components/Ui/` belong to the lead. A package that must change one keeps the change small and
   lists it in its notes. A layout rule of one component goes into that component's `.razor.css`.
7. **Screenshots.** Each package commits `phase2/<package>-<screen>-1366.png` (1366 px, dark) of each of its
   screens; the lead puts them in the pull request next to `_work/shots-c/<screen>-1366.png`.

## 4. Decisions

None yet beyond the contracts above. Each package's decisions are in its notes; the lead copies the ones a
reviewer will notice here when the package is merged.

## 5. Checks of the whole phase

To run on the merged tree, as BUILD-PHASE1 section 5: `dotnet build` and the whole of `dotnet test`; `check.py`,
`contrast.py` and `keys.py` on the rebuilt routes at 400, 1366 and 1920 px, dark and light, calm and `attention`;
`shellwidth.py --routes all`; `oldpages.py` or a look at Settings, Benchmark and Tune with the new header; CI on the
pull request. Results are written here when they are run.

## 6. Coverage and findings

`phase2/coverage.md`, written by the lead from the package notes when the packages are merged: 129 rows of
`_src/cov/20-serve.tsv`, 30 of `_src/findings/20-serve.tsv`, 13 of `_src/findings/00-cross.tsv`.

## 7. Where the build differs from the design

Filled in at integration from section 3 of each package's notes.

## 8. What is left

Everything in section 1 that is not "merged". Also in this phase, done by the lead: (a) a job that needs recovery
counts on Evaluate's number in the top bar; (b) What's new lists its lines newest first across groups.
