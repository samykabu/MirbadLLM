# Option C: what option B and the function map missed or got wrong

Option B and `current-functions.md` were made by another model. For option C the application source was read again,
area by area: every page in `src/MirbadLLM.Web/Components/Pages/`, the shell in `Components/Layout/`, the shared
pieces in `Components/Ui/`, `Components/ModelEditor/` and `Components/Widgets/`. This file lists what that reading
found: functions, fields, states, messages, limits and figures that the map does not list or lists wrongly, and
things option B shows wrongly or leaves out. Each entry gives the source location and the option C screen that now
shows it. The same items appear in [coverage.html](coverage.html) marked "found in source".

Paths are relative to `src/MirbadLLM.Web/` unless they start with `src/`. Line numbers are from the deployed build
in this worktree (`origin/main` plus one docs commit). The sections below follow the seven build areas.

## 1. Shell, Overview, system messages, sign-in, profile and error pages

Read to the end for this area: every file in `Layout/`, `Pages/Dashboard.razor`, `Pages/Monitoring.razor`,
`Pages/Login.razor`, `Pages/Profile.razor`, `Pages/Error.razor`, `Pages/NotFound.razor`,
`Widgets/FleetStatsPanel.razor`, `Widgets/ServiceLevelPanel.razor`, `Widgets/ModelTable.razor`,
`Ui/AttentionItems.cs`, `wwwroot/js/tour.js`, and the login, profile and rate-limit code in
`src/MirbadLLM.Web/Program.cs`, `AdminCredential.cs` and `SessionCookieValidation.cs`. `Widgets/SignalChart.razor`,
`Widgets/NodeScopeRail.razor`, `Ui/NodeGroup.razor` and `wwwroot/js/shell.js` were read for their markup and
messages only. Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or
`Program.cs` (which is `src/MirbadLLM.Web/Program.cs`).

### Option B shows it wrongly

1. **B's Availability reads 3 of 6. The product divides by the models that should run.** A Stopped model is left
   out: the denominator counts Ready, Starting and Failed (Pages/Dashboard.razor:775, :881). For the sample fleet
   that is 3 of 5. C shows "3 / 5" and labels the bar "Ready of not Stopped" (`overview.html`).
2. **B says the TTFT tile covers all Ready models.** It is the p95 of the slowest Ready model
   (Pages/Dashboard.razor:86). C's tile names that model.
3. **B's reset steps for a forgotten password do not work once the password was changed in the console.** B says a
   new `MirbadLLM__AdminPassword` replaces a password changed on the page. The code checks the saved hash file
   first and ignores the setting while the file exists (src/MirbadLLM.Web/AdminCredential.cs:18-21). The product's
   own steps say to delete `admin-password.hash` (Pages/Profile.razor:23). C lists four steps, with the file
   (`profile.html`, `login.html#lg-reset`).
4. **B's sign-in error says the pause comes "after several wrong tries".** The limiter counts every try, right or
   wrong, 5 a minute per address, and shares the count with the password checks on the Services page
   (Program.cs:170-171, :312, :326). C says "5 tries within a minute" and says the count is shared.
5. **B's Error page says the fleet is not affected and jobs keep running.** The page knows only the request ID
   (Pages/Error.razor:11-14, :25-26). C does not make that claim (`error.html`).
6. **B leaves out four things the Overview has today.** The three Next links (Pages/Dashboard.razor:229-236), the
   "No requests" traffic tile with its reason (:91-98, :444-446), the "monitoring isn't running" state (:46-52) and
   the All models link in the header (:33). All four are in C (`overview.html`, states "No traffic" and "No
   history").

### The review or the map names one place, the code has more

7. **AC-12 names one message for two causes. There are three causes and two different answers.** A wrong password
   and an expired form token both redirect to the page with the same message (Program.cs:286-289, :298). The rate
   limit never reaches the page: it answers with a text-only page, "Too many attempts. Try again in a minute."
   (Program.cs:159-171). So the sentence "or too many attempts" on the page (Pages/Login.razor:21) describes a
   case the page is never shown for. C has one state per cause (`login.html`).
8. **AC-13 names one merged error on Profile. The endpoint has four more outcomes with no message.** A new
   password equal to the current one is refused (src/MirbadLLM.Web/AdminCredential.cs:36) and shows the same
   paragraph, which does not mention it (Pages/Profile.razor:14). An expired token returns a bare 400
   (Program.cs:319), the rate limit a bare 429 (:326), and success redirects to Sign in with no message (:325).
   C shows each (`profile.html`, `login.html` state "Password changed").
9. **FL-02 names two request figures. The page has three failure figures.** The KPI tile "Error rate" is the
   router's count since the master started (Pages/Dashboard.razor:454-458). The Signal fact "Errors" is the share
   in the window (:1019, :1048-1050). The Leaderboard column is per model since start
   (Widgets/ModelTable.razor:77-91). C keeps one of each kind and labels it: the tile counts the window, Fleet
   totals hold the since-start figure, the Leaderboard column says "since start".
10. **SH-05 and D-16 are about the attention count. Its definition is narrower than the pages suggest.** It counts
    models that are Failed, Starting, Stopping, stalled or slow, and nodes that are not Online or are draining. A
    node waiting for approval, a revoked node and every job are left out (Ui/AttentionItems.cs:16-34). A fleet
    whose only problem is a node waiting for approval reads 0.

### Not in the map

11. **The tour starts by itself.** On the first visit to `/` it opens after 900 ms (wwwroot/js/tour.js:316-320).
    The map lists only the buttons.
12. **The forgotten-password steps are behind the sign-in.** They exist only on Admin profile
    (Pages/Profile.razor:23), which needs a session. C repeats them on Sign in (`login.html#lg-reset`).
13. **A password change ends every session.** The cookie carries a stamp of the saved password and is rejected
    when the stamp no longer matches (src/MirbadLLM.Web/SessionCookieValidation.cs:40; Program.cs:306). The button
    says "and sign out" but nothing says other browsers are signed out too.
14. **The admin appears in the audit log as `admin:` plus a hash of the session id** (Program.cs:301-305). No page
    tells the admin this name. C prints it on Admin profile.
15. **What's new shows nothing when the browser cannot store its marker, and nothing on a first visit**
    (Layout/WhatsNew.razor:49-62). C's page says both (`system-states.html#whatsnew`).
16. **Both recovery notices are announced as alerts** (Layout/RecoveryBanner.razor:9, :19). The second one, "the
    option is still set", stays on every page, so a screen reader hears it on every page. C makes it a status
    line.
17. **The node chips exist only with several nodes.** "N nodes not serving" and "N nodes degraded" are inside the
    multi-node branch (Layout/StatusReadout.razor:9, :35-48); a single node shows Free and GPU instead (:51-80).
18. **The shortcuts dialog has a note** that the keys work anywhere except while typing in a field
    (Layout/MainLayout.razor:159).
19. **A node's "stopped models" count includes failed ones.** It is the model count minus the Ready count
    (Pages/Dashboard.razor:210). C names failed, starting and stopped apart on each node row.
20. **The Overview one-time tip explains the dash**: "a '—' means the node does not report that value"
    (wwwroot/js/tour.js:72). C writes "not reported" in the cell.

### Not verified

- The Signal help says the samples are 2 seconds apart (Pages/Dashboard.razor:271-275) while the lead of the same
  card says "last 5 s" from the bucket size (:123, :312). Which one the running product shows was not checked;
  the application was not started.
- Whether the KPI strip keeps live values when monitoring is not running. C's "No history" state keeps the tiles
  and empties Signal and the Leaderboard, following the message at Pages/Dashboard.razor:46-52.
- The figures C adds to the sample fleet for this page (42 req/min, TTFT 0.88 s, 6 of 630 failed, 133,823 routed,
  1.84 M served, node temperatures and power) are made up to be consistent with the other screens. They come from
  no running system.
- The sample is not consistent about versions: the Help menu and What's new say v1.0.0, and the Activity item for
  node-b says the master is 0.9.4. Both texts come from the shared shell and the other areas' screens and were
  left as they are.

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

## 4. Evaluate: benchmark, tune, run a suite, the job

Read for this area: `Pages/ModelBenchmark.razor`, `Pages/ModelTune.razor`, `Pages/BenchmarkJobs.razor`,
`Pages/JobResults.razor`, `Ui/EvidenceBoard.razor`, `Ui/SuiteBaselineResults.razor`, `Ui/ScenarioShare.razor`,
`Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, `Ui/TrialReviewSummary.razor`, `Ui/StartJobDialog.razor`,
`Ui/JobProgressPanel.razor`, `Ui/BenchmarkResultView.razor`, `Ui/BenchmarkCompare.razor`,
`Ui/ApplyChangesDialog.razor`, and in `src/MirbadLLM.Orchestration/Benchmarking/`: `BenchmarkJobResults.cs`,
`ScenarioBatches.cs`, `ScenarioJobs.cs`, `WorkloadProfiles.cs`, `SearchPlanner.cs`, `TuningSupport.cs`. Paths
below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or `Orchestration/`.

### Option B shows it wrongly

1. **B's failed job says the two measured models are "back and verified Ready".** The product does not verify a
   deployment that came back while another one on its node still needs recovery: it reads "Settled, not
   verified" with the note "Not listed as needing recovery, but not verified: another deployment on the node
   still needs recovery." (Orchestration/Benchmarking/BenchmarkJobResults.cs:290-294). C shows that word until
   the retry succeeds (`evidence-failed.html`, review aid "Restored after a retry").
2. **B's benchmark result mixes workloads.** It shows an Interactive chat run with tool calls, a shared prefix
   and N = 4 and 8 levels. A workload preset measures 256 and 1,024 output tokens at N = 1 and 16, one cold long
   prompt and the mixed workload; the N = 1/4/8/16 ladder belongs to the Classic suite only
   (Pages/ModelBenchmark.razor:66-109; Orchestration/Benchmarking/WorkloadProfiles.cs:60-125). C shows what the
   chosen workload measures and writes "not part of this workload" for the rest (`model-benchmark.html`).
3. **B's "Not supported" tuning example is a model on MLX.** The tuner supports MLX. The refusals are NIM,
   TensorFold, a task that cannot be tuned and rerankers (Pages/ModelTune.razor:26-37;
   Orchestration/Benchmarking/TuningSupport.cs:18-36). C shows the NIM sentence and lists the others
   (`model-tune.html`, "model: Not tunable").
4. **B says the runner's settings "override" a chosen suite.** With a suite chosen the Run settings fieldset is
   disabled; the suite's values are used (Pages/BenchmarkJobs.razor:59). C shows them locked with the reason and
   the way to change them (`job-runner.html#why-jr-lock`).
5. **B draws the start form and the running panel side by side.** In the product the running panel takes the
   form's place, and on Tune the live "Measured so far" table takes the result's place
   (Pages/ModelBenchmark.razor:34-42; Pages/ModelTune.razor:56-66). C follows the product.

### The review or the map names one place, the code has more

6. **A job takes its nodes in order and stops at a node that is not settled.** Targets are ordered by node, then
   id (Orchestration/Benchmarking/ScenarioBatches.cs:126); a failed scenario run ends the job (:394, :424, :448).
   So after a failure on node-a the deployment on node-c is "Not reached: the job stopped on node-a before
   node-c" and its restoration is Not needed (BenchmarkJobResults.cs:266-283). EB-05 and the map describe "not
   reached" inside one deployment only. C draws both cases (`evidence-failed.html#p-failed`, `#p-trials`).
7. **A second way to end Interrupted.** When a restoration does not settle and nodes remain, the job is saved as
   Interrupted with the note "Serving restoration paused the remaining nodes." (ScenarioBatches.cs:443-447). The
   map knows Interrupted only as "no live runner". C names it in the footer of What failed; it is not drawn as a
   state of its own.
8. **A job restores the serving set it found on the node, which can include models it never measured**
   (BenchmarkJobResults.cs:284-296: "Not paused or relaunched by the job; another deployment on the node still
   needs recovery."). The sample in KIT.md (example-planner-3b not back on node-a) is such a model; C marks it
   "not under test".
9. **Three reasons a trial has no result**, not one: "The job stopped before this trial.", "No live runner: the
   job was interrupted before this trial." and "No record: the execution ended before this trial."
   (BenchmarkJobResults.cs:128, :222). All three are written on the trial panes.
10. **The context-windows field throws.** The value goes to `int.Parse`; a letter gives the raw exception text
    in the status line (Pages/BenchmarkJobs.razor:198, :250). B's item 33 names it; the review does not. C checks
    while typing (`job-runner.html#err-jr-win`).
11. **Applying a tuning candidate saves before it asks.** The candidate is written first, then the restart
    question appears (Pages/ModelTune.razor:1010-1062). C asks once, before anything is saved
    (`model-tune.html#dlg-tu-apply`).

### Not in the map

12. **A whole window can be skipped**: "Skipped: unsupported context or insufficient room for output.", recorded
    as repetition 0 and shown as "whole window" (Orchestration/Benchmarking/ScenarioJobs.cs:166;
    Pages/JobResults.razor:213). C draws it as one wide cell and says so in the runner's plan.
13. **Scenario-level refusals**: "This scenario requires a vision model.", "The latest vision probe failed. …",
    "Start the model before running a scenario." (a stopped model is accepted when the job may start it) and
    "The running configuration differs from the saved model. Reconcile it before a context sweep."
    (ScenarioJobs.cs:140-149). Written on the Skipped pane of both job screens.
14. **Baseline-only jobs hide the suite, the protocol tick and the repetitions** (Pages/BenchmarkJobs.razor:18-26,
    60-68). Drawn as the "Baseline only" state of the runner.
15. **Search has no Quick on llama.cpp, MLX and SGLang**, and Quick varies two settings only
    (Pages/ModelTune.razor:122-135; Orchestration/Benchmarking/SearchPlanner.cs). Tuning may start from a stopped
    model (Pages/ModelTune.razor:146, :527).
16. **Noise has three states**: Quiet, Noisy with reasons, and unknown when there is no telemetry
    (Ui/BenchmarkResultView.razor:11-38). The map lists a "Noisy chip".
17. **The start dialog has two pause texts**, global and scoped to the node, and a 5 s GPU check with four
    outcomes (Ui/StartJobDialog.razor:13-50).
18. **Stale job restoration reads "Unverified"** and offers no action (Pages/JobResults.razor:63-66). C writes
    "Not verified" and adds "Check node-a", a link to Services for that node.

### Not verified

- Whether a single trial that times out makes the scenario run Failed (and stops the job) or Partial. The
  sample follows KIT.md: the job failed at 4K·2.
- Whether the retry of a restoration is offered on a stale job. C does not offer it there.

## 5. Library: results library, scenarios, reviews, saved runs, publishing

Read for this area: `Pages/BenchmarkLibrary.razor`, `Pages/Scenarios.razor`, `Pages/ScenarioReviews.razor`,
`Pages/SavedRuns.razor`, `Pages/AlmanacSettings.razor`, `Ui/ScenarioRubric.razor`, `Ui/ReviewOutput.razor`,
`Ui/TrialReviewSummary.razor`, `Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, and in
`src/MirbadLLM.Orchestration/Benchmarking/`: `Scenarios.cs`, `ScenarioInputs.cs`, `ScenarioReviews.cs`,
`ScenarioBatches.cs`, `ScenarioSuites.cs`, `AlmanacPublisher.cs`, `PublicationLedger.cs`. Paths below are relative
to `src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`.

### Option B shows it wrongly

1. **B's scenario list has an "Archived" group with a way to restore.** Archiving writes a marker for the
   scenario id and nothing in the code clears it (Orchestration/Benchmarking/Scenarios.cs:52-59). C's archive
   confirmation says that this screen cannot bring the scenario back (`scenarios.html`, "Archive…").
2. **B's example dialog says four fields are overwritten.** The preset button first resets the form to a new
   scenario, which clears the input files, the expected fields and the review criteria, and then fills title,
   description and prompt (Pages/Scenarios.razor:127-133, 109-114). C's dialog says that a new scenario is started
   and names what starts empty.
3. **B publishes a benchmark "as revision 3" and its Publishing page has a Revision column with "2 of 2".** A
   benchmark is published with no previous publication (Pages/SavedRuns.razor:194), and the tuning panel on Saved
   runs does not allow revisions (Pages/SavedRuns.razor:134; Ui/AlmanacSubmit.razor:11, 22, 38). The portal is asked
   with a key made from the run, and a second, different snapshot of the same run is answered "The portal already
   has a different snapshot for this run." (Orchestration/Benchmarking/AlmanacPublisher.cs:109-111, 121). C has no
   revision wording on Saved runs or Publishing.
4. **B's Publishing page offers "Publish it again from Saved runs" on a withdrawn record.** The publisher has an
   answer for exactly that case, "This snapshot was withdrawn." (AlmanacPublisher.cs:122). C's withdraw
   confirmation says that publishing again can be refused.
5. **B's Publishing page shows "Last check 1 min · all statuses read" and "Paired since 2 Dec 10:40".** Nothing
   checks all publications: a record changes only when an admin publishes, withdraws or checks one run
   (Orchestration/Benchmarking/PublicationLedger.cs:7-12). The pairing page reads only whether a credential exists
   (Pages/AlmanacSettings.razor:21). C shows neither.
6. **B's pairing errors include "the portal could not be reached".** Every refused pairing request gives one
   message, "Pairing failed. Check the invitation and its expiry." (AlmanacPublisher.cs:51); a network failure
   prints the framework's own text (Pages/AlmanacSettings.razor:26). C has one failed state, written at the field.

### The review or the map names one place, the code has more

7. **BT-10 says Pair is enabled with an empty field. The rule is a length rule.** An invitation shorter than 32 or
   longer than 256 characters is refused, with the same sentence that also covers a missing portal address:
   "Enter a valid invitation and configure a portal origin." (AlmanacPublisher.cs:42-43). C separates the two
   cases: the length rule is at the field, and a missing portal address is its own state.
8. **BT-10 says the credential cannot be seen once paired.** It is a saved token named "Almanac " plus the portal
   address, or a publisher token in the master's configuration, which wins (AlmanacPublisher.cs:16, 29-36). C names
   which one is in use and links to Saved tokens. With a configured token, pairing from the page is refused
   ("This instance already has a publisher credential.", AlmanacPublisher.cs:44), so C shows that state without
   Pair again or Unpair.
9. **RV-01 describes a link to an unavailable trial. A plain visit has the same gap.** With no `run` in the
   address nothing is opened at all and the page shows only selectors (Pages/ScenarioReviews.razor:83). C opens the
   newest group on arrival.
10. **RV-02 concerns the prompt. The difference exists only for built-in scenarios.** The trial prompt comes from
    the catalogue for a built-in scenario and is the saved prompt otherwise (Orchestration/Benchmarking/
    Scenarios.cs:7-8). C always shows the trial's prompt and names the window and repetition.
11. **SD-01 says Archive gives no warning. Its effect on suites is also unstated.** An archived scenario cannot be
    added to a suite (Orchestration/Benchmarking/ScenarioSuites.cs:33), and a saved suite that already holds it
    keeps running it (Orchestration/Benchmarking/ScenarioBatches.cs:117). C's confirmation says both.
12. **BT-07 concerns the publication filter. The check behind it is skipped when unpaired.** With no credential
    every row reads "Publisher unpaired" and no status is asked (Pages/BenchmarkLibrary.razor:135-136). C shows a
    dash in that state and one line that says why, with a link to Publishing.

### Not in the map

13. **The results library has no loading state**, so the empty text can show before the data arrives
    (Pages/BenchmarkLibrary.razor:65-66). C has a loading state.
14. **The tuning winner sentence is hidden until a profile is chosen** when a family has more than one winning
    profile (Pages/BenchmarkLibrary.razor:40-54). C preselects the newest.
15. **A run with no hardware record reads "Hardware unrecorded"** (Pages/BenchmarkLibrary.razor:79). C's hardware
    filter has an "Unrecorded" choice for those runs.
16. **Saving a scenario needs a title, a description and a prompt**, and the refusal is the framework's own
    sentence (Orchestration/Benchmarking/Scenarios.cs:73-75; Pages/Scenarios.razor:125). C marks the empty field.
17. **Limits the designer never states:** at most 4 input files with unique names (Scenarios.cs:79); a file up to
    4 MiB with a portable name and a selection up to 150 characters (Orchestration/Benchmarking/
    ScenarioInputs.cs:66-67); a PDF page from 1 to 10,000 (:83); a worksheet range up to 4,096 cells (:129);
    expected answer as a JSON object of 1 to 32 named fields, each name up to 80 and each value up to 4,096
    characters (:41-44). C prints each limit at its field.
18. **Attached files are listed with internal mode words** such as "pdf-text" and "pdf-image"
    (Pages/Scenarios.razor:44). C says "Document text" and "Rendered image (vision models)".
19. **Save is off while a file is picked or being added, with no reason shown** (Pages/Scenarios.razor:55). C
    prints the reason beside Save.
20. **Only finished runs of a scenario with review criteria are listed for review**, and only trials that have an
    output (Pages/ScenarioReviews.razor:80-81). C's empty state and its "Trial gone" state say so.
21. **The lowest score is 0 for one criterion**, "Functional checks" of the built-in game scenario, and 1 for
    every other (Orchestration/Benchmarking/ScenarioReviews.cs:17-18; Pages/ScenarioReviews.razor:42).
22. **A blind vote is saved on the click and the form is then locked**; the two model names appear only after it
    (Pages/ScenarioReviews.razor:54, 57, 33). The reviewer then has to find the next group in the selector. C adds
    "Next comparison".
23. **Blind comparison is off for a group with one model, with no reason** (Pages/ScenarioReviews.razor:16).
24. **The preview starts closed** and is a sandboxed frame with no network access (Ui/ReviewOutput.razor:22, 10,
    19). C keeps that and gives one control for Off, Mobile and Desktop.
25. **The review summary holds wins, losses, ties, "cannot judge" and comments** and the page shows only reviewer
    counts and mean scores (Orchestration/Benchmarking/ScenarioReviews.cs, `ReviewSummary`;
    Ui/TrialReviewSummary.razor). C shows the mean beside each criterion and does not show the blind counts on the
    review screen, where they could steer a vote.
26. **Saved runs has no delete and no compare.** No code path deletes a saved benchmark or tuning run. C adds
    neither; "Compare…" is a link to the model's Benchmark page, which has the comparison.
27. **The optional evidence of a benchmark is offered per run and only when the run has that evidence**, and only
    for a run that completed with a result (Pages/SavedRuns.razor:64-84). A tick never carries over to another
    run (:170).
28. **Changing the family override resets the export preview** (Pages/SavedRuns.razor:47, 157).
29. **A snapshot larger than 256 KiB is refused before sending** ("Snapshot exceeds 256 KiB. Share fewer outputs.",
    AlmanacPublisher.cs:105).
30. **The publish errors are five fixed sentences**: credential rejected, a different snapshot already exists for
    the run, the snapshot was withdrawn, the format was not accepted, not confirmed with the HTTP status
    (AlmanacPublisher.cs:118-126), and an invalid receipt (:132).
31. **The installation keeps a ledger of what it published**: source, publication id, when recorded, when
    withdrawn. A publication made before the ledger existed appears after a status check. No page lists it
    (Orchestration/Benchmarking/PublicationLedger.cs:7-16, 60). C lists it on Publishing.
32. **The public link of a record can be built from its id** (AlmanacPublisher.cs:134), so the list can offer
    "Open publication" although the ledger stores only the id.
33. **A failed pairing leaves a saved token named "… pending" behind**, which the next attempt reuses
    (AlmanacPublisher.cs:45-47). The page does not mention it.
34. **The withdrawal panel catches every error and prints its raw text** (Ui/AlmanacWithdrawal.razor:37, 55), and
    "Confirm withdrawal" is a plain button under one sentence, with no dialog (:8-9).
35. **The portal address must be https with no path** (http only for the local machine); any other value counts as
    not set (AlmanacPublisher.cs:18-27). The page then shows an empty destination.

### Not verified

36. What Model Almanac does with a withdrawn run that is published again. The code only holds the sentence for
    the refusal (AlmanacPublisher.cs:122); the portal is another system.
37. Whether a saved token keeps its creation time. C shows no pairing date for that reason.
38. Whether deleting the "Almanac …" token on the Saved tokens page is possible today. The publisher would then
    read as unpaired (AlmanacPublisher.cs:34-35, 38). C's Unpair is described as deleting that token.
39. What makes a model's history unreadable ("No readable runs for this model.", Pages/SavedRuns.razor:50). C's
    state repeats the fact and gives no cause.
40. The contents of a published snapshot. The JSON in the mock-up is a shortened illustration; the real fields
    come from `BenchmarkPublicationPreview`, which was not read.

## 6. Operate: nodes, a node, add node, services

Read to the end for this area: `Pages/Nodes.razor`, `Pages/NodeDetail.razor`, `Pages/Services.razor`,
`Ui/AgentUpdatesCallout.razor`, `Ui/AgentUpdatePanel.razor`, `Ui/NodeRowMenu.razor`, `Ui/NodeActions.cs`,
`Ui/NodeActionDialogs.razor`, `Ui/PendingNodeFacts.razor`, `Ui/NodeStorageCleanup.razor`, `Ui/GpuHeadroom.cs`,
`Ui/AddNodeDialog.razor`, `Ui/JoinCommandView.razor`; `Ui/NodeServices.razor` and `Ui/MemoryHeadroom.razor` for
their markup and messages. Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with
`src/`.

### Option B shows it wrongly

1. **B's GPU table has Temperature, Power and Models columns. The product has none of them.** The table is GPU,
   VRAM total, Used, Free, Reserve, Utilization (Pages/NodeDetail.razor:955-962), and the Apple row says power
   and temperature are not reported (:906-911). C keeps the product's columns and adds two it can compute from
   data on the page (`node.html#t-gpus`).
2. **B used Ollama and ComfyUI as sample services.** The product's own messages name Ollama, LM Studio and
   ComfyUI as examples (Ui/NodeServices.razor:102, :122, :910), which is where the names came from. C uses
   neutral names in the samples and "system services" in the messages (`services.html`).
3. **B's change 50 cites :1795-1808 for a digest check.** Those lines are the plain inputs; the page checks only
   the reserves and the number of starts (Pages/NodeDetail.razor:1899-1942). The check is a change C makes, shown
   as the "Invalid" state (`node.html#t-settings`).

### The review or the map names one place, the code has more

4. **The stale stamp is on the Nodes list too.** `_loadedAt` advances after a failed read there as well
   (Pages/Nodes.razor:244-251); D-18 and FL-16 name only Node detail. Shown corrected on `operate.html` (Not
   read) and `services.html`.
5. **The always-green result message is on three pages.** FL-09 names Nodes; the node page and the services
   notice use the same ready style for every outcome (Pages/NodeDetail.razor:67; Ui/NodeServices.razor:37-42).
6. **"Rekey" shows in more places than FL-08 lists**: the confirm "Create rekey command", the label "Rekey token"
   (Ui/JoinCommandView.razor:55, :91) and the CA rotation text "re-pair it (rekey)"
   (Pages/NodeDetail.razor:1512). C writes "Re-pair" in all of them (part `node-dialogs`, `node.html#t-settings`).
7. **The error on the Nodes list prints the exception text** (Pages/Nodes.razor:246). C gives the cause in plain
   words and keeps the last reading (`operate.html`, Not read).

### Not in the map

8. **Why an agent cannot be updated from the master: five fixed reasons** (not reachable, an update already
   running, no update helper yet, no bundle for its system, already on this build;
   src/MirbadLLM.Web/Api/NodeAgentUpdates.cs:40-63). The map says "blocker". Listed in
   `operate.html#dlg-update-all`; the no-helper case is the "By hand" state of `node.html#t-overview`.
9. **The automatic updater works one node at a time** (src/MirbadLLM.Web/Api/AgentFleetUpdates.cs:96), and the
   switch shows to an admin even when no agent is outdated (Ui/AgentUpdatesCallout.razor:17-22). Stated in
   `operate.html#dlg-auto-update`.
10. **The agent update panel shows only when the builds differ or an update ran**, and a failed update prints the
    raw outcome (Ui/AgentUpdatePanel.razor:58). C: the Healthy state says when the panel shows; "Rolled back" puts
    the outcome in words (`node.html#t-overview`).
11. **A pending node can be approved only after it has sent a key** (Ui/NodeActions.cs, CanApprove). C shows
    Approve… off with "Not enrolled" (`operate.html`, Other states).
12. **The check that decides whether a row gets a menu counts Approve, Reject, Drain and Revoke, not Re-pair**
    (`HasAny`, Ui/NodeRowMenu.razor:114-115). Whether a row exists where Re-pair is the only action was not
    checked. C gives every enrolled row the menu (`operate.html`).
13. **Rotate certificate is offered only when the rotation service runs and the node is serving**
    (Ui/NodeRowMenu.razor:27, :73). The item is missing otherwise, with no reason. C keeps it with the reason
    (`operate.html`, Other states).
14. **The certificate warning starts 30 days before expiry** (Pages/Nodes.razor:390). An offline node with no
    status gets the reason "The master has no live status for this node yet." (:527). Both are rows of
    `operate.html`, Other states.
15. **The node's own status (downloads, clock) is read apart, with a 5 s limit and its own error**
    (Pages/NodeDetail.razor:223, :467), and the Downloads section shows only when that read worked (:1183). Said in
    the Not read message and the Downloads footer (`node.html#t-operations`).
16. **Clock limits**: Degraded above 30 s, and above 5 min the agent refuses changes
    (Pages/NodeDetail.razor:522-542). In the "Other" reasons of `node.html#t-overview`.
17. **The models table of a node also lists a model that runs there without being placed there, and shows no
    state when the runtime has not reported** (Pages/NodeDetail.razor:1034). Footer of the Models card
    (`node.html#t-overview`).
18. **Budget and measured use can disagree, and the headroom bar then says which figure it draws**
    (Ui/MemoryHeadroom.razor:48-50, :75). Footer of the Headroom card.
19. **The history reads the last 200 audit lines, and an action without a label shows as recorded**
    (Pages/NodeDetail.razor:154, :1333-1357). Clear history shows only when there are lines, and a failed write
    prints the exception (:1195-1207). `node.html#t-operations`.
20. **Unused model files leaves out partial downloads and folders in use** (Ui/NodeStorageCleanup.razor:48), and
    has no login check. Stated in `node.html#dlg-unused`.
21. **Settings messages and rules**: "Memory reserve is required (0 for none)", a GiB number such as 8 or 4.5, a
    whole number of starts, "Nothing to save: the settings are unchanged" (Pages/NodeDetail.razor:1865-1942).
    Save sends only the changed fields. Other addresses accept spaces, commas and line breaks (:1901) while the
    hint says one per line. `node.html#t-settings`.
22. **The settings form is reset after any node action** (Pages/NodeDetail.razor:675), so an unsaved edit is
    lost when you drain or rotate. C keeps "Not saved" and the change list in the card footer; the reset itself
    is a product fix that the mock-up cannot show.
23. **Node id rules**: 1 to 40 characters, one reserved id, the id of a revoked node cannot be used again, and an
    enrolled id must be re-paired (Ui/AddNodeDialog.razor:249-273). A failed read of the node list says the master
    still refuses a taken id (:221). `add-node.html#an-details`.
24. **The wizard looks for the enrolment every 2 s and closes itself when the node was approved elsewhere**
    (Ui/AddNodeDialog.razor:164, :442-448). The token lives only while the dialog is open (:519-535).
    `add-node.html#an-approve` and the footer of step 2.
25. **macOS has one form of the join command; the prompt form shows for Linux and Windows only when the page can
    rebuild the master's line** (Ui/JoinCommandView.razor:101-104, :217-239). The Windows notes say where the
    token stays visible (:83-88). `add-node.html#an-join`.
26. **Withdraw has two outcomes**: "was withdrawn; it no longer works" and "No unused join token was left"
    (Ui/AddNodeDialog.razor:395-397). `add-node.html#dlg-withdraw`.
27. **Services rules the map leaves out**: Protect acts at once while Unprotect asks (Ui/NodeServices.razor:303,
    :1513); turning autostart off asks only for a protected service (:1585-1596); the typed confirmation is the
    unit name, not the display name (:610); autostart reads On, Off or "Fixed" with a detail (:1738-1740).
    `services.html#svc-managed` and part `svc-dialogs`.
28. **Why a node cannot manage services differs by system** (Windows agent too old or the feature off, macOS
    without the host agent, no host-service support; Ui/NodeServices.razor:904-916). `services.html`, Unsupported.
29. **The disk-low reason carries steps per system and a link to Apple's or Microsoft's guide**
    (Pages/NodeDetail.razor:761-792). C gives the short step and the cleanup action; the external link is not
    drawn (`node.html#t-overview`, Other).

## 7. Backups, restore, releases and Access

Read for this area: `Pages/Releases.razor`, `Pages/Connect.razor`, `Pages/McpSetup.razor`, `Pages/ApiKeys.razor`,
`Pages/Tokens.razor`, `Ui/AccessHeader.razor`, `Ui/TokenPicker.razor`, `VsCodeSnippet.cs`, `Mcp/McpToolCatalog.cs`
and the tool classes in `Mcp/` to the end; `Pages/Backup.razor` for the whole Restore tab (:393-1072) and the code
behind it (:1100-1130, :1274-1286, :1501-1615, :1728-2129), and for the Back up tab by its anchors (see "Not
verified"). Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or name a
file outside `Components/`.

### Option B shows it wrongly

1. **B's restore has five steps with Confirm and Result as steps of their own.** In the product the confirmation
   is a dialog that prints the plan lines (Pages/Backup.razor:1056-1071, :1833-1927), and the result is shown in
   the place of the progress (:532-610). C keeps both as they are: the dialog opens from step 3
   (`restore.html#rs-choose`) and the fourth step is progress and result in one pane (`restore.html#rs-run`).
2. **B's change 68 reads "Confirm Edit scopes" and cites Pages/ApiKeys.razor:91-97.** Those lines are the Delete
   button of a revoked key. Edit scopes already opens a dialog with Save scopes and Cancel (:82-85, :168-179).
   What is missing there is a sentence on what the client loses and a reason when Save is off; C adds those
   (`keys.html#dlg-scopes`).
3. **B prints fleet recovery under the configuration import on one page.** The product shows one or the other:
   the mode is chosen in step 1 (Pages/Backup.razor:613-643) and the fleet preview, its dialog and the installed
   state replace the import steps (:393-530). C does the same; the review aid of `restore.html` switches the flow.

### The review or the map names one place, the code has more

4. **D-04 names the curl snippet; the VS Code entry has the same fault.** `CurlText` always calls
   `/chat/completions` (Pages/Connect.razor:365-369), and `VsCodeSnippet.cs` writes a `/chat/completions` url for
   every callable model, an embedding model included. C sends an embedding model to `/v1/embeddings` in the curl
   tab and leaves it out of the VS Code entry with a line that says so (`access.html#c-curl`,
   `access.html#c-vscode`).
5. **AC-07's sentence is wrong in one more way.** The "Start when a request names them" list takes a model that
   starts on request when it is Stopped and also when it is Failed (Pages/Connect.razor:300), and both count as
   callable for the snippets (:301-302). The map lists the group without the Failed case. C's sample puts its one
   failed model under "Not callable right now" (`access.html`); see "Not verified".
6. **AC-01 names the backdrop click; Esc does the same.** `CloseAddAsync` clears the created key
   (Pages/ApiKeys.razor:265-271) and both the backdrop (:109) and Esc (:273-278) call it. C keeps the key for both
   (`keys.html#dlg-addkey`, state Created).
7. **AC-02's dates are the server's local time, with no zone printed** (`ToLocalTime().ToString("yyyy-MM-dd
   HH:mm")`, Pages/ApiKeys.razor:63, :73; the same on Tokens, Pages/Tokens.razor:37-69). C prints UTC and says so
   in the column head (`keys.html`, `tokens.html`).
8. **The map's "disabled with 0 selected" for the Restore button is D-20 seen from the page.** The button counts
   ticked models only (Pages/Backup.razor:1043-1047), so the six options under the table cannot be restored
   alone. C counts every ticked part (`restore.html#rs-choose`, review aid No model and Nothing).
9. **Fleet install has two reasons to be off, printed as one note.** `!IsEmpty || Pki is null`
   (Pages/Backup.razor:495). C has one state for each (`restore.html`, review aid Fleet: not empty, Fleet: no CA).

### Not in the map

10. **An uploaded backup may be 16 MiB at most** (`src/MirbadLLM.Orchestration/Recovery/BackupService.cs:61`). C
    states the limit beside the file input and shows the refusal (`restore.html#rs-file`, review aid Too large).
11. **Two passphrase messages.** "This backup's secrets are encrypted; enter the passphrase it was made with."
    and "Wrong passphrase, or the backup file was changed after it was written. Nothing was imported."
    (`src/MirbadLLM.Orchestration/Recovery/BackupCrypto.cs:82`, :111-112). C shows them as the Locked and Wrong
    states of the keys line (`restore.html#rs-preview`).
12. **The words a restore uses.** Job state: Running, Finished, Cancelled, Failed (Pages/Backup.razor:2108-2114).
    Per model: Queued, Downloading, Ready, Waiting to start, Started, Not started, Skipped, Unplaced, Manual copy
    needed, Cancelled, Failed (:2116-2129). Placement in the preview: Same node, Unplaced, Name only, No match
    (:2021-2028). C uses these words in the models table and the progress table (`restore.html#rs-choose`,
    `restore.html#rs-run`).
13. **Refusals when a restore or a fleet install starts.** "Sign in to the portal. Nothing was restored." for the
    Services list and the backup destination (Pages/Backup.razor:1936-1950); for fleet recovery "Sign in to the
    portal. Nothing was installed.", "Too many attempts. Wait a minute and try again." and the admin-login
    message (:2060-2102). C shows them inside the dialog that was open (`restore.html#dlg-restore`,
    `restore.html#dlg-fleet`).
14. **Defaults of the restore options.** "Replace with the backup's" is the default (Pages/Backup.razor:1110), and
    a preview sets the ticks from what the file holds (:1768-1773). C shows those defaults and says beside each
    tick what it does.
15. **What the VS Code entry holds.** One entry per callable model; output tokens are the smaller of 16,384 and a
    quarter of the context; the key is `${input:mirbadApiKey}` or `not-required`; a thinking model gets a second
    entry under its `-nothink` name (`VsCodeSnippet.cs:1-61`, `src/MirbadLLM.Core/NoThinking.cs:15`). The map says
    "JSON config, token-limit note". C prints the entry and the rule under it (`access.html#c-vscode`).
16. **The Ollama tab sets `OLLAMA_HOST`** and its hint covers the address without `/v1`, the `:latest` suffix and
    the key rule (Pages/Connect.razor:191-213, :356-359). C keeps the text in both key states
    (`access.html#c-ollama`).
17. **The key gate has two endpoints.** The first Inference key closes `/v1` and the first Metrics key closes
    `/metrics`; the warning names one or both and says that deleting the key does not undo it
    (Pages/ApiKeys.razor:423-446). The map names `/v1` only. C shows the warning in the Add key dialog (state
    First key) and in Edit scopes (`keys.html#dlg-addkey`, `keys.html#dlg-scopes`).
18. **The messages behind the keys error callout.** Name taken (Pages/ApiKeys.razor:292-295), "Pick at least one
    scope." (:298-301), "…has been revoked, so its scopes can't change." (:332-333), "…is active again; revoke it
    before deleting it." (:370). C puts the first two under their fields and the last two in a callout that names
    the key (`keys.html`, review aid Refused change).
19. **Save scopes is off without a reason** when no scope is ticked or nothing changed
    (Pages/ApiKeys.razor:168-179). C prints the reason for each (`keys.html#dlg-scopes`).
20. **"…was deleted meanwhile."** A token edited in one tab and deleted in another gives this message, and the
    typed value is cleared with it (Pages/Tokens.razor:194-199, :208-211). C keeps the value and offers Save as a
    new token (`tokens.html#dlg-token`, state Deleted meanwhile).
21. **A form stores which token was picked, by id, and the picker reloads its list on focus**
    (Ui/TokenPicker.razor:6-16). C says so under the Tokens table and on the card that lists where a token is
    picked (`tokens.html`).
22. **MCP facts with numbers.** 26 tools; 3 are destructive (cancel job, delete model, stop model); 15 are read
    only, and one of those, `mirbad_get_model_logs`, still needs MCP Operator (`Mcp/McpToolCatalog.cs:8-12`), so
    MCP Read reaches 14 tools and MCP Operator 12 more. The Claude Desktop entry pins `mcp-remote@0.1.38`
    (Pages/McpSetup.razor:184-185) and adds `--allow-http` for an `http://` address (:250-276). C counts the tools
    in the page head and the filters, and has Scope and Risk as two columns, so the logs tool reads "MCP
    Operator · Read only" (`mcp.html#mc-tools`, `mcp.html#mc-desktop`).
23. **The plain-HTTP warning is always printed,** also when the address is HTTPS (Pages/McpSetup.razor:131). C
    keeps it as the footer of the Endpoint card (`mcp.html#mc-setup`).
24. **A release's commit is cut with `entry.Commit[..7]`** (Pages/Releases.razor:54), which is where D-21 comes
    from; the notes of a release are grouped Added, Fixed, Changed with "No changes recorded." when empty
    (Ui/ReleaseSummary.razor:53, :61-78). C shows a short id and a missing id (`releases.html#rn-70`,
    `releases.html#rn-69`). A release with no recorded change is not in C's sample.

### Not verified

- B's restore page has a banner "API paused while a backup is restored" with a 503. No such text or state is in
  `Pages/Backup.razor`; the restore service was not read. C does not show it.
- Whether a request really starts a Failed model that is set to start on request (item 5). The gateway was not
  read.
- Whether Connect can tell an embedding model from a chat model. `Pages/Connect.razor` does not read a model kind
  today; item 4 needs it.
- The notes and the error of a restore job are printed as the service wrote them (Pages/Backup.razor:541-553).
  The sample notes and the failed-restore text in `restore.html#rs-run` are made up; the service was not read.
- The Back up tab (Pages/Backup.razor:30-391) and its code (:1300-1700) were read at their test-id anchors and
  for the Setup items (:1553-1615), not line by line. The coverage rows for that tab cite those anchors.
- "Used by" on Tokens and the revoked date on API keys need data the pages do not load today. Where the stores
  keep it was not checked.
