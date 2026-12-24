# Phase 6, package actions: the node actions both Operate screens open

Branch `redesign/c-phase6-actions`, cut from `redesign/c-phase6` at 0f512b8. Port 8093.

## 1. What the package is and its state

The node actions that Nodes, the node page and Add node open, rebuilt so that inside `CPage` / `CScope` they draw
option C while the old Nodes page, node page and Add node dialog keep their look and keep working:

| Part | What changed |
|---|---|
| `Ui/NodeActionDialogs.razor` | Option C look (`c-dlg`, `c-kv`, `c-field`, `Callout`); a refusal is the dialog's own callout (`ConfirmDialog.Refusal`); the reason the confirm is off is printed beside it (XC-06); no exception text (XC-05: plain sentence, exception to the log); confirm labels name the object in C ("Drain node-b"); new action **Withdraw token**; "Re-pair" is the one visible name ("Create re-pair command", "Re-pair token", "re-pair token"). |
| `Ui/NodeActions.cs` | `NodeAction.WithdrawToken`, `NodeActionRequest.WithdrawToken(id, name)`, `NodeActionResult.Tone` and `.Outcome` (the message in the tone of the outcome), `NodeActionRules.RotateRefusal`, `ApproveRefusal`, `PlacedIds`, `RevokeCondition`. |
| `Ui/NodeRowMenu.razor` | Approve is no longer in the "⋯" menu (the row has its button; once per pending node); Services and "Add model on this node" links; "Re-pair…" (was "Re-pair (rekey)…"); `HasAny` counts Re-pair (missed 12). Option C: menu items in `c-pop` look, Reject / Revoke as danger items after a rule, Rotate certificate stays with its reason when it cannot run, Re-pair / Revoke off with "needs admin login" when login is off. Inline (C): `ActionButton`s with reasons, Revoke's condition beside it, new `Only` and `Models` parameters. |
| `Ui/JoinCommandView.razor` | Option C: system and token choices as `c-seg`, commands in `c-codebox` with Copy, the token alone in `c-secret` ("Join token" / "Re-pair token"), facts as `c-kv`. "Rekey token" became "Re-pair token" in both looks. |
| `Ui/PendingNodeFacts.razor` | Option C: `c-kv`, "System" for "OS · arch". |
| `Ui/AgentUpdatesCallout.razor` | Outdated agents listed on arrival in both looks (no `<details>`). "Update N nodes…" and the Auto-update switch ask first in both looks; the confirmation lists the nodes (with "Yes" or the reason it is skipped) and says each agent restarts; the switch's confirmation says it works one node at a time, applies for every admin and names the nodes it would update now. Result in the tone of the outcome (all sent / some not sent / none sent). Option C: the design's "Agents" line for the node table card's tools. |
| `Ui/AgentUpdatePanel.razor` | "Update now…" asks first in both looks; "Update by hand" is open when the agent cannot be updated from here (both looks); an update that ended is said in words ("The agent update failed. node-b still runs agent 1.0.0. The agent reported: …"), not "Update ended: Failed". Option C: the body of the "Agent outdated" reason (no heading of its own), steps as state words, "N merged changes" links to Releases, the Update button off with its reason in the by-hand case. |

State: **done** for the parts. Checked with bUnit (the option C look of every part, inside `CScope`) and in the
browser on the old pages. The option C look cannot be seen in the running application until wave 2 mounts the parts
on rebuilt pages: `/dev/kit` has no place for such samples, so nothing was mounted there.

**Screenshots** `phase6/actions-*-1366.png` (approve, revoke, drain, rotate, re-pair command, withdraw, the fleet
update confirmation, the agent panel failed and by hand, the row menu, the bar, a pending node's bar) are **static
renders**: the bUnit markup of each part inside `CScope`, put in a page with the application's own stylesheets
(`bootstrap`, `app.css`, `c.css`, the scoped bundle) served by the demo, dialog opened with `showModal()`, 1366 px dark.
The component-scoped layout rules do not reach that markup (bUnit writes no scope attributes), so for instance the
system choice of the join command is drawn full width there; in the application it keeps its width. The command lines
and the token are blurred; they come from a test CA and a test token, never the demo's or a real one.

**Browser checks** (demo on port 8093, calm fleet and `DEMO_STATES=attention`, 1366 dark): `/nodes`, `/nodes/demo-dgx`,
`/nodes/demo-new`, `/nodes/demo-old` and the Add node dialog work as before. The Auto-update switch opens its
confirmation, Esc closes it and the setting stays; the pending row has one Approve and its menu holds Re-pair and
Reject; demo-pc's menu reads Drain, Rotate certificate, Re-pair, Services, Add model on this node, Revoke; Approve,
Re-pair, Drain and Rotate dialogs open and close with Esc; the nodes' approved / draining / revoked flags read from
`/api/nodes` were the same before and after. `check.py` and `contrast.py` with `--only nodes,nodes/demo-dgx,nodes/demo-new,
nodes/demo-old --no-others`: 0 problems in both states (it opened the Auto-update and Add node dialogs on `/nodes`
and closed them with Esc); `keys.py`: 186 of 186. The routes are still old pages; the figures are for the lead.

**Tests**: `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` (whole
project) 6,799 tests, 6,786 passed, 13 skipped, 0 failed. New: 8 in `NodesPageFullTests.ActionsC.cs`, 7 in
`AgentUpdatePanelTests` (`C_*`, `Callout_*`); changed to the new markup: `NodesPageFullTests` (the switch asks, Approve
once, Services and "Re-pair…" in the menu), `NodesWindowsTests` ("Re-pair token"), `AgentUpdatePanelTests` (Update
now asks).

## 2. What another package may call or rely on

All names are exact. Parameters that existed keep their meaning.

**`NodeActionDialogs`** (one per page, as today): `@bind-Request` (`NodeActionRequest?`), `Caller` (`NodeApiCaller`,
from `NodeActionDialogs.ResolveCallerAsync(services, pageHost, baseUri)`), `Models` (the model list: what a revoke
unplaces, what a drain keeps serving), `OnDone` (`NodeActionResult`). A page opens an action by setting `Request`:

- `new NodeActionRequest(NodeAction.Approve | Reject | Drain | Undrain | RotateCertificate | Rekey | Revoke, row)` (row
  is `Nodes.NodeRow`, e.g. `Nodes.Merge(record, live, models)`).
- `NodeActionRequest.WithdrawToken(nodeId, displayName)` for Add node (no row needed). Title "Withdraw the join token
  for {name}?", cancel "Keep the token", confirm "Withdraw token" (red). Calls `NodeAdminService.ExpireJoinTokensAsync`
  as the old dialog did; result `Ok("The join token for {id} was withdrawn; it no longer works.")` or
  `Warn("No unused join token was left for {id}.")`.
- Reject from Add node: `new NodeActionRequest(NodeAction.Reject, Nodes.Merge(record, null, null))`.

`NodeActionResult`: `Action`, `NodeId`, `Message`, `Removed`, **`Tone`** (Ready, or Busy for Drain, Reject, an aborted or
unfinished rotation and an empty withdraw), **`Outcome`** (`Message` in that tone, for `<Callout Tone=…>`,
`<ResultLine Outcome=…>` or `Toasts.Show(…)`). Approve's result is the one that links to Add model on the node
(`ObjectLinks.AddModelOn(result.NodeId)`), as today.

Dialog test ids: `node-approve`, `node-reject`, `node-drain`, `node-undrain`, `node-rotate`, `node-rekey`,
`node-revoke`, `node-withdraw`, each with `-confirm`, `-cancel`, `-close` (C), `-refusal` (a refusal, both looks),
`-why` (C, why the confirm is off). Inside: `node-approve-facts(-fingerprint|-from|-address|-os|-gpus|-at)`,
`node-approve-not-enrolled`, `node-drain-facts` (C), `node-rotate-facts`, `node-rotate-fingerprint` (C),
`node-rotate-running`, `node-rekey-ttl`, `node-rekey-command…` (JoinCommandView), `node-rekey-container`,
`node-rekey-container-token`, `node-rekey-pending-note`, `node-rekey-windows-note`, `node-rekey-password-disabled`,
`node-revoke-consequence`, `node-revoke-unplace`, `node-revoke-typed`, `node-revoke-password-disabled`,
`node-withdraw-consequence`. The classic look keeps `node-action-error` for a refusal.

**`NodeRowMenu`**: `Row`, `OnPick` (`NodeActionRequest`), `CanRotate` (the rotation service runs), `TestIdPrefix`
(default `nodes`), `Inline`, `ShowRevoke`, and new: **`Only`** (`IReadOnlyCollection<NodeAction>?`, option C Inline:
the actions to draw; `Drain` covers Undrain) and **`Models`** (for Revoke's condition). Entry points the wave 2 pages
need:

- Node page bar (approved node): `<NodeRowMenu Row Inline="true" CanRotate Models OnPick TestIdPrefix="node" />` draws
  Drain…/Undrain…, Rotate certificate… (off with "The node must be reachable" etc.), Re-pair… and Revoke… with
  "also unplaces its N models" beside it (`node-revoke-condition-{id}`), or off with "Needs admin login".
- Pending node's bar: the same component draws Approve… (primary; off with "Not enrolled" when no key was sent,
  `node-approve-open-why`), Re-pair… and Reject…; `Only="[NodeAction.Approve, NodeAction.Reject]"` for exactly the
  design's two.
- Certificate card: `Only="[NodeAction.RotateCertificate, NodeAction.Rekey]"` with its own `TestIdPrefix`.
- Nodes list "⋯": `<NodeRowMenu Row CanRotate OnPick />` (not Inline). Approve is the row's own button: use
  `NodeActionRules.CanReject(row)` to show it on a pending row and `NodeActionRules.ApproveRefusal(row)` as its
  `DisabledReason` ("Not enrolled"); test id today `nodes-approve-open-{id}` (the page's).

Button / item test ids: `{prefix}-{drain|undrain|rotate|rekey|reject|revoke|services|add-model}-{id}`, Inline Approve
`{prefix}-approve-open`; an `ActionButton` that is off has `…-why`. In the C menu an item that cannot run is a
`span.c-off` with the same test id.

`NodeActionRules`: `CanApprove`, `CanReject`, `CanDrain`, `CanRotate`, `CanRekey`, `CanRevoke` (as before), new
`RotateRefusal(row, serviceRuns)`, `ApproveRefusal(row)`, `PlacedIds(nodeId, models)`, `RevokeCondition(row, models)`.

**`JoinCommandView`** (Add node step 2 and Re-pair): `Response` (`JoinTokenCreateResponse`), `NodeUid`, `Now`,
`InitialOs`, `TestId` (unchanged). It never logs the token and keeps it only in its parameters. Test ids
`{TestId}-os-tab-{linux|windows|macos}`, `-mode`, `-mode-prompt`, `-mode-inline` (buttons in C, radios in the old
look), `-windows-mode…`, `-linux`, `-linux-prompt`, `-token`, `-windows`, `-windows-prompt`, `-windows-token`,
`-macos`, `…-copy`, `-uid`, `-enroll-url`, `-ca-hash`, `-agent`, `-expires`, `-os-note`, `-copy-failed`,
`-inline-note`, `-prompt-note`, `-windows-inline-note`, `-windows-prompt-note`. The page owns the steps, the expiry in
the card header and "Create a new token" (changes.md 6.27).

**`AgentUpdatesCallout`**: `Admin`, `Caller`, new **`OnOutcome`** (`Outcome`): with it the page says the result
(FL-09, the page's message in the tone of the outcome) and the line beside the controls stays empty. In option C put
it in the node table card's `Tools` (it renders straight into `c-tools`). Test ids: `agent-updates`,
`agent-updates-title`, `agent-updates-list` (C), `agent-updates-{nodeId}`, `agent-updates-all`,
`agent-updates-automatic`, `agent-updates-automatic-state` (C), `agent-updates-message`,
`agent-updates-confirm-all(-confirm|-cancel)`, `agent-updates-confirm-{nodeId}`, `agent-updates-confirm-nodes`,
`agent-updates-confirm-automatic(-confirm|-cancel|-now)`. `AgentUpdatesCallout.UpdateOutcome(result)` gives the tone.

**`AgentUpdatePanel`**: `Row`, `Admin`, `Caller`, `OnViewOperations` (unchanged). In option C it is the body of the
"Agent outdated" reason: the node package draws the reason's icon and places the panel; the panel draws the versions,
the changes link, the state and the button. Test ids as before (`agent-update`, `-versions`, `-start`, `-running`,
`-progress`, `-complete`, `-health-remaining`, `-result`, `-operations`, `-push`, `-blocker`, `-message`,
`-progress-error`, `-changes`, `-notes-unavailable`, `-no-bundle`, `-manual`, `-commands`, `-copy`), plus
`agent-update-confirm(-confirm|-cancel)` and, in C, `agent-update-start-off` (the button off with its reason in the
by-hand case). `AgentUpdatePanel.EndedTitle(reference)` says how an update ended.

## 3. Decisions and differences from the design

1. **"Remove" in the brief's list** is Reject (a pending node) and Revoke (an approved one): the product has no other
   way to remove a node. Both ask first, as before.
2. **The re-pair dialog keeps two closing buttons** once the token exists ("Done" and "Close"): `ConfirmDialog` always
   draws its confirm button. The design draws one "Close". The footer note "Closing does not cancel the token; it works
   until it expires." is there.
3. **Not drawn: "Open its enrolment"** in a pending node's menu. The product cannot show a join command again after
   the dialog that made it closed (the token lives only in that dialog), so the link would lead to an empty Add node.
   The pending node's own page shows what it sent.
4. **Re-pair and Revoke without admin login** stay in option C's menu and bar, off with "needs admin login", where the
   classic look opened the dialog and explained there. Approve, Reject, Drain and Rotate still work (the design's
   "Login off" state).
5. **Rotate certificate on a node that cannot rotate** stays in option C's menu and bar with its reason ("the node must
   be reachable", "the node has no agent certificate yet", "certificate rotation does not run on this master"). The
   classic menu leaves it out, as before.
6. **The rotate dialog shows the renewal date** from `CertificateRotationService.RenewalDue` (default options, the same
   call the node page's certificate section uses) and the current key's fingerprint (not a secret).
7. **Drain names the models that keep serving** (the node's Starting and Ready runtimes) and links each with
   `ObjectLinks.Model`. The design's "Not started here: a Failed model stays stopped while the node drains" is not
   drawn: the product does not stop or start a failed model on a drain, and the dialog would invent a rule.
8. **The fleet update's confirmation lists the nodes from the same `OutdatedAgents()` the master then acts on**, with
   "Yes" or the reason it is skipped. The master decides again when the button is pressed; the result names what was
   sent and what was not, in the tone of the outcome (Ok all sent, Warn some not sent, Fail none sent).
9. **Turning automatic updates off asks too** ("Turn automatic agent updates off?", "Keep it on"). The design shows
   "Turn off" acting at once in its "Other states"; changes.md 6.4 says the switch asks, and it changes what other
   admins see.
10. **The agent's own message of a failed update is kept**, after the outcome in words: "The agent reported: installer
    rolled back." It is the agent's operation message, not an exception of the master; the design links to it
    ("Operation and its message") and so does the panel.
11. **"What changes in this update" in option C is a link** ("14 merged changes") to Releases, as the design draws
    (coverage row 66). The range-specific list stays in the classic look; Releases lists every change. If the owner
    wants the range on the node page, the panel can show `ReleaseSummary` under the link (it has the data).
12. **Approve is no longer in the classic "⋯" menu either** (changes.md 6.5 applies to the old Nodes page too: it had
    the row button and the menu item). The classic menu order is now routine actions, links, then Reject / Revoke.
13. **Words**: the C confirm buttons repeat the object ("Approve node-d", "Revoke node-b"), the design's form. A refusal
    the master's node API writes (`NodeApiException`) is shown as written: those are the API's sentences for the
    operator. File and time-out failures, which printed `ex.Message`, now say the cause in words and log the exception.
14. **`NodesPageFullTests` became `partial`** so the option C tests (`NodesPageFullTests.ActionsC.cs`) use its harness.

## 4. Coverage

`_src/cov/50-operate.tsv` (row = line number in the file):

| Row | What | Met | How checked |
|---|---|---|---|
| 2 | Auto-update switch, asks first, every admin | met (C look on the page: wave 2) | `Callout_TheAutoUpdateSwitch_AsksFirst_NamingTheNodesItWouldUpdateNow`, `NodesPageFullTests.AgentUpdates_TheAutomaticSwitchStaysVisible_…` (classic, asks, Keep it off); seen on `/nodes` at 1366 dark, calm and attention |
| 3 | Outdated list on arrival, blocker or "can be updated" | met | `Callout_ListsTheOutdatedAgentsOnArrival_InBothLooks` (bUnit only: no demo state has an outdated agent in this branch) |
| 4 | Update N nodes asks, lists the nodes, result in tone | met | `Callout_UpdateAll_AsksFirst_ListingTheNodesAndThatEachAgentRestarts`, `Callout_UpdateOutcome_TakesTheToneOfTheResult` (bUnit only) |
| 20 | One Approve per pending node; off "Not enrolled" | met (the row button is the page's; the rule and the C bar are here) | `RowMenu_PendingNode_OffersApproveAndReject_…` (no Approve in the menu, one button), `C_Inline_TheBarAndTheCertificateCard_…` ("Not enrolled"); seen on `/nodes` attention (demo-new: one Approve) |
| 22 | Row menu, "Re-pair…", Services, Add model, Rotate with reason | met | `RowMenu_ApprovedNode_OffersDrainRekeyAndRevoke_…`, `C_RowMenu_KeepsRotateWithItsReason_…`; seen on `/nodes` (classic menu) |
| 23 | Approve dialog | met | `C_Approve_DrawsOptionC_AndARefusalStaysInTheDialogInPlainWords`, `Approve_IsRefusedInPlace_…`, `RowMenu_PendingNode_…`; seen opened on `/nodes` attention and `/nodes/demo-new`, closed with Esc |
| 24 | Reject dialog, also from Add node | met for the dialog; Add node wires it in wave 2 (`NodeActionRequest(NodeAction.Reject, …)`) | `RowMenu_Reject_DeletesThePendingNode` |
| 25 | Drain / Undrain, names the models that keep serving | met | `C_Drain_ListsWhatKeepsServing_AndItsMessageIsAWarning`, `RowMenu_DrainThenUndrain_…` |
| 26 | Rotate (expiry, renewal date, Rotating…) | met | read in the code; `C_RowMenu_…` (reason); no rotation service in the bUnit harness, so the C rotate body is checked by reading only |
| 27 | Re-pair (uid, lifetime, login, command, container script), one name | met | `C_RePair_HasOneName_AndShowsTheCommandWithTheTokenApart`, `RowMenu_Rekey_…` (three tests) |
| 28 | Revoke (unplace, typed id, drain note, login), condition beside the button | met | `C_Revoke_SaysWhyItsConfirmIsOff_AndReportsTheOutcome`, `C_Inline_RevokeCarriesItsCondition_WhenLoginIsOn`, `RowMenu_Revoke_…` |
| 30 | Join command per OS, token modes, Copy, facts, notes | met (part); the card is the nodes package's | `NodesWindowsTests` (12 JoinCommand tests), `C_RePair_…` (C look: c-seg, c-secret, Re-pair token) |
| 31 | Withdraw token asks first | met for the dialog (`NodeActionRequest.WithdrawToken`); the Add node page calls it in wave 2 | `C_WithdrawToken_AsksFirst_ThenSaysWhichOfItsTwoOutcomes` |
| 33 | Approve / Reject through the shared dialogs on Add node | partly: the dialogs are ready; wiring is the nodes package's | — |
| 63 | Bar actions; pending: Approve and Reject | met (entry points) | `C_Inline_TheBarAndTheCertificateCard_…`; old bar seen on `/nodes/demo-dgx` and `/nodes/demo-new` |
| 65 | Agent update panel: states, asks first | met | `C_UpdateNow_AsksFirst_…`, `DegradedNodeCanSubmitASignedUpdate…` (classic asks), `ProgressSurvives…`, `C_AFailedUpdate_IsSaidInWords_…` (bUnit only: no outdated agent in the demo here) |
| 66 | What changes: a link, not behind a fold | met in C (decision 11) | read in the code; `ReleaseNotesUiTests` (classic, unchanged) |
| 67 | Update by hand open when the node cannot update itself, button says why | met | `C_AndClassic_UpdateByHand_IsOpen_WhenTheAgentCannotBeUpdatedFromHere` |
| 88 | Revoke in the bar with its condition | met (entry point) | `C_Inline_RevokeCarriesItsCondition_WhenLoginIsOn` |
| 89 | Rotate and Re-pair on the certificate card | met (entry point `Only`) | `C_Inline_TheBarAndTheCertificateCard_…` |
| 93 | Approve off with "Not enrolled" | met | `C_Inline_TheBarAndTheCertificateCard_…` |
| 96 | The five reasons an agent cannot be updated | met: listed per node in the Update dialog, and on the node as the blocker | `Callout_UpdateAll_…` (Yes), `C_AndClassic_UpdateByHand_…` (no helper) |
| 97 | One node at a time, in the confirm | met | `Callout_TheAutoUpdateSwitch_…`, `AgentUpdates_TheAutomaticSwitchStaysVisible_…` |
| 108 | Withdraw's two messages | met | `C_WithdrawToken_AsksFirst_ThenSaysWhichOfItsTwoOutcomes` |
| 109 | Windows notes on where the token stays visible | met (unchanged) | `NodesWindowsTests` |

Findings:

| Id | Met | How checked |
|---|---|---|
| FL-07 | met for the parts (list on arrival, both ask, confirm lists nodes and restarts) | bUnit `Callout_*`; classic switch seen on `/nodes` |
| FL-08 | met: one Approve per pending row (menu has none); "Re-pair" in menus, buttons, titles, labels; no visible "rekey" | `RowMenu_PendingNode_…`, `C_RePair_HasOneName_…` (visible words without the command lines), `NodesWindowsTests` ("Re-pair token") |
| FL-09 | partly: every result carries its tone (`NodeActionResult.Outcome`, `OnOutcome`); the pages' status line is wave 2's (old Nodes and node page still draw it green) | `C_Drain_…` (Busy), `C_WithdrawToken_…` (Ok / Warn), `Callout_UpdateOutcome_…` |
| FL-10 | partly: Reject and Withdraw token dialogs exist and are tested; Add node opens them in wave 2 | `C_WithdrawToken_…`, `RowMenu_Reject_…` |
| FL-14 | partly: the entry point for Rotate and Re-pair on the certificate card (`Only`) and the rotate dialog's expiry and fingerprint; the bar's facts are the node package's | `C_Inline_TheBarAndTheCertificateCard_…` |
| XC-03 | met for these parts: Approve, Reject, Re-pair, Rotate, Revoke, Drain, Undrain, Withdraw token, Update one, Update all, Auto-update on and off ask first; none acts on load | bUnit above; in the browser every dialog opened on `/nodes` and the node pages was closed with Esc and the fleet was unchanged (section 4 of the report) |
| XC-05 | met for these parts: no `ex.Message` is shown; NodeApiException sentences are the API's | read in the code (every `catch`) |
| XC-06 | met in C: the confirm's reason (`-why`), off buttons and items with their reason | `C_Revoke_…`, `C_Inline_…`, `C_RowMenu_…`, `C_AndClassic_UpdateByHand_…` |

changes.md section 6: item 4 met (parts), 5 met, 6 partly (tone provided, pages in wave 2), 9 met, 13 met, 14 partly
(entry points), 25 partly (entry points: Approve and Reject in the pending bar), 27 not this package (the page owns the
new token; `JoinCommandView` needs nothing for it), 28 partly (dialogs ready, Add node wires them).

missed.md section 6: 5 partly (tone provided), 6 met for "Create rekey command" and "Rekey token" (the CA rotation text
is the node page's), 8 met, 9 met, 10 met, 11 met, 12 met (`HasAny` counts Re-pair), 13 met in C, 25 met (unchanged),
26 met.

## 5. For the lead

- **Wave 2 wiring** (nodes and node packages): Add node calls `NodeActionDialogs` for Reject and
  `NodeActionRequest.WithdrawToken` for Withdraw token (today `AddNodeDialog` acts at once); show
  `NodeActionResult.Outcome` / `AgentUpdatesCallout.OnOutcome` as the page message in its tone; put
  `AgentUpdatesCallout` in the node card's `Tools`; mount `AgentUpdatePanel` as the body of the "Agent outdated"
  reason; use `NodeRowMenu` Inline with `Only` on the certificate card and `Models` in the bar.
- **Demo**: the outdated-agent paths (the callout's list, Update N nodes, the panel's states, by hand) rest on bUnit
  tests only; the `operate` state of the demo package should show them in a browser.
- **c.css**: no rule wanted. Local layout rules are in `AgentUpdatesCallout.razor.css` (`display: contents` wrapper),
  `AgentUpdatePanel.razor.css` (steps line, command box) and `JoinCommandView.razor.css` (command box, token wrap).
- **Tests that need the other packages**: none fail. `NodesPageFullTests` is `partial` now; a package that edits it
  keeps the keyword.
- **Routes**: nothing to move; this package rebuilds no page.
