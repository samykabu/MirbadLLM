# Phase 8, package demo (wave 2): the seed on the demo start, /dev/kit, main's addresses, the UI checks in CI

Branch `redesign/c-phase8-demo`, cut from `redesign/c-phase8` at 87ead0d. Items 7, 8, 11 and 13 of `BUILD-PHASE8.md`.

## 1. State

Done, except that CI cannot run the UI checks yet: the Windows runner has no Docker engine (section 3, "The UI-check
job"), so the job is written, tested on its text and rehearsed on this PC, and off until the runner has one.

- Item 7, DevSeed: done (section 3, "The demo start").
- Item 8, `/dev/kit`: done; it was already Development only, the test that production answers Not found is new.
- Item 13, main's addresses: done; list in section 3, "Main's addresses".
- Item 11, the UI-check job: written and tested up to the Docker step on the runner. The Windows runner has no Docker
  engine, so the job is off (`UI_CHECK_CI`) until it has one; the same steps run on this PC passed (section 3, "The
  UI-check job").

Base totals (87ead0d, whole test project): 7,143 tests, 7,128 passed, 15 skipped, 0 failed (12 min 32 s).

## 2. What another package may rely on

- `DevSeed.AddMirbadLLMDevSeed(services, configuration, environment)` in `MirbadLLM.Web.Demo` (was `MirbadLLM.Web`, two
  parameters). The settings (`MirbadLLM:DevSeed:*`) and every demo state are unchanged.
- `NavMap.Aliases` gained `/backup?tab=restore` → `/restore`, so Not found's "Old addresses that still work" lists it.
- The CI job is `ui-check` ("UI checks (demo)") in `.github/workflows/ci.yml`; `tools/ui-check/ci-demo.py` starts its
  container. A route added to `routes.json` is checked by CI with the full state set.

## 3. Decisions

### The demo start (item 7, owner decision D3)

"The demo start" is `deploy/demo/demo.sh` starting the master with `MirbadLLM__DevSeed__*` set, in the Development
environment (the demo image's only way to start a master). The seed's code moved to `src/MirbadLLM.Web/Demo/DevSeed.cs`
(namespace `MirbadLLM.Web.Demo`), and `AddMirbadLLMDevSeed` now decides at the master's start, from the configuration
it starts with:

- not configured (any real master, in production or plain Development): nothing is added; no hosted service, no options;
- configured, in Development (the demo start): the seed's hosted service is added, as before;
- configured, in any other environment: it throws "MirbadLLM:DevSeed saves tokens, backs up and restores without an
  operator; it is a development-only setting …", before the host is built, so the master does not start.

The hosted service still checks the environment again when it starts. So production can no longer reach the seed: the
production image runs in the Production environment, where the seed is never registered and setting it stops the
master. Why not a separate assembly in `deploy/demo/`: the seed runs inside the master (the token store, the backup
scheduler, the restore job), so it has to be in the master's process; a hosting-startup assembly would need its own
project, a second publish in the demo stage and a deps file, for the same guarantee. The demo image keeps running the
same binaries as the production image.

Secrets: the seed logs a token's name only (unchanged); the refusal names the setting and the environment, never a
value (`TheMaster_DoesNotStart_WhenTheSeedIsSetInProduction` starts the real `MirbadLLM.Web.dll` in Production with a
seeded token and checks the output has no value and no `tokens.json` was written).

A test host (`WebApplicationFactory`) applies its settings only when the host is built, after this check: a test that
wants the refusal starts the real process, as the test above does.

### /dev/kit (item 8)

Already Development only (phase 0): `KitSample.razor` calls `NavigationManager.NotFound()` outside Development and draws
nothing. `KitSampleLayout` no longer exists (phase 1 removed it). `Program.cs` has no `/dev/kit` line. No other
development-only address exists (no `@page "/dev…"` but this one, no `MapGet` behind `IsDevelopment`). New test
`OldAddressTests.TheDevelopmentSample_IsNotFound_InProduction`: production answers 404 without the sample's markup;
Development (the demo) draws it.

### Main's addresses (item 13)

Main's list: every `@page` of `src/MirbadLLM.Web` at origin/main 5df4000 (34 addresses). Main maps no page with `MapGet`
or `MapFallback` (its `MapGet`s are `/healthz` and the APIs under `/api`, `/v1`, `/metrics`, `/agent/bundles`, all
unchanged). Every one of the 34 is still a page here (`OldAddressTests.EveryPageAddressOfMain_StillAnswers`, a theory over
main's list: none answers 404 or an error, a redirect stays on the console). No address moved; what moved is content
behind a query, and each of those redirects (`OldAddressTests.AMovedAddress_RedirectsToItsNewPlace_…`, one row each,
302 to the new address, which answers 200):

| Main's address | Opens now | Keeps |
|---|---|---|
| `/backup?tab=restore` | `/restore` | nothing to keep |
| `/monitoring` (merged into Overview on main already) | `/` | `?node=` and `?model=`; nothing else |
| `/nodes/{id}?tab=models` (older tab) | `/nodes/{id}` (Overview tab) | the node |
| `/nodes/{id}?tab=commands` (older tab) | `/nodes/{id}?tab=operations` | the node |
| `/nodes/{id}?tab=certificates` (older tab) | `/nodes/{id}?tab=settings` | the node |

Addresses that still exist and need no redirect: `/`, `/access`, `/access/keys`, `/access/mcp`, `/access/tokens`,
`/almanac-publisher`, `/backup`, `/benchmark-history`, `/benchmark-history/{ModelId}`, `/benchmark-jobs`, `/benchmarks`,
`/chat`, `/connect`, `/jobs`, `/keys`, `/login`, `/models`, `/models/{Id}`, `/models/{Id}/benchmark`, `/models/{Id}/logs`,
`/models/{Id}/overview`, `/models/{Id}/settings`, `/models/{Id}/tune`, `/models/install`, `/models/new`, `/nodes`,
`/nodes/{Id}`, `/not-found`, `/profile`, `/releases`, `/scenario-reviews`, `/scenarios`, `/services` (and `/monitoring`
above). New on this branch: `/add-node`, `/evaluate`, `/restore`, `/Error`, `/dev/kit` (Development only).

Queries main's pages read that still mean the same here: Overview `?node=`, `?model=`, `?added=`; Models `?model=`,
`?node=`, `?tags=`; Connect `?client=`, `?model=`; MCP `?mcp-client=`; Playground `?model=`; Add model `?source=`,
`?node=`, `?recipe=`; Benchmark jobs `?model=`; Evidence board `?job=`, `?scenario=`, `?trial=` (and the board's
`revision`, `window`, `node`, `repetition`); output reviews `?run=`, `?window=`, `?repetition=`; Sign in `?returnUrl=`;
node tabs `?tab=`; every list's `?page=` and `?size=`. Not kept: main's node Settings sub-tabs `?section=general|certificate|ca-rotation|hardware`:
Settings is one tab now with every card on it, so `?tab=settings&section=…` opens that tab and the query is ignored.
Main's `?error=1` of Sign in and Profile was a page state, not an address anyone keeps.

### The UI-check job (item 11)

`ui-check` ("UI checks (demo)") in `.github/workflows/ci.yml`, the only job changed there (plus one line in the file's
list of repository variables). It needs `changes`, runs only when `needs.changes.outputs.code == 'true'` (so not for a
Markdown-only change), on `[self-hosted, windows, mirbadllm-win]`, with test-windows' same-repository rule and
`vars.WINDOWS_CI == '1'`, and also `vars.UI_CHECK_CI == '1'` (below). Steps, in cmd as test-windows (the runner's
execution policy refuses PowerShell scripts):

1. checkout (the same pinned action as the other jobs);
2. Python 3.13.17 from its nuget.org package: version and SHA-256 pinned, unpacked in the job's temp folder.
   `actions/setup-python` (tried first, pinned v7.1.0) fails there: its `setup.ps1` "cannot be loaded because running
   scripts is disabled on this system" even with `-ExecutionPolicy Unrestricted` (run 51304540840), so the policy is set
   by Group Policy;
3. `playwright==1.62.0` and `playwright install chromium` (Chromium goes to the runner account's Playwright cache, so
   it downloads once: `C:\WINDOWS\ServiceProfiles\NetworkService\AppData\Local\ms-playwright`);
4. "Docker runs Linux containers here": `docker info` must say `linux`; otherwise it prints what is missing;
5. `docker build --target demo` with the commit (`SOURCE_REVISION`, as preview.sh for operate, releases, updatefail),
   tagged `mirbadllm-demo:ci-<run id>-<attempt>`;
6. `tools/ui-check/ci-demo.py` (new) runs it as `mirbadllm-ci-ui-<run id>-<attempt>` on `127.0.0.1:18090` with
   `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin` and waits
   for healthy (630 s, as preview.sh);
7. `check.py --no-others --quiet`, `contrast.py --no-others`, `keys.py`, `shellwidth.py --routes all --widths
   400,1366,1920 --no-stress`, each on `http://127.0.0.1:18090`, each run when the demo started even if an earlier check
   failed (`!cancelled() && steps.demo.outcome == 'success'`); no `continue-on-error`, so any failure fails the job;
8. `if: always()`: the container's last 60 lines, `docker rm -f` the container, `docker rmi` the image, in plain cmd
   (works even if Python never installed; never fails by itself). Runs on a cancel or timeout (120 min) too.

The state set: demo.sh refuses `restoring`+`restored`, `releases`+`unlisted`, `updatefail`+`password` and `empty` with
any fleet. The set above holds every other state except those that replace the fleet or the sign-in (`takeover`,
`password`, `recovery`, `empty`) and the extras phase 7 left out of its full run (`running`, `unpaired`, `noportal`),
so one set runs, phase 7's "full" plus `imagepin`. `restored` and `unlisted` (phase 7's "run 2", checked then on
its 18 routes) are not in CI: they replace `restoring` and `releases`, and a second start would add about 10 minutes.
A second set is two more steps (start, the four checks, stop) if the lead wants it.

**The runner has no Docker engine.** Runs on this branch (workflow_dispatch, all on the self-hosted runners):

| Run | Commit | UI-check job | What it showed |
|---|---|---|---|
| 51304540840 | 9c1ef75 | failed at setup-python | the execution policy (above). test-windows failed once on a flaky bUnit test of another package (`ModelJobServiceTests.BenchmarkLibraryFiltersTheSameFamilyByMeasuredHardware`, a retired event handler); it passed in the next two runs |
| 51308873437 | 8ca4e48 | failed at the Docker step | `failed to connect to the docker API at npipe:////./pipe/docker_engine … The system cannot find the file specified`; test-windows passed |
| 51312459947 | bc5119c | failed at the Docker step, 1 min 36 s | Python 4 s, Playwright and Chromium 72 s; `docker context ls`: only `default` (`npipe:////./pipe/docker_engine`); `sc query com.docker.service`: Docker Desktop's service is installed and STOPPED (exit code 1077: not started since boot). The runner runs as NetworkService |

So the runner has Docker Desktop's CLI and service installed, but no engine running for the runner's account: Docker
Desktop's engine runs in a signed-in user's session, and NetworkService is not one. What the runner needs: a Docker
engine with Linux containers that NetworkService (or the account the runner runs as) can reach, for example Docker
Desktop started at boot with the runner's account in `docker-users`, or the runner service run as the user who runs
Docker Desktop, or Docker Engine in WSL2 exposed on a pipe or TCP port for the runner. Then set `UI_CHECK_CI=1`.

Until then the job is skipped (`vars.UI_CHECK_CI` unset), so a pull request is not held up, and it is written and
tested on its text (`DeployArtifactsTests.UiCheckJob_*`). The steps after the Docker check were rehearsed on this PC
against my image (the same commands, `ci-demo.py` starting the container on my port 8092 in place of 18090):
see "Rehearsal" below for the run times.

**Rehearsal on this PC** (image of 8ca4e48, the product code of this branch; logs in `work/briefs/p8-demo-logs/`,
outside the repository): the CI job's commands in order, with `DEMO_STATES` as in the job.

| Step | Result | Time |
|---|---|---|
| `ci-demo.py --name mirbadllm-p8-demo --image mirbadllm-demo:p8-demo --port 8092` | healthy | 4 min 23 s |
| `check.py --no-others --quiet` | 0 problems on 88 rebuilt routes | 24 min 6 s |
| `contrast.py --no-others` | 28,520 text nodes on 88 routes in two themes, 0 under the floor | 4 min 27 s |
| `keys.py` | 186 of 186 | 2 min 3 s |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` | the top bar fits at every width | 3 min |
| the stop step's cmd line (`docker logs … & docker rm -f … & docker rmi … & exit /b 0`) | container and image removed, exit 0 | seconds |

So the job should take about 40 minutes on the runner once Docker is there, plus the image build: Python and
Playwright 1.5 min (measured there), the start 4.5 min and the checks 34 min (measured here). The image build was not
timed; the first one on the runner also pulls the SDK and ASP.NET images and the NuGet packages. The timeout is 120 min.
The job then shares the one Windows runner with test-windows (about 16 min), one after the other.

Also checked on this PC with the full state: the seed ran (four tokens saved, named in the master's log without a
value; the backup run failed on the read-only folder as `backups` wants; the restore started, job of 6 models), no
token value in any log under `/tmp/mirbadllm-demo/logs`; the five redirects answered 302 to their new address
(`curl`); Not found lists the four old addresses (screenshot `demo-not-found-1366.png`, 1366 dark, 1.00x; no
sideways scroll at 400 and 1920); `check.py` and `contrast.py` on `/not-found`, `/restore`, `/backup`, `/dev/kit`,
`/access/tokens`, `/monitoring`: 0 problems, 0 under the floor.

## 4. Coverage

| Row | State | How checked |
|---|---|---|
| cov 10 shell-overview 107 "/monitoring redirects to Overview and keeps node and model" | met | `OldAddressTests` rows `/monitoring` and `/monitoring?node=dgx&model=fake-coder&range=1h` |
| cov 50 operate 100 "Node: old tab names in the address (models, commands, certificates) still open the right tab" | met | `OldAddressTests` rows `?tab=models`, `commands`, `certificates` (redirect, 302) |
| changes.md 1.39 "Not found shows … the old addresses that still work" (my part: the list is complete) | met | `NavMap.Aliases` gained `/backup?tab=restore`; `NavMapTests.OldAddresses_LeadWhereTheNewOnesDo`, `AuthPagesTests` (one row per alias) |
| changes.md 7.1 Restore is a page of its own (my part: the old tab's address) | met | `OldAddressTests` row `/backup?tab=restore` |
| BUILD-PHASE8 contract 4 "The demo seed" | met | `DevSeedTests` (6), the seed's work seen in the full-state preview (section 3, rehearsal) |
| BUILD-PHASE8 contract 5 "The UI-check job" | partly: written, Windows self-hosted only, skipped for Markdown, always stops its container, a failure fails the job; cannot run until the runner has a Docker engine | `DeployArtifactsTests.UiCheckJob_*` (2) on ci.yml's text; runs 51304540840, 51308873437, 51312459947 (up to the Docker step); the rehearsal on this PC |
| build-phase8 item 7 DevSeed next to the demo | met | `DevSeedTests` (6, two new) |
| build-phase8 item 8 `/dev/kit` Development only, production Not found | met | `OldAddressTests.TheDevelopmentSample_IsNotFound_InProduction`, `KitSampleTests` (unchanged) |
| build-phase8 item 13 every old address works | met | `OldAddressTests` (42) |

Tests: the whole project twice, on the product code of 8ca4e48 and on the final tree 2d5f47b (the second also has
the `UI_CHECK_CI` assertions): 7,189 tests, 7,174 passed, 15 skipped, 0 failed both times (12 min 5 s and 12 min 13 s;
base 7,143). The 46 new: `OldAddressTests` 42 (34 of main's addresses, 6 moved ones,
the Not found control, `/dev/kit` in production), `DevSeedTests` 2 (the demo start; the real master refusing the seed
in Production), `DeployArtifactsTests.UiCheckJob_*` 2. Build: 0 warnings, 0 errors.

## 5. For the lead

- **Docker on the Windows runner.** The job cannot run until the runner's account reaches a Docker engine with Linux
  containers (section 3). Once it does, set the repository variable `UI_CHECK_CI=1` and dispatch
  `gh workflow run ci.yml --ref <branch>`. The first run will pull the .NET images and NuGet packages. If the owner
  prefers another machine, the job's `runs-on` is the one line to change (never `dgx-spark`).
- **No `c.css` rule, no route move.** `routes.json` is unchanged; the job reads it as it is.
- **Files outside my row:** none. `NavMap.cs` (my row: the redirects of moved routes) gained one alias line.
- **Flaky test seen on the Windows runner** (another package's): `ModelJobServiceTests.BenchmarkLibraryFiltersTheSameFamilyByMeasuredHardware`
  failed once on run 51304540840 with bUnit's "no event handler with ID" (a retired handler; the shared `BunitDispatch`
  retry is not used there), at a commit of mine that changed only ci.yml and a Python script; it passed in the next two
  runs and in both full runs here.
- **For GO-LIVE.md** (finish package): the table "Main's addresses" in section 3 is the list main → new address; no
  address needs a new login; `/dev/kit` answers Not found on the live console as before.
- **Not checked:** the job end to end on the runner (no Docker there); Docker's behaviour on that machine once it is
  installed (port 18090 free, memory for the full state); a second state set
  (`restored`, `unlisted`) in CI.
