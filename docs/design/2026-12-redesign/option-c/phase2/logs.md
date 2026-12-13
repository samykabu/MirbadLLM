# Phase 2, package "logs": a model's log

Branch `redesign/c-phase2-logs`, worktree `work/c-p2-logs`, preview port 8094. Design screen `model-logs`
(`_src/pages/model-logs.html`). Routes `/models/{id}/logs`.

## 1. What the package is and its state

State: in work. The page is built and tested; the browser checks and the screenshots are being done. This section
is rewritten when they are.

The package rebuilds `Pages/Logs.razor` as one window: the model's header, then one card whose pane is the only
part that scrolls. It adds what `changes.md` 2.28 to 2.31 name: a lost or ended stream is said and can be joined
again, the page says "No output yet" after 30 s, a find box, a level filter, Pause, Wrap, Timestamps and Jump to
end, wording without "container" and "ss-<id>", and a Download that says what it holds.

History: the first worker was stopped by an account limit after it had written the page, its stylesheet, its script
and `LogLines.cs` (commit 048005e, never built). The second worker read that work part by part, built it, kept it,
and changed five things (section 3, "Changed in the first worker's page"); it wrote the tests and these notes.

Files:

| File | What |
|---|---|
| `src/MirbadLLM.Web/Components/Pages/Logs.razor` | the page |
| `src/MirbadLLM.Web/Components/Pages/Logs.razor.css` | layout only: the one-window rule, the pane, the notices |
| `src/MirbadLLM.Web/Components/Pages/Logs.razor.js` | where the pane stands: follow, "at the end", bring a match into view |
| `src/MirbadLLM.Web/LogLines.cs` | new: the level word of a line, and where the find text is in it |
| `tests/MirbadLLM.UnitTests/Web/LogsTests.cs` | new: 22 bUnit tests of the page |
| `tests/MirbadLLM.UnitTests/Web/LogLinesTests.cs` | new: 27 cases for `LogLines` |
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
  `log-none` with `log-ask`, and `{id}-why` for the reason of an off button (`log-pause-why`, `log-download-why`,
  `log-end-why`).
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

### Where it differs from the design

| Design | Built | Why |
|---|---|---|
| Timestamps on; footer "times are node-a's clock" | off; "times are UTC, when this console received the line" | decision 2: the node sends no time |
| "… 178 earlier lines above (the tail of the previous hour)" | not drawn | the page cannot know what is older than the 200 lines it asked for; the footer says what it read |
| Errors · 2 counts the traceback line under the ERROR line | only lines with a level word | decision 1 |
| Follow is an unchecked switch while there is no stream | off, with "no stream to follow" beside it | a switch that can be pressed and does nothing is a dead control (changes.md 0.5) |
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

To be filled in row by row when the browser checks are done.

## 5. For the lead, when integrating

To be filled in.
