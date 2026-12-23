# Phase 7, package keys: API keys, Tokens and the token picker

Branch `redesign/c-phase7-keys`, cut from `redesign/c-phase7` at 8bd5e8c. Files:

- `src/MirbadLLM.Web/Components/Pages/ApiKeys.razor` and `.css` (rebuilt), `Pages/Tokens.razor` and `.css` (rebuilt),
  `Ui/TokenPicker.razor` (same-tab link, option C classes inside a rebuilt page).
- Backend: `src/MirbadLLM.Orchestration/Multinode/ContainerCredentials.cs` (`UsesOf`, `SavedTokenUse`).
- Shared, small, outside my files: `src/MirbadLLM.Web/UiFormat.cs` (`ShortDateUtc`, one method; section 3 says why).
- Tests: `tests/MirbadLLM.UnitTests/Auth/ApiKeysPageTests.cs` (rewritten to the new markup, 24 tests),
  `Web/TokensPageTests.cs` (rewritten, 10), `Multinode/SavedTokenUsesTests.cs` (new, 2), `Auth/JsonApiKeyStoreTests.cs`
  (2 new), `Web/PagerTests.cs` (`ApiKeys_ArePaged` counts key rows, not the group row).

Fix round, owner's decision D4 (branch `redesign/c-phase7-fix-tokens`): `Core/Downloads.cs`, `Core/Ownership.cs`,
`Core/SavedTokens.cs` (`NameOfAsync`), `Orchestration/Agents/AgentOperationReferences.cs` and `AgentOperationRunner.cs`,
`Multinode/RemoteStorage.cs`, `MoveService.cs`, `Recovery/RestoreJobService.cs`, the three pages that read a token
(`ModelEditor.razor`, `MoveModelDialog.razor`, `Restore.razor.cs`), `Pages/Tokens.razor`, `Web/DevSeed.cs` and
`deploy/demo/demo.sh` (`DevSeed:RestoreToken`). Section 3 "D4" says what is recorded where. Checked: the new tests
failed before the change and pass; `check.py` and `contrast.py` on `/access/tokens` in the full demo state, 0 problems,
224 text nodes, 0 under; 768 px at 1366 (1.00x); "Restore job" seen under huggingface at 1366 dark, in Used by and in
Delete.

## 1. State

Done. API keys and Tokens are option C pages, the token picker opens Tokens in the same tab, and the two backend items
are settled (one needed no change, section 3). Seen in the browser in `access`, `attention,operate,access` and the calm
fleet; checks below. Full test run: section 5.

Checks run (my container `mirbadllm-p7-keys` on 8093, image of this branch):

- `DEMO_STATES=attention,operate,access`: `check.py --only access/keys,access/tokens,keys,models/new --no-others`
  **0 problems** (400, 1366, 1920, dark and light; 10 dialogs opened and closed with Esc on each keys route, nothing
  changed: the stamp read "3 active · 2 revoked" before and after); `contrast.py` same routes **952 text nodes, 0
  under the floor**; `keys.py` **186 of 186**.
- Calm fleet (no keys, no tokens): `check.py` same four routes **0 problems**; `contrast.py` **482 text nodes, 0 under**.
- `DEMO_STATES=access` (an earlier image of this branch): `check.py` and `contrast.py` on `access/keys`,
  `access/tokens`, `keys`: 0 problems, 686 text nodes, 0 under; `keys.py` 186 of 186.
- **Height (KIT rule 1):** `/access/keys`, `/keys`, `/access/tokens` 768 px at 1366x768 (1.00x) and 1080 at 1920 in all
  three fleets, also with the maintenance banner of `attention`. At 400 px the keys page is 1,368 px and Tokens 1,290
  (one column; not a rule-1 figure). The keys table fits 374 px at 400 (measured: 81 + 105 + 82 + 105 px).
- `/models/new` (the picker's page) is 814 px (1.06x) in the calm fleet and 1,118 (1.46x) with `attention,operate`'s
  banner at step 1; my change does not touch step 1. `check.py` ok on it.

Seen at 1366 dark (Playwright, screenshots looked at), each state also at 400 dark: the list; Add key form, name taken,
no scope, first key (calm fleet: "This is the first key for /v1 and /metrics"), created (Copy → "Copied. Paste it into
the client now."; Esc pressed three times and a click outside: the dialog stays open with the key; Done off with its
reason until ticked; Done → toast "ci-staging is in the list: Active, Inference, created 22 Dec 19:06 UTC.", focus on
Add key, the key gone from the page), Edit scopes unchanged / changed ("Open WebUI loses Inference", "Inference →
Metrics") / none ticked, Revoke (then confirmed on the key I made: toast with the revoked time, row under Revoked),
Delete (confirmed on the same key: back to 3 active · 2 revoked). Tokens: the list with `fake-gated` naming
`huggingface`; Add form, no value, name taken, saved (toast, focus on the new row's Edit button); Edit with a rename of
`huggingface` (the rename warning), Esc (focus back on that row's Edit); Delete in use (the model and what happens) and
not in use; Deleted meanwhile (the token deleted from a second page while the first had its Edit open: the callout,
"Save as a new token", name kept). API keys at 1366 light. Restore (`/backup?tab=restore`, old page): the picker as
before with "Manage tokens", old look kept. Add model step 2 › Download from Hugging Face: the picker is `c-input`, the
link `c-hint` "Manage tokens"; pressing it opens `/access/tokens` in the same tab (one page in the context).

Committed screenshots (`phase7/`): `keys-keys-1366.png` (key column blurred), `keys-tokens-1366.png` (token hints
blurred), `keys-created-1366.png` (the new key blurred; the key was made in my container and then revoked and deleted).

Not checked: a browser close of the created view by a second Esc (Chromium did not close it in three presses here; the
reopen path is covered by a bUnit test only); a refused copy in a real browser (headless Chromium copied; the refusal is
a bUnit test); a store write failure (`IOException`) on any action (code read only); the "already revoked" and "active
again" refusals of Revoke and Delete (need two admins at once; code read, the scope refusal has a bUnit test).

Secrets: after a run of the flows above in `DEMO_STATES=access` (a key created, copied, revoked and deleted; a token
saved with a made-up value and deleted), the demo's logs (`/tmp/mirbadllm-demo/logs/*.log`, 246 lines) hold no full
key (`ssk_` and 20 or more characters: 0) and no token value (`not-a-secret`: 0), and the master's data folder holds
neither in plain text; the master logged "API keys: deleted revoked key 'ci-staging' (<id>, Inference scope)".

## 2. What another package may rely on

- **Addresses.** `/access/keys` and `/keys` (API keys), `/access/tokens` (Tokens). Both pages carry `[RebuiltPage]` and
  sit in `<CPage>`; each has its own `PageHeader` title ("API keys", "Tokens"). Neither uses `Ui/AccessHeader.razor` any
  more (the file is untouched; the connect package deletes it in wave 3, contract 4).
- **Active-key count** in the head of API keys: `[data-testid=keys-stamp]` "3 active · 2 revoked · times in UTC" ("no
  keys yet" with none). The sub-menu's own count (`subnav-count-keys`, phase 1) is unchanged.
- **TokenPicker** (contract 3): parameters unchanged (`Value`, `ValueChanged`, `Id` required, `TestId`, `DescribedBy`,
  `Disabled`); none added. Its link `[data-testid={TestId}-manage]` is `href="access/tokens"` in the same tab: "Add a
  token" with no saved token, "Manage tokens" otherwise. It takes the cascading `UiKit`: inside `CPage`/`CScope` the
  select is `c-input` and the link `c-hint`; elsewhere (Backup today) `form-select` and `token-picker-manage` as before.
- **`ContainerCredentials.UsesOf(IEnumerable<ModelDefinition> models, string tokenName)`** →
  `IReadOnlyList<SavedTokenUse(string ModelId, string UsedFor)>`: the models whose start reads that saved token (same
  runtimes and fields as `ResolveAsync`: SGLang, NIM, TensorFold, Basalt; `Container.SecretEnv` values and
  `Container.RegistryLogin.TokenName`, ignoring case), `UsedFor` "secret variable HF_TOKEN" or "registry login for nvcr.io".
- **`UiFormat.ShortDateUtc(at, now?)`**: `ShortDate` in UTC ("2 Dec 06:14", the year when it differs).
- **`data-testid`s kept** where the element still exists: `add-key`, `add-key-dialog`, `create-key-form`,
  `field-key-name`, `field-key-scope`, `key-scope-*`, `create-key-submit`, `add-key-cancel`, `add-key-error`,
  `created-key-banner`, `created-key-value`, `created-key-copy`, `add-key-done`, `key-gate-warning`, `keys-table`,
  `key-row-{id}`, `scopes-{id}`, `status-{id}`, `edit-scopes-{id}`, `revoke-{id}`, `delete-{id}`, `edit-scopes-dialog`,
  `edit-scope-*`, `edit-scopes-picker`, `revoke-dialog`, `confirm-revoke-{id}`, `delete-dialog`, `delete-dialog-body`,
  `confirm-delete-{id}`, `keys-pager`, `keys-empty`, `keys-error`, `keys-intro` (now the Scopes list); `add-token`,
  `token-dialog`, `token-form`, `field-token-name`, `field-token-value`, `token-save`, `token-cancel`, `token-form-error`,
  `tokens-table`, `token-row-{id}`, `edit-token-{id}`, `delete-token-{id}`, `delete-token-dialog`,
  `confirm-delete-token-{id}`, `tokens-empty`, `tokens-intro` (now the table footer). New: `keys-page`, `keys-stamp`,
  `keys-group-active`, `keys-group-revoked`, `prefix-{id}`, `created-{id}`, `last-used-{id}`, `revoked-at-{id}`,
  `add-key-empty`, `keys-connect`, `key-name-error`, `key-scope-error`, `create-key-why`, `created-key-copy-result`,
  `created-key-copied`, `add-key-done-why`, `add-key-close`, `edit-scopes-loses`, `edit-scopes-change`, `keys-gate`;
  `tokens-page`, `tokens-stamp`, `used-by-{id}`, `add-token-empty`, `tokens-add-model`, `token-name-error`,
  `token-value-error`, `token-save-why`, `token-gone`, `token-rename-warning`, `delete-token-uses`,
  `delete-token-unused`, `tokens-where`.

## 3. Decisions, and where the build differs from the design

- **The revoked date needed no backend change.** `ApiKeyRecord.RevokedAt` has been stored since the first release
  (`JsonApiKeyStore.RevokeAsync` stamps it, backups carry the record as it is), and it is the only thing that marks a key
  revoked (`IsActive => RevokedAt is null`). So no revoked key without a date can exist, and the page has no "date not
  kept" wording: it would be code for a record that cannot be written. Two tests pin it: a revoke's date survives a
  reload, and a file of the format before keys held several scopes reads with its revoked date.
- **"Used by" lists models, the Model Almanac pairing, and the running downloads, moves and restores that use the
  token.** A model names a saved token by its *name* (not its id: `container.secretEnv` and `registryLogin.tokenName`,
  read by `ContainerCredentials.ResolveAsync` at start). A download, a move and a restore take the token's *value* when
  they are sent (`TokenPicker` binds the id, the page reads the value). Owner's decision D4 (fix round): they also record
  the token's *name*, never the value, so Tokens can list the running ones (see "D4" below). The Almanac publisher's credential is a
  saved token named `Almanac <portal>` (`AlmanacPublisher.SavedCredentialName`; also `… pending` during pairing): the
  page lists it as "Publishing, pairing with Model Almanac" and the delete dialog says publishing stops until paired
  again. No call to the Almanac: only the configured name is read.
- **Renaming a token a model names breaks its next start** (the model keeps the old name). Not in the design; the Edit
  dialog says so under the name when the name changes and a model uses the token (`token-rename-warning`).
- **Delete dialog of a token** lists each model with "names it for its secret variable HF_TOKEN. It keeps running; its
  next start fails until another token is chosen there." (checked in `ContainerCredentials.ResolveAsync`: a missing
  token refuses the start), each running download, move or restore that recorded the token's name with "keeps going: it
  already holds the value." (D4), and always "Downloads already running keep going: they hold the value. New downloads,
  moves and restores have to pick another token." (the product's sentence of today; it still covers downloads that
  recorded no name).
- **D4: where the token's name is recorded.** Downloads run on the node and their status comes from the agent, but the
  master already writes an operation reference (`operations.json`) for each download before it is sent, closed by
  `NodeMonitor` when the agent reports the download ended, and kept across a master restart. The name goes there
  (`AgentOperationReference.TokenName`, from `DownloadRequest.TokenName`, set by Add model's download only when a token
  value is sent). No agent or wire change, so old agents need nothing. Echoing it through the agent's `DownloadStatus`
  was the other choice: it would touch the protocol, three agent downloaders and the agent's own records for the same
  result. Tokens reads the open download references that carry a name and asks only those nodes for their downloads (3 s,
  as Overview does; a node that does not answer is left out), listing one while the node says queued or downloading,
  with its repo and bytes. A move keeps the name on its ownership record (`MoveDetails.TokenName`, `ownership.json`), a
  restore on its job (`RestoreJobSnapshot.TokenName`, in memory like the job). Each is left out of the JSON when null,
  so files written before read unchanged, and such records are simply not listed. Not listed either: a download started
  through the HTTP API or MCP (a raw token has no name), and the downloads a move or a restore starts (the move or the
  restore is listed instead). The names match ignoring case, as token names do; a token renamed after the start no
  longer finds them (the record keeps the old name). A move resumed after a master restart keeps its name though it no
  longer holds the value (`MoveService` keeps the value in memory only).
- **Add key and the token form are `<dialog class="c-ui c-dlg">` of the page, not `ConfirmDialog`**: the created view
  must refuse Esc until "I have copied it" is ticked, and the forms validate as you type. Esc is refused with
  `@oncancel:preventDefault`; a browser that closes a modal dialog on a second Esc anyway (Chromium's close watcher) fires
  `close`, and the page shows the dialog again while the key is unticked. A click outside a modal `<dialog>` does
  nothing (as `ConfirmDialog` in option C); today's page closed on a backdrop click, which AC-01 removes for the created
  view, and I did not keep it for the form either.
- **Create key / Save are off with a reason as you type**, so the old submit-then-error path is gone: empty name ("Create
  is off: the key needs a name.", not in the design), name taken, no scope; for tokens empty name, name taken, empty
  value for a new token. The store's own refusals still show in the dialog (`add-key-error`, `token-form-error`), e.g. a
  token name taken by another tab between typing and Save; the form keeps the name and the value then (AC-03, D-22).
- **Refused key changes** are a callout under the page head (`keys-error`, design state "Refused change"): scopes of a
  key revoked or deleted meanwhile, a revoke of a key already revoked or deleted, a delete of a key that is active, a
  file that could not be written. Each names the key, the cause and the next step, with Dismiss.
- **Outcomes** are toasts (`Toasts`), as the design's `data-toast`: Done ("X is in the list: Active, Inference, created …
  UTC."), Save scopes, Revoke (warn, with the revoked time), Delete key, Save token, Save changes ("its value was kept /
  replaced"), Delete token (warn when a model names it). The rows show the new state afterwards.
- **The created view's line** "Scope Inference. The client sends it as Authorization: Bearer <key>." (the MCP handler
  reads the same header, `McpApiKeyAuthenticationHandler`). Design: "Paste it into the client as …".
- **Scopes card footer** follows the gates (`HasAnyKeyAsync`): "/v1 and /metrics require a key.", "… are open until
  their first key exists." or one of each; the design printed the first only. A link to MCP setup is always there.
- **Revoke dialog** adds the key's last use ("It was last used 10 Dec 14:02 UTC." / "It has not been used."); Delete
  names the revoked date and which endpoint keeps requiring a key (only for Inference and Metrics keys; MCP always needs
  one). Cancel labels "Keep the key", "Keep it listed", "Keep the token" as drawn.
- **Order:** active keys newest first, then revoked keys most recently revoked first. The pager slices that list; the
  group row is drawn on every page a group reaches, with the group's total.
- **Focus (AC-05):** after Save, Save changes or Save as a new token the focus goes to that row's Edit button (also
  after a rename: the row keeps its id); after Cancel or Esc on an edit, back to that row's Edit; after Add cancelled,
  to Add token. On API keys focus returns to Add key, as today.
- **`UiFormat.ShortDateUtc`** is new in a shared file: `ShortDate` prints local time and the brief asks for UTC labelled
  in the column head (changes.md 7.33, 7.42). On the master (a container in UTC) both print the same.
- **TokenPicker text** stays "Add a token" / "Manage tokens" (the product's switch); only the new tab went.
- Design's "Install from recipe" link points to `/models/install`, Restore to `backup?tab=restore` (the backup package
  makes `/restore`; the lead may switch the link to `ObjectLinks.Restore` at integration).

## 4. Coverage

Rows of `_src/cov/60-ops-access.tsv` (line numbers of the file), then the findings, then the items. "bUnit" names a
test in `ApiKeysPageTests` (A), `TokensPageTests` (T), `SavedTokenUsesTests` (U), `JsonApiKeyStoreTests` (S).
Every item below needed only page work unless it says "backend".

| Row / item | State | How checked |
|---|---|---|
| cov 36 Hugging Face token picker on Restore (shared with backup) | met, my part: the picker; Restore's step 1 is the backup package's | seen at 1366 dark on `/backup?tab=restore` (old page, unchanged look); T `TokenPicker_LinksToTokensInTheSameTab_AndKeepsItsParameters` |
| cov 68 Access tabs with the active-key count (shared with connect) | met for my two pages: no AccessHeader, own titles; the count in the head of API keys; the sub-menu (phase 1) keeps its count | seen at 1366 and 400 dark; A `ThePageIsRebuilt_…`, T `ThePageIsRebuilt_…` |
| cov 102 intro: what each scope reaches; shown once | met: Scopes card; "shown once" in the table footer | seen; A `EmptyState_…` (gate sentence) |
| cov 103 page error callout (scopes of a revoked key; key active again) | met: callout under the head naming key, cause, next step | A `ARefusedScopeChange_NamesTheKeyTheCauseAndTheNextStep`; "active again" read in code |
| cov 104 "n active of m", Add key | met: stamp "3 active · 2 revoked · times in UTC", primary Add key… | seen; A `ThePageIsRebuilt_…` |
| cov 105 empty state | met: same text, Add key… and Connect a client | seen in the calm fleet; A `EmptyState_WhenNoKeysExist_OffersAddKeyAndConnect` |
| cov 106 keys table, pager | met: active first, revoked under a group row with the revoked date, Created and Last used in UTC columns, pager | seen; A `Table_ListsActiveKeysFirst_…`, `KeysTable_IsOptionCsTableInACard_…`; `PagerTests.ApiKeys_ArePaged` |
| cov 107 Edit scopes dialog | met: what the client loses, Save off with the reason (none, unchanged), gate warning | seen; A `EditScopes_SaysWhatTheClientLoses_AndWhySaveIsOff`, `EditScopes_ChangesAnActiveKey_…`, `AddingAnOpenEndpointsScope_…` |
| cov 108 Revoke dialog | met: same text plus the last use; toast with the revoked time | seen (confirmed on my own key); A `RevokeDialog_…`, `RevokeConfirmButton_…` |
| cov 109 Delete (revoked only) | met: names the key and its revoked date | seen; A `ActiveKey_HasNoDeleteAction`, `DeleteConfirmButton_…` |
| cov 110 Add key form | met: errors under the field, Create off with the reason, Inference ticked by default, gate warning | seen (name taken, no scope, first key); A `NoScope_…`, `ADuplicateName_…`, `TheFirstInferenceOrMetricsKey_…` |
| cov 111 Key created | met: stays until ticked, Done off with reason, refused copy says so | seen (Esc ×3, click outside); A `CreatingAKey_KeepsItOnScreen_…`, `Esc_DoesNotCloseTheNewKey_…`, `ARefusedCopy_…` |
| cov 112 Tokens intro | met: card note and table footer; "Where a token is picked" card | seen |
| cov 113 "n saved", Add token | met: stamp "4 saved · times in UTC", primary Add token… | seen; T `Save_…` |
| cov 114 empty state | met: same text, Add token… and Add model | seen in the calm fleet |
| cov 115 tokens table + Used by, Updated UTC | met: models, the Almanac pairing, and the running downloads, moves and restores that recorded the token's name (D4, section 3) | seen; T `UsedBy_…` (both), `ThePageIsRebuilt_…`; U both (backend) |
| cov 116 token form | met: a new token needs a value; a refused save keeps what was typed; Save as a new token | seen; T `ANewTokenNeedsAValue`, `ARefusedSave_KeepsTheNameAndThePastedValue`, `DeletedMeanwhile_…`, `ADuplicateName_…` |
| cov 117 Delete token dialog | met: the facts plus what depends on the token | seen (in use, not in use); T `UsedBy_…` |
| cov 118 focus after the dialog | met: the edited row's Edit button, the new row after Add | seen (aria-label of the focused element); T `Save_…`, `Edit_…` |
| cov 119 TokenPicker | met: same select, reload on focus, link to Tokens in the same tab | seen on Restore and Add model; T `TokenPicker_…` |
| cov 120 Pager row, keys.html part | met: footer pager "1–5 of 5 keys", Rows | seen; `PagerTests.ApiKeys_ArePaged` |
| AC-01 | met | as cov 111 |
| AC-02 | met (revoked date: no backend change needed, section 3) | as cov 106; S `RevokeAsync_StoresWhenTheKeyWasRevoked_…`, `ARevokedKeyWrittenBeforeSeveralScopes_…` |
| AC-03, D-22 | met | T `ARefusedSave_…`, `DeletedMeanwhile_…`; seen (Deleted meanwhile) |
| AC-04 | met (D4): models, the Almanac pairing and the running downloads, moves and restores are listed with what happens to each. Backend: `ContainerCredentials.UsesOf`; the name on the operation reference, move record and restore job | T `UsedBy_…` (both); U; `RemoteServicesTests.Download_WithASavedToken_…`, `MoveTests.Move_WithASavedToken_…`, `RestoreJobServiceTests.ASavedToken_…`; seen (Restore job, full) |
| AC-05 | met | as cov 118 |
| AC-11 (my two pages) | met for API keys and Tokens; Connect and MCP are the connect package's | seen at 400: the sub-menu shows all four |
| XC-01 (keys, tokens) | met: each page has its place in the sub-menu and its own title | seen |
| XC-04 (keys) | met: refused copy beside the button, refused change names the key, outcomes as toasts and in the rows | A `ARefusedCopy_…`, `ARefusedScopeChange_…`; seen (toasts) |
| XC-09 (keys, tokens) | met: c-dlg dialogs, one field pattern, StateBadge, EmptyState, c-tbl, one date format (UTC) | seen; check.py |
| changes 7.19 / missed 21 | met (same tab; the form keeps the id, said on the Tokens card) | T `TokenPicker_…`; seen |
| changes 7.25 (my pages) | met; `Ui/AccessHeader.razor` not deleted (connect) | as cov 68 |
| changes 7.30 (API keys' copy) | met | A `ARefusedCopy_…` |
| changes 7.31 | met | as cov 111 |
| changes 7.32 | met; no backend change needed (RevokedAt stored since the first release) | as AC-02 |
| changes 7.33 | met | A `Table_…`, `ShortDateUtc_…` |
| changes 7.34 / missed 2, 19 | met | A `EditScopes_SaysWhatTheClientLoses_…` |
| changes 7.35 / missed 18 (first two) | met | A `NoScope_…`, `ADuplicateName_…` |
| changes 7.36 / missed 18 (last two) | met (scope refusal tested; "active again" read in code) | A `ARefusedScopeChange_…` |
| changes 7.37 | met, as AC-04. Backend | T `UsedBy_…` (both); U; the three D4 record tests |
| changes 7.38 | met | T `ARefusedSave_…` |
| changes 7.39 | met | T `ANewTokenNeedsAValue` |
| changes 7.40 | met | T `Save_…`, `Edit_…`; seen |
| changes 7.41 / missed 20 | met | T `DeletedMeanwhile_…`; seen |
| changes 7.42 / missed 7 | met | T `ThePageIsRebuilt_…`; A `Table_…` |
| missed 6 | met: Esc and a click outside keep the key | A `Esc_…`; seen |
| missed 17 | met: both endpoints, in Add key and Edit scopes | A `TheFirstInferenceOrMetricsKey_…`, `AddingAnOpenEndpointsScope_…`; seen (calm fleet) |
| missed "Not verified": Used by and the revoked date | settled: the revoked date is in `ApiKeyRecord.RevokedAt`; Used by is computed from the model definitions (`container.secretEnv`, `registryLogin`), by token name | code read; S, U |

## 5. For the lead

- **Routes to move to `rebuilt` in `tools/ui-check/routes.json`:** `/access/keys`, `/access/tokens`, and add `/keys`
  (it routes to the same page). I did not edit `routes.json`: `check.py --only` ran the routes without it.
- **Shared change:** `UiFormat.ShortDateUtc` (one method, `src/MirbadLLM.Web/UiFormat.cs`), tested in
  `ApiKeysPageTests.ShortDateUtc_…`.
- **Wanted in `c.css` (none required).** The two `.razor.css` files hold layout only: the one-column scope picker and
  the phone rules for the action cells (as the design's local styles).
- **Backup package:** the Tokens card links Restore as `backup?tab=restore`; switch it to `ObjectLinks.Restore` once
  that exists. The picker on the new Restore page draws option C (`c-input`, `c-hint`) when the page is a `CPage`.
- **Connect package:** `Ui/AccessHeader.razor` is no longer used by ApiKeys or Tokens; the test
  `ConnectTests.AccessHeader_MarksConnectAsCurrent_…` still renders it on Connect.
- **Design differences to know** (section 3): Used by lists a running download, move or restore only when it recorded
  the token's name (D4); the Edit dialog warns about a rename;
  no "date not kept" wording; no backdrop close on the forms.
- **Demo wish:** none required. A model that names a token that is not saved (`fake-sglang` → `docker-hub` with
  `runtimes`) is not shown on Tokens (it lists saved tokens only); the model page reports it at start.
- **Full test run** (`dotnet build tests/MirbadLLM.UnitTests --no-incremental`: 0 warnings, 0 errors; `dotnet test
  tests/MirbadLLM.UnitTests`, whole project): 6,956 tests, 6,941 passed, 14 skipped, **1 failed**:
  `DeployArtifactsTests.DemoBackups_TheBackupFile_IsAProductBackup_WhoseRestoreShowsEveryOutcome`, because
  `deploy/demo/backups/fleet.json` is not in `redesign/c-phase7` (the repo's `.gitignore` rule `Backup*/` kept the demo
  package from committing it). Not mine: the backup package's commit 3c054be on `redesign/c-phase7-backup` adds the
  file; the test passes once that branch is merged.
- `ShellMarkupTests`: `/access/keys` and `/keys` left the "old frame" theory and are, with `/access/tokens`, in
  `ApiKeysAndTokens_AreRebuilt_…`.
