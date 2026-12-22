# Phase 6, package finish: coverage, the rows without a check, heights, the phase checks

Branch `redesign/c-phase6-finish`, cut from `redesign/c-phase6` at d7b005a (waves 1 to 3 merged). Port 8092, container
`mirbadllm-p6-finish`, image `mirbadllm-demo:p6-finish`.

## 1. State

Done. The coverage list is written and checked (190 met, 9 partly: the nine cross findings, by the rule of phases 4 and
5; none not met), the open items of the notes are built or decided (section 5), Add node and the node Overview are within
1.25x with the attention banner, and the sweep of every rebuilt route printed no problem in the full demo state and in
the calm fleet. The full test project passes (section 4).

`phase6/coverage.md` is the coverage list of the phase (tally at its top). This file says what the package changed, the
checks with their figures and what is left.

## 2. What changed

Product code (each change small, with its test; none in `c.css`, `tools/ui-check/*` or `Layout/*`):

| File | Change | Why | Test |
|---|---|---|---|
| `Pages/NodeDetail.Data.cs` | The page reads the node's managed services with each refresh (`INodeHostServices.ForNodeAsync(id).ListAsync()`, five-second limit, never holding the page back, only for a node whose agent manages services) and the Services tab carries "N failed" in the failed tone. A failed read shows no count (the tab says why). | cov 64: the design draws "1 failed"; services decision 14 and node decision 1 left it | `NodeSelectorTests.NodeDetail_TheServicesTab_CountsTheNodesFailedServices_FromEveryTab` |
| `Pages/NodeDetail.razor` | The Services tab's section is a growing column (`c-stack c-grow`). | services decision 15: the Managed card ended after its last row | `NodeDetail_ServicesTab_ManagesThatNodesServices_…` asserts the hook; seen at 1366 dark |
| `Pages/NodeDetail.razor` | The disk-low steps (per system, with the system's guide) sit in the Disk for models card while the disk is low; the reason keeps its explanation and Unused model files…. | demo-edge's Overview at 1.45x; the right column had a third of a window empty | `NodesWindowsTests.DegradedDiskWarningsHaveRecoveryStepsForTheNodesOs` (three systems, where the steps sit) |
| `Pages/NodeDetail.razor` | The bar's stamp and "last seen" sit on the state's line; the reasons wrap under them. | with login off the reasons took three lines and the stamp a fourth (demo-edge 1.26x without it) | layout; seen |
| `Ui/AgentUpdatePanel.razor` and `.css` | Option C: "Update by hand" sits folded beside Update agent… and takes the full width once opened (`ByHandDetails`); unchanged when the agent cannot update itself (open) and in the classic look. | node Overview height | `AgentUpdatePanelTests.C_UpdateNow_AsksFirst_…` (one fold, beside the button, commands inside) |
| `Ui/JoinCommandView.razor` and `.css` | Option C: the Agent fact is one line ("{version} for linux-x64 · linux-arm64 · win-x64 · osx-arm64", `BundleSummary`) and "SHA-256 of the N bundles" opens on demand (`-agent-summary`, `-agent-hashes`). The classic look is unchanged. The command checks the hash itself, as before. | Add node waiting at 1.45x (eight lines of hashes in the demo) | `NodesPageFullTests.AddNode_WithAgentBundles_…` (the line, the list, `BundleSummary` with two versions) |
| `Pages/Nodes.razor` | A node's reason in the state column reads without the master's code word ("placed_gpu_missing: model …" reads "Model …"), whole, with `NodeDetail.ReasonText`, as the node page says it. | XC-05 (internal words stay in the logs); one line shorter | `NodesPageTests.Why_ListsEveryReason…` |

Tests added for rows that rested on reading the code (no product change):

- `NodesPageFullTests.AddNode_ANodeApprovedElsewhere_EndsThePageAsApproved_WithItsNextSteps` (cov 107, missed 24)
- `NodesPageTests.Detail_WithoutNodeMonitoring_SaysSo_AndOffersOverview` (cov 62)
- `NodesPageTests.Detail_Settings_WithoutARecord_OrWithoutTheAdminService_SaysWhyThereIsNoForm` (cov 82)
- `NodesPageTests.Detail_History_ReadsTheLast200Lines_AndShowsAnActionWithoutALabelAsRecorded` (cov 101, missed 19)
- `ServicesPageTests.Loading_ShowsTheManagedCardReading_ThenTheTable` (cov 44; the fake manager gained `ListGate`)
- `ServicesPageTests.TheProductsOwnText_NamesNoThirdPartyProgramAsAnExample` (missed 2)

## 3. Heights at 1366 x 768 with the attention banner

Measured as `document.scrollHeight` at 1366 x 768, dark (`check.py` and a Playwright script that signs in for Add node).

| Screen | State | Before | After |
|---|---|---|---|
| Add node, waiting for the agent | `attention,operate,password` (signed in, a token for demo-shelf, then withdrawn) | 1,112 (1.45x) | 911 (1.19x) |
| Node Overview, demo-edge | `attention,operate,password` (signed in) | 1,092 (1.42x) | 949 (1.24x) before the stamp change (not measured signed in after it; it takes the bar a line shorter) |
| Node Overview, demo-edge | `attention,jobs,library,runtimes,operate` (login off) | 1,110 (1.45x, node.md) | 943 (1.23x) (966, 1.26x, before the stamp change) |
| Node Overview, demo-rack | both | 893 (1.16x) | 893 (1.16x) |
| Node Services tab, demo-edge | both | 768 | 768, the card now reaches the bottom |
| Nodes | `attention,operate,password`, seven nodes | 1,263 (1.64x) | 1,263 (1.64x) (not measured again after the code word change; the change takes demo-edge's GPU line from five lines to four) |
| Nodes | `attention,jobs,library,runtimes,operate`, eight nodes | — | 1,610 (2.10x): eight nodes, more models on demo-dgx |

The Nodes list is left as it is: it grows with the fleet (a row per node, a line per reason). The one simple change that
helped (the reason without the code word) is in. Dropping lines would hide what the operator came to check.

Seen beyond the checks: Add model (`/models/new`) measures 1.46x at 1366 in the full state with eight nodes (two rows of
node cards; the answers package measured 1.17x in `attention,runtimes`); `/` and `/monitoring` 2.95x and `/models` 2.65x in
that state are pages of earlier phases with more data. None of them is a `check.py` problem; listed for the lead.

## 4. Checks

| Check | State | Routes | Result |
|---|---|---|---|
| `check.py --no-others` (400, 1366, 1920, dark and light; tabs and switches pressed, every dialog opened and closed with Esc) | `attention,jobs,library,runtimes,operate`, image of 8155810 | the 68 rebuilt routes of phases 1 to 6 | 0 problems (18 min 39 s). The same at the image of f29623e, before the stamp change: 0 problems. No run reported a problem once and not on a rerun. |
| `contrast.py --no-others` | the same | 68 | 20,658 text nodes in two themes, 0 under the floor |
| `keys.py` | the same, image of f29623e (the shell did not change after) | the shell | 186 of 186 |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` | the same | 74 routes | every route ok, "the top bar fits at every width" |
| `check.py --no-others` | calm fleet, image of 16100ee | 68 | 0 problems (13 min 56 s) |
| `contrast.py --no-others` | calm fleet | 68 | 7,730 text nodes in two themes, 0 under the floor |
| `dotnet build tests/MirbadLLM.UnitTests` | final tree | | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` (whole project) | final tree | | at 16100ee (later commits change only this file): 6,896 tests, 6,882 passed, 14 skipped, 0 failed (12 min 23 s) |

Wave 1's two problems on earlier pages with the `operate` data are gone: `/models` and `/models?view=names` print no
sideways scroll at 1366 (the missing GPU reads "GPU missing", `FleetNodes.GpuText`), and `/` and `/monitoring` with eight
nodes print no problem (the node scope wraps, `Dashboard.razor.css`). Both are in the 0 above.

Seen at 1366 dark, besides the checks: demo-edge's Overview (signed in and with login off), its Services tab with "1
failed" and the card reaching the window's bottom, Add node waiting for the agent with the bundles in one line (signed
in with `password`; the token was withdrawn afterwards), the Nodes list. Screenshots: `finish-node-overview-1366.png`,
`finish-node-services-1366.png` (full state, login off), `finish-add-node-waiting-1366.png` (`attention,operate,password`;
the command and the token blurred). Not seen: "Update by hand" opened beside the button (bUnit only), the hash list opened
(bUnit only), the Services tab count on a node whose services cannot be read (bUnit: no count).

## 5. What is left

Decided and left, with the reason:

- **Add model with eight nodes** measures 1.46x at 1366 in the full state (two rows of node cards in its first step). The
  owner's answer 2 was met in `attention,runtimes` (answers package, 1.17x). Like the Nodes list it grows with the
  fleet; left for the lead to decide.
- **Nodes at 1.64x to 2.10x** with seven or eight nodes: a list that grows with the fleet (section 3).
- **"Update ended: Failed"** after a helper that fails without restarting the agent (demo.md, finding): the master closes
  the operation's reference only on an operation event or at its own start, so the panel keeps "Waiting for agent
  progress". A change to `AgentOperationRunner`, not a page; not small, not done.
- **The job chip** on a node row and in the node bar (cov 14, 57) and the "N merged changes" link (cov 66) rest on the
  code: no demo state runs a job on these nodes, and a local build has no release notes. Building a running job in bUnit
  needs the job service's whole harness; not done.
- **Rows that rest on tests only** are listed in `coverage.md` (52 of 199); most are states the demo cannot produce.
- `BUILD-PHASE6.md` is the lead's: not edited here. The finish row and section 5 (checks of the whole phase) can take
  section 4 of this file.

For the lead: no rule wanted in `c.css`; nothing changed in `tools/ui-check/*`, `Layout/*` or `routes.json`. Layout rules
added in `AgentUpdatePanel.razor.css` (`.agent-update-details--c`, `.agent-update-row`) and `JoinCommandView.razor.css`
(`.join-bundles`). New test ids: `{TestId}-agent-summary`, `{TestId}-agent-hashes` (JoinCommandView, option C),
`node-tabs-tab-services-badge` (Tabs' own id pattern). Port 8090 was not touched; container `mirbadllm-p6-finish` stopped.
