# Option C: going live

The live console switches once, when `redesign/option-c` is merged into `main`. The deploy job then rebuilds the
master and the agent on the DGX. This note covers what people will notice that day, what the new build writes into the
data folder, how to go back, what was checked, and what you need to decide first.

## 1. What changes for people using the console

**The frame**

- The left rail and its drawer are gone. Five goals sit in a top bar (Overview, Serve, Evaluate, Operate, Access), and
  the pages of the current goal sit in a second bar under it. Below 640 px the goals become a second row of the top bar.
- One count, on the Activity button, says what needs you. It now includes a node waiting for approval and a job that
  needs recovery. A model that is only Starting is listed under Running.
- Admin profile and Sign out are in the account menu ("Account: admin"). With admin login off, the menu says there is
  no sign-out.
- Actions that used to run on the first click now ask first: Stop model, Update N nodes, Delete selected files,
  Publish, Withdraw, Archive, New chat and Cancel restore.

**Addresses.** All 34 page addresses of main still open. Five old addresses redirect:

| Old address | Opens now |
|---|---|
| `/backup?tab=restore` | `/restore` |
| `/monitoring` | `/` (keeps `?node=` and `?model=`) |
| `/nodes/{id}?tab=models` | `/nodes/{id}` (Overview tab) |
| `/nodes/{id}?tab=commands` | `/nodes/{id}?tab=operations` |
| `/nodes/{id}?tab=certificates` | `/nodes/{id}?tab=settings` |

The node's Settings tab is now one tab with every card on it, so main's `?section=…` is ignored. There are three new
addresses: `/evaluate`, `/add-node` and `/restore`.

**Pages merged, split or moved**

- Backups and Restore are two pages under Operate. Recovery mode now opens Restore.
- Add node is a page under Operate with its three steps side by side. On main it was a dialog on Nodes.
- Stable names is the second view of Models (`/models?view=names`). The Playground group and the Connect list stay.
- Evaluate › Summary is new, and the Evaluate link opens it.
- Publisher settings is now Evaluate › Publishing, with Pair again and Unpair.
- Saved runs has a Delete, and the run id is in the address, so a row in the Results library opens that run.
- A node's Clear history is now a filter on your own view. The markers main wrote are ignored, so older lines on a
  node's Operations tab show again.
- Tokens lists the saved token that a running download, move or restore uses, by name.
- Settings and Add model have new fields: Basalt reasoning effort, Draft depth, Thinking off sends, and the image pin
  (read-only). "Image changed" shows on the model, in Models and in Needs you.

**Sign-in.** Nobody has to sign in again: the sign-in cookie and its keys did not change (`Program.cs` diff). A fresh
admin login is needed to save the backup schedule, to delete a backup file and for "Use configuration again". When admin
login is off, these are refused with the setting to turn on (`MirbadLLM__AdminPassword`). Save destination and
Disconnect already needed it on main.

## 2. Data written under the data path

Found by diffing `origin/main` against this branch for code that writes under `DataPath`. Main's state files are read
with `MasterStateJson.Options`: web defaults, string enums, no `UnmappedMemberHandling`. That means an unknown property
is ignored, and only an unknown enum value would fail. **No stored enum gained a value**: phase 8 compared every enum in
`src` on both commits, and the new ones are UI-only or never written.

To check the files directly, phase 8 wrote records with this branch's own stores (`JsonAgentOperationReferenceStore`,
`OwnershipStore`, `JsonlAuditLog`) into a temporary data folder, then read them back with main's stores from a
temporary `git worktree` of `origin/main`. The worktree has since been removed. That check is "Run" in the table.

| What | Written by | After a rollback to main | Checked |
|---|---|---|---|
| `backup-schedule.json` (new) | Backups › Save schedule; removed by "Use configuration again" | Main has no reader and ignores the file. **The schedule goes back to configuration (`MirbadLLM:Backup`)**, and a schedule or passphrase saved on the page stops applying. The file stays, and applies again if you go forward. | grep of `origin/main`: no reference |
| `operations.json`: `tokenName` on downloads, `errorCode` on closed agent updates | Downloads started with a saved token; agent updates | Read without error. Main ignores both properties | Run |
| `operations.json`: a failed agent update's `error` is now a sentence, and a silent update is ended as Failed after 10 min | `AgentOperationRunner` | Main prints the sentence in "Update ended: Failed". Main does not end silent updates itself, and does not replace a timed-out record when the agent reports later | Run, and main's `AgentUpdatePanel` read |
| `ownership.json`: `move.tokenName` | A move with a saved token | Read without error, ignored | Run |
| `audit/{yyyy-MM}.jsonl`: actions `run.delete`, `almanac.unpair`, `backup.delete`, `backup.schedule` | Saved runs Delete, Unpair/Pair again, Backups | Read without error. Main's node history prints an unknown action as recorded (`ActionText`) | Run |
| `node.history.clear` markers | No longer written | Main still honours the ones it wrote before | Read |
| Saved run files (`benchmarks/` and `tuning/` `{model}/{run}.json`) | Saved runs › Delete removes the file | The run stays deleted. A publication ledger line for it stays, with no row to show it | Read, not run |
| Backup files in the backup folder | Backups › Delete | They stay deleted | Read |
| `tokens.json` | Unpair deletes the publisher token; Pair again replaces it | Same format (`SavedTokens.cs` only gained a helper). Main sees the installation unpaired, or paired with the new token | Read |
| Job notes and reasons, restore, CA and certificate errors | Now plain sentences in place of exception text | Same fields and type. Main shows them as stored | Read |
| Model definitions: `basalt.reasoningEffort`, `basalt.specDepth`, `thinkingOff`, `container.pinnedImageId` | The new editor and the recipe image refresh | These fields came from main (#93). Main's editor keeps every field it does not show (`ToDefinition` applies the form onto the stored definition), but it cannot change them | Read |
| A restore's list of models it wrote, and its token name | `RestoreJobService` | In memory only (`_job`), never on disk | Read |

No record was found that main cannot read.

## 3. How to roll back

1. Revert the merge on main with a pull request (`git revert -m 1 <merge sha>`), then merge it.
2. The push to main runs `ci.yml`. **Build and test** runs on the DGX runner, then **Deploy to the DGX Spark** (when
   `DEPLOY_ENABLED=1`). Deploy writes the release notes and runs `deploy/ci-deploy-multinode.sh`, which builds
   `mirbadllm/controller:<sha>` and `mirbadllm/agent:<sha>` from the reverted commit. It restarts the master first
   (healthy when `/healthz` and `/login` answer 200), then the agent (its container health check). If either fails,
   master and agent roll back together. Model containers keep running, and the agent adopts them.
3. The data folder is a bind mount (`MIRBADLLM_DATA`, default `/srv/mirbadllm/data`, mounted at `/data`) and stays as
   it is. Main reads it as section 2 says. The changes you would notice are the backup schedule going back to
   configuration, deleted runs and backup files staying deleted, and the publisher pairing staying as Unpair or Pair
   again left it.
4. A restart interrupts whatever the master is running, as on any deploy. A restore in progress loses its in-memory
   job, and main's boot sweep releases its ownership record.
5. Bookmarks to `/evaluate`, `/add-node`, `/restore` and `/models?view=names` stop working on main: the first three go
   to Not found, and the last one opens the plain Models list.

What a rollback takes back outside the pages. The agent changed only in its development fakes and one registration line
(`AgentUpdateWatcher`), so the agent behaves as on main. The master changed more, and a revert takes all of it back:

- `src/MirbadLLM.Orchestration`: `FailureText` (failure text stored in plain words: node last error, certificate and CA
  rotation, backup and restore jobs, benchmark job notes), `AgentOperationRunner` and `NodeMonitor` (an agent update that
  fails or goes quiet ends Failed), `BackupScheduleSettings` and `BackupScheduler` (the schedule edited on the page),
  `BackupDirectory` and `BackupDestination` (Delete a backup file, the kept SMB password), `RestoreJobService` and
  `RestoreSummary`, `BenchmarkStore` (Delete a saved run), `AlmanacPublisher` (Pair again, Unpair),
  `ContainerCredentials` (which work names a token), `ScenarioJobs`, `ScenarioBatches`, `ModelJobService` and
  `BenchmarkJobResults` (Re-run, recovery holds, plain job causes), `LaunchSpecBuilder` (the "Image changed" start
  refusal moved into one method, same words), and small lines in `NodeStatusCache`, `MoveService`, `RemoteStorage`,
  `MoveTransferRelay`, `FleetRecovery`, `LlamaCppTuning` and `BenchmarkSuite`.
- `src/MirbadLLM.Core`: new record fields and audit action names in `Audit`, `Downloads`, `Ownership` and `SavedTokens`
  (section 2 checks that main reads them).

`git diff --stat origin/main -- src ':!src/MirbadLLM.Web'` lists the 39 files.

## 4. What was checked, and what was not

Checked:

- Tests on the whole test project: the last full run in the phase notes (cov-a, b848cb5) had 7,194 tests, 7,179 passed,
  15 skipped and 0 failed, with 0 build warnings.
- UI checks on all 88 routes in the full demo state
  (`attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin`), run on this PC:
  `check.py` found 0 problems (400, 1366 and 1920 px, both themes, every tab and dialog); `contrast.py` found 0 of
  28,520 text nodes under the floor; `keys.py` passed 186 of 186; `shellwidth.py` showed the top bar fits at every width.
- Other demo states, checked by the packages on their own routes: `password` and `takeover` (parts), `restored` and
  `unlisted` (phase 7). The five redirects answered 302 (`OldAddressTests`, and `curl` on the demo).
- **Final phase checks (lead to fill):** _tests ×2: … ; UI checks on all routes, full state: … ; CI run: …_

Not checked: a real fleet (only the demo and tests were used), browsers other than Chromium, a screen reader, and the
CI job `ui-check` on the Windows runner. That job has never run: the runner has no Docker engine its account can
reach, so the job is gated off with `UI_CHECK_CI`. The same checks ran on this PC instead.

## 5. Decisions before going live

| From | Decision |
|---|---|
| Phase 8 | Give the Windows runner (`mirbadllm-win`) a Docker engine its service account can reach, then set `UI_CHECK_CI=1`, or name another runner (never `dgx-spark`). Until then the UI checks do not run in CI. |
| Phase 8 | `PUT /api/models/{id}` accepts a `container.pinnedImageId` sent by the client, although the pin is meant to be set by the master only. Refuse it, ignore it, or keep it. The demo relies on it today. |
| Phase 8 (D2) | Is admin login on in the live console? If it is off, the backup schedule, backup Delete and Add node cannot be used there. |
| Phase 8 (XC-02) | Tune's candidate labels ("Max num seqs 8") come from the planner and are stored in saved tuning runs and published. Renaming them touches stored and published data. |
| Phase 8 (XC-12) | A screen reader pass by a person. |
| Phase 8 | A model that has a Basalt reasoning effort or draft depth saved, on a node whose Basalt or agent refuses them, cannot be saved in Settings until both are cleared. The field says why. Keep this, or let a save go through and refuse only at start. |
| Phase 8 (D3) | The demo seed moved to `src/MirbadLLM.Web/Demo/DevSeed.cs`. It is still in the Web project, not under `deploy/demo/`: it needs the master's token store, backup scheduler and restore jobs. It runs only when configured in Development, and the master refuses to start if the setting is there in any other environment. |
| Phase 8 | Earlier phases changed text the API and MCP return: `mirbad_update_model`'s result and audit line use the editor's setting names ("Concurrent requests" where main said "Parallel slots"), MCP refusals and a node's last error are plain words (phase 7, answer 2). Keep them, or move them to main separately. |
| Phase 5 (B 22) | A new model starts from the pinned defaults until a checkpoint is read. Emptying them would change what Add model saves (the parity rule) and the defaults you asked to be written into the hints. |
| Phase 2, no answer on record | Logs timestamps: off at first, and the master's receive time. A time per line from the node needs the agent to send one. |
| Phase 2, no answer on record | The Start dialog's "What would make room" lists only the models that could be stopped. The "Wait for X" and "Move" rows are not built. |
| Phase 2, no answer on record | The Capabilities card scrolls inside itself at 1366 px when three results are in. |
| Phase 2, no answer on record | More demo states, so that rows resting on tests alone can be seen in a browser. |
| Phase 3, no answer on record | The demo's failed job reads Failed although its model went on after the failed trial. That is the product's rule, kept. |
