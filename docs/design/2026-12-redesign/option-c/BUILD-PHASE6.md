# Option C build, phase 6: Operate (Nodes, a node, Add node, Services), plus the owner's answers on phase 5

Branch `redesign/c-phase6`, cut from `redesign/option-c` at ad10f26, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE5.md` first; this phase follows their style decision, uses their parts and sits inside
phase 1's frame.

Status: waves 1 to 3 merged (demo, actions; nodes, node; services, answers); wave 4 (finish) running.

## 1. Plan and where it stands

Scope: `changes.md` section 6 (32 items), every row of `_src/cov/50-operate.tsv` (112) and
`_src/findings/50-operate.tsv` (17), the rows of `_src/findings/00-cross.tsv` that name these screens (XC-01, 03, 05,
06, 07, 09, 10, 11, 12), `missed.md` section 6, `_work/progress/50-operate.md`, and the owner's answers on phase 5
(`work/briefs/build-phase6.md`):

1. `RecipeFits` compares the image of the recipe's own runtime (SGLang, TensorFold, Basalt, MLX, NIM, llama.cpp, vLLM),
   a test per runtime, refusal wording as phase 5 set it (missed 3).
2. Add model and llama.cpp Settings within 1.25x of the window at 1366 x 768 with the attention banner (today 1.27x
   and 1.31x); no field lost: `phase5/fields.md` and `ModelEditorSaveParityTests` (fixtures unchanged) still pass.
3. Each field's default in its hint, in Model settings and Add model, for every runtime, taken from the code that
   applies it, with a test that hint and applied default agree per runtime; "the runtime decides" in plain words where
   there is none (missed 4).
4. Back and Forward in older browsers: accepted as it is; nothing to do.

XC-05 is still open on the node page from phase 4: failure text in the one pattern, no exception text.

Screens and today's code (paths under `src/MirbadLLM.Web/Components/`):

| Design screen | Route | Product today |
|---|---|---|
| operate (Nodes) | `/nodes` | `Pages/Nodes.razor`, `Ui/NodeRowMenu.razor`, `Ui/AgentUpdatesCallout.razor`, `Ui/NodeActionDialogs.razor` |
| node (a node, five tabs) | `/nodes/{Id}` | `Pages/NodeDetail.razor`, `Ui/AgentUpdatePanel.razor`, `Ui/NodeStorageCleanup.razor`, `Ui/NodeServices.razor` (its tab), `Ui/NodeActionDialogs.razor` |
| add-node | `/add-node` (new) | `Ui/AddNodeDialog.razor`, `Ui/JoinCommandView.razor`, `Ui/PendingNodeFacts.razor` |
| services | `/services` | `Pages/Services.razor`, `Ui/NodeServices.razor` |

The work is split into packages, as in phases 1 to 5. Each has its own branch `redesign/c-phase6-<name>` and
worktree `work/c-p6-<name>`, writes its notes to `phase6/<name>.md` and is merged into `redesign/c-phase6` by the
lead. The rules every package worker follows are `work/briefs/phase6-package-common.md` (outside the repository, next
to the phase briefs). Workers run on Opus, at most two at a time (memory), in the foreground; at most two package
previews at once.

Four waves. Wave 1 builds what both node screens stand on: the demo state that shows what the operate screens are for
(the `operate` state, section 3.5), and the node actions both screens open (the dialogs, the row menu, the join
command, the agent update parts). Wave 2 rebuilds Nodes with Add node, and the node page, on those. Wave 3 rebuilds
Services (and the node's Services tab, which shows the same table), and makes the owner's answers on phase 5 in the
model editor, which no other package touches. Wave 4 is the lead's: coverage, the tests rows lack, the phase checks.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | — | done (this commit) | this file, `tools/ui-check/*`, `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), `phase6/coverage.md` | this file |
| demo | 1 | 8092 | merged (0918956) | `deploy/demo/*`, `deploy/Dockerfile` (demo stage only, if needed), `tools/ui-check/preview.sh` and `.ps1`, `tools/ui-check/README.md` (its demo part), `tests/.../Deploy/DeployArtifactsTests*.cs` (demo tests), the agent's fake runtime (Development only) if a state cannot be shown without it | `phase6/demo.md` |
| actions | 1 | 8093 | merged (6b9ad37) | `Ui/NodeActionDialogs.razor` and `.css`, `Ui/NodeActions.cs`, `Ui/NodeRowMenu.razor` and `.css`, `Ui/JoinCommandView.razor` and `.css`, `Ui/PendingNodeFacts.razor` and `.css`, `Ui/AgentUpdatesCallout.razor` and `.css`, `Ui/AgentUpdatePanel.razor` and `.css`, their tests | `phase6/actions.md` |
| nodes | 2 | 8092 | merged | `Pages/Nodes.razor` and `.css`, the new Add node page (`Pages/AddNode.razor` and `.css`) and `Ui/AddNodeDialog.razor` (it becomes the page, or is removed when nothing uses it), `Ui/NodeCard`, `NodeGroup`, `NodeGroupView.cs`, `FleetNodes.cs`, `NodeFilter` only as Nodes needs them, the `/add-node` entry in `Layout/NavMap.cs` (one entry and one menu item), their tests | `phase6/nodes.md` |
| node | 2 | 8093 | merged | `Pages/NodeDetail.razor` and `.css` (every tab but the body of Services), `Ui/NodeStorageCleanup.razor`, partial files `Pages/NodeDetail.*.cs` it creates, their tests | `phase6/node.md` |
| services | 3 | 8092 | merged | `Pages/Services.razor` and `.css`, `Ui/NodeServices.razor` and `.css`, the Services tab's body in `Pages/NodeDetail.razor` (the managed table and the link), their tests | `phase6/services.md` |
| answers | 3 | 8093 | merged | `Pages/ModelEditor.razor` and `Pages/ModelEditor.*.cs` (RecipeFits, layout of Add model and the llama.cpp tabs, hints), `Components/ModelEditor/*`, `ModelFieldHelp.cs`, the runtimes' settings models only to read a default (no behaviour change), their tests | `phase6/answers.md` |
| finish | 4 | 8092 | running | `phase6/coverage.md` (final), tests for rows that had none, the phase checks | this file |

Integration after wave 1 (lead): merged without conflict. The demo state `operate` adds `demo-edge` (Degraded: models
and cache volumes 3.3 % free, `fake-speech` placed on a GPU the node no longer reports; an agent from another build that
can be updated; host services from a fake hostd: ComfyUI running, Ollama failed, Open WebUI running and protected,
JupyterLab stopped, nginx discovered, ssh and docker refused; an open operation and audit lines) and `demo-rack`
(healthy, an agent from another build with no update helper: by hand only). Start an `operate` preview through
`tools/ui-check/preview.sh` (the image needs its commit to tell an agent is from another build). The product cannot
show here: the "Agent outdated" words (one protocol version), a failed service making a node Degraded (it does not),
a certificate close to expiry, and "Update ended: Failed" (the master closes a failed update's operation record only
on an operation event or a restart; demo 3). The actions package: every node action asks first (Update now, Update N
nodes and the Auto-update switch now too, on the old pages as well), a Withdraw token dialog, "Re-pair…" as the one
name, Approve once per pending node, the row menu offers Services and "Add model on this node", results carry their
tone (`NodeActionResult.Outcome`); entry points for wave 2: `phase6/actions.md` section 2 (`NodeRowMenu Inline` with
`Only`, `Models`; `NodeActionRequest.WithdrawToken`; `AgentUpdatesCallout.OnOutcome`; `NodeActionRules.ApproveRefusal`).
Lead fixes for what `operate` exposed on earlier pages (check.py): a placed GPU the node no longer reports reads
"GPU missing" in `FleetNodes.GpuText` (its UUID head pushed the Models table sideways at 1366; test
`FleetNodesGpuTextTests`), and the Overview's node scope wraps at every width (eight nodes did not fit at 1366).

Integration after wave 2 (lead): merged without conflict (both packages added partial files to `NodesPageFullTests`).
Nodes is one table with five columns, the nodes that need you first, a "Need you" tile, each reason a line with its
control, the outdated agents on arrival, one Approve per pending node, the last good reading kept after a failed read;
Add node is a page at `/add-node` (NavMap entry and Operate menu item), `Ui/AddNodeDialog.razor` removed;
`ObjectLinks.NodeTab(id, tab)` addresses a node's tab (`?tab=gpus|services|operations|settings`, Overview has none).
The node page has the object bar with the switcher on every tab, "Why … is Degraded" first, the GPU table's two
columns, Unused model files as a dialog (scan on open; delete behind admin login, typed id, red confirm, a result per
folder), history in words with Clear history as a filter of your own view, Settings in one window with a save-parity
test written on the old page first (e129c09), a pending node's bar with Approve… and Reject…, failures in plain words.
Two minimal edits outside their files: `AgentUpdatesCallout` (a space between sentences), `NodeRowMenu` (an off button
no longer carries `aria-haspopup`), `MemoryHeadroom.BarMath`/`Disagreement` made `internal`. `routes.json`: `/nodes`,
`/add-node`, the nodes demo-dgx, demo-pc, demo-new, demo-old, demo-edge, demo-rack and demo-edge's four tab addresses
moved to `rebuilt`. Left for wave 3 and 4: `check.py` problems on the Services tab come from `NodeServices` (services
package); heights over 1.25x at 1366 in `attention,operate`: Nodes 1.73x (seven nodes, demo-edge's five reason lines),
Add node waiting 1.45x (`JoinCommandView` lists every agent bundle with its SHA-256), the node Overview of demo-edge
1.45x (three reasons, the agent update, the disk steps).

Integration after wave 3 (lead): merged without conflict; the save-parity fixtures are unchanged since phase 5
(`git diff ad10f26 -- tests/MirbadLLM.UnitTests/Web/Fixtures` is empty). Services is an option C page whose body is
`NodeServices` (node choice, five figures, Managed / Discovered); the node's Services tab shows the Managed table and
links to the page; one action area per row; discovery now runs when the page opens and every 30 s while it is open (to
fill "Found, not managed"; before, only when Discovered was opened); `ObjectLinks.NodeDiscovered` added; `NodeSelector`
is no longer drawn. The answers package: `ModelEditor.RecipeImage` decides the image a recipe is checked against by the
recipe's runtime (a llama.cpp recipe on a node that runs llama.cpp natively is now refused: no image to check the
digest against); Add model and every Settings tab within 1.25x with the banner (highest 1.24x); 58 hints gained a
default (`ModelFieldDefaults`, `FieldDefault.razor`, `ModelFieldDefaultsTests`). `routes.json`: `/services`,
`/services?node=demo-edge`, the Services tab of demo-rack and demo-old moved to `rebuilt`.

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address,
with a test), `Program.cs` (a service registration), `tools/ui-check/routes.json` (the lead moves routes).

## 2. Routes

Today's routes stay. Rebuilt in this phase and moved to `rebuilt` in `tools/ui-check/routes.json` by the lead when the
package is merged: `/nodes`, `/nodes/demo-dgx` (and its tabs), `/nodes/demo-new` (pending, `attention`),
`/nodes/demo-old` (offline, `attention`), the nodes of the `operate` state, `/add-node`, `/services`.

**Add node's address is `/add-node`**, not `/nodes/add`: a node id matches `^[a-z0-9][a-z0-9-]{0,39}$`, so `add`
(or `new`) is a valid node id and `/nodes/add` would hide that node's page. The API reserves `join-tokens` for the
same reason (`Api/NodeApiEndpoints.cs:219`); reserving another id would refuse a name the product accepts today.
`ObjectLinks.AddNode` is the one way to build it. The Nodes page keeps working with `/nodes` alone.

## 3. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE5 section 3 still hold (scope, rebuilt pages, hooks, the model header, `ObjectLinks`,
`FleetStatus`, `AttentionWords`, demo states, `LeaveGuard`, `UiFormat.ShortDate`).

1. **Node actions (actions).** `NodeActionDialogs` keeps its parameters and the product calls behind each action;
   inside `CPage` or `CScope` it draws option C (`ConfirmDialog`, `Outcome` for a refusal, no exception text). One
   name per action: "Re-pair…" everywhere (changes.md 6.5). Every action that changes a node asks first; the
   fleet-wide Update and the Auto-update switch name the nodes they touch and say each agent restarts (6.4, 6.13).
   The pages call the dialogs the way they do today; the actions notes name every entry point (method or parameter)
   exactly, and a new one the pages need (the certificate's Rotate and Re-pair from a card, Revoke from the bar,
   Approve and Reject from a pending node's bar) is added there, not in the page.
2. **Row menu (actions).** `NodeRowMenu` offers, per node, what changes.md 6.9 lists (Services, "Add model on this
   node", Rotate certificate with its reason when it cannot run) and is used by Nodes and by the node page's bar.
3. **Agent update (actions).** `AgentUpdatesCallout` (Nodes) shows the outdated agents on arrival and asks before
   "Update N nodes" and before turning Auto-update on or off. `AgentUpdatePanel` (the node page's "Agent outdated"
   reason body) asks before Update now and opens "Update by hand" when the agent cannot update itself; a failed
   update is said in words.
4. **Join command (actions).** `JoinCommandView` draws the command and token for Add node and for Re-pair; it never
   logs them. Add node (nodes package) mounts it; the page owns the steps.
5. **Demo state `operate` (demo).** `DEMO_STATES=operate`, alone or with `attention`, adds what the operate screens are
   for and no other state shows: a node whose agent is outdated, a Degraded node with more than one reason (if the fake
   agent can produce one), a managed service that failed and one that runs, a discovered service that is not managed,
   open operations and audit lines on a node. The demo notes give the node ids and what each shows. `attention`
   already has the pending node `demo-new` and the Offline node `demo-old`.
6. **Services table (services).** `NodeServices` keeps its parameters; the services package adds what the node tab
   needs (the managed table only, plus the link to `/services` for that node). The node package leaves the Services
   tab's body as it is and does not edit `NodeServices`.
7. **Counts and links.** Node counts come from `FleetStatus`; a link to a model, node or job from `ObjectLinks`; a
   node's reasons in words from `AttentionWords` where it already says them.

## 4. Decisions

None yet beyond section 2.

## 5. Checks of the whole phase

Not run yet.

## 6. Coverage and findings

`phase6/coverage.md` (written from the package notes; the lead finishes it).

## 7. Where the build differs from the design

Not yet known.

## 8. What is left

Everything above.
