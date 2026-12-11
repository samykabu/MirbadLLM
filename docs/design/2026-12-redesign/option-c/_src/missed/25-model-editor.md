## 3. Model editor: Model settings and Add model

Read for this area: `Components/Pages/ModelEditor.razor` (4,177 lines), every file in `Components/ModelEditor/`,
`Components/Ui/TokenPicker.razor`, `Components/Ui/ApplyChangesDialog.razor`, `SettingChanges.cs`,
`PlacementEditing.cs`, `LlamaCppEditing.cs`, `ModelFieldHelp.cs` and the option lists in `src/MirbadLLM.Core` and
`src/MirbadLLM.Orchestration`. The field list that came out of it is `_work/fields25.tsv`: 36 fields for vLLM, 36 for
llama.cpp, 28 for MLX, 27 for SGLang, 17 for NIM, 28 for TensorFold and 25 for Basalt.

### What the function map lists wrongly or leaves out

1. **`?recipe=` loads a recipe, it does not only open a block.** The map says the parameter "only opens the Import
   a Model Almanac recipe disclosure". The page reads the published recipe with that id from the portal and shows
   "Invalid publication identifier." or "The portal recipe could not be loaded." when that fails
   (Pages/ModelEditor.razor:2012-2018). Option C reports both in the Recipe source of
   [model-new.html](model-new.html#n-recipe-l).
2. **A recipe has a fit rule the map does not mention.** It can be applied only when the chosen node reports the
   recipe's runtime and the node's default image has the recipe's digest. The refusal is "Select a node offering the
   recipe's runtime and pinned default image digest." (Pages/ModelEditor.razor:1393-1404). The file is read up to
   8,192 bytes (:1385). Applying it sets the id to `recipe-` plus 32 hex characters, the served name, the repo, the
   revision, the folder and the measured settings (:1405-1415). Option C lists the three requirements with their
   state before Apply, and says what the id starts as.
3. **The recipe check compares the wrong image for five runtimes.** For every runtime other than vLLM it reads the
   node's default llama.cpp image and digest (Pages/ModelEditor.razor:1396-1397). A recipe for MLX, SGLang, NIM,
   TensorFold or Basalt is therefore checked against the llama.cpp image. This is a defect for the owner to decide,
   not a design matter. Option C shows the rule as "the node's default image has the recipe's digest".
4. **No default, limit or validation message is in the map.** The ones the screens now state, from the source:
   memory budget 0.1 to 1,000 GiB, default 36 (Pages/ModelEditor.razor:3970-3971); context default 262,144 (:3963);
   concurrent requests default 16 (:3966); KV cache type default FP8 (:3960); prefix caching default on (:3977);
   tool and reasoning parser defaults `qwen3_coder` and `qwen3` (:3973-3974); idle stop 1 to 525,600 minutes
   (:4016-4018); MLX parallel requests 1 to 64 (src/MirbadLLM.Orchestration/Multinode/MlxArgsBuilder.cs:21, :69);
   12 tags of 1 to 24 characters (src/MirbadLLM.Core/ModelTags.cs:16-17). Each is in the hint or the help of its
   field on [model-settings.html](model-settings.html).
5. **Several required and range fields have no message of their own.** Served name, Model path, KV cache type,
   Context, Concurrent requests, Speculative tokens, Advertised context and Memory budget carry `[Required]` or
   `[Range]` without a message (Pages/ModelEditor.razor:3948-3988), so the framework's default text with the
   property name is what a user reads. Option C writes a message for each in the product's words, for example
   "Enter a budget from 0.1 to 1,000 GiB."
6. **The tag box accepts 40 characters, a tag may have 24.** `maxlength="40"` (Pages/ModelEditor.razor:590) against
   `MaxLength = 24` (src/MirbadLLM.Core/ModelTags.cs:17). The count line under Tags states 24.
7. **An invalid save does nothing on the Settings page.** The handler that opens the step of the first invalid
   field returns at once when the model is not new (Pages/ModelEditor.razor:1719-1726). The review saw the symptom
   (MO-12); this is the cause. Option C's save bar names the tab and the field.
8. **Fields that exist only in some cases.** Mamba cache mode is rendered only for hybrid architectures
   (Pages/ModelEditor.razor:2560-2564). Image digest is rendered only with an image override, and changing the
   image clears it (:1177, :2389-2397). Basalt's image, digest, environment and registry fields exist only when the
   node delivers Basalt as a container (:758, :3387-3389). TensorFold hides Draft model path for the `dspark`
   algorithm (:856). Reasoning effort is offered on four runtimes (src/MirbadLLM.Core/ModelCapabilities.cs:107).
   Option C keeps each field in its place and turns it off with the reason, or shows the two cases with a switch.
9. **The registry login token is typed by name.** It is a free text box (Pages/ModelEditor.razor:775), while the
   download step already has a picker of saved tokens (Ui/TokenPicker.razor:6-16). Option C uses the picker in both
   places.
10. **Save refusals from the server.** A save can be refused because the model was deleted meanwhile, because its
    placement changed while the page was open, or because a job holds it (PlacementEditing.cs:330-354). A delete
    has its own refusal text (:356-368). The map has one line for all of them. Option C shows them as the page
    states "Refused" and the Delete card state "Refused".
11. **The Apply dialog uses a third set of names.** The list of changes says "Max model len", "Max num seqs",
    "KV cache dtype" and "Compilation config" (SettingChanges.cs:40-67), whatever the form calls them. Its comment
    also says every setting except auto-start needs a restart (:14). Option C's save bar and Apply dialog use the
    names of the form.
12. **The Add model fit check is hidden until a checkpoint is chosen** (Pages/ModelEditor.razor:2601-2603). The
    Plan card of [model-new.html](model-new.html#plan) says "No fit check yet" with the reason.
13. **Placement is re-read every 5 seconds on a fleet of several nodes** (Pages/ModelEditor.razor:2045-2047).
14. **Help texts name one installation.** Examples: "The three checkpoints already on this box (Ornith-1.5-9B…)",
    "Phase 0: 23.4 -> 326.0 tok/s", "the DGX Spark's CPU and GPU", "7 GiB runtime overhead (measured on this box)"
    (ModelFieldHelp.cs:20-21, :90, :101-105, :115, :121); also "available on … this box" in the vLLM GGUF variant
    list (Pages/ModelEditor.razor:384). The review named three such strings (XC-05); the help file has many more.
    Option C writes every help text again in general words and names the node the user picked.

### What option B missed or drew differently

15. **Add model was one step.** B's `model-new` draws the Checkpoint step with its three sources and nothing else:
    no node or runtime choice, no GPUs, no GGUF variants or vision projector, no name, memory, tuning or review
    step, no failed download. Option C draws all six steps with their states.
16. **Model settings had no page states.** B switches the seven runtimes but does not show a refused save, the
    result of a save, a save while a job holds the model, the not-found page, the placement states (moving, moved
    but not started, not placed, moves unavailable) or a refused delete. All are on
    [model-settings.html](model-settings.html) behind the review switches.
17. **B printed the help under every field and had no help button.** Its page is 5,240 px tall at 1366. The
    product's help is a three-part panel per field (ModelEditor/FieldHelp.razor). Option C keeps the button on
    every field and one hint line where it carries a rule.
18. **B kept the two checkboxes the review named.** "Keep serving during benchmarks and tuning" and "Start when
    MirbadLLM starts" are checkboxes in B next to six switches (MO-14). Option C uses a switch for every on/off
    setting and checkboxes only where several items are picked from a list (GPUs, tags).
19. **Not in the source:** B and this screen show `--context-length` and `--max-running-requests` as SGLang Extra
    args. The editor has no field and no check for them, so the sample is SGLang's own flag names, not something
    the product reads.
