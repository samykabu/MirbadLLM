# Phase 8, package demo (wave 2): the seed on the demo start, /dev/kit, main's addresses, the UI checks in CI

Branch `redesign/c-phase8-demo`, cut from `redesign/c-phase8` at 87ead0d. Items 7, 8, 11 and 13 of `BUILD-PHASE8.md`.

## 1. State

WORK IN PROGRESS (this file is kept current while the package runs).

- Item 7, DevSeed: done (section 3, "The demo start").
- Item 8, `/dev/kit`: done; it was already Development only, the test that production answers Not found is new.
- Item 13, main's addresses: done; list in section 3, "Main's addresses".
- Item 11, the UI-check job: written; CI runs in section 3, "The UI-check job".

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

(filled in below once the CI runs are done)

## 4. Coverage

| Row | State | How checked |
|---|---|---|
| cov 10 shell-overview 107 "/monitoring redirects to Overview and keeps node and model" | met | `OldAddressTests` rows `/monitoring` and `/monitoring?node=dgx&model=fake-coder&range=1h` |
| cov 50 operate 100 "Node: old tab names in the address (models, commands, certificates) still open the right tab" | met | `OldAddressTests` rows `?tab=models`, `commands`, `certificates` (redirect, 302) |
| changes.md 1.39 "Not found shows … the old addresses that still work" (my part: the list is complete) | met | `NavMap.Aliases` gained `/backup?tab=restore`; `NavMapTests.OldAddresses_LeadWhereTheNewOnesDo`, `AuthPagesTests` (one row per alias) |
| changes.md 7.1 Restore is a page of its own (my part: the old tab's address) | met | `OldAddressTests` row `/backup?tab=restore` |
| BUILD-PHASE8 contract 4 "The demo seed" | met | `DevSeedTests` (6), the demo states seen in the full-state preview (section 3) |
| BUILD-PHASE8 contract 5 "The UI-check job" | see section 3 | `DeployArtifactsTests.UiCheckJob_*` (2) on ci.yml's text; the CI runs |

## 5. For the lead

(filled in at the end)
