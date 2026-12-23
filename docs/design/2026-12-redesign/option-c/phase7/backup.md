# Phase 7, package backup (wave 2): Backups and Restore, two pages of Operate

Branch `redesign/c-phase7-backup`, worktree `work/c-p7-backup`, preview port 8092. changes.md 7.1 to 7.19, missed.md
section 7 items 1, 3, 8 to 14, cov rows 1 to 56 and the TokenPicker and Pager rows of `_src/cov/60-ops-access.tsv`, OP-01 to
OP-07, D-20, XC-03, XC-04, XC-06 (backup.html and restore.html).

## 1. What the package is and its state

Done. `/backup` is Backups and `/restore` is Restore, both option C pages (`<CPage>`, `[RebuiltPage]`). The old
`Pages/Backup.razor` (2,156 lines, two tabs) is split:

| File | What |
|---|---|
| `Pages/Backup.razor` (+ `.razor.css`) | Backups markup; its `@code` holds only the Setup items (Razor templates) |
| `Pages/Backup.razor.cs` | figures, Back up now, schedule form, files, Delete, Download a copy |
| `Pages/Backup.Destination.cs` | the destination form, Test, Save, Disconnect, the Setup look |
| `Pages/Restore.razor` (+ `.razor.css`) | the step bar and the panes: File, Preview, Choose, Run; fleet Preview and Install |
| `Pages/Restore.razor.cs` | state, the file (listed or uploaded), preview and Unlock, start, cancel, fleet install |
| `Pages/Restore.Plan.cs` | the step summaries, the parts and their effects, the plan lines, the cancel lines, the looks |
| `Pages/BackupPages.cs` | shared: the controller's node name, the docs links, the Backups address that fills the destination form, file sizes |

Backend changes (each with unit tests in `tests/.../Recovery/BackupPhase7Tests.cs`):

- **7.2 schedule edited on the page:** `Recovery/BackupScheduleSettings.cs` (new). Configuration (`MirbadLLM:Backup`) is the
  default; a save is kept in `{DataPath}/backup-schedule.json` like the other settings edited in the portal
  (`agent-updates.json`, `backup-destination.json`); the scheduled passphrase is encrypted with ASP.NET Data Protection
  (purpose `MirbadLLM.BackupSchedule.Passphrase.v1`), never logged (the change record's `ToString` hides it). It implements
  `IOptions<BackupOptions>` and is what `BackupService` and `BackupScheduler` read (DI in
  `BackupServiceCollectionExtensions`). `BackupScheduler.SaveScheduleAsync(change, user, actor)` saves, writes the audit line
  `backup.schedule` (what changed; the passphrase only as set, changed, removed or unchanged) and wakes the daily loop, which
  reads the time on every turn (after storing its sleep, so a save is never missed). Editable: time, keep, name in files, CA,
  passphrase (set, keep, remove). A master without a file (every master before this phase) runs on configuration; a damaged
  file, or a passphrase the Data Protection keys can no longer decrypt, falls back to configuration with a warning in the log
  and a failure callout on Backups (`BackupScheduleSettings.ReadProblem`). The card's footer says "Set on this page" or "From
  configuration"; "Use configuration again…" (`UseConfigurationAsync`) deletes the saved file, audited.
  **Admin login (fix round, D2):** saving the schedule, Use configuration again and deleting a file need the fresh admin
  login, through the same `RequireAdmin` as Save destination; without it Save schedule is off with "Needs the admin login",
  and the confirm of the two dialogs says the same. Each row's Delete… is off too and points (aria-describedby) to one
  reason in the files table's footer, "Delete needs the admin login" (`ActionButton.ReasonShownAt`).
- **7.3 delete a backup file:** `BackupDirectory.Delete(name)` (only through `Resolve`: a bare backup file name inside the
  folder) and `BackupScheduler.DeleteFileAsync(name, user, actor)` (under the run lock, so never during a write or prune),
  with an audit line `backup.delete` (new `AuditActions.BackupDelete`; succeeded, refused for no such file, failed with the
  exception type). The page asks first; nothing on load. The actor is the signed-in caller (never `api:unknown`).
- **7.8 SMB password only when it changes:** `BackupDestinationManager` fills an empty SMB password with the kept one
  (`BackupDestinationSecretStore`) when the request names the same server, share and user, for Test and Save; any other
  share needs it typed (the host agent asks for it). The page asks `HasKeptPassword(request)` (yes or no, the same
  `KeptPassword` rule) and never loads the password.
- **7.12 a listed file for a restore:** `BackupDirectory.ReadAsync(name)`: the same `Resolve` check and the 16 MiB limit as
  an upload (read through a stream capped at the limit + 1 byte; a link or reparse point is refused), then the same
  `BackupService.Parse`. The development seed's restore uses it too.
- **7.18 summary by outcome:** `RestoreJobSnapshot.Written` (the definitions the job wrote, in order; an `init` property,
  so a snapshot built without it reads as "none written") and `Recovery/RestoreSummary.cs`: `Word(state)` (the product's
  words, used by the page's table), `ByOutcome(job)` ("6 models: 2 ready, 1 started, 1 skipped, 1 unplaced, 1 failed."),
  `LeftInPlace(job)` for a cancelled or failed job, from its rows and `Written` only.

Outside my files, each small (section 5 lists them): `Layout/NavMap.cs` (one route), `Ui/ObjectLinks.cs` (Restore,
RestoreFile), `MasterHosting.cs` (recovery mode serves and opens `/restore`), `MirbadLLM.Core/Audit.cs` (one action),
`tools/ui-check/keys.py` (its tab check opened `/backup`), `.gitignore` and `deploy/demo/backups/fleet.json` (the demo's
backup file was never committed, section 5).

## 2. What another package may call or rely on

- `ObjectLinks.Restore` = `"restore"`; `ObjectLinks.RestoreFile(name)` = `"restore?file=<escaped name>"` (a file of the
  backup folder chosen in step 1). `/backup?tab=restore` is sent to `/restore` (replace). NavMap: `/restore` is Operate ›
  Restore; `/backup` Operate › Backups.
- `/restore?step=1..4` opens that step (the checks use it; a step with nothing yet says what comes first).
- `BackupPages.DestinationPrefill(info)`: `backup?dest=smb&server=…&share=…&sub=…&user=…&domain=…&version=…#dest` fills the
  destination form (never a password).
- Recovery mode: the gate serves `/restore` and `/backup`, and redirects other pages to `/restore`.
- **Token picker (contract 3):** Restore mounts `<TokenPicker Id="restore-hf-token" TestId="restore-hf-token"
  DescribedBy="restore-hf-token-hint" @bind-Value="_hfTokenId" />` unchanged. I expect from the keys package: option C look
  inside `CPage` (today it draws Bootstrap's `form-select`), and "Add a token" opening Tokens in the same tab (7.19).
- `data-testid`s kept where the element still exists (backup-now, last-run, schedule-facts, destination-*, backup-files,
  backup-file-{name}, backup-files-pager, backup-files-empty, backup-passphrase(-confirm), passphrase-meter/-strength/-mismatch,
  no-passphrase-warning, download-backup, download-error, download-ready, download-link, setup-checklist and its item ids,
  restore-steps, restore-form, restore-mode(-import/-fleet), restore-file, restore-passphrase, restore-hf-token,
  preview-restore, restore-error, restore-preview, preview-*, select-all, select-{id}, change/placement/target/checkpoint/
  autostart-{id}, group-target-{node}, existing-mode/-replace/-skip, import-keys, import-services, start-running,
  apply-node-settings, import-history, apply-destination, restore-button, restore-dialog, confirm-restore, restore-plan,
  fleet-*, restore-progress, restore-job-state, restore-notes, restore-progress-table, restore-row-{id}, cancel-restore,
  new-restore). New: open-download, download-dialog, schedule-* , delete-{name}, delete-file-dialog/-confirm,
  restore-{name} (a file's Restore…), backup-failed, restore-step-{file|preview|choose|run|install}, restore-go-choose,
  restore-unlock, restore-passphrase-again, pick-{name}, part-{key}, restore-summary, restore-left, restore-ended,
  cancel-restore-dialog/-confirm, fleet-go-install, fleet-no-ca. Refusals inside dialogs are the ConfirmDialog's
  `{TestId}-refusal` (restore-dialog-refusal, fleet-dialog-refusal, destination-save-dialog-refusal,
  delete-file-dialog-refusal); `restore-confirm-error`, `fleet-confirm-error`, `destination-save-error` are gone with them.

## 3. Decisions and differences from the design

1. **Restore while a restore runs:** the preview works (read-only); Restore… is off with "A restore is running: wait for
   it, or cancel it in step 4." A running or unfinished job opens the page on step 4. Steps 1 to 3 keep what was chosen
   after a start; "Restore another file" clears the job and everything chosen.
2. **Steps are buttons with `aria-current="step"`**, not tabs (one pane is drawn at a time). A step with nothing yet shows
   an empty state with the step to go to, so no step button is ever disabled.
3. **Files table: no Secrets column.** The product would have to read every file to know; the design draws it, changes.md
   does not name it. The figure "Secrets in files" says it for scheduled files.
4. **Docs links** go to the docs site home (`https://mirbadllm.vektragrid.com/docs/`, as Help does) with the page named in
   the link ("Docs: backup-and-restore.md"): the site's page addresses were not checked. One line in `BackupPages.DocsLink`
   (marked `shortcut:`) changes them all.
5. **Files kept** pages 5 rows by default (sizes 5, 10, 25, All); the design's "Fit the window" choice does not exist in
   `Pager`. Restore's models table 5, progress 10.
6. **Failed run callout** names the cause (through `FailureText.Show`), the newest good file and the next run; "Try again"
   shows only when Back up now can run (its reason is in the page head otherwise). The design's "share not mounted" sample
   is the demo's read-only folder here.
7. **Stored on** is the only place the destination is named; the destination card's note says where it is mounted and the
   space (OP-02). The old "Checking where backups go…" is the card's busy state.
8. **Disconnect the share…** shows whenever a share is configured (the old page showed it only after choosing Local disk).
9. **A file's size** is in KiB under 1 MiB (`BackupPages.FileSize`): the demo's files read "2.5 KiB", not "0.0 MiB".
10. **Restore with no model (D-20):** "Start the models that were running" does not count as a part alone (it acts only on
    ticked models); every other part does.
11. **Parts** show only when the file holds them; a file with none says so. Each says what it does in numbers from the
    preview. The design's ticks for parts a file lacks are not drawn.
12. **Unlock** in step 2 previews the same file again with the passphrase; ticks, targets and options of step 3 are kept,
    and the keys become ticked when they were not available before.
13. **Group targets** ("From old-pc: …") are in the models card's tool row, not its footer: with three unmatched backup
    nodes the footer did not fit.
14. **Restore's audit actor** stays `system:restore` as before (the page passes no actor).
15. **Recovery mode** now redirects to `/restore` (it redirected to `/backup`, whose tab opened on Restore).
16. Words follow the product where the design differs: "Finished" for a completed job, "Manual copy needed", the
    refusals' own sentences, "Re-pair it with join --rekey after the restart".

## 4. Coverage (rows of `_src/cov/60-ops-access.tsv`, findings, changes.md 7, missed.md 7)

"Seen" = seen in the browser at 1366 dark on port 8092 (states named); tests are in `Web/BackupPageTests.cs` (BP),
`Web/RestorePageTests.cs` (RP), `Recovery/RestoreModesTests.cs` (RM), `Recovery/BackupPhase7Tests.cs` (B7).

| Row / item | State | How checked |
|---|---|---|
| cov 1 Page header and subtitle | met | Title Backups / Restore; facts in figures and Setup. Seen |
| cov 2 Tabs Back up / Restore | met | two pages; `/backup?tab=restore` → `/restore` (BP TheOldRestoreTab_SendsTheReaderToRestore, NavMapTests, ShellMarkupTests BackupsAndRestore_AreRebuilt) |
| cov 3 Schedule heading On / Needs setup / Off | met | Schedule badge; seen Needs setup (backups); BP Backups_WithoutADirectory (Off), ScheduledBackups_List… (On) |
| cov 4 Back up now (primary, off with reason, Backing up…) | met | seen off with reason (backups); BP BackUpNow_WritesAFile… |
| cov 5 Back up now failure | met | callout seen (backups); BP AFailedRun_IsExplained…; unexpected exception → toast (read in code) |
| cov 6 Last run | met | figure Last run; scenario notice in the files footer; seen; BP |
| cov 7 Result badge | met | merged into Last run (tone + word). Seen |
| cov 8 Next run | met | figure Next run. Seen |
| cov 9 Keeps the newest N | met | figure Files kept "3 of 14", Keep newest field. Seen |
| cov 10 Setup heading and count | met | Setup card state and note. Seen; BP |
| cov 11 Setup items, level, fix, details, links | met | system message shown open (not repeated when it is the failed run's text), setting link and docs link per item. Seen; BP |
| cov 12 Writes to | met | figure Stored on. Seen |
| cov 13 Schedule Daily at (+ invalid note) | met | Schedule card fields with Save schedule; an invalid configured value: Next run figure says "is not HH:mm: 03:00 is used" (read in code). BP Schedule_IsEditedOnThePage…, B7 |
| cov 14 Effective destination; Checking… | met | card note; busy card while loading (read in code, not seen: it is quick) |
| cov 15 Destination badge | met | Local disk seen; Connected, Not mounted in BP |
| cov 16 Kind choice with help | met | segmented choice in the card header with help (BP Destination_ShowsTheFieldsOfEachKind); not seen: the demo has no host agent |
| cov 17 Local note | met | BP |
| cov 18 Disconnect + dialog | met | BP Destination_Disconnect_AsksFirst… |
| cov 19 SMB fields | met | BP; Password "Saved", empty keeps it (BP Destination_TheSmbPassword…) |
| cov 20 NFS fields | met | BP; Test/Save off with "Server and Export path are empty" |
| cov 21 Test connection, result | met | result beside the button (BP Destination_TestConnection…) |
| cov 22 Save destination + dialog, error in place | met | BP Destination_Save_UsesTheSession… (refusal in the dialog) |
| cov 23 Admin-login hint | met | Save and Disconnect off with "Needs the admin login", hint with docs link; Test still works (BP Destination_WithoutAdminLogin…) |
| cov 24 Host agent missing | met | Local disk card with the command and docs; Setup item Optional. Seen (the demo has no host agent) |
| cov 25 Backup files table, pager | partly | Created (UTC), Size, Download, Restore…, Delete…, pager. No Secrets column (decision 3). Seen; BP |
| cov 26 Files empty state | met | BP Backups_WithoutADirectory; next run and Download a copy offered (read in code for the "yet" text) |
| cov 27 Download: passphrase, meter, confirm, mismatch | met | dialog; BP Backups_WarnsWithoutPassphrase…; seen the dialog |
| cov 28 Download: no-passphrase warning, hint | met | seen; BP |
| cov 29 Download: Preparing…, error, ready / link | met | BP Download_IssuesAOneTimeToken…; error and link read in code |
| cov 30 Restore step list | met | step bar File, Preview, Choose, Run; buttons; values kept (RP GoingBack_Keeps…). Seen |
| cov 31 Configuration import / Fleet recovery and hint | met | option cards; fleet off with its reason, setting and docs (RP FleetRecovery_IsOff…); recovery mode RM |
| cov 32 Nothing changes yet | met | Restore settings note. Seen |
| cov 33 File picker (.json, 16 MiB) | met | listed files + upload; limit in the card head. Seen; RP AFileOnTheController…, AnUploadOver16MiB… |
| cov 34 File read errors | met | beside the upload / in the error callout (RP Restore_UploadPreviewConfirm… wrong passphrase; too large) |
| cov 35 Passphrase kept | met | kept until the page is left; typed beside the keys line (RP GoingBack_…) |
| cov 36 HF token picker | met | `TokenPicker` mounted with its link; look: keys package (section 5). Seen |
| cov 37 Preview restore, Reading…, error | met | primary of step 1, off "Choose a file first." (RP). Seen |
| cov 38 Step 2 facts + Use these settings | met | card What this backup holds; link to Backups with the share's settings (RP UseTheseSettings…, BP Destination_IsFilledFromTheAddress…). Seen |
| cov 39 Choose another file | met | back to step 1 with everything kept (RP) |
| cov 40 Models table | met | Models card; "Compared with this master"; new and changed first; 5 per page. Seen; RP ModelsOfThePreview_ArePaged… |
| cov 41 Per unmatched node group target | met | tool row of the Models card (decision 13). Seen; RM |
| cov 42 Nodes table, guidance | met | card Nodes in the backup, guidance in its footer. Seen |
| cov 43 Existing models option | met | Replace / Keep segmented, default Replace. Seen |
| cov 44 Options | met | Other parts, each with its effect (RP EachOption_SaysWhatItDoes…) |
| cov 45 Restore N models (off with 0) | met | on with a part and no model, off only when nothing is ticked (RP NoModelAndAPart…) |
| cov 46 Restore dialog, refusals in place | met | RP Restore_WithServicesList… (sign-in refusal in the dialog); seen the dialog |
| cov 47 Fleet preview facts | met | RM RestoreTab_RecoveryMode…; not seen (the demo has no recovery mode with these states) |
| cov 48 Fleet nodes table | met | RM |
| cov 49 Not empty callout | met | step 3 callout + "Before you install"; read in code / RM covers the empty case only |
| cov 50 Install (off when not empty or no CA) | met | one reason per cause (`InstallOff`); read in code; RM checks no reason when it can run |
| cov 51 Fleet dialog, tick, refusals | met | Install off until ticked with its reason; refusal in the dialog (RM) |
| cov 52 Fleet installed | met | RM; links to Nodes and Overview |
| cov 53 Step 3 progress state, error, notes | met | Progress card badge and start; error and what stays in a callout; notes as the Result list. Seen running (restoring) and finished (restored); RP CancelRestore_AsksFirst… |
| cov 54 Progress table | met | product words (RestoreSummary.Word). Seen |
| cov 55 Cancel restore (no confirmation) | met | asks first, says what stops and stays (RP; seen the dialog in restoring) |
| cov 56 Go to the Dashboard, Restore another file | met | Go to Overview, Models, Restore another file. Seen finished |
| cov 119 TokenPicker | partly (mine: mounted) | the picker itself is the keys package's |
| cov 120 Pager | met (mine) | files, Restore's files, models, progress: range, rows per page, next/previous, kept in the address (BP BackupFiles_ArePaged…) |
| OP-01 | met | seen; BP |
| OP-02 | met | seen; BP Destination_Save… |
| OP-03 | met | one primary; Download a copy… dialog. Seen |
| OP-04 / D-20 | met | RP NoModelAndAPart… |
| OP-05 | met | Restore… per file → step 1 with it chosen. RP AFileOnTheController…; seen (restore?file=) |
| OP-06 | met | RP GoingBack_… |
| OP-07 | met | BP Backups_WithoutAScheduledPassphrase_…_LinksTheSettingAndItsDocs; seen (docs link = docs home, decision 4) |
| XC-03 (backup, restore) | met | Delete, Disconnect, Save destination, Restore, Cancel restore, Install ask first; tests above |
| XC-04 (backup) | met | failed Back up now explained; every action reports (toast, result line, refusal in the dialog) |
| XC-06 (backup, restore) | met | every off control has its reason; check.py 0 problems |
| changes 7.1 | met | above (cov 2, OP-05) |
| 7.2 | met | backend B7 Schedule_*, Scheduler_*; page BP Schedule_* |
| 7.3 | met | backend B7 DeleteFile_*; page BP DeleteFile_* |
| 7.4 | met | cov 5 |
| 7.5 | met | OP-01 |
| 7.6 | met | OP-02 |
| 7.7 | met | OP-03 |
| 7.8 | met | backend B7 Destination_AnEmptyPassword…; page BP Destination_TheSmbPassword… |
| 7.9 | met | Save, Disconnect (login), Download (too short, differ) off with reasons; BP |
| 7.10 | met | OP-07 |
| 7.11 | met | cov 30, 39 |
| 7.12 | met | backend B7 ReadAsync_…; page RP |
| 7.13 | met | OP-06 |
| 7.14 | met | D-20 |
| 7.15 | met | cov 44, 55 |
| 7.16 | met | cov 31, 50 |
| 7.17 | met | cov 33 |
| 7.18 | met | backend B7 ACancelledRestore…, Summary_…; page RP Restore_UploadPreviewConfirm… (finished), CancelRestore… (cancelled) |
| 7.19 | partly (mine: mounted) | the link's tab and the picker's look are the keys package's |
| missed 1 | met | dialog from step 3; progress and result one pane |
| missed 3 | met | fleet recovery replaces the import steps (RM) |
| missed 8 | met | D-20 |
| missed 9 | met | `InstallOff` one reason per cause; callouts per cause (read in code) |
| missed 10 | met | 7.17 |
| missed 11 | met | Locked (Unlock box) and Wrong (under the box) (RP GoingBack_…) |
| missed 12 | met | `RestoreSummary.Word`, placement words. Seen |
| missed 13 | met | refusals in the open dialog (RP, RM) |
| missed 14 | met | Replace is the default; ticks from what the file holds (read in code; RP) |
| Not verified: API paused banner | — | not in the product; not drawn |
| Not verified: restore notes and error printed as written | met | read the service: notes are its own sentences, printed through `FailureText.Show` |
| Not verified: the Back up tab read at anchors | met | read to its end before the split |

States the demo cannot show (bUnit only): a share configured (Connected / Not mounted / Disconnect), the schedule saved
(the demo master has a data folder, so it can be; not pressed in the browser), Delete succeeding (the `backups` folder is
read-only; Delete there answers with the refusal in the dialog), fleet recovery, a failed restore.

## 5. For the lead

- **Routes to move to `rebuilt`:** `/backup`, `/restore`; state addresses `restore?step=1`, `restore?step=2`,
  `restore?step=3` (step 4 is `/restore` with a job). I did not edit `routes.json`: `check.py --only` checks them as rebuilt.
- **Checks run** (port 8092, `check.py --no-others --only backup,restore,restore?step=1,restore?step=2,restore?step=3,models`):
  `DEMO_STATES=backups,restoring`: 0 problems (backup, restore, models); contrast 838 text nodes, 0 under the floor;
  keys.py 186 of 186 (after the keys.py fix). `DEMO_STATES=attention,operate,backups,restored`: 0 problems on 6 routes;
  contrast 1,408 text nodes, 0 under; keys.py 186 of 186. Calm fleet (no state): 0 problems on backup, restore and
  `restore?step=1..4`; contrast 512 text nodes, 0 under; keys.py 186 of 186. 400, 1366 and 1920 px, dark and light, as
  check.py runs them; my own Playwright shots at 400 (Backups, Restore run and Choose) and 1920 light were looked at.
- **Height (KIT rule 1) at 1366:** Restore 1.00x in every step check.py opens and in Run (running and finished); step 3
  with the demo's file read (six models, three unmatched backup nodes, a placement sentence per row) 1.34x with the
  attention banner, about 1.27x without it. Backups 1.26x in the calm fleet (three Setup items: the demo folder is
  missing, no passphrase, no host agent), 1.37x in `backups` (plus the failed-run callout), 1.39x with a running restore's
  notice too. The extra height is the failure and the Setup items shown open (KIT rule 7), not a card set by hand.
- **Screenshots** (1366 dark, committed in `phase7/`): `backup-backup-1366.png` (calm), `backup-backup-failed-1366.png`
  (`backups`, the failed run), `backup-restore-1366.png` (step 1 with a listed file chosen), `backup-restore-run-1366.png`
  (`restoring`), `backup-restore-done-1366.png` (`restored`). No passphrase or password is typed in any of them.
- **Files outside the package:** `Layout/NavMap.cs` (+1 route, a comment), `Ui/ObjectLinks.cs` (Restore, RestoreFile;
  ObjectLinksTests), `MasterHosting.cs` (recovery gate: `/restore` served, other pages redirect to it; P2CompositionTests and
  RecoveryExitTests follow), `MirbadLLM.Core/Audit.cs` (`AuditActions.BackupDelete`), shell tests that pinned
  `backup?tab=restore` (ActivityFeedTests, DashboardGroupingTests.Shell, ShellPanelsTests, ShellPartsTests,
  ShellMarkupTests), `tools/ui-check/keys.py` (the tab-arrow check opened `/backup`, which has no tabs now; it opens
  `/nodes/demo-dgx`).
- **The demo's backup file was missing from git.** `deploy/demo/backups/fleet.json` (demo package) is ignored by
  `.gitignore`'s `Backup*/` on a case-insensitive git, so it was never committed and `DemoBackups_TheBackupFile…` failed in a
  fresh worktree. I wrote it again from `phase7/demo.md` and its test (six models, three nodes, no secrets), unignored the
  folder in `.gitignore`, and checked that `backups`, `restoring` and `restored` show the rows the demo notes describe.
- **Token picker (keys):** expected option C look inside `CPage` and the same-tab "Add a token" (7.19).
- **Tests:** `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors; `dotnet test tests/MirbadLLM.UnitTests` (whole
  project) 6,985 tests, 6,971 passed, 14 skipped, 0 failed. The preview container `mirbadllm-p7-backup` is stopped.
- **No `c.css` rule wanted.** Page layout rules are in `Backup.razor.css` and `Restore.razor.css`.
