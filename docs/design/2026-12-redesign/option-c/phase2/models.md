# Phase 2, package "models": notes

Branch `redesign/c-phase2-models`, from `redesign/c-phase2` at 63dec5e, with the phase branch merged in up to
b06e780 (the chat package). Preview port 8092.

## 1. What the package is and its state

The Models list (`/models`, option C's screen `serve`), the stable names card on it, the node and tag filters, and the
"status not read" reading of the live data (D-06).

State: built, tested, seen in the browser, pushed. Three sessions worked on it. The first two were stopped by an
account limit and left two commits marked "unchecked" (44417fc, fbab5b1). The third read that work against the
design, `changes.md` and the product before the change, kept what was sound, fixed what was wrong and finished the
rest. What it changed is in section 3.9. Open points are in section 3 (differences) and section 4 ("partly", "by test
only").

Checks, last runs:

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors, on commit 4de21fd (the last change to code or
  tests).
- `dotnet test tests/MirbadLLM.UnitTests`, whole suite, on commit 4de21fd: 6,302 tests, 6,289 passed, 13 skipped, 0
  failed, in 11 min 40 s. At the start of phase 2 the suite had 6,207 tests; the header package reported 6,249.
- Calm fleet, image built from a911093 (the last change to the product's code; 4de21fd after it adds tests only): `check.py --only models --no-others`: 0 problems, 5 states pressed, 5 dialogs
  opened. `contrast.py` the same way: 318 text nodes in two themes, 0 under the floor. `keys.py`: 186 of 186.
  `check.py` over every route: 0 problems on the 14 rebuilt routes.
- Attention fleet (`DEMO_STATES=attention`), the same image: `check.py --only models --no-others`: 0 problems, 7
  states pressed, 7 dialogs opened. `contrast.py`: 474 text nodes, 0 under the floor. `keys.py`: 184 of 184, with
  its two notes about the Tune page, which is not in this package.
- `check.py` and `contrast.py` open `/models` only. The stable names view (`/models?view=names`) and the states
  reached by a filter were looked at by hand with Playwright (below); no script checks their contrast.
- Height (KIT rule 1) at 1366x768. Calm: 768 px, 1.00x, in both views, also with three stable names. Attention: 863
  px, 1.12x, or 884 px, 1.15x, when the failure cause takes three lines in place of two. 54 px of that is the
  shell's pause banner; the rest is eight rows and three group headers. The stable names view stays 768 px in
  attention. At 1920x1080 every state is 1.00x.
- Phone, 400x800. Calm, four models: 1,073 px (1,145 px with tags). Attention, eight models: 1,635 px (1,725 px
  with tags). No sideways scroll of the page or of the table. Stable names with three names: 1,139 px calm, 1,376 px
  attention.
- Seen with Playwright, no console error in any run: the list at 400, 1366 and 1920, dark and light, calm and
  attention (the screenshots of calm 400 light, calm 1920 dark and light and attention 1920 dark were taken and
  measured, not opened and read); the stable names view empty, with three names, and with one
  name that gets 503, at 1366 and 400; the add, edit and delete dialogs of a name (edit read at 1366 and 400; add
  and delete by their text); the no-match state for a find text and for a node with a tag; tags on two models; the
  row menu of a Ready, a Starting, a Failed, a Stopped model and one held by a job; the Start and Stop dialogs.
- Keyboard, driven with Playwright at 1366: `/` puts the focus in the find box; Tab goes view switch, Install from
  recipe, Add model, find box, node filter, tags, then the rows; Enter on a row's menu button opens it with the focus
  on its first item, Down moves, Escape closes and returns the focus to the button; Escape in the Stop dialog, the
  Start dialog and a stable name's dialog closes it and returns the focus to the button that opened it; "Clear the
  find box" leaves the focus in the find box.
- A served name of 100 characters and eight tags, written into the page with Playwright at 1366: the name wraps and
  the table stays as wide as its card (1,332 of 1,332 px).

Screenshots (1366, dark), in this folder: `models-serve-1366.png` (calm, with tags on two models and three stable
names, both added through the demo's API), `models-serve-attention-1366.png`, `models-serve-menu-1366.png` (the menu
of a model a job holds), `models-serve-no-match-1366.png`, `models-serve-names-1366.png` (three names, one gets 503),
`models-serve-names-empty-1366.png`, `models-serve-names-edit-1366.png`. There is none of "status not read", "model
list not read", "node list not read", a queued start, a stalled model, "restart pending", a crash note, a model on no
node or on an unknown node, and an embedding model's menu: the demo does not produce them. Each has a bUnit test
(section 4).

Files changed:

| File | What |
| --- | --- |
| `src/MirbadLLM.Web/Components/Pages/Models.razor` | Rewritten as option C's `serve`: page head with the view switch, six tiles, one card with the tools bar, three groups and the pager; the drawer is gone. |
| `src/MirbadLLM.Web/Components/Pages/Models.razor.css` | Rewritten: layout only, classes `c-ml*`. The old rules are gone with their markup. |
| `src/MirbadLLM.Web/Components/Ui/StableNamesCard.razor`, `.razor.css` | Rewritten as one option C card with a table and two dialogs. Every function is kept. |
| `src/MirbadLLM.Web/Components/Ui/NodeFilter.razor`, `.razor.css` | Option C's segmented control (a select above four choices); each count printed once. |
| `src/MirbadLLM.Web/Components/Ui/TagFilter.razor` | Tag chips `c-tag` with counts; no Clear button and no second count. |
| `src/MirbadLLM.Web/LiveDataService.cs` | Three members on `LiveSnapshot` (section 2.1). |
| `src/MirbadLLM.Web/Components/Ui/Pager.razor` | Not owned (lead). One optional parameter, `PageStarts` (section 2.4). |
| `src/MirbadLLM.Web/Components/Ui/ModelHeader.razor` | Not owned (header package). One condition, four lines (section 5). |
| `tests/MirbadLLM.UnitTests/Web/ModelsPageTests.cs`, `StableNamesCardTests.cs`, `TagFilterTests.cs`, `PagerTests.cs`, `PagesTests.cs`, `LiveDataServiceTests.cs`, `ModelWorkspaceTests.cs`, `DashboardGroupingTests.cs`, `.Overview.cs`, `.Mn132.cs` | Updated to the new markup and behaviour, new tests added. No test was deleted. |
| `tests/MirbadLLM.UnitTests/Web/DashboardGroupingTests.ModelsList.cs` | New: six tests of the list on several nodes. |
| `tests/MirbadLLM.UnitTests/Web/ShellMarkupTests.cs` | Not owned (lead). `/models` moved from "keeps its old frame" to a test of its own. |
| `tests/MirbadLLM.UnitTests/Web/ApplyChangesDialogTests.cs` | Not owned (header package). One test added: the job chip on a row of the list. It uses that file's job setup. |
| `tests/MirbadLLM.UnitTests/Web/Fakes/FakeModelRuntime.cs`, `FakeModelEndpointResolver.cs` | `ListFailure`: what reading the states throws, when set. |

Not changed: `Ui/TagList.razor` (Backup and the model editor still use it; the list writes tags as text),
`Ui/NodeGroupView.cs` (the list does not use it; it already counts Failed apart from Stopped since phase 1),
`Ui/ModelLifecycle.razor`, `Ui/ModelControls.cs`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `tools/ui-check/*`,
`deploy/demo/*`, `Layout/*`.

## 2. What another package may call or rely on

### 2.1 The live snapshot: status not read (D-06)

`LiveSnapshot` (`src/MirbadLLM.Web/LiveDataService.cs`) has three new members. Nothing else about it changed:
`Statuses` is still null when the read failed, and `Error` still starts with "Could not read model states".

| Member | Meaning |
| --- | --- |
| `bool StatusesNotRead` | The states were asked for, a runtime is registered, and the read threw. False when nobody asked or no runtime exists. |
| `IReadOnlyDictionary<string, ModelStatus>? LastStatuses` | The last states that were read. Equal to `Statuses` after a good read; the earlier reading while `StatusesNotRead`; null until one read succeeded. |
| `DateTimeOffset? LastStatusesAt` | When `LastStatuses` was read. |

Rule for a reader: when `StatusesNotRead`, a model's state is not known. Show "Unknown" (or "State not read"), give
`ModelControlFacts.State = null` so the controls say "Needs a state reading", and show `LastStatuses` only as "Ready at
HH:mm". Never fall back to Stopped. A model that the last good reading does not list was Stopped at that time (the
runtime lists only what it runs), so the list says "Stopped at HH:mm" for it.

### 2.2 The page's addresses

| Address | What opens |
| --- | --- |
| `models` | The list. |
| `models?view=names` | The stable names view of the same page. Any other value of `view` is the list. The switch and the view exist only when the stable names service is registered. |
| `models?node=<id>` | The list scoped to a node. `_unplaced` is "Not placed". A value that names nothing on the list is ignored. |
| `models?tags=a,b` | The list with these tags pressed (a model must carry all of them). |
| `models?page=N&size=M` | The pager's position; sizes 10, 25, 50 and All, default 25. |
| `models?model=<id>` | The old drawer address. It goes on to `models/<id>/overview`. |

The page is `<CPage>` with `[RebuiltPage]`, and `/models` is under `rebuilt` in `tools/ui-check/routes.json`.

### 2.3 `data-testid`s of the list

Kept from the product: `models-table`, `models-row-{id}`, `models-filter` (the find box, with
`data-shortcut-filter`), `models-node-filter` and `models-node-filter-{id}` (`-all`, `-_unplaced`), `models-tag-filter`
and `models-tag-filter-{tag}`, `models-pager` (`-range`, `-size`), `models-empty`, `models-filter-empty`,
`models-error`, `models-updated`, `add-model`, `state-{id}`, `start-{id}`, `stop-{id}`, `cancel-start-{id}`,
`crash-{id}`, `progress-{id}`, `on-demand-{id}`, `failure-{id}`, `tok-s-{id}`, `models-more-{id}`,
`models-chat-{id}`, `models-logs-{id}`, `models-benchmark-{id}`, `models-tune-{id}`, `models-edit-{id}`,
`models-link-{id}`, `models-tags-{id}`, `models-node-{id}`, `models-job-{id}`, `models-restart-pending-{id}`,
`models-apply-{id}`, `models-memory-{id}`, `models-context-{id}`, `models-kv-{id}`, `models-spec-{id}`,
`models-errors-{id}`. The tour anchors `data-tour="models-list"` (the table) and `data-tour="model-start"` (the first
row's button) are kept.

New:

| Id | What |
| --- | --- |
| `models-count` | "8 models · 4 nodes" in the page head. |
| `install-recipe` | "Install from recipe" in the page head. |
| `models-queued` | The callout that lists the starts that wait. |
| `models-attention-group`, `models-running-group`, `models-stopped-group`, `models-unknown-group` | The cell of each group header row. |
| `models-view`, `models-view-models`, `models-view-names`, `models-view-names-503` | The view switch, its two items, and the marker "N get 503". |
| `models-kpis`, `models-kpi-ready`, `-starting`, `-failed`, `-stopped`, `-generation`, `-free` | The tiles; each has `-value`, `-unit`, `-detail`. |
| `models-not-read`, `models-read-again`, `models-read-again-result` | The "status not read" callout, its button and what the button said. |
| `models-list-error`, `models-list-read-again`, `models-list-read-again-result` | The same for a model list that was not read. |
| `models-nodes-error`, `models-nodes-read-again` | The same for the node list. |
| `models-card`, `models-region`, `models-showing` | The card, its state region, "Showing 8 of 8". |
| `models-clear-find`, `models-clear-node`, `models-clear-tags` | The buttons of the no-match state. |
| `models-pager-note` | "Groups are never split across pages." |
| `models-node-state-{id}` | The node's state word in the node cell (only while the node is not Online). |
| `models-last-{id}` | "Ready at 14:05 UTC" under Unknown. |
| `models-queued-{id}` | "start queued behind X" under the state. |
| `models-kv-use-{id}`, `models-requests-{id}` | The KV cache meter and the requests cell. |
| `fix-{id}`, `restart-{id}`, `place-{id}`, `move-{id}` | The row's button when it is not Start or Stop. |
| `models-connect-{id}`, `models-stop-{id}`, `models-restart-{id}`, `models-delete-{id}`, `models-move-{id}` | Menu items. An item that is off is a `span.c-off` with the same id and its reason as its text. |
| `{button id}-why` | The reason beside a button that is off (from `ActionButton`). |

A row has `data-state`: `ready`, `starting`, `stopping`, `stopped`, `failed` or `unknown`. Group header rows are
`tr.c-group`. Gone with the drawer: `models-drawer` and everything in it, and `tr.models-row`.

The dialogs are the header package's (`ModelLifecycle`): `ask-start-dialog`, `ask-stop-dialog`, `ask-restart-dialog`,
`ask-delete-dialog` and the Apply dialog. The list opens them with `AskStartAsync`, `AskStopAsync`, `AskRestartAsync`,
`AskDeleteAsync` and `AskApplyAsync` and has no dialog of its own.

### 2.4 `Pager`: a list that never splits a group

```razor
<Pager Total="shown" @bind-Page="_page" @bind-Size="_size" PageStarts="starts" ... />
```

`PageStarts` (`IReadOnlyList<int>?`, optional): the 0-based index of the first item of each page, in order. With it
the page count and the "1–8 of 20" range follow these starts. Without it (null or empty) the pager behaves exactly
as before: the same code path, and the existing pager tests pass unchanged.

`Models.PageStarts(IReadOnlyList<int> groupSizes, int size)` (public static) packs whole groups into pages: a group
moves to the next page when it does not fit on the current one, and only a group larger than a page continues on the
next page. Another grouped list can call it.

### 2.5 `StableNamesCard`

```razor
<StableNamesCard Models="_definitions" Changed="ReadNamesAsync" />
```

- `Models` (`IReadOnlyList<ModelDefinition>`): the models the dialog offers.
- `Changed` (`EventCallback`): after a name was saved or deleted.
- `StableNamesCard.ReadAsync(IServiceProvider, CancellationToken)` (static): the names with their targets, or null
  when the stable names service is not registered. It throws when the read fails; the caller says so in plain words.
- `StableNamesCard.ModeText(StableName)` (static): "Failover", "Balance · least busy", "Balance · round robin · keeps
  conversations".

Ids: `stable-names` (the card), `stable-names-table`, `stable-names-empty`, `stable-names-empty-add`,
`stable-names-error`, `stable-names-read-again`, `stable-name-add`, `stable-name-row-{name}`,
`stable-name-mode-{name}`, `stable-name-models-{name}`, `stable-name-answers-{name}`, `stable-name-phone-{name}`,
`stable-name-edit-{name}`, `stable-name-delete-{name}`; the dialog `stable-name-dialog` (`-confirm`, `-cancel`,
`-close`) with `stable-name-mode`, `stable-name-balancing`, `stable-name-keep`, `stable-name-list`,
`stable-name-item-{id}`, `stable-name-up-{id}`, `stable-name-down-{id}`, `stable-name-remove-{id}`,
`stable-name-pick`; and `stable-name-delete-dialog`.

The Playground's "Stable names" group and Connect's list were not touched; their two tests in
`StableNamesCardTests.cs` pass.

### 2.6 `NodeFilter` and `TagFilter`

Only Models uses them. `NodeFilter`: `Nodes` (`IReadOnlyList<NodeFilter.Option>`, `Option(Id, Name, Count)`),
`Selected`, `SelectedChanged`, `TestId`. `TagFilter`: `Items`, `Selected`, `SelectedChanged`, `QueryKey` (default
`tags`), `TestId`, `ClearAsync()`, and the static `Parse(string?)`.

## 3. Decisions and differences from the design

### 3.1 Stable names are the second view of the page

The design's `serve` has no stable names card. The page head has a switch, "Models · 8 | Stable names · 3", with the
marker "1 get 503" when a name has nothing Ready behind it. The switch replaces the table card with the stable names
card; the tiles stay. Reason: KIT rule 1 allows a second view whose name, count and error marker are always in sight,
and a card under the table would make the page taller than one window. With three names the page is 768 px at 1366.
The address is `models?view=names`, so a link, a reload and Back keep the view.

"Add stable name" is in the card's head when the card has names, and is the empty state's own primary button when it
has none, so the button is on the page once. On a phone the card keeps Name, Answers now and Actions; the mode and
the ordered models are one line under the name, because a name has no page of its own.

### 3.2 What the design shows and the product cannot compute

- No "up 2 d 4 h" under Ready and no uptime of the controller in the footer: the list has no cheap source for
  either, and `changes.md` does not name them as new.
- No "tuning found +7.4 %" link on a row: the list would have to read every model's tuning runs.
- A failed row shows "N ago" only when the state carries a time.
- The Starting line reads "loading; its log shows the progress" (phase 1's wording), with the elapsed time in the
  badge. The design's "2–5 min" is not a figure the product has.
- The Generation tile says "N Ready models, latest sample".
- The stamp is the product's `LiveStamp` ("Updated just now"), not "figures 3 s old".

### 3.3 Status not read (D-06)

The design draws a reduced table inside the card. Here the callout "Live state was not read" is above the card and
the whole table stays, in one group "State not read": the settings columns (node, budget, context) are still true
and useful. Every row reads Unknown with "Ready at 14:05 UTC" (the last good reading, in UTC as the logs are), its
button is off with "Needs a state reading", and "Read again" retries and says "Still not read." when it fails. The
callout names no cause: the exception text is never shown.

Added, not in the design: the same treatment when the model list itself was not read (the card says "The model list
was not read", never "No models yet", and the tiles read "not read"), when the node list was not read (a callout;
the models stay), and when the names were not read ("Stable names · not read" in the switch, and the card's own
error state).

### 3.4 Words that follow the product

- A node is named by its id everywhere on the page (changes 2.27, XC-02): the row, the node filter, the Failed tile,
  the Free tile. The find box still matches a node's display name too.
- "Free for a new model" says "48.0 GiB, on demo-dgx, after its reserve": the most room one serving node has, host
  memory on a unified node and the freest GPU on a discrete one ("on demo-pc GPU 1"). "no node sent a memory
  reading" when none did. The design's longer note was cut off at 1366.
- "Connect a client" in an embedding model's menu opens `access`; the design names a snippet. The Connect page
  belongs to a later phase and has no address for one model yet.
- "Place…", "Move…" and "Move or unplace (in Settings)" open the model's Settings, where placement is today.
- Benchmark in the row menu is off unless the model is Ready ("Benchmark: needs Ready"), as in the product.

### 3.5 Layout decisions

- The State column is 14.5rem wide at least, so the line under a state stays on one line at 1366.
- A served name keeps one line while the table has room and wraps when it has not. The failure cause spans the five
  figure columns and asks for no width of its own (`.c-ml-fill`: `width: 0; min-width: 100%`); without that its
  length counted as the table's wish and the name column gave up its room to it.
- On a phone a row has Model, State and Actions. The reason of a button that is off goes above the button and may
  wrap; the button and the menu stay on one line.
- A button of the no-match state goes away with the filter it clears. The find box takes the focus, so the keyboard
  stays in the list.

### 3.6 Not carried over (as `changes.md` says)

The drawer (changes 2.4), the collapse buttons of the groups (2.3), "Scenario designer" and "Model benchmarks" in the
page head (2.13), the tag filter's Clear button and second count (2.6), the "+N" tag chip with a tooltip (all tags
are text under the name).

### 3.7 Rules wanted in `c.css`

None is needed for the page to work. Three that other tables would use; each is in a scoped file today:

- `.c-tbl .c-name` is `white-space: nowrap`. A long name makes a table wider than its card on any page. The list
  overrides it (`.c-ml-t .c-name { white-space: normal; overflow-wrap: break-word; }`).
- A cell of text that spans columns should not widen the table: `width: 0; min-width: 100%` on a block inside it.
- `td.c-act .c-off-pair` on a phone: the reason above the button (`flex-direction: column; align-items: flex-end`)
  and allowed to wrap.

### 3.8 Left as it is

- The row menu opens upward near the bottom of the page (the kit's menu decides).
- `keys.py` passes; it has no check that is only about Models beyond `/` and the row menu.

### 3.9 What the third session changed in the unfinished work

Kept: the page, the card, the filters, the pager parameter and their tests. Fixed or added:

- Three tests failed on the unfinished work: one asserted `ClassName` null where the attribute is absent, one
  disposed `LiveDataService` synchronously, and `/models` was still in the shell's "keeps its old frame" list.
- A model the last good reading did not list said "no earlier reading"; it says "Stopped at HH:mm".
- Nodes were named by display name; they are named by id.
- The swatch touched the name; the Free tile's note was cut off at 1366; an unused local was removed.
- A model list that was not read showed "No models yet"; it has its own error state.
- A failed read of the names hid the switch's count silently; it says "not read".
- At 400 px in attention the table was 63 px wider than its card; the line under Starting wrapped at 1366; a long
  name widened the table; the stable name dialog's remove button dropped under the name on a phone.
- The focus was lost after a no-match button.
- Tests added for: the Free tile, the node's state word, "not placed", the unknown node, the no-match text and its
  buttons, the node list not read, the crash notes, the job chip on a row, the model list not read, the names not
  read, the two buttons of the page head, the id under a served name that differs.

## 4. Coverage

"Test" names a bUnit test; the class is `ModelsPageTests` unless another is named (`DG` = `DashboardGroupingTests`).
"Seen" means read in a screenshot or through Playwright at 1366 dark unless a width is given.

### 4.1 `_src/cov/20-serve.tsv`

| Row | Verdict | How checked |
| --- | --- | --- |
| 1 Logs: ways in | met, the list's part (row menu "Logs", the failed row's "Logs" link, the stalled row's "Logs") | Seen: menu and failed row. Test `States_ShowInPlace_StartingWithElapsedTime_FailedWithItsWholeCauseAndFix_StoppingOffWithTheReason`. The header tab is the header package's. |
| 13 Models: ways in | met, the list's part: the page keeps its place under Serve | Test `ShellMarkupTests.Models_IsRebuilt_KeepsItsPlaceUnderServe_AndLeavesTheOldFrame`; seen (Serve with the failed count, Models first in the second bar). The menu and the "Go to Models" links of other pages are not this package's. |
| 14 URL parameters ?model=, ?node=, ?tags= | met | Tests `AnOldDrawerAddress_GoesToTheModelsOverview`, `DG.Models_NodeScope_FromTheUrl_ShowsOnlyThatNode_AndAllNodesClearsIt`, `DG.Models_NodeScope_UnknownNodeInTheUrl_IsIgnored`, `TagFilterTests.Models_ReadsTheSelectionFromTheUrl`. Seen: `?node=demo-pc&tags=code`. |
| 15 Page header, subtitle, LiveStamp | met, with the product's stamp wording (3.2) | Seen: "8 models · 4 nodes · Updated just now". |
| 16 Error callout | met | Tests `StartFailure_IsNamedInTheDialog_AndStaysOnThePageUntilDismissed`, `WhenTheStateWasNotRead_RowsReadUnknown_StartIsOff_AndReadAgainBringsTheListBack`, `DG.Models_WhenTheNodeListWasNotRead_SaysSoInPlainWords_AndKeepsTheModels`. By test only. |
| 17 Loading | met | Read in the code: the card is busy with "Reading models and their live state…" until the first reading. Not seen (the demo answers at once). No test of the page asserts it; `CPartsTests` covers the region's loading state. |
| 18 Empty state "No models yet" | met | Test `PagesTests.Models_EmptyStateOffersAddModelAndInstallFromRecipe`. By test only. |
| 19 Find box with the / hint | met | Test `DG.Models_FindBox_MatchesServedNameIdOrNodeName_AndIsTheSlashShortcutTarget`; seen, and `/` pressed with Playwright. |
| 20 Count "X of Y" | met: "Showing 8 of 8" once | Seen. Test `PagerTests.Models_ArePaged_AndATagFilterGoesBackToPageOne_WithTheCountStillOverEveryModel`. |
| 21 Node filter | met | Tests `DG.Models_NodeScope_IsASelect_WithMoreThanFourChoices`, `DG.Models_NodeScope_IsHidden_WithOneNode`, `DG.Models_NodeScope_FromTheUrl_…`. Seen: segmented, counts once. The select is by test only. |
| 22 Tag filter row | met | Tests `TagFilterTests` (four). Seen with tags on two demo models. |
| 23 "No model matches" | met | Test `DG.Models_NoMatch_NamesTheNodeAndTheTag_AndEachButtonClearsOneOfThem`. Seen for a find text and for a node with a tag. |
| 24 Groups | met: Needs attention, Running, Stopped, always open | Tests `Groups_AreNeedsAttentionRunningStopped_AndAFailedModelIsNeverCountedAsStopped`, `Groups_AreAlwaysOpen_AndARowIsNotAButton`. Seen in attention. |
| 25 Column Model | met | Tests `ServedName_LinksToTheModel_AndTheTourAnchorsAreInPlace`, `PagerTests.Models_LongTagLists_AreTextUnderTheName_ThatMayWrap`, `TagFilterTests.Models_ShowsOnlyTagsInUseWithCounts_AndTagsOnEachRow`. Seen. The id under a name that differs: test `PagesTests.Models_ListsEveryModelWithStateAndEditLink`, by test only. |
| 26 Column Node · runtime | met | Tests `DG.Models_ShowEachModelsNode_GpusAndRuntime`, `DG.Models_ARowSaysWhenItsNodeIsNotServing_HasNoNode_OrIsOnANodeTheMasterDoesNotKnow`. Seen: node link, GPU, runtime, "Offline". "Not placed" and the unknown node by test only. |
| 27 Column State | met | Tests `States_ShowInPlace_…`, `APendingRestart_OffersApply_WhichOpensTheApplyDialogOnThisPage`, `DG.Models_ACrash_IsSaidUnderTheState_WhileItStartsAgain_AndOnceItGaveUp`, `AStalledModel_StaysReady_SaysSo_AndOffersRestart`, `OnDemandSettings_ShowUnderTheState_InShortWords`, `ApplyChangesDialogTests.ModelsRow_WhileABenchmarkMeasuresTheModel_ShowsTheJobWith503_AndTurnsStopOffWithTheReason`. Seen: Ready, Starting with its time, Failed, Stopped. The rest by test only. |
| 28 Figure columns | met | Tests `Rows_ShowBudgetContextKvAndSpeculative`, `KvCacheLabel_…` (two), `TokS_IsLiveForReadyModels_AndADashOtherwise_WithTheFleetsGenerationAndKvUse`, `PoolingWithoutHistory_ShowsInputThroughput_AndTheMenuSaysItCannotChat`. Seen. "input tok/s" by test only. |
| 29 Failed share | met: own column for every model with requests | Test `TheFailedShare_HasItsOwnColumn_ForEveryModelWithRequests_AndSaysOnHoverWhatItCounts`. Seen at 0.0 %; the warning colour above 5 % by test only. |
| 30 Columns at narrow widths | met | Test `PagerTests.Models_Columns_AreTheGroupedOperatingSet_AndAPhoneKeepsNameStateAndActions`. Seen: all columns at 1366; Model, State, Actions at 400. `check.py`: inner overflow 0. |
| 31 Row actions | met | Tests `Start_AsksFirst_ThenStartsAStoppedModel_AndStop_AsksFirst_ThenStopsAReadyOne`, `SeveralStarts_ShowQueued_AllowCancel_AndStartInNodeOrder`, `States_ShowInPlace_…`. Seen: Start, Stop, Fix, Start off with "A job holds it"; the Start and Stop dialogs opened. Queued, Cancel and Stopping by test only. |
| 32 Row menu | met; "Connect a client" opens `access` (3.4) | Tests `PagerTests.Models_RowActions_AreStartPlusAnAccessibleMenu`, `PagerTests.Models_ReadyRow_MenuOffersChatAndBenchmark`, `PoolingWithoutHistory_…`. Seen: five menus. The embedding model's menu by test only. |
| 33 Pager | met | Tests `PagerTests` (the `Models_` ones), `Paging_NeverSplitsAGroupThatFitsOnAPage`. Seen: the footer with one page. Several pages by test only. |
| 35 Header buttons | met: Install from recipe and Add model | Seen. Test `ServedName_LinksToTheModel_AndTheTourAnchorsAreInPlace` (the two buttons, one primary). |
| 36 Empty-state actions | met | Test `PagesTests.Models_EmptyStateOffersAddModelAndInstallFromRecipe`. By test only. |
| 37 Find, node filter, tag toggles | met | Tests `DG.Models_FindBox_…`, `TagFilterTests.Models_SelectingTags_KeepsModelsWithAllOfThem_AndWritesTheUrl`, `DG.Models_NoMatch_…`. Seen, typed and pressed with Playwright. |
| 38 Group collapse | met: not carried over | Test `Groups_AreAlwaysOpen_AndARowIsNotAButton`. |
| 39 Row click opens the drawer | met: no drawer, a row is not a button | Tests `Groups_AreAlwaysOpen_AndARowIsNotAButton`, `AnOldDrawerAddress_GoesToTheModelsOverview`. Tab order read with Playwright. |
| 40 Links from a row | met | Tests `ServedName_LinksToTheModel_…`, `DG.Models_ShowEachModelsNode_…`, `ApplyChangesDialogTests.ModelsRow_…` (job chip), `States_ShowInPlace_…` (Logs). Seen: name, node, Logs, and Fix opening `models/fake-vision/overview`. The model's pages are other packages'. |
| 41 Apply on a restart-pending row | met | Test `APendingRestart_OffersApply_WhichOpensTheApplyDialogOnThisPage`. By test only. |
| 42 Drawer actions | met, the list's part: Chat in the row menu, Start and Queued on the row | Tests as rows 31 and 32. Readout is the header package's. |
| 43 Dialog Apply changes | the header package's; the list opens it | Test as row 41. |
| 44 Dialog "Start X anyway?" | the header package's; the list opens it | Tests `StartOverMemory_TurnsTheDialogToDoesNotFit_WithExactNumbers_AndForceStartsOnConfirm`, `StartOverMemory_CancelDoesNotStart`, `DG.ForceStart_…` (two). Seen: the fit sentence of the Start dialog. "Does not fit" by test only. |
| 45 Stop off while a job measures | met | Tests `DG.StartOrStop_OfAHeldModel_IsOff_WithTheHolderBesideIt`, `DG.StartOrStop_OfAModelHeldSinceThePageRead_NamesTheHolderInTheDialog_AndNothingIsSent`, `ApplyChangesDialogTests.ModelsRow_…` ("A benchmark is measuring it"). Seen: Start off with "A job holds it" beside it. |
| 46 Failed filed under Stopped | met: own group and tile | Test `Groups_AreNeedsAttentionRunningStopped_…`. Seen. |
| 47 Status read fails | met | Tests `WhenTheStateWasNotRead_…`, `LiveDataServiceTests.AFailedStateRead_IsToldApartFromNotAsked_AndKeepsTheLastGoodReading`, `ModelWorkspaceTests.Header_WhenTheStateListIsNotRead_AsksForItsOwnModel_AndNeverKeepsTheEarlierState`. By test only. |
| 48 Crash note texts | met, the list's part | Test `DG.Models_ACrash_IsSaidUnderTheState_…`. By test only. |
| 49 Failure summary | met: not cut on the list | Test `States_ShowInPlace_…`. Seen: the whole cause across the figure columns, with Logs and Fix. |
| 50 Install: way in | met, the list's part | Seen: the button in the page head. |
| 75 Progress issue texts | met, the list's part | Test `AStalledModel_StaysReady_SaysSo_AndOffersRestart`. By test only. The Slow text has no test on the list; it is the same markup. |
| 104 Shared: RowMenu | met, the kit's menu on every row | Test `PagerTests.Models_RowActions_AreStartPlusAnAccessibleMenu`. Keys driven with Playwright; `keys.py`. |
| 105 Shared: TagFilter | met | `TagFilterTests`. Seen. |
| 106 Shared: TagList | met: the list writes all tags as text | Test `PagerTests.Models_LongTagLists_AreTextUnderTheName_ThatMayWrap`. Seen. `TagList` itself is unchanged. |
| 107 Shared: ModelLifecycle | the header package's; the list uses its Ask calls | Tests as rows 31 and 44. |
| 108 Playground: ways in | met, the list's part: "Chat in the Playground" in a Ready row's menu | Test `PagerTests.Models_ReadyRow_MenuOffersChatAndBenchmark`. Seen. |

Row 34 (the drawer's content) lands on the model's Overview, not on this screen.

### 4.2 `_src/findings/20-serve.tsv`

| Finding | Verdict | How checked |
| --- | --- | --- |
| MO-01 | met | Test `Groups_AreNeedsAttentionRunningStopped_…`; seen in attention. |
| MO-02 | met, the list's part (no drawer; the name is the link) | Tests `Groups_AreAlwaysOpen_AndARowIsNotAButton`, `ServedName_LinksToTheModel_…`. The Overview is another package's. |
| MO-03 | met | Seen: two buttons, Add model the one primary. |
| MO-04 | met | Seen: "Showing 8 of 8" once; the tag row has no count of its own. |
| MO-05 | met, the list's part | Seen at 400: the button and the menu are in the row. |
| MO-06 | met | Test `Groups_AreAlwaysOpen_AndARowIsNotAButton`; Tab order read with Playwright. |
| MO-21 | the header package's dialog; the list opens it from "Apply…" | Test `APendingRestart_OffersApply_…`. |
| MO-28 | met | Seen at 400, dark: three cells per row, no sideways scroll. Eight models and the filters take 1,635 px in attention; the design counts 1,609 px for six. |
| D-01 | met, the list's part | Test `PoolingWithoutHistory_ShowsInputThroughput_AndTheMenuSaysItCannotChat`. By test only: the demo's `fake-embed` is not an embedding model to the product. |
| D-05 | met | Test `Groups_AreNeedsAttentionRunningStopped_…`; seen: tile, group header and top bar agree. |
| D-06 | met | Row 47. |
| D-07 | met | Tests `PageStarts_PackWholeGroups_AndOnlyAGroupLargerThanAPageContinues`, `Paging_NeverSplitsAGroupThatFitsOnAPage`; the note seen. |
| D-08 | met | Seen: "demo-dgx · 4" once. Test `DG.Models_NodeScope_FromTheUrl_…`. |

### 4.3 `_src/findings/00-cross.tsv`

| Finding | Verdict | How checked |
| --- | --- | --- |
| XC-01 | met, the list's part | Row 13. |
| XC-02 | met, the list's part: the name opens Overview, nodes by id | Tests `ServedName_LinksToTheModel_…`, `DG.Models_ShowEachModelsNode_…`; seen. |
| XC-03 | met, the list's part: Stop, Restart, Delete and Apply ask first, a stable name's delete asks first | Tests as row 31, `StableNamesCardTests.Delete_AsksFirst_AndOnlyTheConfirmationDeletes`; the Stop and delete dialogs opened with Playwright. |
| XC-06 | met | `check.py` (fails a disabled control without a reason): 0 problems in calm and attention. Seen: "A job holds it". |
| XC-10 | met, the list's part | The tiles come from `ModelCounts`; test `Groups_…`; seen: Serve's badge 1 and the Failed tile 1. |
| XC-11 | met | `check.py`: inner overflow 0 at 1366 in calm and attention. A long name: 3.5. |
| XC-12 | partly, as the finding says for the design; the list's part is met | Every state is an icon and a word (seen); rows are not clickable (test); `contrast.py` 0 under the floor on `/models`. The stable names view's contrast was not measured by a script. |

### 4.4 The stable names card (the lead's brief)

| Requirement | Verdict | How checked |
| --- | --- | --- |
| Option C's look, a place on Models that follows KIT.md | met (3.1) | Seen at 1366 and 400. |
| Not taller than one window at 1366 with up to three names | met: 768 px | Measured in calm and attention with three names. Test `TheModelsPage_HasStableNamesAsItsSecondView_SoTheScreenKeepsItsHeight` (structure). |
| Create | met | Test `Add_TakesAName_ModelsInTheChosenOrder_AndSavesAudited`, `Add_ARefusedName_IsExplainedInTheDialog_AndNothingIsSaved`. The dialog opened in the browser; a name was not created through it (the three names came from the API). |
| Edit, mode, balancing, keep conversation, ordered list | met | Tests `Edit_KeepsTheName_AndBalanceOffersItsAlgorithmAndKeepingConversations`, `Edit_WithTheListEmptied_CannotBeSaved`. The edit dialog seen at 1366 and 400. |
| Delete | met | Test `Delete_AsksFirst_AndOnlyTheConfirmationDeletes`. The dialog's text read. |
| "Answers now" | met | Test `ShowsEachName_ItsMode_ItsOrderedList_AndWhichModelAnswersNowAndWhy`. Seen: "first Ready", "balancing over 2 Ready", "Nothing Ready: requests get 503". |
| Read failure | met | Tests `WhenTheModelsStateCannotBeRead_TheCardSaysSo_WithoutTheExceptionText_AndReadAgainBringsItBack`, `TheModelsPage_WhenTheNamesWereNotReadOnOpening_StillOffersTheView_AndSaysNotRead`. By test only. |
| Playground's group and Connect's list stay | met | Tests `ThePlayground_OffersAStableNameWhileAModelBehindItCanAnswer_AndSendsThatName`, `Connect_ListsTheStableNames_AndOffersThemForTheSnippets`. Not looked at in the browser. |

## 5. What the lead must do when integrating

1. **Two files of other owners are changed.** Both are needed and small.
   - `Ui/Pager.razor` (lead): the optional `PageStarts` (2.4), for D-07. `PagerTests` pass. The other pages that use
     the pager (API keys, Backup, the kit sample, Benchmark, Tune, a node, Nodes, node services) were opened in the
     demo; only the kit sample has enough rows to show a pager there, and it works. The others rest on the unchanged
     code path and `PagerTests`.
   - `Ui/ModelHeader.razor` (header package): one condition. When the state list was not read the header asks for
     its own model's state and no longer keeps the earlier one. Test
     `ModelWorkspaceTests.Header_WhenTheStateListIsNotRead_AsksForItsOwnModel_AndNeverKeepsTheEarlierState`.
2. **Shared test files.** `ApplyChangesDialogTests.cs` (header package): one test added, nothing else touched.
   `ShellMarkupTests.cs`: `/models` left the "keeps its old frame" theory and has its own
   fact, as the chat package did for `/chat`. `DashboardGroupingTests.cs`, `.Overview.cs` and `.Mn132.cs` hold tests
   of the Overview and of Models in one partial class; this package changed only the `Models_` tests, the two
   `ForceStart_` tests, the two `StartOrStop_` tests and the `RowIds` helper. The overview package edits the same
   files, so expect a merge there.
3. **The phase branch moved.** `origin/redesign/c-phase2` has 0618d5b (notes only) after the point this branch
   merged; it is not merged in here.
4. **Old lifecycle calls.** `ModelLifecycle.StartAsync` and its `force-start-dialog` are no longer used by Models.
   Only the Overview (`Pages/Dashboard.razor`) still calls them; they can go when the overview package is in.
5. **Links to repoint later.** "Place…", "Move…" and "Move or unplace (in Settings)" open `ObjectLinks.ModelSettings`.
   "Connect a client" opens `access`. Change them when placement or a per-model Connect address exists.
6. **`check.py` does not open `models?view=names`.** Adding it to `routes.json` (lead's file) would put the stable
   names view under the height, contrast and disabled-control checks.
7. **Wishes for the demo** (`deploy/demo/*`, lead's): tags on two or three models, so the tag filter shows; one
   stable name in calm and one with nothing Ready behind it in attention; `fake-embed` served as a real embedding
   model, so its menu shows "Chat: an embedding model cannot chat"; a model with a served name of 30 characters; a
   model with a restart pending. The screenshots here used names and tags added through the demo's API.
8. **Rules for `c.css`**: section 3.7. None blocks the merge.
9. **Not checked alone**: the list together with the rebuilt Overview and Settings of a model (the links lead to
   pages that are old or placeholders in this branch); a real fleet; a screen reader.
