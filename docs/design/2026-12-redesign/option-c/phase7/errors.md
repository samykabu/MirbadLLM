# Phase 7, package errors (wave 1): recorded failures in plain words

Owner's answer 2 on phase 6 (`work/briefs/build-phase7.md`), review finding XC-05, BUILD-PHASE7 contract 1.
Branch `redesign/c-phase7-errors`, worktree `work/c-p7-errors`, preview port 8093.

## 1. What the package is and its state

**Done** (see section 5 for what the lead does at merge). The services that store or return failure text now write the one
pattern (the object, the cause in plain words, the next step); the exception goes to the log with the existing logger.
Records stored before this phase are not rewritten: the pages print them through one mapping, `FailureText`.

Where a recorded failure was written as raw text, before and after (file:line is the line after this package):

| Service | File:line | Before (stored or returned) | After |
|---|---|---|---|
| A node's last error (Offline / Pending takeover reason "Last error: …") | `src/MirbadLLM.Orchestration/Nodes/NodeStatusCache.cs:697-713, 911-914` | `failure.Message`, `"{code}: {message}"`, `"http2_not_negotiated: …"`, `"No agent client: …"` (e.g. "The agent of node demo-old is unreachable: Connection refused (127.0.0.1:9447)") | `"demo-old did not answer. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again."`; an agent's refusal `"The agent of {node} refused the last request. {agent's sentence}"`. The exception is logged once per change (`Node {NodeId}: a call to its agent failed.`, Warning, with the exception). The last error is held in memory only (never stored), so no old raw text can reach a page. |
| Certificate rotation's last error (`NodeRecord.Rotation.Error`, stored in `nodes.json`) | `src/MirbadLLM.Orchestration/Pki/CertificateRotationService.cs:262-263, 419-420` | `ex.Message` | `"The certificate rotation of {node} stopped. {cause}. {next step}"`, abort: `"The certificate rotation of {node} could not be stopped. …"`; `RotationLog.StepFailed` keeps the raw message in the log (the abort path now logs it too). |
| Renewal problem (Degraded reason "Last renewal error: …") | `CertificateRotationService.cs:159` | the stored error as stored | the stored error through `FailureText.Show` (an old raw record reads in words). |
| CA rotation step error (`CaRotationNodeProgress.Error`, stored in the master trust document) and its audit line | `src/MirbadLLM.Orchestration/Pki/CaRotationService.cs:973-976` | `"{step}: {ex.Message}"` | `"The CA rotation stopped on {node} while {step}. {cause}. {next step}"` in the record and the audit detail; the log line keeps `"{step}: {ex.Message}"`. |
| Node API refusals (`NodeApiException`, problem+json `detail`) | `src/MirbadLLM.Web/Api/NodeApiEndpoints.cs:378, 697, 740, 806`; `src/MirbadLLM.Web/Api/NodeAgentUpdates.cs:106` | `ex.Message` of the registry's or the validators' exception (ArgumentException carried " (Parameter 'node')"); "The agent refused the update: {agent message}" | `FailureText.Of(ex)` (the product's sentence, without the parameter name; a transport error in words); "The agent of {node} refused the update. {agent's sentence}". Code, status and `extensions` unchanged. The fleet update's `skipped` map carries these messages, so it reads the same way. |
| Backup run error (`BackupRunResult.Error`, held in memory, shown on Backup) | `src/MirbadLLM.Orchestration/Recovery/BackupScheduler.cs:99` | `ex.Message` | `"The backup was not written. {cause}. {next step}"`; `Log.BackupFailed` already logs the exception. |
| Backup directory check (becomes the run error) | `src/MirbadLLM.Orchestration/Recovery/BackupDirectory.cs:127` | `"{path} is not writable by mirbadllm (uid 1654): {ex.Message}"` | `"{path} is not writable by mirbadllm (uid 1654). {cause}. {next step}"` |
| Backup destination status and test (shown on Backup, feeds the run's "destination" refusal) | `src/MirbadLLM.Orchestration/Recovery/BackupDestination.cs:225, 233, 438-440` | `"The host agent did not answer: {ex.Message}"`, `"…could not report the backup mount: {ex.Message}"`, `ex.Message` | the same object sentence, then `FailureText.Of(ex)` |
| Restore job error (`RestoreJobSnapshot.Error`, in memory) | `src/MirbadLLM.Orchestration/Recovery/RestoreJobService.cs:353` | `ex.Message` | `"The restore stopped. {cause}. {next step}"` (`Log.Failed` logs the exception) |
| Restore rows and notes | `RestoreJobService.cs:536, 589, 661, 729, 779-780, 786-787, 895, 922-923, 1004, 1014-1015, 1027-1030` | `"Start failed: {ex.Message}"`, `"Left stopped: …({ex.Message})"`, a download's `ex.Message`, `"Managed services … were not restored: {ex.Message}"`, … | `FailureText.Of(ex)` in each (product sentences pass unchanged); new `Log.StepFailed` ("Restore {JobId}: a step for {Subject} failed.", with the exception) where nothing logged it before. |
| Fleet recovery install error (`FleetRecoveryStatus.LastError`) | `src/MirbadLLM.Orchestration/Recovery/FleetRecovery.cs:456` | `"The install failed: {ex.Message}"` | `"The fleet recovery was not installed. {cause}. {next step}"` (`Log.InstallFailed` logs it) |
| MCP tool errors (tool error text, `reason` of `mirbad_list_downloads`) | `src/MirbadLLM.Web/Mcp/MirbadMcpTools.cs:188, 206, 396, 424, 558, 649, 792, 824`, `MirbadMcpTools.Recipes.cs:47, 70`, `MirbadMcpTools.StableNames.cs:53`; helpers `Plain` / `Refusal` / `LogRefused` at `MirbadMcpTools.cs:831-849` | `ex.Message` (and `"The logs of model '{id}' could not be read: {ex.Message}"`) | `FailureText.Of(ex)`; the downloads reason and the download refusal name the node ("The downloads on node 'dgx' cannot be read now. …", "Download '{folder}' on node '{node}' cannot be read now. …"). When the plain text hides something, the exception is logged (`An MCP tool call failed; the client was told the cause in plain words.`). Response shape, `isError`, content type, every structured field and its name unchanged; the many refusals that were already product sentences (not found, validation, operator scope) are unchanged. |

Pages that print a recorded failure, now through the mapping (one call each; files other packages built):

| Page | File:line | What |
|---|---|---|
| Node page, Settings, certificate card "Last error" | `Components/Pages/NodeDetail.razor:1266` | `FailureText.Show(rotationError, "The certificate rotation stopped")` |
| Node page, Settings, CA rotation card "Last error" | `Components/Pages/NodeDetail.razor:1304` | `FailureText.Show(caError, "The CA rotation stopped on this node")` |
| Nodes and the node page: the rotation alert and its detail | `Components/Pages/Nodes.razor:924` (row merge), `Components/Pages/NodeDetail.Data.cs:634` | `RotationError = FailureText.Show(record.Rotation.Error, "The last certificate rotation failed")`; the alert's detail prints that text (it names the rotation), not "The last certificate rotation failed: {raw}". |
| Services (page and node tab): a refusal, a service row's error, the host agent's detail, discovery problems | `Components/Ui/NodeServices.razor:636, 802, 817, 831, 999, 1126` | `FailureText.Show(…)` |

The node page's and Nodes' "Last error: …" reason lines are written by `NodeStatusCache` in the pattern already and live in memory
only, so the pages print them as they are (`NodeDetail.ReasonText` unchanged).

## 2. What another package may call or rely on

**The mapping.** `MirbadLLM.Orchestration.FailureText` (static class, `src/MirbadLLM.Orchestration/FailureText.cs`; the
Web project and the pages reach it with `@using MirbadLLM.Orchestration` or the full name):

- `public static string FailureText.Of(Exception exception)` — for a **new write**: the cause in plain words followed by the
  next step, e.g. `"The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again."`.
  A product sentence (an exception the product throws with its own words) is returned unchanged, without an
  ArgumentException's " (Parameter 'x')"; a framework fault is named by its kind
  (`BenchmarkJobResults.PlainCause`). The caller writes the object first and logs the exception itself:
  `$"The restore stopped. {FailureText.Of(ex)}"`.
- `public static string? FailureText.Show(string? recorded, string? subject = null)` — for a **page printing a stored
  text**: a raw text stored before this phase (socket error, HTTP status line, TLS failure, timeout, name lookup, an
  exception type or stack) comes back in plain words, after `subject` ("{subject}. {cause}. {next step}") when a subject is
  given; a text already in words (written by `Of`, or a product sentence) comes back unchanged; null and blank come back as
  they are. Mapping twice changes nothing (`Show(Show(x)) == Show(x)`, tested).

**Backup package (wave 2).** `Pages/Backup.razor` (and the new `Restore.razor`) print a job's failure through
`FailureText.Show`, one call each:

- the last run's error: `@FailureText.Show(last.Error, "The backup was not written")` (today `Backup.razor:65` prints `@last.Error`);
- a restore job's error: `@FailureText.Show(job.Error, "The restore stopped")` (today `Backup.razor:543` prints `@job.Error`);
- a restore row's detail and a note, if the page prints them: `@FailureText.Show(row.Detail)`, `@FailureText.Show(note)`;
- the destination's problem and test message (`BackupDestinationStatus`, `BackupDestinationTestResult.Message`) and
  `FleetRecoveryStatus.LastError`: `@FailureText.Show(text)`.

The services already store plain text from this package on (`BackupRunResult.Error`, `RestoreJobSnapshot.Error`, the rows
and notes); `Show` is there for a text stored or held from before (a backup run result is in memory, so after the upgrade
only the restore and backup files the backup package reads could carry old text) and for any text a host agent of an older
build sends.

**Update package (wave 3).** A failed agent update's cause, when the master writes it: `$"The update of {node} ended: Failed. {FailureText.Of(ex)}"`
(or the agent's own operation message after "The agent reported:", phase 6 actions decision 10); a page printing a stored
cause: `FailureText.Show(cause, "The agent update failed")`.

No `data-testid` was added or renamed.

## 3. Decisions and differences

1. **One mapping, built on the one that existed.** `BenchmarkJobResults.PlainCause` / `PlainReason` (owner decision 3 on
   phase 3) already cleaned job errors. `FailureText` puts its rules (connection refused, name lookup, no route, cut
   connection, timeout, TLS, HTTP/2, a certificate the master refused, no agent client, HTTP status, disk full, permission
   denied) in front of them and falls back to them, so benchmark and job texts are unchanged and new code calls one class.
2. **The pattern is three short sentences.** "{object} {what happened}. {cause}. {next step}." A colon chain ("Last error:
   x: y: z") is gone from these records. The rules say the address when they have it (the operator acts on it) and end
   with a step ("…, then try again.", "Re-pair the node, …", "Free space on it, …", "Look at the agent's log on the node…").
3. **"Connection refused" is worded for the agent.** The services that store these errors talk to a node's agent (or a host
   agent), so the rule says "The agent at {address} refused the connection. Check that the agent runs on the node, then
   try again.", as the owner's example. The brief's "then Retry" names a button the pages do not have everywhere; the text
   says "then try again".
4. **Product sentences pass unchanged.** A refusal the product words itself (node API refusals, MCP validation and
   not-found refusals, `ModelBusyException`, `NodeUnavailableException` without a transport error) keeps its words; only
   the " (Parameter 'node')" an ArgumentException appends is dropped. That is why most MCP and node API texts are unchanged.
   An exception of a type the product defines (`HostServiceException`, `NodeUnavailableException`, …) counts as the
   product's sentence even when it was never thrown (`Task.FromException`); a framework exception only when the product
   threw it (`BenchmarkJobResults.PlainCause`'s rule).
   The rules match the transport's own wording, never a bare "Permission denied": a host agent's sentence such as "mount
   error(13): Permission denied — check the username and password." keeps its own step (`BackupDestinationTests`).
5. **The rotation alert's detail** on the node page prints the stored text (it names the rotation) instead of
   "The last certificate rotation failed: {raw}". The alert's bold title "Certificate rotation failed" stays.
6. **Not changed (outside answer 2's list, or not a stored failure):** the move service's notes and errors
   (`MoveService*.cs`, the model page prints them; a later phase), `HostServiceManager`'s "Could not list containers: …" /
   "Could not read it from Docker: …" (printed through `Show` on Services, so a socket error reads in words, but the record
   keeps the text), the fleet-recovery preflight blockers ("nodes.json cannot be read (…)"), the fencing API
   (`FencingApiEndpoints.cs:57, 85`), `HostAgent`'s own `LastError` of the backup mount (another process; shown through
   `Show` where Backup prints it, once the backup package does).

## 4. Coverage

XC-05 (`_src/findings/00-cross.tsv` row 5): **partly**, by service — met for the services of answer 2 below; the rest of
XC-05 (chat, almanac, evidence, model settings, model, job runner) was met by phases 2 to 5 or is outside this phase.

| Service of answer 2 | State | Test |
|---|---|---|
| The mapping (raw samples, real exceptions, product sentences, mapping twice) | met | `FailureTextTests` (18 raw samples incl. "Connection refused (127.0.0.1:9447)", Windows "actively refused it", `HttpRequestException` messages, TLS, HTTP/2, HttpClient.Timeout, name lookup, HTTP 503/401, exception type + stack, disk full, permission; a real refused connection to a closed port) |
| A node's last error | met | `NodeMonitorTests.ANodesLastError_IsStoredInPlainWords_AndTheExceptionGoesToTheLog` (a real refused connection; the reason in words; the log has the exception) |
| Certificate rotation's last error (new write and an old record) | met | `CertificateRotationTests.ARotationsLastError_IsStoredInPlainWords_AndAnOldRawErrorReadsInWords` |
| CA rotation step errors (record and audit line) | met | `CaRotationTests.AnOfflineNode_KeepsBothRootsOnTheMaster_…` (assertions added: plain record, the audit detail equals it) |
| Node API refusals | met | `NodeApiTests.Patch_InvalidValue_Is400_AndChangesNothing` (assertions added: code kept, no parameter name or exception text in `detail`, 10 cases) |
| Backup job errors | met | `BackupSchedulerTests.AFailedWrite_IsReportedInPlainWords_AndTheExceptionGoesToTheLog` |
| Restore job errors | met (rows; the job-level error by reading the code) | `RestoreModesTests.ConfigurationImport_AStartThatFails_IsReportedInPlainWords` |
| MCP tools' error text | met | `McpEndpointTests.ANodeThatStopsAnswering_IsDescribedInPlainWords_WithTheResponseShapeKept`, `McpEndpointTests.ARefusalOfEachToolFamily_KeepsTheErrorShape_AndNamesTheObjectAndTheNextStep` (nodes, models, jobs, stable names, recipes, operator scope; `isError`, one text item) |
| Pages print stored raw text in words | met | `NodesPageFullTests.Detail_SettingsTab_ShowsRawErrorsStoredBeforeXc05_InPlainWords` (certificate and CA cards), `NodesPageTests.Merge_ReadsARawRotationErrorStoredBeforeXc05_InPlainWords` (Nodes rotation alert), `ServicesPageTests.ARefusalWithATransportError_ReadsInPlainWords` |

Seen in the browser at 1366 dark (`DEMO_STATES=attention,operate`, port 8093): the offline node `demo-old` reads
"Last error: demo-old did not answer. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the
node, then try again." under "What needs you on demo-old", and "Last error: demo-old did not answer" in the object bar
(`phase7/errors-node-1366.png`); Nodes shows the same line for demo-old; `demo-edge` and Services show no recorded failure in
this state (no change to see there). The certificate and CA cards with a stored error, and a Services refusal with a
transport error, cannot be produced by the demo: bUnit only (tests above).

Checks on the rebuilt routes in that state: `check.py --only nodes/demo-old,nodes,nodes/demo-edge,services --no-others`
0 problems (400, 1366, 1920, dark and light; heights at 1366: demo-old 1.00x, Nodes 1.76x with 8 nodes, owner answer 4
accepts it; demo-edge 1.23x; Services 1.00x); `contrast.py` same routes: 1238 text nodes, 0 under the floor; `keys.py`: 186 of
186 checks passed.

## 5. For the lead

- No `c.css` rule, no hook, no route change. No demo state needed: `attention`'s offline `demo-old` shows the new last error.
- Files of other packages touched, one line each: `Pages/NodeDetail.razor` (2), `Pages/NodeDetail.Data.cs` (1),
  `Pages/Nodes.razor` (1), `Ui/NodeServices.razor` (6 prints + one `@using`). Tests touched in other areas: assertions added to
  `CaRotationTests`, `NodeApiTests`; new tests in `NodeMonitorTests`, `CertificateRotationTests`, `BackupSchedulerTests`,
  `RestoreModesTests`, `McpEndpointTests`, `NodesPageFullTests`, `NodesPageTests`, `ServicesPageTests`; a `StartFailure`
  knob on `RestoreModesTests.NodeScriptedRuntime`.
- Tests: `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors. Last full run (`dotnet test tests/MirbadLLM.UnitTests`):
  6,928 total, 6,913 passed, 14 skipped, 1 failed: `LogsTests.LeavingThePage_ClosesItsStream` ("closed 0 of 1 stream", a
  timing wait under the loaded full run; the Logs page is not touched here). It passed in the run before (6,896 total, the
  only failure then was `BackupDestinationTests.Apply_WhenTheAgentRefuses_ThrowsItsMessage`, fixed by decision 4's rule) and
  passes alone (`LogsTests`, 26 of 26).
- The backup package must print `last.Error`, `job.Error` (and rows, notes, destination text) through `FailureText.Show`
  (section 2); `Backup.razor` was not edited here.
