# Phase 7: the coverage list

Written by the finish package from the six package notes of waves 1 to 3 (`demo.md`, `errors.md`, `backup.md`, `keys.md`,
`connect.md`, `update.md`), then checked: every row a note marked partly, read in the code or left to another package, and
every row two notes share, was read again in the code or looked at in the browser, and the rows the finish package changed
or gave a test are named in their cells. The rows: 120 of `_src/cov/60-ops-access.tsv`, 24 of
`_src/findings/60-ops-access.tsv`, the six rows of `_src/findings/00-cross.tsv` that name these screens (XC-01, 03, 04, 06,
08, 09) and XC-05 (owner's answer 2), the 48 items of `changes.md` section 7, the 24 items and the six "Not verified" lines of
`missed.md` section 7, and the owner's answers 1 to 3 on phase 6 (`build-phase7.md`; answer 4 is accepted as it is).

None of the files has a header line, so a row's number is its line number, as in phases 4 to 6.

## Tally

States:

| Source | Rows | met | partly | not met |
|---|---|---|---|---|
| `_src/cov/60-ops-access.tsv` | 120 | 120 | 0 | 0 |
| `_src/findings/60-ops-access.tsv` | 24 | 24 | 0 | 0 |
| `_src/findings/00-cross.tsv` (XC-01, 03, 04, 05, 06, 08, 09) | 7 | 7 | 0 | 0 |
| `changes.md` section 7 | 48 | 48 | 0 | 0 |
| `missed.md` section 7 (items and "Not verified") | 30 | 30 | 0 | 0 |
| Owner's answers 1 to 3 | 3 | 3 | 0 | 0 |
| All | 232 | 232 | 0 | 0 |

Phase 8 changed rows of this file: cov-a the cross rows, cov-b no row (it had none partly; AC-04 and 7.37 seen again) (`phase8/cov-a.md` section 4, `phase8/cov-b.md` section 4). Phase 8 (tidy) recounted both tables from the rows below, the "All" lines included.

How the rows were checked (the strongest check a row has, in this order: seen, browser check, test only, code only):

| Source | Rows | seen | browser check | test only | code only |
|---|---|---|---|---|---|
| `_src/cov/60-ops-access.tsv` | 120 | 94 | 1 | 25 | 0 |
| `_src/findings/60-ops-access.tsv` | 24 | 18 | 0 | 6 | 0 |
| `_src/findings/00-cross.tsv` | 7 | 6 | 1 | 0 | 0 |
| `changes.md` section 7 | 48 | 38 | 0 | 10 | 0 |
| `missed.md` section 7 | 30 | 18 | 0 | 10 | 2 |
| Owner's answers 1 to 3 | 3 | 2 | 0 | 1 | 0 |
| All | 232 | 176 | 2 | 52 | 2 |

- No row is not met, and none is partly since phase 8: the seven cross findings were `partly` by the rule of phases 4
  to 6 (a cross finding met on this phase's screens only) until phase 8 checked them on every screen. AC-04 and changes.md 7.37 became met with the
  owner's decision D4 (fix round): a download, move or restore started with a saved token records the token's name, never
  its value, and Tokens lists the running ones.
- Two rows rest on reading the code alone, both "Not verified" lines of `missed.md` about what the product does not have or
  what was read: option B's "API paused while a backup is restored" banner (no such state exists in the product, so nothing
  is drawn) and "the Back up tab was read at its anchors" (the backup package read `Backup.razor` to its end before the
  split; its functions are rows 1 to 29 above).
- **Rows that rest on tests only** (states the demo cannot produce, mostly): `_src/cov/60-ops-access.tsv`: 16, 17, 18, 19, 20,
  21, 22, 23, 26, 29, 34, 35, 39, 44, 45, 47, 48, 49, 50, 51, 52, 63, 73, 79, 103, and the parts of rows named in their
  cells; `_src/findings/60-ops-access.tsv`: OP-04, OP-06, OP-09, AC-07, D-20, D-21; `changes.md` section 7: 7.8, 7.9, 7.13,
  7.14, 7.16, 7.22, 7.27, 7.36, 7.38, 7.39, and the save of 7.2 and the delete of 7.3; `missed.md` section 7: 3, 5, 8, 9,
  11, 13, 14, 24, "Not verified" 2 and 6; answer 1's third case (a restart of the controller mid-update) and answer 3. Why the demo cannot show
  them: no host agent in the demo (the whole destination form: rows 16 to 23, 7.8, 7.9), no recovery-mode state with a file
  (rows 47 to 52, 7.16, missed 3 and 9), no demo file with parts other than models (row 44), no demo release with a short or
  missing commit (row 63, OP-09, D-21, missed 24), every demo state has a Ready model (row 73, 79, AC-07), two admins at once
  (row 103, 7.36), a refused store write (7.38), a restart of the controller (answer 1), a recipe upload (answer 3).
- "Seen" is a package's or this package's own look in the browser at 1366 dark, in the demo state the cell names (`backups`,
  `restoring`, `restored`, `releases`, `unlisted`, `access`, `updatefail`, the calm fleet, or "full": `attention,jobs,library,
  runtimes,operate,backups,restoring,releases,access,updatefail`). "Browser check": `check.py` pressed or opened it without
  anyone looking at it. The package that saw it is in the last column; "finish" means this package.
- Test names: BP `BackupPageTests`, RP `RestorePageTests`, RM `RestoreModesTests`, B7 `BackupPhase7Tests`, A
  `ApiKeysPageTests`, T `TokensPageTests`, U `SavedTokenUsesTests`, S `JsonApiKeyStoreTests`, C `ConnectTests`, M
  `McpSetupTests`, SM `ShellMarkupTests`, RL `ReleasesPageTests`, RN `ReleaseNotesUiTests`, AUS `AgentUpdateSettleTests`, NUE
  `NodesPageFullTests` (`UpdateEnded` part), DA `DeployArtifactsTests`, FT `FailureTextTests`.

## Rows the finish package changed or gave a test

| Row | Before | Now |
|---|---|---|
| cov 1 to 29 (Backups), KIT rule 1 | 1.26x in the calm fleet, 1.37x with the failed run (`backups`) | When the Destination card has no form (no backup folder, no host agent) it trades places with Setup, whose items read at 8 columns beside Schedule; the card's docs link sits in its footer. 1.16x with the failed run (`backups`). With a form the drawn layout stays. BP `Destination_WithoutTheHostAgent_…`, `Backups_WithoutADirectory_…`, `Destination_ShowsTheFieldsOfEachKind_…`, `Destination_WhileTheHostAgentIsAsked_…` (the layout in each case). |
| cov 40 to 45 (Restore, Choose), KIT rule 1 | 1.34x with the demo's file and the attention banner | Models 9 columns, other parts 3, the models' column heads may wrap: 1.10x in `backups` on the built page (1.17x with the banner, measured with the same layout applied in the page before the build). Layout only (seen). |
| cov 13 | The note for a configured time that is not HH:mm was read in the code only. | BP `Schedule_AConfiguredTimeThatIsNotHHmm_RunsAt0300_AndTheNextRunSaysSo`. |
| cov 14 | "Checking where backups go…" was read in the code only. | BP `Destination_WhileTheHostAgentIsAsked_IsABusyCard_ThenTheForm_InTheDrawnLayout` (the fake host agent gained `StatusGate`). |
| cov 29 | The one-time link and the error of Download a copy were read in the code only. | BP `Download_IssuesAOneTimeTokenForTheGeneratedFile` (now also the link), `Download_ABackupThatCannotBeMade_IsSaidInTheDialog_InPlainWords` (`FakeModelRegistry.ReadFailure`). |
| cov 49, 50, missed 9 | Install's reasons were read in the code; RM covered only the case where it can run. | RM `RestoreTab_RecoveryMode_ANonEmptyMaster_KeepsInstallOff_WithItsReasonAndBlockers`, `RestoreTab_RecoveryMode_ABackupWithoutTheCa_IsRefusedAtThePreview_InTheProductsWords`. Found: a file without the CA never reaches Install (`FleetRecovery.ValidateBackup` refuses it at the preview, in step 1), so Install's "the backup has no CA" reason and the `fleet-no-ca` callout cannot be reached; the cause is still said, one step earlier. |
| missed 14 | "Replace is the default" was read in the code. | RP `AModelAlreadyHere_IsReplacedByDefault_AndKeepingItIsOneChoiceTheConfirmationRepeats`. |
| cov 103, 7.36 | "Already revoked" was read in the code. | A `ARevokeOfAKeyRevokedMeanwhile_IsRefused_NamingTheKeyAndSayingNothingElseChanged`. "Active again" stays read in the code: no store path makes a revoked key active (the page keeps the refusal for `ApiKeyDeleteResult.StillActive`). |
| Answer 2, restore job errors | The job's own error (not a row's) was read in the code (errors package). | RP `ARestoreThatStopsOnAnUnexpectedFault_EndsFailed_WithTheCauseInPlainWords`. |
| AC-04, 7.37 (owner's decision D4, fix round) | partly: a running download kept only the token's value, so it could not be listed. | met: the saved token's name is recorded on the download's operation reference, the move record and the restore job (never the value; old records read with none and are not listed); Used by and Delete list "Download of <repo> on <node>", "Move of <model> to <node>", "Restore job". With `access`, the seeded restore picks `huggingface` (`DevSeed:RestoreToken`), seen in full. |
| D-04, 7.28, missed 4 | Seen only with models the connect package added by hand. | `runtimes` has `fake-embedding` and `fake-reranker` (vLLM on demo-pc, start on request). DA `DemoRuntimes_AnEmbeddingModelAndAReranker_…`. Seen on Connect (full). |

## The owner's answers on phase 6

| Answer | State | Where | How checked | Package |
|---|---|---|---|---|
| 1. A failed agent update ends Failed with its cause | met | `AgentOperationRunner.SettleAgentUpdatesAsync` every 30 s from `NodeMonitor`; the node page "Update ended: Failed" with the cause and Retry update…; Nodes' outdated line says the same | The agent reports failure: AUS `TheAgentReportsFailure_…`, NUE `UpdateEndedFailed_TheNodePageAndNodes_…`, seen on `/nodes/demo-bad` and `/nodes` (`updatefail`; update; finish, full). The agent goes quiet: AUS `TheAgentGoesQuiet_…`, NUE `UpdateEndedFailed_AfterTheAgentWentQuiet_…`, seen on `/nodes/demo-dark` after 10 min (update). The controller restarts: AUS `TheControllerRestartsMidUpdate_…` (test only). Success unchanged: AUS `ASuccess_…` and the success tests unedited. [seen] | update |
| 2. Recorded errors in plain words (XC-05) | met | `FailureText.Of` for new writes, `FailureText.Show` for stored text: a node's last error, certificate rotation, CA steps, node API refusals, backup run and restore job errors, MCP tool text | One test per service (`errors.md` section 4: FT, `NodeMonitorTests`, `CertificateRotationTests`, `CaRotationTests`, `NodeApiTests`, `BackupSchedulerTests`, `RestoreModesTests`, `McpEndpointTests`, the three page tests) and RP `ARestoreThatStopsOnAnUnexpectedFault_…` (finish). Seen: demo-old's last error (`attention`; errors), the failed backup's cause on Backups (`backups`; finish). [seen] | errors, backup |
| 3. llama.cpp recipe on a native llama.cpp node: still refused, new words | met | `ModelEditor` recipe refusal and the "Digest matches" line | `ModelEditorNewCTests.ALlamaCppRecipe_OnANativeLlamaCppNode_…`, `ALlamaCppRecipe_OnAContainerNodeWithTheDigest_…`, `ModelEditorRecipeImageTests` (a recipe upload; not opened in the browser). [test only] | update |

## Coverage: `_src/cov/60-ops-access.tsv`

| # | Row | State | How checked | Package |
|---|---|---|---|---|
| 1 | Page header: title and the long subtitle | met | Titles Backups and Restore; the subtitle's facts in the figures and the Setup items. Seen (`backups`, calm; finish `backups`). [seen] | backup |
| 2 | Tabs Back up and Restore (query key tab) | met | Two pages of Operate; `/backup?tab=restore` goes to `/restore`. BP `TheOldRestoreTab_SendsTheReaderToRestore`, `NavMapTests`, SM; seen in the sub-menu. [seen] | backup |
| 3 | Schedule hub heading On / Needs setup / Off | met | The Schedule card's badge. Seen Needs setup (`backups`; finish). BP `Backups_WithoutADirectory_…` (Off), `ScheduledBackups_ListFilesWithDownloadRestoreAndDelete` (On). [seen] | backup |
| 4 | Back up now (primary; off when not ready; Backing up…) | met | Off with its reason in the head, seen (`backups`; finish). BP `BackUpNow_WritesAFile_ListsItFirst_AndSaysSo`. [seen] | backup |
| 5 | Back up now failure | met | The failed-run callout with the cause, the newest good file and the next run, seen (`backups`; finish). BP `AFailedRun_IsExplained_…`. The toast for an unexpected exception is read in the code (`Backup.razor.cs` `RunNowAsync`). [seen] | backup |
| 6 | Last run (time, result, file, notices; None since start) | met | Figure Last run; the scenario notice in the files footer. Seen (`backups`). BP `AFailedRun_…`, `BackUpNow_…`. [seen] | backup |
| 7 | Result badge | met | Merged into Last run (tone and word). Seen (`backups`). [seen] | backup |
| 8 | Next run | met | Figure Next run. Seen. BP `Schedule_AConfiguredTimeThatIsNotHHmm_…` (finish). [seen] | backup |
| 9 | Keeps "The newest N" | met | Figure Files kept "3 of 14" and the Keep newest field. Seen. [seen] | backup |
| 10 | Setup checklist heading and count | met | Setup card state and note "1 of 3 items stops backups". Seen (`backups`; finish). BP `Backups_WithoutAScheduledPassphrase_…`. [seen] | backup |
| 11 | Setup items: level, title, fix, details with the raw message | met | Shown open; the system message open (not repeated when it is the failed run's text); setting and docs links. Seen (`backups`; finish: at 8 columns). BP `Destination_WithoutTheHostAgent_…`. [seen] | backup |
| 12 | Writes to (path or off) | met | Figure Stored on. Seen. [seen] | backup |
| 13 | Schedule "Daily at", invalid value note | met | Schedule card fields with Save schedule, seen; the invalid value: BP `Schedule_AConfiguredTimeThatIsNotHHmm_…` (finish); B7 `Schedule_*`, BP `Schedule_IsEditedOnThePage_…`. [seen] | backup, finish |
| 14 | Effective destination; Checking… | met | The card's note, seen (`backups`); the busy card: BP `Destination_WhileTheHostAgentIsAsked_…` (finish). [seen] | backup, finish |
| 15 | Destination status badge | met | Local disk seen (`backups`); Connected and Not mounted: BP `Destination_ShareConfiguredButNotVisible_…`, `AFailedRun_…`. [seen] | backup |
| 16 | Kind Local disk / SMB / NFS with help | met | Segmented choice in the card head with its help. BP `Destination_ShowsTheFieldsOfEachKind_…`. The demo has no host agent. [test only] | backup |
| 17 | Local: host path and reinstall note | met | BP `Destination_ShowsTheFieldsOfEachKind_…`. [test only] | backup |
| 18 | Disconnect the share and its dialog | met | BP `Destination_Disconnect_AsksFirst_AndUsesTheSignedInSession`. [test only] | backup |
| 19 | SMB fields | met | BP `Destination_ShowsTheFieldsOfEachKind_…`, `Destination_TheSmbPassword_IsAskedForOnlyWhenItChanges`. [test only] | backup |
| 20 | NFS fields | met | BP `Destination_ShowsTheFieldsOfEachKind_…` (Test and Save off: "Server and Export path are empty"). [test only] | backup |
| 21 | Test connection, result | met | Result beside the button. BP `Destination_TestConnection_ShowsTheResultBesideTheButton`. [test only] | backup |
| 22 | Save destination and its dialog, error in place | met | BP `Destination_Save_UsesTheSession_AndAnonymousChangesNothing` (the refusal in the dialog). [test only] | backup |
| 23 | Admin-login hint | met | Save and Disconnect off with "Needs the admin login"; Test still works. BP `Destination_WithoutAdminLogin_…`. [test only] | backup |
| 24 | Host agent missing: no NAS possible | met | Destination card with the command and its docs (footer), Setup item Optional with the system message. Seen (`backups`; finish). BP `Destination_WithoutTheHostAgent_…`. [seen] | backup |
| 25 | Backup files: note, File, Created, Size, Download, pager | met | Every part of the row is there (note "3 · newest first · in <folder>", Created UTC, Size, Download, Restore…, Delete…, pager). The backup notes said partly for the design's Secrets column, which the product cannot know without reading every file and `changes.md` does not name: not a function of the product, so the row is met. Seen. BP `ScheduledBackups_…`, `BackupFiles_ArePaged_WithTheirOwnUrlKeys`. [seen] | backup, finish |
| 26 | Backup files empty state | met | BP `Backups_WithoutADirectory_…` (No backup files, Download a copy…, docs); the "yet" sentence read in the code. [test only] | backup |
| 27 | Download a copy: passphrase, meter, confirm, mismatch | met | The dialog seen (backup). BP `Backups_WarnsWithoutPassphrase_ChecksTheConfirmation_AndReportsTheDirectory`. [seen] | backup |
| 28 | Download a copy: no-passphrase warning, hint | met | Seen (backup). BP `Backups_WarnsWithoutPassphrase_…`. [seen] | backup |
| 29 | Download backup (Preparing…, error, ready, link) | met | BP `Download_IssuesAOneTimeTokenForTheGeneratedFile` (ready and the one-time link), `Download_ABackupThatCannotBeMade_IsSaidInTheDialog_InPlainWords` (finish). "Preparing…" read in the code. [test only] | backup, finish |
| 30 | Restore step list | met | Step bar File, Preview, Choose, Run, each a button. Seen (`restoring`; finish full). RP `GoingBack_KeepsTheFileThePassphraseAndTheTicks_…`. [seen] | backup |
| 31 | Configuration import / Fleet recovery and the hint | met | Option cards; Fleet recovery off with its reason, setting and docs. Seen. RP `FleetRecovery_IsOff_WithItsReasonAndItsSetting_…`, RM `RestoreTab_RecoveryMode_DefaultsToFleetRecovery_…`. [seen] | backup |
| 32 | "Nothing changes yet" | met | Restore settings note. Seen. [seen] | backup |
| 33 | Backup file picker (.json, 16 MiB) | met | Listed files and upload; the limit in the card head. Seen. RP `AFileOnTheController_…`, `AnUploadOver16MiB_IsRefusedBeforeItIsRead`. [seen] | backup |
| 34 | File read errors | met | Beside the upload and in the error callout. RP `Restore_UploadPreviewConfirm_…` (wrong passphrase), `AnUploadOver16MiB_…`, `AFileNameThatIsNotListed_IsRefused_…`. [test only] | backup |
| 35 | Passphrase (cleared after every preview today) | met | Kept until the page is left; typed beside the keys line. RP `GoingBack_…`. [test only] | backup |
| 36 | Hugging Face token picker | met | `TokenPicker` in step 1 in option C (`c-input`, "Manage tokens" opening Tokens in the same tab). Seen on Restore (finish, full); T `TokenPicker_LinksToTokensInTheSameTab_AndKeepsItsParameters`. [seen] | backup, keys |
| 37 | Preview restore, Reading…, error | met | Primary of step 1, off "Choose a file first." Seen. RP `Restore_UploadPreviewConfirm_…`. [seen] | backup |
| 38 | Step 2 facts and Use these settings | met | Card "What this backup holds"; the link to Backups with the share's settings. Seen. RP `UseTheseSettings_…`, BP `Destination_IsFilledFromTheAddress_…`. [seen] | backup |
| 39 | Choose another file | met | Back to step 1 with everything kept. RP `GoingBack_…`. [test only] | backup |
| 40 | Models table | met | Models card, 9 of 12 columns (finish); "Compared with this master"; new and changed first; 5 a page. Seen (backup; finish `backups`). RP `ModelsOfThePreview_ArePaged_…`. [seen] | backup, finish |
| 41 | Per unmatched backup node: group target | met | In the models card's tool row. Seen (three backup nodes; backup, finish `backups`). RM `RestoreTab_ConfigurationImport_ShowsTheTargetPicker_…`. [seen] | backup |
| 42 | Nodes table, agent.json guidance | met | Card Nodes in the backup, guidance in its footer. Seen. [seen] | backup |
| 43 | Models that already exist here | met | Replace / Keep, Replace by default. Seen. RP `AModelAlreadyHere_IsReplacedByDefault_…` (finish). [seen] | backup |
| 44 | Options (keys, Services, start, node settings, history, destination) | met | Other parts, each with its effect, only those the file holds. RP `EachOption_SaysWhatItDoes_…`. The demo's file holds models only ("none in this file", seen). [test only] | backup |
| 45 | Restore N models (off with 0) | met | On with a part and no model, off only when nothing is ticked. RP `NoModelAndAPart_IsRestoredAlone_…`. [test only] | backup |
| 46 | Dialog "Restore N models?" with plan and refusals | met | The dialog seen (backup). RP `Restore_WithServicesList_UsesTheSession_…` (the sign-in refusal in the dialog). [seen] | backup |
| 47 | Fleet preview facts | met | RM `RestoreTab_RecoveryMode_DefaultsToFleetRecovery_…`. No demo state is in recovery mode with a file. [test only] | backup |
| 48 | Fleet nodes table | met | RM `RestoreTab_RecoveryMode_DefaultsToFleetRecovery_…` (Revoked, join --rekey). [test only] | backup |
| 49 | "This master is not empty" callout with blockers | met | RM `RestoreTab_RecoveryMode_ANonEmptyMaster_…` (finish). [test only] | backup, finish |
| 50 | Install backup and restart (off when not empty or no CA) | met | Not empty: RM `RestoreTab_RecoveryMode_ANonEmptyMaster_…`; no CA: refused at the preview, RM `RestoreTab_RecoveryMode_ABackupWithoutTheCa_…` (finish; see the table above). [test only] | backup, finish |
| 51 | Fleet dialog with the required tick, errors in place | met | RM `RestoreTab_RecoveryMode_DefaultsToFleetRecovery_…` (off until ticked, with its reason). [test only] | backup |
| 52 | Fleet installed | met | RM `RestoreTab_RecoveryMode_DefaultsToFleetRecovery_…`. [test only] | backup |
| 53 | Step 3 progress state, error, notes | met | Progress card badge and start; notes as the Result list. Seen Running (`restoring`) and Finished (`restored`) (backup); Failed with its error: RP `ARestoreThatStopsOnAnUnexpectedFault_…` (finish); Cancelled: RP `CancelRestore_AsksFirst_…`. [seen] | backup |
| 54 | Progress table | met | The product's words (`RestoreSummary.Word`). Seen (`restoring`). [seen] | backup |
| 55 | Cancel restore (no confirmation today) | met | Asks first, says what stops and what stays. The dialog seen (`restoring`). RP `CancelRestore_AsksFirst_AndTheResultSaysWhatStays`. [seen] | backup |
| 56 | Go to the Dashboard, Restore another file | met | Go to Overview, Models, Restore another file. Seen (`restored`). [seen] | backup |
| 57 | Releases title and subtitle with the version | met | Title, stamp, the version in the figure Running build. Seen (`releases`, `unlisted`). RL `TheRunningBuild_…`. [seen] | update |
| 58 | "No release notes in this build" | met | With the version and a Nodes link. Seen (calm). RN `TheReleasesPageSaysWhenTheBuildHasNoNotes`. [seen] | update |
| 59 | Kind filter with counts; search | met | Kept in the address. Seen (keyboard, reload). RL `TheKindAndTheSearch_…`, RN `KindFilterCounts…`. [seen] | update |
| 60 | "No changes in this category"; no match | met | Two states with their next step. RN `AnEmptyKindExplainsWhyNoCardsAreShown`, RL `TheKindAndTheSearch_…`; `check.py` on `releases?q=zzz` (every run). [browser check] | update |
| 61 | Timeline, unpaged | met | Paged list (7, 10, 25, 50) with the notes beside it. Seen. RL `TheListIsPaged_…`. [seen] | update |
| 62 | Release head: title, number, commit, time; PR link | met | Pull request off with "the notes carry no link for it" when there is none. Seen (demo notes have no links). RL `ACommitIdOfAnyLength_…`. [seen] | update |
| 63 | Short commit (throws under 7 characters) | met | Printed safely; missing reads "no commit id". RL `ACommitIdOfAnyLength_…`, `NotesWithAShortOrMissingCommit_…`. No demo note has one. [test only] | update |
| 64 | Running / Not deployed yet | met | Row marks and figures; a build not in the notes is its own state. Seen (`releases`, `unlisted`). RL `TheRunningBuild_…`, `ABuildNotInTheNotes_…`. [seen] | update |
| 65 | ReleaseSummary groups, PR links, "No changes recorded." | met | Seen. RL `ACommitIdOfAnyLength_…`, RN. [seen] | update |
| 66 | Agent versions per node | met | Figure and Agents card (the nodes behind). Seen (`operate,updatefail,releases`; finish full). RL `TheAgentsBehind_…`. [seen] | update |
| 67 | Access header title and subtitle | met | The goal Access in the top bar; titles Connect and MCP; the stamp. Seen. C `ThePageIsRebuilt_…`, M `TheTwoParts_…`. [seen] | connect |
| 68 | Access tabs with the active-key count | met | The shell's sub-menu (Connect, MCP, API keys, Tokens; all four at 400); the count in the sub-menu and in the head of API keys; `AccessHeader` deleted. Seen (connect, keys). SM `AccessPages_AreRebuilt_…`, A `ThePageIsRebuilt_…`. [seen] | connect, keys |
| 69 | Base URL with Copy | met | Seen. C `ShowsBaseUrlFromRequest…`, `AWorkingCopy_…`. [seen] | connect |
| 70 | Metrics URL with Copy | met | Seen. [seen] | connect |
| 71 | API key sentence | met | Badge, two sentences, API keys / Create a key. Seen in both fleets. C `OllamaTab_WithAKeyRequired_…`. [seen] | connect |
| 72 | Served models heading and note | met | Models card. Seen. [seen] | connect |
| 73 | "No model is Ready yet…" | met | Split by the lists (AC-07). C `Availability_WithAReadyModel_…`, `Availability_WithNoReadyModel_…`, `Availability_WithNothingCallable_…`. Every demo state has a Ready model. [test only] | connect |
| 74 | Ready list | met | Group Ready, one row style, Copy, no swatch. Seen. C `ServedModels_AreOneTable_…`. [seen] | connect |
| 75 | No-thinking hint | met | Seen. C `VsCodeSnippetListsReadyModels…`. [seen] | connect |
| 76 | "Start when a request names them" | met | Second group. Seen (`runtimes`; finish full with the embedding model and the reranker). C `ClientSettings_OfferAStoppedModel…`, `AFailedModelThatStartsOnRequest_…`. [seen] | connect |
| 77 | "Not callable right now" | met | Third group. Seen. C `ServedModels_ShowTheirRealNodeAndRuntime_…`. [seen] | connect |
| 78 | "Model in the snippets" select | met | Label and hint at every width; chat, embeddings or reranker in each option. Seen (connect; finish full). C `SnippetModel_IsChosenByTheUser_…`, `AnEmbeddingModel_IsNamedWithItsPath_…`. [seen] | connect |
| 79 | Placeholder when nothing is callable | met | C `Availability_WithNothingCallable_…`, `ShowsEmptyStateWhenNoModelsAreReady`. [test only] | connect |
| 80 | Steps above the snippet | met | Seen. C `OllamaTab_GivesTheAddressWithoutV1_…`. [seen] | connect |
| 81 | Client tabs, `?client=` | met | Seen. C `EverySnippet_IsInItsOwnTab_…`, `ClientTab_IsReadFromTheUrl_…`. [seen] | connect |
| 82 | VS Code steps, entry, token-limit note | met | Embedding model and reranker left out with a line. Seen (connect; finish full). C `VsCodeSnippetListsReadyModels…`, `AnEmbeddingModel_IsLeftOutOfTheVsCodeEntry_…`. [seen] | connect |
| 83 | Cline / Roo Code | met | Chat-only notice for an embedding model or a reranker. Seen. C `AnEmbeddingModel_InTheSnippets_…`. [seen] | connect |
| 84 | Continue | met | Same notice. Seen. C `AnEmbeddingModel_InTheSnippets_…`. [seen] | connect |
| 85 | Ollama settings and hint | met | In both key states; an embedding model keeps the settings with a notice. Seen. C `OllamaTab_…`. [seen] | connect |
| 86 | curl (always /chat/completions) | met | Chat, `/v1/embeddings` with `input`, `/v1/rerank` with query and documents. Seen (connect; finish full). C `AnEmbeddingModel_InTheSnippets_…`, `AReranker_InTheSnippets_…`. [seen] | connect |
| 87 | Copy feedback | met | "Copied" for 2 s; a refused copy printed. Seen (refusal forced in the page). C `ARefusedCopy_…`, `AWorkingCopy_…`, M `ARefusedCopy_…`. [seen] | connect |
| 88 | MCP Endpoint panel | met | Seen. M `ThePlainHttpWarning_…`. [seen] | connect |
| 89 | MCP Key and scope | met | Seen. [seen] | connect |
| 90 | Your keys with MCP access / none | met | Seen with one key (`access`) and none (calm). M `KeyPanel_…`, `WithNoMcpKey_…`. [seen] | connect |
| 91 | Ask your agent | met | Fourth client tab, prompt unchanged. Seen. M `CopyPrompt_…`. [seen] | connect |
| 92 | Client tabs `?mcp-client=` | met | Seen. M `ClientTabs_FillInThisAddress_…`. [seen] | connect |
| 93 | Environment variable snippet | met | One snippet per shell, the shell chosen once. Seen. M `TheEnvironmentVariable_…`. [seen] | connect |
| 94 | Codex | met | Seen. M `ClientTabs_FillInThisAddress_…`. [seen] | connect |
| 95 | Claude Code | met | Seen. M `ClientTabs_FillInThisAddress_…`. [seen] | connect |
| 96 | Claude Desktop private path | met | Seen. M `ClaudeDesktop_AsksWhichNetworkFirst_…`, `DesktopBridge_…`. [seen] | connect |
| 97 | Claude Desktop public path | met | Seen. M `ClaudeDesktop_…`. [seen] | connect |
| 98 | Plain HTTP warning | met | Footer of the Endpoint card. Seen. M `ThePlainHttpWarning_…`. [seen] | connect |
| 99 | Tools count and note | met | Seen. M `TheTwoParts_…`. [seen] | connect |
| 100 | Tools table | met | Risk column, search, six filters, pager. Seen. M `ListsEveryTool_…`, `TheToolsTable_…`. [seen] | connect |
| 101 | Argument note and long-work note | met | Seen. M `ListsEveryTool_…`. [seen] | connect |
| 102 | API keys intro; "shown once" | met | Scopes card; "shown once" in the table footer. Seen. A `EmptyState_…`. [seen] | keys |
| 103 | Page error callout (revoked key; active again) | met | A `ARefusedScopeChange_…`, `ARevokeOfAKeyRevokedMeanwhile_…` (finish); "active again" read in the code. Needs two admins at once. [test only] | keys, finish |
| 104 | "n active of m", Add key | met | Stamp "3 active · 2 revoked · times in UTC". Seen (`access`). A `ThePageIsRebuilt_…`. [seen] | keys |
| 105 | Empty state | met | Seen (calm). A `EmptyState_WhenNoKeysExist_…`. [seen] | keys |
| 106 | Keys table, pager | met | Active first, revoked under a group row with the date; UTC columns. Seen. A `Table_ListsActiveKeysFirst_…`. [seen] | keys |
| 107 | Edit scopes dialog | met | What the client loses, Save off with its reason. Seen. A `EditScopes_…`. [seen] | keys |
| 108 | Revoke dialog | met | Plus the last use; toast with the revoked time. Seen. A `RevokeDialog_…`, `RevokeConfirmButton_…`. [seen] | keys |
| 109 | Delete (revoked only) and its dialog | met | Seen. A `ActiveKey_HasNoDeleteAction`, `DeleteConfirmButton_…`. [seen] | keys |
| 110 | Add key dialog | met | Errors under the field, Create off with its reason, gate warning. Seen. A `NoScope_…`, `ADuplicateName_…`, `TheFirstInferenceOrMetricsKey_…`. [seen] | keys |
| 111 | Key created | met | Stays until ticked; Esc and a click outside keep it. Seen. A `CreatingAKey_…`, `Esc_DoesNotCloseTheNewKey_…`. [seen] | keys |
| 112 | Tokens intro | met | Card note, table footer, "Where a token is picked". Seen. [seen] | keys |
| 113 | "n saved", Add token | met | Seen. T `Save_…`. [seen] | keys |
| 114 | Empty state | met | Seen (calm). [seen] | keys |
| 115 | Tokens table (Name, hint, Updated, Edit, Delete) | met | Plus Used by; Updated in UTC. Seen. T `UsedBy_…`, U. [seen] | keys |
| 116 | Token form dialog | met | A new token needs a value; a refused save keeps what was typed. Seen. T `ANewTokenNeedsAValue`, `ARefusedSave_…`, `DeletedMeanwhile_…`. [seen] | keys |
| 117 | Delete token dialog | met | The facts and what depends on the token. Seen. T `UsedBy_…`. [seen] | keys |
| 118 | Focus after the dialog | met | The edited row's Edit button; the new row after Add. Seen. T `Save_…`, `Edit_…`. [seen] | keys |
| 119 | TokenPicker | met | Same select, reload on focus, Tokens in the same tab. Seen on Add model (keys) and Restore (finish, full). T `TokenPicker_…`. [seen] | keys, backup |
| 120 | Pager | met | Backups files, Restore's files, models and progress, API keys, Releases, MCP tools: range, rows per page, previous and next, in the address. Seen (each package). BP `BackupFiles_ArePaged_…`, `PagerTests.ApiKeys_ArePaged`, RL `TheListIsPaged_…`, M `TheToolsTable_…`. [seen] | backup, keys, update, connect |

## Findings: `_src/findings/60-ops-access.tsv`

| # | Row | State | How checked | Package |
|---|---|---|---|---|
| 1 | OP-01 Back up now off with its reason; Backing up… | met | Seen (`backups`; finish). BP `BackUpNow_…`. [seen] | backup |
| 2 | OP-02 The destination stated once | met | Figure Stored on; the card edits it. Seen. [seen] | backup |
| 3 | OP-03 One primary; Download a copy… a dialog | met | Seen. [seen] | backup |
| 4 | OP-04 Restore… on with any part ticked | met | RP `NoModelAndAPart_…`. [test only] | backup |
| 5 | OP-05 Every listed file has Restore… | met | Seen (`restore?file=`; finish full). RP `AFileOnTheController_…`. [seen] | backup |
| 6 | OP-06 Locked file, passphrase kept, Choose another file | met | RP `GoingBack_…`. [test only] | backup |
| 7 | OP-07 Each Setup item links its setting and docs page | met | Seen (the docs link opens the docs site's home, see `finish.md` section 6). BP `Backups_WithoutAScheduledPassphrase_…`. [seen] | backup |
| 8 | OP-08 Running build first figure; paged list with notes | met | Seen (`releases`). RL `TheListIsPaged_…`. [seen] | update |
| 9 | OP-09 Short and missing commit ids | met | RL `ACommitIdOfAnyLength_…`. [test only] | update |
| 10 | AC-01 New key stays until "I have copied it" | met | Seen. A `CreatingAKey_…`, `Esc_…`. [seen] | keys |
| 11 | AC-02 Active first, revoked with the date | met | Seen. S `RevokeAsync_StoresWhenTheKeyWasRevoked_…`, A `Table_…`. [seen] | keys |
| 12 | AC-03 A refused save keeps the form | met | Seen (Deleted meanwhile). T `ARefusedSave_…`, `DeletedMeanwhile_…`. [seen] | keys |
| 13 | AC-04 Where a token is used; what depends on it | met | Models, the Almanac pairing, and the running downloads, moves and restores that recorded the token's name (D4), each with what happens to it; one without a name (started before D4, or a raw token through the API or MCP) is not listed. Seen (full: "Restore job" under huggingface, in Used by and in Delete). T `UsedBy_…` (both), U, `RemoteServicesTests.Download_WithASavedToken_…`, `MoveTests.Move_WithASavedToken_…`, `RestoreJobServiceTests.ASavedToken_…`. [seen] | keys, D4 |
| 14 | AC-05 Focus returns to the edited row | met | Seen. T `Save_…`, `Edit_…`. [seen] | keys |
| 15 | AC-06 Model in the snippets at every width | met | Seen at 1366 and 400. C `SnippetModel_…`. [seen] | connect |
| 16 | AC-07 The availability sentence follows the lists | met | C `Availability_…` (three). [test only] | connect |
| 17 | AC-08 One table, three groups, one row style | met | Seen. C `ServedModels_AreOneTable_…`. [seen] | connect |
| 18 | AC-09 One environment snippet per shell | met | Seen. M `TheEnvironmentVariable_…`. [seen] | connect |
| 19 | AC-10 Tools: search, filters, pager, Risk | met | Seen. M `TheToolsTable_…`. [seen] | connect |
| 20 | AC-11 The four Access pages are the sub-menu | met | Seen at 400 (connect, keys). SM `AccessPages_AreRebuilt_…`. [seen] | connect, keys |
| 21 | D-04 An embedding model at /v1/embeddings | met | Seen (connect, models added by hand; finish full with the demo's `fake-embedding` and `fake-reranker`). C `AnEmbeddingModel_…`, `AReranker_…`. [seen] | connect, finish |
| 22 | D-20 A restore with no model | met | RP `NoModelAndAPart_…`. [test only] | backup |
| 23 | D-21 A commit id of any length | met | RL `ACommitIdOfAnyLength_…`. [test only] | update |
| 24 | D-22 "Deleted meanwhile" keeps the form | met | Seen. T `DeletedMeanwhile_…`. [seen] | keys |

## Findings: `_src/findings/00-cross.tsv`

| # | Row | State | How checked | Package |
|---|---|---|---|---|
| 1 | XC-01 Every screen has one place (access, mcp; keys, tokens) | met | Met on the four Access pages and Backups, Restore, Releases: their place in the sub-menu, own titles, the trail. Seen. SM. [seen] | connect, keys Phase 8 (cov-a): every screen: `NavMapTests` and `ShellPartsTests.EveryRoutablePage_IsCoveredByTheTemplatesAbove` (every routable page has a place), `shellwidth.py` on all routes in the full demo state; each phase met it on its own screens. |
| 3 | XC-03 Ask first (restore; also backup, keys, tokens) | met | Delete a file, Disconnect, Save destination, Restore, Cancel restore, Install; Revoke and Delete a key; Delete a token: each asks first. Seen (dialogs), `check.py` opened each and closed it with Esc. BP, RP, RM, A, T tests. [seen] | backup, keys Phase 8 (cov-a): every screen: each phase met it on its screens; `check.py --no-others` opened every dialog of the 88 routes in the full demo state and closed it with Esc, and afterwards the models and nodes were in the states the state set starts with. |
| 4 | XC-04 Every action reports its outcome (backup, keys, access, mcp) | met | Failed Back up now explained; toasts, result lines, refusals in the dialog; a refused copy said. Seen. [seen] | backup, keys, connect Phase 8 (cov-a): every screen: each phase met it on its own screens (phases 1 to 7), and every screen now belongs to one of them. |
| 5 | XC-05 Failure text in one pattern (answer 2) | met | Met for the services of answer 2 and the pages of this phase (see the answers). Seen. [seen] | errors Phase 8 (cov-a): every screen: the two catch-alls left on phase 1 and 2 screens print plain words now (the takeover banner, `FailureText.Of`; the move dialog's Start, `ModelLifecycleWords.Refusal`, which also names an unreachable agent now: before, "The HTTP/2 server reset the stream…" reached the user); tests `TakeoverBannerTests.ATakeoverThatFailsOnTheMasterSaysTheCauseInPlainWordsWithoutTheExceptionsText`, `PlacementEditorTests.MoveDialog_StartWhenTheTargetNoLongerAnswers_SaysSoInPlainWords`, `ModelControlsTests`. Every other exception message a page prints is a product exception's sentence (read in the code, listed in `phase8/cov-a.md`); a text probe of the 88 routes in the full demo state found no exception text. |
| 6 | XC-06 A disabled control has its reason (backup, restore) | met | `check.py` fails a disabled control without its reason: 0 problems in every run (`finish.md` section 4). [browser check] | backup Phase 8 (cov-a): every screen: `check.py --no-others` (no disabled control without a visible reason) 0 problems on the 88 routes in the full demo state. |
| 8 | XC-08 Figures once, lists paged, height measured (releases, mcp) | met | Seen; heights in `finish.md` section 3. RL `TheListIsPaged_…`, M `TheToolsTable_…`. [seen] | update, connect Phase 8 (cov-a): every screen: each figure once in each phase's tests and notes (Settings looked at again in the full state: no figure twice); long lists paged with a stated size (Models, All jobs, Releases, MCP tools: tests of their phases); `check.py` printed the height of all 88 routes at 1366 and 1920 in the full demo state. |
| 9 | XC-09 One set of components (keys, tokens) | met | `c-dlg` dialogs, one field pattern, StateBadge, EmptyState, `c-tbl`, one date format. Seen; `check.py`. [seen] | keys Phase 8 (cov-a): every screen: one set of parts (`UiKit` and every old branch gone, Bootstrap removed: `phase8/parts.md`, `phase8/css.md`); one date form: a text probe of the 88 routes in the full demo state found one other form, an offline node's "last contact 2026-12-23 14:27:35Z", which the pages now say as "23 Dec 14:27" (phase 8 review: `NodeDetail.ReasonText` shortens the stamp; the master's reason keeps main's text for the API and MCP; `NodeDetailC.ReasonText_SaysTheMastersTimeStampInTheConsolesDateForm`, `FleetStatusTests`), beside two kept on purpose (a log line's own time, phase 2 decision 7; node history adds seconds, phase 6). |

## `changes.md` section 7

| Item | State | How checked | Package |
|---|---|---|---|
| 7.1 Backups and Restore two pages; Restore… opens Restore with the file | met | Seen. BP `TheOldRestoreTab_…`, RP `AFileOnTheController_…`. [seen] | backup |
| 7.2 Schedule edited on the page | met | Fields seen (`backups`); the save: B7 `Schedule_*`, `Scheduler_*`, BP `Schedule_IsEditedOnThePage_…` (not pressed in the browser). [seen] | backup |
| 7.3 Restore… and Delete… per file | met | Seen; the delete: B7 `DeleteFile_*`, BP `DeleteFile_*` (the `backups` folder is read-only). [seen] | backup |
| 7.4 A failed Back up now explained | met | Seen (`backups`). BP `AFailedRun_…`. [seen] | backup |
| 7.5 Back up now says why it is off | met | Seen. [seen] | backup |
| 7.6 The destination stated once | met | Seen. [seen] | backup |
| 7.7 One primary; Download a copy… a dialog | met | Seen. [seen] | backup |
| 7.8 SMB password only when it changes | met | B7 `Destination_AnEmptyPassword_…`, BP `Destination_TheSmbPassword_…`. [test only] | backup |
| 7.9 Save, Disconnect, Download say why they are off | met | BP `Destination_WithoutAdminLogin_…`, `Backups_WarnsWithoutPassphrase_…`. [test only] | backup |
| 7.10 Each Setup item links its setting and docs | met | Seen. BP `Backups_WithoutAScheduledPassphrase_…`. [seen] | backup |
| 7.11 Four steps, going back keeps the choices | met | Seen. RP `GoingBack_…`. [seen] | backup |
| 7.12 Step 1 lists the files on the controller | met | Seen. B7 `ReadAsync_…`, RP `AFileOnTheController_…`. [seen] | backup |
| 7.13 Passphrase kept, typed beside the keys line | met | RP `GoingBack_…`. [test only] | backup |
| 7.14 A restore with no model | met | RP `NoModelAndAPart_…`. [test only] | backup |
| 7.15 Each option says what it does; Cancel asks first | met | The Cancel dialog seen (`restoring`). RP `EachOption_…`, `CancelRestore_…`. [seen] | backup |
| 7.16 Fleet recovery and Install say why they are off | met | RP `FleetRecovery_IsOff_…`; RM `ANonEmptyMaster_…`, `ABackupWithoutTheCa_…` (finish). [test only] | backup, finish |
| 7.17 The file-size limit before the upload | met | Seen. RP `AnUploadOver16MiB_…`. [seen] | backup |
| 7.18 The result by outcome; what a cancel or failure left | met | Seen (`restored`). B7 `ACancelledRestore_…`, `Summary_…`; RP `Restore_UploadPreviewConfirm_…`, `CancelRestore_…`. [seen] | backup |
| 7.19 Token picker links Tokens in the same tab | met | Seen (keys on Add model; finish on Restore). T `TokenPicker_…`. [seen] | keys, backup |
| 7.20 Paged list, notes beside it | met | Seen. RL `TheListIsPaged_…`. [seen] | update |
| 7.21 Search; kind in the address | met | Seen. RL `TheKindAndTheSearch_…`. [seen] | update |
| 7.22 A commit id of any length | met | RL `ACommitIdOfAnyLength_…`. [test only] | update |
| 7.23 Which agents run this version | met | Seen. RL `TheAgentsBehind_…`. [seen] | update |
| 7.24 A build not in the notes | met | Seen (`unlisted`). RL `ABuildNotInTheNotes_…`. [seen] | update |
| 7.25 The four Access pages are the sub-menu | met | Seen. SM `AccessPages_AreRebuilt_…`, A, T `ThePageIsRebuilt_…`. [seen] | connect, keys |
| 7.26 Served models one table | met | Seen. [seen] | connect |
| 7.27 Availability sentence follows the lists | met | C `Availability_…`. [test only] | connect |
| 7.28 Embedding model at /v1/embeddings | met | Seen (finish full: `fake-embedding`, `fake-reranker`). C `AnEmbeddingModel_…`. [seen] | connect, finish |
| 7.29 Model in the snippets at every width | met | Seen. [seen] | connect |
| 7.30 A refused copy is said | met | Seen (Connect, MCP; forced refusal). C, M `ARefusedCopy_…`; A `ARefusedCopy_…` (API keys). [seen] | connect, keys |
| 7.31 New key stays until ticked | met | Seen. A `CreatingAKey_…`. [seen] | keys |
| 7.32 Active first, revoked with its date | met | Seen. No backend change (`ApiKeyRecord.RevokedAt`). S. [seen] | keys |
| 7.33 Created and Last used in UTC | met | Seen. A `Table_…`, `ShortDateUtc_…`. [seen] | keys |
| 7.34 Edit scopes says what the client loses | met | Seen. A `EditScopes_…`. [seen] | keys |
| 7.35 Form errors under their field | met | Seen. A `NoScope_…`, `ADuplicateName_…`. [seen] | keys |
| 7.36 A refused change names the key, cause, next step | met | A `ARefusedScopeChange_…`, `ARevokeOfAKeyRevokedMeanwhile_…` (finish). [test only] | keys, finish |
| 7.37 Where a token is used; what depends on it | met | As AC-04. Backend: `ContainerCredentials.UsesOf`; the token's name on `AgentOperationReference.TokenName` (downloads), `MoveDetails.TokenName`, `RestoreJobSnapshot.TokenName`. Seen. [seen] | keys, D4 |
| 7.38 A refused save keeps name and value | met | T `ARefusedSave_…`. [test only] | keys |
| 7.39 A new token needs a value | met | T `ANewTokenNeedsAValue`. [test only] | keys |
| 7.40 Focus returns to the edited row | met | Seen. T `Save_…`, `Edit_…`. [seen] | keys |
| 7.41 Deleted meanwhile: Save as a new token | met | Seen. T `DeletedMeanwhile_…`. [seen] | keys |
| 7.42 Updated in UTC | met | Seen. T `ThePageIsRebuilt_…`. [seen] | keys |
| 7.43 MCP: Setup and Tools in the head, in the address | met | Seen. M `TheTwoParts_…`. [seen] | connect |
| 7.44 One environment snippet per shell | met | Seen. [seen] | connect |
| 7.45 Tools: search, filters, pager, Risk | met | Seen. [seen] | connect |
| 7.46 Ask your agent is the fourth tab | met | Seen. [seen] | connect |
| 7.47 Claude Desktop asks which network first | met | Seen. [seen] | connect |
| 7.48 No MCP key said in the card head | met | Seen (calm). M `WithNoMcpKey_…`. [seen] | connect |

## `missed.md` section 7

| Item | State | How checked | Package |
|---|---|---|---|
| 1 Confirm is a dialog; progress and result one pane | met | Seen. [seen] | backup |
| 2 Edit scopes: what the client loses, why Save is off | met | Seen. A `EditScopes_…`. [seen] | keys |
| 3 Fleet recovery replaces the import steps | met | RM `RestoreTab_RecoveryMode_…`. [test only] | backup |
| 4 The VS Code entry has D-04's fault too | met | Seen (finish full). C `AnEmbeddingModel_IsLeftOutOfTheVsCodeEntry_…`. [seen] | connect |
| 5 A Failed model that starts on request | met | Settled by reading the gateway: callable. C `AFailedModelThatStartsOnRequest_…`. [test only] | connect |
| 6 Esc clears the key like the backdrop | met | Seen. A `Esc_…`. [seen] | keys |
| 7 Dates in local time without a zone | met | UTC, said in the column heads. Seen. [seen] | keys |
| 8 Restore button counts models only | met | RP `NoModelAndAPart_…`. [test only] | backup |
| 9 Install's two reasons | met | One reason per cause; no CA is said at the preview (step 1). RM `ANonEmptyMaster_…`, `ABackupWithoutTheCa_…` (finish). [test only] | backup, finish |
| 10 The 16 MiB limit | met | Seen. RP `AnUploadOver16MiB_…`. [seen] | backup |
| 11 Two passphrase messages | met | Locked (Unlock box) and Wrong. RP `GoingBack_…`, `Restore_UploadPreviewConfirm_…`. [test only] | backup |
| 12 The words a restore uses | met | Seen (`restoring`, `restored`). [seen] | backup |
| 13 Refusals when a restore or install starts | met | In the open dialog. RP `Restore_WithServicesList_…`, RM. [test only] | backup |
| 14 Defaults of the restore options | met | RP `AModelAlreadyHere_IsReplacedByDefault_…` (finish), `EachOption_…`. [test only] | backup, finish |
| 15 What the VS Code entry holds | met | Seen. C `VsCodeSnippetListsReadyModels…`. [seen] | connect |
| 16 Ollama sets OLLAMA_HOST, its hint | met | Seen. [seen] | connect |
| 17 The key gate has two endpoints | met | Seen (calm). A `TheFirstInferenceOrMetricsKey_…`. [seen] | keys |
| 18 The messages behind the keys error callout | met | First two seen; the last two A `ARefusedScopeChange_…`, `ARevokeOfAKeyRevokedMeanwhile_…`. [seen] | keys |
| 19 Save scopes off without a reason | met | Seen. [seen] | keys |
| 20 "…was deleted meanwhile." | met | Seen. T `DeletedMeanwhile_…`. [seen] | keys |
| 21 A form stores the token by id; the picker reloads | met | Said on the Tokens card. Seen. [seen] | keys |
| 22 MCP facts with numbers | met | The catalog's numbers (30 tools, 4 destructive). Seen. M `Catalog_…`. [seen] | connect |
| 23 The plain-HTTP warning always printed | met | Seen. [seen] | connect |
| 24 A release's commit cut; "No changes recorded." | met | RL `ACommitIdOfAnyLength_…`. [test only] | update |
| Not verified 1: B's "API paused" banner | met | No such state in `Backup.razor`, `Restore.razor` or `RestoreJobService`; nothing drawn. [code only] | backup |
| Not verified 2: a Failed model that starts on request | met | As item 5. [test only] | connect |
| Not verified 3: the embedding kind | met | `PoolingDetection.Detect` through `ModelPlace.Pooling`. Seen. C `ModelPlaces_ReadTheKindOfEachModel_…`. [seen] | connect |
| Not verified 4: restore notes and error as written | met | Notes are the service's sentences, printed through `FailureText.Show`. Seen (`restoring`). RP `ARestoreThatStops…` (finish). [seen] | backup |
| Not verified 5: the Back up tab read at anchors | met | Read to its end before the split (backup); its functions are rows 1 to 29. [code only] | backup |
| Not verified 6: Used by and the revoked date | met | `ApiKeyRecord.RevokedAt`; Used by from the definitions. S, U. [test only] | keys |
