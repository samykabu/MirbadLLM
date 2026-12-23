# Phase 8, package cov-a: the partly rows of phases 1 to 3 and the cross findings

Branch `redesign/c-phase8-cov-a` (from `redesign/c-phase8` at 396ea6e), worktree `work/c-p8-cov-a`, preview port 8092.
Item 10 of `build-phase8.md`, split by phase: this package takes every row still `partly` (or `not met`) in
`phase1/` to `phase3/coverage.md`, and the cross findings XC-01 to XC-13 in every phase's coverage file (`phase1/` to
`phase7/`). cov-b takes the other rows of phases 4 to 7.

## 1. State and totals

Done: rows checked, small fixes built with tests, coverage files updated, checks run in the browser (section 5).

Rows found `partly` (no row of these files was `not met`), closed, and still `partly`:

| File | Found partly | Closed (now met) | Still partly |
|---|---|---|---|
| `phase1/coverage.md` | 12 (cov row 134, 11 XC) | 8 (134; XC-03, 04, 06, 08, 09, 11, 13) | 4 (XC-02, 07, 10, 12) |
| `phase2/coverage.md` | 22 (cov 9, MO-17, 12 XC) | 11 (58, 90; XC-01, 03, 04, 05, 06, 08, 09, 11, 13) | 11 (44, 66, 73, 80, 85, 92, 95, MO-17; XC-02, 10, 12) |
| `phase3/coverage.md` | 21 (cov 5, findings 8, 8 XC) | 14 (95, 143, 144; MB-04, CC-01, NAV-01, 04, 05; XC-01, 03, 05, 06, 08, 11) | 7 (61, 66, EB-01, EB-02, JR-02; XC-07, 12), and XC-02 moved from "not this phase" to partly |
| `phase4/coverage.md` | 7 XC | 6 (XC-01, 03, 04, 05, 06, 09) | 1 (XC-07) |
| `phase5/coverage.md` | 4 XC | 3 (XC-04, 05, 08) | 1 (XC-02) |
| `phase6/coverage.md` | 9 XC | 6 (XC-01, 03, 05, 06, 09, 11) | 3 (XC-07, 10, 12) |
| `phase7/coverage.md` | 7 XC | 7 (XC-01, 03, 04, 05, 06, 08, 09) | 0 |
| All | 82 | 55 | 27, plus phase 3's XC-02 (28) |

The thirteen cross findings, checked on every screen: nine hold everywhere (XC-01, 03, 04, 05, 06, 08, 09, 11, 13).
Four stay partly:

- XC-02: Tune names its candidates and plan with the planner's words ("Max num seqs 8") where the editor says
  "Concurrent requests". The labels are stored in each run and published; renaming them is a planner change.
- XC-07: Tune's "Full output" stays folded, by decision 5 of phase 3.
- XC-10: the Nodes list counts a node's models from the agent's runtime list, not from `FleetStatus` (a phase 6
  screen; section 5).
- XC-12: no screen reader was run, and contrast is measured in each route's default state only (the design's own
  verdict).

The other rows that stay partly: the product has no source for what the design draws (phase 2 rows 66, 73, 80, 85, 95;
phase 3 EB-01 and JR-02 in part), an earlier phase's decision stands (phase 2 row 44 by its decision 15, row 92 by
phase 3 decision 1, phase 3 rows 61 and 66 by tune decisions 2 and 3, EB-02 by evidence decision 4, XC-07), or the
product's own sentences do not fit the design's seven lines (MO-17).

Commits: fa8f028 (the plain failure words, tests for rows 58 and 90), 7a84829 (the last-contact date), 2b45152 and
b848cb5 (notes, coverage rows, screenshots), and the commit of these notes' final state.

Test totals. Base (396ea6e, before any change): 7,189 tests, 7,174 passed, 15 skipped, 0 failed (13 min 48 s).
Last full run (b848cb5, the code of 7a84829): build 0 warnings, 0 errors; 7,194 tests, 7,179 passed, 15 skipped,
0 failed (12 min 59 s). The five new tests are those of section 3.

## 2. What another package may rely on

- `NodeStatusCache.LastContactText(contact, now)` (internal, Orchestration): "9 Dec 21:40 UTC", with the year when it is
  not this year. An offline node's reason now reads "No contact for more than 15 s (last contact 23 Dec 14:27 UTC)."
  The API and MCP read the same reason text.
- `ModelLifecycleWords.Refusal` names an `AgentUnreachableException` the way it names a timeout or a transport error:
  "Couldn't start X: its node did not answer. Check the node under Operate, then try again."
- `TakeoverBannerTests.Identity.CompleteFailure`: set it to make the takeover's write fail in a test.
- No new `data-testid`, no route, no demo state, no `c.css` rule.

## 3. Decisions and fixes

Fixes (each a small change on a screen of phases 1 to 3, with its test):

1. **The takeover banner's catch-alls** (`Layout/TakeoverBanner.razor:423`, `:477`) printed the exception's message
   ("The takeover failed: Access to the path … is denied."). They print `FailureText.Of(ex)` now; the service already
   logs the exception. Test `TakeoverBannerTests.ATakeoverThatFailsOnTheMasterSaysTheCauseInPlainWordsWithoutTheExceptionsText`.
   `Layout/*` is the lead's: two lines and a `@using`.
2. **The move dialog's Start** (`ModelEditor/MoveModelDialog.razor:846`, reached from the Overview's Move…) printed
   `Couldn't start X: {ex.Message}`; with the target node unreachable the user read "The agent of node pc-office is
   unreachable: The HTTP/2 server reset the stream. HTTP/2 error code 'INTERNAL_ERROR' (0x2). (HttpProtocolError)" (the
   test caught it before the fix). It uses `ModelLifecycleWords.Refusal`, as Start does everywhere else, and that
   function now counts `AgentUnreachableException` with the transport errors (`Ui/ModelControls.cs:212`). Tests
   `PlacementEditorTests.MoveDialog_StartWhenTheTargetNoLongerAnswers_SaysSoInPlainWords`, one line more in
   `ModelControlsTests.ARefusal_IsSaidInPlainWords_AndNeverCarriesATransportErrorsText`. Both files belong to earlier
   packages (runtime's editor parts, phase 2's controls): one line each.
3. **An offline node's last contact** was printed as "2026-12-23 14:27:35Z" in a reason that Overview's Needs you, the
   Nodes list and the node's page print as it is (XC-09). It is "23 Dec 14:27 UTC" now
   (`Orchestration/Nodes/NodeStatusCache.cs:1158`, `LastContactText`). UTC, because the master writes the reason
   once for every reader. Tests `NodeMonitorTests.FifteenSecondsOfSilenceMakeTheNodeOfflineAndContactRestoresIt`
   (the whole sentence) and `TheLastContactIsWrittenInTheConsolesDateFormWithTheYearOnlyWhenItIsNotThisYear`.

Rows closed by a test where they rested on reading the code (no product change):

4. Phase 2 row 58: `InstallModelTests.ChangingTheRecipe_ClearsTheTargetAndItsResult_AndAsksEveryNodeAgain`. The
   catalog holds one recipe, so the test picks it again; dgx goes offline in between, so only a new sweep can say that
   no node can take it.
5. Phase 2 row 90: `ModelWorkspaceTests.Overview_CapabilityCheck_WithAdminLoginOff_AndOneThatCannotBeSaved_SayWhyInPlainWords`.

How each cross finding was checked on every screen:

- **Browser sweeps** on my image of 396ea6e in the full demo state (`attention,jobs,library,runtimes,operate,backups,
  restoring,releases,access,updatefail,imagepin`): `check.py --no-others` 0 problems on 88 routes (every route at 400,
  1366 and 1920 in both themes, every tab and switch pressed, every dialog opened and closed with Esc: XC-03, 06, 11,
  heights for XC-08); `contrast.py --no-others` 28,520 text nodes, 0 under the floor (XC-12); `keys.py` 186 of 186;
  `shellwidth.py` the top bar fits at every width (XC-01). After the sweep the models and nodes were in the states the
  set starts with (4 Ready, fake-vision Failed, fake-reasoner and fake-ocr Starting, demo-new pending, no node draining
  or revoked).
- **On my image of 7a84829 (the fixes in)**, full state: `check.py --only` on the routes the fixes touch (`/`,
  `/monitoring`, `/models/install`, the Overview of fake-coder, fake-vision and fake-archive, `/nodes`,
  `/nodes/demo-old`, `/nodes/demo-dark`) 0 problems; `contrast.py` on the same 9 routes 4,826 text nodes, 0 under the
  floor; `keys.py` 186 of 186; `shellwidth.py --routes all --widths 400,1366,1920` fits on all 88 routes, as they are and
  stressed. Calm fleet, same image: `check.py` and `contrast.py --only /,models/install,models/fake-coder/overview,nodes,
  nodes/demo-dgx` 0 problems (1,546 text nodes), `keys.py` 186 of 186. Seen at 1366 dark: Overview's Needs you and
  `/nodes/demo-dark` say "last contact 23 Dec 15:09 UTC"; the move dialog opens and closes with Esc as before.
  Screenshots in this folder: `cov-a-overview-needs-you-1366.png`, `cov-a-node-offline-1366.png`,
  `cov-a-install-1366.png`, `cov-a-model-overview-1366.png`, `cov-a-move-dialog-1366.png` (no token or password on
  them; the node page shows its certificate key's short fingerprint, as before). Heights are unchanged by these fixes
  (Overview 1.16x calm, 3.81x in the full state with 25 models; `check.py` prints them).
- **A read-only text probe** of my own (outside the repository; it clicks nothing) over the same 88 routes at 1366
  dark: dates in another form (found the last-contact stamp, fix 3; log lines and node history are kept on purpose),
  exception words (none), runtime spellings (one form; the other hits were image names), folded `details` (Tune's
  Full output is folded behind a run; a node's "Update by hand"), long tables without a pager (the Overview's
  Leaderboard, which the design does not page either).
- **Code reading:** every `ex.Message` a component prints (`Components/**`): after fixes 1 and 2 each one is inside a
  catch of a product exception type whose message is the product's sentence (`NodeApiException`,
  `NodeUnavailableException`, `MoveRefusedException`, `ModelBusyException`, `ArgumentException` from the token store,
  `FormatException` of a node setting, `HuggingFaceApiException`, `InvalidOperationException` thrown by the product),
  or is passed through `FailureText.Show`. `ObjectLinksUsageTests` covers every component's links (XC-02). Counts:
  `FleetStatus` / `ModelCounts` on the top bar, Overview, Models and Evaluate; the Nodes list is the exception (XC-10).
- **What each phase checked on its own screens** stays in its cells; a cross row is met when every phase met it on its
  screens and the sweep found nothing.

Not done on purpose:

- XC-02's Tune names: the candidate labels ("Max num seqs 8") are written by `SearchPlanner` and stored in every saved
  tuning run, and the publication preview sends them; a rename would touch the planner, the stored runs and what
  is published. Owner or lead.
- XC-10's Nodes list (`Pages/Nodes.razor:829`, `:929`): a phase 6 screen, so left to cov-b or the lead (one call to
  `FleetStatus.CountModelsOn` per row, if the agent's list and the master's states should never differ there).

## 4. The rows, one line each

Phase 1 (`phase1/coverage.md`):

- 134 AgentUpdatePanel on a node: partly → met. Seen on `/nodes/demo-edge` (full state, 1366 dark): the reason
  "Agent from another build: update it" carries the versions, Update agent… and Update by hand; phase 6 row 65, NPF
  `Detail_WhyItIsDegraded_…`.
- XC-02 → partly (Tune names; above). XC-03 → met. XC-04 → met. XC-06 → met. XC-07 → partly (decision 5 of phase 3).
  XC-08 → met. XC-09 → met (fix 3). XC-10 → partly (Nodes). XC-11 → met. XC-12 → partly (no screen reader). XC-13 →
  met (read in the code). XC-05 stays "not this phase" in this file; it is met everywhere (phase 2's line says how).

Phase 2 (`phase2/coverage.md`):

- 44 "Start X anyway?": partly → partly, by decision 15 of phase 2 (header.md): the Move row needs every other node's
  free memory.
- 58 Install, a recipe change re-runs the preview: partly → met, test (fix 4).
- 66 Install, no node qualifies: partly → partly: the "quickest way out" needs a comparison the product does not make.
- 73 Overview, Failed: partly → partly: no source for the drawn figures.
- 80 Overview, Configuration: partly → partly: no source for "Used at start".
- 85 Overview, Placement: partly → partly: no source for "since when".
- 90 Overview, capability check refusals: partly → met, test (fix 5).
- 92 Model header on five pages: partly → partly, by decision 1 of phase 3 (decision 3 of phase 2).
- 95 Model header chips: partly → partly: the definition has no runtime version.
- MO-17 Capabilities in seven lines: partly → partly: the product's result sentences make the card scroll inside at
  1366 (500 px of rows in 277 px, fake-coder, full state); at 1920 every row is in view.
- XC-01, 03, 04, 05, 06, 08, 09, 11, 13 → met; XC-02, 10, 12 → partly (as in phase 1).

Phase 3 (`phase3/coverage.md`):

- 61 Tune, the Results note line: partly → partly, by decision 2 of phase 3 (tune.md).
- 66 Tune, Past tuning runs: partly → partly, by decisions 2 and 3 of phase 3 (tune.md).
- 95 Job runner, one panel per saved job: partly → met: Run a suite lists current jobs, All jobs every saved job
  (phase 3 decision 3); seen at `/jobs#all`, 7 jobs, "1–7 of 7 jobs" (full state, 1366 dark).
- 143 AlmanacSubmit, 144 AlmanacWithdrawal: partly → met: both packages' parts are merged, each with its tests.
- EB-01: partly → partly: the runner's row and the Summary's line do not carry the board's sentence; the Summary would
  need every execution read for the trial.
- EB-02: partly → partly, by decision 4 of phase 3 (evidence.md).
- JR-02: partly → partly: no time left or tok/s for a scenario job (no estimate stored); no progress bar on the job bar.
- MB-04, CC-01: partly → met: every package met it on its screen; only option C draws now.
- NAV-01, NAV-04, NAV-05: partly → met in phase 4 (filter by model on All jobs, the run id in the Saved runs address);
  tests named in the rows.
- XC-01, 03, 05, 06, 08, 11 → met; XC-07, 12 → partly; XC-02 not this phase → partly (Tune is this phase's screen).

Phases 4 to 7 (cross rows only; the state and the text are the same as above):

- Phase 4: XC-01, 03, 04, 05, 06, 09 → met; XC-07 → partly (decision 5 of phase 3).
- Phase 5: XC-04, 05, 08 → met; XC-02 → partly (Tune names).
- Phase 6: XC-01, 03, 05, 06, 09, 11 → met; XC-07, 10, 12 → partly.
- Phase 7: XC-01, 03, 04, 05, 06, 08, 09 → met.

## 5. For the lead

- **Files outside this package's row**, each small: `Layout/TakeoverBanner.razor` (fix 1), `ModelEditor/MoveModelDialog.razor`
  and `Ui/ModelControls.cs` (fix 2), `Orchestration/Nodes/NodeStatusCache.cs` (fix 3), and the tests beside them.
- **Coverage files of phases 4 to 7**: I changed only the XC rows and the `00-cross` line of each tally; the "All" line
  and the "how checked" table are not recounted, because cov-b changes rows of the same files. Recount after both merge.
- **For cov-b or the lead**: XC-10 on the Nodes list (section 3).
- **For the owner**: XC-02 on Tune (the planner's setting names in stored and published runs); XC-12 needs a screen
  reader run by a person.
- No `c.css` rule, no route to move in `routes.json`, no demo state wanted.
- **A nit seen, not changed**: Needs you joins a node's reasons with "; " after reasons that end with a full stop
  ("… 15:09 UTC).; Last error: …", `Ui/FleetStatus.cs:217`).
- **Not checked**: the takeover banner's new failure words and the move dialog's start failure in a browser (the demo
  cannot make either fail; both are held by their bUnit tests); a screen reader; other browsers than Chromium.
