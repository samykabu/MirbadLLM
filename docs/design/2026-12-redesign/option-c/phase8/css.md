# Phase 8, package css (wave 2): the last old branches, UiKit, app.css and Bootstrap

Branch `redesign/c-phase8-css`, cut from `redesign/c-phase8` at 87ead0d, worktree `work/c-p8-css`, preview port 8093.
Items 5 (the files the runtime package held in wave 1) and 6 of `BUILD-PHASE8.md`.

## 1. State

Done. The model editor's parts and the model header draw only option C; `UiKit` and `ConfirmDialog.DangerFill` are
gone; `c.css` loses the old frame's two rules; `app.css` keeps only what a page uses (4,722 lines to 507); Bootstrap is
out of the layout and the repo, and its reboot, which every element relied on, now opens `app.css`. Nothing changed
for the user: see section 3, "Proof that nothing changed".

Commits:

- ca4fe42: the old branch of the model editor's parts and of the model header, `UiKit`, `DangerFill`, the dead scoped
  rules; tests rewritten.
- 6320fcb: `c.css` loses `.c-oldframe` and `.c-notices:not(.c-notices--c)`.
- 2767183: `app.css` pruned, Bootstrap removed, its reboot ported; the body's `--ss-statusbar-h` style and two dead
  tokens gone; tests rewritten.
- 05c83f3: a fault the comparison found: Blazor's `.validation-message` and `.invalid` rules are back, with a test.
- The notes and screenshots commit.

Checks on the branch image (`mirbadllm-demo:p8-css`, built by `preview.sh` with the commit, my container
`mirbadllm-p8-css` on 8093, full state `attention,jobs,library,runtimes,operate,backups,restoring,releases,access,
updatefail,imagepin`):

- `check.py --no-others`: 0 problems on 88 rebuilt routes.
- `contrast.py --no-others`: 28,514 text nodes on 88 routes in two themes, 0 under the floor.
- `keys.py`: 186 of 186 checks passed.
- `shellwidth.py`: the top bar fits at every width.
- A scrollbar probe of my own (`vscroll.py`, every route at 1366 and 400): no table wrapper shows a vertical
  scrollbar it should not. What scrolls both ways is meant to: `c-scroll` panels, logs, two scenario text areas, and
  at 400 px a `c-db` body laid out on every route (735 px tall, 1,393 px of content; its rules are `c.css`'s, which
  this package did not change; I did not look further).

Build: 0 warnings, 0 errors. Whole test project on 05c83f3: 7,143 tests, 7,128 passed, 15 skipped, 0 failed (base
87ead0d: the same counts; the old-branch tests were rewritten, none deleted).

Screenshots at 1366 dark in this folder: `css-model-overview-1366.png`, `css-model-editor-1366.png`,
`css-validation-1366.png` (the emptied Served name field, not saved), `css-move-dialog-1366.png`,
`css-install-model-1366.png`. They show no token or password.

## 2. What another package may rely on

- `UiKit` no longer exists (`Ui/UiKit.cs` is now `Ui/Tone.cs`, holding `Tone` and `CClass` as before). `CPage`,
  `CScope` and `ModelHeader` cascade nothing. No part has a `Kit` parameter. A part rendered with no scope draws
  option C.
- `ConfirmDialog` has no `DangerFill`. `RecipeTargetReport` has no `Kit`: it is always option C's table.
- `ModelHeader` writes no `ToastHost` of its own; the page's `CPage` holds the one toast host.
- `GgufPicker.FitLines`, `PlacementSection.OnNodeChangedAsync`, `MoveModelDialog.ProgressBody` and
  `RuntimePicker`'s `IsLlamaCpp`/`IsMlx`/`IsSglang`/`IsNim`/`IsTensorFold`/`SetRuntimeAsync` are gone (only the old
  branch called them).
- `App.razor` links `app.css`, then `c.css`, then the scoped bundle. There is no Bootstrap file, class or variable
  (`--bs-*`) left. The theme attribute keeps its name, `data-bs-theme`, because `js/shell.js` and `App.razor`'s
  inline script set it and both token blocks of `app.css` key on it.
- `app.css` now holds: the fonts, the two token blocks (`:root, [data-bs-theme=light]` and `[data-bs-theme=dark]`,
  which `HardeningTests` read), the element base (Bootstrap 5.3.3's reboot, then the product's own element rules),
  `.visually-hidden`, and the product classes the pages still write: `num`, `muted`, `icon`, `icon--lg`,
  `icon--spin`, `skip-link`, `theme-icon-light`, `theme-icon-dark`, `live-stamp` (with `-ok`, `-warn` and shell.js's
  `is-stale`), `dismiss`, Blazor's `validation-message` and `invalid`, and the ids `#blazor-error-ui`, `#main` and
  `#tip-slot`. A new class goes in `c.css` with the `c-` prefix.
- The `--ss-*` tokens all stay except `--ss-statusbar-h` and `--ss-sidenav-w`, which nothing read once the old frame's
  rules were gone (and `--ss-border-strong`, already absent).

## 3. Decisions, and what was deleted with its proof

### Item 5: the old branches

A part drew the old look only when no `UiKit.C` reached it, and only `CPage` and `CScope` cascaded that value. Every
page that uses these parts renders them inside its `CPage` (`ModelEditor` in both of its `CPage`s, `ModelOverview`,
`Logs`, `ModelBenchmark`, `ModelTune`, `InstallModel`; the `Backup` fragments are invoked inside `CPage`), and
`MoveModelDialog` handed its cascaded `Kit` to `RecipeTargetReport`, so the table was already the one shown. So the
`else` of every `@if (Kit == UiKit.C)` was never taken, and the inline `C ? … : …` always took the first value. Those
were unwrapped by script (the option C block kept, dedented; the old block dropped) and read through by hand.

Deleted with them: the scoped rules only the old markup used (`GgufPicker.razor.css` keeps `.c-me-fits`,
`GpuPicker.razor.css` keeps its three `c-` rules; `MoveModelDialog.razor.css`, `PlacementSection.razor.css` and
`RuntimePicker.razor.css` are deleted: none of their classes is in their component, and none uses `::deep`), and
`ModelHeader.razor.css`'s `.c-mh-alone`.

`NavPlace.Rebuilt` and `RebuiltPageAttribute` stay. The tests that use them (`NavMapTests.TheRebuiltMark_*` and the
page tests' `IsDefined` checks) keep a promise that still matters: a page marked rebuilt has a `CPage` root.
Deleting the mark means editing `Layout/NavMap.cs` and the `@attribute` line next to 34 pages' `@page` lines, all of
which the demo package owns in this wave. Section 5 asks the lead to do it after the merge.

Tests of the old branch, replaced by tests of the same promise in option C:

- `InstallModelTests`: the report is option C's table, one row per requirement, with or without a scope.
- `ModelEditorPartsCTests`: `FieldHelp_Classic_KeepsItsOldMarkup` became
  `FieldHelp_ForAControlWithItsOwnText_IsASpanLabel_ThatKeepsTheHelp`;
  `LlamaCppSection_Classic_EstimateHint_NamesNoInstallation` became
  `LlamaCppSection_AllCards_EstimateHint_NamesNoInstallation`.
- `ModelWorkspaceTests`: `Header_OnAPageThatIsNotRebuilt_…` became
  `Header_UsesThePagesToasts_SoAModelPageHasOneToastHost`.
- `TokensPageTests` renders the picker in a `CScope`; seven test classes lost their `AddCascadingValue(UiKit.C)`.

### Item 6: how a rule was proved unused

1. A browser pass (`domclasses.py`, my own script, outside the repo) over every route of `routes.json` plus two
   not-found routes, on the base image, in the full state, the calm fleet and `password` (sign-in, Error, Not found),
   at 1366 dark (opening every dialog trigger, every menu and popover, the dialogs inside menus, every tab and switch,
   and Ctrl+K, ? and A), 400 dark, 1366 light and 1920 dark. It collected 536 classes and every id. Only 13 of
   `app.css`'s classes and one of Bootstrap's (`visually-hidden`) are among them.
2. A source scan of every token in `.razor`, `.cs`, `.js`, `.css` and `.html` under `src/`. 432 `app.css` and 1,941
   Bootstrap selector classes have no token anywhere. 170 classes have a token but were never in the DOM; I read their
   hits: words, test ids, routes and C# names, except `is-stale`, which `js/shell.js` toggles on `.live-stamp`
   (kept). The `$"…{…}"` patterns in markup build ids and test ids, not classes.
3. Classes no markup names: Blazor's own. `ReconnectModal` uses only `c-` and `components-*` classes, which have no
   `app.css` rule; no page uses `NavLink`, `ErrorBoundary` or `ValidationSummary`. `ValidationMessage` and the
   `Input*` controls write `validation-message` and `invalid`: the first prune removed them, the comparison of an
   emptied Served name field caught it (the line lost its 4px top margin), and 05c83f3 brought both back.
4. `prune.py` removed every selector that needs a class outside that set or an id outside `blazor-error-ui`, `main`,
   `tip-slot`, then every rule left with no selector, the comment right above it, empty `@media` blocks and unused
   `@keyframes`. Element rules were kept, all of them.

### Bootstrap

No page used Bootstrap beyond its reboot and `.visually-hidden` (two table captions, ApiKeys and Tokens). Outside the
reboot its file has three classless rules: the `:root` `--bs-*` variables (nothing outside Bootstrap reads a
`--bs-*` variable), `[data-bs-theme=dark] { color-scheme: dark }` (`app.css` already sets it) and the breakpoint
variables. So Bootstrap went: the link in `App.razor` and `wwwroot/lib/bootstrap` (LICENSE, `bootstrap.min.css` 232,808
bytes, `bootstrap.bundle.min.js` 80,727 bytes, which no page loaded). Its reboot is ported to the top of `app.css` as
it was, with the custom properties written as the `--ss-*` tokens `app.css` had mapped them to, and with Bootstrap's
copyright and MIT line in its comment, as Bootstrap's own minified file carries it. BUILD-PHASE0's point holds:
buttons, inputs, selects and textareas inherit the page's font (a test reads that rule). `app.css`'s `--bs-*`
mapping block went with it.

### Sizes

| File | Before (87ead0d) | After |
| --- | --- | --- |
| `app.css` | 4,722 lines, 136,511 bytes | 507 lines, 17,644 bytes |
| `bootstrap.min.css` | 232,808 bytes | gone |
| `bootstrap.bundle.min.js` | 80,727 bytes (never loaded) | gone |
| `c.css` | | 11 lines out, 2 comment lines rewritten |

(Bytes as committed, LF line ends.)

### What was removed from app.css

972 selectors in 905 rules, plus the `--bs-*` mapping block, the
tokens `--ss-statusbar-h` and `--ss-sidenav-w`, and two orphan comments. Every removed selector needs at least one
of these 517 classes (grouped by their first word; the counts are classes):

- tag (18): `tag-chip`, `tag-chip--more`, `tag-chip--removable`, `tag-editor`, `tag-editor-add`, `tag-editor-row`, `tag-filter`, `tag-filter-chips`, `tag-filter-label`, `tag-list`, `tag-managed`, `tag-protected`, `tag-quant`, `tag-remove`, `tag-suggested`, `tag-toggle`, `tag-toggle--suggested`, `tag-toggle-count`
- wizard (18): `wizard`, `wizard-blocker`, `wizard-count`, `wizard-enter-guard`, `wizard-footer`, `wizard-meter`, `wizard-nav`, `wizard-step`, `wizard-step--current`, `wizard-step--done`, `wizard-step--locked`, `wizard-step-btn`, `wizard-step-hint`, `wizard-step-label`, `wizard-step-num`, `wizard-step-text`, `wizard-steps`, `wizard-wrap`
- chart (17): `chart`, `chart-area`, `chart-area-edge`, `chart-bounds`, `chart-empty`, `chart-grid`, `chart-grid--4`, `chart-head`, `chart-help`, `chart-hover`, `chart-line`, `chart-line--1`, `chart-line--2`, `chart-line--dotted`, `chart-note`, `chart-plot`, `chart-title`
- chat (14): `chat`, `chat-code`, `chat-composer`, `chat-composer-wrap`, `chat-conversation`, `chat-hint`, `chat-main`, `chat-settings`, `chat-settings-body`, `chat-settings-heading`, `chat-settings-model`, `chat-settings-rest`, `chat-settings-summary`, `chat-settings-toggle`
- form (14): `form-block-title`, `form-check`, `form-check-input`, `form-control`, `form-footer`, `form-footer-note`, `form-label`, `form-range`, `form-section`, `form-section-intro`, `form-sections`, `form-select`, `form-switch`, `form-text`
- svc (14): `svc-denied`, `svc-desc`, `svc-error`, `svc-kind`, `svc-manage`, `svc-mem`, `svc-name`, `svc-state`, `svc-state-detail`, `svc-switch`, `svc-switch-text`, `svc-switch-track`, `svc-unit`, `svc-uptime`
- release (13): `release-card`, `release-card--current`, `release-card-head`, `release-card-title`, `release-dot`, `release-group--added`, `release-group--changed`, `release-group--fixed`, `release-group-title`, `release-lines`, `release-list`, `release-pr`, `release-summary`
- state (12): `state`, `state--failed`, `state--ready`, `state--starting`, `state--stopped`, `state--stopping`, `state-cell`, `state-dot`, `state-dot--busy`, `state-dot--failed`, `state-dot--ready`, `state-elapsed`
- btn (10): `btn`, `btn-danger`, `btn-danger-fill`, `btn-ghost`, `btn-outline-danger`, `btn-outline-light`, `btn-outline-primary`, `btn-outline-secondary`, `btn-primary`, `btn-sm`
- tabs (10): `tabs`, `tabs--line`, `tabs--segmented`, `tabs-bar`, `tabs-list`, `tabs-panel`, `tabs-tab`, `tabs-tab-count`, `tabs-tab-label`, `tabs-tab-status`
- bar (9): `bar-fill`, `bar-fill--secondary`, `bar-label`, `bar-list`, `bar-row`, `bar-row--highlight`, `bar-row--muted`, `bar-track`, `bar-value`
- headroom (9): `headroom`, `headroom-bar`, `headroom-head`, `headroom-seg`, `headroom-seg--models`, `headroom-seg--other`, `headroom-seg--reserve`, `headroom-title`, `headroom-total`
- model (9): `model-card`, `model-card-actions`, `model-card-body`, `model-card-head`, `model-card-id`, `model-card-title`, `model-grid`, `model-panel-head`, `model-panel-job`
- nav (9): `nav-group`, `nav-group-title`, `nav-link-ss`, `nav-list`, `nav-meta`, `nav-meta--attention`, `nav-meta--live`, `nav-tile`, `nav-toggle`
- page (9): `page`, `page-alert`, `page-grid--two`, `page-header`, `page-header--compact`, `page-header-actions`, `page-header-back`, `page-header-subtitle`, `page-header-text`
- tile (9): `tile`, `tile-detail`, `tile-foot`, `tile-foot--no-trend`, `tile-label`, `tile-number`, `tile-number--empty`, `tile-unit`, `tile-value`
- field (8): `field`, `field--action`, `field--wide`, `field-grid`, `field-head`, `field-head--split`, `field-hint`, `field-label`
- job (8): `job-candidate`, `job-candidate-why`, `job-intro-actions`, `job-intro-body`, `job-phase`, `job-progress`, `job-progress-head`, `job-times`
- pager (8): `pager`, `pager-bar`, `pager-btn`, `pager-gap`, `pager-num`, `pager-pages`, `pager-range`, `pager-size`
- source (8): `source-list`, `source-option`, `source-option-note`, `source-option-text`, `source-option-title`, `source-picker`, `source-row`, `source-row-actions`
- tour (8): `tour`, `tour-actions`, `tour-body`, `tour-card`, `tour-count`, `tour-skip`, `tour-spot`, `tour-title`
- callout (7): `callout`, `callout--busy`, `callout--failed`, `callout--ready`, `callout-actions`, `callout-body`, `callout-title`
- col (7): `col-actions`, `col-check`, `col-checkpoint`, `col-opt`, `col-parsers`, `col-primary`, `col-wide`
- is (7): `is-denied`, `is-on`, `is-open`, `is-scroll-end`, `is-scroll-start`, `is-selected`, `is-winner`
- msg (7): `msg`, `msg--user`, `msg-error`, `msg-reasoning`, `msg-role`, `msg-stats`, `msg-text`
- discovered (6): `discovered-body`, `discovered-filter`, `discovered-group`, `discovered-intro`, `discovered-table`, `discovered-toolbar`
- download (6): `download`, `download-body`, `download-foot`, `download-head`, `download-intro`, `download-panel`
- kv (6): `kv`, `kv--wide`, `kv-full`, `kv-group`, `kv-groups`, `kv-head`
- plan (6): `plan-phase`, `plan-step--skipped`, `plan-step-check`, `plan-step-title`, `plan-step-why`, `plan-steps`
- rail (6): `rail-keys`, `rail-node`, `rail-node-id`, `rail-node-memory`, `rail-node-memory--missing`, `rail-nodes`
- restore (6): `restore-detail`, `restore-notes`, `restore-options`, `restore-progress-row`, `restore-step`, `restore-steps`
- shortcuts (6): `shortcuts-dialog`, `shortcuts-groups`, `shortcuts-head`, `shortcuts-list`, `shortcuts-note`, `shortcuts-toggle`
- bench (5): `bench-actions`, `bench-facts`, `bench-panel`, `bench-result`, `bench-work`
- brand (5): `brand`, `brand-host`, `brand-lockup`, `brand-mark`, `brand-word`
- bulk (5): `bulk-actions`, `bulk-bar`, `bulk-count`, `bulk-list`, `bulk-note`
- change (5): `change-arrow`, `change-label`, `change-list`, `change-new`, `change-old`
- chip (5): `chip`, `chip--busy`, `chip--failed`, `chip--inline`, `chip--ready`
- hub (5): `hub-block`, `hub-facts`, `hub-head`, `hub-subtitle`, `hub-title`
- row (5): `row-actions`, `row-menu`, `row-menu-item`, `row-menu-list`, `row-menu-trigger`
- sidenav (5): `sidenav`, `sidenav-foot`, `sidenav-foot-card`, `sidenav-head`, `sidenav-version`
- swatch (5): `swatch`, `swatch--block`, `swatch--dashed`, `swatch--dotted`, `swatch--outline`
- agent (4): `agent-update`, `agent-updates`, `agent-updates-actions`, `agent-updates-list`
- compare (4): `compare`, `compare-head`, `compare-noisy`, `compare-settings`
- delta (4): `delta`, `delta--better`, `delta--same`, `delta--worse`
- help (4): `help-panel`, `help-popover`, `help-popover-text`, `help-popover-title`
- models (4): `models-meta`, `models-name`, `models-name-part`, `models-table`
- panel (4): `panel`, `panel--scroll-x`, `panel-body`, `panel-label`
- review (4): `review-flag`, `review-list`, `review-row`, `review-value`
- section (4): `section`, `section-head`, `section-note`, `section-tight`
- sparkline (4): `sparkline`, `sparkline-area`, `sparkline-empty`, `sparkline-line`
- ss (4): `ss-dialog`, `ss-dialog-actions`, `ss-dialog-body`, `ss-dialog-inner`
- statusbar (4): `statusbar`, `statusbar-alerts`, `statusbar-end`, `statusbar-readouts`
- tone (4): `tone-other`, `tone-reserve`, `tone-series-1`, `tone-series-2`
- verdict (4): `verdict`, `verdict--bad`, `verdict--ok`, `verdict--warn`
- auth (3): `auth`, `auth-form`, `auth-panel`
- backup (3): `backup-actions`, `backup-hub`, `backup-panel`
- budget (3): `budget-check`, `budget-check--ok`, `budget-check--over`
- conn (3): `conn-banner`, `conn-banner-age`, `conn-banner-num`
- data (3): `data-table`, `data-table--stack`, `data-table--stack-wide`
- destination (3): `destination-kind`, `destination-status`, `destination-where`
- empty (3): `empty`, `empty--inline`, `empty-actions`
- legend (3): `legend`, `legend-item`, `legend-value`
- maintenance (3): `maintenance-actions`, `maintenance-banner`, `maintenance-text`
- qa (3): `qa-details`, `qa-list`, `qa-question`
- snippet (3): `snippet`, `snippet-head`, `snippet-steps`
- table (3): `table-filter`, `table-legend`, `table-toolbar`
- winner (3): `winner`, `winner-text`, `winner-title`
- checkpoint (2): `checkpoint-path`, `checkpoint-value`
- copy (2): `copy-row`, `copy-status`
- danger (2): `danger-zone`, `danger-zone-text`
- failure (2): `failure`, `failure-cause`
- icon (2): `icon--chevron`, `icon-btn`
- info (2): `info-btn`, `info-btn--th`
- nodes (2): `nodes-agent-version`, `nodes-table`
- outcome (2): `outcome-reason`, `outcome-reason-details`
- parsers (2): `parsers-sep`, `parsers-value`
- progress (2): `progress-fill`, `progress-track`
- readout (2): `readout`, `readout--gpu`
- reason (2): `reason-list`, `reason-name`
- segmented (2): `segmented`, `segmented-option`
- services (2): `services-agent`, `services-table`
- snapshot (2): `snapshot-actions`, `snapshot-export`
- tiles (2): `tiles`, `tiles--4`
- tip (2): `tip`, `tip-text`
- whats (2): `whats-new`, `whats-new-actions`
- wl (2): `wl-protected`, `wl-unit`
- active (1): `active`
- add (1): `add-node`
- bars (1): `bars`
- blazor (1): `blazor-error-boundary`
- bottomnav (1): `bottomnav`
- candidate (1): `candidate-why`
- card (1): `card-flags`
- code (1): `code-block`
- confirm (1): `confirm-field`
- connect (1): `connect-clients`
- create (1): `create-key-form`
- created (1): `created-key`
- drawer (1): `drawer-backdrop`
- fact (1): `fact`
- facts (1): `facts`
- filter (1): `filter-count`
- loading (1): `loading-line`
- log (1): `log-pane`
- login (1): `login-brand`
- main (1): `main`
- name (1): `name-list`
- output (1): `output-grid`
- plain (1): `plain-list`
- quiet (1): `quiet-note`
- readouts (1): `readouts`
- saved (1): `saved-runs-panel`
- shell (1): `shell`
- snippets (1): `snippets`
- spacer (1): `spacer`
- status (1): `status-maintenance`
- strength (1): `strength`
- summary (1): `summary-band`
- switch (1): `switch-row`
- th (1): `th-help`
- throughput (1): `throughput-head`
- token (1): `token-picker-manage`
- toolbar (1): `toolbar`
- transition (1): `transition-note`
- vitals (1): `vitals-band`

From Bootstrap: every class (1,941 selectors' worth: grid, utilities, components, forms, buttons) except
`visually-hidden`, which `app.css` now defines.

From `c.css`: `.c-oldframe` (two rules) and `.c-notices:not(.c-notices--c)` (one rule in a media block). No markup
writes `c-oldframe` since wave 1, and every `c-notices` element has `c-notices--c`.

### Proof that nothing changed

Base image `mirbadllm-demo:p8-css-base` (87ead0d) against the branch image, with `oldpages.py`'s capture (every
element's classes, box and computed style) and its compare:

- Same container, CSS swapped by request interception (base `app.css` and Bootstrap against the pruned `app.css`
  with Bootstrap empty), calm fleet: every route at 1366 dark, 1366 light and 400 dark, every dialog the capture opens
  (142 pages and dialogs), and the `password` pages (sign-in, Error, Not found, a redirected page) in both themes:
  "same structure and styles on every page".
- Base image against branch image: calm at 1366 dark, 1366 light and 400 dark; `attention` at 1366 dark and light and
  with its 358 pages and dialogs; `password` in both themes. `password`: same on every page. Elsewhere the differences
  are all live: the Overview and Monitoring heat strips and the order of the coloured model dots (traffic), the
  capability panel's probe rows on fake-coder's overview, row widths from "Updated Xs ago" and job times, and the
  build string (the base image carries its commit, the calm and attention branch images did not), which narrows the
  version on Releases and the agent chip on a node. A second capture of the same branch container minutes later shows
  the same kinds of differences on the same pages. No class, element or style changed otherwise.
- The emptied Served name field (`invalid.py`): border, the validation line's margin, size and colour are the same as
  on the base image in both themes, after 05c83f3.

## 4. Coverage

| Check | Where | Result |
| --- | --- | --- |
| DOM class pass, base image | full state, calm, password; 4 sizes and themes | 536 classes, 13 from app.css, 1 from Bootstrap |
| CSS swap compare, same container | calm: 1366 dark, 1366 light, 400 dark, dialogs; password both themes | no difference |
| Image compare | calm: 1366 dark, light, 400 dark | live data only |
| Image compare | attention: 1366 dark, light, 358 pages and dialogs | live data only |
| Image compare | password: sign-in, Error, Not found, redirected pages, both themes | no difference |
| Validation styles | model editor, emptied Served name, both themes | same as base |
| `check.py`, `contrast.py`, `keys.py`, `shellwidth.py` | branch image, full state | 0 problems, 0 under the floor, 186/186, fits |
| Scrollbar probe | branch image, full state, 1366 and 400 | none unintended |

Not checked: hover, focus and active styles one by one (the compare captures the resting state; a removed rule only
ever went with a class no page writes, so a pseudo-class rule on a kept class was not touched); the reconnect dialog
in its open states (it uses only `c-` classes and its own scoped file, neither changed); browsers other than
Chromium; the 1920 width in the compares (only in the DOM pass).

## 5. What the lead must do

- After this merges and the demo package's wave is in: delete `NavPlace.Rebuilt`, `RebuiltPageAttribute` and the
  pages' `@attribute [RebuiltPage]` lines, and replace the tests that read them with one that every routable page has
  a `CPage` root (section 3).
- `PRODUCT.md` line 51 still says "Bootstrap 5 as the base": not my file; it should say the console's own
  stylesheets (`app.css` and option C's `c.css`).
- `js/shell.js` queries `#chat-conversation .msg`, but no markup writes `msg` any more: a stale selector (not mine).
- `ModelFieldHelp.MoveTarget` and `MoveToken` may have no reader since the old move dialog went; I left them.
- Demo, for the demo package: in the base image's full state the operate step hung at `wait "$edge"` (the first
  SIGTERM to agent-demo-edge was lost; a second `kill -TERM` inside the container let it finish). The branch image's
  run went through. Also, `preview.sh` builds with the commit only for `operate`, `releases` and `updatefail`; an
  image built for the calm fleet and then started with `updatefail` by `docker run` times out at "demo-bad's update
  to fail", because master and agents are the same build.
- Nothing of mine is left running: my container is stopped and removed, and so are `mirbadllm-demo:p8-css-base` and
  `mirbadllm-demo:p8-css`.
