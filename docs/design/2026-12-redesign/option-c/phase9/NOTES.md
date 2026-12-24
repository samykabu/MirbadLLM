# Overview mockups, rounds 4 and 5 (Fable)

Seven static pages. Four show the busy fleet of `shots/overview-busy-text.txt`, three the calm fleet of
`shots/overview-calm-text.txt`:

| File | What it is |
|---|---|
| `v1.html` | V1 Serving first. Stopped is a closed, counted section. |
| `v1-stopped-open.html` | The same page with that section open, as today. Nothing else differs. |
| `v2.html` | V2 By machine. Scope works here: pick a node. |
| `v3.html` | V3 Load first. |
| `v1-calm.html`, `v2-calm.html`, `v3-calm.html` | The same three layouts on the calm fleet: two nodes, four Ready models. |

Open any file from disk. The theme button in the top bar switches light and dark. Two dashed lines at the foot of
each page are not product UI: "Review aid" links the seven files, and "Mockup only" lists the choices that are
disabled because a static page cannot honour them.

## Round 5 changes

Astra's check (`r4-astra-check.md`) asked for six fixes. All six are applied. Where I applied less than the fix
says, the line says so.

1. **Verdict count.** The second line now reads "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start
   blocked)", which adds up to the top bar's "Ready 4 / 18". "4 / 6" stays in Service level only. I kept the
   words in brackets, because the frozen spec (rule 3) names paused and blocked models inside the stopped count.
2. **Causes.** Needs you row 1 reads "Recovery is waiting for demo-old to reconcile. fake-archive remains
   paused." The failed model reads "The model server could not bind to port 18102." Activity shows the same
   sentence and then the engine's own error in full. The verdict's first line keeps the frozen words: it says
   the harm (clients get 503), and the row under it says what blocks the recovery. In V3 no cause needs "more"
   now, at any width.
3. **Phones.** At 760 px and narrower, V1 and V2 show the verdict, Needs you, In progress, and only then the six
   figures. `check.py` measures this order at 400 px in every file.
4. **fake-embed** reads "Start policy not reported".
5. **Calm and scoped views.** Three calm pages are new (see "The calm pages"). In `v2.html`, picking a node now
   says what is scoped (see "V2 By machine"). Scoped pages for V1 and V3 are still not drawn.
6. **Choices the page cannot honour are disabled**, each with a "Mockup only" tooltip, and one line at the foot
   says so: 5 min and 60 min, the eight sorts other than "Speed, fastest first", Sort again, and Scope's node
   choices everywhere except `v2.html`. Nothing changes a label over data it does not have.

One thing for the owner in fix 2: "could not bind to port 18102" is a sentence the product must write from the
engine's error. For an error it does not recognise, the row would show the engine's first sentence, as in
round 4. I did not check which errors the product already names.

The pages use the design kit's `theme.css`, `c.css` and `app.js` unchanged, the product's three fonts and its
logo. `ov.css` and `ov.js` hold what these mockups add (layout only, no new colour). `build.py` writes the seven
pages from one set of parts, so the data cannot drift between them; the calm pages are the same parts drawn
from the calm data. `shoot.py` takes the screenshots and
`check.py` checks the counts and the interactions.

Numbers below in brackets are the frozen spec's common changes (r3-fable.md, section B.1).

## What every variation has

- A verdict row with the frozen words, in red: "Serving interrupted", the paused model, Open job, then
  "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked) · Nodes: 4 online · 1 offline ·
  1 awaiting approval" [1, 2, 3, 4]. The maintenance banner is gone from the page; its sentence is the verdict's
  first line [5]. The tip callout is not shown, because the verdict is not green [9].
- The sub-menu bar holds Scope (a select, because there are six nodes), Updated, Try a model, Connect a client,
  Run a model and Add model, the only primary button [6, 7].
- Six figures in two groups, "Now" and "Last 15 min", with the 5 / 15 / 60 control on the second group
  [19, 20, 21, 22]. 5 and 60 are disabled in the mockup: the capture holds the 15-minute figures only.
- Needs you in harm order, each item with its title, the cause in one or two short sentences, and its buttons
  [10, 11]. The Activity panel lists the same five in the same order with the whole cause.
- The Models card: no rank numbers, groups "Running · 4" and "Not running · 14", Sort with all nine sorts,
  Sort again, All models once [15, 16, 30, 31]. In the mockup only the first sort can be chosen, and Sort again
  is disabled. The failed, starting, paused and start-blocked rows are always
  shown. The paused row offers Open job and the blocked row offers Refresh the recipe image; neither has a bare
  Start [18]. A row outside Needs you shows the state word and one action, not the cause again [12].
- "10 stopped · 9 start on request · Show" opens the ten ordinary stopped rows, each with its policy and
  Start [17]. Start opens the fit-check dialog [33].
- Load: a fixed plot height, the full 0 to 5,000 scale, a dashed mark where readings begin, the GPU strips on
  the chart's own time axis, the legend with now, average and peak, and the data table for screen readers [25].
- Service level: three rows with target, bar, value and status word; the card is as tall as its content [26].
- Fleet totals as one 12-column line at the foot, labelled "whole fleet · never scoped" [27].
- A colour dot only on the four models drawn in the chart; every state is a word with an icon [29].
- No card is stretched to match a neighbour [28].

## V1 Serving first

**Fixes:** all of the above, and In progress as its own card beside Needs you [14], the compact Nodes list
with a bar that fills with what its number says [23], and one line each for demo-old and demo-new [24].

**What moved where**

- Needs you takes 8 columns, so every cause fits on one line at 1366.
- In progress, Nodes and Service level are the right-hand stack. Needs you, Models and Load are the left one.
- A node's Peak, Disk, temperature and power are not in the Nodes card at 1366. They show at 1920, and in the
  node's history (pick the node in Scope).
- The three "Next" links and the time window left the page head: the links are in the sub-menu bar, the window
  heads the "Last 15 min" figures. Fleet totals went from the left column to the foot.

**Measured at 1366 × 768 (first window):** the whole status strip, all five Needs you items, In progress, Nodes
down to demo-mac, the Models head and its first running row. The page is 1,748 px tall (today's busy page is
about 2,000). With Stopped open it is 2,275 px.

**Needs backend:** nothing. Confirm that a node has an "offline since" time before showing one.

**Seen in the build, for the owner to weigh:** the two stacks do not end together. At 1366 the right stack
ends 445 px before the left, so there is empty page beside the Load chart. With Stopped open the gap is 972 px.
The spec asks for two independent stacks, so I left it. Letting Load take 12 columns once the right stack has
ended would close it, but that is not in the spec.

## V2 By machine

**Fixes:** all of the common list, and one card per machine with its memory bar, GPU use and its own
models [23, 24]. Needs you is one line per item, with In progress as its last line [14].

**What moved where**

- The Models table is no longer open on the page. It is the closed section "Compare all models · 18"; one
  press opens the same table with every sort and column.
- The Nodes table became six machine cards in three columns: demo-old and demo-lab, demo-dgx and demo-mac,
  demo-new and demo-pc. Machines that need attention come first, then by name.
- Each card lists its running, failed, starting, paused and blocked models, then its own closed stopped
  section ("4 stopped · 3 start on request" on demo-dgx, "5 · 5" on demo-pc, "1 · 1" on demo-mac).
- Peak, Disk, temperature and power moved to the node's history. Pressing a card's name or History, or picking
  the node in Scope, opens that history under the cards. All nodes closes it.
- **While a node is picked** [8]: the strip opens with "Showing demo-dgx" and an All nodes button. Needs you
  reads "2 on demo-dgx · 5 across the fleet", and the two items on that node carry an "on demo-dgx" tag. The
  verdict, the two figure groups, Load and Service level carry a "whole fleet" tag; the node's history carries
  "this node only". The mockup keeps the fleet's numbers in the six figures, Load, Service level and the
  comparison, and says so in a dashed "Mockup only" line; the product scopes them, as it does today.
  `shots/extra-v2-dark-1366-demo-dgx-picked.png` (first window) and `...-1366-full-demo-dgx-picked.png` show
  demo-dgx picked. `shots/extra-v2-dark-1366-full-demo-pc-picked-compare-open.png` shows demo-pc picked and the
  comparison open.

**Measured at 1366 × 768:** the strip, all five Needs you lines with In progress, demo-old and demo-new whole,
and the top of demo-lab, demo-dgx and demo-pc. The page is 1,804 px tall. The three columns end at different
heights: 298 px of empty page under demo-lab and 235 px under demo-pc.

**Needs backend:** nothing. No model in this fleet is unplaced, so the "Unplaced" group is not drawn.

## V3 Load first

**Fixes:** all of the common list. The six figures sit in the Load card's head with the 5 / 15 / 60 control,
above a 230 px plot [20, 25]. Nodes keeps every column as built, with short rows for demo-old and demo-new [24].

**What moved where**

- The status strip is the verdict row only. The figures moved into Load.
- Needs you is a 4-column card beside Load, with the buttons under each cause and In progress as its last
  line. A cause longer than two lines ends with "more", which opens Activity. Since round 5 no cause is
  that long at 400, 1366 or 1920, so "more" does not show.
- Models takes all 12 columns, below the chart.

**Measured at 1366 × 768:** the verdict, the six figures, the whole plot with its GPU strips, and all five
Needs you items. The last legend line and the In progress line sit on the window's lower edge (the cards end
4 and 10 px below it). The page is 1,856 px tall. There is 195 px of empty page under Service level, beside
Nodes.

**Needs backend:** marks on the time axis for past events need a kept history of state changes. Not drawn.

## The calm pages

Data: `shots/overview-calm-text.txt`. demo-dgx and demo-pc, both Online; four Ready models, none stopped.

- **Verdict**, green, the frozen words: "All 4 models Ready · 2 nodes online · Nothing needs you". No button.
- **Top bar as built for this fleet:** no counts on Serve, Evaluate or Operate, no count on Activity, two
  warning chips with their words, readouts "Ready 4 / 4" and "Nodes 2 / 2" at 1920 (not shot).
- **Scope** is a segmented control, because there are two nodes [7]. Its node choices are disabled.
- **The tip** shows, because the verdict is green [9]. Its words follow the new names: "Pick the time window
  (5, 15 or 60 min) and a node under Scope; press Readout on a model. History is kept for one hour." Got it
  removes it. It sits under the strip, so the verdict still opens the page.
- **Needs you and In progress are one line**: "Nothing needs you · nothing in progress", with the Activity
  button. Activity says "Needs you · 0" and "Running · 0".
- **Figures:** 128 tok/s, 60 req/min, Busiest GPU 35 % on demo-pc, For a new model 120 GiB on demo-dgx (175 GiB
  free on 2 of 2 nodes), Failed requests 0 % (0 of 1,523), First token p95 with no latency samples.
- **Models:** one group, "Running · 4". No "Not running" group and no closed section, because nothing is stopped.
- **Load:** the 0 to 500 scale of the capture, readings across the whole window (the master has run 18 minutes),
  so no "readings begin" mark. Service level: 4 / 4, on target.

| File | Layout | Measured at 1366 × 768 |
|---|---|---|
| `v1-calm.html` | The one line takes 12 columns; Models and Nodes move up under it. | Strip, tip, the line, Models whole, Nodes whole, the top of Load and Service level. 1,298 px tall. 283 px of empty page under Service level, beside Load. |
| `v2-calm.html` | The one line, then two machine cards of 6 columns each. | Strip, tip, the line, both machine cards whole, the closed comparison, the top of Load. 1,334 px tall. |
| `v3-calm.html` | Service level moves up beside Load, under the line "Nothing needs you". Nodes takes 12 columns. | Verdict, tip, the six figures, the line, Service level whole, most of the plot. 1,473 px tall. 373 px of empty page under Service level, beside Load. |

Drawn from less than the capture gives: the chart's shape is a seeded random band, scaled so each model's latest
value, average and peak are the capture's. The rows are in true speed order (64, 64, 0, 0); the capture shows an
older order that the rows had kept. The bar lengths use the same totals as the busy fleet.

## At 400 px

Every page is one column with no sideways scroll. Since round 5 the six figures come after Needs you and In
progress in V1 and V2. The order is: verdict, Needs you, In progress, the six figures, models, nodes, Load,
Service level, totals (V1); verdict, Needs you, the six figures, the machine cards, Load, Service level, totals
(V2); verdict, Needs you, the chart at 120 px with the six figures, models, nodes, totals (V3).
A model is a two-line item: its name with its action, then state, speed and place. V3's list for 400 px does
not name Service level; I kept it after Nodes so nothing disappears.

## Where the two frozen specs differed, and what I took

- **Verdict words:** Fable's, which the spec marks "exact words". Astra's sentence says the same in other words.
  Round 5 changed "4 of 6 Ready" to "4 Ready" (fix 1).
- **Legend place:** under the plot (Astra's is the more concrete).
- **demo-new's cause:** the product's own sentence, "Waiting for operator approval."
- **Node order:** attention first (demo-old, demo-dgx, demo-new), then by name, in all three variations.

## Choices I made that the spec does not settle

- The top bar is as built, so its readouts say "Ready 4 / 18" and "Nodes 4 / 5" at 1920. Since round 5 the
  verdict counts the same 18 models. "Nodes 4 / 5" still leaves out demo-new, which the verdict counts as
  "1 awaiting approval"; the shell is shared by every page, so I did not change it.
- The words "Overview / Fleet now" at the right of the sub-menu bar are not shown on this page; the controls
  took their place.
- fake-embed has no start policy in the capture. Its row says "Start policy not reported".
- A running row's First token cell says only "no latency samples", with no dash above it.
- Service level's head says "no failure in the window". The capture shows 0 of 69 failed; the built page's
  head says only "15 min".

## Drawn from less than the capture gives

- **The chart's shape** is drawn by hand. Each series is scaled so its latest value, average and peak are the
  capture's figures. Readings begin 2 minutes before now, as in the capture's chart.
- **Memory bar lengths** need each node's total, which the capture does not print. I used 128, 64, 64 and
  24 + 24 GiB, which add up to the capture's 304.0.
- **Activity's second "Running" item** (fake-reasoner starting) is my reading of the count of 2; the first is
  from a screenshot.
- **The Readout drawer** opens with the row's own figures and a note. Its full content is kept as built and is
  not redrawn.
- **V2's node history** shows the captured figures and flat lines. It is a sketch of the place, not of the charts.

## Not built

- Scoped pages for V1 and V3 [8], and for the calm pages. The Scope control is there with its node choices
  disabled. V2's scoped view labels what is scoped but keeps the fleet's numbers in the figures and charts.
- The amber verdict ("N need you"). The busy fleet is red and the calm fleet is green.
- "Since" times on Needs you items [13]. They are not in the capture.
- The loading, first-run, no-history and stale states. They stay as built [33].

## Checks

- `check.py` passes. Busy pages: 18 model rows, 8 shown and 10 behind the closed section (18 shown in
  `v1-stopped-open.html`), 5 Needs you items, the new words of fixes 1, 2 and 4 present and the old ones gone
  (also Leaderboard, Signal, TTFT, Run · wait), the engine's error still in Activity, the drawers and the closed
  sections open and close, V2's cards hold all 18 models once. Calm pages: 4 Ready rows, the green verdict, no
  "Not running", the tip and Got it, an empty Activity. Every page: the disabled choices of fix 6. V2: the
  scoped labels and the counts "2 on demo-dgx" and "0 on demo-pc". 400 px: the order of fix 3 in every file.
- `shoot.py` reports no sideways scroll, no table scrolling inside its card and no cut text at 1366, 1920 and
  400 in any file (the calm files at 1366 and 400). Its numbers are in `shots/measure.json`.
- Round 5, looked at by eye: V2 with demo-dgx picked, V1 at 400, V3 at 1366, `v1-calm` dark (first window and
  full), `v3-calm` dark full, `v2-calm` light full and dark 400. I did not look at the other re-taken
  screenshots one by one.

## Screenshots

`shots/<file>-<theme>-<width>[-full].png`, all re-taken in round 5.
For `v1`, `v1-stopped-open`, `v2`, `v3`: dark and light at 1366 × 768 and 1366 full page, dark at 1920 × 1080
and 1920 full page, dark at 400 full page.
For `v1-calm`, `v2-calm`, `v3-calm`: dark and light at 1366 × 768 and 1366 full page, dark at 400 full page.
Three extras from `check.py`, all V2 dark at 1366: demo-dgx picked (first window and full page), and demo-pc
picked with the comparison open (full page).
