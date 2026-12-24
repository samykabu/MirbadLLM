# Users and roles: progress note

Brief: `work/briefs/users-roles.md`. Branch `feature/users-roles`, pull request into `main` (not merged by us).
Delete this file in the last commit, once the report holds everything.

## Design

- **Roles**: `UserRole` Viewer < Operator < Admin (Core). `RoleGate` (Core) holds the role of the console user whose
  action runs now (AsyncLocal). It is set for every signed-in HTTP request (middleware) and every Blazor event (circuit
  inbound-activity handler), read fresh from the user store each time. Services call `RoleGate.Demand(role)`.
  No console user (background work, `/v1`, `/mcp`) = no gate, as today.
- **/api**: one table (method + route pattern -> role). A route that is not in the table needs Admin; a test walks the
  real endpoints and fails when one is missing from the table.
- **Pages**: a page names the role it needs; `Routes.razor` shows "Needs the ... role" in place of the page (403).
- **Buttons**: `ActionButton Needs="UserRole.X"` turns itself off with the reason. The service gate is what counts.
- **Users**: `users.json`, `JsonUserStore`. The first Admin is made at boot from the admin password and has no own hash
  until they change their password; until then the admin password is their password. Afterwards the admin password is
  the emergency login (audited). Unreadable `users.json`: never overwritten, only the emergency login works.
- **Mail**: `MirbadLLM:Mail:*` with `PublicUrl` (links in mail never use the request's Host header).

## Decisions where the brief was open

- Emergency login works only while that first Admin is turned on and still an Admin.
- `IAdminReauthenticator` actions need Admin, also where the table gives the area to Operators (move of a running
  model, force-commit, unplace of a running model, capability check).
- Stable names: Operator (nearest row: Models).

- `/models/new` and `/models/install` need Operator; `/access/keys`, `/access/tokens`, `/access/users` and `/almanac-publisher` need Admin.
- `/api/audit`, backup downloads, backup test/preview, storage cleanup and agent updates need Admin; `/api/downloads/inspect` Operator;
  `POST /api/nodes/{id}/fit` Viewer (a calculation).
- The "/v1 open" chip shows to Admins only: it leads to API keys.

## Status

- [x] Core, sign-in pages, `/api` table, service gates, Users, Profile, gating per page, backups
- [x] Demo (one user per role, `demo-password`; mail to the log; state `firstrun`), ui-check signs in (`UI_USER`), docs (`docs/users.md`)
- [ ] Tests twice green, ui-check per role, screenshots, security review, PR, report

## Mutating actions (the method checks the role; `Auth/RoleGateTests.cs` walks this list, `Auth/ApiRoleTests.cs` every `/api` route)

**Operator**: `JsonModelRegistry` Upsert, Delete; `ModelArtifactCleanup.DeleteModel`; `StableNameSettings` Save, Delete;
`RemoteModelRuntime` Start, Restart, Launch, Stop; `RemoteHuggingFaceDownloader` Start, Cancel; `RemoteModelFolders.Delete`;
`MoveService` StartMove, Cancel, Unplace (a running model: Admin); `AgentOperationRunner.Submit`; `ModelJobService` StartBenchmark,
StartTuning, Cancel, CancelOnNode, CancelJob, ApplyTuningCandidate, QueueScenarioPlan, CancelScenarioPlan, RetryScenarioRecovery;
`BenchmarkStore` DeleteBenchmark, DeleteTuning, ArchiveScenario, SaveReviewedRevision, SaveSuite, RecordReview;
`ModelStartService` Start, Cancel.

**Admin**: `MoveService.ForceCommit`; `DeploymentQualificationService.Probe`; `AlmanacPublisher` Pair, PairAgain, Unpair, Withdraw,
Publish; `JsonTokenStore` Add, Update, Delete, Export, Import; `JsonApiKeyStore` Create, Revoke, UpdateScopes, Delete, Import;
`HostServiceManager` AddToWhitelist, RemoveFromWhitelist, UpdateWhitelist, Run, SetAutostart; `AgentUpdateSettingsStore.SetAutomatic`;
`CertificateRotationService` Rotate, Abort; `CaRotationService` Start, CloseEarly; `TakeoverService` TakeOver, Continue;
`BackupScheduler` SaveSchedule, UseConfiguration, DeleteFile, RunNow; `BackupService.Create`; `BackupDownloadTokens.Issue`;
`BackupDestinationManager` Test, Apply, Disconnect; `RestoreJobService` Start, Cancel, Clear; `FleetRecovery.Install`;
`NodeAdminService` CreateJoinToken, ExpireJoinTokens, Approve, Reject, SetDraining, Patch, Revoke, StartAgentUpdate, PushAgentUpdate,
UpdateOutdatedAgents, SetAutomaticAgentUpdates; the Restore page's preview; storage cleanup (`IAdminReauthenticator`);
`UserAccounts` List, Add, SetRole, SetEnabled, SendLink.

**Everyone, for themselves**: `UserAccounts` ChangePassword, ChangeEmail; the Playground's chat with a Ready model.

Not checked there on purpose: `JsonNodeRegistry` (the monitor writes it), `PublicationLedger`, `JsonUserStore`; their callers above are.
