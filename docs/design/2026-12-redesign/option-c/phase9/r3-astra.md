# Overview review — Round 3

**I recommend V1, Serving first.** An operator opening the busy demo should immediately see that `fake-archive` is paused, its clients receive HTTP 503, and the benchmark job needs recovery. Today, the operator has to put those facts together.

## 1. Final positions

| Open point | Position | Final decision |
|---|---|---|
| Headline number | **Accept** | Lead with a sentence and a breakdown. Keep **4 of 6 Ready** in Service level. Counting eight would change the existing availability definition. |
| V1 first row | **Accept** | Needs you spans 8 columns and In progress spans 4. The additional width gives the operator room to read the cause and act. |
| V2 cross-fleet comparison | **Hold** | Keep it on Overview in a collapsed **Compare all models** section. Moving it to Serve would introduce a dependency on another page that lacks some comparison columns. |
| Memory tile | **Accept** | Lead with the largest reported capacity after reserve. Keep aggregate free memory underneath. The supplied busy capture gives **56 GiB available on demo-mac**. |
| Service level | **Accept** | Three compact lines with values, targets, bars and status words. Keep the existing help and streaks. |
| Sub-menu bar | **Accept** | Reuse Fleet now for scope, freshness and actions. Keep the time selector with Load, where its effect is clear. |
| Chart spikes | **Hold** | Preserve the full scale by default. A clipped spike can hide the relative size of the event the operator is investigating. |
| Stopped behind a tab | **Owner option** | Show the counted tab and an alternative with the stopped section expanded. Both retain visible exceptions. This revisits FL-04 and item 23 of `changes.md`. |
| Fourth mockup | **Hold** | Produce three. One list loses the fleet chart and card structure. Its strongest interaction, grouping models by state, belongs in V1 and the phone layout. |

The mockups should use the counted Stopped tab by default. Show the expanded alternative as a second state of V1. The owner can settle that decision without commissioning another complete design.

## 2. Frozen specification

### 2.1 Common changes

1. Keep the existing shell, navigation, Activity count, account controls, search, shortcuts, help and tour.
2. Keep the `--ss-*` tokens, Plus Jakarta Sans, Inter, Azeret Mono, 12-column grid and existing card anatomy.
3. Use Fleet now for scope, freshness, Try a model, All models and Add model.
4. Keep Connect a client and Run a model in the same action area, with greater prominence during setup.
5. Use segmented scope controls through four nodes and a labelled selector above four.
6. Preserve All nodes, reset, node selection, existing query parameters and the `/monitoring` redirect.
7. Lead with a serving verdict, model breakdown and node breakdown.
8. Keep priority notices in their existing order. Shorten each notice to its consequence and primary action.
9. Defer the introductory tip while an incident is open.
10. Order Needs you by serving interruption, failure, unavailable node, blocked start and approval.
11. Give each issue one complete explanation, the appropriate action and a timestamp when known.
12. Keep state words, short causes and relevant actions on the affected model or node.
13. Show In progress with starting timers, running jobs and downloads. Avoid counting recovery work twice.
14. Rename Leaderboard to **Models** and Signal to **Load**. Keep the product-wide **Readout** name.
15. Remove rank numbers. Preserve every sort, stable rows and an explicit **Sort again** action.
16. Keep Failed, Starting, Stopping, paused and blocked models visible when ordinary Stopped rows are closed.
17. Preserve placement, runtime, start policy, idle policy, eviction policy, Start, fit check, Fix, Logs and image refresh.
18. Preserve Readout history, measurement groups, router counters, Logs, Benchmark, Tune and job links.
19. Separate Now, Last 15 min, Since model start and Fleet totals. Keep the 5, 15 and 60-minute selector.
20. Label engine requests and router activity separately. Use **First token p95** and **No latency samples**.
21. Promote the largest reported capacity after reserve. Keep total free memory, reporting coverage and the busiest GPU.
22. Make the memory bar represent the quantity beside it. Preserve used, free, reserve and budget in the breakdown.
23. Keep nodes without readings compact. Show last-known values only when they exist.
24. Preserve node history, placement, draining, stale reasons, memory, GPU use, temperature, power, peak memory, disk and downloads.
25. Give Load a fixed plot height, full scale, start-of-readings marker, GPU strips, legend, numerical summaries and accessible table.
26. Use series colours only for charted models. Pair operational colours with state words or icons.
27. Keep Service level compact. Preserve availability, error budget, latency, target bars, status words and zero-error streak.
28. Move Fleet totals to the bottom. Preserve measurement periods and the crash-free streak separately from master uptime.
29. Keep fleet-wide incidents and Activity identifiable when viewing one node. Label scoped counts separately.
30. Preserve loading, first run, model added, no traffic, no history, stale readings, errors, retry and all installation paths.
31. Let cards end with their content. Collapse empty attention and progress areas to one line.
32. At 400 px, stack the verdict, urgent actions and model entries. Keep every primary action fully visible.

### 2.2 Shared headline and measurements

Use the same wording and figures in all three variations.

**Busy**

> **Serving interrupted**
>
> fake-archive is paused on demo-old. Clients receive HTTP 503 until the benchmark restores serving. **Open job**
>
> **4 Ready · 1 starting · 1 failed · 12 stopped**
>
> Of the 12 stopped models, 9 start on request, 1 is paused and 1 needs an image refresh.
>
> **4 nodes online · 1 offline · 1 awaiting approval**

Keep the remaining ordinary stopped model in the Stopped section. Do not infer its start policy.

**Calm**

> **All 4 models Ready**
>
> Both nodes online · Nothing needs attention

The headline describes the actual model states. The availability calculation stays in Service level.

| Measurement | Busy mockup |
|---|---|
| Generation now | **363.8 tok/s** · 4 models · last 2 s sample |
| Completed requests | **210.1 req/min** · engine counters |
| Failed requests | **0%** · 0 of 69 in 15 min |
| First token p95 | **—** · No latency samples |
| Available for a new model | **56 GiB** on demo-mac · after reserve |
| Fleet memory | 171 GiB free of 304 GiB · 4 of 5 enrolled nodes reporting |
| Busiest GPU | **35%** · demo-pc GPUs 0 and 1 |
| Engine requests | 0 running · 0 queued |
| Router | 2 in flight |

**Service level**

| Measure | Value | Status |
|---|---|---|
| Availability · Ready of Ready, Starting and Failed | 4 of 6 | Watch |
| Error budget · fewer than 2% failed | 100% left | On target |
| First token p95 · under 1 s | — | Not measured |

Keep the current scoring logic. The existing component displays Watch for scores from 50% to below 80%. Include that explanation in its help. A memory reading alone cannot establish that a particular model will fit.

### 2.3 V1 — Serving first

**Headline:** **Serving interrupted**

The operator sees what needs attention, what is underway and what is serving.

#### Layout at 1366 × 768

| Order | Columns | Content |
|---|---|---|
| 1 | 12 | Existing shell and Fleet now controls |
| 2 | 12 | Serving verdict, recovery notice and model/node breakdown |
| 3 | 12 | Generation, completed requests, failed requests, first token and available memory |
| 4 | 8 + 4 | Needs you · In progress |
| 5 | 8 + 4 | Models · Nodes |
| 6 | 8 + 4 | Load · Service level |
| 7 | 12 | Fleet totals |

**Needs you — 8 columns**

Five action rows in priority order. Show the affected object, one readable cause and the relevant buttons. The recovery row links to the same job as the notice. Keep the client consequence in the notice and the recovery condition in the row.

**In progress — 4 columns**

Starting models with elapsed time, running jobs and downloads. Group by work type. Link to the existing job, download or model page.

When there is nothing to report, replace the entire row with **Nothing needs attention · Nothing in progress**.

**Models — 8 columns**

Show the four Ready models with speed, running and queued requests, KV cache, first token, requests and Readout. Keep the failed and starting rows visible. Give the two stopped exceptions their own visible rows.

Use **Stopped 12** for the counted section. Opening it reveals the complete stopped population, with the exceptions represented once in the displayed list.

**Nodes — 4 columns**

Name, state, Ready count, available memory and GPU use. Open a node for the existing scoped hardware history. Give demo-old and demo-new compact rows with their actions.

**Load — 8 columns**

Use a 200 px plot, stacked generation, GPU strips and the current, average and peak values. Keep the window selector in the card header.

**Service level — 4 columns**

Three compact target rows. Keep the status words and bars.

**What moves elsewhere**

Detailed hardware readings move into node history. Secondary model measurements remain available through Readout. Fleet totals and streaks move to the footer.

**Needs backend**

Nothing for the proposed layout. A reliable offline-since timestamp needs backend support if the current node state lacks that timestamp.

**Trade-off**

Detailed load history sits further down during an incident. The mockup should test whether the first model rows remain visible at 768 px height.

### 2.4 V2 — By machine

**Headline:** **Serving interrupted**

The operator sees the fleet as individual machines, with their workloads and remaining capacity.

#### Layout at 1366 × 768

| Order | Columns | Content |
|---|---|---|
| 1 | 12 | Existing shell and Fleet now controls |
| 2 | 12 | Shared serving verdict, recovery notice and measurements |
| 3 | 12 | Compact Needs you and In progress summary |
| 4 | 4 + 4 + 4 | demo-old · demo-dgx · demo-new |
| 5 | 4 + 4 + 4 | demo-lab · demo-mac · demo-pc |
| 6 | 12 | Selected-node history, opened on demand |
| 7 | 12 | Compare all models, collapsed initially |
| 8 | 8 + 4 | Load · Service level |
| 9 | 12 | Fleet totals |

**Attention summary — 12 columns**

Keep Open job, Fix and image refresh immediately accessible. Each item links to its machine. Preserve access to the full explanation through its attention item.

**Machine cards — 4 columns each**

- Header with machine name, state, Ready count and node link.
- Available memory after reserve, shown separately for each discrete GPU.
- GPU use, temperature and power where reported.
- Ready models with generation speed and Readout.
- Failed and starting models with their relevant actions.
- Paused and blocked models with their reasons.
- Counted stopped section with policies and Start.
- Node history action.

Place machines needing attention first on initial load. Keep their positions stable during refresh. Allow short cards to finish early. Avoid filling demo-old and demo-new with empty measurement rows.

**Selected-node history — 12 columns**

Selecting a machine opens its existing scoped history. Keep memory, utilisation, temperature, power, storage, downloads and reset. Preserve the scope selector for direct access and deep links.

**Compare all models — 12 columns**

A collapsed section opens the complete fleet comparison with every current sort and measurement. This keeps the machine view compact while preserving cross-fleet investigation on Overview.

If a model has no assigned machine, retain it in an **Unplaced** group and in the comparison.

**What moves elsewhere**

The permanent fleet table becomes an expandable comparison. The node table becomes machine cards. Detailed hardware readings move into selected-node history. Load, targets and totals remain below the machines.

**Needs backend**

Nothing for the proposed layout. A guaranteed model-fit prediction would need more than the displayed memory figures. Preserve the existing fit check.

**Trade-off**

This is the strongest placement view. A six-node fleet takes two rows, and comparing all models requires one additional action.

### 2.5 V3 — Load first

**Headline:** **Serving interrupted**

The operator sees current work and recent history together, with the recovery action still visible.

#### Layout at 1366 × 768

| Order | Columns | Content |
|---|---|---|
| 1 | 12 | Existing shell and Fleet now controls |
| 2 | 12 | Shared serving verdict, recovery notice and model/node breakdown |
| 3 | 8 + 4 | Load and live measurements · Needs you and In progress |
| 4 | 12 | Models |
| 5 | 8 + 4 | Nodes · Service level |
| 6 | 12 | Fleet totals |

**Load — 8 columns**

A 230 px plot with stacked generation by model and GPU strips on a shared time axis. Put the 5, 15 and 60-minute control in its header.

Above the plot, show generation, completed requests, engine running and queued counts, router in-flight requests, failed requests and first-token latency.

Below the plot, show current, average and peak values. Mark where recorded history begins. Preserve the full vertical scale and the accessible data table.

**Needs you and In progress — 4 columns**

Stack the two cards. Keep the recovery and failed-model actions immediately visible. Use concise, complete causes. Link to the affected object for technical detail.

In the calm state, reduce Needs you to one line and bring Service level into the available space.

**Models — 12 columns**

Use the full width for all current measurements and sorting. Keep placement, runtime, state, speed, running, queued, KV cache, first token, requests, failures and Readout visible. Use the same exception and Stopped treatment as V1.

**Nodes — 8 columns**

Lead with available memory on the named machine. Include unified or discrete GPU capacity, GPU use, temperature, power, peak memory and disk. Preserve node history and downloads.

**Service level — 4 columns**

Use the same three target rows as V1.

**What moves elsewhere**

Current performance figures move into the Load header. Capacity moves into Nodes. The complete model comparison sits directly below the chart. Totals remain at the bottom.

**Needs backend**

Nothing for the base design. Historical incident markers require retained state-change events. Leave them out of the mockup.

**Trade-off**

This is the strongest monitoring view. The attention column has less room for explanations, and machine detail appears later.

### 2.6 Responsive and visual acceptance

| Width | Required result |
|---|---|
| **1366 × 768** | The serving verdict, affected model and recovery action are visible without scrolling. |
| **1920 × 1080** | Use the additional width for readable comparisons, machine detail and history. Keep the same information order. |
| **400 px** | Show the verdict, urgent actions and model entries first. Keep Fix, Logs, Start and Readout fully visible. Put secondary measurements beneath each entry. |

Prepare busy and calm views in both themes. Include a scoped DGX view and a phone view. Use the same underlying fleet and measurement snapshot across variations.

## 3. Shared mockup data

Use `overview-busy-text.txt` as the reference snapshot. The demos update continuously. Mixing figures from separate captures would make the designs harder to compare.

### Fleet

**6 nodes · 18 models · 5 attention items**

| Node | State | Models | Available after reserve | GPU use |
|---|---|---|---|---|
| demo-dgx | Online | 2 Ready, 1 failed, 5 stopped | 48 GiB unified | Not reported |
| demo-lab | Online | 1 starting | 24 GiB unified | Not reported |
| demo-mac | Online | 1 stopped | 56 GiB unified | Not reported |
| demo-new | Awaiting approval | None | No reading | No reading |
| demo-old | Offline | 1 stopped, paused | No reading | No reading |
| demo-pc | Online | 2 Ready, 5 stopped | GPU 0 11.5 GiB · GPU 1 7.5 GiB | Both 35% |

Memory coverage is **4 of 5 enrolled nodes**. The pending node is outside that denominator.

### Ready models

All four use vLLM. Each reports 0 running, 0 queued, 5% KV cache and 0% failed. First-token latency is unavailable.

| Model | Placement | Speed | Requests since start |
|---|---|---:|---:|
| fake-chat-small | demo-pc GPU 0 | 92.5 tok/s | 17 |
| fake-chat-large | demo-dgx | 0 tok/s | 19 |
| fake-coder | demo-dgx | 186.7 tok/s | 18 |
| fake-assistant | demo-pc GPU 1 | 84.5 tok/s | 17 |

Preserve the captured row order without rank numbers. An explicit fastest-first sort places fake-coder first.

### Models requiring attention or progressing

| Model | State | Placement | Cause and action |
|---|---|---|---|
| fake-vision | Failed | demo-dgx · vLLM | The model server could not bind to port 18102. **Fix · Logs** |
| fake-reasoner | Starting · 0:29 | demo-lab · vLLM | Loading. **Logs** |
| fake-archive | Stopped · Paused | demo-old · vLLM | The benchmark has not restored serving. Clients receive HTTP 503 with Retry-After. **Open job** |
| demo/qwen3-8b-pinned | Stopped · Cannot start | demo-dgx · SGLang | The recipe image changed. **Refresh the recipe image** |

The paused and pinned models are included in the twelve Stopped models.

### Remaining ten stopped models

| Model | Placement | Runtime | Starts on request · idle timeout |
|---|---|---|---|
| demo/qwen3-4b-vllm | demo-pc GPUs 0, 1 | vLLM | Yes · 30 min |
| demo/qwen3-8b-basalt | demo-pc GPU 1 | Basalt | Yes · 10 min |
| demo/qwen3-8b-gguf | demo-pc GPUs 0, 1 | llama.cpp | Yes · 45 min |
| demo/qwen3-8b-mlx | demo-mac | MLX | Yes · 20 min |
| demo/qwen3-8b-sglang | demo-dgx | SGLang | Yes · 60 min |
| demo/qwen3-8b-tensorfold | demo-dgx | TensorFold | Yes · 15 min |
| demo/qwen3-embedding-0.6b | demo-pc GPU 0 | vLLM | Yes · 30 min |
| demo/qwen3-reranker-0.6b | demo-pc GPU 0 | vLLM | Yes · 30 min |
| fake-embed | demo-dgx | vLLM | Unspecified |
| meta/llama-3.1-8b-instruct | demo-dgx | NIM | Yes · 90 min |

All nine models with an explicit on-request policy may be stopped to make room.

### Needs you — exact order

| # | Item | Explanation | Action |
|---|---|---|---|
| 1 | Benchmark job · 23 Dec 19:22 | Recovery is waiting for demo-old to reconcile. fake-archive remains paused. | Open job |
| 2 | fake-vision failed | The model server could not bind to port 18102. | Fix · Logs |
| 3 | demo-old is offline | The agent refused the connection. The node has not synchronized since the master started. | Open node |
| 4 | demo/qwen3-8b-pinned cannot start | The recipe image changed from `sha256:0e1d2c3b4a59…` to `sha256:9f8e7d6c5b4a…`. | Refresh the recipe image |
| 5 | demo-new awaits approval | The node is waiting for operator approval. | Review |

Keep Activity at **5**. The paused model and its recovery job represent one attention item. Keep the two running Activity entries separate from the attention count.

### Load history — last 15 minutes

| Model | Now | Average | Peak |
|---|---:|---:|---:|
| fake-assistant | 84.5 | 185.5 | 3,173 |
| fake-chat-large | 0 | 15.4 | 159.9 |
| fake-chat-small | 92.5 | 270.2 | 3,077.8 |
| fake-coder | 186.7 | 580.6 | 3,587.1 |

All generation figures are tok/s. Both demo-pc GPU strips show 35% now, 32.3% average and 35% peak. Use the captured chart shape and its 0–5,000 scale. Do not fabricate historical events.

### Fleet totals

- **69 requests** served since 23 Dec.
- **136.4k tokens** today.
- **0% failed** of 71.
- **2 min crash-free**, with no crash recorded yet.

Keep these counters distinct from selected-window failures and per-model requests since start.

## 4. Final recommendation

Build **V1, V2 and V3**. Give the owner the same busy fleet in each and ask them to locate the interrupted model, recover the failed model, identify the machine with the most available memory and find the busiest model.

V1 should make recovery easiest. V2 should make placement easiest. V3 should make workload investigation easiest. Those are the differences worth testing.

This was a read-only design review. I verified the supplied snapshot and the availability and Service level logic. I did not run builds or tests, reopen the demos, or measure the proposed layouts in a browser. The remaining risk is first-screen fit at 1366 × 768, particularly with five attention items.

<<<DELEGATION_RESULT>>>
status: successful
summary: I reviewed both round 2 proposals, resolved the nine open points and froze three mockup specifications. I reconciled the shared busy fleet data against the supplied capture and checked the existing availability and Service level rules. I kept the workspace read-only.
files_changed: none
<<<END_DELEGATION_RESULT>>>