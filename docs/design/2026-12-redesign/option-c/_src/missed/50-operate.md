## 6. Operate: nodes, a node, add node, services

Read to the end for this area: `Pages/Nodes.razor`, `Pages/NodeDetail.razor`, `Pages/Services.razor`,
`Ui/AgentUpdatesCallout.razor`, `Ui/AgentUpdatePanel.razor`, `Ui/NodeRowMenu.razor`, `Ui/NodeActions.cs`,
`Ui/NodeActionDialogs.razor`, `Ui/PendingNodeFacts.razor`, `Ui/NodeStorageCleanup.razor`, `Ui/GpuHeadroom.cs`,
`Ui/AddNodeDialog.razor`, `Ui/JoinCommandView.razor`; `Ui/NodeServices.razor` and `Ui/MemoryHeadroom.razor` for
their markup and messages. Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with
`src/`.

### Option B shows it wrongly

1. **B's GPU table has Temperature, Power and Models columns. The product has none of them.** The table is GPU,
   VRAM total, Used, Free, Reserve, Utilization (Pages/NodeDetail.razor:955-962), and the Apple row says power
   and temperature are not reported (:906-911). C keeps the product's columns and adds two it can compute from
   data on the page (`node.html#t-gpus`).
2. **B used Ollama and ComfyUI as sample services.** The product's own messages name Ollama, LM Studio and
   ComfyUI as examples (Ui/NodeServices.razor:102, :122, :910), which is where the names came from. C uses
   neutral names in the samples and "system services" in the messages (`services.html`).
3. **B's change 50 cites :1795-1808 for a digest check.** Those lines are the plain inputs; the page checks only
   the reserves and the number of starts (Pages/NodeDetail.razor:1899-1942). The check is a change C makes, shown
   as the "Invalid" state (`node.html#t-settings`).

### The review or the map names one place, the code has more

4. **The stale stamp is on the Nodes list too.** `_loadedAt` advances after a failed read there as well
   (Pages/Nodes.razor:244-251); D-18 and FL-16 name only Node detail. Shown corrected on `operate.html` (Not
   read) and `services.html`.
5. **The always-green result message is on three pages.** FL-09 names Nodes; the node page and the services
   notice use the same ready style for every outcome (Pages/NodeDetail.razor:67; Ui/NodeServices.razor:37-42).
6. **"Rekey" shows in more places than FL-08 lists**: the confirm "Create rekey command", the label "Rekey token"
   (Ui/JoinCommandView.razor:55, :91) and the CA rotation text "re-pair it (rekey)"
   (Pages/NodeDetail.razor:1512). C writes "Re-pair" in all of them (part `node-dialogs`, `node.html#t-settings`).
7. **The error on the Nodes list prints the exception text** (Pages/Nodes.razor:246). C gives the cause in plain
   words and keeps the last reading (`operate.html`, Not read).

### Not in the map

8. **Why an agent cannot be updated from the master: five fixed reasons** (not reachable, an update already
   running, no update helper yet, no bundle for its system, already on this build;
   src/MirbadLLM.Web/Api/NodeAgentUpdates.cs:40-63). The map says "blocker". Listed in
   `operate.html#dlg-update-all`; the no-helper case is the "By hand" state of `node.html#t-overview`.
9. **The automatic updater works one node at a time** (src/MirbadLLM.Web/Api/AgentFleetUpdates.cs:96), and the
   switch shows to an admin even when no agent is outdated (Ui/AgentUpdatesCallout.razor:17-22). Stated in
   `operate.html#dlg-auto-update`.
10. **The agent update panel shows only when the builds differ or an update ran**, and a failed update prints the
    raw outcome (Ui/AgentUpdatePanel.razor:58). C: the Healthy state says when the panel shows; "Rolled back" puts
    the outcome in words (`node.html#t-overview`).
11. **A pending node can be approved only after it has sent a key** (Ui/NodeActions.cs, CanApprove). C shows
    Approve… off with "Not enrolled" (`operate.html`, Other states).
12. **The check that decides whether a row gets a menu counts Approve, Reject, Drain and Revoke, not Re-pair**
    (`HasAny`, Ui/NodeRowMenu.razor:114-115). Whether a row exists where Re-pair is the only action was not
    checked. C gives every enrolled row the menu (`operate.html`).
13. **Rotate certificate is offered only when the rotation service runs and the node is serving**
    (Ui/NodeRowMenu.razor:27, :73). The item is missing otherwise, with no reason. C keeps it with the reason
    (`operate.html`, Other states).
14. **The certificate warning starts 30 days before expiry** (Pages/Nodes.razor:390). An offline node with no
    status gets the reason "The master has no live status for this node yet." (:527). Both are rows of
    `operate.html`, Other states.
15. **The node's own status (downloads, clock) is read apart, with a 5 s limit and its own error**
    (Pages/NodeDetail.razor:223, :467), and the Downloads section shows only when that read worked (:1183). Said in
    the Not read message and the Downloads footer (`node.html#t-operations`).
16. **Clock limits**: Degraded above 30 s, and above 5 min the agent refuses changes
    (Pages/NodeDetail.razor:522-542). In the "Other" reasons of `node.html#t-overview`.
17. **The models table of a node also lists a model that runs there without being placed there, and shows no
    state when the runtime has not reported** (Pages/NodeDetail.razor:1034). Footer of the Models card
    (`node.html#t-overview`).
18. **Budget and measured use can disagree, and the headroom bar then says which figure it draws**
    (Ui/MemoryHeadroom.razor:48-50, :75). Footer of the Headroom card.
19. **The history reads the last 200 audit lines, and an action without a label shows as recorded**
    (Pages/NodeDetail.razor:154, :1333-1357). Clear history shows only when there are lines, and a failed write
    prints the exception (:1195-1207). `node.html#t-operations`.
20. **Unused model files leaves out partial downloads and folders in use** (Ui/NodeStorageCleanup.razor:48), and
    has no login check. Stated in `node.html#dlg-unused`.
21. **Settings messages and rules**: "Memory reserve is required (0 for none)", a GiB number such as 8 or 4.5, a
    whole number of starts, "Nothing to save: the settings are unchanged" (Pages/NodeDetail.razor:1865-1942).
    Save sends only the changed fields. Other addresses accept spaces, commas and line breaks (:1901) while the
    hint says one per line. `node.html#t-settings`.
22. **The settings form is reset after any node action** (Pages/NodeDetail.razor:675), so an unsaved edit is
    lost when you drain or rotate. C keeps "Not saved" and the change list in the card footer; the reset itself
    is a product fix that the mock-up cannot show.
23. **Node id rules**: 1 to 40 characters, one reserved id, the id of a revoked node cannot be used again, and an
    enrolled id must be re-paired (Ui/AddNodeDialog.razor:249-273). A failed read of the node list says the master
    still refuses a taken id (:221). `add-node.html#an-details`.
24. **The wizard looks for the enrolment every 2 s and closes itself when the node was approved elsewhere**
    (Ui/AddNodeDialog.razor:164, :442-448). The token lives only while the dialog is open (:519-535).
    `add-node.html#an-approve` and the footer of step 2.
25. **macOS has one form of the join command; the prompt form shows for Linux and Windows only when the page can
    rebuild the master's line** (Ui/JoinCommandView.razor:101-104, :217-239). The Windows notes say where the
    token stays visible (:83-88). `add-node.html#an-join`.
26. **Withdraw has two outcomes**: "was withdrawn; it no longer works" and "No unused join token was left"
    (Ui/AddNodeDialog.razor:395-397). `add-node.html#dlg-withdraw`.
27. **Services rules the map leaves out**: Protect acts at once while Unprotect asks (Ui/NodeServices.razor:303,
    :1513); turning autostart off asks only for a protected service (:1585-1596); the typed confirmation is the
    unit name, not the display name (:610); autostart reads On, Off or "Fixed" with a detail (:1738-1740).
    `services.html#svc-managed` and part `svc-dialogs`.
28. **Why a node cannot manage services differs by system** (Windows agent too old or the feature off, macOS
    without the host agent, no host-service support; Ui/NodeServices.razor:904-916). `services.html`, Unsupported.
29. **The disk-low reason carries steps per system and a link to Apple's or Microsoft's guide**
    (Pages/NodeDetail.razor:761-792). C gives the short step and the cleanup action; the external link is not
    drawn (`node.html#t-overview`, Other).
