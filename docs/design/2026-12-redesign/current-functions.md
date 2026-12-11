# MirbadLLM: current function map (checklist for the redesign)

Status: 2026-12-10, built from the code of the deployed build (`origin/main` + docs commit 964f43a). Every route,
screen-level surface (page, tab, drawer, dialog, banner, rail item, menu) and, under each one, the information it shows
and the actions it offers. Any redesign must keep every item here or say where it moved. Paths are relative to
`src/MirbadLLM.Web/` unless shown in full; "L" or ":n" is a line number.

Parts: (1) shell, menus, Overview, Nodes, Services, auth and system pages; (2) Node detail, Backup and restore,
Releases, Publisher settings, Model logs; (3) Models, Install, the model editor and wizard, Model overview;
(4) Tune, Benchmark, benchmark library, Job runner, Evidence Board, Saved runs, Scenarios, Scenario reviews,
Playground, Access (Connect, API keys, MCP, Tokens).

## Route index

| Route | Page | In the rail? | Other ways in |
|---|---|---|---|
| `/` | Overview (Dashboard) | Yes, "Overview" | Brand logo, bottom bar |
| `/models` | Models | Yes, "Models" | Bottom bar |
| `/models/install` | Install from recipe | No | Models header button |
| `/models/new` | Add model wizard | No | "Add model" buttons (Overview, Models) |
| `/models/{Id}` and `/models/{Id}/settings` | Model settings (editor) | No | Model tab bar, Models rows |
| `/models/{Id}/overview` | Model overview | No | Model tab bar, Models rows |
| `/models/{Id}/benchmark` | Model benchmark | No | Model tab bar, header job chip |
| `/models/{Id}/tune` | Model tune | No | Model tab bar, header job chip |
| `/models/{Id}/logs` | Model logs | No | Model tab bar |
| `/chat` | Playground | Yes | Bottom bar |
| `/access` (alias `/connect`, URL only) | Access: Connect tab | Yes, "Access" | |
| `/access/keys` (alias `/keys`, URL only) | Access: API keys tab | No (tab) | Status-bar "/v1 open" chip |
| `/access/mcp` | Access: MCP tab | No (tab) | |
| `/access/tokens` | Access: Tokens tab | No (tab) | |
| `/benchmarks` | Model benchmarks (library) | Yes | |
| `/scenarios` | Scenario designer | Yes | |
| `/benchmark-jobs` | Job runner | Yes | |
| `/jobs` | Evidence Board | Yes | |
| `/benchmark-history`, `/benchmark-history/{ModelId}` | Saved runs | No | Links from Model benchmarks, Publisher settings |
| `/scenario-reviews` | Review outputs | No | "Review outputs" / "Review this output" links |
| `/almanac-publisher` | Publisher settings | No | Links on Model benchmarks and Saved runs |
| `/nodes` | Nodes | Yes | Status-bar chips |
| `/nodes/{Id}` | Node detail | Rail node list | Nodes rows, attention menu |
| `/services` | Services | No | Shortcut `g s`, link in StartJobDialog, URL |
| `/backup` | Backup and restore | Yes | |
| `/releases` | Releases | Yes | Version card in rail foot |
| `/profile` | Admin profile (password) | No | Person icon in status bar |
| `/monitoring` | Redirect only | No | URL |
| `/login` | Sign in | No | Redirect when signed out |
| `/Error`, `/not-found` | Error and Not found | No | Framework |

The detail per surface follows. Query-string entry points (`?model`, `?node`, `?tags`, `?source`, `?recipe`, `?tab`,
`?run`, `?window`, `?repetition`) are listed under their pages.

## Function map, part 1: shell, menus, Overview, Nodes, Services, auth and system pages

Paths are relative to `src/MirbadLLM.Web/`. "L" = line.

---

### Shell: status bar (top bar, every page except /login)

Source: `Components/Layout/MainLayout.razor` L12-66, `Components/Layout/StatusReadout.razor`
Reached from: always visible (sticky) on every MainLayout page.

Shows:
- Menu button (hamburger) `nav-toggle`, visible below 960 px only (MainLayout L14; app.css L725), hidden again below 640 px (app.css L776).
- Brand lockup (cube mark + "MirbadLLM"), links to `/` (MainLayout L17-19). Hidden below 640 px (app.css L778).
- Live readouts (StatusReadout, refreshed every 5 s):
  - Single node (StatusReadout L51-80): **Free** (GiB available), **GPU** (% utilisation; hidden below 640 px, app.css L784), **Ready** (`ready / total` models), **Fleet attention** (count; `0` in calm style, else the issue menu).
  - Several nodes (L9-50): **Ready** (`ready / total`), **Nodes** (`online / total online`), **Fleet attention**; plus chips: red "N nodes not serving" / "N nodes offline" (link to `/nodes`, L35-41); amber "Node degraded" / "N nodes degraded" (link to `/nodes`, L42-48).
  - Paused chip "API paused" / "Node X paused" / "N nodes paused" while a maintenance window is open; links to the model's Benchmark or Tune page; window descriptions only in the `title` tooltip (L81-87).
- Alert chips (MainLayout L25-43):
  - "Admin login disabled" (red chip, not a link; explanation only in tooltip "Set MirbadLLM__AdminPassword…") when no admin password is set.
  - "/v1 open: no API keys" (amber chip, links to `access/keys`) when no inference key exists and none is required.
- End buttons (MainLayout L45-65): Take the tour (compass), Keyboard shortcuts (keyboard icon), Theme toggle (moon/sun, `aria-pressed`), Admin profile (person icon, link to `/profile`), Log out (POST form to `logout`).

Actions:
- Hamburger: opens the side rail as a drawer (js/shell.js, `data-nav-toggle`).
- Brand: go to Overview.
- Fleet attention count (`<details>` "issue menu", StatusReadout L116-130): click opens a dropdown listing **Models (n)** with served name + state ("Failed", "Stalled", "Slow"…) linking to `models/{id}`, and **Nodes (n)** with name + state (+ "Draining") linking to `nodes/{id}`.
- Not-serving / degraded chips: go to `/nodes`.
- Paused chip: go to the running job's `models/{id}/benchmark` or `/tune`.
- "/v1 open" chip: go to `/access/keys`.
- Tour, shortcuts, theme, profile, log out (no confirmation on log out).

#### Keyboard shortcuts dialog
Source: MainLayout L151-192 (`#shortcuts-dialog`), handled in `wwwroot/js/shell.js` (L597 GO map, L738-775).
Reached from: `?` key, status bar keyboard button, rail foot "? Keys" button.
Shows: three groups.
- Go to: `g d` Overview, `g m` Models, `g n` Nodes, `g c` Playground, `g k` Access, `g s` Services, `g b` Backup & restore.
- On this page: `a` Add a model (actually global: navigates to `models/new`, shell.js L760-762), `n` New chat (opens Chat from other pages), `/` focus the page filter, `←` `→` move between tabs/options, `Esc` close dialog/tour/list.
- On a model's pages: `b` Run a benchmark (opens its confirmation), `t` Tune it (opens its confirmation).
Actions: Close (X), Esc, `?` toggles.

#### Guided tour and one-time tips
Source: `wwwroot/js/tour.js` L13-74; hosts `#tour-root` and `#tip-slot` (MainLayout L136, L196).
Reached from: status bar compass button, rail foot "Take the tour", `data-tour-start`.
Shows 9 steps (some page-bound): "Find your way by job" (rail), "Every node, live" (rail nodes / readouts), "Memory headroom per node" (/), "Service level at a glance" (/), "Run a model" (/models), "Add a model" (/models), "Grow the fleet" (/nodes), "One endpoint for every model" (/access), "That is the tour".
One-time tips (dismissible, per browser): `tune` (Tune page), `overview` (Overview window selector: "Pick the time window here… History is kept for one hour").
Actions: next/back/close the tour (Esc closes); dismiss tip.

#### Connection lost banner and reconnect dialog
Source: `Components/Layout/ReconnectModal.razor` (+ `.razor.js`).
Reached from: automatic when the Blazor circuit drops.
Shows:
- Non-blocking banner "Connection lost — reconnecting… (last update just now / N ago)" (L9-15).
- Blocking dialog "Connection to the server lost": "Reconnecting…", "Couldn't reconnect. Trying again in N s.", "Couldn't reconnect. Retry, or reload the page.", "The server paused this session.", "Couldn't resume the session…" (L17-43).
Actions: Retry button, Resume button. Cannot be dismissed with Esc while disconnected.

#### Unhandled error bar
Source: MainLayout L198-203 (`#blazor-error-ui`).
Shows: "Something went wrong on this page. Reload to continue."
Actions: Reload link, Dismiss (X).

---

### Shell: side rail (main navigation)

Source: `Components/Layout/MainLayout.razor` L68-127, `RailCounts.razor`, `RailNodes.razor`
Reached from: always visible at ≥960 px; drawer below that (hamburger / bottom bar "Menu"), with a close (X) head and backdrop (MainLayout L69-74, L128).

Shows (groups and items, in order):
- (no title, "Watch") **Overview** `/` + count badge: attention count (orange) when anything needs attention, otherwise fleet generation tok/s (RailCounts L6-16).
- **Run**: **Models** `/models` + badge `ready/total` (tooltip "Ready of all models"); **Playground** `/chat`; **Access** `/access`.
- **Benchmarks**: **Model benchmarks** `/benchmarks`; **Scenario designer** `/scenarios`; **Job runner** `/benchmark-jobs`; **Evidence Board** `/jobs`.
- **Fleet**: **Nodes** `/nodes` + badge `serving-with-reading/total` (tooltip "Reporting of all nodes"); then the **rail node list** (RailNodes): one row per node (excluding Revoked and PendingApproval), sorted by id: state dot (green online / amber degraded / red offline-incompatible-pending takeover / grey), node **id** (ellipsis-truncated), a thin memory-used bar (no number; aria-hidden); tooltip "id · state · memory N% used" (RailNodes L6-28, L64-80).
- **Admin**: **Backup & restore** `/backup`; **Releases** `/releases`.
- Foot: "Take the tour" button; "Docs & website" external link (new tab, `https://mirbadllm.vektragrid.com/docs/`); version card "MirbadLLM {version}" linking to `/releases`; "? Keys" button opening the shortcuts dialog (MainLayout L113-126).

Not in the rail (reachable only another way):
- `/services` (shortcut `g s`, link inside StartJobDialog "Services page", URL).
- `/profile` (status bar person icon only).
- `/benchmark-history`, `/benchmark-history/{ModelId}`, `/scenario-reviews`, `/almanac-publisher`, `/models/install`, `/access/keys`, `/access/mcp`, `/access/tokens`, `/keys`, `/connect` (covered in other parts of this map).
- `/monitoring` (redirect only), `/not-found`, `/Error`, `/login`.

Actions: each item navigates; active item highlighted (NavLink). Node rows open `nodes/{id}`.

### Shell: bottom bar (phones, <640 px)
Source: MainLayout L143-148.
Shows/Actions: Overview, Models, Playground, Menu (opens the rail drawer). Nodes is not on the bar.

---

### App-wide banners (top of `<main>`, above every page)

Order: RecoveryBanner, TakeoverBanner, MaintenanceBanner, WhatsNew, one-time tip slot, then the page (MainLayout L131-139).

#### Recovery banner
Source: `Components/Layout/RecoveryBanner.razor`.
Shows (only when applicable):
- "Recovery mode. MirbadLLM serves only the Restore tab and answers /v1 with 503 until a fleet backup is installed…" (L7-16).
- "MirbadLLM__Recovery__Mode is still set… Remove it from the master's configuration." (L17-26).
Actions: none (no link to the Restore tab).

#### Takeover (fencing) banner and dialogs
Source: `Components/Layout/TakeoverBanner.razor`.
Shows:
- Red warning "MirbadLLM__Fencing__Takeover is still set." + explanation (L15-24).
- Failed banner while action is needed: headline, "This master runs epoch N", list of nodes with reason (stale master / competing master / returned with higher epoch) (L26-48).
- Green "done" notice after a takeover/continuation, dismissible (L67-78).
Actions:
- **Take over…** (L52) → ConfirmDialog "Take over the nodes? Only if the previous master is stopped": plan list (epoch change, consequences, timeout), typed confirmation of a fixed phrase, error callout; disabled with an explanation callout if admin login is off (L80-123). Confirm "Take over" (destructive).
- **Continue takeover for {node}…** per returning node (L56-62) → ConfirmDialog with plan, type the node id, confirm "Continue takeover" (L125-165).
- Dismiss (X) on the done notice.

#### Maintenance banner (API paused)
Source: `Components/Layout/MaintenanceBanner.razor`; polls every 2 s.
Shows one notice per open window:
- Restore: "API paused while a backup is restored — N left… until ~HH:MM. Clients get 503 with a Retry-After." (L16-23)
- Global job: "API paused for benchmarking/tuning — N left. MirbadLLM is running a benchmark on {model}…" (L24-31)
- Node-scoped job: "Node X paused for …", the exempt models still serving, "Models on other nodes keep serving." (L32-45)
Actions (not for restore): **View progress** (link to the model's benchmark/tune page), **Stop benchmark / Stop tuning** (cancels the job immediately, no confirmation; label turns "Stopping…") (L47-55, L135-141).

#### What's new callout
Source: `Components/Layout/WhatsNew.razor`.
Reached from: shown once per browser after the controller build changes (localStorage `mirbadllm.seenBuild`).
Shows: "MirbadLLM was updated to {version}", "N changes since this browser last saw it" (+ "the latest ones; the full list is on Releases" when truncated), up to 6 release-summary entries.
Actions: **All releases** (link `/releases`), **Got it** (dismiss and remember).

---

### `/` Overview ("Command Deck")

Source: `Components/Pages/Dashboard.razor` (+ `Components/Widgets/NodeScopeRail.razor`, `SignalChart.razor`, `FleetStatsPanel.razor`, `ServiceLevelPanel.razor`, `ModelTable.razor`, `LineChart.razor`; `Components/Ui/NodeGroup.razor`, `NodeCard.razor`, `MemoryHeadroom.razor`, `StatTile.razor`)
Reached from: rail "Overview", brand, bottom bar, `g d`, `/monitoring` redirect (keeps `?node=` and `?model=`), Error/NotFound "Go to Dashboard".
Query parameters: `?node=` (scope), `?model=` (open readout), `?added=` (post-add suggestion).

Header (L15-36):
- Title "Overview"; subtitle "Where models run, how fast, and what needs you · N nodes" + live "updated" stamp.
- Time window segmented radio **5 min / 15 min / 60 min** (only when monitoring history runs) (L18-32). One-time tip anchored here.
- **All models** (ghost link `/models`), **Add model** (primary link `/models/new`).

Alerts (L38-67):
- Red callout: live data or node-state read error (`dashboard-error`).
- Amber callout "Monitoring isn't running on this host, so there is no history to show…" (`monitoring-unavailable`).
- Green callout after adding a model (`?added=`): "{name} was added. Start it from Models, then tune it…" with **Go to Models**, **Tune it** (`models/{id}/tune`), **Benchmark** (`models/{id}/benchmark`).

#### Node scope rail (multi-node only)
Source: `Widgets/NodeScopeRail.razor` L9-35, `Ui/NodeCard.razor`.
Shows: "Scope" caption + online count; **All nodes** card (fleet memory ring, "N nodes · N running", memory text); one card per node: memory ring (% used), name, state icon + word, meta line (GPU…), one bead per placed model (filled in model colour when Ready, ring when not; model name only in tooltip), count text. Page dots under the horizontally scrolling track (js/overview.js).
Actions: click a card to scope the whole page to that node (`aria-pressed`), click again or "All nodes" to unscope; dots jump between screenfuls.

#### KPI strip (L76-104)
Shows (StatTile with value, unit, detail line, sparkline trend over the window):
- With traffic: **Generation** tok/s; **Requests** req/min; **TTFT p95** (slowest Ready model); **Error rate** %.
- Without traffic: one **Traffic** tile "No requests" + reason.
- Always: **Memory free** GiB; **GPU** %.

#### Signal panel (L106-143)
Shows: title "Signal · generation by model, GPU use by node, last {window}"; info (i) button opening a popover with the chart explanation; lead: big total tok/s (last bucket), facts **Ready** `ready/registered`, **Run · wait**, **In flight**, **Errors** % (warning icon above 5 %); Signal chart (WebGL/canvas): stacked generation per model, legend with swatches, axis max, GPU heat strip one row per node/GPU with labels, start/end time labels; visually-hidden table with now/avg/peak; empty text when no data.
Actions: info popover.

#### Fleet today panel (FleetStatsPanel)
Shows: **Requests served** (since…), **Tokens today** (since local midnight), **Crash-free streak** ("since the last model crash" / "no crash since counting began"), **Error budget** "% left" (target under N % failed).

#### Empty state (no models) (L150-166)
Shows: "No models yet" + definition of a model. Actions: **Add from a folder** (`models/new`), **Download from Hugging Face** (`models/new?source=download`). Rendered after the KPI and Signal panels.

#### Service level panel (ServiceLevelPanel)
Shows: per bar (availability, error budget, latency budget): label, note, value, word (Good/…), 10-segment bar; then streak chips.

#### Leaderboard (ModelTable; only with monitoring history) (L172-177)
Shows: title "Leaderboard", note "on {node}/every node/this host, last {window} · select a row for the full readout"; sortable columns: model (swatch, rank #n, name button, where = node · runtime), State badge, Tok/s (or input tok/s marked "in") + sparkline, Run · wait pips, KV cache ring + %, TTFT p95 (ms), Req · err (count + error % or "no data"; warning above 5 %). Empty row text "No model is Ready … Start one on Models." Folded row "N not running" (chevron) expanding to rows with name, state badge, where (no link, no actions).
Actions: sort by any column header (▲/▼), click a row or its name to open/close the readout, Esc closes, **Show all nodes** (when scoped), expand/collapse the not-running fold.

#### Model readout (L1335-1483)
Shows when no row selected: "Readout · Select a model in the leaderboard for its throughput, latency, cache, router counters and history here." or why a Ready model has no metrics.
Shows when selected: swatch + served name, state badge, model id, where (node · runtime), job chip "Tuning/Benchmarking · view progress" (link); hero: generation (or input) tok/s, running · waiting, KV cache %; "Stamina": KV headroom % bar, latency budget % (TTFT p95 vs target) bar; four figure groups: Throughput (generation, prompt, requests/min, running/waiting, KV cache), Latency p50/p95 (TTFT, inter-token, end-to-end, queue), Cache and decoding (prefix cache hits, spec-decode accepted when present, preemptions/min, tool calls/min, finished by reason/min), Router since controller start (requests, failed, error rate, in flight); four mini charts: Gen tok/s, Running/Waiting, TTFT p95, KV cache.
Actions: Close (X) and Esc; **Logs** (`models/{id}/logs`), **Benchmark** (`models/{id}/benchmark`), **Tune** (`models/{id}/tune`); job chip link.

#### Nodes section (L182-227)
Shows: heading "Nodes · memory a new model can get, GPU, disk and downloads"; "N Ready of N models" (link `/models`). Per node (NodeGroup panel): memory ring, node name (link `nodes/{id}` when known), state badge, Draining chip (stale), "N Ready of N", platform line "OS · unified/discrete", stale note "Last seen … · figures are the last known, not live" / "not placed" note / unknown node note, reasons, "X of Y free · GPU N%"; "Running · tok/s" list of Ready models (swatch, name link to `models/{id}/overview`, tok/s), "N stopped models"; node facts: GPU %, Temp · power, Peak used in window, Model disk free (tooltip: free of total, folder count); downloads line ("No downloads in progress" / "Downloading {repo} · N% · speed (+N more)"); runtime chips; "Ready N / N" chip (again); collapsed **Memory breakdown** (`<details>`, MemoryHeadroom bars per GPU or unified).
Single node without groups: MemoryHeadroom bar.
Actions: node name link, model links, expand memory breakdown.

#### History (single node, or scoped) (L1580-1660)
`<details>` "History · Last {window} · {node}", open only when a node is scoped.
Shows: unified node: tiles Memory used, GPU utilization, Power, Temperature; charts GPU utilization, Memory by model (stacked) with help. Discrete node: tiles Host RAM used, GPU utilization (average), Power, Temperature; charts GPU utilization per GPU, Host RAM, one "GPU n memory by model" chart per GPU. Collecting text when no samples.
Actions: expand/collapse; chart help popovers.

#### Next links (L229-236)
Shows/Actions: three cards **Try a model** (`/chat`), **Connect a client** (`/access`), **Run a model** (`/models`).

---

### `/monitoring` (redirect only)
Source: `Components/Pages/Monitoring.razor`.
Reached from: old links/bookmarks only (URL). Redirects to `/` keeping `?node=` and `?model=`. No UI of its own.

---

### `/nodes` Nodes

Source: `Components/Pages/Nodes.razor` (+ `Nodes.razor.css`), `Ui/AgentUpdatesCallout.razor`, `Ui/NodeRowMenu.razor`, `Ui/RowMenu.razor`, `Ui/NodeActionDialogs.razor`, `Ui/AddNodeDialog.razor`, `Ui/JoinCommandView.razor`, `Ui/PendingNodeFacts.razor`, `Ui/Pager.razor`
Reached from: rail "Nodes", `g n`, status bar node chips, attention links, tour step.

Header (L12-25):
- Title "Nodes"; subtitle "The machines this master runs models on… Open a node for its GPUs, services, operations, agent and certificate." + live stamp.
- Agent updates (AgentUpdatesCallout, in the header actions): **Auto-update agents** switch (admin; toggles automatic agent updates, no confirmation); collapsed `<details>` "**N awaiting update**" listing node (link), agent version, blocker or "can be updated from here", and **Update N nodes** (pushes updates to every pushable agent, no confirmation); result message ("N updates sent; not sent: …").
- **Add node** (primary, admin with login) → AddNodeDialog.

States: green status callout with the last action's message (L27-33); "Node monitoring is not running" empty state (no registry/cache); "Reading nodes…" loading; red error callout; "No nodes yet" empty state with **Add node**.

Summary band (L79-84): tiles **Nodes** (N; "N reporting · N without a reading"), **Models placed** (N; "N Ready now"), **Memory free** (GiB on reporting nodes), **GPUs** (count; distinct GPU names).

Node cards grid (3 / 2 / 1 columns at >1200 / >760 / less) (L85-173). Per card:
- Node **id** (link `nodes/{id}`), display name under it when different, "agent {version}", OS chip, runtime chips.
- State badge (+ Draining chip, + running job chip "Benchmarking/Tuning …" linking to the job), reasons text, "last seen …" when not serving.
- Headroom: discrete: per-GPU bar "GPU n · X free of Y", "Host RAM X free"; unified: ring % used, "X free of Y", "Unified memory / Host RAM, CPU only / no GPU reading"; no reading: "—" + why.
- Models: "N Ready / N placed"; placed-model pills (dot green when Ready) linking to `models?model={id}`.
- Alerts list (icon + words): certificate expired / expires in N days, N models failed, certificate rotation failed, agent incompatible/outdated, agent from another build, N operations running; or "None".
- "Open >" link (same target as the id).
- Actions corner: **Approve…** button (pending node with key) and "⋯" row menu.
Pager under the grid (page, page size).

#### "⋯" node row menu (NodeRowMenu non-inline, RowMenu popover)
Items depending on state: **Approve…**, **Reject…** (pending), **Drain…** / **Undrain…** (approved), **Rotate certificate…** (approved, reachable, rotation enabled), **Re-pair (rekey)…**, **Revoke…** (approved). Each opens its confirm dialog. Keyboard: Enter/Space/arrows/Home/End/Esc.

#### Node action dialogs (NodeActionDialogs; shared with Node detail)
All: ConfirmDialog (modal, Cancel focused, Esc cancels), stay open on refusal with a red error callout.
- **Approve** "Approve {name}": pending facts (address, OS, hardware, key fingerprint via PendingNodeFacts), note that approval pins this key; or "has not enrolled yet" message.
- **Reject**: consequence text (enrollment request and pending key deleted, join tokens stop).
- **Drain** / **Undrain**: consequence text (running models keep serving).
- **Rotate certificate**: consequence, current expiry, "Rotating…" progress line.
- **Re-pair (rekey)**: step 1 explanation with uid, **Token lifetime** select, login requirement callout; step 2 shows the command (JoinCommandView, or a container script + rekey token for container agents), uid, expiry, approval note. Cancel becomes **Close**.
- **Revoke** (danger fill): consequence (models placed there become unplaced), checkbox **Stop and unplace {models}** (required when models are placed), note on drain during revoke, **type the node id** to confirm, login requirement.

#### Add node dialog (AddNodeDialog), 3 steps: Details → Join command → Approve
- Step 1 "Add a node": explanation; login-disabled callout; **Node id** (live validation: "Checking the registered nodes…", refusal text, or hint "Lower-case letters, digits and hyphens… cannot be changed later"); **Display name (optional)**; **Token lifetime** select. Confirm **Create join command**.
- Step 2 "Join {name}": "Run this on {name} as an administrator." JoinCommandView: OS tabs (Linux, Windows, macOS when available), per OS radio **Paste the token at a prompt** / **Token in the command**, explanatory notes, command block(s) with **Copy the command**, token block with **Copy the token**, missing-OS note, facts (Node uid, Enroll URL, CA hash, agent bundles with sha256, Expires), copy-failed note. Waiting line "Waiting for the agent to connect…" with **Check now** and **Withdraw token** (no confirmation); expired callout; note that closing does not cancel the token.
- Step 3 "Approve {name}?": green "The agent enrolled…" callout, pending facts, **Reject** button (in the body, no separate confirmation), Confirm **Approve**. Cancel label **Close**.

---

### `/services` Services

Source: `Components/Pages/Services.razor` → `Components/Ui/NodeServices.razor` (same component as Node detail's Services tab), `Ui/NodeSelector.razor`
Reached from: shortcut `g s`; link "Services page" in StartJobDialog (`Ui/StartJobDialog.razor` L38); URL. Not in the rail or bottom bar. Query: `?node=`, `?tab=`, pager `managed*`/`discovered*`.

Header: title "Services"; subtitle "Daemons, containers and Windows services that share a node's memory with the models… Each node's page has the same list under its Services tab."

Scope bar (NodeServices L15-27): "Node" + node selector (several nodes) + "Open {node} →" link to the node's Services tab; live stamp.
Callouts: red error; green notice (last action); amber "this node's agent can't manage services" with links/buttons to switch to nodes that can; amber "Windows SCM unavailable"; amber "host agent missing" (macOS / Linux variants) with install guidance (NodeServices L35-131).

Tabs: **Managed (N services)** / **Discovered (N found)** (`?tab=`).

#### Managed tab
Shows: summary "N running · X in use"; loading line; empty state "No services to manage" with OS-specific guidance (launchd / SCM / systemd); filter field "Name, unit or description" (`/` focuses it) + match count; bulk bar with **Restart**, **Stop**, **Start** for selected, **Clear selection**; note "Protected services are left out of bulk actions…"; table: select checkbox (disabled for protected) + select-all, **Service** (display name, Protected tag, description, error line, row buttons **Protect** / **Unprotect**, **Remove**), **Kind** (+ unit code), **State** (badge + detail), **Memory** (RAM, GPU), **Uptime**, **Autostart** (switch "Start at boot"; no confirmation), actions **Restart** + **Stop** (when up) or **Start**. "Nothing matches the filter." Pager.
Dialogs: per-service Start/Stop/Restart confirm (destructive for stop/restart; risk callout; protected services require typing the name); bulk confirm; whitelist dialogs: Remove ("stop managing"), Unprotect (type the name), Add to managed (Display name, **Protected** switch, risk callout, login-disabled callout, type-to-confirm, error).

#### Discovered tab
Shows: summary "N found · N managed · N system"; OS-specific intro; login-off callout; filter + **Kind** segmented filter with counts (not on Windows) + match count; **Refresh** button; loading "Listing every service and container…"; host agent / SCM missing notes; per-source problem lines; table: Service, Kind (when "all"), State, Memory, Autostart detail, action **Add to managed** or "Managed" tag (system services: no action). Pager.

---

### `/login` Sign in

Source: `Components/Pages/Login.razor` (EmptyLayout: no shell).
Reached from: redirect from any page when signed out (`Layout/RedirectToLogin.razor`, keeps `returnUrl`); after password change / log out.
Shows: brand, "Sign in", lede "Admin access to the MirbadLLM console…", error callout "Wrong password, or too many attempts. Wait a minute and try again." (`?error=1`), foot note "API clients never sign in here: they call /v1 with an API key."
Actions: **Admin password** field (autofocus), **Sign in** (POST `login/submit` with antiforgery and returnUrl).

### `/profile` Admin profile
Source: `Components/Pages/Profile.razor`.
Reached from: status bar person icon only.
Shows: "Change admin password" panel; when login is disabled: "Admin login is disabled. Set MirbadLLM__AdminPassword… and restart"; error paragraph (`?error=1`) "Check your current password and enter a matching new password of 12–256 characters."; collapsed **Reset a forgotten password** with host-side steps.
Actions: **Current password**, **New password** (12-256), **Confirm new password**, **Change password and sign out** (POST `/profile/password`).

### `/Error` Error
Source: `Components/Pages/Error.razor`. Reached from: server exception handler only.
Shows: "Something went wrong", red callout "The server hit an error… Reload the page, or go back to the Dashboard.", Request ID (look for it in the controller log). Actions: none (no button or link).

### `/not-found` Not found
Source: `Components/Pages/NotFound.razor`. Reached from: unknown routes.
Shows: "Page not found", "Nothing lives at this address. The page may have moved, or a model it pointed to was deleted."
Actions: **Go to Dashboard** (`/`), **See all models** (`/models`).

---

### Shared primitives used above (behaviour that every page inherits)
- `Ui/PageHeader.razor`: optional back link (label "Back" by default), H1 (focusable), subtitle slot, actions slot.
- `Ui/ConfirmDialog.razor`: modal `<dialog>`, title, body, Cancel (autofocus) + Confirm (primary / danger / danger-fill), Esc cancels, no close (X) button, confirm disabled while running or when `ConfirmDisabled`.
- `Ui/Drawer.razor`: non-modal right side panel (only used by Models' detail drawer); close button is a chevron-right icon "Close details"; Esc / outside click close.
- `Ui/RowMenu.razor`: "⋯" popover menu (anchor-positioned, keyboard support).
- `Ui/NodeFilter.razor`: node filter as segmented radios (≤4 nodes) or a select (used by Models).
- `Ui/NodeCard.razor`, `Ui/NodeGroup.razor`: Overview node cards and panels (see Overview).
- `Ui/AgentUpdatePanel.razor` (Node detail): "Agent update" section: versions "agent → controller"; states verified / updating (4-stage progress) / ended (failed callout); operation id + **View operations**; **Update now** / **Retry update** (no confirmation); blocker text; collapsed **What changes in this update** (release notes) and **Update by hand** (commands + **Copy**).

## Function map, part 2: Node detail, Backup & restore, Releases, Publisher settings, Model logs

Paths are relative to `src/MirbadLLM.Web/Components/`.

### /nodes/{Id} — Node detail

Source: `Pages/NodeDetail.razor` (markup 1-147, tab fragments 544-1828). Query keys kept in the URL: `tab` (overview, gpus, services, operations, settings; old values `models`→overview, `commands`→operations, `certificates`→settings, :251), `section` (Settings sub-tab), `services` (Services sub-tab), pager keys `models*`, `ops*`, `audit*`, `managed*`, `discovered*`.
Reached from: Nodes list rows (`Pages/Nodes.razor`, `Ui/NodeGroup.razor`), rail node list (`Layout/RailNodes.razor:13`), status readout popover (`Layout/StatusReadout.razor:127`), Models list / Model overview / ModelHeader node links, Agent updates callout, Services page "Open <node>" link. Not in the rail as its own item.

Shows (header, :15-63):
- Title = node id (mono font); when a display name differs, id chip + display name.
- State badge (Online / Degraded / Offline / Pending…, with Draining variant); "Draining" chip; job chip "<Benchmark|Tuning> on <model>" linking to the job.
- OS badge and CPU arch; one chip per runtime kind the node reports.
- First health reason (when not Online) with "(+N more on Overview)"; "last seen <relative>"; live "updated" stamp.
- Back link "Nodes".
- Page-level status callout after an action (`node-status`, :65) and error callout (`node-error`).
States: "Node monitoring is not running" empty state (no registry/cache, :73); "Reading the node…" loading line; "Node not found" empty state with "All nodes" button; error callout when the read failed.

Actions (header, `Ui/NodeRowMenu.razor` Inline mode, :59): Approve… (pending node, primary), Drain… / Undrain…, Rotate certificate… (only when the rotation service runs), Re-pair…, Reject… (danger group, pending node). Revoke is not in the header (moved to Settings > General danger zone). Each opens a dialog in `Ui/NodeActionDialogs.razor` (see below).

Tabs (`Ui/Tabs.razor`, line variant, :118): Overview · GPUs (count) · Services · Operations (count "open") · Settings (badge "CA rotation" while a CA rotation is pending for this node, :242).

#### Tab: Overview (:689-833)
Two-column grid (`page-grid--two`): left = Agent update, Headroom, Models on this node; right = Attention, At a glance.
- **Agent update** panel (`Ui/AgentUpdatePanel.razor`), shown only when the agent build differs from the controller or an update operation exists:
  - Shows: "<agent version> → <controller version>"; states: "Agent build verified" (ready callout; if still Degraded a link "View health warnings and recovery steps" that scrolls to Attention); "updating" busy callout with stage text or "Waiting for the agent to reconnect"; "Update ended: <outcome>" failed callout with error; 4-step progress list; "Operation <id>" with "View operations" link (switches to Operations tab); blocker sentence when Update now is not available; message / progress-error lines.
  - Collapsed `<details>` "What changes in this update": count of merged changes and `ReleaseSummary` (Added/Fixed/Changed, max 8 lines each, "and N more"); or "This build carries no release notes".
  - Collapsed `<details>` "Update by hand": shell name, bundle SHA-256, command block, Copy button (Copied / copy-failed note); or "This master has no agent bundle for this node's OS".
  - Actions: **Update now** / **Retry update** (primary, small; no confirmation dialog; label "Sending update…" while busy), View operations, Copy commands, expand the two details.
- **Headroom** (`Ui/MemoryHeadroom.razor`): discrete node = one bar per GPU ("GPU n · name", total, "X can be given to a new model (free minus the reserve)", stacked bar models/other/free/reserve, legend, mismatch note) plus "Host RAM x free of y"; unified/CPU node = one bar with total, admittable, legend, mismatch note. Section note explains which memory model. "No memory reading from this node yet." when missing.
- **Models on this node** (:1039): note "N Ready · M placed"; table Served name (link to `models/{id}`, id under it), State (badge with "since"; failure summary when Failed; progress note when Ready), Runtime, Budget (GiB, "measured at start" for process runtimes), GPUs (indices / "Shared" / "All"); pager. Empty: "No model is placed on this node. Choose this node in a model's Placement section to run it here." No actions in the table other than the model link.
- **Attention** (:730): "Nothing needs attention on this node." or a panel with: "Why this node is Degraded"; list of all health reasons; per-reason help lines; disk-recovery how-to (OS-specific steps and an external Apple / Microsoft guide link opening a new tab) when the model root is low; alerts (certificate expiring/expired, rotation error, protocol mismatch, build differs with pointer to "Update now" / "Update by hand"); CA rotation pending line; draining note; fencing line (stale / competing / pending takeover / needs continuation); pending-approval note (waiting to enroll / enrolled waiting for approval); agent-details read error.
- **At a glance** (`HardwareSection`, :1613; titled "Hardware and agent" when shown in Settings): Address; Other addresses; Operating system + kernel; CPU; Memory model; GPUs list (name, VRAM, details); Runtimes; per-runtime "versions" list with "default", CUDA version and "Not verified: launches with it are refused" badge; Clock offset (from the agent snapshot); Cache (model roots with free GiB); UID; Agent version (+ "MirbadLLM is <v>: update the agent from this master's bundle"); Protocol. Read-only.

#### Tab: GPUs (:932-998)
- Empty state: "has not reported its GPUs yet" / "no supported GPU, runs on CPU" / "no GPU".
- Vulkan experimental note; unified-memory note ("shown under Headroom on the Overview tab").
- Table: GPU (index: name, UUID, details), VRAM total, Used, Free, Reserve, Utilization (or "Shares host memory" across 4 columns). Apple Silicon gets one synthetic row from telemetry. Read-only, no actions.

#### Tab: Services (:1134-1150)
- Pending node: "This node waits for approval. Its services can be listed and managed once it is approved."
- Otherwise `Ui/NodeServices.razor` with `ShowHeadroom=false`, sub-tabs in segmented style with query key `services`. Full contents under **Shared: NodeServices** below.

#### Tab: Operations (:1154-1218)
- **Running now**: count "N open"; when a benchmark/tuning job runs here, a panel with Job (link), model id, Phase, Running for, Ends about. Open operations table: Operation (kind + id), Target, State, Stage, Running for; pager. Empty: "Nothing is running on this node right now."
- **Downloads** (only when the agent snapshot lists downloads, :544): note "N running"; table Folder (+ repo id), State (Completed / Failed / Cancelled / Queued / Downloading; "Paused: needs the Hugging Face token again. Restart it with the token from <model>'s download row" with link to the model editor; failure summary), Progress ("x of y"). No actions here.
- **Unused model files** (`Ui/NodeStorageCleanup.razor`, shown when the remote folder service exists): button **Scan storage**; list of unreferenced, non-partial folders with checkbox and size; when any ticked, "Type <node id> to permanently delete N selected folders" input and **Delete selected files** button; status line ("No unused model folders found." / "Review these unreferenced folders…" / per-folder "deletion submitted" or error).
- **Recent commands** (:1192): table of up to 200 audit lines for this node (Command name, target ids, Result badge Succeeded/Refused/Failed/Accepted/Unknown, When relative with ISO tooltip, Who (Admin session / System / API ip / Configuration, raw actor in tooltip), Detail + error code); pager. Empty: "No commands recorded for this node yet."; "The audit log is not running on this master."; audit read error callout.
  - Action **Clear history** → inline text "Clear this node's visible history? The audit log is retained." with **Confirm clear** / **Cancel** (writes a `node.history.clear` marker; lines before it are hidden, :192-203, :366).

#### Tab: Settings (:1569-1828) — segmented sub-tabs, query key `section`
Sub-tabs: General · Agent certificate · CA rotation · Hardware and agent.
- **General** (:1593, form :1711):
  - States: "This node has no stored record yet"; "Node settings can't be changed here: the node admin service is not running".
  - Form groups (label column 160 px + fields): Identity (Display name, max 100, "Empty = the node id"; Labels, space-separated); Network (Agent address `https://host:9443`; Other addresses, one per line); Memory (Host RAM reserve / Memory reserve GiB; one "GPU n reserve (GiB)" per discrete GPU; Concurrent starts, with hint "Saved with the node, not applied yet"); Images (Default vLLM image; Approved vLLM image digest; Default llama.cpp image; Approved llama.cpp image digest).
  - Error callout for parse/save errors. Sticky action bar appears only when the form differs from the record: **Save** (sends a PATCH of changed fields) and **Discard changes**.
  - **Danger zone** "Revoke this node" with explanation and **Revoke…** button (opens Revoke dialog).
- **Agent certificate** (:1399): Expires, Renewal due, Key fingerprint, Pending key (awaiting approval), Rotation stage, Rotation id, Last step, New certificate expiry, Last error; note pointing to header actions (Rotate certificate, Re-pair). Read-only.
- **CA rotation** (:1446): "No CA rotation has run on this master." or Rotation id + stage text, Started, This node's progress, Last error; note to delete backups made before the rotation. Read-only (CA rotation itself is started elsewhere).
- **Hardware and agent**: same `HardwareSection` as Overview's "At a glance".

#### Dialogs: node actions (`Ui/NodeActionDialogs.razor`, one `ConfirmDialog`, stays open until the server answers; error callout in place)
- **Approve <name>?**: pending facts (`Ui/PendingNodeFacts.razor`: Node name + id, Request from, Agent address, OS·arch, GPUs, Agent version, Enrolled at, Key fingerprint) and pinning note; or "has not enrolled yet… Run the join command first" (Approve disabled). Buttons Cancel / Approve.
- **Reject <name>?** (destructive): deletes enrollment request and pending key, invalidates unused join tokens. Cancel / Reject.
- **Drain <name>?**: no new starts or placements; running models keep serving. Cancel / Drain.
- **Undrain <name>?**: Cancel / Undrain.
- **Rotate the certificate of <name>?**: explanation, current expiry, "Rotating…" spinner. Cancel / Rotate certificate.
- **Re-pair <name>?**: explanation with uid; Token lifetime select (10 min, 30 min, 1 h, 4 h, 24 h); admin-login-required callout when no admin password is set (confirm disabled). Confirm "Create rekey command". After creation the title becomes "Re-pair command for <name>" and shows either the container-agent script (bootstrap node) + rekey token + uid + expiry, or `Ui/JoinCommandView.razor` (OS line tabs Linux / Windows / macOS; Linux and Windows have a segmented choice "Paste the token at a prompt" / "Token in the command"; command blocks with Copy buttons; token block with Copy; facts Node uid, Enroll URL, CA hash, agent bundles with sha256, Expires; missing-OS note; copy-failed note). Buttons Close / Done.
- **Revoke node <id>?** (destructive, filled red): consequence (N models become unplaced), checkbox "Stop and unplace <ids>" (required when models are placed), drain-while-revoking note, "Type <id> to confirm" input, admin-login requirement. Cancel / Revoke node.

#### Shared: NodeServices (`Ui/NodeServices.razor`) — used in Node detail > Services and on /services
- Optional node scope bar (/services only): Node selector, "Open <node>" link, live stamp.
- Callouts: error; notice; "<node> can't manage services" with reason and links/buttons to switch to nodes that can; "Windows services can't be read right now" (SCM); "Host agent not installed" for macOS (install command `sudo bash install-agent.sh install-hostd`) or Linux (`sudo bash deploy/hostd/install-hostd.sh`), with detail.
- Optional memory headroom bar (off on Node detail).
- Sub-tabs: **Managed** (count) · **Discovered** (count "found"). Discovered refreshes every 6 ticks while open.
- **Managed**: summary "N running · X in use"; loading line; empty state per OS (points to Discovered); Filter input (name, unit or description) with count; bulk bar ("Tick services to…" / "N selected", **Restart**, **Stop**, **Start**, **Clear selection**, protected-services note); table: select checkbox (protected rows disabled), Service (display name, Protected tag, description, error; row buttons **Protect** / **Unprotect**, **Remove**), Kind + unit, State + detail, Memory (RAM, GPU), Uptime, Autostart switch (button role=switch), row actions **Restart** + **Stop** (running) or **Start**; pager; "Nothing matches the filter."
- **Discovered**: OS-specific intro text; "Admin login is off" callout; Filter; Kind segmented radio with counts (not on Windows); count; **Refresh** button; loading line; host-agent / SCM missing notes; per-error warning lines; table Service (title, unit, "System — not manageable · matches <rule>"), Kind (when All), State + detail, Memory (RAM, GPU except containers), Autostart detail, action **Add to managed** or "Managed" tag; pager.
- Dialogs: **service dialog** (start/stop/restart/autostart; effect text; autostart-comes-back note; protected services need the name typed); **bulk dialog** ("<Verb> N services?", list with state or memory, skipped list, autostart note); **whitelist dialog** (Add: effect, Windows `install-agent.ps1 -AllowService` instruction, Display name input, Protected switch; Unprotect: effect and risk; Remove: effect; admin-login callout or "Type <name> to confirm"; error callout).

### /backup — Backup & restore

Source: `Pages/Backup.razor` (markup 1-1076). Query key `tab` (backup, restore) plus pager keys `files*`, `preview*`, `progress*`.
Reached from: rail "Backup & restore" (`Layout/MainLayout.razor:108`). Some notes elsewhere point here (CA rotation note on Node detail mentions backups but has no link).

Shows (header): title "Backup & restore"; long subtitle listing what one file holds and that checkpoints are downloaded again on restore.
Tabs: **Back up** · **Restore**.

#### Tab: Back up (:30-391)
- **Schedule hub** (:34): shield icon; heading "Backups run every day" / "Backups need setup" / "Scheduled backups are off"; sentence; **Back up now** (primary; disabled when the directory is not ready; "Backing up…" + indeterminate progress bar). Facts row: Last run (time, Succeeded + file name + "no API keys or private scenario history", scenario-history notice; or Failed + error; or "None since MirbadLLM started; newest file …"), Result (Succeeded/Failed badge), Next run, Keeps "The newest N".
- **Setup checklist** (:1655, only when items exist): heading "Setup needed" / "Worth setting up", count "N of M items stop backups"; items with level badge Needed / Recommended / Optional, title, fix text with config keys and commands, collapsed "Details" with the raw message. Items: backups off; directory not writable; NAS share mounted but not visible; share not mounted; last share change failed; share warning; host agent missing (no NAS possible); scheduled backups carry no secrets; share password not kept yet.
- **Where backups are stored** (left column panel, :80): Writes to (path or "off"); Schedule "Daily at HH:mm, controller time" (+ invalid value note); effective destination sentence; "Checking where backups go…"; destination status badge (Local disk / Network share / Connected / Not visible yet / Not mounted) + description.
  - When the host agent is available: radio **Local disk / SMB share / NFS export** with field help popover.
  - Local: note about the host path and reinstall risk; **Disconnect the share** (when a share is configured; needs admin login) → dialog "Disconnect the backup share?" (unmounts, deletes saved NAS password; Disconnect / Cancel; error in place).
  - SMB/NFS fields: Server, Share / Export path, Subfolder (optional), [SMB] Username, Password, Domain (optional), SMB version (3.1.1 / 3.0 default / 2.1); [NFS] NFS version (4.1 default / 3). Each with field help popover and hint. Buttons **Test connection** ("Testing…", result callout) and **Save destination** (needs admin login) → dialog "Save the backup destination?" with plan list (mount point, existing backups hidden under the mount, password handling, replaces current) and error in place.
  - Admin-login hint "Changing the destination needs admin login. Set MirbadLLM__AdminPassword…". Destination error callout.
- **Backup files** (left column, :269): note "N in <dir>"; table File, Created, Size, **Download** link (`api/backup/files/{name}`); pager. Empty: "No backup files yet… Point the directory at a NAS… (see the README)".
- **Download a copy to this computer** (right column, :319): Passphrase (password input, 4-segment strength meter, strength text, min 8 characters), Confirm passphrase (mismatch message); warning callout when no passphrase (no secrets section); hint to keep the passphrase elsewhere; **Download backup** ("Preparing…"); error callout; ready callout ("Downloaded <file> (size, encrypted section included / no API keys…)" or a one-time link valid two minutes).

#### Tab: Restore (:28, :393-1072)
Left: vertical step list (Choose a backup file → Pick what to restore → Restore), not clickable. Right: the current step.
- **Step 1, form** (:613): radio cards **Configuration import** / **Fleet disaster recovery** (disabled unless the master runs in recovery mode); mode hint; "Nothing changes yet" note; **Backup file** picker (`.json`); **Passphrase**; **Hugging Face token (optional)** (`TokenPicker`, saved tokens from Access > Tokens); **Preview restore** ("Reading…"); error callout.
- **Step 2a, configuration preview** (:678): "What this backup holds" with **Choose another file**; facts: Made (time, host, version), Models (new / changed / identical), API keys (none / encrypted, enter passphrase and preview again / N new, N already here; saved tokens), Services (containers, managed services per node), Running models, History (benchmark, tuning, start times, omitted), Private scenario history, Agent updates (automatic/manual), Backup destination (+ **Use these settings** button).
  - **Models** table: select-all and per-row checkbox (disabled with problem text), Model (name, id, tags, problem), Compared with this box (New / Changed + fields / Identical), Node (placement badge + detail + target node select "Leave unplaced" / node list with "(draining)"; GPU auto-choice note), Checkpoint (Manual: copy by hand / Download size from repo / On disk), Auto-start (Yes/No, "Was running"); pager; per unmatched backup node a select "Choose per model above / Leave all unplaced / Place all on <node>".
  - **Nodes** table (when present): Node in the backup (+ "Same uid as … here" / "No node here has its uid"), Settings (Not applied / Same / N to apply + list), Storage as reported (+ Differs); guidance that storage lives in `agent.json`.
  - **Options**: Models that already exist here: Replace with the backup's / Keep what's here; checkboxes Import API keys (and saved tokens), Restore the Services list, Start the models that were running, Apply node settings, Restore benchmark and tuning measurements…, Connect the backup destination again. **Restore N models** (disabled with 0 selected) → dialog "Restore N models?" with plan lines and error in place.
- **Step 2b, fleet recovery preview** (:409): "Fleet recovery: what this backup restores" + **Choose another file**; facts Made, Master (instance id, epoch), Models, API keys, CA (in encrypted section / not in backup), Running models, Also restored; Nodes table (Node + id + uid prefix, State, Certificate: expired → re-pair with `join --rekey` / valid until / not enrolled); private scenario note; "This master is not empty… refused" callout with blockers; **Install backup and restart** (danger; disabled when not empty or no CA) → dialog "Install this backup as the fleet's master?" with plan list and required checkbox "The previous master is stopped"; error in place.
- **Fleet installed** (:393): "Backup installed: restarting into normal mode" with master id/epoch, counts, CA note, takeover note, notes.
- **Step 3, restore progress** (:532): state + started time; error callout; notes list; table Model, State, Progress (percent, bytes, progress bar, detail); pager; while running **Cancel restore** (outline danger, no confirmation) + note; when finished **Go to the Dashboard** and **Restore another file**.

### /releases — Releases

Source: `Pages/Releases.razor`. Reached from: rail "Releases" (`Layout/MainLayout.razor:109`), version link at the bottom of the rail (:121), "All releases" in What's New (`Layout/WhatsNew.razor:19`).
Shows: title; subtitle "This is MirbadLLM <version>…"; empty state "No release notes in this build"; filter "Kind of change" (segmented radio All / Added / Fixed / Changed with counts, aria label only); "No changes in this category"; timeline grouped by UTC day (date column) with one card per merged PR: title (external link to the PR, new tab), "#number · short commit · merged time", chip "Running" (current build) or "Not deployed yet" (newer than the running build), `ReleaseSummary` grouped lines (Added / Fixed / Changed with count; each line with its PR number link).
Actions: filter radio; PR title link; PR number links. No search, no paging, filter not kept in the URL.

### /almanac-publisher — Publisher settings

Source: `Pages/AlmanacSettings.razor`. Reached from: "Publisher settings" link on Benchmark library (`Pages/BenchmarkLibrary.razor:67`) and Saved runs (`Pages/SavedRuns.razor:15`). Not in the rail.
Shows: title "Publisher settings", back link "Saved runs"; "Portal destination: <destination>"; when paired "This installation has a publisher credential. Choose an individual saved result to publish."; status message.
Actions: when not paired, **Single-use invitation** password input and **Pair installation** button. No unpair, no credential details, no link to where publishing happens.

#### Shared: AlmanacSubmit / AlmanacWithdrawal (`Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`) — used on Saved runs (per tuning run) and in ScenarioShare
- Collapsed `<details>` "Review public snapshot": "These fields will be visible to everyone on <destination>", JSON preview (focusable `pre`).
- Actions: **Publish to Model Almanac** (paired) / **Publish as a new revision** (revisions allowed and a publication exists; note "Earlier versions remain available") / "Configure the publisher credential on this instance to publish." (no link); after publishing **Open publication** link; **Check publication status** (tooltip only explains it); after a check that finds one, sentence and **Confirm withdrawal** / **Withdraw all revisions** (one click, outline style, no dialog); status / error message.

### /models/{Id}/logs — Model logs

Source: `Pages/Logs.razor`. Reached from: ModelHeader tab "Logs" (`Ui/ModelHeader.razor:201`), Models list row link and row menu (`Pages/Models.razor:174,181,245`), Dashboard model card "Logs" (`Pages/Dashboard.razor:1401`), Model overview failure callout "Open the log" (`Pages/ModelOverview.razor:45,52`).
Shows: not-found empty state "No model called "<id>"" with **Go to Models**; otherwise ModelHeader (model name, state, tabs Overview · Settings · Logs · Benchmark · Tune, job chip); toolbar: **Follow new lines** switch, "The last 200 lines of ss-<id>, then live output.", line count ("(oldest dropped past 2,000)"), **Download** (saves the lines shown as `<id>.log`); log pane (`pre role=log`, focusable) with "Waiting for output…" when empty.
Actions: Follow switch, Download. No search, filter, pause, wrap toggle, clear or jump-to-end.

## Models area: function map

Paths below are relative to `src/MirbadLLM.Web/Components/`.

### /models (Models list)

Source: `Pages/Models.razor` (+ `Pages/Models.razor.css`)
Reached from: rail item "Models" with live count (`Layout/MainLayout.razor:84`), mobile nav (`MainLayout.razor:145`); Dashboard "All models", "Go to Models", "Run a model" tile, the models summary link (`Pages/Dashboard.razor:33,61,187,234`); "Go to Models" / "Start one on Models" links on Chat, Connect, Logs, ModelBenchmark, ModelTune, editor not-found; ModelHeader "← Models" back link.
URL-only query parameters: `?model=<id>` opens the detail drawer for that model (`Models.razor:336,340`); `?node=<id>` limits the list to one node (`Models.razor:391-396`); `?tags=a,b` preselects tag filters (`Ui/TagFilter.razor:5`).

Shows:
- Page header "Models", subtitle "Every model on the fleet, where it runs and how it is doing…" plus a LiveStamp ("updated …") (`Models.razor:12-13`).
- Error callout (lifecycle error, live-data error or nodes error), one at a time (`Models.razor:21-27`).
- Loading text "Loading models…" (`:29-32`).
- Empty state "No models yet" with an explanation of what a model is (`:33-48`).
- Toolbar: "Find" search box with a `/` keyboard-shortcut hint; "X of Y models · N running" count (`:51-62`).
- Node filter (segmented control, or a select when there are more than four nodes), only when there is more than one node (`:57-60`, `Ui/NodeFilter.razor`).
- Tag filter row "Filter by tag": one toggle per tag in use with its count, plus "X of Y models" (`:63`, `Ui/TagFilter.razor:9-35`). Hidden when no model has a tag.
- "No model matches" inline empty state when filters exclude everything (`:66-73`).
- Table (`:79-266`), split into two collapsible groups, "Running · N" and "Stopped · N" (`:97-104`). Columns:
  - Model: colour swatch, served name (link to `/models/{id}/overview`), id under it when it differs from the served name, up to 3 tag chips and a "+N" chip (`:112-120`).
  - Where: node name (link to `/nodes/{id}`), node state when not serving, "The master has no such node" for an unknown node, GPU text, "Not placed"; runtime label under it (`:121-146`).
  - State: StateBadge with elapsed time; "Tuning"/"Benchmarking" chip (link to the job page); "Restart pending" chip with an Apply button; crash note; failure summary (cut to 140 characters) with a Logs link; start progress text with a Logs link; on-demand summary (`:147-180`).
  - Memory (budget GiB), Context (tokens), KV cache, Speculative, Tok/s (sparkline for the last 3 minutes plus number; "input tok/s" for embedding models), Requests (router total plus "N% failed" when above 5%) (`:181-195`). KV cache and Speculative hide when the panel is narrower than 1100 px (`Models.razor.css:195-205`).
  - Actions (`:196-262`).
- Pager: page number and rows per page (10, 25, 50, All; default 25) (`:269`, `Ui/Pager.razor:72,93`).
- Detail drawer (`:272-311`): served name and StateBadge; hero with generation (or input) tok/s, running · waiting pips, KV-cache ring gauge; "Throughput, last 3 minutes" line chart; "Placement and settings" (Node link, Runtime, OS, Memory reserved, Context, KV cache, Speculative, On demand, Image for SGLang/NIM/TensorFold/Basalt); "Router, since controller start" (Requests, Failed, Error rate, In flight).

Actions:
- Header buttons: "Install from recipe" → `/models/install`; "Scenario designer" → `/scenarios`; "Model benchmarks" → `/benchmarks`; "Add model" (primary) → `/models/new` (`:14-18`).
- Empty state: "Add from a folder" → `/models/new`; "Download from Hugging Face" → `/models/new?source=download` (`:44-47`).
- Find box filters by served name, id or node as you type; `/` focuses it.
- Node filter; tag toggles (multi-select, AND); tag "Clear".
- Group header buttons collapse/expand Running and Stopped (`:103`).
- Row click, or Enter/Space on a focused row → opens the detail drawer and writes `?model=` (`:111,340-342`).
- Served-name link → Overview; node link → node page; job chip → Benchmark or Tune page; Logs links.
- "Apply" (restart pending) → opens the Apply changes dialog.
- Start (Stopped/Failed; shows "Queued"/"Starting…"; disabled with a tooltip while a job measures the model) → start with admission; on a memory refusal opens "Start X anyway?" (ModelLifecycle). "Cancel" for a queued start. Stop (Ready/Starting), no confirmation. Disabled "Stopping…" otherwise (`:200-226`).
- Row "⋯" menu (`Ui/RowMenu.razor`): Chat (only when Ready, else greyed "· start it first"), Logs, Benchmark (only when Ready, else greyed "· needs Ready"), Tune, Edit → `/models/{id}` (`:227-251`).
- Drawer actions: Ready → "Try in Playground" (`/chat?model=`), "Readout" (`/?model=<id>`, Dashboard); Stopped/Failed → "Start"/"Queued". Close button (`:301-309`).
- Pager: previous/next, page size.

#### Dialogs on /models
- Apply changes dialog (`Ui/ApplyChangesDialog.razor`), see below.
- "Start X anyway?" force-start dialog (`Ui/ModelLifecycle.razor:8-18`): needed GiB on node, free after reserve, reserve, free total, held by other starts; warning that it can push ComfyUI, Ollama or other models out of memory. Buttons: Cancel, "Start anyway" (destructive).

### /models/install (Install from recipe)

Source: `Pages/InstallModel.razor`
Reached from: Models page header button "Install from recipe" (`Models.razor:15`). Not in the rail.

Shows:
- Page header "Install from recipe" with back link "Models".
- Recipe select (from `InstallRecipe.Catalog`), "Recipe source" external link.
- Target node select ("Choose a node", then `DisplayName (id)` for approved, non-revoked nodes).
- Requirements report "Requirements on <node>": one line per requirement with item, state and detail (`ModelEditor/RecipeTargetReport.razor`).
- "Checking target…" status; plain-text error paragraph (`:30-33`).

Actions:
- Change recipe / target → re-runs the preview.
- "Refresh inventory" (needs a target).
- "Install and leave stopped" (enabled when the preview says it can prepare) → installs and navigates to `/models/{id}/settings` (`:73`). No progress display other than disabled controls.

### /models/new (Add model wizard)

Source: `Pages/ModelEditor.razor` (IsNew), plus `Components/ModelEditor/*`
Reached from: "Add model" on Models (`Models.razor:18`) and Dashboard (`Dashboard.razor:34`); empty states "Add from a folder" / "Download from Hugging Face"; editor not-found state "Add model".
URL-only query parameters: `?source=download` opens the Hugging Face tab (`ModelEditor.razor:1369,2020`); `?node=<id>` preselects the node (`:1373,2135`; nothing in the app links with it); `?recipe=…` only opens the "Import a Model Almanac recipe" disclosure (`:92,1376`; nothing links with it).

Shows:
- Header "Add model", back link "Models", subtitle that changes with the runtime (llama.cpp / MLX / vLLM / other) (`:38-53`).
- Save error callout with a details list; save notice callout (`:63-88`). Both at the top of the page.
- "Import a Model Almanac recipe" disclosure (`<details>`): Recipe JSON file input; once read: model name · repository revision · runtime · context · slots, required runtime image digest; "Apply to new model draft" button; status line (`:90-102`).
- Stepper "Add model steps" (`:105-144`): numbered buttons, each with label and hint, states current / done (check) / todo / locked (disabled, tooltip "Finish the steps before this one first"), plus a progress meter. Steps depend on the fleet and runtime (`:1464-1490`):
  1. Where: "Placement" (several nodes), "Runtime" (one node offering more than one runtime) or "GPUs" (one discrete node). Absent otherwise.
  2. Checkpoint (absent for NIM).
  3. Name and tags.
  4. Memory / "llama.cpp settings" / "MLX settings" / "Basalt settings" / "Container settings".
  5. Tuning (vLLM only).
  6. Review.
- Footer (sticky): Back or Cancel, "Step N of M", blocker text ("Choose a node first.", "Choose at least one GPU.", "Choose a checkpoint folder.", "Finish the download, or pick a folder instead.", "Choose the GGUF file.", "Fill in the id and the served name.", "Fix the fields marked in red first.", runtime-specific problems), "Next: <step>" (disabled while blocked), and on Review "Add model" (submit) (`:1281-1309`, `:1549-1559`, `:1633-1665`).

#### Step: Placement (several nodes) — `ModelEditor/PlacementSection.razor`
- Node select "Choose a node": each node with label, state text and fit word; nodes that refuse placement are disabled (`:18-28`). Hint: "Pick the node first…" or the node's fit message.
- GPUs on a discrete node: GpuPicker (below). Vulkan note on Vulkan nodes (`:122-128`).
- Fit line ("fits"/"does not fit", or "has room for the budget, but the budget is below what this context needs") (`:132-150`).
- Runtime picker; before a node is picked it shows only vLLM and llama.cpp, both disabled, hint "Choose the node first" (`RuntimePicker.razor:9-29`).
- "Keep serving during benchmarks and tuning" checkbox with info button (`:163-173`).

#### Step: Runtime / GPUs (one node) — `ModelEditor.razor:166-189`
- Intro naming the node and what the runtime choice means; RuntimePicker; GPU picker for a discrete node.

#### RuntimePicker — `ModelEditor/RuntimePicker.razor`
- Segmented radio group: vLLM always; llama.cpp, MLX, SGLang, Basalt, TensorFold, NIM when the node reports them (`:43-113`). Locked to the saved runtime on an existing model.
- Hint per runtime (process vs container, which node) and "<node> also runs …"; "The runtime is chosen when a model is added." when locked (`:114-179`).

#### GpuPicker — `ModelEditor/GpuPicker.razor`
- Checkbox per GPU: label, free GiB after reserve (or "— (no fresh reading)"), UUID; disabled with "Not with the GPUs ticked: tensor parallel needs GPUs of the same model and memory." (`:17-46`).
- Missing GPUs ("no longer on <node>… Untick it and pick another GPU.") (`:47-57`).
- llama.cpp with several GPUs: "Per-GPU budgets (GiB)" number inputs, error or sum hint (`:60-94`).
- Hint describing split mode / tensor parallel per runtime (`:95-123`).

#### Step: Checkpoint — `ModelEditor.razor:191-481`
- Runtime-specific intro text.
- "Checkpoint source" radio cards: folder ("Pick a checkpoint under the models root") / "Download from Hugging Face".
- Folder mode, llama.cpp or Basalt: Folder select (`folder · size`), placeholder explains "Folders unavailable" / "Choose the node under Placement first" / "No folders found"; folder error callout; for llama.cpp the GGUF picker in folder mode (below).
- Folder mode, other runtimes: Folder select (`folder · GiB · format`), folder error, "Detected: architecture, format, GiB weights, max context, may support MTP. The fields below were filled in from it." (`:269-297`).
- Download mode fields: Repo id, Revision, Folder, Access token (TokenPicker of saved tokens), Allow patterns (`:300-319`). "Inspect repo" button; inspect error; "Detected format"; llama.cpp → GGUF variants table + projector choice, or warning "This repo has no GGUF files"; MLX → warning when repo is GGUF only; vLLM on a GGUF repo → Variant select with size vs available memory, and a warning that vLLM GGUF support is experimental (`:321-400`).
- Download control: "Start download" (disabled until a node is chosen); progress (state, bytes of total, rate, %, progress bar, "Also downloading on this node: …"), "Cancel download"; failed → summary, "Full output" disclosure, "Retry download", "Dismiss"; completed → "Download complete…" and "Dismiss" (`:402-469`). After a llama.cpp download completes, the GGUF picker for the folder (`:471-477`).

#### GgufPicker — `ModelEditor/GgufPicker.razor`
- Repo mode: table Variant (radio) / Size / Parts / Fit per GPU ("needs at least …"); explanatory hint; "Vision projector (mmproj)" radios incl. "None" (`:11-80`).
- Folder mode: "GGUF file" select (or text input when the agent lists none) + "Read header"; error callout; header summary (File, parts, Architecture, Type, Size, Layers, Trained context, Pooling, Attention, Chat template); fit lines for the estimate (`:81-134`).

#### Step: Name and tags — `ModelEditor.razor:492-699`
- Identity: Id (locked after creation), Served name; "Default reasoning effort for chat requests" select (runtimes that support effort) with note; conflicting-qualification reason; "Almanac model family (optional)"; "Advertised maximum context in tokens (if known)"; Node (read-only text on a one-node fleet); RuntimePicker and GPUs (edit mode, one node); Model path (hidden for NIM) (`:498-547`).
- Tags: built-in tag toggles (with "· suggested" marks and descriptions as tooltips), custom tag chips with remove buttons, "Add your own" input + "Add tag", "Add suggested (N)", error, "N of max. Prefilled with the suggested tags…/Changing tags never needs a restart." (`:548-612`).
- Source (hidden for NIM): warning "No download source — this model can't be re-downloaded after a restore"; Repo id (hint "Downloads into /models/<path>"), Revision, Allow patterns; "Extra checkpoints" list (Repo id, Folder, Revision, Allow patterns, Remove) and "Add a checkpoint" (`:616-699`).

#### Step: Memory / runtime settings
- vLLM "Memory and context" (`:875-1009`): Memory budget (GiB) with suggested formula, "Too small for this context" breakdown, node fit line, "Won't fit right now / Fits right now" against free memory and reserve; Max model len (presets + Custom…); Max num seqs (presets + Custom…); Max batched tokens; KV cache dtype (+hint); Quantization (+hint).
- llama.cpp (`ModelEditor/LlamaCppSection.razor`): "llama.cpp settings" — Context per request (hint with `-c` total and trained context), Parallel slots, GPU layers (CPU-only / partial offload hints), Flash attention, K cache type, V cache type, Batch, Micro-batch, Threads, Embedding mode switch → Pooling + "Emulate dimensions"; otherwise Chat template (GGUF's own / Built-in + name / File + filename) and Reasoning. "Memory" — Memory budget with "Below/Above the estimate" + "Use the estimate", fit line, Estimate table (Weights, KV cache, Recurrent state, Compute, CUDA/backend context, Budget, Host RAM, Per GPU) and calibration note. "llama-server" — llama.cpp version select (unverified versions disabled, "not on the node"), Draft model (speculative), Extra args with refused-flags callout and the refused list, "Start when the controller boots".
- MLX (`ModelEditor/MlxSection.razor`): "MLX settings" — Context size, Parallel requests, Prompt cache (GiB), Default answer length, KV cache bits, Chat template arguments (JSON), Trust remote code (with warning), Draft model folder, Draft tokens, Adapter folder. "Memory" — budget, "Use estimate", fit, estimate + formula, no-KV note. "mlx_lm.server" — mlx-lm version, Extra args with refusals, "Start when the controller boots".
- SGLang / NIM / TensorFold / Basalt "… container" / "Basalt settings" (`ModelEditor.razor:746-872`): Memory budget (hint; SGLang `--mem-fraction-static`); Image (with suggestions datalist), Image digest (required for NIM), Extra args (not Basalt), Environment variables, Secret variables (link to Access › Tokens), Registry login token name, Registry username, registry hint; Basalt: Pack filename, Context tokens per request, Concurrent requests, KV cache type; TensorFold: Context tokens per request, Concurrent slots, KV cache dtype; SGLang/TensorFold: Speculative decoding switch → Algorithm, Draft depth (SGLang), Draft model path (+hint when not listed in Extra checkpoints); "Start automatically".

#### Step: Tuning (vLLM only) — `ModelEditor.razor:1011-1237`
- Parsers: Tool call parser, Reasoning parser.
- Performance: CUDA graph mode (+hint), Prefix caching, Async scheduling, Mamba cache mode (hybrid models), Other compilation-config keys (JSON), Speculative decoding switch → Method (+hint), Num speculative tokens, Draft model path, Advanced speculative keys (JSON); MTP advice callout with "Set PIECEWISE" button.
- Container: Image override select (default label), Image digest (+error, hint), Extra args (+ "On save, these move into their fields" list, problems callout), "Start when the controller boots".

#### On demand (in Memory or Tuning step) — `ModelEditor.razor:1240-1276`
- "Start when a request names it" switch (+runtime hint), "Stop after idle (minutes)", "May be stopped to make room" switch.

#### Step: Review — `ModelEditor.razor:1751-1880`
- Rows with an "Edit" button each: Where (node or "No node chosen", GPU count, runtime), Checkpoint (`/models/<path>` + GGUF file or "No checkpoint chosen"), Name (served name, id, tags), Memory (budget, context, "Too small for this context" / "Fits on X now" / "Does not fit on X right now"), Container/Basalt or Tuning (image, auto-start), On demand.
- Submit "Add model" → saves and navigates to `/?added=<id>` (Dashboard) (`:3246-3249`).

#### Every field's info button — `ModelEditor/FieldHelp.razor`
- "i" button opens a popover: title, "What it is", "Why it matters", "Example". Closes on Esc or outside click.

### /models/{Id} and /models/{Id}/settings (Model settings)

Source: `Pages/ModelEditor.razor` (edit mode). Both routes render the same page; the Settings tab links to `/models/{Id}`, Install-from-recipe navigates to `/models/{Id}/settings`.
Reached from: ModelHeader "Settings" tab; Models row menu "Edit"; Overview "Change settings"; status readout issue links (`Layout/StatusReadout.razor:122`); NodeDetail model names (`Pages/NodeDetail.razor:1072`).

Shows:
- ModelHeader (below) with the Settings tab current.
- Lede: "Every setting is a <runtime> launch argument… Saving asks whether to restart now." (`:58-60`).
- Save error (with details) and save notice at the top.
- One long form, all sections visible at once, no stepper (`:147-1318`): Placement (several nodes; node read-only + move/unplace, move progress or move error callouts, GPUs, fit, runtime (locked), Keep serving), Identity, Source, GGUF (llama.cpp: the folder's GGUF picker, `:701-715`), runtime sections as above, Parsers/Performance/Container (vLLM), On demand.
- Sticky footer: "Save changes", "Cancel" (→ `/models`) (`:1313-1316`).
- Danger zone "Delete this model" with "Delete model…" (disabled while running, hint "Stop the model first") (`:1323-1338`).
- Not-found state "No model called "<id>"" with "Add model" and "Go to Models" (`:23-33`).

Actions:
- All fields above. Placement: "Move to another node…"/"Move to a node…", "Unplace…", "View progress", "Start it…" (move error).
- Save changes → validation errors at the top; on success: when a benchmark/tuning job holds the model, a notice "Saved. The restart is blocked…"; when the model is not running or nothing needs a restart, navigates to `/` (Dashboard); otherwise opens the Apply changes dialog (`:3252-3279`).
- Delete model… → confirm dialog "Delete <id>?" (body names `/models/<path>` and the image; "Delete model" destructive) → navigates to `/` (Dashboard); a busy refusal is shown in the top error callout (`:1352-1358`, `:3309-3332`).

#### Move dialog — `ModelEditor/MoveModelDialog.razor`
- Setup: consequence paragraph (reuse files, copy from source or Hugging Face, 503 while restarting, source folder stays); Target node select (state, fit or short refusal; disabled refusals); hint with per-node refusal reasons; recipe requirements report; target GPUs (discrete); fit line; Hugging Face token (optional). Buttons: Cancel, "Move to <node>".
- Progress: stage list (done/current/todo); per-download rows (repo → folder, route: from source / verified on target / via mirror / via Hugging Face; bytes; progress bar; state or error); move note; paused-source block with force-commit consequence, "Type <node> to confirm" input and "Force-commit to <target>"; "Waiting for <source> to answer"; "The move continues if you close this dialog". Done-with-error ("placed on X, but starting it there was refused") with "Start <name>"; done; failed ("Nothing changed"). Buttons: "Cancel move" (downloading / stopping source), "Start <name>", Close.
- Start anyway: numbers needed/free on the node, warning; Cancel, "Start anyway" (destructive).
- Errors with detail list inside the dialog.

#### Unplace dialog — `ModelEditor/UnplaceModelDialog.razor`
- "Unplace <name>?": stops it (if running) and places it on no node; checkpoint folder stays. Error inside. Buttons: Cancel, "Unplace" (destructive).

#### Apply changes dialog — `Ui/ApplyChangesDialog.razor` (also on Models, Overview header, Dashboard)
- "Apply changes now?": "<name> is running with other settings than the saved ones."; list "Label: old → new"; restart-time estimate; status. Buttons: "Later", "Restart now".
- "Restart <name> anyway?" (memory refusal): needed vs free after reserve, reserve, free total, released by the running model; warning. Buttons: "Later", "Restart anyway" (destructive).

#### Delete dialog — `Ui/ConfirmDialog` at `ModelEditor.razor:1352`.

### /models/{Id}/overview (Model overview)

Source: `Pages/ModelOverview.razor`
Reached from: served-name links on Models (`Models.razor:116`), Dashboard (`Dashboard.razor:204`), Connect (`Connect.razor:97,118`); ModelHeader "Overview" tab.

Shows:
- ModelHeader, Overview tab current.
- Not-found state with "Go to Models". No loading indicator (nothing renders until the model loads, `:22`).
- State panel: StateBadge with elapsed time and a state note (e.g. "Loading weights and compiling kernels…"); Failed → "Cause:" summary, "Full error output" disclosure, "Open the log"; Ready with start progress → text + "Open the log"; KPIs Generation tok/s (tooltip), "Run / wait" (column help popover), KV cache %; footnotes ("Live numbers appear while the model is Ready", MLX has no metrics, SGLang needs restart for metrics) (`:25-87`).
- Configuration panel: Served name + "Copy"/"Copied", Node (link or "Unplaced"), GPUs, Runtime, Budget, Context, Pack (Basalt), Image + Extra args (SGLang/NIM/TensorFold/Basalt) or Max sequences, Speculative; "Change settings" link (`:89-144`).
- Capabilities panel (`Ui/ModelCapabilityPanel.razor`): summary; per task (label, state word, checked time, reason, last recorded result, automatic-check summary) with "Check <task> support" (needs Ready); "Start the deployment to check support."; error line.
- Last benchmark panel: run time · settings summary; N1, N16, P95 at 16, Check; "All runs and compare" → Benchmark; empty text + "Go to Benchmark" (`:148-174`).
- Placement panel (several nodes): where it runs, active move callout, "Move to another node…"/"Move to a node…", "View progress", "Unplace…", or "Moves are not available on this master." (`:176-220`).

Actions: Copy served name; links to node, logs, settings, benchmark; capability checks; Move / View progress / Unplace (Move and Unplace dialogs as above); header actions.

### ModelHeader (shared header of every model page) — `Ui/ModelHeader.razor`

Used on: Overview, Settings, Logs, Benchmark, Tune.
Shows: back link "Models"; served name (h1), id, StateBadge with elapsed time; chips: node (link) or "Unplaced", runtime, budget, job chip "Tuning/Benchmarking · API paused" (link) or "Restart pending" + "Apply"; tabs Overview / Settings / Logs / Benchmark / Tune (`:197-203`); error callout under the header.
Actions: Start (disabled while busy, queued, a job is active or unplaced) / "Cancel queued start" / Stop (no confirmation) / disabled "Stopping…"; Chat (link when Ready, disabled with screen-reader-only reason otherwise); Apply → Apply changes dialog; "Start <name> anyway?" force-start dialog (Cancel / "Start anyway").

### Shared pieces used here
- `Ui/RowMenu.razor`: "⋯" menu button, popover menu with arrow-key navigation, Esc/Tab closes.
- `Ui/TagFilter.razor`: tag toggles with counts, Clear, "N of M models"; selection kept in `?tags=`.
- `Ui/TagList.razor`: neutral tag chips, "+N" chip with the rest in the tooltip and screen-reader text.
- `Ui/ModelLifecycle.razor`: start/stop logic and the force-start dialog for Models and Overview.

## Part 4: Benchmarks, tuning, Playground and Access

Paths are relative to `src/MirbadLLM.Web/Components/`. "Rail" = the left navigation in `Layout/MainLayout.razor`.

---

### /models/{Id}/tune (Tune)

Source: `Pages/ModelTune.razor`
Reached from: the model tab bar (`Ui/ModelHeader.razor:203`, tab "Tune"); the model header's busy chip while a tuning job runs (`ModelHeader.razor:88`); the "Start tuning" shortcut (`data-shortcut="tune"`). Not in the rail.

Shows:
- Model header (shared `ModelHeader`, tab "Tune" current): back link "Models", model identity, Chat link, node chip, job chip (owned by the Models part of the map).
- Not-found state: header "Tune" with back link "Models", empty state "No model called "{Id}"" + "Go to Models" (`:15-21`).
- Tuning refused state: warning callout with the refusal reason, "Results from any earlier run aren't shown, because they can't be trusted." and a "Go to Benchmark" button (`:26-36`). In this state the rest of the page, including "Past tuning runs", is not rendered (`:37-392`).
- Lede: "Find faster {server} settings for this model with a repeatable search…" (`:39`).
- Error callout (`tune-error`) and info callout (`tune-info`) (`:41-54`).
- While a tuning job for this model runs: `JobProgressPanel` (see below) and, once candidates exist, section "Measured so far" with the candidate table and legend (`:56-66`), paged (`live-` pager).
- When idle, panel "Goal":
  - Goal radio group (Balanced / workload presets, names from `GoalName`) with description line (`:77-87`).
  - Cost box: "Takes about N", note on candidate count, 503 pause for every model, restart per candidate, settings restored at end (`:91-101`).
  - Blocked reason text next to Start (`tune-blocked`) (`:107-110`).
  - Collapsed `<details>` "Customize the search · {scope} search, scoring and phases" (`:113-275`) containing:
    - Scoring/guards sentence for preset goals (`:119-120`).
    - "Search" radio group (search scopes, e.g. quick/full/custom) with description (`:122-135`).
    - Method paragraph incl. Max model len and memory budget that never change (`:136-141`).
    - Ordered plan: Baseline (settings summary, "measured on the running model…" or "started with the saved settings"), phase headers with text, each step with title, values, description, skip reason or note (`:142-228`).
    - "Candidates" fact: preview count, expected, max, re-measure note; nested collapsed `<details>` "Show candidates" listing each preview candidate label + description (`:229-254`).
    - "Takes" fact: estimate, per-candidate restart + benchmark time, basis (`:255-272`).
- Section "Results" for the selected run (latest by default, or the one picked with View): note line (time · goal · status · duration); failed-run callout; winner panel (trophy, "Best for {goal}: {label}", settings summary, legacy note, "already best"/"already current"/gain % vs baseline); candidate table; legend; score bar chart (`BarList`); run notes list (`:281-348`).
- Candidate table columns (`:604-718`): Candidate (label, effective config, description, runtime notes, KV pool), N=1, N=16, P95 TTFT at 16 (column `col-wide`, hidden below 1500 px), Check (answers, "tool call" failed verdict, "Noisy" chip with reasons in `title`), Score (+ min–max range), Outcome (Best/Accepted, Rejected + reason, Failed + reason), Actions. Column headers carry `ColumnHelp` popovers. Paged.
- Section "Past tuning runs": empty state "No tuning runs yet", or table When / Goal / Status / Candidates / Winner (label + gain), paged (`runs-` pager) (`:350-390`).

Actions:
- Goal radios (changes preview; `SelectGoalAsync`).
- "Start tuning" (primary, disabled with reason) → opens Start dialog.
- "Customize the search" expander; Search scope radios; per-step checkboxes (include/exclude a dimension); in Custom search, per-value checkboxes; "Show candidates" expander.
- "Apply best" (winner panel) → `ApplyCandidateAsync` → Apply changes dialog.
- Per-row "Apply" on any accepted candidate of a finished run (shows "Current" chip instead when it matches the saved settings).
- "View" on a past run row (selects it into Results; no URL change).
- Column help (?) buttons on each candidate-table header.
- Pagers: live candidates, finished candidates, past runs (page + rows per page, kept in the URL query).
- "Cancel tuning" in the progress panel.
- "Go to Benchmark" (refused state), "Go to Models" (not found).

#### Tune: Start dialog (`Ui/StartJobDialog.razor`, title "Tune {name}?", confirm "Start tuning")
- Body: goal, candidate count, restart warning (`ModelTune.razor:394-400`).
- Maintenance line: 503 for all external API calls, or only the models on node X (node-scoped window) with the estimate (`StartJobDialog.razor:13-22`).
- GPU idle check (5 s): "Checking that the GPU is idle…", busy callout "Other GPU work is active" with percent and a link to Services, idle note, or "No GPU telemetry…" (`:23-50`).
- Buttons: Cancel, Start tuning (disabled while checking).

#### Tune: Apply changes dialog (`Ui/ApplyChangesDialog.razor`)
- "Apply changes now?": list of changed settings old → new, restart estimate, status line; buttons "Later" and "Restart now".
- Follow-up "Restart {name} anyway?" (destructive) with memory numbers when admission refuses; buttons "Later" and "Restart anyway".

#### Job progress panel (`Ui/JobProgressPanel.razor`, shared by Tune and Benchmark)
- Heading "Tuning {modelId}" / "Benchmarking {modelId}" with spinner (uses the model id, not the served name).
- Current phase text; for tuning "Candidate n of about m: label" and its description.
- Progress bar (step x of y); Elapsed; Left ("about N (until ~HH:MM UTC)" or "finishing, longer than estimated"); "API: Paused (503) until it finishes".
- Button "Cancel tuning" / "Cancel benchmark" / "Cancelling…" (no confirmation).

---

### /models/{Id}/benchmark (Benchmark)

Source: `Pages/ModelBenchmark.razor`
Reached from: model tab bar "Benchmark" (`ModelHeader.razor:202`); model header job chip; Models list Benchmark link; Tune page "Go to Benchmark". Not in the rail.

Shows:
- Model header (tab "Benchmark").
- Not-found empty state with "Go to Models" (`:14-21`).
- Lede "Measure the model as it runs now and compare runs over time…" (`:25`).
- "Run a scenario suite" button, only when the model is placed and supports scenarios (`:27-30`).
- Error callout (`:32-38`).
- While a job affecting this model runs: `JobProgressPanel` (`:40-43`).
- Otherwise panel "Run a benchmark" (`:46-142`):
  - "Workload" select (presets; hidden for rerankers).
  - Workload description list: profile description, warm-up and chat cases, cold long prompts, shared prefix, tool calls, "8 questions with known answers"; or the embedding list; or reranker sentence / "unsupported"; or the legacy list (TTFT, prefill tokens, tool call + 8 questions).
  - Checkbox "Add a cold/warm prefill sweep…" (generative models only).
  - Facts: "Settings measured" (summary of current settings), "Takes" (estimate).
  - Busy callout: API paused for every model during the run (503 + Retry-After).
  - "Run benchmark" (primary, disabled with reason `run-blocked`).
- "Result" section for the selected run: heading, note (time · duration · settings), `BenchmarkResultView` (`:145-156`); or failed callout "The benchmark at {time} failed" + error (`:157-163`).
- "History" section: note "Tick two runs to compare them."; empty state "No benchmarks yet"; `BenchmarkCompare` when two are ticked; table with Compare checkbox, When (+ settings summary), N=1, N=16, P95 (hidden < 1500 px), Check (or "Failed", "Noisy" chip), View; pager; legend (`:165-242`).

Actions:
- "Run a scenario suite" → `/benchmark-jobs?model={id}`.
- Workload select; prefill-sweep checkbox; "Run benchmark" → Start dialog (title "Benchmark {name}?", confirm "Run benchmark", body "Measures the current settings… with the {preset} workload") (`:244-247`), same GPU check as above.
- Compare checkboxes (max two; disabled for failed runs).
- "View" per run (moves focus to the Result heading).
- Column help buttons; pager.
- "Cancel benchmark" / "Cancel tuning" in the progress panel.

#### BenchmarkResultView (`Ui/BenchmarkResultView.razor`, also used on Saved runs)
- Speculative-decoding acceptance note; Noisy callout ("Noisy: something else competed for the GPU") or GPU-unknown/quiet note.
- Reranker: table Query / Latency / Relevant document rank.
- Embedding: table per concurrency level (input tok/s, req/s, latency p50/p95), bar chart, Inputs per request, Vectors Valid/Invalid + detail.
- Generative: table Output / Concurrent / Per request / Aggregate / TTFT p50 / TTFT p95 / Errors; bar chart "Aggregate tok/s by concurrency"; facts: Prefill sweep (per target: actual size, cold/warm TTFT, pairs, skipped targets), Protocol, Workload, Cold long prompts, Shared prefix (cache reuse verdict), Mixed workload, KV pool pressure (preemptions, KV peak), Tool calls (valid/total + "Show calls" expander), Prefill (legacy), Tool call (legacy), Objective answers (n/m + "Show answers" expander with Right/Wrong, expected vs got), With thinking on.

#### BenchmarkCompare (`Ui/BenchmarkCompare.razor`)
- "Compare runs", A = time · B = time; "Settings changed: …" or "Same settings in both runs."; hardware warning ("measured on … the numbers are not comparable"); noisy warning; table Metric / A / B / Change (signed % + "better"/"worse"). No actions.

---

### /benchmark-jobs (Job runner)

Source: `Pages/BenchmarkJobs.razor`, `Ui/ScenarioExecutions.razor`
Reached from: rail "Job runner" (`MainLayout.razor:94`); "Run a job" on Model benchmarks and Evidence Board; "Open job runner" on Scenario designer; "Run a scenario suite" on a model's Benchmark page (`?model=` preselects targets); empty Evidence Board link.

Shows:
- Header "Benchmark job runner", subtitle "Run the same saved scenarios across deployments, one node at a time."
- Panel (fieldset, disabled while busy):
  - "Workload" heading, "Run" select: Scenarios only / Scenarios and technical baseline / Technical baseline only.
  - "Scenario suite" select: "Choose scenarios manually" or a saved suite "{name} · {8-char id}".
  - With a suite: list of pinned scenario revisions (title or "Archived scenario" · id) and line "{n} pinned scenario revisions · {windows} context · {n} custom repetitions".
  - Without a suite: heading "Scenarios", link "Create or edit scenarios", one checkbox per scenario ("title · saved time"), "Suite name" input, "Save scenarios and settings as a suite" button.
  - "Target deployments": one fieldset per node (legend = node id) with a checkbox per placed model "{served name} · {runtime}". Empty with no message when none qualify.
  - "Run settings" fieldset (disabled when a suite is chosen): "Use suite protocol for built-in scenarios…" checkbox; "Context windows (tokens, comma-separated)" input; "Repetitions per window" number (1–10).
  - Baseline explanation paragraph (when baseline included).
  - Checkbox "Allow this benchmark to use the node's memory reserve".
  - "Check serving impact" button.
- "Serving impact" panel after the check: per node: "Currently serving", "Continue serving", capacity readings, "Proposed pauses", blocker (role=alert); checkbox "Allow only the listed deployments to pause for this run"; "Queue benchmark job" (primary).
- Status line (`role=status`) with messages ("Saved {suite}…", "Benchmark queued…", errors).
- One panel per saved job (newest first, unpaged): "{suite name or Benchmark plan} · {time}", "Open Evidence Board" link, "Evaluation: … · Serving restoration: …", node + active model line, note, recovery note (alert).
- Bottom actions: "View model benchmarks" link, "Refresh results" button.
- "Private executions" panel (`ScenarioExecutions`): every execution as a collapsed `<details>` "title · model · status · time"; inside: note, full base prompt, per-window medians, per-trial lines (window, trial, error, timings, tokens, tok/s, quality), "Trial prompt" toggle button, "Output token limit reached.", expected-field matches (Match/Mismatch), "Review this output" link (rubric scenarios), "Response" expander, `ScenarioShare` (see Evidence Board).

Actions:
- Run select; suite select; per-scenario checkboxes; suite name; "Save scenarios and settings as a suite".
- "Create or edit scenarios" → `/scenarios`.
- Target checkboxes; protocol checkbox; context windows; repetitions; memory-reserve checkbox.
- "Check serving impact" → impact panel; pause-permission checkbox; "Queue benchmark job".
- Per job: "Open Evidence Board" (`/jobs?job=`), "Cancel remaining trials" (Queued/Running; no confirmation), "Retry serving restoration" (Recovery required).
- "View model benchmarks" → `/benchmarks`; "Refresh results".
- Per execution: expand, "Trial prompt", "Response", "Review this output", "Share this trial" (ScenarioShare).
- Query: `?model=` preselects a target.

---

### /benchmarks (Model benchmarks)

Source: `Pages/BenchmarkLibrary.razor`
Reached from: rail "Model benchmarks" (`MainLayout.razor:92`); Models page header button "Model benchmarks" (`Models.razor:17`); Job runner "View model benchmarks"; Scenario designer back link "Benchmarks".

Shows:
- Header "Model benchmarks", subtitle "Benchmark, tuning and scenario history grouped by model."
- Header actions: "Evidence Board", "Review outputs", "Run a job" (primary).
- Filters: "Search families and runs" (search input), "Publication" select (All records + each distinct publication value).
- One panel per model family (Almanac family or served name):
  - Hardware buttons: "All hardware" + one per GPU set ("Hardware unrecorded" when none).
  - "{n} saved · Latest {title} · {time} · {publication}".
  - "Configured contexts · {list} tokens".
  - "Measured tuning run" select (when more than one winning tuning profile).
  - Winner sentence "{label} won the {goal} run on {hardware} at {context} tokens." + "See measured profiles" link.
  - Collapsed `<details>` "Explore deployments and runs (n)": table Run (link) / Deployment / Node / runtime / Started / Result / Publication.
- Empty: "No saved benchmarks yet." / "No runs match these filters." (plain paragraphs).
- Footer link "Publisher settings".
- Publication values per row: "Checking…" → "Published" / "Private" / "Publisher unpaired" / "Status unavailable".

Actions:
- Search; Publication filter; hardware buttons per family (aria-pressed); measured-run select; "See measured profiles" → `/benchmark-history/{model}`; row "Run" links → `/benchmark-history/{model}` (benchmark/tuning) or `/jobs?job=…&scenario=…#jobs-inspector` (scenario); "Explore deployments and runs" expander; header links; "Publisher settings" → `/almanac-publisher`.

---

### /jobs (Evidence Board)

Source: `Pages/JobResults.razor`, `Ui/EvidenceBoard.razor`, `Ui/SuiteBaselineResults.razor`, `Ui/ScenarioShare.razor`, `Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, `Ui/TrialReviewSummary.razor`
Reached from: rail "Evidence Board" (`MainLayout.razor:95`); Model benchmarks header and scenario row links; Job runner "Open Evidence Board". Query: `job`, `scenario`, `trial`, `revision`, `window`, `node` (comparison job not kept).

Shows:
- Header "Evidence Board", subtitle "Compare models on the same task and inspect the trials behind each result.", action "Run a job".
- Loading: "Loading saved results…". Empty panel "No benchmark results yet" with link to Job runner.
- Collapsed `<details>` "Job history {current title}": one card per job: state label (e.g. needs attention), title, why line, "settled x/y", "publication recorded x/y" (meaning in `title` only), "{n} deployments · x/y trials done", restoration summary.
- Job header panel: title; "Outcome: … · Serving restoration: …" (or "Interrupted (saved as …, no live runner)" / "Unverified"); note (muted); recovery note (alert); plan line (windows, repetitions, suite protocol). Standalone group: explanation paragraph.
- Message line (`role=status`).
- "Compare with another run of this suite" select (This job only / other runs).
- "Technical baseline" panel (`SuiteBaselineResults`) when the plan included a baseline: per job time, per model × window: table Clients / Per-stream tok/s / Aggregate tok/s / First token p50 / Errors; collapsed "Prompt-cache trials" table; or error / "Pending" / "No measurement recorded".
- Evidence Board panel "Compare results": filters Scenario revision / Node (if >1) / Context window; status lines when nothing to compare; scatter chart "Generation speed and first-token delay" with numbered markers (links); comparison matrix (Deployment/settings with node, runtime, quantization, speculation, time; First token; Decode; Elapsed each with spread; Coverage; Contention; Evidence "Inspect"); "Compare outputs"/"Hide outputs" toggle; "Model outputs" section with Trial select and one card per deployment (prompt expander, decode/first token, legacy timing note, tokens in/cached/out, quality, field checks Passed/Failed, rubric review summary, full output `<pre>`, "Inspect trial and files" link, or reason).
- Collapsed `<details>` "Trial records and publication" (open when `scenario` is in the URL):
  - Per deployment `<details>` (open): served name, node, runtime; Restoration track (steps); Publication track (Recorded / Published · n).
  - Per scenario: name button (outcome · done/total trials · time), trial chips (state, `title` tooltip with reason), "Show selected trial details" jump button (narrow screens), median decode tok/s.
  - Inspector aside: scenario title, model + node; per window: done/planned, state, median tok/s, range/elapsed/first token; "Trials" buttons (window · trial · state · seconds · tok/s); trial detail: publication state, reason, Elapsed, First token, Tokens in/out, Decode, Finish, Contention, Quality, Expected fields; "Trial prompt" and "Response" expanders; "Review this output" link; `ScenarioShare` or "Publishing opens once this execution has finished."; Restoration note; Publication note (long). Placeholder "Select a scenario to see its trials."
- Not found: "This job could not be found. Choose another run from Job history."

Actions:
- "Run a job"; job cards (select job, updates URL); "Cancel remaining trials" (only when a runner is alive); "Retry serving restoration".
- Comparison job select.
- Evidence filters (revision, node, window → URL); chart markers and "Inspect" links (→ `?scenario=&trial=#jobs-inspector`); "Compare outputs"; output Trial select; "Inspect trial and files".
- Scenario name buttons, trial chips, inspector trial buttons, "Show selected trial details".
- "Trial prompt", "Response", "Prompt-cache trials" expanders; "Review this output" → `/scenario-reviews?run=&window=&repetition=`.

#### Share this trial (`Ui/ScenarioShare.razor`, inline expander; also in Job runner executions)
- Toggle button "Share this trial".
- "Download private files (.zip)" link (when the output contains files).
- Text on what the public record includes.
- Inputs: "Public conclusion (optional)" (512), "Catalog family override (optional)" (120).
- Checkboxes: Include full response; Include downloadable files (names); Publish rubric, reviewer count, averages, blind counts (+ Include reviewer-approved anonymous comments); Include method and coverage; Include field names and match results; "Share entire original file · {name}" per input.
- Error (alert), "Preparing selected inputs…".
- `AlmanacSubmit`: collapsed "Review public snapshot" with destination, JSON `<pre>`, "Open publication" link / "Publish as a new revision" / "Publish to Model Almanac" / "Configure the publisher credential…" text; message.
- `AlmanacWithdrawal`: "Check publication status"; then "Withdraw all revisions" or "Confirm withdrawal" with explanation (no separate dialog); status message.

---

### /benchmark-history and /benchmark-history/{ModelId} (Saved runs)

Source: `Pages/SavedRuns.razor`
Reached from: Model benchmarks row links and "See measured profiles" (always with a model id); Publisher settings back link "Saved runs" (bare route). Not in the rail. The bare `/benchmark-history` is otherwise URL-only.

Shows:
- Header "Saved runs", back link "Models", subtitle "Inspect benchmark and tuning results saved on this instance, including history for removed models."
- Link "Publisher settings" (bare paragraph).
- Error (alert) / "Loading saved runs…" / empty state "No saved runs yet".
- Panel "Models with saved runs": list of model ids (links) · Registered / Archived.
- With a model id: panel titled with the id:
  - "Catalog family override (optional)" input.
  - "No readable runs for this model."
  - Per benchmark run, collapsed `<details>` "Benchmark · time · served name · Completed/Failed/Cancelled": settings summary, error text, `BenchmarkResultView`, "Optional public evidence" fieldset (Measurement protocol / Cold-warm prefill sweep / Coverage counts checkboxes), "Preview export" → snapshot export (JSON `<pre>`, destination, "Download JSON", "Publish to Model Almanac"/"Publishing…", "Published. Open public benchmark", `AlmanacWithdrawal`, "To publish, configure…", publish error).
  - Per tuning run, collapsed `<details>` "Tuning · time · served name · status": goal + settings, error, list of candidates (label · outcome · Winner), `AlmanacSubmit` for completed runs.

Actions: model links; family override; expand run; evidence checkboxes; "Preview export"; "Download JSON"; "Publish to Model Almanac"; "Open public benchmark"; "Check publication status"; withdraw; "Review public snapshot" / "Publish…" for tuning; "Publisher settings" → `/almanac-publisher`; back "Models".

---

### /scenarios (Scenario designer)

Source: `Pages/Scenarios.razor`, `Ui/ScenarioRubric.razor`
Reached from: rail "Scenario designer" (`MainLayout.razor:93`); Models page header "Scenario designer" (`Models.razor:16`); Job runner "Create or edit scenarios"; Review outputs back link.

Shows:
- Header "Benchmark scenario designer", back link "Benchmarks", subtitle "Define the prompt, attachments and scoring criteria for a repeatable test."
- Status message (`role=status`, top of page).
- Panel "Scenario brief": "Revision" select (New scenario + every saved revision "title · time"), "Use invoice extraction preset" button, Title (90), Description (400), Test prompt (7000, 6 rows).
- Panel "Input attachments": note "up to four files, 4 MiB each"; file picker (png, jpg, jpeg, webp, pdf, docx, xlsx); for PDF "Read PDF as" (Document text / Rendered image) and "Page"; for XLSX "Worksheet and range"; "Add input"; list of inputs "name · mode selection" with "Remove".
- Panel: "Human review" rubric (`ScenarioRubric`): intro; per criterion fieldset "Criterion", "1 · Needs work", "3 · Meets expectations", "5 · Excellent", "Remove criterion"; "Add criterion" (max 8); "Use game review rubric" (when empty).
- "Expected answer fields (optional JSON object)" textarea + explanation; files-in-JSON format note.
- Actions row: "Save private revision" (primary), "Archive preset" (when a revision is selected), "Open job runner".

Actions: revision select (loads it, discards unsaved edits); preset button (discards edits); fields; file picker + PDF/XLSX options + "Add input"; "Remove" input; rubric add/remove/edit/preset; expected JSON; "Save private revision"; "Archive preset" (no confirmation, archives the whole scenario); "Open job runner"; back "Benchmarks".

---

### /scenario-reviews (Review outputs)

Source: `Pages/ScenarioReviews.razor`, `Ui/ReviewOutput.razor`
Reached from: Model benchmarks header "Review outputs"; "Review this output" links on Evidence Board and Job runner executions (`?run=&window=&repetition=`). Not in the rail.

Shows:
- Header "Review outputs", back link "Scenario designer".
- Message (`role=status`).
- Empty: "Save a scenario with a human review criterion and finish a trial to review its output."
- Panel: "Review group" select ("title · saved date (ISO) · window tokens · trial n"); buttons "Rate an output" (primary), "Start blind comparison" (needs two models).
- Selected: scenario title; collapsed "Task and prompt" (description + base prompt).
- Single mode: "Execution" select (model · ISO time); "{n} reviewer(s)" / "Awaiting review"; mean score per criterion.
- Output panels (`ReviewOutput`, "Output" or "Output A"/"Output B"): "Preview size" select (Mobile 390 / Desktop 1024), "Open interactive preview"/"Close preview" (sandboxed iframe 540 px tall), generated images, "Response text" expander.
- Fieldset "Private rating" / "Blind preference": "Reviewer name", note "Use the same name to update your rating", per criterion anchors 1/3/5 and "Score" select (single mode); "Comment" (800), checkbox "Allow the publisher to include this comment anonymously", "Save private rating"; blind mode buttons "A wins", "B wins", "Tie", "Cannot judge".
- After a blind vote: reveal "Output A · model / Output B · model".

Actions: group select; "Rate an output"; "Start blind comparison"; execution select; preview size; open/close preview; "Response text"; reviewer name; scores; comment; anonymous-comment checkbox; "Save private rating"; A wins / B wins / Tie / Cannot judge; back "Scenario designer".

---

### /chat (Playground)

Source: `Pages/Chat.razor`
Reached from: rail "Playground" (`MainLayout.razor:85`, also in the phone bottom bar `:146`); Overview "Try a model" card (`Dashboard.razor:232`); model header Chat button (`ModelHeader.razor:57`, `?model=`); `data-shortcut="new-chat"`.

Shows:
- Header "Playground", subtitle about router path and TTFT/tok/s; action "New chat".
- Settings panel (right column ≥ 1200 px; collapsed toggle above the conversation below 1200 px whose button shows "model · temp · tokens · thinking"): Temperature slider (0–2, value shown), Max tokens, Thinking switch, Reasoning effort select (when thinking on and the model has a default effort: "Model default X" + levels), System prompt textarea.
- Model picker: select with "Choose a model"/"No Ready models", optgroup "Ready" ("served — where"), optgroup "Not Ready, can't be chosen" (disabled, with state word); hint "Served on {node} by {runtime}", "Only Ready models can be chosen; n other models are not Ready. Start them on Models".
- Live rate "{n} tok/s" for the selected model (unlabelled).
- Conversation log: per message role ("You" / model name), image thumbnails, "Reasoning" expander (collapses once content starts), text with code blocks, stats line "TTFT x ms · y tok/s · prompt p / completion c tok · finish: reason", error line.
- Empty: "No model is Ready" empty state + "Go to Models"; or intro "Check a model before you hand it out" with a suggested first prompt button.
- Composer: error callout; attachments list (thumbnail + remove); "Image" attach button (vision models only, up to 4 images, 8 MB each); message textarea; "Send" (disabled with reason) / "Stop"; hint "Enter sends. Shift+Enter adds a new line." + reason text.
- Screen-reader announcer for finished replies.

Actions: New chat (clears without confirmation); settings toggle; temperature; max tokens; thinking; reasoning effort; system prompt; model select (refreshes list on focus); "Start them on Models"; "Go to Models"; suggested prompt; attach images; remove attachment; type; Enter / Send; Stop; reasoning expander. Query: `?model=` preselects a Ready model.

---

### /access and /connect (Access › Connect)

Source: `Pages/Connect.razor`, `Ui/AccessHeader.razor`, `Ui/Tabs.razor`
Reached from: rail "Access" (`MainLayout.razor:86`); Access tab "Connect"; `/connect` is an alias reachable by URL only; the rail item "Access" is not highlighted there, because its NavLink matches the prefix "access".

Shared Access header (all four Access pages): title "Access", subtitle "Point a client at MirbadLLM and give it a key…", tab links Connect / MCP / API keys (with active-key count) / Tokens (`AccessHeader.razor:7-28`).

Shows:
- Panel "Endpoint": Base URL (+ Copy), Prometheus metrics URL (+ Copy), API key: "Required. Send Authorization: Bearer <key>. Manage API keys" or "Not required yet… Create a key to require one."
- Section "Served models" (note "Clients send the served name as model"):
  - Empty: "No model is Ready yet… Start one on Models".
  - Ready list: colour swatch + served name, node, runtime, "Ready" state, copy-name icon button.
  - Reasoning hint: no-thinking alias name.
  - "Start when a request names them · n": served name (link to model overview), where, state badge; "Manage on Models".
  - "Not callable right now · n": same layout; "Manage on Models".
- Section "Client settings":
  - "Model in the snippets" select (Ready + start-on-request models) with hint (label and hint visually hidden at ≥ 1200 px) or placeholder note.
  - Steps list (all clients except VS Code).
  - Tabs (query `?client=`): VS Code (steps incl. key prompt, JSON config, token-limit note), Cline / Roo Code, Continue (config.yaml), Ollama (settings + hint on key and `ollama` CLI), curl. Each with "Copy"/"Copied".
- Hidden status "Copied to the clipboard".

Actions: Copy base URL; Copy metrics URL; "Manage API keys"/"Create a key" → `/access/keys`; "Start one on Models"; copy served name; served-name links → `/models/{id}/overview`; "Manage on Models"; snippet model select (`?model=`); client tabs; Copy per snippet; links to API keys inside VS Code steps.

### /access/mcp (Access › MCP)

Source: `Pages/McpSetup.razor`
Reached from: Access tab "MCP" only.

Shows:
- Panel "Endpoint": URL (+ Copy), Transport "Streamable HTTP, stateless", Sign-in rule, Limits "256 KiB per request, 120 requests per minute, 100 items per page".
- Panel "Key and scope": note; MCP Read and MCP Operator descriptions; "Your keys with MCP access" list (name, prefix, scope chip) or "None of your active keys holds an MCP scope yet."; hint linking to API keys.
- Panel "Ask your agent to set it up": note; setup prompt snippet + Copy.
- Panel "Set up a client" with tabs (`?mcp-client=`): Codex (env var snippet, config.toml snippet, verify step), Claude Code (env var, `claude mcp add` command, verify), Claude Desktop (cloud-connector warning; private network path: Node.js link, config path, JSON snippet, restart step, plain-text key warning; public HTTPS path: steps, beta note, "Connector docs" link). Warning on plain HTTP.
- Section "Tools": count, scope note; table Tool / What it does / Arguments / Scope (MCP Read/Operator, Destructive chip), all tools unpaged; argument note.

Actions: Copy URL; "API keys" link; Copy each snippet (prompt, env, codex, claude-code, claude-desktop); client tabs; external links (nodejs.org, connector docs).

### /access/keys and /keys (Access › API keys)

Source: `Pages/ApiKeys.razor`
Reached from: Access tab "API keys"; Connect page links; MCP page link; rail banner chip "v1 open" (`MainLayout.razor:37`); `/keys` alias (URL only).

Shows:
- Intro paragraph on scopes (Inference, Metrics, MCP Read, MCP Operator; key shown once).
- Error callout (`keys-error`).
- Section "Keys": "n active of m", "Add key".
- Empty state "No API keys yet" (first inference key closes `/v1` to keyless clients) + "Add key".
- Table: Name (+ "created yyyy-MM-dd HH:mm"), Scope chips, Key prefix `ssk_xxxx…`, Last used (or Never), Status (Active / Revoked), actions; pager.

Actions:
- "Add key" → Add dialog (native `<dialog>`; backdrop click or Esc closes):
  - Form: Name (required, unique among active keys), Scopes checkboxes (Inference / Metrics / MCP Read / MCP Operator with hints), first-key gate warning; Cancel / "Create key".
  - Result: "Key created" callout "Copy it now: it is shown once…", key value, "Copy"/"Copied"; "Done".
- "Edit scopes" (active keys) → confirm dialog with scope checkboxes, note, gate warning; "Save scopes" (disabled when unchanged or empty).
- "Revoke" (active) → destructive confirm "Revoke {name}?" naming the endpoints that will return 401; "Revoke key".
- "Delete" (revoked) → destructive confirm "Delete {name}?"; "Delete key".
- Pager.

### /access/tokens (Access › Tokens)

Source: `Pages/Tokens.razor`; picked elsewhere through `Ui/TokenPicker.razor`
Reached from: Access tab "Tokens"; "Add a token"/"Manage tokens" link next to every token picker (opens a new browser tab; `TokenPicker.razor:14`); ModelEditor secret-variables hint (`ModelEditor.razor:774`).

Shows:
- Intro: what tokens are for (Hugging Face etc.), encrypted on the master, never shown again.
- Section "Tokens": "n saved", "Add token".
- Empty state "No tokens yet" + "Add token".
- Table: Name, Token (last four or ••••), Updated (yyyy-MM-dd HH:mm), actions. No pager.

Actions:
- "Add token" / "Edit" → form dialog (native `<dialog>`): Name (required), Token (password field; "Leave empty to keep the current value" when editing), error callout; Cancel / "Save token" / "Save changes".
- "Delete" → destructive confirm "Delete {name}?" ("Downloads already running keep going; new ones have to pick another token."); "Delete token".

#### TokenPicker (used in download, move, restore forms)
- Select "No token" + saved tokens "name (…last4)"; reloads on focus; link "Add a token"/"Manage tokens" (new tab).

---

### Shared: Pager (`Ui/Pager.razor`)
Used on Tune (3 lists), Benchmark history, API keys, and pages in other parts. Shows "a–b of n" range (live), "Rows per page" select (10/25/50/All), First / Previous / numbered pages with gaps / Next / Last. Hidden when everything fits on one page. Page and size are kept in the URL query (`?page=&size=` or `?{prefix}-page=`).
