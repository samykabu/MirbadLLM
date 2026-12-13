# Phase 3, package tune: a model's Tune page

Branch `redesign/c-phase3-tune`, worktree `work/c-p3-tune`, preview port 8093. Wave 2.

## 1. What it is and where it stands

The Tune page of a model (`/models/{id}/tune`) in option C, design screen `model-tune`, the twin of the Benchmark page,
and the "ask once before saving" form of the Apply dialog (changes.md 4.8, missed.md 4.11).

State: in progress. Built and tested; browser checks running (section 6 is filled in as they finish).

Files:

| File | Change |
|---|---|
| `Pages/ModelTune.razor` | rebuilt: `<CPage>`, `[RebuiltPage]` |
| `Pages/ModelTune.razor.css` | replaced: layout of the Plan part only (`c-tu-*`) |
| `Ui/ApplyChangesDialog.razor` (shared) | new `OpenBeforeSaveAsync`; `OpenAsync`, `OpenForPendingAsync`, `OpenRestartAsync`, `OnFinished` unchanged |
| `Ui/ObjectLinks.cs` (shared) | new `TuningRun(modelId, runId)` = `models/<id>/tune?run=<runId>`, with a test |
| `Ui/StartJobDialog.razor`, `Ui/JobProgressPanel.razor` | not changed: Tune passes what bench's notes section 2 says |
| `Ui/ModelHeader.razor` | not changed (no tab count, no tuning word: see decision 9) |

Tests: `Web/ModelTunePageTests.cs` (new, 15), `Web/ModelTuneApplyTests.cs` (moved to the new markup; the apply test now
checks the question comes first; three new apply tests), `Web/ModelTuneLegacyApplyTests.cs` (nothing saved while the
dialog asks; a refused save stays in the dialog in plain words), `Web/ApplyChangesDialogTests.cs` (four new tests of the
before-save form), `Web/ObjectLinksTests.cs`.
