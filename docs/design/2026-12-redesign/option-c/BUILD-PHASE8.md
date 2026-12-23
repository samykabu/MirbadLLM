# Option C build, phase 8: runtime fields, cleanup, UI checks in CI, go-live notes

Branch `redesign/c-phase8`, cut from `redesign/option-c` at b8a2251 (phases 0 to 7 and main with the runtime package
#93 merged), pull request into `redesign/option-c`. Read `BUILD-PHASE0.md` to `BUILD-PHASE7.md` first. This phase does
not switch the live console: the owner's coordinator opens `redesign/option-c` into `main` later.

Status: wave 1 running (runtime, parts).

## 1. Plan, packages, file ownership, status

Scope: `work/briefs/build-phase8.md` items 1 to 13 (A runtime fields, B cleanup, C UI checks in CI, D go-live).

Packages, as in phases 1 to 7: branch `redesign/c-phase8-<name>`, worktree `work/c-p8-<name>`, notes in
`phase8/<name>.md`, merged into `redesign/c-phase8` by the lead. Rules for a worker: `work/briefs/phase8-package-common.md`
(outside the repository). Workers run on Opus, at most two at a time, in the foreground; at most two package previews.

| Package | Wave | Port | Items | State | Owner of |
|---|---|---|---|---|---|
| Spine | 0 | — | plan | done (this commit) | this file, `tools/ui-check/routes.json`, `wwwroot/c.css`, `Layout/*` except where a package below names it |
| runtime | 1 | 8092 | 1, 2, 3, 4, 9 | starting | `Pages/ModelEditor*` (the model editor: Add model and Settings), `Components/ModelEditor/*`, `ModelFieldHelp.cs`, `ModelFieldDefaults*`, `PlacementEditing.cs`, `LlamaCppEditing.cs`, the "Image changed" status on `Pages/ModelOverview.razor`, `Ui/ModelHeader.razor`, `Pages/Models.razor` and the attention list (`Ui/FleetStatus*`, `Ui/AttentionItem*`, `Ui/AttentionWords*`: one new item kind), the parity fixtures `tests/.../Web/Fixtures/ModelEditorParity/` and drivers, their tests; a demo state `imagepin` if one can be made (`deploy/demo/*`, small, listed) |
| parts | 1 | 8093 | 5 | starting | `Layout/MainLayout.razor` (old-frame branch), the old branch of each two-way part (`UiKit`) in `Components/Ui/*`, `Components/Layout/*`, `Components/Pages/*` except `ModelEditor*`, `Ui/NodeSelector.razor` (unused markup), `UiKit` itself, their tests. Not the files runtime owns in wave 1 (`Components/ModelEditor/*`, `Pages/ModelEditor*`, `Ui/ModelHeader.razor`, `Pages/ModelOverview.razor`, `Pages/Models.razor`, `Ui/FleetStatus*`, `Ui/Attention*`): css removes their old branches in wave 2 |
| css | 2 | 8093 | 6, and 5 for the files runtime held | waiting | `wwwroot/app.css`, Bootstrap's link in the layout (`Components/App.razor` or wherever it is loaded), the old branches left in the files runtime held in wave 1, `UiKit` if it can then go, their tests |
| demo | 2 | 8092 | 7, 8, 11, 13 | waiting | `DevSeed.cs` and its move (`deploy/demo/*` or a demo-only class), `Program.cs` (its DevSeed and `/dev/kit` lines), `Pages/KitSample.razor`, `Layout/KitSampleLayout.razor`, the redirects of moved routes (`Layout/NavMap.cs` or the page's own `@page`), `.github/workflows/ci.yml` (the new UI-check job only), `tools/ui-check/*` (what the CI job needs), `tests/.../Deploy/*`, their tests |
| finish | 3 | 8092 | 10, 12, phase checks | waiting | `phase8/coverage.md`, tests for rows that rest on reading, small fixes that close a "partly" row (each listed), `GO-LIVE.md`, the phase checks |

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
