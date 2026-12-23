# Phase 7, package finish: coverage, the rows without a test, two flaky tests, heights, the phase checks

Branch `redesign/c-phase7-finish`, cut from `redesign/c-phase7` at ae5fcef (waves 1 to 3 merged). Port 8092, container
`mirbadllm-p7-finish`, image `mirbadllm-demo:p7-finish`. Logs of every check: `work/briefs/p7-checks/` (outside the
repository).

## 1. State

Done. The coverage list is written and checked (223 met, 9 partly: AC-04 and 7.37, a running download's token cannot be
listed, and the seven cross findings by the rule of phases 4 to 6; none not met). Nine new tests (and one extended) pin rows that
rested on reading the code. The two flaky tests had test-side causes and are fixed (section 5). Backups and Restore's Choose step are within
1.25x in every state but the full one, where two page-level messages put Backups at 1.32x (section 3). The demo's `runtimes`
state has an embedding model and a reranker. Every check printed no problem (section 4); the full test project passed twice.
Container `mirbadllm-p7-finish` stopped; port 8090 not touched.

`phase7/coverage.md` is the coverage list of the phase (tally at its top). This file says what the package changed, the
checks with their figures and what is left.

## 2. What changed

Product code (each change small; none in `c.css`, `tools/ui-check/*.py` or `Layout/*`):

| File | Change | Why | Test |
|---|---|---|---|
| `Pages/Backup.razor` | The Destination and Setup cards are two fragments (`DestinationCard(span)`, `SetupCard(span)`). When the Destination card has no form (no backup folder, no host agent) it trades places with Setup: Schedule 4 and Setup 8 in the first row, the files 8 and Destination 4 in the fill row. With a form, and while the host agent is asked, the drawn layout stays (Schedule 4, Destination 8; files 8, Setup 4), so a master with a host agent does not move its cards once the answer comes. The two no-form cards carry their docs link in the card footer (it took a line of its own inside the callout at 4 columns); the no-agent card's note is "a NAS share cannot be set up yet" (the node is in the callout's title; at 4 columns the longer note was cut); the no-folder card's footer says "The schedule is kept…" (it said "on the left", which is no longer where it is). | KIT rule 1: Backups was 1.26x calm and 1.37x with the failed run; the Setup items took 4 columns and set the height of the fill row | BP `Destination_WithoutTheHostAgent_…`, `Backups_WithoutADirectory_…`, `Destination_ShowsTheFieldsOfEachKind_…`, `Destination_WhileTheHostAgentIsAsked_…` (the cards of each row and their spans) |
| `Pages/Restore.razor` and `.css` | Choose (step 3): Models 9 of 12 columns (was 8), Other parts 3 (was 4); the models table's column heads may wrap (`.c-rs-models th`); the footer's choice line does not wrap (`.c-rs-choice`). | KIT rule 1: 1.34x with the demo's file and the attention banner; the Node and Checkpoint sentences took three to five lines in their narrow columns | layout (seen); the Restore tests pass unchanged |
| `deploy/demo/demo.sh`, `deploy/demo/pooling/fake-embedding.json`, `fake-reranker.json`, `tools/ui-check/README.md` | `runtimes` adds an embedding model (vLLM `--convert embed`, tag embedding) and a reranker (vLLM `--convert classify`, tag reranker) on demo-pc, stopped and start on request, with fake checkpoint folders. The fake model server answers `/v1/embeddings`; it has no `/v1/rerank`, and nothing starts either model. They live in `pooling/`, not `runtimes/`, because `DemoRuntimes_OneStoppedModelPerRuntime_…` holds one model per runtime there. | The connect package's wish: D-04 seen without adding models by hand | DA `DemoRuntimes_AnEmbeddingModelAndAReranker_ThatTheRegistryAccepts_AndConnectReadsAsTheirKind` |

Tests only:

| Test | What it pins |
|---|---|
| `LogsTests.LeavingThePage_ClosesItsStream` | fixed (section 5); now also asserts the page was disposed |
| `PublishingPageTests.Withdraw_AsksFirst_…` | fixed (section 5) |
| BP `Download_IssuesAOneTimeTokenForTheGeneratedFile` (extended) | cov 29: the one-time link when the browser did not start the download |
| BP `Download_ABackupThatCannotBeMade_IsSaidInTheDialog_InPlainWords` | cov 29: the error callout, the cause in words, "Nothing changed." |
| BP `Schedule_AConfiguredTimeThatIsNotHHmm_RunsAt0300_AndTheNextRunSaysSo` | cov 13: the invalid-value note and the 03:00 fallback |
| BP `Destination_WhileTheHostAgentIsAsked_IsABusyCard_ThenTheForm_InTheDrawnLayout` | cov 14: "Checking where backups go…" |
| RM `RestoreTab_RecoveryMode_ANonEmptyMaster_KeepsInstallOff_WithItsReasonAndBlockers` | cov 49, 50, missed 9 |
| RM `RestoreTab_RecoveryMode_ABackupWithoutTheCa_IsRefusedAtThePreview_InTheProductsWords` | cov 50, 7.16, missed 9 (see section 6) |
| RP `ARestoreThatStopsOnAnUnexpectedFault_EndsFailed_WithTheCauseInPlainWords` | answer 2: a restore job's own error (the errors package read it in the code) |
| RP `AModelAlreadyHere_IsReplacedByDefault_AndKeepingItIsOneChoiceTheConfirmationRepeats` | missed 14 |
| A `ARevokeOfAKeyRevokedMeanwhile_IsRefused_NamingTheKeyAndSayingNothingElseChanged` | cov 103, 7.36 |
| BP layout assertions in three existing tests | the Backups card swap |

Test fakes: `FakeModelRegistry.ReadFailure`, `FakeBackupMountClient.StatusGate`.

## 3. Heights at 1366 x 768

Measured as `document.scrollHeight` at 1366 x 768, dark: `check.py`'s figure for every route below (logs `run1-check.log`,
`run2-check.log`, `run3-calm-check.log`), and a Playwright script for Restore's Choose step with the demo's file read (the
checks open `restore?step=3` with no file, which is an empty state). "Full" is
`attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail`; "run 2" is
`attention,operate,backups,restored,unlisted,access,updatefail`.

The two pages of task 4:

| Screen | State | Before | After |
|---|---|---|---|
| Backups | calm fleet | 1.26x (backup package) | 843 (1.10x) |
| Backups | `backups` (the failed run) | 1.37x (backup package) | 891 (1.16x) |
| Backups | run 2 (failed run, attention banner) | — | 945 (1.23x) |
| Backups | full (failed run, attention banner, "A restore is running") | 1,118 (1.46x), measured here at ae5fcef | 1,012 (1.32x) |
| Restore, Choose, the demo's file | full (attention banner) | 1,028 (1.34x), measured here at ae5fcef | 901 (1.17x), measured with the same spans and wrapping applied in the page before the build; not measured again on the built image in this state |
| Restore, Choose, the demo's file | `backups` | about 1.27x (backup package) | 848 (1.10x) |

Backups in the full state is over 1.25x by two page-level messages, each a line or two the page must show open: the
attention banner (two lines, phase 1's shell) and "A restore is running" (the restore of `restoring`). Without the second it is
1.23x (run 2); without both, 1.16x. Making it shorter would mean folding the failure or the Setup items (KIT rules 1 and 7 say
no), so it is left there.

Every phase 7 route, as `check.py` measured it:

| Route | Full | Run 2 | Calm |
|---|---|---|---|
| `/backup` | 1,012 (1.32x) | 945 (1.23x) | 843 (1.10x) |
| `/restore` (full: Run, restore running; run 2: Run, finished; calm: File) | 768 | 768 | 768 |
| `/restore?step=1`, `?step=2`, `?step=3` | 768 each | 768 each | 768 each |
| `/access/keys`, `/keys`, `/access/tokens` | 768 each | 768 each | 768 each |
| `/access`, `/connect` | 768 (inner 2,714: the VS Code entry) | 768 (inner 1,001) | 768 (inner 725) |
| `/access/mcp` | 768 (inner 52) | 768 (inner 52) | 768 (inner 18) |
| `/access/mcp?tab=tools` | 768 | 768 | 768 |
| `/releases` and its three filter and search addresses | 768 each | 768 each | 768 each |
| `/nodes/demo-bad` (Update ended: Failed) | 816 (1.06x) | 816 (1.06x) | — (only with `updatefail`) |
| `/nodes/demo-dark` | 1,116 (1.45x), ended Failed | 869 (1.13x), still waiting for the agent | — |

`/nodes/demo-dark` once its update ended is 1.45x with the attention banner (the update package measured 1.38x without it):
a node that cannot be updated from here opens the lines to run by hand (phase 6's rule). It is not one of task 4's pages and
was not changed (the brief: do not touch other pages' heights). At 1920 x 1080 every route above is 1,080 (1.00x).

## 4. Checks

All on the final tree's product code: the image of 49c8d47 for run 1 and of 9969598 for runs 2 and 3 (the commits after
49c8d47 change only tests, notes and screenshots). Logs in `work/briefs/p7-checks/`.

| Check | State | Routes | Result | Log |
|---|---|---|---|---|
| `check.py --no-others` (400, 1366, 1920, dark and light; tabs and switches pressed, every dialog opened and closed with Esc) | full | the 86 rebuilt routes of `routes.json` (phases 1 to 7) | **0 problems** (23 min 29 s) | `run1-check.log`, `run1-check.json` |
| `contrast.py --no-others` | full | 86 | **27,700 text nodes in two themes, 0 under the floor** | `run1-contrast.log` |
| `keys.py` | full | the shell | **186 of 186** | `run1-keys.log` |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` | full | 86 | every route ok, "the top bar fits at every width" | `run1-shellwidth.log` |
| `check.py --only <phase 7 routes> --no-others` | run 2 | 18 (`/backup`, `/restore`, `?step=1..3`, `/access/keys`, `/access/tokens`, `/keys`, `/access`, `/connect`, `/access/mcp`, `?tab=tools`, `/releases` and three addresses, `/nodes/demo-bad`, `/nodes/demo-dark`) | **0 problems** | `run2-check.log` |
| `contrast.py`, the same | run 2 | 18 | **4,680 text nodes, 0 under** | `run2-contrast.log` |
| `check.py`, the same without the two `updatefail` nodes | calm fleet | 16 | **0 problems** | `run3-calm-check.log` |
| `contrast.py`, the same | calm fleet | 16 | **2,326 text nodes, 0 under** | `run3-calm-contrast.log` |
| `dotnet build tests/MirbadLLM.UnitTests` | final tree | | 0 warnings, 0 errors | |
| `dotnet test tests/MirbadLLM.UnitTests` (whole project), first run (beside a demo build and `check.py`) | final tree | | 7,049 tests, 7,035 passed, 14 skipped, **0 failed** (12 min 13 s) | `test-run1.txt` |
| the same, second run (beside the calm demo's checks) | final tree | | 7,049 tests, 7,035 passed, 14 skipped, **0 failed** (12 min 18 s) | `test-run2.txt` |

No problem was found, so nothing on an earlier phase's page needed a fix.

Seen at 1366 dark beyond the checks (Playwright, screenshots looked at): Backups in `backups`, in the calm fleet (also light)
and in the full state; Restore's Choose step with the demo's file in `backups`; Restore's step 1 with the
token picker in option C (`c-input`, "Manage tokens" opening `access/tokens` in the same tab, the four saved tokens); Connect
with `fake-embedding` and `fake-reranker` (rows "embeddings · /v1/embeddings" and "reranker · /v1/rerank", the select's
options, curl's `/v1/embeddings` with `input` and `/v1/rerank` with query and documents, Cline's chat-only notice, the VS Code
line "demo/qwen3-embedding-0.6b, demo/qwen3-reranker-0.6b are left out: this file lists chat models."); `/nodes/demo-bad` with
"Update ended: Failed", its cause and Retry update….

Screenshots for the pull request (1366 dark, the full state, committed in `phase7/`): `final-backup-1366.png` (the failed
run, the restore notice, the attention banner), `final-restore-1366.png` (Run, the restore running), `final-releases-1366.png`,
`final-access-1366.png`, `final-keys-1366.png`, `final-tokens-1366.png`, `final-mcp-1366.png`,
`final-node-failed-update-1366.png`; key prefixes and token hints are blurred (MCP's "Your keys" is below its card's fold, blurred
too). The design's seven: `design-backup-1366.png`, `design-restore-run-1366.png`, `design-releases-1366.png`,
`design-access-1366.png`, `design-keys-1366.png`, `design-tokens-1366.png`, `design-mcp-1366.png` (copied from the lead's
`_work/shots-c/`).

## 5. The two flaky tests

**`LogsTests.LeavingThePage_ClosesItsStream` ("closed 0 of 1 stream"): test side, a race in bUnit's `DisposeComponentsAsync`.**
Run together with `PublishingPageTests` it failed 1 run in 3, then 4 in 5 with diagnostics added. The diagnostics showed the
page was never disposed: `cut.IsDisposed` was still false 40 s after `await ctx.DisposeComponentsAsync()` returned, its
cancellation sources were not cancelled, and its stream task was still waiting. bUnit's `DisposeComponentsAsync` queues the
removal of the root components on the renderer's dispatcher and clears its list of roots at once; when the dispatcher is busy
(the Logs page renders itself on a 100 ms tick, so under load it often is), the queued removal runs after the list was cleared,
finds no root and disposes nothing. The page's own disposal is correct (it cancels and awaits its streams). Fix: the test asks
for the disposal from the dispatcher itself (`await ctx.Renderer.Dispatcher.InvokeAsync(ctx.DisposeComponentsAsync)`), so the
removal runs inline before the list is cleared, and it now asserts `cut.IsDisposed` before it waits for the stream to close
(the same 10 s). After the fix: the two classes together 10 runs of 10 passed. `ChatTests` calls `DisposeComponentsAsync`
twice, but renders a new page afterwards and does not depend on the old one being disposed; left as it is.

**`PublishingPageTests.Withdraw_AsksFirst_…` (`data-open="false"` right after the click): test side.** bUnit's synchronous
`Click()` returns before the press is handled when the renderer's dispatcher is still busy with the page's own work, and the
test read the dialog at once. It now waits for the dialog to open (`WaitForAssertion`, the class's 5 s), then reads it as
before. Nothing it checks is weaker.

Neither is a product fault.

## 6. Decisions and findings

- **Backups' docs links stay on the docs site's home.** The product links its documentation in one place besides Backups:
  Help › Docs and website, `https://mirbadllm.vektragrid.com/docs/` (`Layout/HelpMenu.razor`). No page of the product links a
  page of the docs site, and `docs/README.md` names only the site's home. So there is no page-level address scheme in the
  product to follow; `BackupPages.DocsLink` (marked `shortcut:`) is left as it is. The site's page addresses were not checked
  (an outside service).
- **A backup without the CA never reaches Install** in fleet recovery: `FleetRecovery.ValidateBackup` refuses it when it is
  previewed (step 1: "…holds no CA"). So Install's reason "the backup has no CA" and the callout `fleet-no-ca` in step 3 cannot
  be reached; the cause is still said, one step earlier (RM test above). Left as it is: removing the unreachable branch is not
  this package's work; listed for the lead.
- **Setup's third item prints the host agent's sentence with a route name:** "System message: The host agent did not answer.
  This node's agent does not offer 'backup-mount' (BackupMountGet)." (`MirbadLLM.Agent/Hosting/AgentRequestMiddleware.cs:133`,
  an agent's sentence passed through `FailureText.Show` unchanged). XC-05 asks for internal words in the logs only. Not changed
  here (agent code, earlier phases); listed for the lead.

## 7. What is left

- **Backups at 1.32x in the full state** (the attention banner and "A restore is running" on top of the failed run): left,
  section 3.
- **`/nodes/demo-dark` at 1.45x** once its update ended (the lines by hand, phase 6's rule, and the banner): not this
  package's page to change; for the lead.
- **The unreachable "no CA" branch of Install** and **the agent's route name in Setup's system message**: section 6, for the
  lead.
- Rows that rest on tests only are listed in `coverage.md` (52 of 232); most are states the demo cannot produce (no host agent,
  no recovery mode with a file, no release with a short commit, two admins at once, a restart of the controller).
- `BUILD-PHASE7.md` is the lead's: not edited here. Its sections 5 (checks of the whole phase) and 6 can take sections 3 and 4
  of this file and the tally of `coverage.md`.

For the lead: no rule wanted in `c.css`; nothing changed in `tools/ui-check/*.py`, `Layout/*` or `routes.json`.
`tools/ui-check/README.md`'s demo part names the two new models of `runtimes`. Layout rules added in `Restore.razor.css`
(`.c-rs-models th`, `.c-rs-choice`). No `data-testid` was renamed or removed; the Backups docs links keep theirs
(`destination-no-agent-docs`, `destination-off-docs`) and moved to the card footer.
