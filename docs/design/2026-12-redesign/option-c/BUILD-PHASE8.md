# Option C build, phase 8: runtime fields, cleanup, UI checks in CI, go-live notes

Branch `redesign/c-phase8`, cut from `redesign/option-c` at b8a2251 (phases 0 to 7 and main with the runtime package
#93 merged), pull request into `redesign/option-c`. Read `BUILD-PHASE0.md` to `BUILD-PHASE7.md` first. This phase does
not switch the live console: the owner's coordinator opens `redesign/option-c` into `main` later.

Status: all packages merged (830cb67); phase checks running.

## 1. Plan, packages, file ownership, status

Scope: `work/briefs/build-phase8.md` items 1 to 13 (A runtime fields, B cleanup, C UI checks in CI, D go-live).

Packages, as in phases 1 to 7: branch `redesign/c-phase8-<name>`, worktree `work/c-p8-<name>`, notes in
`phase8/<name>.md`, merged into `redesign/c-phase8` by the lead. Rules for a worker: `work/briefs/phase8-package-common.md`
(outside the repository). Workers run on Opus, at most two at a time, in the foreground; at most two package previews.

| Package | Wave | Port | Items | State | Owner of |
|---|---|---|---|---|---|
| Spine | 0 | — | plan | done (this commit) | this file, `tools/ui-check/routes.json`, `wwwroot/c.css`, `Layout/*` except where a package below names it |
| runtime | 1 | 8092 | 1, 2, 3, 4, 9 | merged (6249fec) | `Pages/ModelEditor*` (the model editor: Add model and Settings), `Components/ModelEditor/*`, `ModelFieldHelp.cs`, `ModelFieldDefaults*`, `PlacementEditing.cs`, `LlamaCppEditing.cs`, the "Image changed" status on `Pages/ModelOverview.razor`, `Ui/ModelHeader.razor`, `Pages/Models.razor` and the attention list (`Ui/FleetStatus*`, `Ui/AttentionItem*`, `Ui/AttentionWords*`: one new item kind), the parity fixtures `tests/.../Web/Fixtures/ModelEditorParity/` and drivers, their tests; a demo state `imagepin` if one can be made (`deploy/demo/*`, small, listed) |
| parts | 1 | 8093 | 5 | merged (5ca9cec) | `Layout/MainLayout.razor` (old-frame branch), the old branch of each two-way part (`UiKit`) in `Components/Ui/*`, `Components/Layout/*`, `Components/Pages/*` except `ModelEditor*`, `Ui/NodeSelector.razor` (unused markup), `UiKit` itself, their tests. Not the files runtime owns in wave 1 (`Components/ModelEditor/*`, `Pages/ModelEditor*`, `Ui/ModelHeader.razor`, `Pages/ModelOverview.razor`, `Pages/Models.razor`, `Ui/FleetStatus*`, `Ui/Attention*`): css removes their old branches in wave 2 |
| css | 2 | 8093 | 6, and 5 for the files runtime held | merged (0188b7d) | `wwwroot/app.css`, Bootstrap's link in the layout (`Components/App.razor` or wherever it is loaded), the old branches left in the files runtime held in wave 1, `UiKit` if it can then go, their tests |
| demo | 2 | 8092 | 7, 8, 11, 13 | merged (68cd97d) | `DevSeed.cs` and its move (`deploy/demo/*` or a demo-only class), `Program.cs` (its DevSeed and `/dev/kit` lines), `Pages/KitSample.razor`, `Layout/KitSampleLayout.razor`, the redirects of moved routes (`Layout/NavMap.cs` or the page's own `@page`), `.github/workflows/ci.yml` (the new UI-check job only), `tools/ui-check/*` (what the CI job needs), `tests/.../Deploy/*`, their tests |
| cov-a | 3 | 8092 | 10 for phases 1 to 3 and the cross findings XC-* | merged (4d9b533) | `phase1/` to `phase3/` `coverage.md` (rows it closes), `phase8/cov-a.md`, small fixes on the screens of phases 1 to 3 that close a row (each listed), their tests |
| cov-b | 3 | 8093 | 10 for phases 4 to 7 | merged (fdbd826) | `phase4/` to `phase7/` `coverage.md` (rows it closes), `phase8/cov-b.md`, small fixes on the screens of phases 4 to 7 that close a row (each listed), their tests |
| golive | 4 | — | 12 | merged (89c46cf) | `GO-LIVE.md` only |
| tidy | 4 | 8092 | left-overs of waves 1-3 | merged (a5a2218) | `RebuiltPageAttribute`/`NavPlace.Rebuilt` and the pages' attribute lines, `wwwroot/js/shell.js` (stale `.msg` selector), `PRODUCT.md` (Bootstrap line), unused `ModelFieldHelp` entries, `Ui/FleetStatus.cs` (".;" in Needs you), `Pages/Nodes.razor` counts (XC-10), the tallies of `phase1/` to `phase7/` `coverage.md`, `phase8/coverage.md`, their tests |
| review | 5 | 8093 | the coordinator's review of 23 Dec (7 items) | running | `LlamaCppEditing.cs`, `Mcp/MirbadMcpTools.cs` (its llama.cpp lookup), `NodeStatusCache.cs` (revert the reason's date) and the page that shows it, `ModelEditor.razor` (llama.cpp versions), `PlacementEditing.cs`, `ci.yml` (ui-check job only), `wwwroot/js/tour.js`, `Ui/ImageChangedCallout.razor`, their tests |
| checks | 6 | 8092 | the phase checks | waiting | lead: the whole test project twice, all UI checks on all routes in the full demo state, `phase8/coverage.md` |

Why this split: the editor fields (A) and the two-way parts (B5) touch different files if `Components/ModelEditor/*`
waits for wave 2. The stylesheet clean-up (B6) can only prove a rule unused once the old branches are gone, so it
follows `parts`. The CI job (C11) needs the demo's final shape (DevSeed moved, `/dev/kit` rule), so it sits with the
demo items. Coverage and GO-LIVE come last, on the merged tree.

Lead after each wave: merge, build with 0 warnings, the whole test project, move routes in `routes.json`, look at the
pages the wave touched.

## 2. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE7 section 3 still hold.

1. **No old look is left (parts, css).** After wave 2 every part draws only option C. A test that checked the old
   branch is replaced by one that checks the same promise in option C, never deleted to make the run green.
2. **A removed rule is proved unused (css).** The css notes list every selector removed and how it was found unused.
3. **Image changed (runtime).** One source: `ModelStatus.ImageChanged`. The model page, the Models list and the
   Overview's attention list say "Image changed" with the next step "Refresh the recipe image" (a confirmed call to the
   product's `MoveService.RefreshRecipeImageAsync`, never on load).
4. **The demo seed (demo).** Outside Development and the demo it is refused, as today; the demo states keep working.
5. **The UI-check job (demo).** Windows self-hosted runner only, skipped when only Markdown changed, stops its
   container on failure, a failed check fails the job.

## 3. Status log

- Spine: plan written (this commit).
- Wave 1 integration (lead): both packages merged without conflict; build 0 warnings; the whole test project 7,143
  tests, 7,128 passed, 15 skipped, 0 failed (base 7,138: runtime added 26, parts removed 21 tests of deleted components,
  listed in `phase8/parts.md`). `routes.json` gained `/models/fake-pinned/overview` and `/settings` (state `imagepin`).
  Runtime: Basalt effort and draft depth, Thinking off sends, the pin read-only, "Image changed" on header, Overview
  (callout with a confirmed "Refresh the recipe image"), Models and Needs you (`AttentionKind.Image`), parity fixtures
  with the new keys written by hand, item 9, demo state `imagepin` (`phase8/runtime.md`). Parts: old frame and every old
  branch outside the runtime files deleted; oldpages.py found no change on 84 of 86 routes (the other two differ only by
  live demo traffic) (`phase8/parts.md`).
- Finding for the owner: `PUT /api/models/{id}` accepts a client-sent `container.pinnedImageId` (the demo relies on it).
- Wave 2 integration (lead): css fast-forwarded, demo merged without conflict; build 0 warnings; the whole test
  project 7,189 tests, 7,174 passed, 15 skipped, 0 failed. Css: `UiKit` and every old branch gone, `app.css` 4,722 to
  507 lines, Bootstrap removed (its reboot and `.visually-hidden` ported into `app.css`), no computed-style change found
  (`phase8/css.md`). Demo: `DevSeed` in `Demo/DevSeed.cs`, registered only when configured and in Development, the master
  refuses to start with a seed setting elsewhere; `/dev/kit` Not found in production (test); main's 34 page routes all
  answer, five old query addresses redirect (`phase8/demo.md`); job `ui-check` in `ci.yml` on the Windows runner,
  gated on `WINDOWS_CI` and a new `UI_CHECK_CI`: the runner `mirbadllm-win` (RESALDEV2) has no Docker engine its
  account can reach (Docker Desktop's service stopped), so the job cannot run there yet. Owner decision.
- Item 10 is split by phase into cov-a and cov-b (about 130 "partly" lines in seven coverage files).
- Wave 3 integration (lead): cov-a fast-forwarded, cov-b (notes only) merged without conflict; build 0 warnings.
  cov-a: 55 of 82 partly rows closed, 27 stay partly with reasons; fixes: takeover failure and move-dialog Start in plain
  words, an offline node's last contact as "23 Dec 14:27 UTC" (`phase8/cov-a.md`). cov-b: 5 of 6 closed (rows already met
  across two packages or by phase 6), B 22 stays for the owner (`phase8/cov-b.md`).
- Wave 4 integration (lead): tidy fast-forwarded, golive merged without conflict; build 0 warnings. Tidy:
  `RebuiltPageAttribute` and `NavPlace.Rebuilt` deleted (a test now checks every routable page has a `CPage` root),
  `shell.js`'s Playground selector, `PRODUCT.md`/`README.md` no longer name Bootstrap, two unused `ModelFieldHelp`
  entries, "Needs you" reasons as sentences (`FleetStatus.ReasonsText`), Nodes rows count through
  `FleetStatus.CountModelsOn` (XC-10 still partly: Node detail), tallies recounted, `phase8/coverage.md`
  (`phase8/tidy.md`). Golive: `GO-LIVE.md` (sample records written by this branch's stores read back by main's stores
  in a temporary worktree: no record main cannot read; `backup-schedule.json` is ignored by main).
- Final run 1 on 830cb67 (with the image build running beside it): 7,196 tests, 3 failed (two Evidence Board tests and
  one job-results test, untouched by phase 8; a toast read after its 4.2 s and two timeouts); the two classes alone 33 of
  33. Run 2 alone: 7,196, 1 failed (`FleetExitTests`, "address already in use" on a random port); alone 7 of 7.
- The coordinator's review of 23 Dec: package `review` fixes items 1-6 (MCP llama.cpp lookup kept as main's, the offline
  reason's date back to main's format, unverified llama.cpp versions listed, a reason when Docker did not answer, the
  ui-check job on pull requests only with 60 min, tour.js selectors, the callout's token source); the lead does the
  GO-LIVE items (6, 7).
