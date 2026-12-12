# Phase 1: the coverage list

This is the coverage list of phase 1: every row of the three tables, its state, and how it was checked.
The claims come from the package notes in this folder (`frame.md`, `keys.md`, `overview.md`, `auth.md`, `demo.md`) and nothing was checked again here; the lead's own checks are added by the lead afterwards.

## Tally

| Table | Rows | met | partly | not met | messages (pending) | no note |
|---|---|---|---|---|---|---|
| `_src/cov/10-shell-overview.tsv` | 138 | 110 | 8 | 0 | 19 | 1 |
| `_src/findings/10-shell-overview.tsv` | 31 | 26 | 1 | 0 | 3 | 1 |
| `_src/findings/00-cross.tsv` | 13 | 4 | 7 | 0 | 1 | 1 |

`phase1/messages.md` does not exist yet, so the rows of the system messages package wait for it.

How to read the cells:

- A State is the note's own word. Where notes cover parts of one row, the row is `met` only when every part is; where a part is open or two notes differ, it is `partly` and the cell says which.
- "Seen" is the note's word for seen in a browser by the package's worker. frame: on the demo (two nodes, four fake models, no password, no key), in Chromium only. keys: on the keys branch, which still had the old shell; `keys.py` there ran 183 of 183 with seven tour steps. overview and auth: on the merged tree. A width or a theme is given only where the note names one for the row.
- "By test only" means the note says it was not seen in a browser.
- `demo.md` has no coverage table. Where a cell quotes it, it is what its worker read at 1366 px, dark, in the new frame, in the state named.
- Three cross findings (XC-07, XC-08, XC-09) are `met` on the word of one package for its own pages. The cell says so.

## Coverage: _src/cov/10-shell-overview.tsv

| # | Row | State | Package | How checked |
|---|---|---|---|---|
| 1 | Menu button (hamburger) under 960 px that opens the side rail as a drawer | met | frame | Seen at 400 (goals a second row with names), 700 (icons, names in `aria-label`) and 1366 px dark. `shellwidth.py`: five goals with a name at every 10 px from 320 to 1920. Test `ShellMarkupTests.Shell_HasTheSkipLinkTheTwoBarsAndTheReadouts_AndNoRailDrawerOrBottomBar`. |
| 2 | Brand lockup, link to Overview | met | frame | Seen. `shellwidth.py` with the chips hidden: the word shows from 710 px at 10 px steps (design: 700). Test `ShellPartsTests.TheStaticPartOfTheTopBar_…`. |
| 3 | Readouts on one node: Free GiB, GPU %, Ready, Fleet attention | met | frame, keys, overview | Not seen on one node: the demo has two. frame: Ready links to Models, test `DashboardGroupingTests.SingleNode_TheTopBarShowsReadyAndNodes_…`. overview: memory and GPU tiles, by test only. keys: the Activity count, bUnit `ShellPanelsTests` (4, 1, 0 items); only the zero state seen. |
| 4 | Readouts on several nodes: Ready, Nodes online, Fleet attention | met | frame, overview | frame: seen at 1920 dark and at 1366 with one chip; Ready opens Models, Nodes opens Nodes; tests `ShellPartsTests.TheReadouts_AreLinksToModelsAndNodes`, `DashboardGroupingTests.Generation_…`, `…SeveralNodes_…`. Differs from the design: Nodes leaves out a node waiting for approval; readouts give way to chips. overview: first tiles seen. |
| 5 | Chip 'N nodes not serving' or 'N nodes offline', link to Nodes | partly | frame, keys, demo | frame: its part met by tests only, not seen (`DashboardGroupingTests.SeveralNodes_ShowTheNodeCount_AndAProblemNodeIsInTheOperateCount_NotAChip`, `…AnIncompatibleNode_…`). Open: the Activity item, left to keys, whose note names no offline node. demo: in `attention`, "demo-old is Offline" (Open node) and Operate 2 read. |
| 6 | Chip 'Node degraded' or 'N nodes degraded', link to Nodes | partly | frame, keys, overview, demo | frame: its part met by the same tests as row 5, not seen. Open: the Activity item. keys: items for a degraded node by bUnit only. overview.md: the button reads "Open node", not the design's Update. demo.md: the demo cannot show a Degraded node. |
| 7 | Paused chip 'API paused', 'Node X paused', 'N nodes paused'; link to the job; windows… | met | frame | Seen at 1366 dark and 400: "demo-dgx paused · 4 min" opened `models/fake-coder/benchmark` and left without a reload. Restore, tuning, serving restoration: tests `ShellPartsTests.ThePausedChip_…`, `DashboardGroupingTests.ThePausedChip_…`. Several windows: in the chip's title; the Activity list is left to keys, which has no row for it. |
| 8 | Chip 'Admin login disabled', not a link, reason in a tooltip | met | frame, auth | frame: seen, "Admin login is off" is a link that opened Admin profile; tests `ShellPartsTests.AdminLoginOff_…`, `ShellMarkupTests.WithNoAdminPassword_…`, `AuthFlowTests.AuthDisabled_…`. auth: seen, Admin profile says what to set. |
| 9 | Chip '/v1 open: no API keys', link to API keys; computed once at start | met | frame | Seen: the chip opened API keys; after a key was created in the demo it left within 2 s with no reload and "API keys" got the count 1. Tests `ShellPartsTests.V1Open_IsALinkToApiKeys_AndGoesWhenTheFirstKeyIsCreated_WithoutAReload`, `…V1IsNotCalledOpen_…`. |
| 10 | Take the tour button (compass) | met | frame, keys | frame (the entry): seen, Help › Take the tour started the tour, with the old `tour.js`; test `ShellPartsTests.TheHelpMenu_…`. keys (the hook): `keys.py`, from the old bar's button; from the Help menu not checked by keys. |
| 11 | Keyboard shortcuts button | met | frame, keys | frame (the entry): seen, Help › Keyboard shortcuts opened the list, Esc closed it and focus went back to Help; tests `ShellPartsTests.TheHelpMenu_…`, `HardeningTests.ShortcutsHelp_…`. keys (`data-shortcuts-open` and `?`): `keys.py`. |
| 12 | Theme toggle (moon or sun) | met | frame | Seen: Enter on the button switched dark to light and back. Test `ShellMarkupTests.ThemeToggle_…`. |
| 13 | Admin profile icon, link to /profile | met | frame, auth | frame: seen, the button reads "admin" at 1366 and 1920 and is an icon at 400; `shellwidth.py`: the name shows from 1,360 px; test `ShellPartsTests.TheAccountMenu_IsNamed_…`. auth: seen, the menu holds "Admin profile and password". |
| 14 | Log out (POST form, no confirmation) | met | frame, auth | frame: by tests only, not seen (the demo has no password): `ShellPartsTests.TheAccountMenu_…`, `AuthFlowTests.LogoutClearsTheCookie`. auth: seen from the account menu and from the page head, by keyboard; both land on "You are signed out" with the address; `/api/models` answers 401 after. |
| 15 | Fleet attention issue menu: Models (n) and Nodes (n) with state and links | partly | frame, keys, overview, demo | keys: "partly seen": opens from every page, Esc and a press outside close it (`keys.py`); items by bUnit only. overview: the Needs you card met, empty state seen, items by test only. frame: "not met in this branch alone". demo: four items read in `attention`. |
| 16 | Shortcuts dialog: open with ?, close with X or Esc, note on when keys work | met | keys | `keys.py`; the note's text by bUnit `ShortcutsTests`. The note is the first line of the dialog's body, not in its head (keys.md, section 3). |
| 17 | Shortcuts 'Go to': g d, g m, g n, g c, g k, g s, g b | met | keys | `keys.py` presses each key and compares the address with the list. |
| 18 | Shortcuts 'On this page': a, n, /, arrows, Esc | met | keys | `keys.py`; the grouping by bUnit `ShortcutsTests`. |
| 19 | Shortcuts 'On a model's pages': b benchmark, t tune | partly | keys, demo | Notes differ. keys: met, `keys.py`: from Logs to the model's page, then the page's own button opens its confirmation. demo: against `attention`, `keys.py` fails "b moves to the page's own button when it is off"; a disabled button takes no focus. |
| 20 | Tour entry points and the automatic start on the first visit | met | keys, overview | keys: `keys.py`: no tour 2.5 s after a first visit; starts from `data-tour-start`; waits for `[data-needs-action]`, checked with a stand-in banner written by the script. overview: the first-run card's button carries `data-tour-start`, by test only. |
| 21 | Tour: nine steps | partly | keys, overview, demo | keys: partly, seven of nine show in its branch (steps 1 and 9 need the frame's hooks); titles and order by `keys.py` and `TourScriptTests`. On the merged tree: overview ran `keys.py` 186 of 186 with nine steps; demo says the merged frame shows 9 steps. |
| 22 | Tour: next, back, close, Esc | met | keys | `keys.py`: →, ←, Enter, Esc, focus on Next, focus back at the end. |
| 23 | One-time tip on the Tune page | met | keys | `keys.py`: shows on a first visit. |
| 24 | One-time tip on Overview (time window, scope, readout, one hour of history) | met | keys, overview | keys: `keys.py`: shows, Got it, stays dismissed after a reload. overview (the hook): seen, the tip shows on a first visit and the page is 56 px taller until it is closed. |
| 25 | Connection lost banner with the age of the last update | met | messages | Seen: browser offline, the banner alone, "from 12 s ago"; it pushes the page down 33 px. Test `HardeningTests.Reconnect_ShowsANonBlockingBannerFirst_AndTheDialogCannotBeEscapedWhileDown`. |
| 26 | Reconnect dialog: five states and their messages | met | messages | Seen: "retrying" with the worker's container stopped; failed, paused and resume-failed forced with the state event ("failed" did not come by itself within 100 s). Same `HardeningTests` test. |
| 27 | Reconnect dialog: Retry, Resume, no Esc while disconnected | met | messages | Seen: Try now takes the focus, Esc does not close, Try now closes the dialog once the server is back, Reload page reloads; focus moves to the first button of each state. |
| 28 | Unhandled error bar with Reload and Dismiss | met | messages | Seen with the bar forced visible: Reload, Overview, Dismiss by Tab; Overview opens `/`. Test `HardeningTests.ThePageErrorBar_OffersReloadAndOverview_AndSaysWhatDismissLeaves`. Reload and Dismiss after a real error: not checked. |
| 29 | Side rail, a drawer under 960 px with close button and backdrop | met | frame | Seen: no rail; both bars stay at the top from 641 px (`shellwidth.py` "rows": top bar 44 px and sticky, second bar 36 px). Test as row 1. Under 640 px the bars scroll away (frame.md, section 3). |
| 30 | Rail item Overview with a badge that is the attention count or the fleet tok/s | met | frame, keys, overview | frame: seen, Overview has no count; the Gen readout by test `DashboardGroupingTests.Generation_…`. keys: the count is the Activity count, bUnit. overview: the Generation tile seen. |
| 31 | Rail group Run: Models with Ready/total, Playground, Access | met | frame, demo | frame: seen, Serve with Models, Add model, Install from recipe, Playground; Access. The failed count on Serve and Models: test `ShellPartsTests.AFailedModel_IsCountedOnServeAndOnModels_InRed_…`, not seen by frame. demo: in `attention`, Serve 1 ("1 model failed") read. |
| 32 | Rail group Benchmarks: Model benchmarks, Scenario designer, Job runner, Evidence Board | met | frame | Seen: the seven pages of Evaluate. `NavMapTests`. Summary has no route yet. |
| 33 | Rail group Fleet: Nodes with a reporting/total badge | met | frame, demo | frame: seen, Operate, "Nodes 2 / 2". The count of nodes that need you: tests in `DashboardGroupingTests.Shell.cs`, not seen by frame. demo: in `attention`, Operate 2 ("2 nodes need you") and Nodes 3 / 4 read. |
| 34 | Rail node list: state dot, node id, memory bar; pending and revoked nodes left out | met | frame, overview | frame (its part only): the list went with the rail; the node's name at the right end of the second bar seen, test `DashboardGroupingTests.OnANodesPage_…`. overview: state word and memory per node seen for Online; other states by test only (`Overview_OneRowPerNode_WhatNeedsALookFirst_…`, `TwoNodes_UnifiedNodeHasOneBar_…`). |
| 35 | Rail group Admin: Backup & restore, Releases | met | frame | Seen: Backups, Restore, Releases under Operate; Restore marks itself with `?tab=restore` (test `ShellMarkupTests.APage_MarksItsGoalAndItsPage_…`). |
| 36 | Rail foot: Take the tour | met | frame, keys | frame: Help menu only, by test `ShellMarkupTests.TopBar_HoldsTheFiveGoalsInOrder_AndTheHelpMenuKeepsWhatTheRailsFootHeld` (one `data-tour-start` on the page). keys: `keys.py` for the hook. |
| 37 | Rail foot: Docs & website link (new tab) | met | frame | Seen in the Help menu; same test as row 36. |
| 38 | Rail foot: version card linking to Releases | met | frame, messages | The entries met: "What's new in v1.0.0" and Releases seen in the Help menu. Open: what the first one opens, the messages package's. `check.py` reports the entry as having no behaviour (frame, overview, auth, demo). messages: the entry opens What's new (row 58); `check.py` no longer reports it. |
| 39 | Rail foot: '? Keys' button | met | frame, keys | frame: Help menu only; same test as row 36. keys: `keys.py` for the hook. |
| 40 | Pages outside the rail: Services, Profile | met | frame, auth | frame: seen, Services under Operate, `/profile` shows "Account / Admin profile"; `NavMapTests`, `ShellPartsTests.EveryRouteTemplate_…`. auth: seen, Admin profile has its own second-bar entry. |
| 41 | Active item highlight | met | frame | Seen on Models, a model's Settings, a node, Backup, Evidence Board, Playground, API keys, Admin profile. Tests `ShellPartsTests.EveryRouteTemplate_MarksItsGoalAndItsPage_AndPrintsItsTrail`, `ShellMarkupTests.APage_…`. |
| 42 | Phone bottom bar: Overview, Models, Playground, Menu | met | frame | Seen at 400: five goals with names. A count on a goal at 400 was seen once, on Evaluate, on the build before the count's definition changed; the styles are the same. |
| 43 | Banner order above every page | met | frame, messages | Read in the code, and test `TakeoverBannerTests.TheLayoutHostsTheBannerOnEveryPageAndItWrapsAtPhoneWidth`. Seen with one banner only (API paused), above an old page and above `/dev/kit`. messages: the order of the `.c-notices` children seen and read in the code. |
| 44 | Recovery banner: recovery mode | met | messages | Seen in `recovery`; by keyboard to Open Restore, Enter opens `backup?tab=restore`. Test `SystemMessagesTests.RecoveryMode_IsAnAlertBannerThatNeedsActionFirst_WithAButtonToRestore`. |
| 45 | Recovery banner: the option is still set | met | messages | By test only, not seen in a browser: `SystemMessagesTests.TheRecoveryOptionStillSet_IsAStatusLine_NotAnAlert_AndTheTourDoesNotWaitForIt`. |
| 46 | Takeover: the option is still set | met | messages | Seen with `MirbadLLM__Fencing__Takeover=true`. Tests `TakeoverBannerTests.TheTakeoverOptionWithoutAnIdShowsTheEveryBootWarningAsAStatusLine`, `TheOneShotOptionOnceUsedSaysItIsIgnoredAndShouldBeRemoved`. |
| 47 | Takeover: action banner with headline, epoch and one line per node | met | messages | Seen in `takeover,password`; the node link opens `nodes/demo-away`. Test `TakeoverBannerTests.AStaleNodeShowsTheFailedBannerWithTheCachesReasonAndATakeOverAction`. |
| 48 | Take over… dialog: plan, typed phrase, error, login-off note | met | auth, messages | Seen: Enter opens, focus on Cancel, confirm is on only with the whole phrase, Esc returns to the button, the input is empty on reopen; the login-off note prints the real flag file. Tests `TakeoverBannerTests.TheTakeoverDialogIsOptionCsAndKeepsItsPlanAndTypedPhrase`, `WithAdminLoginDisabledTheDialogPrintsTheRealFolderOfTheFlagFile`. |
| 49 | Continue takeover for a node… dialog: plan, type the node id | met | messages | By test only, not seen in a browser (no demo state has a returning node): `TakeoverBannerTests.AReturningNodeWithAHigherEpochIsContinuedWithTheTakeoverIdAndEpochTheOperatorSaw`, `AContinuationWhoseAgentEpochMovedIsRefusedInPlace`. |
| 50 | Takeover done notice with Dismiss | met | messages | Seen: a takeover performed on the worker's throwaway container; the notice, Dismiss by keyboard, focus on `#main` after. |
| 51 | Maintenance notice: a backup is restored | met | messages | Seen in `recovery`. Differs from the design on purpose: no time and no Stop, Open Restore. Test `SystemMessagesTests.TheRecoveryModeWindow_SaysWhyTheApiIsPaused_WithoutATimeOrAStop_AndOpensRestore`. |
| 52 | Maintenance notice: a job pauses the whole API | met | messages | By test only, not seen in a browser: `MaintenanceBannerNodeScopeTests.TwoWindows_RenderOneNoticeEach_GlobalOneKeepsTodaysText`. |
| 53 | Maintenance notice: a job pauses one node, with the models that keep serving | met | messages | Seen with a benchmark started by hand. Test `MaintenanceBannerNodeScopeTests.NodeWindow_NamesTheNode_AndListsTheExemptModelsStillServing`. |
| 54 | Maintenance: View progress | met | messages | Seen: the link opens `models/fake-coder/benchmark`. |
| 55 | Maintenance: Stop benchmark or Stop tuning, at once; label turns Stopping… | met | messages | Seen: the dialog, focus on "Keep it running", Cancel and Esc keep the job, confirm stops it and the button reads "Stopping…" with its reason. Tests in `SystemMessagesTests` (three) and `PerNodeJobTests.TheBannersStopButtonStopsItsOwnWindowsJobNotTheOtherNodes`. The refusal and a tuning run's dialog: by test only. |
| 56 | Maintenance: read every 2 s | met | messages | Read in the code (the timer is unchanged); the banner left within 6 s of the stop. |
| 57 | What's new callout after an update, once per browser | met | messages | Seen on a build with its commit and release notes: 2 of 11, 2 of 5, 2 of 9. Differs from the design on purpose: a line of each group in turn. Tests `SystemMessagesTests.AfterAnUpdate_WhatsNewHoldsSixLinesInTotal_…`, `AGroupWithFewLinesLeavesItsTurnsToTheOthers_…`. |
| 58 | What's new: All releases, Got it | met | messages | Seen by keyboard: Got it stores the build, Help › What's new opens it again, focus returns to Help. Test `SystemMessagesTests.GotIt_RemembersTheBuild_AndHelpOpensTheNoticeAgain`. |
| 59 | One-time tip slot | met | frame, keys, messages | frame: test `ShellMarkupTests.TheFrame_IsInOneOrder_…`; not seen with a tip in it. keys: seen, the tip and "The tour waits" land in `#tip-slot`. messages: its place and margins seen, the Overview and Tune tips alone and under What's new, at the three widths. |
| 60 | Overview header: title, subtitle with node count, live stamp | met | overview | Seen. |
| 61 | Time window 5, 15, 60 min; hidden without history | met | overview | Seen: each button, the cards follow. Switched off with its reason when there is no history: by test only, `WithoutMonitoring_TheWindowStaysInPlaceSwitchedOff_…`. |
| 62 | All models and Add model | met | overview | Seen. |
| 63 | Red callout: live data or node state could not be read | met | overview | By test only, `AFailedReading_KeepsTheLastOne_NamesWhatWasNotRead_AndOffersReadAgain`. Not checked in a browser (overview.md, section 5). |
| 64 | Amber callout: monitoring is not running, no history | met | overview | By test only, `WithoutMonitoring_…`. Not checked in a browser (overview.md, section 5). |
| 65 | Green callout after adding a model: Go to Models, Tune it, Benchmark | met | overview | Seen with `/?added=fake-chat-small`: three links, Dismiss by keyboard, the toast, focus on the page head. |
| 66 | Query keys node, model, added | met | overview | Seen: all three in the address and read back from it. |
| 67 | Node scope rail: All nodes card and one card per node (ring, name, state, beads), page… | met | overview | Met as the Scope control. Seen. Ten or more nodes: by test only, `Overview_TenOrMoreNodes_AreAllInTheOneScopeControl`. The node waiting for approval: by test only (the note's SH-04 line). |
| 68 | Scope: pick a node, pick it again or All nodes to unscope | met | overview | Seen, by keyboard. |
| 69 | KPI Generation tok/s | met | overview | Seen (the note's one line for the four traffic tiles). |
| 70 | KPI Requests req/min | met | overview | Seen (the note's one line for the four traffic tiles). |
| 71 | KPI TTFT p95 of the slowest Ready model | met | overview | The tile seen (the note's one line for the four traffic tiles). Naming the slowest Ready model: by test only, `KpiStrip_ShowsFleetNumbersFromHistory_…`. |
| 72 | KPI Error rate | met | overview | Seen as the tile Failed requests (the note's one line for the four traffic tiles). The router's figure is in Fleet totals, seen. |
| 73 | KPI Traffic 'No requests' with its reason | met | overview | By test only, `Kpis_NoReadyModel_SayNoTrafficOnce`, `IdleReadyModel_NoFinishedRequests_SaysNoTrafficOnce`. |
| 74 | KPI Memory free and GPU | met | overview | Seen on two nodes. One node: by test only, `AFailedReading_…` (memory), `KpiStrip_…` (GPU). The tile is "Memory free", not "Host memory free" (overview.md, section 3). |
| 75 | KPI trend line over the window | met | overview | Seen. The note does not say how the phone width, where the design hides the trend, was checked. |
| 76 | Signal: title and the (i) explanation | met | overview | Seen; Esc closes the explanation. |
| 77 | Signal: total tok/s and the facts Ready, Run · wait, In flight, Errors | met | overview | Seen: Run · wait and In flight in Signal, the other three as tiles. |
| 78 | Signal chart: stacked generation per model, legend, axis, time labels, hidden table with… | met | overview | Seen; the table for screen readers by test, `SignalChart_StacksTheModels_…`. |
| 79 | Signal: GPU heat strip, one row per node or GPU | met | overview | Seen. |
| 80 | Signal: empty text | met | overview | By test only, `SignalChart_WithNothingToPlot_SaysWhy_…`. |
| 81 | Fleet today: Requests served since a date | met | overview | Seen (the note's one line for Fleet totals: Served, Tokens, Crash-free, Failed). |
| 82 | Fleet today: Tokens today | met | overview | Seen (the note's one line for Fleet totals). |
| 83 | Fleet today: Crash-free streak | met | overview | Seen (the note's one line for Fleet totals). Seen and not looked into: after a fake model was stopped and started the card read "Crash-free < 1 min · since a crash" (overview.md, section 5). |
| 84 | Fleet today: Error budget left | met | overview | The Fleet totals line says "Error budget left is in Service level". Service level's three levels seen: on target, not measured. |
| 85 | Empty state 'No models yet': Add from a folder, Download from Hugging Face | met | overview, keys | overview: by test only, `AnEmptyFleet_LeadsWithTheNextStep_BeforeAnyFigure`, `AnEmptyFleetOfSeveralNodes_…`; the first-run page was not checked in a browser. keys: the tour's hook met, the card not seen. |
| 86 | Service level: availability, error budget, latency, each with value, word and bar | met | overview | Seen: on target, not measured. Watch and below target: by test only, `ServiceLevel_SaysWhereEachLevelStandsInAWord_…`. |
| 87 | Service level: streak chips (zero-error streak, crash-free, Ready) | met | overview | Met as the card's note: by test only, `TheZeroErrorStreak_IsTheNoteOfServiceLevel`. Crash-free is in Fleet totals, Ready is a tile (seen). |
| 88 | Leaderboard: title and note with node and window | met | overview | Seen, whole fleet and scoped. |
| 89 | Leaderboard columns: model, state, tok/s, Run · wait, KV cache, TTFT p95, requests and… | met | overview | Seen at 1366 and 1920 px; at 400 px the table scrolls sideways inside its card. |
| 90 | Leaderboard: sort by a column header | met | overview | Met as the Sort select. Seen. |
| 91 | Leaderboard: select a row to open the readout; Esc closes | met | overview | Seen by keyboard; focus returns to the row's button. |
| 92 | Leaderboard: Show all nodes when scoped | met | overview | Seen: "All nodes" in the scoped card and in the Scope control. |
| 93 | Leaderboard: 'N not running' fold with name, state and where | met | overview | Seen for Stopped and Starting (one fake model stopped, then started). Failed and Stopping: by test only, `ModelsThatAreNotRunning_AreListed_FailedFirst_…`. |
| 94 | Leaderboard: empty row 'No model is Ready' | met | overview | By test only, `EmptyHistoryShowsCollectingAndNoModelsEmptyStates`. |
| 95 | Readout with nothing selected: a panel that says 'Select a model' | met | overview | Met: there is none. Seen. |
| 96 | Readout of a model: head, hero figures, stamina bars, four figure groups, router… | met | overview | Seen at 1366 and 1920 px. |
| 97 | Readout actions: Logs, Benchmark, Tune, job chip, Close | met | overview | Seen: Logs, Benchmark, Tune, Open model, Close. The job chip: by test only, `AModelBusyWithABenchmark_SaysSo_…`. |
| 98 | Readout: why a Ready model has no metrics | met | overview | By test only, `TheReadoutOfAModelWithoutEngineFigures_StaysOpenOverARefresh_…`. |
| 99 | Nodes section: heading and 'N Ready of N models' | met | overview | Seen. |
| 100 | Node panel: ring, name link, state, draining, platform, stale and not-placed notes… | met | overview | Seen for Online. Degraded, Draining, Offline and the reasons: by test only, `DegradedAndDrainingNodes_ShowTheirStateAndReasons_…`, `NodeStates_FollowTheCache_…`. |
| 101 | Node facts: GPU %, temperature and power, peak used, model disk free, downloads | met | overview | Seen. Downloads: by test only, `Deck_NodePanels_ShowPeakMemory_ModelDisk_AndDownloads`. |
| 102 | 'Not reported by this node' | met | overview | Met as "not reported". Seen on demo-dgx (GPU use). |
| 103 | Node panel: Running list of Ready models with tok/s | met | overview | Seen in the scoped view ("Ready here"). |
| 104 | Single node: memory headroom bar | met | overview | Seen in the scoped view, with every part in words. A fleet of one node: by test only, `MemoryBar_PrintsEveryValueInItsLegend`. |
| 105 | History for a scoped or single node: tiles and charts, unified and discrete variants | met | overview | Seen for the unified node (2 charts) and the node with two GPUs (4 charts). |
| 106 | Next links: Try a model, Connect a client, Run a model | met | overview | Seen. |
| 107 | /monitoring redirects to Overview and keeps node and model | met | overview, auth | overview: seen. auth: seen, `/monitoring?node=demo-pc` opens `/?node=demo-pc`; Not found lists it with what it keeps. |
| 108 | Sign in page without the shell: brand, title, lede | met | auth | Seen at three widths, two themes. With admin login on, the page logs one script error (`blazor.web.js` asks for `/_blazor/initializers`); left for the lead (auth.md, section 3). |
| 109 | Sign in: Admin password field and Sign in button, keeps returnUrl | met | auth | Seen: sign-in lands on the page first asked for. |
| 110 | Sign in: one error 'Wrong password, or too many attempts' | met | auth | Seen: wrong password under the field; pause and expired form each with a notice and the button off with its reason. |
| 111 | Sign in: foot note about API clients | met | auth | Seen. |
| 112 | Sign in: the rate limit answers with a text page, 'Too many attempts. Try again in a… | met | auth | Seen: the paused state counts down from 60 s and reloads itself to the plain form. |
| 113 | Sign in: an expired form token is reported as a wrong password | met | auth | Seen: its own notice with Reload; the password was not checked. |
| 114 | Sign in: after Sign out or a password change the page gives no message | met | auth | Seen: both notices. |
| 115 | Admin profile: Change admin password panel with three fields and 'Change password and… | met | auth | Seen: three fields, the hint, the dialog before anything is sent. |
| 116 | Admin profile: one error paragraph for every refusal | met | auth | Seen: wrong current, too short and no match each on its field. |
| 117 | Admin profile: 'Admin login is disabled' text | met | auth | Seen: a notice in place of the form, Sign out off with the reason. |
| 118 | Admin profile: collapsed 'Reset a forgotten password' steps | met | auth | Seen: the card on Admin profile and the dialog behind the link on Sign in. |
| 119 | Admin profile: reached from the person icon only | met | frame, keys, auth | frame: met, except Find: account menu and its own second bar. keys: the Find entry by bUnit `Find_ListsEveryPageOfTheMenu`, seen in the list. auth: seen, account menu, second bar, and Find lists "Account › Admin profile". |
| 120 | Admin profile: a new password equal to the current one is refused | met | auth | The browser check seen; the server's refusal by test only. |
| 121 | Admin profile: rate limit and expired form answer with a bare 429 or 400 | met | auth | Seen: both states on the page, the session kept. |
| 122 | Admin profile: a password change ends every session | met | auth | Seen with two browsers signed in: both answer 401 after the change. |
| 123 | Audit name of the signed-in admin (admin: plus a code for the session) | met | auth | Seen on the page; that it is the name in the audit log by test only. |
| 124 | Error page: title, red callout, request ID with where to look | met | auth | Seen with Copy (the clipboard holds the ID); without an ID by test only. A request that really failed: by test only (the demo runs in Development, where the framework shows its own error page). |
| 125 | Error page: no button or link | met | auth, keys | auth: seen, Reload, Overview, Activity, Back, Find; the object's link by test only. keys (the hooks): `data-activity-open` by `keys.py`; the `data-find-open` check was skipped in its branch, where no such element existed. |
| 126 | Not found: title and 'Nothing lives at this address' | met | auth | Seen: the address, the missing model named, the closest name. Differs from the design: `/models/<wrong>/overview` is answered by the model page, not by Not found (auth.md, section 3). |
| 127 | Not found: Go to Dashboard, See all models | met | auth, keys | auth: seen, Overview, All models, All nodes, Find. keys (the Find hook): its `keys.py` check was skipped in its branch. |
| 128 | PageHeader: optional back link, focusable H1, subtitle slot, actions slot | met | overview, auth | overview: the page head seen. auth: seen on the three pages with the shell; the badge follows the stamp. |
| 129 | ConfirmDialog: title, body, Cancel and Confirm, Esc cancels, no close button, confirm… | met | overview, auth | overview: the Start dialog seen. auth: seen, focus on Cancel, Esc returns it; what a refusal does is a row of the dialog's body. |
| 130 | Drawer: side panel with close button, Esc and outside click | met | overview | Seen as the readout (the note's one line for PageHeader, ConfirmDialog, Drawer, EmptyState). The Activity panel is row 15. |
| 131 | RowMenu: '⋯' menu with keyboard support | no note |  | No coverage entry. Outside the lists: keys.md, section 3, "Row menus (`data-row-menu`): kept; seen"; frame.md, section 6, the Help and account menus driven by keyboard at 1366 and 400. |
| 132 | NodeFilter: segmented radios up to four nodes, a select above | met | overview | Seen as the Scope control and the Nodes rows (the note's one line for NodeFilter, NodeCard and NodeGroup). The node filter on Models is not named. |
| 133 | NodeCard and NodeGroup: Overview node cards and panels | met | overview | Seen as the Scope control and the Nodes rows (the note's one line for NodeFilter, NodeCard and NodeGroup). |
| 134 | AgentUpdatePanel on a node: versions, states, Update now, notes | partly | overview | The note says partly: the degraded node's button on the Overview is "Open node", by test only. No note names the panel on the node's page. |
| 135 | EmptyState: title, text, actions | partly | overview, auth | Notes differ. overview: met, by test only. auth: partly, Not found does not use EmptyState; it is two cards, as the design's fragment draws it. |
| 136 | RingGauge and LoadPips: memory ring, KV cache ring, Run · wait pips | met | overview | Seen as numbers with bars (the note's one line for RingGauge and LoadPips, Legend and BarList, LineChart). |
| 137 | Legend and BarList: chart legends and ranked bars | met | overview | Seen as the Signal legend (the note's one line for RingGauge and LoadPips, Legend and BarList, LineChart). |
| 138 | LineChart: history charts with help | met | overview | Seen as the scoped charts (the note's one line for RingGauge and LoadPips, Legend and BarList, LineChart). |

## Findings: _src/findings/10-shell-overview.tsv

| Finding | Row | State | Package | How checked |
|---|---|---|---|---|
| SH-01 | The tour starts from Help or from the first-run card on Overview and no longer opens by… | met | keys, overview, messages | keys: `keys.py`; the card against a real pause banner seen at 1366 and 400, no overlap on any step. The wait: with a stand-in banner only, as no banner carries `data-needs-action` yet (messages). overview: its part met, the first-run button by test only. messages: `data-needs-action` is on recovery mode and the takeover banner only; seen in the DOM, tests in `SystemMessagesTests` and `TakeoverBannerTests`. |
| SH-02 | The menu is five goals (Overview, Serve, Evaluate, Operate, Access) with the goal's… | met | frame, keys, auth | frame (the menu): as XC-01. keys (the tour): "met in text", `TourScriptTests`; steps 1 and 9 not seen in its branch. auth: seen for Admin profile. |
| SH-03 | Overview has no badge. The attention count is on the Activity button (with the words… | met | frame, keys, overview, demo | frame: seen, Overview has no badge. keys: the label seen at 1920 ("Nothing needs you"), hidden at 1366; "4 need you" by bUnit only. overview: the Generation tile seen. demo: "4 need you" read in `attention`. |
| SH-04 | There is no rail. Overview's Scope control names every node with its state as a word… | met | frame, overview | frame (its part): no rail. overview: seen for Online; the node waiting for approval by test only, `ScopedToTheNodeThatWaitsForApproval_…`. |
| SH-05 | The count opens the Activity panel from every page: each item names the model, node or… | met | frame, keys, overview, demo | keys: met, "as the Activity panel row above", which reads "partly seen" (row 15 of the coverage table). overview: met, empty state seen, items by test only. frame: "not met in this branch alone", left to keys. demo: four items read in `attention`. |
| SH-06 | Every chip is a link and says what it means in words: 'Admin login is off' opens Admin… | met | frame, auth | frame: seen, three chips, each a link with words, a title that says what to do, and the place it opens. auth: seen for Admin profile. Several windows listed in Activity: no note (row 7 of the coverage table). |
| SH-07 | Tour, shortcuts and What's new each have one entry point, the Help menu (shortcuts also… | met | frame, keys | frame: seen and tested, one Help menu; no button for the tour or the shortcuts elsewhere in the shell. keys: the hooks, `keys.py`. The What's new entry has no behaviour until the messages package (frame.md, section 1). |
| SH-08 | Under 640 px the five goals are a labelled second row of the top bar, so Operate (nodes)… | met | frame | Seen at 400. |
| SH-09 | There is no rail to scroll. The top menu is 44 px and the sub-menu one row; both fit at… | partly | frame, keys | keys: its part met, `keys.py` "fit": no layer makes the page wider at 400, 1366, 1920, both themes. frame: not on its list, no state given; `shellwidth.py`, every 10 px from 320 to 1920 on three routes, plain and stressed: no problem. Open: no note names the fit at 1366x768. |
| SH-10 | The '/v1 open' chip follows the live key count and goes away when the first key is… | met | frame | Seen in the browser and tested, as row 9 of the coverage table (the note's one line for SH-10 and D-15). |
| SH-11 | The paused chip opens the job's page; for a restore it opens Restore, where the restore… | met | frame, messages | The job's page seen; Restore by tests (the note's one line for SH-11 and D-14). messages: both recovery banners link to Restore (rows 44, 51). |
| SH-12 | What's new holds six lines in total, newest first, with 'n of m' per group, and its… | met | messages | As row 57. |
| SH-13 | The Error page has Reload the page, Overview, Activity, Back, a link to the object of… | met | auth, keys | auth: seen, the object's link by test only; a request that really failed by test only. keys: the hooks, as row 125 of the coverage table. |
| SH-14 | The recovery banner has an Open Restore button; the 'option is still set' notice links… | met | messages | As rows 44 and 45: recovery mode seen; the "still set" line by test only. |
| SH-15 | 'a' (Add a model) and 'n' (New chat) are listed under Anywhere. 'On this page' holds… | met | keys | bUnit `ShortcutsTests`, seen. |
| FL-01 | State words and figures are never cut: the check finds no clipped text at 1366, 1920 or… | met | overview | `check.py` at three widths; seen. |
| FL-02 | Each request figure says what it counts. The Requests tile is 'finished · engine… | met | overview | Seen; test `RequestFigures_SayWhatTheyCount_…`. |
| FL-03 | State 'First run' leads with the next step: Add from a folder, Download from Hugging… | met | overview | By test only. |
| FL-04 | The group 'Not running · 3' is always open in the Leaderboard. Each row links to the… | met | overview | Seen for Stopped and Starting; Failed by test only. |
| FL-05 | There is no 'Select a model' panel. The readout is a side panel opened by the Readout… | met | overview | Seen. |
| FL-20 | The KPI strip, Needs you, the Leaderboard, Signal, the Nodes card and Service level all… | met | overview | Seen on both nodes. |
| FL-21 | At 1920 px the page is the full width and exactly one window (1,080 px): the cards… | met | overview | Seen: 1,080 px. |
| FL-22 | A node row shows its models' failures: node-b reads '1 Ready of 2 · 1 failed' with a… | met | overview | "1 Ready of 2 · 1 stopped" seen; failed by test only, `ANodeRowWithSeveralFailedModels_…`. |
| CC-03 | Folded into SH-09: the navigation is two rows at the top and needs no scrolling at… | no note |  | No note names CC-03. Its text says it is folded into SH-09; see SH-09. |
| OP-10 | Both pages say Overview, the menu's name, on the button and in the text. | met | auth | Seen: both pages say Overview. |
| AC-12 | Wrong password is printed under the field. Too many tries and an expired form each have… | met | auth | Seen: all five states. |
| AC-13 | The account button is labelled 'admin' and its menu names 'Admin profile and password'… | met | auth | Seen; the server's "same as current" by test only. |
| D-13 | The recovery banner uses the shared banner styles with its own warning look, not the… | met | messages | As row 44: the banner is `c-banner c-banner--bad` from `c.css`; seen in `recovery`. |
| D-14 | Same as SH-11: during a restore the chip opens Restore, so no link is built from an… | met | frame, messages | The job's page seen; Restore by tests (the note's one line for SH-11 and D-14). messages: both recovery banners link to Restore (rows 44, 51). |
| D-15 | Same as SH-10: the chip is computed from the live key count on every reading. | met | frame | Seen in the browser and tested, as row 9 of the coverage table (the note's one line for SH-10 and D-15). |
| D-16 | There is one Ready count: models in the Ready state out of all models. The top bar… | met | frame, overview | frame (the top bar's part): tests `DashboardGroupingTests.Ready_IsTheReadyState_InTheTopBar_NotAKpiReading`, `ShellPartsTests.ACount_…`; seen, "Ready 4 / 4" in the bar and "4 of 4 models" on Models. overview: seen on the tile, the board and the node rows, also in the minute after a stop. |

## Findings: _src/findings/00-cross.tsv

| Finding | Row | State | Package | How checked |
|---|---|---|---|---|
| XC-01 | Every screen has one place. The top bar holds five goals and a second bar under it holds… | met | frame, overview, auth | frame: every route has a place: `NavMapTests`, `ShellPartsTests.EveryRouteTemplate_…`, `…EveryRoutablePage_IsCoveredByTheTemplatesAbove`; `shellwidth.py --routes all` on the 30 routes with a shell. auth: seen for Admin profile. overview: "the frame's". Three entries of the design have no route yet. |
| XC-02 | A model name opens the model's Overview from every screen, and a failed model shows its… | partly | keys, overview, auth | Each note covers its part. keys: no address built in a script, `ObjectLinksUsageTests.NoScript_BuildsAnObjectAddress`. overview: seen in the Leaderboard and "Not running" rows; Needs you by test only. auth: seen on Not found. Open: the rest of the finding has no note. |
| XC-03 | One rule on every screen: an action asks first when it stops serving, restarts a model… | partly | keys, auth | keys (its part): `n` asks first when a chat is open, `keys.py` with a real chat. auth (as changes.md 0.3): seen, the password change asks first and names what ends. Open: the other actions the finding names have no note. |
| XC-04 | Every action reports its outcome next to the control or in the save bar that stays at… | partly | auth | No note lists XC-04. auth lists its rule as changes.md 0.4: met, seen, every refusal comes back to the page it was sent from. Open: every other screen, no note. |
| XC-05 | Failure text follows one pattern: the object, the cause in plain words, the next step as… | no note |  | No entry in any note. |
| XC-06 | A disabled control has its reason as visible text next to it. The option C check script… | partly | auth | No note lists XC-06. auth lists its rule as changes.md 0.5: met, seen on Sign in, the change button and Sign out; `check.py` finds no control without a reason. Open: every other screen, no note. |
| XC-07 | What the user comes to check is on screen on arrival: what needs the operator and why… | met | overview | Seen: Needs you, node state and memory in words, the open "Not running" group. The note names the Overview only; the other screens the finding names have no note. |
| XC-08 | Each figure appears once per screen, with the window or source it counts. Long lists are… | met | overview | Seen: every tile and card head says its window or "since start". The note names the Overview only; the other screens the finding names have no note. |
| XC-09 | One set of components in one stylesheet: one dialog, one drawer, one field pattern, one… | met | auth | Seen: the shared card, field, dialog and date format on the four pages. The other screens the finding names have no note. |
| XC-10 | One definition per count, used by the top bar, the Overview and the Models list: Ready… | partly | frame, overview, auth | frame: the top bar's part met (tests as D-16). overview: met, seen whole fleet and scoped; Failed apart from Stopped by test only, `ANodePanel_NamesFailedModelsApart_NeverAsStopped`. Open: the Models list, left to its phase; auth: "not this package". |
| XC-11 | No table drops a column or scrolls sideways inside its card at 1366 px and wider; the… | partly | auth, overview | No note lists XC-11. auth lists its rule as changes.md 0.7: met, seen, 12 states at three widths in two themes, none scrolls sideways. overview.md: at 400 px the Leaderboard scrolls sideways inside its card, "as in the design". Open: the other screens. |
| XC-12 | Done in the design: every state is an icon plus a word; no value is only in a tooltip… | partly | keys | keys (its part): contrast of the layers, `keys.py` "contrast": every text node of the open panel, Find, list and tour card, both themes. Open: the rest of the finding has no note; the table's own verdict is "partly". |
| XC-13 | The Capabilities panel and the Recovery banner are drawn with the shared card and banner… | partly | auth, messages | messages: the Recovery banner is the shared banner (row 44), seen. auth: each page's layout rules are in its own `.razor.css`. Open: the Capabilities panel is on the model's page, a later phase. |

## Rows with no note

| Table | Row | Text | What the notes hold | Which package (a guess) |
|---|---|---|---|---|
| `_src/cov/10-shell-overview.tsv` | 131 | RowMenu: '⋯' menu with keyboard support | No coverage entry. Outside the lists: keys.md, section 3, "Row menus (`data-row-menu`): kept; seen"; frame.md, section 6, the Help and account menus driven by keyboard at 1366 and 400. | Guess: frame (the Help and account menus are its files) and keys (`wwwroot/js/shell.js` holds the `data-row-menu` keyboard). The row menus on Models are a page of a later phase. |
| `_src/findings/10-shell-overview.tsv` | CC-03 | Folded into SH-09: the navigation is two rows at the top and needs no scrolling at… | No note names CC-03. Its text says it is folded into SH-09; see SH-09. | Guess: frame (the top bar and the second bar). |
| `_src/findings/00-cross.tsv` | XC-05 | Failure text follows one pattern: the object, the cause in plain words, the next step as… | No entry in any note. | Guess: no phase 1 package. The screens it names (Playground, Publishing, Evidence Board, model pages, job runner) are not in the ownership table of `BUILD-PHASE1.md`. |
