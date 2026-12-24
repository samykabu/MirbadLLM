# Phase 6, package services: Services (`/services`) and a node's Services tab

Branch `redesign/c-phase6-services`, cut from `redesign/c-phase6` at 0e44e5e (waves 1 and 2). Port 8092, container
`mirbadllm-p6-services`, image `mirbadllm-demo:p6-services`.

## 1. What the package is and its state

Done: built, tested, seen in the browser, checked.

- `Pages/Services.razor`: an option C page (`<CPage>`, `[RebuiltPage]`) whose body is `NodeServices` with its page head.
  No `Services.razor.css`: the page has no rule of its own; every layout rule is in `Ui/NodeServices.razor.css`.
- `Ui/NodeServices.razor` and `.css` draw option C only (both users are rebuilt pages; the classic branch is gone).
  - **The Services page** (`ShowNodeSelector="true"`): the head with the node choice (a `select`, "id · state" for a node
    that is not Online), "Open {node}" (the node's page), the stamp (age of the last good reading; "reading from HH:mm
    UTC · …" after a failed read); five figures (Managed, Need you, RAM they hold, GPU memory they hold, Found and not
    managed); one switch Managed · N / Discovered · N with its line beside it (what the chosen view holds, per system);
    the Managed card or the Discovered card.
  - **A node's Services tab** (`NodeId` set): the line "Services on {id} that MirbadLLM may start and stop. This is the
    node's part of Operate › Services, …" with the link to the Services page (`ObjectLinks.NodeServices`) and "Manage
    another service" (`ObjectLinks.NodeDiscovered`), then the Managed card of that node. No switch, no Discovered list,
    no figures, nothing listed by discovery.
  - **Managed card**: tools bar (Find, "N of M", "N running · X RAM and Y GPU memory in use", and on the right the group
    actions: "Tick services to restart, stop or start them together" until a row is ticked, then "N ticked",
    Restart N…, Stop N…, Start N… (each off with its reason beside it when no ticked row fits it), Untick all); the table
    (tick, Service with Protected tag, description and error, Kind · unit, State with detail, RAM GiB, GPU GiB, Uptime,
    Start at boot, Actions); the footer (protected note, "A dash: not measured", pager). A failed row is red.
  - **One action area per row**: Start… or Restart… and Stop… as buttons (spoken "Stop ComfyUI…"), then "⋯" (More
    actions for {name}) with Protect (acts at once), Unprotect… and Stop managing… (both ask). Protect is "Protect: needs
    admin login" (off, with the reason) when login is off; Unprotect and Stop managing open their dialog, which says
    login is off and keeps its confirm off with "Needs admin login: off".
  - **Discovered card**: the login-off callout above it (Start, Stop, Restart and Start at boot still work; Add, Protect,
    Unprotect and Stop managing need a signed-in admin; Admin profile); tools bar (Find, "N of M", the Kind filter as a
    `c-seg` of pressed buttons with counts, not on Windows; "N found · N managed · N system"; the list's own stamp and
    List again); the table (Service title and unit, Kind when All, State, RAM GiB, GPU GiB (a dash for a container),
    Start at boot, Manage: "Add to managed…", the Managed tag, or "System: cannot be managed · matches {rule}"); not
    managed first, then managed, then system, each in the manager's memory order; footer (the agent's problems, what the
    system services are, "Listed again every 30 s while this is open", pager).
  - **States**: loading (a `Region` skeleton), empty ("No services to manage on {node} yet", per system, next step Open
    Discovered / Find services on {id}), no match (Clear the filter), a node that can't manage services (the reason per
    system, Open {node} / Overview of {node}, and the nodes that can), the host agent missing (Linux, macOS) and the
    Windows SCM not answering (callouts with the install line and Read again), a failed reading (red callout: cause,
    the reading kept and its time, Read again).
  - **Outcomes**: one message under the head in the tone of the outcome (`services-notice`, ok / warning / failure,
    Dismiss). A refusal of a confirmed action stays in its dialog (`ConfirmDialog Action`), beside what was asked.
- `Pages/NodeDetail.razor`: only the Services tab's body (`<NodeServices NodeId="@row.Id" />`) and its comment.
- `Ui/ObjectLinks.cs`: `NodeDiscovered(nodeId)` (one new address, test in `ObjectLinksTests`).

## 2. What another package may call or rely on

- `NodeServices` parameters: `NodeId` (the node tab), `ShowNodeSelector` (the Services page), `TabQueryKey` (the query key
  of Managed / Discovered on the page, default `tab`), `TestId`. **Removed**: `ShowHeadroom` and `TabsVariant` (the bar is
  gone from this part, changes.md 6.32; the switch is always option C's segmented control). Their one user was the node
  tab, which is this package's.
- Statics kept: `IsLaunchd`, `IsScm`, `ScmOffered`, `SupportsServices`, `ChooseNode`, `UnsupportedReason`, `KindQueryKey`;
  internal `BulkEffect`, `FormatBytes`, `Uptime`; new internal `GiBCell` ("1.6", "< 0.1", "—").
- Addresses: `/services?node={id}` (`ObjectLinks.NodeServices`, used by `JobResults`, `StartJobDialog`, `NodeRowMenu`:
  unchanged), `/services?node={id}&tab=discovered` (`ObjectLinks.NodeDiscovered`), `&kind=system|containers|user`,
  `&managed-page=`, `&discovered-page=`.
- Test ids kept: `services-body`, `services-node-selector` (now the `select`), `node-option-{id}` (its `option`s),
  `services-node-link`, `services-updated`, `services-notice` (any tone now), `services-error`, `services-unsupported`,
  `services-unsupported-why`, `services-unsupported-others`, `services-switch-{id}`, `scm-unavailable`,
  `host-agent-missing(-mac)`, `host-agent-install(-mac)`, `services-tabs(-list, -tab-managed, -tab-discovered)`,
  `services-summary`, `services-loading`, `services-empty(-launchd, -scm)`, `managed-filter(-count)`, `managed-no-match`,
  `bulk-bar`, `bulk-count`, `bulk-{restart|stop|start}`, `bulk-clear`, `bulk-protected-note`, `services-table`,
  `select-all`, `select-{name}`, `service-row-{name}`, `protected-{name}`, `service-error-{name}`, `kind-{name}`,
  `state-{name}`, `uptime-{name}`, `autostart-{name}` (a switch, or a span "Fixed · …"), `restart-|stop-|start-{name}`,
  `protect-|unprotect-|remove-{name}`, `managed-pager`, `discovered-section`, `discovered-summary`, `discovered-filter(-count)`,
  `discovered-kind(-{id}, -{id}-count)`, `discovered-refresh`, `discovered-loading`, `discovered-scm-missing`,
  `discovered-agent-missing`, `discovered-problem`, `discovered-group-{kind}`, `discovered-empty-{kind}`,
  `discovered-row-{kind}-{name}`, `discovered-kind-of-{kind}-{name}`, `denied-{kind}-{name}`, `managed-{kind}-{name}`,
  `add-{kind}-{name}`, `discovered-pager`, `whitelist-login-disabled`, the dialogs `service-dialog(-effect, -risk, -input)`,
  `bulk-dialog(-effect, -list, -skipped)`, `whitelist-dialog(-effect, -display-name, -protected, -confirm,
  -login-disabled)`, `whitelist-scm-rights`, and ConfirmDialog's own `-confirm`, `-cancel`, `-why`, `-refusal`.
- New test ids: `services-page`, `services-stamp`, `services-figures`, `services-figure-{managed|need|ram|gpu|found}`,
  `services-intro`, `services-page-link`, `services-find-more`, `services-read-again`, `services-notice-dismiss`,
  `services-unsupported-node`, `services-empty-discovered`, `scm-read-again`, `host-agent-read-again`, `services-managed`,
  `ram-{name}`, `gpu-{name}`, `more-{name}`, `managed-no-match-clear`, `discovered-ram-|discovered-gpu-{kind}-{name}`,
  `discovered-stamp`, `discovered-note`, `discovered-clear`, `discovered-empty-refresh`, `whitelist-login-profile`,
  `service-dialog-autostart`.
- Gone: `memory-{name}` (two cells `ram-`/`gpu-` now), `memory-bar` (the figures), `discovered-intro(-scm, -launchd)` (the
  line beside the switch, `services-intro`), `whitelist-dialog-error` (the dialog's `whitelist-dialog-refusal`),
  `#services-title`, `#discovered-title`.

## 3. Decisions and differences from the design

1. **One part, two places.** The page head is drawn by `NodeServices` (the node choice and the stamp belong to its state);
   `Services.razor` is `<CPage>` around it.
2. **Discovery is listed once on arrival on the Services page** (a read), for "Found, not managed", and again every 30 s
   while the page is open (the existing cadence, now on both views of the page). Today it was listed only when the
   Discovered tab was opened. The node tab never lists it.
3. **The figures say what the product has.** "Need you" counts the managed services that are Failed (the product has no
   other "needs you" rule for a service). "RAM they hold" gives the host's total, free and reserve; "GPU memory they hold"
   names the biggest holder. The design's "GPU 1 has 1.4 for a model" is left out: the services carry no GPU index.
   "Found, not managed" counts the found services that are neither managed nor system and names the biggest by name.
4. **Outcomes**: one callout in the tone of the outcome under the head, with Dismiss, as on Nodes (not a toast: a toast
   leaves while the page keeps no other trace of a refused Protect or autostart change). A group action with some
   refusals closes and says which went through in the warning tone; with only refusals it stays in its dialog.
5. **Group buttons appear once a row is ticked.** Before that the bar says how to use them, so no button is off for a
   reason as plain as "nothing ticked". A ticked set that fits no Start (or no Stop) gives that button its reason.
6. **"Stop managing…" keeps today's confirmation** (no typed name; the design's dialog asks for one, the code does not).
   Protect still acts at once; Unprotect and turning a protected service's autostart off still ask for the unit name.
7. **Node names**: the page and its dialogs name the node by its display name, as today (the node's own lines use the
   id). The node choice lists "name · state".
8. **The node choice is a `select`** (design), not the four-radio segmented `NodeSelector`; that component is no longer
   drawn anywhere (its statics stay in use; phase 8 can delete its markup).
9. **"Open {node}" opens the node's Overview** (changes.md 0.2: a node's name opens the node); it opened the node's
   Services tab.
10. **Errors (XC-05)**: a `HostServiceException` is the product's own sentence (the agent's or the master's, as the node
    API words it) and is shown as the cause; anything else is logged and reads "the master hit an unexpected fault; its
    log has the details". Today the page printed `ex.Message` of any exception ("Could not read services: …").
11. **Memory columns in GiB** with the unit in the header, as the design; a few MiB read "< 0.1". The dialogs keep their
    exact figures ("1.6 GiB RAM + 38.4 GiB GPU", "136 MiB").
12. **Discovered order**: not managed first (what can be added), then managed, then system services (cov row 52). Each
    group keeps the manager's biggest-first order.
13. **The Windows install line and "Copy"**: the line is shown in the Add dialog's callout as today; no Copy button
    (the design's codebox), and the host agent's install line has none either.
14. **The node tab's count ("1 failed" on the Services tab)** is still not drawn: the tab list is the node package's,
    and it would need the node's services read on every tab. Left for the lead (section 5).
15. **The node tab does not fill the window** (its card ends after the last row): the tab pane of the node page is not
    a flex column, and that pane is the node package's.
16. **Words**: "Start at boot" is the column and the switch label; the dialogs keep the product's "autostart" in their
    titles ("Turn off autostart for X?") and messages ("Autostart for X is now on."), as today.

## 4. Coverage

"Seen" = seen in the browser on port 8092 with `DEMO_STATES=attention,operate` at 1366 dark unless said otherwise.
Tests are in `tests/MirbadLLM.UnitTests/Web/ServicesPageTests.cs` unless named otherwise.

`_src/cov/50-operate.tsv` (row = line number in the file):

| Row | What | State | How checked |
|---|---|---|---|
| 35 | Services: title and subtitle | met (subtitle is the line beside the switch) | `Renders_ManagedByDefault_…`; seen |
| 36 | Scope bar: node choice, Open {node}, stamp | met | `Services_TwoNodes_…`, `Services_WithoutANodeInTheLink_…` (NodeSelectorTests), `Page_CarriesAnUpdatedStamp_…`; seen |
| 37 | Error callout and notice after an action | met (tone of the outcome, Read again, the reading kept) | `AFailedReading_KeepsTheLastOne_…`, `Protect_ActsAtOnce_AndSaysSo`, `BulkWithOneRefusal_…`; a Start seen (green message) |
| 38 | Headroom bar → figures RAM / GPU with free and reserve | met | `Figures_LeadThePage_…`, `Services_HeadroomFollowsTheSelectedNode` (NodeSelectorTests); seen |
| 39 | "{node} can't manage services" with reason and links | met | `Services_NodeWithoutHostServiceSupport_…` (NodeSelectorTests), `…WithoutServicesScm_…` (NodesWindowsTests); seen (demo-rack, demo-dgx in calm) |
| 40 | Windows services can't be read | met (with Read again) | `Services_WindowsNodeWhoseScmIsDown_…` (NodesWindowsTests); test only (no Windows node in the demo) |
| 41 | Host agent not installed, install line | met (Linux and macOS lines, Read again; containers still listed) | `MissingAgent_ShowsInstallInstructions…`, `Services_MacNodeWhoseHostdIsDown_…`; test only |
| 42 | Tabs Managed / Discovered with counts | met (one segmented switch) | `Switch_ReadsAsLabelAndCount_…`; seen |
| 43 | Managed summary "N running · X in use" | met (RAM and GPU apart) | seen; read in the code |
| 44 | Loading line, empty state per OS | met (empty offers Discovered) | `Empty_ExplainsWhereServicesComeFrom`, `Empty_OffersDiscoveredAsTheNextStep`; loading read in the code |
| 45 | Managed filter with count | met | `ManagedFilter_ShowsALiveMatchCount_…`; seen |
| 46 | Bulk bar (Restart, Stop, Start, clear, protected note) | met | `Bulk_…`, `BulkStop_…`, `BulkRestart_…`, `BulkStart_OnlyTakesStoppedServices` (reason beside Start) |
| 47 | Managed table columns | met (RAM and GPU two columns, failed row red) | `Renders_KindsStatesMemoryAndUptime`, `Switch_…` (header), `Rows_HaveOneActionArea_…`; seen |
| 48 | Protect / Unprotect / Remove → row menu, "Stop managing…" | met | `Rows_HaveOneActionArea_…`, `Unprotect_AsksForNameAndSession_…`, `LoginOff_ProtectSaysWhyItIsOff_…`; seen by keyboard |
| 49 | Restart, Stop or Start, each asks first | met | `StopDialog_StatesTheMemoryEffect`, `StartDialog_OfAFailedService_…`, `OpeningAndCancellingEveryDialog_ChangesNothing`; Start of Ollama seen |
| 50 | Discovered: summary, intro per OS, login-off callout | met | `LoginDisabled_ExplainsAndKeepsTheDialogFromConfirming`, `Services_WindowsNodeWithScm_…`, `Services_MacNodeWithHostd_…`; seen |
| 51 | Discovered: filter, Kind filter with counts, Refresh, loading, problem lines | met (List again with the list's age) | `TabsAndKindFilter_ShowCounts`, `DiscoveredFilter_…`, `Discovered_IsPaged_…`; problem line seen (containers) |
| 52 | Discovered table, Add to managed or Managed tag | met (not managed first) | `Discovered_PutsWhatCanBeAddedFirst_…`, `DeniedRows_…`; seen |
| 53 | Service dialog: effect, autostart note, protected typed name | met | `StopDialog_…`, `ProtectedStop_…`, `ProtectedAutostartOff_…`; protected Stop seen (confirm off, "Off until the name is typed") |
| 54 | Bulk dialog: title, list, skipped, autostart note | met (title names the node) | `BulkStop_OneDialog_…` |
| 55 | Whitelist dialogs: Add (Windows line, name, Protected), Unprotect, Remove, login, typed | met | `AddDialog_…`, `AddDialog_AnonymousSession_…` (refusal in the dialog), `Services_WindowsNodeWithScm_…` (the quoted line) |
| 64 | Node tabs with counts | partly: the Services tab's "1 failed" is not drawn (decision 14); the rest is the node package's | — |
| 74 | Services tab: pending-node text | node package's (a pending node has no tabs) | — |
| 75 | Services tab: Managed table, link to Services | met | `NodeDetail_ServicesTab_ManagesThatNodesServices_ManagedOnly_…` (NodeSelectorTests); seen |
| 110 | Autostart On / Off / "Fixed · detail" | met (Fixed is words, not an off switch) | `StaticUnit_AutostartCannotBeToggled`, `AutostartSwitch_CallsTheManager` |
| 111 | Protect at once; Unprotect and autostart off ask | met | `Protect_ActsAtOnce_AndSaysSo`, `Unprotect_…`, `ProtectedAutostartOff_…` |
| 112 | Unsupported reasons per system | met | `…WithoutServicesScm_…`, `Services_MacNodeWithoutHostd_…`, `Services_NodeWithoutHostServiceSupport_…` |

Findings:

| Id | State | How checked |
|---|---|---|
| FL-16 (Services part) | met: the stamp is the reading's age; after a failed read it keeps the last good time and says "reading from …" | `AFailedReading_KeepsTheLastOne_AndItsStamp_WithReadAgain` |
| FL-18 | met | `Rows_HaveOneActionArea_…`; seen; keyboard: Enter opens the menu, Enter on Stop managing… opens its dialog, Esc returns the focus to "⋯" |
| FL-19 | met | `NodeDetail_ServicesTab_…ManagedOnly_…`; seen (node tab and page) |
| FL-09 (services notice, missed 5) | met | `Protect_ActsAtOnce_AndSaysSo` (ok), `BulkWithOneRefusal_…` (warning), `LoginOff_…`; dialogs' refusals |
| XC-01 | met (Services is in Operate's second bar; NavMap unchanged) | seen |
| XC-03 | met: Start, Stop, Restart, group actions, Unprotect, Stop managing, Add, a protected autostart off ask first; check.py opened every dialog and closed it with Esc, the states were unchanged after | `OpeningAndCancellingEveryDialog_ChangesNothing`; seen |
| XC-05 | met on these screens (decision 10) | `AFaultOfTheMaster_IsSaidInPlainWords_…`, `ARefusedAction_StaysInItsDialog_…` |
| XC-06 | met: every off control says why beside it (group buttons, dialog confirms, Protect without login, List again while listing) | check.py (0 problems); `BulkStart_…`, `LoginOff_…` |
| XC-07, XC-09 | met: figures and lists on arrival; one dialog, one table, one state badge | seen |
| XC-11 | met at 1366 and 1920 (no sideways scroll); at 400 the Managed table scrolls inside its card, as Models does | check.py |
| XC-12 | met: every state an icon and a word; the outcome is a status or alert | `Renders_KindsStatesMemoryAndUptime` |

changes.md section 6: 6 (services notice in its tone) met; 7 (stamp, Services part) met; 30 met; 31 met; 32 met.
missed.md section 6: 2 (neutral names in the messages: "system services", no Ollama/LM Studio/ComfyUI in our text; the
product's own capability text no longer names them) met; 4 (stamp on Services) met; 5 met; 27 (Protect at once,
autostart off asks only for protected, typed unit name, On/Off/Fixed) met; 28 (unsupported per system) met.

## 5. What the lead must do when integrating

- **Routes to move to `rebuilt`** in `tools/ui-check/routes.json`: `/services` (from `others`), and if wanted
  `/services?node=demo-edge` (operate), `/nodes/demo-rack?tab=services`, `/nodes/demo-old?tab=services`. The node tab
  routes already listed need no change.
- No rule wanted in `c.css`. Layout rules are in `Ui/NodeServices.razor.css`.
- **Tests outside this package's files, changed to the new markup (none deleted)**: `ShellMarkupTests` (Services left the
  list of pages still in the old frame, `/backup` took its row; new `Services_IsRebuilt_KeepsItsPlaceUnderOperate_…`),
  `NodeSelectorTests` (the Services tests: the node choice is a `select`, the node link opens the node, the node tab is
  Managed only), `NodesWindowsTests` (the Windows and macOS Services tests: the line beside the switch, the kind filter's
  buttons), `ObjectLinksTests` (`NodeDiscovered`).
- **The Services tab count** ("1 failed", cov row 64) is left out (decision 14). If wanted, the node page would read
  the node's services itself (`INodeHostServices.ForNodeAsync(id).ListAsync()`) for the tab's badge.
- `NodeSelector` (the component) is drawn nowhere now; its statics (`From`, `FromQuery`, `Resolve`, `StateSuffix`,
  `Option`) are used by this part and by the Overview.
- Not checked here: a Windows or macOS node in a browser (tests only), a real refusal of the agent in the browser, Add
  to managed / Unprotect / Stop managing driven through with `password` (the demo has login off: the dialogs say so).

## 6. Checks run

Preview on port 8092 (`mirbadllm-p6-services`), built from this branch.

| Check | State | Routes | Result |
|---|---|---|---|
| `check.py --no-others` (400, 1366, 1920, dark and light; the switch and kind filter pressed; every dialog opened and closed with Esc) | `attention,operate` | `services`, `services?node=demo-edge`, `services?node=demo-rack`, `nodes/demo-edge?tab=services`, `nodes/demo-dgx?tab=services`, `nodes/demo-old?tab=services`, `nodes/demo-rack?tab=services` | 0 problems at c9f7de6; at the final build (after the footer and Start-dialog changes) 0 on six routes, and once 7 "opened nothing" on `nodes/demo-edge?tab=services` right after the container started, the node page's own Drain… and Rotate certificate… among them (the circuit, not this part); that route then passed twice in a row |
| the same | calm fleet (at c9f7de6) | `services`, `services?node=demo-dgx`, `services?node=demo-pc`, `nodes/demo-dgx?tab=services`, `nodes/demo-pc?tab=services` | 0 problems |
| `contrast.py --no-others` | `attention,operate`; calm | the same routes | 1,276; 352 text nodes, 0 under the floor |
| `keys.py` | `attention,operate` | the shell | 186 of 186 |
| Service states after every check.py run (the screenshots: Ollama Failed, JupyterLab Stopped with autostart off, Open WebUI protected) | `attention,operate` | demo-edge | unchanged by opening and closing the dialogs |
| Start of Ollama through the page; the row menu by keyboard; a protected Stop opened and cancelled | `attention,operate` | `services?node=demo-edge` | the dialog, the green message, Ollama Running; Enter opens "⋯", Enter on Stop managing… opens its dialog, Esc closes it and the focus returns |

Heights at 1366 x 768 (KIT rule 1), demo-edge in `attention,operate`, with the attention banner (about 55 px):

| View | Height |
|---|---|
| Services, Managed | 768 (1.00x) |
| Services, Discovered (with the login-off callout) | 867 (1.13x) |
| demo-edge's Services tab | 768 (1.00x) |
| Calm fleet: Services (demo-dgx cannot manage services), demo-dgx's tab | 768 (1.00x) |

Screenshots at 1366 dark: `phase6/services-managed-1366.png`, `services-discovered-1366.png`,
`services-node-tab-1366.png` (taken at the final build). Also looked at: 400 dark (Services, Managed: the table scrolls inside
its card, the second-priority columns are hidden), 1920 light (Discovered), the calm fleet (Services and demo-dgx's tab:
"demo-dgx can't manage services").

Tests: `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` (whole project,
at 01eff43) 6,854 tests, 6,840 passed, 14 skipped, 0 failed. New in `ServicesPageTests`: 12 facts (figures, one action area
per row, login off, Protect, a refusal in its dialog, a fault in plain words, group action partly and wholly refused, a
failed reading, the empty state's next step, a failed service's Start dialog, opening and cancelling every dialog);
`ShellMarkupTests.Services_IsRebuilt_…`. Changed to the new markup, none deleted: 15 in `ServicesPageTests`, 5 in
`NodeSelectorTests`, 4 in `NodesWindowsTests`, 1 theory row in `ShellMarkupTests`, 2 in `ObjectLinksTests` (one assertion each).

Container `mirbadllm-p6-services` stopped at the end; port 8090 was not touched.
