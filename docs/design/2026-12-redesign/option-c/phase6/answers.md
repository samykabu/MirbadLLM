# Phase 6, package answers: the owner's answers on phase 5 (model editor)

Branch `redesign/c-phase6-answers`, cut from `redesign/c-phase6` at 0e44e5e. Screens: Model settings
(`/models/{Id}/settings`) and Add model (`/models/new`). The fourth answer (Back and Forward in older browsers) needs
no work.

## 1. What the package is and its state

Done: the three answers are built, tested, and checked in the browser. The notes are current.

1. **Recipe image check (missed 3).** `RecipeFits` and the recipe's "Image" requirement line (B 23) now use one
   rule, `ModelEditor.RecipeImage(PlacementNode, DeploymentRecipe)`. It compares the image of the recipe's own runtime:
   - **vLLM:** the node's default vLLM image and its digest.
   - **llama.cpp in a container:** the node's default llama.cpp image and its digest.
   - **SGLang, NIM, TensorFold, and Basalt in a container:** a node keeps no default image for these runtimes, so the
     requirement is not met. The line reads "demo-dgx has no default image for SGLang: each SGLang model names its
     own."
   - **A native process:** this covers MLX always, and llama.cpp or Basalt where the node delivers them that way. There
     is no image, so the digest cannot be checked and the requirement is not met. The line reads "demo-pc runs
     llama.cpp as a native process: there is no image to check the recipe's digest sha256:aaaa… against."

   The refusal keeps the phase 5 pattern: "This recipe can't be applied here: <the line>."
2. **Compact Add model and llama.cpp Settings.** Every step of Add model and every tab of every runtime's Settings is
   within 1.25x at 1366 x 768 with the attention banner (heights in section 3). No field moved to another card, the
   parity fixtures are unchanged, and no driver changed.
3. **Each field's default in its hint (missed 4).** 60 hints on Model settings and Add model state a default. 58 of
   them gained it in this package; 2 llama.cpp hints already had one and were reworded. Per runtime:

   | Runtime | Hints that state a default | Gained | Reworded |
   |---|---|---|---|
   | vLLM | 16 | 16 | 0 |
   | llama.cpp | 15 | 13 | 2 (Batch, Micro-batch) |
   | MLX | 8 | 8 | 0 |
   | SGLang | 4 | 4 | 0 |
   | NIM | 3 | 3 | 0 |
   | TensorFold | 6 | 6 | 0 |
   | Basalt | 8 | 8 | 0 |

   The words are "Default X." for a value that MirbadLLM applies. Where nothing is sent and the runtime uses its own
   value, the words are "Empty: vLLM decides." (or llama.cpp, mlx-lm, Basalt). There are a few plain phrases:
   "Empty: never.", "Empty: the node's default image.", "Empty: the node's default.", "Empty: $oauthtoken.", "Empty: the
   GGUF's own."

Last full test run, on 3a19af7 (the later commits change the opened-from callout's shape, a GPU's UUID wrap, and add one
test): `dotnet build tests/MirbadLLM.UnitTests` gave 0 warnings and 0 errors. `dotnet test tests/MirbadLLM.UnitTests`
ran 6,875 tests: 6,861 passed, 14 skipped, 0 failed. The run on the final tree is in the report.

## 2. What another package may rely on

- `ModelEditor.RecipeImage(PlacementNode node, DeploymentRecipe recipe)` (internal static) returns `(bool Met, string
  Detail)`. It is the image rule of `RecipeFits` and of the B 23 line `recipe-need-image`.
- `ModelFieldDefaults` (in `ModelFieldHelp.cs`) is the source of every default sentence:
  - `ByRuntime[RuntimeKind][field data-testid]` holds the sentence for a field on a runtime.
  - `For(runtime, field)` returns that sentence, or null when the field has none on that runtime.
- `Components/ModelEditor/FieldDefault.razor` takes `Runtime` and `Field` and draws the sentence inside the field's
  hint, as `<span data-testid="<field>-default-hint">`. A new field that has a default gets an entry in
  `ModelFieldDefaults` and a `<FieldDefault>` in its hint. `ModelFieldDefaultsTests` then needs the expectation that
  rebuilds the sentence from code.
- `GgufPicker.RoomsBeside` (bool, option C): when the GPU rows with their free memory are on the same screen, a fit
  line names the GPU and the need only. Settings sets it on a fleet of several nodes when the node has separate GPUs.
- Every `data-testid` is unchanged. One testid suffix was taken: `field-image-default` already names the default image
  `<option>`, so default hints end in `-default-hint`.

## 3. Decisions and differences

### Heights

The document height is divided by 768 at 1366 x 768, dark theme, in `DEMO_STATES=attention,runtimes` with the
attention banner showing. Settings has each tab opened. Add model was walked step by step with a Playwright script: the
node is chosen from `?node=`, the runtime and the demo's checkpoint folder are picked, the name is typed, and Next is
pressed. Light gives the same heights: there are no font changes. `check.py` measured the first tab and step and agrees.

Settings (Where and what / How it runs / Server and lifecycle):

| Model | Before (0e44e5e) | After |
|---|---|---|
| vLLM (fake-vllm) | 1.10 / 1.00 / 1.00 | 1.10 / 1.08 / 1.00 |
| llama.cpp (fake-llamacpp) | **1.31** / 1.10 / **1.29** | 1.23 / 1.10 / 1.08 |
| MLX (fake-mlx) | 1.10 / 1.00 / 1.00 | 1.10 / 1.00 / 1.00 |
| SGLang (fake-sglang) | 1.15 / 1.00 / 1.00 | 1.15 / 1.00 / 1.00 |
| NIM (fake-nim) | 1.07 / 1.00 / 1.00 | 1.07 / 1.00 / 1.00 |
| TensorFold (fake-tensorfold) | 1.07 / 1.00 / 1.00 | 1.07 / 1.00 / 1.00 |
| Basalt (fake-basalt) | 1.17 / 1.00 / 1.00 | 1.17 / 1.09 / 1.00 |
| vLLM (fake-coder) | 1.06 / 1.00 / 1.00 | 1.06 / 1.03 / 1.00 |
| vLLM, Failed (fake-vision) | 1.18 / 1.06 / 1.00 | 1.18 / 1.15 / 1.00 |

Add model (Where / Checkpoint / Name and tags / Memory and context / Tuning / Review):

| Runtime | Before (0e44e5e) | After |
|---|---|---|
| First step, no node chosen | **1.28** | 1.17 |
| vLLM (demo-dgx) | 1.13 / 1.00 / 1.16 / 1.07 / 1.09 / 1.00 | 1.01 / 1.00 / 1.16 / 1.16 / 1.09 (1.24 with speculative decoding on) / 1.00 |
| llama.cpp (demo-pc) | **1.25** / 1.00 / 1.16 / **1.30** / **1.31** / 1.00 | 1.13 (1.23 with both GPUs ticked) / 1.00 / 1.16 / 1.17 / 1.20 / 1.00 |
| MLX (demo-mac) | 1.14 / 1.00 / 1.16 / **1.27** / 1.00 / 1.00 | 1.01 / 1.00 / 1.16 / 1.13 / 1.00 / 1.00 |
| SGLang (demo-dgx) | 1.13 / 1.00 / 1.16 / 1.00 / 1.06 / 1.00 | 1.01 / 1.00 / 1.16 / 1.00 / 1.06 (1.20 with speculative decoding on) / 1.00 |
| NIM (demo-dgx) | 1.13 / — / 1.08 / 1.00 / 1.00 / 1.00 | 1.01 / — / 1.08 / 1.00 / 1.00 / 1.00 |
| TensorFold (demo-dgx) | 1.13 / 1.00 / 1.08 / 1.00 / 1.06 / 1.00 | 1.01 / 1.00 / 1.08 / 1.00 / 1.06 (1.17 with speculative decoding on) / 1.00 |
| Basalt (demo-pc) | **1.28** / 1.00 / 1.08 / 1.00 / 1.00 / 1.00 | 1.15 / 1.00 / 1.08 / 1.06 / 1.00 / 1.00 |

Notes on the measurements:

- "Before" is the base image, so the banner is the same in both columns.
- The highest heights after the change are:
  - Add model vLLM Tuning with speculative decoding on: 1.24.
  - llama.cpp Where with both GPUs of demo-pc ticked, opened from the node: 1.23.
  - llama.cpp Settings Where and what: 1.23.
- vLLM Tuning with speculative decoding on was not measured on the base. Once the hints were added, it measured 1.36,
  and the last two changes in "How it fits" bring it to 1.24.
- At 1920 x 1080 every route is 1.00x. At 400 px, check.py found no sideways scroll and no clipping.

### How it fits

KIT rule 1 allows wider use of the width, shorter text and merged duplicate figures. Nothing is removed and no field
leaves its card.

- **Add model, step 1:** the node cards sit in one row of up to five (`PlacementSection`; it was four).
- **Add model, Start and stop:** the fields are in two columns. The card is wider there than on Settings' Server tab,
  which keeps one column.
- **The "On request" hint** gives the sentence of the model's own runtime:
  - llama.cpp and MLX: "Suits llama.cpp and MLX."
  - vLLM, SGLang and NIM: "<runtime> takes 2–5 minutes to start, so a client waiting for it may time out first."
  - TensorFold and Basalt keep the whole text.
- **llama.cpp "A save refuses":**
  - The groups run on as one paragraph, where before there was one line per group. Every group and reason stays.
  - Each flag is `c-nowrap`, so it never breaks at its own hyphens.
- **llama.cpp Settings, Source:** the GGUF fit lines name the GPU and the need ("GPU 0: the GGUF estimate needs 8.5
  GiB · fits"). The free memory and reserve of each GPU are already in the Placement card's GPU rows on the same tab
  (KIT rule 4). Add model's Checkpoint step keeps the long line, because no GPU rows are beside it there.
- **The GGUF file hint** is shorter: "In the model folder. Read header fills layers, context and pooling."
- **vLLM speculative decoding:** Draft model path and Advanced speculative keys share a row.
- **The vLLM Extra args hint** is shorter. It still names every field a flag moves into: "A flag with a field of its
  own (…) moves to it on save, so vLLM gets it once."
- **The "You came from …" callout** of Add model opened from a node is one line, a title with no body. The same words
  are kept.
- **A GPU's short UUID** (`GPU-0000…00`) never breaks.

### Defaults

The sentences are taken from the code that applies each value:

- `ModelDefinition`: budget 36 GiB, context 262,144, 16 requests, KV fp8, parsers, prefix caching on.
- `LlamaCppSettings` and `LlamaCppArgsBuilder`: context 32,768, 4 slots, 999 GPU layers, `-fa auto`, and no
  `-ctk`/`-ctv`/`-t`/`-b`/`-ub`/`--pooling`/`--chat-template`/`--reasoning` for an empty field.
- `MlxSettings` and `MlxArgsBuilder`: context 8,192, 4 requests, prompt cache 0.5 GiB, and no
  `--kv-bits`/`--max-tokens`/`--num-draft-tokens`.
- `TensorFoldArgs`: auto is sent as fp8.
- `BasaltArgs`: no `--kv`/`--short-read`/`--vision` for the defaults.
- `LaunchSpecBuilder`: `DefaultImage` and `ResolveExecutableVersion` give the node's default image or version.
- The editor's own values for a new model:
  - TensorFold: 4 slots and fp8.
  - Basalt: context 8,192, 1 slot, KV auto.
  - Speculative depth 1.
  - The registry username `$oauthtoken` when empty.

Which fields state no default, and why:

- Names, ids, paths, sources and tags: there is no value to default to.
- Lists that are empty until filled: environment, secret variables, extra args, compilation keys, chat template
  arguments, extra checkpoints.
- Values the runtime requires: a container runtime's image, NIM's digest, SGLang's and TensorFold's speculative
  algorithm.
- Switches that are off for a new model: the switch shows its own state. The llama.cpp Dimensions switch is the
  exception: it is on by default for an embedding model, and its hint says so.
- The memory budget of llama.cpp and MLX: a new model takes the estimate, and the hint already compares the budget
  with the estimate.
- Draft fields that already said "Empty: off".

Where a hint shows only in one case, the default shows in that case:

- Batch: only for a chat model.
- Micro-batch: the chat case. For an embedding model the hint already gives the size sent.
- Mamba cache mode: only for a hybrid checkpoint.
- MLX Draft tokens: only with a draft folder.
- Concurrent requests on MLX: not shown under a quantized KV cache, where the field is off with its reason.

Left as they were, for the owner: some placeholders and option labels state a number that the runtime applies on its
own, not MirbadLLM:

- llama.cpp Batch "Default (2048)", Micro-batch "Default (512)", and KV "Default (f16)".
- MLX "Default (512)" and "Default (3)".
- Basalt Short read "64".

The hints say that the runtime decides. Neither text contradicts the other.

### The recipe rule

`DeploymentRecipe.Parse` accepts only vLLM and llama.cpp recipes (`DeploymentRecipe.cs:24`). A recipe file or a
portal recipe for SGLang, NIM, TensorFold, Basalt or MLX is therefore refused before the image check, with "Not read:
the file is not a Model Almanac recipe this version can apply." The per-runtime rule for those five runtimes is reached
only through code (`ModelEditorRecipeImageTests`).

One behaviour changes in practice: a llama.cpp recipe on a node that runs llama.cpp as a native process is now
refused. Before, it passed when the node's unused default llama.cpp image had the digest. A recipe is made only from a
llama.cpp model in a container (`DeploymentRecipe.From`), so its digest pins a container image.

## 4. Coverage

- **missed.md section 3, item 3:** met.
  - Tests: `ModelEditorRecipeImageTests` (6 tests, 8 cases), one per runtime.
  - Test: `ModelEditorNewCTests.ALlamaCppRecipe_OnANativeLlamaCppNode_ListsAndRefusesTheImage_InThePhase5Pattern`
    covers the B 23 line and the refusal words.
- **missed.md section 3, item 4 (defaults):** met.
  - `ModelFieldDefaultsTests`, one test per runtime: each sentence is rebuilt from the settings records and the
    builders, and the table's fields are pinned.
  - `ModelEditorSaveParityTests.Defaults_Settings_DrawEachFieldsDefaultInItsHint` (7 runtimes): drawn on Settings.
  - `ModelEditorSaveParityTests.Defaults_AddModel_DrawEachFieldsDefault_AndANewModelStartsAtIt` (7 runtimes): drawn on
    Add model, and the value a new model starts with is the one the hint states.
  - `ModelEditorSaveParityTests.Defaults_RegistryUsername_LeftEmpty_IsSavedAsTheHintSays` (4 runtimes).
  - Seen in the browser at 1366 dark: vLLM, llama.cpp and MLX hints on Settings and Add model.
  - The limits and messages of item 4 were done in phase 5 (`EditModel`) and are unchanged.
- **BUILD-PHASE5 section 8:**
  - "RecipeFits reads the llama.cpp image" (missed 3): done.
  - "defaults written into each field's hint" (missed 4): done.
  - "Add model and llama.cpp Settings over 1.25x only when the attention banner shows": done; heights in section 3.
- **`phase5/fields.md` stays true.** No field changed card or tab, and every `data-testid` is kept. Checked by
  `ModelFieldHelpTests`, which passes.
- **`ModelEditorSaveParityTests` pass.**
  - `git diff 0e44e5e -- tests/MirbadLLM.UnitTests/Web/Fixtures` is empty.
  - `ModelEditorSaveParityTests.cs` is unchanged. The new tests sit in a new partial file,
    `ModelEditorSaveParityTests.Defaults.cs`, which uses the class's host, seeds and drivers and no fixture.
- **Changed tests:**
  - `ModelEditorApplyTests.OnDemandSettings_AreSaved_AndNeedNoRestart` now expects the vLLM sentence of the On request
    hint.
  - `ModelEditorPartsCTests.GgufPicker_C_WithTheGpuRowsBeside_NamesTheGpuAndTheNeedOnly` is new.

## 5. For the lead when integrating

- **No lead-owned file is changed.** That covers `c.css`, `tools/ui-check/*`, `Layout/*`, the shared `Ui` parts and
  `routes.json`. `c-nowrap` already exists in `c.css`.
- **The files changed** are all owned by this package, with their tests:
  - `Pages/ModelEditor.razor`
  - `Components/ModelEditor/` `FieldDefault.razor` (new), `GgufPicker`, `GpuPicker`, `LlamaCppSection`, `MlxSection`
    and `PlacementSection`
  - `ModelFieldHelp.cs`
- **Checks run on this branch's final image**, port 8093, `DEMO_STATES=attention,runtimes`:
  - `check.py --only` the ten routes of the task `--no-others`: 0 problems.

    A run while the full test suite loaded the machine reported 4 "dead" dialog findings on fake-coder and fake-vision
    (Restart, Move and Unplace opened nothing, and Esc did not close Unplace). fake-vision also measured 768 px there
    against 904 px when quiet. Those dialogs are not this package's, and a rerun on a quiet machine gave 0 problems.
  - `contrast.py`, same routes: 2,806 text nodes, 0 under the floor.
  - `keys.py`: 186 of 186.
  - `leave.py --route /models/fake-llamacpp/settings --field "[data-testid=field-served-name]" --dialog
    settings-leave`: 0 problems. From Git Bash, run it with `MSYS_NO_PATHCONV=1`, or the route is rewritten into a
    Windows path.
- **Screenshots**, 1366 dark with the attention banner:
  - `answers-add-model-1366.png`: Add model's first step, 1.17x.
  - `answers-llamacpp-settings-1366.png`: llama.cpp Settings, Where and what, 1.23x.
- **Not checked:**
  - A real recipe of a non-vLLM runtime: `Parse` refuses it.
  - A Vulkan node.
  - An embedding llama.cpp model in the browser: tests only, as in phase 5.
  - The light theme by eye: `check.py` and `contrast.py` covered it.
  - Add model's later steps at 400 px by eye: the first step was checked by `check.py`.
