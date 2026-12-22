# Phase 6, package node: a node's page (`/nodes/{Id}`)

Branch `redesign/c-phase6-node`, cut from `redesign/c-phase6` at a076812 (wave 1: demo state `operate`, actions). Port
8093, container `mirbadllm-p6-node`.

## 1. What the package is and its state

`Pages/NodeDetail.razor` rebuilt in option C (`<CPage>`, `[RebuiltPage]`), split into `NodeDetail.razor` (markup),
`NodeDetail.Data.cs` (reads, words, helpers) and `NodeDetail.Settings.cs` (the form), with `NodeDetail.razor.css`
(layout only, under `.c-nd`). `Ui/NodeStorageCleanup.razor` rebuilt as the Unused model files dialog.

- **Object bar** on every tab: the node id is the switcher (every node, "Needs you" first, then Online; All nodes, Add
  node), the display name beside it, the state badge, Draining and a running job, every reason and alert in short form,
  the stamp (the age of the reading) and "last seen" for a node that is not Online, the node actions (`NodeRowMenu`
  Inline: Drain/Undrain…, Rotate certificate…, Re-pair…, Revoke… with "also unplaces its N models"), the five tabs, and
  the facts agent, certificate expiry (date · days) and key fingerprint (head and tail; whole in the title and on the
  certificate card).
- **Overview**: "Why {id} is Degraded" (or "What needs you on {id}" for another state, "Nothing needs you on {id}" when
  nothing does) is the first card. The agent update (`AgentUpdatePanel`) is the body of the agent's reason; each health
  reason has its explanation and its action (Unused model files… for a low disk with the short steps per system and the
  system's guide, Services and GPU reserve for GPU memory used outside, "Choose {model}'s GPUs" for a placement on a GPU
  the node no longer reports); then the certificate, a failed rotation, CA rotation, draining, fencing and an unread
  agent status. Models on this node (with Add model on this node), Headroom (one bar per GPU and host RAM, the GiB a new
  model can get, the measured/budget note in the footer), Disk for models (each models root, free of total, folders,
  and Scan for unused model files…).
- **GPUs**: the GPU table with two new columns, "For a new model" (free minus reserve) and "Models here" (the models whose
  placement names that GPU, with their state); Hardware and agent once (address, other addresses, system, CPU, memory,
  GPUs, runtimes and versions, clock, agent and build, protocol, node uid).
- **Services**: `NodeServices` mounted as before (its body is the services package's, wave 3).
- **Operations**: Running now (the job panel, open operations in words with their target and stage, running time),
  Downloads on this node (paused first, "Its download row" opens the model's Settings, or says the status was not read),
  History (exact time and actor visible, action in words, the model as a link, detail and error code under the target;
  a filter of the viewer's own: All / Failed or refused, From the start / last 7 days / today, "N lines hidden by your
  filter" with "Show all N"; nothing is written).
- **Settings**, one window: General (the form in three columns; Concurrent starts read-only with where it is set;
  digests and reserves checked as typed; the footer says what changed, "Save N changes" and Discard, then the saved
  message or the refusal beside the form), Agent certificate (with Rotate certificate… and Re-pair…), CA rotation (with
  Backups), Revoke.
- **A pending node**: its own bar (Pending approval, "enrolled … ago from …", Approve… and Reject…), "the tabs open once
  the node is approved", What it sent when it enrolled (`PendingNodeFacts`) and Next.
- **States**: no monitoring, loading, not found (All nodes, Add node), a failed reading (cause in words, the last
  reading stays, "reading from HH:mm:ss", Read again).

State: done (built, tested, seen in the browser, checked). What is left for others: section 5.

## 2. What another package may call or rely on

- Route `/nodes/{Id}`; tab in the query `?tab=gpus|services|operations|settings` (Overview has none); old `?tab=models`,
  `commands`, `certificates` still open Overview, Operations, Settings. `?section=` is ignored now (no sub-tabs).
- `NodeDetail.TabFor`, `UsesAgentDetails`, `ClockText`, `ReasonHelpText`, `MeasuredAtStart`, `DownloadProgressText`,
  `VersionDetails`, `ActionText`, `ActorText`, `RuntimeKinds` are public as before; new public statics:
  `ShortReason(reason)`, `ReasonText(reason)`, `AgentStatusFailure(nodeId, ex)`, `ForNewModel(free, reserve)`,
  `OperationText(kind)`, `StageText(stage)`, `ShortFingerprint(pin)`, `DigestError(typed)`; `HistoryClearMarker`.
- Test ids kept: `page-title`, `node-state-badge`, `node-state-reason`, `node-draining`, `node-job`, `node-last-seen`,
  `node-updated`, `node-status`, `node-error`, `node-loading`, `node-not-found`, `node-unavailable`, `node-tabs(-list,
  -tab-*, -tab-*-count, -tab-settings-badge)`, `node-attention`, `node-attention-none`, `node-reasons`,
  `node-reason-help-{code}`, `node-disk-recovery`, `node-disk-guide`, `node-alert-{key}`, `node-ca-pending`,
  `node-draining-note`, `node-fencing`, `node-pending-note`, `node-agent-details-error`, `node-memory`,
  `node-memory-missing`, `node-memory-gpu-{i}(-admittable)`, `node-models(-table, -empty, -pager)`, `node-model-*`,
  `node-gpus-tab`, `node-gpus-table`, `node-gpus-empty`, `node-gpus-vulkan`, `node-gpus-unified`, `node-gpu-{i}(-util)`,
  `node-capabilities`, `node-address`, `node-os`, `node-cpu`, `node-memory-model`, `node-gpus`, `node-runtimes`,
  `node-runtime-version(s)-*`, `node-clock`, `node-agent-version`, `node-agent-build`, `node-protocol`,
  `node-services-tab`, `node-operations-tab`, `node-job-panel`, `node-ops-table`, `node-ops-empty`, `node-ops-pager`,
  `node-op-{id}`, `node-downloads`, `node-download-{folder}`, `node-download-needs-token-{folder}`, `node-commands`,
  `node-commands-unavailable`, `node-audit-table`, `node-audit-row`, `node-audit-empty`, `node-audit-error`,
  `node-audit-pager`, `node-settings`, `node-settings-form`, `node-settings-{name|labels|address|alt|reserve|gpu-i|vllm|
  vllm-digest|llama|llama-digest}`, `node-settings-save`, `node-settings-reset`, `node-settings-unavailable`,
  `node-settings-readonly`, `node-settings-starts-hint`, `node-certs(-expiry, -renewal, -pin, -pending-pin, -rotation,
  -error)`, `node-ca(-none, -stage, -progress, -error, -backups)`, `node-danger-zone`; `data-tour="node-tabs"`; the
  heading anchor `node-attention-title` (the update panel's "Health warnings" link focuses it).
- New test ids: `node-bar`, `node-switch(-menu, -{id}, -group-{attention|online}, -all, -add)`, `node-display-name`
  (was `node-id`, which held the id), `node-read-from`, `node-read-again`, `node-facts`, `node-fact-{agent|cert|key}`,
  `node-status-add-model`, `node-status-dismiss`, `node-tabs-panel`, `node-reason`, `node-reason-agent`,
  `node-reason-{unused|services|reserve|placement}`, `node-memory-{gpu-i|host}(-detail, -admittable, -track)`,
  `node-memory-mismatch`, `node-disk`, `node-disk-state`, `node-unused-open`, `node-add-model`, `node-gpu-{i}-new`,
  `node-gpu-{i}-models`, `node-ops-count`, `node-downloads-table`, `node-downloads-empty`, `node-downloads-not-read`,
  `node-download-state-{folder}`, `node-download-row-{folder}`, `node-history-{all|failed|from|hidden|show-all|nomatch}`,
  `node-settings-dirty`, `node-settings-changes`, `node-settings-result`, `node-settings-{field}-error`,
  `node-settings-save-why`, `node-cert-{rotate|rekey}-{id}`, `node-danger-revoke-{id}`, `node-pending-tabs`,
  `node-pending-facts(-card, -*)`, `node-pending-empty`, `node-pending-next`.
- Gone: `node-os-badge`, `node-runtime-chip-*` (the system and runtimes are on GPUs), `node-health-summary` (the card's
  title), `node-settings-tabs-*` (no sub-tabs), `node-settings-starts` (read-only, no input), `node-settings-error`
  (errors under their field, the refusal in `node-settings-result`), `memory-bar`/`memory-legend` (the bars are drawn
  by the page).
- `NodeStorageCleanup`: parameters `NodeId`, `Caller`, `OnDeleted`; `OpenAsync()` opens and scans. Test ids
  `node-unused(-confirm, -cancel, -close, -why, -refusal, -list, -all, -tick-{folder}, -warning, -typed, -login-off,
  -scanning, -error, -none, -result, -results, -result-{folder}, -rescan)`.

## 3. Decisions and differences from the design

1. **The Services tab count** ("1 failed") is not drawn: it needs the node's services, which only `NodeServices` reads
   (wave 3). Operations keeps its count of open operations.
2. **"Started by"** under an open operation is not drawn: `NodeOperationSummary` carries no actor. History has the actor.
3. **The switcher's groups** are "Needs you" (not Online, draining, pending, or with an alert) and "Online"; each line
   gives the GPUs, the system and the first reason. The design's "GiB for a new model" per node is left out: the list of
   nodes carries no per-node headroom figure without reading each node's history.
4. **Reasons in the bar** are the product's reasons cut to their first clause ("The models volume has 3.3 % free"), the
   master's code word removed ("placed_gpu_missing: model 'x' …" reads "x is placed on a GPU the node no longer
   reports"), plus the alerts (certificate, rotation, agent build). The product has no shorter form; nothing is invented.
5. **"Agent outdated"**: the product says "Agent from another build: update it" for an agent on another commit (the
   protocol has one version; demo notes). The update panel's first line ("Agent 1.0.0 · 4f0c2a9 → 1.0.0 · 96930c7") is
   the reason's title; the alert's words are there for a screen reader.
6. **Disk steps**: the three steps of the earlier page and the system's guide (Apple, Microsoft) are one short paragraph
   beside Unused model files…, said once when the models and cache volumes share a disk (missed 29 kept the link).
7. **Unused model files**: no "Last changed" column (the agent's folder list has no date). Opening the dialog scans (a
   read); deleting needs admin login (the confirm is off with "Needs admin login: off" and the callout) and a signed-in
   session (else a refusal in the dialog), the node id typed and the red confirm. Each folder ends Deleted with its size
   freed or Not deleted with the cause in words; "Done" closes. Folders are deleted one by one through
   `RemoteModelFolders.DeleteAsync`, as before.
8. **History**: "From" offers the start (the last 200 lines the page reads), the last 7 days and today, not a date picker.
   Lines written by the earlier page's "Clear history" are ignored: they hid lines from every admin (FL-12).
9. **Time of a history line**: `UiFormat.ShortDate` plus the seconds ("22 Dec 07:52:23"), the full time with the zone in
   the title.
10. **Settings save**: Save is a button in the card footer (the form still submits on Enter); it is off with "N fields
    need fixing" while a field is invalid. "Saved on the master; no model restarts" is said with the change list. An
    unsaved edit now survives a node action (missed 22); the form is read again from the record only when it is clean.
11. **Errors recorded by the master's services** (a certificate rotation's last error, a CA rotation step's error, an
    offline node's "Last error: …" reason) are shown as recorded, under their label, as the actions package does for the
    node API's sentences. The page's own failures (reading the node, the audit log, the agent's status, saving, scanning
    and deleting folders) are in plain words with the exception in the log (XC-05).
12. **Certificate card**: Rotate certificate… and Re-pair… sit at the top of the card body, not in its header: with admin
    login off the reasons beside them did not fit the header of a five-column card.
13. **Approve's result** links to Add model on this node (`node-status-add-model`), as the Nodes page does.
14. **Concurrent starts**: read-only "Set on the node", with `Agent:MaxConcurrentStarts` and the default; a value saved on
    the master earlier is named as not applied. The save never sends it (`Detail_Settings_NeverSendsConcurrentStarts`).

## 4. Coverage

`_src/cov/50-operate.tsv` (row = line number in the file), the rows that name `node.html`. "Seen" means seen in the
browser on port 8093 with `DEMO_STATES=attention,operate` at 1366 dark unless said otherwise; tests are in
`tests/MirbadLLM.UnitTests/Web/` (`NodesPageFullTests*.cs`, `NodesPageTests.cs`, `NodesWindowsTests.cs`,
`NodeSelectorTests.cs`).

| Row | What | Met | How checked |
|---|---|---|---|
| 19 | Node card "Open" | not this package (Nodes) | — |
| 23 | Approve dialog from the pending node's page | met | `Detail_ThePendingNodesPage_…` (opens, approves, tabs follow); seen on demo-new (opened by check.py, closed with Esc) |
| 24 | Reject dialog | met (dialog is the actions package's) | `Detail_ThePendingNodesPage_…` (Reject… in the bar); seen on demo-new |
| 25 | Drain / Undrain from the bar | met | `Detail_AnActionsResult_TakesItsTone_…`; seen opened and closed on demo-dgx, demo-edge |
| 26 | Rotate certificate from the bar and the card | met | `Detail_SettingsTab_ShowsTheAgentCertificate_…` (with its reason when it cannot run); seen opened on demo-edge |
| 27 | Re-pair from the bar and the card | met | same test (`node-rekey-*`, `node-cert-rekey-*`); off with "Needs admin login" seen (demo has no login) |
| 28 | Revoke with its condition beside it | met | `Detail_TheBar_Holds…` ("also unplaces its 2 models"); seen off with "Needs admin login" |
| 43, 45, 47, 53, 54 | Services table rows | not this package (services, wave 3); `NodeServices` is mounted unchanged | `NodeDetail_ServicesTab_ManagesThatNodesServices_…`; seen |
| 56 | Title (id, display name), back to Nodes | met: the id is the switcher, the display name beside it; the trail and the switcher's "All nodes" lead back | `Detail_HeaderCarries…`; seen |
| 57 | State badge, Draining chip, job chip | met | `Detail_HeaderCarries…`, `OnlyTheDgx_LooksClean`; seen (Degraded, Offline, Online, Pending) |
| 58 | OS badge, arch, runtime chips | met: on GPUs (Hardware and agent: System, Runtimes) and in the switcher's lines | `Detail_SettingsIsOneWindow_AndTheHardwareFactsAreOnGpus`, Windows tests; seen |
| 59 | First reason "(+N more)" | met: every reason in short form in the bar, on every tab | `Detail_TheBar_Holds…`, `ShortReason_…`; seen |
| 60 | "last seen" and live stamp | met: the stamp is the age of the reading; last seen for a node that is not Online | `Detail_AFailedReading_…`, `Detail_HeaderCarries…`; seen |
| 61 | Status after an action, error | met: an outcome callout in its tone under the bar; a failed reading in words with Read again | `Detail_AnActionsResult_TakesItsTone_…`, `Detail_AFailedReading_…`; a failed reading is bUnit only (the demo cannot fail a read) |
| 62 | Monitoring off, loading, not found | met | `Detail_UnknownOrRevokedNode_ShowsNotFound`, `List_ExplainsEmptyAndUnavailable` (list); monitoring off by reading the code (no demo state) |
| 63 | Header actions; pending: Approve and Reject | met | `Detail_ThePendingNodesPage_…`, `Detail_TheBar_Holds…`; seen |
| 64 | Tabs with counts and the CA rotation mark, kept in the address | met except the Services count (decision 1) | `OnlyTheDgx_LooksClean`, `Detail_SettingsTab_…` (badge), `Detail_AnOldSettingsSectionLink_…`; seen, every tab by address |
| 65 | Agent update panel as the body of its reason | met | `Detail_WhyItIsDegraded_IsTheFirstCard_AndTheAgentUpdateIsTheBodyOfItsReason`; seen (demo-edge: can update; demo-rack: by hand) |
| 66 | What changes | met (actions package: a link to Releases, or "no release notes") | seen ("This build carries no release notes") |
| 67 | Update by hand | met (actions package) | seen open on demo-rack |
| 68 | Headroom per GPU, admittable, legend, mismatch note, host RAM | met | `Detail_DiscreteNode_DrawsOneHeadroomBarPerGpu_OnOverview`, `Detail_HeaderCarries…`; seen |
| 69 | Models on this node | met, with Add model on this node | `Detail_AnOldModelsLink_…`, `Detail_HeaderCarries…`, measured-at-start test; seen |
| 70 | Attention: why degraded, help, disk steps, alerts, CA, draining, fencing | met, first card | `DegradedDiskWarnings…` (three systems), `Detail_FencingState_…`, `Detail_HeaderCarries…`; seen |
| 71 | At a glance | met: Hardware and agent on GPUs; the models disk on Overview | `Detail_SettingsIsOneWindow_…`; seen |
| 72 | GPUs empty states, Vulkan, unified notes | met | `ACpuOnlyNode_…`, `AVulkanNode_…`, `Detail_GpusTab_OnAMac…` |
| 73 | GPU table plus For a new model and Models here | met | `Detail_TheGpuTable_SaysWhatANewModelCanGet_…`, `Detail_GpusTab_ShowsEveryGpu…`; seen |
| 74 | Services tab: pending-node text | met: a pending node has no tabs; the bar says when they open | `Detail_PendingNode_FromTheRegistryAlone`; seen |
| 75 | Services tab: NodeServices | met (mounted as before) | `NodeDetail_ServicesTab_…`; seen |
| 76 | Running now in words | met (no "started by": decision 2) | `Detail_OperationsTab_ListsOpenOperations_…`, `Detail_PagesOpenOperations`; seen ("Model start of fake-ocr", stage Started) |
| 77 | Downloads, paused link to the model's Settings | met | `Detail_PausedDownloadOfAPlacedModel_…`, Windows test; seen empty ("The agent keeps no download right now") |
| 78 | Unused model files as a destructive dialog | met | `Detail_UnusedModelFiles_AsksForTheTypedId_…`, `…_WithoutAdminLogin_…`; seen opened (scan) and closed with Esc on demo-edge; no delete pressed in the demo |
| 79 | Recent commands: words, exact time, actor | met | `Detail_RecentCommands_…`, `Detail_History_…`; seen |
| 80 | Clear history → a filter of your own view | met | `Detail_History_IsFilteredInTheViewersOwnView_…`; seen |
| 81 | Settings sub-tabs → one window | met | `Detail_SettingsIsOneWindow_…`, `Detail_AnOldSettingsSectionLink_…`; seen |
| 82 | No record / no admin service | met | read in the code (empty states with next steps); "no admin service" seen in `NodesPageTests` renders (no admin registered) |
| 83 | Display name, labels, address, other addresses (one line) | met | `Detail_Settings_SavesEveryFieldAsBefore_…` (written on the old page first) |
| 84 | Reserves with unit, GPU reserve hint | met | same; seen |
| 85 | Concurrent starts read-only | met | `Detail_Settings_NeverSendsConcurrentStarts`; seen |
| 86 | Images and digests, checked as typed | met | `Detail_SettingsTab_PatchesOnlyTheChangedFields_…`, `DigestError_…` |
| 87 | Error, Save / Discard in the footer, saved message there | met | `Detail_SettingsTab_PatchesOnlyTheChangedFields_…` (changes list, Save N changes, result beside the form) |
| 88 | Revoke in Settings and in the bar | met | `Detail_TheBar_Holds…`; seen |
| 89 | Agent certificate with Rotate and Re-pair; facts in the bar | met | `Detail_SettingsTab_ShowsTheAgentCertificate_…`; seen |
| 90 | CA rotation with Backups | met | same test; seen ("None running") |
| 91 | Hardware and agent once on GPUs | met | `Detail_SettingsIsOneWindow_…` |
| 93 | Approve off "Not enrolled" | met (actions' `NodeRowMenu`), the pending page says why | `Detail_PendingNode_FromTheRegistryAlone` (empty facts) |
| 94 | Certificate warning 30 days | met: a reason line with "Certificate in Settings" | read in the code (`Nodes.Alerts`); not in the demo (demo notes) |
| 96 | Reasons an agent cannot be updated | met (actions' panel) | seen (demo-rack, no helper) |
| 98 | Reason help texts and clock limits | met | Windows tests (`node-reason-help-*`), `ClockAndReasonTexts` |
| 99 | The agent's own status read apart, 5 s, own error | met, in words | `Detail_AgentStatusUnreadable_SaysSo_…`, `Detail_DoesNotWaitForTheAgentStatusRead_…` |
| 100 | Old tab names in the address | met | `Detail_OldTabLinks_…`, `Detail_AnOldCertificatesLink_…` |
| 101 | 200 audit lines; unknown actions as recorded | met | read in the code (`AuditLines`, `ActionText` default) |
| 102 | Actor forms | met | `Detail_RecentCommands_…`, `Detail_History_…` ("API 192.0.2.7") |
| 103 | Validation messages, Nothing to save | met | `Detail_SettingsTab_PatchesOnlyTheChangedFields_…` |
| 104 | CA stage and per-node progress texts, "re-pair it" | met ("re-pair it", no "(rekey)") | `Detail_SettingsTab_ShowsTheAgentCertificate_…` |
| 105 | Unused files leave out partial downloads | met, said above the list | read in the code; `Detail_UnusedModelFiles_…` (a folder a model uses is left out) |
| 110 | Autostart text | not this package (services) | — |

Findings (`_src/findings/50-operate.tsv` and `00-cross.tsv`, the rows that name node.html):

| Id | Met | How checked |
|---|---|---|
| FL-08 | met on this page: "Re-pair…" everywhere, Approve once | seen; `Detail_ThePendingNodesPage_…` |
| FL-11 | met | `Detail_WhyItIsDegraded_IsTheFirstCard_…`; seen at 1366, 1920 and 400 (first card) |
| FL-12 | met | `Detail_History_…` |
| FL-13 | met | `Detail_UnusedModelFiles_*` |
| FL-14 | met | `Detail_TheBar_Holds…`, `Detail_SettingsTab_ShowsTheAgentCertificate_…`, `Detail_SettingsIsOneWindow_…` |
| FL-15 | met | `Detail_Settings_NeverSendsConcurrentStarts` |
| FL-16 | met on this page | `Detail_AFailedReading_KeepsTheLastFigures_AndTheStampKeepsTheirTime` (bUnit only) |
| FL-17 | met: hardware is a key-value list, a figure and its unit joined by a no-break space | read in the markup; Windows test ("RTX 5060 Ti 16.0 GiB") |
| FL-18, FL-19 | not this package (services); the tab mounts the table | — |
| D-11 | met | `Detail_PausedDownloadOfAPlacedModel_…` |
| D-18 | met on this page | `Detail_AFailedReading_…` |
| D-19 | met | `Detail_Settings_NeverSendsConcurrentStarts` |
| XC-02 | met on this page: a model name opens its Overview | `Detail_HeaderCarries…` |
| XC-03 | met: every node action asks first; the cleanup asks with a typed id; the history filter acts on the view only | tests above; check.py opened every dialog on the node routes and closed it with Esc; `/api/nodes` flags were the same before and after |
| XC-05 | met for what the page itself says (decision 11 for recorded errors) | `Detail_AFailedReading_…`, `Detail_AgentStatusUnreadable_…`, `Detail_UnusedModelFiles_…` (an agent error stays in the log) |
| XC-06 | met on this page: every control that is off says why | check.py (dead) on the node routes: no problem of this page's own |
| XC-07 | met on this page except "Update by hand" when the agent can update itself (a `<details>` of the actions package) | seen |
| XC-09 | met: the parts of option C, one date format (seconds added for history) | read |
| XC-11 | met: no sideways scroll in a card at 1366 and 1920 | check.py (wide) |

changes.md section 6: 6 met (node page), 7 met (node page), 10 to 25 met; 13 is the actions package's panel (Update by
hand is open when the agent cannot update itself, seen on demo-rack).

missed.md section 6: 1 met (product's columns + two computed), 3 met (digest check), 4 not this package (Nodes), 5 met
(node page), 6 met ("re-pair it"), 8 met (panel), 10 met (panel), 13 met (bar and card keep Rotate with its reason), 14
met (the 30-day warning is a reason line), 15 met (Downloads says when the status was not read), 16 met (clock limits in
the help and the clock line), 17 met (Models footer), 18 met (Headroom footer note), 19 met (200 lines, unknown actions as
recorded; the filter shows whenever there are lines), 20 met (stated in the dialog; login checked), 21 met (messages and
one-line other addresses), 22 met (an unsaved edit survives a node action), 29 met (short steps, the system's guide kept).

## 5. What the lead must do when integrating

- **check.py on the node routes reports only the Services tab's problems**, all in `NodeServices` (services package,
  wave 3): bulk Restart / Stop / Start disabled without a visible reason, and "No services to manage" without a next step
  (demo-old). Every node route is clean otherwise (section 6).
- **Routes to move to `rebuilt`**: `/nodes/demo-dgx`, `/nodes/demo-new`, `/nodes/demo-old` (`attention`),
  `/nodes/demo-edge`, `/nodes/demo-rack` (`operate`), and if wanted the tab addresses `?tab=gpus|services|operations|settings`.
- **One change in the actions package's `NodeRowMenu.razor`**: `aria-haspopup="dialog"` only on a button that is on. An
  off button with the hook made check.py try to open it ("opener could not be pressed").
- **`Ui/MemoryHeadroom.razor`**: `BarMath` and `Disagreement` became `internal` (no behaviour change) so the page draws its
  bars with option C's `c-bars` from the same arithmetic and notes. `MemoryHeadroom` itself is unchanged for its other
  users (`NodeGroup`, `NodeServices`).
- **`NodesPageFullTests` gained two partial files** (`.SettingsParity.cs`, `.NodeDetailC.cs`); the Nodes package edits the
  same class. The edits in `NodesPageFullTests.cs` itself are in the "Detail" tests only.
- **c.css**: no rule wanted. Layout rules are in `NodeDetail.razor.css`.
- **Not checked alone**: a node with a running benchmark or tuning job, a CA rotation in progress, a certificate under
  30 days, a failed rotation, a Mac or Windows node in the demo, a download in progress, a real delete of model folders
  (the demo has no unused folder; the delete path is bUnit only), an update that runs (needs `password`).

## 6. Checks run

Preview on port 8093 (`mirbadllm-p6-node`), built from this branch. Routes as `check.py --only` takes them; the tab
addresses were checked as routes of their own besides check.py pressing every tab.

| Check | State | Routes | Result |
|---|---|---|---|
| `check.py --no-others` (400, 1366, 1920, dark and light, every tab pressed, every dialog opened and closed with Esc) | `attention,operate` | demo-dgx, demo-edge, demo-rack, demo-new, demo-old, demo-edge `?tab=gpus|services|operations|settings` | 16 problems, all in the Services tab's `NodeServices` (section 5); none of this page's own |
| the same | calm fleet | demo-dgx, demo-pc, demo-dgx's four tab addresses, `nodes/nope` | 0 problems |
| `contrast.py --no-others` | `attention,operate` | the nine above | 2,128 text nodes, 0 under the floor |
| the same | calm | the seven above | 998 text nodes, 0 under the floor |
| `keys.py` | `attention,operate`; calm | the shell | 186 of 186; 186 of 186 |
| `/api/nodes` draining / approved / revoked flags before and after every check.py run | both | every node | unchanged |

Heights at 1366 x 768 (KIT rule 1), demo-edge in `attention,operate`, which shows the attention banner of `demo-old`
(about 55 px) above the page:

| Tab | Height | |
|---|---|---|
| Overview | 1,110 (1.45x) | over 1.25x: three health reasons, the agent update with its button and "Update by hand", the disk explanation and steps, and a bar whose reasons take three lines. Nothing is folded away to get under; on demo-rack (one reason) it is 893 (1.16x), on demo-dgx 768 |
| GPUs | 825 (1.07x) | |
| Services | 980 (1.28x) | `NodeServices`, wave 3 |
| Operations | 830 (1.08x) | |
| Settings | 923 (1.20x) | |
| A pending node (demo-new) | 768 (1.00x) | |

Calm fleet, demo-dgx: 768 on every tab, Settings 801 (1.04x).

Screenshots at 1366 dark (full page): `phase6/node-overview-1366.png`, `node-gpus-1366.png`, `node-services-1366.png`,
`node-operations-1366.png`, `node-settings-1366.png` (demo-edge), `node-pending-1366.png` (demo-new). No token or join
command is on them. Also looked at: 400 light (Overview, Settings), demo-rack, demo-old at 1366 dark.

Tests: `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` (whole
project) 6,832 tests, 6,818 passed, 14 skipped, 0 failed. New: `NodesPageFullTests.SettingsParity.cs` (2; the parity test
was written and passed on the old page first, e129c09), `NodesPageFullTests.NodeDetailC.cs` (9 facts, 2 theories with 10
cases). Changed to the new markup, none deleted: 9 Detail tests in `NodesPageFullTests.cs`, 6 in `NodesPageTests.cs`
(the two settings sub-tab tests became "Settings is one window" and "an old section link opens Settings"), 8 in
`NodesWindowsTests.cs`, 1 in `NodeSelectorTests.cs`.
