# Phase 6: the coverage list

Written by the finish package from the six package notes of waves 1 to 3 (`demo.md`, `actions.md`, `nodes.md`,
`node.md`, `services.md`, `answers.md`), then checked against the code: every row a note marked partly or not met, or
that no note listed, was read in the code, and the rows the finish package changed or tested are named in their cells.
The rows: 112 of `_src/cov/50-operate.tsv`, 17 of `_src/findings/50-operate.tsv`, the nine rows of
`_src/findings/00-cross.tsv` that name operate.html, node.html, add-node.html or services.html (XC-01, 03, 05, 06, 07, 09,
10, 11, 12), the 32 items of `changes.md` section 6 and the 29 items of `missed.md` section 6; then the owner's four
answers on phase 5.

None of the files has a header line, so a row's number is its line number, as in phases 4 and 5. The screen of a row
comes from its design column (column 5).

## Tally

States:

| Source | Rows | met | partly | not met |
|---|---|---|---|---|
| `_src/cov/50-operate.tsv` | 112 | 112 | 0 | 0 |
| `_src/findings/50-operate.tsv` | 17 | 17 | 0 | 0 |
| `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12) | 9 | 6 | 3 | 0 |
| `changes.md` section 6 | 32 | 32 | 0 | 0 |
| `missed.md` section 6 | 29 | 29 | 0 | 0 |
| All | 199 | 196 | 3 | 0 |

Phase 8 changed rows of this file: cov-a the cross rows, cov-b no row (it had none partly) (`phase8/cov-a.md` section 4, `phase8/cov-b.md` section 4). Phase 8 (tidy) recounted both tables from the rows below, the "All" lines included; XC-05 counts as a browser check now (cov-a's text probe of the 88 routes).

How the rows were checked (the strongest check a row has, in this order: seen, browser check, test only, code only):

| Source | Rows | seen | browser check | test only | code only |
|---|---|---|---|---|---|
| `_src/cov/50-operate.tsv` | 112 | 80 | 5 | 27 | 0 |
| `_src/findings/50-operate.tsv` | 17 | 14 | 0 | 3 | 0 |
| `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12) | 9 | 6 | 3 | 0 | 0 |
| `changes.md` section 6 | 32 | 27 | 0 | 5 | 0 |
| `missed.md` section 6 | 29 | 13 | 0 | 16 | 0 |
| All | 199 | 140 | 8 | 51 | 0 |

- No row is left without a check, and none rests on reading the code alone. Parts of rows rest on the code: the job
  chip of rows 14 and 57 (no demo state runs a job on these nodes), the "N merged changes" link of row 66 (a local build
  carries no release notes), partial downloads in row 105, and the option C body of the Rotate dialog (row 26; no
  rotation service in bUnit, opened in the browser).
- Rows that rest on tests only: `_src/cov/50-operate.tsv`: 6, 7, 8, 9, 10, 32, 33, 40, 41, 44, 46, 54, 61, 82, 87, 92, 93, 94, 99, 100, 101, 102, 103, 104, 105, 109, 111; `_src/findings/50-operate.tsv`: FL-16, D-11, D-18; `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12): XC-05; `changes.md` section 6: 6.7, 6.20, 6.22, 6.23, 6.27; `missed.md` section 6: missed 2, missed 3, missed 4, missed 6, missed 7, missed 11, missed 12, missed 14, missed 15, missed 16, missed 19, missed 20, missed 21, missed 22, missed 25, missed 27. Most are states the demo cannot produce: a failed read, an empty or
  unmonitored fleet, a Windows or macOS node, an agent that enrolls from the page, an expired token, a certificate
  close to expiry, a running agent update, a paused download.
- The nine cross findings were `partly` by the rule of phases 4 and 5: a cross finding met on this phase's screens
  only. Phase 8 checked them on every screen: six are met, three stay partly (XC-07, XC-10, XC-12; see their rows).
- "Seen" is a package's or this package's own look in the browser at 1366 dark (`DEMO_STATES=attention,operate` unless
  a cell says otherwise). "Browser check": `check.py` drew, pressed or opened it without anyone looking at it.
- Test names: NPT `NodesPageTests`, NPF `NodesPageFullTests` (and its partial files), NWT `NodesWindowsTests`, NST
  `NodeSelectorTests`, SPT `ServicesPageTests`, AUP `AgentUpdatePanelTests`, ACT `NodesPageFullTests.ActionsC`.

## Rows the finish package changed or gave a test

| Row | Before | Now |
|---|---|---|
| cov 64, 6.10 | The node page's Services tab had no "1 failed" (services decision 14, node decision 1). | The node page reads the node's managed services with each refresh (as the Services page does, five-second limit, never holding the page back) and the tab says "N failed" in the failed tone. Test `NodeDetail_TheServicesTab_CountsTheNodesFailedServices_FromEveryTab`. |
| cov 75 | The node tab's Managed card ended after its last row (services decision 15). | The tab is a growing column; the card reaches the window's bottom (seen at 1366 dark). |
| cov 30 | Add node's Agent fact listed each bundle with its full SHA-256 (eight lines in the demo). | One line ("{version} for linux-x64 · linux-arm64 · win-x64 · osx-arm64") and "SHA-256 of the N bundles" that opens on demand; the command checks the hash itself, as before. Test `AddNode_WithAgentBundles_…`. |
| cov 65, 67, 70, missed 29 | The node Overview of demo-edge was 1.45x. | "Update by hand" sits folded beside Update agent… (opened, it takes the full width); the disk steps sit in the Disk for models card while the disk is low, beside the reason that keeps its explanation and Unused model files…. Tests `C_UpdateNow_AsksFirst_…`, `DegradedDiskWarningsHaveRecoveryStepsForTheNodesOs`. |
| cov 59, 60 | The bar's stamp came after every reason; with login off the reasons took three lines and the stamp a fourth. | The stamp and "last seen" sit on the state's line, the reasons wrap under them (no test: layout; seen). |
| cov 15, XC-05 | The Nodes list showed the master's code word ("placed_gpu_missing: model …"). | The words without the code, whole, as the node page says them. Test `Why_ListsEveryReason…`. |
| cov 44 | Services' loading state was read in the code only. | Test `Loading_ShowsTheManagedCardReading_ThenTheTable`. |
| cov 62 | The node page without monitoring was read in the code only. | Test `Detail_WithoutNodeMonitoring_SaysSo_AndOffersOverview`. |
| cov 82 | "No stored record" and "no admin service" had no test. | Test `Detail_Settings_WithoutARecord_OrWithoutTheAdminService_SaysWhyThereIsNoForm`. |
| cov 101, missed 19 | The 200 lines and an action without words were read in the code only. | Test `Detail_History_ReadsTheLast200Lines_AndShowsAnActionWithoutALabelAsRecorded`. |
| missed 2 | Neutral names in the messages were read in the code only. | Test `TheProductsOwnText_NamesNoThirdPartyProgramAsAnExample`. |
| cov 107, missed 24 | "Approved elsewhere" was read in the code only. | Test `AddNode_ANodeApprovedElsewhere_EndsThePageAsApproved_WithItsNextSteps`. |

## The owner's four answers on phase 5

| Answer | State | Where | How checked |
|---|---|---|---|
| 1. The recipe image check compares the recipe's own runtime's image (missed 3) | met | `ModelEditor.RecipeImage` used by `RecipeFits` and the "Image" requirement line; refusal in the phase 5 pattern | `ModelEditorRecipeImageTests` (6 tests, 8 cases, one per runtime); `ModelEditorNewCTests.ALlamaCppRecipe_OnANativeLlamaCppNode_…`. A real recipe of another runtime cannot be read (`DeploymentRecipe.Parse` takes vLLM and llama.cpp only): test only |
| 2. Add model and llama.cpp Settings within 1.25x at 1366 x 768 with the attention banner | met | Every step of Add model and every Settings tab; highest 1.24x (Add model vLLM Tuning with speculative decoding on), llama.cpp Settings Where and what 1.23x (was 1.31x), Add model first step 1.17x (was 1.28x) | Measured by the answers package in `attention,runtimes` (`answers.md` section 3); `check.py` agrees; `phase5/fields.md` holds (`ModelFieldHelpTests`), the parity fixtures are unchanged (`git diff ad10f26 -- tests/MirbadLLM.UnitTests/Web/Fixtures` empty), `ModelEditorSaveParityTests` pass. Seen |
| 3. Each field's default in its hint (missed 4) | met | 60 hints state a default (58 gained one, 2 reworded); "Empty: {runtime} decides." where the runtime decides | `ModelFieldDefaultsTests` (one per runtime, each sentence rebuilt from the code that applies the value), `ModelEditorSaveParityTests.Defaults_*`; seen for vLLM, llama.cpp and MLX |
| 4. Back and Forward in older browsers | accepted as it is | nothing to do | — |


## Coverage: `_src/cov/50-operate.tsv`

| # | Row | Screen | State | Where in the built page | How checked |
|---|---|---|---|---|---|
| 1 | Nodes: title, subtitle, live stamp | Nodes | met | Nodes head: `nodes-count`, `nodes-updated` (age of the last good reading) | NPT `List_AFailedRead_KeepsTheLastReadingAndItsTime_…`, `List_FollowsTheSharedRefresh_…`; nodes: seen. [seen] |
| 2 | Nodes: Auto-update agents switch (admin) | Nodes | met | Node table card tools: `AgentUpdatesCallout` (`agent-updates-automatic`), asks first | AUP `Callout_TheAutoUpdateSwitch_AsksFirst_…`; NPF `AgentUpdates_TheAutomaticSwitchStaysVisible_…`; nodes: seen; check.py opened its confirm and closed it with Esc. [seen] |
| 3 | Nodes: "N awaiting update" list: node, agent version, blocker or "can be … | Nodes | met | Tools `agent-updates-list` on arrival; each outdated row has its Update line | AUP `Callout_ListsTheOutdatedAgentsOnArrival_InBothLooks`; NPT `Why_…`; seen in `attention,operate` (demo-edge from here, demo-rack by hand; nodes, finish). [seen] |
| 4 | Nodes: Update N nodes and its result message | Nodes | met | `agent-updates-all`, confirm `agent-updates-confirm-all` lists the nodes; result in `nodes-status` (`OnOutcome`) | AUP `Callout_UpdateAll_…`, `Callout_UpdateOutcome_…`; check.py opened "Update 1 node…" and closed it with Esc; the result after sending rests on tests (needs `password`). [browser check] |
| 5 | Nodes: Add node (primary, needs admin login) | Nodes, Add node | met | Head: `nodes-add` (link to `/add-node`), `nodes-add-login`; off with "Needs admin login: off" | NPF `Nodes_AddNode_IsALinkToItsPage_…`, `AddNode_WithoutAdminLogin_SaysSoUpFront_…`; nodes: seen both. [seen] |
| 6 | Nodes: status callout after an action | Nodes | met | `nodes-status` callout in the outcome's tone, with Add model on the node after Approve | NPF `RowMenu_PendingNode_…`, `RowMenu_Reject_…`, the switch test. [test only] |
| 7 | Nodes: "Node monitoring is not running" empty state | Nodes | met | `nodes-unavailable` replaces the table, Go to Overview (Read again left out: nodes decision 9) | NPT `List_ExplainsEmptyAndUnavailable`. [test only] |
| 8 | Nodes: "Reading nodes…" loading line | Nodes | met | Skeleton rows in the table card (`nodes-loading`) | NPF `RenderList` waits for `nodes-loading` to go (the skeleton itself is not asserted). [test only] |
| 9 | Nodes: error callout when the read failed | Nodes | met | `nodes-error`: cause in words, the last reading and its age, `nodes-read-again` | NPT `List_AFailedRead_…`, `List_AFirstReadThatFails_IsNotANodeLessFleet`. [test only] |
| 10 | Nodes: "No nodes yet" empty state with Add node | Nodes | met | `nodes-empty` with Add node and the login requirement | NPT `List_ExplainsEmptyAndUnavailable`. [test only] |
| 11 | Nodes: summary tiles Nodes, Models placed, Memory free, GPUs | Nodes | met | `nodes-summary`: Nodes, Need you, Models placed (each state apart), Host memory free (sum of the N reporting nodes), GPUs | NPT `List_TheNodesThatNeedYouComeFirst_AndTheFiguresSayWhatTheyCount`; seen. [seen] |
| 12 | Nodes: node cards grid (3 / 2 / 1 columns) | Nodes | met | `nodes-table`, five columns, the nodes that need you first | NPT `List_KeepsStateHeadroomModelsAndAlerts_…` (5 th, 5 td), `List_TheNodesThatNeedYouComeFirst_…`; seen. [seen] |
| 13 | Node card: id (link), display name, agent version, OS chip, runtime chips | Nodes | met | Node column: `nodes-name-`, `nodes-system-`, `nodes-agent-version-`, `nodes-runtimes-` | NPT `List_KeepsState…`; NWT `List_MixedFleet_NamesEveryNodesSystem_InWords`; seen. [seen] |
| 14 | Node card: state badge, Draining chip, running job chip | Nodes | met | `nodes-state-`, `nodes-draining-`, `nodes-job-` (link to the job) | NPF `DegradedAndDraining_…`, `RowMenu_DrainThenUndrain_…`; seen. The job chip: read in the code (no demo state runs a job on a node with these screens; `OnlyTheDgx_LooksClean` asserts it is absent). [seen] |
| 15 | Node card: reasons text and "last seen" | Nodes | met | `nodes-reasons-{id}`: one line per reason with its control (`nodes-act-*`), `nodes-seen-` | NPT `Why_ListsEveryReason…` (finish: the master's code word is not shown), `List_ShowsEveryStateWithReasons_…`; seen (demo-edge, demo-old, demo-new). [seen] |
| 16 | Node card: headroom (per-GPU bars, host RAM, unified ring, no reading) | Nodes | met | Memory column: a bar per GPU or one for unified / host RAM, GiB a new model can get (one segment: nodes decision 5) | NPT `List_KeepsState…`, `List_DiscreteNode_…`, `List_RendersDashes_…`, `List_WorksWithTheRegistryAlone`; NPF `ACpuOnlyNode_…`; seen. [seen] |
| 17 | Node card: "N Ready / N placed" and placed-model pills | Nodes | met | Models column: `nodes-model-{id}-{model}` links with `nodes-model-state-`, `nodes-models-count-` | NPT `List_KeepsState…`; seen (Starting with clock, Failed, Stopped, Ready). [seen] |
| 18 | Node card: alerts list (certificate, failed models, rotation failed, agent … | Nodes | met | Alerts are lines with their control; failed models beside the state | NPT `Why_…`, `Alerts_…`; seen. [seen] |
| 19 | Node card: "Open" link | Nodes, a node | met | `nodes-open-{id}` at the row's end; the name is the same link | NPT `List_KeepsState…`; seen. [seen] |
| 20 | Node card: Approve… button on a pending node | Nodes | met | `nodes-approve-open-{id}` once per pending row; off with "Not enrolled" (`ApproveRefusal`) | NPF `RowMenu_PendingNode_OffersApproveAndReject_…`; ACT `C_Inline_TheBarAndTheCertificateCard_…`; seen (demo-new). [seen] |
| 21 | Nodes: pager | Nodes | met | `nodes-pager` in the table footer | NPT `List_IsPaged`; seen. [seen] |
| 22 | Row menu: Approve…, Reject…, Drain… / Undrain…, Rotate certificate…, Re-pair … | Nodes | met | Row menu `nodes-more-{id}`: Drain…/Undrain…, Rotate certificate… (with its reason when off), Re-pair…, Services, Add model on this node, Reject… / Revoke… | NPF `RowMenu_ApprovedNode_…`, `RowMenu_*`; ACT `C_RowMenu_KeepsRotateWithItsReason_…`; seen. [seen] |
| 23 | Dialog: Approve (pending facts, pin note, "has not enrolled yet") | Nodes, Add node, a node | met | `node-approve` from the list, Add node and the pending node's bar | ACT `C_Approve_DrawsOptionC_…`; NPF `Approve_IsRefusedInPlace_…`, `Detail_ThePendingNodesPage_…`; seen opened on `/nodes` and `/nodes/demo-new`, closed with Esc. [seen] |
| 24 | Dialog: Reject | Nodes, Add node, a node | met | `node-reject` from the row menu, the pending bar and Add node | NPF `RowMenu_Reject_…`, `AddNode_Reject_AsksFirst_ThenRemovesThePendingNode`; check.py opened it on demo-new; from Add node: test only. [browser check] |
| 25 | Dialog: Drain / Undrain | Nodes, a node | met | `node-drain` / `node-undrain`, naming the models that keep serving | ACT `C_Drain_…`; NPF `RowMenu_DrainThenUndrain_…`, `Detail_AnActionsResult_TakesItsTone_…`; seen opened and closed (demo-dgx, demo-edge). [seen] |
| 26 | Dialog: Rotate certificate (current expiry, "Rotating…") | Nodes, a node | met | `node-rotate`: expiry, renewal date, fingerprint; from the bar, the menu and the certificate card | ACT `C_RowMenu_…` (its reason); NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`; the C body read in the code (no rotation service in bUnit); seen opened on demo-edge. [seen] |
| 27 | Dialog: Re-pair (uid, token lifetime, login requirement, command, … | Nodes, a node | met | `node-rekey`, one name "Re-pair" | ACT `C_RePair_HasOneName_…`; NPF `RowMenu_Rekey_…` (3); seen off with "Needs admin login". [seen] |
| 28 | Dialog: Revoke (unplace checkbox, typed id, drain note, login requirement) | Nodes, a node | met | `node-revoke`; its condition beside the bar's button (`node-revoke-condition-{id}`) | ACT `C_Revoke_…`, `C_Inline_RevokeCarriesItsCondition_…`; NPF `Detail_TheBar_Holds…`; seen off with "Needs admin login". [seen] |
| 29 | Add node step 1: explanation, login-disabled callout, Node id with live check, … | Add node | met | Add node card 1 `add-node-details`: login, `add-node-id` live check, name, lifetime, `add-node-confirm` with its reason | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_*`, `AddNode_WithoutAdminLogin_…`; seen (login off, and on with `password`). [seen] |
| 30 | Add node step 2: join command per OS, token at a prompt or in the command, … | Add node | met | Card 2 `add-node-join`: `JoinCommandView` (system and token choices, command and token with Copy, facts; finish: the agent bundles in one line, their SHA-256 open on demand), expiry in the header | NPF `AddNode_CreatesTheToken_…`, `AddNode_WithAgentBundles_…` (finish: the line and the list), `AddNode_WithoutAgentBundles_…`; NWT `AddNode_WithTheWindowsBundle_…`; seen with `password` (nodes, finish; token blurred). [seen] |
| 31 | Add node step 2: "Waiting for the agent to connect…", Check now, Withdraw … | Add node | met | Card 3 `add-node-waiting`, `add-node-check`, `add-node-withdraw` asks first; leaving does not cancel | NPF `AddNode_WithdrawToken_AsksFirst_…`; seen with `password` (Withdraw confirmed by nodes and finish). [seen] |
| 32 | Add node step 2: token expired message | Add node | met | `add-node-expired` with `add-node-new-token` keeping the details | NPF `AddNode_AnExpiredToken_OffersANewOne_WithTheSameDetails`. [test only] |
| 33 | Add node step 3: "The agent enrolled" callout, pending facts, Reject, Approve | Add node | met | `add-node-enrolled`, `PendingNodeFacts`, Approve… / Reject… through `NodeActionDialogs` | NPF `AddNode_CreatesTheToken_…`, `AddNode_Reject_…` (no agent can enroll from the page in the demo). [test only] |
| 34 | Add node: wizard steps Details, Join command, Approve | Add node | met | `add-node-steps`, each step says what it decided | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_WaitsForTheRegistryRead_…`, `AddNode_AnExpiredToken_…`; seen. [seen] |
| 35 | Services: title and subtitle | Services | met | Services head; the subtitle is the line beside the switch | SPT `Renders_ManagedByDefault_…`; seen. [seen] |
| 36 | Services: scope bar (Node selector, "Open {node}", live stamp) | Services | met | Head: node `select` `services-node-selector`, `services-node-link`, `services-stamp` | NST `Services_TwoNodes_…`, `Services_WithoutANodeInTheLink_…`; SPT `Page_CarriesAnUpdatedStamp_…`; seen. [seen] |
| 37 | Services: error callout and green notice after an action | Services | met | `services-error` (Read again, the reading kept), `services-notice` in the outcome's tone | SPT `AFailedReading_KeepsTheLastOne_…`, `Protect_ActsAtOnce_AndSaysSo`, `BulkWithOneRefusal_…`; a Start seen (green). [seen] |
| 38 | Services: memory headroom bar | Services | met | `services-figures`: five figures (RAM and GPU memory with free and reserve); the bar stays on the node's Overview | SPT `Figures_LeadThePage_…`; NST `Services_HeadroomFollowsTheSelectedNode`; seen. [seen] |
| 39 | Services: "{node} can't manage services" with reason and links to nodes that can | Services | met | `services-unsupported` with the reason, links to the node and the nodes that can | NST `Services_NodeWithoutHostServiceSupport_…`; NWT `…WithoutServicesScm_…`; seen (demo-rack; demo-dgx in the calm fleet). [seen] |
| 40 | Services: "Windows services can't be read right now" | Services | met | `scm-unavailable` with the agent's detail and Read again | NWT `Services_WindowsNodeWhoseScmIsDown_…` (no Windows node in the demo). [test only] |
| 41 | Services: "Host agent not installed" (macOS, Linux) with the install command | Services | met | `host-agent-missing(-mac)` with the install lines and Read again; containers still listed (no Copy button: services decision 13, as today) | SPT `MissingAgent_ShowsInstallInstructions…`; NWT `Services_MacNodeWhoseHostdIsDown_…`. [test only] |
| 42 | Services: tabs Managed (N services) / Discovered (N found) | Services | met | One switch `services-tabs` with the counts | SPT `Switch_ReadsAsLabelAndCount_…`; seen. [seen] |
| 43 | Managed: summary "N running · X in use" | a node, Services | met | Managed tools bar: "N running · X RAM and Y GPU memory in use" | seen; read in the code. [seen] |
| 44 | Managed: loading line and empty state per OS | Services | met | `services-loading` (skeleton in the Managed card), `services-empty` per system with its next step | SPT `Loading_ShowsTheManagedCardReading_ThenTheTable` (finish), `Empty_ExplainsWhereServicesComeFrom`, `Empty_OffersDiscoveredAsTheNextStep`. [test only] |
| 45 | Managed: filter field with match count | a node, Services | met | `managed-filter`, `managed-filter-count` | SPT `ManagedFilter_ShowsALiveMatchCount_…`; seen. [seen] |
| 46 | Managed: bulk bar (Restart, Stop, Start, Clear selection, protected note) | Services | met | Tools right side: `bulk-count`, Restart N…, Stop N…, Start N… with reasons, Untick all, protected note | SPT `Bulk_…`, `BulkStop_…`, `BulkRestart_…`, `BulkStart_OnlyTakesStoppedServices`. [test only] |
| 47 | Managed table: select, Service (name, Protected tag, description, error), Kind … | a node, Services | met | `services-table`: RAM and GPU two columns, Start at boot, a failed row red | SPT `Renders_KindsStatesMemoryAndUptime`, `Switch_…`, `Rows_HaveOneActionArea_…`; seen. [seen] |
| 48 | Managed row buttons Protect / Unprotect / Remove (in the name cell) | Services | met | Row menu `more-{name}`: Protect, Unprotect…, Stop managing… | SPT `Rows_HaveOneActionArea_…`, `Unprotect_AsksForNameAndSession_…`, `LoginOff_ProtectSaysWhyItIsOff_…`; seen by keyboard. [seen] |
| 49 | Managed row actions Restart, Stop or Start | Services | met | Start… / Restart… / Stop… buttons, each asks with the memory it frees or takes | SPT `StopDialog_StatesTheMemoryEffect`, `StartDialog_OfAFailedService_…`, `OpeningAndCancellingEveryDialog_ChangesNothing`; Start of Ollama seen. [seen] |
| 50 | Discovered: summary, intro per OS, login-off callout | Services | met | Discovered: summary, the line beside the switch, the login-off callout | SPT `LoginDisabled_…`; NWT `Services_WindowsNodeWithScm_…`, `Services_MacNodeWithHostd_…`; seen. [seen] |
| 51 | Discovered: filter, Kind filter with counts (not on Windows), Refresh, loading … | Services | met | Find, Kind filter with counts, List again with the list's age, loading, problem lines | SPT `TabsAndKindFilter_ShowCounts`, `DiscoveredFilter_…`, `Discovered_IsPaged_…`; the containers problem line seen. [seen] |
| 52 | Discovered table: Service (title, unit, "System — not manageable"), Kind, … | Services | met | Discovered table, not managed first, Add to managed… / Managed / System: cannot be managed | SPT `Discovered_PutsWhatCanBeAddedFirst_…`, `DeniedRows_…`; seen. [seen] |
| 53 | Service dialog: Stop / Restart / Start / autostart off, effect text, … | a node, Services | met | `service-dialog`: effect with figures, autostart note, protected unit name typed | SPT `StopDialog_…`, `ProtectedStop_…`, `ProtectedAutostartOff_…`; a protected Stop seen. [seen] |
| 54 | Bulk dialog: "{Verb} N services?", list, skipped list, autostart note | a node, Services | met | `bulk-dialog`: title naming the node, list, skipped, autostart note | SPT `BulkStop_OneDialog_…`. [test only] |
| 55 | Whitelist dialog: Add (effect, Windows -AllowService line, Display name, … | Services | met | `whitelist-dialog` (Add: effect, Windows line, name, Protected), Unprotect…, Stop managing… | SPT `AddDialog_…`, `AddDialog_AnonymousSession_…`; NWT `Services_WindowsNodeWithScm_…`; check.py opened them and closed them with Esc (login off: they say so). [browser check] |
| 56 | Node: title (id, display name), back link "Nodes" | a node | met | Object bar: the id is the switcher (`node-switch`), `node-display-name`; the trail and "All nodes" lead back | NPF `Detail_HeaderCarries…`; seen. [seen] |
| 57 | Node: state badge, Draining chip, job chip | a node | met | `node-state-badge`, `node-draining`, `node-job` | NPF `Detail_HeaderCarries…`, `OnlyTheDgx_LooksClean`; seen (Degraded, Offline, Online, Pending). The job chip: read in the code. [seen] |
| 58 | Node: OS badge, CPU arch, runtime chips | a node | met | GPUs tab, Hardware and agent (`node-os`, `node-runtimes`); the switcher's lines | NPT `Detail_SettingsIsOneWindow_AndTheHardwareFactsAreOnGpus`; NWT; seen. [seen] |
| 59 | Node: first health reason with "(+N more on Overview)" | a node | met | `node-state-reason`: every reason in short form, on every tab | NPF `Detail_TheBar_Holds…`, `ShortReason_…`; seen. [seen] |
| 60 | Node: "last seen" and live "updated" stamp | a node | met | Bar stamp (age of the reading) and `node-last-seen` for a node that is not Online, on the state's line (finish) | NPF `Detail_AFailedReading_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 61 | Node: status callout after an action, error callout | a node | met | `node-status` under the bar in the outcome's tone; `node-error` with `node-read-again` | NPF `Detail_AnActionsResult_TakesItsTone_…`, `Detail_AFailedReading_…` (the demo cannot fail a read). [test only] |
| 62 | Node: "Node monitoring is not running", "Reading the node…", "Node not found" | a node | met | `node-unavailable`, `node-loading`, `node-not-found`, each with its next step | NPT `Detail_WithoutNodeMonitoring_SaysSo_AndOffersOverview` (finish), `Detail_UnknownOrRevokedNode_ShowsNotFound`; check.py ran `nodes/nope` (node package, calm). [browser check] |
| 63 | Node header actions: Approve…, Drain… / Undrain…, Rotate certificate…, … | a node | met | Bar: `NodeRowMenu` Inline (Drain…, Rotate certificate…, Re-pair…, Revoke…); a pending node: Approve… and Reject… | NPF `Detail_ThePendingNodesPage_…`, `Detail_TheBar_Holds…`; seen. [seen] |
| 64 | Node tabs: Overview, GPUs (count), Services, Operations (count open), Settings … | a node | met | `node-tabs`: GPUs count, Services "N failed" (finish: `node-tabs-tab-services-badge`), Operations open count, Settings "CA rotation"; the tab in the address | NPF `OnlyTheDgx_LooksClean`, `Detail_SettingsTab_…`, `Detail_AnOldSettingsSectionLink_…`; NST `NodeDetail_TheServicesTab_CountsTheNodesFailedServices_FromEveryTab` (finish); seen ("1 failed" on demo-edge, finish). [seen] |
| 65 | Overview: Agent update panel (versions, verified / updating / ended, 4 steps, … | a node | met | `AgentUpdatePanel` as the body of the agent reason in the first card | NPF `Detail_WhyItIsDegraded_IsTheFirstCard_AndTheAgentUpdateIsTheBodyOfItsReason`; AUP `C_UpdateNow_AsksFirst_…` (finish: Update by hand beside the button), `C_AFailedUpdate_IsSaidInWords_…`; seen (demo-edge, demo-rack). Updating and ended states: tests only. [seen] |
| 66 | Overview: "What changes in this update" (collapsed) | a node | met | A link "N merged changes" to Releases, or "This build carries no release notes" (actions decision 11) | seen (no notes in a local build); the link: read in the code. [seen] |
| 67 | Overview: "Update by hand" (collapsed): shell, SHA-256, commands, Copy | a node | met | `agent-update-manual`: open with Copy and the button's reason when the agent cannot update itself; folded beside Update agent… otherwise (finish) | AUP `C_AndClassic_UpdateByHand_IsOpen_…`, `C_UpdateNow_AsksFirst_…`; seen open on demo-rack, folded on demo-edge. [seen] |
| 68 | Overview: Headroom (per-GPU bars, admittable, legend, mismatch note, host RAM) | a node | met | Headroom card: a bar per GPU and host RAM, GiB a new model can get, legend, measured / budget note | NPF `Detail_DiscreteNode_DrawsOneHeadroomBarPerGpu_OnOverview`, `Detail_HeaderCarries…`; seen. [seen] |
| 69 | Overview: Models on this node (served name link, state, runtime, budget, GPUs, … | a node | met | Models on this node, with Add model on this node | NPF `Detail_AnOldModelsLink_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 70 | Overview: Attention (why degraded, reasons with help, disk recovery steps, … | a node | met | "Why {id} is Degraded" first at every width; each reason with its explanation and action; the disk steps in the Disk for models card while the disk is low (finish) | NWT `DegradedDiskWarningsHaveRecoveryStepsForTheNodesOs` (finish: where the steps sit); NPF `Detail_FencingState_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 71 | Overview: At a glance (address, OS, CPU, memory, GPUs, runtimes and versions, … | a node | met | Hardware and agent on GPUs; Disk for models on Overview | NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 72 | GPUs: empty states, Vulkan note, unified-memory note | a node | met | `node-gpus-empty`, `node-gpus-vulkan`, `node-gpus-unified` (card footer) | NPF `ACpuOnlyNode_…`, `AVulkanNode_…`, `Detail_GpusTab_OnAMac…`; unified seen on demo-rack (demo). [seen] |
| 73 | GPUs table: GPU (index, name, UUID), VRAM total, Used, Free, Reserve, … | a node | met | GPU table plus For a new model and Models here | NPF `Detail_TheGpuTable_SaysWhatANewModelCanGet_…`, `Detail_GpusTab_ShowsEveryGpu…`; seen. [seen] |
| 74 | Services tab: pending-node text | a node | met | A pending node has no tabs; the bar says when they open (`node-pending-tabs`) | NPT `Detail_PendingNode_FromTheRegistryAlone`; seen (demo-new). [seen] |
| 75 | Services tab: NodeServices with Managed and Discovered sub-tabs | a node, Services | met | `NodeServices` Managed table for the node and the link to Services; the tab is a growing column (finish) | NST `NodeDetail_ServicesTab_ManagesThatNodesServices_ManagedOnly_…`; seen (finish: the card reaches the window's bottom). [seen] |
| 76 | Operations: Running now (count, job panel, open operations table, empty text) | a node | met | Running now in words (no "started by": node decision 2) | NPF `Detail_OperationsTab_ListsOpenOperations_…`, `Detail_PagesOpenOperations`; seen. [seen] |
| 77 | Operations: Downloads (folder, repo, state, "Paused: needs the token" link, … | a node | met | Downloads on this node; a paused one links to the model's Settings | NPF `Detail_PausedDownloadOfAPlacedModel_…`; seen empty. [seen] |
| 78 | Operations: Unused model files (Scan storage, list, typed confirm, Delete … | a node | met | Unused model files dialog from Disk for models and the disk-low reason | NPF `Detail_UnusedModelFiles_AsksForTheTypedId_…`, `…_WithoutAdminLogin_…`; seen opened (scan) on demo-edge; no delete in the demo. [seen] |
| 79 | Operations: Recent commands (command, target, result, when, who, detail and … | a node | met | History card: exact time, action in words, actor, detail, error code | NPF `Detail_RecentCommands_…`, `Detail_History_…`; seen. [seen] |
| 80 | Operations: Clear history with Confirm clear / Cancel | a node | met | A filter of the viewer's own (All / Failed or refused; From), lines hidden and Show all | NPF `Detail_History_IsFilteredInTheViewersOwnView_…`; seen. [seen] |
| 81 | Settings sub-tabs General, Agent certificate, CA rotation, Hardware and agent | a node | met | Settings one window: General, Agent certificate, CA rotation, Revoke | NPT `Detail_SettingsIsOneWindow_…`, `Detail_AnOldSettingsSectionLink_…`; seen. [seen] |
| 82 | Settings General: states "no stored record yet" and "node admin service is not … | a node | met | `node-settings-unavailable` (no record), `node-settings-readonly` (no admin service) | NPT `Detail_Settings_WithoutARecord_OrWithoutTheAdminService_SaysWhyThereIsNoForm` (finish). [test only] |
| 83 | Settings General: Display name, Labels, Agent address, Other addresses | a node | met | Form row 1: display name, labels, agent address, other addresses on one line | NPF `Detail_Settings_SavesEveryFieldAsBefore_…` (written on the old page first); seen. [seen] |
| 84 | Settings General: Host RAM / Memory reserve, GPU n reserve | a node | met | Reserves with the unit; the GPU reserve hint | same parity test; seen. [seen] |
| 85 | Settings General: Concurrent starts (saved, not applied) | a node | met | Concurrent starts read-only, "Set on the node" | NPF `Detail_Settings_NeverSendsConcurrentStarts`; seen. [seen] |
| 86 | Settings General: Default vLLM image, Approved vLLM image digest, llama.cpp … | a node | met | Images and digests, a digest checked as typed | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`, `DigestError_…`; the fields seen. [seen] |
| 87 | Settings General: error callout, sticky Save / Discard changes when the form … | a node | met | Card footer: what changed, Save N changes, Discard, the result beside the form | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 88 | Settings General: Danger zone "Revoke this node" | a node | met | Revoke card on Settings and Revoke… in the bar | NPF `Detail_TheBar_Holds…`; seen. [seen] |
| 89 | Settings Agent certificate: Expires, Renewal due, Key fingerprint, Pending key, … | a node | met | Agent certificate card with Rotate certificate… and Re-pair…; expiry and fingerprint in the bar | NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`; seen. [seen] |
| 90 | Settings CA rotation: none, or rotation id, stage, started, this node's … | a node | met | CA rotation card with Backups | same test; seen ("None running"). [seen] |
| 91 | Settings Hardware and agent (same section as At a glance) | a node | met | Hardware and agent once, on GPUs | NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 92 | Nodes: reason "The master has no live status for this node yet." for an offline … | Nodes | met | The "no live status" line in the state column | NPT `List_ShowsEveryState…`, `Why_…`. [test only] |
| 93 | Nodes: a pending node that has not enrolled cannot be approved (needs its … | Nodes, a node | met | Approve… off with "Not enrolled" (row and pending bar) | ACT `C_Inline_TheBarAndTheCertificateCard_…`; NPT `Detail_PendingNode_FromTheRegistryAlone`. [test only] |
| 94 | Nodes: certificate warning starts 30 days before expiry | Nodes, a node | met | "Certificate expires in N days" line with Certificate (Nodes) and "Certificate in Settings" (node) | NPT `Alerts_…`, `Why_…` (the demo cannot age a certificate). [test only] |
| 95 | Nodes: memory texts "Host RAM, no GPU reading", "Host RAM, CPU only", "Unified … | Nodes | met | Memory column sub-lines | NPT `List_KeepsState…`, `List_DiscreteNode_…`, `List_RendersDashes_…`; NPF `ACpuOnlyNode_…`; seen ("No memory reading yet"). [seen] |
| 96 | Agent updates: the reasons an agent cannot be updated from the master (not … | Nodes, a node | met | Update dialog lists each node with Yes or its reason; the node's blocker by hand | AUP `Callout_UpdateAll_…`, `C_AndClassic_UpdateByHand_…`; seen (the confirm opened by check.py, demo-rack's blocker). [seen] |
| 97 | Agent updates: the automatic updater updates one node at a time | Nodes | met | Said in the Auto-update confirm | AUP `Callout_TheAutoUpdateSwitch_…`; NPF `AgentUpdates_TheAutomaticSwitchStaysVisible_…`; check.py opened the confirm. [browser check] |
| 98 | Node: reason help texts (model folder low, GPU used outside, program not … | a node | met | Each reason's explanation in the first card; clock limits | NWT (`node-reason-help-*`), `ClockAndReasonTexts`; the disk help seen. [seen] |
| 99 | Node: agent's own status (downloads, clock) is read apart, 5 s limit, with its … | a node | met | `node-agent-details-error` in words; downloads and clock say "not read" | NPF `Detail_AgentStatusUnreadable_SaysSo_…`, `Detail_DoesNotWaitForTheAgentStatusRead_…`. [test only] |
| 100 | Node: old tab names in the address (models, commands, certificates) still open … | a node | met | `?tab=models/commands/certificates` open Overview, Operations, Settings | NPF `Detail_OldTabLinks_…`, `Detail_AnOldCertificatesLink_…`. [test only] |
| 101 | Node: audit list reads the last 200 lines; unknown actions shown as recorded | a node | met | History reads 200 lines; an action without words shows as recorded | NPT `Detail_History_ReadsTheLast200Lines_AndShowsAnActionWithoutALabelAsRecorded` (finish). [test only] |
| 102 | Node: actor forms "Admin (session xxxxxx)", "System (x)", "API ip", … | a node | met | "By" column: Admin (session …), System, API ip, Configuration | NPF `Detail_RecentCommands_…`, `Detail_History_…` ("API 192.0.2.7"). [test only] |
| 103 | Node settings: validation messages (reserve required, GiB number, whole number … | a node | met | Errors under their field; Save only when something changed | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 104 | Node: CA rotation stage and per-node progress texts | a node | met | CA rotation card's stage and progress texts, "re-pair it" | NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`. [test only] |
| 105 | Unused model files: folders of partial downloads and folders in use are left … | a node | met | Said above the list in the Unused model files dialog | NPF `Detail_UnusedModelFiles_…` (a folder a model uses is left out); partial downloads: read in the code. [test only] |
| 106 | Add node: id rules (1–40 characters, reserved id, id of a revoked node cannot … | Add node | met | Id hint and the "Id taken" error with Open {id} | NPF `AddNode_IdCheck_RefusesEnrolledRevokedAndReservedIds_AndATakenIdLinksToItsNode`; seen (taken id, keyboard). [seen] |
| 107 | Add node: looks for the enrolment every 2 s; closes itself when the node was … | Add node | met | "This page looks every 2 s" with the check's age; approved elsewhere ends the page as approved | NPF `AddNode_ANodeApprovedElsewhere_EndsThePageAsApproved_WithItsNextSteps` (finish); the waiting text seen. [seen] |
| 108 | Add node: messages after Withdraw ("was withdrawn; it no longer works", "No … | Add node | met | Outcome of the Withdraw confirm in `add-node-status` | NPF `AddNode_WithdrawToken_…`; ACT `C_WithdrawToken_…`; seen ("…was withdrawn; it no longer works."). [seen] |
| 109 | Join command: Windows notes on where the token stays visible (history, … | Add node | met | Text above the Windows command, both token modes | NWT (unchanged part). [test only] |
| 110 | Services: autostart text On / Off / "Fixed · detail" and switch off when it … | a node, Services | met | Start at boot: switch On / Off, or "Fixed · detail" in words | SPT `StaticUnit_AutostartCannotBeToggled`, `AutostartSwitch_CallsTheManager`; seen. [seen] |
| 111 | Services: Protect acts at once; Unprotect and turning autostart off on a … | Services | met | Protect acts at once and says so; Unprotect… and a protected autostart off ask with the unit name | SPT `Protect_ActsAtOnce_AndSaysSo`, `Unprotect_…`, `ProtectedAutostartOff_…`. [test only] |
| 112 | Services: unsupported-node reasons per system (Windows agent too old or feature … | Services | met | `services-unsupported-why` per system | NWT `…WithoutServicesScm_…`, `Services_MacNodeWithoutHostd_…`; NST `Services_NodeWithoutHostServiceSupport_…`; seen (demo-rack). [seen] |

## Findings: `_src/findings/50-operate.tsv`

| # | Id | State | Where | How checked |
|---|---|---|---|---|
| 1 | FL-06 | met | Nodes, Models column: links with state words | NPT `List_KeepsState…`; seen. [seen] |
| 2 | FL-07 | met | Nodes: the Agents line on arrival, an Update line per outdated node; the confirm lists the nodes and says each agent restarts | AUP `Callout_*`; seen. [seen] |
| 3 | FL-08 | met | One Approve per pending row and on the pending bar; "Re-pair…" in menus, buttons, titles, labels | NPF `RowMenu_PendingNode_…`, `Detail_ThePendingNodesPage_…`; ACT `C_RePair_HasOneName_…`; NWT ("Re-pair token"); seen. [seen] |
| 4 | FL-09 | met | `nodes-status`, `node-status`, `add-node-status`, `services-notice` in the outcome's tone | NPF `AddNode_WithdrawToken_…` (ok), `AddNode_Reject_…` (warn), `Detail_AnActionsResult_TakesItsTone_…`; SPT `Protect_ActsAtOnce_AndSaysSo`, `BulkWithOneRefusal_…`; a green Services message seen. [seen] |
| 5 | FL-10 | met | Add node: Reject… and Withdraw token… through `NodeActionDialogs` | NPF `AddNode_Reject_AsksFirst_…`, `AddNode_WithdrawToken_AsksFirst_…`; Withdraw seen with `password`. [seen] |
| 6 | FL-11 | met | Node Overview: the first card | NPF `Detail_WhyItIsDegraded_IsTheFirstCard_…`; seen at 1366, 1920 and 400. [seen] |
| 7 | FL-12 | met | History filter of the viewer's own | NPF `Detail_History_IsFilteredInTheViewersOwnView_…`; seen. [seen] |
| 8 | FL-13 | met | Unused model files dialog (scan, admin login, typed id, red confirm, a result per folder) | NPF `Detail_UnusedModelFiles_*`; seen opened on demo-edge. [seen] |
| 9 | FL-14 | met | Expiry and fingerprint in the bar's facts and on the certificate card beside Rotate and Re-pair | NPF `Detail_TheBar_Holds…`, `Detail_SettingsTab_ShowsTheAgentCertificate_…`; seen. [seen] |
| 10 | FL-15 | met | Concurrent starts read-only with its source | NPF `Detail_Settings_NeverSendsConcurrentStarts`; seen. [seen] |
| 11 | FL-16 | met | Stamps on Nodes, the node page and Services keep the last good reading's time after a failed read | NPT `List_AFailedRead_…`; NPF `Detail_AFailedReading_…`; SPT `AFailedReading_KeepsTheLastOne_…` (the demo cannot fail a read). [test only] |
| 12 | FL-17 | met | Hardware and agent: a key-value list, figure and unit joined | NWT ("RTX 5060 Ti 16.0 GiB"); seen on GPUs. [seen] |
| 13 | FL-18 | met | One action area per service row; "Stop managing…" seen and spoken | SPT `Rows_HaveOneActionArea_…`; seen, by keyboard. [seen] |
| 14 | FL-19 | met | Services in Operate; the node tab shows the Managed table and links to the page | NST `NodeDetail_ServicesTab_…ManagedOnly_…`; seen. [seen] |
| 15 | D-11 | met | Operations › Downloads: a paused download links to the model's Settings | NPF `Detail_PausedDownloadOfAPlacedModel_…`. [test only] |
| 16 | D-18 | met | As FL-16 on the node page and Nodes | NPF `Detail_AFailedReading_…`; NPT `List_AFailedRead_…`. [test only] |
| 17 | D-19 | met | Concurrent starts never sent | NPF `Detail_Settings_NeverSendsConcurrentStarts`; seen read-only. [seen] |

## Findings: `_src/findings/00-cross.tsv` (the rows that name these screens)

| Id | State | Where | How checked |
|---|---|---|---|
| XC-01 | met | Met on these screens: Operate › Nodes, Add node, Services in the second bar | `NavMapTests`; `ShellMarkupTests.Services_IsRebuilt_…`; seen. [seen] Phase 8 (cov-a): every screen: `NavMapTests` and `ShellPartsTests.EveryRoutablePage_IsCoveredByTheTemplatesAbove` (every routable page has a place), `shellwidth.py` on all routes in the full demo state; each phase met it on its own screens. |
| XC-03 | met | Met on these screens: every node, agent, token, service and cleanup action asks first; nothing acts on load | ACT, NPF, SPT `OpeningAndCancellingEveryDialog_ChangesNothing`; check.py opened every dialog of the Operate routes and closed it with Esc (finish sweep), node flags and service states unchanged (packages). [seen] Phase 8 (cov-a): every screen: each phase met it on its screens; `check.py --no-others` opened every dialog of the 88 routes in the full demo state and closed it with Esc, and afterwards the models and nodes were in the states the state set starts with. |
| XC-05 | met | Met on these screens: causes in words, exceptions in the log; finish removed the master's code word from the Nodes list ("placed_gpu_missing:") | NPT `List_AFailedRead_…`, `Why_…`; NPF `Detail_AFailedReading_…`, `Detail_AgentStatusUnreadable_…`; SPT `AFaultOfTheMaster_IsSaidInPlainWords_…`. Errors the master's services recorded are shown as recorded (node decision 11). [test only] Phase 8 (cov-a): every screen: the two catch-alls left on phase 1 and 2 screens print plain words now (the takeover banner, `FailureText.Of`; the move dialog's Start, `ModelLifecycleWords.Refusal`, which also names an unreachable agent now: before, "The HTTP/2 server reset the stream…" reached the user); tests `TakeoverBannerTests.ATakeoverThatFailsOnTheMasterSaysTheCauseInPlainWordsWithoutTheExceptionsText`, `PlacementEditorTests.MoveDialog_StartWhenTheTargetNoLongerAnswers_SaysSoInPlainWords`, `ModelControlsTests`. Every other exception message a page prints is a product exception's sentence (read in the code, listed in `phase8/cov-a.md`); a text probe of the 88 routes in the full demo state found no exception text. [browser check] |
| XC-06 | met | Met on these screens: every off control says why beside it | check.py (dead) on every Operate route (finish sweep); SPT `BulkStart_…`, `LoginOff_…`; ACT `C_Revoke_…`, `C_Inline_…`. [browser check] Phase 8 (cov-a): every screen: `check.py --no-others` (no disabled control without a visible reason) 0 problems on the 88 routes in the full demo state. |
| XC-07 | partly | Met on these screens: reasons, memory in words, outdated agents, certificate expiry beside its actions on arrival; "Update by hand" is folded only when the agent can update itself (the design's state) | seen. [seen] Phase 8 (cov-a): every screen: a probe of the 88 routes in the full demo state found two folded parts only: Tune's "Full output" and a node's "Update by hand" when its agent can update itself (phase 6, the design's state). Partly, by decision 5 of phase 3 (`phase3/tune.md`). |
| XC-09 | met | Met on these screens: the phase 0 parts, one date format (history adds seconds) | read in the code; seen. [seen] Phase 8 (cov-a): every screen: one set of parts (`UiKit` and every old branch gone, Bootstrap removed: `phase8/parts.md`, `phase8/css.md`); one date form: a text probe of the 88 routes in the full demo state found one other form, an offline node's "last contact 2026-12-23 14:27:35Z", which the pages now say as "23 Dec 14:27" (phase 8 review: `NodeDetail.ReasonText` shortens the stamp; the master's reason keeps main's text for the API and MCP; `NodeDetailC.ReasonText_SaysTheMastersTimeStampInTheConsolesDateForm`, `FleetStatusTests`), beside two kept on purpose (a log line's own time, phase 2 decision 7; node history adds seconds, phase 6). |
| XC-10 | partly | Met on these screens: Nodes' figures and model words from `FleetStatus` / `ModelCounts` | NPT `List_TheNodesThatNeedYouComeFirst_…`; seen. [seen] Phase 8 (cov-a): the top bar, Overview, Models, Evaluate and the node scope count through `FleetStatus` / `ModelCounts` (tests of phases 1, 2, 3 and 6). Still partly: the Nodes list counts a node's Ready and Failed models from the agent's own runtime list (`Nodes.razor:829` and `:929`), not `FleetStatus.CountModelsOn`: the same words from another source, so the two can differ while a report is late. A phase 6 screen, left to cov-b or the lead. Phase 8 (tidy): the Nodes list now counts each row's Ready and Failed models with `FleetStatus.CountModelsOn`, the source of the badges beside them and of the KPI (the agent's list only until the model states are read); test `NodesPageTests.ARowsModelCounts_AreThePlacedModelsInTheMastersStates_NotTheAgentsOwnList`, seen on `/nodes` in the full demo state. Still partly: Node detail's Models card counts and badges its models from the agent's own list (that page reads no model states; `phase8/tidy.md` section 5). |
| XC-11 | met | Met on these screens: no table scrolls sideways at 1366 and 1920; phone columns `c-p2` | check.py (wide) on every Operate route (finish sweep). [browser check] Phase 8 (cov-a): every screen: `check.py --no-others` (nothing scrolls sideways inside a card at 1366 and 1920) 0 problems on the 88 routes in the full demo state. |
| XC-12 | partly | Met on these screens (the design rates it partly too): every state an icon and a word, bars with their figures in text | SPT `Renders_KindsStatesMemoryAndUptime`; seen. [seen] Phase 8 (cov-a): `contrast.py --no-others` 0 text nodes under the floor on the 88 routes in both themes, full demo state (each route's default state); a state is an icon and a word on every screen (each phase). Still partly, as the design rated it: no screen reader was run, and the states behind tabs, switches and dialogs were not measured for contrast. |

## `changes.md` section 6

| Item | State | Where | How checked |
|---|---|---|---|
| 6.1 | met | Nodes: one table, five columns, needing-you first; Need you; Host memory free labelled | NPT `List_KeepsState…`, `List_TheNodesThatNeedYouComeFirst_…`; seen. [seen] |
| 6.2 | met | Nodes: each reason a line with its control | NPT `Why_…`; seen. [seen] |
| 6.3 | met | Nodes: placed model links with state words | NPT `List_KeepsState…`; seen. [seen] |
| 6.4 | met | Nodes tools: outdated agents on arrival; Update N nodes and Auto-update ask and list the nodes | AUP `Callout_*`; seen; check.py opened both confirms. [seen] |
| 6.5 | met | Approve once; "Re-pair…" the one name | NPF `RowMenu_PendingNode_…`; ACT `C_RePair_HasOneName_…`; seen. [seen] |
| 6.6 | met | Outcome tone on Nodes, the node page, Add node and Services | NPF, SPT (FL-09); seen on Services. [seen] |
| 6.7 | met | Stamps are the reading's age on Nodes, the node page and Services | NPT, NPF, SPT (FL-16). [test only] |
| 6.8 | met | Add node: "Needs admin login: on/off" beside the button | NPF `AddNode_WithoutAdminLogin_SaysSoUpFront_…`; seen. [seen] |
| 6.9 | met | Row menu: Services, Add model on this node, Rotate with its reason | NPF `RowMenu_ApprovedNode_…`; ACT `C_RowMenu_…`; seen. [seen] |
| 6.10 | met | Node object bar with the switcher on every tab | NPF `Detail_HeaderCarries…`, `Detail_TheBar_Holds…`; seen. [seen] |
| 6.11 | met | Revoke… in the bar with its condition; Revoke card on Settings | NPF `Detail_TheBar_Holds…`; seen. [seen] |
| 6.12 | met | "Why … is Degraded" first; agent update its reason's body | NPF `Detail_WhyItIsDegraded_…`; seen. [seen] |
| 6.13 | met | Update now asks; Update by hand open when it cannot update itself (folded beside the button otherwise, finish); a failed update in words | AUP `C_UpdateNow_AsksFirst_…`, `C_AndClassic_UpdateByHand_…`, `C_AFailedUpdate_…`; seen (demo-edge, demo-rack). [seen] |
| 6.14 | met | Expiry and fingerprint beside Rotate and Re-pair; Settings one window | NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`; NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 6.15 | met | Hardware and agent once, on GPUs | NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 6.16 | met | GPU table: For a new model, Models here | NPF `Detail_TheGpuTable_…`; seen. [seen] |
| 6.17 | met | Unused model files: dialog, login, typed id, result per folder | NPF `Detail_UnusedModelFiles_*`; seen opened. [seen] |
| 6.18 | met | Operations and history in words | NPF `Detail_OperationsTab_…`, `Detail_RecentCommands_…`; seen. [seen] |
| 6.19 | met | Clear history is a filter of your own view | NPF `Detail_History_…`; seen. [seen] |
| 6.20 | met | A paused download links to the model's Settings | NPF `Detail_PausedDownloadOfAPlacedModel_…`. [test only] |
| 6.21 | met | Concurrent starts read-only with its source | NPF `Detail_Settings_NeverSendsConcurrentStarts`; seen. [seen] |
| 6.22 | met | Digest checked as typed | NPF `DigestError_…`, `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 6.23 | met | Save reports beside the form (card footer) | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 6.24 | met | Other addresses one line | NPF `Detail_Settings_SavesEveryFieldAsBefore_…`; seen. [seen] |
| 6.25 | met | Pending node: what it sent, Approve… and Reject… in the bar, tabs after approval | NPF `Detail_ThePendingNodesPage_…`; NPT `Detail_PendingNode_FromTheRegistryAlone`; seen (demo-new). [seen] |
| 6.26 | met | Add node a page with three steps side by side and a stepper | NPF `AddNode_CreatesTheToken_…`; seen. [seen] |
| 6.27 | met | An expired token offers Create a new token | NPF `AddNode_AnExpiredToken_…`. [test only] |
| 6.28 | met | Reject and Withdraw token ask first | NPF `AddNode_Reject_…`, `AddNode_WithdrawToken_…`; Withdraw seen. [seen] |
| 6.29 | met | A taken id links to the node | NPF `AddNode_IdCheck_…`; seen. [seen] |
| 6.30 | met | Services one home; the node tab shows Managed and links to the page | NST `NodeDetail_ServicesTab_…`; seen. [seen] |
| 6.31 | met | One action area per row; "Stop managing…" for everyone | SPT `Rows_HaveOneActionArea_…`; seen. [seen] |
| 6.32 | met | Five figures lead the Services page; the bar stays on the node's Overview | SPT `Figures_LeadThePage_…`; seen. [seen] |

## `missed.md` section 6

| Item | State | Where | How checked |
|---|---|---|---|
| 1 | met | GPU table: the product's columns plus two computed | NPF `Detail_TheGpuTable_…`; seen. [seen] |
| 2 | met | Neutral names in the product's text ("system services") | SPT `TheProductsOwnText_NamesNoThirdPartyProgramAsAnExample` (finish). [test only] |
| 3 | met | Digest checked as typed | NPF `DigestError_…`. [test only] |
| 4 | met | Stamp on Nodes and Services after a failed read | NPT `List_AFailedRead_…`; SPT `AFailedReading_…`. [test only] |
| 5 | met | Tone on Nodes, the node page and the services notice | NPF, SPT (FL-09); seen on Services. [seen] |
| 6 | met | "Re-pair" in the re-pair command, the token label and the CA text | ACT `C_RePair_HasOneName_…`; NWT; NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`. [test only] |
| 7 | met | Nodes list: the cause in words, the last reading kept | NPT `List_AFailedRead_…`. [test only] |
| 8 | met | Five reasons an agent cannot be updated: in the Update confirm; no helper by hand on the node | AUP `Callout_UpdateAll_…`, `C_AndClassic_UpdateByHand_…`; seen. [seen] |
| 9 | met | One node at a time, in the Auto-update confirm; the switch shows to an admin | AUP `Callout_TheAutoUpdateSwitch_…`; seen. [seen] |
| 10 | met | Panel shown when the builds differ or an update ran; a failed update in words | AUP `C_AFailedUpdate_…`; seen (demo-edge). [seen] |
| 11 | met | Approve off with "Not enrolled" | ACT `C_Inline_…`. [test only] |
| 12 | met | `HasAny` counts Re-pair: every enrolled row has the menu | ACT (`HasAny`); NPF `RowMenu_*`. [test only] |
| 13 | met | Rotate kept with its reason | ACT `C_RowMenu_KeepsRotateWithItsReason_…`; seen (bar). [seen] |
| 14 | met | 30-day certificate warning; "no live status" reason | NPT `Alerts_…`, `Why_…`, `List_ShowsEveryState…`. [test only] |
| 15 | met | Agent status read apart; Downloads says when it was not read | NPF `Detail_AgentStatusUnreadable_…`, `Detail_DoesNotWaitForTheAgentStatusRead_…`. [test only] |
| 16 | met | Clock limits in the help and the clock line | NWT `ClockAndReasonTexts`. [test only] |
| 17 | met | Models card footer | seen. [seen] |
| 18 | met | Headroom card footer note | NPF `Detail_DiscreteNode_…`; seen. [seen] |
| 19 | met | 200 lines, unknown actions as recorded; the filter shows when there are lines | NPT `Detail_History_ReadsTheLast200Lines_…` (finish); NPF `Detail_History_…`. [test only] |
| 20 | met | Unused model files: partial downloads and folders in use left out, login checked | NPF `Detail_UnusedModelFiles_*`. [test only] |
| 21 | met | Settings messages and rules, other addresses on one line | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`, `Detail_Settings_SavesEveryFieldAsBefore_…`. [test only] |
| 22 | met | An unsaved edit survives a node action | NPF (node package, `NodesPageFullTests.NodeDetailC`). [test only] |
| 23 | met | Node id rules; a taken id links to its node | NPF `AddNode_IdCheck_…`; seen. [seen] |
| 24 | met | Looks every 2 s, approved elsewhere; the token lives while the page is open | NPF `AddNode_ANodeApprovedElsewhere_…` (finish); seen (waiting). [seen] |
| 25 | met | macOS one form; prompt form when the line can be rebuilt; Windows notes | NWT (JoinCommand tests). [test only] |
| 26 | met | Withdraw's two outcomes | ACT `C_WithdrawToken_…`; NPF `AddNode_WithdrawToken_…`; seen. [seen] |
| 27 | met | Protect at once, Unprotect asks, autostart off asks only when protected, unit name typed, On/Off/Fixed | SPT `Protect_ActsAtOnce_…`, `Unprotect_…`, `ProtectedAutostartOff_…`, `StaticUnit_…`. [test only] |
| 28 | met | Why a node cannot manage services, per system | NWT, NST, SPT (cov 112); seen (demo-rack). [seen] |
| 29 | met | Disk-low steps per system and the system's guide, in the Disk for models card while the disk is low (finish) | NWT `DegradedDiskWarningsHaveRecoveryStepsForTheNodesOs` (three systems, where the steps sit); seen (Linux). [seen] |
