## 2. Serve: models, a model, logs, install from recipe, Playground

Read to the end for this area: `Pages/Models.razor`, `Pages/ModelOverview.razor`, `Pages/Logs.razor`,
`Pages/InstallModel.razor`, `Pages/Chat.razor`, `Ui/ModelHeader.razor`, `Ui/ModelLifecycle.razor`,
`Ui/ApplyChangesDialog.razor`, `Ui/ModelCapabilityPanel.razor`, `ModelEditor/RecipeTargetReport.razor`,
`ModelEditor/UnplaceModelDialog.razor`, `src/MirbadLLM.Web/UiFormat.cs` (crash note and failure summary),
`src/MirbadLLM.Orchestration/Multinode/MoveService.Recipes.cs`, `src/MirbadLLM.Orchestration/Recipes/InstallRecipe.cs`
and the bundled recipe file, `src/MirbadLLM.Core/DeploymentQualification.cs`. Paths below are relative to
`src/MirbadLLM.Web/Components/` unless they start with `src/`.

### Option B shows it wrongly

1. **B's requirement rows for Install from recipe are not the product's.** The product computes a fixed list:
   Platform, Runtime, Checkpoint verification, Engine image, one row per pinned checkpoint source, Model storage
   and Serving memory, each with its own state word such as "Compatible", "Agent upgrade required", "Build on
   target", "Download required", "Insufficient" or "Busy"
   (src/MirbadLLM.Orchestration/Multinode/MoveService.Recipes.cs:78-129). C uses these rows and words
   (`install.html`).
2. **B's start-attempts table on the failed model has no source.** The product keeps a crash count and prints one
   of two sentences: "Crashed N times, automatic restarts paused." or "Crashed, restarting (attempt N of M)."
   (src/MirbadLLM.Web/UiFormat.cs:214-219). C shows the count in the header and the callout, and the second
   sentence as its own state (`model-failed.html`).
3. **B's memory numbers for the failed model do not add up with its own fleet.** B names example-embed-small as the
   holder of GPU 1. On the node page GPU 0 holds that model and 7.4 GiB of other programs, and GPU 1 holds 13.6 GiB
   of programs outside MirbadLLM. C's fix table uses the node page's numbers (`model-failed.html#fix`).
4. **B lists four capabilities.** A chat model has seven rows: Chat, Tool calling, Vision (PNG), Vision (JPEG),
   Coding exercise, Embedding and Reranking (src/MirbadLLM.Core/DeploymentQualification.cs:9;
   Ui/ModelCapabilityPanel.razor:11, :127-134; Embedding and Reranking are always probed,
   src/MirbadLLM.Orchestration/DeploymentQualificationService.cs:112-124). C lists all seven (`model.html`,
   `model-failed.html#mf-cap`).
5. **B draws the Placement card for every model.** The product renders it only on a fleet with more than one node
   (Pages/ModelOverview.razor:167) and writes "Moves are not available on this master." when the move service is
   absent (:208). C keeps both rules; the second is the variant "No moves" (`model.html`).
6. **B's change 25 says the install only needs a result.** The install is the same durable placement operation as a
   move. It adds the model stopped, downloads and verifies the checkpoints, builds the image and places the model,
   and it runs on after the page has navigated to Settings (Pages/InstallModel.razor:73;
   src/MirbadLLM.Orchestration/Multinode/MoveService.Recipes.cs:131-151). C shows those steps as progress on the
   page (`install.html`, state "Installing").

### The review or the map names one place, the code has more

7. **Stop is off during a job, as Start is.** The map lists the job rule for Start only. Stop carries the same
   `disabled` condition and the tooltip "A benchmark or tuning job is measuring this model"
   (Pages/Models.razor:221-222). C writes the reason beside the button (`serve.html`, "Other row states").
8. **The failure summary has rules of its own.** It prefers the line that starts with "Cause:", falls back to "No
   details were reported.", and is cut to 200 characters by default and to 140 on the list
   (src/MirbadLLM.Web/UiFormat.cs:225-249; Pages/Models.razor:173). C shows the whole cause and gives the
   no-details case its own state (`model-failed.html`, "Failed, no details").
9. **D-01 has a second half.** After `?model=` fails to match a chat model the page falls back to the first model in
   its list (Pages/Chat.razor:359-370), and the list holds only models that are Ready and support chat
   (:402-403). An on-demand model that is Stopped cannot be picked either. C lists every model with the reason
   (`chat.html`).
10. **Send has four separate reasons for being off** (Pages/Chat.razor:293-299). The map says "disabled with
    reason". C prints the reason under the composer.

11. **The map's "start progress text" on a Ready model is the stall notice.** A Ready model whose requests run with
    no tokens reads "Stalled: N requests running and no tokens for M min, though its health check passes. Stop and
    start it.", and one that crawls reads "Slow: X tokens/s for M min with N running and N waiting."
    (src/MirbadLLM.Orchestration/ModelProgress.cs:59-65). The Overview and the list print it with a link to the log
    (Pages/ModelOverview.razor:48-54; Pages/Models.razor:177-180). Option B has no such state. C has the state
    "Stalled" with Restart and Log (`model.html`) and a row for it (`serve.html`, "Other row states").

### Not in the map

12. **Capability rows carry more than a state.** "Last recorded result was …" when the newest check differs
    (Ui/ModelCapabilityPanel.razor:21-24), and a summary of the automatic check with its attempt count (:25-28,
    :144-157). C shows "was Failed before" under the row and "auto 1/3" or "by hand" in the last column
    (`model.html`).
13. **Two refusals of a capability check.** "Enable admin login to run a capability check." (:100) and "The check
    could not be saved. Reopen the model and try again." (:112). A check button is also off while another check
    runs (:29-32). C shows the two texts as results of the Check… menu (`model.html`).
14. **Download is off while the log has no lines** (Pages/Logs.razor:30). C says "nothing to download yet" beside it
    (`model-logs.html`, "No output yet").
15. **The log reads the last 200 lines and then follows; the page keeps 2,000** (Pages/Logs.razor:44, :87). The map
    has both numbers in one quoted sentence. C states them in the footer and says that search and Download cover
    the lines on the page only (`model-logs.html`).
16. **What a recipe holds.** Model id and served name, runtime and image, the platform it needs (OS, architecture,
    memory model, CUDA compute capability), pinned checkpoint sources with sizes, budget, speculative method and
    tags (src/MirbadLLM.Orchestration/Recipes/InstallRecipe.cs:8-9 and the bundled recipe JSON). The page shows
    none of this before a node is picked. C shows it in "What this recipe installs" (`install.html`).
17. **The inventory read is limited to 10 seconds and has its own results.** "Unavailable" for a target that cannot
    be used and "Unknown" when the read fails (src/MirbadLLM.Orchestration/Multinode/MoveService.Recipes.cs:48-65).
    C has the state "Not read" (`install.html`).
18. **Serving memory "Busy" does not block an install**, because the model is left stopped (:125-129). C marks the
    row as a note and leaves Install on (`install.html`).
19. **An install of an existing model is refused** with "Model '<id>' already exists. Open its settings to manage
    its placement." (:151). C has the state "Exists" with a link to the model (`install.html`).
20. **Configuration changes with the runtime.** Pack for Basalt; Image and Extra args for SGLang, NIM, TensorFold
    and Basalt; Max sequences for the others (Pages/ModelOverview.razor:115-131). C draws the vLLM form and names
    the other forms in the page note (`model.html`).
21. **Playground limits and defaults.** Images may be PNG, JPEG, WebP or GIF (Pages/Chat.razor:214), at most 4 of
    8 MB each (:277-278). Temperature moves in steps of 0.05 and starts at 0.7 (:35-42, :303). Max tokens starts at
    1024, has a minimum of 1 and no maximum (:43-46, :304). Reasoning effort has the levels low, medium and high
    (src/MirbadLLM.Core/ReasoningEffort.cs:9). C names the image types in the refusal notice and bounds Max tokens
    by the model's context (`chat.html`).
22. **A stopped reply leaves no mark, and a failed request prints the exception text** (Pages/Chat.razor:421,
    :496-502). C marks a stopped reply "Stopped by you" and writes the cause of a failure in plain words
    (`chat.html`).

### Not verified

- Whether a scenario-suite job shows the "Benchmarking · API paused" chip on a model. `JobKind` has Benchmark and
  Tuning (src/MirbadLLM.Orchestration/Benchmarking/BenchmarkModels.cs:659-662); the failed-reply sample in
  `chat.html` names a suite job as the cause of the 503.
- Whether a running install can be cancelled. `install.html` offers no Cancel during "Installing".
- `ModelEditor/MoveModelDialog.razor` was not read again for this area; the Move dialog in the model header follows
  the reading of the earlier session.
- Sample figures with no source: node-a's free disk (812.4 GiB), the llama.cpp build number, download speed and
  step times on the install page.
