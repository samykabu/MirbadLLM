# Phase 7, package update (wave 3): owner's answers 1 and 3 on phase 6, and Releases

Branch `redesign/c-phase7-update`, cut from `redesign/c-phase7` at 220c663. Worktree `work/c-p7-update`, preview port 8093.

Files:

- Answer 1: `src/MirbadLLM.Orchestration/Agents/AgentOperationRunner.cs` (`SettleAgentUpdatesAsync`,
  `AgentUpdateQuietDeadline`, an agent update keeps the agent's sentence when it closes), `src/MirbadLLM.Orchestration/Nodes/NodeMonitor.cs`
  (calls the settle every 30 s, off the liveness loop; outside my named files, section 5 says why), `Ui/AgentUpdatePanel.razor`
  (the end state's words, `Latest`, `Cause`), `Ui/AgentUpdatesCallout.razor` (Nodes' line of an outdated agent says how its last
  update ended; outside my named files, section 5).
- Answer 3: `Pages/ModelEditor.razor` (`RecipeDelivery`, `RecipeImage`'s met line, `RecipeNeed.Key`, `RecipeRefusal`).
- Releases: `Pages/Releases.razor` and `.css` (rebuilt), `Ui/ReleaseSummary.razor` (an option C branch) and a new
  `Ui/ReleaseSummary.razor.css`, `src/MirbadLLM.Web/ReleaseNotes.cs` (`Load` keeps a release with a short or missing commit id).
- Tests: `Multinode/AgentUpdateSettleTests.cs` (new, 4), `Web/NodesPageFullTests.UpdateEnded.cs` (new, 2),
  `Web/ReleasesPageTests.cs` (new, 7), `Web/AgentUpdatePanelTests.cs` (one failure-path test to the new words),
  `Web/ModelEditorNewCTests.cs` (the native-node test to the new refusal, one new test), `Web/ModelEditorRecipeImageTests.cs`
  (the met line's words), `Web/ReleaseNotesUiTests.cs` (three tests to the new markup), `Web/ShellMarkupTests.cs` (`/releases`
  moved from the old-frame theory to the rebuilt-page theory).
- Screenshots: `phase7/update-node-failed-1366.png`, `phase7/update-releases-1366.png`, `phase7/update-releases-unlisted-1366.png`.

## 1. State

Done: answers 1 and 3 built and tested, Releases rebuilt, seen in the browser. Checks and heights in section 4.

Last full run on 30e7d52 (the tree as pushed, plus these notes): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors;
`dotnet test tests/MirbadLLM.UnitTests` **7,017 tests, 7,003 passed, 14 skipped, 0 failed**. Container `mirbadllm-p7-update`
stopped; port 8090 not touched.

## 2. What another package may call or rely on

- `AgentOperationRunner.SettleAgentUpdatesAsync(Func<string, DateTimeOffset?> lastContact, CancellationToken)`: asks the
  agent for every open `agentUpdate` reference and closes it when the agent says how it ended; ends one as Failed when its node
  has not answered for `AgentOperationRunner.AgentUpdateQuietDeadline` (10 min) since the update was sent or since its last
  contact, whichever is later. `NodeMonitor.AgentUpdateSettleInterval` (30 s) is how often the monitor calls it.
- An agent update's reference keeps the agent's own sentence in `AgentOperationReference.Error` when it closes Failed
  (`"The update helper reported exit code 1: …"`), or the master's when the agent went quiet:
  `"The agent of {node} has not answered for more than 10 minutes since the update was sent, so the master ended it. {FailureText.Of(ex)}"`.
  Other kinds of operation keep the error code as before.
- `AgentUpdatePanel.EndedTitle(reference)`: `"Update ended: Failed"` for Failed (cancelled and other ends unchanged);
  `AgentUpdatePanel.Cause(reference)`: the cause as one sentence through `FailureText.Show(cause, "The agent update failed")`, null for
  a record that holds only an error code; `AgentUpdatePanel.Latest(references, nodeId, uid)`.
- Test ids: `agent-update-result` (its `.c-ct` is the end state), `agent-updates-ended-{nodeId}` (Nodes, new), `recipe-need-image`
  (kept: the row is now named "Digest matches"), `recipe-need-runtime`, `recipe-need-checkpoint` (from a key, no longer from the
  row's words). Releases: `releases-page`, `releases-stamp`, `releases-facts`, `releases-running(-value|-detail)`,
  `releases-newer(-value|-detail)`, `releases-count`, `releases-agents-figure(-value|-unit|-detail)`, `releases-list-card`,
  `releases-kind`, `releases-kind-{all|added|fixed|changed}`, `releases-find`, `releases-list`, `release-{number}` (a row),
  `releases-current` (the Running mark of a row), `releases-pager(-range|-size|-prev|-next)`, `releases-no-match`,
  `releases-clear-search`, `releases-filter-empty`, `releases-show-all`, `releases-notes`, `releases-notes-title`,
  `releases-notes-current`, `releases-notes-future`, `releases-pr` (`-why` when off), `release-{number}-notes(-added|-fixed|-changed|-empty)`,
  `releases-agents`, `releases-agents-state`, `releases-agents-nodes`, `releases-agents-none`, `releases-agents-current`,
  `releases-agents-behind`, `releases-agent-{nodeId}`, `releases-agent-{nodeId}-update`, `releases-unavailable-card`,
  `releases-unavailable`, `releases-version`, `releases-agents-on-nodes`.
- Releases' addresses: `/releases?kind=added|fixed|changed`, `?q=<search>`, `?release=<number>`, and the pager's `?page=`,
  `?size=`; any mix.
- `Releases.Commit(string?)` (static): the short commit as the page prints it; `Releases.Matches(entry, search)`.

## 3. Decisions, and where the build differs from the design

Answer 1:

1. **Why the record stayed open.** The agent ends a failed update in its own operation log (`AgentUpdateWatcher`) but publishes
   no operation event for it, and without a restart nothing re-reads the node, so the master's reference (the record the node page
   reads) never closed. A fix on the agent would not reach the agents that are being updated (they run the old build), so the
   master asks: every 30 s, for each open agent update only, `GET /operations/{id}` through the existing `ObserveAsync`. Nothing
   else changes in how operations close.
2. **The deadline is the silence, not the update's age.** 10 minutes without contact from the node, counted from the update or from
   the node's last contact if later: the installer's two health waits (180 s each, the new agent and the rolled-back one) fit inside,
   and a slow bundle download keeps the node in contact, so it is never cut. An agent that answers that the update still runs is
   left to the agent (it fails the update itself after 20 minutes without a helper report). A quiet agent that comes back on the
   new build shows "Agent build verified" (the panel checks the running build first), so an early end does no harm.
3. **The controller restart** is covered by the same path: the reference is on disk (`operations.json`), the monitor's settle runs
   after the restart. Fix round: the silence counts from no earlier than this controller's start, because a last contact read
   back from `nodes.json` is stale; and a terminal status the agent reports later replaces a Failed the master set on its own
   timeout (`ErrorCode` `node_unreachable`), never a Failed the agent reported.
4. **The cause on the node page** is the agent's sentence (or the master's), then "Check the node's operations before retrying.";
   the prefix "The agent reported:" of phase 6 is gone, because the master's own cause would read wrong after it. A record stored
   before this phase holds only the code (`internal_error`): it reads "The agent has not reported the target build." The next
   step is the panel's own: "Retry update…" when the node can be updated, else the reason and the lines to run by hand.
5. **Nodes** says it in the outdated agents' line: "demo-bad runs 1.0.0 · 3c9d1e0. **Update ended: Failed.** {cause} It can be
   updated from here." with "Update N nodes…" beside it. The row's own alert ("Agent from another build: update it") is unchanged.
6. The success path is unchanged: the tests that pin it were not edited (`git diff 220c663 -- tests` touches only
   `C_AFailedUpdate_…` in `AgentUpdatePanelTests.cs`, a failure-path test).

Answer 3:

7. Still refused; only the words. The refusal of a llama.cpp recipe on a node that runs llama.cpp as a native process is
   "This recipe needs llama.cpp in a container; {node} runs llama.cpp as a native process." The row "Image" (state Met / Not met)
   is now "Digest matches"; its met line adds "The node checks that the image is approved when the model starts." No
   container-on-native path. "Image met" was never a literal in `src/` or `tests/`; it was the row's name plus its state. Install
   from recipe does not print the line (it asks each node through `MoveService.PreviewRecipeAsync`), so nothing changed there.

Releases:

8. **Rows per page.** The design's "Fit the window" (7 rows at 768 px, 12 from 1,700 px) needs the window's height on the server;
   the pager offers 7, 10, 25 or 50, 7 by default, kept in the address like every pager. At 1920 the list is shorter than its card.
9. **The list is a section index** (`c-secnav`) of buttons with `aria-current`, as Scenarios, not the design's tabs, so the
   keyboard reaches each row with Tab and Enter opens it; the chosen release is in the address (`?release=`).
10. **Agents card** lists only the nodes that are behind (the brief: "one line per node that is behind"), each with the release its
    build is (or "a build not in these notes"), its node link and "Update on Nodes". The design's figure per node (also the current
    ones) is the figure "Agents on this version" (current of compared). Pending nodes and agents without a commit are not compared,
    as on Nodes. The blocker's own words point at the node page's steps ("below"), so here they are summed up as "It cannot be updated
    from here now; its page says why and has the steps by hand."
11. **No notes.** The design's "Merged pull requests on GitHub" button is left out: the product does not know the repository's
    address (a release's link comes from its notes, and there are none). "Agent versions on Nodes" is there.
12. **A build not in the notes** is told by the figures: Running build with "commit {short} is not in these notes" (or "this build
    does not know its commit"), Not deployed yet "—" with "unknown: the build is not in the notes"; no row is Running or Not
    deployed yet. It sits next to "No release notes in this build", which keeps its words and adds the version.
13. **The kind filter keeps today's rule**: it chooses the releases with a line of that kind and the notes card shows only that
    kind's lines (today's page did the same). Search reads the title and every note line, case-insensitive.
14. **A short or missing commit id is loaded now** (`ReleaseNotes.Load` dropped every entry with fewer than 7 characters, so OP-09
    could not happen through the file, but neither could such a release be listed). It never matches a build (the match needs 7
    characters). The demo's notes have none (the demo package's file); the page's handling is in bUnit tests.
15. **The notes card in option C** draws `ReleaseSummary` as tags with counts and lines with their pull request. The classic branch
    (the node page's agent panel outside option C) is unchanged; What's new does not use `ReleaseSummary`.

## 4. Coverage

`_src/cov/60-ops-access.tsv` (row = line in the file):

| Row | What | Met | How checked |
|---|---|---|---|
| 57 | Title and subtitle; the version | met: title, stamp "from the merged pull requests · times in UTC", the version in the figure Running build (or the empty state) | `ReleasesPageTests.TheRunningBuild_IsTheFirstFigure_…`; seen at 1366 dark (`releases`, `unlisted`) |
| 58 | "No release notes in this build" with the reason | met (version and Nodes link added) | `ReleaseNotesUiTests.TheReleasesPageSaysWhenTheBuildHasNoNotes`; seen in the calm fleet at 1366 dark |
| 59 | Kind filter with counts, kept in the address; search | met | `ReleasesPageTests.TheKindAndTheSearch_AreReadFromTheAddress_AndWrittenBackToIt`, `ReleaseNotesUiTests.KindFilterCounts…`; seen (keyboard: kind, search, reload keeps both) |
| 60 | "No changes in this category"; no match | met: two states, each with its next step | `ReleaseNotesUiTests.AnEmptyKindExplainsWhyNoCardsAreShown`, `ReleasesPageTests.TheKindAndTheSearch_…` (Clear the search); check.py on `releases?q=zzz` |
| 61 | Paged list, the notes beside it, the day in each row | met (rows per page: decision 8) | `ReleasesPageTests.TheListIsPaged_…`, `ReleaseNotesUiTests.TheReleasesPageListsEveryPr…`; seen |
| 62 | Row: title, number, commit, time; notes header with Pull request; no link says so | met | `ReleasesPageTests.ACommitIdOfAnyLength_…` (off with "the notes carry no link for it", a link opens a new tab); seen (demo notes have no links) |
| 63 | Short commit; missing commit | met | `ReleasesPageTests.ACommitIdOfAnyLength_…`, `NotesWithAShortOrMissingCommit_AreLoaded_…` (bUnit and unit only: the demo has none) |
| 64 | Running / Not deployed yet; figure; build not in notes | met | `ReleasesPageTests.TheRunningBuild_…`, `ABuildNotInTheNotes_IsAStateOfItsOwn_…`; seen in `releases` and `unlisted` |
| 65 | ReleaseSummary groups with counts, PR links, "No changes recorded." | met | `ReleasesPageTests.ACommitIdOfAnyLength_…` (tag "Added 1", line "Typed. #74"), `ReleaseNotesUiTests` (groups); seen |
| 66 | Agent versions per node (`AgentUpdatesCallout.razor:17-22`) | met: figure and the Agents card from `OutdatedAgents` and the status cache | `ReleasesPageTests.TheAgentsBehind_…`; seen with `operate,updatefail,releases` (4 behind of 6) |
| 120 | Pager (range, rows, next, in the address) | met for Releases (the row is shared; the other pages are other packages') | `ReleasesPageTests.TheListIsPaged_…` (`page=2` in the address) |

`changes.md` section 7: 20 met (row 61); 21 met (row 59); 22 met (rows 62, 63); 23 met (row 66); 24 met (row 64). `missed.md` section 7
item 24: met (rows 63, 65; a release with no recorded change shows "No changes recorded.", the existing `EmptyText`).

Findings: OP-08 met (the running build is the first figure; a paged list with the notes beside it at full width; rows per page:
decision 8) — seen, `TheListIsPaged_…`. OP-09 and D-21 met — `ACommitIdOfAnyLength_…`. XC-08 for releases.html met: every figure
once, the list paged with a stated page size, height measured (below).

Owner's answer 1 (contract 6), the update states:

| State | Covered by | Seen in the browser |
|---|---|---|
| The agent reports failure without restarting | `AgentUpdateSettleTests.TheAgentReportsFailure_WithoutRestarting_…`; `NodesPageFullTests.UpdateEndedFailed_TheNodePageAndNodes_…` (node page and Nodes: "Update ended: Failed", cause, Retry update / Update 1 node) | yes: `/nodes/demo-bad` and `/nodes` with `operate,updatefail,releases` (`update-node-failed-1366.png`) |
| The agent goes quiet past the deadline | `AgentUpdateSettleTests.TheAgentGoesQuiet_…` (not before 10 min of silence; a later contact counts from then); `NodesPageFullTests.UpdateEndedFailed_AfterTheAgentWentQuiet_…` | yes: `/nodes/demo-dark` showed "Waiting for the agent to reconnect" until 10 min after its last contact, then "Update ended: Failed" with the master's cause and the lines by hand |
| The controller restarts mid-update | `AgentUpdateSettleTests.TheControllerRestartsMidUpdate_…` (a new store over the same `operations.json`: the reported failure and a quiet node both end) | no (the demo cannot restart its master without a state of its own; demo.md says so) |
| Success unchanged | `AgentUpdateSettleTests.ASuccess_AndAnUpdateTheAgentStillRuns_BehaveAsBefore`; the success tests unedited (`DegradedNodeCanSubmit…`, `ProgressSurvivesPageReload…`, `PreviousBuildsSuccessfulUpdate…`, `C_UpdateNow…`, `AutomaticUpdates…`, `Agent/AgentUpdateTests`, `NodeMonitorTests`, `AgentClientTests`) | no (the demo installs nothing) |
| A record from before this phase (code only) | `NodesPageFullTests.UpdateEndedFailed_AfterTheAgentWentQuiet_…` (demo-old) | no |

Owner's answer 3, the wordings:

| Wording | Test |
|---|---|
| Refusal: "This recipe needs llama.cpp in a container; pc runs llama.cpp as a native process." | `ModelEditorNewCTests.ALlamaCppRecipe_OnANativeLlamaCppNode_ListsTheDigestLine_AndRefusesItNeedsAContainer` |
| Row name "Digest matches" (not "Image met") | the same test and `ALlamaCppRecipe_OnAContainerNodeWithTheDigest_SaysDigestMatches_AndThatTheNodeChecksApproval` |
| "The node checks that the image is approved when the model starts." on the met line | `ALlamaCppRecipe_OnAContainerNodeWithTheDigest_…`, `ModelEditorRecipeImageTests.Vllm_IsCheckedAgainstTheNodesVllmImage_…` |

`models/new` and `models/install` pass check.py and contrast.py (below); the recipe lines were not opened in the browser (a
recipe file upload; bUnit only).

Checks (container `mirbadllm-p7-update` on 8093, images of this branch):

- `DEMO_STATES=operate,updatefail,releases` (image of b9dc3e5): `check.py --no-others` on `releases`, `releases?kind=fixed`,
  `releases?q=agent`, `releases?q=zzz`, `nodes`, `nodes/demo-bad`, `models/new`, `models/install` **0 problems** (400, 1366, 1920,
  dark and light); after demo-dark's update ended, `nodes/demo-dark` and `nodes` again **0 problems**. `contrast.py` on the same
  routes: **2,058 text nodes, 0 under the floor**; `nodes/demo-dark`: 224, 0 under. `keys.py`: **186 of 186**. Keyboard on
  `/releases` (Playwright): Tab reaches the kind buttons, the search and each row; Enter on a row opens its notes and writes
  `?release=`; the kind and the search write `?kind=` and `?q=`; a reload keeps all three.
- `DEMO_STATES=attention,operate,unlisted` (image of 7843b1e): `check.py --no-others` on `releases`, `releases?kind=fixed`,
  `releases?q=agent`, `releases?q=zzz`, `nodes`, `models/new`, `models/install` **0 problems**; `contrast.py` same routes **1,820
  text nodes, 0 under**. With the maintenance banner Releases stays 768 px (the fill row gives up the height).
- `DEMO_STATES=operate,releases` (image of 66179f4): `check.py` on `releases`, `releases?release=1193`,
  `releases?kind=changed&q=backups` **0 problems**; `contrast.py` on `releases`, `releases?release=1193` **482, 0 under**.
  Screenshot `update-releases-1366.png`; also looked at 400 dark (one column, 1,410 px) and 1920 light.
- `DEMO_STATES=operate,unlisted` (image of 30e7d52): `check.py` on `releases`, `releases?q=zzz` **0 problems**. Screenshot
  `update-releases-unlisted-1366.png`. (`unlisted` alone builds the image without its commit: the figure then read "this build
  does not know its commit, so it is in no release", cut with an ellipsis at 1366; the words are now "this build names no
  commit", checked by `ABuildNotInTheNotes_…` only.)
- Calm fleet (image of 30e7d52, no notes): `check.py` on `releases`, `releases?kind=fixed`, `nodes`, `models/new`,
  `models/install` **0 problems**; `contrast.py` on `releases`, `nodes`, `models/new`, `models/install` **660, 0 under**;
  `keys.py` **186 of 186**. Releases shows "No release notes in this build" with the version and "Agent versions on Nodes".
- Heights at 1366x768 (KIT rule 1): `/releases` 768 (1.00x) in every address above, 1080 at 1920; `/nodes/demo-bad` 768;
  `/nodes/demo-dark` 816 while waiting, 1,062 (1.38x) once ended, because the lines to run by hand open for a node that cannot be
  updated from here (phase 6's rule, unchanged); `/nodes` 1,251 to 1,268 (eight nodes; the owner's answer 4 accepts it);
  `/models/new` 814 calm, 1,064 with `operate`, 1,118 with `attention,operate` (not changed here); `/models/install` 768 calm,
  777 with `operate`, 875 with `attention,operate`. Releases is 768 (1.00x) at 1366 and 1080 at 1920 in every state and address.

## 5. What the lead must do when integrating

- **Routes to move to `rebuilt` in `tools/ui-check/routes.json`:** `/releases`, `/releases?kind=fixed`, `/releases?q=agent` (the
  search that matches), `/releases?q=zzz` (no match). `/nodes/demo-bad` and `/nodes/demo-dark` exist only with `updatefail`; add
  them where that state is checked. I did not edit `routes.json` (I ran check.py with `--only`).
- **Files outside my named list, each small:** `src/MirbadLLM.Orchestration/Nodes/NodeMonitor.cs` (the 30 s call of the settle,
  started off the liveness loop; it is "what closes an update's record"), `Ui/AgentUpdatesCallout.razor` (Nodes' line says how the
  last update ended: contract 6 asks for it on Nodes), `src/MirbadLLM.Web/ReleaseNotes.cs` (`Load` keeps short and missing commit ids),
  `tests/.../ShellMarkupTests.cs` (`/releases` moved out of the old-frame theory: the connect package edits the same theory for
  `/access/mcp`, a one-line conflict).
- No rule wanted in `c.css`: the page's layout rules are in `Releases.razor.css` and `ReleaseSummary.razor.css`.
- The demo's notes (`deploy/demo/release-notes.json`, the demo package's) have no short or missing commit and no pull request
  link; a demo state with them would show rows #70 and #69 of the design.
- The third case of answer 1 (controller restart) rests on a unit test only.
