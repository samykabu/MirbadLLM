# Phase 1, package A2: panels and keys

Branch `redesign/c-phase1-keys`, cut from the spine (7ea22bc). Files: `Components/Layout/ActivityButton.razor`,
`ActivityPanel.razor`, `ActivityFeed.cs`, `FindPalette.razor`, `FindIndex.cs`, `Shortcuts.cs`,
`ShortcutsDialog.razor`, their `.razor.css`, `wwwroot/js/shell.js`, `wwwroot/js/tour.js`, their tests, and
`tools/ui-check/keys.py`.

## 1. State

Done in this branch: the Activity button and panel, Find, the shortcuts list and its keys, the tour and the
one-time tips, and the four hooks of contract 3. Built, tested and driven in a browser inside the old shell, which
is the layout this branch still has.

Last full run of `dotnet test tests/MirbadLLM.UnitTests`: 5,922 tests, 0 failed, 13 skipped; the build has 0 warnings
and 0 errors.

Left, and only checkable after the frame is merged: section 5.

## 2. The earlier work (commit 50d9a1e) and what became of it

The earlier session's commit was read part by part against the design, `changes.md` and the old scripts
(`git show 7ea22bc:…`). Its tests had never run and nothing had been opened in a browser.

Kept as written, after checking:

- `ActivityFeed.cs`. Every source it reads exists and says what the panel prints: `ModelJobService.Running`
  (benchmark and tuning jobs, in memory), `LastOutcomeOnNode` (how the last job of each node ended, in memory),
  `IsScenarioPlanRunning`, the saved suite jobs (`BenchmarkStore.ScenarioJobsAsync`, read at most every 15 s for the
  whole process), `BackupScheduler.LastRun`, the model states and the open maintenance windows of the shared
  snapshot. No agent is called. Seen in the browser: a running benchmark with its pause and time left, a starting
  model with its clock, a finished benchmark with its time.
- `ActivityPanel.razor`, `FindIndex.cs`, `FindPalette.razor`, `Shortcuts.cs`, the two dialogs of
  `ShortcutsDialog.razor`, the scoped styles.
- `shell.js`: the layers (Activity, Find), the one table of keys, the addresses read from the shortcuts list.
- `tour.js`: nine steps, no automatic start, the wait for a banner, the card placed off banners, the tips.
- The tests `ActivityFeedTests` (the feed, built from sample data) and `ShellPanelsTests` (bUnit: button, panel,
  Find).

Changed, each because the build or the browser showed it:

| What | Why |
|---|---|
| `ShortcutsTests.cs:252` | The test project did not build (CA1875). |
| `shell.js`, focus when a layer closes (`leaveLayer`) | After Esc closed Find, the focus stayed in Find's hidden field until the next paint. A key pressed at once (`Esc`, `?`) was typed into it and the shortcut did not act. Seen with Playwright. The focus now leaves the layer in the same step, also when a link was followed. |
| `shell.js`, opener gone | When what opened the Activity panel is no longer in the page or not visible (Blazor replaced it), the focus goes to the Activity button. |
| `shell.js`, hooks on links | A link that carries `data-activity-open` or `data-find-open` only opens the layer; it is not followed. |
| `tour.js`, focus at the end | In the frame's Help menu the entry that starts the tour is inside a menu that has closed by then. The focus goes to the Help button (`[data-tour="help"]`) when the starter is not visible. |
| `tour.js`, a replaced element | A step now follows its element when Blazor replaces it (a component's first markup when its circuit starts); the ring stayed on the removed element. |
| `tour.js`, step 7 | "Operate › Nodes: Add node gives…": the design says "Operate › Add node", which is not a page of the menu. |
| `tour.js`, step count | "STEP 3 OF 9" wrapped onto two lines at 400 px. |
| `ShortcutsDialog.razor` | "Overview(g d still works)" had no space: Razor drops white space between text and an element. `HardeningTests` failed on it. |
| `ActivityButton.razor` and its style | With only warnings the count had the busy colour and the label (shown from 1,580 px) the failed colour. The label now follows the count (`c-warn`). |
| Test comments | They named `tools/ui-check/keyboard.py`, which did not exist. The script is `keys.py`. |

## 3. Decisions, and where this differs from the design

- **What the script tests are.** `ShortcutsTests` and `TourScriptTests` read `shell.js` and `tour.js` as text: no
  JavaScript runs in the unit tests. They are kept for what text can guard: the table of keys in the script is the
  list in `Shortcuts.cs` (a key added on one side fails the build), the script holds no address, the tour's steps
  are the nine and their routes exist, `onPage` only shows tips. They do not prove behaviour, and the focus defect
  above passed them. Behaviour is checked by `tools/ui-check/keys.py` in a browser (section 4). It is not part of
  `dotnet test`; the lead decides whether CI runs it.
- **One list of keys.** `Shortcuts.cs` is the source. `ShortcutsDialog` prints it and writes `data-key`,
  `data-href` and `data-alias` on each key; `shell.js` reads the address from there. `keys.py` reads the same list
  from the page and fails when a listed key has no check, a checked key is not listed, or a key does not do what
  the list says.
- **Addresses.** No script writes an address. `ObjectLinksUsageTests.NoScript_BuildsAnObjectAddress` scans
  `wwwroot/js/*.js`; it fails on the old `shell.js` (three lines). The tour's routes (`/`, `/models`, `/nodes`,
  `/access`) are page routes, checked against `NavMap` by `TourScriptTests`.
- **Running and Finished today, against the drawing.** Not drawn because the master cannot know it without asking
  an agent: downloads. Not drawn because the product does not keep it: what a finished tuning run found ("found
  MTP × 2 (+7.4 %)"); the line says "Tuning of example-8b completed" with a Results button. "Finished today" holds
  the last job of each node and the last backup since the master started, and suites that started today (a saved
  suite has no end time).
- **Find has no "Add a node".** It is a dialog of the Nodes page with no address. "Operate › Nodes" is listed.
- **Find's hint** reads "Ctrl K from any page". The design adds "or /", which is true only on a page without a
  filter.
- **Pages in Find carry their key** ("G M", "A") at the right, where the design shows a key only on actions.
- **The tour card is not modal.** It is the design's dialog, shown without a backdrop: the page and its banners
  stay in use, so a banner that arrives during the tour can be answered. Tab can therefore leave the card. Esc
  closes the tour from anywhere; the arrows and Enter act while the focus is in the card or nowhere.
- **`?` does nothing while the Activity panel is open**, like every key but Esc and `.`: the list says "off while a
  dialog is open", and the panel is one.
- **`n` asks through the shell's own dialog** until the Playground's New chat button asks by itself (phase 2). A
  button that asks carries `data-shortcut-asks` and is then pressed without a second question.
- **The Overview tip** has the design's words, without "a '—' means the node does not report that value"
  (missed.md 20): the design writes "not reported" in the cell. That is the overview package's part.
- **The shortcuts note** is the first line of the dialog's body, not in its head, which holds the title and Close.

What `shell.js` did before, part by part:

| Part of the old file | Now |
|---|---|
| Theme toggle, theme kept across enhanced navigation, OS theme change | kept; seen (`keys.py`, "kept") |
| Drawer of the side rail (`data-nav-toggle`, `-close`, `-backdrop`, its Esc and Tab trap) | removed |
| After navigation: close the drawer and the shortcuts list | closes the Activity panel, Find, the shortcuts list and the new-chat question |
| Client-local time (`time[data-fmt="hm"]`) | kept; seen in the Activity panel ("until about 17:42") |
| Skip link | kept; seen |
| Evidence Board "Inspect" link | kept; not exercised |
| Tabs: roving focus, edge fades | kept, registered through the key table as `arrows`; seen on Backups |
| "Updated … ago" stamps, count-up of summary numbers | kept; the stamp seen |
| Row menus (`data-row-menu`) | kept; seen. The frame's Help menu uses the same code |
| Keyboard shortcuts (`GO` table, `models/<id>/<kind>` built in the script) | rewritten: one table, addresses from the page |
| Copy buttons, the page error bar's Dismiss | never in `shell.js`: Copy is a Blazor component, Dismiss is Blazor's own handler |

In `tour.js` the automatic start, the dimmed page (`tour-spot`) and the step that pointed at the rail are gone.

## 4. Coverage

Checked against the preview of this branch (port 8092, the demo fleet) at 1366, 1920 and 400 px, dark and light.
"keys.py" means `python tools/ui-check/keys.py --url http://127.0.0.1:8092 --tour-steps 7`: 183 of 183 checks.
"bUnit" means the named test class.

Rows of `_src/cov/10-shell-overview.tsv`:

| Row | Met | How checked |
|---|---|---|
| Readouts on one node … Fleet attention (my part: the count on the Activity button) | met | bUnit `ShellPanelsTests` (4, 1, 0 items); in the browser only the zero state: the demo has nothing that needs the operator |
| Take the tour button (my part: `data-tour-start` starts the tour) | met | keys.py, from the old bar's button. From the Help menu: not checked, the menu is the frame's |
| Keyboard shortcuts button (my part: `data-shortcuts-open`, `?`) | met | keys.py |
| Fleet attention issue menu → Activity panel | partly seen | Panel opens from every page, Esc and a press outside close it: keys.py. Items with cause and buttons, for a failed model, a degraded node, a pending node and a job to recover: bUnit only. Running and Finished today: seen with a demo benchmark and a starting model |
| Shortcuts dialog: `?`, X, Esc, note | met | keys.py; note text bUnit `ShortcutsTests` |
| Shortcuts "Go to": seven kept, `g o`, `g d`, `g e` | met | keys.py presses each one and compares the address with the list |
| Shortcuts "On this page": `a`, `n` under Anywhere; `/`, arrows; Ctrl K and `.` new | met | keys.py; grouping bUnit `ShortcutsTests` |
| Shortcuts "On a model's pages": `b`, `t` | met | keys.py: from Logs to the model's page, then the page's own button opens its confirmation |
| Tour entry points and the automatic start | met | keys.py: no tour 2.5 s after a first visit; starts from `data-tour-start`; waits for `[data-needs-action]` (a stand-in banner written by the script), "Do not start", starts when it is gone. The first-run card is the overview package's |
| Tour: nine steps | partly | Seven of nine show in this branch: steps 1 and 9 point at `data-tour="goals"` and `data-tour="help"`, which the frame writes. Titles and order: keys.py and `TourScriptTests` |
| Tour: next, back, close, Esc | met | keys.py: →, ←, Enter, Esc, focus on Next, focus back at the end |
| One-time tip on the Tune page | met | keys.py: shows on a first visit |
| One-time tip on Overview | met | keys.py: shows, Got it, stays dismissed after a reload |
| Rail item Overview with a badge (my part: the count is the Activity count) | met | bUnit; the badge itself goes with the rail (frame) |
| Rail foot: Take the tour; "? Keys" (my part: the hooks) | met | keys.py for the hooks; the entries move to Help in the frame |
| One-time tip slot | met | seen: the tip and "The tour waits" land in `#tip-slot` |
| Empty state "No models yet" (my part: the tour as a third step starts from `data-tour-start`) | hook met | the card is the overview package's; not seen |
| Admin profile … an entry in Find | met | bUnit `Find_ListsEveryPageOfTheMenu`; seen in the list |
| Error page … Activity … Find; Not found … Find (my part: the hooks) | hooks met | keys.py for `data-find-open` is skipped here: no such element exists in this branch. `data-activity-open` on the button: keys.py |

Findings:

| Finding | Met | How checked |
|---|---|---|
| SH-01 the tour does not open by itself, sits beside its element, never over a banner, waits | met | keys.py. The card against a real pause banner (a demo benchmark): seen at 1366 and 400, no overlap on any step. The wait: with a stand-in banner, because no banner carries `data-needs-action` yet (messages package) |
| SH-02 (the tour's part) nine steps follow the five goals | met in text | `TourScriptTests`; steps 1 and 9 not seen (frame) |
| SH-03 the count is on the Activity button, "need you" from 1,580 px | met | label seen at 1920 ("Nothing needs you"), hidden at 1366; "4 need you" bUnit only |
| SH-05 the count opens the panel from every page; cause and button per item; Esc or a press outside | met | as the Activity panel row above |
| SH-07 one entry point (my part: the hooks work wherever they are written) | met | keys.py |
| SH-09 (my part: no layer makes the page wider) | met | keys.py "fit": panel, Find, list and tour card at 400, 1366, 1920, both themes |
| SH-15 `a` and `n` under Anywhere | met | bUnit `ShortcutsTests`, seen |
| XC-02 (my part) no address built in a script | met | `ObjectLinksUsageTests.NoScript_BuildsAnObjectAddress` |
| XC-03 (my part) `n` asks first when a chat is open | met | keys.py, with a real chat in the demo: asks, Esc keeps the chat, New chat clears it |
| XC-12 (my part) contrast of the layers | met | keys.py "contrast": every text node of the open panel, Find, list and tour card, both themes |

Other checks: `check.py --only dev/kit,releases,models/fake-coder/logs --no-others`: 0 problems (it opens the
Activity panel and the shortcuts list through their `aria-haspopup="dialog"` openers). `contrast.py` reads closed
pages only; its one finding on `/releases` is the old brand's "LLM" in the light theme, not a part of this
package.

Not seen in a browser by anyone: the Activity panel with items under "Needs you", the count above zero, the
warning colour of the button. The demo cannot show them (package E).

## 5. For the lead, when integrating

Look again once the frame is merged:

1. Run `python tools/ui-check/keys.py --url … ` without `--tour-steps`: nine steps must show. It also takes the
   Help menu path for the tour and the shortcuts list by itself.
2. Layers. In this branch the old status bar (z-index 1020) covers the panel's head, Find's field at 400 px and
   the tour's ring on a bar element. With `c.css` the top bar is 40, the ring 44, the card 45, the panel 60, Find 70,
   so it should be right; it was seen here only with the old bar's z-index lowered by hand.
3. At 400 px the old phone bar covers the tour card's Next button. It goes with the old shell.
4. The frame's `data-fit` rule for `activity` and the label from 1,580 px together.
5. `tools/ui-check/check.py` knows the new hooks (`data-activity-open`, `-close`, `data-find-open`,
   `data-tip-close`, `data-tour-wait-cancel`). `data-nav-toggle` and `data-nav-close` can leave its list with the rail;
   `data-whatsnew-open` is the messages package's to add.

Wanted from other packages:

- Frame, in `c.css`: `.c-actbtn.c-calm .c-lbl { color: var(--ss-text-muted); }` and
  `.c-actbtn.c-warn .c-lbl { color: var(--ss-busy); }`. They are colour rules, held in `ActivityButton.razor.css`
  until then. The other scoped rules of this package are layout.
- Frame: `data-tour="goals"` on the goals and `data-tour="help"` on the Help button (its WIP has both).
- Messages: `data-needs-action` on a banner that needs the operator, and a banner class the tour can avoid. The tour
  avoids `[data-needs-action]`, `.c-banner`, `.maintenance-banner` and `.takeover-banner`; another class must be
  added to `BANNERS` in `tour.js`.
- Overview: keep `data-tip="overview"`, `data-tour="overview-headroom"`, `data-tour="overview-service-level"` and
  `data-tour="add-model"` (its WIP has them; `TourScriptTests` reads `Dashboard.razor` for the first).
- Phase 2: put `data-shortcut-asks` on the Playground's New chat button when it gets its own confirmation, then
  `#newchat-dialog` can go.

Files of others this package touched, each as little as it could:

- `tests/…/HardeningTests.cs`, `NodesPageTests.cs`: their shortcut assertions follow the new list (same promises).
- `tests/…/ObjectLinksUsageTests.cs`: one test added, for the scripts.
- `tools/ui-check/check.py` (the hook list), `README.md` (a section for `keys.py`).

Known limits: the saved suite jobs are read by `ActivitySuites` and, separately, by phase 0's `JobRecoveryWatch`,
each at most every 15 s; one reader could serve both. The old `.shortcuts-*`, `.tour*` and `.tip` rules of
`app.css` are no longer used and leave in phase 8.
