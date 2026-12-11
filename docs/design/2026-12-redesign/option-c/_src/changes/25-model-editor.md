## 3. Model editor: Model settings and Add model

Screens: [model-settings.html](model-settings.html) and [model-new.html](model-new.html). Paths are relative to
`src/MirbadLLM.Web/Components/` unless they start with `src/` or name a file in `src/MirbadLLM.Web/` itself.

### Kept from option B's list

- **B 16. Save, Apply, Later and Delete stay with the model.** Today a save navigates to the fleet Overview when the
  model is not running or nothing needs a restart, the Apply dialog's result does the same, and so does a delete
  (Pages/ModelEditor.razor:3246-3271, :3302-3307, :3331). In option C a save stays on Settings and the save bar
  says what applies now and what waits for a restart. A delete lands on Models with a message.
- **B 19. Reach any section directly, and put a save error next to its field.** B added a section index to one
  long form. Option C replaces the long form with three groups as tabs, each one window, and marks the tab that
  holds an error (Pages/ModelEditor.razor:63-80, :147-1318).
- **B 20. One name per setting on every runtime, with the runtime's flag as the hint.** Context per request,
  Concurrent requests, KV cache type, Memory budget, Speculative decoding. Today the same setting is "Max model
  len", "Context size" and "Context tokens per request", and concurrency has five names
  (Pages/ModelEditor.razor:785-806, :934, :951; ModelEditor/LlamaCppSection.razor:26; ModelEditor/MlxSection.razor:17-30).
  The Apply dialog's list uses the same names as the form (today SettingChanges.cs:40-67 has its own).
- **B 21. A node change that clears the runtime says so.** Today the runtime drops back to vLLM without a message
  (Pages/ModelEditor.razor:2179-2196). Option C clears it, names the runtimes the new node offers and keeps Next
  off until one is chosen.
- **B 22. A new model starts from what its checkpoint says.** Today a new vLLM model opens at 262,144 tokens,
  36 GiB and the `qwen3_coder` and `qwen3` parsers (Pages/ModelEditor.razor:3963-3974). In option C the budget and
  the context are empty until a checkpoint is read, and the fit check says it has nothing to compare yet.
- **B 23. A recipe that does not fit names the mismatch.** Today: "Select a target compatible with the imported
  recipe." and "Select a node offering the recipe's runtime and pinned default image digest."
  (Pages/ModelEditor.razor:3068, :1404). Option C lists runtime, image and checkpoint with their state on the
  chosen node, and a refusal names the runtime and the node that has it.
- **B 24. The recipe file is a checkpoint source.** Today it is a folded block above the wizard
  (Pages/ModelEditor.razor:90-102). It is the third source card of the Checkpoint step.
- **B 30. No wording about one installation.** "Folder already on the DGX" (Pages/ModelEditor.razor:2099), "MTP on
  the GB10 needs PIECEWISE; FULL crashed in cuBLAS in Phase 0" (:1148), "spike S1 measured 17–18 % below it"
  (ModelEditor/LlamaCppSection.razor:252), "available on … this box" (Pages/ModelEditor.razor:384), and the help
  texts (ModelFieldHelp.cs:20-21, :90, :101-105). Labels, hints and help name the node the user picked.

### Functional defects shown corrected

- **D-10. A refused delete is reported where the button is.** Today the refusal is written into the error callout
  at the top of the page after the dialog has closed (Pages/ModelEditor.razor:3322-3331). Option C prints it in the
  Delete card with the holder and what to do.
- **D-26. vLLM is offered only on a node that reports it.** Today the vLLM option is always rendered
  (ModelEditor/RuntimePicker.razor:43-58). In option C it is one of the runtimes a node reports, like the others.

### New in option C

1. **The save bar appears only when something changed.** Today Save changes and Cancel are always on screen
   (Pages/ModelEditor.razor:1313-1316). The bar lists the changed settings by name with old and new value, says how
   many need a restart, and has Discard and Save. Cancel to the model list is no longer needed on a clean form.
2. **Each tab label shows how many of its fields changed and whether one is invalid.** There is no such count
   today.
3. **A refused save names the tab and the field, with a button to it.** Today an invalid submit on Settings does
   nothing visible (Pages/ModelEditor.razor:1719-1726) and server refusals are written at the top
   (PlacementEditing.cs:330-354).
4. **A message in the product's words for every required and range field.** Eight fields have none today and fall
   back to the framework's text with the property name (Pages/ModelEditor.razor:3948-3988).
5. **A failed model shows its cause on Settings**, with the settings on this page that decide it (review MO-11).
   Today only the state badge says Failed.
6. **One control for an on/off setting.** "Keep serving during benchmarks and tuning" and "Start when the
   controller boots" are checkboxes today (ModelEditor/PlacementSection.razor:163-173; Pages/ModelEditor.razor:869,
   :1226-1235); the other on/off settings are switches.
7. **A field that does not apply is shown off, with the reason.** Today Mamba cache mode, Image digest and Basalt's
   container fields are left out when they do not apply (Pages/ModelEditor.razor:2560-2564, :1177, :758). A user
   who looks for them finds nothing.
8. **Registry login picks a saved token.** Today its name is typed into a text box (Pages/ModelEditor.razor:775).
9. **The help button is on every field** (review MO-13), with What it is, Why it matters and an Example as today
   (ModelEditor/FieldHelp.razor). The ten tag descriptions move from tooltips into the help of Tags
   (Pages/ModelEditor.razor:548-612).
10. **Where things are.** The fit check sits next to Memory budget; today it is in the Placement section
    (ModelEditor/PlacementSection.razor:132-150). Model path is in the Source card; today it is among the identity
    fields (Pages/ModelEditor.razor:542-547). For llama.cpp the GGUF file is the first field of Source; today it is
    a section of its own (:701-715). Per-GPU budgets are inputs on the GPU rows (ModelEditor/GpuPicker.razor:60-94).
    Settings has the Placement card on a one-node fleet too; today the node, the runtime and the GPUs are among the
    identity fields there (Pages/ModelEditor.razor:524-541).
11. **The tag box stops at 24 characters**, the limit of a tag (Pages/ModelEditor.razor:590;
    src/MirbadLLM.Core/ModelTags.cs:17).
12. **Add model shows nodes as cards with state and free memory**, and a node that can't take a model says why.
    Today it is a select (ModelEditor/PlacementSection.razor:18-40).
13. **Before a node is chosen, Add model lists all seven runtimes with the nodes that run each** (review MO-15).
    Today two disabled options show (ModelEditor/RuntimePicker.razor:9-29).
14. **Add model opens with the node filled in when it is started from a node** (review MO-16), and says so. The
    parameter exists today and nothing links with it (Pages/ModelEditor.razor:2135).
15. **A locked step and a blocked Next state their reason as text.** Today a locked step has a tooltip
    (Pages/ModelEditor.razor:115).
16. **A failed download shows its cause and its output without a fold**, with Retry download and Copy full output
    (today a "Full output" disclosure, Pages/ModelEditor.razor:441-469).
17. **Add model ends on the new model, and offers "Add and start".** Today "Add model" navigates to the fleet
    Overview with `?added=<id>` (Pages/ModelEditor.razor:3246-3249), and starting is a second visit.
18. **A refused Add is reported in the Review step** with a button to the step that holds the problem. Today the
    error is written above the stepper (Pages/ModelEditor.razor:63-80).
19. **Settings has a loading state.** The page shows a skeleton while the model, its node and the node's options
    are read.
