# Phase 2, package "logs": a model's log

Branch `redesign/c-phase2-logs`, worktree `work/c-p2-logs`, preview port 8094. Design screen `model-logs`
(`_src/pages/model-logs.html`). Routes `/models/{id}/logs`.

## 1. What the package is and its state

State: done. Built, tested, seen in the browser, checked with `check.py`, `contrast.py` and `keys.py` in the calm and
the `attention` fleet. What nobody could see in a browser is named in section 4 ("Rests on tests only").

The package rebuilds `Pages/Logs.razor` as one window: the model's header, then one card whose pane is the only
part that scrolls. It adds what `changes.md` 2.28 to 2.31 name: a lost or ended stream is said and can be joined
again, the page says "No output yet" after 30 s, a find box, a level filter, Pause, Wrap, Timestamps and Jump to
end, wording without "container" and "ss-<id>", and a Download that says what it holds.

History: the first worker was stopped by an account limit after it had written the page, its stylesheet, its script
and `LogLines.cs` (commit 048005e, never built). The second worker read that work part by part, built it, kept it,
and changed what section 3 lists under "Changed in the first worker's page"; it wrote the tests and these notes.

Files:

| File | What |
|---|---|
| `src/MirbadLLM.Web/Components/Pages/Logs.razor` | the page |
| `src/MirbadLLM.Web/Components/Pages/Logs.razor.css` | layout only: the one-window rule, the pane, the notices |
| `src/MirbadLLM.Web/Components/Pages/Logs.razor.js` | where the pane stands: follow, "at the end", bring a match into view |
| `src/MirbadLLM.Web/LogLines.cs` | new: the level word of a line, and where the find text is in it |
| `tests/MirbadLLM.UnitTests/Web/LogsTests.cs` | new: 23 bUnit tests of the page (26 cases) |
| `tests/MirbadLLM.UnitTests/Web/LogLinesTests.cs` | new: 4 tests of `LogLines` (26 cases) |
| `tests/MirbadLLM.UnitTests/Web/PagesTests.cs` | not changed: its two Logs tests still hold (the models package owns the rest of the file) |

No file of another package or of the lead is changed.

## 2. What another package may call or rely on

- **The address.** `ObjectLinks.ModelLogs(id)` (`models/{id}/logs`), as before. The page takes no query.
- **The page under the header.** `<ModelHeader ModelId=… Current="logs" StatusChanged=… />` is the first row of
  `<CPage TestId="logs">`. The page listens to `StatusChanged`: when the header reads Starting or Ready while there
  is no stream, the page asks the node again. The header must keep raising it on load and on every change.
- **`LogLines`** (`MirbadLLM.Web`, public, static): `LogLineLevel Level(string line)`, `int Count(string line, string find)`,
  `IEnumerable<(string Text, bool Match)> Parts(string line, string find)`. `LogLine` is the record of one line on the
  page. Another page that shows runtime output (the failed model's last lines on the Overview) can use `Level` to
  colour a line with `c-e` and `c-w` of `c.css`, so both pages agree on what an error line is.
- **Parameters for tests:** `QuietAfter` (30 s) and `RetryDelays` (2, 5, 10, 20 s; the last repeats).
- **`data-testid`s kept:** `logs-not-found`, `log-container` (also `id="log-container"`, `role="log"`,
  `tabindex="0"`), `log-count`, `log-download`.
- **New:** `logs` (the page), `logs-card`, `log-follow`, `log-pause`, `log-resume`, `log-find`, `log-match`,
  `log-prev`, `log-next`, `log-level-all`, `log-level-warnings`, `log-level-errors`, `log-wrap`, `log-times`,
  `log-source`, `log-end`, the notices `log-paused`, `log-lost`, `log-ended`, `log-no-match`, `log-no-level`, their
  buttons `log-reconnect`, `log-find-clear`, `log-level-clear`, the states in the pane `log-waiting`, `log-quiet`,
  `log-none` with `log-ask`, and `{id}-why` for the reason of an off control (`log-follow-why`, `log-pause-why`,
  `log-download-why`, `log-end-why`).
- **Gone with its element:** the checkbox `#autoscroll` (Follow is a switch button now, `log-follow`).
- The page calls `IModelRuntime.StreamLogsAsync(id, tail: 200, follow: true, ct)` and nothing else of the runtime.
  It reports through the `Toasts` service when one is registered.

## 3. Decisions, and where the build differs from the design

### Decisions

1. **A line's level is the level word it carries.** The product has no level per line: a runtime prints text and
   the node hands it on (`IModelRuntime.StreamLogsAsync` returns strings). `LogLines.Level` reads ERROR, CRITICAL,
   FATAL, `level=error`, `level=fatal` as an error and WARNING, WARN, `level=warn(ing)` as a warning, in capitals
   as runtimes print them. A line that continues an error without such a word (a traceback) has no level; the
   notice of an empty level says so.
2. **Timestamps are the time the master received the line, in UTC, and are off until asked for.** The node sends no
   time per line. The first 200 lines arrive together, so their stamps are the time of the read. A runtime's own
   time, when it prints one, is in the line. The footer says what the stamp is when the switch is on.
3. **One clock on the page: UTC to the second**, written "14:31:07 UTC" in a notice, in the line the page writes
   where it joined the stream again, and as the stamp. The rest of the console shows clock times in the viewer's
   zone to the minute (`shell.js`); 2,000 stamps cannot be rewritten in the browser at each batch, and two zones on
   one page would be worse.
4. **When the page asks again by itself.** After a lost stream: yes, after 2, 5, 10 and then every 20 s. After a
   stream that ended with lines: no, because the node would send the same last lines again; the page waits for
   Reconnect, or for the header to read Starting or Ready. After a stream that ended with nothing while the header
   reads Starting or Ready: yes. A try counts as back when it has held 2 s or delivered a line, so the notice does
   not flicker with each try.
5. **Joining again repeats lines, and the page says where.** The node sends its last 200 lines again on each
   request and the lines carry no id, so the page cannot drop the ones it has. It writes one muted line of its own
   ("… reconnected at 14:31:07 UTC: the last 200 lines the node has now follow, so lines from before the break may
   repeat"). That line is not counted, not searched and not given a level; it is in the downloaded file.
6. **Download holds every line the page has**, whatever the level filter shows and without the lines that wait
   while paused. The toast says so when a filter or Pause is on.
7. **Find does not move the view until Previous, Next or Enter is pressed.** Moving turns Follow off, and typing
   should not do that. Until then the count reads "7 matches", afterwards "1 of 7". Enter is Next, Shift+Enter is
   Previous.
8. **Pause when the stream stops:** the lines that waited are shown and Pause ends, since nothing more can arrive.
9. **Each line is keyed by its number**, so a batch sends the browser the lines that came and the ones that left
   (review MO-22, "re-rendering 2,000 lines every 100 ms"). The server still walks the lines it shows once per
   batch; Pause stops that too.

### Changed in the first worker's page

- Nothing of the model is drawn before the model is read. The first render showed the card with "Log of" and "the
  output" until the registry answered.
- A stream that was replaced no longer keeps its cancellation source until the page goes (a page that asks again
  every 20 s for days kept every one).
- The time of a notice is in its title, as drawn, and in UTC (decision 3). It was in the body, in the viewer's zone.
- "Download the 1 line", "the 1 line shown", "Show all lines": no plural for one. "No output yet" names its wait
  as the page was given it.
- Seen in the browser and changed: a node that cannot be reached read "stopped sending it" (the agent client raises
  `AgentUnreachableException`, which the page did not know); it reads "did not answer" now, and an error the agent
  itself answers with reads "answered with an error". With no stream and no line the toolbar took two rows at
  1366 px, because three reasons stood in it; "no stream to follow" and "no stream to pause" are both "no stream"
  now and the row is one. With Wrap off the lines' own box scrolled sideways, so its bar was under the last line;
  the pane scrolls now.

### Where it differs from the design

| Design | Built | Why |
|---|---|---|
| Timestamps on; footer "times are node-a's clock" | off; "times are UTC, when this console received the line" | decision 2: the node sends no time |
| "… 178 earlier lines above (the tail of the previous hour)" | not drawn | the page cannot know what is older than the 200 lines it asked for; the footer says what it read |
| Errors · 2 counts the traceback line under the ERROR line | only lines with a level word | decision 1 |
| Follow is an unchecked switch while there is no stream | off, with "no stream" beside it | a switch that can be pressed and does nothing is a dead control (changes.md 0.5) |
| Pause off: "no stream to pause" | "no stream" | with the longer words the toolbar needs a second row at 1366 px when Follow and Download are off too |
| Lost: "node-a did not answer" | one of three: "did not answer" (unreachable, timed out), "answered with an error" (the agent refused), "stopped sending it" (anything else) | what the page can tell apart; the exception's text is never shown |
| Pause is off in "No output yet" | on | the stream is open there; Pause is off when there is no stream |
| "Tried again 3 times; next try in 20 s" | "Asked again 3 times; the next try comes 20 s after the last." | no countdown: the page does not render every second for it |
| Ended: "Reconnect reads the last 200 lines of the current run" | "… the last 200 lines the node has now and adds them under these" | the node decides which run that is; the page keeps the old lines |
| No match: "the node keeps the full file" | "Download holds the lines on this page and goes no further back either." | a container's log is not a file the product keeps |
| "No output yet: … vLLM prints its first lines within about 20 s of a start" | no such sentence | a claim about a runtime with no source |
| one state "No output yet" | two: "No output yet" (the stream is open and silent for 30 s) and "No output to show" (the stream ended with nothing: the model is stopped or has not run since its node restarted) | they are different facts with different next steps |
| "1 of 7" as soon as a text is typed | "7 matches", then "1 of 7" after Previous, Next or Enter | decision 7 |
| not drawn | the notice "No line on this page carries an error word" when a level has no line | an empty pane with a pressed filter needs its reason and the way back (KIT rule 10) |
| not drawn | the line "… reconnected at …" | decision 5 |
| Download toast "Saved the 212 lines shown" | "Saved the 212 lines on this page as <id>.log." | decision 6 |
| Not found: the card alone | the title "Logs" above the card | every page has one H1; the header that carries it is not drawn for a model that does not exist |
| 400 px: the page flows with every line | the pane is 70 % of the window high (at least 240 px) and scrolls | 2,000 lines would make a page of 40,000 px; the toolbar and the footer stay near |
| the review aid strip | not built | an aid of the design documents |

## 4. Coverage

"test" names a test of `LogsTests` unless another class is named. "seen" is what the second worker saw in Chromium
on the preview of this branch (port 8094): at 1366 px dark where no size is given; every route also at 400, 1366
and 1920 px, dark and light, calm and `attention`. The demo's models print two lines each, so a long log was seen
with lines added to the pane in the browser (the page's own classes); the scrolling, Jump to end and the colours
were seen that way, the 2,000-line limit rests on its test.

### `_src/cov/20-serve.tsv`

| Row | State | How it was checked |
|---|---|---|
| 1 Logs: ways in | partly: this package's part is met | The address answers and Logs is the current tab on it: test `ThePage_IsTheModelsHeader…`, seen. The header tab is the header package's (merged, seen pressed). The Models row link and menu are the models package's, the Overview's "Open the log" the overview package's; the Playground's failure link is merged (chat). |
| 2 Logs: not-found state | met | test `AnUnknownModel_…` (text "its log", Go to Models is the primary link to `models`, one H1, nothing asked of a node); seen at `/models/fake-vision/logs` in the calm fleet, six sizes and themes; `check.py` |
| 3 Logs: model header on the page | met | test `ThePage_IsTheModelsHeader…`; seen: Stop and Start pressed from the Logs page, the page stayed and followed (the stream ended, then joined again) |
| 4 Logs: "Follow new lines" switch | met | test `FollowNewLines_…`; seen pressed, and by Space and Enter; seen off with its reason on `fake-embed` (Stopped) and `fake-archive` (offline node) in `attention`, and unchecked while paused |
| 5 Logs: source line | met | tests `ThePage_IsTheModelsHeader…` (runtime and node, no "container", no "ss-<id>") and `AModelWithNoNode_…`; seen: "The last 200 lines of the vLLM output on demo-dgx, then live" |
| 6 Logs: line count and "(oldest dropped past 2,000)" | met | tests `ThePage_IsTheModelsHeader…`, `ThePage_KeepsTheNewest2000Lines`; seen with 2 and 4 lines. The limit itself: test only |
| 7 Logs: Download | met | tests `Download_SavesEveryLine…`, `ADownloadTheBrowserRefuses_…`; seen: the browser saved `fake-coder.log` with the two lines and the toast said so. The refusal: test only |
| 8 Logs: log pane with "Waiting for output…" | met | tests `ThePage_IsTheModelsHeader…` (role, tabindex, name), `AnOpenStreamWithNoLine_…` ("Waiting for output…", then "No output yet" with Ask again and Overview). Seen: the pane, its focus by Tab, "No output to show" on `fake-embed`. "Waiting for output…" and "No output yet": test only, every demo model prints at its start |
| 9 Logs: actions the page lacked | met | tests `Pause_…`, `AStreamThatStopsWhilePaused_…`, `Find_MarksEveryMatch…`, `Find_WithNoMatch_…`, `TheLevelFilter_…`, `ALevelWithNoLine_…`, `WrapIsOnAndTimestampsAreOff_…`, `JumpToEnd_…`. Seen: each pressed in the browser; Previous, Next, Enter and Shift+Enter; Jump to end after a scroll by hand on a long log. Lines arriving while paused, and warning and error lines of a real runtime: tests only |
| 10 Logs: Download is off while there are no lines | met | tests `AModelWithNoOutput_…`, `AnOpenStreamWithNoLine_…` ("nothing to download yet"); seen on `fake-embed` and `fake-archive`; `check.py` (no disabled control without a visible reason) |
| 11 Logs: a stream that fails or ends is reported | met | tests `ALostStream_IsSaidAboveTheKeptLines…`, `ALostStream_IsAskedForAgainByThePage…`, `TheCauseOfALostStream_…`, `AStreamThatEnds_…`, `AModelWithNoOutput_…`, `ARunningModelWhoseStreamEndsWithNothing_…`. Seen: "The stream ended" after Stop was pressed, the lines kept, and the page joining again by itself when Start was pressed; "Log stream lost … demo-old did not answer" with "Asked again once" on the offline node. A lost stream with lines kept, and Reconnect after it: tests only |
| 12 Logs: lines are appended in 100 ms batches | met | read in the code (`FlushLoopAsync`, a 100 ms timer; `Drain`); every test that waits for lines goes through it; `Pause_…` for the lines that wait |
| 40 Models: links from a row (… Logs) | not this package | the models package; the address it links to is row 1 |
| 92 Model header: used on … Logs | met for Logs | test `ThePage_IsTheModelsHeader…` (one H1, the served name); seen |
| 98 Model header: tabs | met for Logs | the same test (`model-tab-logs` is the current page); seen. The tabs are the header package's |

### Findings

| Finding | State | How it was checked |
|---|---|---|
| MO-22 (20-serve) | met; the design said "partly" | The toolbar and Jump to end: row 9. Wording: row 5. Re-rendering 2,000 lines every 100 ms: each line has a key, so a batch sends only what changed (read in the code, decision 9); not measured with a busy runtime |
| D-09 (20-serve) | met | row 11 and row 8 |
| XC-04 (00-cross), this page's part | met | the pane says when the stream failed or ended and offers Reconnect (row 11); Download reports in a toast (row 7); Pause, Find and the level filter show their result in place |
| XC-05, this page's part | met | a lost stream names the object, the cause in plain words and the next steps; test `TheCauseOfALostStream_…` checks that no exception text is in the page; seen on `fake-archive` |
| XC-06, this page's part | met | Follow, Pause, Download and Jump to end are off only with the reason beside them, tied by `aria-describedby` (tests through `WhyOff`); `check.py` in both fleets |
| XC-11, this page's part | met | the page is 768 px high in a 1366x768 window and 1080 in 1920x1080, with and without the pause banner of `attention`, measured by `check.py` (1.00x) and by script; no fixed offset in `Logs.razor.css`; only the pane scrolls (seen with a long log). At 400 px the page flows and the pane has its own height |
| XC-12, this page's part | partly | notices are `role="status"`, a lost stream `role="alert"`; the current match is underlined and marked `aria-current`, not coloured only; `contrast.py`: 0 under the floor. No screen reader was run; contrast was measured in the default state of each route, not in Paused, Search or No match |
| XC-01, XC-02, XC-09, XC-13, this page's part | met | the page's place and trail come from phase 1's menu map (seen: Serve / Models / fake-coder); links to the model and the node come from `ObjectLinks` (`ObjectLinksUsageTests` passes); the page is built from `CPage`, `GridRow`, `Card`, `Callout`, `EmptyState`, `ActionButton`; its stylesheet holds layout only. Written by hand, because no part exists: the three switches (`c-switch`), the level control (`c-seg`), the find box |
| XC-03 | nothing to do here | the page has no action that stops, deletes or changes what others see; Stop, Restart and Delete are the header's dialogs |

### `changes.md` and `missed.md`

| Item | State | How |
|---|---|---|
| changes 2.28 a lost or ended stream is reported | met | cov row 11, row 8 |
| changes 2.29 search, level filter, Pause, Wrap, Timestamps, Jump to end | met | cov row 9 |
| changes 2.30 the wording names the runtime and the node | met | cov rows 2 and 5 |
| changes 2.31 Download says what it holds and is off with the reason | met | cov rows 7 and 10 |
| changes 0.4, 0.5 | met | XC-04, XC-06 above |
| missed 2.14 Download is off while the log has no lines | met | cov row 10 |
| missed 2.15 200 lines, then live; the page keeps 2,000; search and Download cover the page only | met | the footer (row 5, 6), the No match notice (test `Find_WithNoMatch_…`), the Download toast |

### Checks run on the final code (840a6cd and the notes after it)

| Check | Result |
|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` (whole project) | 6,325 tests: 6,312 passed, 13 skipped, 0 failed (11 min 58 s), run on 840a6cd; only notes and screenshots changed after it |
| `check.py --only models/fake-coder/logs,models/fake-vision/logs --no-others`, calm | 0 problems; both routes 1.00x at 1366 and 1920; 3 states pressed and 3 dialogs opened on fake-coder |
| the same, `attention` | 0 problems; both 1.00x |
| `check.py` on `models/fake-embed/logs`, `fake-archive/logs`, `fake-reasoner/logs`, `attention` (Stopped, offline node, Starting) | 0 problems; all 1.00x |
| `contrast.py`, the two routes | calm: 182 text nodes, 0 under the floor; `attention`: 322, 0 under the floor |
| `contrast.py` on `fake-embed` and `fake-archive`, `attention` | 346 text nodes, 0 under the floor |
| `keys.py` | calm: 186 of 186; `attention`: 184 of 184, with the two notes phase 1 already has (the Tune page of the model it picks has no Tune button and no tip host) |
| Playwright, by script: every route at 400, 1366 and 1920 px, dark and light, calm and `attention` | no console error, no page wider than its window; one toolbar row at 1366 and 1920 in every state |
| Playwright: the toolbar by mouse and by keyboard, a download, Stop and Start from the header | as the rows above say |

Height (KIT rule 1): 768 px in a 1366x768 window, 1.00x, in every state.

### Rests on tests only

No demo state produces these, so nobody saw them in a browser: lines arriving (the demo prints two lines at a
model's start and no more), so Follow keeping the end in view, Pause counting waiting lines and the 100 ms batches
with a busy runtime; a log longer than the window from a real stream; warning and error lines of a real runtime
and the counts above 0; "Waiting for output…" and "No output yet"; a lost stream that had delivered lines;
"answered with an error" and "stopped sending it"; a download the browser refuses; the 2,000-line limit. Not
checked at all: a real vLLM, llama.cpp or MLX log, the server's cost of a busy log, any browser but Chromium, a
screen reader.

### Screenshots, 1366 px dark, in this folder

`logs-model-logs-1366.png` (the screen, calm), `logs-paused-1366.png`, `logs-search-1366.png`,
`logs-no-match-1366.png`, `logs-no-errors-1366.png`, `logs-timestamps-no-wrap-1366.png`,
`logs-stream-ended-1366.png` (after Stop), `logs-joined-again-1366.png` (after Start), `logs-not-found-1366.png`
(`fake-vision` in the calm fleet); from `attention`: `logs-failed-model-1366.png` (`fake-vision`),
`logs-no-output-1366.png` (`fake-embed`, Stopped), `logs-stream-lost-1366.png` (`fake-archive` on the offline node).
The design's are `_work/shots-c/model-logs-1366.png` and `-Paused`, `-Search`, `-Stream-lost`, `-No-output-yet`.

## 5. For the lead, when integrating

1. **Nothing shared is touched.** No change to `c.css`, `shell.js`, `tools/ui-check/*`, `deploy/demo/*`, `Layout/*`,
   the shared parts, or another package's files. `routes.json` already lists both routes as rebuilt. The merge should
   be clean: the package changes `Pages/Logs.razor`, `.css`, adds `.js`, `LogLines.cs` and two test files.
2. **No rule wanted in `c.css`.** `Logs.razor.css` holds layout only. Two things it does that `c.css` may want one
   day: the one-window rule is the same block as in `Chat.razor.css` (a rebuilt page that locks to the window
   repeats it, since the product has no `c-lock` on the frame); and `.c-log` scrolls by itself (`overflow: auto`),
   which a pane that holds it has to undo when lines do not wrap.
3. **A switch has no part.** This page writes `c-switch` three times by hand (Follow, Wrap, Timestamps), with
   `role="switch"` and `aria-checked`. If Models or the Overview do the same, it is the second screen
   (BUILD-PHASE0 section 3) and a `Switch` part with an off reason is due.
4. **`PagesTests.cs` is not changed.** Its two Logs tests pass and say less than `LogsTests`; the models package
   owns the rest of that file. Nothing in this package's tests needs another package.
5. **Left in place, unused now:** `.log-pane` and `.log-pane--empty` in `app.css` (phase 8 removes). `interop.js`'s
   `scrollToBottom` is still used by the Playground.
6. **The Overview's failed model** shows the last lines of the log. `LogLines.Level` and the classes `c-e`, `c-w`
   would give it the same colours as this page.
7. **Wishes for the demo states:** a fake model that keeps printing (a line every second or so, with a WARNING and
   an ERROR among them, and a few hundred at its start), so Follow, Pause, the counts and a long log can be seen;
   and one that prints nothing, for "No output yet". Today the fake runtime writes two lines per start
   (`FakeRuntimeDriver.cs:140`, `:391`).
8. **For the owner, if asked:** Timestamps are off at first and are the master's receive time in UTC (decisions 2
   and 3). A time per line from the node would need the agent to send one (docker's own timestamps, the file time
   of a process log); that is backend work nobody asked for.
9. The pause notice's toast and a start's toast cover "Jump to end" for their 4 s (bottom right, where the shell
   puts them). Not this package's to move.
