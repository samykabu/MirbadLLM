# Option B: shared sample data and fragment conventions

Screens are written as fragments in `_src/pages/<name>.html` and wrapped in the shell by `python _src/build.py`.
The output `<name>.html` lands in the option-b folder. Never edit the generated files by hand.

## Fragment conventions
- A fragment is the content of `<main>`. Start with banners (optional), then `<div class="page">`.
- Icons: `{i:name}` becomes an inline SVG from the product's icon set (IconPaths.cs names: dashboard, chat, activity,
  server, key, plug, plus, play, stop, logs, edit, sun, moon, logout, menu, close, state-ready, state-starting,
  state-stopping, state-stopped, state-failed, warning, info, copy, check, download, folder, trash, send, back,
  chevron-down, chevron-left, chevron-right, more, gauge, refresh, pause, trophy, sliders, power, restart, clock,
  keyboard, arrow-right, wifi-off, tag, archive, upload, lock, nodes, compass, terminal, shield, layers, search).
- State badge: `<span class="badge badge--ready">{i:state-ready}Ready</span>`, `badge--busy` with `{i:state-starting}`
  plus class `icon--spin` not needed (static), `badge--failed` with `{i:state-failed}`, `badge--idle` with
  `{i:state-stopped}`. Compact in tables: `<span class="st st--ready">{i:state-ready}Ready</span>`.
- Every failure is a `.callout--bad` with: what failed (object), why (cause), and buttons for the next action.
- Design notes for reviewers: `<div class="annos"><p class="anno"><b>WHY</b> ...</p></div>` (hidden unless "Notes" is on).
- Dialogs: `<dialog class="dlg" id="x">` with header/.db/footer; opened by `data-dialog="x"`.
- Drawers: `<aside class="drawer" id="x" aria-hidden="true">`; opened by `data-drawer="x"`.

## Fleet (use these names and numbers everywhere)
| Node | Hardware | OS | Memory | State |
|---|---|---|---|---|
| node-a | NVIDIA GB10, unified | Ubuntu 24.04 LTS · arm64 | 119.7 GiB unified, 8 GiB reserve, 38.2 GiB free | Online (this master runs here) |
| node-b | 2 × NVIDIA GeForce RTX 4060 Ti 16 GiB | Windows 11 Pro · x64 | 64.0 GiB RAM; GPU0 5.1 free, GPU1 1.4 free | Degraded: agent outdated (0.9.2 → 0.9.4) |
| node-c | Apple M2 Max, unified | macOS 15.2 · arm64 | 64.0 GiB unified, 21.5 GiB free | Online |
| node-d | 1 × NVIDIA GeForce RTX 5060 Ti 16 GiB | Ubuntu 24.04 LTS · x64 | — | Pending approval |

| Model id | Served name | Runtime | Node | State | Budget | Context | tok/s |
|---|---|---|---|---|---|---|---|
| example-8b | example-8b-instruct | vLLM | node-a | Ready | 24 GiB | 32,768 | 48.2 |
| coder-30b | example-coder-30b | vLLM | node-a | Ready | 42 GiB | 65,536 | 61.7 |
| planner-3b | example-planner-3b | SGLang | node-a | Starting (1:42) | 10 GiB | 16,384 | — |
| embed-small | example-embed-small | llama.cpp | node-b GPU0 | Ready | 2.5 GiB | 8,192 | 1,840 input |
| vision-12b | example-vision-12b | llama.cpp | node-b GPU1 | Failed: CUDA out of memory on GPU 1 (needs 9.6 GiB, 1.4 free) | 9.6 GiB | 16,384 | — |
| chat-4b-mlx | example-4b-mlx | MLX | node-c | Stopped, starts on request | 6 GiB | 8,192 | — |

Ready 3 of 6. Nodes 3 of 4 online (node-d pending). Attention 4.

## Jobs
- Scenario job "Invoice suite · 10 Dec 14:05": running, 7 of 15 trials, 3 deployments (example-8b, coder-30b, chat-4b-mlx).
- Scenario job "Game build suite · 9 Dec 13:00": failed. Evaluation Failed at trial 4K·2 on coder-30b: "Request timed out after 600 s".
  Serving restoration: Recovery required on node-a: "planner-3b did not return to Ready within 300 s".
- Tuning run on example-8b, 9 Dec 22:10, goal Interactive chat: completed, winner "MTP × 2" (+7.4 %), not applied yet.
- Download on node-b: owner/Example-Vision-12B-GGUF, Q4_K_M, 3.2 GB of 7.6 GB, 12 MB/s.
- Backups: scheduled daily 03:00, keep 14, last run today 03:00 succeeded, file mirbadllm-backup-node-a-20261210-030000.json 2.4 MB.
- API keys: laptop-cline (Inference), ci-runner (Inference, Metrics), agent-ops (MCP Operator), grafana (Metrics), old-laptop (revoked).
- Tokens: hf-personal (…k3Qz), ngc-team (…9fA1).
