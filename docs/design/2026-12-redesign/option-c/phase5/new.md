# Phase 5, package new: Add model

Branch `redesign/c-phase5-new`, cut from `redesign/c-phase5` at 611518e. Route `/models/new` (everything
`ModelEditor.razor` draws when `IsNew`). Settings is unchanged apart from two shared parts named in section 2.

## 1. State

Done. Add model is rebuilt as the design `model-new` for all seven runtimes:

- Page head "Add model" with one line saying nothing is created before the last step, and Cancel in the head.
- A stepper of up to six steps (Where, Checkpoint, Name and tags, Memory and context, Tuning, Review). A finished
  step shows what it decided. A locked step is not a button, and the lock rule is written in the Plan card.
- A Plan card beside every step: node, runtime, GPUs, checkpoint, served name, budget, context and start. A value not
  decided yet reads "— step n". The fit check is held here once: "No fit check yet" with the reason until a checkpoint
  and a budget exist, then fits or does not fit, naming the node.
- Step 1 Where: node cards with state and free memory (a node that cannot take a model is off with its reason), the
  runtime table (all seven runtimes and the nodes that run each before a node is chosen; afterwards only what the node
  reports, D-26), GPUs and "During jobs on this node". A node change that clears the runtime says so (B 21). Opened
  with `?node=<id>`, the node is chosen and a callout says where the user came from (MO-16).
- Step 2 Checkpoint: three source cards, Folder on the node, Hugging Face download and Recipe file (B 24). The
  folder result reads "Read from the folder" with what it filled in. A failed download shows its whole output without
  a fold, with Retry download, Copy full output and Dismiss (new 16). The recipe source lists its requirements on the
  chosen node before Apply (B 23).
- Steps 3 to 5 use the Settings cards (Identity and tags, Source, Memory and context, Start and stop, Parsers,
  Performance, Speculative decoding, Environment, Server and image) and the parts' llama.cpp and MLX cards, the way
  Settings draws them.
- Step 6 Review: one row per step with Edit. "Add model" lands on the new model's Overview; "Add and start" also
  starts it through `ModelStartService` (or `Runtime.StartAsync` when that service is absent) (new 17). A refused
  start within 3 s is printed in the `wizard-added` callout in `ModelLifecycleWords` words, with no exception text
  (XC-05). A refused Add is printed in Review, names the step that holds the problem and has a button to it (new 18).
- A sticky step bar at the foot of the page: "Step n of m", the reason Next is off as text (new 15), Back,
  "Next: <step>", and on Review "Add and start" and "Add model".
- `[RebuiltPage("/models/{Id}/settings", "/models/{Id}", "/models/new")]`.

Last full run (commit a38f020): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors;
`dotnet test tests/MirbadLLM.UnitTests` 6,762 total, 6,749 passed, 13 skipped, 0 failed.
`ModelEditorSaveParityTests` pass with the fixtures unchanged; only `WizardDriver` changed (section 3).

## 2. What others rely on

- `ObjectLinks.AddModelOn(nodeId)` returns `models/new?node=<id>`. Used by `NodeRowMenu` ("Add model on this node",
  `<prefix>-add-model-<id>`, only for a node that can be drained, so never for a pending one) and by `Nodes.razor`
  after a row approve (`nodes-status-add-model`, "Add a model on <id>").
- `FitCheck.razor` (parts): a message that already names the node is not prefixed with it again (`Detail`). Test
  `ModelEditorPartsCTests.FitCheck_NamesTheNodeOnce`. The brief allowed this fix.
- `RuntimePicker.razor` (parts): on a fleet of one node, the "X on no node" rows are gone (`elsewhere` is empty when
  `Nodes.Count <= 1`).
- `PlacementSection.razor`: the free memory of a node card is never below 0 ("-8.0 GiB free" showed on demo-lab in the
  `attention` state). Settings draws the same text.
- `LlamaPart` and `MlxPart` get `Fit = null` on Add model on a fleet of several nodes: the Plan card holds the fit
  (XC-08). Settings is unchanged.
- `ModelFieldHelp.ByField["source-recipe-tab"]` (the help of the new source card).
- `data-testid`s of the wizard: `wizard-steps`, `wizard-step-<step>` (`aria-current=step`), `wizard-lock-rule`,
  `wizard-plan`, `plan-node|runtime|gpus|checkpoint|name|budget|context|start`, `plan-fit` (`data-fits` true | false |
  too-small), `plan-fit-none`, `wizard-checkpoint`, `source-folder-tab|download-tab|recipe-tab`, `wizard-review`,
  `wizard-footer`, `wizard-count`, `wizard-next-hint`, `wizard-review-note`, `wizard-back`, `wizard-next`,
  `wizard-add-start`, `save-button` (Add model), `wizard-added`, `wizard-added-start-error`, `wizard-refused`,
  `wizard-cancel`, `placement-opened-from`.
- `fields.md`: rows N1 to N48 and X6 to X9 now have their place and how each was checked; X13 is new
  (`source-recipe-tab`).

## 3. Decisions and differences from the design

Heights at 1366 x 768 (document height / window height, `runtimes` demo, dark; light is the same):

| Runtime | Where | Checkpoint | Name and tags | Memory | Tuning | Review |
|---|---|---|---|---|---|---|
| vLLM | 1.01 | 1.00 | 1.09 | 1.05 | 1.02 | 1.00 |
| llama.cpp | 1.00 | 1.00 | 1.09 | 1.23 | 1.24 | 1.00 |
| Basalt | 1.01 | 1.00 | 1.01 | 1.00 | 1.00 | 1.00 |
| SGLang | 1.00 | 1.00 | 1.09 | 1.00 | 1.00 | 1.00 |
| NIM | 1.00 | (none) | 1.01 | 1.00 | 1.00 | 1.00 |
| TensorFold | 1.00 | 1.00 | 1.01 | 1.00 | 1.00 | 1.00 |
| MLX | 1.00 | 1.00 | 1.09 | 1.20 | 1.00 | 1.00 |

Every step is 1.00 at 1920. At 400 px the steps are 2.0 to 3.5 screens tall, with no sideways scroll. In the
`attention,runtimes` state the first step is 1.27x: the shell's attention banner adds 54 px and five nodes give two
rows of cards. Without the banner it would be about 1.20x. The same banner takes `/models/fake-llamacpp/settings`
from 1.24x to 1.31x.

Differences, each on purpose:

- No `LeaveGuard` on the wizard, as the brief says; `leave.py` is not needed for `/models/new`.
- The design puts "Step n of 6" and Back / Next in the step card's footer. Memory and Tuning are made of several
  cards, so the page keeps one sticky step bar, flush with the bottom of the window.
- Add model is the only submit button and is drawn on Review alone. Enter in a field on an earlier step does nothing
  (checked in the demo). The old hidden, disabled submit guard is gone (check.py had found it as a dead control).
- B 22 in part: the defaults pinned by the parity fixtures stay (for example context 262,144 for a new vLLM model
  before a checkpoint is read). The checkpoint's values replace them once it is read, as before.
- Download's Access token stays a text-like picker: `TokenPicker` has no option C style.
- "With MirbadLLM" sits in the Start and stop card of step 4 (design: Tuning), so the switch is in the same card on
  Settings and Add model.
- Basalt's pack file is in the Source card of step 3. A missing or wrong pack is reported when leaving Tuning, with
  the words "Name and tags: …". The check cannot move to step 3: the parity driver fills the pack after the budget.
- Tuning is a step for every runtime (the design: vLLM only). NIM, SGLang, TensorFold and Basalt keep their
  environment, image and server fields there; llama.cpp and MLX their tuning and server cards.
- NIM allows Next with an empty image; the server's refusal then points to Tuning.
- Applying a recipe switches the source to Download, as the old wizard did.
- The recipe image check still reads the llama.cpp image for runtimes other than vLLM (`missed.md` 3, item 3). The
  owner decides; it is unchanged.
- The Add node dialog's approve gets only a message from the dialog, so it shows no "Add a model on" link. A row
  approve does.
- `contrast.py` measures the first step only; the other steps were looked at in the 1366 screenshots.
- The llama.cpp Memory step stacks Memory and Start and stop in one column beside the tall estimate (KIT rule 1); MLX
  keeps Memory, then the estimate with Start and stop under it.
- At 760 px and below the step cards take the whole width (`.c-mn-step > ::deep *`): the steps use
  `display: contents`, so the kit's phone rule did not reach their cards.

## 4. Coverage

How checked: T = unit test (named), D = seen in the `runtimes` demo with Playwright at 1366 (and walked at
400/1366/1920, dark and light), P = parity fixture.

changes.md section 3:

- B 21 node change clears the runtime: T `ModelEditorLlamaCppTests` (cleared-runtime callout, "Choose a runtime for
  dgx."), `ModelEditorMlxTests` ("Choose a runtime for mac-mini.").
- B 22 starts from the checkpoint: partly (section 3). T `ModelEditorTests` ("Read from the folder: Qwen3ForCausalLM").
- B 23 recipe names the mismatch: T `ModelEditorNewCTests` (invalid JSON in own words, requirements rows); D.
- B 24 recipe file is a source: T `ModelEditorNewCTests`, `ModelEditorTests`; P N-recipe; D.
- new 12 nodes as cards: T `PlacementEditorTests`, `ModelEditorLlamaCppTests` (node-option clicks); D.
- new 13 all runtimes before a node: T `ModelEditorNewCTests` (stepper and Plan card); D (runtime table at step 1).
- new 14 opened from a node: T `ModelEditorNewCTests.…OpenedFromANode…` (`placement-opened-from`, plan-node); MO-16
  links T `NodesPageFullTests`, `ObjectLinksTests`.
- new 15 locked step and blocked Next as text: T `ModelEditorNewCTests` (lock rule), `PlacementEditorTests` ("Choose
  the node under Where first"); D (`wizard-next-hint`).
- new 16 failed download: T `ModelEditorNewCTests` (whole output, no fold, Copy → "Copied").
- new 17 lands on the model, Add and start: T `ModelEditorNewCTests` (three tests: Overview, start call, refused
  start); D (an Add in the demo landed on `/models/enter-check/overview`).
- new 18 refused Add in Review: T `ModelEditorNewCTests` (served name in use → Name and tags, "Go to Name and tags").

Review findings: MO-13 help on every field: T `ModelFieldHelpTests`, aria-describedby asserts in `ModelEditorTests`.
MO-14 node cards with free memory and the fit: T and D as new 12. MO-15: as new 13. MO-16: as new 14. D-26: T
`ModelEditorMlxTests` (no vLLM on the mac); D. XC-02 one way in: the links come from `ObjectLinks`; Cancel goes to
Models (T `ModelEditorTests`). XC-04 outcome beside the control: the refused Add and refused start are printed in
Review (T `ModelEditorNewCTests`). XC-05 no exception text: T `ModelEditorNewCTests` (refused start). XC-08 each
figure once: the fit check is in the Plan card only; the parts' fit is off on Add model (code, D).

`_src/cov/25-model-editor.tsv`, Add model rows: the 41 field rows are `fields.md` N1 to N48. The other rows:

1. Head and subtitle: D. 2. Save error at the top → Review "Refused": T. 3. Recipe disclosure → Recipe source: T, D.
4. Stepper states: T, D. 5. Steps depend on fleet and runtime: T (five steps for NIM, six otherwise; no Where on a
fleet of one with nothing to choose). 6. Footer: T, D. 7. `?node`, `?source`, `?recipe`: T (`?node` in `ModelEditorNewCTests`; `?source`
and `?recipe` in `ModelEditorTests`). 8. Checkpoint intro: carried by the source cards, D. 9. Folder placeholders: kept, T snapshot test
(every old `data-testid` still drawn but the ones listed with a reason). 10. "Read from the folder": T. 11. Inspect
repo: D (pressed for vLLM and llama.cpp). 12. GGUF variants, projectors and warnings: T, P N-gguf; variants D.
13. Download progress and Cancel: kept, T snapshot test. 14. Failed and complete download: T. 15 to 19 (Name and tags
rows): kept in the Settings cards, T, D. 20. Review rows with Edit: T, D. 21. Add lands on the model: T, D.
22. Not-found state: Settings' (unchanged). 23. Reasoning effort on four runtimes: D (fields.md N19).
24. Node change clears the runtime: as B 21. 25. Invalid submit opens the step: T `ModelEditorTests` ("Fix the field
marked in red"). 26. Fit check hidden → "No fit check yet": T `ModelEditorNewCTests` (`plan-fit-none`).

`missed.md` section 3: 1 (`?recipe=` loads the portal recipe): unchanged code path, existing tests. 2 (recipe fit
rule): T. 3 (wrong image for five runtimes): not changed, owner's decision. 4 and 5 (defaults and messages): the
Settings package's `EditModel` messages apply here too. 6 (tag box 24): Settings' card. 8 (fields that exist in some
cases): kept, D. 9 (token picker): the download keeps `TokenPicker`. 12 (fit hidden): T. 15 (B's one-step wizard):
all six steps, D. Items 7, 10, 11, 13, 16 and 17 are Settings' or unchanged.

Demo checks on this branch (`runtimes`): `check.py --only models/new,models/fake-vllm/settings,models/fake-llamacpp/settings
--no-others`: 0 problems (1.08x, 1.03x, 1.24x). `contrast.py` on the same three: 810 text nodes, 0 under the floor.
`keys.py`: 186 of 186. `attention,runtimes`: `check.py` on the same three 0 problems (1.27x, 1.10x, 1.31x);
`contrast.py --only models/new`: 258 text nodes, 0 under the floor.

Screenshots (1366, dark): `new-1366.png` (step 1), `new-<runtime>-1366.png` (Tuning; Memory for llama.cpp and MLX,
where their runtime cards are).

## 5. What the lead must do

- `tools/ui-check/routes.json`: `/models/new` moved from "others" to "rebuilt" on this branch (lead-owned file). Keep
  it when merging.
- Parts files changed on this branch: `FitCheck.razor` (node named once), `RuntimePicker.razor` (no "on no node" rows
  on a fleet of one) and `PlacementSection.razor` (free memory never below 0). Expect conflicts with a later parts
  change in those three files; keep both sides.
- `Nodes.razor` and `NodeRowMenu.razor` (MO-16 links) are phase 4 files; the change is one link each.
- The owner's decision on `missed.md` 3, item 3 (the recipe image check for non-vLLM runtimes) is still open.
- The `attention` banner pushes the first step to 1.27x; if KIT rule 1 is to hold with the banner, the banner or the
  node cards must get shorter. That is a shell decision.
- Merge: `redesign/c-phase5-new` into `redesign/c-phase5`, then run the full `dotnet test tests/MirbadLLM.UnitTests`
  and `check.py --only models/new` once more on the merged tree.

Not checked: a real node, a real download, a real recipe file in the demo (Apply is tested in bUnit only), the
`?recipe=<id>` portal path in the demo, a one-node fleet in the demo (the demo has several nodes), and the light
theme by eye (check.py and contrast.py covered it).
