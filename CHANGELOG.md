# Changelog

Release notes are collected from merged PRs by `deploy/release-notes.py` and shown in the UI under
**Releases**. This file is a static snapshot for reference. Pull request numbers refer to the project's earlier
private development history.

## Unreleased

- Jobs (`/jobs`): saved benchmark results grouped by durable job, deployment, scenario and trial. Each deployment shows its serving restoration and its publication separately, planned trials without a record read as queued or not run, and selecting a trial opens its saved values, prompt, response and the existing explicit publish flow. Sweeps outside a job, including records older than durable jobs, stay in a Standalone group. The job runner and earlier benchmark pages are unchanged
- Benchmarks can add a cold/warm prefill sweep (checkbox on the Benchmark page, `?prefillSweep=true` on `POST /api/models/{id}/benchmark`, `prefillSweep` on `mirbad_start_benchmark`): 4K to 256K-token prompts that fit the configured context, a fresh random prefix for each cold request and the identical prompt again for warm. The warm arm is labelled a verified cache hit only when the server reports cached prompt tokens; otherwise it reads "Repeat, cache unverified". Sizes beyond the context are listed as not run
- Every new benchmark records its protocol (levels, repetitions, output control, sampler, thinking mode, clock and how output tokens were counted), each run counts finish reasons and requests whose usage the server did not report, and each scenario execution records its planned windows and repetitions. Older files read as before, with these fields unknown
- Publishing a benchmark or a scenario trial can add an opt-in, versioned `evidence` section (protocol, prefill sweep, coverage counts). With nothing ticked the snapshot is the same v1 payload as before. Confirmed publications and withdrawals are recorded locally so Jobs can show what has left the instance

- Model moves copy each checkpoint folder from the node that already has it, relayed by the master over the agent connections it already holds, instead of downloading it again from Hugging Face. Models added from a local folder can now be moved, with their draft and projector folders. The target verifies every file before the source stops, a restart resumes from the last acknowledged byte, and the move dialog shows each folder's route and progress
- Nodes can download public Hugging Face checkpoints through a LAN mirror on the master (`MirbadLLM:HubMirror:Enabled`), chosen per node with `Agent:HuggingFace:Endpoint` or fleet-wide with `MirbadLLM:HuggingFace:Endpoint`. The mirror serves files the DGX already holds and forwards the rest to the Hub at the same commit; nodes still verify every file against the official snapshot, and gated, private or token downloads go to the Hub directly
- llama.cpp shows its generation rate while a request is decoding, where it used to read 0 tok/s until the request finished. When the server gives no usable slot data, the rate updates as requests complete
- Nodes report the new agent version right after an agent update, where the version from the previous build could stay until the next restart
- Saving a llama.cpp model no longer breaks its vision projector when the projector is in its own folder next to the model's, as when it comes from a second download source. The save put the model's folder in front of the projector's path, and the next start was refused with "does not resolve to an existing file"
- GGUF inspection reads files that use the newer ggml tensor types NVFP4, Q1_0, Q2_0 and F8_E4M3 (40 to 43), with sizes taken from upstream `type_traits`. A tensor type newer than that no longer fails the read: the metadata (template, context length and the rest) still comes back, the tensor's size is taken from the tensor offsets, and the summary carries a `warnings` entry that the agent also logs
- Nodes: after a deploy, a node no longer reports its agent as "from another build" until the master restarts. The master restarts first and the agent seconds later, and when the agent restarted in the middle of the master's first check, the master kept the old agent's version
- Agents sample every 2 seconds instead of 5, and the master pulls at the same pace, so the Overview's generation rate, chart and GPU strip are at most a couple of seconds old. The page now updates as soon as a sample arrives, where it used to wait for its own 5-second refresh, which could leave the number up to 10 seconds behind
- Overview: the Signal panel's Errors count only requests that finished in the selected window (5, 15 or 60 min), where they used to count everything since the controller started, and hovering them gives the two numbers behind the share. Hovering Ready explains the count, for example "1 of 7 registered models is Ready", and the generation rate says it covers the last sample interval (5 s by default), not the chart window
- Nodes: an agent from another build that has no update helper yet is no longer told to use Update now, which it can't; the alert points to Update by hand instead
- Tune: a Custom search ticks each value of a step, so a step can try some of its values and leave the rest out, for example max running requests 4 and 8 without 16 and 32. The candidate count and the time follow the ticks, and a step with nothing ticked does not run. `POST /api/models/{id}/tune` takes the same choice as `exclude`
- llama.cpp models take a draft model for speculative decoding: **Draft model** in the editor, or `draftFolder` with `draftFile` over MCP, passes a draft GGUF such as a DFlash drafter as `-md`. The method and depth stay extra arguments (`--spec-type`, `--spec-draft-n-max`), and `--spec-draft-model` and `--spec-draft-hf` are now refused there like the other path flags
- A new install starts with an empty model list. It used to carry one example definition, `ornith-9b-fp8`, whose checkpoint only the first deployment had
- Access > Connect: the client settings offer the stopped models that start on request as well as the Ready ones. They are in the snippet model list, marked "starts on request", and in the VS Code entry, so a client can be set up for a model before its first request loads it
- The master and agent from the compose files work on a PC with discrete GPUs: the agent looks at the GPUs and gives each card its own memory budget, where it used to count every machine as one pool. `MIRBADLLM_MEMORY_MODEL` pins `Unified` or `Discrete`, and `MIRBADLLM_NODE_ID` names the machine's own node before the first start (unset, it stays `dgx`)
- The `ollama` command line works against the master. `HEAD /` is answered, `ollama list` and `ollama ps` no longer crash on an empty digest, `ollama show <name>` finds the model, and `ollama ps` shows "Forever" where it showed "Stopping...". Checked with ollama 0.40.16
- Models: hovering the "failed" share under Requests says what it counts and gives the two numbers behind it, for example "2 of 14 requests failed since the controller last started"
- A stopped model that starts on request is listed in `/v1/models` and in Ollama's `/api/tags`, so a client with a model picker can choose it. Access > Connect lists it under "Start when a request names them"
- Streamed answers no longer carry SGLang's `"reasoning_content": null` on every chunk, which GitHub Copilot appended to the model's reasoning as the text "null"
- Benchmarks of a model tagged Reasoning end by asking the objective questions again with thinking on, and show what thinking costs: time to the answer, thinking time and tokens, and how many answers are right. Every other figure stays measured with thinking off; tuning candidates skip it
- A model tagged Reasoning is also served as `<name>-nothink`, the same model with thinking switched off, so clients that can't send `chat_template_kwargs` (Copilot, Cline) can choose it by name. `/v1/models` lists it, and it takes no extra memory
- Access > Connect: the VS Code entry uses Copilot's Custom Endpoint format (`chatLanguageModels.json`), turns `vision` on for Vision models, and lists the no-thinking names; Continue and Cline show them too
- Playground: a model tagged Vision or Multimodal takes images; attach up to 4 (8 MB each) with **Image**
- Models: the list and the side panel show the memory reserved, context length, KV cache type and speculative decoding; a long image name no longer pushes the panel's values out of view, and a click outside the panel closes it
- SGLang: a reply no longer reads as a burst of hundreds of tokens per second the moment it finishes, which squashed the real line flat on the Overview chart
- Access > MCP lists your keys that have an MCP scope and explains scopes, and every Access tab shows the API key count
- API keys can hold several scopes, and **Edit scopes** adds or removes them later, so one key can cover inference, metrics and MCP. The key itself doesn't change, and `PUT /api/keys/{id}/scopes` does the same
- A busy SGLang model no longer reads as Starting, which made the router refuse its requests while a long prompt was processing. It takes one restart to apply
- The Add model wizard moves keyboard focus to the step it opens, password managers leave the registry login alone, and the Overview and Tune help no longer describe settings a runtime doesn't have
- Tuning works on MLX (parallel requests, KV bits, draft tokens, prompt cache) and SGLang (max running requests, schedule policy, draft depth); NIM stays benchmark-only because it has nothing to tune
- Benchmarks size their load and prompts for each runtime, report speculative acceptance where the server does, count tokens on servers that report no usage, and no longer claim "as requested" on runtimes whose logs they can't read
- NIM: secrets such as `NGC_API_KEY` come from saved tokens, private images can be pulled with a registry login, the served name is enforced, and no checkpoint folder is needed in the wizard, moves, restores or MCP
- SGLang and NIM models can set environment variables; MCP can't change the image or arguments of a model that has secrets
- SGLang and NIM report live numbers: tokens per second, running and waiting requests, KV usage, latencies, and stall and slow warnings. A SGLang model needs one restart to start reporting them, and shows Restart pending until then
- The model page says why an MLX model has no live numbers
- A fleet of one node with discrete GPUs can now choose GPUs in the model editor; before, every save was refused for having none
- SGLang and NIM: the Add model wizard no longer shows an empty Tuning step or a budget rule for a field they don't have, and changing the node drops a runtime the new node can't run
- SGLang: several selected GPUs now set `--tp-size`; `--context-length` and `--tool-call-parser` in Extra args reach the context figures, tags and `/v1/models`; the image field suggests images the node has
- A model whose draft model folder has no source can't be moved, because it would arrive without the drafter
- Overview and the Models panel show the container image, and each runtime's own context length
- MCP: `mirbad_update_model` changes a model's settings without restarting it, and `mirbad_get_model_logs` reads its server's latest log lines with an MCP Operator key
- MCP: `mirbad_deploy_model` accepts `extraArgs`, stored as the container, llama.cpp, MLX or vLLM extra arguments
- Moving a model pulls the image its runtime actually uses, and a native-process model no longer waits on a node without Docker
- SGLang and NIM settings are checked on every save, and a flag with its value on one line of Extra args now works
- `PUT /api/models` keeps `mlx`, `container` and `speculative` when the body leaves them out
- Tuning is refused on MLX, SGLang and NIM with a clear reason, because the search couldn't change anything on them; benchmarks still work
- Ready MLX, SGLang and NIM models show on the Overview leaderboard and in the memory charts; the Apply dialog and saved-settings prompts list real changes for SGLang, NIM, llama.cpp and MLX
- SGLang speculative decoding: set the algorithm, draft depth and draft model in the model editor or through `mirbad_deploy_model`
- MCP: `mirbad_deploy_model` selects the runtime, GPUs, image and memory budget, and sets the KV cache type, prefix caching and speculative decoding with a draft model; `mirbad_list_node_runtimes` lists what each node supports. An MCP Operator key can choose any container image, within each node's digest policy. MCP clients are told on connect, in the tool descriptions and in the deploy answer what each runtime supports and what a deploy doesn't prove
- Access > MCP: a new tab lists every MCP tool, gives setup steps for Codex, Claude Code and Claude Desktop, and has a prompt that asks an agent to configure itself; the Remote MCP panel moved here from Connect
- Fix MCP tool output schemas so Claude Code can load the tools; `structuredContent` now holds the result directly instead of under a `result` property
- MCP health and download tools report a node that can't be reached instead of failing, and fleet health counts downloads on every node; the downloads API answers 503, not 500, for a node with no agent connection
- Access > API keys: **Add key** opens the create form in a dialog that also reveals the new key once; the keys table spans the page, and the VS Code block (also on Connect) is gone
- Removed the fleet level, XP and quests from the Overview; the fleet counters and service levels stay
- Rename SparkServe to MirbadLLM everywhere; a deployment, its backups and its agents from before the rename upgrade in place (docs/setup.md, "Upgrading from a pre-rename install")
- Overview "Command Deck": Overview and Monitoring merged into one page with a node scope rail, a WebGL Signal chart, fleet counters, service levels, a leaderboard and an inline readout; `/monitoring` redirects to it
- Rebrand LLMesh as MirbadLLM: cube mark, graphite-and-amber light and dark themes, Plus Jakarta Sans and Inter
- Saved tokens under Access > Tokens, picked by name for downloads, moves and restores, and carried in encrypted backups
- Fix the squeezed "Create a key" card; versioned favicon and a /favicon.ico with the new mark
- Back up and restore everything: running models, node settings, managed services, history, agent updates, and the backup share with its password (encrypted)

## 2026-10-23

- Explain degraded node health after agent build verification (#175)
- Fix degraded-node agent updates and use portal sessions for admin actions (#174)

## 2026-10-22

- Add automatic model recovery and queued starts; refine Access and node settings (#173)
- Fix Monitoring deep links and remove redundant UI prompts (#172)

## 2026-10-20

- Contain long model names and agent update hashes (#171)
- Keep fleet status warnings inside narrow screens (#170)
- Restore UI v2 fidelity to the OpenDesign reference (#169)
- Redesign the LLMesh console with the UI v2 rail and page layouts (#168)

## 2026-10-18

- Monitoring v2: fleet pulse, node rail and model table, readout in a side panel (#167)
- Flag stalled and slow models; end proxied requests a silent model never answers (#166)

## 2026-10-17

- Nodes page: the automatic agent updates switch is always shown to admins (#165)
- Process driver: a llama-server whose GPU backend failed at warm-up is Failed with the cause, not Ready (#164)
- Backup round trip keeps an MLX model's settings and its Mac placement (#163)
- Adopted MLX instances: derive the readiness alias from the argv rules, without the executable check (#162)
- macOS Phase 5: fixes from the end-to-end checks, docs (#161)
- install-agent.ps1: set a service's program through WMI, not sc.exe binPath= (#160)
- Push agent updates from the master (Linux, macOS, Windows), with Update all and automatic updates (#159)
- Release notes from the merged PRs: Releases page, What's new, agent-update notes (#158)
- Show controller and agent versions; flag agents from another build (#157)
- install-hostd: read agent.json keys back with plutil raw (#156)
- macOS Phase 4: Apple GPU telemetry and launchd host services (#155)
- Re-read a node's capabilities every 60 s while its stream is up (#154)
- macOS Phase 3: the MLX runtime (#153)
- macOS Phase 2: llama.cpp on Metal (#152)
- Let the macOS packaging files into the image's build context (#151)
- Build images from pinned copies of the .NET base images (#150)

## 2026-10-16

- macOS Phase 1: a Mac joins the fleet (#149)
- macOS Phase 0: Mac CI leg, TLS credentials on macOS, spike results (#147)
- Copy to clipboard works over plain HTTP (#148)
- Add model wizard: steps open strictly in order, Next validates its step (#146)
- Add model becomes a wizard; Backup page regrouped by job (#145)
- Rebrand the portal as LLMesh with the Geodesic Silver design system (#144)
- Portal redesign: developer-console world, job-based navigation, model workspace, guided tour (#143)

## 2026-10-10

- Multi-node P3: llama.cpp as a native process runtime (#141)
