# Phase 4 package "saved": Saved runs, Delete of a saved run, the run address

Branch `redesign/c-phase4-saved`, worktree `work/c-p4-saved`, preview port 8093 (container `mirbadllm-p4-saved`).

## 1. What the package is and where it stands

Saved runs (`Pages/SavedRuns.razor`, `/benchmark-history` and `/benchmark-history/{ModelId}`) rebuilt as the design's
`saved-runs` screen, the owner's Delete of one saved run (store, audit, API, confirmation), the run address
`benchmark-history/<model>?run=<id>`, and the option C form of `Ui/AlmanacSubmit.razor` and `Ui/AlmanacWithdrawal.razor`
as Saved runs needs them.

State: built, tested, seen in a browser (section 4 says what was seen). What is left is in section 5.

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

Filled in at the end of the package (see below).

## 5. For the lead

Filled in at the end of the package.
