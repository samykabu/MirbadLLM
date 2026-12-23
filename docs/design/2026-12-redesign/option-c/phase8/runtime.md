# Phase 8, package runtime: runtime fields, Image changed, available runtimes

Branch `redesign/c-phase8-runtime`, worktree `work/c-p8-runtime`, preview port 8092. Items 1, 2, 3, 4 and 9 of
`build-phase8.md`, and the demo state `imagepin`.

## 1. State

Done. Base totals (b8a2251 plus the first editor edits, before any test change): 7138 tests, 7123 passed, 15 skipped,
0 failed. Last full run (1cacd8b): 7164 tests, 7149 passed, 15 skipped, 0 failed; after it only the callout's wrap
rule changed (its tests and the scoped-CSS tests pass).

- **Item 1, Basalt reasoning effort and draft depth.** Settings and Add model (How it runs › Memory and context, the
  Basalt branch; wizard step Memory). "Basalt reasoning effort" is a select (Template default, none, low, medium, high,
  xhigh, max); "Draft depth" a number in tokens (0 to 16; 0 or 1 turns drafting off). Hint under each with the default in
  words (`ModelFieldDefaults`). When the node's Basalt is older than 0.10.0 (image tag or native version) or a native
  agent lacks `basalt.effortAndSpec`, `BasaltArgs.VersionProblem` gives the reason and both fields are off with
  "Off: <reason>". A value already stored on such a node keeps the control, with the refusal beside it, so it can be
  cleared. Draft depth outside 0 to 16 is refused beside the field. Save runs `BasaltArgs.Problem` and these checks; a
  backend refusal that names either flag points at the field (`PointRefusal`). The "Not on this form yet (phase 8)"
  lines are gone. Both are restart changes (`SettingChanges` already named them).
- **Item 2, Thinking off sends.** Identity card (Where and what tab; wizard step Name and tags), shown only where
  `ReasoningEffort.TakesTopLevelEffort` (vLLM, llama.cpp, SGLang, Basalt): "The switch" (default) or "Lowest effort".
  The hint says "Applies at once, no restart." The change is listed by `ModelEditor.AppliesNow`, never by
  `SettingChanges.AllRestartNeeded`, so the save bar and the Apply dialog do not ask for a restart for it alone. On the
  other runtimes the stored value is kept on save (`Draft` keeps the baseline's).
- **Item 3, the image pin and Image changed.** The pin shows read-only under the image (Server and lifecycle tab,
  container runtimes): the id, and "Set by the last recipe image refresh; not typed. …" or, once the image is changed,
  "Dropped on save: the pin belongs to <image>." (the editor already drops it then). "Image changed" shows on the model
  header (a badge beside the state, linking the Overview), on the Overview (a callout with the start refusal's own
  words and the button "Refresh the recipe image"), on the Models list (a line under the state with the next step; a
  stopped model with a changed image is grouped under Needs attention) and in the attention list (`AttentionKind.Image`,
  "<name> needs its recipe image refreshed", one action "Refresh the recipe image" to the model's Overview; Needs you and
  Activity print it through `AttentionWords`). The refresh is a `ConfirmDialog` that calls
  `MoveService.RefreshRecipeImageAsync(modelId, actor, ct)` as the MCP tool does, with the same audit line
  (`agent.imagePull`, Accepted, "Console recipe image refresh <op> of <image>", only when the call submitted), the actor
  from `AdminCallers.ResolveAsync`. Never on load; a refusal stays in the dialog; a toast says it was sent; the progress
  and the end come from `GetRecipeImageRefreshAsync` every 2 s into a `ResultLine`.
- **Item 4, muse_glimmer.** Offered in the vLLM reasoning parser list (test).
- **Item 9, runtimes a node reports as not available.** `PlacementNode.RuntimeKinds` lists only available runtimes (vLLM
  when the node reports none at all); `PlacementNode.Unavailable(kind)` is new. `LlamaCppEditing.Runtime` and
  `MlxEditing.Runtime` return only an available runtime, the process one first. On Settings the model's own runtime
  stays named with "not available on <node>" and a sentence in the hint. A move to such a node is refused with
  "<node> reports <runtime> as not available, …" (short form "<runtime> not available").
- **Item 5, save parity.** "Save without a change" seeds carry the new values (Thinking off Lowest effort on the four
  runtimes, Basalt effort medium and depth 4, a pinned image id on every runtime with a container). "Every field" tests
  set Thinking off (Lowest effort) and Basalt effort high, depth 8 through their data-testids. The fixtures gained
  exactly `"ThinkingOff": "lowestEffort"` (settings-/new- of vllm, llamacpp, sglang, basalt) and
  `"ReasoningEffort": "high", "SpecDepth": 8` (settings-basalt, new-basalt), **written by hand**: main's editor cannot
  type these fields. The new editor's save matches them.
- **Demo state `imagepin`.** The fake agent's Docker Engine lists `DevFakeRuntime:Images` (tag and id); demo-dgx lists
  `lmsysorg/sglang:v0.5.4` on an id other than the pin of the stopped SGLang model `fake-pinned`
  (`deploy/demo/imagepin/fake-pinned.json`, POST then PUT; the POST drops a pin of a model new on its node, the PUT keeps
  it). Its refresh is refused in words (not installed from a recipe), so check.py's dialog pass changes nothing.

## 2. What another package may rely on

- `ImageChangedCallout` (`Components/Ui/ImageChangedCallout.razor`): `Model` (required), `Change` (`ImageChange?`).
  Draws nothing when `Change` is null and no refresh was followed. Test ids: `image-changed`, `image-changed-refusal`,
  `image-changed-refresh`, `image-refresh-dialog` (`-close`, `-refusal`), `confirm-image-refresh`,
  `image-refresh-consequence`, `image-refresh-result`. `ImageChangedCallout.PollEvery` (internal, tests).
- `ImageChangeWords.NextStep` ("Refresh the recipe image"), `ShortId(id)`, `Detail(change)`.
- `LaunchSpecBuilder.ImageChangedRefusal(model, nodeId, change)`: the start refusal's words, shared by the backend
  refusal and the callout.
- `AttentionKind.Image`; item `Reason` "Image changed", `Detail` "Pinned sha256:…, now sha256:…. A start is refused until
  the recipe image is refreshed.", test ids `needs-you-image-<id>`, `activity-item-image-<id>`.
- Test ids: `model-header-image-changed`, `models-image-changed-<id>`, `field-thinking-off` (+`-hint`),
  `field-basalt-reasoning-effort`, `field-basalt-spec-depth` (each with `-why` when off), `field-basalt-flags-error`,
  `field-pinned-image` (+`-hint`), `placement-runtime-unavailable`.
- `PlacementNode.Unavailable(RuntimeKind)`.
- `DevFakeRuntime:Images` (list of `{ Ref, Id }`, validated: a tag and a `sha256:` id).
- Demo: `DEMO_STATES=imagepin` adds `fake-pinned` (Overview `/models/fake-pinned/overview`).

## 3. Decisions, and where the build differs

- Label "Basalt reasoning effort", not "Reasoning effort": the router's "Reasoning effort" (default effort for chat
  requests) is another setting; Basalt does not show it (`CanConfigureEffort`), but one name per thing.
- The two Basalt flags sit in Memory and context with the other Basalt flags (How it runs). Thinking off sits under the
  reasoning effort it falls back to (Where and what).
- Off with a reason only when nothing is set; a stored value on a node that refuses it stays editable with the refusal
  beside it, so the operator can clear it (an off control could not be cleared).
- `AttentionKind.Image` is its own kind, so a failed model whose image changed is two items with their own keys
  (`@key (Kind, Id)`), and the shell counts (Serve, Operate, Evaluate) do not change. It comes after the model items.
- The header badge is a link to the Overview, where the next step and the refusal's words are; the badge does not open
  the dialog itself.
- A stopped model with a changed image is in the Models list's "Needs attention" group (it cannot start); a Ready one
  stays under Running (it still serves).
- The refresh's failure text does not print the operation's error: it can carry a transport exception's text (XC-05).
  It says the node's activity keeps the cause.
- Item 9: when a node reports runtimes but none is available (Docker down), it offers none, not vLLM by default.
- No pin is ever typed: the editor shows it, the refresh sets it.

## 4. Coverage

Rows of `_src/cov/*.tsv` my change touches (and so `phase5/coverage.md`'s same rows), and the phase 8 items.

| Row / item | State | How checked |
|---|---|---|
| 25 model-editor 13 "RuntimePicker: vLLM always offered; the other runtimes when the node reports them" | met (now: when the node reports them as available) | `PlacementEditorTests.RuntimeKinds_LeaveOut…`, `ModelEditorPartsCTests.RuntimePicker_C_*` |
| 25 model-editor 14 "RuntimePicker: hint per runtime …, '<node> also runs …'" | met; adds "not available on <node>" | read in the code; `ModelEditorPartsCTests.RuntimePicker_C_OnSettings_*` |
| 25 model-editor 45 "Add model · 1 Where: field Runtime" | met (available runtimes only) | `PlacementEditorTests.RuntimeKinds_LeaveOut…` |
| 25 model-editor 110 "… field Default reasoning effort for chat requests" | met, unchanged; Thinking off beside it | `ThinkingOff_IsOfferedOnlyWhere…` (7 runtimes), seen at 1366 dark |
| 25 model-editor 126 "vLLM · Parsers: field Reasoning parser" | met; muse_glimmer offered | `Vllm_ReasoningParserList_OffersMuseGlimmer` |
| 25 model-editor 203, 212, 232, 250 "… Server and image: field Image" | met; pinned image shown under it | `PinnedImage_IsShownReadOnly_…`, seen at 1366 dark |
| 25 model-editor 244 to 247 "Basalt · Memory and context: …" | met; joined by Basalt reasoning effort and Draft depth | `Basalt_*` tests, save parity, seen at 1366 dark |
| 20 serve 27 "Models: column State (badge …, Restart pending with Apply, …)" | met; adds "Image changed · Refresh the recipe image" | `ModelsPageTests.AChangedImage_IsSaidOnTheRow_…`, seen at 1366 dark |
| 20 serve 95 "Model header: chips …" (and the state area) | met; adds the Image changed badge | `ModelWorkspaceTests.Header_ImageChanged_*`, seen at 1366 dark |
| 10 shell-overview 15 "Fleet attention issue menu: Models (n) and Nodes (n)" | partly (shared with the shell): the attention list carries the Image item; the shell's own menus are the lead's | `ImageChangedTests.AChangedImage_IsItsOwnAttentionItem_…`, Needs you seen at 1366 dark |
| Item 1 Basalt effort and draft depth | met | `ModelEditorSaveParityTests.Basalt_*`, parity fixtures, `ModelFieldDefaultsTests` |
| Item 2 Thinking off sends | met | `ThinkingOff_*`, parity fixtures, `ModelFieldDefaultsTests` |
| Item 3 pin and Image changed, refresh | met | `ImageChangedTests` (real master and fake agents: confirm, audit line, pin, refusal, nothing on load or on cancel), `ModelWorkspaceTests.Overview_ImageChanged_*`, demo `imagepin` seen at 1366 dark |
| Item 4 muse_glimmer | met | `Vllm_ReasoningParserList_OffersMuseGlimmer` |
| Item 5 save parity | met (fixture keys written by hand) | `ModelEditorSaveParityTests` (all) |
| Item 9 available runtimes | met | `PlacementEditorTests.RuntimeKinds_LeaveOut…`, `PlacementRefusal_…` |

UI checks on the preview (port 8092):

- `DEMO_STATES=attention,runtimes,imagepin`: `check.py --only` `/`, `models`, `models/fake-pinned/overview`,
  `models/fake-pinned/settings`, `models/fake-basalt/settings`, `models/fake-sglang/settings`, `models/fake-vllm/settings`,
  `models/new`, `models/fake-coder/overview`. The first pass found one problem: at 400 px the refusal's image ids widened
  `/models/fake-pinned/overview` (550 px). Fixed (`ImageChangedCallout.razor.css`, the ids wrap); the route then passed,
  0 problems. `contrast.py` on the nine routes: 0 under the floor. `keys.py`: 186 of 186. After check.py's dialog pass
  (every dialog opened and closed with Esc) `fake-pinned` still had its pin and was still Stopped (read from `/api/status`).
- Calm fleet: `check.py --only` `/`, `models`, `models/fake-coder/overview`, `models/fake-coder/settings`,
  `models/fake-chat-small/settings`, `models/new`: 0 problems. `contrast.py` on them: 0 under the floor. `keys.py`: 186 of 186.
- Heights at 1366 (KIT rule 1): calm fleet `/` 1.16x, `models` 1.00x, `models/fake-coder/overview` 1.02x, settings 1.04x,
  `models/new` 1.06x. With the states: `models/fake-pinned/overview` 1.23x (the Image changed callout adds one block),
  settings 1.15x to 1.20x. `/` (2.61x) and `models` (2.26x) are long with the three states' many models and items;
  this package adds one row and one item there.

Screenshots (1366 dark, demo `attention,runtimes,imagepin`): `runtime-editor-basalt-1366.png`,
`runtime-editor-thinking-off-1366.png`, `runtime-editor-pinned-image-1366.png`, `runtime-model-image-changed-1366.png`,
`runtime-models-image-changed-1366.png`, `runtime-overview-needs-you-1366.png`.

## 5. For the lead

- Files outside the package's list, each small: `Components/Ui/ImageChangedCallout.razor` and `ImageChangeWords.cs`
  (new), `Components/Ui/FleetStatus.cs` and `AttentionWords.cs` (owned), `MlxEditing.cs` (one filter: Available, item 9),
  `Orchestration/Multinode/LaunchSpecBuilder.cs` (the refusal's words moved into `ImageChangedRefusal`, same text),
  `Agent/Fakes/DevFakeRuntime*.cs` (fake image list, Development only), `deploy/demo/demo.sh` and
  `deploy/demo/imagepin/fake-pinned.json`, `tools/ui-check/README.md` (one row for `imagepin`),
  `tests/.../Deploy/DeployArtifactsTests.Release.cs` (the state list), `tests/.../Web/ModelsPageTests.cs` (one test).
- No rule wanted in `c.css`. Long ids wrap through the component's own rules: `.c-ms-break` in `ModelEditor.razor.css`,
  `.c-ic-refusal` in `ImageChangedCallout.razor.css`.
- Routes: `/models/fake-pinned/overview` and `/models/fake-pinned/settings` exist only with `imagepin`; add them to
  `routes.json` if the CI job runs that state.
- Finding: `PUT /api/models/{id}` accepts a `container.pinnedImageId` the client sends (`AdminApiEndpoints.KeepPin` keeps
  the stored pin only when the body has none), although its comment says the pin is set by the master only. The demo
  uses this to make `fake-pinned`. If the API should refuse or ignore a sent pin, the demo needs another way (a
  hand-written store before the master starts).
- The MCP tool and the console write the same audit action; the detail starts "MCP …" or "Console …".
- Not checked: a real recipe refresh against a real node (never touched); a native Basalt process node in the browser
  (the demo has none; the agent-too-old reason goes through the same code as the version reason, covered by the backend
  tests of `BasaltArgs.VersionProblem`).
