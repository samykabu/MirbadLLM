# Phase 5: the coverage list

First form, written by the coverage package from the package notes of waves 1 and 2 (`parity.md`, `demo.md`,
`answers.md`, `settings.md`, `parts.md`, `fixes.md`, `integrate.md`); the lead finishes it when wave 3 (`new.md`,
Add model) is merged. Every row of the tables the phase brief names, its state, where it lives in the rebuilt page and
how it was checked: 269 rows of `_src/cov/25-model-editor.tsv`, 11 of `_src/findings/25-model-editor.tsv`, the five
rows of `_src/findings/00-cross.tsv` this phase counts (XC-02, XC-04, XC-05 and XC-08 name `model-settings`; XC-09 is
closed for phases 1 to 5 by the owner's answer 3), the 29 items of `changes.md` section 3 (B 16, B 19 to B 24, B 30,
D-10, D-26, New 1 to 19) and the 19 items of `missed.md` section 3.

None of the three files has a header line, so a row's number is its line number, as in phase 4. Which screen a row
belongs to comes from its design column (column 5): 181 Settings, 74 Add model, 14 both (`model-settings` and `model-new` anchors).

## Tally

States:

| Source | Rows | met | partly | not met | pending (new) | of which with a Settings part | placed, unchecked | not listed |
|---|---|---|---|---|---|---|---|---|
| `_src/cov/25-model-editor.tsv` | 269 | 174 | 1 | 0 | 88 | 14 | 6 | 0 |
| `_src/findings/25-model-editor.tsv` | 11 | 6 | 0 | 0 | 5 | 2 | 0 | 0 |
| `_src/findings/00-cross.tsv` (XC-02, 04, 05, 08, 09) | 5 | 0 | 4 | 0 | 1 | 1 | 0 | 0 |
| `changes.md` section 3 | 29 | 11 | 1 | 0 | 17 | 5 | 0 | 0 |
| `missed.md` section 3 | 19 | 5 | 1 | 0 | 10 | 5 | 1 | 2 |
| All | 333 | 196 | 7 | 0 | 121 | 27 | 7 | 2 |

How the rated rows were checked (every row except `pending (new)` and `not listed`; the strongest check a row has,
in this order: seen, browser check, test only, code only, no check):

| Source | Rated rows | seen | browser check | test only | code only | no check |
|---|---|---|---|---|---|---|
| `_src/cov/25-model-editor.tsv` | 181 | 15 | 145 | 15 | 1 | 5 |
| `_src/findings/25-model-editor.tsv` | 6 | 5 | 0 | 1 | 0 | 0 |
| `_src/findings/00-cross.tsv` (XC-02, 04, 05, 08, 09) | 4 | 1 | 0 | 2 | 0 | 1 |
| `changes.md` section 3 | 12 | 6 | 0 | 6 | 0 | 0 |
| `missed.md` section 3 | 7 | 1 | 0 | 5 | 0 | 1 |
| All | 210 | 28 | 145 | 29 | 1 | 7 |

- 146 of the cov rows are Settings field rows (108 to 253). Each was found drawn in its tab and card by the browser
  sweep of the `runtimes` demo at 1366 and is saved through the parity tests S/U, except Mamba cache mode (130),
  Pooling (167) and Dimensions (168), which rest on the parity tests only: no demo model draws them.
- Rows that rest on tests only, besides those three: 40, 98, 100 to 106, 259, 267, 269; D-10; XC-02, XC-04; B 16,
  B 20, D-10, New 4, New 11, New 19; missed 5, 6, 10, 11, 16; and the Settings part of row 39. On the code only: 28,
  and the Settings part of 256. No check: 9, 16, 257, 258, 266, XC-05, missed 13, and the moving half of row 100.
- Tests confirmed by this package: each named test was found in `tests/MirbadLLM.UnitTests` and read for what the
  cell claims; where a note named the wrong test or a test that asserts less, the cell says so. A filtered run of
  `ModelEditorSettingsTests`, `ModelEditorSaveParityTests`, `ModelEditorApplyTests`, `ModelFieldHelpTests`,
  `SettingNamesTests`, `ModelEditorPartsCTests`, `PlacementEditorTests` and `ModelEditorTests` on this tree
  (0edecd9): 168 passed, 0 failed. The parity fixtures are unchanged since the parity merge (f40b8cb).

## For the lead

1. **Row numbers.** `settings.md` and `integrate.md` number the rows of `_src/cov/25-model-editor.tsv` one below the
   line number (their "cov 42" is line 43, "cov 268" is line 269, "cov 107 to 252" are lines 108 to 253); `parts.md`,
   `parity.md`, `demo.md`, `answers.md` and phase 4 use the line number. This list uses the line number and moved
   their rows up by one. Every row then matches its text.
2. **Row 269 (and B 20, missed 11, the naming part of XC-02): the notes disagree.** parts: fixed (`SettingNames` in
   the three change lists). settings: partly, because the save bar said "Max num seqs" and "KV cache dtype"; that was
   before the parts merge: `SettingChanges.cs` has no old name left and `SettingNamesTests` (6 tests) asserts the
   shared names for every runtime. integrate: partly, because the tuning candidates keep their names ("Max num seqs
   32"), which is the Tune page, not a change list of this screen. Counted `partly` (the weaker word); the lead
   decides.
3. **Row 100, the moving callout.** settings rates the move-active and moved-not-started callouts met "by test
   (PlacementEditorTests)". Only moved-not-started is asserted on the editor (`MoveDialog_StartRefusedOnTheTarget_…`
   waits for `placement-move-error`). No test asserts `placement-move-active` on the editor (the `overview-move-active`
   asserts are the Overview's) and no note saw it. Kept `met` as the note says; the moving half has no check (missed
   16 rests on it too).
4. **Placed or kept, never checked** (counted `placed, unchecked`, not met): 9 (Vulkan note), 16 (missing GPU in the
   C form; a classic-form test exists), 28 (conflicting qualification, read in the code), 257 (Basalt as a native
   process), 258 (TensorFold dspark hides the draft path), 266 (the 5 s refresh; missed 13). The demo has no Vulkan
   node, missing GPU, conflicting model, native Basalt or dspark model; 266 could be seen with a move in progress.
5. **No note covers:** missed 4 (defaults and limits in each field's hint or help on Settings), missed 19 (the SGLang
   extra-args sample), the "suggested formula" hint of row 33 on Settings (the notes cover its fit lines), and
   XC-08's "each figure once" and paging.
6. **Cross findings.** XC-04 and XC-05 are met on Settings in the settings note, XC-08's height part in settings and
   integrate. They are counted `partly` by phase 4's rule (a cross finding met on this phase's screens only). XC-05
   names no check.
7. **missed 3** (`RecipeFits` reads the llama.cpp image for every recipe that is not vLLM): parity recorded it as it is
   and asks the lead to decide; still open, for the owner.
8. **Tests named wrongly in the notes** (the claim holds under another test): row 29, "single-node contexts in
   ModelEditorTests", is `PlacementEditorTests.SingleNode_ShowsTheNodeReadOnly_…`; row 33, "Fits right now" by
   `EditingAnExistingModel_AlwaysShowsTheFitCheck`, which only finds `memory-budget-fits`, while the words are
   asserted by `ModelEditorTests.RunningModel_CountsItsOwnBudgetAsFree`; row 40, "existing editor tests", are
   `ModelEditorTests.ExtraArgs_OwnedFlags_…` and `ExtraArgs_UnreadableOwnedFlag_…`. No test asserts the off lines
   `field-mamba-cache-mode-why`, `field-image-digest-why` or `settings-source-nim` (browser check or code, as the notes
   say).
9. **Later words used, not a disagreement:** settings rated row 43, MO-13, MO-14 and row 108 partly and measured
   MO-08 over 1.25x before the parts merge; integrate's state after the merge is used. answers rated row 96's leaving
   part partly before settings mounted `LeaveGuard` (tested). answers rated XC-09 partly before fixes closed the Served
   tile.
10. **Add model.** 74 cov rows belong to Add model only and 14 to both screens; with MO-13 to MO-16, D-26, B 21 to
    B 24, B 30, New 6 to 9, New 12 to 18, XC-09 and ten missed items they are `pending (new)`. Where a row has a
    Settings part, its cell says how that part was checked. Fill them from `phase5/new.md`. One thing found while
    reading: the `Id` field keeps a `[Required]` with no message of its own (row 60).

## How to read it

- `met`, `partly`, `not met` are the notes' words for what is built now. `pending (new)`: the row belongs to Add
  model (or to both screens) and no note has it yet. `placed, unchecked`: a note says the thing is in the page and
  that nobody checked it. `not listed`: no note has the row.
- A row of both screens is `pending (new)` until Add model is checked; its Settings part is in the cell and counted in
  "of which with a Settings part".
- "Seen" is the note's word: looked at in the `runtimes` demo at 1366 dark (settings on port 8092, integrate on 8092
  after the merge), unless a cell names another state or width. "Browser check": a Playwright sweep found the element
  drawn and visible with its tab open, without anyone looking at it. A cell's last bracket is the strongest check it
  has.
- Parity tests, as in `fields.md`: S = `ModelEditorSaveParityTests.Settings_EveryFieldGetsANewValue_SavesWhatTheOldEditorSaved`
  (fixture `settings-<runtime>.json`, recorded on the old editor), U = `Settings_SaveWithoutAChange_WritesTheSeededDefinitionBack`,
  N = `AddModel_FromAFolder_WithEveryInput_…` and the three other Add model tests. "fields.md N" is a row of that file.
- Where a row was in two notes, the cell names both; a later note's state after a merge wins over an earlier one
  (For the lead 9). Places of the llama.cpp and MLX rows are the ones integrate moved them to (`fields.md`).
- The design's anchor decides the screen column; settings and parts also wrote rows 9, 16 to 18, 28, 29, 34 to 38 and
  40 into Settings, where the design draws them.

## Coverage: _src/cov/25-model-editor.tsv

| # | Row | Screen | State | Where in the rebuilt page | How checked |
|---|---|---|---|---|---|
| 1 | Add model: header "Add model", back link "Models", subtitle that changes with … | Add model | pending (new) | Add model (wave 3) | — |
| 2 | Add model: save error callout with a details list, and save notice, at the … | Add model | pending (new) | Add model (wave 3) | changes.md new 18. |
| 3 | Add model: "Import a Model Almanac recipe" disclosure: file input, model name … | Add model | pending (new) | Add model (wave 3) | changes.md B 24. |
| 4 | Add model: stepper with label and hint, states current / done / todo / locked … | Add model | pending (new) | Add model (wave 3) | — |
| 5 | Add model: steps depend on the fleet and the runtime (Where absent on a … | Add model | pending (new) | Add model (wave 3) | — |
| 6 | Add model: sticky footer with Back or Cancel, "Step N of M", blocker text, … | Add model | pending (new) | Add model (wave 3) | changes.md new 15. |
| 7 | Add model: URL parameters ?source=download, ?node=<id> (nothing links with … | Add model | pending (new) | Add model (wave 3) | parts: `PlacementSection.OpenedFrom` built for MO-16; wave 3 sets it. |
| 8 | Step Placement: node select "Choose a node" with state text and fit word; … | Add model | pending (new) | Add model (wave 3) | parts: nodes as cards with the reason of a node that refuses (`ModelEditorPartsCTests.PlacementSection_C_ForANewModel_ShowsTheNodesAsCards_AndADrainingNodeSaysWhy`, bUnit; not on a route yet). |
| 9 | Step Placement: Vulkan note on Vulkan nodes | Settings | placed, unchecked | Where and what › Placement (`PlacementSection`, `placement-gpus-vulkan`) | settings: placed (parts); not checked: no Vulkan node in the demo. [no check] |
| 10 | Step Placement: fit line (fits / does not fit / budget below what this … | both | pending (new) | Settings: How it runs › the memory card, `FitCheck` under Memory budget | Settings part met: settings, integrate: seen ("Does not fit on demo-pc now" on vLLM, "Fits on demo-pc now" / "demo-mac" on llama.cpp and MLX); `PlacementEditorTests.Editor_OnSeveralNodes_…` asserts "Fits on pc-office" in `memory-budget-fit`, `ModelEditorTests.BudgetBelowWhatTheContextNeeds_WarnsBeforeStarting` the too-small line. Add model: row 262. [seen] |
| 11 | Step Placement: runtime picker before a node is picked shows only vLLM and … | Add model | pending (new) | Add model (wave 3) | Replaced by MO-15. parts: the seven-runtime table (`RuntimePicker_C_BeforeANode_ListsAllSevenRuntimes_…`, bUnit). |
| 12 | Step Runtime / GPUs on a one-node fleet: intro naming the node, … | Add model | pending (new) | Add model (wave 3) | — |
| 13 | RuntimePicker: vLLM always offered; the other runtimes when the node reports … | both | pending (new) | Settings: Where and what › Placement (runtime fixed) | Settings part met: settings: seen locked (fake-vision, fake-mlx); demo: each node reports its runtimes, seen; parts: "vLLM always offered" replaced by D-26 (`RuntimePicker_C_WithANode_OffersOnlyItsRuntimes_VllmOnlyWhenReported_…`, `RuntimePicker_C_OnSettings_ShowsTheFixedRuntime_…`, bUnit). Add model choice: wave 3. [seen] |
| 14 | RuntimePicker: hint per runtime (process or container, which node), "<node> … | both | pending (new) | Settings: Where and what › Placement | Settings part met: settings: seen ("demo-dgx also runs llama.cpp, SGLang and TensorFold. The runtime is chosen when a model is added."); demo: seen for the seven models (process hints on llama.cpp and MLX). [seen] |
| 15 | GpuPicker: checkbox per GPU with label, free GiB after reserve (or "— (no … | both | pending (new) | Settings: Where and what › Placement, GPU rows | Settings part met: settings, integrate: seen (free GiB after reserve, short UUID with the whole one as tooltip, 1366 and 400); `ModelEditorPartsCTests.GpuPicker_C_PutsEachGpusBudgetOnItsRow_ForALlamaCppSplit` asserts `GPU-aaaa…00` with the full UUID as title. The tensor-parallel reason: `PlacementEditorTests.GpuPicker_TensorParallelNeedsEqualGpus_…` (classic form). [seen] |
| 16 | GpuPicker: missing GPUs ("no longer on <node>… Untick it and pick another … | Settings | placed, unchecked | Where and what › Placement, GPU rows | settings: placed (parts); not checked: no GPU is missing in the demo. Not cited by a note: `PlacementEditorTests.GpuPicker_TensorParallelNeedsEqualGpus_AndAMissingGpuIsListed` asserts "no longer on pc-office" on the classic form, not the C one. [no check] |
| 17 | GpuPicker: llama.cpp with several GPUs, "Per-GPU budgets (GiB)" inputs with … | Settings | met | Where and what › Placement, an input on each GPU row | settings, integrate: seen (GPU 0 / GPU 1 inputs and the sum hint); `ModelEditorPartsCTests.GpuPicker_C_PutsEachGpusBudgetOnItsRow_ForALlamaCppSplit`. [seen] |
| 18 | GpuPicker: hint describing split mode or tensor parallel per runtime | Settings | met | Where and what › Placement | settings, integrate, demo: seen (`--split-mode layer --tensor-split 0.4,0.6` on fake-llamacpp, `--tensor-parallel-size 2` on fake-vllm). [seen] |
| 19 | Step Checkpoint: runtime-specific intro text | Add model | pending (new) | Add model (wave 3) | — |
| 20 | Step Checkpoint, folder mode: Folder select with placeholders "Folders … | Add model | pending (new) | Add model (wave 3) | — |
| 21 | Step Checkpoint, folder mode: "Detected: architecture, format, GiB weights, … | Add model | pending (new) | Add model (wave 3) | — |
| 22 | Step Checkpoint, download mode: "Inspect repo", inspect error, "Detected … | Add model | pending (new) | Add model (wave 3) | — |
| 23 | Step Checkpoint, download mode: llama.cpp GGUF variants table and projector … | Add model | pending (new) | Add model (wave 3) | parts: `GgufPicker` C variant table (`GgufPicker_C_ListsTheVariantsAsATableWithARadioEach_AndTheirFit`, bUnit). demo: the Hugging Face listing is out of the demo's reach. |
| 24 | Step Checkpoint: "Start download" (disabled until a node is chosen), progress … | Add model | pending (new) | Add model (wave 3) | — |
| 25 | Step Checkpoint: download failed (summary, "Full output" disclosure, "Retry … | Add model | pending (new) | Add model (wave 3) | changes.md new 16. |
| 26 | GgufPicker, repo mode: table Variant (radio) / Size / Parts / Fit per GPU, … | Add model | pending (new) | Add model (wave 3) | parts: as row 23 (bUnit only). |
| 27 | GgufPicker, folder mode: "GGUF file" select or text input, "Read header", … | both | pending (new) | Settings: Where and what › Source (llama.cpp, first field) | Settings part met: settings, integrate: seen (header as one hint line); `ModelEditorPartsCTests.GgufPicker_C_FolderShape_WritesTheHeaderAsOneLine_WithEachValueFindable`. [seen] |
| 28 | Step Name and tags: conflicting-qualification reason under the identity fields | Settings | placed, unchecked | Where and what › Identity and tags, under Tags | settings: placed, read in the code (`ModelEditor.razor` prints `qualification.Reason` as the hint); no demo model has a conflict. [code only] |
| 29 | Step Name and tags: Node as read-only text on a one-node fleet; RuntimePicker … | Settings | met | Where and what › Placement (one-node fleet: the page's own `settings-placement` card) | settings: Placement card seen on every runtime; the read-only node by test: `PlacementEditorTests.SingleNode_ShowsTheNodeReadOnly_…` asserts `field-node-readonly` on Settings and Add model (the note names "ModelEditorTests"). [seen] |
| 30 | Step Name and tags: Model path (hidden for NIM) | both | pending (new) | Settings: Where and what › Source | Settings part met: settings: browser check on six runtimes; NIM shows the off line `settings-source-nim` (browser check; no test). [browser check] |
| 31 | Step Name and tags: tags with "· suggested" marks, descriptions as tooltips, … | both | pending (new) | Settings: Where and what › Identity and tags | Settings part met: settings: switches, two columns, count line "N of 12, up to 24 characters each"; seen; `ModelEditorTests.Tags_ToggleAndCustomTags_AreSaved_…`, maxlength 24 in `ModelEditorSettingsTests.TheSaveBar_…`; parts: the ten descriptions in the help of Tags (`ModelFieldHelpTests.Tags_HelpCarriesTheTenBuiltInTagDescriptions`). [seen] |
| 32 | Step Name and tags: Source warning "No download source — this model can't be … | both | pending (new) | Settings: Where and what › Source | Settings part met: settings: seen (fake-vision). [seen] |
| 33 | vLLM Memory and context: suggested formula, "Too small for this context" … | both | pending (new) | Settings: How it runs › Memory and context | Settings part met for the fit lines: settings: "Won't fit / does not fit" seen; "Too small" by `ModelEditorTests.BudgetBelowWhatTheContextNeeds_…`; "Fits right now" is asserted by `ModelEditorTests.RunningModel_CountsItsOwnBudgetAsFree` (the note names `EditingAnExistingModel_AlwaysShowsTheFitCheck`, which only finds `memory-budget-fits`). The "suggested formula" hint: no note. [seen] |
| 34 | llama.cpp Memory: "Below/Above the estimate" and "Use the estimate"; Estimate … | Settings | met | How it runs › Memory and context, Estimate (llama.cpp) | settings, integrate: seen (1366 dark, 1920 light). [seen] |
| 35 | llama.cpp llama-server: version select with unverified versions disabled and … | Settings | met | Server and lifecycle › Server and image (llama.cpp), refused flags full width | settings, integrate: seen. [seen] |
| 36 | MLX Memory: budget with "Use estimate", fit, estimate and formula, note when … | Settings | met | How it runs › Memory and context, Estimate (MLX) | integrate: seen; settings: browser check. [seen] |
| 37 | MLX mlx_lm.server: mlx-lm version, Extra args with the allowed list and … | Settings | met | Server and lifecycle › Server and image (MLX) | settings, integrate: browser check; not looked at. [browser check] |
| 38 | Container runtimes: hints (budget is checked but the server sizes its own … | Settings | met | How it runs › Memory and context, Environment (containers) | settings: browser check on SGLang, NIM, TensorFold, Basalt; read in the code. [browser check] |
| 39 | vLLM Tuning: MTP advice callout with "Set PIECEWISE" | both | pending (new) | Settings: How it runs › Performance (vLLM) | Settings part met: test only, `ModelEditorApplyTests.Mtp_WithoutPiecewise_ShowsTheAdvisory_AndOneClickFixesIt` (asserts "FULL crashed in cuBLAS when it was measured.", no GB10, and Set PIECEWISE). Add model keeps the catalog's "on GB10" hint (settings 3; B 30). [test only] |
| 40 | vLLM Container: Extra args "On save, these move into their fields" list and … | Settings | met | Server and lifecycle › Server and image (vLLM) | settings: kept; not in the browser (no demo model has such args); "existing editor tests", which are `ModelEditorTests.ExtraArgs_OwnedFlags_AreListedLive_AndMovedIntoTheirFieldsOnSave` and `ExtraArgs_UnreadableOwnedFlag_IsShown_AndBlocksTheSave`. [test only] |
| 41 | Step Review: rows with an Edit button each (Where, Checkpoint, Name, Memory, … | Add model | pending (new) | Add model (wave 3) | — |
| 42 | Step Review: "Add model" saves and navigates to /?added=<id> (the Overview of … | Add model | pending (new) | Add model (wave 3) | parity: partly (the save is checked, the navigation is not). changes.md new 17. |
| 43 | Every field's info button: popover with title, "What it is", "Why it … | both | pending (new) | Settings: every field's label | Settings part met: integrate (settings said partly before the merge): every field the sweep found has a help button; Tab, Enter, Esc on llama.cpp and MLX at 1366; texts in `ModelFieldHelp` (`ModelFieldHelpTests`, 5 tests, among them every `fields.md` id has help). [seen] |
| 44 | Add model · 1 Where: field "Node" (choice of nodes with state and free … | Add model | pending (new) | Add model › 1 Where (wave 3) | parts: nodes as cards (bUnit). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 45 | Add model · 1 Where: field "Runtime" (choice of the runtimes the chosen node … | Add model | pending (new) | Add model › 1 Where (wave 3) | parts: MO-15, D-26 (bUnit); demo: the three nodes report different sets (read in the code). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 46 | Add model · 1 Where: field "GPUs" (checkbox per GPU (a node with separate … | Add model | pending (new) | Add model › 1 Where (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 47 | Add model · 1 Where: field "Keep serving during benchmarks and tuning … | Add model | pending (new) | Add model › 1 Where (wave 3) | parts: `EditorSwitch` (MO-14). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 48 | Add model · 2 Checkpoint: field "Checkpoint source" (choice: folder, … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 49 | Add model · 2 Checkpoint: field "Folder" (select of the node's folders … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 50 | Add model · 2 Checkpoint: field "Repo id" (text, required; default and … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 51 | Add model · 2 Checkpoint: field "Revision" (text; default and limits: empty = … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 52 | Add model · 2 Checkpoint: field "Folder" (text; default and limits: from the … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 53 | Add model · 2 Checkpoint: field "Access token" (select of saved tokens; … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: not met on the old editor (the token is not saved); `ModelEditorTests.Download_SendsThePickedSavedTokensValue_AndNeverRendersIt` covers it. |
| 54 | Add model · 2 Checkpoint: field "Allow patterns" (text; default and limits: … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 55 | Add model · 2 Checkpoint: field "GGUF variant of the repo" (radio per variant … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parts: `GgufPicker` C (bUnit). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 56 | Add model · 2 Checkpoint: field "Vision projector (mmproj)" (radio (shown … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parts: `GgufPicker` C (bUnit). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 57 | Add model · 2 Checkpoint: field "Folder on node-b" (select of the node's … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 58 | Add model · 2 Checkpoint: field "GGUF file" (select (or text) + Read header; … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 59 | Add model · 2 Checkpoint: field "Recipe file" (file (.json, up to 8,192 … | Add model | pending (new) | Add model › 2 Checkpoint (wave 3) | changes.md B 24. parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 60 | Add model · 3 Name and tags: field "Id" (text, required; default and limits: … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | `Id` keeps a `[Required]` without a message of its own (read in the code; missed 5 does not name it). parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 61 | Add model · 3 Name and tags: field "Served name" (text, required; default and … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 62 | Add model · 3 Name and tags: field "Default reasoning effort for chat … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 63 | Add model · 3 Name and tags: field "Almanac model family (optional)" (text; … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 64 | Add model · 3 Name and tags: field "Advertised maximum context in tokens (if … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 65 | Add model · 3 Name and tags: field "Source: Repo id, Revision, Allow … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 66 | Add model · 3 Name and tags: field "Tags" (10 built-in toggles, custom tags, … | Add model | pending (new) | Add model › 3 Name and tags (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 67 | Add model · 4 Memory and context: field "Memory budget" (number; default and … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 68 | Add model · 4 Memory and context: field "Max model len" (select of presets + … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 69 | Add model · 4 Memory and context: field "Max num seqs" (select of presets + … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 70 | Add model · 4 Memory and context: field "Max batched tokens" (select; default … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 71 | Add model · 4 Memory and context: field "KV cache dtype" (select; default and … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 72 | Add model · 4 Memory and context: field "Quantization" (select; default and … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 73 | Add model · 4 Memory and context: field "Start when a request names it" … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 74 | Add model · 4 Memory and context: field "Stop after idle (minutes)" (number; … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 75 | Add model · 4 Memory and context: field "May be stopped to make room" … | Add model | pending (new) | Add model › 4 Memory and context (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 76 | Add model · 5 Tuning: field "Tool call parser" (select; default and limits: … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 77 | Add model · 5 Tuning: field "Reasoning parser" (select; default and limits: … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 78 | Add model · 5 Tuning: field "CUDA graph mode" (select; default and limits: … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 79 | Add model · 5 Tuning: field "Prefix caching" (select; default and limits: On) | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 80 | Add model · 5 Tuning: field "Async scheduling" (select; default and limits: … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 81 | Add model · 5 Tuning: field "Mamba cache mode" (select, on for hybrid … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: partly (not driven in Add model; Settings drives it). |
| 82 | Add model · 5 Tuning: field "Other compilation-config keys" (text (JSON … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 83 | Add model · 5 Tuning: field "Speculative decoding" (switch; default and … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 84 | Add model · 5 Tuning: field "Method" (select (speculative on); default and … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 85 | Add model · 5 Tuning: field "Num speculative tokens" (number (speculative … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 86 | Add model · 5 Tuning: field "Draft model path" (text (speculative on); … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 87 | Add model · 5 Tuning: field "Advanced speculative keys" (text (JSON object, … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 88 | Add model · 5 Tuning: field "Image override" (select; default and limits: the … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 89 | Add model · 5 Tuning: field "Image digest" (text, on with an image override; … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 90 | Add model · 5 Tuning: field "Extra args" (textarea, one per line; default and … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 91 | Add model · 5 Tuning: field "Start when the controller boots / Start … | Add model | pending (new) | Add model › 5 Tuning (wave 3) | parity: N tests drive it on the old editor (`fields.md` Add model rows). |
| 92 | Model settings: ModelHeader with the Settings tab current | Settings | met | Page head, `ModelHeader Current="settings"` | settings: seen. [seen] |
| 93 | Model settings: lede "Every setting is a <runtime> launch argument… Saving … | Settings | met | Tab bar, right end (`editor-lede`) | settings: seen; `ModelEditorLlamaCppTests` and `ModelEditorMlxTests` assert the lede's words. [seen] |
| 94 | Model settings: save error (with details) and save notice at the top of the … | Settings | met | Save bar (`data-state` refused, held) | settings: seen (refused); `ModelEditorSettingsTests.ARefusedSave_…`, `ModelEditorApplyTests.RunningModel_JobActiveOnIt_SavesButStaysOnThePage_WithTheDeferredRestartNotice`. [seen] |
| 95 | Model settings: one long form with all sections visible (Placement, Identity, … | Settings | met | Three tabs: Where and what, How it runs, Server and lifecycle | settings: seen; `ModelEditorSettingsTests.TheAddressHash_OpensItsTab`; integrate: arrow keys move between tabs. [seen] |
| 96 | Model settings: sticky footer "Save changes" and "Cancel" (to the model … | Settings | met | Save bar, drawn only with something to say; `LeaveGuard` | settings: seen; `ModelEditorSettingsTests.TheSaveBar_…`, `LeavingWithChanges_AsksTheQuestion_AndTheYesLeaves`; `leave.py` 0 problems (settings on fake-vllm, integrate on fake-llamacpp). answers rated its leaving part partly before settings mounted the part. [seen] |
| 97 | Model settings: danger zone "Delete this model" with "Delete model…" … | Settings | met | Server and lifecycle › Delete card | settings: seen; `ModelEditorTests.DeleteButtonDisabledWhileModelIsRunning` (asserts the button is off; its reason was seen, not asserted). [seen] |
| 98 | Model settings: not-found state "No model called "<id>"" with "Add model" and … | Settings | met | Not-found state (`editor-not-found`) | settings: test only, `ModelEditorSettingsTests.AnUnknownModel_SaysSo_WithBothWaysOut`. [test only] |
| 99 | Model settings, Placement: node read-only with "Move to another node…" / … | Settings | met | Where and what › Placement, head actions | settings: seen; `PlacementEditorTests.Editor_OnSeveralNodes_…` (node, Move…, Unplace). [seen] |
| 100 | Model settings, Placement: move-active callout with "View progress"; … | Settings | met | Where and what › Placement, callouts | settings: by test (PlacementEditorTests). Moved-but-not-started: `MoveDialog_StartRefusedOnTheTarget_…` waits for `placement-move-error` on the editor. Moving (`placement-move-active`): no test on the editor and not seen (see For the lead). [test only] |
| 101 | Save changes: validation errors at the top; a job holds the model → notice … | Settings | met | Save bar (saved, held lines); Save stays on Settings | settings: test only, `ModelEditorApplyTests.StoppedModel_JustSaves`, `OnlyAutoStartChanged_JustSaves`, `RunningModel_JobActiveOnIt_…`; parity: partly (it saves stopped models only). [test only] |
| 102 | Save refusals from the server: the model was deleted meanwhile, its placement … | Settings | met | Save bar, refused, "tab › field" | settings: test only, `ModelEditorMultinodeTests` ("Where and what › Node"), `PlacementEditorTests.Save_OfAHeldModelsGpuChange_NamesTheHolder_AndChangesNothing`. [test only] |
| 103 | Delete model…: confirm dialog "Delete <id>?" naming the folder and the image, … | Settings | met | Delete card; then Models with a toast | settings: test only, `ModelEditorTests.Delete_AsksInAnInAppDialog_ThenDeletes` (Models, toast "Old deleted"), `Delete_OfAModelHeldByAJob_SaysSo_AndKeepsTheModel` (refusal in `danger-zone`); the demo cannot hold a model. [test only] |
| 104 | Move dialog (setup, progress, start anyway, errors) | Settings | met | Placement card › Move… (parts' dialog) | settings: kept; test only, `PlacementEditorTests.MoveDialog_*` (7 tests). [test only] |
| 105 | Unplace dialog "Unplace <name>?" | Settings | met | Placement card › Unplace… (parts' dialog) | settings: kept; test only, `PlacementEditorTests.Unplace_OfARunningModel_…` (`unplace-dialog-refusal`), `Unplace_ClearsThePlacement_…`. [test only] |
| 106 | Apply changes dialog "Apply changes now?" with the list "Label: old → new", … | Settings | met | Apply dialog, unchanged | settings: test only, `ModelEditorApplyTests.RunningModel_RestartNeedingChange_ShowsTheApplyDialog_WithOldToNew`, `RestartNow_RestartsTheModel`. [test only] |
| 107 | Delete dialog | Settings | met | The page's `ConfirmDialog` (danger) | settings: `check.py` opened the page's dialogs at 1366 and closed them with Esc; `ModelEditorTests.Delete_AsksInAnInAppDialog_ThenDeletes`. [browser check] |
| 108 | vLLM · Placement: field "Keep serving during benchmarks and tuning … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). Was partly in settings (a checkbox); integrate: now the parts' `EditorSwitch`, seen on llama.cpp and fake-vision. [seen] |
| 109 | All runtimes · Identity and tags: field "Served name" (text, required; … | Settings | met | Where and what › Identity and tags | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 2, 40, 74, 102, 129, 146, 174). [browser check] |
| 110 | vLLM, llama.cpp, MLX and SGLang · Identity and tags: field "Default reasoning … | Settings | met | Where and what › Identity and tags | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 3, 41, 75, 103). [browser check] |
| 111 | All runtimes · Identity and tags: field "Almanac model family (optional)" … | Settings | met | Where and what › Identity and tags | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 4, 42, 76, 104, 130, 147, 175). [browser check] |
| 112 | All runtimes · Identity and tags: field "Advertised maximum context in tokens … | Settings | met | Where and what › Identity and tags | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 5, 43, 77, 105, 131, 148, 176). [browser check] |
| 113 | All runtimes · Identity and tags: field "Tags" (10 built-in toggles, custom … | Settings | met | Where and what › Identity and tags | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 6, 44, 78, 106, 132, 149, 177). [browser check] |
| 114 | vLLM · Source: field "Repo id" (text; default and limits: empty; owner/name) | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 115 | vLLM · Source: field "Revision" (text; default and limits: empty = default … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 116 | vLLM · Source: field "Allow patterns" (text; default and limits: empty = the … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 117 | vLLM · Source: field "Model path" (text, required; default and limits: filled … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 118 | vLLM · Source: field "Extra checkpoints" (rows of Repo id, Folder, Revision, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 119 | vLLM · Memory and context: field "Memory budget" (number; default and limits: … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). [browser check] |
| 120 | vLLM · Memory and context: field "Max model len" (select of presets + Custom… … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 13, 52, 85, 156, 185). [browser check] |
| 121 | vLLM · Memory and context: field "Max num seqs" (select of presets + Custom… … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 14, 53, 86, 157, 186). [browser check] |
| 122 | vLLM · Memory and context: field "Max batched tokens" (select; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 15). [browser check] |
| 123 | vLLM · Memory and context: field "KV cache dtype" (select; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 16, 87, 158, 187). [browser check] |
| 124 | vLLM · Memory and context: field "Quantization" (select; default and limits: … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 17). [browser check] |
| 125 | vLLM · Parsers: field "Tool call parser" (select; default and limits: … | Settings | met | How it runs › Parsers | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 18). [browser check] |
| 126 | vLLM · Parsers: field "Reasoning parser" (select; default and limits: qwen3 … | Settings | met | How it runs › Parsers | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 19). [browser check] |
| 127 | vLLM · Performance: field "CUDA graph mode" (select; default and limits: vLLM … | Settings | met | How it runs › Performance | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 20). [browser check] |
| 128 | vLLM · Performance: field "Prefix caching" (select; default and limits: On) | Settings | met | How it runs › Performance | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 21). [browser check] |
| 129 | vLLM · Performance: field "Async scheduling" (select; default and limits: … | Settings | met | How it runs › Performance | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 22). [browser check] |
| 130 | vLLM · Performance: field "Mamba cache mode" (select, on for hybrid … | Settings | met | How it runs › Performance | settings, integrate: parity S/U only; no demo model draws it (fields.md 23). [test only] |
| 131 | vLLM · Performance: field "Other compilation-config keys" (text (JSON … | Settings | met | How it runs › Performance | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 24). [browser check] |
| 132 | vLLM · Speculative decoding: field "Speculative decoding" (switch; default … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 25, 115, 161). [browser check] |
| 133 | vLLM · Speculative decoding: field "Method" (select; default and limits: None … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 26). [browser check] |
| 134 | vLLM · Speculative decoding: field "Num speculative tokens" (number; default … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 27). [browser check] |
| 135 | vLLM · Speculative decoding: field "Draft model path" (text; default and … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 28, 118, 163). [browser check] |
| 136 | vLLM · Speculative decoding: field "Advanced speculative keys" (text (JSON … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 29). [browser check] |
| 137 | vLLM · Server and image: field "Image override" (select; default and limits: … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 30, 119, 136, 164, 190). [browser check] |
| 138 | vLLM · Server and image: field "Image digest" (text, on with an image … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 31, 120, 137, 165, 191). [browser check] |
| 139 | vLLM · Server and image: field "Extra args" (textarea, one per line; default … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). [browser check] |
| 140 | All runtimes · Start and stop: field "Start when the controller boots / Start … | Settings | met | Server and lifecycle › Start and stop | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 33, 69, 97, 124, 141, 169, 194). integrate: the llama.cpp switch seen, MLX's by browser check, both in Start and stop. [browser check] |
| 141 | All runtimes · Start and stop: field "Start when a request names it" (switch; … | Settings | met | Server and lifecycle › Start and stop | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 34, 70, 98, 125, 142, 170, 195). [browser check] |
| 142 | All runtimes · Start and stop: field "Stop after idle (minutes)" (number; … | Settings | met | Server and lifecycle › Start and stop | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 35, 71, 99, 126, 143, 171, 196). [browser check] |
| 143 | All runtimes · Start and stop: field "May be stopped to make room" (switch; … | Settings | met | Server and lifecycle › Start and stop | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 36, 72, 100, 127, 144, 172, 197). [browser check] |
| 144 | llama.cpp · Placement: field "GPUs on node-b" (checkbox per GPU; default and … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 37). [browser check] |
| 145 | llama.cpp · Placement: field "Per-GPU budgets" (number per ticked GPU … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 38). [browser check] |
| 146 | llama.cpp · Placement: field "Keep serving during benchmarks and tuning … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 147 | llama.cpp · Source: field "GGUF file" (select (or text) + Read header; … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 45). [browser check] |
| 148 | llama.cpp · Source: field "Repo id" (text; default and limits: empty; … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 149 | llama.cpp · Source: field "Revision" (text; default and limits: empty = … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 150 | llama.cpp · Source: field "Allow patterns" (text; default and limits: empty = … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 151 | llama.cpp · Source: field "Model path" (text, required; default and limits: … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 152 | llama.cpp · Source: field "Extra checkpoints" (rows of Repo id, Folder, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 153 | llama.cpp · Memory and context: field "Memory budget" (number + Use the … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 154 | llama.cpp · Memory and context: field "Context per request" (number; default … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 13, 52, 85, 156, 185). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 155 | llama.cpp · Memory and context: field "Parallel slots" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 14, 53, 86, 157, 186). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 156 | llama.cpp · Memory and context: field "GPU layers" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 54). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 157 | llama.cpp · Memory and context: field "K cache type" (select; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 55). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 158 | llama.cpp · Memory and context: field "V cache type" (select; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 56). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 159 | llama.cpp · llama.cpp tuning: field "Flash attention" (select; default and … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 57). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 160 | llama.cpp · llama.cpp tuning: field "Threads" (number; default and limits: … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 58). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 161 | llama.cpp · llama.cpp tuning: field "Batch" (number (off for an embedding … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 59). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 162 | llama.cpp · llama.cpp tuning: field "Micro-batch" (number; default and … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 60). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 163 | llama.cpp · llama.cpp tuning: field "Draft model (speculative decoding)" … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 61). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 164 | llama.cpp · llama.cpp tuning: field "Embedding mode (switch)" (switch; … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 62). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 165 | llama.cpp · llama.cpp tuning: field "Chat template" (select + name or file … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 63). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 166 | llama.cpp · llama.cpp tuning: field "Reasoning" (select; default and limits: … | Settings | met | How it runs › llama.cpp tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 64). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 167 | llama.cpp · llama.cpp tuning: field "Pooling" (select (embedding model); … | Settings | met | How it runs › llama.cpp tuning | settings, integrate: parity S/U only; no demo model draws it (fields.md 65). [test only] |
| 168 | llama.cpp · llama.cpp tuning: field "Emulate dimensions" (switch (embedding … | Settings | met | How it runs › llama.cpp tuning | settings, integrate: parity S/U only; no demo model draws it (fields.md 66). [test only] |
| 169 | llama.cpp · Server and image: field "llama.cpp version" (select; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 67). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 170 | llama.cpp · Server and image: field "Extra args" (textarea, one flag per … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 171 | MLX · Placement: field "Keep serving during benchmarks and tuning (checkbox)" … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 172 | MLX · Source: field "Repo id" (text; default and limits: empty; owner/name) | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 173 | MLX · Source: field "Revision" (text; default and limits: empty = default … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 174 | MLX · Source: field "Allow patterns" (text; default and limits: empty = the … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 175 | MLX · Source: field "Model path" (text, required; default and limits: filled … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 176 | MLX · Source: field "Extra checkpoints" (rows of Repo id, Folder, Revision, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 177 | MLX · Memory and context: field "Memory budget" (number + Use the estimate; … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 178 | MLX · Memory and context: field "Context size" (number; default and limits: 1 … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 13, 52, 85, 156, 185). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 179 | MLX · Memory and context: field "Parallel requests" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 14, 53, 86, 157, 186). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 180 | MLX · Memory and context: field "KV cache bits" (select; default and limits: … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 16, 87, 158, 187). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 181 | MLX · Memory and context: field "Prompt cache" (number; default and limits: 0 … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 88). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 182 | MLX · Memory and context: field "Default answer length" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 89). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 183 | MLX · MLX tuning: field "Chat template arguments" (text (JSON object); … | Settings | met | How it runs › MLX tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 90). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 184 | MLX · MLX tuning: field "Trust remote code" (switch; default and limits: off) | Settings | met | How it runs › MLX tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 91). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 185 | MLX · MLX tuning: field "Adapter folder" (text; default and limits: empty = … | Settings | met | How it runs › MLX tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 92). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 186 | MLX · MLX tuning: field "Draft model folder" (text; default and limits: empty … | Settings | met | How it runs › MLX tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 93). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 187 | MLX · MLX tuning: field "Draft tokens" (number, on with a draft folder; … | Settings | met | How it runs › MLX tuning | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 94). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 188 | MLX · Server and image: field "mlx-lm version" (select; default and limits: … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 95). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 189 | MLX · Server and image: field "Extra args" (textarea, one flag per line; … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). integrate: place after the merge, browser check (fake-llamacpp, fake-mlx). [browser check] |
| 190 | SGLang · Placement: field "Keep serving during benchmarks and tuning … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 191 | SGLang · Source: field "Repo id" (text; default and limits: empty; owner/name) | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 192 | SGLang · Source: field "Revision" (text; default and limits: empty = default … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 193 | SGLang · Source: field "Allow patterns" (text; default and limits: empty = … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 194 | SGLang · Source: field "Model path" (text, required; default and limits: … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 195 | SGLang · Source: field "Extra checkpoints" (rows of Repo id, Folder, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 196 | SGLang · Memory and context: field "Memory budget" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). [browser check] |
| 197 | SGLang · Environment: field "Environment variables" (textarea, NAME=value per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 113, 134, 159, 188). [browser check] |
| 198 | SGLang · Environment: field "Secret variables" (textarea, NAME=token name per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 114, 135, 160, 189). [browser check] |
| 199 | SGLang · Speculative decoding: field "Speculative decoding" (switch; default … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 25, 115, 161). [browser check] |
| 200 | SGLang · Speculative decoding: field "Algorithm" (select; default and limits: … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (2 of 2 runtimes); parity S/U (fields.md 116, 162). [browser check] |
| 201 | SGLang · Speculative decoding: field "Draft depth" (number; default and … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 117). [browser check] |
| 202 | SGLang · Speculative decoding: field "Draft model path" (text; default and … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 28, 118, 163). [browser check] |
| 203 | SGLang · Server and image: field "Image" (text with suggestions; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 30, 119, 136, 164, 190). [browser check] |
| 204 | SGLang · Server and image: field "Image digest" (text; default and limits: … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 31, 120, 137, 165, 191). [browser check] |
| 205 | SGLang · Server and image: field "Registry login: saved token name (free … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 121, 138, 166, 192). [browser check] |
| 206 | SGLang · Server and image: field "Registry login: username" (text; default … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 122, 139, 167, 193). [browser check] |
| 207 | SGLang · Server and image: field "Extra args" (textarea, one flag and value … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). [browser check] |
| 208 | NIM · Placement: field "Keep serving during benchmarks and tuning (checkbox)" … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 209 | NIM · Memory and context: field "Memory budget" (number; default and limits: … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). [browser check] |
| 210 | NIM · Environment: field "Environment variables" (textarea, NAME=value per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 113, 134, 159, 188). [browser check] |
| 211 | NIM · Environment: field "Secret variables" (textarea, NAME=token name per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 114, 135, 160, 189). [browser check] |
| 212 | NIM · Server and image: field "Image" (text with suggestions; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 30, 119, 136, 164, 190). [browser check] |
| 213 | NIM · Server and image: field "Image digest" (text; default and limits: … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 31, 120, 137, 165, 191). [browser check] |
| 214 | NIM · Server and image: field "Registry login: saved token name (free text)" … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 121, 138, 166, 192). [browser check] |
| 215 | NIM · Server and image: field "Registry login: username" (text; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 122, 139, 167, 193). [browser check] |
| 216 | NIM · Server and image: field "Extra args" (textarea, one flag and value per … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). [browser check] |
| 217 | TensorFold · Placement: field "Keep serving during benchmarks and tuning … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 218 | TensorFold · Source: field "Repo id" (text; default and limits: empty; … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 219 | TensorFold · Source: field "Revision" (text; default and limits: empty = … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 220 | TensorFold · Source: field "Allow patterns" (text; default and limits: empty … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 221 | TensorFold · Source: field "Model path" (text, required; default and limits: … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 222 | TensorFold · Source: field "Extra checkpoints" (rows of Repo id, Folder, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 223 | TensorFold · Memory and context: field "Memory budget" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). [browser check] |
| 224 | TensorFold · Memory and context: field "Context tokens per request" (number; … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 13, 52, 85, 156, 185). [browser check] |
| 225 | TensorFold · Memory and context: field "Concurrent slots" (number; default … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 14, 53, 86, 157, 186). [browser check] |
| 226 | TensorFold · Memory and context: field "KV cache dtype" (select; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 16, 87, 158, 187). [browser check] |
| 227 | TensorFold · Environment: field "Environment variables" (textarea, NAME=value … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 113, 134, 159, 188). [browser check] |
| 228 | TensorFold · Environment: field "Secret variables" (textarea, NAME=token name … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 114, 135, 160, 189). [browser check] |
| 229 | TensorFold · Speculative decoding: field "Speculative decoding" (switch; … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 25, 115, 161). [browser check] |
| 230 | TensorFold · Speculative decoding: field "Algorithm" (select; default and … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (2 of 2 runtimes); parity S/U (fields.md 116, 162). [browser check] |
| 231 | TensorFold · Speculative decoding: field "Draft model path" (text (dflash2); … | Settings | met | How it runs › Speculative decoding | settings: browser check, `runtimes` demo, 1366 (3 of 3 runtimes); parity S/U (fields.md 28, 118, 163). [browser check] |
| 232 | TensorFold · Server and image: field "Image" (text with suggestions; default … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 30, 119, 136, 164, 190). [browser check] |
| 233 | TensorFold · Server and image: field "Image digest" (text; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 31, 120, 137, 165, 191). [browser check] |
| 234 | TensorFold · Server and image: field "Registry login: saved token name (free … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 121, 138, 166, 192). [browser check] |
| 235 | TensorFold · Server and image: field "Registry login: username" (text; … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 122, 139, 167, 193). [browser check] |
| 236 | TensorFold · Server and image: field "Extra args" (textarea, one flag and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 32, 68, 96, 123, 140, 168). [browser check] |
| 237 | Basalt · Placement: field "Keep serving during benchmarks and tuning … | Settings | met | Where and what › Placement | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 1, 39, 73, 101, 128, 145, 173). [browser check] |
| 238 | Basalt · Source: field "Repo id" (text; default and limits: empty; owner/name) | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 7, 46, 79, 107, 150, 178). [browser check] |
| 239 | Basalt · Source: field "Revision" (text; default and limits: empty = default … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 8, 47, 80, 108, 151, 179). [browser check] |
| 240 | Basalt · Source: field "Allow patterns" (text; default and limits: empty = … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 9, 48, 81, 109, 152, 180). [browser check] |
| 241 | Basalt · Source: field "Model path" (text, required; default and limits: … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 10, 49, 82, 110, 153, 181). [browser check] |
| 242 | Basalt · Source: field "Pack filename" (text, required; default and limits: … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (1 of 1 runtimes); parity S/U (fields.md 182). [browser check] |
| 243 | Basalt · Source: field "Extra checkpoints" (rows of Repo id, Folder, … | Settings | met | Where and what › Source | settings: browser check, `runtimes` demo, 1366 (6 of 6 runtimes); parity S/U (fields.md 11, 50, 83, 111, 154, 183). [browser check] |
| 244 | Basalt · Memory and context: field "Memory budget" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (7 of 7 runtimes); parity S/U (fields.md 12, 51, 84, 112, 133, 155, 184). [browser check] |
| 245 | Basalt · Memory and context: field "Context tokens per request" (number; … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 13, 52, 85, 156, 185). [browser check] |
| 246 | Basalt · Memory and context: field "Concurrent requests" (number; default and … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 14, 53, 86, 157, 186). [browser check] |
| 247 | Basalt · Memory and context: field "KV cache type" (text; default and limits: … | Settings | met | How it runs › Memory and context | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 16, 87, 158, 187). [browser check] |
| 248 | Basalt · Environment: field "Environment variables" (textarea, NAME=value per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 113, 134, 159, 188). [browser check] |
| 249 | Basalt · Environment: field "Secret variables" (textarea, NAME=token name per … | Settings | met | How it runs › Environment | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 114, 135, 160, 189). [browser check] |
| 250 | Basalt · Server and image: field "Image" (text with suggestions; default and … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 30, 119, 136, 164, 190). [browser check] |
| 251 | Basalt · Server and image: field "Image digest" (text; default and limits: … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (5 of 5 runtimes); parity S/U (fields.md 31, 120, 137, 165, 191). [browser check] |
| 252 | Basalt · Server and image: field "Registry login: saved token name (free … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 121, 138, 166, 192). [browser check] |
| 253 | Basalt · Server and image: field "Registry login: username" (text; default … | Settings | met | Server and lifecycle › Server and image | settings: browser check, `runtimes` demo, 1366 (4 of 4 runtimes); parity S/U (fields.md 122, 139, 167, 193). [browser check] |
| 254 | Reasoning effort is offered for vLLM, llama.cpp, SGLang and MLX only | both | pending (new) | Settings: Where and what › Identity and tags | Settings part met: settings: browser check (absent on NIM, TensorFold, Basalt). [browser check] |
| 255 | vLLM Mamba cache mode is rendered only for hybrid architectures | both | pending (new) | Settings: How it runs › Performance, off with `field-mamba-cache-mode-why` | Settings part met: settings: browser check on fake-vllm; no test asserts the reason line. [browser check] |
| 256 | vLLM Image digest is rendered only when an image override is chosen; changing … | both | pending (new) | Settings: Server and lifecycle › Server and image, off with `field-image-digest-why` | Settings part met: settings: read in the code (the demo model has an override, so only the field was on screen); `PlacementEditorTests.ImageDigest_IsEditedNextToTheImageOverride_…` for the field, not the reason line. [code only] |
| 257 | Basalt: image, digest, environment and registry fields exist only when the … | Settings | placed, unchecked | Server and lifecycle › Server and image (Basalt) | settings: placed; the demo's Basalt is a container, the native process was not checked. [no check] |
| 258 | TensorFold: Draft model path is hidden for the dspark algorithm; algorithms … | Settings | placed, unchecked | How it runs › Speculative decoding (TensorFold) | settings: kept from the old editor; not checked. [no check] |
| 259 | SGLang speculative algorithms: DFLASH, EAGLE, EAGLE3, STANDALONE, NGRAM | Settings | met | How it runs › Speculative decoding (SGLang) | settings: kept; `PlacementEditorTests.SglangEdit_…` saves DFLASH (one algorithm); the five names are `SglangSpeculativeArgs.Algorithms` (read in the code). [test only] |
| 260 | Changing the node in Add model resets the runtime to vLLM without a message | Add model | pending (new) | Add model (wave 3) | changes.md B 21. parts: `RuntimePicker.ClearedBy` and the callout (`RuntimePicker_C_WhenANodeChangeClearsTheRuntime_…`, bUnit). |
| 261 | An invalid submit opens the step of the first invalid field only in Add … | Settings | met | Save bar, refused; Go to field opens the tab | settings: `ModelEditorSettingsTests.ARefusedSave_NamesTheTabAndField_MarksTheTab_AndGoToFieldOpensIt`; seen (MO-12). The Add model half is the wizard's (wave 3). [seen] |
| 262 | Add model hides the fit check until a checkpoint is chosen | Add model | pending (new) | Add model (wave 3) | missed.md 12. |
| 263 | Recipe file: read limit 8,192 bytes; notices "Review the recipe and select a … | Add model | pending (new) | Add model (wave 3) | — |
| 264 | A recipe fits only when the node reports its runtime and the node's default … | Add model | pending (new) | Add model (wave 3) | missed.md 2, B 23. |
| 265 | ?recipe=<id> errors: "Invalid publication identifier.", "The portal recipe … | Add model | pending (new) | Add model (wave 3) | missed.md 1. |
| 266 | Placement fit, node states and a running move are re-read every 5 s while the … | Settings | placed, unchecked | Placement card (the page's refresh loop) | settings: kept; not checked in the browser. [no check] |
| 267 | Tag input allows 40 characters while a tag may have 24; a model may have 12 … | Settings | met | Where and what › Identity and tags, tag input `maxlength=24` | settings: test only (`ModelEditorSettingsTests.TheSaveBar_…` asserts maxlength 24). [test only] |
| 268 | Download: "Waiting for the download container to start." and "Progress counts … | Add model | pending (new) | Add model (wave 3) | — |
| 269 | Apply dialog and restart list use a third set of names ("Max model len", "Max … | Settings | partly | Save bar and Apply dialog (`SettingChanges`) | parts: fixed (`SettingNames` in the three change lists; `SettingNamesTests`, 6 tests). settings: partly ("Max num seqs", "KV cache dtype" in the save bar, before the parts merge). integrate: partly (the change list uses the form's names, `TheDimensionsSwitch_…`; the tuning candidates keep theirs). Notes disagree: For the lead. [test only] |

## Findings: _src/findings/25-model-editor.tsv

| Id | Row | State | Where | How checked |
|---|---|---|---|---|
| MO-08 | Three tabs, one window each | met | Tabs; heights in integrate.md 3 | integrate: every tab of every runtime within 1.25x at 1366x768 (llama.cpp Where and what 1.24x the highest), 1.00x at 1920; seen; arrow keys. settings measured up to 1.54x before the parts merge. [seen] |
| MO-09 | Save bar only with a change, names, old → new, restarts | met | Save bar | settings: seen; `ModelEditorSettingsTests.TheSaveBar_…`, `LeavingWithChanges_…`. [seen] |
| MO-10 | Reasoning effort, Model family, Advertised context as fields with help | met | Where and what › Identity and tags | settings: seen; help texts in `ModelFieldHelp` (`ModelFieldHelpTests.EveryFieldOfTheEditor_HasAHelpEntry`). [seen] |
| MO-11 | A failed model opens with its cause above the tabs | met | Callout `settings-failed` above the tabs | settings: seen (fake-vision, `attention`); `ModelEditorSettingsTests.AFailedModel_ShowsItsCause_TheSettingsThatDecideIt_AndWhereToLook`. "The numbers behind it" are only what the model's error says. [seen] |
| MO-12 | Refused save: tab error mark, Go to field, message under the field | met | Save bar, tab label, field | settings: seen; `ARefusedSave_NamesTheTabAndField_…` asserts the tab, the field, "1 error" and the focus; the message under the field was seen, not asserted. [seen] |
| MO-13 | Help button on every field of both screens | pending (new) | Settings: every label; Add model: wave 3 | Settings part met (integrate, as row 43). Add model: wave 3. [seen] |
| MO-14 | Every on/off setting a switch | pending (new) | Settings: `EditorSwitch` and the page's switches; Add model: wave 3 | Settings part met: integrate: keep-serving is the parts' `EditorSwitch` (seen on llama.cpp and fake-vision, browser check elsewhere), llama.cpp embedding, MLX remote code, llama.cpp autostart seen; MLX autostart browser check; `ModelEditorPartsCTests.EditorSwitch_IsACheckboxWithTheSwitchRole_…`. A switch is a check box with `role=switch` (parts 3). Add model: wave 3. [seen] |
| MO-15 | Before a node, all seven runtimes | pending (new) | Add model (wave 3) | parts: done in `RuntimePicker` C (bUnit `RuntimePicker_C_BeforeANode_…`); not on a route yet. |
| MO-16 | Nodes menu and approving a node link to Add model | pending (new) | Add model; Nodes menu, Add node result (wave 3) | parts: `PlacementSection.OpenedFrom`; the links are the new package's (BUILD-PHASE5 table). |
| D-10 | Refused delete in the Delete card; then Models with a message | met | Server and lifecycle › Delete card | settings: test only, `ModelEditorTests.Delete_OfAModelHeldByAJob_…`, `Delete_AsksInAnInAppDialog_ThenDeletes`; the demo cannot hold a model. [test only] |
| D-26 | vLLM offered only on a node that reports it | pending (new) | Add model (wave 3); on Settings the runtime is fixed | parts: done in C (`RuntimePicker.OffersC`; `RuntimePicker_C_WithANode_OffersOnlyItsRuntimes_VllmOnlyWhenReported_…`, bUnit). |

## Findings: _src/findings/00-cross.tsv

| Id | Row | State | Where | How checked |
|---|---|---|---|---|
| XC-02 | One name per setting; failed cause on each page; model name opens its Overview | partly | Settings | settings: partly (labels follow the form; change-list names from `SettingChanges`, row 269); integrate: partly (row 269); parts: done for the parts and the change lists. The failed cause: MO-11. Also met on this phase's screens only (phase 4's rule). [test only] |
| XC-04 | Every action reports its outcome next to the control or in the save bar | partly | Save bar, Delete card | settings: met by test (`TheSaveBar_…`, `ARefusedSave_…`, `Delete_OfAModelHeldByAJob_…`). Counted partly: met on this phase's screens only (phase 4's rule). [test only] |
| XC-05 | Failure text: object, plain cause, next step | partly | Settings calls | settings: met for this page's calls (delete, token list, JS focus and hook, draft errors caught and said in plain words); no check named; the failed callout shows the model's own error summary. Counted partly (phase 4's rule). [no check] |
| XC-08 | Each figure once; lists paged; page height measured | partly | Heights: integrate.md 3 | settings, integrate: the height part met (measured per runtime and tab). "Each figure once" and paging: no note. Counted partly (phase 4's rule). [seen] |
| XC-09 | One set of components, one stylesheet, one date format | pending (new) | Phases 1 to 4; Settings; Add model: wave 3 | answers: the date part met on phases 1 to 4 but the Served tile (partly); fixes: the Served tile done, so met on every rebuilt page of phases 1 to 4 (owner's answer 3). Settings prints no date: its only time is "Saved 21:40." (a time of today; `ModelEditorApplyTests` regex `Saved \d\d:\d\d`). parts: c.css classes only, layout-only `.razor.css`. Add model: wave 3. [seen] |

## changes.md section 3

| Item | Row | State | Where | How checked |
|---|---|---|---|---|
| B 16 | Save, Apply, Later and Delete stay with the model | met | Save bar; Delete card | settings: met; `ModelEditorApplyTests.StoppedModel_JustSaves` (stays, says what waits), `Delete_AsksInAnInAppDialog_ThenDeletes` (Models, toast). [test only] |
| B 19 | Reach any section directly; save error by its field | met | Tabs, save bar | As MO-08, MO-12. [seen] |
| B 20 | One name per setting on every runtime, the flag as hint | partly | Labels; save bar; Apply dialog | As row 269 (notes disagree). parts: `SettingNames` used by the three change lists and the C cards; `SettingNamesTests`. [test only] |
| B 21 | A node change that clears the runtime says so | pending (new) | Add model (wave 3) | As row 260. |
| B 22 | A new model starts from what its checkpoint says | pending (new) | Add model (wave 3) | — |
| B 23 | A recipe that does not fit names the mismatch | pending (new) | Add model (wave 3) | As row 264. |
| B 24 | The recipe file is a checkpoint source | pending (new) | Add model (wave 3) | As row 3. |
| B 30 | No wording about one installation | pending (new) | Settings markup; help texts; Add model: wave 3 | Settings part met: settings: removed from the page's markup; parts: `ModelFieldHelpTests.NoHelpText_NamesOneInstallation`, `ModelEditorPartsCTests.LlamaCppSection_Classic_EstimateHint_NamesNoInstallation`. Add model still has "Folder already on the DGX", "available on … this box" and the catalog's "on GB10" (settings 3). [test only] |
| D-10 | A refused delete is reported where the button is | met | Delete card | As the finding D-10. [test only] |
| D-26 | vLLM offered only on a node that reports it | pending (new) | Add model (wave 3) | As the finding D-26. |
| New 1 | The save bar appears only when something changed | met | Save bar | As row 96. [seen] |
| New 2 | Each tab label counts its changes and errors | met | Tab labels | settings: seen; `TheSaveBar_…` asserts "1 changed", `ARefusedSave_…` "1 error". [seen] |
| New 3 | A refused save names the tab and the field, with a button | met | Save bar | As rows 102, 261 and MO-12. [seen] |
| New 4 | A message in the product's words for each required and range field | met | `EditModel` attributes | settings: met; `ARefusedSave_…` asserts "Give the model a served name"; the other seven of missed 5 read in the code (`ModelEditor.razor` 4232 to 4271). [test only] |
| New 5 | A failed model shows its cause on Settings | met | Callout above the tabs | As MO-11. [seen] |
| New 6 | One control for an on/off setting | pending (new) | Settings; Add model: wave 3 | Settings part met, as MO-14. [seen] |
| New 7 | A field that does not apply is off with the reason | pending (new) | Settings; Add model: wave 3 | Settings part, from rows 254 to 258: effort and Mamba by browser check, digest in the code, Basalt's native case and TensorFold's dspark placed but unchecked; parts: its own off fields (`MlxSection_C_UsesTheUnifiedNames_TurnsOffWhatDoesNotApply_…`, bUnit). Add model: wave 3. [browser check] |
| New 8 | Registry login picks a saved token | pending (new) | Settings: Server and image; Add model: wave 3 | Settings part met: `ModelEditorSettingsTests.RegistryLogin_IsASelectOfTheSavedTokens_AndKeepsAnUnsavedName`; the field on screen (browser check; the demo has no saved token, demo.md 2). Add model: wave 3. [test only] |
| New 9 | The help button on every field; tag descriptions in the help of Tags | pending (new) | Settings; Add model: wave 3 | Settings part met, as row 43 and row 31. [seen] |
| New 10 | Where things are: fit check by budget, Model path in Source, GGUF first, budgets on GPU rows, Placement on one node | met | Rows 10, 17, 27, 29, 30 | integrate: `FitCheck` under every budget (seen); settings: Model path in Source (browser check), GGUF first in Source (seen), per-GPU budgets (seen), the one-node Placement card (`SettingsPlacementCard`, read in the code; `PlacementEditorTests.SingleNode_…`). [seen] |
| New 11 | The tag box stops at 24 characters | met | Tags | As row 267. [test only] |
| New 12 | Add model shows nodes as cards | pending (new) | Add model (wave 3) | As row 8. |
| New 13 | Before a node, all seven runtimes | pending (new) | Add model (wave 3) | As MO-15. |
| New 14 | Add model opens with the node from a node | pending (new) | Add model (wave 3) | As MO-16. |
| New 15 | A locked step and a blocked Next state their reason | pending (new) | Add model (wave 3) | — |
| New 16 | A failed download shows its cause and output without a fold | pending (new) | Add model (wave 3) | — |
| New 17 | Add model ends on the new model; Add and start | pending (new) | Add model (wave 3) | — |
| New 18 | A refused Add is reported in the Review step | pending (new) | Add model (wave 3) | — |
| New 19 | Settings has a loading state | met | `settings-loading` | settings: test only, `ModelEditorSettingsTests.WhileTheModelIsRead_ThePageSaysSo`. [test only] |

## missed.md section 3

| Item | Row | State | Where | How checked |
|---|---|---|---|---|
| 1 | ?recipe= loads a recipe | pending (new) | Add model (wave 3) | As row 265. |
| 2 | A recipe's fit rule | pending (new) | Add model (wave 3) | As row 264. |
| 3 | The recipe check compares the wrong image for five runtimes | pending (new) | Add model (wave 3) | parity: recorded as it is (`RecipeFits`), not fixed; the lead or owner decides (For the lead). |
| 4 | Defaults, limits and messages in the hint or help of each field | not listed | — | No note rates it. Messages: new 4. Limits seen in hints where a note names them (tags' count line, row 31). |
| 5 | Required and range fields without a message | met | `EditModel` | As new 4. [test only] |
| 6 | The tag box accepts 40, a tag has 24 | met | Tags | As row 267. [test only] |
| 7 | An invalid save does nothing on Settings | met | Save bar | As row 261. [seen] |
| 8 | Fields that exist only in some cases | pending (new) | Settings; Add model: wave 3 | As new 7 (rows 254 to 258). [browser check] |
| 9 | The registry login token is typed by name | pending (new) | Settings; Add model: wave 3 | As new 8. [test only] |
| 10 | Save refusals from the server | met | Save bar; Delete card | As rows 102, 103 and D-10. [test only] |
| 11 | The Apply dialog uses a third set of names | partly | Save bar; Apply dialog | As row 269 (notes disagree). integrate: Dimensions is a change that applies now (`TheDimensionsSwitch_…`). [test only] |
| 12 | The Add model fit check is hidden until a checkpoint | pending (new) | Add model (wave 3) | As row 262. |
| 13 | Placement is re-read every 5 seconds | placed, unchecked | Placement card | As row 266. [no check] |
| 14 | Help texts name one installation | pending (new) | Help texts; Add model: wave 3 | Settings part met, as B 30. [test only] |
| 15 | Add model was one step in B | pending (new) | Add model (wave 3) | — |
| 16 | Model settings had no page states | met | Save bar, not-found, Placement callouts, Delete card | As rows 94, 98 to 103: each by test (refused and the not-found state also seen); the moving state (row 100) has no check. [test only] |
| 17 | Help button, not help text under every field | pending (new) | Settings; Add model: wave 3 | As row 43. [seen] |
| 18 | The two checkboxes the review named | pending (new) | Settings; Add model: wave 3 | As MO-14. [seen] |
| 19 | SGLang --context-length and --max-running-requests are only a sample | not listed | — | No note mentions it. |
