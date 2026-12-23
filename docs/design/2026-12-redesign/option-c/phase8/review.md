# Phase 8, package review: the coordinator's review of 23 Dec, items 1 to 6

Branch `redesign/c-phase8-review` (from `redesign/c-phase8` at b774147), worktree `work/c-p8-review`, preview port 8093.
Owner rule for every item: backend, API and MCP behaviour and text stay as on main; the redesign changes the console's
pages only.

## 1. State

Done: six items fixed, each with a test; seen in the browser; notes written.

Base totals (b774147, before any change; its code is 830cb67's): 7,196 tests, 7,181 passed, 15 skipped, 0 failed
(12 min 17 s). Last full run: 7,200 tests, 7,185 passed, 15 skipped, 0 failed (section 6).

## 2. The items

**Item 1, MCP's llama.cpp lookup (bug).** Phase 8 item 9 made `LlamaCppEditing.Runtime` skip unavailable runtimes, and
`mirbad_deploy_model` used it: on a node whose native llama.cpp has no verified version it saved `Delivery=Container`
and took an image, where main saved Process and refused the image.
- `LlamaCppEditing.ReportedRuntime(capabilities)` (`src/MirbadLLM.Web/LlamaCppEditing.cs:284`) is main's lookup (no
  availability filter; same order: the native process one first, else a container one); `Runtime` keeps the filter for
  the editor. Both go through one private `Pick` (`:286`).
- MCP uses `ReportedRuntime` (`Mcp/MirbadMcpTools.cs:772`, `LlamaCppFor`).
- Test: `McpEndpointTests.Deploy_OnLlamaCpp_WhenTheNativeOneIsNotAvailable_KeepsMainsProcessDelivery_AndRefusesAnImage`
  (node reports llama.cpp Process with `Available=false`: an image is refused with main's sentence, nothing saved; without
  an image the model is saved with `Delivery=Process`). With the filtered lookup the first call would deploy.
- Every other caller of what item 9 changed, checked by grep over `src/` (`.cs`, `.razor`): `LlamaCppEditing.Runtime`,
  `MlxEditing.Runtime`, `PlacementNode.RuntimeKinds`, `PlacementNode.Unavailable`, `PlacementEditing.PlacementRefusal`
  and `PlacementRefusalShort` are called only from the console's pages and parts (`Components/ModelEditor/*`,
  `Pages/ModelEditor.razor`, `Pages/ModelOverview.razor`), and from MCP line 772 above. No API endpoint, no
  Orchestration code, no other MCP tool calls them. So MCP line 772 was the only non-console caller.
- Inside the editor, two reads were not about "can a model be added here" but about what the node runs, and now use the
  unfiltered lookup as main's editor did: `LlamaDelivery` (`Pages/ModelEditor.razor:3415`; a model saved on a node whose
  native llama.cpp has no verified version stays Process instead of taking a container delivery on save) and
  `LlamaVersions` (item 3).

**Item 2, the offline reason's date.** Phase 8 (cov-a) had changed `NodeStatusCache`'s offline reason from `{contact:u}`
to "9 Dec 21:40 UTC"; the API and MCP read that text.
- `src/MirbadLLM.Orchestration/Nodes/NodeStatusCache.cs:1167` is main's text again ("… (last contact 2026-12-23
  14:27:35Z)."); `LastContactText` is removed (its only user). `git diff origin/main` on the file now shows no change to
  the reason.
- The pages shorten the stamp: `NodeDetail.ReasonText` (`Components/Pages/NodeDetail.Data.cs:521`) replaces a
  `yyyy-MM-dd HH:mm:ssZ` stamp with `UiFormat.ShortDate` ("23 Dec 17:59", the year only when not this year), after it
  drops the code word as before. `ReasonText` is what Overview's Needs you (`FleetStatus.ReasonsText`), the node table
  on Overview, the Nodes list and the node page print, so all three say the short form; the Pending reason's
  "Last contact {seen:u}." reads the same way.
- Tests: `NodeMonitorTests.FifteenSecondsOfSilenceMakeTheNodeOfflineAndContactRestoresIt` checks main's stamp again;
  cov-a's `TheLastContactIsWrittenInTheConsolesDateForm…` (of the removed function) is replaced by
  `NodesPageFullTests.ReasonText_SaysTheMastersTimeStampInTheConsolesDateForm` (offline and pending reasons, a reason
  without a stamp unchanged) and `FleetStatusTests.ANodesReasons_ReadAsSentences_…` now feeds main's stamp and expects
  the short form.
- Coverage: XC-09's row in `phase1/`, `phase2/`, `phase4/`, `phase6/`, `phase7/coverage.md` stays met, its text now names
  `NodeDetail.ReasonText` instead of `NodeStatusCache.LastContactText`.
- Seen (full state, 1366 dark): Overview's Needs you and `/nodes` say "No contact for more than 15 s (last contact 23 Dec
  17:59)." for `demo-dark`; `/nodes/demo-dark` the same; no `…Z` stamp on the three pages; `GET /api/nodes` returns
  "last contact 2026-12-23 17:59:21Z)". `demo-old` in `attention` never had contact since the master started, so its
  reason is "Not synchronized since the master started." (no date); `demo-dark` is the offline node with a date.
- The short form is the console's local time without "UTC" (as the node page's other dates); the demo's master runs in
  UTC, so it reads the same figure as cov-a's screenshot without the word.

**Item 3, unverified llama.cpp versions.** `LlamaVersions` (`Pages/ModelEditor.razor:3425`) reads
`LlamaCppEditing.ReportedRuntime`, as main's editor read the unfiltered runtime: a node with no verified version lists
its versions again, each "… · not verified" (`LlamaCppEditing.VersionLabel`, unchanged), and the default option says
"Node default (none verified)". The section's existing rule (an unverified version cannot be picked) is unchanged.
- Test: `ModelEditorLlamaCppTests.Settings_OnANodeWithNoVerifiedLlamaCpp_ListsItsVersionsAsNotVerified_AndKeepsTheModelsRuntimeAndDelivery`
  (Add model offers no llama.cpp there; Settings names llama.cpp "not available on pc-office", lists "b11476 · CUDA 13.4
  · node default · not verified" and "b11300 · CUDA 13.4 · not verified", and an unchanged save keeps `Delivery=Process`).
- Seen: `/models/fake-llamacpp/settings` (demo-pc, versions verified) lists "Node default (b7120)", "b7120 · node
  default", "b7050"; the demo has no node with an unverified llama.cpp, so the unverified case rests on the test.

**Item 4, Docker did not answer.** The agent reports every container runtime with `Available = up`, `up` being whether
Docker answered its probe (`Agent/AgentServiceCollectionExtensions.cs:909`, `:941`), and the master stores each report
in `LastCapabilities` (`NodeMonitor.cs:404`, `:427`). So "every container runtime reported, none available" means Docker
did not answer at the node's last report, and the sentence says exactly that.
- `PlacementNode.DockerDidNotAnswer`, `WaitsForDocker(kind)` and `DockerText` (`PlacementEditing.cs:68`, `:73`, `:78`):
  "Docker on <node> did not answer at its last report; runtimes in containers show again when it does."
- `RuntimePicker.razor`: Add model with nothing to offer shows a callout (`placement-runtime-none`, `:78`) with that
  sentence, or "<node> reports no runtime as available now." when it is not Docker, and "Pick another node, or wait for
  it."; when a native runtime is still offered, the sentence is in the hint (`placement-runtime-docker`, `:100`); the
  "runtime was cleared" callout adds it when the new node offers nothing. Settings keeps the model's own runtime named
  with "not available on <node>" (item 9) and its hint now gives Docker as the reason when that is the cause (`:47`).
- Test: `ModelEditorPartsCTests.RuntimePicker_C_WhenDockerDidNotAnswer_SaysSoInsteadOfAnEmptyList_AndSettingsKeepsTheModelsRuntime`.
- Not seen in a browser: the demo cannot make Docker stop answering on a fake node. Add model on `demo-pc` (Docker up)
  still offers vLLM, llama.cpp, SGLang, TensorFold and Basalt, with no Docker sentence (seen).

**Item 5, the ui-check job.** `.github/workflows/ci.yml` job `ui-check` only: `if:` starts with
`github.event_name == 'pull_request' &&` (`:140`; the fork rule kept), `timeout-minutes: 60` (`:142`, was 120). No other
job changed (`git diff` on the file: these two lines and a two-line comment above them). Still `runs-on: [self-hosted, windows,
mirbadllm-win]`. `tools/ui-check/README.md` "How CI runs the checks" says pull requests only and the 60 minutes.
Test: `DeployArtifactsTests.UiCheckJob_RunsOnTheWindowsRunner_…` checks both.

**Item 6, small.**
- `wwwroot/js/tour.js:20`: `BANNERS` is `[data-needs-action], .c-banner`. Every banner's root writes `c-ui c-banner
  c-banner--…` (Maintenance, Takeover, Recovery, the connection banner); `.maintenance-banner` and `.takeover-banner` are
  no class any markup writes (grep over `.razor`, `.cs`, `.css`, `.js`), so they were dropped rather than renamed.
  Test: `TourScriptTests.TheCard_SitsBesideItsElement_NeverOverABanner` (the selector, and neither old name in the
  script); `SystemMessagesTests` already checks each banner's root is a `c-banner`. Seen (full state, 1366 dark): the
  tour starts from Help with the Maintenance banner up and runs its nine steps over `/`, `/models`, `/nodes`, `/access`;
  the card overlaps no visible banner at any step (measured with bounding boxes).
- `Ui/ImageChangedCallout.razor:156`: `Dispose` cancels and disposes the `CancellationTokenSource`. The token is read
  once in the constructor (`_goneToken`), so a refresh still being followed after the page closed checks a token, not
  the disposed source. Test: `ImageChangedTests.LeavingThePage_CancelsAndDisposesTheTokenSource`.

## 3. What another package may rely on

- `LlamaCppEditing.ReportedRuntime(NodeCapabilities?)` and `ReportedRuntime(PlacementNode?)`: main's lookup, for any
  caller outside the console's "what can be added here" questions.
- `PlacementNode.DockerDidNotAnswer`, `WaitsForDocker(RuntimeKind)`, `DockerText`.
- Test ids: `placement-runtime-none`, `placement-runtime-docker`.
- `NodeStatusCache.LastContactText` no longer exists (cov-a's notes name it).

## 4. Browser checks (port 8093, `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin`)

- `check.py --only /,models/new,models/fake-llamacpp/settings,nodes,nodes/demo-old,nodes/demo-dark,models/fake-pinned/overview
  --no-others`: 0 problems on 7 routes (every tab and switch pressed, every dialog opened and closed with Esc). Heights
  at 1366: `/` 3.78x and `/nodes` 2.76x (the full state's 25 models and 10 nodes), `models/new` 1.46x,
  `models/fake-llamacpp/settings` 1.23x, `nodes/demo-old` 1.00x, `nodes/demo-dark` 1.13x, `models/fake-pinned/overview`
  1.23x; this package adds no block to any of them in this state.
- `contrast.py` on the same routes: 3,294 text nodes in two themes, 0 under the floor.
- `keys.py`: 186 of 186.
- Screenshots (1366 dark): `review-overview-1366.png`, `review-nodes-1366.png`, `review-node-offline-1366.png`
  (`demo-dark`), `review-editor-llamacpp-settings-1366.png`, `review-editor-add-llamacpp-1366.png`,
  `review-tour-1366.png`. No token or password on them.
- Not run: the calm fleet; widths 400 and 1920 by hand (check.py covers them on these routes).

## 5. For the lead

- Files outside this package's row, each small: `Components/ModelEditor/RuntimePicker.razor` (item 4's markup),
  `Components/Pages/NodeDetail.Data.cs` (`ReasonText`, item 2), the XC-09 rows of five coverage files, and the tests
  beside each.
- **Found, not changed (owner rule, beyond this review's items):** other MCP/API text on this branch differs from main,
  through earlier phases:
  - `mirbad_update_model`'s result and its audit line list `SettingChanges` labels, renamed for the editor (changes.md B
    20): "Parallel slots" is "Concurrent requests", "Max model len" is "Context per request", "KV cache dtype" is
    "KV cache type", "Container image" is "Image", "Basalt pack" is "Pack filename", and others
    (`SettingChanges.cs`, `LlamaCppEditing.RestartNeeded`, `MlxEditing.RestartNeeded`; `McpEndpointTests` asserts
    "Concurrent requests").
  - MCP refusals go through `FailureText` (`MirbadMcpTools.Refusal`, `Plain`; XC-05) instead of `ex.Message`.
  - `NodeStatusCache.Describe` (a node's "Last error", read by `/api/nodes` and fleet health) is plain words now
    ("demo-dark did not answer. The agent at … refused the connection. …"), where main printed the exception's text.
  If the rule covers these too, the console needs its own labels (for example a console-only copy of the change
  labels) and the backend goes back to main's text; that is a decision for the owner or the lead.
- No `c.css` rule wanted; no route to move; no demo state wanted (a "Docker down" node would let check.py see item 4).

## 6. Test totals

Build: 0 warnings, 0 errors. Last full run (308e3ab, the code of this package): 7,200 tests, 7,185 passed, 15 skipped,
0 failed (12 min 31 s). Against the base: 5 tests added (items 1, 3, 4, 6 and `ReasonText_…`), 1 removed (cov-a's test of
the removed `LastContactText`), 4 changed (`NodeMonitorTests`, `FleetStatusTests`, `TourScriptTests`, `UiCheckJob_…`).
