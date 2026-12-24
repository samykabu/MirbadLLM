# Phase 4, package "publishing": Evaluate › Publishing

Branch `redesign/c-phase4-publishing`, worktree `work/c-p4-publishing`, preview port 8094. Design screen `almanac`
(`_src/pages/almanac.html`), changes.md 5.32-5.37, missed.md section 5 items 3-8 and 31-38.

## 1. What the package is and its state

Done. `/almanac-publisher` (`Pages/AlmanacSettings.razor` and `.razor.css`) is rebuilt in option C (`<CPage>`,
`@attribute [RebuiltPage]`), titled "Publishing":

- **What publishing does** (5.32): four lines in the product's terms only (no "last check", no "paired since").
- **This installation**: the portal address, Paired / Not paired / No portal, where the credential lives (a saved
  token, named, with a link to Access › Tokens, or the master's configuration), and the pairing form, Pair again… and
  Unpair….
- **Published from this installation** (5.36): every record of the publication ledger with its run, its state, Open
  publication, Check status and Withdraw…; a filter All / Published / Withdrawn; a pager past 10 records.

Backend: `AlmanacPublisher` gained Unpair and Pair again (section 2), audited as `almanac.unpair`
(`AuditActions.AlmanacUnpair`, `src/MirbadLLM.Core/Audit.cs`). Tests: `Benchmarking/AlmanacPairingTests.cs` (9),
`Web/PublishingPageTests.cs` (16).

Left: nothing of the package. The route is still under `others` in `tools/ui-check/routes.json` (the lead moves it).

## 2. What another package may call or rely on

`AlmanacPublisher` (`src/MirbadLLM.Orchestration/Benchmarking/AlmanacPublisher.cs`), additions only; nothing that
existed changed its behaviour:

- Constructor: two optional parameters at the end, `IAuditLog? audit = null, TimeProvider? time = null` (DI fills
  `IAuditLog` when registered).
- `bool CredentialInConfiguration`: the publisher token comes from `MirbadLLM:Almanac:PublisherToken`.
- `bool OriginConfigured`: `MirbadLLM:Almanac:Origin` holds something (valid or not; `Destination` is null when not valid).
- `string? SavedCredentialName`: "Almanac {scheme://host[:port]}", the saved token pairing creates; null without a valid portal.
- `Uri? PublicationLink(Guid id)`: `{origin}/benchmarks/?result={id}`, the public page of a record (`PublishWithReceiptAsync`
  now builds its link with it).
- `Task PairAgainAsync(string code, string actor, CancellationToken)`: same length rule as `PairAsync`; refused
  (`InvalidOperationException`, audited Refused) with a configured credential; sends the invitation with a new pending
  token, and only after Model Almanac accepted it deletes the old saved token and renames the pending one to
  `SavedCredentialName`. A refused invitation leaves the old credential in place. Audited Succeeded ("paired again:
  saved token replaced") when a saved token was replaced. Unpaired, it pairs as `PairAsync` does.
- `Task<bool> UnpairAsync(string actor, CancellationToken)`: deletes the saved token `SavedCredentialName` and, if
  present, `SavedCredentialName + " pending"`; returns false and does nothing (no audit) when no saved credential
  exists; refused (`InvalidOperationException` "The publisher credential is set in the master's configuration.
  Change it there.", audited Refused) with a configured credential. The ledger and what is published are not touched.
- Audit action name: **`almanac.unpair`** (`AuditActions.AlmanacUnpair`), Target = the portal's host, Detail
  "saved token deleted" / "saved token and pending pairing token deleted" / "paired again: saved token replaced" /
  the refusal.

`PublicationLedger.cs` and `PublicationLedgerUi.cs`: unchanged (the page reads `BenchmarkStore.PublicationsAsync` and
uses `PublicationLedgerUi.ReconcileAsync` / `WithdrawnAsync` as the Saved runs parts do).

`data-testid`s of the page (none existed before): `almanac` (page), `almanac-stamp`, `almanac-what`, `almanac-pairing`,
`almanac-paired` (the badge: Paired / Not paired / No portal), `almanac-portal`, `almanac-credential`,
`almanac-configured`, `almanac-no-portal`, `almanac-invitation` and `almanac-invitation-error`, `almanac-pair`
(`almanac-pair-why` when off), `almanac-pair-result`, `almanac-pair-again`, `almanac-pair-again-dialog`
(`-confirm`, `-cancel`, `-refusal`), `almanac-invitation-again`, `almanac-unpair`, `almanac-unpair-dialog` (`-confirm`,
`-cancel`), `almanac-ledger`, `almanac-ledger-count`, `almanac-ledger-region`, `almanac-ledger-empty`,
`almanac-ledger-error`, `almanac-read-again`, `almanac-filter` and `almanac-filter-{all|published|withdrawn}`,
`almanac-act-why`, per record `almanac-record-{publicationId:N}`, `almanac-state-{id:N}`, `almanac-open-{id:N}`,
`almanac-check-{id:N}`, `almanac-withdraw-{id:N}`, the dialog `almanac-withdraw-dialog`, `almanac-pager`.

What the demo must provide for each state (the `library` state of the demo package; my own container made them by
hand, section 6):

| State | What the container needs |
|---|---|
| Not paired | `MirbadLLM__Almanac__Origin` set to the fake portal (an http address on loopback is accepted), no saved token named "Almanac {origin}". **The product's default Origin is the real portal `https://mirbadllm.vektragrid.com` (`AlmanacOptions.cs`), and the demo does not override it today: the demo must set it, or a Pair press with a 32-character invitation calls the real portal.** |
| Paired | the same Origin, and a saved token named exactly "Almanac {scheme://host:port}" (for example "Almanac http://127.0.0.1:9100") |
| Set in configuration | `MirbadLLM__Almanac__PublisherToken` set (any value) |
| No portal | `MirbadLLM__Almanac__Origin=` (empty: "not set") or an address with a path ("not a valid address") |
| Ledger | files `{DataPath}/publications/{sha256 hex of the source}.json`, `{"source":"…","publicationId":"…","recordedAt":"…","withdrawnAt":null}`; sources `benchmark\n{model}\n{run id}` (a real newline), `tuning/{model}/{run id}`, `scenario/{execution id D}/{window}/{repetition}[/…]` |
| Not checked | Check status against a portal that does not answer (a closed loopback port) or answers 5xx |
| Checked / Withdrawn after Withdraw | a fake portal answering `GET /api/benchmarks/receipt/{key}` with `{"id":"…","withdrawn":0}` (or 404) and `DELETE /api/benchmarks/{id}` (and `/{id}/revisions` for a scenario record) with 200 |

## 3. Decisions, and where the build differs from the design

1. **Pair again is one confirmed step that takes the new invitation** (the design's dialog): the present credential
   is replaced only after Model Almanac accepts the new invitation. The other way (Unpair, then pair) would leave the
   installation without a credential whenever the new invitation is mistyped or expired, which is exactly when Pair
   again is used. The dialog says so; a refusal stays in the dialog and the invitation stays in its field.
2. **Unpair also deletes the "… pending" token** a failed pairing left for the same portal (missed 33). That token
   is only a candidate credential that the portal may have registered if an answer got lost; after Unpair nothing of
   this installation's pairing with that portal should remain, and the next pairing makes a fresh one anyway. With no
   saved credential, Unpair does nothing (it does not clear a left-over pending token either: the button is not
   offered then).
3. **Unpair and Pair again are audited under one action name**, `almanac.unpair` (Pair again replaces, so deletes,
   the old saved token). The audit is written by the publisher (as `StableNameSettings` does), with the actor the page
   resolves through `AdminCallers.ResolveAsync`. Pair itself is not audited (it was not before, and the brief names
   Unpair).
4. **Statuses are not read on arrival.** The list's word is the ledger's (Published since…, Withdrawn on…), which
   needs no call; Check status reads one record when pressed (Checking while it runs, Not checked with "Model Almanac
   did not answer. Check again." when it failed), and its answer updates the ledger the same way the Saved runs check
   does (`ReconcileAsync`, so a check older than a local change is not applied). The Results library reads statuses
   on arrival because it has no other source for its rows; here that would be one outside call per record on every
   visit, and missed.md 5 item 5 says nothing checks all publications. Nothing is withdrawn except from its
   confirmation.
5. **No dash when unpaired.** The brief lists the dash (`PublicationState.NoCredential`) among the words; on this
   page the word comes from the ledger, which does not depend on a credential, and the Unpair dialog promises that
   what is published stays published. So an active record keeps "Published since …" when unpaired, and Check and
   Withdraw are off with one reason above the list ("Check and Withdraw are off: no publisher credential." or "…: no
   portal address."). The dash stays the Results library's word for a status that could not be asked.
6. **A record whose run is gone** (deleted with the saved package's Delete, or an old record) is listed with its run
   id and "no longer saved on this installation", without a link; a scenario answer whose execution is gone says so
   too. A record of a source this version does not know reads "Other publication".
7. **Run links**: a benchmark or tuning record opens `ObjectLinks.Run(model, run)`; a scenario answer opens its job
   (`ObjectLinks.Job(key)#trials`, the standalone records when the execution has no saved job), as the Results library
   decides the job key.
8. **Withdraw of a scenario answer** takes every revision down (`WithdrawAsync(id, allRevisions: true)`), as the
   job page's share panel does (it publishes scenario answers with revisions); a benchmark or tuning record withdraws
   its one publication. The dialog says which. Its "Not reversible here" line says Model Almanac can refuse to publish
   a withdrawn run again (missed 4), with the product's sentence "This snapshot was withdrawn.".
9. **Failure words**: a refused invitation (any HTTP answer) reads "Pairing failed: Model Almanac did not accept this
   invitation. It may be mistyped, already used or expired. Correct it, or create a new invitation and paste that.";
   no answer (network, timeout) reads "Pairing failed: Model Almanac could not be reached. Check the master's
   connection to it, then try again."; the publisher's own sentences (`InvalidOperationException`) are shown as they
   are; anything else is a fixed sentence. Check and Withdraw failures use `AlmanacSubmit.Plain`. No exception text
   reaches the page.
10. **The invitation field has no `maxlength`** (the design has 256): a browser would cut a longer paste to 256
    characters and send a wrong invitation; the length rule is checked at the field when Pair is pressed instead.
11. **Words that differ from the drawing**: "Saved tokens" link reads "Tokens" (the page's name in Access); "Create an
    invitation in your Model Almanac account" reads "Paste a single-use invitation from Model Almanac" (the portal is
    another system; the product does not say how its invitations are made); "Published from" names Saved runs, a
    model's Benchmark page and a job's trial (the Benchmark page publishes too since phase 3); the run column's sub
    line is the kind ("Benchmark", "Tuning run", "Scenario answer · model · run of …") without the design's figure
    ("39.6 tok/s", "baseline stayed best"): the ledger has no figure, and reading every run's result for it is not
    worth the page's cost; the empty state's second button is "All jobs" (the design's "Evidence Board", which is the
    job page).
12. **Dates** are "14 Dec 20:30" (local, year added when not this year), the design's format (XC-09).
13. **Pager** only past 10 records (the design shows none for four); the count in the card's header always says how
    many there are.

## 4. Coverage

Rows of `_src/cov/40-library.tsv` (line number):

| Row | State | How checked |
|---|---|---|
| 71 Publisher settings: title, back link "Saved runs" | met: title "Publishing", sub-menu entry (phase 1), stamp names the portal and counts published and withdrawn | `PublishingPageTests.IsARebuiltPage_NamedPublishing`, `TheLedger_ListsEveryRecord…`; seen at 1366 dark |
| 72 "Portal destination" | met: "Portal" line; No portal: "not set" / "not a valid address" and a callout naming `MirbadLLM:Almanac:Origin` | `NoPortal_IsItsOwnState…` (both cases); seen at 1366 dark (section 6) |
| 73 paired sentence | met: badge Paired, where the credential lives (saved token named, linked to Tokens; or the configuration), "What publishing does" with links | `Pair_Accepted_ReadsPaired…`, `ACredentialFromTheConfiguration…`; seen at 1366 dark (saved token) |
| 74 not paired: invitation field, Pair installation | met: same field with its length rule, one sentence on pairing, Pair installation primary | `Pair_AnInvitationOutsideTheLengthRule…`; seen at 1366 dark |
| 75 status message after pairing | met: "Paired." beside the buttons; refusals at the field in plain words, the invitation stays | `Pair_ARefusedInvitation_StaysInTheField…`, `Pair_ANetworkFailure…`, `Pair_Accepted…` (tests only: the container never pairs) |
| 76 shared publish and withdraw parts (Publishing's part: the list with Open publication, Check status, Withdraw…) | met for this page; Saved runs' part is the saved package's | `TheLedger_ListsEveryRecord…`, `Withdraw_AsksFirst…`, `CheckStatus_WhenModelAlmanacDoesNotAnswer…`; seen at 1366 dark (list, Withdraw dialog, Not checked) |
| 16, 55 links "Publisher settings" from the library and Saved runs | not mine (library, saved); the sub-menu entry exists | — |

Findings:

| Finding | State | How checked |
|---|---|---|
| BT-10 | met: menu entry, kit, length rule at the field, invitation kept, plain reason, no-portal state, credential place, Pair again… and Unpair… with confirmations, the list | the tests above; seen at 1366 dark in Not paired, Paired, No portal |
| BT-06 (Publishing's part) | met: Published, Withdrawn, Checking, Not checked from `PublicationWords`; no dash on this page (decision 5) | `TheLedger…`, `CheckStatus…`; seen |
| XC-03 | met: Withdraw…, Unpair…, Pair again… each open a confirmation naming the object and consequence; nothing acts before confirm | `Unpair_AsksFirst…`, `PairAgain_AsksFirst…`, `Withdraw_AsksFirst…`; check.py opened each dialog and closed it with Esc |
| XC-05 | met: failures name the cause in plain words, never the exception text | `Pair_ANetworkFailure…` (asserts the framework's text is absent), `PairAgain…`, `CheckStatus…` |
| XC-06 | met: Pair off with "Pair is off: no portal address."; Check and Withdraw off with the reason | `NoPortal…`, `NotPaired_CheckAndWithdrawAreOff…`; check.py (no disabled control without a reason) |
| XC-09 | met: kit parts, one field pattern, one date format | read in the code; check.py |

missed.md section 5: 3 (no revision wording: met), 4 (withdraw confirmation says publishing again can be refused:
met), 5 (no "last check", no "paired since": met), 6 (one failed state at the field; network failure plain: met), 7
(length rule at the field, no portal separate: met), 8 (which credential, link to Tokens, config without Pair again /
Unpair: met), 31 (ledger listed: met), 32 (Open publication from the id: met), 33 (pending token: Unpair deletes it,
decision 2), 34 (withdrawal panel raw text: this page's withdraw uses `AlmanacSubmit.Plain`; the panel itself is the
saved package's), 35 (https with no path, http only on loopback: the No portal callout says it), 36-38 (unknown
behaviour of the portal / token dates: nothing drawn that depends on them).

## 5. What the lead must do when integrating

- Move `/almanac-publisher` to `rebuilt` in `tools/ui-check/routes.json`.
- **Demo package**: set `MirbadLLM__Almanac__Origin` to its fake portal in every demo state (the default is the real
  portal, section 2), and give the `library` state the saved token "Almanac {fake origin}" and ledger files.
- `src/MirbadLLM.Core/Audit.cs` gained one constant (after `StableNames`); the saved package may add its own Delete
  action nearby: keep both.
- No rule wanted in `c.css`. The page's `.razor.css` holds three layout rules (paragraph margin in the stacks, the
  stamp may wrap, the record actions wrap on a phone).
- `AlmanacWithdrawal`'s own C dialog (saved package) says "you can publish again as a new record", which missed 4
  says the portal may refuse; this page's dialog says the refusal. One of them should change so the two agree.

## 6. Checks

The preview on 8094 (`mirbadllm-demo:p4-publishing`, built from this branch), `DEMO_STATES=jobs` (and
`attention,jobs` for the configured state). The states were made on my own container only, with no outside call:

- `MirbadLLM__Almanac__Origin=http://127.0.0.1:9` (a closed loopback port, so a status check reads Not checked) passed
  to `docker run` in place of `preview.sh` (which has no way to pass a setting); `MirbadLLM__Almanac__Origin=` (empty)
  for No portal; `MirbadLLM__Almanac__PublisherToken=demo-only-not-a-credential` for Set in configuration.
- Five ledger files written into `/tmp/mirbadllm-demo/master/publications/` with `docker exec` (in the ledger's format,
  section 2): the newest benchmark run and the tuning run of `fake-coder` (published), the scenario answer
  `…d3c101` window 4096 repetition 1 (published), the oldest benchmark run (withdrawn), and a benchmark run id that
  does not exist (published, "no longer saved").
- The saved token "Almanac http://127.0.0.1:9" added on Access › Tokens with Playwright (a made-up value); later
  removed again with the page's own Unpair… (the audit log then held `almanac.unpair`, succeeded, target
  `127.0.0.1:9`, "saved token deleted").

| Check | State | Result |
|---|---|---|
| `check.py --only almanac-publisher --no-others` (400/1366/1920, dark and light, states pressed, dialogs opened) | Paired with 5 records | 0 problems (first run found the record table 599 px wide at 400 px; fixed: the table scrolls in its card on a phone and the actions wrap) |
| the same | Not paired (after Unpair), No portal with records, Set in configuration (`attention,jobs`) | 0 problems each |
| `contrast.py`, same route | the four states | 0 under the floor (196, 174, 168, 214 text nodes) |
| `keys.py` | Set in configuration, `attention,jobs` | 186 of 186 |
| Height at 1366 | every state, the refused invitation included | 768 (1.00x); 1920: 1080 |
| Nothing acts on load or on Esc | after each `check.py` run (it opens Unpair, Pair again and every Withdraw dialog and closes them with Esc) | the ledger files unchanged (4 active, 1 withdrawn), the token still saved |
| Keyboard | Tab from the first link runs through the filter, each record's link, Open publication, Check status, Withdraw…; Enter on Withdraw… opens the dialog with "Keep it public" focused; Esc closes it | as expected |
| Seen with Playwright, 1366 dark | Not paired, Paired, refused invitation (length rule), Not checked after Check status, No portal, Set in configuration, the three dialogs; 400 dark and 1920 light in Paired | screenshots `publishing-almanac-1366*.png` |

Build and tests on 13b00c0 (the last code commit): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0
errors; `dotnet test tests/MirbadLLM.UnitTests`, the whole project: 6,548 tests, 0 failed, 13 skipped (6,516 at the
start of phase 4, plus this package's 25 and other spine tests). The container was stopped at the end.

Not seen in a browser (bUnit only): a refused or failed pairing from the portal, a successful Pair and Pair again
(the container never paired: that would need a portal that answers), a check that finds the record still public or
gone, a withdrawal that Model Almanac accepts, the ledger read error, the pager past 10 records.

Screenshots: `publishing-almanac-1366.png` (Paired, 5 records), `-not-checked`, `-unpair-dialog`,
`-pair-again-dialog`, `-withdraw-dialog`, `-unpaired` (right after Unpair…, with its result and toast), `-refused`,
`-no-portal`, `-configured`.
