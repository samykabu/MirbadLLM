# Phase 6: the coverage list

Written by the finish package from the six package notes of waves 1 to 3 (`demo.md`, `actions.md`, `nodes.md`,
`node.md`, `services.md`, `answers.md`), then checked against the code: every row a note marked partly or not met, or
that no note listed, was read in the code, and the rows the finish package changed or tested are named in their cells.
The rows: 112 of `_src/cov/50-operate.tsv`, 17 of `_src/findings/50-operate.tsv`, the nine rows of
`_src/findings/00-cross.tsv` that name operate.html, node.html, add-node.html or services.html (XC-01, 03, 05, 06, 07, 09,
10, 11, 12), the 32 items of `changes.md` section 6 and the 29 items of `missed.md` section 6; then the owner's four
answers on phase 5.

None of the files has a header line, so a row's number is its line number, as in phases 4 and 5. The screen of a row
comes from its design column (column 6).

## Tally

States:

| Source | Rows | met | partly | not met |
|---|---|---|---|---|
| `_src/cov/50-operate.tsv` | 112 | 112 | 0 | 0 |
| `_src/findings/50-operate.tsv` | 17 | 17 | 0 | 0 |
| `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12) | 9 | 0 | 9 | 0 |
| `changes.md` section 6 | 32 | 32 | 0 | 0 |
| `missed.md` section 6 | 29 | 29 | 0 | 0 |
| All | 199 | 190 | 9 | 0 |

How the rows were checked (the strongest check a row has, in this order: seen, browser check, test only, code only):

| Source | Rows | seen | browser check | test only | code only |
|---|---|---|---|---|---|
| `_src/cov/50-operate.tsv` | 112 | 80 | 5 | 27 | 0 |
| `_src/findings/50-operate.tsv` | 17 | 14 | 0 | 3 | 0 |
| `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12) | 9 | 6 | 2 | 1 | 0 |
| `changes.md` section 6 | 32 | 27 | 0 | 5 | 0 |
| `missed.md` section 6 | 29 | 13 | 0 | 16 | 0 |
| All | 199 | 140 | 7 | 52 | 0 |

- No row is left without a check, and none rests on reading the code alone. Parts of rows rest on the code: the job
  chip of rows 14 and 57 (no demo state runs a job on these nodes), the "N merged changes" link of row 66 (a local build
  carries no release notes), partial downloads in row 105, and the option C body of the Rotate dialog (row 26; no
  rotation service in bUnit, opened in the browser).
- Rows that rest on tests only: `_src/cov/50-operate.tsv`: 6, 7, 8, 9, 10, 32, 33, 40, 41, 44, 46, 54, 61, 82, 87, 92, 93, 94, 99, 100, 101, 102, 103, 104, 105, 109, 111; `_src/findings/50-operate.tsv`: FL-16, D-11, D-18; `_src/findings/00-cross.tsv` (XC-01, 03, 05, 06, 07, 09, 10, 11, 12): XC-05; `changes.md` section 6: 6.7, 6.20, 6.22, 6.23, 6.27; `missed.md` section 6: missed 2, missed 3, missed 4, missed 6, missed 7, missed 11, missed 12, missed 14, missed 15, missed 16, missed 19, missed 20, missed 21, missed 22, missed 25, missed 27. Most are states the demo cannot produce: a failed read, an empty or
  unmonitored fleet, a Windows or macOS node, an agent that enrolls from the page, an expired token, a certificate
  close to expiry, a running agent update, a paused download.
- The nine cross findings are `partly` by the rule of phases 4 and 5: a cross finding met on this phase's screens
  only. Each is met on the Operate screens; the finding also names screens of other phases.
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
| 1 | Pages/Nodes.razor:12-25 | Page head: title and stamp "4 nodes · read 3 s ago"; the stamp is the age of the reading and stays when a read fails. The subtitle's content is the table header (what each column holds) | met | Nodes head: `nodes-count`, `nodes-updated` (age of the last good reading) | NPT `List_AFailedRead_KeepsTheLastReadingAndItsTime_…`, `List_FollowsTheSharedRefresh_…`; nodes: seen. [seen] |
| 2 | Ui/AgentUpdatesCallout.razor:17-22 | "Agents" bar on top of the node table: "Automatic agent updates: Off" with Turn on…; now asks first and says it applies for every admin | met | Node table card tools: `AgentUpdatesCallout` (`agent-updates-automatic`), asks first | AUP `Callout_TheAutoUpdateSwitch_AsksFirst_…`; NPF `AgentUpdates_TheAutomaticSwitchStaysVisible_…`; nodes: seen; check.py opened its confirm and closed it with Esc. [seen] |
| 3 | Ui/AgentUpdatesCallout.razor:25-38 | Agents bar shows the count and the outdated node on arrival (no collapsed section); each outdated node also carries the reason "Agent outdated" on its row with Update…; blockers are listed in the Update dialog | met | Tools `agent-updates-list` on arrival; each outdated row has its Update line | AUP `Callout_ListsTheOutdatedAgentsOnArrival_InBothLooks`; NPT `Why_…`; seen in `attention,operate` (demo-edge from here, demo-rack by hand; nodes, finish). [seen] |
| 4 | Ui/AgentUpdatesCallout.razor:40-42 | Button in the Agents bar; opens a confirm that lists the nodes; the result is the page message in the tone of the outcome ("1 agent update sent, 1 not sent") | met | `agent-updates-all`, confirm `agent-updates-confirm-all` lists the nodes; result in `nodes-status` (`OnOutcome`) | AUP `Callout_UpdateAll_…`, `Callout_UpdateOutcome_…`; check.py opened "Update 1 node…" and closed it with Esc; the result after sending rests on tests (needs `password`). [browser check] |
| 5 | Pages/Nodes.razor:20-24 | Primary button in the page head with "Needs admin login: on" beside it; opens the Add node page; off with the reason when login is off (review aid "Login off") | met | Head: `nodes-add` (link to `/add-node`), `nodes-add-login`; off with "Needs admin login: off" | NPF `Nodes_AddNode_IsALinkToItsPage_…`, `AddNode_WithoutAdminLogin_SaysSoUpFront_…`; nodes: seen both. [seen] |
| 6 | Pages/Nodes.razor:27-33 | Review aid "Result": one message under the page head in the tone of the outcome (done, partly, refused), with the next step as a button | met | `nodes-status` callout in the outcome's tone, with Add model on the node after Approve | NPF `RowMenu_PendingNode_…`, `RowMenu_Reject_…`, the switch test. [test only] |
| 7 | Pages/Nodes.razor:37-43 | Review aid "No monitoring": replaces the table; adds Read again and a link to Overview | met | `nodes-unavailable` replaces the table, Go to Overview (Read again left out: nodes decision 9) | NPT `List_ExplainsEmptyAndUnavailable`. [test only] |
| 8 | Pages/Nodes.razor:45 | Review aid "Loading": skeleton rows in the table card | met | Skeleton rows in the table card (`nodes-loading`) | NPF `RenderList` waits for `nodes-loading` to go (the skeleton itself is not asserted). [test only] |
| 9 | Pages/Nodes.razor:51-55 | Review aid "Not read": cause in plain words, the last reading stays with its age, Read again | met | `nodes-error`: cause in words, the last reading and its age, `nodes-read-again` | NPT `List_AFailedRead_…`, `List_AFirstReadThatFails_IsNotANodeLessFleet`. [test only] |
| 10 | Pages/Nodes.razor:61-70 | Review aid "Empty": same text and button, plus the login requirement | met | `nodes-empty` with Add node and the login requirement | NPT `List_ExplainsEmptyAndUnavailable`. [test only] |
| 11 | Pages/Nodes.razor:79-84 | KPI strip under the page head. "Memory free" is labelled "Host memory free" with "sum of the 3 reporting nodes"; a tile "Need you" is added; Models placed counts Failed apart from Stopped | met | `nodes-summary`: Nodes, Need you, Models placed (each state apart), Host memory free (sum of the N reporting nodes), GPUs | NPT `List_TheNodesThatNeedYouComeFirst_AndTheFiguresSayWhatTheyCount`; seen. [seen] |
| 12 | Pages/Nodes.razor:85-173 | One table, one row per node, same five columns for every node; nodes that need the operator come first | met | `nodes-table`, five columns, the nodes that need you first | NPT `List_KeepsStateHeadroomModelsAndAlerts_…` (5 th, 5 td), `List_TheNodesThatNeedYouComeFirst_…`; seen. [seen] |
| 13 | Pages/Nodes.razor:96-108 | First column: name (link to the node), system, agent version, runtimes as one line | met | Node column: `nodes-name-`, `nodes-system-`, `nodes-agent-version-`, `nodes-runtimes-` | NPT `List_KeepsState…`; NWT `List_MixedFleet_NamesEveryNodesSystem_InWords`; seen. [seen] |
| 14 | Pages/Nodes.razor:110-121 | Second column, first line: state as icon and word; Draining and "Benchmark running" (link to the job) beside it (review aid "Other states") | met | `nodes-state-`, `nodes-draining-`, `nodes-job-` (link to the job) | NPF `DegradedAndDraining_…`, `RowMenu_DrainThenUndrain_…`; seen. The job chip: read in the code (no demo state runs a job on a node with these screens; `OnlyTheDgx_LooksClean` asserts it is absent). [seen] |
| 15 | Pages/Nodes.razor:123-127 | Second column: each reason on its own line with its action (Update…, Services, Re-pair…); "last seen" beside the state when the node does not serve | met | `nodes-reasons-{id}`: one line per reason with its control (`nodes-act-*`), `nodes-seen-` | NPT `Why_ListsEveryReason…` (finish: the master's code word is not shown), `List_ShowsEveryStateWithReasons_…`; seen (demo-edge, demo-old, demo-new). [seen] |
| 16 | Pages/Nodes.razor:129-133 | Memory column: one bar per GPU or one for unified memory with the GiB a new model can get, total, free and reserve under it; "No GPU reading yet" in words when missing | met | Memory column: a bar per GPU or one for unified / host RAM, GiB a new model can get (one segment: nodes decision 5) | NPT `List_KeepsState…`, `List_DiscreteNode_…`, `List_RendersDashes_…`, `List_WorksWithTheRegistryAlone`; NPF `ACpuOnlyNode_…`; seen. [seen] |
| 17 | Pages/Nodes.razor:134-137 | Models column: each model is a link to its Overview with its state as a word; count line under it | met | Models column: `nodes-model-{id}-{model}` links with `nodes-model-state-`, `nodes-models-count-` | NPT `List_KeepsState…`; seen (Starting with clock, Failed, Stopped, Ready). [seen] |
| 18 | Pages/Nodes.razor:401-451 | Merged with the reasons in the second column, one line each with its action; failed models are counted beside the state and shown in the Models column | met | Alerts are lines with their control; failed models beside the state | NPT `Why_…`, `Alerts_…`; seen. [seen] |
| 19 | Pages/Nodes.razor:155 | Open button at the end of the row; the node name is the same link | met | `nodes-open-{id}` at the row's end; the name is the same link | NPT `List_KeepsState…`; seen. [seen] |
| 20 | Pages/Nodes.razor:158-164 | One Approve… button on the pending row; the menu holds Reject… only; off with "Not enrolled" when the node has sent no key | met | `nodes-approve-open-{id}` once per pending row; off with "Not enrolled" (`ApproveRefusal`) | NPF `RowMenu_PendingNode_OffersApproveAndReject_…`; ACT `C_Inline_TheBarAndTheCertificateCard_…`; seen (demo-new). [seen] |
| 21 | Pages/Nodes.razor:174 | Table footer: range and rows per page | met | `nodes-pager` in the table footer | NPT `List_IsPaged`; seen. [seen] |
| 22 | Ui/NodeRowMenu.razor:52-85 | Row menu at the end of each row; "Re-pair…" is the one name; adds Services and Add model on this node; Rotate shows its reason when the node is not reachable | met | Row menu `nodes-more-{id}`: Drain…/Undrain…, Rotate certificate… (with its reason when off), Re-pair…, Services, Add model on this node, Reject… / Revoke… | NPF `RowMenu_ApprovedNode_…`, `RowMenu_*`; ACT `C_RowMenu_KeepsRotateWithItsReason_…`; seen. [seen] |
| 23 | Ui/NodeActionDialogs.razor:26-38 | Same dialog from the list, the Add node page and the pending node page (part node-pending-dialogs) | met | `node-approve` from the list, Add node and the pending node's bar | ACT `C_Approve_DrawsOptionC_…`; NPF `Approve_IsRefusedInPlace_…`, `Detail_ThePendingNodesPage_…`; seen opened on `/nodes` and `/nodes/demo-new`, closed with Esc. [seen] |
| 24 | Ui/NodeActionDialogs.razor:39-45 | Same dialog everywhere, also from the Add node page where it acted at once | met | `node-reject` from the row menu, the pending bar and Add node | NPF `RowMenu_Reject_…`, `AddNode_Reject_AsksFirst_ThenRemovesThePendingNode`; check.py opened it on demo-new; from Add node: test only. [browser check] |
| 25 | Ui/NodeActionDialogs.razor:46-56 | Part node-dialogs; names the models that keep serving | met | `node-drain` / `node-undrain`, naming the models that keep serving | ACT `C_Drain_…`; NPF `RowMenu_DrainThenUndrain_…`, `Detail_AnActionsResult_TakesItsTone_…`; seen opened and closed (demo-dgx, demo-edge). [seen] |
| 26 | Ui/NodeActionDialogs.razor:57-68 | Part node-dialogs; shows the expiry and the renewal date | met | `node-rotate`: expiry, renewal date, fingerprint; from the bar, the menu and the certificate card | ACT `C_RowMenu_…` (its reason); NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`; the C body read in the code (no rotation service in bUnit); seen opened on demo-edge. [seen] |
| 27 | Ui/NodeActionDialogs.razor:69-115 | Part node-dialogs; one name "Re-pair" in title, buttons and messages | met | `node-rekey`, one name "Re-pair" | ACT `C_RePair_HasOneName_…`; NPF `RowMenu_Rekey_…` (3); seen off with "Needs admin login". [seen] |
| 28 | Ui/NodeActionDialogs.razor:116 | Part node-dialogs; the condition (its models are unplaced) is also stated beside the Revoke button on the node page | met | `node-revoke`; its condition beside the bar's button (`node-revoke-condition-{id}`) | ACT `C_Revoke_…`, `C_Inline_RevokeCarriesItsCondition_…`; NPF `Detail_TheBar_Holds…`; seen off with "Needs admin login". [seen] |
| 29 | Ui/AddNodeDialog.razor:24-65 | Card 1 of the Add node page; review aid "Id taken" and "Login off" show the refusals; the button says why it is off | met | Add node card 1 `add-node-details`: login, `add-node-id` live check, name, lifetime, `add-node-confirm` with its reason | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_*`, `AddNode_WithoutAdminLogin_…`; seen (login off, and on with `password`). [seen] |
| 30 | Ui/JoinCommandView.razor:12-139 | Card 2: system switch, token switch, command with Copy, token with Copy, facts under it; the expiry is in the card header while waiting | met | Card 2 `add-node-join`: `JoinCommandView` (system and token choices, command and token with Copy, facts; finish: the agent bundles in one line, their SHA-256 open on demand), expiry in the header | NPF `AddNode_CreatesTheToken_…`, `AddNode_WithAgentBundles_…` (finish: the line and the list), `AddNode_WithoutAgentBundles_…`; NWT `AddNode_WithTheWindowsBundle_…`; seen with `password` (nodes, finish; token blurred). [seen] |
| 31 | Ui/AddNodeDialog.razor:97-108 | Card 3 while waiting: the waiting message with when it last looked, Check now; Withdraw token… asks first | met | Card 3 `add-node-waiting`, `add-node-check`, `add-node-withdraw` asks first; leaving does not cancel | NPF `AddNode_WithdrawToken_AsksFirst_…`; seen with `password` (Withdraw confirmed by nodes and finish). [seen] |
| 32 | Ui/AddNodeDialog.razor:88-94 | Review aid "Expired": message in card 2 with "Create a new token", which keeps the details | met | `add-node-expired` with `add-node-new-token` keeping the details | NPF `AddNode_AnExpiredToken_OffersANewOne_WithTheSameDetails`. [test only] |
| 33 | Ui/AddNodeDialog.razor:71-83 | Card 3 when enrolled: the facts with the fingerprint, Approve… (primary) and Reject…, both through the shared dialogs | met | `add-node-enrolled`, `PendingNodeFacts`, Approve… / Reject… through `NodeActionDialogs` | NPF `AddNode_CreatesTheToken_…`, `AddNode_Reject_…` (no agent can enroll from the page in the demo). [test only] |
| 34 | Ui/AddNodeDialog.razor:16-21 | Stepper on top of the three cards; each step says what it decided | met | `add-node-steps`, each step says what it decided | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_WaitsForTheRegistryRead_…`, `AddNode_AnExpiredToken_…`; seen. [seen] |
| 35 | Pages/Services.razor:4-15 | Page head; the subtitle's content is the line beside the Managed / Discovered switch | met | Services head; the subtitle is the line beside the switch | SPT `Renders_ManagedByDefault_…`; seen. [seen] |
| 36 | Ui/NodeServices.razor:15-27 | Page head: node choice, Open node-b, stamp with the age of the reading | met | Head: node `select` `services-node-selector`, `services-node-link`, `services-stamp` | NST `Services_TwoNodes_…`, `Services_WithoutANodeInTheLink_…`; SPT `Page_CarriesAnUpdatedStamp_…`; seen. [seen] |
| 37 | Ui/NodeServices.razor:28-42 | Review aid "Not read": cause, age of the reading, Read again. Outcomes of actions are reported beside the page edge and in the row's state | met | `services-error` (Read again, the reading kept), `services-notice` in the outcome's tone | SPT `AFailedReading_KeepsTheLastOne_…`, `Protect_ActsAtOnce_AndSaysSo`, `BulkWithOneRefusal_…`; a Start seen (green). [seen] |
| 38 | Ui/NodeServices.razor:44-47 | KPI strip: RAM and GPU memory the managed services hold, with free and reserve; the bar itself is on the node's Overview | met | `services-figures`: five figures (RAM and GPU memory with free and reserve); the bar stays on the node's Overview | SPT `Figures_LeadThePage_…`; NST `Services_HeadroomFollowsTheSelectedNode`; seen. [seen] |
| 39 | Ui/NodeServices.razor:49-79 | Review aid "Unsupported": replaces the lists; reason, the agent update as the next step, buttons to the nodes that can | met | `services-unsupported` with the reason, links to the node and the nodes that can | NST `Services_NodeWithoutHostServiceSupport_…`; NWT `…WithoutServicesScm_…`; seen (demo-rack; demo-dgx in the calm fleet). [seen] |
| 40 | Ui/NodeServices.razor:83-94 | Review aid "Not listed": message with the agent's detail and Read again | met | `scm-unavailable` with the agent's detail and Read again | NWT `Services_WindowsNodeWhoseScmIsDown_…` (no Windows node in the demo). [test only] |
| 41 | Ui/NodeServices.razor:95-131 | Review aid "No agent": card with both install lines and Copy; second card says containers still work | met | `host-agent-missing(-mac)` with the install lines and Read again; containers still listed (no Copy button: services decision 13, as today) | SPT `MissingAgent_ShowsInstallInstructions…`; NWT `Services_MacNodeWhoseHostdIsDown_…`. [test only] |
| 42 | Ui/NodeServices.razor:133-136 | One switch under the KPI strip with the counts | met | One switch `services-tabs` with the counts | SPT `Switch_ReadsAsLabelAndCount_…`; seen. [seen] |
| 43 | Ui/NodeServices.razor:140-150 | Tools bar of the table: "3 running · 6.7 GiB RAM and 9.4 GiB GPU memory in use" | met | Managed tools bar: "N running · X RAM and Y GPU memory in use" | seen; read in the code. [seen] |
| 44 | Ui/NodeServices.razor:152-183 | Review aid "Loading" and "Empty"; the empty state offers the first service to add | met | `services-loading` (skeleton in the Managed card), `services-empty` per system with its next step | SPT `Loading_ShowsTheManagedCardReading_ThenTheTable` (finish), `Empty_ExplainsWhereServicesComeFrom`, `Empty_OffersDiscoveredAsTheNextStep`. [test only] |
| 45 | Ui/NodeServices.razor:186-200 | Tools bar: Find field and "4 of 4" | met | `managed-filter`, `managed-filter-count` | SPT `ManagedFilter_ShowsALiveMatchCount_…`; seen. [seen] |
| 46 | Ui/NodeServices.razor:202-240 | Right side of the tools bar: count of ticked rows, Restart 2…, Stop 2…, Start with its reason when off, Untick all; the protected note is the table footer | met | Tools right side: `bulk-count`, Restart N…, Stop N…, Start N… with reasons, Untick all, protected note | SPT `Bulk_…`, `BulkStop_…`, `BulkRestart_…`, `BulkStart_OnlyTakesStoppedServices`. [test only] |
| 47 | Ui/NodeServices.razor:244-345 | Same columns; RAM and GPU are two columns; "Start at boot" is the label of the autostart switch; a failed service is the first row | met | `services-table`: RAM and GPU two columns, Start at boot, a failed row red | SPT `Renders_KindsStatesMemoryAndUptime`, `Switch_…`, `Rows_HaveOneActionArea_…`; seen. [seen] |
| 48 | Ui/NodeServices.razor:296-312 | Row menu at the end of the row, beside Start / Restart / Stop: one action area; "Stop managing…" is the visible and the spoken label | met | Row menu `more-{name}`: Protect, Unprotect…, Stop managing… | SPT `Rows_HaveOneActionArea_…`, `Unprotect_AsksForNameAndSession_…`, `LoginOff_ProtectSaysWhyItIsOff_…`; seen by keyboard. [seen] |
| 49 | Ui/NodeServices.razor:347-366 | Buttons at the end of the row; each asks first with the memory it frees or takes | met | Start… / Restart… / Stop… buttons, each asks with the memory it frees or takes | SPT `StopDialog_StatesTheMemoryEffect`, `StartDialog_OfAFailedService_…`, `OpeningAndCancellingEveryDialog_ChangesNothing`; Start of Ollama seen. [seen] |
| 50 | Ui/NodeServices.razor:388-428 | Tools bar "9 found · 4 managed · 3 system"; intro beside the switch; review aid "Login off" says which actions need login | met | Discovered: summary, the line beside the switch, the login-off callout | SPT `LoginDisabled_…`; NWT `Services_WindowsNodeWithScm_…`, `Services_MacNodeWithHostd_…`; seen. [seen] |
| 51 | Ui/NodeServices.razor:430-498 | Tools bar: Find, List again with the age of the list; the Kind filter is described in the footer because node-b is Windows | met | Find, Kind filter with counts, List again with the list's age, loading, problem lines | SPT `TabsAndKindFilter_ShowCounts`, `DiscoveredFilter_…`, `Discovered_IsPaged_…`; the containers problem line seen. [seen] |
| 52 | Ui/NodeServices.razor:500-560 | Same columns; services not yet managed come first; a system service says "System: cannot be managed" in the action column | met | Discovered table, not managed first, Add to managed… / Managed / System: cannot be managed | SPT `Discovered_PutsWhatCanBeAddedFirst_…`, `DeniedRows_…`; seen. [seen] |
| 53 | Ui/NodeServices.razor:566-618 | Part svc-dialogs: effect with RAM and GPU figures and what then fits; protected services ask for the unit name | met | `service-dialog`: effect with figures, autostart note, protected unit name typed | SPT `StopDialog_…`, `ProtectedStop_…`, `ProtectedAutostartOff_…`; a protected Stop seen. [seen] |
| 54 | Ui/NodeServices.razor:619-650 | Part svc-dialogs: total freed, per service figure, the left-out rule | met | `bulk-dialog`: title naming the node, list, skipped, autostart note | SPT `BulkStop_OneDialog_…`. [test only] |
| 55 | Ui/NodeServices.razor:652-765 | Three dialogs with the same texts; Remove reads "Stop managing" | met | `whitelist-dialog` (Add: effect, Windows line, name, Protected), Unprotect…, Stop managing… | SPT `AddDialog_…`, `AddDialog_AnonymousSession_…`; NWT `Services_WindowsNodeWithScm_…`; check.py opened them and closed them with Esc (login off: they say so). [browser check] |
| 56 | Pages/NodeDetail.razor:15-30 | Object bar: the name is the node switcher (all nodes, grouped by need); the trail on the right of the sub-menu leads back to Nodes | met | Object bar: the id is the switcher (`node-switch`), `node-display-name`; the trail and "All nodes" lead back | NPF `Detail_HeaderCarries…`; seen. [seen] |
| 57 | Pages/NodeDetail.razor:31-41 | Object bar, beside the name: state as icon and word; Draining and a running job show beside it | met | `node-state-badge`, `node-draining`, `node-job` | NPF `Detail_HeaderCarries…`, `OnlyTheDgx_LooksClean`; seen (Degraded, Offline, Online, Pending). The job chip: read in the code. [seen] |
| 58 | Pages/NodeDetail.razor:42-46 | Hardware and agent card on the GPUs tab (System, Runtimes); the system is also in the node switcher | met | GPUs tab, Hardware and agent (`node-os`, `node-runtimes`); the switcher's lines | NPT `Detail_SettingsIsOneWindow_AndTheHardwareFactsAreOnGpus`; NWT; seen. [seen] |
| 59 | Pages/NodeDetail.razor:47-49 | Object bar: every reason in short form beside the state, at every tab | met | `node-state-reason`: every reason in short form, on every tab | NPF `Detail_TheBar_Holds…`, `ShortReason_…`; seen. [seen] |
| 60 | Pages/NodeDetail.razor:51-52 | Object bar: "read 3 s ago" is the age of the data; in "Not read" it shows the time of the last good reading | met | Bar stamp (age of the reading) and `node-last-seen` for a node that is not Online, on the state's line (finish) | NPF `Detail_AFailedReading_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 61 | Pages/NodeDetail.razor:65-71 | Outcome of an action is reported at the page edge and in the bar's state; review aid "Not read" shows the error with the cause and Read again | met | `node-status` under the bar in the outcome's tone; `node-error` with `node-read-again` | NPF `Detail_AnActionsResult_TakesItsTone_…`, `Detail_AFailedReading_…` (the demo cannot fail a read). [test only] |
| 62 | Pages/NodeDetail.razor:73-104 | Review aid "No monitoring", "Loading", "Not found"; each replaces the page and offers the next step | met | `node-unavailable`, `node-loading`, `node-not-found`, each with its next step | NPT `Detail_WithoutNodeMonitoring_SaysSo_AndOffersOverview` (finish), `Detail_UnknownOrRevokedNode_ShowsNotFound`; check.py ran `nodes/nope` (node package, calm). [browser check] |
| 63 | Pages/NodeDetail.razor:59 | Object bar buttons Drain…, Rotate certificate…, Re-pair…, Revoke…; a pending node shows Approve… and Reject… (review aid "Pending") | met | Bar: `NodeRowMenu` Inline (Drain…, Rotate certificate…, Re-pair…, Revoke…); a pending node: Approve… and Reject… | NPF `Detail_ThePendingNodesPage_…`, `Detail_TheBar_Holds…`; seen. [seen] |
| 64 | Pages/NodeDetail.razor:118-121 | Second line of the object bar; Services carries "1 failed", Operations "1 running"; the tab is kept in the address | met | `node-tabs`: GPUs count, Services "N failed" (finish: `node-tabs-tab-services-badge`), Operations open count, Settings "CA rotation"; the tab in the address | NPF `OnlyTheDgx_LooksClean`, `Detail_SettingsTab_…`, `Detail_AnOldSettingsSectionLink_…`; NST `NodeDetail_TheServicesTab_CountsTheNodesFailedServices_FromEveryTab` (finish); seen ("1 failed" on demo-edge, finish). [seen] |
| 65 | Ui/AgentUpdatePanel.razor:20-110 | Body of the reason "Agent outdated" in the first card; review aid Now, Updating, Updated, Rolled back, By hand; Update agent… asks first | met | `AgentUpdatePanel` as the body of the agent reason in the first card | NPF `Detail_WhyItIsDegraded_IsTheFirstCard_AndTheAgentUpdateIsTheBodyOfItsReason`; AUP `C_UpdateNow_AsksFirst_…` (finish: Update by hand beside the button), `C_AFailedUpdate_IsSaidInWords_…`; seen (demo-edge, demo-rack). Updating and ended states: tests only. [seen] |
| 66 | Ui/AgentUpdatePanel.razor:114-125 | Link "14 merged changes" beside the reason opens Releases; not behind a fold | met | A link "N merged changes" to Releases, or "This build carries no release notes" (actions decision 11) | seen (no notes in a local build); the link: read in the code. [seen] |
| 67 | Ui/AgentUpdatePanel.razor:128-146 | Review aid "By hand": the lines are open with Copy when the node cannot update itself, and the button says why it is off | met | `agent-update-manual`: open with Copy and the button's reason when the agent cannot update itself; folded beside Update agent… otherwise (finish) | AUP `C_AndClassic_UpdateByHand_IsOpen_…`, `C_UpdateNow_AsksFirst_…`; seen open on demo-rack, folded on demo-edge. [seen] |
| 68 | Ui/MemoryHeadroom.razor:1-135 | Headroom card: one bar per GPU and one for host RAM, the GiB a new model can get at the right, the parts under each bar, legend | met | Headroom card: a bar per GPU and host RAM, GiB a new model can get, legend, measured / budget note | NPF `Detail_DiscreteNode_DrawsOneHeadroomBarPerGpu_OnOverview`, `Detail_HeaderCarries…`; seen. [seen] |
| 69 | Pages/NodeDetail.razor:1039-1130 | Models card: model links to its Overview; a failed model shows its cause; Add model on this node in the header | met | Models on this node, with Add model on this node | NPF `Detail_AnOldModelsLink_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 70 | Pages/NodeDetail.razor:730-865 | First card of the tab at every width; each reason with its explanation and action; review aid "Other" shows the remaining kinds | met | "Why {id} is Degraded" first at every width; each reason with its explanation and action; the disk steps in the Disk for models card while the disk is low (finish) | NWT `DegradedDiskWarningsHaveRecoveryStepsForTheNodesOs` (finish: where the steps sit); NPF `Detail_FencingState_…`, `Detail_HeaderCarries…`; seen. [seen] |
| 71 | Pages/NodeDetail.razor:1613-1700 | "Hardware and agent" card on the GPUs tab, shown once; the cache (disk for models) is its own card on Overview | met | Hardware and agent on GPUs; Disk for models on Overview | NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 72 | Pages/NodeDetail.razor:932-953 | Review aid Discrete, Unified, No reading; the notes are the card footer | met | `node-gpus-empty`, `node-gpus-vulkan`, `node-gpus-unified` (card footer) | NPF `ACpuOnlyNode_…`, `AVulkanNode_…`, `Detail_GpusTab_OnAMac…`; unified seen on demo-rack (demo). [seen] |
| 73 | Pages/NodeDetail.razor:955-998 | Same columns plus "For a new model" (free minus reserve) and the models placed on that GPU | met | GPU table plus For a new model and Models here | NPF `Detail_TheGpuTable_SaysWhatANewModelCanGet_…`, `Detail_GpusTab_ShowsEveryGpu…`; seen. [seen] |
| 74 | Pages/NodeDetail.razor:1143 | Review aid "Pending": the bar says the tabs open once the node is approved | met | A pending node has no tabs; the bar says when they open (`node-pending-tabs`) | NPT `Detail_PendingNode_FromTheRegistryAlone`; seen (demo-new). [seen] |
| 75 | Pages/NodeDetail.razor:1147 | The Managed table for this node (same part as the Services page); Discovered is on the Services page, linked above the table | met | `NodeServices` Managed table for the node and the link to Services; the tab is a growing column (finish) | NST `NodeDetail_ServicesTab_ManagesThatNodesServices_ManagedOnly_…`; seen (finish: the card reaches the window's bottom). [seen] |
| 76 | Pages/NodeDetail.razor:1154-1260 | Running now card: operation in words with its target, who started it, state with progress, running time; the id is the sub-line | met | Running now in words (no "started by": node decision 2) | NPF `Detail_OperationsTab_ListsOpenOperations_…`, `Detail_PagesOpenOperations`; seen. [seen] |
| 77 | Pages/NodeDetail.razor:544-598 | Downloads card; the paused download and the running one link to the model's Settings, where the download row is | met | Downloads on this node; a paused one links to the model's Settings | NPF `Detail_PausedDownloadOfAPlacedModel_…`; seen empty. [seen] |
| 78 | Ui/NodeStorageCleanup.razor:6-73 | "Disk for models" card on Overview opens the dialog: scan result, typed confirm, a destructive button, then a result with what was freed; also linked from the disk-low reason | met | Unused model files dialog from Disk for models and the disk-low reason | NPF `Detail_UnusedModelFiles_AsksForTheTypedId_…`, `…_WithoutAdminLogin_…`; seen opened (scan) on demo-edge; no delete in the demo. [seen] |
| 79 | Pages/NodeDetail.razor:1192-1330 | History card: full date and time, action in words, target as a link, actor, result as icon and word, detail and code under the target | met | History card: exact time, action in words, actor, detail, error code | NPF `Detail_RecentCommands_…`, `Detail_History_…`; seen. [seen] |
| 80 | Pages/NodeDetail.razor:1195-1207 | A filter of this view (All or Failed or refused; From a date) that says how many lines it hides and shows them again; nothing is hidden for other admins | met | A filter of the viewer's own (All / Failed or refused; From), lines hidden and Show all | NPF `Detail_History_IsFilteredInTheViewersOwnView_…`; seen. [seen] |
| 81 | Pages/NodeDetail.razor:1569-1575 | General, Agent certificate, CA rotation and Revoke are four cards of one window; Hardware and agent is on the GPUs tab | met | Settings one window: General, Agent certificate, CA rotation, Revoke | NPT `Detail_SettingsIsOneWindow_…`, `Detail_AnOldSettingsSectionLink_…`; seen. [seen] |
| 82 | Pages/NodeDetail.razor:1717-1721 | Review aid "No record" and "No service" replace the form | met | `node-settings-unavailable` (no record), `node-settings-readonly` (no admin service) | NPT `Detail_Settings_WithoutARecord_OrWithoutTheAdminService_SaysWhyThereIsNoForm` (finish). [test only] |
| 83 | Pages/NodeDetail.razor:1735-1760 | First row of the form, same hints; Other addresses is one line, separated by spaces | met | Form row 1: display name, labels, agent address, other addresses on one line | NPF `Detail_Settings_SavesEveryFieldAsBefore_…` (written on the old page first); seen. [seen] |
| 84 | Pages/NodeDetail.razor:1763-1779 | Reserve fields with the unit; the GPU reserve hint says what other programs hold now | met | Reserves with the unit; the GPU reserve hint | same parity test; seen. [seen] |
| 85 | Pages/NodeDetail.razor:1780-1785 | Read-only field "Set on the node" with where it is set (Agent:MaxConcurrentStarts in agent.json) and the default | met | Concurrent starts read-only, "Set on the node" | NPF `Detail_Settings_NeverSendsConcurrentStarts`; seen. [seen] |
| 86 | Pages/NodeDetail.razor:1788-1810 | Last rows of the form; a digest is checked as typed (review aid "Invalid") | met | Images and digests, a digest checked as typed | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`, `DigestError_…`; the fields seen. [seen] |
| 87 | Pages/NodeDetail.razor:1813-1824 | Card footer: what changed and what it affects, Save N changes and Discard (review aid "Changed"); the saved message appears in the same place ("Saved") | met | Card footer: what changed, Save N changes, Discard, the result beside the form | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 88 | Pages/NodeDetail.razor:1599-1609 | Revoke card on the Settings tab, and Revoke… in the object bar with its condition | met | Revoke card on Settings and Revoke… in the bar | NPF `Detail_TheBar_Holds…`; seen. [seen] |
| 89 | Pages/NodeDetail.razor:1399-1442 | Agent certificate card with Rotate certificate… and Re-pair… in its header; expiry and fingerprint are also in the object bar | met | Agent certificate card with Rotate certificate… and Re-pair…; expiry and fingerprint in the bar | NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`; seen. [seen] |
| 90 | Pages/NodeDetail.razor:1446-1478 | CA rotation card with a link to Backups | met | CA rotation card with Backups | same test; seen ("None running"). [seen] |
| 91 | Pages/NodeDetail.razor:1613-1700 | Shown once, on the GPUs tab | met | Hardware and agent once, on GPUs | NPT `Detail_SettingsIsOneWindow_…`; seen. [seen] |
| 92 | Pages/Nodes.razor:527 | Review aid "Other states", last row | met | The "no live status" line in the state column | NPT `List_ShowsEveryState…`, `Why_…`. [test only] |
| 93 | Ui/NodeActions.cs | Approve… is off with "Not enrolled" beside it (review aid "Other states") | met | Approve… off with "Not enrolled" (row and pending bar) | ACT `C_Inline_TheBarAndTheCertificateCard_…`; NPT `Detail_PendingNode_FromTheRegistryAlone`. [test only] |
| 94 | Pages/Nodes.razor:390 | "Certificate expires in 12 days" as a reason line with a link to the certificate | met | "Certificate expires in N days" line with Certificate (Nodes) and "Certificate in Settings" (node) | NPT `Alerts_…`, `Why_…` (the demo cannot age a certificate). [test only] |
| 95 | Pages/Nodes.razor:473-500 | Sub-line of the Memory column | met | Memory column sub-lines | NPT `List_KeepsState…`, `List_DiscreteNode_…`, `List_RendersDashes_…`; NPF `ACpuOnlyNode_…`; seen ("No memory reading yet"). [seen] |
| 96 | Api/NodeAgentUpdates.cs:40-63 | Listed in the Update dialog; on the node, "By hand" shows the no-helper case with the lines to run | met | Update dialog lists each node with Yes or its reason; the node's blocker by hand | AUP `Callout_UpdateAll_…`, `C_AndClassic_UpdateByHand_…`; seen (the confirm opened by check.py, demo-rack's blocker). [seen] |
| 97 | Api/AgentFleetUpdates.cs:96 | Stated in the confirm | met | Said in the Auto-update confirm | AUP `Callout_TheAutoUpdateSwitch_…`; NPF `AgentUpdates_TheAutomaticSwitchStaysVisible_…`; check.py opened the confirm. [browser check] |
| 98 | Pages/NodeDetail.razor:502-542 | Each reason's explanation in the first card; review aid "Other" | met | Each reason's explanation in the first card; clock limits | NWT (`node-reason-help-*`), `ClockAndReasonTexts`; the disk help seen. [seen] |
| 99 | Pages/NodeDetail.razor:223 | "Not read" message says Downloads and Clock then read "not read" | met | `node-agent-details-error` in words; downloads and clock say "not read" | NPF `Detail_AgentStatusUnreadable_SaysSo_…`, `Detail_DoesNotWaitForTheAgentStatusRead_…`. [test only] |
| 100 | Pages/NodeDetail.razor:251-258 | Tabs keep their place in the address (#t-overview …); old addresses keep working in the product | met | `?tab=models/commands/certificates` open Overview, Operations, Settings | NPF `Detail_OldTabLinks_…`, `Detail_AnOldCertificatesLink_…`. [test only] |
| 101 | Pages/NodeDetail.razor:154 | History card with its count and pager | met | History reads 200 lines; an action without words shows as recorded | NPT `Detail_History_ReadsTheLast200Lines_AndShowsAnActionWithoutALabelAsRecorded` (finish). [test only] |
| 102 | Pages/NodeDetail.razor:1360-1380 | "By" column of History | met | "By" column: Admin (session …), System, API ip, Configuration | NPF `Detail_RecentCommands_…`, `Detail_History_…` ("API 192.0.2.7"). [test only] |
| 103 | Pages/NodeDetail.razor:1865-1942 | Errors show under the field (review aid "Invalid"); Save appears only when something changed | met | Errors under their field; Save only when something changed | NPF `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`. [test only] |
| 104 | Pages/NodeDetail.razor:1482-1517 | CA rotation card quotes them; "re-pair it" in place of "re-pair it (rekey)" | met | CA rotation card's stage and progress texts, "re-pair it" | NPF `Detail_SettingsTab_ShowsTheAgentCertificate_…`. [test only] |
| 105 | Ui/NodeStorageCleanup.razor:48 | Stated above the list | met | Said above the list in the Unused model files dialog | NPF `Detail_UnusedModelFiles_…` (a folder a model uses is left out); partial downloads: read in the code. [test only] |
| 106 | Ui/AddNodeDialog.razor:249-273 | Hint and the "Id taken" error with a link to the node | met | Id hint and the "Id taken" error with Open {id} | NPF `AddNode_IdCheck_RefusesEnrolledRevokedAndReservedIds_AndATakenIdLinksToItsNode`; seen (taken id, keyboard). [seen] |
| 107 | Ui/AddNodeDialog.razor:164 | "Checked 2 s ago; this page looks every 2 s"; review aid "Approved" shows the result | met | "This page looks every 2 s" with the check's age; approved elsewhere ends the page as approved | NPF `AddNode_ANodeApprovedElsewhere_EndsThePageAsApproved_WithItsNextSteps` (finish); the waiting text seen. [seen] |
| 108 | Ui/AddNodeDialog.razor:395-397 | Outcome message of the confirm | met | Outcome of the Withdraw confirm in `add-node-status` | NPF `AddNode_WithdrawToken_…`; ACT `C_WithdrawToken_…`; seen ("…was withdrawn; it no longer works."). [seen] |
| 109 | Ui/JoinCommandView.razor:83-88 | Text above the Windows command, both token modes | met | Text above the Windows command, both token modes | NWT (unchanged part). [test only] |
| 110 | Ui/NodeServices.razor:1738-1740 | "Start at boot" column: switch with On / Off, or "Fixed · set by policy" | met | Start at boot: switch On / Off, or "Fixed · detail" in words | SPT `StaticUnit_AutostartCannotBeToggled`, `AutostartSwitch_CallsTheManager`; seen. [seen] |
| 111 | Ui/NodeServices.razor:1513 | Row menu: Protect reports its outcome; Unprotect… asks with the name typed | met | Protect acts at once and says so; Unprotect… and a protected autostart off ask with the unit name | SPT `Protect_ActsAtOnce_AndSaysSo`, `Unprotect_…`, `ProtectedAutostartOff_…`. [test only] |
| 112 | Ui/NodeServices.razor:904-916 | Review aid "Unsupported" | met | `services-unsupported-why` per system | NWT `…WithoutServicesScm_…`, `Services_MacNodeWithoutHostd_…`; NST `Services_NodeWithoutHostServiceSupport_…`; seen (demo-rack). [seen] |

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
| XC-01 | partly | Met on these screens: Operate › Nodes, Add node, Services in the second bar | `NavMapTests`; `ShellMarkupTests.Services_IsRebuilt_…`; seen. [seen] |
| XC-03 | partly | Met on these screens: every node, agent, token, service and cleanup action asks first; nothing acts on load | ACT, NPF, SPT `OpeningAndCancellingEveryDialog_ChangesNothing`; check.py opened every dialog of the Operate routes and closed it with Esc (finish sweep), node flags and service states unchanged (packages). [seen] |
| XC-05 | partly | Met on these screens: causes in words, exceptions in the log; finish removed the master's code word from the Nodes list ("placed_gpu_missing:") | NPT `List_AFailedRead_…`, `Why_…`; NPF `Detail_AFailedReading_…`, `Detail_AgentStatusUnreadable_…`; SPT `AFaultOfTheMaster_IsSaidInPlainWords_…`. Errors the master's services recorded are shown as recorded (node decision 11). [test only] |
| XC-06 | partly | Met on these screens: every off control says why beside it | check.py (dead) on every Operate route (finish sweep); SPT `BulkStart_…`, `LoginOff_…`; ACT `C_Revoke_…`, `C_Inline_…`. [browser check] |
| XC-07 | partly | Met on these screens: reasons, memory in words, outdated agents, certificate expiry beside its actions on arrival; "Update by hand" is folded only when the agent can update itself (the design's state) | seen. [seen] |
| XC-09 | partly | Met on these screens: the phase 0 parts, one date format (history adds seconds) | read in the code; seen. [seen] |
| XC-10 | partly | Met on these screens: Nodes' figures and model words from `FleetStatus` / `ModelCounts` | NPT `List_TheNodesThatNeedYouComeFirst_…`; seen. [seen] |
| XC-11 | partly | Met on these screens: no table scrolls sideways at 1366 and 1920; phone columns `c-p2` | check.py (wide) on every Operate route (finish sweep). [browser check] |
| XC-12 | partly | Met on these screens (the design rates it partly too): every state an icon and a word, bars with their figures in text | SPT `Renders_KindsStatesMemoryAndUptime`; seen. [seen] |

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
