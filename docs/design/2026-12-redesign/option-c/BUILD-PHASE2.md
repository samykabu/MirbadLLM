# Option C build, phase 2: Serve (Models, a model, the failed model, Logs, Install from recipe, Playground)

Branch `redesign/c-phase2`, cut from `redesign/option-c` at 169249e, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` and `BUILD-PHASE1.md` first; this phase follows their style decision, uses their parts and sits
inside phase 1's frame.

Status: built and merged into `redesign/c-phase2`; the pull request into `redesign/option-c` is open. Section 5 has
the checks of the merged tree, section 6 the coverage tally, section 7 the differences from the design, section 8
what is left and what the owner decides.

## 1. Where it stands

The work was split into packages. Each had its own branch `redesign/c-phase2-<name>` and worktree
`work/c-p2-<name>`, wrote its notes to `phase2/<name>.md`, and was merged into `redesign/c-phase2` by the session
that led the phase. The rules every package worker followed are in `work/briefs/phase2-package-common.md`, outside
the repository, next to the phase briefs. The package branches and worktrees are removed.

| Package | Wave | State | Owner of | Notes |
|---|---|---|---|---|
| Spine | 0 | done | this file, `tools/ui-check/*`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*`, `deploy/demo/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), the two owner decisions on phase 1, `phase2/coverage.md` | this file |
| header | 1 | merged (64cc554) | `Ui/ModelHeader.razor` and `.css`, `Ui/ModelLifecycle.razor`, `Ui/ApplyChangesDialog.razor`, the model switcher, the header menu, the Start, Stop, Restart and Delete dialogs, their tests | `phase2/header.md` |
| chat | 1 | merged (5af8d9d) | `Pages/Chat.razor` and `.css`, `ChatContentSplitter.cs`, the service that keeps the conversation, `ChatTests.cs` | `phase2/chat.md` |
| install | 1 | merged | `Pages/InstallModel.razor`, `ModelEditor/RecipeTargetReport.razor`, `InstallProgress.cs`, their tests | `phase2/install.md` |
| logs | 2 | merged | `Pages/Logs.razor`, `.css` and `.js`, `LogLines.cs`, their tests | `phase2/logs.md` |
| models | 2 | merged | `Pages/Models.razor` and `.css`, `Ui/StableNamesCard.razor` and `.css`, `Ui/NodeFilter`, `Ui/TagFilter`, the "status not read" reading of `LiveDataService`, their tests | `phase2/models.md` |
| overview | 2 | merged | `Pages/ModelOverview.razor` and `.css` (the Overview and its failed form), `Ui/ModelCapabilityPanel.razor`, `Ui/ModelLiveChart.razor`, the option C form of `ModelEditor/MoveModelDialog.razor`, their tests | `phase2/overview.md` |

History: the first lead session wrote the spine and merged header and chat; it and the second were stopped by
account limits, each leaving unchecked WIP commits in the package branches. The third lead session (13 Dec 2026)
kept the plan and the split, ran three workers that finished models, overview and logs from those commits (install
was finished before the second stop), merged the four packages and did the integration below. Each package's notes
say what was kept from the unchecked work and what was changed.

Integration by the lead, after the merge (commits 0c2d18d and 8e5082e):

- "Move or unplace" in the header's menu and in a Models row's menu, "Place…" and "Move…" on a Models row and
  "Place on a node" in the header open the Overview's Placement card (`ObjectLinks.ModelPlacement`,
  `models/<id>/overview#placement`). They led to Settings while the Overview had no Placement. On a fleet of one
  node, where the Overview has no Placement card, the two buttons still lead to Settings.
- A failed model keeps Placement in a tab. The Overview opens that tab when it is opened at `#placement`, and
  `shell.js` opens it for a link pressed on the same page (Blazor only scrolls for such a link and the server never
  hears of it). The hook is general: a link to this page's `#name` opens the tab `tab-<name>` when there is one.
- "Fix" on a failed row of Models opens `models/<id>/overview#fix`, the card "Ways to fix it".
- The move dialog passes its look to `RecipeTargetReport`, so the recipe report is option C's table on the Overview
  and the old list in Settings.
- `/models?view=names` (the stable names view) is one of the rebuilt routes in `tools/ui-check/routes.json`.
- `check.py`: an open dialog or drawer is no card of the grid row it is written in (it is drawn in the top layer).
  Without this the stable names view failed with its dialog open.
- The editor fixture `editor-vllm-multi-edit-pc.html` is recorded again for the header's menu link.

## 2. Routes

No route is added or moved; the menu map of BUILD-PHASE1 section 2 holds. The routes this phase rebuilds are in
`tools/ui-check/routes.json` under `rebuilt` from the start of the phase: `/models`, `/models/install`,
`/models/fake-coder/overview`, `/models/fake-coder/logs`, `/chat`, `/models?view=names` (the stable names view,
added at integration), and `/models/fake-vision/overview` and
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

Each package's decisions are in section 3 of its notes. The ones a reviewer will notice:

1. **Stable names are the second view of Models** (`models?view=names`), chosen by a switch in the page head that
   always shows the count and "N get 503" when a name has nothing Ready behind it. A card under the table would
   make the page taller than one window. Every function is kept: create, edit, delete, mode, balancing, keep
   conversation, the ordered list, "answers now". With three names the page is 768 px at 1366 (`models.md` 3.1).
2. **One set of lifecycle dialogs.** Models, the header, the Overview and Install open the same Start (with the fit
   check), Stop, Restart, Delete and Apply dialogs of `Ui/ModelLifecycle.razor`; a refusal is a state of the dialog.
   Start, Stop, Restart, Apply, Later and Cancel never leave the page. The old calls that act at once stay for
   phase 1's Overview (`Pages/Dashboard.razor`).
3. **One place says why a control is off** (`ModelControls`): a job measures the model, a move holds it, it waits
   behind another start, it is stopping, it is on no node, its state was not read.
4. **A state that was not read is never shown as Stopped** (D-06). `LiveSnapshot` tells "not read" from "not asked"
   and keeps the last good reading; the list, the header and the Overview say "Unknown" and turn the controls off
   with "Needs a state reading" (`models.md` 2.1).
5. **The conversation of the Playground lives as long as the browser tab's connection**, so it is still there after
   a visit to another page; a reply that is arriving keeps arriving (`chat.md` decisions 1 and 2).
6. **Install stays on the page**, shows the product's own progress as four steps, offers Cancel while the product
   can cancel, and its Start… asks first with the fit check (`install.md`).
7. **Logs.** A line's level is the level word it carries. Timestamps are the time the master received the line, in
   UTC, and are off until asked for, because the node sends no time. After a lost stream the page asks again by
   itself (2, 5, 10, then every 20 s) and says where the repeated lines begin (`logs.md`).
8. **Move and Unplace are on the Overview** in option C's look, and stay in Settings in the old look until phase 5.

## 5. Checks of the whole phase

Run by the lead on the merged tree. "Final code" is 8e5082e; the commits after it change notes and screenshots
only. The previews were built from that tree and ran on loopback, calm on port 8092 and `attention` on 8093, so
the owner's preview on 8090 stayed up until the end.

| Check | Where | Result |
|---|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | final code | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` (the whole project) | final code | 6,407 tests, 0 failed, 6,394 passed, 13 skipped |
| `check.py --no-others` (15 rebuilt routes, 400, 1366 and 1920 px, dark and light, every state pressed, every dialog opened) | calm | 0 problems |
| the same | `attention` | 0 problems |
| `contrast.py --no-others` | calm; `attention` | 3,222; 4,462 text nodes, 0 under the floor |
| `keys.py` | calm | 186 of 186 |
| `keys.py` | `attention` | 184 of 184; two notes: the Tune page of the model it picks has no Tune button and no tip host (phase 3's page) |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` | calm | 35 routes, none wider than its window |
| `oldpages.py --root .page`, the phase 1 build (the owner's preview) against the final tree, both in `attention` | 11 pages nobody rebuilt | `/jobs`, `/benchmarks`, `/services`, `/nodes/demo-dgx`: same structure and styles. `/nodes`, `/backup`, `/access`: differences only where the two fleets' data differ (a model that had become Ready in the older fleet, a backup figure). Add model: one dialog is option C's Apply dialog. Model settings, Benchmark, Tune: the new header and its dialogs, the body as it was |
| The repointed links, by the lead's Playwright script | `attention`, calm | Fix opens `…/overview#fix` with the card in view; "Move or unplace" opens the Placement tab of the failed model from the Models row menu, on a fresh load and from the header menu on the same page; on fake-coder the Placement card is in view and Move… opens the dialog; no console error |
| CI on the pull request (#82) | 4b68806 (all code, notes and screenshots; the only later commit changes this line) | Build and test on Linux and on Windows, Deploy artifacts (lint), Changed files: success. macOS and the deploy job are skipped by the workflow |

`check.py`, `contrast.py` and `keys.py` were run twice: on the tree as merged, where `check.py` found the one
problem that led to the change in it (section 1), and again on previews built from the final code, which is the
run in the table. `shellwidth.py` and `oldpages.py` ran on the build before 8e5082e; that commit changed one hook
of `shell.js`, the Overview's reading of the address and `check.py`. The Placement part of the link script ran
again on the final build.

Heights at 1366 px (KIT rule 1, one window, up to 1.25x): Models 1.00x calm and 1.12x in `attention`; the stable
names view 1.00x; Install 1.00x and 1.08x; a model's Overview 1.02x and 1.09x, with the Capabilities card scrolling
inside by 350 px; the failed model's Overview 1.03x; Logs and the Playground 1.00x. The Overview of phase 1 (`/`)
is 1.90x in `attention`; that page is not this phase's.

Seen by the lead in a browser on the merged tree, at 1366 px dark: Models calm and in `attention`, the stable names
view (empty), a model's Overview, the failed model's Overview with the Placement tab, Logs, Install from recipe,
the Playground, the Move dialog on the Overview, and Model settings with the new header.

Not checked by the lead: 400 and 1920 px and the light theme by eye (the scripts measured them, the workers looked
at them), the keyboard paths of the rebuilt pages (their workers drove them; `keys.py` covers the shell's), any
browser but Chromium, a screen reader, the live console and real runtimes, and the states no demo produces
(section 6).

## 6. Coverage and findings

The list is `phase2/coverage.md`: 172 rows, each with its state and how it was checked.

| Table | Rows | met | partly | not met | not this phase |
|---|---|---|---|---|---|
| `_src/cov/20-serve.tsv` | 129 | 120 | 9 | 0 | 0 |
| `_src/findings/20-serve.tsv` | 30 | 29 | 1 | 0 | 0 |
| `_src/findings/00-cross.tsv` | 13 | 0 | 12 | 0 | 1 |

`met` does not always mean seen in a browser: 88 of the 172 rows say that a part of the row, or all of it, is held
by a test only or was read in the code. No demo state produces: a state that was not read, a queued start, a
stalled model, a crash note, a model on no node or on a node the master does not know, a real embedding model, a
job running on a model, a refused start or stop, a start that does not fit, a move in progress, lines arriving
live in the log, a node that can take the bundled recipe (so Checking, Can install, a running install, Installed,
Failed and Cancel), reasoning output, and a saved benchmark run.

The nine `partly` rows: the product has no source for a part the design draws (73: some fix rows and figures of
the failed model; 80: "Used at start"; 85: "since when" on Placement; 92: counts on the Benchmark and Tune tabs;
95: the runtime's version); a part is not built (44: "What would make room" lists only "Stop X" rows, not "Wait
for X" or "Move"; 66: no "quickest way out" when no node fits the recipe); the check is incomplete (58: changing
the recipe was read in the code, since there is one recipe; 90: two refusal texts of the capability check have no
test). Finding MO-17 is `partly`: the capability results are the product's full sentences, so the card scrolls at
1366. The twelve cross findings marked `partly` are met on this phase's screens; the other screens they name are
later phases. XC-07 names no screen of this phase.

## 7. Where the build differs from the design

The full lists are in section 3 of each package's notes. What a reviewer will notice:

- **Models.** Stable names are a second view of the page (the design has no stable names). No uptime under Ready,
  no "tuning found +7.4 %" link and no "2–5 min" for a starting model: the list has no source for them. The stamp
  is the product's "Updated just now". Nodes are named by id.
- **The model header.** Restart… is a button in the bar. The Benchmark and Tune tabs carry no counts and the
  runtime chip no version (no cheap source). The Stop dialog does not promise that requests in flight finish, and
  "Frees" is the model's budget. The switcher ends with two rows, "All models" and "Add model".
- **A model's Overview.** Configuration reads "as saved". "Used at start", "since <date>" on Placement and the
  runtime's version are left out (no source). Capability results are rows under their task, in the product's own
  sentences. The failed model's "Ways to fix it" prints the fit check's figure or "Not known" / "Not computed",
  never a guess.
- **Logs.** Timestamps are off at first and are the master's receive time in UTC. No "178 earlier lines above".
  The error count counts lines with a level word only. Two empty states ("No output yet", "No output to show").
  At 400 px the pane is 70 % of the window and scrolls. The table of differences is in `logs.md`.
- **Install from recipe.** No time per step and no "about 12 min" for the image build. The requirement details are
  the product's sentences. A node waiting for approval says it was not checked. The page does not say that
  Activity lists the install, because Activity does not list it.
- **Playground.** No count of reasoning tokens, no speed while a reply arrives, no cause on a failed model's row
  ("its page says why"). The group "Stable names" stays under the Ready models.

## 8. What is left

For the owner to decide:

1. Stable names as the second view of Models (decision 1), or a card on the page that makes it taller.
2. Logs timestamps: off at first and the master's receive time. A time per line from the node needs the agent to
   send one.
3. Counts on the Benchmark and Tune tabs, the runtime's version on the header, "Used at start" and "since when"
   on the Overview: each needs a new figure from the product. Left out until asked for.
4. "What would make room" in the Start dialog lists the models that could be stopped. "Wait for X" and "Move"
   rows are not built.
5. The Capabilities card scrolls inside at 1366 px when three results are in. Shorter result sentences, or a
   taller card, would end that.
6. More demo states, so more of the 88 rows that rest on tests can be seen: a model that keeps printing (with
   warning and error lines), tags, stable names (one with nothing Ready behind it), a real embedding model, a
   Ready vision model, a restart pending, a node that can take the recipe.

Known and left as found:

- `ModelLifecycle` keeps its old calls that act at once, with `force-start-dialog`, for phase 1's Overview
  (`Pages/Dashboard.razor`). They can go when that page uses the Ask calls.
- `.c-sw` has two meanings in `c.css` (the legend swatch and the switcher's list); `ModelHeader.razor.css` works
  around it (`header.md`, section 5).
- The page writes `c-switch` by hand on Logs (three switches). A second screen that needs one is the moment for a
  shared `Switch` part.
- Logs and the Playground lock themselves to the window with the same block in their `.razor.css`; the layout
  writes no `c-lock`.
- A toast covers "Jump to end" on Logs for its 4 seconds.
- "Connect a client" opens Connect without a model chosen: that page has no `?model=`.
- Rules in `app.css` that the rebuilt pages no longer use (`.log-pane`, `.chat-*`, `.msg*`) stay until phase 8;
  the shell's own "new chat" question in `ShortcutsDialog.razor` and `shell.js` has no caller left.
- A test once wrote `C:\data\restart-pauses.json` outside the repository; the overview worker removed the file and
  the tests now use an empty data path.
- None of the items BUILD-PHASE1 section 8 left "as found" lives in this phase's screens.

Not done in this phase: a screen reader pass, any browser but Chromium, a real fleet, and the states listed in
section 6.
