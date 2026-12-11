# Option B: functional changes

These are behaviour changes, not styling. Each one says what should change, why, and where the current
behaviour lives. Paths are under `src/MirbadLLM.Web/Components/` unless they start with `src/`. Line numbers are
from the deployed build in this worktree (`origin/main` plus one docs commit). The screens show each change in
place; [coverage.html](coverage.html) maps every current function to its new home.

Nothing here removes a function. Where the code shows two ways of doing one thing, one of them goes and the other
does the whole job.

## 1. Navigation and the shell

1. **Group the menu by goal: Overview, Serve, Evaluate, Operate, Access.** Today the rail has 12 entries in four
   groups, and seven routes cannot be reached from it at all: `/services`, `/profile`, `/almanac-publisher`,
   `/benchmark-history`, `/scenario-reviews`, `/models/install`, `/access/mcp`, `/access/tokens`
   (Layout/MainLayout.razor:68-127). In option B every route sits under one goal's sub-navigation. Profile
   moves to the account menu.
2. **Add a command palette (Ctrl K, or `/` when you are not typing).** It reaches any page, model, node or action
   by name. Today only the `g`-shortcuts exist, and they cover seven pages (wwwroot/js/shell.js:597).
3. **Add an activity panel reachable from every page.** It lists what needs the operator, what is running and what
   finished today, and gives each item its next action. Today attention is a `<details>` menu inside the status strip
   that lists models and nodes only (Layout/StatusReadout.razor:116-130). Jobs, downloads and backups appear on
   their own pages only.
4. **Stop swallowing errors in the shell.** A failed node read leaves the readouts and the rail silently empty
   (Layout/StatusReadout.razor:178-181, Layout/RailNodes.razor:58-61). The readout should show "—" with a
   "Could not read nodes: <cause>. Retry" item in the activity panel.
5. **Make the maintenance banner's Stop ask first and report failure.** Stop benchmark and Stop tuning act with no
   confirmation, and a failed cancel is not shown (Layout/MaintenanceBanner.razor:51, 135-141). Add a confirm
   that names the job and the models it restores. Then show the result.
6. **Fix the takeover dialog's literal `{DataPath}`.** The text is not interpolated
   (Layout/TakeoverBanner.razor:168-170).
7. **Use one name for the home page.** It is "Overview" in the menu, "Command Deck" in the subtitle and "Dashboard"
   on the error and not-found pages (Pages/Error.razor:10, Pages/NotFound.razor:10).
8. **The shortcuts dialog should list `a` as global.** It is global in the code but listed under "On this page"
   (Layout/MainLayout.razor:176, wwwroot/js/shell.js:760).

## 2. Overview

9. **Keep the "no metrics" reason on screen.** The readout explains why a Ready model has no figures, then closes on
   the next 5-second refresh (Pages/Dashboard.razor:856-859 against 1343-1346). The readout should stay open until
   the user closes it.
10. **Label counters with the window they actually count.** "Fleet today" shows requests served since a start date
    (Widgets/FleetStatsPanel.razor:6-11). The leaderboard note says "last 15 min" but the Req · err column counts
    since the controller started (Pages/Dashboard.razor:175, Widgets/ModelTable.razor:77-91).
11. **Keep the time-window control visible.** It disappears when there is no history (Pages/Dashboard.razor:18).
    It should stay, disabled, with "History starts after the first 5 s sample".
12. **Add Retry to the Overview error.** The callout shows a raw exception and `LoadAsync` has no caller, so there is
    no way to retry (Pages/Dashboard.razor:38-44, 603).
13. **Let the "model added" suggestion be dismissed.** It stays while `?added=` is in the URL
    (Pages/Dashboard.razor:54-67). In option B a new model lands on its own page, so the suggestion appears there.

## 3. Models

14. **Add a plain Restart action.** Today a restart is only possible through "Apply" when settings are pending
    (Ui/ModelHeader.razor:27-66). Restart gets its own fit check, like Start.
15. **Put Delete in the row menu and the header menu.** Today it is only at the bottom of Settings
    (Pages/ModelEditor.razor:1323-1338).
16. **After Save, Apply, Later or Delete, stay with the model.** All of them navigate to the Overview `/`
    (Pages/ModelEditor.razor:3246-3271, 3302-3307, 3331). A save returns to the model's own Overview tab. A delete
    returns to the models list.
17. **Show every disabled reason as text.** Start in the header gives no reason (Ui/ModelHeader.razor:34). Start
    and Stop in the list keep it in a tooltip (Pages/Models.razor:209-210). Locked wizard steps do the same
    (Pages/ModelEditor.razor:115). Chat keeps it in visually hidden text (Ui/ModelHeader.razor:64).
18. **Show the whole failure.** The list cuts the failure summary to 140 characters (Pages/Models.razor:173). The
    Overview folds the full error into `<details>` (Pages/ModelOverview.razor:40). Option B shows the cause and the
    last log lines open, with fix actions that use the numbers already computed (move, lower the context, stop the
    model that holds the memory).
19. **Give the edit form a section index and put save errors next to the field.** The edit form is one long scroll.
    Its save error renders at the top while Save sits at the bottom (Pages/ModelEditor.razor:63-80, 1313).
20. **Use one word per concept across runtimes, with the runtime flag as a hint.** Concurrency is "Max num seqs",
    "Max sequences", "Parallel slots", "Parallel requests", "Concurrent slots" and "Concurrent requests"
    (Pages/ModelEditor.razor:790, 806, 952; Pages/ModelOverview.razor:129). Context has four names.
21. **Say when changing the node resets the runtime.** It drops back to vLLM silently
    (Pages/ModelEditor.razor:2179-2196). Before a node is chosen, the runtime picker should list every runtime
    with the node that offers it (ModelEditor/RuntimePicker.razor:18-25).
22. **Start a new vLLM model from neutral defaults until a checkpoint is read.** Today it opens at 262,144 tokens,
    36 GiB and the `qwen3_coder`/`qwen3` parsers (Pages/ModelEditor.razor:3963-3974).
23. **Name the mismatch when a recipe does not fit the target.** "Select a target compatible with the imported
    recipe." names nothing (Pages/ModelEditor.razor:3068).
24. **Treat the Almanac recipe file as one more source in Add model.** Install from recipe stays the place for
    bundled recipes. Today the import block sits outside the wizard (Pages/ModelEditor.razor:92-102), and its name
    is close to the separate Install from recipe page (Pages/Models.razor:15).
25. **Give Install from recipe a result and named errors.** Today it jumps to Settings with no confirmation and shows
    raw exception text (Pages/InstallModel.razor:34, 73-77).
26. **Report a broken log stream.** Only cancellation is caught, so a dead stream stays on "Waiting for output…"
    (Pages/Logs.razor:83-99). Add search, a level filter and timestamps.
27. **Group before paging.** The list pager slices rows before the Running/Stopped grouping, so a page can hold
    half a group (Pages/Models.razor:78-99).
28. **Show the node name the same way everywhere.** Overview shows the node id and the list shows its name
    (Pages/ModelOverview.razor:100, Pages/Models.razor:129).
29. **Make the Starting note depend on the runtime.** "This usually takes 2–5 minutes" also shows for llama.cpp and
    MLX, which start in seconds (Pages/ModelOverview.razor:269).
30. **Remove hardware-specific wording from general hints.** Examples: "Folder already on the DGX"
    (Pages/ModelEditor.razor:2099), "MTP on the GB10 needs PIECEWISE; FULL crashed in cuBLAS in Phase 0" (:1148),
    "spike S1 measured 17–18 % below it" (ModelEditor/LlamaCppSection.razor:252). Name the node the user picked
    instead.

## 4. Evaluate

31. **Make Cancel on the benchmark progress panel cancel the benchmark.** On the Benchmark page the panel says
    "Cancel tuning" and does nothing, because CancelAsync cancels benchmark jobs only
    (Pages/ModelBenchmark.razor:40-42, 456; report MB-01).
32. **Say where the API is paused.** The progress panel always says "Paused (503) until it finishes", including when
    the pause is scoped to one node (Ui/JobProgressPanel.razor:51; report MB-03).
33. **Validate context windows before queueing.** A bad value reaches `int.Parse` and the raw FormatException shows
    in the status line (Pages/BenchmarkJobs.razor:198, 250).
34. **Explain an empty target list and every disabled control on the job runner** (Pages/BenchmarkJobs.razor:46-75;
    report JR-03, JR-06).
35. **Ask before cancelling remaining trials, and hide Cancel for stale jobs** (Pages/BenchmarkJobs.razor:111-114).
36. **Give a failed job its next actions.** The board shows "Outcome: Failed" in grey with no action, and "needs
    attention" folds six conditions into one word (Pages/JobResults.razor:73-82; src/MirbadLLM.Orchestration
    BenchmarkJobResults.cs:146; report EB-01 to EB-05). Option B names the failed trial, the cause, which deployments
    were restored, and offers Retry restoration, Re-run failed trials and the logs.
37. **Open the job history and trial records by default, and show the job title once**
    (Pages/JobResults.razor:31, 60, 108; report EB-04, EB-09).
38. **Put trial failure reasons in the cell, not in a tooltip** (Pages/JobResults.razor:153).
39. **Keep the comparison choice in the URL** (Pages/JobResults.razor:91).
40. **Fail loudly when a review link points at a run that is gone.** Today the page falls back to the first entry
    without saying so (Pages/ScenarioReviews.razor:82; report RV-01). The review shows the trial prompt, not the
    base prompt (:20; RV-02).
41. **Confirm "Archive" and say it archives every revision; confirm loading the example preset**
    (Pages/Scenarios.razor:22, 56, 104, 129; report SD-01).
42. **Link each library row to its own run.** All benchmark and tuning rows go to the model's saved runs
    (Pages/BenchmarkLibrary.razor:97).
43. **Use one publish panel for benchmarks and tuning runs** (Pages/SavedRuns.razor:85-111 against :134), and show
    a tuning run's metrics in its summary (:127-130).
44. **Let a paired installation re-pair or unpair, reject an empty invitation, and name pairing errors**
    (Pages/AlmanacSettings.razor:9-26).
45. **The progress panel names the model by its served name, not its id** (Ui/JobProgressPanel.razor).
46. **Tune history "View" moves focus to the result it opened** (Pages/ModelTune.razor:382, compared with
    Pages/ModelBenchmark.razor:266-276).

## 5. Operate

47. **Offer a new token when a join token expires.** "Close this dialog and add the node again" is a dead end
    (Ui/AddNodeDialog.razor:92).
48. **Say up front that adding a node needs admin login.** Today the Add node button shows, and the dialog explains
    the problem only after it opens (Pages/Nodes.razor:20-22, Ui/AddNodeDialog.razor:26-32).
49. **Put certificate actions next to the certificate.** The help text says "Both are among the node's actions at
    the top of this page" (Pages/NodeDetail.razor:1441). The add-node error points at a ⋯ menu that the detail page
    does not have (Ui/AddNodeDialog.razor:270).
50. **Warn at the field that "Concurrent starts" is saved but not applied** (Pages/NodeDetail.razor:1784), and
    check the image digest format in the browser (:1795-1808).
51. **Make storage cleanup a normal destructive action.** It should check admin login, show loading, use the
    confirm dialog and report the outcome, like the other destructive actions. Today it uses bare buttons, has no
    login check and stops at "deletion submitted" (Ui/NodeStorageCleanup.razor:7-67).
52. **Show human labels for operations and audit commands.** Raw kinds such as `agentUpdate` show, and three audit
    actions have no label (Pages/NodeDetail.razor:1246-1250, 1333-1357).
53. **Show the time and the actor in full in the audit table, not in a tooltip** (Pages/NodeDetail.razor:1305-1307).
54. **List every reason a node is not healthy, in the header and the list**
    (Pages/NodeDetail.razor:47-49; Pages/Nodes.razor:123).
55. **Show the outdated-agent list and Update N nodes without a fold** (Ui/AgentUpdatesCallout.razor:25), and
    "Update by hand" open when the agent cannot update itself (Ui/AgentUpdatePanel.razor:114-132).
56. **Show Approve once per pending node.** It is a button and also a menu item (Pages/Nodes.razor:158-164).
57. **Give Services one home per scope.** The fleet page with a node picker and the node tab use the same component.
    Option B keeps both entry points under Operate and links them (Pages/Services.razor:8-9).

## 6. Backups

58. **Make the schedule editable in the UI** (time, number kept, scheduled passphrase). Today they come only from
    configuration (src/MirbadLLM.Orchestration/Recovery/BackupDocument.cs:8-31; Pages/Backup.razor:82).
59. **Add Restore this file and Delete to each backup file.** Today a file can only be downloaded and then uploaded
    again (Pages/Backup.razor:306-307).
60. **Catch a failed Back up now and say why** (Pages/Backup.razor:1274-1286).
61. **Keep the passphrase and the file between previews.** The passphrase clears after each preview, and Choose
    another file clears the file too, so "enter the passphrase and preview again" cannot be done as written
    (Pages/Backup.razor:702, 1783, 1794).
62. **Make restore steps clickable and keep earlier choices.** Today the step indicator is static and the only way
    back resets everything (Pages/Backup.razor:1636, 1787-1797).
63. **State each restore option's effect beside it, and ask before Cancel restore**
    (Pages/Backup.razor:598, 982-1042).
64. **Show why fleet recovery and Install are disabled next to the control** (Pages/Backup.razor:495, 625, 640).
65. **Do not re-ask the SMB password on every save when it has not changed** (Pages/Backup.razor:169).

## 7. Access, Playground, account

66. **Show a message when copying fails, and visible feedback when copying a served name**
    (Pages/Connect.razor:73, 406-407; Pages/McpSetup.razor:305-306; Pages/ApiKeys.razor:384).
67. **Show where a saved token is used and warn before deleting one that is in use** (Pages/Tokens.razor:112).
    Require a value when adding a token (:236).
68. **Confirm Edit scopes and show the revoked date** (Pages/ApiKeys.razor:91-97, 332-334).
69. **Split the MCP environment snippet into bash and PowerShell** (Pages/McpSetup.razor:187-193).
70. **Playground: settings always visible; list non-chat Ready models with the reason; bound Max tokens; mark a
    stopped reply; add copy and regenerate** (Pages/Chat.razor:22-32, 44, 402-403, 496-499).
71. **Separate login errors.** Wrong password, rate limit and an expired form token share one message
    (Pages/Login.razor:21; src/MirbadLLM.Web/Program.cs:288). Profile returns a bare 400 on a bad token and has one
    message for three causes (Program.cs:319; Pages/Profile.razor:14). Check that the new passwords match in the
    browser.
72. **Give the error page actions.** `/Error` has no buttons (Pages/Error.razor:7-16).
73. **Add a token where it is picked.** The token picker in download, move and restore forms opens Access > Tokens
    in a new tab, and the new token appears only after the select gets focus again (Ui/TokenPicker.razor:3-16).
    Option B opens the Add token dialog in place and selects the new token when it is saved.
74. **Show the address on the not-found page and offer close matches.** The page says "Nothing lives at this
    address" without the address, and its button says "Go to Dashboard" while the menu calls the page Overview
    (Pages/NotFound.razor:7-11).
