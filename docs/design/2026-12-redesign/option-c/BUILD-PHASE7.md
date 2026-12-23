# Option C build, phase 7: Backups, Restore, Releases and Access, plus the owner's answers on phase 6

Branch `redesign/c-phase7`, cut from `redesign/option-c` at a292af2, pull request into `redesign/option-c`. Read
`BUILD-PHASE0.md` to `BUILD-PHASE6.md` first; this phase follows their style decision, uses their parts and sits inside
phase 1's frame.

Status: all four waves merged (b6c6771); the phase checks passed (section 5); pull request into `redesign/option-c` open.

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
| finish | 4 | 8092 | merged (b6c6771) | `phase7/coverage.md` (final), tests for rows that had none, the phase checks | this file |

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

Integration after wave 4 (lead): merged without conflict. The finish package wrote `phase7/coverage.md`, added nine
tests (and extended one) for rows that rested on reading the code, fixed two flaky tests (both test-side: bUnit's dispose
lost a race with the Logs page's 100 ms refresh; `Click()` returned before the Withdraw press was handled), brought
Backups and Restore's Choose step under 1.25x except Backups in the full state, added `fake-embedding` and
`fake-reranker` to the `runtimes` state, and ran the phase checks (section 5).

## 4. Decisions

From the package notes (each note's section 3 has the detail and the reason):

1. **Restore's address is `/restore`** (section 1); `/backup?tab=restore` and recovery mode lead there.
2. **Backups' schedule is edited on the page** (backup, 7.2): configuration stays the default; a save goes to
   `{DataPath}/backup-schedule.json`, the scheduled passphrase encrypted with Data Protection and never logged. Fix round
   (owner's D2): it needs the fresh admin login, as Save destination does, and is audited (`backup.schedule`, no secret).
3. **Delete a backup file** (backup, 7.3) asks first, takes only a validated name inside the backup folder, never while a
   backup is written, writes the audit line `backup.delete`. Fix round (D2): it needs the fresh admin login; without it each
   Delete… is off and points to one reason in the table's footer ("Delete needs the admin login").
4. **The SMB password is asked only when it changes** (backup, 7.8): an empty box keeps the saved password, only for the
   same server, share and user.
5. **Restore with no model** (backup, D-20): any ticked part counts, except "Start the models that were running", which acts
   only on ticked models.
6. **A restore's summary** (backup, 7.18) counts the models by the product's own state words; after a cancel or a failure it
   says what stays from what the job recorded (the job now records the model definitions it wrote).
7. **Failure text** (errors, answer 2): one mapping, `FailureText`, built in front of the job cleaners of phase 3; three
   short sentences (object, cause, step); product sentences pass unchanged; old records are shown through `Show`, never
   rewritten. Not changed (outside the list): the move service's errors, Docker reading texts on Services (shown through
   `Show`), fleet-recovery preflight blockers, the fencing API, the host agent's own `LastError`.
8. **A failed agent update** (update, answer 1): the master asks the agent about each open agent update every 30 s; the
   agent's failure closes the record with its sentence; 10 minutes of silence from the node (from the update or its last
   contact or this master's start, whichever is later) ends it Failed with the master's cause (`ErrorCode`
   `node_unreachable`); a terminal status the agent reports later replaces only that end (fix round); the reference is on
   disk, so a restart of the master is covered by the same path. A record from before this phase reads "The agent has not reported the target
   build."
9. **The revoked date needed no backend change** (keys): `ApiKeyRecord.RevokedAt` has always been stored and is what marks
   a key revoked.
10. **"Used by"** (keys, 7.37, AC-04) lists the models that name a token (by name, as a start reads it) and the Model
    Almanac pairing credential, and (fix round, D4) the running downloads, moves and restores started with the token: they
    record its name, never its value; old records without a name are not listed. Renaming a token a model
    names breaks its next start: the Edit dialog says so (not in the design).
11. **Add key and the token form are the page's own dialogs**, not `ConfirmDialog`: the created view refuses Esc until "I
    have copied it" is ticked, and the forms check as you type.
12. **A model's kind** (connect, D-04) is read from `PoolingDetection.Detect` (no stored data): an embedding model at
    `/v1/embeddings` with `input`, a reranker at `/v1/rerank` with `query` and `documents`; both left out of the VS Code
    entry. Ollama keeps its settings for an embedding model (its `/api/embed` route serves it).
13. **A Failed model that starts on request stays callable** (connect, missed 5): the gateway starts a Stopped or Failed
    model on request (`ProxyHandler`), so it stays under "Start when a request names them".
14. **Stable names** stay on Connect as a fourth group of the same table (the design does not draw them; the product lists
    them today).
15. **MCP's tool counts are the catalog's**: 30 tools, 4 destructive (the design counted 26 and 3 from an older tree).
16. **Releases** pages 7, 10, 25 or 50 rows (7 by default); the list is a section index of buttons; `ReleaseNotes.Load` keeps
    a release with a short or missing commit id (it dropped it).
17. **Answer 3**: still refused; "This recipe needs llama.cpp in a container; <node> runs llama.cpp as a native process.";
    the row "Digest matches" with "The node checks that the image is approved when the model starts".
18. **Lead**: on `/models` up to 1500 px an off button's reason sits above it (a held model pushed the table 9 px past its
    card at 1366); every routable page is rebuilt, so the old-frame theory of `ShellMarkupTests` is removed.

## 5. Checks of the whole phase

Run by the finish package on the final product code (image of 49c8d47 for the full state, of 9969598 for the other two;
later commits change tests, notes and screenshots only), port 8092, loopback. Logs: `work/briefs/p7-checks/` (outside the
repository). "Full" is `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail`;
"run 2" is `attention,operate,backups,restored,unlisted,access,updatefail`.

| Check | Result |
|---|---|
| `check.py --no-others`, the 86 rebuilt routes of phases 1 to 7, 400/1366/1920, dark and light, full | 0 problems |
| `contrast.py --no-others`, same routes, full | 27,700 text nodes, 0 under the floor |
| `keys.py`, full | 186 of 186 |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress`, full | 86 routes; the top bar fits at every width |
| `check.py` / `contrast.py`, the 18 phase 7 routes, run 2 | 0 problems; 4,680 text nodes, 0 under |
| `check.py` / `contrast.py`, 16 phase 7 routes, calm fleet | 0 problems; 2,326 text nodes, 0 under |
| `dotnet build tests/MirbadLLM.UnitTests` | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests`, the whole project, twice on the final tree | 7,049 tests: 7,035 passed, 14 skipped, 0 failed, both runs (6,896 at the start of the phase) |
| Lead, the merged tree after wave 2 and after wave 3 | 7,003 and 7,040 tests, 0 failed |

Page height at 1366 x 768: every phase 7 route 768 (1.00x) in all three states, except Backups (calm 1.10x, `backups`
1.16x, run 2 1.23x, full 1.32x: the attention banner and "A restore is running" are page-level messages KIT keeps open),
Restore's Choose step with the demo's file (1.10x; 1.17x in the full state, measured with the layout applied in the page
before the image was built), `/nodes/demo-bad` 1.06x, `/nodes/demo-dark` 1.45x once its update ended (phase 6's rule: a
node that cannot be updated from here opens the lines to run by hand). Every route 1.00x at 1920 x 1080.

## 6. Coverage and findings

`phase7/coverage.md`: 232 rows. `cov/60-ops-access.tsv` 120 of 120 met; `findings/60-ops-access.tsv` 23 met, 1 partly
(AC-04: a running download's token cannot be listed); the seven cross findings partly (met on this phase's screens, by the
rule of phases 4 to 6); `changes.md` section 7 47 met, 1 partly (7.37, the same cause as AC-04); `missed.md` section 7 30 of
30 (24 items and 6 "Not verified" lines); the owner's answers 1 to 3 met. 176 rows seen in the browser, 2 by the check
scripts only, 52 by tests only (states the demo cannot produce, listed in the file), 2 by reading the code only (two "Not
verified" lines).

## 7. Where the build differs from the design

- **Height**: Backups 1.32x in the full demo state (two page-level messages); `/nodes/demo-dark` 1.45x once ended.
- **Not drawn, the product has no data**: the files table's Secrets column (each file would have to be opened), a running
  download in Tokens' "Used by", "1:42 so far" and "4 min ago" under a model's state on Connect, the "Merged pull requests
  on GitHub" button on Releases (the product does not know the repository's address).
- **Words follow the product**: a Failed model that starts on request is listed as callable; MCP counts 30 tools and 4
  destructive; the restore's job and row words are the product's.
- **Drawn more than the design**: a reranker on Connect, the stable names group, the rename warning on a token a model
  names, the empty-name reason on Create key.
- **Pagers**: Releases 7, 10, 25, 50 (no "Fit the window"); MCP tools 10 rows at every width; Backups' files 5 by default.
- **Docs links** of Backups' Setup items go to the docs site's home with the page named in the link (the product links no
  docs page by address today; `BackupPages.DocsLink`, marked `shortcut:`).
- **Restore's steps** are buttons with `aria-current="step"`, not tabs; the group targets sit in the models card's tool row.
- **Fleet recovery's "no CA"** is said at the preview step, which already refuses such a file, so Install's own "no CA"
  reason never shows.

## 8. What is left

- The owner's decisions of 23 Dec were built in the fix round (`work/briefs/phase7-fix.md`, report
  `work/briefs/phase7-fix-report.md`): admin login for the schedule and Delete, token names on running work, 16 review items.
  The demo seed stays for phase 8 (D3).
- Backups in the full demo state is 1.32x at 1366 (section 5).
- Backups' Setup "System message" (a collapsed Details, kept from today) prints the host agent's raw message, which can
  name an internal route ("BackupMountGet").
- Rows resting on tests only: a configured NAS share (Connected, Not mounted, Disconnect), a Delete that succeeds (the
  demo's folder is read-only), saving the schedule, fleet recovery, a restore that fails, a refused copy, the controller
  restarting mid-update, a short or missing commit id, the recipe wording of answer 3 (needs a recipe upload).
- `MainLayout`'s old-frame branch, `wwwroot/app.css` rules of the old pages, `NodeSelector`'s markup: unused, for phase 8.
- `src/MirbadLLM.Web/DevSeed.cs` is a Development-only seed for the demo (refused in any other environment); phase 8 may
  move it next to the demo.
