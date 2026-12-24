# Phase 9, package fix: review items

Branch `redesign/c-phase9-fix`, cut from `redesign/c-phase9` at a6c4739. Preview port 8092, container
`mirbadllm-p9-fix` (stopped at the end). Each of the 14 review items was checked against the code first; all 14
claims held. 13 are fixed; item 12 is recorded as intended (shell.md, "The bar wraps below 1101 px").

## 1. State

Done. Build `MirbadLLM.slnx`: 0 warnings, 0 errors. Tests: 7,264 total, 7,249 passed, 0 failed, 15 skipped.

## 2. The items

| # | Claim held? | What changed | Test | Seen |
|---|---|---|---|---|
| 1 | yes: `PausedBy` used `MaintenanceScope.WindowFor`, so a global or node window made every stopped model "paused" | `VerdictWords.PausedBy` is now "a window lists the model in `PausedModelIds`". Ordinary stopped models stay in the closed section with Start; a model under test keeps a disabled Start with "A job is measuring it" (as on `origin/redesign/option-c`, only `JobFor`). | `ModelsThatAreNotRunning_AreListed_…` back on a global window: ordinary stopped stays closed with Start, counts "2 stopped", no "paused"; `OnePausedRule_…` (restoration window with a list; tuning window with none) | busy demo: fake-archive (listed) "paused, clients get 503", 10 ordinary stopped in the closed section |
| 2 | yes: the verdict rendered only when not loading | The verdict is drawn while loading when a window is open, from `IMaintenanceMode.Active` (notice only, no counts). | `WhileThePageLoads_AnOpenWindowIsStillTold_ByTheVerdict`; `UntilTheFirstReading_…` (no verdict with no window) | not in the demo (the first read is instant) |
| 3 | yes: `SubNav` drew `ShellStatus.At` of a failed reading | SubNav keeps the time of the last reading without `Error`. Unused `_loadedAt` deleted from `Dashboard.razor`. | `TheSecondBarsUpdated_KeepsTheLastWholeReading_WhileAReadingFails` | "Updated 3s ago" in both states |
| 4 | yes: under 1100 px CSS `order` differed from the markup | The cards are flat grid cells `c-ov-o1`…`o6` in reading order (Needs you first) in the page and the skeleton; from 1101 px explicit `grid-column`/`grid-row`; calm uses `grid-template-rows: auto 1fr`. | `TheCards_AreInReadingOrder_InTheMarkup_BusyAndCalm`, skeleton order in `UntilTheFirstReading_…` | 400/700/1000: one column, Needs you first; 1366/1920 busy and calm: same places as before (`fix-busy-1366.png`, `fix-calm-1366.png`) |
| 5 | yes: no test | Test only. | `AnOfflineNode_WithLastKnownFigures_KeepsItsRow_AndSaysWhenItWasLastSeen` (`node-group-seen-*`) | not in this run |
| 6 | yes: first run has no Needs you and NodeTable hid the reasons | `NodeTable.NeedsYouShown` (default true); the page passes `!FirstRun`, so the first run's rows keep their reasons. | `TheFirstRun_HasNoNeedsYou_SoTheNodeRowsTellWhyANodeCannotServe` | not in a browser (`empty` demo not run this time) |
| 7 | yes: `HasTraffic` read the windowed trends | The Now group's choice reads the latest reading only. | `TheNowGroup_ReadsTheLatestReading_SoNoWindowSwapsItsTiles` (5, 15, 60) | busy and calm: Generation and Requests shown |
| 8 | yes: a Discrete node with no GPU fell back to host RAM | `LargestForNewModel` skips host RAM for Discrete nodes. | `ForANewModel_LeavesOutADiscreteNodeWithNoGpuReported` | busy: "56 GiB on demo-mac" (unchanged, the demo has no such node) |
| 9 | yes: single box printed "Nodes: no node yet" | The amber and red verdict leave the node part out when there is no node and none pending, as green does. | `ASingleBoxInstall_TheVerdictNamesNoNode` | not in the demo |
| 10 | yes: a model with no status was drawn Stopped in the closed section | `Off.NotReported`: kept out of the ordinary group, drawn after the held rows with "no state reported" and Start; counts agree with the verdict's "not reported". | `AModelWithNoReportedState_IsShownWithItsWords_AndTheCountsAgree` | not in the demo |
| 11 | yes: GPU legend rows had a colour swatch | Swatch removed; name and figures kept. | `SignalChart_MarksWhereReadingsBegin_…` (no `.c-sw` in the GPU legend) | busy and calm 1366 |
| 12 | yes: 641 to 1100 px the bar is not sticky on the Overview | Not changed; recorded as intended in shell.md with why (height there depends on content: 102 px at 700, 36 px at 1000 in the busy demo; `--c-bars` places the fixed connection banner and would need a script; pinned it would cover 146 px at 700). | `shellwidth.py` (known "102px tall" at 700, recorded in shell.md section 5) | 700 and 1000 busy |
| 13 | yes: focus fell to body after a confirmed Start | `ConfirmDialog.Closed` (new callback, raised after `closeDialog`); the page then calls `ModelTable.FocusStartedAsync(id)`, which focuses the row's action cell `model-off-act-{id}` (`tabindex=-1`) or the Ready row's button. | `AfterAConfirmedStart_TheFocusGoesToTheRowWhereItIsNow` (the focused reference is the table's own reference for that cell) | own demo on 8092: Start of fake-llamacpp confirmed; after the dialog closed the focus was on `model-off-act-fake-llamacpp`, Tab went to its Cancel |
| 14 | yes: `ActivityFeed.ReadAsync` took no token | The overload takes `CancellationToken ct`; the page passes `_cts.Token`; the shared read is awaited with `WaitAsync(ct)` (the token stops the page's wait, not the shared read). | none: plumbing only, no branch | — |

## 3. Files outside this package

- `Ui/ConfirmDialog.razor` (lead's shared part): `[Parameter] EventCallback Closed`, raised after the dialog has
  closed. Nothing else uses it yet; existing dialogs are unchanged.
- `Layout/ActivityFeed.cs`, `Layout/SubNav.razor` (shell's), `Widgets/ModelTable.razor`, `Widgets/NodeTable.razor`
  (lists'), `Widgets/SignalChart.razor`, `Ui/VerdictWords.cs`, `Ui/OverviewVerdict.razor`.

**Deleted, and how it was proved unused:** `Dashboard._loadedAt` (field and its one assignment); in
`Dashboard.razor.css` `.c-ov-stack`, `.c-ov-r`, `.c-ov-full`, the layout rule `.c-ov ::deep .c-ov-l` and the
1100 px `order` block. Proof: grep over `src` and `tests` (`.razor`, `.cs`, `.js`, `.css`) finds none of these outside the
removed lines; `c-ov-l` remains only as Service level's label (`ServiceLevelPanel`, its own rule kept); the rules are
scoped to `Dashboard`; a browser pass on `/`, `/monitoring` and `/?node=demo-dgx` found 0 elements with these classes and
no `.c-ov-l` outside `.c-ov-slo`.

**Keyboard order changed** with item 4: on desktop Tab now reaches Needs you before the Load card (page.md updated).

## 4. Checks

| Check | State | Result |
|---|---|---|
| `check.py --only /` | busy (`attention,runtimes,imagepin`) | 0 problems |
| `check.py --only /` | calm | 0 problems |
| `contrast.py --only /`, two themes | busy | 752 text nodes, 0 under the floor |
| `contrast.py --only /`, two themes | calm | 534 text nodes, 0 under the floor |
| `keys.py` | busy | 184 of 184 |
| `shellwidth.py --routes / --widths 400,700,1000,1366,1920` | busy | 1 known: the bar is 102 px at 700 (item 12) |
| Browser | busy 400, 700, 1000, 1366, 1920; calm 400, 1366 | as in section 2 |
| `dotnet build MirbadLLM.slnx` | | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` | whole suite | 7,264 total, 7,249 passed, 0 failed, 15 skipped (base 7,254; 10 new) |

Screenshots: `fix-busy-1366.png`, `fix-calm-1366.png` (dark, full page).
