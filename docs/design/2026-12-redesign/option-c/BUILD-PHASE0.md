# Option C build, phase 0: foundation

Branch `redesign/c-phase0`, pull request into `redesign/option-c`. Phase 0 changes no screen's layout. It adds the
stylesheet, the shared parts, one count of each state, one address per object, and the checks that run against
the application. Phases 1 to 7 build screens from these.

Status: done. What is left is at the end.

## 1. The style decision (every later phase follows it)

**Every class of option C starts with `c-`, and a rebuilt region is wrapped in an element with the class `c-ui`.**
The stylesheet is `src/MirbadLLM.Web/wwwroot/c.css`, loaded after Bootstrap and `app.css`.

The reason is a count. Of the 253 class names in the design's `c.css`, 22 are already used by `app.css` (`btn`,
`callout`, `chip`, `empty`, `field`, `kv`, `page`, `pager`, `tabs` and others), 11 by Bootstrap (`btn`, `card`,
`badge`, `row`, `col`, `progress`, `small`, `toast` and others) and 22 by components' scoped styles. With the
design's own names, each of those would need rules that undo the other side, on both sides, and the old pages
would be at risk with every rule added. With the prefix a rule of option C cannot match an element of a page that
is not rebuilt, and no Bootstrap or `app.css` class rule can match a class of a rebuilt page.

What the prefix does not solve is element rules. Bootstrap's reboot and `app.css` style `h2`, `p`, `a`, `code`,
`small`, `dt`, `label` and others directly, and the design was drawn without them. So inside `.c-ui`, and only
there, `c.css` puts those properties back to the browser's defaults and then applies the design's base. These
rules are written `:where(.c-ui) h2`, which adds no specificity, so a class rule wins over them as it did in the
design. Buttons, inputs, selects and textareas keep reboot's font inheritance, so a control never falls back to
the system font.

The rules, as a phase applies them:

1. The design's `class="card s4"` is `class="c-card c-s4"`. Every class, also the short ones (`r`, `k`, `v`,
   `sub`, `ok`, `bad`, `open`). `python tools/ui-check/prefix.py html <fragment>` does the renaming.
2. The one exception is `icon` and `icon--lg`: they are the product's classes, written by `<Icon>`, and `app.css`
   already holds the rule the design uses.
3. A rebuilt page's root is `<CPage>`. A rebuilt piece inside something old uses `<CScope>`. A part that can open
   inside an old page (the confirm dialog, the toasts) writes `c-ui` on its own root.
4. One set of tokens: the `--ss-*` properties of `app.css`. `c.css` defines no colour, font, radius or shadow; its
   own `--c-*` properties are layout sizes.
5. A screen's local layout rules (the `<style>` block of a design fragment) go into that page's `.razor.css`, with
   the prefix, layout only.
6. Nothing in `app.css` or Bootstrap is edited or removed before phase 8.

`tests/MirbadLLM.UnitTests/Web/CStylesheetTests.cs` fails the build when a selector in `c.css` has no prefix,
reaches outside `.c-ui`, or when the file defines a token or a colour.

Not ported from the design's `c.css`: the rules for the design's own documentation pages (`anno`, `annos`, `doc`,
`docpage`), and the rules the product already has (`box-sizing`, `[hidden]`, `::selection`, `:focus-visible`,
`html`, `body`, `.icon`). The review aid (`c-aid`) is kept because the development sample uses it. Added to the
port, each marked "Product addition" in the file: four rules that let a `c-menu` open as a native popover
(`Ui/RowMenu.razor`), `c-off-pair`, which keeps a disabled control and its reason on one line, and padding for
an action that is off inside a menu (`c-pop c-off`), which the design left flush with the menu's edge.

### How it was checked

- Old pages: `tools/ui-check/oldpages.py` recorded Models, the node demo-dgx, Backup, Model settings and the
  Evidence Board at 1366 px dark from an image built from the base commit and from this branch, and compared
  structure and computed styles of every element. Result: section 5.
- New pages: `tools/ui-check/measure.py` compared the built sample `/dev/kit` with the design's `serve.html` at
  1366 and 1920 px, dark and light: 150 parts (page head, figures, card, filter bar, table head, rows, cells, state
  words, buttons, footer, pager), box and type. All 150 are equal within 0.6 px in the four runs.

Two things the measurement showed that are worth knowing:

- The unit under a column name (`th small`) is 10 px in the design, because the browser's `small` is "smaller"
  than the 12 px label. The port keeps that, so tables have the design's row heights. It is outside the five type
  sizes of KIT rule 5; if the owner wants 12 px there, table heads grow by about 2 px.
- A tag drawn as a `<button class="tag">` used the system font in the design (no font rule reached it). In the
  product it uses Inter, so those tags are a few pixels wider than in the design's screenshots.

## 2. The shared parts

All in `src/MirbadLLM.Web/Components/Ui/`, namespace already imported everywhere. Tests:
`tests/MirbadLLM.UnitTests/Web/CPartsTests.cs`, `KitSampleTests.cs`, `FleetStatusTests.cs`, `ObjectLinksTests.cs`,
`ObjectLinksUsageTests.cs`.

A part that existed before keeps its old markup on a page that is not rebuilt and draws option C inside `CPage`
or `CScope`. It learns which from a cascading value (`UiKit`), so a caller changes nothing. Phase 8 removes the
old branch of each.

| Job | Part | Notes |
|---|---|---|
| Scope root | `CPage`, `CScope` (new) | `c-ui`, the page frame, the cascading value, the toasts |
| Grid | `GridRow`, `GridCol` (new) | `Fill` for the one row that takes the height left |
| Card | `Card` (new) | Title, State, Note, Actions, Tools, body, Footer, FooterActions, always in that order; `Span`, `Wide`; `Table`, `Flush`, `Scroll` |
| Figures | `Kpis` (new) with `StatTile` (extended) | `Inline` for a strip inside a card; `Tone`, `Accent`, `Href` on the tile |
| Key-value list | `KeyValues`, `KeyValue` (new) | `TwoPairs`, `AlignRight`, `Numeric` |
| Confirmation | `ConfirmDialog` (extended) | `Action` returns `null` or the refusal as an `Outcome`; the refusal stays in the dialog. `Refusal`, `Wide`, `FooterNote`, `ConfirmDisabledReason` |
| Outcome | `Outcome`, `ResultLine`, `Toasts`, `ToastHost` (new) | inline line and toast; ok, warning, failure; `role="status"` or `"alert"` |
| Disabled with a reason | `ActionButton` (new) | has no `Disabled`; `DisabledReason` turns it off and prints the reason next to it, tied by `aria-describedby` |
| One count of each state | `FleetStatus`, `ModelCounts`, `AttentionItem` (new), `JobRecoveryWatch` (new) | replaces `AttentionItems`; used by the status bar and the rail now |
| One destination per link | `ObjectLinks` (new) | model, node, job, run; every component uses it |
| States of a region | `Region` (new), `EmptyState` (extended), `Callout` (new) | exactly one of loading, empty, no-match, error or the content |
| Status word | `StateBadge` (extended) | model state, node state, or `Text` with `Tone`; `Badge` for headers |
| Also given an option C look | `PageHeader`, `Pager`, `Tabs`, `RowMenu`, `Drawer` | same parameters and behaviour as before, plus `Stamp` and `Extra` on the header, `DisabledReason` on a tab, `Width` and `Footer` on the drawer |

`UiFormat.ElapsedClock` gives the running clock of KIT rule 11 ("Starting 1:42"). `IconPaths` gained `search` and
`user`, the two icons the design added.

## 3. How a phase builds a screen

1. Read the screen's fragment in `_src/pages/`, its rows in `coverage.html` and its part of `changes.md` and
   `missed.md`. Run `prefix.py html` on the fragment for a first cut of the markup.
2. Wrap the page in `<CPage>`. First child `<PageHeader Title=…>` with `Stamp` and `Actions`. Then rows:
   `<Kpis>` of `<StatTile>`, `<GridRow>` of `<Card Span=…>`, one `<GridRow Fill="true">`. Never set a card's height.
3. Data region of a card: `<Region Status=…>` with `Empty`, `NoMatch`, `Error` and the content. Empty and error
   carry the next step in their `Actions`; the UI check fails a state without one.
4. A state is `<StateBadge>`: `State=` for a model, `Node=` for a node, `Text=` with `Tone=` for anything else.
   Use the vocabulary at the end of KIT.md. Failed is never drawn or counted as Stopped.
5. A button is `<ActionButton>`. It is off only through `DisabledReason`. One `Kind="ButtonKind.Primary"` per
   view. A button that opens a dialog or a drawer carries `aria-haspopup="dialog"`, which is how the UI check finds
   and opens it.
6. An action that stops serving, restarts, deletes, publishes, withdraws, revokes, cancels a job or changes what
   other admins see goes through `<ConfirmDialog Title="Stop example-8b?" ConfirmLabel="Stop model"
   Destructive="true" Action="StopAsync">consequence</ConfirmDialog>`. `StopAsync` returns `null` when it went
   through and `Outcome.Fail("why, in plain words")` when it was refused. Catch what the call can throw and turn
   it into that sentence; never show exception text.
7. Every action reports its outcome: `<ResultLine Outcome=…>` beside the control when the control stays, and
   `Toasts.Ok(…)` / `Warn` / `Fail` (inject `Toasts`) when the control is gone. A toast leaves after 4.2 s (a
   failure after 8.4 s), so the page must also show the result afterwards (the row's new state, a callout).
8. Counts come from `FleetStatus`: `await FleetStatus.ReadAsync(Services, snapshot)` for the fleet and the
   attention list, `FleetStatus.CountModelsOn(snapshot, nodeId)` for one node, `ModelCounts.Of(states)` for any
   set. Do not count states in a page.
9. Links to a model, node, job or run come from `ObjectLinks`. `ObjectLinksUsageTests` fails the build when a
   component builds such an address by hand.
10. Update the page's tests to the new markup; keep the `data-testid`s where the element still exists.
11. Move the route from `others` to `rebuilt` in `tools/ui-check/routes.json`, start the preview
    (`tools/ui-check/preview.sh`) and run `check.py` and `contrast.py` until they print `ok`. Run `oldpages.py`
    before and after when you touched anything shared. `tools/ui-check/README.md` has the details.

Parts of the design that have CSS and no component yet: the object bar and its switcher, the stepper, the section
index, the save bar, field help, the switch, option cards, the fit check, meters and charts, the top bar, the
sub-menu, the activity panel and the command palette. The phase that first needs one writes the markup with the
`c-` classes; when a second screen needs the same thing it becomes a component in `Components/Ui/` with bUnit
tests. The shell pieces belong to phase 1.

The built sample is `/dev/kit` (`Components/Pages/KitSample.razor`, Development only; any other environment
answers "not found"). It is the design's Models screen with the sample fleet, built from the parts, and it is the
quickest place to see how they compose. Its layout `KitSampleLayout` holds two static bars that stand in for the
shell so the sample has the design's window frame; phase 1 can move the sample into the real shell and delete
that layout.

## 4. Decisions taken in this phase

- **Attention list.** A Failed model; a Ready model that is stalled or slow (today's rule, kept); a node that is
  not Online or is draining (today's rule); a node waiting for approval (new); a job that needs recovery (new).
  A model that is only Starting is not on it, by the owner's rule. A model that is only Stopping is not on it
  either: the rule names Starting, and Stopping is the same kind of passing state. This is the one place where
  the code's behaviour changed without a line in `changes.md` naming it; say so if Stopping should count.
- **A job needs recovery** when its saved serving restoration reads "Recovery required", or when the Evidence
  Board's own logic labels one of its deployments "Needs recovery". The source is the saved job records, read at
  most every 15 s for the whole process (`JobRecoveryWatch`), so a job shows or clears up to 15 s late. No agent
  is called. Standalone sweeps that read "Needs recovery" on the board are not counted, because finding them
  means reading every saved execution with its trials.
- **A model with no status reading** is counted as Unknown, apart from Stopped, so the six counts add up to the
  total. The pages still draw such a model as a Stopped row (their behaviour today).
- **StatTile in option C does not draw its trend.** The design's figure is label, value with unit and one line of
  context; a trend is a table column or the chart the figure belongs to. The screen that rebuilds the Overview
  places the trends.
- **PageHeader in option C does not draw the back link.** The sub-menu says where the page is (KIT rule 9). Until
  phase 1 lands, a rebuilt page inside the old shell has the rail for that.
- **The option C drawer has a scrim**, as in the design. The old side panel leaves the page behind it usable.
- **The run address.** `ObjectLinks.Run(modelId, runId)` returns the model's Saved runs page today and takes the
  run id, so callers do not change when phase 4 puts the id in the address.

## 5. What an old page shows differently now

Styles: nothing. On the five pages (1,753 elements) the comparison found no element added or removed, no class
changed and no computed style changed. Between 0.00 % and 1.76 % of the pixels differ; two recordings of the same
build differ by 0.01 % to 1.63 %, because the demo's figures and sparklines move. The screenshots are in `phase0/`
(`before-*.png`, `after-*.png`) and in the pull request.

Behaviour, from the count service and the link helper (each is intended; the pull request lists them with
`file:line`):

1. Status bar "Ready" counts models in the Ready state (it counted models with a KPI reading), as the rail does.
2. The attention number in the status bar and on the rail follows the list above: Starting and Stopping models
   are out, pending nodes and jobs that need recovery are in.
3. The attention menu lists pending nodes and has a "Jobs" group; a job opens its Evidence Board.
4. A model name in the attention menu and in Node detail opens the model's Overview (it opened Settings).
5. A node's reason in the attention menu is in plain words ("Pending takeover", "Draining").
6. The paused chip and the maintenance banner link a restore to Backup › Restore and a job that waits on its
   serving restoration to its Evidence Board (they built `models//benchmark` and
   `models/serving restoration/benchmark`).
7. An Overview node panel names each state ("1 failed · 1 starting · 2 stopped models"; it said "4 stopped
   models").
8. The Models group header reads "Stopped · 2 · Failed · 1" (it read "Stopped · 3").
9. A placed-model pill on Nodes opens the model's Overview (it opened the Models list with that model's panel).
   The review did not list this link; it follows from "a model name opens the model's Overview".

## 6. Left for later

- `wwwroot/js/shell.js` builds `models/<id>/<kind>` for the keyboard shortcuts in JavaScript; `ObjectLinks` is C#
  only. Phase 1 owns the shortcuts.
- The Models page still files Failed rows inside the group whose button is "Stopped"; only the header is fixed.
  A group of its own is the layout of phase 2.
- The Overview's "Ready of N models" stays fleet-wide under a node scope (FL-20), and the Models group headers
  count across pages (D-07). Both are in the phases that rebuild those pages; `FleetStatus.CountModelsOn` is there
  for the first.
- Seen and not fixed: on a serving-restoration window the banner's "Stop benchmark" calls
  `CancelJob("recover-…")`, which matches no job. Phase 1 rebuilds that banner (changes.md 1.13).
- The demo fleet has no failed model, no pending node and no job, so the new attention items were checked in
  unit tests (`FleetStatusTests`, on the design's sample fleet: Ready 3 of 6, Attention 4) and not in a browser.
- `/dev/kit` and `KitSampleLayout` are development aids. Phase 8 decides whether the sample stays.
