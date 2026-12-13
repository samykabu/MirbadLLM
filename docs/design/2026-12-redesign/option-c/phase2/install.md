# Phase 2 package "install": Install from recipe

Branch `redesign/c-phase2-install`, worktree `work/c-p2-install`, preview port 8094.

## 1. State

Done. Route `/models/install` is option C's screen `install`: three numbered cards in one window.

Files of the package:

- `src/MirbadLLM.Web/Components/Pages/InstallModel.razor` (rewritten) and `InstallModel.razor.css` (new, one layout rule).
- `src/MirbadLLM.Web/Components/ModelEditor/RecipeTargetReport.razor` (rewritten) and `RecipeTargetReport.razor.css`
  (new, two layout rules).
- `src/MirbadLLM.Web/InstallProgress.cs` (new): the steps of an install, read from the placement record.
- `tests/MirbadLLM.UnitTests/Web/InstallModelTests.cs` (new, 14 tests).
- One file that is not mine: `src/MirbadLLM.Orchestration/Multinode/MoveService.cs`, four added lines: a property with
  its comment and one assignment (section 5).

What the page does, as built:

- **Card 1, "1 · Recipe and target".** Recipe select, "Recipe source" as an outside link marked "(external page)",
  Target node select with today's option text and filter, a hint that names nodes waiting for approval, and
  "What this recipe installs" before any node is chosen.
- **Card 2, "2 · Requirements".** The product's own rows and state words in a table, a verdict badge in the header,
  the count of blocking rows and the age of the check in the footer. When the page opens it asks every approved node
  once whether it can take the recipe; when none can, each node is listed with its reason.
- **Card 3, "3 · Install".** The plan as four numbered steps, then the same list as progress while the install runs,
  then the result. The page stays after Install is pressed. "Cancel…" is offered while the product can cancel.

The package was finished by a second worker on 13 Dec 2026, after the first was stopped by an account limit: the
branch took the header and chat packages from `redesign/c-phase2`, the whole suite was run, every state the demo
reaches was looked at again, and two things changed (decision 3, the failed step; decision 6, Start asks first).
Checks at the end of the work are in section 4 under "Checks run".

## 2. What another package may rely on

**`RecipeTargetReport`** (`MirbadLLM.Web.Components.ModelEditor`)

- `[Parameter] RecipePreview? Preview` as before.
- `[Parameter] UiKit Kit` (new, default `UiKit.Classic`). Classic draws the list it always drew, with the same markup
  (`div.field[data-testid=recipe-target-report]`, `strong`, `ul > li`). `Kit="UiKit.C"` draws the option C table.
  The look is asked for by the caller, it is not taken from the page around. So `MoveModelDialog` keeps the old list
  also when the page that hosts it becomes a `CPage`. A package that rebuilds the move dialog adds `Kit="UiKit.C"`.
- `[Parameter] InstallRecipe? Recipe` (new, optional, option C only): with it a checkpoint row prints
  `repo @ 7 hex digits · size` in place of the product's `repo @ 40 hex digits`.
- Table markup: `table.c-tbl[data-testid=recipe-target-report]`, rows `tr[data-testid="requirement-<Item>"]` with
  `data-blocks="true|false"`, a blocking row has class `c-bad`.
- Static helpers: `Blocking(preview)` (count), `Notes(preview)` (rows that do not block and read Busy or Unknown),
  `NotRead(preview)` (the product answered with its single row "Target" or "Inventory").

**`InstallProgress`** (`MirbadLLM.Web`): `Steps(recipe, nodeId, view, failedAt, imagePresent)`,
`CurrentStep(record, recipe)`, `DownloadLine(MoveDownloadView)`, keys `Add`, `Download`, `Image`, `Place`.
A page that wants to show an install elsewhere (the model's Overview) can call these.

**`MoveDownloadView.BytesPerSecond`** (`double?`): the speed the node reports for a running download.

**`data-testid`s of the page** (root `install`):

- Card 1 `install-what`: `install-recipe`, `install-target`, `install-target-hint`, `install-locked`,
  `install-source`, `install-contents`, `install-source-<folder>`.
- Card 2 `install-requirements`: `install-verdict`, `install-refresh` (and `install-refresh-why`),
  `install-choose`, `install-use-<node>`, `install-checking`, `install-not-read`, `install-check-again`,
  `install-no-fit`, `install-node-<node>`, `install-no-nodes`, `install-requirements-foot`, `install-checked`,
  `install-sweep`, `install-use-other`.
- Card 3 `install-run`: `install-state`, `install-cancel`, `install-steps`, `install-step-<add|download|image|place>`
  with `data-state="todo|current|done|failed|notdone"`, `install-download-<folder>`, `install-waiting`,
  `install-leave`, `install-done`, `install-failed`, `install-exists`, `install-refused`, `install-fit`,
  `install-result`, `install-go` (and `install-go-why`), `install-start`, `install-open`, `install-open-settings`,
  `install-cancel-dialog`.

`[Parameter] TimeSpan PollInterval` on the page (1 s) is for tests.

## 3. Decisions, and where the build differs from the design

**Decisions**

1. **Progress is only what the product reports.** The product has one stage, `downloading`, for the checkpoints and
   the engine image together. The page tells the two apart by the order the stage works in
   (`MoveService.DownloadStageAsync`: every folder first, then the image): the image step is the current one once
   every folder of the record is complete. Bytes, total and speed per folder come from the node. "about N min left"
   is the remaining bytes divided by the reported speed, and is left out when the node gives no speed or no size.
   The header shows "Running m:ss" from the record's start time, and the result shows the total from start to end.
2. **"Qualifies" is the product's `CanPrepare`.** On the first interactive render (not in the prerender) and when
   the recipe changes, the page calls `PreviewInstallAsync` for every approved node in parallel. Each call is one
   inventory read that the product limits to 10 s, so the sweep costs each approved node one read per page open and
   takes at most about 10 s. It is skipped while an install runs. The chosen target is always read again when it is
   selected, on "Refresh inventory" and when an install ends. The sweep gives "N of M approved nodes can take this
   recipe now", the "Use <node>" buttons and the "No node fits" table. "Check again" repeats it.
3. **A second visit or a reload.** The install is a placement operation in the master. The page reads it when it
   opens: a running install shows as Running with the fields locked on its node; a finished one shows its result
   (Installed or Failed with the cause) for as long as the master keeps the finished record, which is in memory, the
   last 64, since the master started. After a master restart the page shows the plan, or "Exists" when the model is
   placed. The record keeps no stage history, so the step that failed is worked out: the downloads when a folder of
   the failed record is incomplete; with every folder complete, the step the page last saw the open record at, when
   that was the image or the placement. A page opened after the failure, or one whose last look was still during the
   downloads, marks the steps after the downloads "not done" and prints the cause. (The first full test run of the
   second worker failed here once: under load the page's last look was at the downloads, and it marked the download
   step as failed although both folders were complete. `InstallProgress.Steps` now reads the folders first.)
4. **"Exists" is found before the click.** The page reads the model registry when it opens, so a recipe whose model
   is already there shows state "Exists" (idle tone) with "Open the model" and "Settings", no Install button and no
   suggested node. It
   turns red with "Not installed: …" only when a click was refused, for a model added while the page was open.
5. **Cancel is built.** The product has the call: `MoveService.CancelAsync` works while the record is at
   `downloading` or `stopping-source`. It cancels the install's downloads; it does not stop an image build that
   already runs on the node, and the dialog says so. "Cancel…" opens a `ConfirmDialog`.
6. **Start… asks first.** The page mounts `ModelLifecycle` for the installed model and its button "Start…" calls
   `AskStartAsync(id)`, the header package's dialog with the fit check on the node (`changes.md` 2.9). A refusal is a
   state of that dialog. After every attempt the page writes the result in the card's footer (`install-result`): the
   lifecycle's own sentence for a refusal, or "<name> is starting. Its page shows the progress." The lifecycle's
   toast says the same and leaves.
7. **Buttons that are working stay on.** `ActionButton` already drops a second click while its handler runs. Turning
   "Refresh inventory" or "Check again" off during their own work removed the focused button from the page and sent
   the keyboard to the top bar. When an install starts, the pressed button becomes "Installing…" (off, with the
   reason), so the page moves the focus to the list of steps.
8. **A failure the product does not catch reads as its "Inventory · Unknown".** `PreviewInstallAsync` catches agent
   errors and the 10 s limit. If it throws something else (the node left the registry meanwhile), the page shows the
   same "could not be read" notice and no exception text.

**Differences from the design**

- **No time per step.** The design prints a duration beside each finished step. The record has no time per stage,
  so a step shows a word: done, now, failed, not done, or its number in the plan.
- **No "about 12 min" for the image build.** The product has no estimate. The step says "Build" or "Verify" (verify
  when the node already has the image).
- **The age of the check is in the card footer, as "Updated 20s ago".** It is the kit's `LiveStamp`, which counts on
  the viewer's clock. The header has no room for it beside "Can install" and "Refresh inventory" at 1366 px (it was
  clipped there).
- **"Refresh inventory" has two off-reasons, not one:** "choose a target node first" and "locked while it installs".
  It stays on during a check (decision 7).
- **Install has four off-reasons:** "Choose a target node first", "Needs a finished check", "Blocked by the
  requirements", "Running: it cannot be sent twice".
- **"No node fits" ends with "Each node's reason is above"**, with "Check again" and "Open Nodes". The design names a
  quickest way out ("resume node-a"). The product does not compare a draining or offline node, so the page cannot
  know that it would fit once resumed. There is no route to add a node from here, so the button is "Open Nodes".
- **The row for a node waiting for approval says it was not checked.** The design gives a platform verdict for it;
  the product refuses to ask a node that is not approved.
- **Requirement details are the product's sentences**, unchanged, except the checkpoint rows (section 2). The note on
  a row that does not block is "A note: it does not block the install." under the product's "Staging leaves the
  model stopped."
- **The page does not say that Activity lists the install.** The Activity panel does not list placement
  operations. The page names what does show it: this page, and Placement in the model's settings.
- **Tags** read "none in this recipe" for the bundled recipe, which has none.
- **Stamp** reads "1 bundled recipe": the product has one.
- **"Not read" shows the notice alone.** The design draws a second, empty block under it ("No requirements to show
  yet"). The notice already says that nothing was compared, and a region shows one state (KIT rule 10).
- **With no target chosen, Install's reason is always "Choose a target node first"**, also when no node fits; the
  design prints "Blocked by the requirements" there. Nothing is chosen, so nothing is blocked yet; card 2 says that
  no node fits.
- **Start… on the result opens the fit check** (decision 6). The design's Installed state has "Open the model" and
  "Settings"; the build has "Start…" and "Open the model", and the link to the settings is in the notice.
- **Empty states.** "Choose a target node" carries "Use <node>" for nodes that fit and "Open Nodes". With no node
  at all the card says "No node to install on".

**Height (KIT rule 1).** 768 px at 1366x768 (1.00x) in the calm demo, in every state seen there. 830 px (1.08x)
with `DEMO_STATES=attention`: the shell's banner takes 54 px, the hint that names the node waiting for approval adds
a line to card 1, and card 1 sets the height (without the banner that state measured 776 px, on the tests' markup). At 400 px the two tables scroll sideways inside their card,
as the kit does for every table, with the first column fixed.

## 4. Coverage

"Test" means a test in `tests/MirbadLLM.UnitTests/Web/InstallModelTests.cs`, on a real master with fake agents.
"Seen" means seen in a browser on the demo at 1366 px dark.

**Which states were seen in a browser and which rest on tests.** The demo has no node that fits the bundled recipe
(both demo nodes are x64 with separate GPUs), so only these states can be reached there:

| State | Seen in the browser | Test |
| --- | --- | --- |
| No node fits (page as it opens) | yes, calm and attention | `WhenNoNodeFits_EachNodeIsListedWithItsReason` |
| Blocked (a target chosen) | yes, calm and attention | `ATargetThatDoesNotFit_…` |
| Not read, form "cannot take a model now" (offline node) | yes, attention (`demo-old`) | `ANodeThatDoesNotAnswer_…` |
| Not read, form "inventory could not be read" (10 s) | no | `ANodeThatDoesNotAnswer_…` |
| Checking | no (it passes in under a second) | `ATargetThatFits_…` |
| Choose a target (a node fits) | no | `ThePage_SaysWhatTheRecipeInstalls_…` |
| Can install, with the Busy note | no | `ATargetThatFits_…` |
| Installing | no | `Install_StaysOnThePage_…`, `ASecondVisit_…` |
| Installed, Start… and its dialog | no | `Install_StaysOnThePage_…` |
| Failed, Retry | no | `AStepThatFails_…`, `Steps_FollowTheRecordsStage_…` |
| Cancel | no | `Cancel_AsksFirst_…` |
| Exists | no | `AModelThatAlreadyExists_…`, `AModelAddedWhileThePageWasOpen_…` |

For the states the demo cannot reach I also drew the markup that the tests produce inside the running console, at
400, 1366 and 1920 px dark, to look at the layout. That found a long address in the "Engine image" detail that
pushed the table out of its card; it now wraps. These pictures are not demo states. Four are saved as
`install-<state>-1366-test-markup.png`: can-install, installing, installed, failed. In them the two scoped rules for
the table were added by hand, because a test build and the demo build give scoped rules different ids. The second
worker looked at the four pictures and did not draw them again: the Installed one shows the button as "Start",
which reads "Start…" now.

**Rows of `_src/cov/20-serve.tsv`**

| Row | Result | How checked |
| --- | --- | --- |
| 50 Install: way in | partly, shared | The item "Install from recipe" in the second bar of Serve: seen. The button in the Models page head belongs to the Models package. |
| 51 page header | met | Title and "1 bundled recipe": seen; test `ThePage_Says…`. The second bar and the path are the shell's: seen. |
| 52 Recipe select | met | Seen; test `ThePage_Says…`. |
| 53 "Recipe source" external link | met | Seen; test `ThePage_Says…` (href, `rel` external, the words "(external page)"). |
| 54 Target node select | met | Option text and filter: test `ThePage_Says…` (approved listed, revoked and pending not). The hint naming the pending node: seen in attention (`demo-new`); same test. |
| 55 requirements report | met | Table, word with icon per row, verdict in the header, count in the footer: seen (Blocked); tests `ATargetThatFits_…`, `ATargetThatDoesNotFit_…`. |
| 56 "Checking target…" | met | Test `ATargetThatFits_…` (the text with the 10 s limit as it is rendered). Not seen. |
| 57 error paragraph | met | Three named notices, no exception text: tests `ANodeThatDoesNotAnswer_…`, `AModelThatAlreadyExists_…`, `AModelAddedWhileThePageWasOpen_…`, `AStepThatFails_…`. The offline form: seen. |
| 58 changing recipe or target re-runs the preview | partly | Target: tests and seen. The age of the check: seen ("Updated 2s ago", in the footer). Changing the recipe: read in the code only (`OnRecipeChangedAsync`), there is one recipe to choose. |
| 59 "Refresh inventory" | met, differs | Off with a reason without a target and during an install: seen and tests `ThePage_Says…`, `Install_Stays…`. It stays on during a check (section 3). Pressed with the keyboard: seen. |
| 60 "Install and leave stopped" | met | One primary button; the page stays; steps, then result with "Open the model" and "Start…" (the fit check, then the start): test `Install_StaysOnThePage_…`. Off-reasons: seen (two of four) and tests. No time per step (section 3). |
| 61 what the recipe holds | met | Seen; test `ThePage_Says…`. |
| 62 requirement rows and state words | met | The rows and words are the product's, compared with `PreviewInstallAsync` in tests `ATargetThatFits_…`, `ATargetThatDoesNotFit_…`. Seen: Incompatible, Available, Unsupported, Download required, Insufficient capacity, Checked at start. |
| 63 "Unavailable" and "Unknown" | met | Test `ANodeThatDoesNotAnswer_…` (both). "Unavailable" for an offline node: seen. A draining node: test `WhenNoNodeFits_…`. |
| 64 Serving memory "Busy" does not block | met | Test `ATargetThatFits_…` (row, note, footer count, Install on). Not seen. |
| 65 placement operation that runs on; refusal "already exists" | met | Tests `Install_Stays…`, `ASecondVisit_…`, `AModelThatAlreadyExists_…`, `AModelAddedWhileThePageWasOpen_…`. Not seen. |
| 66 no reason when no node qualifies | partly | One row per node with its reason: seen, test `WhenNoNodeFits_…`. No "quickest way out" (section 3). |

**Findings**

| Finding | Result | How checked |
| --- | --- | --- |
| MO-07 | met | Three numbered cards in one window: seen at 1366 and 1920. Named errors and "no node fits": rows 57 and 66. "A published recipe file is imported under Add model": seen. |
| XC-01, Install part | met | The page is an item of the second bar and is marked there; the path reads "Serve / Install from recipe": seen. The bar is the shell's. |
| XC-06, Install part | met | Every control that is off prints its reason beside it (`ActionButton`, and `install-locked` for the two selects): `check.py` reports no problem; tests. |
| XC-09, Install part | met | Built only from the kit's parts and classes; the three scoped rules are layout. `check.py` and `contrast.py`: no problem. |

**`changes.md` section 2, items 32 to 37**: 32 met (row 60), 33 met (row 57), 34 met (row 61), 35 met (rows 55 and
64), 36 met (row 66), 37 is the shell's menu item (row 50), seen.

**`missed.md` section 2**: item 1 met (row 62), 6 met (rows 60 and 65), 16 met (row 61), 17 met (row 63), 18 met
(row 64), 19 met (row 65). "Not verified", whether a running install can be cancelled: it can, while the record is
at `downloading` or `stopping-source` (`MoveService.CancelAsync`); read in the code, built, test `Cancel_AsksFirst_…`.

**Checks run** (second worker, 13 Dec 2026, on the final code d93f835 unless a line says otherwise)

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors.
- `dotnet test tests/MirbadLLM.UnitTests`, the whole project: @@TOTALS@@
- `check.py --url http://127.0.0.1:8094 --only models/install --no-others`: calm 0 problems (1366: 768 px, 1.00x;
  1920: 1080 px); attention 0 problems (1366: 830 px, 1.08x). It opens one dialog on the route and presses no state:
  the page has no tab or switch.
- `contrast.py` the same way: calm 188 text nodes, attention 242, 0 under the floor.
- `keys.py`: calm 186 of 186; attention 184 of 184 (on the build before the last commit; its two notes are about
  the Tune page).
- Playwright at 400, 1366 and 1920 px, dark and light (on the build before the last commit, which changed nothing
  these states draw): calm, the page as it opens (No node fits) and with `demo-dgx` chosen (Blocked); attention, as
  it opens, with `demo-old` (Not read, offline) and with `demo-lab` (Blocked). In all 30 views the page is as wide
  as its window, has one `h1`, no clipped text and no console error. Looked at next to the design's
  `install-1366-No-node-fits.png` and `install-1366-Blocked.png`: calm at 1366 dark, 1920 light and 400 light;
  attention at 1366 dark, 1366 light and 400 dark.
- Keyboard at 1366 in attention: Tab goes Recipe, Recipe source, Target node, the approval link, Add model, the
  node links of card 2, Check again, Open Nodes; a target chosen with the arrow key runs the check; "Refresh
  inventory" pressed with Enter keeps the focus.

**Not checked**

- A real install: the demo cannot download or build an image. Installing, Installed, Failed, Cancel and Exists rest
  on the tests with fake agents.
- A real 10 s inventory timeout in a browser.
- The move dialog with a recipe model in a browser: the demo has no model installed from a recipe. Its unchanged
  list rests on test `TheReport_KeepsItsList_…`.
- A screen reader.

## 5. For the lead at integration

1. **`MoveService.cs` (not my file), four added lines.** `MoveDownloadView` gets `public double? BytesPerSecond { get;
   init; }` with its comment, and `ReadDownloadsAsync` fills it from the node's download status
   (`BytesPerSecond = status?.BytesPerSecond`). Reason: the page shows the speed the node reports, and the view had
   no field for it. Nothing else reads it; the move dialog and the record on disk are unchanged (the view is built
   for each read). Checked by the second worker: needed, and right.
2. **Start.** Done after the header package was merged in: the page calls `ModelLifecycle.AskStartAsync(id)` and
   listens to `Changed`. A refused start prints the lifecycle's own text, "Couldn't start <name>: …"; that sentence
   is built in `Ui/ModelLifecycle.razor`, not here. Nothing to do.
3. **`RecipeTargetReport` in the move dialog** keeps the old list until its caller passes `Kit="UiKit.C"`.
4. **Nothing is wanted in `c.css`.** The three layout rules are in the two `.razor.css` files (`c-install-why`,
   `c-rtr-detail`, `c-rtr-d`).
5. **`LiveStamp` says "Updated … ago".** If the kit gets a way to say "Checked … ago", use it in the footer of
   card 2 (`install-checked`).
6. **The Models page head button** "Install from recipe" (row 50) is the Models package's.
7. **Tests.** `InstallModelTests` waits for the page with `SettledAsync`, which reads the markup as text. A `Find`
   from the test thread while the page still renders left bUnit with the parsed nodes of an earlier render (the fake
   agents answer within milliseconds), and the test then failed about one run in three. If the lead adds tests for
   this page, use the same helper.
8. **Screenshots** in this folder, 1366 dark: `install-no-node-fits-1366.png`, `install-blocked-1366.png`,
   `install-no-node-fits-attention-1366.png`, `install-not-read-1366.png` from the demo, and four
   `install-<state>-1366-test-markup.png` drawn from the tests' markup (section 4).
