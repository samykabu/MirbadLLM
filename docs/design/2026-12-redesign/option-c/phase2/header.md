# Phase 2, package "header": notes

Branch `redesign/c-phase2-header`. Preview port 8092.

## 1. What the package is and its state

The model's header (option C's object bar) on the five pages of one model, the lifecycle dialogs the header and the
Models list share, the Apply dialog, and one helper that says why a model's control is off.

State: in progress. This section is rewritten at the end.

Files:

- `src/MirbadLLM.Web/Components/Ui/ModelHeader.razor`, `ModelHeader.razor.css`: rewritten.
- `src/MirbadLLM.Web/Components/Ui/ModelLifecycle.razor`: the Ask calls and their dialog added; the old calls kept.
- `src/MirbadLLM.Web/Components/Ui/ApplyChangesDialog.razor`: option C, one dialog with states, the plain restart.
- `src/MirbadLLM.Web/Components/Ui/ModelControls.cs`: new. `ModelControls` (why a control is off) and
  `ModelLifecycleWords` (fit preview, refusal in plain words, start time).

## 2. What another package may call or rely on

(Written when the code is final.)

## 3. Decisions and differences from the design

(Written as they are made; see the end state.)

## 4. Coverage

(One line per row at the end.)

## 5. What the lead must do when integrating

(At the end.)
