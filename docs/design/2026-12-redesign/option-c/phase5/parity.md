# Phase 5, package parity (wave 1)

## 1. What the package is, and its state

The package is the safety net for the editor rebuild (BUILD-PHASE5 section 3, contracts 1 and 2). It has three parts:

- `data-testid`s on every editor field that had none;
- save-parity tests, with fixtures recorded on the old editor;
- the first form of `phase5/fields.md`.

State: done.

- `tests/MirbadLLM.UnitTests/Web/ModelEditorSaveParityTests.cs` has 24 tests, all green on the old editor: 3 runs in a
  row, then once inside the whole project.
- 17 fixtures are in `tests/MirbadLLM.UnitTests/Web/Fixtures/ModelEditorParity/`.
- `fields.md` has 245 numbered lines, 12 extra fields and 12 saved members that have no field.

Not done here: no browser check. The brief does not ask for one; the tests are the evidence.

## 2. What other packages may rely on

**Field `data-testid`s.** Every field keeps the `data-testid` it has today. `fields.md` lists each one with its
`file:line`.

The ones this package added (attributes only, no other change):

- `field-recipe-file`, `field-reasoning-effort`, `field-almanac-family`, `field-advertised-context`;
- `extra-source-revision-<n>`, `extra-source-patterns-<n>`;
- `field-memory-budget` and `field-autostart` in the container section;
- `field-basalt-pack`, `-context`, `-slots`, `-kv`, `-short-read`, `-vision`;
- `field-tensorfold-context`, `-slots`, `-kv`;
- `field-speculative-num-tokens` and `field-autostart` in the vLLM sections.

The same testid can sit in two places: `field-memory-budget`, `field-image`, `field-image-digest`,
`field-extra-args`, `field-autostart` and the `field-speculative-*` ids. Only one of each is drawn for a given
runtime. The tests rely on that.

**The drivers.** These are the only places that know how to reach a field. Waves 2 and 3 change the drivers, never a
fixture.

- `SettingsDriver.Reach(testId)` does nothing today, because Settings is one long form. In the rebuild it must open
  the tab that holds the field.
- `WizardDriver.Reach(testId)` finds the step of the field and walks there:
  - It reads the step from the nearest `[data-wizard-step]` ancestor.
  - It moves forward with `wizard-next` and back with `wizard-step-<key>`.
  - It reads the current step from `[data-testid^='wizard-step-'][aria-current=step]`.
  - `Save()` goes to `review` first.
- The rebuild must keep these hooks, or change `WizardDriver` to match:
  - `data-wizard-step` on each step's section;
  - `wizard-step-<key>` with `aria-current="step"`;
  - `wizard-next`, `wizard-next-hint` and `save-error`;
  - the `form` element that Save submits.
- `EditorDriver.Set` decides how to send a value:
  - It sends an input event when the element has only an `oninput` handler. Otherwise it sends a change event.
  - It fails when the field is inside a `[hidden]` ancestor.

**Re-recording.** `PARITY_RECORD=1 dotnet test --filter ModelEditorSaveParityTests` writes the fixtures into the
source tree. Fixtures may be re-recorded only on the old editor (commit `111c4a0` or earlier).

## 3. Decisions, and differences from the brief

**The host.**

- The test host is a three-node fleet with no agent:
  - `dgx`;
  - `pc`, with two discrete GPUs and every runtime except MLX;
  - `mac`, which is unified and runs MLX.
- With more than one node, the Placement section draws for every runtime. That includes the keep-serving switch and
  the GPU picker.
- Every seeded model is stopped, so Save never opens the Apply dialog.

**How the tests compare.** The saved `ModelDefinition` is compared as indented JSON with LF line ends, so a failure points at
the line of the field that differs.

**The no-change test.** The seed of the no-change test (`Full`) turns on every switch and fills every optional
setting of the runtime. It also carries three members that have no field: `InstallRecipeId`, `HostMemoryBudgetGiB`
and llama.cpp `SplitMode`. All 7 runtimes write the seed back unchanged.

**Normalised values.** Only the recipe id. Applying a recipe sets the id and folder to `recipe-` plus a new GUID. The
test replaces it with `recipe-<generated>`. Nothing else in the fixtures depends on time or chance.

**Fixtures on CI.** The fixtures are copied to the test output by `<None Update="Web\Fixtures\ModelEditorParity\*.json"
CopyToOutputDirectory="PreserveNewest" />` in the test `.csproj`. The tests read them from `AppContext.BaseDirectory`,
so they work on Linux and on Windows.

**Fields the tests do not drive, and why:**

- Access token (new row N10). It is not saved; it goes only to the download request. An existing test covers it:
  `ModelEditorTests.Download_SendsThePickedSavedTokensValue_AndNeverRendersIt`.
- Mamba cache mode in Add model (N38). It draws only for a hybrid checkpoint, and the test checkpoint is not hybrid.
  Settings drives it.
- Buttons that only fill a field the tests type directly: `tag-add-suggested`, `use-estimate`, `mlx-use-estimate`,
  `gguf-read-button` and `set-piecewise`.
- `field-gguf-variant`, the vLLM GGUF repo select.
- The llama.cpp template file-name input. The tests pick a built-in template by name.

**What the old editor does today.** These are recorded as they are. Nothing was fixed.

- `RecipeFits` (`Pages/ModelEditor.razor:1406-1412`): for any recipe that is not vLLM, it compares the node's
  llama.cpp default image and digest. Only a vLLM recipe is tested (`new-vllm-recipe.json`), so the fixtures do not
  pin this. The rebuild should keep the behaviour and the lead should decide whether to fix it. I found this by
  reading the code; no test drives it.
- llama.cpp: when Embedding is on, the Batch input is disabled, but the value typed before stays saved (`BatchSize`
  is 1024 with `Embedding` true in `settings-llamacpp.json`).
- TensorFold saves no speculative token count (it is always 0). With `dspark` it also drops the draft path. The editor
  does not call `TensorFoldArgs.Problem`.
- Environment variables are saved in the order they are typed, and the textarea shows them sorted (read in the
  code: `ContainerEditing.Parse` and `Format`).
- The registry login host is taken from the image (`docker.io`, `nvcr.io`, `ghcr.io`). The registry token field is
  free text; the design draws a select.
- On a llama.cpp, MLX or container model, the vLLM members (`KvCacheDtype`, `MaxModelLen`, `MaxNumSeqs`,
  `EnablePrefixCaching`) keep their stored or default values. TensorFold and Basalt reuse three of them for their
  context, slots and KV fields.

**The design versus the editor today.** The TSVs name GPUs only for llama.cpp, but every runtime on a node with
separate GPUs has the GPU picker. Basalt's Short read and Image input fields are in neither file. Both are listed as
extra fields in `fields.md`.

## 4. Coverage

This package holds the rows of the form "every field … saves".

- `_src/cov/25-model-editor.tsv` rows 44-91 (Add model fields) and 108-253 (Settings fields), together 194 rows.
  - Met for every row whose field saves a value. `fields.md` names the test for each row.
  - Not met for row 53, Access token, which saves nothing. The existing test above covers it.
  - Partly met for the Add model Mamba row. Settings covers it, Add model does not.
  - Checked by `ModelEditorSaveParityTests`.
- Row 42, "Add model saves and navigates": partly. This package checks the save; the navigation is not checked here.
- Row 101, "Save changes" for a model that is not running: partly. The tests save stopped models. The Apply dialog and
  the blocked-restart notice are out of scope for this package.
- Rows 254-258 (effort only for four runtimes, Mamba only for hybrids, digest only with an image, Basalt container
  fields, TensorFold dspark): read in the code. The tests drive only the fields each runtime shows, and the driver
  fails on a hidden field.
- Findings MO-09 to MO-15 concern the rebuilt screens. They are not this package's.

## 5. For the lead when integrating

- Wave 2 and 3 packages change `SettingsDriver.Reach` and `WizardDriver` in `ModelEditorSaveParityTests.cs`. They
  never change a fixture. A fixture diff in a later package means a field saves something else.
- The five vLLM editor snapshots (`Web/Fixtures/editor-vllm-*.html`) were re-recorded with `MIRBADLLM_RECORD_MN226=1`.
  Their diff is only the added `data-testid` attributes.
- Decide on the `RecipeFits` defect in section 3. It is kept as it is.
- `fields.md`: the "Rebuilt place" and "Checked" columns are for waves 2 and 3. Rows with "none" in the test column
  (X5, X6, X9, X10, X12) have no save to check. They only need a place.
