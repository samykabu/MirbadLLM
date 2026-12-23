# Phase 8, package tidy (wave 4): the left-overs of waves 1 to 3

Branch `redesign/c-phase8-tidy` (from `redesign/c-phase8` at 9106057), worktree `work/c-p8-tidy`, preview port 8092.

## 1. State

Done. Eight items, each below with what changed, how a deletion was proved and the test.

Base totals (9106057, whole test project): 7,194 tests, 7,179 passed, 15 skipped, 0 failed (12 min 52 s). The last run
is in section 6.

1. **`RebuiltPageAttribute` and `NavPlace.Rebuilt` deleted**, with the `@attribute [RebuiltPage]` line of 33 pages and
   `NavMap`'s reader (`IsRebuilt`, `ReadRebuilt`, the lazy set). Proof: no `.razor`, `.cs`, `.js` or `.py` read them
   outside `NavMap` and tests (grep); the layout has drawn one frame since wave 1. Browser pass: every route of
   `routes.json` (88, full demo state) draws `main#main > .c-page.c-ui` with no page error and no Blazor error bar.
   Tests: `NavMapTests.TheRebuiltMark_AgreesWithThePagesMarkup` and `TheRebuiltMark_CanNameSomeRoutesOfAPage` became
   `NavMapTests.EveryRoutablePage_HasACPageRoot_ExceptTheRedirect`: every type with a `RouteAttribute` has a `.razor` whose
   first element (after directives, comments, `PageTitle` and `HeadContent`) is `<CPage>`; the one exception is
   `Monitoring`, which only redirects and draws nothing. Sign-in, Error and Not found have a `CPage` root, so they are not
   exceptions. The four page tests that asserted `IsDefined(typeof(RebuiltPageAttribute))` (Benchmark, Tune, Publishing,
   Scenarios) now assert the rendered root is `c-ui c-page`.
2. **The `n` key's "a chat is open" selector** (`wwwroot/js/shell.js`): `#chat-conversation .msg` matched nothing since
   the Playground was rebuilt; it reads `#chat-conversation [data-testid^="chat-message-"]` (the `<dd>` of each message)
   now. The feature itself still works in the browser through another path: the Playground's New chat button carries
   `data-shortcut-asks`, so `n` presses it and the page's own dialog asks; the shell's own question
   (`#newchat-dialog`) and this selector serve a New chat button that does not ask by itself, and no page has one today.
   Test `ChatTests.TheShellsChatIsOpenSelector_FindsTheConversationsMessages_AndNothingBeforeTheFirst` reads the selector
   out of `shell.js` and runs it on the rendered Playground (none before the first message, two after one exchange);
   `ShortcutsTests.N_AsksFirst…` no longer pins the old string. In the browser: the selector finds nothing on an empty
   Playground and 2 after "Say hello."; `keys.py` 186 of 186 with a real chat (no marker fallback);
   `tidy-playground-new-chat-1366.png` is the question `n` opens.
3. **Bootstrap in the docs**: `PRODUCT.md` (the stack line) and `README.md` (acknowledgments) no longer say the console
   is built on Bootstrap; both say `app.css` keeps Bootstrap 5.3.3's reboot rules under its MIT licence, as `app.css`
   does. `DESIGN.md` and `docs/` had no such line (every other "bootstrap" there is the bootstrap node or bundle;
   `docs/architecture.md` names `data-bs-theme`, which is still the attribute's name). The phase notes under
   `docs/design/` are history and were not edited.
4. **`ModelFieldHelp.MoveTarget` and `MoveToken` deleted.** Proof: no reader in `src` or `tests` (grep for the names,
   for `using static`, and the help table); the css package removed their last reader, the move dialog's old branch
   (`git log -S`), and the rebuilt dialog writes its own hints. No coverage row names them. Every other
   `FieldHelpText` of `ModelFieldHelp` is read by `ByField` or a component. `ModelFieldHelpTests` reads the texts by
   reflection, so it follows without a change.
5. **Needs you's ".;"**: a node's reasons were joined with "; " after reasons that end in a full stop. One shared
   function now, `FleetStatus.ReasonsText(reasons)`: each reason without the master's code word (`NodeDetail.ReasonText`,
   XC-05) and ending in a full stop, joined with a space. Used by Needs you (and Activity, which prints the same item)
   and by the Overview's node table (`Widgets/NodeTable.razor`, which had the same join). Tests:
   `FleetStatusTests.ANodesReasons_ReadAsSentences_WithoutADoubleStop_OrTheMastersCodeWord` (an offline node's two
   reasons, a degraded node's volume reason and a `placed_gpu_missing:` reason) and the sample fleet's line updated.
   Seen at 1366 dark: "No contact for more than 15 s (last contact 23 Dec 16:11 UTC). Last error: demo-dark did not
   answer. …", and demo-edge's "Model 'fake-speech' is placed on GPU(s) …" without the code word
   (`tidy-overview-needs-you-1366.png`); no ".;" on the Overview.
6. **XC-10 on the Nodes list**: a row's "N Ready of M placed" and its "N models failed" came from the agent's own
   runtime list, while the badges beside them and the KPI read the master's model states. Both now count with
   `FleetStatus.CountModelsOn(snapshot, node)` (the models placed on the node, in the master's states); until the
   states are read the row says what the agent's list holds, as before. The two sources mean the same state: the
   master's status of a placed model is the agent's runtime for it, mapped (`RemoteModelRuntime.ListStatusAsync` reads
   the status cache); the agent's list can also hold a model that is not placed there (a model moved away), which the
   old count added to "Ready". `Nodes.Alerts` gained an optional `failedModels`. Test
   `NodesPageTests.ARowsModelCounts_AreThePlacedModelsInTheMastersStates_NotTheAgentsOwnList`. Seen in the full demo
   state: demo-dgx "2 Ready of 10 placed" and "1 model failed", matching its badges (two Ready, fake-vision Failed);
   demo-pc "2 Ready of 9 placed" (`tidy-nodes-1366.png`).
7. **The `c-db` that scrolls at 400 px on every route** is the body of the Activity panel (`Layout/ActivityPanel.razor`,
   `.c-drawer > .c-db`): the drawer sits in the layout of every page, closed (`visibility: hidden`, moved right by
   `translateX(105%)`), and its body is the panel's own scroll area (735 px tall, 1,393 px of content in the full demo
   state). It is meant to scroll and is not seen while closed; no page scrolls sideways because of it (`scrollWidth`
   equals `clientWidth` on `/`, `/nodes` and `/chat` at 400, 1366 and 1920). Nothing changed.
8. **Coverage tallies** recounted, and `phase8/coverage.md` written (section 3).

## 2. What another package may rely on

- `FleetStatus.ReasonsText(IEnumerable<string> reasons)`: a node's reasons as one line of sentences.
- `Nodes.Alerts(row, now, controllerVersion = null, failedModels = null)`: the failed-model alert counts `failedModels`
  when given, else the agent's list.
- `ShortcutsTests.RepoFile` is `internal` now (ChatTests reads `shell.js` with it).
- Gone: `RebuiltPageAttribute`, `NavPlace.Rebuilt`, `NavMap.IsRebuilt`, `ModelFieldHelp.MoveTarget`, `MoveToken`.
  `NavPlace` has six members now.
- No `data-testid`, route or demo state changed.

## 3. Decisions and differences

- **Item 2: the selector fixed, not the path deleted.** The shell's own question is unused today (the only New chat
  button asks by itself), but deleting it means `ShortcutsDialog.razor`'s `#newchat-dialog` (the lead's `Layout/*`),
  `shell.js`'s close handler and `keys.py`'s marker fallback. A one-line fix keeps the path true for a button that does not
  ask. The lead may delete the path instead.
- **Item 5 also strips the code word** from the Needs you line (XC-05), because the same line printed
  "placed_gpu_missing: model …" for demo-edge, and the Overview's node table shares the function.
- **Item 6 keeps a fallback**: before the model states are read, a row counts the agent's list (as the KPI already did).
- **Tallies (item 8).** The state tables of phases 1 to 4 and the "how checked" tables of phases 5 to 7 already matched
  their rows; the "All" lines of phases 5 (333: 331 met, 2 partly), 6 (199: 196, 3) and 7 (232: 232, 0) did not. Three
  cross rows had a browser check in cov-a's text (a text probe of the 88 routes) under a "test only" mark: phase 5 XC-02
  and XC-05, phase 6 XC-05 now carry `[browser check]`, so their "how checked" lines read 2/2/1 and 6/3/0 and the "All"
  lines 70/194/69 and 140/8/51. Phase 4's tally table had cov-a's note inside it, splitting the table; the note moved
  under it. The notes that said "not recounted" now say who changed which rows and that tidy recounted them. Phase 6's
  and phase 7's "how to read it" lines on the cross findings say what phase 8 found. The prose counts of "met but test
  only" rows in phases 1 and 2 ("54 of the 182 rows", "88 of the 172 rows") were not recounted: they need each cell read
  again, and no phase 8 change moved a row into or out of them.
- **XC-10 stays partly**, with a narrower reason: Node detail's Models card ("N Ready of M placed" and the badges) reads
  the agent's list; the page asks for no model states (`LiveNeeds.Models` only). Reading them there adds a status read
  to every refresh of that page; left to the lead (section 5).

## 4. Coverage

| Row | State | How checked |
|---|---|---|
| XC-10 (phases 1, 2, 6), the Nodes list's part | met | test `NodesPageTests.ARowsModelCounts_…`; seen at 1366 dark, full demo state |
| XC-10 (phases 1, 2, 6), whole | partly | Node detail's Models card (section 3) |
| XC-05, Needs you and the Overview's node table | met (was met; the code word left two more places) | test `FleetStatusTests.ANodesReasons_…`; seen |
| The `n` key on the Playground (the shell's keys, phase 1) | met | test `ChatTests.TheShellsChatIsOpenSelector_…`; `keys.py` 186 of 186; seen |
| Coverage tallies of phases 1 to 7 | met | recounted by a script from the rows (state per section; the strongest `[…]` mark per row for "how checked") |

## 5. For the lead

- Node detail's Models card still counts from the agent's list (XC-10). To close it: give `NodeDetail` `LiveNeeds.Statuses`
  and count with `FleetStatus.CountModelsOn`, as Nodes does now. Not done here: it adds a status read to that page's
  every refresh, and Node detail is no file of this package.
- The shell's own New chat question (`#newchat-dialog` in `Layout/ShortcutsDialog.razor`, the close handler in
  `shell.js`, `keys.py`'s `[data-chat-open]` fallback) is unused while the Playground's button asks by itself. Keep or
  delete (section 3).
- `phase8/coverage.md` item 12 waits for the golive package's merge.
- Files outside this package's row, each small: `Components/Widgets/NodeTable.razor` (one call, item 5),
  `tests/.../Web/ChatTests.cs`, `ShortcutsTests.cs`, `ShellPanelsTests.cs`, `ModelBenchmarkPageTests.cs`, `ModelTunePageTests.cs`,
  `PublishingPageTests.cs`, `ScenariosPageTests.cs` (tests that followed items 1 and 2), `Layout/MainLayout.razor` (a
  comment), `README.md` (item 3).
- No `c.css` rule, no route to move in `routes.json`, no demo state wanted.

## 6. Checks

Preview `mirbadllm-demo:p8-tidy` on 8092, `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin`:

- `check.py --only /,/nodes,/chat --no-others`: 0 problems (heights at 1366: 3.78x, 2.76x, 1.00x; the Overview and
  Nodes are long in the full state, as before).
- `contrast.py` on the same routes: 2,252 text nodes in two themes, 0 under the floor.
- `keys.py`: 186 of 186.
- Every route of `routes.json` (88) opened at 1366: each draws its `CPage` frame, no page error.
- Screenshots at 1366 dark: `tidy-nodes-1366.png`, `tidy-overview-needs-you-1366.png`,
  `tidy-playground-new-chat-1366.png`.
- Build: 0 warnings, 0 errors. Whole test project on the last code commit: 7,196 tests, 7,181 passed, 15 skipped,
  0 failed (13 min 11 s); base 7,194 (two `NavMapTests` replaced by one, four tests added). The run before it failed
  `ShellPanelsTests.NeedsYou_NamesEachItemWithItsCauseAndItsButtons`, which asserted the old reason without its full
  stop (updated to the sentence; the Activity panel prints the same item), and once one more test that passed on the
  next two runs (its name was not kept).

Not checked: the calm fleet and `attention` alone (the full state includes `attention`); light theme and 400 px by eye
(contrast and `check.py` cover them); other browsers; a screen reader.
