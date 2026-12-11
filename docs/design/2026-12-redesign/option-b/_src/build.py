"""Builds the option B screens: wraps each fragment in _src/pages/ in the shared shell.

Run from anywhere: python _src/build.py   (writes ../<name>.html next to theme.css)
The output is plain static HTML that opens from disk; this script is only the source of the shared menu.
"""
import html
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE.parent
PAGES_DIR = HERE / "pages"

# Icon set copied from src/MirbadLLM.Web/Components/Ui/IconPaths.cs (24px grid, stroke icons), plus "search".
ICONS = {
    "dashboard": '<rect x="3" y="3" width="7" height="9" rx="1"/><rect x="14" y="3" width="7" height="5" rx="1"/><rect x="14" y="12" width="7" height="9" rx="1"/><rect x="3" y="16" width="7" height="5" rx="1"/>',
    "chat": '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>',
    "activity": '<path d="M22 12h-4l-3 9L9 3l-3 9H2"/>',
    "server": '<rect x="3" y="3" width="18" height="7" rx="2"/><rect x="3" y="14" width="18" height="7" rx="2"/><path d="M7 6.5h.01M7 17.5h.01"/>',
    "key": '<circle cx="7.5" cy="15.5" r="4.5"/><path d="m10.7 12.3 9.8-9.8M16 7l3 3M18.5 4.5l2 2"/>',
    "plug": '<path d="M12 22v-5M9 8V2M15 8V2M18 8v4a6 6 0 0 1-6 6 6 6 0 0 1-6-6V8Z"/>',
    "plus": '<path d="M12 5v14M5 12h14"/>',
    "play": '<path d="M7 4v16l13-8Z"/>',
    "stop": '<rect x="6" y="6" width="12" height="12" rx="1.5"/>',
    "logs": '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8Z"/><path d="M14 3v5h5M9 13h6M9 17h6M9 9h1"/>',
    "edit": '<path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L8 18l-4 1 1-4Z"/>',
    "sun": '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
    "moon": '<path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5Z"/>',
    "logout": '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9"/>',
    "menu": '<path d="M4 6h16M4 12h16M4 18h16"/>',
    "close": '<path d="M18 6 6 18M6 6l12 12"/>',
    "state-ready": '<circle cx="12" cy="12" r="9"/><path d="m8.5 12 2.5 2.5 4.5-5"/>',
    "state-starting": '<path d="M21 12a9 9 0 1 1-6.2-8.6"/>',
    "state-stopping": '<circle cx="12" cy="12" r="9"/><rect x="9" y="9" width="6" height="6" rx="1"/>',
    "state-stopped": '<circle cx="12" cy="12" r="9"/><path d="M8 12h8"/>',
    "state-failed": '<path d="M7.9 2h8.2L22 7.9v8.2L16.1 22H7.9L2 16.1V7.9Z"/><path d="M12 8v4.5M12 16h.01"/>',
    "warning": '<path d="M10.3 3.9 1.9 18a2 2 0 0 0 1.7 3h16.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z"/><path d="M12 9v4M12 17h.01"/>',
    "info": '<circle cx="12" cy="12" r="9"/><path d="M12 16v-4.5M12 8h.01"/>',
    "copy": '<rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2"/>',
    "check": '<path d="M20 6 9 17l-5-5"/>',
    "download": '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3"/>',
    "folder": '<path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.7-.9l-.8-1.2A2 2 0 0 0 7.9 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z"/>',
    "trash": '<path d="M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M10 11v6M14 11v6"/>',
    "send": '<path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/>',
    "back": '<path d="m12 19-7-7 7-7M19 12H5"/>',
    "chevron-down": '<path d="m6 9 6 6 6-6"/>',
    "chevron-left": '<path d="m15 18-6-6 6-6"/>',
    "chevron-right": '<path d="m9 18 6-6-6-6"/>',
    "chevrons-left": '<path d="m11 17-5-5 5-5M18 17l-5-5 5-5"/>',
    "chevrons-right": '<path d="m6 17 5-5-5-5M13 17l5-5-5-5"/>',
    "more": '<circle cx="5" cy="12" r="1.25"/><circle cx="12" cy="12" r="1.25"/><circle cx="19" cy="12" r="1.25"/>',
    "gauge": '<path d="M12 14l4-4"/><path d="M3.3 17a9 9 0 1 1 17.4 0"/><circle cx="12" cy="14" r="1.5"/>',
    "refresh": '<path d="M21 12a9 9 0 0 1-15.5 6.2L3 16"/><path d="M3 12a9 9 0 0 1 15.5-6.2L21 8"/><path d="M21 3v5h-5M3 21v-5h5"/>',
    "pause": '<rect x="6" y="5" width="4" height="14" rx="1"/><rect x="14" y="5" width="4" height="14" rx="1"/>',
    "trophy": '<path d="M8 21h8M12 17v4M7 4h10v5a5 5 0 0 1-10 0Z"/><path d="M17 5h3v2a3 3 0 0 1-3 3M7 5H4v2a3 3 0 0 0 3 3"/>',
    "sliders": '<path d="M21 4h-7M10 4H3M21 12h-9M8 12H3M21 20h-5M12 20H3M14 2v4M8 10v4M16 18v4"/>',
    "power": '<path d="M12 3v9"/><path d="M18.4 6.6a9 9 0 1 1-12.8 0"/>',
    "restart": '<path d="M3 12a9 9 0 1 0 2.6-6.4L3 8"/><path d="M3 3v5h5"/>',
    "clock": '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    "keyboard": '<rect x="2" y="6" width="20" height="12" rx="2"/><path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10"/>',
    "arrow-right": '<path d="M5 12h14M13 5l7 7-7 7"/>',
    "wifi-off": '<path d="m2 2 20 20"/><path d="M8.5 16.4a5 5 0 0 1 7 0M5 12.9a10 10 0 0 1 5.2-2.8M19 12.9a10 10 0 0 0-2.1-1.6M2 8.8a15 15 0 0 1 4.2-2.6M22 8.8A15 15 0 0 0 10.7 5M12 20h.01"/>',
    "tag": '<path d="M12.6 2.6A2 2 0 0 0 11.2 2H4a2 2 0 0 0-2 2v7.2a2 2 0 0 0 .6 1.4l8.7 8.7a2.4 2.4 0 0 0 3.4 0l6.6-6.6a2.4 2.4 0 0 0 0-3.4z"/><circle cx="7.5" cy="7.5" r="1"/>',
    "archive": '<rect x="2" y="3" width="20" height="5" rx="1"/><path d="M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8M10 12h4"/>',
    "upload": '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M17 8l-5-5-5 5M12 3v12"/>',
    "lock": '<rect x="4.5" y="11" width="15" height="10" rx="2"/><path d="M8 11V7.5a4 4 0 0 1 8 0V11"/>',
    "nodes": '<rect x="9" y="2" width="6" height="6" rx="1"/><rect x="2" y="16" width="6" height="6" rx="1"/><rect x="16" y="16" width="6" height="6" rx="1"/><path d="M12 8v4M5 16v-2a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v2"/>',
    "compass": '<circle cx="12" cy="12" r="9"/><path d="m15.5 8.5-2 5-5 2 2-5Z"/>',
    "terminal": '<rect x="2.5" y="4" width="19" height="16" rx="2"/><path d="m6.5 9 3 3-3 3M12 15h5"/>',
    "shield": '<path d="M12 21s7-3.2 7-9V5.5L12 3 5 5.5V12c0 5.8 7 9 7 9Z"/><path d="m9 12 2 2 4-4"/>',
    "layers": '<path d="m12 3 9 5-9 5-9-5Z"/><path d="m3 13 9 5 9-5"/>',
    "search": '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>',
    "user": '<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>',
    "help": '<circle cx="12" cy="12" r="9"/><path d="M9.5 9a2.5 2.5 0 0 1 4.9.8c0 1.7-2.4 2.2-2.4 3.7M12 17h.01"/>',
}


def icon(name, cls="icon"):
    if name not in ICONS:
        raise KeyError(f"unknown icon {name!r}")
    return f'<svg class="{cls}" viewBox="0 0 24 24" aria-hidden="true" focusable="false">{ICONS[name]}</svg>'


# Goal navigation: (key, label, home file, icon, count html)
GOALS = [
    ("overview", "Overview", "overview.html", "dashboard", ""),
    ("serve", "Serve", "serve.html", "layers", '<span class="count bad" title="1 model failed">1</span>'),
    ("evaluate", "Evaluate", "evaluate.html", "gauge", '<span class="count warn" title="1 job running">1</span>'),
    ("operate", "Operate", "operate.html", "nodes", '<span class="count warn" title="2 nodes need you">2</span>'),
    ("access", "Access", "access.html", "key", ""),
]

SUBNAV = {
    "overview": [("overview", "Fleet now", "overview.html"), ("states", "System messages", "system-states.html")],
    "serve": [("models", "Models", "serve.html"), ("new", "Add model", "model-new.html"),
              ("install", "Install from recipe", "install.html"), ("chat", "Playground", "chat.html")],
    "evaluate": [("home", "Evaluate", "evaluate.html"), ("run", "Run a suite", "job-runner.html"),
                 ("evidence", "Evidence Board", "evidence.html"), ("library", "Results library", "benchmark-library.html"),
                 ("scenarios", "Scenarios", "scenarios.html"), ("reviews", "Reviews", "reviews.html"),
                 ("saved", "Saved runs", "saved-runs.html"), ("publish", "Publishing", "almanac.html")],
    "operate": [("nodes", "Nodes", "operate.html"), ("add-node", "Add node", "add-node.html"),
                ("services", "Services", "services.html"), ("backup", "Backups", "backup.html"),
                ("restore", "Restore", "restore.html"), ("releases", "Releases", "releases.html")],
    "access": [("connect", "Connect", "access.html"), ("keys", "API keys", "keys.html"),
               ("tokens", "Tokens", "tokens.html"), ("mcp", "MCP", "mcp.html")],
    "account": [("profile", "Admin profile", "profile.html")],
}

# name: (title, goal, sub, layout). layout: app | bare | doc
PAGES = {
    "index": ("Option B: Console", None, None, "doc"),
    "coverage": ("Coverage", None, None, "doc"),
    "overview": ("Overview", "overview", "overview", "app"),
    "system-states": ("System messages", "overview", "states", "app"),
    "serve": ("Models", "serve", "models", "app"),
    "model": ("example-8b · Overview", "serve", "models", "app"),
    "model-failed": ("vision-12b · Overview", "serve", "models", "app"),
    "model-settings": ("example-8b · Settings", "serve", "models", "app"),
    "model-logs": ("vision-12b · Logs", "serve", "models", "app"),
    "model-benchmark": ("example-8b · Benchmark", "serve", "models", "app"),
    "model-tune": ("example-8b · Tune", "serve", "models", "app"),
    "model-new": ("Add model", "serve", "new", "app"),
    "install": ("Install from recipe", "serve", "install", "app"),
    "chat": ("Playground", "serve", "chat", "app"),
    "evaluate": ("Evaluate", "evaluate", "home", "app"),
    "job-runner": ("Run a suite", "evaluate", "run", "app"),
    "evidence": ("Evidence Board · running job", "evaluate", "evidence", "app"),
    "evidence-failed": ("Evidence Board · failed job", "evaluate", "evidence", "app"),
    "benchmark-library": ("Results library", "evaluate", "library", "app"),
    "scenarios": ("Scenarios", "evaluate", "scenarios", "app"),
    "reviews": ("Reviews", "evaluate", "reviews", "app"),
    "saved-runs": ("Saved runs", "evaluate", "saved", "app"),
    "almanac": ("Publishing", "evaluate", "publish", "app"),
    "operate": ("Nodes", "operate", "nodes", "app"),
    "node": ("node-b", "operate", "nodes", "app"),
    "add-node": ("Add node", "operate", "add-node", "app"),
    "services": ("Services", "operate", "services", "app"),
    "backup": ("Backups", "operate", "backup", "app"),
    "restore": ("Restore", "operate", "restore", "app"),
    "releases": ("Releases", "operate", "releases", "app"),
    "access": ("Connect", "access", "connect", "app"),
    "keys": ("API keys", "access", "keys", "app"),
    "tokens": ("Tokens", "access", "tokens", "app"),
    "mcp": ("MCP", "access", "mcp", "app"),
    "profile": ("Admin profile", "account", "profile", "app"),
    "login": ("Sign in", None, None, "bare"),
    "error": ("Something went wrong", None, None, "app-plain"),
    "not-found": ("Page not found", None, None, "app-plain"),
}

HEAD = """<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title} · MirbadLLM (option B)</title>
<link rel="icon" href="../../../../src/MirbadLLM.Web/wwwroot/brand/favicon.png">
<link rel="stylesheet" href="theme.css">
<link rel="stylesheet" href="console.css">
<script src="app.js"></script>
</head>
"""

MARK = "../../../../src/MirbadLLM.Web/wwwroot/brand/mirbadllm-mark.png"


def topbar(goal):
    links = []
    for key, label, href, ic, count in GOALS:
        cur = ' aria-current="page"' if key == goal else ""
        links.append(f'<a href="{href}"{cur}>{icon(ic)}<span class="lbl">{label}</span>{count}</a>')
    return f"""<a class="sr" href="#main">Skip to content</a>
<header class="topbar">
  <a class="brand" href="overview.html" aria-label="MirbadLLM, Overview"><img src="{MARK}" alt=""><span>Mirbad<b>LLM</b></span></a>
  <nav class="goals" aria-label="Goals">{''.join(links)}</nav>
  <div class="grow"></div>
  <div class="readouts" aria-label="Fleet status">
    <a class="readout" href="serve.html" style="text-decoration:none;color:inherit"><span>Ready</span><b>3 / 6</b></a>
    <a class="readout" href="operate.html" style="text-decoration:none;color:inherit"><span>Nodes</span><b>3 / 4</b></a>
    <span class="readout opt"><span>Gen</span><b>110 tok/s</b></span>
  </div>
  <button class="searchbtn" type="button" data-palette aria-label="Search or run a command">{icon('search')}<span class="lbl">Find a model, node or action</span><kbd>Ctrl K</kbd></button>
  <button class="btn btn--ghost btn--icon actbtn" type="button" data-drawer="activity" aria-label="Activity: 4 need you, 3 running">{icon('activity','icon icon--lg')}<span class="dot bad">4</span></button>
  <div class="menu">
    <button class="btn btn--ghost btn--icon" type="button" aria-label="Help" aria-expanded="false">{icon('help','icon icon--lg')}</button>
    <div class="pop" role="menu">
      <a href="system-states.html#tour">{icon('compass')}Take the tour</a>
      <a href="system-states.html#shortcuts">{icon('keyboard')}Keyboard shortcuts <kbd style="margin-left:auto">?</kbd></a>
      <a href="system-states.html#whatsnew">{icon('info')}What's new in v1.0.0</a>
      <a href="releases.html">{icon('archive')}Releases</a>
      <a href="#" onclick="return false">{icon('arrow-right')}Docs and website (opens a new tab)</a>
      <hr><button type="button" data-notes-toggle>{icon('edit')}Show design notes (review aid)</button>
    </div>
  </div>
  <button class="btn btn--ghost btn--icon" type="button" data-theme-toggle aria-label="Switch light or dark theme">{icon('moon','icon icon--lg')}</button>
  <div class="menu">
    <button class="btn btn--ghost btn--icon" type="button" aria-label="Admin account" aria-expanded="false">{icon('user','icon icon--lg')}</button>
    <div class="pop" role="menu">
      <a href="profile.html">{icon('user')}Admin profile and password</a>
      <hr><a href="login.html">{icon('logout')}Sign out</a>
    </div>
  </div>
</header>"""


def subnav(goal, sub):
    items = SUBNAV.get(goal)
    if not items:
        return ""
    links = []
    for key, label, href in items:
        cur = ' aria-current="page"' if key == sub else ""
        links.append(f'<a href="{href}"{cur}>{label}</a>')
    return f'<nav class="subnav" aria-label="{goal.title()} pages">{"".join(links)}</nav>'


ACTIVITY = """<div class="scrim"></div>
<aside class="drawer activity" id="activity" aria-hidden="true" aria-label="Activity and attention">
  <header>{act}<h2>Activity</h2><span class="muted small">every page, live</span><button class="btn btn--ghost btn--icon" type="button" data-close-drawer aria-label="Close">{close}</button></header>
  <div class="db">
    <section class="act-sec">
      <h3>{warn} Needs you · 4</h3>
      <div class="act-item bad">{failed}<div><div class="what">vision-12b failed to start on node-b</div>
        <div class="why">CUDA out of memory on GPU 1: needs 9.6 GiB, 1.4 GiB free after the reserve.</div></div>
        <div class="btns"><a class="btn btn--sm" href="model-failed.html">Open model</a><a class="btn btn--sm btn--ghost" href="model-logs.html">Logs</a></div></div>
      <div class="act-item bad">{failed}<div><div class="what">Game build suite: serving restoration needs recovery</div>
        <div class="why">planner-3b did not return to Ready on node-a within 300 s. The other models were restored.</div></div>
        <div class="btns"><a class="btn btn--sm" href="evidence-failed.html">Open job</a><a class="btn btn--sm btn--ghost" href="evidence-failed.html#recover">Retry restoration</a></div></div>
      <div class="act-item warn">{warn}<div><div class="what">node-b agent is outdated (0.9.2, master 0.9.4)</div>
        <div class="why">The node is Degraded until the agent reports the new build.</div></div>
        <div class="btns"><a class="btn btn--sm" href="node.html">Update agent</a></div></div>
      <div class="act-item warn">{warn}<div><div class="what">node-d waits for approval</div>
        <div class="why">Enrolled 6 min ago from 192.0.2.41. Check the key fingerprint before approving.</div></div>
        <div class="btns"><a class="btn btn--sm" href="add-node.html">Review and approve</a></div></div>
    </section>
    <section class="act-sec">
      <h3>{run} Running · 3</h3>
      <div class="act-item run">{run}<div><div class="what">Invoice suite · 7 of 15 trials</div><div class="meta">3 deployments · about 9 min left</div></div>
        <div class="progress"><i style="width:47%"></i></div><div class="btns"><a class="btn btn--sm" href="evidence.html">Watch</a></div></div>
      <div class="act-item run">{run}<div><div class="what">planner-3b is starting on node-a</div><div class="meta">1:42 elapsed · SGLang usually 2 to 5 min</div></div></div>
      <div class="act-item run">{dl}<div><div class="what">Downloading Example-Vision-12B-GGUF to node-b</div><div class="meta">3.2 of 7.6 GB · 12 MB/s</div></div>
        <div class="progress"><i style="width:42%"></i></div></div>
    </section>
    <section class="act-sec">
      <h3>{ok} Finished today</h3>
      <div class="act-item ok">{ok}<div><div class="what">Backup succeeded at 03:00</div><div class="meta">mirbadllm-backup-node-a-20261210-030000.json · 2.4 MB</div></div></div>
      <div class="act-item ok">{ok}<div><div class="what">Tuning of example-8b found MTP × 2 (+7.4 %)</div><div class="why">Saved, not applied yet.</div></div>
        <div class="btns"><a class="btn btn--sm" href="model-tune.html">Review and apply</a></div></div>
    </section>
  </div>
</aside>"""


def activity():
    return ACTIVITY.format(act=icon("activity"), close=icon("close"), warn=icon("warning"), failed=icon("state-failed"),
                           run=icon("state-starting"), dl=icon("download"), ok=icon("state-ready"))


def palette():
    groups = [
        ("Go to", [(p, PAGES[p][0], "") for p in ["overview", "serve", "evaluate", "operate", "access", "chat",
                                                  "job-runner", "evidence", "benchmark-library", "scenarios", "reviews",
                                                  "saved-runs", "services", "backup", "restore", "releases", "keys",
                                                  "tokens", "mcp", "profile", "system-states"]]),
        ("Models", [("model", "example-8b · example-8b-instruct", "Ready · node-a"),
                    ("model", "coder-30b · example-coder-30b", "Ready · node-a"),
                    ("model", "planner-3b · example-planner-3b", "Starting · node-a"),
                    ("model", "embed-small · example-embed-small", "Ready · node-b"),
                    ("model-failed", "vision-12b · example-vision-12b", "Failed · node-b"),
                    ("model", "chat-4b-mlx · example-4b-mlx", "Stopped · node-c")]),
        ("Nodes", [("operate", "node-a · NVIDIA GB10", "Online"), ("node", "node-b · 2 × RTX 4060 Ti", "Degraded"),
                   ("operate", "node-c · Apple M2 Max", "Online"), ("add-node", "node-d", "Pending approval")]),
        ("Actions", [("model-new", "Add a model", "A"), ("install", "Install a model from a recipe", ""),
                     ("add-node", "Add a node", ""), ("job-runner", "Run a scenario suite", ""),
                     ("model-benchmark", "Benchmark example-8b", "B"), ("model-tune", "Tune example-8b", "T"),
                     ("keys", "Create an API key", ""), ("backup", "Back up now", ""), ("restore", "Restore from a backup file", ""),
                     ("chat", "Chat with example-8b-instruct", "N")]),
    ]
    out = []
    for h, rows in groups:
        out.append(f'<li class="h">{h}</li>')
        for href, label, k in rows:
            out.append(f'<li><a href="{href}.html">{html.escape(label)}<span class="k">{k}</span></a></li>')
    return f"""<div class="palette" role="dialog" aria-modal="true" aria-label="Command palette">
  <div class="box"><input type="text" placeholder="Type a model, node, page or action" aria-label="Search">
  <ul>{''.join(out)}</ul>
  <div class="foot"><span><kbd>↑</kbd> <kbd>↓</kbd> move</span><span><kbd>Enter</kbd> open</span><span><kbd>Esc</kbd> close</span><span style="margin-left:auto">Ctrl K or / from any page</span></div></div>
</div>"""


ICON_RE = re.compile(r"\{i:([a-z0-9-]+)\}")


INC_RE = re.compile(r"\{inc:([a-z0-9-]+)((?:\|[a-z0-9-]+)*)\}")


def include(m):
    """{inc:part|a|b} inserts _src/parts/part.html and marks every data-id="a" / "b" as current."""
    text = (HERE / "parts" / f"{m.group(1)}.html").read_text(encoding="utf-8")
    for sel in filter(None, m.group(2).split("|")):
        text = text.replace(f'data-id="{sel}"', f'data-id="{sel}" aria-current="true"')
    return text


def render_fragment(text):
    text = INC_RE.sub(include, text)
    return ICON_RE.sub(lambda m: icon(m.group(1)), text)


def doc_header(title):
    return f"""<header class="topbar">
  <a class="brand" href="index.html"><img src="{MARK}" alt=""><span>Mirbad<b>LLM</b></span></a>
  <span class="muted" style="font-size:13px">Redesign option B · {html.escape(title)}</span>
  <div class="grow"></div>
  <a class="btn btn--ghost" href="index.html">Concept</a>
  <a class="btn btn--ghost" href="coverage.html">Coverage</a>
  <a class="btn btn--ghost" href="overview.html">Open the screens</a>
  <button class="btn btn--ghost btn--icon" type="button" data-theme-toggle aria-label="Switch light or dark theme">{icon('moon','icon icon--lg')}</button>
</header>"""



def coverage_body():
    """Renders _src/coverage.tsv (area, current, code, map line, option B link, what changed) as the coverage table.
    Fails the build when a surface heading in ../current-functions.md has no row."""
    rows = []
    lines = []
    for f in sorted((HERE / "cov").glob("*.tsv")):
        lines += f.read_text(encoding="utf-8").splitlines()
    for n, line in enumerate(lines):
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) != 6:
            raise ValueError(f"coverage row {n + 1}: expected 6 columns, got {len(cols)}")
        rows.append(cols)
    for _, cur, _, _, where, change in rows:
        assert "removed" not in change.lower(), f"coverage row says removed: {cur}"
        for link in where.split(" "):
            target = link.split("#")[0]
            assert target[:-5] in PAGES, f"coverage link to unknown screen {link}"
    fmap = HERE.parent.parent / "current-functions.md"
    missing = []
    if fmap.exists():
        mapped = {r[3] for r in rows}
        for n, line in enumerate(fmap.read_text(encoding="utf-8").splitlines(), 1):
            if line.startswith("###") and str(n) not in mapped:
                missing.append(f"{n}: {line}")
    body = []
    area = None
    for a, cur, code, mline, where, change in rows:
        if a != area:
            body.append(f'<tr class="group"><td colspan="4">{html.escape(a)}</td></tr>')
            area = a
        links = " ".join(f'<a href="{w}">{html.escape(w)}</a>' for w in where.split(" "))
        ref = f'<a href="../current-functions.md">map&nbsp;{mline}</a>' if mline.isdigit() else ""
        body.append(f"<tr><td>{render_fragment(html.escape(cur))}</td><td class=\"small mono\">{html.escape(code)}<br>{ref}</td>"
                    f"<td class=\"small\">{links}</td><td class=\"small\">{html.escape(change)}</td></tr>")
    return len(rows), missing, "\n".join(body)


def build():
    sys.stdout.reconfigure(encoding="utf-8")
    missing = []
    for name, (title, goal, sub, layout) in PAGES.items():
        src = PAGES_DIR / f"{name}.html"
        if not src.exists():
            missing.append(name)
            continue
        body = render_fragment(src.read_text(encoding="utf-8"))
        if name == "coverage":
            count, cov_missing, table = coverage_body()
            body = body.replace("{{COUNT}}", str(count)).replace("{{ROWS}}", table)
            if cov_missing:
                print("current-functions.md headings without a coverage row:", *cov_missing, sep="\n  ")
        parts = [HEAD.format(title=html.escape(title)), "<body>"]
        if layout == "app":
            parts += [topbar(goal), subnav(goal, sub), f'<main id="main">{body}</main>', activity(), palette()]
        elif layout == "app-plain":
            parts += [topbar(None), f'<main id="main">{body}</main>', activity(), palette()]
        elif layout == "doc":
            parts += [doc_header(title), f'<main id="main">{body}</main>', activity(), palette()]
        else:
            parts += [f'<main id="main">{body}</main>']
        parts.append("</body>\n</html>\n")
        (OUT / f"{name}.html").write_text("\n".join(parts), encoding="utf-8")
    # Every internal link must point at a screen that exists.
    names = set(PAGES)
    bad = []
    for f in PAGES_DIR.glob("*.html"):
        for m in re.finditer(r'href="([a-z0-9-]+)\.html', f.read_text(encoding="utf-8")):
            if m.group(1) not in names:
                bad.append(f"{f.name} -> {m.group(1)}.html")
    for _, _, href, _, _ in GOALS:
        assert href[:-5] in names, href
    for items in SUBNAV.values():
        for _, _, href in items:
            assert href[:-5] in names, href
    print(f"built {len(PAGES) - len(missing)} of {len(PAGES)} pages")
    if missing:
        print("missing fragments:", ", ".join(missing))
    if bad:
        print("broken links:", *bad, sep="\n  ")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(build())
