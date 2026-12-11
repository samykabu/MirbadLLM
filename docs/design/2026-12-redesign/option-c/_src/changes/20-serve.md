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
