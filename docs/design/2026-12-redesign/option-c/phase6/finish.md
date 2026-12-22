# Phase 6, package finish: coverage, the rows without a check, heights, the phase checks

Branch `redesign/c-phase6-finish`, cut from `redesign/c-phase6` at d7b005a (waves 1 to 3 merged). Port 8092, container
`mirbadllm-p6-finish`, image `mirbadllm-demo:p6-finish`.

## 1. State

{{STATE}}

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
| Node Overview, demo-edge | `attention,operate,password` (signed in) | 1,092 (1.42x) | 949 (1.24x), then the stamp change |
| Node Overview, demo-edge | `attention,jobs,library,runtimes,operate` (login off) | 1,110 (1.45x, node.md) | {{EDGE_FINAL}} |
| Node Overview, demo-rack | both | 893 (1.16x) | 893 (1.16x) |
| Node Services tab, demo-edge | both | 768 | 768, the card now reaches the bottom |
| Nodes | `attention,operate,password`, seven nodes | 1,263 (1.64x) | {{NODES_PW}} |
| Nodes | `attention,jobs,library,runtimes,operate`, eight nodes | — | {{NODES_FULL}} |

The Nodes list is left as it is: it grows with the fleet (a row per node, a line per reason). The one simple change that
helped (the reason without the code word) is in. Dropping lines would hide what the operator came to check.

Seen beyond the checks: Add model (`/models/new`) measures 1.46x at 1366 in the full state with eight nodes (two rows of
node cards; the answers package measured 1.17x in `attention,runtimes`); `/` and `/monitoring` 2.95x and `/models` 2.65x in
that state are pages of earlier phases with more data. None of them is a `check.py` problem; listed for the lead.

## 4. Checks

{{CHECKS}}

## 5. What is left

{{LEFT}}
