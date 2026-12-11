## 6. Operate: nodes, a node, add node, services

Items 47 to 57 of option B's `changes.md` are kept; each is named where it applies. Paths are relative to
`src/MirbadLLM.Web/Components/`.

### Nodes

1. **Nodes are rows of one table, and the ones that need you come first.** Today they are cards ordered by name
   (Pages/Nodes.razor:85-173, :515). Every node has the same five columns: node, state and what needs you, memory,
   models, actions. A tile "Need you" joins the summary, and "Memory free" is labelled as the sum of host memory
   on the nodes that report (:82).
2. **Every reason a node is not healthy is listed, each with its action** (B 54). The list joins the reasons with
   semicolons and shows the alerts in a second list (Pages/Nodes.razor:123, :401-451). In C each reason is a line
   with the control that deals with it: Update…, Services, Re-pair…, the certificate.
3. **A placed model shows its state as a word and links to the model** (FL-06). Today it is a coloured dot hidden
   from screen readers (Pages/Nodes.razor:137).
4. **Outdated agents show on arrival, and fleet-wide updates ask first** (B 55, FL-07). The list sits in a
   collapsed section, and "Update N nodes" and the "Auto-update agents" switch act at once
   (Ui/AgentUpdatesCallout.razor:17-22, :25, :40-42). The confirm lists the nodes and says each agent restarts.
5. **Approve shows once per pending node, and Re-pair has one name** (B 56, FL-08). Approve is a button and a menu
   item (Pages/Nodes.razor:158-168). The action is called "Re-pair…", "Re-pair (rekey)…", "Create rekey command"
   and "Rekey token" in different places (Ui/NodeRowMenu.razor:33, :79; Ui/JoinCommandView.razor:55, :91).
6. **The message after an action takes the tone of the outcome** (FL-09). Today it is always the green style, also
   when part of the action was refused (Pages/Nodes.razor:27-33; Pages/NodeDetail.razor:67;
   Ui/NodeServices.razor:37-42).
7. **The stamp is the age of the reading** (FL-16, D-18). The load time advances after a failed read on the list
   and on the node page, so stale figures read as fresh (Pages/Nodes.razor:244-251; Pages/NodeDetail.razor:335-351).
   C shows "read 3 s ago", and after a failed read the time of the last good reading.
8. **Add node says up front that it needs admin login** (B 48). Today the button shows and the dialog explains
   only after it opens (Pages/Nodes.razor:20-22; Ui/AddNodeDialog.razor:26-32).
9. **The row menu also offers Services and "Add model on this node".** Rotate certificate stays in the menu with
   its reason when the node is not reachable; today the item is simply missing (Ui/NodeRowMenu.razor:73).

### A node

10. **The node page starts with an object bar that holds a node switcher.** Name, state, every reason, the node
    actions, the tabs and the certificate facts stay in place on all five tabs. Today the header shows the first
    reason and "(+N more on Overview)" (Pages/NodeDetail.razor:47-49).
11. **Revoke is in the bar too, with its condition beside it.** Today it is only in the danger zone of Settings >
    General (Pages/NodeDetail.razor:59, :1599-1609). It stays there as well.
12. **"Why this node is Degraded" is the first card at every width** (FL-11), and the agent update is the body of
    the "Agent outdated" reason. Today the order below 1200 px is Agent update, Headroom, Models, Attention
    (Pages/NodeDetail.razor:700-731).
13. **Updating one agent asks first, and "Update by hand" is open when the agent cannot update itself** (B 55).
    "Update now" acts at once and both help sections are collapsed (Ui/AgentUpdatePanel.razor:93, :114-146). A
    failed update is described in words; today the raw outcome is printed (:58).
14. **Certificate expiry and fingerprint sit beside Rotate and Re-pair** (B 49, FL-14): in the bar, and on the
    certificate card with the same two buttons. Settings is one window; its four sub-tabs are gone
    (Pages/NodeDetail.razor:1571, :1441).
15. **Hardware and agent facts are shown once**, on the GPUs tab. Today the same section is on Overview and under
    Settings (Pages/NodeDetail.razor:830, :1616).
16. **The GPU table gains two columns computed from data the page already has**: the GiB a new model can get
    (free minus reserve) and the models placed on that GPU (Pages/NodeDetail.razor:955-962, :1039-1130).
17. **Unused model files is a normal destructive action** (B 51, FL-13). It opens from the "Disk for models" card
    on Overview and from the disk-low reason, checks admin login, asks with a typed node id and a red confirm, and
    ends with a result per folder and the space freed. Today it sits under Operations with plain buttons, has no
    login check and stops at "deletion submitted" (Ui/NodeStorageCleanup.razor:6-73;
    Pages/NodeDetail.razor:761-792).
18. **Operations and history use words** (B 52, B 53). Open operations show the raw kind and state, and the audit
    table hides the exact time and the actor in tooltips (Pages/NodeDetail.razor:1246-1250, :1305-1307).
19. **Clear history becomes a filter of your own view** (FL-12). Today it writes a marker that hides earlier
    lines for every admin, with nothing to say so (Pages/NodeDetail.razor:192-203, :366, :1195-1207). The filter
    says how many lines it hides and shows them again.
20. **A paused download links to the model's Settings, where its download row is** (D-11). Today the link opens
    the model's Overview (Pages/NodeDetail.razor:578-582).
21. **"Concurrent starts" is read-only and names where it is set** (FL-15, D-19). Today the field is saved and
    ignored (Pages/NodeDetail.razor:1780-1785). B kept it editable with a warning (B 50); C does not offer an
    edit that cannot take effect.
22. **An image digest is checked as it is typed** (B 50). The page has no format check for the two digest fields
    (Pages/NodeDetail.razor:1796, :1807).
23. **Save reports beside the form.** The card footer says what changed and what it affects, and the saved
    message appears in the same place. Today the message goes to the status line at the top of the page
    (Pages/NodeDetail.razor:1873).
24. **"Other addresses" is one line, separated by spaces.** The product already accepts spaces, commas and line
    breaks (Pages/NodeDetail.razor:1901); the hint says one per line.
25. **A pending node's page shows what it sent and the two decisions.** Approve… and Reject… are in the bar, the
    facts and the fingerprint fill the page, and the tabs open after approval. Today the tabs show for a pending
    node with little in them (Pages/NodeDetail.razor:1143).

### Add node

26. **Add node is a page with the three steps side by side.** Details, join command and approval are visible
    together, and the stepper says what each step decided. Today it is a three-step dialog
    (Ui/AddNodeDialog.razor:16-21).
27. **An expired token offers a new one** (B 47). Today the text says to close the dialog and start again
    (Ui/AddNodeDialog.razor:92).
28. **Reject and Withdraw token ask first** (FL-10). Both act at once in the dialog
    (Ui/AddNodeDialog.razor:79-81, :103-105).
29. **A taken node id links to the node** to re-pair it. Today the error points to a "⋯ menu" that the reader
    has to find (Ui/AddNodeDialog.razor:270).

### Services

30. **Services has one home** (B 57, FL-19). The Services page is in the Operate menu, with a node choice and one
    switch: Managed or Discovered. The node's Services tab shows the Managed table for that node and links to the
    page; it no longer repeats the Discovered list (Pages/NodeDetail.razor:1147; Ui/NodeServices.razor:133-136).
31. **One action area per row, and the spoken label matches the visible one** (FL-18). Protect, Unprotect and
    Remove sit in the name cell today, and Remove is announced as "Stop managing"
    (Ui/NodeServices.razor:296-312). C calls it "Stop managing…" for everyone.
32. **The page leads with the memory the services hold.** Five figures replace the headroom bar on this page:
    managed services, the ones that need you, RAM held, GPU memory held, and services found that are not managed
    (Ui/NodeServices.razor:44-47). The bar itself stays on the node's Overview.
