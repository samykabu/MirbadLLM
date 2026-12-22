# Phase 5, package integrate: Settings on the parts' option C cards

Branch `redesign/c-phase5-integrate`. Merges `redesign/c-phase5-settings` (cb4ed57) into phase 5 (which already has
the parts package) and wires Model settings (`/models/{Id}/settings`, `/models/{Id}`) to the parts' option C cards.
Add model (`/models/new`) is wave 3's and was not touched.

## 1. What the package is and its state

Done.

- Merge 7fa3a3f: the conflicts in `LlamaCppSection` and `MlxSection` went to the parts package's `Part` form;
  settings' `SectionParts` and `Show` parameter were dropped. Settings places the parts' cards itself: Placement
  (`PlacementSection ShowFit="false"`), llama.cpp and MLX "Memory and context", "llama.cpp tuning" / "MLX tuning",
  "Estimate" on How it runs; "Server and image" on Server and lifecycle; `Part=AutoStart` (the "With MirbadLLM"
  switch) inside the page's Start and stop card. `Pages/ModelEditor.Help.cs` is gone: its texts are in
  `ModelFieldHelp`. The two `::deep .c-ms-part .panel.form-section` / intro `h2` rules of `ModelEditor.razor.css` are
  gone (the parts are compact now).
- dc9a167: fits at 1366. llama.cpp's refused-flags list runs full width under Server and image; the GGUF header is one
  hint line in the Source card (every value keeps its `data-testid`); a GPU row writes its UUID short
  (`GPU-aaaa…00`, the full UUID as its tooltip). The refused-flags reasons and the Dimensions switch use the form's
  names; Dimensions is listed as a change that applies now.
- 7ab98f2: one `FitCheck` under every memory budget (the page's for vLLM, SGLang, NIM, TensorFold, Basalt; the
  llama.cpp and MLX Memory cards draw their own). Lists of the form (tags, extra checkpoints) sit flush with the fields.
- d1abaee: `ModelHeader.razor.css` (phase 2's shared part) lets the state stamp wrap at 400 px (see section 3); two
  tests in `ModelEditorPartsCTests` (short UUID with full tooltip; GGUF header as one line).
- 255f535: `fields.md` places of the rows the merge moved; screenshots.

Last full run (on d1abaee; later commits change only documents and screenshots):
`dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` 6,748 total,
6,735 passed, 13 skipped, 0 failed. `ModelEditorSaveParityTests` pass; the fixtures under
`tests/MirbadLLM.UnitTests/Web/Fixtures/` are unchanged against `redesign/c-phase5` (only the settings package's
driver change in the test file, `SettingsDriver.Reach`). `ModelFieldHelpTests` (reads `fields.md`) passes after the
`fields.md` edit.

## 2. What another package may rely on

- `LlamaCppSection` / `MlxSection`: `Part` (`EditorCard.All | Memory | Tuning | Estimate | Server | AutoStart`) and
  `Span`; `All` draws every card with the switch in Server and image, for a page that places none (Add model).
  There is no `Show` parameter any more.
- `PlacementSection ShowFit="false"` plus `FitCheck` (`NodeId`, `Fit`, `BudgetTooSmall`, `TestId`) under a budget.
- `GpuPicker.ShortUuid(string)` (internal): `GPU-4f1c…0a` for a UUID longer than 14 characters.
- `GgufPicker` in option C: `gguf-summary` is a `<p>`; `gguf-summary-file`, `-arch`, `-layers`, `-context`,
  `-pooling` are spans in it.
- Every field kept its `data-testid`; panes keep `data-settings-tab`.

## 3. Decisions and differences

- Heights at 1366x768 (document height / 768; `runtimes` demo unless named; each tab opened; measured by a Playwright
  sweep and, for the first tab, by `check.py`). All within KIT rule 1's 1.25x:

  | Runtime (model) | Where and what | How it runs | Server and lifecycle |
  |---|---|---|---|
  | vLLM (fake-vllm, two GPUs) | 1.03x | 1.00x | 1.00x |
  | llama.cpp (fake-llamacpp, per-GPU budgets) | 1.24x | 1.03x | 1.22x |
  | MLX (fake-mlx) | 1.03x | 1.00x | 1.00x |
  | SGLang (fake-sglang) | 1.08x | 1.00x | 1.00x |
  | NIM (fake-nim) | 1.00x | 1.00x | 1.00x |
  | TensorFold (fake-tensorfold) | 1.00x | 1.00x | 1.00x |
  | Basalt (fake-basalt) | 1.10x | 1.00x | 1.00x |
  | vLLM (fake-coder), `runtimes` / `attention` | 1.00x / 1.06x | 1.00x | 1.00x |
  | vLLM failed (fake-vision, `attention`) | 1.18x | 1.06x | 1.00x |

  At 1920x1080 every tab of every route is 1.00x. At 400 px the page is a single column (1.5x to 4x) and no route is
  wider than the window.
- The over-1.25x cases of settings.md section 3 are gone: llama.cpp's Where and what (was 1.54x) and Server (1.45x),
  Basalt (1.37x), vLLM with two GPUs (1.30x), MLX How it runs (1.31x).
- llama.cpp tuning and MLX tuning: the shared settings (budget, context, concurrent requests, GPU layers, KV cache
  types; MLX prompt cache and default answer length) are in "Memory and context", as the design draws; the rest in the
  runtime's tuning card. llama.cpp's "Speculative decoding" (draft GGUF, `field-llama-draft`) sits in "llama.cpp
  tuning", where the design has it, not in Server as on the settings branch. Version and Extra args are in "Server and
  image"; "With MirbadLLM" is in "Start and stop" (the settings branch's pointer line is gone).
- `ModelHeader.razor.css` (phase 2, lead-owned shared part), one rule inside its existing `@media` block:
  `.c-mh-state .c-stamp { white-space: normal; }`, so "starts on request · stops after N min idle · …" wraps instead
  of making the document 438 px wide at 400 px (settings.md section 5). Seen at 400 dark on fake-llamacpp; the sweep
  found no overflow on any Settings route. Not looked at on Overview, Logs, Benchmark or Tune at 400 px.
- c.css (lead-owned), each marked "Product addition, phase 5":
  - `.c-input[aria-invalid="true"]` gets the failed border. settings.md asked for `.c-input.invalid`; a class
    without the `c-` prefix cannot go into c.css (CStylesheetTests), and Blazor's inputs carry `aria-invalid` with it.
    Not checked in the browser (the old `.invalid` rule of `app.css` also draws it).
  - `.c-field > label:where(:not(.c-switch))`: a check box switch inside a field keeps the switch's text style.
  - Already in from the parts package: the check box switch (`.c-switch:has(> input)` …) and the popover help
    (`.c-help > .c-tip[popover]` …). `CStylesheetTests` pass.
- Not changed, for the lead: the fit line repeats the node ("**Fits on demo-pc now.** Fits on demo-pc: needs …"):
  `FitCheck` (parts) prints its verdict and then `NodeFitResult.Message`, which starts with the same words. Dropping
  the bold verdict or the message's first clause is a one-line change in `FitCheck.razor`; I left it, as the message
  is also shown elsewhere.

## 4. Coverage (rows that concern this package's part)

"Seen" means I looked at the screenshot (1366 dark unless named). "Browser check" means the Playwright sweep found the
field drawn in that tab and card in the demo without me looking at it.

- cov 9 fit line next to the budget: met (7ab98f2). Seen on llama.cpp and MLX How it runs ("Fits on demo-pc now",
  "Fits on demo-mac now"); the vLLM line by `ModelEditorTests.EditingAnExistingModel_AlwaysShowsTheFitCheck`.
- cov 14 GpuPicker row with free GiB and UUID: met; UUID short with its tooltip. Seen (llama.cpp Where and what, 1366
  and 400); test `ModelEditorPartsCTests` (GPU row: `GPU-aaaa…00`, title = full UUID).
- cov 16 per-GPU budgets: met. Seen (GPU 0 / GPU 1 inputs and the sum hint).
- cov 17 split hint: met. Seen (`--split-mode layer --tensor-split 0.4,0.6`).
- cov 26 GgufPicker header summary: met, as one line in Source. Seen; test
  `GgufPicker_C_FolderShape_WritesTheHeaderAsOneLine_WithEachValueFindable`.
- cov 33 llama.cpp memory and estimate: met (Memory and context, Estimate cards). Seen (How it runs, 1366 dark and
  1920 light).
- cov 34 llama-server version and extra args with refused flags: met (Server and image, list full width). Seen.
- cov 35 MLX memory, estimate and formula: met. Seen.
- cov 36 MLX server: met (Server and image). Browser check; not looked at.
- cov 42 / MO-13 help on every field: met for Settings. Every field the sweep found has a help button; keyboard: Tab
  reaches `info-toggle-field-memory-budget`, Enter opens the popover, Esc closes it and focus returns (llama.cpp and
  MLX, 1366). Texts: `ModelFieldHelp` (`ModelFieldHelpTests`, 5 of 5).
- cov 268 / XC-02 one name per setting: partly. The change list and the refused-flags reasons use the form's names
  (`SettingChanges`, `LlamaCppEditing`; test `TheDimensionsSwitch_OfAnEmbeddingModel_…`); the tuning candidates keep
  their own names (parts.md 5.6).
- MO-08 three tabs, one click away, within the height: met. Heights in section 3; arrow keys move between the tabs
  (keyboard check, both runtimes).
- MO-14 every on/off setting a switch: met on Settings. "Keep serving during benchmarks and tuning" is now the parts'
  `EditorSwitch` (seen on llama.cpp and fake-vision; browser check on the other runtimes); the llama.cpp embedding
  switch, MLX remote code and the llama.cpp autostart switch seen; MLX's autostart by browser check.
- XC-08 page height measured: met (section 3).
- Field rows, places after the merge (fields.md rows 51 to 56, 61, 67 to 69, 84 to 97; cov 152 to 169 and 176 to
  188): met, places as fields.md now says. Browser check in the `runtimes` demo at 1366 (fake-llamacpp, fake-mlx);
  pooling and dimensions (cov 166, 167) by test only, no demo model is an embedding model. Every other Settings row
  of fields.md was found in the place it names (188 rows matched; rows 23, 65, 66 are by test only, as before).

## 5. For the lead when integrating into `redesign/c-phase5`

- Merge this branch whole; it carries the settings package (do not merge `redesign/c-phase5-settings` separately).
  Then run the full test project once: the last full run here was before the docs commits.
- Lead-owned files changed: `ModelHeader.razor.css` (one rule, section 3), `c.css` (two additions, section 3),
  and, from the settings package, `RebuiltPageAttribute.cs` and `NavMap.cs` (authorised there).
- `tools/ui-check/routes.json` (not changed here): move `/models/fake-coder/settings` from "others" to "rebuilt";
  the seven `/models/fake-<runtime>/settings` routes are rebuilt when the demo runs `runtimes`. I ran every check with
  `--only … --no-others`.
- Wave 3 (new): add `/models/new` to `[RebuiltPage(...)]` on `ModelEditor`. Use `LlamaCppSection`/`MlxSection` with
  `Part=EditorCard.All` (or place the cards as Settings does), `PlacementSection` with its own fit or `ShowFit=false`
  plus `FitCheck`, and `RuntimePicker.ClearedBy` for B 21 (parts.md 5.3). `ModelFieldHelpTests` needs a `fields.md`
  row and a `ByField` entry for any field wave 3 adds. Node and runtime choices are `button.c-ocard` in C, so the
  wizard driver clicks them (parts.md 5.4).
- Wishes left open: a warning-tone `c-savebar` for the "held" state (settings.md 5); the doubled node name in the
  fit line (section 3).
- Demo: `DEMO_STATES=attention,runtimes` was not tried here (the demo2 package fixes its start); fake-vision was
  checked with `attention` alone.

## 6. Checks run (demo on port 8092)

- `runtimes`: `check.py --only` the eight Settings routes (fake-coder and the seven runtimes) `--no-others`: 0
  problems. `contrast.py` same routes: 2,024 text nodes, 0 under the floor. `keys.py`: 186 of 186.
  `leave.py --route /models/fake-llamacpp/settings --field "[data-testid=field-served-name]" --dialog settings-leave`:
  0 problems.
- `attention`: `check.py` and `contrast.py` on fake-vision and fake-coder settings: 0 problems, 560 text nodes, 0
  under the floor.
- Playwright sweep: 400, 1366, 1920 in dark and light, every tab of all nine routes: no horizontal overflow; heights
  above. Screenshots at 1366 dark: `integrate-<runtime>-settings-1366.png` (seven runtimes, Where and what, full page)
  and `integrate-failed-settings-1366.png` (fake-vision in `attention`).
- Not checked: a Vulkan node, a missing GPU, Basalt as a native process, an embedding llama.cpp model in the browser,
  the `aria-invalid` border in the browser, the header stamp at 400 px on the other model tabs.
