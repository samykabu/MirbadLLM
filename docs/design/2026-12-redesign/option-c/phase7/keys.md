# Phase 7, package keys: API keys, Tokens and the token picker

Branch `redesign/c-phase7-keys`, cut from `redesign/c-phase7` at 8bd5e8c. Files:

- `src/MirbadLLM.Web/Components/Pages/ApiKeys.razor` and `.css` (rebuilt), `Pages/Tokens.razor` and `.css` (rebuilt),
  `Ui/TokenPicker.razor` (same-tab link, option C classes inside a rebuilt page).
- Backend: `src/MirbadLLM.Orchestration/Multinode/ContainerCredentials.cs` (`UsesOf`, `SavedTokenUse`).
- Shared, small, outside my files: `src/MirbadLLM.Web/UiFormat.cs` (`ShortDateUtc`, one method; section 3 says why).
- Tests: `tests/MirbadLLM.UnitTests/Auth/ApiKeysPageTests.cs` (rewritten to the new markup, 25 tests),
  `Web/TokensPageTests.cs` (rewritten, 10), `Multinode/SavedTokenUsesTests.cs` (new, 2), `Auth/JsonApiKeyStoreTests.cs`
  (2 new), `Web/PagerTests.cs` (`ApiKeys_ArePaged` counts key rows, not the group row).

## 1. State

STATE-PLACEHOLDER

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
- **"Used by" lists models, and the Model Almanac pairing; not running downloads.** A model names a saved token by its
  *name* (not its id: `container.secretEnv` and `registryLogin.tokenName`, read by `ContainerCredentials.ResolveAsync`
  at start). A download, a move and a restore take the token's *value* when they are sent (`TokenPicker` binds the id,
  the page reads the value, `MoveService` and `RestoreJobService` keep only the value in memory), so nothing records
  which token a running download used, and the design's "1 download running" row cannot be computed; it is left out and
  the card's footer says so ("so Used by lists models, not running downloads"). The Almanac publisher's credential is a
  saved token named `Almanac <portal>` (`AlmanacPublisher.SavedCredentialName`; also `… pending` during pairing): the
  page lists it as "Publishing, pairing with Model Almanac" and the delete dialog says publishing stops until paired
  again. No call to the Almanac: only the configured name is read.
- **Renaming a token a model names breaks its next start** (the model keeps the old name). Not in the design; the Edit
  dialog says so under the name when the name changes and a model uses the token (`token-rename-warning`).
- **Delete dialog of a token** lists each model with "names it for its secret variable HF_TOKEN. It keeps running; its
  next start fails until another token is chosen there." (checked in `ContainerCredentials.ResolveAsync`: a missing
  token refuses the start), and always "Downloads already running keep going: they hold the value. New downloads, moves
  and restores have to pick another token." (the product's sentence of today).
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

COVERAGE-PLACEHOLDER

## 5. For the lead

LEAD-PLACEHOLDER
