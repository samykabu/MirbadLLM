# Phase 8: the coverage list

Phase 8's own items (`work/briefs/build-phase8.md`, items 1 to 13), one line each, with how each was checked and the
package note that has the detail. Then item 10 in numbers: the rows still `partly` in the phase coverage files of phases
1 to 7. Written by the tidy package in wave 4 from the package notes in this folder; the lead's checks of the whole
phase (wave 5) are in `BUILD-PHASE8.md`.

## Items 1 to 13

| Item | What | State | How checked | Note |
|---|---|---|---|---|
| 1 | Basalt reasoning effort and draft depth in the editor, off with the backend's reason on an older Basalt or agent | met | tests (`ModelEditor*` Basalt tests, the parity fixtures of settings- and new-basalt); seen at 1366 dark (`runtime-editor-basalt-1366.png`) | `runtime.md` 1 |
| 2 | Thinking off sends: "The switch" or "Lowest effort", only where the runtime takes it, no restart | met | tests (`ModelEditor.AppliesNow`, `SettingChanges`, parity fixtures of vllm, llamacpp, sglang, basalt); seen (`runtime-editor-thinking-off-1366.png`) | `runtime.md` 1 |
| 3 | The image pin read-only, and "Image changed" on the model page, Models, Overview's attention list, with a confirmed "Refresh the recipe image" | met | tests (`ImageChangedCallout`, `AttentionKind.Image`, `FleetStatusTests`); seen in the `imagepin` state (`runtime-model-image-changed-1366.png`, `runtime-models-image-changed-1366.png`, `runtime-overview-needs-you-1366.png`); `check.py` dialog pass changes nothing | `runtime.md` 1 |
| 4 | `muse_glimmer` offered as a reasoning parser | met | test | `runtime.md` 1 |
| 5 | Old frame and every two-way part's old branch deleted; `NodeSelector`'s unused markup | met | `oldpages.py` on 84 of 86 routes no change (the other two differ by live demo traffic); tests rewritten to the same promise; `check.py` 0 problems on 86 routes | `parts.md`, `css.md` |
| 6 | Unused `app.css` rules and Bootstrap removed, each proved unused | met | `domclasses.py` browser pass over every route, grep over `.razor`, `.cs`, `.js`; `app.css` 4,722 to 507 lines; Bootstrap gone (its reboot ported); no computed-style change found; `check.py` 0 problems on 88 routes | `css.md` |
| 7 | `DevSeed` moved next to the demo, refused outside Development and the demo | met | tests (`TheMaster_DoesNotStart_WhenTheSeedIsSetInProduction` starts the real master); every demo state still starts | `demo.md` 3 |
| 8 | `/dev/kit` only in Development; production answers Not found | met | test `OldAddressTests.TheDevelopmentSample_IsNotFound_InProduction` | `demo.md` 3 |
| 9 | Only available runtimes offered; the model's own unavailable runtime said as such; `LlamaCppEditing.Runtime` checks availability | met | tests (`PlacementNode.RuntimeKinds`, `Unavailable`, `LlamaCppEditing.Runtime`, `MlxEditing.Runtime`) | `runtime.md` 1 |
| 10 | Every "partly" row of phases 1 to 7 closed where it can be, the rest listed with why | partly | each row checked again: tests, browser (full demo state), code reading; 60 of 88 closed, 29 still partly (below) | `cov-a.md`, `cov-b.md`, `tidy.md` |
| 11 | UI checks in CI on the Windows self-hosted runner | partly | the job `ui-check` is in `ci.yml` and its steps passed on this PC; it is off (`UI_CHECK_CI`) because the runner `mirbadllm-win` has no Docker engine its account can reach. Owner decision | `demo.md` 1, 3 |
| 12 | `GO-LIVE.md` for the owner | met | written by golive (89c46cf): moved addresses from `demo.md`, data records checked by writing them with this branch's stores and reading them with main's (temporary worktree of `origin/main`), rollback read from `ci.yml` and `deploy/`; the lead filled the final checks line | `GO-LIVE.md` |
| 13 | Every old address of main still works (a redirect test per moved route) | met | main's 34 page routes answer, five old query addresses redirect, a test each (`OldAddressTests`) | `demo.md` 3 |

## Item 10 in numbers

Rows found `partly` (or `not met`) in each phase coverage file when phase 8 began, closed, and still `partly`:

| File | Found | Closed | Still partly | Who |
|---|---|---|---|---|
| `phase1/coverage.md` | 12 | 8 | 4 | cov-a |
| `phase2/coverage.md` | 22 | 11 | 11 | cov-a |
| `phase3/coverage.md` | 21 | 14 | 8 (7, plus XC-02, which moved from "not this phase" to partly) | cov-a |
| `phase4/coverage.md` | 10 (7 XC; cov 10, 13, 76) | 9 | 1 | cov-a (XC), cov-b |
| `phase5/coverage.md` | 7 (4 XC; B 22, missed 3 not met, missed 4) | 5 | 2 | cov-a (XC), cov-b |
| `phase6/coverage.md` | 9 (XC) | 6 | 3 | cov-a |
| `phase7/coverage.md` | 7 (XC) | 7 | 0 | cov-a |
| All | 88 | 60 | 29 | |

The tidy package closed the Nodes list's part of XC-10 (it counts through `FleetStatus` now); XC-10 stays partly for Node
detail's Models card (below). Every tally of the seven files was recounted from its rows (`tidy.md` section 3).

## The rows still partly

| File | Row | Why it stays partly |
|---|---|---|
| phase 1, 2, 3, 5 | XC-02 | Tune names its candidates and plan with the planner's words ("Max num seqs 8"); they are stored in every tuning run and published, so renaming them is a planner change. Owner or lead. |
| phase 1, 3, 4, 6 | XC-07 | Tune's "Full output" stays folded, by decision 5 of phase 3. |
| phase 1, 2, 6 | XC-10 | Node detail's Models card counts and badges its models from the agent's own list; that page reads no model states (`tidy.md` section 5). |
| phase 1, 2, 3, 6 | XC-12 | No screen reader was run by a person; contrast is measured in each route's default state only. |
| phase 2 | 44 | "Start X anyway?": the Move row needs every other node's free memory (decision 15 of phase 2). |
| phase 2 | 66 | Install, no node qualifies: the "quickest way out" needs a comparison of draining and offline nodes the product does not make. |
| phase 2 | 73 | Overview, Failed: no source for the drawn figures. |
| phase 2 | 80 | Overview, Configuration: no source for "Used at start". |
| phase 2 | 85 | Overview, Placement: no source for "since when". |
| phase 2 | 92 | Model header on five pages: decision 1 of phase 3 (decision 3 of phase 2). |
| phase 2 | 95 | Model header chips: the definition has no runtime version. |
| phase 2 | MO-17 | Capabilities in seven lines: the product's result sentences make the card scroll inside at 1366. |
| phase 3 | 61 | Tune, the Results note line: decision 2 of phase 3. |
| phase 3 | 66 | Tune, Past tuning runs: decisions 2 and 3 of phase 3. |
| phase 3 | EB-01 | The runner's row and the Summary's line do not carry the board's sentence; the Summary would need every execution read. |
| phase 3 | EB-02 | Decision 4 of phase 3 (evidence). |
| phase 3 | JR-02 | No time left or tok/s for a scenario job (no estimate stored); no progress bar on the job bar. |
| phase 5 | changes B 22 | A new model starts from the defaults the parity fixtures pin until a checkpoint is read (phase 5 decision; owner's answer 3). For the owner. |
