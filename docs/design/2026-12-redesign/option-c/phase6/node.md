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

State: built and tested; checks in section 6. What is left: section 5.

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

(filled in below as they were taken)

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

(see the end of this file)

## 5. What the lead must do when integrating

(see the end of this file)
