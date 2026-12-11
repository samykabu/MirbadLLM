# Option C "Workbench": how screens are built

Read this whole file before writing a screen. Two finished screens are the reference for every pattern:
`_src/pages/serve.html` (a list page) and `_src/pages/model.html` with `_src/parts/model-head-8b.html` (an object
page). Open their built output and their screenshots in `_work/shots-c/` before you design anything.

## The brief in one paragraph

The owner likes option B's content, its top menu with the sub-menu under it, and its forms. They do not like the
scrolling and the misaligned cards. Option C keeps B's content and controls and puts every screen on one 12-column
grid so that a screen fits a 1366x768 window, or comes close, without hiding anything behind extra clicks. No
function, field, state, message or figure of the real application is removed. Every review finding that touches a
screen is answered on that screen.

## Files and the build

- A screen is a fragment: `_src/pages/<name>.html`. First line: `<!-- page: Title | goal | sub | layout | crumb -->`.
  goal is overview, serve, evaluate, operate, access, account or `-`. sub is a key of that goal's sub-menu in
  `_src/build.py` (SUBNAV) or `-`. layout is `app` (default), `lock` (the page is exactly one window tall and panes
  marked `.scroll` scroll inside: use it for logs, chat, long transcripts), `plain` (menu, no sub-menu), `bare`
  (no shell) or `doc`. crumb is the object name shown at the right end of the sub-menu ("Serve / Models / **name**").
- Shared pieces used by several screens go in `_src/parts/<name>.html` and are inserted with `{inc:name}` or
  `{inc:name|id1|id2}`, which adds `aria-current="true"` to every `data-id="id1"` element inside the part.
- Icons: `{i:name}`. Names are the keys of ICONS in `_src/build.py` (the product's own icon set).
- Build: `python _src/build.py <name> [<name> ...]` from the option-c folder (no names builds everything). It
  prints broken links; links to screens that another session has not written yet are expected while work is going on.
- Check: `python _work/check.py <name> [...] --shots`. It must print `ok` for each of your screens before you are
  done. It tests 400, 1366 and 1920 px in both themes: page wider than the window, sideways scrolling inside a card,
  script errors, cards in one row with different top or height, clipped state words, figures, labels and notes,
  buttons with no behaviour, disabled controls with no visible reason. It presses every tab and switch and repeats
  the checks, opens every dialog and drawer, and saves screenshots to `_work/shots-c/<name>-<1366|1920|400>.png`.
  Look at the 1366 and 1920 screenshots of every screen you write (Read tool) and fix what looks wrong: alignment,
  cramped or empty areas, wrapped labels, unreadable order.
- Helpers: `python _work/boxes.py <name> [width]` prints top/height/width of every block and card;
  `python _work/cols.py <name>` prints table column widths.
- Do not edit `c.css`, `app.js`, `theme.css`, `_src/build.py`, `_work/check.py` or another area's files. If a
  screen needs a layout rule the kit lacks, put a `<style>` block at the top of the fragment (after the metadata
  line), scope every rule to a class that only that screen uses, and list it in your progress note. Local CSS may
  set layout only (grid tracks, widths, heights). It must not add colours, fonts, font sizes, radii or shadows.
- Do not run git commands that change state. Do not edit product code. Do not run the application. Sample data is
  invented and neutral; use the fleet below. No personal details.

## Hard rules

1. **Height.** At 1366x768 the page height target is 768 px (`python _work/check.py` prints `1.00x`). Up to 1.25x
   is acceptable when the content truly needs it; say why in your progress note. Never get there by removing
   content, by `<details>`, by "show more", or by tooltips. Allowed ways: use the width (2, 3 and 4 columns), dense
   tables, short labels, one line of context per figure, units in the column header, merging duplicated figures,
   paging a table whose rows are records (state the page size), tabs or a section index where each part is one click
   away and its name, count and error marker are always visible, and `layout: lock` panes that scroll for logs and
   transcripts.
2. **Grid.** Page content is a column of rows. A row is `<div class="g">` with children that carry a span class
   (`s2 s3 s4 s5 s6 s7 s8 s9 s10 s12`, sum 12). Cards in a row get the same top and height from the grid; never
   set a card height by hand. Use `g--fill` on the one row that should take the height left in the window. A cell
   that stacks cards is `<div class="col sN">`; its last card grows. At 1700 px and wider `w2`..`w9` override the
   span (more columns on wide screens, not more margin). Keep column edges the same from row to row where you can
   (for example 5/4/3 above 5/4/3).
3. **Card anatomy.** `<section class="card sN" aria-label="…">` with, in this order: `.ch` header (`<h2>` title,
   then state `.st` or `.badge`, then `.note`, then `.btns` actions on the right), `.cb` body (`.cb--flush` when the
   body is a table), `.cf` footer (one line of meaning or a pager; `.btns` on the right). Title in the same place,
   state in the same place, actions in the same place on every card. A `.note` must be short; a clipped note fails
   the check.
4. **Figures.** `.kpis` (a strip of `.kpi`) at page level, `.figs` inside a card. A `.kpi` is label `.k` (short,
   caps), value `.v` with its unit in `<small>`, and one line of context `.d`. Every figure has a unit, in the value
   or in the column header (`<th class="r">Budget <small>GiB</small></th>`). Numbers are right-aligned (`class="r"`
   on th and td) in tabular mono. A missing value is "—" with the reason once in the footer, or the words "not
   reported". Each figure appears once on a screen.
5. **Type.** Only the five token sizes: 12 (labels, meta), 14 (body, controls, data), 17, 20 (figures), 24 (page
   title). Never write a font-size.
6. **State.** Icon plus word, never colour alone: `<span class="badge badge--ready">{i:state-ready}Ready</span>` in
   headers, `<span class="st st--ready">{i:state-ready}Ready</span>` in tables. Kinds: ready, busy, failed, idle.
   Failed is never folded into Stopped. Use the same word for the same state on every screen.
7. **Failure.** `.callout.callout--bad` with `.ct` what failed (name the object), `.cb.why` the cause in plain
   words, `.btns` the next actions. No raw exception text, no internal code words. The cause is shown open, in the
   place where the user is.
8. **Actions.** One primary button (`btn--primary`) per view. Anything that stops serving, restarts, deletes,
   publishes, revokes, cancels a job or affects other admins opens a confirm dialog that names the object and the
   consequence; destructive confirms use `btn--confirm-danger`. The dashed red `btn--danger` is for destruction
   only. Every action reports its outcome: in the mock-up give the button `data-toast="what happened"` (add
   `data-toast-kind="bad"` or `"warn"` for other tones). A disabled control has `disabled` plus
   `aria-describedby="id"` pointing at a visible `<span class="why-off" id="id">reason</span>` next to it; the
   check fails without it.
9. **Navigation.** Top menu and sub-menu come from the build. Object pages (a model, a node, a job) start with the
   object bar `.obar`: switcher on the name, id, state, actions, then tabs and key facts (see model-head-8b). Every
   object named on a screen is a link to that object. No dead ends: empty, error and not-found states offer the
   next step.
10. **States of a screen.** Loading, empty, no-match and error states replace the region they belong to; they are
    not stacked under the page. Switch between them with the review aid:
    `<div class="aid"><b>Review aid · state</b><div class="seg" data-seg="st">…<button data-pane="loading">Loading</button>…</div></div>`
    and mark the alternatives `data-pane-of="st" data-value="normal"` / `… hidden`. The aid has a dashed violet edge
    so nobody takes it for product UI. Use it also to show variants B put on separate panels (other runtimes,
    other roles, first run). Every state B shows must exist in C, plus the ones you find in the source.
11. **Words.** Plain, direct English. Short labels. One name per thing: Overview (never Dashboard), Playground
    (never Chat as a page name), served name, model id, node, job, run, trial, suite. Runtimes are written vLLM,
    llama.cpp, MLX, SGLang, NIM, TensorFold, Basalt. Dates are `9 Dec 21:40` (the year only when it differs),
    durations `2 d 4 h`, `1:42`. No hype, no "not X but Y", no invented claims about the current product: a
    statement about today's behaviour needs a `file:line` you read.
12. **Design notes.** End each fragment with `<div class="annos">`: one `<p class="anno"><b>FROM B</b> …</p>` (what
    changed against option B and why) and one `<p class="anno"><b>FIXES</b> …</p>` listing the review ids the
    screen resolves. They show only when the reviewer turns notes on.

## Components (all in c.css; read it once)

Controls `btn` (`--primary --ghost --danger --confirm-danger --sm --icon`), `btns`, `input` (`--num`, `.mono`,
`.is-invalid`), `check`, `seg` (segmented control; `data-seg="group"` + `data-pane` switches panes, or
`data-toggle` buttons for a plain choice), `switch` (`role="switch" aria-checked`), `ocard` in `option-cards`
inside `[data-radio]`. Forms: `.fields` with `style="--n:3"` (columns) holding `.field` (label, control, `.hint`,
`.err` with `{i:state-failed}`); help is `<span class="help"><button type="button" aria-label="Help: X">i</button>
<span class="tip">text</span></span>` inside the label; `.savebar` (appears only when something changed; says what
changed and whether a restart is needed); `.fitcheck.ok|warn|bad`. Keep B's form look: visible labels, a hint line
where it carries a rule or a unit, errors under the field.
Layout `page`, `pagehead` (h1, `.stamp`, optional `.aid`, `.btns`), `g`, `col`, `card`, `kv` (`kv--2` two pairs per
row), `row`, `stack`, `tools` (filter bar on top of a table card), `pager`, `secnav` (section index), `tabs`
(`data-tabs` + `role="tab" aria-controls`), `stepper` (a flow: every step visible with what it decided), `timeline`.
Data `tbl` (`tbl--nw` no wrapping; `tr.group`, `tr.sel`, `tr.bad`; `td.act`; `.name`, `.sub`; `.p2` on a th and its
tds hides a second-priority column on phones), `kpis`, `figs`, `kpi`, `meter`, `progress`, `spark`, `chart` in
`plot`, `bars`, `heat`, `legend`, `chip`, `tag`, `badge`, `st`.
Messages `callout` (`--bad --warn --ok --info`), `empty`, `skel`, `banner`, `result`, `toast` (via `data-toast`),
`log`, `codebox` (with a `data-copy` button), `secret`, `danger`.
Overlays `dialog.dlg` (`dlg--wide`) opened by `data-dialog="id"`, closed by `data-close`; `aside.drawer` opened by
`data-drawer="id"`, closed by `data-close-drawer`; `menu` with `pop`; `pop.sw` switcher.
Behaviour hooks (app.js): `data-dialog`, `data-drawer`, `data-close`, `data-close-drawer`, `data-toast`,
`data-copy`, `data-toggle`, `data-seg`/`data-pane`/`data-pane-of`/`data-value`, `data-tabs` with `role=tab`,
`data-radio`, `data-select` with `data-row` (`data-show="id"` shows that `[data-detail]` pane), `.switch`,
`.menu > .btn`, `.help > button`. A button with none of these fails the check.

## Sample fleet (use these names and numbers on every screen)

| Node | Hardware | OS | Memory | State |
|---|---|---|---|---|
| node-a | NVIDIA GB10, unified | Ubuntu 24.04 LTS · arm64 | 119.7 GiB unified, 8.0 GiB reserve, 38.2 GiB free | Online (this master runs here), agent 0.9.4 |
| node-b | 2 × NVIDIA GeForce RTX 4060 Ti 16 GiB | Windows 11 Pro · x64 | 64.0 GiB RAM; GPU 0 5.1 GiB free, GPU 1 1.4 GiB free, 1.0 GiB reserve each | Degraded: agent outdated (0.9.2, master 0.9.4); GPU 1 used outside MirbadLLM |
| node-c | Apple M2 Max, unified | macOS 15.2 · arm64 | 64.0 GiB unified, 4.0 GiB reserve, 21.5 GiB free | Online |
| node-d | 1 × NVIDIA GeForce RTX 5060 Ti 16 GiB | Ubuntu 24.04 LTS · x64 | not reported yet | Pending approval, enrolled 6 min ago from 192.0.2.41 |

| Model id | Served name | Runtime | Node | State | Budget | Context | Speed |
|---|---|---|---|---|---|---|---|
| example-8b | example-8b-instruct | vLLM 0.11.2 | node-a | Ready, up 2 d 4 h | 24.0 GiB | 32,768 | 48.2 tok/s |
| coder-30b | example-coder-30b | vLLM | node-a | Ready, restart pending | 42.0 GiB | 65,536 | 61.7 tok/s |
| planner-3b | example-planner-3b | SGLang | node-a | Starting 1:42 | 10.0 GiB | 16,384 | — |
| embed-small | example-embed-small | llama.cpp | node-b GPU 0 | Ready, up 6 h | 2.5 GiB | 8,192 | 1,840 input tok/s |
| vision-12b | example-vision-12b | llama.cpp | node-b GPU 1 | Failed 4 min ago: CUDA out of memory on GPU 1 (needs 9.6 GiB, 1.4 GiB free) | 9.6 GiB | 16,384 | — |
| chat-4b-mlx | example-4b-mlx | MLX | node-c | Stopped, starts on request, idle stop 30 min | 6.0 GiB | 8,192 | — |

Ready 3 of 6. Nodes 3 of 4 online. Attention 4. Fleet generation 110 tok/s. Master version 0.9.4 (v1.0.0 in What's new).

Jobs and records: scenario job "Invoice suite · 10 Dec 14:05" running, 7 of 15 trials, deployments example-8b,
coder-30b, chat-4b-mlx; job "Game build suite · 9 Dec 13:00" failed at trial 4K·2 on coder-30b ("request timed out
after 600 s"), serving restoration needs recovery on node-a ("planner-3b did not return to Ready within 300 s");
tuning run on example-8b, 9 Dec 22:10, goal Interactive chat, winner MTP × 2 (+7.4 %), not applied; download on
node-b of owner/Example-Vision-12B-GGUF Q4_K_M, 3.2 of 7.6 GB, 12 MB/s; backups daily 03:00, keep 14, last run today
03:00 succeeded, file mirbadllm-backup-node-a-20261210-030000.json 2.4 MB; API keys laptop-cline (Inference),
ci-runner (Inference, Metrics), agent-ops (MCP Operator), grafana (Metrics), old-laptop (revoked); tokens
hf-personal (…k3Qz), ngc-team (…9fA1).

Screen file names are the same as option B's so the two can be compared page by page: overview, system-states,
serve, model, model-failed, model-settings, model-logs, model-benchmark, model-tune, model-new, install, chat,
evaluate, job-runner, evidence, evidence-failed, benchmark-library, scenarios, reviews, saved-runs, almanac,
operate, node, add-node, services, backup, restore, releases, access, keys, tokens, mcp, profile, login, error,
not-found. Add a new file for a screen or state B lacks.

## What each area hands in besides its screens

Use your area number NN as the file name in each folder. Tab-separated files have no header row; write real tab
characters; no tabs or line breaks inside a cell.

- `_src/cov/NN-area.tsv`, six columns: area name | the current function, field, state, message or figure (one per
  row, as fine as the function map lists them: one row per `####` block at least, and one per item for anything
  that moved or changed) | code location (`Pages/X.razor:120-140`) | the line number of the `###` heading in
  `docs/design/2026-12-redesign/current-functions.md` that the row belongs to, or the word `src` when you found
  the function in the source and the map does not list it | option C file(s), space-separated, `page.html` or
  `page.html#id` (the id must exist) | where it is on that screen and what changed. Every `###` heading in your
  part of the map needs at least one row carrying its line number. The word "removed" must not appear.
- `_src/findings/NN-area.tsv`, four columns: review id | `fixed`, `partly` or `reason` | option C file(s) | how the
  screen resolves it, or the reason it is not a design matter. One row for each id assigned to you, no others.
  The review text is in `_work/findings-src.tsv` (columns: section, id, screen, finding, severity, source,
  direction; the cross-cutting rows have pages in place of screen).
- `_src/missed/NN-area.md`: what option B or the function map missed or got wrong, each with the source location
  (`src/MirbadLLM.Web/...:line`) and where option C shows it. Read the real source for this; do not trust B or the
  map. Look for functions, fields, states, messages, validation rules, limits, defaults and figures.
- `_src/changes/NN-area.md`: every functional change your screens make against the current product (behaviour,
  not styling): what changes, why, the code location. Include the ones option B's `changes.md` lists for your
  screens when you keep them, and the functional defects (`D-nn`) shown corrected.
- `_work/progress/NN-area.md`, kept current while you work: screens done, screens left, check results (the
  `check.py` line for each screen), local CSS you added, anything you could not verify, questions for the lead.

## Added after the first three areas (model editor, evaluate, operate)

- A tab bar with `data-tabs data-hash` opens the tab named in the address, on load and when a link inside the page
  points at `#paneId`. Use that for "Go to field" and "see Services" links.
- Status vocabulary, the same words on every screen. Model: Ready, Starting, Stopping, Stopped, Failed. Node:
  Online, Degraded, Draining, Offline, Pending approval. Job: Queued, Running, Completed, Partial, Failed,
  Cancelled, Interrupted. Serving restoration: Not needed, Pending, Restoring, Restored, Settled not verified, Not
  verified, Needs recovery. Trial: Queued, Running, Done, Failed, Skipped, Not reached. Field check: Match,
  Mismatch, "n of m matched". Benchmark run: Completed, Failed; noise Quiet, Noisy, Noise unknown. Tuning run:
  Running, Completed, Failed, Cancelled; candidate Best, Accepted, Rejected, Failed. Publication: Not published
  here, Published, Withdrawn, Checking. Capability: Works, Failed, Not offered, Not checked.
- Sample correction: the Game build suite job stopped at its failed trial, so it reads 7 of 15 trials done, 1
  failed, 7 not reached (the deployment on node-c was never reached); "Re-run 8 trials".
- Screens that exist now and can be linked: serve, model, model-settings (ids `g-where`, `g-run`, `g-server`),
  model-new, model-benchmark, model-tune, evaluate, job-runner, evidence, evidence-failed, operate, node (tab ids
  `t-overview`, `t-gpus`, `t-services`, `t-operations`, `t-settings`), add-node, services, backup (draft).

