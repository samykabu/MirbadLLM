# Phase 2, package "overview": notes

Branch `redesign/c-phase2-overview` (the phase branch is merged in at f040862). Preview port 8093.

## 1. What the package is and its state

A model's Overview (`Pages/ModelOverview.razor`, design screens `model` and `model-failed`) under the header
package's `<ModelHeader>`, the Capabilities panel, the live charts, and what the Overview needs of the Move and
Unplace dialogs.

State: in work. A second worker continues the first one's work (stopped by an account limit).

What was there when the second worker started, all unchecked:

- `Ui/ModelLiveChart.razor` (476518b): one chart of the Live card.
- `Ui/ModelCapabilityPanel.razor` (9dae870): the panel as a table with the four words and one Check… menu.
- `Pages/ModelOverview.razor`: not rebuilt.

Plan, in this order (tick when done):

- [ ] `ModelOverview.razor` in `CPage`: loading, not found, the usual form (Live, Configuration, Capabilities, Last
      benchmark, Tuning, Placement), the failed form (cause, ways to fix it, last log lines, four tabs).
- [ ] The Capabilities panel and the chart checked part by part, with tests.
- [ ] Move and Unplace dialogs in option C's look on the Overview, unchanged in Settings.
- [ ] Tests updated (`ModelWorkspaceTests`), new tests for each state.
- [ ] Browser: 400, 1366, 1920, dark and light, calm and attention; `check.py`, `contrast.py`, `keys.py`.
- [ ] Screenshots `overview-*-1366.png`, sections 2 to 5 of these notes.

## 2. What another package may call or rely on

To be written.

## 3. Decisions and differences from the design

To be written.

## 4. Coverage

To be written.

## 5. What the lead must do when integrating

To be written.
