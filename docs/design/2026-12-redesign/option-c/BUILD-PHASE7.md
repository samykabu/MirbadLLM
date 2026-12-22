# Option C build, phase 7: Backups, Restore, Releases and Access, plus the owner's answers on phase 6

Branch `redesign/c-phase7`, cut from `redesign/option-c` at a292af2, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE6.md` first; this phase follows their style decision, uses their parts and sits inside
phase 1's frame.

Status: waves 1 to 3 merged; wave 4 (finish: coverage, missing tests, phase checks) running.

## 1. Plan and where it stands

Scope: `changes.md` section 7 (48 items), every row of `_src/cov/60-ops-access.tsv` (120) and
`_src/findings/60-ops-access.tsv` (24), the rows of `_src/findings/00-cross.tsv` that name these screens (XC-01, 03, 04,
06, 08, 09), `missed.md` section 7 (24 items), `_work/progress/60-ops-access.md`, and the owner's answers on phase 6
(`work/briefs/build-phase7.md`):

1. A failed agent update ends its record as Failed, with its cause: the agent reports failure, the agent goes quiet
   past the deadline, the controller restarts mid-update. The success path is unchanged.
2. Recorded failure text in the one pattern (object, cause in plain words, next step), exception text to the log only:
   a certificate rotation's last error, CA step errors, a node's last error, node API refusals, Backup and restore job
   errors, the MCP tools' error text (human text only; response shape and fields kept). Records already stored with raw
   text are shown through one mapping, not rewritten. A test per service.
3. llama.cpp recipe on a node that runs llama.cpp natively: still refused; only the words change ("This recipe needs
   llama.cpp in a container; <node> runs llama.cpp as a native process."; the image line is "Digest matches" with "The
   node checks that the image is approved when the model starts"). A test per wording.
4. Page height with 7 or 8 nodes: accepted; nothing to do.

Screens and today's code (paths under `src/MirbadLLM.Web/Components/`):

| Design screen | Route | Product today |
|---|---|---|
| backup (Backups) | `/backup` | `Pages/Backup.razor` (tab Back up) |
| restore | `/restore` (new; `/backup?tab=restore` keeps working) | `Pages/Backup.razor` (tab Restore), `Ui/TokenPicker.razor` |
| releases | `/releases` | `Pages/Releases.razor`, `Ui/ReleaseSummary.razor` |
| access (Connect) | `/access`, `/connect` | `Pages/Connect.razor`, `Ui/AccessHeader.razor`, `VsCodeSnippet.cs` |
| keys (API keys) | `/access/keys`, `/keys` | `Pages/ApiKeys.razor` |
| tokens | `/access/tokens` | `Pages/Tokens.razor`, `Ui/TokenPicker.razor` |
| mcp | `/access/mcp` | `Pages/McpSetup.razor`, `Mcp/McpToolCatalog.cs` |

**Restore's address is `/restore`.** Backups and Restore become two pages of Operate (changes.md 7.1). `/backup?tab=restore`
(phase 1's NavMap entry, `ObjectLinks.Restore`, the paused chip) keeps working by sending the reader to `/restore`.
`ObjectLinks.Restore` is the one way to build the address; a file chosen from Backups is `ObjectLinks.RestoreFile(name)`
(the backup package adds it with a test).

The work is split into packages, as in phases 1 to 6. Each has its own branch `redesign/c-phase7-<name>` and worktree
`work/c-p7-<name>`, writes its notes to `phase7/<name>.md` and is merged into `redesign/c-phase7` by the lead. The rules
every package worker follows are `work/briefs/phase7-package-common.md` (outside the repository, next to the phase
briefs). Workers run on Opus, at most two at a time (memory), in the foreground; at most two package previews at once.

Four waves. Wave 1 builds what the pages stand on: the demo states this phase needs, and the owner's answer 2 (failure
text in the services, which Backup, Restore and the node pages print). Wave 2 rebuilds Backups with Restore, and API
keys with Tokens (each needs a backend change). Wave 3 rebuilds Connect with MCP, and Releases with the owner's answers 1
and 3. Wave 4 is coverage, the tests rows lack, the phase checks.

| Package | Wave | Port | State | Owner of | Notes |
|---|---|---|---|---|---|
| Spine | 0 | — | done (this commit) | this file, `tools/ui-check/*` (but the demo part of README and `preview.*`), `wwwroot/c.css`, `wwwroot/js/shell.js`, `Layout/*`, the shared parts of `Components/Ui/` (BUILD-PHASE0 section 2), `phase7/coverage.md` | this file |
| demo | 1 | 8092 | merged (32e0041) | `deploy/demo/*`, `deploy/Dockerfile` (demo stage only, if needed), `tools/ui-check/preview.sh` and `.ps1`, `tools/ui-check/README.md` (its demo part), `tests/.../Deploy/DeployArtifactsTests*.cs` (demo tests), the agent's fake runtime and fake update (Development or demo only) where a state cannot be shown without it | `phase7/demo.md` |
| errors | 1 | 8093 | merged (84ac852) | answer 2: the services that store failure text (certificate rotation, CA steps, a node's last error, the node API's refusals, backup and restore jobs) and the one mapping for stored text; the MCP tool classes under `Mcp/` (error text only); the lines of already rebuilt pages that print a recorded error (one call to the mapping each); their tests. Not `Pages/Backup.razor` (the backup package prints job errors through the mapping) | `phase7/errors.md` |
| backup | 2 | 8092 | merged (253b6c5) | `Pages/Backup.razor` and `.css`, the new `Pages/Restore.razor` (and partial files `Pages/Backup.*.cs`, `Pages/Restore.*.cs` it creates), the backup and restore services for the changes 7.2 (editable schedule), 7.3 (delete a file), 7.18 (summary by outcome), the `/restore` entry in `Layout/NavMap.cs` (one entry), `ObjectLinks.Restore` / `RestoreFile` (with a test), their tests | `phase7/backup.md` |
| keys | 2 | 8093 | merged | `Pages/ApiKeys.razor` and `.css`, `Pages/Tokens.razor` and `.css`, `Ui/TokenPicker.razor` (and `.css`), the API key store (revoked date), what Tokens needs to say where a token is used, their tests | `phase7/keys.md` |
| connect | 3 | 8092 | merged | `Pages/Connect.razor` and `.css`, `Pages/McpSetup.razor` and `.css`, `Ui/AccessHeader.razor`, `Ui/AccessPage.cs`, `VsCodeSnippet.cs`, `Mcp/McpToolCatalog.cs` (read-only use; a new property only if Risk needs it), the model's kind (chat or embeddings) where Connect needs it, their tests | `phase7/connect.md` |
| update | 3 | 8093 | merged | answer 1 (`src/MirbadLLM.Orchestration/Agents/AgentOperationRunner.cs` and what closes an update's record), the words of the node page's update panel only where the new end state needs them (`Ui/AgentUpdatePanel.razor`), answer 3 (`ModelEditor.RecipeImage` and the recipe image line in `Pages/ModelEditor*`), `Pages/Releases.razor` and `.css`, `Ui/ReleaseSummary.razor`, their tests | `phase7/update.md` |
| finish | 4 | 8092 | running | `phase7/coverage.md` (final), tests for rows that had none, the phase checks | this file |

Integration after wave 1 (lead): merged without conflict; build 0 warnings. The demo package added seven states
(`phase7/demo.md` section 2): `backups` (three earlier files, then a failed run: the folder is read-only), `restoring`
(a restore that keeps running: `fake-big` on a 3 h fake download, rows Queued, Skipped, Unplaced, Ready, Failed),
`restored` (the same restore, finished), `releases` (made-up notes where this build is listed and Running, and a newer one
is Not deployed yet), `unlisted` (the same notes without this build), `access` (five API keys, two revoked; four saved
tokens; a stopped `fake-gated` that names the `huggingface` token), `updatefail` (`demo-bad`, whose agent update fails
without a restart, and `demo-dark`, whose agent goes quiet once its update arrives). `restoring`/`restored` and
`releases`/`unlisted` do not go together. To make them it added `src/MirbadLLM.Web/DevSeed.cs` (saved tokens, one backup
run and a restore at start; refused outside Development; never logs a token) with one line in `Program.cs`, an agent
setting `DevFakeRuntime:DownloadTime` (a fake download, so no restore reaches Hugging Face), and a 600 s health start
period in the demo stage of `deploy/Dockerfile`. The errors package added `MirbadLLM.Orchestration.FailureText`: `Of(ex)`
for a new write (cause and next step; the caller names the object and logs the exception) and `Show(recorded, subject)`
for a page that prints a stored failure (raw text from before this phase reads in plain words; plain text passes
unchanged). The node's last error, a certificate rotation's last error, CA step errors, node API refusals, backup run and
restore job errors and the MCP tools' text now store plain words (`phase7/errors.md` has every file:line and test); the
node page, Nodes and Services print recorded errors through `Show`. Lead fix for what `restoring` exposed: on `/models`
at 1366 a held model's Start reason ("A restore holds it") pushed the table 9 px past its card; up to 1500 px the reason of
an off button in the Actions cell now sits above the button (`Pages/Models.razor.css`).

Integration after wave 2 (lead): one conflict in `ShellMarkupTests` (both packages moved their pages out of the
old-frame theory; it now names `/access/mcp` and `/releases`, which wave 3 moves); the Tokens card's Restore link goes
through `ObjectLinks.Restore`. Full suite on the merged tree: 7,003 tests, 6,989 passed, 14 skipped, 0 failed. Backups
(`/backup`) and Restore (`/restore`) are two option C pages; `Pages/Backup.razor` is split into `Backup.razor(.cs)`,
`Backup.Destination.cs`, `Restore.razor(.cs)`, `Restore.Plan.cs`, `BackupPages.cs`; `/backup?tab=restore` and recovery
mode lead to `/restore`; `ObjectLinks.Restore` is `restore`, `ObjectLinks.RestoreFile(name)` added. Backend: the schedule
is edited on the page (`Recovery/BackupScheduleSettings.cs`, `{DataPath}/backup-schedule.json`, the passphrase encrypted
with Data Protection; configuration stays the default), Delete a backup file (validated name, never while a backup is
written, audited `backup.delete`), a listed file restored through the upload's checks, the SMB password kept when the
server, share and user stay, a restore job records the models it wrote (summary by outcome). The demo's
`deploy/demo/backups/fleet.json` had never been committed (`.gitignore`'s `Backup*/` matched on Windows): added with an
exception. `keys.py`'s tab check opens `/nodes/demo-dgx` (Backup has no tabs now). API keys and Tokens are option C pages
without `AccessHeader`; the revoked date was already stored (`ApiKeyRecord.RevokedAt`); "Used by" is new
(`ContainerCredentials.UsesOf`: models name a token by its name; the pairing credential is listed; a running download keeps
only the value, so it cannot be listed); `UiFormat.ShortDateUtc` added; `TokenPicker` links Tokens in the same tab and
draws option C inside a rebuilt page. `routes.json`: `/backup`, `/restore`, `/restore?step=1..3`, `/access/keys`,
`/access/tokens`, `/keys` moved or added to `rebuilt`. Heights at 1366 over 1.25x: Backups 1.26x calm, 1.37x with the
failed run; Restore's Choose step 1.34x with the demo's file (finish package looks at them).

Integration after wave 3 (lead): one conflict in `ShellMarkupTests`: with `/access/mcp` and `/releases` rebuilt the
old-frame theory had no page left, so it is removed (every routable page is now rebuilt; `MainLayout`'s old-frame branch
is unused until phase 8 deletes it). Connect and MCP are option C pages; `Ui/AccessHeader.razor` and `Ui/AccessPage.cs`
are deleted; a new shared part `Ui/CopyButton.razor` (13 copy buttons, a refused copy said in words). A model's kind comes
from `PoolingDetection.Detect` (no backend change): an embedding model is called at `/v1/embeddings` with `input`, a
reranker at `/v1/rerank`; the VS Code entry lists chat models only. Answer 1: the node monitor settles open agent updates
every 30 s (`AgentOperationRunner.SettleAgentUpdatesAsync`): the agent's own failure closes the record with its sentence,
a node silent for 10 minutes ends it Failed with the master's cause, a restart of the master is covered by a unit test;
the node page reads "Update ended: Failed" with the cause and Retry update…, Nodes' callout says the same; the success
tests are untouched. Answer 3: "This recipe needs llama.cpp in a container; <node> runs llama.cpp as a native process.",
the row "Digest matches" with "The node checks that the image is approved when the model starts". Releases: four figures,
a paged list with the notes beside it, kind, search, release and page in the address, short and missing commit ids,
the agents behind, the build not in the notes; `ReleaseNotes.Load` no longer drops a release with a short or missing
commit id. `routes.json`: `/access`, `/connect`, `/access/mcp`, `/access/mcp?tab=tools`, `/releases` (and three filter
and search addresses), `/nodes/demo-bad`, `/nodes/demo-dark` in `rebuilt`; `others` is empty.

Shared files a package may touch, each change small and listed in its notes: `Ui/ObjectLinks.cs` (a new address, with a
test), `Program.cs` (a service registration, an endpoint the page needs), `tools/ui-check/routes.json` (the lead moves
routes).

## 2. Routes

Today's routes stay. Rebuilt in this phase and moved to `rebuilt` in `tools/ui-check/routes.json` by the lead when the
package is merged: `/backup`, `/restore`, `/releases`, `/access`, `/access/keys`, `/access/tokens`, `/access/mcp` (and
its Tools part), plus the state addresses each package names in its notes.

## 3. Contracts between the packages

BUILD-PHASE1 to BUILD-PHASE6 section 3 still hold (scope, rebuilt pages, hooks, the model header, `ObjectLinks`,
`FleetStatus`, `AttentionWords`, demo states, `LeaveGuard`, `UiFormat.ShortDate`, node actions).

1. **Failure text (errors).** One mapping turns a recorded failure (new or stored before this phase) into the one
   pattern: the object, the cause in plain words, the next step. A page prints a recorded failure only through it, and
   never prints exception text. The errors notes name the mapping (type, method, what it returns) exactly; the backup
   package uses it for a backup or restore job's error, the update package for a failed agent update's cause.
2. **Restore address (backup).** `/restore` is the Restore page; `ObjectLinks.Restore` builds it and
   `ObjectLinks.RestoreFile(name)` opens it with a backup file on the controller chosen. `/backup?tab=restore` still
   reaches Restore. NavMap places `/restore` under Operate › Restore.
3. **Token picker (keys).** `TokenPicker` keeps its parameters (Restore, Add model, Install from recipe use it); its
   "Add a token" link opens Tokens in the same tab (changes.md 7.19). The keys notes name any parameter added.
4. **Access sub-menu (connect, keys).** The four Access pages are the sub-menu of phase 1 (changes.md 7.25); each page
   has its own title in `PageHeader`. The active-key count is in the head of API keys (keys). `Ui/AccessHeader.razor`
   is removed by the connect package once no page uses it (keys removes its use from ApiKeys and Tokens; connect from
   Connect and MCP and deletes the file in wave 3).
5. **Demo states (demo).** The words and what each shows are in `phase7/demo.md` section 2: a failed backup, a restore
   in progress and a finished one, a build not in the release notes, a node behind on its agent, revoked API keys and a
   token in use, a failed agent update. A restore in the demo runs only against the demo's own fake store.
6. **Agent update record (update).** A failed update ends Failed with its cause on the node page and on Nodes ("Update
   ended: Failed" and the next step); the success path and its tests are unchanged.
7. **Secrets.** A new API key, a token value, a passphrase, the SMB password and the MCP key are never written to a log,
   a test snapshot, a notes file or a committed screenshot.

## 4. Decisions

(Filled as packages are merged.)

## 5. Checks of the whole phase

(Filled by the finish package and the lead.)

## 6. Coverage and findings

`phase7/coverage.md` (filled by the packages and the finish package).

## 7. Where the build differs from the design

(Filled as packages are merged.)

## 8. What is left

(Filled at the end.)
