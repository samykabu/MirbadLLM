# Phase 4 package "saved": Saved runs, Delete of a saved run, the run address

Branch `redesign/c-phase4-saved`, worktree `work/c-p4-saved`, preview port 8093 (container `mirbadllm-p4-saved`).

## 1. What the package is and where it stands

Saved runs (`Pages/SavedRuns.razor`, `/benchmark-history` and `/benchmark-history/{ModelId}`) rebuilt as the design's
`saved-runs` screen, the owner's Delete of one saved run (store, audit, API, confirmation), the run address
`benchmark-history/<model>?run=<id>`, and the option C form of `Ui/AlmanacSubmit.razor` and `Ui/AlmanacWithdrawal.razor`
as Saved runs needs them.

State: done. Built, tested (whole unit test project: 6,550 tests, 0 failed, 13 skipped; build 0 warnings, 0 errors),
seen in a browser, `check.py` and `contrast.py` with no problem on my routes in `jobs`, `attention,jobs` and `jobs`
with a publisher credential, `keys.py` 186 of 186. Section 5 lists what the lead does when integrating.

## 2. What another package may rely on

### Delete of a saved run

- Store (`Orchestration/Benchmarking/BenchmarkStore.cs`):
  - `public bool DeleteBenchmark(string modelId, string runId)`
  - `public bool DeleteTuning(string modelId, string runId)`

  Each deletes the one file `{DataPath}/benchmarks|tuning/{modelId}/{runId}.json` (the run's figures, checks or
  candidates, and its settings record are all in that file). Returns `false` when there is no such run, or when an id
  is not a plain file name (empty, `..`, a separator, a reserved character, a leading dot); nothing is touched then.
  Throws `IOException` or `UnauthorizedAccessException` when the file is there and cannot be deleted. The publication
  ledger is never touched: a publication of the run stays recorded. Deleting the last run of a model drops the model
  from `ListHistoryModelIds()`.
- Audit: one new action `AuditActions.RunDelete = "run.delete"` (`MirbadLLM.Core/Audit.cs`). Written by
  `MirbadLLM.Web.SavedRunDeletion.DeleteAsync(IServiceProvider services, string actor, string modelId, string runId,
  bool tuning, CancellationToken ct = default)`, which calls the store and writes one line: model id, the run id as
  target, result `succeeded` (detail "benchmark run" / "tuning run"), `refused` (detail "… not found") or `failed`
  (detail "… not deleted: <exception type>", then it rethrows). The actor is the page's `AdminCallers.ResolveAsync`
  or the request's `AuditActorResolver`, as elsewhere.
- Admin API (`Api/JobApiEndpoints.cs`): the product's other saved-run actions have endpoints
  (`GET /api/models/{id}/benchmarks`, `GET /api/models/{id}/tuning`,
  `POST /api/models/{id}/tuning/{runId}/candidates/{index}/apply`), so the delete has them too:
  `DELETE /api/models/{id}/benchmarks/{runId}` and `DELETE /api/models/{id}/tuning/{runId}`: 204 deleted, 404 no such
  run (or an id that is not a plain name), 500 with a plain sentence when the file stays. The model need not be
  registered (a removed model's runs stay readable, so they can be deleted). They write their own `run.delete` line
  (P2 rule), so `AuditTests` lists them with the routes the legacy filter does not cover. `docs/architecture.md` names
  them.

### The run address

`ObjectLinks.Run(modelId, runId)` (spine) = `benchmark-history/<model>?run=<id>`. Saved runs reads `?run=` with
`[SupplyParameterFromQuery(Name = "run")]`, selects that run (benchmark or tuning), and with no `run` the newest. An
id that names no run of the model shows the card `run-missing` ("There is no saved run <id> of <model>") and selects
nothing. A row's link is the run's address, so a reload or a copied link keeps the selection. The run's tabs are
`result`, `checks` (a benchmark with figures) and `publish`; `#result`, `#checks`, `#publish` open them on arrival and
`shell.js`'s hook opens them for an in-page link (the tab buttons are `tab-<id>`). The pager jumps to the page that
holds the selected run.

### Publish and withdraw parts

- `AlmanacSubmit` (option C only now; the old `<details>` look had no caller left): new `ButtonLabel` (default
  "Publish…") and `Kind` (`ButtonKind`, default plain). A refused first publication adds "Nothing is public." to the
  refusal (changes.md 5.28); a refused revision adds "The earlier version stays as it was.". `Plain` also passes on
  the publisher's own "invalid publication receipt … You can retry." sentence.
- `AlmanacWithdrawal` (option C only now): new `AlwaysCheck` (show "Check publication status" also when
  `PublicationId` is given) and `ChildContent` (the withdrawal's consequence in place of the default sentence). While
  a check runs, the button is off with "Asking Model Almanac…". A failed check is a result line in plain words; no
  exception text reaches the page (missed.md 34).
- `AlmanacPublisher.PublicationLink(Guid id)` (one line, the publishing package's file): the public link of a
  publication id the ledger holds, the same link a receipt carries. Saved runs uses it for "Open publication".

### `data-testid`s of Saved runs

Kept from the old page where the element still exists: `history-benchmark-{runId}` (the result view),
`evidence-{runId}` (the optional evidence fieldset), `publish-almanac` (Publish to Model Almanac…, its dialog
`publish-almanac-dialog`). `preview-{runId}` is gone with the preview step (the snapshot is shown at once).

New: `saved-runs` (page), `saved-runs-loading`, `saved-runs-error`, `saved-runs-reload`, `saved-runs-empty`,
`saved-runs-models` and its rows `saved-model-{modelId}`, `saved-runs-none` (a model with no history),
`saved-runs-unreadable` (no readable runs), `saved-runs-runs` (Runs card), `saved-runs-model` (model select),
`saved-runs-kind-all|benchmark|tuning`, `saved-runs-kind-clear`, `saved-runs-table`, rows `run-row-{runId}`, the row
link `run-pick-{runId}`, `saved-runs-pager`; `run-missing`; `run-detail` (selected run card), `run-open` (Open in
Benchmark / Open in Tune), `run-compare`, `run-delete`, `run-tabs` (tabs `run-tabs-tab-result|checks|publish`),
`run-part-result|checks|publish`, `run-failed`, `run-removed-note`, `run-tuning-line`, `run-tuning-best`,
`run-candidates`, `run-candidate-{index}`, `run-candidates-pager`, `run-publication`, `run-publication-state`,
`run-publication-open`, `run-no-credential`, `run-pair`, `evidence-protocol|prefill|coverage`, `run-family`,
`run-download`, `run-snapshot`, `run-publish-none`, `run-withdraw` (+ `-check`, `-result`, `-dialog`);
`run-delete-dialog` (+ `-confirm`, `-cancel`, `-refusal`), `run-delete-goes`, `run-delete-published`,
`run-delete-withdrawn`, `run-delete-ledger-unread`.

## 3. Decisions and differences from the design

1. **Delete… sits at the right end of the tab bar of the selected run**, not in the card's header: with "Open in
   Benchmark" and "Compare…" the header was wider than the half-width card at 1366 px.
2. **The confirmation** names the kind, the time and the served name, says what goes with it (a benchmark: its
   figures, its checks and answers, the settings record; a tuning run: its baseline and N candidates with their
   figures and scores, and the settings each ran with), what stays (the model, its other runs, scenario jobs), and
   from the ledger: an active publication "stays on Model Almanac … Withdraw it first on the Publish tab … Publishing
   keeps its record of the publication, which then points at a run that is gone"; a withdrawn one "Nothing of it is
   public. Publishing keeps its record of the withdrawn publication …"; a ledger that cannot be read is said too.
   Refusals stay in the dialog: already gone (the table is read again), the file could not be deleted.
3. **After a delete** the toast says "Deleted the … run of … of …", the row is gone, the address is the model's
   (`replace`, no `run=`), the newest run is selected.
4. **A Checks tab** is kept for a benchmark with figures (the design draws Result and Publish only). The old page
   showed the whole result view, answers included (coverage row 63); without the tab they would be lost, and the
   result view's own lines say "each one is under Checks".
5. **Publication words** come from `PublicationWords` (BT-06): the table's column and the Publish tab read
   Published / Not published here / Withdrawn from the local ledger, and a dash when no credential is saved (its
   reason is in the Runs card's footer and the Publish tab's callout). A failed or cancelled run reads a plain dash
   (nothing to publish). The page never asks Model Almanac on load: "Checking" and "Not checked" are not drawn in the
   table; a status check is the user's button, and its answer (or "Asking Model Almanac…", or the failure in plain
   words) is beside it.
6. **"Not confirmed"** is the publish dialog's refusal, which now ends "Nothing is public."; the dialog stays open and
   its confirm button is the "Publish again". The design's callout under the tab is not drawn.
7. **No "Pair" date or "since" from the portal**: "since <date>" is the ledger's RecordedAt.
8. **Dates** are `UiFormat.RunTime` ("2026-12-09 21:40", " UTC" when the master runs in UTC), as on Benchmark and Tune
   (XC-09's one format is left for later, as in phase 3).
9. **Left out, the product has no source** (build-common rule 1): "not applied" on a tuning row (whether a winner
   was ever applied), the search name ("Quick", "Full") and "Where" (node · GPU · runtime) of a tuning run, "read 2 s
   ago" in the stamp, "stopped by an admin" (a cancelled run does not record who). The tuning row's result reads
   "<label> best", "baseline stayed best" or "no winner".
10. **The family override** is kept per model (it is the model's family); changing it changes the snapshot shown at
    once. Evidence ticks are kept per run and never carry over (missed.md 27).
11. **The models list** counts "Published" from the ledger (active records); with no credential it reads the dash.
12. **The kind filter** (All / Benchmark / Tuning) is not in the address; it resets when the model changes, and an
    address that selects a run of the other kind shows All.

## 4. Coverage

How checked: **S** = `SavedRunsPageTests`, **H** = `ModelBenchmarkHistoryTests` (its two Saved runs tests), **C** =
`BenchmarkPartsCTests` (publish and withdraw parts), **D** = `SavedRunDeleteTests` (store, audit, API). "Seen" = seen in a
browser on my container (8093) at 1366 dark unless another size is named; the states I made there are in section 5.

`_src/cov/40-library.tsv` (Saved runs rows and the shared publish/withdraw row):

| Row | Subject | State | How checked |
|---|---|---|---|
| 54 | header "Saved runs", back link, subtitle | met: title with a stamp (models, runs); no back link (sub-menu entry); the models list's footer says a removed model keeps its runs. The stamp has no "read N s ago" (section 3.9) | S `TheBareAddress…` (stamp); seen |
| 55 | "Publisher settings" bare link | met: "Pair in Publishing" in the Publish tab when no credential; the Runs footer links Publishing beside the dash's reason; Publishing is the next sub-menu entry | S `Publish_WithoutACredential…`; seen |
| 56 | error "Saved history could not be read…" | met: a callout with the cause (refused or not read), what to check, "Read again" and Services | read in the code (no demo state and no test can make the data folder unreadable on this host) |
| 57 | "Loading saved runs…" | met: the Runs card's loading region with the same words | read in the code (too short to see) |
| 58 | empty "No saved runs yet" | met: same title, "Pick a model" (primary) and Results library | S `NoSavedRunAtAll…` |
| 59 | models list, Registered / Archived | met: the bare address is a table (benchmarks, tuning runs, newest run, published, Registered / "Removed model"); with a model open, the Model picker in the Runs card, a removed model says so in the picker and the note | S `TheBareAddress…`, H `Saved_runs_discovers_archived_history…`; seen (with `old-7b` made on my container) |
| 60 | family override, 120 chars, resets the preview | met: field in the Publish tab above the snapshot; a change changes the snapshot shown at once | S `Publish_AsksFirst…` (the family is in the sent snapshot); seen |
| 61 | "No readable runs for this model." | met: a callout that names the model, says nothing was changed, offers Benchmark this model and Pick another model | S `AModelWhoseRunsCannotBeRead…`; seen (with `broken-1b` made on my container) |
| 62 | each benchmark run as a collapsed block | met: one row per run (kind and time, workload and settings, state with noise and answers, headline, publication); the kind switch narrows the table; a row's link selects the run | S `TheRunAddress…`; seen |
| 63 | settings summary, error text, full result view | met: Result tab (every level, then the facts and settings) and a Checks tab (answers, tool call) for a run with figures; a failed or cancelled run shows its cause as a callout | S `TheRunAddress…` (`history-benchmark-{id}`); seen (a failed run of the demo) |
| 64 | optional evidence fieldset, offered only when the run has it | met: same fieldset in the Publish tab; an option the run lacks is named as not offered | S `EvidenceTicks_BelongToOneRun…`; seen |
| 65 | Preview export, JSON, Destination, Download JSON | met: the snapshot is shown at once, the destination in the tab's first line, Download JSON beside the title; no preview step | H `Publication_requires_explicit_click…`; seen |
| 66 | Publish / Publishing… / Published / errors | met: "Publish to Model Almanac…" (primary) opens a confirmation that says what becomes public; Published with "Open publication" and the ledger's date; a refusal stays in the dialog and says "Nothing is public." (the design's callout under the tab is the dialog's refusal, section 3.6) | S `Publish_AsksFirst…`, H `Publication_requires…`, C `PublishDialog_ARefusal…`; seen (dialog; Published from a ledger record I wrote) |
| 67 | "To publish, configure a … token" | met: Publish off with "Pair under Publishing first" beside it, and a callout linking Publishing | S `Publish_WithoutACredential…`; seen |
| 68 | check status and withdrawal of a benchmark | met: "Check publication status" in the tab's footer (off with "Asking Model Almanac…" while it runs); "Withdraw…" for a published run opens a confirmation with the consequence | C `WithdrawDialog_…`, `StatusCheck_…`; seen (buttons; the check itself would call Model Almanac, so only against the loopback port that answers nothing) |
| 69 | each tuning run as a block, candidates "label · outcome" | met: a row of the same table (goal, candidates tried, best or no winner, gain); its Result tab lists every candidate with 1 client, 16 clients, first token p95, score and outcome. Not drawn: the search name and "Where" (no source, section 3.9) | S `ATuningRun_ShowsEveryCandidatesFiguresAndScore`; seen |
| 70 | a completed tuning run can be published | met: the same Publish tab; "A tuning run has no optional evidence" said | S `Delete_OfAWithdrawnRun…` (tuning ledger), seen (Withdrawn tuning run) |
| 76 | shared publish and withdraw parts | partly (mine: the parts and Saved runs' use of them; Publishing's list is the publishing package's) | C, S; the job page's share dialog still works: `EvidenceBoardPageTests` pass |
| 13 | library row link opens Saved runs with the run selected | partly (mine: the address selects the run; the library's link is the library package's) | S `TheRunAddress…` |
| 10 | winner sentence's link opens that tuning run | partly (as row 13) | S `TheRunAddress…` (a tuning run) |

Findings (`_src/findings/40-library.tsv`, `00-cross.tsv`), on Saved runs:

| Finding | State | How checked |
|---|---|---|
| BT-06 one publication vocabulary | met on this screen: `PublicationWords` everywhere (Published, Not published here, Withdrawn, the dash with its reason); Checking / Not checked are not drawn, nothing is asked on load (section 3.5) | S `Publish_WithoutACredential…` (dash), `Publish_AsksFirst…` (Published); seen |
| XC-03 confirm destructive and public actions | met: Publish, Withdraw and Delete each ask first and name the run and the consequence | S, C; seen (Delete and Publish dialogs) |
| XC-04 outcome where the user is | met: toasts for publish, withdraw and delete, and the row's state / the row's absence after; the check's answer beside its button | S `Delete_Names…` (toast, row gone); seen (after a delete) |
| XC-05 failure text pattern | met: plain sentences for publish, check, withdraw and delete refusals; no exception text | C `Plain_…`, `StatusCheck_…`, S `Delete_OfARunAlreadyGone…` |
| XC-06 disabled control has its reason | met: Publish off with its reason; the check off with "Asking Model Almanac…" | `check.py` (0 problems), S `Publish_WithoutACredential…` |
| XC-07 what the user checks is on arrival | met: the selected run's result is open beside the table | seen |
| XC-09 one set of components, one date format | partly: built from the shared parts; dates are `UiFormat.RunTime` as on Benchmark and Tune, not "9 Dec 21:40" | seen |
| XC-11 no sideways scroll, units in headers | met at 1366 and 1920; at 400 the Publication column is left to the run's own tab | `check.py` (0 problems at 400, 1366, 1920) |

`missed.md` section 5:

| Item | State | How checked |
|---|---|---|
| 3 no revision wording | met: no revision words on Saved runs (`AllowRevisions` is off) | read in the code |
| 4 a withdrawn run may be refused when published again | met: the withdraw confirmation says so ("This snapshot was withdrawn.") | seen (dialog text in the code; dialog opened by `check.py`) |
| 26 no delete, no compare | overridden by the owner: Delete is built; "Compare…" links to the model's Benchmark page | S, D; seen |
| 27 evidence per run, only when the run has it, never carries over | met | S `EvidenceTicks_BelongToOneRun…` |
| 28 family override resets the preview | met: the snapshot shown follows the field | S `Publish_AsksFirst…` |
| 29 256 KiB refusal | met: the publisher's sentence stays in the publish dialog (InvalidOperationException passes through `Plain`) | read in the code |
| 30 five fixed publish errors and the invalid receipt | met: passed through `Plain` as they are, plus "Nothing is public." | C `PublishDialog_ARefusal…`, `Plain_…` |
| 39 what makes a history unreadable | as the design: the state says the fact, no cause | S `AModelWhoseRunsCannotBeRead…` |
| 40 contents of the snapshot | the real `BenchmarkPublicationPreview` JSON is shown, not the design's illustration | seen |

## 5. For the lead

### Files outside my package, each change small

- `MirbadLLM.Core/Audit.cs`: one action name, `run.delete` (allowed: "the audit service, one new action name").
- `Api/JobApiEndpoints.cs`: the two DELETE routes and their handler; `docs/architecture.md`: the two routes named.
- `tests/.../Multinode/AuditTests.cs`: the two routes added to the list of routes that write their own audit line.
- `Orchestration/Benchmarking/AlmanacPublisher.cs` (publishing package's): one line, `PublicationLink(Guid id)`. If
  the publishing package adds a method of the same purpose, keep one and point Saved runs at it.
- `tests/.../Web/BenchmarkPartsCTests.cs` (phase 3's tests of the shared parts): the refusal now ends "Nothing is
  public."; two tests added (status check in plain words, the receipt sentence).
- `tests/.../Web/ModelBenchmarkHistoryTests.cs`: its two Saved runs tests follow the new markup (the snapshot is shown
  at once; Publish asks first; "Archived" reads "removed model").

### Integration

- **Routes for `routes.json`** (I passed them with `--only`, `tools/ui-check/*` is yours): `/benchmark-history`,
  `/benchmark-history/fake-coder`, a run address `/benchmark-history/fake-coder?run=<id>` (the demo's run ids are
  start times, so they change each start unless the demo package fixes them), the same with `#publish`, and
  `/benchmark-history/fake-coder?run=nope` (the "no such run" state).
- **No `c.css` rule wanted.** My `.razor.css` has three layout rules (`.sr-opt`, `.sr-json`, the model picker's width).
- **Other packages**: the Results library's row and winner links need nothing from me but `ObjectLinks.Run`. The
  Publishing package's ledger list may want "Open publication" from `AlmanacPublisher.PublicationLink`.
- **`AlmanacSubmit` and `AlmanacWithdrawal` lost their old look** (no page used it any more). `Withdraw…` is now
  the danger look (dashed red) on every page, as the design draws it; the Benchmark page and the job's share
  dialog show it that way too (`check.py` 0 problems on `/models/fake-coder/benchmark` and the completed job).

### What I made on my own container (8093), and what I did not see

- `jobs` (and `attention,jobs`) for the runs. For a credential I started the same image with
  `MirbadLLM__Almanac__PublisherToken=not-a-real-token` and `MirbadLLM__Almanac__Origin=http://127.0.0.1:9` (a loopback
  port where nothing listens, so nothing can reach Model Almanac), and wrote two ledger records into
  `/tmp/mirbadllm-demo/master/publications/` (the newest completed benchmark Published, the tuning run Withdrawn).
  A removed model `old-7b` (a copy of a demo run) and an unreadable `broken-1b` (`{ not json`) were files I wrote. A
  `library` demo state with these would let the lead see them without hand work.
- Deleted through the page by keyboard (a failed run): the toast, the row gone, the address without `run=`, the
  `run.delete` line in the audit file. `DELETE /api/models/fake-coder/benchmarks/<id>` answered 204.
- Not seen (tests only): a publish that goes through (`Publish_AsksFirst…`, `Publication_requires…`), a withdrawal that
  goes through, the "could not be read" and loading states (read in the code), a run deleted by someone else while
  the dialog was open (`Delete_OfARunAlreadyGone…`).
- `check.py` opened the Delete, Publish and Withdraw dialogs and closed them with Esc; the run files and the ledger
  were the same afterwards.

### Seen and not mine

- **An empty 404 from any `/api` DELETE becomes 405.** `UseStatusCodePagesWithReExecute("/not-found")` re-executes an
  empty 404 as the Not found page, which answers only GET and POST: `DELETE /api/keys/nope` and
  `DELETE /api/nodes/nope/job` answer 405. My endpoint's 404 carries a body, so it stays 404.
- The page height at 1366 is 768 (1.00x) except a benchmark's Result tab, 880 (1.15x) in `jobs` and 933 (1.21x) in
  `attention,jobs` (the pause banner): the result view's facts are two columns of key-values under the table.
