# Phase 8, package cov-b: the rows still partly in phases 4 to 7

Branch `redesign/c-phase8-cov-b`, worktree `work/c-p8-cov-b`, preview port 8093. Item 10 of `build-phase8.md` for the
screens of phases 4 to 7; the cross findings XC-* belong to cov-a.

## 1. State and totals

Done. No product code changed: every row that could close is closed by a check of the whole row, or was already closed
by a later phase and only its coverage file was stale.

| File | Rows partly or not met (XC-* left out) | Closed | Still partly |
|---|---|---|---|
| `phase4/coverage.md` | 3 (cov 10, 13, 76) | 3 | 0 |
| `phase5/coverage.md` | 3 (B 22, missed 3 not met, missed 4) | 2 | 1 (B 22, by decision) |
| `phase6/coverage.md` | 0 | 0 | 0 |
| `phase7/coverage.md` | 0 (AC-04 and 7.37 already met in the phase 7 fix round; seen again) | 0 | 0 |
| All | 6 | 5 | 1 |

The XC rows of these four files (phase 4: XC-01, 03 to 07, 09; phase 5: XC-02, 04, 05, 08; phase 6: XC-01, 03, 05 to 07,
09 to 12; phase 7: XC-01, 03 to 06, 08, 09) are cov-a's and are not touched here.

Tests: base (396ea6e) 7,189 tests, 7,174 passed, 15 skipped, 0 failed (13 min 17 s). This package adds no test and changes
no code, so the base run is also the last run; the build has 0 warnings, 0 errors.

## 2. What another package may rely on

Nothing new: no parameter, `data-testid`, hook or demo address was added or changed.

## 3. Decisions and fixes

1. **No product fix was needed.** Rows 10, 13 and 76 of phase 4 were `partly` only because two packages each rated
   their own half; the halves meet through the same address (`ObjectLinks.Run(model, run)`, `ObjectLinks.cs:94`) and
   the same parts (`Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, used by `Pages/SavedRuns.razor:719, 734` and
   `Ui/ScenarioShare.razor:60`). Each row was checked whole in the browser (section 4).
2. **missed 3 and missed 4 of phase 5** were closed in phase 6 (owner's answers 1 and 3: `ModelEditor.RecipeImage`,
   `ModelEditorRecipeImageTests`; each default in its hint, `ModelFieldDefaultsTests`), but `phase5/coverage.md` still
   said `not met` and `partly`. Its rows, tally and "For the lead" items 1, 5 and 6 are brought up to date.
3. **B 22 stays partly, by phase 5's decision** (`phase5/new.md`, "Differences, each on purpose"; BUILD-PHASE5
   sections 7 and 8): a new model starts from the defaults the save-parity fixtures pin until a checkpoint is read.
   Emptying the budget and the context would change what Add model saves for the same input (the parity rule) and
   would contradict the owner's answer 3 on phase 5, which wrote those defaults into the hints. For the owner.
4. **Row 10's winner sentence** cannot be seen: no demo tuning run has a measured winner ("No tuning run of these
   families has a measured winner yet." is what the full state shows). The link rests on the two tests named in
   section 4.

## 4. The rows

Demo state for every "seen": `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin`
on port 8093, 1366 dark, Playwright (`work/briefs/p8-checks/cov-b-look*.py`, outside the repository).

| File | Row | Old → new | How checked |
|---|---|---|---|
| phase4 | cov 10, winner sentence and its link | partly → met | L `BenchmarkLibraryPageTests.TheNewestTuningWinner_IsShownWithoutAChoice_AndTheSelectPicksAnother` (the link is `ObjectLinks.Run(model, tuned)`) and S `SavedRunsPageTests.TheRunAddress_SelectsThatRun_BenchmarkOrTuning_AndARowLinkCarriesItsId` (that address selects the tuning run); the empty line seen. Test only for the sentence. |
| phase4 | cov 13, row link Run | partly → met | Seen: on Results library a "Tuning · Balanced" row and a "Benchmark · Classic suite" row clicked; each opened `benchmark-history/<model>?run=<id>` with that row selected and its result open (`cov-b-saved-runs-tuning-1366.png`); scenario rows link to `jobs?job=…&scenario=…#trials`. |
| phase4 | cov 76, shared publish and withdraw parts | partly → met | Seen: Saved runs' Publish tab (public snapshot, "Publish to Model Almanac…" and its dialog, Open publication, "Check publication status", "Withdraw…" and its dialog, each closed with Esc; `cov-b-saved-runs-publish-1366.png`), the trial's "Share this trial…" dialog on `jobs?job=…d4b001` (Publish to Model Almanac, Check publication status, Withdraw publication; `cov-b-share-dialog-1366.png`), Publishing's list (Open publication, Check status, Withdraw…). |
| phase5 | changes B 22, a new model starts from its checkpoint | partly → partly | By phase 5's decision (section 3.3); for the owner. |
| phase5 | missed 3, recipe image check | not met → met | Fixed in phase 6 (owner's answer 1); `ModelEditorRecipeImageTests` (6 tests, 8 cases) pass in the base run. Test only: a real recipe of another runtime cannot be read (`DeploymentRecipe.Parse` takes vLLM and llama.cpp only). |
| phase5 | missed 4, defaults and limits in the hints | partly → met | Done in phase 6 (owner's answer 3); `ModelFieldDefaultsTests` (one test per runtime) pass in the base run; the limits as phase 5 tested them. Test only here (phase 6 saw vLLM, llama.cpp and MLX). |
| phase7 | AC-04, changes 7.37, running uses of a token | met (unchanged) | Seen again: Access › Tokens lists `huggingface` used by "Restore job, running"; `TokensPageTests` lists Download of, Move of and Restore job. |

UI checks on the routes looked at (no screen changed): `check.py --only benchmarks, benchmark-history/fake-coder?run=20261223T144021Z,
benchmark-history/fake-coder?run=20261212T091500Z, jobs?job=00000000000000000000000000d4b001, almanac-publisher,
access/tokens --no-others`: 0 problems (heights at 1366: 1.18x, 1.05x, 1.21x, 1.00x, 1.00x, 1.00x); `contrast.py` on
the same routes: 0 under the floor; `keys.py`: 186 of 186 passed. The calm fleet was not run: no screen changed.

## 5. For the lead

- Nothing to integrate in code. The two coverage files change only in the rows above and their tallies.
- For the owner: B 22 (a new model's budget and context empty until a checkpoint is read) against the parity rule and
  answer 3.
- `phase5/coverage.md` "For the lead" item 7 said the Download source's `TokenPicker` had no option C style; it is a
  `c-input` select now (`Ui/TokenPicker.razor:6`, read in the code, not looked at in Add model), and the item says so.
