## 7. Backups, restore, releases and Access

Read for this area: `Pages/Releases.razor`, `Pages/Connect.razor`, `Pages/McpSetup.razor`, `Pages/ApiKeys.razor`,
`Pages/Tokens.razor`, `Ui/AccessHeader.razor`, `Ui/TokenPicker.razor`, `VsCodeSnippet.cs`, `Mcp/McpToolCatalog.cs`
and the tool classes in `Mcp/` to the end; `Pages/Backup.razor` for the whole Restore tab (:393-1072) and the code
behind it (:1100-1130, :1274-1286, :1501-1615, :1728-2129), and for the Back up tab by its anchors (see "Not
verified"). Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or name a
file outside `Components/`.

### Option B shows it wrongly

1. **B's restore has five steps with Confirm and Result as steps of their own.** In the product the confirmation
   is a dialog that prints the plan lines (Pages/Backup.razor:1056-1071, :1833-1927), and the result is shown in
   the place of the progress (:532-610). C keeps both as they are: the dialog opens from step 3
   (`restore.html#rs-choose`) and the fourth step is progress and result in one pane (`restore.html#rs-run`).
2. **B's change 68 reads "Confirm Edit scopes" and cites Pages/ApiKeys.razor:91-97.** Those lines are the Delete
   button of a revoked key. Edit scopes already opens a dialog with Save scopes and Cancel (:82-85, :168-179).
   What is missing there is a sentence on what the client loses and a reason when Save is off; C adds those
   (`keys.html#dlg-scopes`).
3. **B prints fleet recovery under the configuration import on one page.** The product shows one or the other:
   the mode is chosen in step 1 (Pages/Backup.razor:613-643) and the fleet preview, its dialog and the installed
   state replace the import steps (:393-530). C does the same; the review aid of `restore.html` switches the flow.

### The review or the map names one place, the code has more

4. **D-04 names the curl snippet; the VS Code entry has the same fault.** `CurlText` always calls
   `/chat/completions` (Pages/Connect.razor:365-369), and `VsCodeSnippet.cs` writes a `/chat/completions` url for
   every callable model, an embedding model included. C sends an embedding model to `/v1/embeddings` in the curl
   tab and leaves it out of the VS Code entry with a line that says so (`access.html#c-curl`,
   `access.html#c-vscode`).
5. **AC-07's sentence is wrong in one more way.** The "Start when a request names them" list takes a model that
   starts on request when it is Stopped and also when it is Failed (Pages/Connect.razor:300), and both count as
   callable for the snippets (:301-302). The map lists the group without the Failed case. C's sample puts its one
   failed model under "Not callable right now" (`access.html`); see "Not verified".
6. **AC-01 names the backdrop click; Esc does the same.** `CloseAddAsync` clears the created key
   (Pages/ApiKeys.razor:265-271) and both the backdrop (:109) and Esc (:273-278) call it. C keeps the key for both
   (`keys.html#dlg-addkey`, state Created).
7. **AC-02's dates are the server's local time, with no zone printed** (`ToLocalTime().ToString("yyyy-MM-dd
   HH:mm")`, Pages/ApiKeys.razor:63, :73; the same on Tokens, Pages/Tokens.razor:37-69). C prints UTC and says so
   in the column head (`keys.html`, `tokens.html`).
8. **The map's "disabled with 0 selected" for the Restore button is D-20 seen from the page.** The button counts
   ticked models only (Pages/Backup.razor:1043-1047), so the six options under the table cannot be restored
   alone. C counts every ticked part (`restore.html#rs-choose`, review aid No model and Nothing).
9. **Fleet install has two reasons to be off, printed as one note.** `!IsEmpty || Pki is null`
   (Pages/Backup.razor:495). C has one state for each (`restore.html`, review aid Fleet: not empty, Fleet: no CA).

### Not in the map

10. **An uploaded backup may be 16 MiB at most** (`src/MirbadLLM.Orchestration/Recovery/BackupService.cs:61`). C
    states the limit beside the file input and shows the refusal (`restore.html#rs-file`, review aid Too large).
11. **Two passphrase messages.** "This backup's secrets are encrypted; enter the passphrase it was made with."
    and "Wrong passphrase, or the backup file was changed after it was written. Nothing was imported."
    (`src/MirbadLLM.Orchestration/Recovery/BackupCrypto.cs:82`, :111-112). C shows them as the Locked and Wrong
    states of the keys line (`restore.html#rs-preview`).
12. **The words a restore uses.** Job state: Running, Finished, Cancelled, Failed (Pages/Backup.razor:2108-2114).
    Per model: Queued, Downloading, Ready, Waiting to start, Started, Not started, Skipped, Unplaced, Manual copy
    needed, Cancelled, Failed (:2116-2129). Placement in the preview: Same node, Unplaced, Name only, No match
    (:2021-2028). C uses these words in the models table and the progress table (`restore.html#rs-choose`,
    `restore.html#rs-run`).
13. **Refusals when a restore or a fleet install starts.** "Sign in to the portal. Nothing was restored." for the
    Services list and the backup destination (Pages/Backup.razor:1936-1950); for fleet recovery "Sign in to the
    portal. Nothing was installed.", "Too many attempts. Wait a minute and try again." and the admin-login
    message (:2060-2102). C shows them inside the dialog that was open (`restore.html#dlg-restore`,
    `restore.html#dlg-fleet`).
14. **Defaults of the restore options.** "Replace with the backup's" is the default (Pages/Backup.razor:1110), and
    a preview sets the ticks from what the file holds (:1768-1773). C shows those defaults and says beside each
    tick what it does.
15. **What the VS Code entry holds.** One entry per callable model; output tokens are the smaller of 16,384 and a
    quarter of the context; the key is `${input:mirbadApiKey}` or `not-required`; a thinking model gets a second
    entry under its `-nothink` name (`VsCodeSnippet.cs:1-61`, `src/MirbadLLM.Core/NoThinking.cs:15`). The map says
    "JSON config, token-limit note". C prints the entry and the rule under it (`access.html#c-vscode`).
16. **The Ollama tab sets `OLLAMA_HOST`** and its hint covers the address without `/v1`, the `:latest` suffix and
    the key rule (Pages/Connect.razor:191-213, :356-359). C keeps the text in both key states
    (`access.html#c-ollama`).
17. **The key gate has two endpoints.** The first Inference key closes `/v1` and the first Metrics key closes
    `/metrics`; the warning names one or both and says that deleting the key does not undo it
    (Pages/ApiKeys.razor:423-446). The map names `/v1` only. C shows the warning in the Add key dialog (state
    First key) and in Edit scopes (`keys.html#dlg-addkey`, `keys.html#dlg-scopes`).
18. **The messages behind the keys error callout.** Name taken (Pages/ApiKeys.razor:292-295), "Pick at least one
    scope." (:298-301), "…has been revoked, so its scopes can't change." (:332-333), "…is active again; revoke it
    before deleting it." (:370). C puts the first two under their fields and the last two in a callout that names
    the key (`keys.html`, review aid Refused change).
19. **Save scopes is off without a reason** when no scope is ticked or nothing changed
    (Pages/ApiKeys.razor:168-179). C prints the reason for each (`keys.html#dlg-scopes`).
20. **"…was deleted meanwhile."** A token edited in one tab and deleted in another gives this message, and the
    typed value is cleared with it (Pages/Tokens.razor:194-199, :208-211). C keeps the value and offers Save as a
    new token (`tokens.html#dlg-token`, state Deleted meanwhile).
21. **A form stores which token was picked, by id, and the picker reloads its list on focus**
    (Ui/TokenPicker.razor:6-16). C says so under the Tokens table and on the card that lists where a token is
    picked (`tokens.html`).
22. **MCP facts with numbers.** 26 tools; 3 are destructive (cancel job, delete model, stop model); 15 are read
    only, and one of those, `mirbad_get_model_logs`, still needs MCP Operator (`Mcp/McpToolCatalog.cs:8-12`), so
    MCP Read reaches 14 tools and MCP Operator 12 more. The Claude Desktop entry pins `mcp-remote@0.1.38`
    (Pages/McpSetup.razor:184-185) and adds `--allow-http` for an `http://` address (:250-276). C counts the tools
    in the page head and the filters, and has Scope and Risk as two columns, so the logs tool reads "MCP
    Operator · Read only" (`mcp.html#mc-tools`, `mcp.html#mc-desktop`).
23. **The plain-HTTP warning is always printed,** also when the address is HTTPS (Pages/McpSetup.razor:131). C
    keeps it as the footer of the Endpoint card (`mcp.html#mc-setup`).
24. **A release's commit is cut with `entry.Commit[..7]`** (Pages/Releases.razor:54), which is where D-21 comes
    from; the notes of a release are grouped Added, Fixed, Changed with "No changes recorded." when empty
    (Ui/ReleaseSummary.razor:53, :61-78). C shows a short id and a missing id (`releases.html#rn-70`,
    `releases.html#rn-69`). A release with no recorded change is not in C's sample.

### Not verified

- B's restore page has a banner "API paused while a backup is restored" with a 503. No such text or state is in
  `Pages/Backup.razor`; the restore service was not read. C does not show it.
- Whether a request really starts a Failed model that is set to start on request (item 5). The gateway was not
  read.
- Whether Connect can tell an embedding model from a chat model. `Pages/Connect.razor` does not read a model kind
  today; item 4 needs it.
- The notes and the error of a restore job are printed as the service wrote them (Pages/Backup.razor:541-553).
  The sample notes and the failed-restore text in `restore.html#rs-run` are made up; the service was not read.
- The Back up tab (Pages/Backup.razor:30-391) and its code (:1300-1700) were read at their test-id anchors and
  for the Setup items (:1553-1615), not line by line. The coverage rows for that tab cite those anchors.
- "Used by" on Tokens and the revoked date on API keys need data the pages do not load today. Where the stores
  keep it was not checked.
