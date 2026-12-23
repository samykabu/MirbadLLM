# Phase 7, package demo: the demo states of Backups, Restore, Releases, Access and a failed agent update

Branch `redesign/c-phase7-demo`, cut from `redesign/c-phase7` at 7ffc18c. Files:

- `deploy/demo/demo.sh` (seven states), `deploy/demo/backups/fleet.json` (new: the backup the states copy and restore),
  `deploy/demo/release-notes.json` (new: made-up notes), `deploy/demo/agent.demo-bad.json` and `agent.demo-dark.json`
  (new: two nodes), `deploy/demo/fake-gated.json` (new: a model that names a saved token).
- `deploy/Dockerfile`, demo stage only: `/app/release-notes.json` owned by the demo's user (uid 1654), and the health check's
  start period 300 s → 600 s.
- `tools/ui-check/preview.sh` and `preview.ps1` (the image of `releases` and `updatefail` is built with its commit, as for
  `operate`; the wait 330 s → 630 s), `tools/ui-check/README.md` (its demo part).
- Agent, Development only: `src/MirbadLLM.Agent/Fakes/DevFakeDownloads.cs` (new), `DevFakeRuntime.cs` and
  `DevFakeRuntimeOptions.cs` (one setting, `DownloadTime`).
- **Master, Development only, outside my files** (section 3 says why): `src/MirbadLLM.Web/DevSeed.cs` (new) and one line in
  `src/MirbadLLM.Web/Program.cs` (its registration, next to `AddMirbadLLMDevJoinTokens`).
- Tests: `tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Phase7States.cs` (new, 5 tests), `DeployArtifactsTests.Release.cs`
  and `DeployArtifactsTests.Operate.cs` (the state list, the joins, the refusals, the preview line, the helper loop),
  `tests/MirbadLLM.UnitTests/Web/DevSeedTests.cs` (new, 4) and `Multinode/DevSetup/DevFakeDownloadsTests.cs` (new, 3).

## 1. State

Done. Seven new words for `DEMO_STATES`, each alone and with the others of earlier phases:

    DEMO_STATES=backups tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restored,unlisted,access,updatefail tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States attention,operate,backups,restoring,releases,access,updatefail

Refused together (the script stops before it touches anything): `restoring` with `restored` (one restore at a time),
`releases` with `unlisted` (one set of notes), `updatefail` with `password` (the script turns the update switch on after the
master's last start, which needs a session once a password is set), and `restoring`, `restored`, `access`, `updatefail`
with `empty`. With `recovery` they do nothing, as every other state. Without them nothing changes: every step sits behind
`has <state>`, and the backup directory, the release notes and the master's settings stay as before.

Start times measured here: `attention,operate,backups,restoring,releases,access,updatefail` 148 s from the container's
start to healthy; the lead's list (`attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail`)
258 s; `attention,operate,backups,restored,unlisted,access,updatefail` 157 s from the preview script's start
(image cached) to healthy; `backups,restoring,releases,access,updatefail` about 2 min. `updatefail` adds up to two minutes (the
master's automatic updates run once a minute, one node at a time); the restore states add one master restart (about 15 s).

## 2. What each state shows, the ids and addresses, and what the demo cannot show

### `backups`: a failed backup, with files of earlier good runs

- The backup directory `/tmp/mirbadllm-demo/backups` (the master's `MirbadLLM__Backup__Directory`) holds three files named as
  daily runs of this host on the last three days: `mirbadllm-backup-demo-<yyyyMMdd>-030000.json` (for a start on 22 Dec:
  `…20261219-030000.json`, `…20261220-030000.json`, `…20261221-030000.json`). The script writes them before the master starts,
  from `deploy/demo/backups/fleet.json` (a schema-2 backup with six models and no secrets; only `createdAt` differs). Then
  it makes the directory read-only.
- At the master's start the Development seed (`MirbadLLM__DevSeed__BackUp=true`) runs one backup, as Back up now does
  (`BackupScheduler.RunNowAsync`). It fails on the directory check. `/backup` (and `/backup?tab=backup`): **Last run**
  `<today> <time> UTC`, **Failed**, cause "/tmp/mirbadllm-demo/backups is not writable by mirbadllm (uid 1654): Access to the
  path '…/.mirbadllm-write-test-…' is denied."; Result Failed; Next run tomorrow 03:00 UTC; "Backups need setup" with "MirbadLLM
  can't write to its backup directory" Needed; Backup files 3 (newest first). Seen at 1366 dark
  (`demo-backups-1366.png`). The `GET /api/backup/status` answer has the same `lastRun`.
- The cause is the product's raw text today (exception text after the colon); the errors package maps it (contract 1).
- Back up now on the page fails the same way. A file of the list can be downloaded (`/api/backup/files/<name>`).
- **Cannot show:** a file's size other than 0.0 MiB (the files are about 2.5 KB, which the page rounds to 0.0 MiB); a failure
  from the backup destination (the demo master has no hostd, so the destination is "the controller's own disk").

### `restoring` and `restored`: a restore in progress and a finished one

- The master restarts once after seeding and, at that start, the seed (`MirbadLLM__DevSeed__Restore=<newest file>`) restores
  the newest of the three files above as the Restore page would with every model ticked: each model on the node of the same
  id (the operator's target), existing models kept, no keys, Services, history, node settings or destination. It waits until
  the target nodes are connected (at most 3 min). The file is the demo's own; nothing outside the container is read.
- Downloads on `demo-pc` are fake in these two states (`MIRBADLLM_AGENT_DevFakeRuntime__DownloadTime`): a byte counter over
  a made-up repo of 8.0 GiB, no call to Hugging Face, and the finished folder holds a `config.json`.
- Address: `/backup?tab=restore` today (and `/backup`, which opens on Restore while a restore runs); `/restore` once the
  backup package builds it. `GET /api/backup/status` → `restore`.
- **`restoring`** (download time 3 h): Running · started …; notes "Restored 4 model definitions."; `fake-big` **Downloading**
  "Downloading demo-org/Big-Checkpoint into demo-big-checkpoint" with a bar (2 % after about a minute), `fake-chat-small`
  **Skipped** "Kept the definition already here.", `fake-legacy` **Unplaced** (its node `old-pc` is not here),
  `fake-summarizer` **Ready** "Checkpoint already on disk.", `fake-translator` **Queued** (it starts after fake-big on
  demo-pc's lane), `fake-vision-old` **Failed** "Definition not restored: GPU GPU-…de07 is not on node 'demo-pc' …";
  Cancel restore. Seen at 1366 dark (`demo-restoring-1366.png`). Cancel restore, pressed once at the end of a run (it acts
  on the first click today): the job ends **Cancelled**, `fake-big` and `fake-translator` Cancelled "Restore cancelled.", the
  others unchanged, and demo-pc's agent logs the fake download "ended Cancelled". So `restoring` plus one press shows the
  cancelled end too.
- **`restored`** (download time 20 s): Finished; `fake-big` **Ready** "Downloaded 1 checkpoint folder.", `fake-translator`
  **Started** "Started; loading takes 2–5 minutes.", the other four as above; Go to the Dashboard, Restore another file.
  Seen at 1366 dark (`demo-restored-1366.png`).
- What the restore leaves in the fleet: four more models (`fake-big` and `fake-translator` on demo-pc, `fake-summarizer` on
  demo-dgx, `fake-legacy` unplaced); with `restored` `fake-translator` runs (8 GiB on demo-pc's GPU 0). Models, Overview and
  Nodes count them.
- **Cannot show:** a restore that ends Failed as a whole (the job fails only on an unexpected exception), a download that fails (the fake never fails), keys or tokens restored (no passphrase: the file has no
  secrets), the Restore page's steps 1 and 2 with this file chosen (the page keeps the chosen file in its own state; open it
  and choose the file by hand).

### `releases` and `unlisted`: the running build listed, and not

- The script writes `deploy/demo/release-notes.json` over `/app/release-notes.json` before the master starts (read once at
  start). Five made-up entries, oldest first: #1180 (3c9d1e0, the build of `updatefail`'s agents), #1184 (4f0c2a9, the build
  of `operate`'s demo-edge and demo-rack), #1187, #1190 (this image's commit), #1193 (newer). The image's commit is read from
  the agent bundle's `BUILD-INFO` (same `SOURCE_REVISION` as the master).
- **`releases`** (`/releases`): "This is MirbadLLM 1.0.0 · <commit>", All 5 · Added 3 · Fixed 2 · Changed 2; #1193 "Not
  deployed yet", #1190 **Running**. Seen at 1366 dark (`demo-releases-1366.png`). An image built without its commit
  (`unknown`) marks no entry Running; the script says so in its log.
- **`unlisted`**: the same notes without #1190: four entries, none Running and none "Not deployed yet" (the page computes
  "not deployed yet" only from the running entry). Seen at 1366 dark (`demo-unlisted-1366.png`).
- With `operate` or `updatefail`, the node pages' "What changes in this update" lists the entries between the agent's build and
  this one ("3 merged changes" for demo-bad).
- **Cannot show:** links to pull requests (the entries have no URL), a release whose notes failed to collect (that is the
  placeholder every other state reads: "No release notes in this build").

### A node behind on its agent (item 4)

`operate` already serves it: `demo-edge` and `demo-rack` run `1.0.0+4f0c2a9d81be` (Nodes: "2 outdated", each row "Agent from
another build: update it"). With `releases` or `unlisted` that build is #1184 of the notes, so Releases' "which agents run
this version" (the update package) has two agents on an older listed release; with `updatefail` two more on #1180
(3c9d1e0). Nothing was added for it beyond the notes.

### `access`: revoked API keys and a token in use

- Five keys through `POST /api/keys` (the API Keys page's call) and two `POST /api/keys/{id}/revoke`: **Open WebUI**
  (Inference, active, used by the generated traffic, so Last used is set), **Grafana** (Metrics, active), **Claude Code**
  (MCP Operator, active), **Old laptop** (Inference, revoked), **CI script** (MCP Read, revoked). `/access/keys`: "3 active of
  5", the revoked two with Delete. Seen at 1366 dark (`demo-access-1366.png`, key column blurred).
- An Inference key closes `/v1` (`ApiKeyAccess`: once one was made, a key is required): the script's traffic and its own
  `/v1/models` checks send the Open WebUI key (`Authorization: Bearer`, only on `/v1`). The key lives in a script variable
  and is never printed; the shell's "/v1 open" chip goes away in this state, as on a real master with keys.
- Four saved tokens through the seed (`MirbadLLM__DevSeed__Tokens__<name>=<value>`, made-up values containing
  "not-a-secret"; the master logs only the names): `github`, `huggingface`, `ngc`, `old-hf`. `/access/tokens`: 4 saved.
  Seen at 1366 dark (`demo-access-tokens-1366.png`, hints blurred).
- Who names a token: `fake-gated` (new, stopped, SGLang on demo-dgx, `container.secretEnv.HF_TOKEN = "huggingface"`); with
  `runtimes` also `fake-sglang`, `fake-basalt`, `fake-tensorfold` (`huggingface`), `fake-nim` (`ngc`), `fake-basalt` and
  `fake-tensorfold` (`github`, registry login); `fake-sglang`'s registry login names `docker-hub`, which is not saved (a
  model that names a missing token). `old-hf` is named by nothing.
- **Cannot show:** a running download that names a token (a download takes the token's value, not its name, so nothing
  records which token it used; the keys package decides what "used by" lists), the moment a new key is shown once (that
  needs the Add key dialog), the MCP key of the MCP page.

### `updatefail`: a failed agent update and an agent that goes quiet (owner's answer 1)

- Two more nodes, `demo-bad` (agent port 9452, model ports 18350–18399) and `demo-dark` (9453, 18400–18449), 32 GiB unified,
  agent `1.0.0+3c9d1e07b5a2`, each claiming an update helper (`DevFakeRuntime:UpdateHelperMarker`), joined and approved
  like `operate`'s nodes.
- After the master's last start the script turns the Nodes page's automatic agent updates on
  (`PUT /api/agent-updates/settings`, no sign-in needed), waits until the master has sent both updates (node ids in order:
  demo-bad, then demo-dark a minute later), and turns the setting off before it would reach `demo-edge`. The audit log has
  the two "automatic" updates and the setting changes.
- **demo-bad** (`/nodes/demo-bad`): the agent downloads the bundle into its spool and the script's stand-in for the helper
  answers exit code 1, "The demo has no update helper: nothing was installed."; the agent does not restart. Today the node
  page shows the update panel **"Waiting for agent progress."** with Download in progress, operation `<id>`, and Nodes shows
  demo-bad Online, "Agent from another build: update it", and in the outdated callout "It can be updated from here". The
  master's reference stays open (the finding of phase 6). Seen at 1366 dark (`demo-updatefail-1366.png`,
  `demo-updatefail-nodes-1366.png`).
- **demo-dark** (`/nodes/demo-dark`): once the update order is in its spool, the script stops the agent. The node goes
  Offline ("No contact for more than 15 s", "Last error: … Connection refused (127.0.0.1:9453)"), and the panel shows
  **"Waiting for the agent to reconnect."** with Download and Install done and Reconnect in progress. The outdated callout
  says "The node is not reachable for updates." Seen at 1366 dark (`demo-updatefail-dark-1366.png`).
- After the update package's fix the same state should show "Update ended: Failed" with the cause on demo-bad (the agent
  reported failure) and, past the deadline, on demo-dark (the agent went quiet).
- **Cannot show:** the third case of answer 1, a controller restart mid-update, without a restart after the updates (a
  restart today closes open updates through `AgentOperationRunner.ResumeOpenAsync`, which is that case: restart the
  container's master by hand, or run `updatefail` and look after any later restart). An update that succeeds (nothing is
  ever installed in the demo).

## 3. Decisions

- **A Development-only seed in the master (`DevSeed`), the smallest way to show these states on load.** Back up now, a
  restore and saving a token are only buttons of Blazor pages today: there is no API to call from the script, and the
  token store encrypts values with the master's Data Protection keys, so the script cannot write `tokens.json`. The seed
  is a hosted service like `DevJoinTokens`: inert unless `MirbadLLM:DevSeed` is set, refused outside Development (the
  master does not start), it calls the product's own services (`ITokenStore.AddAsync`, `BackupScheduler.RunNowAsync`,
  `RestoreJobService.Start`), and never logs a value. It is product code outside my files (`DevSeed.cs` new, one line in
  `Program.cs`); the lead may move it. The alternative, the preview script pressing the buttons with Playwright, would break
  when wave 2 rebuilds those pages and would not work for a plain `docker run`.
- **A fake download, not a slow real one.** A restore that downloads would call Hugging Face through the agent (the demo
  container has network). `DevFakeRuntime:DownloadTime` replaces the agent's downloader and repo listing on that node only,
  so nothing leaves the container; the agent's own pre-flight, operation and progress code still run.
- **Backup files written by the script, in the product's format,** rather than by the master: a scheduled run happens once
  a day, and one run of the seed at the first start would back up an empty fleet. The unit test reads the file through
  `BackupService.Parse`.
- **Read-only directory as the cause of the failure:** the product's own check reports it, and the files from the earlier
  runs stay listed.
- **Two restore states,** because one restore runs at a time. `restoring` keeps its download for three hours.
- **The notes file made writable in the demo image** (`COPY --chown=1654:1654`), so `releases`/`unlisted` change what the
  master reads without a build of their own; every other state keeps the placeholder.
- **Item 6 through automatic updates.** Update now needs a signed-in session (the product's `Reauthenticate`); the
  automatic switch does not. The two nodes sort before `demo-edge`, so `operate`'s demo-edge keeps its "Update now" offer.
- **Keys through the API, and the traffic presents one.** The alternative (Metrics and MCP keys only) would leave `/v1` open
  and the Inference kind, the main one, out of the page.

## 4. Coverage

This package builds no screen; it makes the states BUILD-PHASE7 / `build-phase7.md` "Done when" asks for visible:

- "a failed backup": met (`backups`). Seen at 1366 dark; `GET /api/backup/status`.
- "a restore in progress and finished": met (`restoring`, `restored`). Seen at 1366 dark.
- "a build not in the notes": met (`unlisted`), next to the normal case (`releases`). Seen at 1366 dark.
- "a node behind on its agent": met by `operate` (demo-edge, demo-rack) with the notes of `releases`/`unlisted` (and
  `updatefail`'s two). Read through `/api/agent-updates` and `/api/releases`.
- "revoked keys and a token in use": met (`access`); "in use" = named by a model. Seen at 1366 dark.
- "a failed agent update for answer 1": met (`updatefail`): the agent reports failure (demo-bad) and the agent goes quiet
  (demo-dark); the controller restart is not a state (section 2). Seen at 1366 dark.
- Contract 5 of BUILD-PHASE7 section 3: this file's section 2.

Tests: `DeployArtifactsTests.Demo{Backups,Restoring,Releases,Access,Updatefail}_…` (the backup file through the product's
parser and the seed's restore request, the notes through `ReleaseNotes`, the seed's tokens through its options and guard,
the nodes' agent files through the agent's checks, the order of the update steps), `DemoStates_…` (the list, the README rows,
the refusals, run with bash), `DevSeedTests` (inert, refused outside Development, the restore request, tokens saved once),
`DevFakeDownloadsTests` (off by default, progress, completion writes the folder, cancel).

## 5. What the lead must do when integrating

- Routes to add to `tools/ui-check/routes.json` when Backups/Restore/Releases/Nodes are rebuilt: `/nodes/demo-bad` and
  `/nodes/demo-dark` (they exist only with `updatefail`); `/backup?tab=restore` (or `/restore`) shows the restore in
  `restoring`/`restored`.
- Start the previews of these states with the scripts (they pass `SOURCE_REVISION` for `releases` and `updatefail`).
- `DevSeed.cs` and its line in `Program.cs` are product files outside this package (section 3). Keep them Development-only.
- With `access`, `/v1` needs a key in the demo; anything else that calls `/v1` from inside the container must send one.
- The image's health check now waits 600 s before it counts failures, and the preview scripts 630 s: the five earlier states
  plus `updatefail` take about 2 min longer than before.
- **A problem on an earlier page, not in my files:** `/models` (Pages/Models.razor) scrolls sideways at 1366 when a restore
  holds a model: the Actions cell "A restore holds it" + Start + ⋯ makes the table 1,341 px in 1,332 (check.py, 2 problems,
  `attention,operate,backups,restoring,releases,access,updatefail`; `fake-big` and `fake-translator` are held while the
  restore runs). "A job holds it" (fake-archive, `attention`) fits. Any real restore does this. Fix wanted: let the Actions
  cell wrap its reason, or a shorter word. Not seen with `restored` (nothing held then).
- Checks of the earlier pages with these states: see "Checks run" below.

### Checks run

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. Deploy, DevSeed and DevFake tests: 237, 235 passed, 2
  skipped (perl on a Unix socket; the agent bundle build), 0 failed. The whole project (`dotnet test tests/MirbadLLM.UnitTests`): 6,908 tests, 6,894 passed, 14 skipped, 0 failed.
- `DEMO_STATES=backups,restoring,releases,access,updatefail` (image of 2487801+, commit 4b07460…): every state as in section 2;
  no token or key value in any log of the container (`grep not-a-secret` on every log: 0).
- `DEMO_STATES=attention,operate,backups,restored,unlisted,access,updatefail`: healthy in 157 s; restore Completed; demo-edge
  not updated (automatic off, demo-edge still offered). `check.py --no-others`: **0 problems on 68 rebuilt routes**.
  `contrast.py --no-others`: 14,918 text nodes on 68 routes in two themes, **0 under the floor**.
- `DEMO_STATES=attention,operate,backups,restoring,releases,access,updatefail`: healthy in 148 s. `check.py --no-others`:
  **2 problems on 68 rebuilt routes, both `/models`** (section 5, the restore's hold); every other route ok.
  `contrast.py --no-others`: 14,876 text nodes, **0 under the floor**. Then Cancel restore pressed (section 2).
- `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail` (the lead's list):
  healthy in 258 s from the container's start (under the new 600 s); Last run Failed, restore Running with fake-big
  Downloading, both updates sent and the switch off. No page check was run on this list.
- Not run: `keys.py` and `shellwidth.py` (no page changed), check.py on the list above, the states with `password`
  (refused for `updatefail`; the restore waits are skipped with it).
- Container `mirbadllm-p7-demo` stopped at the end; port 8090 was not touched.
