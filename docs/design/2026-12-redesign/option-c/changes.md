# Option C: functional changes

These are changes of behaviour, not of styling. Each one says what changes, why, and where the current behaviour
lives in the code. Paths are relative to `src/MirbadLLM.Web/` unless they start with `src/`. Line numbers are from
the deployed build in this worktree (`origin/main` plus one docs commit). The screens show each change in place.
[coverage.html](coverage.html) maps every current function to its place in option C, and
[findings.html](findings.html) maps every review finding and functional defect to the screen that resolves it.

No function, field or figure is removed. Option C keeps the functional changes of option B's `changes.md` unless a
section below says otherwise, and adds the ones the review's 27 functional defects need. The sections follow the
seven build areas; a change that applies to every screen is in the first section.

## 0. Rules that apply to every screen

1. **One navigation, always on screen.** Five goals in the top bar (Overview, Serve, Evaluate, Operate, Access) and
   the goal's pages in a second bar under it. Every route has one place; the current page is marked in both bars
   and written at the right end of the second bar. Today 8 screens have no place in the menu
   (Components/Layout/MainLayout.razor:76-111; review XC-01).
2. **One destination per kind of link.** A model name opens the model's Overview, a node name opens the node, a
   job opens its Evidence Board, a run opens that run. Today a model link opens Overview from three pages and
   Settings from two (review XC-02).
3. **One confirmation rule.** An action asks first when it stops serving, restarts a model or an agent, deletes,
   publishes, withdraws, revokes, cancels a job, or changes what other admins see. The dialog names the object and
   the consequence. Today Stop model, Update N nodes, Clear history, Delete selected files, Publish, Withdraw,
   Archive, New chat and Cancel restore act on the first click (review XC-03).
4. **Every action reports its outcome where the user is**, and the user stays on the object. Today several pages
   write the result at the top of a long form or navigate away without a message (review XC-04).
5. **A disabled control states what enables it, next to it**, as text. Today the reason is missing, in a tooltip or
   in visually hidden text (review XC-06). The option C check script fails any disabled control without a visible
   reason.
6. **One definition of each count.** Ready, Starting, Failed and Stopped are computed once and used by the top bar,
   the Overview and the Models list; Failed is never counted as Stopped (review XC-10, D-05, D-16).
7. **No sideways scrolling inside a card at 1366 px and wider, and no dropped columns.** Tables carry the unit in
   the column header and use short cell text; on a phone, second-priority columns are left to the object's own page
   (review XC-11, MB-02).
8. **Shared classes live in the shared stylesheet.** A component never relies on another component's scoped CSS
   (review XC-13, D-12, D-13).

## 1. Shell, Overview, system messages, sign-in, profile and error pages

Items 1 to 13 and 71, 72 and 74 of option B's `changes.md` are kept; each is named where it applies. Paths are
relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or `Program.cs`
(`src/MirbadLLM.Web/Program.cs`).

### The shell

1. **The menu is five goals in the top bar with the goal's pages in a second bar** (B 1). The side rail and its
   drawer go (Layout/MainLayout.razor:68-127). Both bars stay at the top of every page. Under 640 px the goals are
   a second row of the top bar with their names and counts, so Operate is on it (SH-08); today the phone bar has
   Overview, Models, Playground and Menu (:143-148). From 640 to 1,000 px the goals show as icons with counts
   and keep their names for screen readers.
2. **One count says what needs the operator, and it opens the list** (B 3, SH-03, SH-05). Today the number is a
   `<details>` menu of models and nodes (Layout/StatusReadout.razor:116-130), the rail badge on Overview shows
   the same number or the fleet tok/s (Layout/RailCounts.razor:6-16), and a node problem is a separate chip
   (Layout/StatusReadout.razor:35-48). In C the Activity button carries the count and opens a panel that names
   each item with its cause and its button. The node chips fold into that count and into the Operate count.
3. **The count covers more than models and nodes.** Today a node waiting for approval and a job that needs
   recovery are not counted, and a model that is Starting is (Ui/AttentionItems.cs:16-34). In C the pending node
   and the job are counted, and a model that is only Starting is listed under Running. For the sample fleet the
   product would say 3; C says 4.
4. **Ready is counted one way** (D-16). The status bar counts models that have a KPI reading
   (Layout/StatusReadout.razor:160) and the rail counts models in the Ready state (Layout/RailCounts.razor:50).
   C uses the Ready state in the top bar, on Overview and on Models.
5. **Every status chip is a link and says what to do** (SH-06, SH-10, SH-11, D-14, D-15). "Admin login is off"
   opens Admin profile; today it is text with a tooltip (Layout/MainLayout.razor:30-33). "/v1 open" follows the
   live key count; today it is computed once (:209-216). The paused chip opens the job, and Restore for a
   restore; today a restore builds `models//benchmark` (Layout/StatusReadout.razor:81-87).
6. **Tour, shortcuts and What's new have one entry point, the Help menu** (SH-07). Today the tour and the
   shortcuts each have a status bar button and a rail foot button (Layout/MainLayout.razor:46-53, :114-124).
   The version card of the rail foot becomes "What's new in v1.0.0" and Releases in the same menu.
7. **The account has a label.** The person icon (Layout/MainLayout.razor:59) becomes a button that reads "admin"
   from 1,360 px and is named "Account: admin" at every width. Its menu holds Admin profile and Sign out (AC-13).
8. **Find opens with Ctrl K, and with `/` on a page that has no filter** (B 2). Where a page has a filter, `/`
   keeps its present meaning and focuses it (Layout/MainLayout.razor:151-192).
9. **Shortcuts: two keys move, four are new** (B 8, SH-15). `a` and `n` are listed under Anywhere because they
   work on every page (wwwroot/js/shell.js:760-762). New: `g o` for Overview (`g d` still works), `g e` for
   Evaluate, Ctrl K, and `.` for Activity. `n` asks first when a chat is open.
10. **The tour does not start by itself and never covers a banner** (SH-01, SH-02). Today it opens 900 ms after
    the first visit to `/` (wwwroot/js/tour.js:316-320). In C it starts from Help or from the first-run card on
    Overview, waits while a banner needs action, and its nine steps follow the five goals.
11. **The top bar gives up content before it scrolls.** The fleet readouts leave the bar under 1,240 px, the
    search label under 1,760 px, the goal names under 1,000 px. The same figures are the first tiles of Overview.

### System messages

12. **The recovery banner has a button to Restore and its own styles** (SH-14, D-13). Today it names the Restore
    tab without a link and borrows the takeover banner's classes (Layout/RecoveryBanner.razor:9-13, :19). The
    notice that stays on every page, "the option is still set", becomes a status line; today both are alerts.
13. **Stop in the pause banner asks first and shows a refusal** (B 5). Today it cancels at once
    (Layout/MaintenanceBanner.razor:51-55, :135-141). The restore notice gets a button to Restore, where a
    restore is stopped.
14. **What's new holds six lines in total** (SH-12). Today the limit of six applies to each group
    (Layout/WhatsNew.razor:17). Help reopens the notice after Got it.
15. **Every dead end of the reconnect dialog offers Reload page.** Today two messages say "Retry, or reload the
    page" and offer only Retry or Resume (Layout/ReconnectModal.razor:17-43). The countdown state gets Try now.
16. **The page error bar has a second way out.** Reload and Dismiss today (Layout/MainLayout.razor:198-203);
    C adds Overview, and Dismiss says the page still needs a reload.
17. **The takeover dialog prints the real folder** (B 6) in place of the literal `{DataPath}/takeover`
    (Layout/TakeoverBanner.razor:168-170).

### Overview

18. **Each request figure says what it counts, and each shows once** (B 10, FL-02). The tile "Failed requests"
    counts the selected window; today the tile is the router's count since the master started
    (Pages/Dashboard.razor:454-458). That figure moves to Fleet totals, next to "Served since 3 Nov". The
    Leaderboard column says "since start". Error budget shows in Service level only; today it is also in Fleet
    today (Widgets/FleetStatsPanel.razor:24-26).
19. **"Fleet today" is called Fleet totals** (B 10), because only Tokens is of today
    (Widgets/FleetStatsPanel.razor:6-16). The card says it never follows the scope.
20. **Availability says what it divides by.** The bar reads "Ready of not Stopped: 3 / 5"
    (Pages/Dashboard.razor:775, :881).
21. **The node scope is one control, and everything follows it** (FL-20). A segmented control replaces the row of
    cards (Widgets/NodeScopeRail.razor:9-35) and includes the node that waits for approval. The KPI strip, Needs
    you, the Leaderboard, Signal, Nodes and Service level follow it; today "Ready of N models" stays fleet-wide
    (Pages/Dashboard.razor:187, :210).
22. **What needs the operator is a card on the page.** It is the same list as the Activity panel, scoped with the
    page, each item with its button.
23. **Models that are not running are always listed, each with its action** (FL-04). Today they are behind a fold
    with no link and no action (Widgets/ModelTable.razor:98-127). Failed has Fix, Starting has Logs, Stopped has
    Start, which shows the fit check first.
    Revised by the owner on 24 Dec 2026 (phase 9, Overview V3): failed, starting, paused and start-blocked rows
    are always shown; the ordinary stopped models sit in a closed, counted section ("10 stopped · 9 start on
    request · Show") at the end of the Models card, opened with one action, each row keeping its link, Start and
    the fit check. The owner said yes to this form of FL-04.
24. **The readout is a side panel opened by a button** (FL-05, B 9). The "Select a model" panel goes
    (Pages/Dashboard.razor:1339-1351). The note that says why a Ready model has no metrics stays until the panel
    is closed; today the next refresh closes it (:856-859).
25. **The Leaderboard is sorted with a select in the card head.** Today each column header is a sort button
    (Widgets/ModelTable.razor:24-25). The keys are the same.
26. **A node row names its models' failures** (FL-22): "1 Ready of 2 · 1 failed", with a link. Today the row
    counts "stopped models" as all minus Ready (Pages/Dashboard.razor:210).
27. **A node's history opens in the Nodes card when the node is scoped.** Today it is a collapsed section under
    the node panels (Pages/Dashboard.razor:1562-1617).
28. **An empty fleet leads with the next step** (FL-03). Today the tiles, Signal and Fleet today render first
    (Pages/Dashboard.razor:76-166).
29. **A failed reading keeps the last one and offers Read again** (B 12). The notice names what was not read and
    the stamp gives the age. Today the callout shows the exception and there is no retry
    (Pages/Dashboard.razor:38-44).
30. **The time window stays visible without history, switched off** (B 11), and the notice says why
    (Pages/Dashboard.razor:18).
31. **The "model added" notice can be dismissed** (B 13; Pages/Dashboard.razor:54-67).
32. **The streak chips fold into figures that already exist.** "Zero-error streak" is the note of Service level,
    crash-free is in Fleet totals, Ready is the first tile (Pages/Dashboard.razor:887-902).

### Sign in, Admin profile, Error, Not found

33. **Sign in has one state per cause** (B 71, AC-12): wrong password under the field; too many tries with the
    time left; an expired form with Reload; signed out, with the address you return to; password changed. During
    the pause and with a stale form the button is off and says why. Today the rate limit answers with a text page
    and an expired form reads as a wrong password (Program.cs:159-171, :286-289).
34. **"Forgot the password?" is on Sign in.** Today the steps are only on Admin profile
    (Pages/Profile.razor:23).
35. **Admin profile prints each refusal on its field** (B 71, AC-13): wrong current password, too short, same as
    the current one, no match. The match is checked before anything is sent. The rate limit and an expired form
    show on the page; today they are a bare 429 and 400 (Program.cs:319, :326).
36. **Changing the password asks first**, because it ends every session
    (src/MirbadLLM.Web/SessionCookieValidation.cs:40). Sign in then says the password was changed.
37. **Admin profile says what the account is.** One account, what it is needed for, how it appears in the audit
    log (Program.cs:301-305), the limit on tries. It has a Sign out button.
38. **The Error page has ways out** (B 72, SH-13): Reload, Overview, Activity, Back, the object of the failed
    address and Find, and the request ID with Copy. Today it has no button or link (Pages/Error.razor:6-16).
39. **Not found shows the address, the closest names and the old addresses that still work** (B 74, OP-10). Both
    pages say Overview (B 7).

## 2. Serve: models, a model, logs, install from recipe, Playground

Items 14 to 18 and 25 to 29 of option B's `changes.md`, and its item 70, are kept; each is named where it applies.
Items 19 to 24 and 30 belong to the model editor (area 25). Paths are relative to `src/MirbadLLM.Web/Components/`
unless they start with `src/`.

### Models

1. **A Failed model has its own group, first in the list.** Today the table has two groups and a Failed model is
   filed and counted under Stopped (Pages/Models.razor:97-104; Ui/NodeGroupView.cs:29; D-05). The list has
   "Needs attention", Running and Stopped, and a tile Failed.
2. **Groups are built before paging and never split** (B 27; D-07). Today rows are paged first and the group
   headers count all pages (Pages/Models.razor:78-104).
3. **The groups are always open.** The collapse buttons of the group headers (Pages/Models.razor:103) are not
   carried over: the find box, the node filter and the tags already shorten the list.
4. **One detail surface for a model.** A row click opens a drawer today and the name opens Overview
   (Pages/Models.razor:111, :116, :272-311). The drawer is not carried over; its figures and actions are on the
   model's Overview. A row is no longer a button.
5. **When the live state cannot be read, rows read "Unknown" and Start is off** (D-06). Today every model reads
   Stopped and offers Start (LiveDataService.cs:335-347; Pages/Models.razor:207). The page shows the last good
   reading and a "Read again" button.
6. **Each count is printed once** (D-08). The node filter prints each count twice (Ui/NodeFilter.razor:20-22) and
   the model count appears beside the find box and beside the tags (Pages/Models.razor:61; Ui/TagFilter.razor).
7. **The failure cause is not cut** (B 18). The list cuts it to 140 characters (Pages/Models.razor:173). The failed
   row shows the whole cause across the figure columns, with a Fix button that opens the fixes on the model.
8. **Failed requests have a column of their own, shown for every model.** Today "N% failed" appears under Requests
   only above 5 %, with the count in a tooltip (Pages/Models.razor:202). The value changes colour above 5 %.
9. **Stop, Restart, Apply and Delete ask first; Start shows its fit check first.** Stop acts on the first click
   today (Pages/Models.razor:221-226). The Stop dialog names the requests in flight, the memory it frees and how
   long a start takes.
10. **A plain Restart, in the row menu and the model header** (B 14). Today a restart exists only as Apply when
    settings wait (Ui/ModelHeader.razor:93-99). Restart has the same fit check as Start.
11. **Delete in the row menu and the header menu** (B 15), off with its reason while the model runs. Today it is
    only at the bottom of Settings (Pages/ModelEditor.razor:1323-1338).
12. **Every reason for a control that is off is text beside it** (B 17). Today the list keeps it in a tooltip
    (Pages/Models.razor:209-210, :221-222), the header's Start gives none (Ui/ModelHeader.razor:27-36) and Chat
    hides it from sighted users (:64).
13. **The header of Models holds actions on models only.** "Scenario designer" and "Model benchmarks"
    (Pages/Models.razor:16-17) are pages of the Evaluate goal.
14. **The row menu of an embedding model offers the Connect snippet in place of Chat.** Today it offers Chat, and
    the Playground then picks another model (Pages/Models.razor:234; D-01).

### A model (Overview, header, the failed model)

15. **Stay with the model** (B 16). Apply, Later, Restart and Stop report on the model's page; Delete returns to the
    list. Today several of them navigate to the Overview `/` (Pages/ModelEditor.razor:3246-3271, :3302-3307, :3331).
16. **After "Restart now" the Apply dialog shows what was sent and turns Later and Restart now off** (D-17).
    Today both stay active and Later reports a deferral while the restart goes on (Ui/ApplyChangesDialog.razor:191,
    :248). Move and Unplace follow the same rule. A refusal (a job, memory, no answer from the node) is a state of
    the dialog.
17. **A loading state.** Nothing renders until the model is read (Pages/ModelOverview.razor:23).
18. **The Starting note depends on the runtime** (B 29) and gives the time of the model's last start. Today "This
    usually takes 2–5 minutes" shows for every runtime (Pages/ModelOverview.razor:269).
19. **Capabilities use four words: Works, Failed, Not offered, Not checked.** Today the raw state names are
    printed (Unverified, Supported, Failed, Unavailable; Ui/ModelCapabilityPanel.razor:15) and a task the model
    never claimed reads as a failure. A task the model is not tagged for reads "Not offered". The row also says
    who ran the check (the automatic check with its attempt, or the button).
20. **One Check… menu in place of seven buttons**, off with "Start the model to check" when the model is not Ready
    (Ui/ModelCapabilityPanel.razor:29-39).
21. **The GPUs line is taken from the node's report and says so.** Today a placement without GPU ids always reads
    "All (unified memory)" (Pages/ModelOverview.razor:276-289).
22. **Live figures gain First token and Failed, and the chart window can be 5, 15 or 60 minutes.** Today the
    Overview has three figures and the drawer has a 3 minute chart (Pages/ModelOverview.razor:56-70;
    Pages/Models.razor:272-311). The Dashboard already reads the time to first token for the fleet (Pages/Dashboard.razor:85).
23. **A stalled or slow model has Restart and Log beside its notice**, on the model and on its row. Today the
    notice is a line of text with a link to the log, and its advice is "Stop and start it"
    (src/MirbadLLM.Orchestration/ModelProgress.cs:59-65; Pages/ModelOverview.razor:48-54; Pages/Models.razor:177-180).
24. **The model's last benchmark links to its scenario jobs and saved runs.** Today the panel links to the
    Benchmark tab only (Pages/ModelOverview.razor:140-165).
25. **The whole failure is on the model's page, with ways to fix it** (B 18). Today the cause is a summary and the
    full error is folded into a disclosure (Pages/ModelOverview.razor:34-47). The failed model shows the cause
    with its numbers, a table of fixes with the memory each one leaves free or short (move, close other programs,
    another GPU, stop a model, lower the context, start as it is) and the last log lines, open.
26. **A queued start says what it waits for and can be cancelled on the page** (Ui/ModelHeader.razor:40). The
    reason is new: starts on one node run one after the other.
27. **The node is named by its id everywhere** (B 28). Today the Overview shows the id and the list shows the name
    (Pages/ModelOverview.razor:100; Pages/Models.razor:129).

### Logs

28. **A lost or ended stream is reported** (B 26; D-09). Only cancellation is caught today, so a dead stream stays
    on "Waiting for output…" (Pages/Logs.razor:83-99). The page shows when and why the stream stopped, keeps the
    lines, retries and offers Reconnect. After 30 s with no line it says "No output yet" with the likely reasons.
29. **Search, a level filter, Pause, Wrap, Timestamps and Jump to end** (B 26). Today the page has Follow and
    Download (Pages/Logs.razor:22-34). Pause holds the view while the stream stays open.
30. **The wording names the runtime and the node.** "The last 200 lines of ss-<id>" and "its container log"
    (Pages/Logs.razor:14, :27) assume a container; MLX and llama.cpp models can run as processes.
31. **Download says what it holds** (the lines on the page) and is off, with the reason, while there are none
    (Pages/Logs.razor:30).

### Install from recipe

32. **The page stays and shows the install** (B 25). Today it navigates to Settings right after the request
    (Pages/InstallModel.razor:73). The plan becomes a list of steps with progress, then a result with "Open the
    model" and "Start".
33. **Named errors** (B 25). Today the exception text is printed (Pages/InstallModel.razor:34, :75-77). The page
    names three cases: the node's inventory could not be read, the model already exists, a step failed.
34. **The recipe's contents are shown before a node is chosen**: model, runtime and image, platform, checkpoints
    with sizes, budget, tags (src/MirbadLLM.Orchestration/Recipes/InstallRecipe.cs:8-9).
35. **Requirements are a table with a verdict**, and the row that does not block (Serving memory "Busy") is marked
    as a note. Today they are a plain list (ModelEditor/RecipeTargetReport.razor:4-15).
36. **When no node qualifies, each node is listed with its reason.** Today the list of targets is simply short or
    the button stays off (Pages/InstallModel.razor:21-36).
37. **Install from recipe has a place in the menu.** Today it is reachable only from a button on Models
    (Pages/Models.razor:15).

### Playground

38. **Settings are always visible** (B 70). Below 1200 px they are behind a toggle today (Pages/Chat.razor:22-32).
39. **The picker is a live list of every model** (B 70; D-27, D-01). Today it is a select of Ready chat models
    that refreshes on focus (Pages/Chat.razor:72, :399-410). Ready models that cannot chat and models that are not
    Ready are listed with the reason and a link. A model that becomes Ready appears without a reload, and the
    chosen model is never replaced silently (:359-370).
40. **The speed beside a model is labelled as the model's total for all clients.** Today it is a bare figure next
    to the picker (Pages/Chat.razor:106).
41. **Max tokens is bounded by the context of the chosen model** (B 70). Today it has no upper bound
    (Pages/Chat.razor:44).
42. **New chat asks first, also from the keyboard, and the conversation survives leaving the page.** Today New
    chat and the shortcut clear it at once and any navigation loses it (Pages/Chat.razor:16, :412-419).
43. **A stopped reply is marked, and each reply has Copy and Regenerate** (B 70). Today Stop leaves the partial
    text with no mark (Pages/Chat.razor:421, :496-499).
44. **A failed reply says why in plain words, keeps the message and offers Retry.** Today the exception text is
    shown (Pages/Chat.razor:502).
45. **Too many or unsuitable images are reported per file** (D-03). Today selecting more than four files throws
    before the check (Pages/Chat.razor:328-338). The first four are attached and the others are named with the
    reason.
46. **The Image button is shown for every model**, off with "No images: text-only model". Today it is absent for a
    text-only model (Pages/Chat.razor:210-217).

## 3. Model editor: Model settings and Add model

Screens: [model-settings.html](model-settings.html) and [model-new.html](model-new.html). Paths are relative to
`src/MirbadLLM.Web/Components/` unless they start with `src/` or name a file in `src/MirbadLLM.Web/` itself.

### Kept from option B's list

- **B 16. Save, Apply, Later and Delete stay with the model.** Today a save navigates to the fleet Overview when the
  model is not running or nothing needs a restart, the Apply dialog's result does the same, and so does a delete
  (Pages/ModelEditor.razor:3246-3271, :3302-3307, :3331). In option C a save stays on Settings and the save bar
  says what applies now and what waits for a restart. A delete lands on Models with a message.
- **B 19. Reach any section directly, and put a save error next to its field.** B added a section index to one
  long form. Option C replaces the long form with three groups as tabs, each one window, and marks the tab that
  holds an error (Pages/ModelEditor.razor:63-80, :147-1318).
- **B 20. One name per setting on every runtime, with the runtime's flag as the hint.** Context per request,
  Concurrent requests, KV cache type, Memory budget, Speculative decoding. Today the same setting is "Max model
  len", "Context size" and "Context tokens per request", and concurrency has five names
  (Pages/ModelEditor.razor:785-806, :934, :951; ModelEditor/LlamaCppSection.razor:26; ModelEditor/MlxSection.razor:17-30).
  The Apply dialog's list uses the same names as the form (today SettingChanges.cs:40-67 has its own).
- **B 21. A node change that clears the runtime says so.** Today the runtime drops back to vLLM without a message
  (Pages/ModelEditor.razor:2179-2196). Option C clears it, names the runtimes the new node offers and keeps Next
  off until one is chosen.
- **B 22. A new model starts from what its checkpoint says.** Today a new vLLM model opens at 262,144 tokens,
  36 GiB and the `qwen3_coder` and `qwen3` parsers (Pages/ModelEditor.razor:3963-3974). In option C the budget and
  the context are empty until a checkpoint is read, and the fit check says it has nothing to compare yet.
- **B 23. A recipe that does not fit names the mismatch.** Today: "Select a target compatible with the imported
  recipe." and "Select a node offering the recipe's runtime and pinned default image digest."
  (Pages/ModelEditor.razor:3068, :1404). Option C lists runtime, image and checkpoint with their state on the
  chosen node, and a refusal names the runtime and the node that has it.
- **B 24. The recipe file is a checkpoint source.** Today it is a folded block above the wizard
  (Pages/ModelEditor.razor:90-102). It is the third source card of the Checkpoint step.
- **B 30. No wording about one installation.** "Folder already on the DGX" (Pages/ModelEditor.razor:2099), "MTP on
  the GB10 needs PIECEWISE; FULL crashed in cuBLAS in Phase 0" (:1148), "spike S1 measured 17–18 % below it"
  (ModelEditor/LlamaCppSection.razor:252), "available on … this box" (Pages/ModelEditor.razor:384), and the help
  texts (ModelFieldHelp.cs:20-21, :90, :101-105). Labels, hints and help name the node the user picked.

### Functional defects shown corrected

- **D-10. A refused delete is reported where the button is.** Today the refusal is written into the error callout
  at the top of the page after the dialog has closed (Pages/ModelEditor.razor:3322-3331). Option C prints it in the
  Delete card with the holder and what to do.
- **D-26. vLLM is offered only on a node that reports it.** Today the vLLM option is always rendered
  (ModelEditor/RuntimePicker.razor:43-58). In option C it is one of the runtimes a node reports, like the others.

### New in option C

1. **The save bar appears only when something changed.** Today Save changes and Cancel are always on screen
   (Pages/ModelEditor.razor:1313-1316). The bar lists the changed settings by name with old and new value, says how
   many need a restart, and has Discard and Save. Cancel to the model list is no longer needed on a clean form.
2. **Each tab label shows how many of its fields changed and whether one is invalid.** There is no such count
   today.
3. **A refused save names the tab and the field, with a button to it.** Today an invalid submit on Settings does
   nothing visible (Pages/ModelEditor.razor:1719-1726) and server refusals are written at the top
   (PlacementEditing.cs:330-354).
4. **A message in the product's words for every required and range field.** Eight fields have none today and fall
   back to the framework's text with the property name (Pages/ModelEditor.razor:3948-3988).
5. **A failed model shows its cause on Settings**, with the settings on this page that decide it (review MO-11).
   Today only the state badge says Failed.
6. **One control for an on/off setting.** "Keep serving during benchmarks and tuning" and "Start when the
   controller boots" are checkboxes today (ModelEditor/PlacementSection.razor:163-173; Pages/ModelEditor.razor:869,
   :1226-1235); the other on/off settings are switches.
7. **A field that does not apply is shown off, with the reason.** Today Mamba cache mode, Image digest and Basalt's
   container fields are left out when they do not apply (Pages/ModelEditor.razor:2560-2564, :1177, :758). A user
   who looks for them finds nothing.
8. **Registry login picks a saved token.** Today its name is typed into a text box (Pages/ModelEditor.razor:775).
9. **The help button is on every field** (review MO-13), with What it is, Why it matters and an Example as today
   (ModelEditor/FieldHelp.razor). The ten tag descriptions move from tooltips into the help of Tags
   (Pages/ModelEditor.razor:548-612).
10. **Where things are.** The fit check sits next to Memory budget; today it is in the Placement section
    (ModelEditor/PlacementSection.razor:132-150). Model path is in the Source card; today it is among the identity
    fields (Pages/ModelEditor.razor:542-547). For llama.cpp the GGUF file is the first field of Source; today it is
    a section of its own (:701-715). Per-GPU budgets are inputs on the GPU rows (ModelEditor/GpuPicker.razor:60-94).
    Settings has the Placement card on a one-node fleet too; today the node, the runtime and the GPUs are among the
    identity fields there (Pages/ModelEditor.razor:524-541).
11. **The tag box stops at 24 characters**, the limit of a tag (Pages/ModelEditor.razor:590;
    src/MirbadLLM.Core/ModelTags.cs:17).
12. **Add model shows nodes as cards with state and free memory**, and a node that can't take a model says why.
    Today it is a select (ModelEditor/PlacementSection.razor:18-40).
13. **Before a node is chosen, Add model lists all seven runtimes with the nodes that run each** (review MO-15).
    Today two disabled options show (ModelEditor/RuntimePicker.razor:9-29).
14. **Add model opens with the node filled in when it is started from a node** (review MO-16), and says so. The
    parameter exists today and nothing links with it (Pages/ModelEditor.razor:2135).
15. **A locked step and a blocked Next state their reason as text.** Today a locked step has a tooltip
    (Pages/ModelEditor.razor:115).
16. **A failed download shows its cause and its output without a fold**, with Retry download and Copy full output
    (today a "Full output" disclosure, Pages/ModelEditor.razor:441-469).
17. **Add model ends on the new model, and offers "Add and start".** Today "Add model" navigates to the fleet
    Overview with `?added=<id>` (Pages/ModelEditor.razor:3246-3249), and starting is a second visit.
18. **A refused Add is reported in the Review step** with a button to the step that holds the problem. Today the
    error is written above the stepper (Pages/ModelEditor.razor:63-80).
19. **Settings has a loading state.** The page shows a skeleton while the model, its node and the node's options
    are read.

## 4. Evaluate: benchmark, tune, run a suite, the job

Items 31 to 39, 45 and 46 of option B's `changes.md` are kept; each is named where it applies. Paths are relative
to `src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`
(`src/MirbadLLM.Orchestration/Benchmarking/`). The status words used on all six screens are listed in
`_work/progress/30-evaluate.md`.

### A model's Benchmark and Tune pages

1. **Each page has one Cancel, for its own job, and it asks first** (B 31; MB-01, D-23). Today the Benchmark page
   can show "Cancel tuning", which does nothing (Pages/ModelBenchmark.razor:453-463). When the other kind of job
   holds the model, the page says which one and links to it (`model-benchmark.html`, `model-tune.html`).
2. **The pause is described as it is** (B 32; MB-03). The start dialog and the running panel name the node that
   pauses and the models that answer 503 there, and say that other nodes keep serving
   (Ui/StartJobDialog.razor:13-22; Ui/JobProgressPanel.razor:51).
3. **The Services link in the GPU check opens the busy node** (D-02; Ui/StartJobDialog.razor:36-38).
4. **Served names everywhere a person reads them** (B 45; BT-05).
5. **Every measurement has a column at 1366** (MB-02). First token p95 is no longer hidden below 1500 px.
6. **A benchmark run can be published and withdrawn from the model's Benchmark page, each through a dialog**
   (BT-11). Today both act on one click and live on Saved runs only (Ui/AlmanacSubmit.razor:4-16;
   Ui/AlmanacWithdrawal.razor:5-10). The publish dialog says what becomes public; the withdraw dialog says the
   links stop working and that it cannot be undone.
7. **The tuning plan is on the page before a run starts** (BT-03): candidates and duration in the form, every
   step and candidate in the Plan part, and again in the start dialog. Today it sits two expanders deep
   (Pages/ModelTune.razor:113, :238).
8. **Applying a tuning result asks once, before anything is saved.** One dialog lists what changes and offers
   "Save, apply at next restart" and "Save and restart now". Today the candidate is saved first and the restart
   question follows (Pages/ModelTune.razor:1010-1062).
9. **Past runs is a table with state words; opening a run shows it in the Result part of the same card** (B 46;
   BT-04).
10. **The result of a workload shows what that workload measures**, and names the checks it leaves out.

### Run a suite (the job runner)

11. **Five steps in reading order with a stepper**: What to run, Settings, Targets, Serving impact, Queue. Settings
    sit with the workload because a chosen suite sets them; they are shown locked with the reason
    (Pages/BenchmarkJobs.razor:59).
12. **Context windows are checked while typing** (B 33). Today a letter reaches `int.Parse` and the exception text
    is shown (Pages/BenchmarkJobs.razor:198, :250).
13. **Every control that is off prints its reason, and an empty target list says why and where to fix it** (B 34;
    JR-03, JR-06).
14. **Targets show their state and what the job will do with each** (BT-01): runs as it is, is started and stopped
    by the job, or cannot run with the reason. The row of a target says in advance which window will be skipped
    for it.
15. **Cancel is offered for a running or queued job only and asks first** (B 35; JR-04). A job that needs recovery
    offers Recover, which opens the job at its recovery section.
16. **The runner lists current jobs only** (JR-01). Every job, finished ones included, is the "All jobs" tab of
    the Evidence Board, paged and filtered. Executions are read on the job's page, no longer in a list under the
    form (Ui/ScenarioExecutions.razor).

### The job (Evidence Board)

17. **A job is an object page**: a bar with the job switcher, state, serving restoration, progress and actions,
    and tabs with counts (Trials, Compare, Outputs, Baseline, All jobs), each one window. The title is shown once
    and nothing is collapsed (B 37; EB-04, EB-09).
18. **Every trial is a cell with a written state**: Queued, Running, Done, Failed, Skipped, Not reached. The
    reason is in the cell or in the selected trial under the grid, never in a tooltip (B 38; EB-05, EB-07, EB-08).
    The selected cell is a pressed button (EB-16).
19. **"Needs attention" is split** (EB-03): the job is Failed, Partial, Cancelled or Interrupted, and serving
    restoration has its own word.
20. **Compare lists what can be compared and says what is missing and why** (EB-06). Every row names its job and
    its Inspect opens that job (EB-12, D-25). The compared job is in the link, with Copy link (B 39; EB-13).
21. **On a phone each compared result is a block with the name above its figures** (EB-15).
22. **A baseline-only job says "baseline only" where others count trials** (EB-14).
23. **Sharing a trial is a dialog**: options on the left, the public snapshot on the right, a line that says it
    becomes visible to everyone, and a confirmation before Withdraw (BT-11).
24. **An interrupted job says what to check.** Restoration reads "Not verified" and "Check node-a" opens Services
    for that node. Today it reads "Unverified" with no action (Pages/JobResults.razor:63-66).

### A failed job

25. **The failed job opens on "What failed"** (B 36; EB-01, EB-02): the steps the job took with the one where it
    stopped, then every deployment with its trials, what happened and its serving restoration in separate columns.
    The deployment, the trial, the time and the reason are in the first card.
26. **Next actions fit the cause.** Serving not back: Retry restoration… (the dialog says whether the model fits
    now and what happens if it fails again), the model's logs, Services of that node, start it yourself. When the
    node is busy, Services leads and the retry is described as failing the same way. Missing results: "Re-run 8
    trials…", a new job for the trials without a result, with the waiting time. Re-running part of a job is new;
    today only a whole new job can be queued.
27. **States follow the product's rules**: a model that came back on a node that still needs recovery reads
    "Settled, not verified"; a deployment on a node the job never got to reads "Not reached" with restoration "Not
    needed" (Orchestration/BenchmarkJobResults.cs:266-296).

### Summary (new screen)

28. **Evaluate opens on a Summary**: what runs now, what needs you (one named condition and one action per
    line), and every model with its latest attempt of each kind, failed ones included (NAV-06), each date a link
    to that run (NAV-05) and a link to all results of that model (NAV-04).

## 5. Library: results library, scenarios, reviews, saved runs, publishing

Items 40 to 44 of option B's `changes.md` are kept; each is named where it applies. Paths are relative to
`src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`
(`src/MirbadLLM.Orchestration/Benchmarking/`). The publication words on all five screens are Published, Not
published here, Withdrawn and Checking; two more are used where a check could not run: "Not checked" (Model Almanac
did not answer) and a dash (no publisher credential).

### Results library

1. **Each row opens its own run** (B 42; NAV-05). Today a benchmark or tuning row opens the model's saved runs
   with nothing selected (Pages/BenchmarkLibrary.razor:97). In C the row opens Saved runs with that run selected,
   which needs the run in the address of Saved runs. A scenario row opens its job, as today (:111).
2. **Every family's runs are one table that is visible on arrival** (XC-07). Today each family is a collapsed
   block "Explore deployments and runs" (Pages/BenchmarkLibrary.razor:55). The families are a list beside the
   table and work as a filter.
3. **Hardware is one segmented control for the page** (BT-08). Today each family has its own row of buttons in the
   primary style (Pages/BenchmarkLibrary.razor:31-37).
4. **The publication filter has fixed options and is off, with the reason, until every row is checked** (BT-07).
   Today its options are built from the rows while they still read "Checking…" (Pages/BenchmarkLibrary.razor:15-17,
   83).
5. **One publication vocabulary** (BT-06). "Private" reads "Not published here"; "Publisher unpaired" is a dash
   with one line that links to Publishing; "Status unavailable" reads "Not checked" with "Check again"
   (Pages/BenchmarkLibrary.razor:128-146).
6. **New: a kind filter and a headline figure per row** (1-client tok/s, the best candidate's gain, or the median
   decode rate of a scenario run), so runs can be compared without opening them.
7. **The newest measured tuning winner is shown without a choice first.** Today nothing is shown until a profile
   is picked (Pages/BenchmarkLibrary.razor:40-54).
8. **Loading, empty, no match and "could not be read" are separate states.** Today there is no loading state and
   one empty text (Pages/BenchmarkLibrary.razor:65-66).

### Scenarios

9. **The scenarios are a list beside the editor, and revisions are numbered** (BT-09). Today one select holds every
   revision of every scenario as "title · time" (Pages/Scenarios.razor:15-21). Each revision row names the jobs
   that used it.
10. **Unsaved edits are protected** (BT-09). Opening another scenario or revision, starting a new one, loading the
    example or leaving the page asks first when the form has changes. Today the form is replaced at once
    (Pages/Scenarios.razor:109-114, 127-133).
11. **"Archive…" asks first and says that every revision is archived** (B 41; SD-01, XC-03). The confirmation also
    says what stays, that saved suites keep running the scenario (Orchestration/ScenarioBatches.cs:117), that it
    can no longer be added to a suite (Orchestration/ScenarioSuites.cs:33), and that this screen cannot bring it
    back (Orchestration/Scenarios.cs:52-59). Today the button archives at once (Pages/Scenarios.razor:56, 101-108).
12. **Loading the example asks first and says that it starts a new scenario** (B 41, corrected: the example clears
    the files, expected fields and criteria; Pages/Scenarios.razor:127-133).
13. **Save says why it is off, and the outcome is beside it** (XC-04, XC-06). Today Save is off while a file is
    picked with no reason (Pages/Scenarios.razor:55) and messages appear at the top of the page (:12).
14. **A refused save marks the field** (XC-05). Title, description and prompt are required
    (Orchestration/Scenarios.cs:73-75); today the framework's sentence is printed (Pages/Scenarios.razor:125).
15. **Limits are printed at their fields**: character counts, 4 files, 4 MiB, page 1 to 10,000, 4,096 cells, 1 to
    32 expected fields, 8 criteria (Orchestration/Scenarios.cs:77-79; Orchestration/ScenarioInputs.cs:41-44, 66-67,
    83, 129; Ui/ScenarioRubric.razor).
16. **Attached files are listed in plain words** ("Document text", "Rendered image") in place of "pdf-text" and
    "pdf-image" (Pages/Scenarios.razor:44).

### Reviews

17. **A link opens the exact trial or says why it cannot** (B 40; RV-01, D-24). Today the first entry opens and
    takes the rating (Pages/ScenarioReviews.razor:82-83). The "Trial gone" state has no rating form and links to
    the job and to the nearest reviewable trial.
18. **The trial's prompt is shown, open** (B 40; RV-02). Today the scenario's saved prompt sits in a collapsed
    section (Pages/ScenarioReviews.razor:20).
19. **An output is open on arrival.** Today nothing opens without a `run` in the address
    (Pages/ScenarioReviews.razor:83).
20. **Two outputs fit side by side** (RV-03): each preview is scaled to its pane and one control sets Off, Mobile
    or Desktop for both. The preview stays sandboxed and closed until asked for (Ui/ReviewOutput.razor:10, 19, 22).
21. **The rating form is beside the output**, the outcome of Save is beside the button (XC-04), and Blind
    comparison says why it is off for a group with one model (XC-06; Pages/ScenarioReviews.razor:16).
22. **New: "Next comparison" after a blind vote.** Today the form locks and the reviewer picks the next group by
    hand (Pages/ScenarioReviews.razor:33, 57).
23. **Dates and the empty state follow the rest of the console** (RV-04; Pages/ScenarioReviews.razor:13, 24).

### Saved runs

24. **Benchmark and tuning runs of a model are one table, with the selected run beside it** (NAV-01, XC-07). Today
    each run is a collapsed block (Pages/SavedRuns.razor:54, 119).
25. **One Publish tab for both kinds** (B 43). Today a benchmark has an inline flow with a preview step and a
    tuning run has a different panel (Pages/SavedRuns.razor:85-111, 134). The snapshot is shown without a preview
    step.
26. **A tuning run shows each candidate's figures and score** (B 43). Today the candidates are "label · outcome"
    (Pages/SavedRuns.razor:126-131).
27. **Publish and Withdraw ask first and name the consequence** (XC-03). Today "Publish to Model Almanac" and
    "Confirm withdrawal" act at once (Pages/SavedRuns.razor:102; Ui/AlmanacWithdrawal.razor:8-9).
28. **A publication that was not confirmed says that nothing is public** (XC-05), and Publish is off with a link
    to Publishing when there is no credential (XC-06). Today that case is a sentence with no link
    (Pages/SavedRuns.razor:105).
29. **The bare address lists the models with their counts, newest run and publications.** Today it lists model ids
    with "Registered" or "Archived" (Pages/SavedRuns.razor:33-41). "Archived" reads "Removed model", so that it is
    not taken for an archived scenario.
30. **The run that a library row names is selected on arrival** (NAV-05); needs a run id in the address.
31. **Not added: delete.** The product has no way to delete a saved run, and C adds none. "Compare…" links to the
    model's Benchmark page, which has the comparison.

### Publishing (today "Publisher settings")

32. **Publishing is in the menu and says what publishing does** (BT-10, NAV-02). Today the page is reached from
    two links and shows the destination and one sentence (Pages/AlmanacSettings.razor:5-9).
33. **An empty or too short invitation is refused at the field, and the invitation stays after a failure**
    (B 44; BT-10). Today the button is live on an empty field, the answer is "Enter a valid invitation and
    configure a portal origin." (Orchestration/AlmanacPublisher.cs:42-43), and the field is erased
    (Pages/AlmanacSettings.razor:27).
34. **A missing portal address is its own state** and names the setting to change
    (Orchestration/AlmanacPublisher.cs:15, 18-27).
35. **New: "Pair again…" and "Unpair…", each with a confirmation** (B 44; XC-03). Today pairing is refused while
    a credential exists (Orchestration/AlmanacPublisher.cs:44) and nothing on the page drops it. Unpair deletes the
    saved token that holds the credential (:29-35). When the credential comes from the configuration, both are
    absent and the card says why.
36. **New: the list "Published from this installation"**, from the ledger the product already keeps
    (Orchestration/PublicationLedger.cs:7-16, 60): each record with its run, when it was published, Published or
    Withdrawn, "Open publication" (the link is built from the record's id, Orchestration/AlmanacPublisher.cs:134),
    "Check status" and "Withdraw…".
37. **Check and Withdraw are off with the reason when there is no credential** (XC-06).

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

## 7. Backups, restore, releases and Access

Items 58 to 65 (Backups) and 66 to 69 and 73 (Access) of option B's `changes.md` are kept; each is named where it
applies. Paths are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or name a file
outside `Components/`.

### Backups

1. **Backups and Restore are two pages of Operate.** Today they are two tabs of one page (Pages/Backup.razor:28,
   query key `tab`). A file's Restore… opens the Restore page with that file chosen.
2. **The schedule can be edited on the page** (B 58): time, number of files kept, scheduled passphrase. Today
   they come from configuration and the page only prints them
   (`src/MirbadLLM.Orchestration/Recovery/BackupDocument.cs:8-31`; Pages/Backup.razor:82).
3. **Every backup file has Restore… and Delete…** (B 59, OP-05). Today a file can be downloaded and then uploaded
   again (Pages/Backup.razor:304-308). Delete asks first.
4. **A failed Back up now is caught and explained** (B 60). `RunNowAsync` has `try` and `finally` and no `catch`
   (Pages/Backup.razor:1274-1286). C prints what failed, what the newest good file is and what happens to the
   scheduled runs.
5. **Back up now says why it is off** (OP-01). Today it is disabled when the folder is not ready, with the cause
   further down in the Setup list (Pages/Backup.razor:40, :1553-1609).
6. **The destination is stated once** (OP-02), as the figure "Stored on". Today the path, the schedule sentence,
   the effective destination and the status badge say it in four places (Pages/Backup.razor:80-91).
7. **One primary button** (OP-03). Download a copy… is a plain button that opens its form as a dialog; today the
   form is a panel beside the files (Pages/Backup.razor:319-391). Its fields, strength meter and messages are
   unchanged.
8. **The SMB password is asked for only when it changes** (B 65). Today the hint says "Needed every time you
   save" (Pages/Backup.razor:167-169).
9. **Save destination, Disconnect and Download say why they are off** (needs the admin login, passphrases do not
   match). Today the admin-login hint is a separate paragraph (Pages/Backup.razor:217).
10. **Each Setup item links the setting on this page and its documentation page** (OP-07). Today the fix text
    names config keys and commands (Pages/Backup.razor:1553-1609).

### Restore

11. **Four steps on a step bar, each a button; going back keeps what was chosen** (B 62). Today the step list is
    static and Choose another file resets the file, the passphrase and every tick (Pages/Backup.razor:1636,
    :1787-1797). The steps are File, Preview, Choose, Run; the product's step 2 is split into what the file holds
    and what to restore.
12. **Step 1 lists the backup files on the controller** (OP-05); upload stays for a file from elsewhere. Today
    upload is the only source (Pages/Backup.razor:645-650).
13. **The passphrase is kept between previews and can be typed beside the API keys line** (B 61, OP-06). Today it
    is cleared after each preview and the message "enter the passphrase and preview again" sends the reader back
    to a form that has lost the file (Pages/Backup.razor:702, :1783, :1794).
14. **A restore can run with no model ticked** (OP-04, D-20). The button is off only when no model and no part is
    ticked, and says so. Today it counts models only (Pages/Backup.razor:1043-1047).
15. **Each option says what it does, and Cancel restore asks first** (B 63). Today the options are bare ticks and
    Cancel acts at once (Pages/Backup.razor:598, :964-1042).
16. **Fleet recovery and Install say why they are off** (B 64): the master is not in recovery mode, this master
    is not empty, the file has no CA (Pages/Backup.razor:495, :625, :629-642).
17. **The file-size limit is stated before the upload** (16 MiB,
    `src/MirbadLLM.Orchestration/Recovery/BackupService.cs:61`).
18. **A finished restore sums up the models by outcome and says what a cancel or a failure left in place.** Today
    the page prints the job's state, its notes and its error (Pages/Backup.razor:532-553). The words of the
    summary need the service's support; the sample text is made up.
19. **The token picker has "Add a token"** (B 73) beside it; C links to Tokens in the same tab. B opened the Add
    dialog in place; that needs the dialog on a second page and is left for the build.

### Releases

20. **The list is paged and the notes of one release are beside it** (OP-08). Today every release is a card on
    one timeline, grouped by UTC day (Pages/Releases.razor:32-70). Each row carries its merge date and time.
21. **Search, and a kind filter that stays in the address.** Search reads titles and note lines. Today there is
    no search and the filter is lost on reload (Pages/Releases.razor:24-29).
22. **A commit id of any length is printed safely** (OP-09, D-21): as it is when it has fewer than 7 characters,
    "no commit id" when it is missing, and Pull request is off with the reason when there is no link. Today
    `entry.Commit[..7]` throws on a shorter id (Pages/Releases.razor:54).
23. **The page says which agents run this version.** New on this page: a count and one line per node that is
    behind, with a link to the node and to the update on Nodes. The data is the agent version Nodes already
    shows.
24. **A build that is not in the notes is a state of its own** (review aid Build not in notes), next to the
    product's "No release notes in this build" (Pages/Releases.razor:12-19).

### Access: Connect

25. **The four Access pages are the sub-menu** (AC-11). The shared title, subtitle and tab row are gone
    (Ui/AccessHeader.razor:7-28); the active-key count moves to the head of API keys.
26. **Served models are one table with three groups and one row style** (AC-08). Every served name is a link and
    has Copy; today only Ready rows have Copy (Pages/Connect.razor:73) and only the other two lists link the
    name. The colour swatch (:64) is not drawn.
27. **The availability sentence follows the lists** (AC-07). "Nothing to call" appears only when no model is
    Ready and none starts on request (Pages/Connect.razor:52-56).
28. **An embedding model is called at `/v1/embeddings`** (D-04): its row names the path, the curl tab sends
    `input`, the VS Code entry lists chat models only, and Cline, Continue and Ollama say they need a chat model
    (Pages/Connect.razor:365-369; `VsCodeSnippet.cs`). The page needs the model's kind for this.
29. **"Model in the snippets" keeps its label and hint at every width** (AC-06; Pages/Connect.razor.css:91-95),
    and each option says chat or embeddings.
30. **A refused copy prints a message beside the button** (B 66). Today a failed copy does nothing
    (Pages/Connect.razor:404-417; Pages/McpSetup.razor:302-313; Pages/ApiKeys.razor:380-385).

### Access: API keys

31. **A new key stays on screen until "I have copied it" is ticked** (AC-01). Esc and a click outside do not
    close that view, and Done is off with the reason. Today both clear the key (Pages/ApiKeys.razor:109,
    :265-278).
32. **Active keys first; revoked keys under their own group row with the revoked date** (AC-02, B 68). Today the
    order is newest first and the two are mixed (Pages/ApiKeys.razor:283). The revoked date needs to be stored.
33. **Created and Last used are columns in UTC, labelled in the column head.** Today they are the server's local
    time without a zone (Pages/ApiKeys.razor:63, :73).
34. **Edit scopes says what the client loses, and Save scopes says why it is off** (B 68;
    Pages/ApiKeys.razor:168-179).
35. **Form errors sit under their field and Create key is off with the reason** (name taken, no scope). Today
    they appear after Create is pressed (Pages/ApiKeys.razor:292-301).
36. **A refused change names the key, the cause and the next step** (Pages/ApiKeys.razor:332-333, :370).

### Access: Tokens

37. **The table says where each token is used, and Delete lists what depends on it** (AC-04, B 67). Today the
    confirm text is the same for every token (Pages/Tokens.razor:110-113).
38. **A refused save keeps the name and the pasted value** (AC-03, D-22). Today the value is cleared after every
    attempt (Pages/Tokens.razor:208-211).
39. **A new token needs a value** (B 67). Today `Value` is not required (Pages/Tokens.razor:236).
40. **Focus returns to the row that was edited** (AC-05); after Add it lands on the new row. Today it goes to Add
    token (Pages/Tokens.razor:137-147).
41. **"Deleted meanwhile" offers Save as a new token** and keeps the form (Pages/Tokens.razor:194-199).
42. **Updated is in UTC, labelled in the column head.**

### Access: MCP

43. **Two parts, Setup and Tools, named in the page head and kept in the address.** Today the page is one column,
    5.2 windows long (Pages/McpSetup.razor:14-181).
44. **The environment variable is one snippet per shell** (AC-09, B 69), each with its own Copy; the shell is
    chosen once for Codex and Claude Code. Today bash and PowerShell lines share one block and one Copy
    (Pages/McpSetup.razor:187-193).
45. **The tools table has a search box, six filters, a pager and a Risk column** (AC-10): Read only, Changes
    state, Destructive, as icon and word. Today the 26 tools are one unpaged table and Destructive is a chip in
    the Scope column (Pages/McpSetup.razor:141-179).
46. **"Ask your agent to set it up" is the fourth client tab.** Today it is a panel above the tabs
    (Pages/McpSetup.razor:65-69). The prompt text is unchanged.
47. **Claude Desktop asks which network first** and shows one path at a time. Today both paths are printed under
    each other (Pages/McpSetup.razor:93-113).
48. **With no MCP key the Key and scope card says so in its head** and the client tabs keep working with the
    placeholder (Pages/McpSetup.razor:42-62).
