# Phase 6, package demo: the `operate` demo state

Branch `redesign/c-phase6-demo`, cut from `redesign/c-phase6` at 0f512b8. Files: `deploy/demo/demo.sh`,
`deploy/demo/hostd.pl` (new: a fake mirbadllm-hostd), `deploy/demo/agent.demo-edge.json` and `agent.demo-rack.json` (new:
the two nodes), `tools/ui-check/preview.sh` and `preview.ps1` (the image of `operate` is built with its commit),
`tools/ui-check/README.md` (its demo part), `tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Release.cs` and
`DeployArtifactsTests.Operate.cs` (new); and in the agent, Development-only: `src/MirbadLLM.Agent/Fakes/DevFakeRuntime.cs`,
`DevFakeRuntimeOptions.cs` (two settings) with the test `tests/MirbadLLM.UnitTests/Multinode/DevSetup/DevFakeDiskAndUpdateHelperTests.cs`,
and one word in `src/MirbadLLM.Agent/Updates/AgentUpdateWatcher.cs` (`AddSingleton` → `TryAddSingleton`; section 3 says
why). `deploy/Dockerfile` did not change.

## 1. State

Done. A new word for `DEMO_STATES`:

    DEMO_STATES=operate tools/ui-check/preview.sh
    DEMO_STATES=attention,operate tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs,library,runtimes,operate tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States attention,operate

`operate` goes alone and with every other state; it is refused with `empty` (like `attention`, `jobs`, `running`,
`library` and `runtimes`). With `recovery` it does nothing, as every other state. Without `operate` nothing changes: every
step sits behind `has operate`, and the preview scripts build with `SOURCE_REVISION=unknown` as before (the default of
the Dockerfile, so the cached agent-bundle layers are reused).

**Needs an image that knows its commit.** The master says an agent is "from another build" only when both versions
name a commit (`ProductVersion.SameBuild`); a local build was `1.0.0+unknown`, which compares nothing. The preview scripts
therefore pass `--build-arg SOURCE_REVISION=$(git rev-parse --short=12 HEAD)` when the list has `operate`. That rebuilds
the four agent bundles once per commit (the agent-bundles stage reads the argument). An image built without it starts
`operate` anyway and the script prints that no agent shows as from another build. The released demo image
(`deploy/release.sh`) is built with its commit.

Start times measured here (container start to the health file): `operate` 22 s (the calm fleet is about 17 s),
`attention,operate` 29 s, `attention,jobs,library,runtimes,operate` 139 s (phase 5 measured 138 s without `operate`). The
build of an `operate` image after a commit took about 4 min here (agent bundles included).

## 2. What another package can rely on: the nodes, what each screen shows, what the demo cannot show

Two nodes join with the join helper and are approved by the script (POST `/api/nodes/{id}/approve`, the Nodes page's
call). Their ids, agent ports and model ports are fixed: `demo-edge` 9450 (models 18250–18299), `demo-rack` 9451
(18300–18349). Two models are added through `POST /api/models`: `fake-speech` (6 GiB) and `fake-ocr` (8 GiB), both on
`demo-edge`. No traffic asks for them; neither starts with MirbadLLM.

### `demo-edge`: Degraded, another build that can be updated from here, host services, an open operation

| Screen | What it shows |
|---|---|
| Nodes (`/nodes`) | Card: Linux, runtime chips, `agent 1.0.0 · 4f0c2a9`, **Degraded**, the three reasons as text, GPU 0 7.5 of 16.0 GiB free, GPU 1 15.5 of 16.0, host RAM 64 GiB, "0 Ready / 2 placed" (`fake-speech`, `fake-ocr`), alerts "Agent from another build: update it" and "1 operation running". In the outdated-agents callout ("2 awaiting update"): `demo-edge · can be updated from here`, so "Update 1 node" is offered. |
| Node, title and bar (`/nodes/demo-edge`) | Degraded, "The models volume has 3.3 % free (below 5 %). (+2 more on Overview)", Drain…, Rotate certificate…, Re-pair…; tabs GPUs 2, Operations 1. |
| Node, Overview | **Agent update**: `1.0.0 · 4f0c2a9 → 1.0.0 · <master's commit>`, "Update from MirbadLLM" with **Update now**, the note that updating does not clear unrelated warnings such as low disk space, "What changes in this update" (a local build has no release notes: "This build carries no release notes"), "Update by hand" (shell, SHA-256, commands). **Attention**, "Why this node is Degraded", three lines: "The models volume has 3.3 % free (below 5 %)", "The cache volume has 3.3 % free (below 5 %)", "placed_gpu_missing: model 'fake-speech' is placed on GPU(s) GPU-…ed001, which the node no longer reports; …", then the disk help and its three steps, then the build alert in words. **Headroom**: two GPUs (8.0 GiB of fake-ocr's reservation on GPU 0, 0.5 GiB other processes on each). **Models on this node**: `fake-ocr` Starting, `fake-speech` stopped, placed on the missing GPU's UUID. **At a glance**: address, OS, 24 cores, discrete 64 GiB, two "Fake GPU (demo)" 16 GiB, runtimes, clock, cache 61.0 GiB free, agent version and "MirbadLLM is 1.0.0+<commit>: update the agent from this master's bundle". |
| Node, GPUs | GPU 0 and GPU 1 (the replaced card, `…ed002`) with VRAM, used, free, reserve. |
| Node, Services | The managed table (below), Managed 4 / Discovered. |
| Node, Operations | **Running now**: `launch` of `fake-ocr`, Running, stage `started`, "running for …" (it stays open for twelve hours). **Unused model files** (Scan storage). **Recent commands**: Enroll, Approve, Settings change ("changed memoryReserveGiB"), Drain, Undrain, all Succeeded, and an agent update **Refused** (`reauthentication_failed`: no signed-in session). |
| Node, Settings | General: agent address, host RAM reserve 4 (set by the script), GPU 0 and GPU 1 reserves empty, the images; Revoke this node. The Agent certificate, CA rotation and Hardware sub-tabs hold the product's own data (90-day certificate, no rotation). |
| Services (`/services`, `/services?node=demo-edge`) | Opens on `demo-edge` (the one node whose agent manages services). Memory bar of its host RAM (reserve 4 GiB). **Managed** (4; "2 running · 10.3 GiB in use"): ComfyUI Running (3.1 GiB RAM, 6.4 GiB GPU, up 3 d 02 h, autostart On), Ollama **Failed** (autostart On), Open WebUI Running, **Protected**, with its risk text, JupyterLab Stopped (autostart Off). **Discovered** (7 found · 4 managed · 2 system): the four managed ones, nginx running and **not managed** ("Add to managed"), ssh and docker "System — not manageable · matches ssh* / docker*". |

Acting on the services works and changes only the fake hostd's state (in its process; a container restart resets it):
Start, Stop, Restart, the autostart switch, Protect / Unprotect, Remove ("stop managing": the unit is discovered again),
Add to managed. The fake applies the real hostd's checks in its order: deny list (403 `denied`), whitelist (404), typed
name for stopping, restarting or turning off autostart of a protected service and for unprotecting it (403 `confirm`).
Seen: Start of Ollama (dialog "Start Ollama?", then Running 1.2 GiB / 4.8 GiB) and turning JupyterLab's autostart on,
through the page, the master and the agent. Changing what is managed (Add, Protect, Unprotect, Remove) needs admin login
in the product, so the page says "Admin login is off" without `password`.

**Update now** and **Update 1 node** need a signed-in session (the product's `Reauthenticate`): without `password` the
master refuses them ("Admin login is disabled (no MirbadLLM:AdminPassword), so this action cannot be confirmed."), which is
also the refused line in the history. With `operate,password`, after signing in, an update is sent: the agent downloads
the bundle from this master into its spool (`/tmp/mirbadllm-demo/demo-edge/state/update`), and the script's stand-in for
the helper answers the order with exit code 1, so the update ends Failed with "The update helper reported exit code 1: The
demo has no update helper: nothing was installed." Nothing is installed or run, in or outside the container. The
Auto-update switch needs no sign-in today: turned on, it sends demo-edge an update every hour, which fails the same way.

**Finding for the actions package and the lead (product, not demo):** after that failure the node page keeps "Waiting
for agent progress". Seen with `operate,password`: Update now said "Update to · 425e320 sent…"; the agent completed its
operation Failed with the helper's message within seconds (its log); the master's reference in `operations.json` stayed
`"status": "open"` and the panel stayed on "Waiting for agent progress" after a reload a minute later. Read in the code: the
reference is closed by an operation event or by `AgentOperationRunner.ResumeOpenAsync` at the master's start; on a real
node a successful update restarts the agent, but a helper that fails without restarting it leaves the master waiting. So
"Update ended: Failed" (contract 3, "a failed update is said in words") shows only after a master restart. Not fixed here.

### `demo-rack`: healthy, another build, no update helper

| Screen | What it shows |
|---|---|
| Nodes | Card: `agent 1.0.0 · 4f0c2a9`, Online, 64 GiB unified ring (0 %), "0 Ready / 0 placed", alert "Agent from another build: update it". In the callout: `demo-rack · This node has no update helper yet: update its agent once by hand (the steps below install the helper).` |
| Node, Overview | **Agent update**: the blocker line instead of Update now, "What changes in this update", "Update by hand". **Attention**: the build alert in words ("Update now isn't available for this node (Agent update says why), so expand Update by hand there for its commands."). Headroom, "No model is placed on this node", At a glance. |
| Node, other tabs | GPUs 0 (unified); Services: "demo-rack can't manage services … Services can be managed on demo-edge."; Operations 0 with Enroll and Approve in Recent commands. |

### What the demo cannot show, and why

- **"Agent outdated" in the product's words.** The product says "Agent from another build: update it" for an agent on
  another commit, and "Agent outdated: update it" only when the agent's protocol is older than the master's
  (`Nodes.AgentOutdated`). The protocol has one version (`Protocol.CurrentVersion = 1`), so no agent can be older; the
  design's "Agent outdated" is the build case here. The health code `agent_outdated` exists in the contracts but nothing
  computes it.
- **A failed service as a reason for Degraded.** A failed host service is not a health reason in the product; demo-edge
  is Degraded by its disk and its GPU, and the failed Ollama shows on the Services tab and page.
- **A certificate close to expiry.** The master issues agent certificates for 90 days and renews them itself; making one
  expire within 30 days would need a master-wide lifetime setting (every node of the state) or editing the registry's
  `certNotAfter` while the agent presents another certificate. Left out; the 30-day warning stays covered by tests.
- **A real disk.** The disk figures are the fake runtime's (`DevFakeRuntime:DiskTotalGiB` 1,862, `DiskFreeGiB` 61); the
  agent's own check turns them into the two low-space reasons. Models and cache share that disk, so both are reported.
- **Containers on demo-edge.** Its agent does not manage containers (the fake runtime has no Docker Engine), so the
  Discovered tab shows "Could not list containers: This node's agent does not manage containers." in red and Containers 0.
  That is today's wording for such a node; the services package may want it quieter.
- **GPU processes.** The fake hostd has no `/gpu-processes` (404), so Monitoring uses budgets for demo-edge, as on a node
  whose hostd predates the route.
- **An update in progress, or its failed end.** With `password` an update can be sent; the panel then shows
  "Waiting for agent progress" and stays there (the finding above), so neither the stages nor "Update ended" can be shown
  reliably. Nothing in the script sends one: it would need a signed-in session.

## 3. Decisions

- **Two nodes, not one.** demo-edge carries everything a node page can show at once (three reasons, an update that can be
  sent, services, an open operation, history); demo-rack shows that another build alone does not make a node Degraded and
  gives the callout a second line with a blocker, so it reads "2 awaiting update" with one that can be updated from here.
- **A fake hostd, not a fake in the agent.** The agent already talks to hostd over a Unix socket (`Agent:HostdSocket`), so
  `deploy/demo/hostd.pl` (plain perl-base, like the fake portal) answers the agent's `HostAgentClient` there. The agent,
  the master and the page are the real code; no product code changed for services.
- **Degraded by the agent's own checks.** The disk reasons come from `StorageCapabilities` over a fake disk; the GPU
  reason from the master's `placed_gpu_missing` after a real card swap: the script places `fake-speech` on GPU 1, stops the
  agent and starts it with GPU 1's UUID replaced (`DevFakeRuntime:GpuUuids`, an existing setting whose documentation names
  this use).
- **Two Development-only settings of the fake runtime**, both off unless set, refused outside Development like the rest of
  `DevFakeRuntime`: `DiskTotalGiB` / `DiskFreeGiB` (no setting changes the agent's free-space threshold or its disk probe,
  and the container's disk cannot be filled) and `UpdateHelperMarker` (the real marker is a root-owned file under `/etc`
  that the demo's user cannot write and no setting names). For the second, `AddAgentUpdates` registers its options with
  `TryAddSingleton` instead of `AddSingleton`, the seam the agent's composition uses for every fake ("a fake registered
  before AddMirbadLLMAgent keeps its place"); nothing else registers them, so production is unchanged.
- **The helper's answer is a failure.** Without it an update would wait 20 minutes for a helper and then fail with "did not
  report"; with it the failure is immediate and says plainly that nothing was installed.
- **The open operation is a launch that takes twelve hours** (`StartDelay` on demo-edge), as `attention`'s demo-lab does
  for an hour: the only operation the fake runtime keeps open.
- **History through the API** the node page's own buttons call (PATCH, drain, undrain), plus one refused update, so the
  Recent commands table shows both outcomes. Model starts are audited without a node id, so they are not in that table.
- **The image's commit only for `operate`**, so the other states keep their build cache.

## 4. Coverage

This package builds no screen; it makes rows visible in the demo. Rows of `_src/cov/50-operate.tsv` (line number in the
file) whose data the demo now produces, my part being the data; the screens are the other packages':

- 2 "Auto-update agents switch": shown on Nodes (it was shown before for any admin). Seen at 1366 dark.
- 3 "N awaiting update list: node, agent version, blocker or 'can be updated from here'": met, both kinds. Seen (the
  callout opened in the browser; `/api/agent-updates` lists demo-edge with no blocker and demo-rack with the helper one).
- 4 "Update N nodes and its result message": "Update 1 node" is offered (seen in the opened callout); its result without
  sign-in is the refusal (seen through the API and with Update now on the node page; the callout's button not pressed).
- 13–18 node card: agent version, Degraded, reasons, per-GPU headroom, placed models, alerts "another build" and
  "operations running": met. Seen at 1366 dark.
- 42–49 Services Managed: tabs, summary, filter, bulk bar, table with running / failed / protected / stopped, Protect /
  Unprotect / Remove, Restart / Stop / Start: met. Seen at 1366 dark; Start and the autostart switch driven.
- 50–52 Discovered: summary, login-off callout, Kind filter, problem line, not-managed nginx with "Add to managed",
  "System — not manageable" lines: met. Seen at 1366 dark.
- 53 service dialog: seen for Start (Ollama). 55 whitelist dialog: needs `password` to act; not driven.
- 57–60, 63–64 node bar and tabs with counts: met. Seen.
- 65–67 Agent update panel: "Update from MirbadLLM" (demo-edge), blocker (demo-rack), What changes (no notes), Update by
  hand: met. Seen. Update now pressed: without `password` the refusal text shows (seen); with `password` the "sent"
  message and "Waiting for agent progress" show (seen), and the ended state does not (the finding in section 2).
- 68–71 Overview: headroom per GPU, models (Starting and the stopped one on a missing GPU), Attention with three reasons and
  disk help, At a glance: met. Seen.
- 73 GPUs table with the replaced card: met. Seen.
- 75 Services tab: met. Seen.
- 76, 79 Operations: Running now with an open launch; Recent commands with Succeeded and Refused: met. Seen.
- 96 reasons an agent cannot be updated from here: "no update helper" shown (demo-rack); "not reachable" is `attention`'s
  demo-old (not listed: an offline agent reports no version), "already running" needs a press with `password`.
- 98 reason help texts: the disk help (model folder low) shown; the others (GPU used outside, program not verified, clock)
  are not produced.
- 110, 111 autostart text and switch, Protect at once / Unprotect asks: shown; Unprotect needs `password` to act.

Findings (`_src/findings/50-operate.tsv`): FL-07 (outdated agents on arrival, a reason on the row, the confirm listing the
nodes) and FL-11 ("Why demo-edge is Degraded" first, reasons in the bar) and FL-18 / FL-19 (service rows, one Services
home) now have demo data; building them is the actions, nodes, node and services packages' work. No `00-cross.tsv` row
is this package's.

## 5. What the lead must do when integrating

- Add the routes of section 2 to `tools/ui-check/routes.json` when the nodes, node and services packages are merged:
  `/nodes/demo-edge`, `/nodes/demo-rack` (they exist only with `operate`), and `/services?node=demo-edge` if wanted. They
  are the routes BUILD-PHASE6 section 2 calls "the nodes of the operate state".
- Start `operate` previews with the scripts (or pass `SOURCE_REVISION` by hand); an image without its commit shows no
  agent from another build.
- With `operate`, `check.py` and `keys.py` see a Starting model (`fake-ocr`) and a Degraded node, so the attention count
  and the Overview change in that state (see the checks below); the calm fleet and the other states are unchanged.
- The `DemoOperate_TheFakeHostd_…` test runs `hostd.pl` on a Unix socket with perl, so it runs on Linux and macOS only (CI)
  and is skipped on Windows; the same calls were made end to end through the page in the demo.

- **Two layout problems in pages of earlier phases that the `operate` data exposes** (not fixed here; neither file is
  this package's). The brief's bar, "check.py over the existing rebuilt routes prints no problems" with
  `attention,jobs,library,runtimes,operate`, is therefore **not met**: 8 problems there, 4 with `attention,operate`.
  1. `/models` and `/models?view=names` (both states, 4 problems): the table scrolls sideways at 1366 (1,342 to 1,388 px in
     1,332). The cause is `fake-speech`'s node cell, "demo-edge · GPU GPU-00000000…" (258 px, the table is `c-tbl--nw`):
     `FleetNodes.GpuText` names a placed GPU the node no longer reports by the first 12 characters of its UUID. Measured by
     hiding rows: without that row the table is 1,332 px. Any model placed on a missing GPU does this on a real fleet.
     Fix wanted: let that cell wrap, or say "GPU missing" (the node page already explains it).
  2. `/` and `/monitoring` (only with eight nodes, the five-state list; 4 problems): the Overview's node scope switch
     (`Dashboard.razor` `ScopeRow`, a `.c-seg` of one button per node, `white-space: nowrap`) is 1,398 px wide at 1366 with
     "All nodes · 8" and eight nodes; `c.css` wraps `.c-seg` only on small screens. Fix wanted: wrap it at every width, or
     a select above a number of nodes. With seven nodes (`attention,operate`) it fits.
  I kept the data (a replaced GPU is the product's own Degraded reason, and eight nodes is a real fleet) rather than hide
  the problems; dropping the GPU swap would leave demo-edge with the two disk reasons only.

### Checks run

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests` (whole project, at
  8bc9f0e): 6,795 tests, 6,781 passed, 14 skipped, 0 failed. New: 4 in `DevFakeDiskAndUpdateHelperTests` (9 cases), 2 in
  `DeployArtifactsTests.Operate`; `DemoOperate_TheFakeHostd_AnswersTheAgentsHostdClient_AsTheRealOneDoes` is skipped on
  Windows (perl with Unix sockets; it runs on Linux CI). The Deploy and DevFake tests were run again after the last README
  change: 87, 85 passed, 2 skipped.
- The fake hostd was exercised inside the demo container with raw requests (list, discovery, protected stop with and
  without the name, deny list, chunked whitelist add, autostart, remove, 404 for GPU processes), and end to end through
  the page (Start of Ollama, JupyterLab's autostart on): the agent's `HostAgentClient` read every answer.
- `DEMO_STATES=attention,operate`, image built from this branch (425e320), port 8092: healthy in 29 s; nodes demo-dgx,
  demo-pc Online, demo-lab Online with its open launch, demo-new pending, demo-old Offline, demo-edge Degraded (3 reasons,
  open launch of fake-ocr), demo-rack Online; `/api/agent-updates` lists demo-edge (no blocker) and demo-rack (no helper).
  Screenshots at 1366 dark: `demo-nodes-1366.png`, `demo-node-edge-1366.png`, `demo-node-edge-services-1366.png`,
  `demo-node-edge-operations-1366.png`, `demo-node-rack-1366.png`, `demo-services-1366.png` (full page; no token or join
  command is on them). `check.py --no-others`: 4 problems on 52 rebuilt routes, all `/models` (above). `keys.py`: 186 of
  186 checks passed.
- `DEMO_STATES=attention,jobs,library,runtimes,operate`: healthy in 139 s, 8 nodes, 17 models. `check.py --no-others`: 8
  problems on 52 rebuilt routes (`/models` 4, `/` 2, `/monitoring` 2, above); every other rebuilt route ok.
- `DEMO_STATES=operate`: healthy in 22 s; demo-edge's history Enroll, Approve, Settings change, Drain, Undrain, agent update
  Refused. Update now pressed in the browser: the refusal text. `DEMO_STATES=operate,password`: signed in, Update now sent
  an update, the stand-in helper failed it (the finding in section 2).
- Not run: `contrast.py` (no page changed and no Operate route is rebuilt yet), the calm demo in a container (nothing runs
  without `operate`; `DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState` and the preview scripts' default
  `SOURCE_REVISION=unknown` cover it), `shellwidth.py`.
- Container `mirbadllm-p6-demo` stopped at the end; port 8090 was not touched.
