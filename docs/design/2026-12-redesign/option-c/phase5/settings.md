# Phase 5, package settings: the model's Settings page

Branch `redesign/c-phase5-settings`. Route `/models/{Id}/settings` and `/models/{Id}` (everything `ModelEditor.razor`
draws when the model exists). Add model (`/models/new`) is unchanged: same markup, same snapshots.

## 1. What the package is and its state

Done. Settings is rebuilt as the design `model-settings`, for all seven runtimes:

- A `CPage` with the phase 2 `ModelHeader Current="settings"`, then one card holding the tab bar and the lede.
- Three tabs: Where and what (`#g-where`), How it runs (`#g-run`), Server and lifecycle (`#g-server`). The address
  hash opens its tab. Each tab label counts the settings changed on it (`settings-tab-<tab>-changed`) and carries an
  error mark (`settings-tab-<tab>-error`).
- A save bar that is drawn only when there is something to say: unsaved changes (each named with old and new value,
  and how many need a restart), a refusal (tab › field, the message, "Go to field", the changes kept), a held restart
  (a job holds the model), or the saved line (what applied now, what waits for a restart). Save stays on Settings.
- A failed model gets a callout above the tabs: the cause, the settings on this page that decide it, and links to
  the failure view and the log.
- Loading and not-found states in option C.
- The Delete card on the Server tab: a refusal is printed in the card (who holds the model, what to do). After a
  delete the page goes to Models and a toast names the model.
- `LeaveGuard` with the page's own question ("Stay and keep editing" / "Discard and leave"). Text fields commit as
  they are typed, so Back and Forward see a typed change (`ModelEditor.razor.js`, `commitOnInput`).
- Every required or range field has its message in the product's words (`EditModel` attributes).
- Registry login is a select of saved token names when `ITokenStore` is registered; otherwise the text box stays.

Last full run: `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests`
6,694 total, 6,681 passed, 13 skipped, 0 failed (commit c8af55b; later commits were checked with the
`ModelEditor|PlacementEditor` filter, 280 tests, 0 failed, and the new Settings tests). `ModelEditorSaveParityTests`
pass with the fixtures unchanged; only `SettingsDriver.Reach` (opens the field's tab) and the switch helper (clicks a
`role=switch` button) changed.

Left: the heights over 1.25x (section 3), which come from the parts package's sections.

## 2. What another package may rely on

- `RebuiltPageAttribute(params string[] templates)`: with templates, `NavMap.ReadRebuilt` marks only those routes of
  the page as rebuilt. `ModelEditor` carries `[RebuiltPage("/models/{Id}/settings", "/models/{Id}")]`, so
  `/models/new` is still an old page. Lead-owned file, change authorised; test
  `NavMapTests.TheRebuiltMark_CanNameSomeRoutesOfAPage`.
- `SectionParts` (`Components/ModelEditor/SectionParts.cs`): `[Flags] Settings = 1, Memory = 2, Server = 4, All = 7`.
  `LlamaCppSection` and `MlxSection` gained `[Parameter] public SectionParts Show { get; set; } = SectionParts.All;`
  and wrap each of their three `<section>`s in `@if (Show.HasFlag(...))`. Parts-owned files: this is the only change,
  and the default keeps Add model as it was.
- Assumed contract for the parts: inside a Settings card, a part draws its fields without a panel of its own. The page
  wraps each part in a `Card` with class `c-ms-part`, and `ModelEditor.razor.css` hides the part's `.panel.form-section`
  chrome and its intro `h2` with `::deep` (layout only). When the parts drop their old panel, delete those two rules.
- Cards wave 3 can reuse (fragments in `ModelEditor.razor`'s `@code`, reading the page's `_model` and state):
  `SettingsMemoryCard`, `SettingsParsersCard`, `SettingsPerformanceCard`, `SettingsSpeculativeCard`,
  `SettingsEnvironmentCard`, `SettingsServerCard` (server and image), plus `SettingsFitCheck`, `SettingsSwitch(...)`,
  `LlamaPart(parts)` and `MlxPart(parts)`. They are not drawn on Add model today.
- `SettingsHelp` (`Pages/ModelEditor.Help.cs`): help texts the editor lacked (reasoning effort, model family, advertised
  context, container image/digest/extra args, env, secret env, registry token/username, Basalt pack, context per
  request, concurrent requests, KV cache type, short read, image input). They belong in `ModelFieldHelp`; move them
  there and delete the file.
- `ModelEditor.TabOf(label, runtime)` (internal static): the tab of a changed setting by its `SettingChanges` label.
  An unknown label counts on How it runs. If the parts package renames labels in `SettingChanges.cs`, update
  `WhereLabels` and `ServerLabels` in `ModelEditor.Settings.cs`.
- `data-testid`s: `settings-tab-g-where|g-run|g-server` (+ `-changed`, `-error`), `settings-groups`, `editor-lede`,
  `settings-savebar` (`data-state` refused | dirty | held | saved), `save-changes`, `save-restart`, `save-discard`,
  `save-button`, `save-error` (the refusal sentence only), `save-error-where`, `save-error-details`, `save-error-go`,
  `save-notice`, `save-notice-job`, `save-saved`, `save-later`, `save-apply`, `save-dismiss`, `settings-failed`,
  `settings-failed-fixes`, `settings-failed-log`, `settings-loading`, `editor-not-found`, `danger-zone`,
  `delete-button`, `delete-refusal`, `delete-dialog`, `confirm-delete`, `settings-leave`, `settings-leave-confirm`,
  `memory-budget-fit` (several nodes), `memory-budget-fits`, `memory-budget-warning`, `memory-budget-room-too-small`,
  `on-demand-settings`, `field-*-why` for a field shown off with its reason. Every field kept its old `data-testid`
  (test `ModelEditorVllmSnapshotTests`, edit scenarios: every `data-testid` of the old markup is still on the page,
  except `save-button`, which shows once something changed).
- Panes carry `data-settings-tab="g-where|g-run|g-server"`; the parity driver opens a field's tab from it.

## 3. Decisions and differences from the design

- Heights at 1366x768 (page height / 768, measured in the `runtimes` demo with each tab open):

  | Runtime | Where and what | How it runs | Server and lifecycle |
  |---|---|---|---|
  | vLLM (fake-vllm) | 1.30x | 1.00x | 1.00x |
  | llama.cpp | 1.54x | 1.15x | 1.45x |
  | MLX | 1.06x | 1.31x | 1.00x |
  | SGLang | 1.11x | 1.00x | 1.00x |
  | NIM | 1.02x | 1.00x | 1.00x |
  | TensorFold | 1.02x | 1.00x | 1.00x |
  | Basalt | 1.37x | 1.00x | 1.00x |
  | vLLM (fake-coder, calm) | 1.02x (1.09x in `attention`) | 1.00x | 1.00x |
  | vLLM failed (fake-vision, `attention`) | 1.21x | | |

  Over 1.25x: the tallest card is always a parts section in its old form. Where and what: `PlacementSection` (744 px
  on two GPUs for vLLM, 888 px for llama.cpp with per-GPU budgets, 760 px for Basalt; the node box, the GPU cards and
  the runtime hints). llama.cpp Server: `LlamaCppSection`'s server part with its list of refused flags (824 px). MLX
  How it runs: `MlxSection`'s settings part (756 px). Identity and Source fit. These go below 1.25x only when the parts
  package makes its sections compact; I did not edit them.
- llama.cpp and MLX: their sections are placed whole (by `Show`), so Context per request, Concurrent requests, GPU
  layers and the KV cache types sit in the "llama.cpp tuning" card, not in "Memory and context" (fields.md rows 52 to
  56). The MLX tuning fields share the "Memory and context, MLX tuning" card (rows 90 to 94). "Draft model" (row 61)
  and "With MirbadLLM" (rows 69, 97) sit in the section's Server part; the Start and stop card says so in a line
  ("Start with MirbadLLM is under Server, with the llama-server settings").
- "During jobs on this node" (row 1, MO-14) is still the checkbox "Keep serving during benchmarks and tuning" of
  `PlacementSection` (parts-owned). Every on/off setting drawn by this page is a switch.
- Delete uses the page's own `ConfirmDialog` and the same product calls (`ModelArtifactCleanup.DeleteModelAsync`, else
  `Registry.DeleteAsync`), not `ModelLifecycle.AskDeleteAsync`, because that one keeps its refusal inside its dialog
  and D-10 wants it in the card.
- The change names in the save bar come from `SettingChanges` (parts-owned): "Memory budget", but also "Max num seqs"
  and "KV cache dtype" where the form says Concurrent requests and KV cache type (cov 268). They follow when the parts
  package renames them.
- The CUDA graph mode hint for PIECEWISE comes from `VllmOptionsCatalog` and says "on GB10" (B30). Settings shows its
  own line ("MTP needs it: FULL crashed in cuBLAS when it was measured."); Add model keeps the catalog's.
- A refused save always also marks the field: the save bar names the first one, and its count says how many.
- Text fields commit on each keystroke (only on Settings, only text and textarea inputs). Number fields still commit
  on change: committing "40." would write "40" back while the user types.

## 4. Coverage

Rows of `_src/cov/25-model-editor.tsv` that concern Settings, then the findings rows. "Seen" means I looked at it in
the demo at 1366 dark (screenshots in this folder). "On screen (browser check)" means a script found it drawn and
visible in the demo with its tab open, without me looking at it. Rows marked "by test" rest on tests only.

- cov 8 Vulkan note: placed (PlacementSection, parts). Not checked: no Vulkan node in the demo.
- cov 9 fit line: met; on Settings it sits next to Memory budget (`memory-budget-fit` on several nodes, the
  `memory-budget-*` lines on one). Seen (vLLM, "Does not fit on demo-pc now", settings-refused-1366.png; llama.cpp
  run tab "Fits on demo-pc"); test `PlacementEditorTests.Editor_OnSeveralNodes_...` ("Fits on pc-office").
- cov 12 RuntimePicker locked: met (parts component in the Placement card). Seen (fake-vision, fake-mlx).
- cov 13 runtime hint: met. Seen ("demo-dgx also runs llama.cpp, SGLang and TensorFold. The runtime is chosen when a
  model is added.").
- cov 14 GpuPicker: met (parts). Seen (llama.cpp Where tab: free GiB after reserve and UUID per GPU).
- cov 15 missing GPUs: placed (parts). Not checked by me; no demo GPU is missing.
- cov 16 per-GPU budgets: met (parts). Seen (llama.cpp: GPU 0 / GPU 1 inputs and the sum hint).
- cov 17 split hint: met (parts). Seen (llama.cpp: `--split-mode layer --tensor-split 0.4,0.6`).
- cov 26 GgufPicker: met, first in the Source card for llama.cpp. Seen (header summary and per-GPU fit lines).
- cov 27 conflicting-qualification reason: placed under Tags (read in the code); no demo model has a conflict. Not
  checked.
- cov 28 Node read-only on a one-node fleet; Placement card always: met. Placement card seen on every runtime;
  read-only node (`field-node-readonly`) by test only (single-node contexts in ModelEditorTests).
- cov 29 Model path in Source, absent for NIM: met. On screen (browser check) for six runtimes; NIM shows the why-off
  line `settings-source-nim` (browser check).
- cov 30 tags: met; switches (`role=switch`), two columns, count line "N of 12, up to 24 characters each", input
  `maxlength=24`. Seen; tests `ModelEditorTests.Tags_*`, `ModelEditorSettingsTests.TheSaveBar_...` (maxlength).
- cov 31 no-download-source warning: met. Seen (fake-vision Source card).
- cov 32 vLLM memory lines: met. "Won't fit / does not fit" seen; "Fits right now" and "Too small for this context"
  by test (`ModelEditorTests.EditingAnExistingModel_AlwaysShowsTheFitCheck`, `BudgetBelowWhatTheContextNeeds_...`).
- cov 33 llama.cpp memory and estimate: met (parts, Memory part in its own card). Seen (llama.cpp run tab).
- cov 34 llama-server version and extra args: met (parts, Server part). Seen (llama.cpp server tab).
- cov 35 MLX memory: met (parts). On screen (browser check); not looked at.
- cov 36 MLX server: met (parts). On screen (browser check); not looked at.
- cov 37 container hints: met (Memory and Environment cards). On screen (browser check) for SGLang, NIM, TensorFold,
  Basalt; read in the code.
- cov 38 MTP advice with "Set PIECEWISE": met, wording without "GB10". By test (`ModelEditorApplyTests`, MTP advice).
- cov 39 vLLM extra args "move into their fields": kept in the Server and image card. Not checked in the browser
  (no demo model has such args); existing editor tests.
- cov 42 help buttons: partly. Every field this page draws has a `FieldHelp`; the missing texts are in `SettingsHelp`.
  Buttons seen; the popover itself is `FieldHelp`'s (its own tests), not opened by me.
- cov 64 Add model Source: not mine (wave 3).
- cov 91 ModelHeader with Settings current: met. Seen.
- cov 92 lede: met, at the right end of the tab bar ("vLLM launch arguments: they apply at the next start. Save asks
  whether to restart now."). Seen; tests in ModelEditorLlamaCppTests/ModelEditorMlxTests (`editor-lede`).
- cov 93 save error and notice: met, in the save bar. Seen (refused); tests `ModelEditorSettingsTests.ARefusedSave_...`,
  `ModelEditorApplyTests` (job notice).
- cov 94 one long form → three tabs: met. Seen; `ModelEditorSettingsTests.TheAddressHash_OpensItsTab`.
- cov 95 sticky footer → save bar only with changes: met. Seen (settings-savebar-1366.png); test
  `TheSaveBar_NamesEachChange_HowManyNeedARestart_AndTheTabsCountThem`.
- cov 96 danger zone → Delete card, off while running with its reason: met. Seen; test
  `ModelEditorTests.DeleteButtonDisabledWhileModelIsRunning`.
- cov 97 not found: met. By test (`ModelEditorSettingsTests.AnUnknownModel_SaysSo_WithBothWaysOut`).
- cov 98 node read-only, Move, Unplace: met (parts in the Placement card). Seen; PlacementEditorTests.
- cov 99 move-active and moved-not-started callouts: met (parts). By test (PlacementEditorTests).
- cov 100 save flow: met, and Save stays on Settings (B 16). By test (`ModelEditorApplyTests`, saved lines).
- cov 101 server refusals: met, in the save bar with tab › field. By test (`ModelEditorMultinodeTests` placement
  changed → "Where and what › Node"; `PlacementEditorTests.Save_OfAHeldModelsGpuChange_...`).
- cov 102 delete: met; refusal in the card, then Models with a toast. By test (`ModelEditorTests.Delete_*`).
- cov 103 Move dialog: kept (parts). By test (PlacementEditorTests; the dialog's option C wording).
- cov 104 Unplace dialog: kept (parts). By test (PlacementEditorTests, `unplace-dialog-refusal`).
- cov 105 Apply changes dialog: unchanged. By test (`ModelEditorApplyTests`).
- cov 106 Delete dialog: met (`ConfirmDialog`, danger). check.py opened the page's dialogs at 1366 and closed them with
  Esc; test `ModelEditorTests.Delete_AsksInAnInAppDialog_ThenDeletes`.
- cov 253 Reasoning effort only on vLLM, llama.cpp, SGLang, MLX: met. Browser check (absent on NIM, TensorFold, Basalt).
- cov 254 Mamba cache mode always shown, off with its reason: met. Browser check (fake-vllm `field-mamba-cache-mode-why`).
- cov 255 vLLM image digest always shown, off with its reason on the node's default image: met in the code
  (`field-image-digest-why`); the demo model has an override, so only the field was on screen. By test
  (`PlacementEditorTests.ImageDigest_*`) for the field.
- cov 256 Basalt delivery switch: placed; the demo's Basalt is a container. Not checked for the native process.
- cov 257 TensorFold dspark hides the draft path: kept from the old editor. Not checked.
- cov 258 SGLang algorithms: kept. By test (`PlacementEditorTests.SglangEdit_*`).
- cov 260 invalid submit on Settings: met (save bar names the field, Go to field). By test
  (`ARefusedSave_NamesTheTabAndField_MarksTheTab_AndGoToFieldOpensIt`).
- cov 265 live figures every 5 s: kept (the page's refresh loop). Not checked in the browser.
- cov 266 tag limit 24 in the input: met. By test (maxlength).
- cov 268 names in the save bar and the Apply dialog: partly; they come from `SettingChanges` (parts).
- cov 259, 261 to 264, 267: Add model, not mine.

Findings:

- MO-08 three tabs, one click away: met. Heights in section 3: five runtimes within 1.25x on every tab; llama.cpp,
  Basalt and the two-GPU vLLM Where tab, and MLX How it runs, go over because of the parts' sections. Seen.
- MO-09 save bar: met. Seen; test `TheSaveBar_...`.
- MO-10 identity extras as fields with help: met. Seen.
- MO-11 failed callout: met. Seen (fake-vision, attention); test `AFailedModel_ShowsItsCause_...`. "The numbers behind
  it" are only what the model's error says.
- MO-12 refused save, tab error mark, Go to field, message under the field: met. Seen; test `ARefusedSave_...`.
- MO-13 help on every field: partly (see cov 42).
- MO-14 every on/off setting a switch: partly. The page's own are switches (tags, speculative, autostart, on request,
  stop to make room); "Start when the controller boots" in the llama.cpp Server part is a switch (seen); "Keep serving
  during benchmarks and tuning" is still a checkbox in `PlacementSection` (parts).
- D-10 refused delete in the card, Models after a delete: met. By test (`ModelEditorTests.Delete_OfAModelHeldByAJob_*`,
  `Delete_AsksInAnInAppDialog_ThenDeletes`); the demo cannot hold a model for a delete.
- XC-02 one name per setting, failed cause on the page: partly; this page's labels follow the form; the change list
  names come from `SettingChanges` (cov 268).
- XC-04 outcome next to the control, the user stays on the object: met (save bar, Delete card). By test.
- XC-05 no exception text: met for this page's calls (delete, token list, JS focus and hook, draft errors are caught
  and said in plain words). The failed callout shows the model's own error summary, as the other model pages do.
- XC-08 page height measured: met (section 3).
- B 16 save stays on Settings and says what applies now and what waits: met. Tests in `ModelEditorApplyTests`.
- B30 no single-installation wording: met in this page's markup ("on the GB10", "Phase 0", "this box", "Dashboard"
  removed). The parts' help texts are theirs.

Field rows (cov 107 to 252, one per field and runtime group). "Place" is the tab › card on the rebuilt page;
fields.md has the row per runtime:

- cov 107 "vLLM · Placement: During jobs on this node": partly (still the checkbox of PlacementSection, parts; the name is the old one). Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 108 "All runtimes · Identity and tags: Served name": met. Where and what › Identity and tags. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 2, 40, 74, 102, 129, 146, 174).
- cov 109 "vLLM, llama.cpp, MLX and SGLang · Identity and tags: Reasoning effort": met. Where and what › Identity and tags. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 3, 41, 75, 103).
- cov 110 "All runtimes · Identity and tags: Model family": met. Where and what › Identity and tags. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 4, 42, 76, 104, 130, 147, 175).
- cov 111 "All runtimes · Identity and tags: Advertised context": met. Where and what › Identity and tags. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 5, 43, 77, 105, 131, 148, 176).
- cov 112 "All runtimes · Identity and tags: Tags": met. Where and what › Identity and tags. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 6, 44, 78, 106, 132, 149, 177).
- cov 113 "vLLM · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 114 "vLLM · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 115 "vLLM · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 116 "vLLM · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 117 "vLLM · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 118 "vLLM · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 119 "vLLM · Memory and context: Context per request": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 13, 52, 85, 156, 185).
- cov 120 "vLLM · Memory and context: Concurrent requests": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 14, 53, 86, 157, 186).
- cov 121 "vLLM · Memory and context: Max batched tokens": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 15).
- cov 122 "vLLM · Memory and context: KV cache type": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 16, 87, 158, 187).
- cov 123 "vLLM · Memory and context: Quantization": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 17).
- cov 124 "vLLM · Parsers: Tool call parser": met. How it runs › Parsers. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 18).
- cov 125 "vLLM · Parsers: Reasoning parser": met. How it runs › Parsers. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 19).
- cov 126 "vLLM · Performance: CUDA graph mode": met. How it runs › Performance. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 20).
- cov 127 "vLLM · Performance: Prefix caching": met. How it runs › Performance. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 21).
- cov 128 "vLLM · Performance: Async scheduling": met. How it runs › Performance. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 22).
- cov 129 "vLLM · Performance: Mamba cache mode": met, by test only. How it runs › Performance. Checked: parity tests S/U only; no demo model draws it (fields.md rows 23).
- cov 130 "vLLM · Performance: Other compilation-config keys": met. How it runs › Performance. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 24).
- cov 131 "vLLM · Speculative decoding: Speculative decoding": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 25, 115, 161).
- cov 132 "vLLM · Speculative decoding: Method": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 26).
- cov 133 "vLLM · Speculative decoding: Speculative tokens": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 27).
- cov 134 "vLLM · Speculative decoding: Draft model path": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 28, 118, 163).
- cov 135 "vLLM · Speculative decoding: Advanced speculative keys": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 29).
- cov 136 "vLLM · Server and image: Image": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 30, 119, 136, 164, 190).
- cov 137 "vLLM · Server and image: Image digest": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 31, 120, 137, 165, 191).
- cov 138 "vLLM · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 139 "All runtimes · Start and stop: With MirbadLLM": met. Server and lifecycle › Start and stop. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 33, 69, 97, 124, 141, 169, 194).
- cov 140 "All runtimes · Start and stop: On request": met. Server and lifecycle › Start and stop. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 34, 70, 98, 125, 142, 170, 195).
- cov 141 "All runtimes · Start and stop: Stop after idle": met. Server and lifecycle › Start and stop. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 35, 71, 99, 126, 143, 171, 196).
- cov 142 "All runtimes · Start and stop: When memory is short": met. Server and lifecycle › Start and stop. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 36, 72, 100, 127, 144, 172, 197).
- cov 143 "llama.cpp · Placement: GPUs on node-b": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 37).
- cov 144 "llama.cpp · Placement: Per-GPU budgets": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 38).
- cov 145 "llama.cpp · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 146 "llama.cpp · Source: GGUF file": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 45).
- cov 147 "llama.cpp · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 148 "llama.cpp · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 149 "llama.cpp · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 150 "llama.cpp · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 151 "llama.cpp · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 152 "llama.cpp · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 153 "llama.cpp · Memory and context: Context per request": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 13, 52, 85, 156, 185).
- cov 154 "llama.cpp · Memory and context: Concurrent requests": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 14, 53, 86, 157, 186).
- cov 155 "llama.cpp · Memory and context: GPU layers": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 54).
- cov 156 "llama.cpp · Memory and context: KV cache type · keys": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 55).
- cov 157 "llama.cpp · Memory and context: KV cache type · values": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 56).
- cov 158 "llama.cpp · llama.cpp tuning: Flash attention": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 57).
- cov 159 "llama.cpp · llama.cpp tuning: Threads": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 58).
- cov 160 "llama.cpp · llama.cpp tuning: Batch": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 59).
- cov 161 "llama.cpp · llama.cpp tuning: Micro-batch": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 60).
- cov 162 "llama.cpp · llama.cpp tuning: Draft model": met. Server and lifecycle › Server. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 61).
- cov 163 "llama.cpp · llama.cpp tuning: Model kind": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 62).
- cov 164 "llama.cpp · llama.cpp tuning: Chat template": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 63).
- cov 165 "llama.cpp · llama.cpp tuning: Reasoning": met. How it runs › llama.cpp tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 64).
- cov 166 "llama.cpp · llama.cpp tuning: Pooling": met, by test only. How it runs › llama.cpp tuning (LlamaCppSection, embedding mode only). Checked: parity tests S/U only; no demo model draws it (fields.md rows 65).
- cov 167 "llama.cpp · llama.cpp tuning: Dimensions": met, by test only. How it runs › llama.cpp tuning (LlamaCppSection, embedding mode only). Checked: parity tests S/U only; no demo model draws it (fields.md rows 66).
- cov 168 "llama.cpp · Server and image: llama.cpp version": met. Server and lifecycle › Server. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 67).
- cov 169 "llama.cpp · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 170 "MLX · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 171 "MLX · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 172 "MLX · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 173 "MLX · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 174 "MLX · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 175 "MLX · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 176 "MLX · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 177 "MLX · Memory and context: Context per request": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 13, 52, 85, 156, 185).
- cov 178 "MLX · Memory and context: Concurrent requests": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 14, 53, 86, 157, 186).
- cov 179 "MLX · Memory and context: KV cache type": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 16, 87, 158, 187).
- cov 180 "MLX · Memory and context: Prompt cache": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 88).
- cov 181 "MLX · Memory and context: Default answer length": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 89).
- cov 182 "MLX · MLX tuning: Chat template arguments": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 90).
- cov 183 "MLX · MLX tuning: Remote code": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 91).
- cov 184 "MLX · MLX tuning: Adapter folder": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 92).
- cov 185 "MLX · MLX tuning: Speculative: draft folder": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 93).
- cov 186 "MLX · MLX tuning: Draft tokens": met. How it runs › Memory and context, MLX tuning. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 94).
- cov 187 "MLX · Server and image: mlx-lm version": met. Server and lifecycle › Server. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 95).
- cov 188 "MLX · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 189 "SGLang · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 190 "SGLang · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 191 "SGLang · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 192 "SGLang · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 193 "SGLang · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 194 "SGLang · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 195 "SGLang · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 196 "SGLang · Environment: Environment variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 113, 134, 159, 188).
- cov 197 "SGLang · Environment: Secret variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 114, 135, 160, 189).
- cov 198 "SGLang · Speculative decoding: Speculative decoding": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 25, 115, 161).
- cov 199 "SGLang · Speculative decoding: Algorithm": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (2 of 2 runtimes), parity tests S/U (fields.md rows 116, 162).
- cov 200 "SGLang · Speculative decoding: Draft depth": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 117).
- cov 201 "SGLang · Speculative decoding: Draft model path": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 28, 118, 163).
- cov 202 "SGLang · Server and image: Image": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 30, 119, 136, 164, 190).
- cov 203 "SGLang · Server and image: Image digest": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 31, 120, 137, 165, 191).
- cov 204 "SGLang · Server and image: Registry login: saved token": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 121, 138, 166, 192).
- cov 205 "SGLang · Server and image: Registry login: username": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 122, 139, 167, 193).
- cov 206 "SGLang · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 207 "NIM · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 208 "NIM · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 209 "NIM · Environment: Environment variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 113, 134, 159, 188).
- cov 210 "NIM · Environment: Secret variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 114, 135, 160, 189).
- cov 211 "NIM · Server and image: Image": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 30, 119, 136, 164, 190).
- cov 212 "NIM · Server and image: Image digest": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 31, 120, 137, 165, 191).
- cov 213 "NIM · Server and image: Registry login: saved token": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 121, 138, 166, 192).
- cov 214 "NIM · Server and image: Registry login: username": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 122, 139, 167, 193).
- cov 215 "NIM · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 216 "TensorFold · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 217 "TensorFold · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 218 "TensorFold · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 219 "TensorFold · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 220 "TensorFold · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 221 "TensorFold · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 222 "TensorFold · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 223 "TensorFold · Memory and context: Context per request": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 13, 52, 85, 156, 185).
- cov 224 "TensorFold · Memory and context: Concurrent requests": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 14, 53, 86, 157, 186).
- cov 225 "TensorFold · Memory and context: KV cache type": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 16, 87, 158, 187).
- cov 226 "TensorFold · Environment: Environment variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 113, 134, 159, 188).
- cov 227 "TensorFold · Environment: Secret variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 114, 135, 160, 189).
- cov 228 "TensorFold · Speculative decoding: Speculative decoding": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 25, 115, 161).
- cov 229 "TensorFold · Speculative decoding: Algorithm": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (2 of 2 runtimes), parity tests S/U (fields.md rows 116, 162).
- cov 230 "TensorFold · Speculative decoding: Draft model path": met. How it runs › Speculative decoding. Checked: on screen in the runtimes demo at 1366 (3 of 3 runtimes), parity tests S/U (fields.md rows 28, 118, 163).
- cov 231 "TensorFold · Server and image: Image": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 30, 119, 136, 164, 190).
- cov 232 "TensorFold · Server and image: Image digest": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 31, 120, 137, 165, 191).
- cov 233 "TensorFold · Server and image: Registry login: saved token": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 121, 138, 166, 192).
- cov 234 "TensorFold · Server and image: Registry login: username": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 122, 139, 167, 193).
- cov 235 "TensorFold · Server and image: Extra args": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 32, 68, 96, 123, 140, 168).
- cov 236 "Basalt · Placement: During jobs on this node": met. Where and what › Placement. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 1, 39, 73, 101, 128, 145, 173).
- cov 237 "Basalt · Source: Repo id": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 7, 46, 79, 107, 150, 178).
- cov 238 "Basalt · Source: Revision": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 8, 47, 80, 108, 151, 179).
- cov 239 "Basalt · Source: Allow patterns": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 9, 48, 81, 109, 152, 180).
- cov 240 "Basalt · Source: Model path": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 10, 49, 82, 110, 153, 181).
- cov 241 "Basalt · Source: Pack filename": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (1 of 1 runtimes), parity tests S/U (fields.md rows 182).
- cov 242 "Basalt · Source: Extra checkpoints": met. Where and what › Source. Checked: on screen in the runtimes demo at 1366 (6 of 6 runtimes), parity tests S/U (fields.md rows 11, 50, 83, 111, 154, 183).
- cov 243 "Basalt · Memory and context: Memory budget": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (7 of 7 runtimes), parity tests S/U (fields.md rows 12, 51, 84, 112, 133, 155, 184).
- cov 244 "Basalt · Memory and context: Context per request": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 13, 52, 85, 156, 185).
- cov 245 "Basalt · Memory and context: Concurrent requests": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 14, 53, 86, 157, 186).
- cov 246 "Basalt · Memory and context: KV cache type": met. How it runs › Memory and context. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 16, 87, 158, 187).
- cov 247 "Basalt · Environment: Environment variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 113, 134, 159, 188).
- cov 248 "Basalt · Environment: Secret variables": met. How it runs › Environment. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 114, 135, 160, 189).
- cov 249 "Basalt · Server and image: Image": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 30, 119, 136, 164, 190).
- cov 250 "Basalt · Server and image: Image digest": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (5 of 5 runtimes), parity tests S/U (fields.md rows 31, 120, 137, 165, 191).
- cov 251 "Basalt · Server and image: Registry login: saved token": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 121, 138, 166, 192).
- cov 252 "Basalt · Server and image: Registry login: username": met. Server and lifecycle › Server and image. Checked: on screen in the runtimes demo at 1366 (4 of 4 runtimes), parity tests S/U (fields.md rows 122, 139, 167, 193).

## 5. For the lead when integrating

- The parts package: the heights over 1.25x and MO-14's last checkbox are in `PlacementSection`, `LlamaCppSection` and
  `MlxSection`. When they are compact, drop the two `::deep .c-ms-part .panel.form-section` / intro `h2` rules in
  `ModelEditor.razor.css`. My `Show` parameter on `LlamaCppSection` and `MlxSection` must survive their merge (a
  conflict is likely in those two files: keep both). `SettingChanges` labels drive the save bar names and `TabOf`.
- Move `SettingsHelp` into `ModelFieldHelp` (parts) and delete `Pages/ModelEditor.Help.cs`.
- `RebuiltPageAttribute` and `NavMap.ReadRebuilt` changed (lead-owned, authorised): a page can name the routes it
  rebuilt. Add `/models/new` to the attribute in wave 3.
- `routes.json`: move `/models/fake-coder/settings` from "others" to "rebuilt", and add the seven
  `/models/fake-<runtime>/settings` when the demo runs `runtimes`. I ran the checks with `--only`.
- check.py on the seven runtime routes and fake-coder (`runtimes`), then fake-vision and fake-coder (`attention`):
  0 problems on this page. One finding left on every route with an idle-stop model, also on
  `/models/fake-vllm/overview`: at 400 px the `ModelHeader` stamp ("starts on request · stops after …") makes the
  document 438 px wide. That is the header's (phase 2), not this page's. contrast.py: 0 under the floor (1,744 text
  nodes, then 480). keys.py: 186 of 186. leave.py on `/models/fake-vllm/settings` with `field-served-name`: 0 problems.
- Demo: `DEMO_STATES=attention,runtimes` did not start twice (health timeout). The log shows "join failed
  (RateLimited): Too many enroll attempts from this address" when `attention` enrols demo-new after `runtimes` joined
  its nodes. The demo package should space the joins or raise the limit for the demo. I checked fake-vision with
  `attention` alone.
- c.css wishes: c.css styles `.c-input.c-is-invalid`, but Blazor's inputs get the class `invalid`; the red border in
  the screenshot comes from the old `.invalid` rule in `app.css`. Style `.c-input.invalid` in c.css (or have the page
  add `c-is-invalid`). A warning-tone `c-savebar` for the "held" state would help.
- Not checked: Settings on a phone beyond check.py's 400 px pass; a Vulkan node; a missing GPU; Basalt as a native
  process; the light theme by eye (check.py and contrast.py covered it).
