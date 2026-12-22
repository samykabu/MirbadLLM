# Phase 7, package finish: coverage, the rows without a test, two flaky tests, heights, the phase checks

Branch `redesign/c-phase7-finish`, cut from `redesign/c-phase7` at ae5fcef (waves 1 to 3 merged). Port 8092, container
`mirbadllm-p7-finish`, image `mirbadllm-demo:p7-finish`. Logs of every check: `work/briefs/p7-checks/` (outside the
repository).

## 1. State

(Filled at the end.)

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

(Filled at the end.)

## 4. Checks

(Filled at the end.)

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

(Filled at the end.)
