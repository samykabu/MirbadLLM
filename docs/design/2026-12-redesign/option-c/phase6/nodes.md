# Phase 6, package nodes: Nodes and Add node

Branch `redesign/c-phase6-nodes`, cut from `redesign/c-phase6` at a076812 (wave 1: demo state `operate`, actions
package). Port 8092 (container `mirbadllm-p6-nodes`).

## 1. What the package is and its state

**Done.** Two screens rebuilt in option C:

| Screen | Files | What changed |
|---|---|---|
| Nodes (`/nodes`, design `operate`) | `Pages/Nodes.razor` and `.css` | `<CPage>`, `[RebuiltPage]`. One table, five columns (node; state and what needs you; memory; models; actions), the nodes that need you first. Figures: Nodes, **Need you**, Models placed (each state apart), **Host memory free** ("sum of the N reporting nodes"), GPUs. Every reason a node is not healthy is a line with its control. Placed models are links with their state as a word. The outdated agents in the table card's tools (`AgentUpdatesCallout`). Approve once per pending node (off with "Not enrolled" before the node sent its key). The row menu from the actions package. One result message in the tone of the outcome. The stamp is the age of the last good reading. Add node is a link to `/add-node` with "Needs admin login: on/off" beside it. |
| Add node (`/add-node`, design `add-node`) | `Pages/AddNode.razor` and `.css` (new); `Ui/AddNodeDialog.razor` and `.css` **removed** (nothing used it any more) | The three steps side by side (Details, Join command, Approve) under a stepper that says what each step decided. Today's behaviour kept: admin login check, the live id check against the registered nodes (waits for the read, MN-128), display name, token lifetime, `JoinCommandView` for the command and token, polling every 2 s, Check now, approval of the pinned key, "approved elsewhere", the Add model link after approving (MO-16). New: an expired token offers "Create a new token" with the same details (6.27); Reject and Withdraw token ask first through `NodeActionDialogs` (6.28); a taken id links to the node to re-pair it (6.29). |

Also: `Layout/NavMap.cs` has the route `/add-node` and the item Operate › Add node (with `NavMapTests`);
`Ui/ObjectLinks.cs` gained `NodeTab(id, tab)` (`nodes/{id}?tab={tab}`, with `ObjectLinksTests`).

## 2. What another package may call or rely on

- **Address**: `ObjectLinks.AddNode` (`add-node`), NavMap item key `add` under Operate. `ObjectLinks.NodeTab(id, tab)` for a
  tab of the node page (`?tab=operations`, `?tab=settings`), the one the node page reads today. If the node package
  changes how a tab is addressed, change `NodeTab` only.
- **`Nodes` statics** (shared with NodeDetail and others) are unchanged: `NodeRow`, `Merge`, `BuildRowsAsync`, `Alerts`,
  `AgentBuildDiffers`, `AgentOutdated`, `OsText`, `GpuText`, … New: `Nodes.Why(row, now, controllerVersion)` returns the
  lines of "State and what needs you" (`WhyLine(Key, Text, Icon, Tone, Act, IsAlert)`, `WhyAct` None / Review / Undrain /
  Overview / Update / Repair / Certificate / Operations); `Nodes.NoLiveStatus` is the sentence `Merge` gives an Offline
  node without live status. The node page may use `Why` for its bar if it wants the same lines.
- **`AddNode.IdRefusal(nodeId, existing)`** (was `AddNodeDialog.IdRefusal`): the live id check. The "enrolled" sentence is
  now "A node with this id is already enrolled. To give it a new key, open it and use Re-pair." and the page adds
  "Open {id}" (`add-node-id-open`).
- **Test ids, Nodes**: `nodes-page`, `nodes-count`, `nodes-updated`, `nodes-add` (link; off: `nodes-add-why`),
  `nodes-add-login`, `nodes-status` (+ `-add-model`, `-dismiss`), `nodes-error`, `nodes-read-again`, `nodes-login-off`,
  `nodes-unavailable`, `nodes-loading`, `nodes-empty`, `nodes-summary` (+ `-count`, `-need`, `-models`, `-memory`,
  `-gpus`), `nodes-card`, `nodes-table`, `nodes-pager`, per row `nodes-row-{id}` (`data-state`), `nodes-open-{id}`,
  `nodes-name-`, `nodes-system-` (`data-os`), `nodes-agent-version-`, `nodes-runtimes-`, `nodes-state-`, `nodes-draining-`,
  `nodes-job-`, `nodes-alert-models-`, `nodes-seen-`, `nodes-reasons-{id}` (the lines), `nodes-why-{key}-{id}` /
  `nodes-alert-{key}-{id}` (a line's words), `nodes-act-{key}-{id}` (its control), `nodes-memory-`, `nodes-gpu-free-{id}-{i}`,
  `nodes-free-`, `nodes-ring-` (the unified / host-RAM bar), `nodes-models-`, `nodes-model-{id}-{model}`,
  `nodes-model-state-{id}-{model}`, `nodes-models-count-`, `nodes-approve-open-{id}`, `nodes-row-open-{id}`, and the row
  menu's (`nodes-more-{id}`, `nodes-drain-{id}`, …).
- **Test ids, Add node**: `add-node` (page), `add-node-status` (+ `-open`, `-add-model`, `-nodes`), `add-node-another`,
  `add-node-unavailable`, `add-node-login-disabled`, `add-node-error`, `add-node-steps`, `add-node-step-{details|join|approve}`,
  `add-node-details`, `add-node-id`, `add-node-id-checking`, `add-node-id-error`, `add-node-id-open`, `add-node-name`,
  `add-node-ttl`, `add-node-confirm` (Create join command; off: `add-node-confirm-why`), `add-node-details-id`,
  `add-node-join`, `add-node-expiry`, `add-node-command…` (`JoinCommandView`), `add-node-expired`, `add-node-new-token`,
  `add-node-approve-card`, `add-node-approve-state`, `add-node-waiting`, `add-node-checked`, `add-node-check`,
  `add-node-withdraw`, `add-node-enrolled`, `add-node-facts…` (`PendingNodeFacts`), `add-node-reject`, `add-node-approve`,
  `add-node-open`.
- `data-tour="nodes-add"` stays on the Add node button (the tour's "Grow the fleet").

## 3. Decisions, and where the build differs from the design

1. **"Need you" is FleetStatus's count**: the nodes on the attention list (not Online, or draining; pending ones
   included), the number the top bar and the Overview count. Its line says them by why ("1 Degraded · 1 pending ·
   1 Offline"), not by name (the design's "node-b Degraded · node-d pending" was cut off with three nodes). A node that is
   Online with only an "another build" or certificate alert is not counted and is not sorted first; its line still shows.
2. **Ordering**: the nodes that need you first, each group by name (today's order).
3. **Lines and their controls**: pending and enrolled, "Enrolled 6m 00s ago from {ip}" with **Review** (the node page); not
   enrolled, "Waiting for the agent to enroll with its join token" (no control: the token is not kept after the page that
   made it closed, as the actions package found); draining, **Undrain…** (dialog); the node's own reasons with one
   **Overview** link for all of them (the node page explains each with its steps; a link per line repeated the same link
   three times on demo-edge); an expired certificate, **Re-pair…** (dialog; with admin login off, the Certificate link);
   a certificate that expires within 30 days or a failed rotation, **Certificate** (`?tab=settings`); an outdated, incompatible
   or other-build agent, **Update** (the node page, where Update now asks first; the per-node update dialog is the node
   page's `AgentUpdatePanel`, not a dialog the list can open); open operations, **Operations** (`?tab=operations`). The
   design's "Used outside MirbadLLM … Services" line is a reason the product words itself; it gets the Overview link
   (the node page's help for it names Services).
4. **Failed models** are said beside the state ("1 model failed") and in the Models column, not as a line (design).
5. **Memory column**: the figure is "GiB a new model can get" = free minus the reserve, the same rule as Models' "Free
   for a new model" (per GPU: the GPU's free memory minus its reserve; unified or host RAM: available minus the node's
   reserve). The bar draws the share in use. The design splits the bar into MirbadLLM models and other programs and has a
   legend: the list does not have per-GPU model memory without the host samples, so the bar is one segment and there is
   no legend. The words "Host RAM, no GPU reading", "Host RAM, CPU only", "Unified memory, no reading yet", "No GPU
   reading yet", "No memory reading yet" stay (coverage row 95). A pending node shows the GPUs it enrolled with.
6. **Models column**: each placed model with its state from the shared status reading (the Models page's), or from the
   node's runtime when the states were not read, "no state" when neither has one; "Starting 1:42" uses the state's
   `Since`. The count line keeps today's figures: Ready runtimes on the node of the models placed there ("2 Ready of
   4 placed"). The design's runtime names after the count are left out (the product does not say which runtime a placed
   model uses on this list).
7. **"Models placed" figure**: every state apart ("4 Ready · 2 starting · 1 failed · 3 stopped"); "N Ready now" (today's)
   when the states were not read.
8. **Stamp**: `LiveStamp` of the last good reading (its words are the product's: "Updated 3s ago"); a failed read keeps
   it and shows "The nodes were not read: the node registry did not answer" with the reading's time and Read again. The
   exception goes to the log. A first read that fails shows that callout in place of the table, never "No nodes yet".
9. **No monitoring**: the empty state offers "Go to Overview" only. The design's "Read again" cannot help: the node
   services are part of the composition, they do not appear later.
10. **Login off**: Add node off with "Needs admin login: off" beside it, and a callout saying what needs login. The
    design's "Admin profile" button is kept. In the demo (no `password`) this callout is always there.
11. **Add node page, Details card after the token**: the design's "Created by Admin (session 4f1a9c)" is left out: the page
    does not have the actor in words (the audit line has it).
12. **The join command is not shown again once the agent used the token** (enrolled, approved): today's dialog did not
    show it either, and a token is shown only where it is shown today. The design keeps the command on screen there.
13. **After Reject or Withdraw** the page goes back to an empty step 1 with the result above it (and a Nodes button);
    after Approve it keeps the three cards with the result, "Open {id}", "Add model on {id}" and "Add another node".
14. **A long join command scrolls inside its box** (10.5 lines) on Add node, so the cards stay closer to one window; Copy
    copies all of it.
15. **The pending row has Approve… instead of Open** (design). Its name is still a link (a pending node has a page).
16. **Phone (400 px)**: the memory and models columns, the node's system, agent and runtimes lines and the node column's
    sub-label are `c-p2` (left to the node's page, XC-11), so the table is name, state with its lines, actions.
17. **Exception text** (XC-05): Add node no longer prints `ex.Message` for file and time-out failures (it says what failed
    and logs the exception); `NodeApiException` sentences are the API's own words for the operator, shown as written (as
    the actions package decided).

**One change in an actions-package part** (`Ui/AgentUpdatesCallout.razor`, one line): `@(" ")` after each node's
sentence in the option C list, which ran the sentences together ("…from here.demo-rack runs…").

## 4. Heights at 1366 x 768 (KIT rule 1)

| Screen and state | Height | |
|---|---|---|
| Nodes, calm fleet (2 nodes) | 768 | 1.00x |
| Nodes, `attention,operate` (7 nodes, the paused-job banner, login off) | 1,332 | 1.73x |
| Nodes, `attention,operate,password` (no login callout) | 1,263 | 1.64x |
| Add node, step 1 (any state) | 768 | 1.00x |
| Add node, waiting (`password`, with the paused-job banner, agent bundles in the demo) | 1,112 | 1.45x |

Nodes is over 1.25x only with seven nodes, one of them with five lines (demo-edge's raw `placed_gpu_missing` reason alone is
four lines); the design's four nodes fit one window, and so does the calm fleet. Add node waiting is over 1.25x because of
`JoinCommandView`'s Agent fact: one line per bundle with its SHA-256 (eight lines in the demo); see section 6.

## 5. Coverage

`_src/cov/50-operate.tsv` (row = line number). "bUnit" names tests in `NodesPageTests` (NPT), `NodesPageFullTests` (NPF),
`NodesWindowsTests` (NWT). "Seen" = in the browser at 1366 dark unless said.

| Row | What | Met | How checked |
|---|---|---|---|
| 1 | Title, stamp the age of the reading, stays on a failed read | met | NPT `List_AFailedRead_KeepsTheLastReadingAndItsTime_…`, `List_FollowsTheSharedRefresh_…`; seen |
| 2 | Auto-update switch, asks first (part is actions') | met | NPF `AgentUpdates_TheAutomaticSwitchStaysVisible_…` (C look, result in `nodes-status`); seen in the tools |
| 3 | Outdated agents on arrival | met | seen (`attention,operate`: demo-edge can be updated, demo-rack by hand); each outdated row has its "Update" line (NPT `Why_…`) |
| 4 | Update N nodes, its result in the page message in tone | met (button and confirm are actions'; the page message is mine via `OnOutcome`) | NPF switch test (same path); seen "Update 1 node…" opened by check.py and closed with Esc |
| 5 | Add node primary with "Needs admin login: on", opens the page, off when login is off | met | NPF `Nodes_AddNode_IsALinkToItsPage_…`, `AddNode_WithoutAdminLogin_SaysSoUpFront_…`; seen both |
| 6 | Status message in the tone of the outcome, with the next step | met | NPF `RowMenu_PendingNode_…` (Add model on node), `RowMenu_Reject_…`, switch test; tone from `NodeActionResult.Outcome` |
| 7 | "Node monitoring is not running" | met (Read again left out, decision 9) | NPT `List_ExplainsEmptyAndUnavailable` |
| 8 | Reading nodes… | met (skeleton in the card) | NPF `RenderList` waits for `nodes-loading` to go |
| 9 | Not read: cause in words, last reading with its age, Read again | met | NPT `List_AFailedRead_…`, `List_AFirstReadThatFails_IsNotANodeLessFleet` (bUnit only: the demo cannot fail a read) |
| 10 | No nodes yet, Add node, login requirement | met | NPT `List_ExplainsEmptyAndUnavailable` (bUnit only) |
| 11 | Figures; Need you; Host memory free labelled; Failed apart | met | NPT `List_TheNodesThatNeedYouComeFirst_AndTheFiguresSayWhatTheyCount`; seen |
| 12 | One table, five columns, needing-you first | met | NPT `List_KeepsStateHeadroomModelsAndAlerts_…` (5 th, 5 td), `List_TheNodesThatNeedYouComeFirst_…`; seen |
| 13 | Name link, system, agent, runtimes | met | NPT `List_KeepsState…`, NWT `List_MixedFleet_NamesEveryNodesSystem_InWords`; seen |
| 14 | State, Draining, running job | met | NPF `DegradedAndDraining_…`, `RowMenu_DrainThenUndrain_…`, NPF `OnlyTheDgx_LooksClean`; job chip read in the code (no job in these states) |
| 15 | Each reason on its own line with its action; last seen | met | NPT `Why_ListsEveryReason…`, `List_ShowsEveryStateWithReasons_…`; seen (demo-edge, demo-old, demo-new) |
| 16 | Memory: bar per GPU or unified, GiB a new model can get, words when missing | met (one-segment bar, decision 5) | NPT `List_KeepsState…`, `List_DiscreteNode_…`, `List_RendersDashes_…`, `List_WorksWithTheRegistryAlone`, NPF `ACpuOnlyNode_…`; seen |
| 17 | Placed models as links with their state word, count line | met | NPT `List_KeepsState…`; seen (Starting 0:25 with clock, Failed, Stopped, Ready) |
| 18 | Alerts merged with the reasons, each with its action; failed models beside the state | met | NPT `Why_…`, `Alerts_…`; seen |
| 19 | Open at the end of the row; name the same link | met | NPT `List_KeepsState…` (`nodes-open-`), seen |
| 20 | One Approve per pending node; off "Not enrolled" | met | NPF `RowMenu_PendingNode_OffersApproveAndReject_…`; "Not enrolled" via `ApproveRefusal` read in the code and in the actions' test; seen (demo-new) |
| 21 | Pager in the table footer | met | NPT `List_IsPaged`; seen |
| 22 | Row menu (actions' part) | met | NPF `RowMenu_ApprovedNode_…` (Rotate kept with its reason in C), `RowMenu_*`; seen |
| 23–28 | Dialogs (actions' parts), from the list | met | NPF `RowMenu_*`, `Approve_IsRefusedInPlace_…`; check.py opened 4 dialogs on `/nodes` and closed them with Esc |
| 24 | Reject from Add node too | met | NPF `AddNode_Reject_AsksFirst_ThenRemovesThePendingNode` (bUnit only: no agent can enroll in the demo from the page) |
| 29 | Add node step 1, login, id check, name, lifetime, Create join command says why it is off | met | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_*`, `AddNode_WithoutAdminLogin_…`; seen (login off, and on with `password`) |
| 30 | Step 2: command per OS, token modes, Copy, facts, expiry in the header | met | NPF `AddNode_CreatesTheToken_…`, `AddNode_WithAgentBundles_…`, `AddNode_WithoutAgentBundles_…`, NWT `AddNode_WithTheWindowsBundle_…`; seen with `password` (token blurred in the screenshot) |
| 31 | Waiting, Check now, Withdraw asks first, closing/leaving does not cancel | met | NPF `AddNode_WithdrawToken_AsksFirst_…`; seen with `password` (Withdraw dialog opened, confirmed: "The join token for demo-shelf was withdrawn; it no longer works.") |
| 32 | Expired token: message and Create a new token that keeps the details | met | NPF `AddNode_AnExpiredToken_OffersANewOne_WithTheSameDetails` (bUnit only) |
| 33 | Enrolled: callout, facts with fingerprint, Approve… and Reject… through the shared dialogs | met | NPF `AddNode_CreatesTheToken_…`, `AddNode_Reject_…` (bUnit only) |
| 34 | Stepper says what each step decided | met | NPF `AddNode_CreatesTheToken_…`, `AddNode_IdCheck_WaitsForTheRegistryRead_…`, `AddNode_AnExpiredToken_…`; seen |
| 92 | "no live status" reason | met | NPT `List_ShowsEveryState…`, `Why_…` |
| 93 | Approve off "Not enrolled" | met | as row 20 |
| 94 | Certificate warning from 30 days, with a link to the certificate | met | NPT `Alerts_…`, `Why_…` (bUnit only: the demo cannot age a certificate) |
| 95 | Memory texts | met | as row 16 |
| 96 | The reasons an agent cannot be updated (actions' confirm) | met (actions) | seen in the opened "Update 1 node…" confirm (check.py) |
| 97 | One node at a time (actions' confirm) | met (actions) | NPF switch test |
| 106 | Id rules, taken id links to the node | met | NPF `AddNode_IdCheck_RefusesEnrolledRevokedAndReservedIds_AndATakenIdLinksToItsNode` |
| 107 | Looks every 2 s, approved elsewhere | met | read in the code (`PollInterval`, `CheckAsync`'s approved branch); the waiting text seen |
| 108 | Withdraw's two messages | met (dialog is actions'; the page shows the result) | NPF `AddNode_WithdrawToken_…`; seen |
| 109 | Windows notes | met (unchanged part) | NWT |

Findings (`_src/findings/50-operate.tsv`): **FL-06** met (NPT `List_KeepsState…`, seen). **FL-07** met for Nodes (list on
arrival, a line per outdated node; seen). **FL-08** met (one Approve per pending row, "Re-pair…" in the menu and the line;
NPF). **FL-09** met for Nodes and Add node (`nodes-status` / `add-node-status` take the outcome's tone; NPF
`AddNode_WithdrawToken_…` ok, `AddNode_Reject_…` warn). **FL-10** met (NPF `AddNode_Reject_…`, `AddNode_WithdrawToken_…`).
**FL-16** and **D-18** met for Nodes (NPT `List_AFailedRead_…`). The node page's part of FL-16 is the node package's.

`00-cross.tsv`: **XC-01** met (Operate › Add node in the menu, `NavMapTests`). **XC-03** met (every node action from both
pages goes through `NodeActionDialogs`; Reject and Withdraw on Add node ask first; check.py opened every dialog and
closed it with Esc). **XC-05** met (no exception text; NPT `List_AFailedRead_…` asserts it). **XC-06** met (Add node, Create
join command, Create a new token, Approve say why they are off; check.py's dead rule: 0). **XC-07** met (outdated agents,
reasons, memory in words on arrival; nothing folded). **XC-09** met (parts of phase 0). **XC-10** met (the figures and
model words from `FleetStatus` / `ModelCounts`). **XC-11** met (check.py: no sideways scroll at 1366 / 1920; phone
columns, decision 16). **XC-12** met (state words with icons; the bars have their figures in text and `aria-label`).

`changes.md` section 6: items **1–9** met (1 table and figures; 2 lines with controls; 3 FL-06; 4 the callout on arrival,
asks first; 5 one Approve, "Re-pair…"; 6 tone; 7 stamp; 8 login up front; 9 the row menu), **26–29** met.
`missed.md` section 6 for Nodes and Add node: **4** met (stamp), **5** met for Nodes (tone), **7** met (no exception
text), **8** and **9** met through the actions' confirms, **11** met, **12** met (actions' `HasAny`), **13** met (menu),
**14** met, **23** met, **24** met (2 s, approved elsewhere; the token lives only while the page is open), **25** and
**26** met (unchanged parts).

## 6. For the lead

- **Routes to move to `rebuilt`** in `tools/ui-check/routes.json`: `/nodes`, `/add-node`. Checked with `--only nodes,add-node
  --no-others`: 0 problems in the calm fleet and in `attention,operate`; `contrast.py` 0 under the floor in both.
- **c.css**: no rule wanted.
- **Height of Add node while waiting**: `JoinCommandView`'s option C "Agent" fact prints every bundle with its full SHA-256
  (eight lines in the demo). The design has one line ("0.9.4 for linux-x64 linux-arm64 win-x64 osx-arm64"). Wish for the
  actions part: one line with the version and the systems, the hashes in the command (they are already there).
- **Tests that touch other packages**: none fail. `NodesPageFullTests` stays `partial`. The list tests of `NodesPageTests`
  are mine; its `Detail_*` tests are the node package's and were not touched.
- `wwwroot/app.css` still has the old `.add-node` rules of the removed dialog (phase 8 removes old CSS).
- Node page tabs are addressed with `?tab=` through `ObjectLinks.NodeTab`; if the node package changes that, the Nodes
  links follow.

## 7. Checks run

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests` (whole project):
  6,820 tests, 6,806 passed, 14 skipped, 0 failed.
- Demo on port 8092, `check.py --only nodes,add-node --no-others`: 0 problems in the calm fleet (Nodes 768, Add node 768)
  and in `attention,operate` (Nodes 1,332 at 1366, 1,233 at 1920; Add node 768 / 1,080); 400, 1366 and 1920, dark and light;
  it opened 4 dialogs on Nodes (Approve, Update 1 node, automatic updates, the row menu's) and 1 on Add node and closed
  them with Esc. `contrast.py` the same routes: 0 under the floor (636 text nodes in `attention,operate`, 328 calm).
  `keys.py` (`attention,operate`): 186 of 186.
- With `attention,operate,password` (signed in with the demo's documented password): Add node created a token for
  `demo-shelf`, the waiting stage was seen and shot (command and token blurred), Withdraw token… opened its confirmation,
  and confirming it said "The join token for demo-shelf was withdrawn; it no longer works." check.py cannot run there (it
  is sent to Sign in).
- Keyboard (Playwright, 1366): Approve… on demo-new opens with Enter, Esc closes it and gives the focus back; the row menu
  opens with Enter, the arrows move, Esc closes it and gives the focus back; Tab runs through a row's line controls, model
  links, Open and the menu; on Add node a taken id's "Open demo-dgx" link is the next Tab stop.
- Not seen in the browser (bUnit only): an agent enrolling from the page (no fake agent can be made to run the command),
  so Enrolled, Approve and Reject from Add node; an expired token; a failed read of the node list; a certificate that
  expires soon; no node monitoring; an empty fleet.
