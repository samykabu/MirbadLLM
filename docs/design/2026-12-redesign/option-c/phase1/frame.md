# Phase 1, package A1 "Frame": notes

Branch `redesign/c-phase1-frame`, cut from the spine (7ea22bc). Written by the worker that finished the package.

## 1. What the package is, and its state

The frame of every page: `Components/Layout/MainLayout.razor`, the top bar (`TopBar`, `TopBarLive`), the second bar
(`SubNav`), the counts, readouts and chips (`ShellStatus.cs`), the Help menu, the account menu, the theme button, the
old pages inside the new frame, `Components/App.razor`, `wwwroot/c.css` (the two "product additions, phase 1"
sections at its end) and `wwwroot/js/frame.js`.

State: done. Built with 0 warnings and 0 errors, the unit tests pass (totals in section 6), and it was seen in a
browser on the demo image at 400, 1366 and 1920 px, dark and light.

Parts that are placeholders in this branch, as planned: the Activity button and panel, Find, the shortcuts list,
the tour (package keys) and What's new (package messages). The Find button and the "What's new" entry of Help
therefore do nothing here; `check.py` reports both as "no behaviour", which is true until those packages land.

## 2. The WIP commit (80855e5): what was kept, what was changed

Kept as written, after reading each part against the design, `changes.md` and the product before the change:

- `MainLayout.razor`, `TopBar.razor`, `TopBarLive.razor`, `SubNav.razor`, `AccountMenu.razor`, `App.razor`, the
  removal of `StatusReadout`, `RailCounts`, `RailNodes` and `KitSampleLayout`, the `help` icon, the `interop.js` edit
  (the scroll offset of the node health heading reads the two bars).
- `ShellStatus.cs`, except the definition of the Evaluate count (below).
- The tests: `ShellPartsTests`, `ShellMarkupTests`, `DashboardGroupingTests.Shell.cs` and the edits to
  `DashboardGroupingTests*.cs`, `NodesPageTests`, `TakeoverBannerTests`, `UiComponentTests`. I compared every test
  the WIP removed with `git show 7ea22bc:tests/...`; section 5 lists where each promise is checked now.

Changed, each because of something measured or seen:

1. **Three tests still asserted the old shell** and failed (the WIP had never been run to the end):
   `HardeningTests.SkipLink_…`, `HardeningTests.ShortcutsHelp_…`, `AuthFlowTests.AuthDisabled_…`. Updated to the new
   markup.
2. **The Evaluate count counted the wrong jobs.** The WIP counted every running job of kind Benchmark. In the
   browser a benchmark started on a model's own page put "1 job running" on Evaluate and on Evidence Board, and the
   board it led to was empty. The count is now the scenario jobs with a live runner, which is what the board shows
   as running: `ModelJobService.ScenarioPlansRunning` (new, one read-only property in
   `src/MirbadLLM.Orchestration/Benchmarking/ScenarioBatches.cs`). A benchmark or tuning run of one model is not
   counted there; the paused chip leads to it.
3. **The second bar did not show the current page on a phone.** `frame.js` scrolled the bar before the circuit
   replaced the server's markup, so at 400 px Playground stayed cut off at the edge. `frame.js` now follows the
   island (it is replaced when the circuit attaches, and marks another page after a navigation).
4. **The system-messages rule in `c.css` always matched.** `TakeoverBanner` keeps two closed `<dialog>` elements in
   the page, so `.c-notices:has(> :not(:empty):not(.c-ui))` was true with no notice showing. A rebuilt page then sat
   12 px lower inside `<main>` and `measure.py` reported 600 differences against the design. The rule leaves dialogs
   out now; `measure.py` is back to 149 of 150 parts equal (the one left is `main`'s own line height, see section 3).
5. **The order in which the top bar gives up content.** The WIP gave up the readouts before "Ctrl K" and the
   account name, and the goal names and the brand word before the words on the chips. With the demo's two chips the
   goals were icons under 1,230 px, and with three chips at 1366 px; with one chip the readouts left at 1366 px
   although dropping "Ctrl K" was enough. The order now follows the design's breakpoints (Find label, Activity
   words, Gen, "Ctrl K", account name, readouts), then the chips give up their words one at a time, the first chip
   first, then the goal names and the brand word. What was given up on the way and did not help comes back. A last
   step ("tight", the phone's spacing) was added: with three chips and a two-digit count the account button was cut
   at 650 px.
6. **The old page frame at 1920 px.** An old page is 1,440 px wide at most (`app.css`). Without the rail that left
   456 px empty at its right. Inside the frame an old page now gets the rail's 240 px at every window width
   (`.c-oldframe > *`, 1,680 px at most), so the room at its right on a wide screen is what it was.
7. **Help menu:** "What's new in v 1.0.0" had a gap after "v" (the menu row is a flex box). One span fixes it.
8. **Tools:** `shellwidth.py` got `--widths` and `--routes all`, and its "wide" line says whether the widest element
   is in the shell or in the page; `oldpages.py` got `--root`. Both are described in `tools/ui-check/README.md`.

Added tests: the Evaluate count and the job's name in the second bar on a real running scenario job
(`ModelJobServiceTests`, the test that holds a job at a gate), Sign out on a signed-in page
(`AuthFlowTests.LogoutClearsTheCookie`), the order of the system messages (`TakeoverBannerTests`).

## 3. Decisions, and where the build differs from the design

- **Nodes readout.** The design's sample reads "3 / 4" and counts the node that waits for approval in the total. The
  product never counted such a node (it holds no models), and `changes.md` does not change that. The readout is the
  nodes that serve (Online or Degraded) of the nodes that hold models; its title names the ones that wait
  ("2 of 2 nodes online · 1 waits for approval").
- **Chips against readouts.** The design's bar at 1366 px has almost no room left, and its sample has no chip.
  When a chip does not fit beside the readouts, the readouts go before the chip's words: they are repeated on
  Overview, a chip's message is nowhere else, and SH-06 asks for words. Measured on the demo, at 10 px steps: with
  no chip the bar follows the design (brand word from 710 px, goal names from 1,010, readouts from 1,250, "Ctrl K"
  and "admin" from 1,360, Gen from 1,510, the Find label from 1,760). With one chip at 1366 px the readouts and
  the chip both show and only "Ctrl K" goes. With two chips (the demo as it starts: no password, no key) the
  readouts show from 1,500 px, both chips have their words from 1,230 px, and the goal names and the brand word
  keep their widths. If the owner wants the readouts to win, move `'readouts'` after `'chip3'` in `ORDER` in
  `frame.js`; nothing else changes.
- **Account menu with admin login off.** The old shell always had Log out; with no admin password it led to a
  Sign in page that cannot be passed. The menu now says "No sign-out: admin login is off" in its place, and Admin
  profile says what to set. This is a change of behaviour that `changes.md` does not name; it came with the WIP and
  I kept it because the old button was a dead end. To undo it, delete the `@if (LoginOff)` branch in
  `AccountMenu.razor` and the test `WithAdminLoginOff_TheAccountMenuHasNoSignOut_AndSaysWhy`.
- **Evaluate count.** See item 2 of section 2. A standalone sweep, which the board lists under "Standalone
  records" while a model's own benchmark job runs, is not counted either.
- **Menus.** Help and the account menu are native popovers with the keyboard of every menu of the console
  (`js/shell.js`, `[data-row-menu]`), the pattern phase 0 chose for `RowMenu`. Under 640 px a menu opens as a sheet
  at the bottom of the window, as `RowMenu` does. The design's "Show design notes" entry is a review aid and is
  left out.
- **Chips on a phone.** Under 640 px the chips are a row of their own, with their words, between the buttons and
  the goals. The design's phone screenshot has no chip, so this is not drawn.
- **Focus order on a phone.** The goals come before the buttons in the markup and are drawn after them under
  640 px (the design does the same with `order`). Tab reaches the goals first.
- **An old page inside the frame** keeps `app.css`'s `.main` padding and its `.page`, outside any `c-ui`. It is
  240 px wider than it was (the rail's width). `--ss-statusbar-h` is set to `--c-bars` on `<body>`: 80 px with both
  bars, 44 px on a page with the top bar only, 0 under 640 px, where the bars scroll away. Old pages use it for
  sticky offsets and window-high panes.
- **`main` is not inside `c-ui`** (contract 1), so its own line height is `app.css`'s 21 px, where the design's
  page has 20.3 px. Nothing inherits it: a rebuilt page's root is `c-page c-ui`.
- **Not in this branch:** Evaluate › Summary, Operate › Add node, Overview › System messages (no route; spine).

## 4. The coverage list

"Seen" means I looked at it in a browser on the demo (two nodes, four fake models, no password, no key). The demo
has no failed model and no node problem, so those counts were checked in tests only.

### Rows of `_src/cov/10-shell-overview.tsv`

| Row | State | How checked |
|---|---|---|
| Menu button (hamburger) under 960 px | met | Seen at 400 (goals are a second row with names), 700 (icons, names in `aria-label`) and 1366 dark. `shellwidth.py`: five goals on screen with a name at every 10 px from 320 to 1920. Test `ShellMarkupTests.Shell_HasTheSkipLinkTheTwoBarsAndTheReadouts_AndNoRailDrawerOrBottomBar`. |
| Brand lockup, link to Overview | met | Seen. `shellwidth.py` with the chips hidden: the word shows from 710 px at 10 px steps (design: 700). Test `ShellPartsTests.TheStaticPartOfTheTopBar_…`. |
| Readouts on one node | partly: the frame's part is met | Ready is in the top bar and links to Models: test `DashboardGroupingTests.SingleNode_TheTopBarShowsReadyAndNodes_…` (the demo has two nodes, so one node was not seen). Free memory and GPU use as Overview tiles: package overview. Attention on the Activity button: package keys. |
| Readouts on several nodes | met | Seen at 1920 dark, and at 1366 with one chip: "Ready 4 / 4" opens Models, "Nodes 2 / 2" opens Nodes (links read in the browser). With the chips hidden, readouts from 1,250 px and Gen from 1,510 px (10 px steps). Tests `ShellPartsTests.TheReadouts_AreLinksToModelsAndNodes`, `DashboardGroupingTests.Generation_…`, `…SeveralNodes_…`. Differences: section 3, first two items. |
| Chip "N nodes not serving / offline" | met (the frame's part) | No chip; the node is in the Operate count. Tests `DashboardGroupingTests.SeveralNodes_ShowTheNodeCount_AndAProblemNodeIsInTheOperateCount_NotAChip`, `…AnIncompatibleNode_…`. Not seen: the demo has no node problem. The Activity item: package keys. |
| Chip "Node degraded" | met (the frame's part) | Same tests. Not seen. |
| Paused chip | met | Seen at 1366 dark and at 400: a benchmark of fake-coder in the demo gave "demo-dgx paused · 4 min"; clicking it opened `models/fake-coder/benchmark`; it left without a reload when the benchmark was stopped. Restore, tuning and a job's serving restoration: tests `ShellPartsTests.ThePausedChip_…`, `DashboardGroupingTests.ThePausedChip_…`. Several windows: the chip's title lists them; the Activity list is package keys. |
| Chip "Admin login disabled" | met | Seen: "Admin login is off", a link; clicking it opened Admin profile. Tests `ShellPartsTests.AdminLoginOff_…`, `ShellMarkupTests.WithNoAdminPassword_…`, `AuthFlowTests.AuthDisabled_…`. What Admin profile says: package auth. |
| Chip "/v1 open: no API keys" | met | Seen: the chip opened API keys; I created a key in the demo and the chip left within 2 s with no reload, and "API keys" got the count 1. Test `ShellPartsTests.V1Open_IsALinkToApiKeys_AndGoesWhenTheFirstKeyIsCreated_WithoutAReload`, `…V1IsNotCalledOpen_…`. |
| Take the tour button | met (the entry) | Seen: Help › Take the tour started the tour (today's `tour.js`). Test `ShellPartsTests.TheHelpMenu_…`. The tour itself: package keys. |
| Keyboard shortcuts button | met (the entry) | Seen: Help › Keyboard shortcuts opened the list; Esc closed it and focus went back to Help. Same test, and `HardeningTests.ShortcutsHelp_…`. |
| Theme toggle | met | Seen: Enter on the button switched dark to light and back. Test `ShellMarkupTests.ThemeToggle_…`. |
| Admin profile icon | met | Seen: the button reads "admin" at 1366 and 1920 and is an icon at 400; `shellwidth.py`: the name shows from 1,360 px. Its menu holds "Admin profile and password". Test `ShellPartsTests.TheAccountMenu_IsNamed_…`. |
| Log out | met (the frame's part), by tests only | Sign out is a POST to `/logout` in the account menu: tests `ShellPartsTests.TheAccountMenu_…`, `AuthFlowTests.LogoutClearsTheCookie` (a signed-in page carries the form). Not seen: the demo has no password, and there the menu says why there is no Sign out (seen; section 3). The Sign out button of Admin profile and "You are signed out": package auth. |
| Fleet attention issue menu | not met in this branch alone | The list is the Activity panel (package keys) and Overview's card (package overview). The frame holds the list and its counts: tests `DashboardGroupingTests.TheCounts_FollowTheAttentionList_…`, `…TheCounts_AndTheAttentionList_Agree_AndRefreshTogether`. |
| Side rail, a drawer under 960 px | met | Seen: no rail; both bars stay at the top from 641 px (`shellwidth.py` "rows": top bar 44 px and sticky, second bar 36 px). Test as in the first row. |
| Rail item Overview with a badge | met (the frame's part) | Seen: Overview has no count. Gen readout: test `DashboardGroupingTests.Generation_…`. The Generation tile: package overview. |
| Rail group Run | met | Seen: Serve with Models, Add model, Install from recipe, Playground; Access. The failed count on Serve and on Models: test `ShellPartsTests.AFailedModel_IsCountedOnServeAndOnModels_InRed_…`; not seen (no failed model in the demo). |
| Rail group Benchmarks | met | Seen: the seven pages of Evaluate. `NavMapTests`. Summary has no route yet. |
| Rail group Fleet | met | Seen: Operate, "Nodes 2 / 2". The count of nodes that need you: tests in `DashboardGroupingTests.Shell.cs`; not seen. |
| Rail node list | the frame's part only | The list went with the rail. The page's node is named at the right end of the second bar (seen: "Operate / Nodes / demo-dgx"; test `DashboardGroupingTests.OnANodesPage_…`). State words and memory per node: Overview's Scope control and Nodes card, package overview. |
| Rail group Admin | met | Seen: Backups, Restore, Releases under Operate; Restore marks itself with `?tab=restore` (test `ShellMarkupTests.APage_MarksItsGoalAndItsPage_…`). |
| Rail foot: Take the tour | met | Help menu only: `ShellMarkupTests.TopBar_HoldsTheFiveGoalsInOrder_AndTheHelpMenuKeepsWhatTheRailsFootHeld` (one `data-tour-start` on the page). |
| Rail foot: Docs & website | met | Seen in the Help menu; same test. |
| Rail foot: version card | met (the entries) | Seen: "What's new in v1.0.0" and Releases. What the first one opens: package messages. |
| Rail foot: "? Keys" | met | Help menu only; same test. |
| Pages outside the rail: Services, Profile | met | Seen: Services under Operate; `/profile` shows "Account / Admin profile". `NavMapTests`, `ShellPartsTests.EveryRouteTemplate_…`. |
| Active item highlight | met | Seen on Models, a model's Settings, a node, Backup, Evidence Board, Playground, API keys, Admin profile. Tests `ShellPartsTests.EveryRouteTemplate_MarksItsGoalAndItsPage_AndPrintsItsTrail`, `ShellMarkupTests.APage_…`. |
| Phone bottom bar | met | Seen at 400: five goals with names. A count on a goal at 400 was seen once, on Evaluate, on the build before the count's definition changed (section 2, item 2); the styles are the same. |
| Banner order above every page | met | Read in the code, and test `TakeoverBannerTests.TheLayoutHostsTheBannerOnEveryPageAndItWrapsAtPhoneWidth`. Seen with one banner (API paused) above an old page and above `/dev/kit`. |
| One-time tip slot | met | Test `ShellMarkupTests.TheFrame_IsInOneOrder_…`. Not seen with a tip in it. |
| Admin profile: reached from the person icon only | met, except Find | Account menu and its own second bar. The entry in Find: package keys. |

Rows left to other packages, as the task says: the shortcuts dialog and its three lists, the tour's entry points,
the page error bar (its markup and behaviour are unchanged in `MainLayout`).

### Findings

| Finding | State | How checked |
|---|---|---|
| XC-01 | met | Every route has a place: `NavMapTests`, `ShellPartsTests.EveryRouteTemplate_…` and `…EveryRoutablePage_IsCoveredByTheTemplatesAbove`. `shellwidth.py --routes all`: the top bar with its five goals on the 30 routes of `routes.json` that have a shell. |
| XC-10 | the top bar's part is met | Ready and the counts are `FleetStatus`'s: tests `DashboardGroupingTests.Ready_IsTheReadyState_InTheTopBar_NotAKpiReading`, `ShellPartsTests.ACount_…`. Seen: "Ready 4 / 4" in the bar and "4 of 4 models" on Models. Overview and Models: their packages and phases. |
| SH-02 | met (the menu) | As XC-01. The tour's steps: package keys. |
| SH-03 | met (the frame's part) | Overview has no badge (seen). The count on Activity: package keys. |
| SH-04 | met (the frame's part) | No rail. The Scope control: package overview. |
| SH-05 | not met in this branch alone | Package keys. |
| SH-06 | met | Seen: three chips, each a link with words, a title that says what to do, and the place it opens. |
| SH-07 | met | Seen and tested: one Help menu; no button for the tour or the shortcuts elsewhere in the shell. |
| SH-08 | met | Seen at 400. |
| SH-10, D-15 | met | Seen in the browser and tested (the "/v1 open" row above). |
| SH-11, D-14 | met | The job's page seen; Restore by tests. |
| D-16 | the top bar's part is met | As XC-10. |

Also checked, though not on my list: SH-09 (the top bar does not scroll sideways). `shellwidth.py`, every 10 px
from 320 to 1920 on `/models`, `/nodes/demo-dgx` and `/not-found`, plain and stressed: no problem.

## 5. Where the promises of the removed tests are checked now

| Removed (at 7ea22bc) | Now |
|---|---|
| `DashboardGroupingTests.Attention_CountsThePendingNodeAndTheJob_…` | `…Shell.cs`: `TheCounts_FollowTheAttentionList_ThePendingNodeAndTheJobAreOnIt_AStartingModelIsNot` (the list is read from `ShellStatus.Fleet`; drawing it is the Activity panel's test, package keys) |
| `…Ready_IsTheReadyState_InTheStatusBarAndTheRail_…` | `Ready_IsTheReadyState_InTheTopBar_NotAKpiReading` |
| `…ThePausedChip_OpensRestoreForARestore_…` | same name, on `TopBarLive` |
| `…SingleNode_…AddsTheSharedAttentionReadout` and its fixture | `SingleNode_KeepsMemoryHeadroom` (kept half) and `SingleNode_TheTopBarShowsReadyAndNodes_FreeMemoryAndGpuUseAreOverviewsTiles` |
| `…RailGeneration_…` | `Generation_SumsOnlyReadyGenerationModels_AndIgnoresNonfiniteReadings` |
| `…Attention_RailAndStatusAgree_AndRefreshTogether` | `TheCounts_AndTheAttentionList_Agree_AndRefreshTogether` |
| `…Rail_CountsAndNodeTree_…` | `OnANodesPage_TheReadoutsUseRealStates_AndTheSecondBarNamesTheNode`. The node list's state word and memory bar have no shell test any more: they are Overview's (package overview must test them there). |
| `…StatusBar_SeveralNodes_…` | `SeveralNodes_ShowTheNodeCount_AndAProblemNodeIsInTheOperateCount_NotAChip` |
| `…StatusBar_IncompatibleNode_…` | `AnIncompatibleNode_CountsAsNotServing_AndAHealthyFleetHasNoCount` |
| `UiComponentTests.RailCounts_WithoutSources_PrintsMissing` | `ShellPartsTests.WithoutSources_TheReadoutsPrintADash_AndNothingIsCounted` |
| `UiComponentTests.RailCounts_ZeroAttentionIsHidden_AndSubscribersShareOneTimer` | `ShellPartsTests.TheParts_ShareOneRefreshAndOneReading`, `…ACount_HasItsToneAndItsMeaning_AndZeroIsNoCount` |
| `ShellMarkupTests.Shell_HasSkipLinkDrawerToggleAndStatusReadouts` | `Shell_HasTheSkipLinkTheTwoBarsAndTheReadouts_AndNoRailDrawerOrBottomBar` |
| `ShellMarkupTests.Rail_OrdersWatchRunFleetAdmin_AndKeepsFooterControls` | `TopBar_HoldsTheFiveGoalsInOrder_AndTheHelpMenuKeepsWhatTheRailsFootHeld`, `NavMapTests.TheSubMenus_FollowTheDesign` |

## 6. Checks run, and their results

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests`:
  the worker was stopped before its last full run ended. The lead ran the suite on the merge of this branch into
  `redesign/c-phase1` (with the keys package): 5,995 tests, 0 failed, 13 skipped.
- `shellwidth.py` (161 widths, 3 routes, plain and stressed): "the top bar fits at every width".
- `shellwidth.py --routes all --widths 400,1366,1920 --no-stress`: no route is wider than its window. The same run
  against an image built from 7ea22bc found none either, so no page was wide before. `/login` has no shell.
- `oldpages.py capture --root .page` on an image of 7ea22bc and on this branch, then `compare`, for Models, a
  model's Settings and Logs, the node demo-dgx, Backup, the Evidence Board, Playground, Services and API keys at
  1366 dark: 1,231 elements, none added or removed, no class changed. Two differences, both intended: on Models the
  two optional columns (KV cache, Speculative) show, because the page is 240 px wider; on Playground the intro's
  automatic margin is 14.5 px smaller, because the chat pane is 32 px shorter under two bars. The compare exits
  with 1 over that margin.
- `measure.py` (`/dev/kit` against the design's `serve.html`, 1366 and 1920, dark and light): 149 of 150 parts
  equal in each of the four runs; the one left is `main`'s line height (section 3).
- `check.py --only dev/kit --no-others`: 2 problems, both "no behaviour" on the Find button and on "What's new"
  (placeholders of other packages). `contrast.py` the same way: 450 text nodes, 0 under the floor.
- Keyboard, with Playwright at 1366 and 400: the skip link is the first Tab stop and moves focus to `<main>`; Help
  and the account menu open with Enter and Space, the arrows, Home and End move, Esc closes and focus returns to
  the button, Tab closes and moves on. The stops I read had a 2 px outline: the skip link, both menu buttons and
  their entries, the theme button, the first link of the second bar. The account menu was driven with login off
  (one entry); Sign out's place in the menu is checked by its markup test only.
- Looked at, at 400, 1366 and 1920 dark: Models, a model's Settings, the node demo-dgx, Backup, the Evidence Board,
  Playground, `/dev/kit`, Not found, Admin profile. Light: Models at 1366, the node at 400. Also 700 px (goals as
  icons) on Nodes. Six of the screenshots are next to this file (`frame-*.png`): three old pages and the sample in
  the frame at 1366 dark, Models at 400, Models at 1366 light.
- In the demo, to see what it does not show by itself: a benchmark of fake-coder (the paused chip and the banner
  above an old page and above `/dev/kit`), an API key (the "/v1 open" chip leaves), a scenario job on fake-coder
  ("1 job running" on Evaluate and on Evidence Board for the two seconds the job ran; the second bar then named the
  job as the board does: "Evaluate / Evidence Board / Benchmark job · 2026-12-11 14:53 UTC").

Not checked: a failed model, a node problem, a pending node and a restore in a browser (the demo has none; package
demo); a page with the recovery or takeover notice or What's new showing; Sign out in a browser; Safari and Firefox
(the menus use native popovers and CSS anchor positioning, as `RowMenu` does since phase 0; I checked Chromium
only).

## 7. For the lead, when integrating

- **`check.py`** does not know the hooks of contract 3 that are new: `data-find-open`, `data-activity-open`,
  `data-whatsnew-open`. Add them to its `hooks` list when the keys and messages packages are in, or the Find button
  and Help's "What's new" fail every rebuilt route.
- **Package keys.** The frame expects `ActivityButton` to render a direct child of the top bar with the class
  `c-actbtn` (label `c-lbl`, count `c-dot`), as the design draws it; `c.css` and `frame.js` already handle it, and
  `shellwidth.py` stresses the bar with one. `shell.js` still holds the drawer's code (`#sidenav`,
  `[data-nav-toggle]`), which matches nothing now, and `tour.js` anchors its first two steps on
  `[data-tour="nav"]`, `.bottomnav` and `[data-tour="rail-nodes"]`, which are gone: the frame offers
  `data-tour="goals"` on the goals and `data-tour="help"` on the Help button. The menus rely on `shell.js`'s
  `[data-row-menu]` keyboard; keep it. `NodesPageTests` and `HardeningTests` read `ShortcutsDialog.razor` and
  `shell.js` as they are today and will need the keys package's words.
- **Package messages.** A rebuilt notice must carry `c-ui` on its root: the notices container then adds no padding
  and the banner runs the full width. A notice without it gets the old page's side padding (the rule is in `c.css`,
  "the frame of every page"). The page error bar is unchanged. `data-whatsnew-open` is on Help's third entry.
- **Package overview** must not expect `status-free`, `status-gpu`, `status-attention` or any `rail-*` test id;
  they are gone. Kept: `status-readouts`, `status-ready`, `status-nodes`, `status-maintenance`,
  `auth-disabled-banner`, `v1-open-banner`, `theme-toggle`, `logout`, `tour-toggle`, `shortcuts-toggle`,
  `controller-version`, `controller-version-link`. The state word and memory bar of each node, which the rail
  showed, need their test on Overview.
- **Files outside the package that I touched,** each as little as it took:
  `src/MirbadLLM.Orchestration/Benchmarking/ScenarioBatches.cs` (one read-only property, `ScenarioPlansRunning`);
  `wwwroot/interop.js` (WIP: the scroll offset under the bars); `Ui/IconPaths.cs` (WIP: the `help` icon);
  `Pages/KitSample.razor` (WIP: the layout line removed); tests `HardeningTests`, `AuthFlowTests`,
  `ModelJobServiceTests`, `NodesPageTests`, `TakeoverBannerTests`, `UiComponentTests`;
  `tools/ui-check/oldpages.py`, `shellwidth.py`, `README.md`.
- **`app.css`** still holds the rules of the old shell (`.shell`, `.statusbar`, `.sidenav`, `.bottomnav`, the
  readouts). Nothing matches them; phase 8 removes them (phase 0, rule 6).
- **Decisions the owner may want to see,** both in section 3: the account menu with login off (a change of
  behaviour `changes.md` does not name), and the readouts giving way to two or more chips at 1366 px.
