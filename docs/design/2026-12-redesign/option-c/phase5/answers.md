# Phase 5 package: answers (the owner's answers on phase 4, 15 Dec)

## 1. What it is and where it stands

Two of the owner's answers on phase 4, and a check of a third.

- **A. Back and Forward are covered by the unsaved-changes question.** One shared part, `Components/Ui/LeaveGuard.razor`,
  and one history hook in `wwwroot/js/shell.js` that it talks to. Scenarios mounts it (its `Scenarios.razor.js` is gone).
  The model editor mounts the same part in wave 2 and 3 (section 2).
- **B. One date format everywhere**: "9 Dec 21:40", the year only when it is not this year, through `UiFormat.ShortDate`.
  Saved runs, Benchmark and Tune and every other rebuilt page of phases 1 to 4 that printed a date another way now use
  it; where a page showed the full time, the element keeps it in its `title` (`UiFormat.RunTime`). Page by page: 3.3.
- **C. Publishing (answer 1)**: nothing in this package touches it (3.4).

State: done. Built, unit tests and bUnit tests, seen in the browser on the demo (port 8094), `tools/ui-check/leave.py`
(new, reusable) passes, check/contrast/keys results and screenshots in section 4 and 5.

Files changed:

- new `src/MirbadLLM.Web/Components/Ui/LeaveGuard.razor`; `wwwroot/js/shell.js` (the hook, and `go()` of the shortcuts
  loads in full while a page is held); `Pages/Scenarios.razor` (mounts the part); deleted `Pages/Scenarios.razor.js`
- `UiFormat.cs` (`ShortDate` takes the clock; `RunTime` is the tooltip); `Pages/SavedRuns.razor`,
  `Pages/ModelBenchmark.razor`, `Pages/ModelTune.razor`, `Pages/EvaluateSummary.razor`, `Pages/ModelOverview.razor`,
  `Ui/ModelCapabilityPanel.razor` (its own `When` is gone), `Ui/BenchmarkCompare.razor`, `Ui/EvidenceBoard.razor`,
  `Ui/SuiteBaselineResults.razor`, `JobRecoveryWatch.cs` (job titles)
- tests: new `LeaveGuardTests.cs` (6), new `UiFormatDateTests.cs` (4), `ScenariosPageTests.cs` (one test rewritten, one
  new), and the expected text of `SavedRunsPageTests`, `ModelBenchmarkPageTests`, `ModelBenchmarkHistoryTests`,
  `ModelTunePageTests`, `FleetStatusTests`, `ModelWorkspaceTests.Overview`
- new `tools/ui-check/leave.py` (a reusable browser check; the lead owns `tools/ui-check/*`, so it is a new file and
  no other file there changed)

## 2. What another package may rely on: how a page mounts LeaveGuard

```razor
<LeaveGuard @ref="_guard" Dirty="Dirty" OnAsk="AskToLeave" />
```

Put it anywhere inside the page (Scenarios has it first inside `<CPage>`). It draws nothing visible: a `NavigationLock`
and `<span hidden data-leave-guard="dirty|clean" data-testid="leave-guard">` holding
`<button data-leave-ask data-testid="leave-guard-ask">`. One per page.

Parameters:

- `Dirty` (bool): the page has changes that leaving would drop. Pass the page's own "has unsaved changes" (Scenarios:
  `Dirty`, the form differs from the revision it opened). Do not turn it off yourself when the user says yes: the part
  stops holding by itself once it lets a navigation go.
- `OnAsk` (`EventCallback<string?>`): the user tried to leave while `Dirty`. Open the page's own question here. The
  argument is the address of an app navigation (`NavigationManager.NavigateTo`, for example a button of the page), or
  null for Back or Forward (the page's own address is already back in the address bar). The page may word the question
  the same for both (Scenarios does: "Discard and leave").

Methods the page calls on the part (`@ref`):

- `await _guard.LeaveAsync()` when the user confirms (Scenarios: the question's confirm button, after its own discard
  logic). The held navigation happens once: the address, or the same Back or Forward step again. If nothing is held
  (the user already said no) it does nothing.
- `_guard.Stay()` when the user says no (Scenarios: `ConfirmDialog`'s `OnCancel`, which also runs for Esc and the close
  button). It drops the held navigation; the page stays held.

What happens while `Dirty`:

| The user | What happens | Where |
|---|---|---|
| presses Back or Forward (also a jump from the history list) to another page | the address stays the page's own, `OnAsk(null)`; yes takes the step, no keeps the page | shell.js hook |
| triggers an app navigation (`NavigateTo`) | held, `OnAsk(address)`; yes navigates there | `NavigationLock` in the part |
| clicks a link of the bars or of the page, or presses a shortcut that leads somewhere ("g m") | the page loads in full, so the browser asks its own question | shell.js turns enhanced navigation off for that click (`data-enhance-nav="false"` on `<body>`) |
| reloads, closes the tab, types an address | the browser's own question | `ConfirmExternalNavigation` |
| moves to a hash of the same page (`#placement`) | nothing in the way | the hook compares the page without the hash |

With `Dirty` false nothing is in the way, and a page without the part is not affected.

The hook, in `shell.js` ("Leaving a page with unsaved changes"), reads only `[data-leave-guard="dirty"]` and the
`[data-leave-ask]` inside it, and offers `window.mirbadllmLeave.go()` (called by `LeaveAsync`). How it holds a step:
Blazor's enhanced navigation pushes entries with an empty `history.state` and its own `popstate` listener runs before
any the shell adds, so neither Blazor's `NavigationLock` nor a `popstate` listener can stop a Back. The hook listens to
the Navigation API's `navigate` event, which comes before the address moves: for a traversal to another page while a
guard is dirty it cancels it, presses the button and keeps the entry's key; `go()` traverses to that key. When the
browser does not let the traversal be cancelled, the `popstate` fallback puts the address back with `history.go` and
asks the same way (Blazor then loads the page again by enhanced navigation and keeps the live form; seen, 4.2).
Without the Navigation API (it also gives the size of a step), Back and Forward are not held, as before this package.

For the model editor (wave 2, settings; wave 3, new): mount the part with the editor's own "has unsaved changes" (the
save bar's), open the editor's own question in `OnAsk`, call `LeaveAsync()` from its confirm and `Stay()` from its
cancel. Its tests: render the editor, make a change, then click `[data-testid=leave-guard-ask]` (what the hook does for
Back) and check the question; `NavigationManager.NavigateTo` checks the app navigation; set up
`JSInterop.SetupVoid("mirbadllmLeave.go")` and check it is invoked once after the confirm (`ScenariosPageTests.BackOr…`
is a model). In the browser: `python tools/ui-check/leave.py --url … --route /models/<id>/settings --field <a field>
--dialog <the question's data-testid> --before /models --after /models/<id>/overview --link "[data-testid=goal-serve]"`.

Dates: `UiFormat.ShortDate(at)` for any date the editor prints; `title="@UiFormat.RunTime(at)"` where the old editor
showed the full time (the old editor prints no date that I found).

## 3. Decisions and differences

### 3.1 Back and Forward: what the browser lets a page do

- Phase 4 read Back as "enhanced navigation bypasses NavigationLock". Reading `blazor.web.js` (10.0.16) and trying it:
  enhanced navigation calls `history.pushState(null, …)`, so the entries carry no index, and its `popstate` listener is
  registered at `Blazor.start` before `shell.js` loads; a capture listener on `window` still runs after it in Chromium,
  so `stopImmediatePropagation` cannot stop the load. A first cut built on `history.state._index` (Blazor's
  NavigationLock way) never fired for that reason. The Navigation API's `navigate` event is the one place that comes
  first, so the hook holds the step there.
- The page's question is asked for Back and Forward too (not the browser's), with the address already back. Links keep
  the browser's question, as in phase 4 ("a link and a reload still ask as before").
- A shortcut that leads somewhere ("g m", "g e", …) used `Blazor.navigateTo` and left a dirty Scenarios silently. While
  a guard is dirty it now loads the page in full, so the browser asks, as for a link. One condition in `go()`.
- Seen in Chromium: after a cancelled traversal, a second script-started `history.forward()` fired no `navigate` event at
  all, while the browser's own Back and Forward (`page.go_back()`/`go_forward()` in Playwright, as its buttons) were held
  every time. `leave.py` therefore drives the browser's own Back and Forward.
- A Back or Forward into another document (the page before was loaded in full) cannot be cancelled by a page; the
  browser asks its own question there (beforeunload), as for a reload.
- Not covered: browsers without the Navigation API (Back and Forward then leave without a question, as before); a step
  whose `navigate` event is not cancellable falls back to putting the address back (tested by forcing that path, 4.2).
  The browser decides the words of its own question (links, reload).
- Name: `LeaveGuard` (kept from the brief: it guards leaving).

### 3.2 Scenarios

Its question, words and buttons are unchanged ("Stay and keep editing" / "Discard and leave" when leaving, "Discard and
open" inside the page). `OnLeaving`, `_leaving`, the JS module and `IAsyncDisposable` are gone; `AskToLeave` opens the
question for both an app navigation and Back/Forward, and `DiscardAndGoAsync` calls `LeaveAsync()` when leaving. The
dialog's `OnCancel` calls `Stay()`. Save as revision is untouched (its tests pass).

### 3.3 Dates, page by page (XC-09 for phases 1 to 5)

The one format: `UiFormat.ShortDate(at, now = null)` = "9 Dec 21:40" in the controller's local time, "9 Dec 2025 21:40"
when the year is not this year (the year of `now`, so tests can fix the clock). The tooltip: `UiFormat.RunTime` =
"2026-12-09 21:40", plus " UTC" when the controller runs in UTC (the container does). A tooltip is on every element that
prints a date and showed the full time before; text inside a sentence, a dialog title, an `aria-label`, a callout title
or a toast has no element of its own and shows the short date only.

| Page (route) | Dates now | Before |
|---|---|---|
| Overview `/` | Served tile: kept "since 3 Nov" (day only, UTC), see below | |
| Model overview `/models/{id}/overview` | capability checked and next try, benchmark links (tooltip), tuning and failure sentences | own `When`: "9 Dec 21:40 UTC" |
| Benchmark `/models/{id}/benchmark` | result lead, history rows, compare headers (tooltip); failed callout, publish and withdraw titles, aria-labels | `RunTime` "2026-12-09 21:40 UTC" |
| Tune `/models/{id}/tune` | run note, live line, latest finished, history links (tooltip); callout, table labels | `RunTime` |
| Run a suite `/benchmark-jobs` | job titles "Game build suite · 9 Dec 13:00" (`JobRecovery.Title`) | `RunTime` |
| Evaluate `/evaluate` | every-model links (tooltip), figure notes, needs-you sentences, last job | links: own `When` with " UTC"; figure notes "9 Dec" (no time) |
| Evidence Board `/jobs`, `/jobs?job=` | job titles, a result's other job (tooltip), "Inspect in 9 Dec 10:30", compared job in the baseline header | `RunTime`; "Inspect in 9 Dec" |
| Saved runs `/benchmark-history…` | newest-run column and run names "Benchmark · 12 Dec 09:15" (tooltip), result lead and tuning line (tooltip), "since"/"on" of a publication (tooltip), the publication in the Delete dialog (tooltip), dialog titles, toasts | `RunTime` and "yyyy-MM-dd HH:mm" |
| Results library, Publishing, Scenarios, Reviews | unchanged: already `ShortDate` (phase 4) | |
| Top bar, Activity, the sub-menu's job name | job titles as above | `RunTime` |

Left as they are, because they are not a date:

- a time of today alone: Activity "at 21:40" and "until about 21:40", Chat "should end at about", the Overview's "reading
  from 21:40 UTC", Models "Last good reading 21:40:05 UTC" and "Ready at 21:40 UTC", Logs line stamps and "Paused at
  21:40:05 UTC" (the log's clock), Run a suite "Checked 21:40" and "queued at 21:40", Scenarios "Revision 3 saved at
  14:22";
- durations and clocks: "took 4m 12s", elapsed clocks, "Updated 5 s ago" stamps, the sign-in pause countdown.
- The Overview's Served tile keeps "since 3 Nov": "since 15 Dec 05:11" does not fit the tile at 1366 (103 px of text in
  92, `check.py` "clip"; 99 at 1920) and `StatTile`'s detail has no tooltip of its own. Both are the lead's (`c.css`
  `.c-kpi .c-d` is `nowrap`, `Ui/StatTile`). The lead decides: let the detail wrap, or give StatTile a detail tooltip
  and print the short date. Not changed here.
- The Error page's "9 Dec 21:40 UTC": the same short format with the zone on purpose, because it is the master's UTC
  clock and the reader matches it against the log (which prints UTC). Left as it is.

Pages of later phases keep their format, for their phase to move:

- Backup (phase 6 or later): `RunTime` "2026-12-09 21:40 UTC" (last run, next run, files, fleet backup, preview, valid
  until, job started).
- Releases: day groups "Dec 9" over the year, entries `RunTime`.
- Nodes: certificate expiry "2026-12-09" (UTC), last seen; node detail "expires 2026-12-09"; node dialogs (certificate
  rotated "expires 2026-12-09"); Add node's join command "expires 2026-12-09 21:40 UTC" (`JoinCommandView`).
- Services: uptime is a duration (not a date).
- Access: API keys "created 2026-12-09 21:40", "Last used"; tokens "Updated" (both "yyyy-MM-dd HH:mm", local time).
- The model editor (this phase, wave 2 and 3): prints no date today; contract 4.

### 3.4 Publishing (owner's answer 1)

Publishing keeps "Published since …" for an unpaired installation with Check and Withdraw off. This package does not
touch `AlmanacSettings.razor` or the publish/withdraw parts; its dates already used `ShortDate` and still do.

## 4. Coverage

| Row | State | How checked |
|---|---|---|
| BT-09 (`_src/findings/40-library.tsv:4`), changes.md 5.10: unsaved edits ask first, also on leaving the page; phase 4 rated Back and Forward not covered (phase4/coverage.md, BT-09 cell; phase4/scenarios.md 3.2) | met (Back and Forward now covered on Scenarios) | `LeaveGuardTests` (6), `ScenariosPageTests.BackOrForward_WithUnsavedEdits…` and `LeavingThePage_WithUnsavedEdits…`; `leave.py` on the demo (`library`): Back and Forward ask, Stay keeps the edit and the address, the yes goes, a clean Back goes at once, a link, "g m" and a reload get the browser's question; seen at 1366 dark (`answers-scenarios-back-1366.png`) |
| XC-09 (`_src/findings/00-cross.tsv:9`), the date part, phases 1 to 5 | partly: met on the rebuilt pages of phases 1 to 4 but the Overview's Served tile, which keeps "since 3 Nov" for lack of room (3.3, the lead's call); the model editor's part is contract 4 (wave 2, 3) | `UiFormatDateTests` (this year, another year, local time, tooltip); page tests updated to the new text and tooltips (`SavedRunsPageTests.TheRunAddress…`, `ModelBenchmarkHistoryTests`, `ModelWorkspaceTests.Overview`, …); seen at 1366 dark on Saved runs, Benchmark and Tune (`answers-*-1366.png`) |
| `_src/cov/25-model-editor.tsv:96` (Model settings: the save bar with unsaved changes, MO-09), the leaving part | partly: the part exists; settings mounts it (wave 2) | section 2 |
| XC-09 phase 4 "partly" in saved's words (dates were `RunTime`) | met | as XC-09 |

## 5. For the lead

- `tools/ui-check/leave.py` is new and reusable (any page with LeaveGuard; parameters in its docstring). It drives the
  browser's own Back and Forward and dismisses the browser's questions; it changes nothing on the demo.
- No `c.css` rule wanted. No `routes.json` change.
- The model editor packages: section 2.
- The Served tile of the Overview (3.3): a wrap rule for `.c-kpi .c-d` at desktop widths, or a detail tooltip in
  `StatTile`, would let it print the short date; until then it keeps "since 3 Nov".
- `ModelCapabilityPanel.When` is removed; a package that called it uses `UiFormat.ShortDate`.
- `UiFormat.RunTime` stays: the tooltip, and the date of Backup and Releases until their phase.

Checks run (container `mirbadllm-p5-answers` on 8094, stopped at the end):

- `check.py --no-others` and `contrast.py --no-others` on the routes this package changed: `/`, `scenarios`, `evaluate`,
  `benchmark-jobs`, `jobs`, `jobs?job=…d3b001`, `benchmark-history`, `benchmark-history/fake-coder` (and `?run=` of the
  published benchmark and of the tuning run), `benchmark-history/fake-retired`, `models/fake-coder/overview`,
  `…/benchmark`, `…/tune`, `benchmarks`, `almanac-publisher`; with `attention,jobs` also `models/fake-vision/overview`,
  `models/fake-archive/tune`, `…/benchmark`, `jobs?job=…d3a001` and `…d3b002`.
  - `library`: 1 problem, the Served tile's "since 15 Dec 05:11" clipped at 1366 (3.3); reverted, so the tile is as
    before; the other 15 routes clean; contrast 4,582 text nodes, 0 under the floor.
  - calm (no state), after the revert: 0 problems on 16 routes; contrast 2,400 nodes, 0 under.
  - `attention,jobs`: 0 problems on 21 routes; contrast 6,260 nodes, 0 under.
  check.py opened every dialog and closed it with Esc; nothing changed.
- `keys.py` (in `library`): 186 of 186.
- `leave.py` (in `library`): 20 of 20 (forward, back, clean, link, key, reload). The same run with the `navigate`
  holding switched off in a copy of `shell.js` (served in place of the image's by Playwright) checks the `popstate`
  fallback: 20 of 20. A Back into another document (Scenarios loaded in full): the browser asked (beforeunload) and the
  page stayed.
- Screenshots at 1366 dark: `answers-scenarios-back-1366.png` (the Back question; the address is still `/scenarios`),
  `answers-saved-runs-1366.png` (1.15x, 880 px, as in phase 4), `answers-benchmark-1366.png` (1.01x),
  `answers-tune-1366.png` (1.08x). On the three, every date reads "12 Dec 09:15" and its element's `title` is
  "2026-12-12 09:15 UTC" (read from the page by script; no "yyyy-MM-dd" left in their text).
- Last full run on this branch (code of 8709ce3): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings 0 errors;
  `dotnet test tests/MirbadLLM.UnitTests` 6,650 total, 6,637 passed, 13 skipped, 0 failed (6,640 before: 11 tests
  added, `CapabilityDates_…` of `ModelWorkspaceTests.Overview` replaced by `UiFormatDateTests`).
