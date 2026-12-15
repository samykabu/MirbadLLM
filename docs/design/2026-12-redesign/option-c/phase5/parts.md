# Phase 5 package: parts (the model editor's own components, wave 2)

## 1. What it is and where it stands

The model editor's components now draw option C inside `CPage` or `CScope`, through the cascading `UiKit`. Anywhere
else they draw the markup they drew before. `Pages/ModelEditor.razor` is untouched, so `/models/new` and Settings look
as they did. The settings package (wave 2) and Add model (wave 3) place the C forms.

- **Help on every field (new 9, MO-13).** `ModelFieldHelp.ByField` maps every data-testid of `phase5/fields.md` to a
  What / Why / Example entry. That covers the container fields, the Basalt fields, the identity extras and the
  per-row patterns such as `node-option-<id>` and `placement-gpus-budget-<slot>`. The ten built-in tag descriptions
  are in the help of Tags. A unit test reads `fields.md` and fails on any id without help.
- **No installation wording (B 30).** No help text, hint or label of these parts names the DGX, the GB10, spike S1,
  "this box" or a card model. The classic llama.cpp estimate hint changed too: it now reads "An estimate: measured
  starts on CUDA used up to 18 % less." A unit test checks every help text for these words.
- **One name per setting (B 20).** The five shared settings are Context per request, Concurrent requests, KV cache
  type, Memory budget and Speculative decoding (`SettingNames`). The runtime's flag is the hint (`SettingNames.Flag`).
  The change lists use them on every runtime: `SettingChanges`, `LlamaCppEditing.RestartNeeded` and
  `MlxEditing.RestartNeeded`.
- **Switches (new 6).** On/off fields are `EditorSwitch`: a check box with `role="switch"`. That includes keep-serving
  and the llama.cpp and MLX auto-start.
- **Per-GPU budgets (new 10)** are inputs on the GPU rows of `GpuPicker`.
- **Runtime picker (D-26, MO-15, new 13, B 21).**
  - Before a node is chosen: a table of the seven runtimes, with what each loads and the nodes that run each.
  - With a node: that node's runtimes as cards. vLLM is a card only when the node reports it. The hint names the
    nodes that run the others.
  - On Settings: the fixed runtime and the node's other runtimes.
  - A node change that clears the runtime: a callout that says so and names the new node's runtimes (`ClearedFrom`).
- **Fit check next to Memory budget.** `FitCheck` is its own component. `PlacementSection ShowFit="false"` leaves it to
  the page.
- **A field that does not apply is off with its reason (new 7).** Examples: llama.cpp batch for an embedding model,
  MLX concurrency with a quantized KV cache, MLX draft tokens without a draft folder, GPUs that cannot join tensor
  parallel.

Checks, on the last code commit of the branch:

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors.
- `dotnet test tests/MirbadLLM.UnitTests`: 6,725 tests, 6,712 passed, 0 failed, 13 skipped (baseline 6,640 with 13
  skipped).
  `ModelEditorSaveParityTests` (24) pass with the fixtures unchanged.
- New tests:
  - `Web/ModelEditorPartsCTests.cs` (22): bUnit, option C forms with the cascading `UiKit.C`, and the old forms where
    shared code changed.
  - `Web/ModelFieldHelpTests.cs`: help for every `fields.md` id, all three parts, no installation words, the tag
    descriptions, one help per shared setting.
  - `Web/SettingNamesTests.cs`: the names in the change lists of every runtime and the flags.
- Browser, demo on 8093 with `DEMO_STATES=runtimes`:
  - Old editor at 1366 dark, after against before (`phase5/demo-*-1366.png` from the demo package). Same page heights:
    llama.cpp 4,767, MLX 3,644, vLLM 3,888, Basalt 3,287 px. Pixel differences:
    - Add model: 6 pixels, a 3 × 6 px spot at the right edge (x 1340, y 327).
    - Basalt: none.
    - vLLM: 13 pixels, a thin strip at the right edge (x 1334 to 1342, y 877 to 930).
    - llama.cpp: the estimate hint, the B 30 change.
    - MLX: the version select. It shows the stored 0.30.1 where the before shot showed "Node default". The classic
      MLX markup has no line removed (`git diff -w`), so this is the demo's timing.
  - Shots: `phase5/parts-new-1366.png`, `parts-llamacpp-settings-1366.png`, `parts-mlx-settings-1366.png`,
    `parts-vllm-settings-1366.png`, `parts-basalt-settings-1366.png`.
  - `check.py --only models/fake-coder/overview` (MoveModelDialog, RecipeTargetReport): 0 problems.
  - `contrast.py --only models/fake-coder/overview --no-others`: 0 under the floor.
  - `keys.py`: 186 of 186.
  - `/dev/kit` was not used. Adding the editor parts there needs page state (a form, nodes, fits) the kit page does not
    have. bUnit covers the C forms instead.

## 2. What other packages may rely on

Every component keeps its parameters and testids. Added parameters are marked **new**. All take
`[CascadingParameter] UiKit Kit`.

### `SettingNames` (`src/MirbadLLM.Web/SettingNames.cs`)

- Constants `ContextPerRequest`, `ConcurrentRequests`, `KvCacheType`, `MemoryBudget`, `SpeculativeDecoding`, and the
  list `Unified`.
- `Flag(RuntimeKind, setting)` gives the runtime's flag for the hint, or null:

| Setting | vLLM | llama.cpp | MLX | SGLang | TensorFold | Basalt |
|---|---|---|---|---|---|---|
| Context per request | `--max-model-len` | `-c` (context × slots) | none (not enforced) | none | `--context` | `--max-context` |
| Concurrent requests | `--max-num-seqs` | `-np` | `--decode-concurrency` | none | `--parallel` | `--max-running` |
| KV cache type | `--kv-cache-dtype` | `-ctk / -ctv` | `--kv-bits` | none | `--kv-cache` | `--kv` |
| Memory budget | `--gpu-memory-utilization` | none | none | none | none | none |
| Speculative decoding | `--speculative-config` | `-md` | `--draft-model` | `--speculative-algorithm` | `--drafter` | none |

This is what `SettingNames.Flag` returns today; "none" means null, so the field shows no flag. NIM has none. SGLang
returns only its speculative flag: the SGLang memory card's own hints (`--mem-fraction-static`) stay on the page.

- Use the constants for the page's own labels: the vLLM, SGLang, TensorFold and Basalt memory cards, and Speculative
  decoding.
- The change-list labels follow the same names. Container fields read "Image", "Image digest" and "Extra args". The
  Basalt ones read "Pack filename", "Short read" and "Image input". "Compilation config" is now "Other
  compilation-config keys".

### `ModelFieldHelp`

- Every old member is kept. `MaxModelLen`, `MaxNumSeqs` and `KvCacheDtype` are now the same texts as
  `ContextPerRequest`, `ConcurrentRequests` and `KvCacheType`.
- New members: `SourceFolder`, `RecipeFile`, `ReasoningEffort`, `AlmanacFamily`, `AdvertisedContext`,
  `ContextPerRequest`, `ConcurrentRequests`, `KvCacheType`, `TensorFoldKv`, `ContainerEnv`, `SecretEnv`,
  `RegistryToken`, `RegistryUsername`, `BasaltPack`, `BasaltShortRead`, `BasaltVision`, `BasaltKv`.
- `ByField`: data-testid to help, for every id of `fields.md`. Pattern ids use their `<…>` form as the key. The page
  can call `FieldHelp Help="@ModelFieldHelp.ByField["field-x"]"` for a field that has no member of its own.

### `FieldHelp`

- Old: `Label`, `For`, `Help`, `ShowLabel`, `Leading`.
- New: `Unit` (small text after the label), and the public `LabelId` (`{For}-label`).
- In C: `<label for id>` with the label, the unit and an (i) button (`info-toggle-{For}`, `popovertarget`). The
  `c-tip` popover (`info-panel-{For}`) holds "What it is", "Why it matters" and "Example". With `ShowLabel=false` or
  `Leading`, the label is a `span.c-lbl` and the control follows it. Groups use `aria-labelledby="{For}-label"`.

### `EditorSwitch` (new component)

- Parameters: `Id`, `TestId`, `Checked`, `CheckedChanged`, `Disabled`, `DescribedBy`, `ChildContent`.
- Draws `label.c-switch` (testid `{TestId}-switch`) around a check box with `role="switch"` (testid `TestId`). Drivers
  and forms keep calling `Change(bool)` on the check box.

### `FitCheck` (new component)

- Parameters: `NodeId`, `Fit` (`NodeFitResult?`), `BudgetTooSmall`, `TestId` (default `placement-fit`).
- Draws `div.c-fitcheck` with the tone and `data-fits` = true / false / unknown / too-small:
  - "Fits on X now."
  - "Does not fit on X right now. … You can still save it; starting asks you to confirm."
  - "No fresh reading from X. … checked again when the model starts."
  - The too-small text.
- Draws nothing without a fit.
- Place it under the budget field of the vLLM, SGLang, NIM, TensorFold and Basalt memory card. llama.cpp and MLX draw
  their own, with testid `memory-budget-fit`.

### `EditorCard` (new enum) and the runtime sections

`EditorCard { All, Memory, Tuning, Estimate, Server, AutoStart }`.

`LlamaCppSection`:
- Old: `Form`, `OnChanged`, `CpuOnly`, `Vulkan`, `Summary`, `Estimate`, `EstimateError`, `MemoryBudgetGiB` /
  `Changed`, `Fit`, `Versions`, `AutoStart` / `Changed`.
- New: `Part`, `Span` (card span; default 4, Server 6), `NodeId` (named in the fit check).
- In C, by `Part`:
  - Memory: "Memory and context", `llamacpp-memory`. Budget with "Use the estimate", context with the `-c` hint,
    concurrent with `-np`, GPU layers, KV keys and values, fit check.
  - Tuning: "llama.cpp tuning", `llamacpp-section`. Flash attention, threads, batch (off for embedding, with the
    reason), micro-batch, the Model kind switch, pooling and the dimensions switch, template, reasoning, Speculative
    decoding (`-md`).
  - Estimate: `llamacpp-estimate`. The table, or an empty state.
  - Server: "Server and image", `llamacpp-server`. Version, extra args with refusals, the allowed list.
  - AutoStart: the "With MirbadLLM" switch only (`field-llama-autostart`).
  - All: every card, with auto-start inside Server.

`MlxSection`:
- Old: `Form`, `OnChanged`, `Inspection`, `Estimate`, `MemoryBudgetGiB` / `Changed`, `Fit`, `Versions`,
  `AutoStart` / `Changed`.
- New: `Part`, `Span`, `NodeId`.
- In C, by `Part`:
  - Memory: `mlx-memory`. Budget and `mlx-use-estimate`. Context per request ("mlx_lm.server has no flag for it").
    Concurrent requests (`--decode-concurrency`; off with its reason under a quantized cache). KV cache type
    (`--kv-bits`). Prompt cache, default answer length, fit check.
  - Tuning: "MLX tuning", `mlx-section`. Template arguments, the Remote code switch with its warning naming the node,
    adapter folder, Speculative decoding, draft tokens (off until a draft folder is set).
  - Estimate: `mlx-estimate-card`. The table with the same cell testids, the formula, the no-KV note.
  - Server: `mlx-server`. Version, extra args, the allowed list.
  - AutoStart: `mlx-autostart`.

### `PlacementSection`

- Old: `Nodes`, `IsNew`, `NodeId` / `Changed`, `NodeMissing`, `GpuUuids` / `Changed`, `StoredGpus`, `NodeFits`,
  `Fit`, `KeepServing` / `Changed`, `Move`, `MovesAvailable`, `OnMove`, `OnUnplace`, `OnViewMove`, `Runtime` /
  `Changed`, `GpuBudgets` / `Changed`, `MemoryBudgetGiB`, `TensorSplit`, `BudgetTooSmall`.
- New:
  - `ShowFit` (default true; false when the page puts `FitCheck` by its budget).
  - `Bare` (no card: for a wizard step).
  - `Span` (default 4).
  - `ClearedRuntime` (passed to RuntimePicker's `ClearedFrom`).
  - `OpenedFrom` (MO-16: the node the wizard was opened from; shows `placement-opened-from` while it is the chosen
    one).
- Static helper: `Hardware(node)`.
- In C on Settings: the card "Placement" (`placement-section`).
  - Head actions, each with `aria-haspopup="dialog"`: Move… / Place on a node… (`move-button`), Unplace…
    (`unplace-button`), View progress (`view-move`), Start it….
  - Body: the node read-only (`placement-node`, `placement-node-id` linked to the node page, `placement-node-state`, or
    `placement-unplaced`), the move callouts, the fixed runtime, the GPUs (or `placement-gpus-none` /
    `placement-gpus-vulkan`), the keep-serving switch (`field-keep-serving`) and the fit check.
- In C for a new model: the nodes as cards.
  - `field-node` group of `button.c-ocard` with `aria-pressed`, testids `node-option-<id>`.
  - A node that refuses placement has `aria-disabled` and its reason in `why-node-<id>`.
  - Then `node-fit-hint`, the runtime cards and the GPUs.

### `RuntimePicker`

- Old: `Node`, `ShowWithoutNode`, `IsNew`, `Runtime` / `Changed`.
- New: `Nodes` (the fleet, for "runs on"), `ClearedFrom`.
- Static helpers:
  - `All`: the seven runtimes in order.
  - `OffersC(node, kind)`: D-26.
  - `ClearedBy(node, runtime)`: the runtime a node change clears, or null.
  - `Loads(kind, node)`.
- In C:
  - `placement-runtime-pending` with the table `placement-runtime-table` (rows `placement-runtime-row-<slug>`).
  - The cards `placement-runtime` (buttons `placement-runtime-<slug>`).
  - `placement-runtime-cleared`.
  - `placement-runtime-hint`.
  - On Settings: `<b data-testid="placement-runtime-<slug>">`.

### `GpuPicker`

- Parameters unchanged.
- In C: `div.c-me-gpus`. Each row is `{TestId}-option-{uuid}`, with its check box `{TestId}-check-{uuid}`, free
  memory, uuid and the reason when off.
- On a llama.cpp split the row ends with its budget input `{TestId}-budget-{slot}`. The sum hint and error keep
  `{TestId}-budgets` and `{TestId}-budgets-error`.

### `GgufPicker`

- Parameters unchanged.
- In C:
  - Variants: a `c-tbl` with a radio per row (`gguf-variant-<slug>-radio`) and the fit per GPU
    (`gguf-variant-<slug>-fit`).
  - Projectors: radios.
  - Folder shape: the GGUF file field with "Read header" (`gguf-read-button`), `gguf-error` as a callout, the header
    as `c-kv`.

MoveModelDialog, UnplaceModelDialog and RecipeTargetReport are unchanged in this package. They were already C on the
model overview, and `check.py` passes there.

## 3. Decisions and differences from the design

- **Switches stay check boxes.** The design draws `.c-switch` as a button. A check box with `role="switch"` keeps
  forms, keyboard and the parity drivers (`Change(bool)`) working. c.css got a small rule for it (section 5).
- **Node and runtime choices are buttons with `aria-pressed`**, as in the design and the other C pages, where the old
  form had a select or radios. The parity tests run on the old page, so they are unaffected. Wave 3's driver must
  click instead of choosing (section 5).
- **D-26 applies in option C only.** The classic picker still always offers vLLM, because the old page relies on it.
  In C, a node that reports no runtime offers vLLM. This is `PlacementNode.RuntimeKinds`' existing default for agents
  older than runtime reporting.
- **Help is generic.** Labels and hints name the node. Help texts name no installation.
- **Help opens as a native popover**, with no script. It closes on Esc or an outside click.
- **MLX concurrency is disabled** under a quantized KV cache, with the reason. mlx-lm then serves one request at a
  time, and the estimate already counts one. The saved value is not changed.
- **llama.cpp "Embedding mode"** is the switch "Model kind" (chat / embedding) in the change list, as in the design.
- **Two shared editing files changed slightly** for B 20 and B 30 (labels and help examples only):
  `LlamaCppEditing.cs` and `MlxEditing.cs`. No rule changed.

## 4. Coverage

`_src/cov/25-model-editor.tsv` rows that concern these components, by the row's line number:

- **8–18** (node choice, Vulkan note, fit line, runtime picker, GPUs with budgets and missing GPUs): C forms in
  PlacementSection, RuntimePicker, GpuPicker and FitCheck. Row 11 ("only vLLM and llama.cpp before a node") is
  replaced by the seven-runtime table (MO-15). Row 13 ("vLLM always offered") is replaced by D-26.
- **26, 27, 55, 56, 58** (GGUF variants, projectors, GGUF file and header): GgufPicker's C form.
- **34–37, 153–170, 177–189** (llama.cpp and MLX memory, estimate, tuning, server fields): the C cards of
  LlamaCppSection and MlxSection, under the unified names. Rows 155, 178, 179 and 180 ("Parallel slots", "Context
  size", "Parallel requests", "KV cache bits") are now Concurrent requests, Context per request and KV cache type.
- **43** (every field's info button): FieldHelp's C form, and `ByField` for every id.
- **44–47, 99, 100, 108, 144–146, 171, 190, 208, 217, 237** (Where step, Placement card, move callouts, keep-serving
  on every runtime): PlacementSection's C form. Keep-serving is a switch.
- **140** (auto-start): the llama.cpp and MLX switches. The page's own switch for the other runtimes belongs to the
  settings package.
- **269** (the Apply dialog and restart list use a third set of names): fixed by `SettingNames` in the three change
  lists.
- **104, 105** (move and unplace dialogs): unchanged, already C.

`_src/findings/25-model-editor.tsv`:

- **MO-13**: help on every field, done in the parts and `ByField`. The page must pass the help to its own fields.
- **MO-14**: switches. Keep-serving is done here; "Start when the controller boots" is done for llama.cpp and MLX here
  and is the page's job for the rest.
- **MO-15**: done in RuntimePicker.
- **MO-16**: `OpenedFrom` on PlacementSection. Wave 3 sets it.
- **D-26**: done in C (`OffersC`).
- MO-08 to MO-12 and D-10 are the page's.

`_src/findings/00-cross.tsv`:

- **XC-02** (one name per setting, the flag as the hint): done for these parts and the change lists. The page must use
  `SettingNames` for its own labels.
- **XC-06** (a disabled control shows its reason): every control these parts disable has its reason next to it.
- **XC-09** (one field pattern, one stylesheet): the parts use c.css classes only. Their `.razor.css` additions are
  layout only: `.c-me-gpus`, `.c-me-gpu`, `.c-me-meta` and `.c-me-fits`.
- **XC-11** (no table scrolls sideways): the estimate and variant tables are `c-tbl` with units in the header. Seen
  only in bUnit, because the C forms are not on a route yet.

## 5. For the lead

1. **c.css, two additions** (lead-owned file), both marked "Product addition, phase 5":
   - The check box switch: `.c-switch:has(> input)`, `.c-switch > input`, `input:checked + i`, `input:focus-visible
     + i` and the disabled state. Placed after `.c-switch[aria-checked=true] i::after`.
   - The popover help: `.c-help > .c-tip[popover]` with `:popover-open`, the `@supports (position-anchor)` block, and
     `.c-tip b` and `b + span`. Placed after `.c-help--r > .c-tip`.
2. **Outside the file list:** `LlamaCppEditing.cs` and `MlxEditing.cs` changed their change-list labels and three help
   examples (B 20, B 30). Their tests (`ModelEditorLlamaCppTests`, `ModelEditorMlxTests`, `SettingChangesTests`) now
   expect the new labels.
3. **B 21 needs the page.** When the node changes, Add model calls `RuntimePicker.ClearedBy(newNode, runtime)` and
   passes the result to `PlacementSection ClearedRuntime`. It clears it again when a runtime is picked.
4. **Wave 3 driver.** In C, node and runtime are `button.c-ocard` (`node-option-<id>`,
   `placement-runtime-<slug>`), so the WizardDriver clicks them. GPUs, switches, GGUF variants and projectors stay
   inputs.
5. **Settings package.** Place `PlacementSection ShowFit="false"` with a `FitCheck` under the budget field.
   `LlamaCppSection` and `MlxSection` take `Part` for the cards of "How it runs" and `Part=AutoStart` for the "Start
   and stop" card. Use `SettingNames` for the vLLM, SGLang, TensorFold and Basalt labels.
6. **The shared names reach the MCP tools too.** `mirbad_update_model` lists its changes through `SettingChanges`, so
   an agent now reads "Concurrent requests" and "Extra args" there. `McpEndpointTests` and
   `ContainerRuntimeArgsParserTests` expect the new labels. The tuning candidates ("Max num seqs 32") are not change
   lists and keep their names.
7. **Five markup snapshots re-recorded.** `ModelEditorVllmSnapshotTests` compares the old vLLM editor with
   `tests/MirbadLLM.UnitTests/Web/Fixtures/editor-vllm-*.html`. Only help texts changed (new 9, B 30): ignoring
   whitespace, every changed line is a `<dd>` of a help panel. They were re-recorded with `MIRBADLLM_RECORD_MN226=1`.
   The save-parity fixtures are untouched.
8. `ModelFieldHelpTests` reads `phase5/fields.md`. A field added to the editor needs a row there and an entry in
   `ByField`.
