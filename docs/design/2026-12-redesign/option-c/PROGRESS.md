# Option C: progress

Kept current so another session can continue. Brief: `work/briefs/design-c.md`. Build rules: `_src/KIT.md`.

## State on 2026-12-10

Done
- Read: the brief, option B (concept, change list, every screen at 1366), the review (182 ids, extracted to
  `_work/findings-src.tsv`), the leftovers of the earlier session.
- Kept from the earlier session: `c.css` (the 12-column grid and card anatomy; extended), `theme.css` and `app.js`
  (copies of B's; `app.js` extended), `_src/build.py` (B's, rewritten for fragment metadata, coverage, findings,
  heights, link and anchor checks), B's screenshots and heights in `_work/shots-b/`.
- New: `_work/check.py` (the checks the brief asks for), `_work/boxes.py`, `_work/cols.py`, `_src/KIT.md`.
- Screens built and passing the check at one window tall: `serve`, `model`.

## Second session, 2026-12-10 23:00

The first run of the seven area builds stopped within 15 minutes when the account's allowance ran out. What it left
and what was kept:

| Area | Left by the stopped build | Kept |
|---|---|---|
| 10 shell-overview | nothing | — |
| 20 serve | `model` and the part `model-head-8b` extended (Apply, Start, Delete dialogs); both pass the check | yes |
| 25 model-editor | nothing | — |
| 30 evaluate | parts `job-head-invoice`, `job-head-game`, `job-switch` | yes, for the restarted build to check |
| 40 library | nothing (reading only) | — |
| 50 operate | parts `node-switch`, `node-dialogs`, `node-pending-dialogs` | yes, for the restarted build to check |
| 60 ops-access | `backup` fragment, 803 px at 1366, two check problems (table scrolls sideways, path clipped at 400) | yes |

The area briefs are now in `_work/areas.md` (one section per area: what to read, build and hand in), so a build can
be restarted from the file. The builds run at most three at a time, in this order: 25, 30, 50, then 20, 60, 40, 10.
Each keeps its own note in `_work/progress/NN-area.md`.

## Third session, 2026-12-10 23:15

The second run was killed about ten minutes in: this headless session stops background subagents ten minutes after
the lead's turn ends. The three builds (25, 30, 50) left only their progress notes. From here every area build runs
in the foreground, at most three at once, and the lead's turn does not end until the brief is finished.

## Fourth session, 2026-12-11 04:05

The second wave (20, 60, 40) ran in the foreground and was cut off about six minutes in when the account's 5-hour
allowance ran out (HTTP 429, reset 04:00). It left: the part `_src/parts/model-head-vision.html` (area 20, 12 KB,
unchecked) and a longer `backup` draft (area 60, 48 KB, unchecked). Area 40 left nothing. Lead fixes made before
the wave: the current tab of an object header is highlighted (`.tabs [aria-current]`), a link to `#paneId` opens
that tab from inside the page as well as on load (`app.js`), the kit lists the shared status words and the screens
that exist. Restarted 20, 60, 40 in the foreground at 04:05; area 10 follows.

| Area | Screens | State |
|---|---|---|
| 25 model-editor | model-settings, model-new | done, checks ok (11 Dec 00:55) |
| 30 evaluate | model-benchmark, model-tune, evaluate, job-runner, evidence, evidence-failed | done, checks ok |
| 50 operate | operate, node, add-node, services | done, checks ok |
| 20 serve | serve, model (done), model-failed, model-logs, install, chat | done, checks ok (model Stalled state 830 px, 1.08x) |
| 60 ops-access | backup (draft), restore, releases, access, keys, tokens, mcp | done, checks ok (restore Failed 808 px, access Refused 842 px) |
| 40 library | benchmark-library, scenarios, reviews, saved-runs, almanac | done, checks ok (benchmark-library 817 px, scenarios 800 px; File picked 891 px) |
| 10 shell-overview | overview, system-states, login, error, not-found, profile, shell | done, checks ok (overview 903 px, 1.18x; tallest state 957 px) |

## Finished, 2026-12-11 07:40

All seven areas are built and the lead's part is done. Nothing is left open in the brief; what was not checked is
listed in `index.html#checks`.

- 39 pages: 36 screens plus `index`, `coverage`, `findings`. `python _src/build.py` prints "built 39 pages" and no
  broken link, no map heading without a coverage row, no review id without a findings row.
- `python _work/check.py --shots`: 0 problems on 39 pages (400, 1366, 1920 px, dark and light; tabs, switches and
  dialogs pressed at 1366 and 400 dark). The check was extended on 11 Dec to catch text that runs over its
  neighbour; that found overlaps on access, mcp, model, model-failed and restore, all fixed.
- `python _work/contrast.py`: 24,176 text nodes, 0 under the floor.
- Heights against B: mean 1.01 windows at 1366 (B 2.05), 34 of 36 screens fit (B 4); 36 of 36 at 1920 (B 9).
  Over one window at 1366: overview 903 px, benchmark-library 817 px, scenarios 800 px.
- Findings: 182 rows, 179 fixed, 3 partly (XC-12, MO-18, MO-22). Coverage: 991 rows. `missed.md`: 188 items.
- Lead fixes after the areas: sample version 0.9.4 everywhere (Help said v1.0.0), section numbers of `missed.md`
  and `changes.md` in menu order, XC-12 row updated after the contrast run, `_work/heights-extra.json` for five
  states the area builds measured with their own scripts, the "from B" table and the checks section of the index
  (`_work/fill_index.py`, run once).

Generated fragments: edit the generator in `_work/` and re-run it, not the fragment, for model-settings, model-new
(`gen25*.py`), evidence, evidence-failed (`gen30_*.py`), the five library screens (`gen40_*.py`), mcp (`mcp60.py`)
and overview (`gen10_overview.py`).

Questions the area builds left for the owner
- Saved runs has no Delete because the product has no code that deletes a saved run. Keep it out?
- The attention count says 4 (it adds the node waiting for approval and the failed job); the product would say 3.
- Publishing adds "Pair again" and "Unpair", and Saved runs takes a run id in its address: new product behaviour.
- Two extra publication words on the Results library: "Not checked" (Model Almanac did not answer) and a dash (no
  publisher credential).
