# Phase 4, package demo: the `library` demo state and a fake Model Almanac

Branch `redesign/c-phase4-demo`, cut from `redesign/c-phase4` at 1738158. Files: `deploy/demo/demo.sh`,
`deploy/demo/portal.pl` (new), `deploy/demo/library/` (new: `statement.pdf`, `sales.xlsx`, `sales.txt`, `badge.png`),
`tools/ui-check/README.md` (its demo part), `tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Release.cs` and
`DeployArtifactsTests.Library.cs` (new), and three lines of `.gitattributes` (see 3). Nothing under `src/` changed;
`deploy/Dockerfile` and the preview scripts did not need to (the demo stage copies all of `deploy/demo/`, the image's
perl-base runs the portal, and the 300 s start period and the 330 s preview wait cover the new starts).

## 1. State

Done. Three new words for `DEMO_STATES`:

    DEMO_STATES=library tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs,library tools/ui-check/preview.sh
    DEMO_STATES=library,unpaired tools/ui-check/preview.sh     # publisher without a credential
    DEMO_STATES=library,noportal tools/ui-check/preview.sh     # no portal origin at all
    tools/ui-check/preview.ps1 -States library

`library` goes alone and with `attention`, `jobs`, `takeover`, `password`, `running`; it is refused with `empty`.
`unpaired` and `noportal` change only the publisher and go with anything.

Start times (container start to the health file), measured here: `library` 96 s, `attention,jobs,library` 141 s,
`jobs` 128 s (as in phase 3), `noportal` not timed (it is the calm fleet, 17 s in phase 3). All within the 300 s start period and the 330 s
preview wait.

## 2. What another package can rely on: the ids, the addresses, what each shows

All ids are fixed. Dates are fixed too (the run ids are start times), so the pages read "Dec 8" to "Dec 12, 2026".

### Saved runs (`/benchmark-history`, the run address of contract 1)

| Run | Address | What it is | Publication (ledger / fake portal) |
|---|---|---|---|
| `fake-coder` benchmark `20261212T091500Z` | `/benchmark-history/fake-coder?run=20261212T091500Z` | Completed, real result and provenance (demo-dgx, vLLM, container), eligible to publish | **Published**: ledger active, portal receipt `00000000-0000-0000-0000-000000d4e001` |
| `fake-coder` benchmark `20261211T143000Z` | `…/fake-coder?run=20261211T143000Z` | **Failed**: "fake-coder stopped being Ready (state: Failed)." (no result, cannot be published) | none |
| `fake-coder` tuning `20261210T100000Z` | `…/fake-coder?run=20261210T100000Z` | Completed Quick tuning run (Balanced), four candidates all Rejected, no winner | **Withdrawn**: ledger withdrawn on Dec 11, portal answers withdrawn (`…d4e002`) |
| `fake-assistant` benchmark `20261212T100000Z` | `/benchmark-history/fake-assistant?run=20261212T100000Z` | Completed (demo-pc, Fake GPU (demo)), eligible | **Not published here**: no ledger record, portal 404 |
| `fake-retired` benchmark `20261208T090000Z` | `/benchmark-history/fake-retired?run=20261208T090000Z` | A model that is no longer registered ("Archived" on the old page: removed model) | **Not checked**: ledger active (`…d4e003`), the portal answers 503 for it |
| `fake-retired` tuning `20261208T093000Z` | `/benchmark-history/fake-retired?run=20261208T093000Z` | Completed tuning run of the removed model | Not published here (404) |

Publication sources, as the product writes them: `benchmark\n<model>\n<run>`, `tuning/<model>/<run>`. The ledger file is
`publications/<SHA-256 of the source>.json` in the master's data folder; the fake portal's answer for the same source is
`/tmp/mirbadllm-demo/portal/<same key>` in the container.

With the publisher unpaired every status is the dash; with `noportal` too (no destination).

### Results library (`/benchmarks`)

Families `fake-assistant` (3 records: the benchmark and two scenario runs), `fake-coder` (4: two benchmarks, the tuning
run, the scenario run of the review job), `fake-retired` (2). The publication column reads, on the old page:
Published (`fake-coder` benchmark, and the scenario run whose trial is published), Private (not published), "Status
unavailable" (`fake-retired` benchmark). With `jobs` too, `fake-chat-large` and `fake-chat-small` and jobs' runs join.

### Scenarios (`/scenarios`)

| Scenario id | Revision ids (oldest first) | Title | What it has |
|---|---|---|---|
| `00000000-0000-0000-0000-000000d4a100` | `…d4a101` (Dec 5), `…d4a102` (Dec 6), `…d4a103` (Dec 9) | Landing page for a bakery | **Three revisions**; r2 asks for a file answer; **r3 adds review criteria** (Layout, Copy, Accessibility) |
| `00000000-0000-0000-0000-000000d4a200` | `…d4a201` | Read a bank statement | **PDF input** `statement.pdf` (input `…d4a210`, read as text, page 1, by the image's pdftotext as the product reads it) and **expected answer fields** `{"closing_balance":4210.55,"currency":"SAR"}` |
| `00000000-0000-0000-0000-000000d4a300` | `…d4a301` | Total quarterly sales | **Spreadsheet input** `sales.xlsx` (input `…d4a310`, worksheet `Sales!A1:D4`) |
| `00000000-0000-0000-0000-000000d4a400` | `…d4a401` | Summarise a meeting | **Archived** (marker in `scenario-archive/`); the old page hides it |
| `00000000-0000-0000-0000-000000d4a500` | `…d4a501` | Badge for the team page | Review criteria (Fits the brief, Legibility); its output is an image |

The five built-in scenarios the master writes at start stay as they are (dated the day the container starts).

### Reviews (`/scenario-reviews`) and the two jobs behind them

| Id | Address | What it shows |
|---|---|---|
| Job `00000000-0000-0000-0000-000000d4b001` | `/jobs?job=00000000000000000000000000d4b001` | Completed, Dec 9, landing page r3 at 4K × 1 on `fake-coder` (demo-dgx) and `fake-assistant` (demo-pc); 2 of 2 trials; `fake-coder`'s trial **Published** (ledger `…d4e004`, portal live) |
| Job `00000000-0000-0000-0000-000000d4b002` | `/jobs?job=00000000000000000000000000d4b002` | Completed, Dec 9, the badge at 4K × 1 on `fake-assistant` |
| Execution `…d4c101` (fake-coder, landing page) | `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c101&window=4096&repetition=1` | **HTML output** (`index.html` in the files answer): "Open interactive preview" opens the sandboxed page. **1 reviewer**: Mona, Layout 4, Copy 5, Accessibility 3, a shared comment |
| Execution `…d4c102` (fake-assistant, landing page) | `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c102&window=4096&repetition=1` | **Plain text output** |
| Execution `…d4c201` (fake-assistant, badge) | `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c201&window=4096&repetition=1` | **Image output** (`badge.png`, base64 PNG, 96 × 96) |

Review groups: "Landing page for a bakery · 4096 tokens · trial 1" has **two models**, so Start blind comparison is on;
"Badge for the team page · …" has **one model**, so it is off. Saved ballots (`scenario-reviews/<revision>/4096/1/`):
`…d4d001` Mona's rating of `…d4c101`; `…d4d002` Omar's **blind preference**: `fake-coder`'s page over
`fake-assistant`'s. The trials carry the real runs' provenance, so the share dialog can publish them.

### Publishing (`/almanac-publisher`) and the fake portal

| State | How | What the page shows |
|---|---|---|
| Paired, credential from the configuration | `library` | Destination `127.0.0.1:9900`, "has a publisher credential" |
| Paired, saved token (the real pairing) | `library,unpaired`, then pair on the page with any invitation of 32–256 characters, e.g. `demo-invitation-0000000000000000000000` | The token "Almanac http://127.0.0.1:9900" under Access > Tokens; Unpair deletes it |
| Unpaired | `unpaired` (or any state without `library`) | The pairing form, destination `127.0.0.1:9900` |
| No portal configured | `noportal` | No destination; no credential is read |

The fake portal (`deploy/demo/portal.pl`) answers on `http://127.0.0.1:9900` inside the container only:

- `POST /api/benchmarks/pair`: 200 for any invitation.
- `GET /api/benchmarks/receipt/<key>`: the file `portal/<key>`: a receipt (200), or a status code alone (503 for the
  "Not checked" run); no file is 404 (not published).
- `POST /api/benchmarks` and `…/<id>/revisions`: 201 with a new id; a first publication's receipt is saved under its
  Idempotency-Key (the source's key), so a later status check reads it Published. A revision updates the receipt's
  `currentId`.
- `DELETE /api/benchmarks/<id>[/revisions]`: 204, and the receipt naming that id reads withdrawn.
- Anything else 404 (so "reproduce from a publication" reads no recipe).

So Publish, Check status and Withdraw all work on the pages and change state the way the real portal would. Each call
is a line in `/tmp/mirbadllm-demo/logs/portal.log`.

## 3. Decisions

- **The portal origin is the fake in every state**, not only `library`. Without it the master's default origin is
  `https://mirbadllm.vektragrid.com` (`AlmanacOptions`), and a page that reads a recipe (`ReadRecipeAsync`, which sends
  no credential) could reach it from the calm demo. Now nothing the publisher does leaves the container. Visible change
  for the other states: Publishing shows the destination `127.0.0.1:9900` instead of the real host.
- **A configured credential, not a saved token, for `library`.** The saved token is encrypted with the master's Data
  Protection keys and no API saves one (Tokens and Publishing are page-only), so the script cannot write it without
  forging the framework's payload or adding code under `src/`. `MirbadLLM__Almanac__PublisherToken` is the product's
  other way to hold a credential, and the task allows it. The saved-token state is one pairing away with `unpaired`
  (the fake portal accepts any invitation), which is also how the publishing package can see Unpair work.
- **perl for the fake portal.** The image has no python, curl, netcat or socat; perl-base (with `IO::Socket::INET`) is
  part of the base image. Bash cannot listen on a socket. A compiled helper would need a new build stage. The receipt
  keys (SHA-256) are computed by `sha256sum` in demo.sh, so perl needs no digest module.
- **Saved runs are real runs filed again under fixed ids.** `library` makes real runs through the API first, as `jobs`
  does (one benchmark of `fake-coder` and of `fake-assistant` and the Quick tuning run; with `jobs`, its runs), then
  copies the newest real record of each under a fixed id and start time (only the top-level `id`, `startedAt`,
  `finishedAt` change, and the model id for `fake-retired`). Alone, it then deletes the real records, so the lists hold
  only the fixed ids; with `jobs`, jobs' runs stay. The failed run is written like jobs' failed run (shared helper).
- **Scenarios, inputs, jobs, executions, ballots and ledger records are written in the product's formats**, because
  only pages save them. The input files are real (`deploy/demo/library/`: a one-page PDF, a one-sheet XLSX with inline
  strings, a 96 × 96 PNG); the PDF's text is read at start by the image's `pdftotext` exactly as
  `ScenarioInputs.PdfAsync` calls it; the sheet's text (`sales.txt`) is what `ScenarioInputs.Worksheet` gives for
  `Sales!A1:D4`.
- **`.gitattributes`**: `*.pl text eol=lf` and `deploy/demo/library/** binary` (`* text=auto` would give the PDF CRLF
  on a Windows checkout and break its offsets). Shared file, three lines.
- The badge job runs on `fake-assistant`, not `fake-chat-small`, because `library` alone has no real run of
  `fake-chat-small` to take provenance from.

## 4. Coverage

This package owns no screen. It serves the rows the other packages check against `library`: every row of the five
library screens that needs saved data. Seen in the browser at 1366 dark, port 8092, on the old pages of this branch:
Results library (families, hardware, the publication column with Published, Private, Status unavailable), Saved runs
(the model list with a removed model, the runs of `fake-coder`, "Check publication status" giving Published / no
active publication / the 503 error for the three records), Scenarios (all revisions listed, the PDF input with expected
fields, the sheet input, the archived one hidden), Reviews (two groups, blind on for two models and off for one, the
HTML preview opening in its iframe, the image, the text, Mona's scores 4.0 / 5.0 / 3.0, a blind comparison opening),
Publishing (destination and credential), the review job on `/jobs` with its Published trial. The refusals and
documentation are checked by `DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState`; the portal's answers to
the real `AlmanacPublisher` (status live / withdrawn / none / 503, publish, publish again, withdraw, pair into a real
`JsonTokenStore`) by `DemoPortal_AnswersThePublishersCalls_FromItsFiles`; the origin and credential the master gets
by `DemoPublisher_PointsAtTheFakePortalOnLoopback_InEveryState`.

Screenshots (1366 dark, old pages, `library`): `demo-benchmarks.png`, `demo-benchmark-history.png`,
`demo-benchmark-history-model.png`, `demo-benchmark-history-removed.png`, `demo-scenarios.png`,
`demo-scenario-reviews.png`, `demo-almanac-publisher.png`.

## 5. For the lead

- Use `DEMO_STATES=library` (or `attention,jobs,library`) for wave 2 and for `check.py` on the library routes; add
  `unpaired` / `noportal` for the Publishing states. The run address for `routes.json`:
  `/benchmark-history/fake-coder?run=20261212T091500Z`.
- The old Saved runs page prints the raw exception for the 503 run ("Response status code does not indicate success:
  503 (Demo)."): the phase 4 rule "no exception text on a page" applies there (saved package, `AlmanacWithdrawal`).
- `check.py` opens dialogs and closes them with Esc; Publish and Withdraw on the fake portal do change its files and the
  ledger if someone confirms them. A fresh container resets everything.
- The `library` jobs add two jobs to `/jobs` (Completed, Dec 9), so with `jobs` the Evidence Board lists six.

## 6. Checks run

- Image built from this branch (`mirbadllm-demo:p4-demo`), port 8092, started with `preview.sh` in `library`,
  `attention,jobs,library`, `jobs`, `library,unpaired` and `noportal`; each healthy.
- `library`: the six pages of the task opened with Playwright at 1366 dark and read (section 4); no console error.
  Saved runs' "Check publication status" gave Published (`fake-coder` benchmark), no active publication (the withdrawn
  tuning run, `fake-assistant`, `fake-retired` tuning) and the 503 failure (`fake-retired` benchmark). `/jobs?job=…d4b001`
  shows the published trial and "Review this output".
- `attention,jobs,library`: the attention job is marked "Recovery required"; `/jobs` lists 7 jobs; Reviews as above.
- `jobs` alone: the same records as phase 3 (fake-coder two benchmarks, the failed run, the tuning run; fake-assistant 2,
  fake-chat-small 3; the four jobs), no ledger.
- `library,unpaired`: the Results library reads "Publisher unpaired"; pairing on `/almanac-publisher` with
  `demo-invitation-0000000000000000000000` said "Paired.", the fake portal logged `POST /api/benchmarks/pair 200`, the
  master saved the token "Almanac http://127.0.0.1:9900", and the library then read Private / Published / Status
  unavailable.
- `noportal`: Publishing shows no destination.
- Nothing reaches an outside Almanac: every publisher call is in `portal.log` (receipt checks on 127.0.0.1:9900 with
  200 / 404 / 503 as written); `vektragrid` appears nowhere in the master's log; `/proc/net/tcp` and `tcp6` in the
  container held no connection to a non-loopback address. (The master does not log the HttpClient calls at its log
  level, so the portal log is the record.)
- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. Full `dotnet test tests/MirbadLLM.UnitTests`: 6,525
  tests, 6,512 passed, 13 skipped, 0 failed. `DemoPortal_AnswersThePublishersCalls_FromItsFiles` ran here (Git for
  Windows has perl) and passed; it skips where bash or perl is missing.
- Not run: `check.py`, `contrast.py`, `keys.py` (the screens are rebuilt by other packages), 400 / 1920 and light,
  `preview.ps1 -States library` (unchanged script).
- Container stopped at the end.
