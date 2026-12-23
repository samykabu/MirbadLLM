# Overview review, round 3 (Fable): final positions and frozen spec

I read Astra's round 2. We now agree on almost everything. I accept Astra's position on seven of the nine open
points, two of them with one change. The other two were already the same position in different words. I ask for no
owner option and no fourth mockup.

One correction to my round 2: "120 GiB on demo-dgx" and "175 GiB free" are the calm demo's figures. The busy demo
has 56 GiB on demo-mac and 171 GiB free. Astra's figures were right.

I also opened the busy demo's Activity panel once (read only) to get the two "Running" items for section 3.

## A. Final positions

| # | Open point | Position | In one line |
|---|---|---|---|
| 1 | Headline number | **accept**, one change | "4 of 6 Ready" is the number, under Astra's "Serving interrupted" sentence. The stopped count names the two that are not plain stopped: "12 stopped (1 paused, 1 start blocked)". Astra's own findings 23 and 24 ask for this. I drop "4 of 8". |
| 2 | V1 first row | **accept** (same position) | Astra's round 2 has Needs you 8 + In progress 4, as mine. One clarification: the two columns are separate stacks, so a short In progress card is followed directly by Nodes. No stretched card, no hole. |
| 3 | V2 cross-fleet comparison | **accept**, one change | The comparison stays on Overview, so V2 does not depend on work in Serve › Models. It is a closed section, "Compare all models · 18", opened in one action. Open by default it would tell each model twice and make V2 a taller V1. |
| 4 | Memory tile | **accept** (same position) | Astra's round 2 promotes the figure on a named machine and keeps the total as the second line. That is my tile. Label: "For a new model", the words the Nodes card already uses. |
| 5 | Service level | **accept** | It stays a card, with its three bars, targets, status words and the streaks. I drop "fold it into the tiles". My part that Astra already took: fixed height, target beside each value. |
| 6 | Sub-menu bar | **accept** (same position) | Astra's round 2 also uses the Fleet now bar. I accept the condition: the shell's navigation, focus order and mobile access do not change. |
| 7 | Chart spikes | **accept** | Full scale by default. The spike is often what the operator came to see. The peak is already printed in the legend. A labelled zoom can come later if real load needs it. |
| 8 | Stopped behind a tab | **accept** Astra's form | A closed, counted section in the Models card, not tabs. Tabs would hide the running rows while Stopped is open. It still needs the owner's yes (it revisits FL-04). If the owner says no, the same section is open by default. No second mockup needed. |
| 9 | A fourth mockup | **accept** | No V4. Its grouped list becomes the 400 px layout of every variation and the grouping inside the Models card. |

Three small word choices, so the mockups use one word each:

- **Crash-free** stays (Astra). It is not the same as master uptime. I drop "Master up".
- **Readout** stays as the button's word (hold). The drawer has that name on every page that opens it. One thing, one
  name. If the owner prefers "Details", rename the drawer everywhere, not on Overview alone.
- **Cause text** is the engine's own first sentence, shown whole. The page cannot rewrite every engine error. This
  matches Astra's "readable language" wherever the engine's sentence is readable.

## B. Frozen spec

### 1. Common changes (every variation)

1. A status strip opens the page: a verdict row, then six figure tiles. (V3 moves the tiles into the Load card.)
2. The verdict has three levels: green "All N models Ready", amber "N need you", red "Serving interrupted". Green only when nothing is failed, paused, blocked or waiting.
3. The number is "4 of 6 Ready" (Ready of models that are not Stopped), then the breakdown. Paused and start-blocked models are named inside the stopped count.
4. One node sentence everywhere: "4 online · 1 offline · 1 awaiting approval". Telemetry coverage is a separate label: "4 of 5 nodes report memory".
5. On Overview the shell's maintenance notice becomes the verdict's first line: one sentence and Open job. It is not shown twice. Other pages keep the banner.
6. The sub-menu bar holds Overview's controls: Scope, Updated, Try a model, Connect a client, Run a model, Add model.
7. Scope is a select above four nodes (the product's own NodeFilter rule). All nodes, reset and `?node=` links are kept.
8. Scoping keeps the layout. The strip says "Showing demo-dgx" and keeps the fleet verdict. Counts read "2 on demo-dgx · 5 across the fleet".
9. The tip callout waits while the verdict is not green.
10. Needs you is ordered by harm: clients getting errors, failed model, node that cannot serve, blocked start, approval. Activity uses the same order.
11. Each Needs you item has a title, the cause's first sentence shown whole (it wraps, it is never cut), and its buttons.
12. The cause and its buttons are told once, in Needs you. Everywhere else: the state word, a link, and the one action.
13. Model items show "since" from the state's existing time. A node's "offline since" appears only if the product has it.
14. In progress lists starting models with timers, running jobs and downloads. A job already in Needs you is not repeated.
15. The card is named Models. No rank numbers. Rows keep their order between refreshes. "Sort again" re-applies the sort. All nine sorts stay.
16. Models has two groups: Running, and Not running. Failed, starting, paused and start-blocked rows are always shown.
17. Ordinary stopped models sit in a closed, counted section at the end of the card. Every link, Start and the fit check are kept. (Owner's yes.)
18. A paused row reads "Stopped · paused, clients get 503" with Open job. A blocked row reads "Stopped · start blocked, image refresh required" with Refresh the recipe image. Neither shows a bare Start.
19. "TTFT p95" becomes "First token p95". A missing value says "no latency samples" in the tile, the rows and Service level.
20. Figures are in two groups, "Now" and "Last 15 min". The 5/15/60 control heads the windowed group. Table columns keep "since start".
21. The memory tile is "For a new model": the largest amount after reserve, with its node. Total free and coverage are its small line.
22. The GPU tile is "Busiest GPU", with its node and how many nodes report GPU use.
23. A memory bar fills with what its number says: free for a new model.
24. A node with no reading is one line: name, state, button. No dashes, no "last known" text.
25. Load chart: fixed plot height, full scale, a mark where readings begin. Legend with now, average and peak, GPU strips and the data table are kept.
26. Service level: three rows, each with target, value, bar and status word. Fixed height.
27. Fleet totals is a 12-column footer line, labelled "whole fleet".
28. No card is stretched to match a neighbour. Each column is its own stack.
29. A colour dot only for a model drawn in the chart. A state always has a word.
30. Renames on Overview: Leaderboard → Models, Signal → Load, Run · wait → Running · queued. Readout and Crash-free stay.
31. "All models" appears once, in the Models card head.
32. At 400 px: verdict, Needs you, In progress, models as two-line items with the action in view, nodes, load, totals.
33. Kept as built: the Readout drawer, Start with its fit check, Fix, Logs, Review, Open job, the loading, first-run, no-history and stale states, the `/monitoring` redirect, the notices' priority order.
34. In no variation, because each needs backend: a count of affected clients, a predicted recovery time, a promise that a model fits.

### 2. The variations

#### Shared parts

**Sub-menu bar** (12 columns): "Fleet now" on the left. On the right: Scope select ("All nodes · 6"), "Updated 2s
ago", Try a model, Connect a client, Run a model, Add model (the one primary button).

**Verdict row, busy** (exact words, all variations):

> **Serving interrupted** · fake-archive is paused. Its clients get 503 until the benchmark job restores it. **Open job**
> 4 of 6 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked) · Nodes: 4 online · 1 offline · 1 awaiting approval

**Verdict row, calm** (exact words):

> **All 4 models Ready** · 2 nodes online · Nothing needs you

**Figure tiles** (six tiles, 2 columns each):

| Group | Tile | Busy | Small line |
|---|---|---|---|
| Now | Generation | 363.8 tok/s | 4 models · last 2 s |
| Now | Requests | 210.1 req/min | finished · engine counters |
| Now | Busiest GPU | 35 % | demo-pc · the only node reporting GPU use |
| Now | For a new model | 56 GiB | on demo-mac, after reserve · 171 GiB free on 4 of 5 nodes |
| Last 15 min | Failed requests | 0 % | 0 of 69 · target under 2 % |
| Last 15 min | First token p95 | — | no latency samples · target under 1 s |

**Needs you rows, busy** (this order, count 5):

1. Benchmark job · 23 Dec 19:22 needs recovery. fake-archive is paused until the job restores what demo-old served. **Open job**
2. fake-vision failed. The fake model server could not listen on 127.0.0.1:18102: Failed to bind to address http://127.0.0.1:18102: address already in use. **Fix** · **Logs**
3. demo-old is Offline. Not synchronized since the master started. Last error: demo-old did not answer. **Open node**
4. demo/qwen3-8b-pinned needs its recipe image refreshed. A start is refused until the recipe image is refreshed. **Refresh the recipe image**
5. demo-new waits for approval. **Review**

**In progress, busy** (count 1): fake-reasoner is starting on demo-lab · 0:29 · **Logs**. The job that waits for its
serving restoration is Needs you row 1 and is not repeated. No downloads.

**Models card**: head "Models · 18 · every node", Sort, Sort again, All models. Columns as built: Model (node ·
runtime), State, Speed, Running · queued, KV cache, First token p95, Requests since start, Action.
Group "Running · 4". Group "Not running · 14": four shown rows (fake-vision, fake-reasoner, fake-archive,
demo/qwen3-8b-pinned), then the closed section "10 stopped · 9 start on request · Show".

#### V1. Serving first (recommended by both)

**Layout at 1366, top to bottom:**

| Order | Span | Content |
|---|---|---|
| 1 | 12 | Sub-menu bar |
| 2 | 12 | Status strip: verdict row, six tiles |
| 3 left | 8 | **Needs you · 5**, one full row per item |
| 3 right | 4 | **In progress · 1**, as tall as its content |
| 4 left | 8 | **Models** |
| 4 right | 4 | **Nodes**, compact, directly under In progress |
| 5 left | 8 | **Load**, with the window shown in its head |
| 5 right | 4 | **Service level** |
| 6 | 12 | Fleet totals line |

Left and right are two stacks. Calm: row 3 is one line across 12 columns, "Nothing needs you · nothing in progress",
and Models and Nodes move up.

- **Nodes (compact)** holds: name, state, model count, "For a new model" with its bar (per GPU on demo-pc), GPU use.
  demo-old and demo-new are one line each with Open node and Review.
- **Moves elsewhere:** a node's Peak, Disk, temperature and power go to its history (pick the node in Scope, or
  press its row) and stay in the Nodes card at 1920. The long maintenance text goes to the job's page. The Next
  links go to the sub-menu bar. Fleet totals goes to the foot.
- **First window (estimate, not measured):** strip, all five Needs you rows, In progress, the top of Nodes, the
  Models head and its first one or two rows.
- **400 px:** verdict, Needs you, In progress, models as two-line items, nodes, Load, Service level, totals.
- **Needs backend:** nothing. Confirm that a node has an "offline since" time; if not, leave it out.

#### V2. By machine

**Layout at 1366, top to bottom:**

| Order | Span | Content |
|---|---|---|
| 1 | 12 | Sub-menu bar |
| 2 | 12 | Status strip: verdict row, six tiles |
| 3 | 12 | **Needs you · 5**, compact: one line per item with its buttons. Last line: In progress · 1 |
| 4 | 4 + 4 + 4 | **Machine cards**, three columns, each column its own stack |
| 5 | 12 | **Node history**, only when a node is selected |
| 6 | 12 | **Compare all models · 18**, closed; opens the full Models table with every sort |
| 7 | 8 + 4 | **Load** · **Service level** |
| 8 | 12 | Fleet totals line |

Card order: nodes that need attention first, then by name. It does not change on refresh.
Column 1: demo-old, demo-lab. Column 2: demo-dgx, demo-mac. Column 3: demo-new, demo-pc.

- **A machine card** holds. Head: name (link), state, "For a new model" with its bar (per GPU on demo-pc), GPU use
  with temperature and power where reported. Body: running models with tok/s and Readout; a failed model with Fix;
  a starting model with its timer and Logs; a paused or blocked model with its flag and action; then "4 stopped ·
  3 start on request · Show", which opens the rows with Start. Foot: History.
- **demo-old** is a short card: Offline, fake-archive "paused, clients get 503", Open job, Open node.
  **demo-new** is a short card: Pending approval, no model placed, Review.
- **Scope:** pressing a card's head or History is the same as picking that node in Scope. Row 5 opens with its
  memory, GPU, power, temperature, peak, disk and downloads. All nodes closes it.
- **Moves elsewhere:** the model table is one action away in row 6. Peak and Disk go to row 5. A model with no
  placement is listed in row 6 under "Unplaced".
- **400 px:** verdict, Needs you, one machine card per screen width with stopped closed, Load, Service level, totals.
- **Needs backend:** nothing.

#### V3. Load first

**Layout at 1366, top to bottom:**

| Order | Span | Content |
|---|---|---|
| 1 | 12 | Sub-menu bar |
| 2 | 12 | Verdict row only (no tiles) |
| 3 left | 8 | **Load**: the six figures in its head with the 5/15/60 control, a 230 px plot, GPU strips on the same time axis, legend |
| 3 right | 4 | **Needs you · 5**: title, first sentence, buttons. Last line: In progress · 1 |
| 4 | 12 | **Models**, every column |
| 5 | 8 + 4 | **Nodes** (all columns as built, short rows for demo-old and demo-new) · **Service level** |
| 6 | 12 | Fleet totals line |

- **Load head** also shows "Running · queued 0 · 0" and "In flight at router 2".
- **Moves elsewhere:** "For a new model 56 GiB on demo-mac" and "Busiest GPU" keep their place among the six
  figures; the per-node detail is in Nodes, row 5. In Needs you, a cause longer than two lines ends with "more",
  which opens the item in Activity with the full text.
- **Calm:** Service level moves up beside Load, under one line "Nothing needs you". Nodes then takes 12 columns.
- **400 px:** verdict, Needs you, the chart as a 120 px strip with the six figures, models, nodes, totals.
- **Needs backend:** marks on the time axis for past events ("demo-old went offline") need a kept history of state
  changes. The mockup does not draw them.

### 3. The data every mockup uses

Frozen to `shots/overview-busy-text.txt`. The live demo's figures drift between captures; do not re-read them.

**Shell:** badges Serve 1, Evaluate 1, Operate 2. Activity 5. Chip "demo-old paused". User admin.

**Nodes (6):**

| Node | State | Memory for a new model | GPU use | Peak GiB | Models |
|---|---|---|---|---|---|
| demo-dgx | Online | Unified 48.0 (56.0 free − 8.0 reserve) | not reported | 72.0 | 8: 2 Ready, 1 failed, 5 stopped |
| demo-lab | Online | Unified 24.0 (32.0 free − 8.0 reserve) | not reported | 32.0 | 1: starting |
| demo-mac | Online | Unified 56.0 (64.0 free − 8.0 reserve) | not reported | 0.0 | 1: stopped |
| demo-pc | Online | GPU 0 11.5 · GPU 1 7.5 · RAM 64.0 free of 64.0 | 35 % · 55 °C · 95 W | 29.0 | 7: 2 Ready, 5 stopped |
| demo-old | Offline | no reading | no reading | none | 1: stopped, paused |
| demo-new | Pending approval | no reading | no reading | none | none placed |

Disk on each online node: 323 GiB free of 1,007. Folders: dgx 2, lab 1, mac 1, pc 6.
demo-old's cause: "Not synchronized since the master started. Last error: demo-old did not answer. The agent at
127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again."
Memory: 171.0 GiB free of 304.0, reported by 4 of 5 enrolled nodes.

**Models (18): 4 Ready, 1 failed, 1 starting, 12 stopped.**

| Model | Where · runtime | State | Speed | Requests |
|---|---|---|---|---|
| fake-coder | demo-dgx · vLLM | Ready | 186.7 tok/s | 18 |
| fake-chat-small | demo-pc GPU 0 · vLLM | Ready | 92.5 | 17 |
| fake-assistant | demo-pc GPU 1 · vLLM | Ready | 84.5 | 17 |
| fake-chat-large | demo-dgx · vLLM | Ready | 0 | 19 |
| fake-vision | demo-dgx · vLLM | **Failed** (the failed model) | | |
| fake-reasoner | demo-lab · vLLM | **Starting 0:29** | | |
| fake-archive | demo-old · vLLM | Stopped · **paused, clients get 503** (the paused model) | | |
| demo/qwen3-8b-pinned | demo-dgx · SGLang | Stopped · **start blocked** (the image pin) | | |
| fake-embed | demo-dgx · vLLM | Stopped, no policy | | |
| demo/qwen3-8b-sglang | demo-dgx · SGLang | Stopped · on request · 60 min idle | | |
| demo/qwen3-8b-tensorfold | demo-dgx · TensorFold | Stopped · on request · 15 min | | |
| meta/llama-3.1-8b-instruct | demo-dgx · NIM | Stopped · on request · 90 min | | |
| demo/qwen3-4b-vllm | demo-pc GPUs 0, 1 · vLLM | Stopped · on request · 30 min | | |
| demo/qwen3-8b-basalt | demo-pc GPU 1 · Basalt | Stopped · on request · 10 min | | |
| demo/qwen3-8b-gguf | demo-pc GPUs 0, 1 · llama.cpp | Stopped · on request · 45 min | | |
| demo/qwen3-embedding-0.6b | demo-pc GPU 0 · vLLM | Stopped · on request · 30 min | | |
| demo/qwen3-reranker-0.6b | demo-pc GPU 0 · vLLM | Stopped · on request · 30 min | | |
| demo/qwen3-8b-mlx | demo-mac · MLX | Stopped · on request · 20 min | | |

Every Ready row: Running · queued 0 · 0, KV cache 5 %, First token p95 "no latency samples", 0.0 % failed.
The running rows are listed in speed order, as the page should show them.
An on-request row reads in full: "starts on request · stops after N min idle · may be stopped to make room".
Image pin: "Pinned sha256:0e1d2c3b4a59…, now sha256:9f8e7d6c5b4a…. A start is refused until the recipe image is
refreshed."
Counts that must agree in every mockup: 4 + 4 shown + 10 in the closed section = 18. Nine start on request. Per
node, stopped behind "Show": dgx 4 (3 on request), pc 5 (5), mac 1 (1), old 0.

**Load chart:** last 15 min, axis 0 to 5,000 tok/s, stacked.

| Series | Now | Average | Peak |
|---|---|---|---|
| fake-coder | 186.7 | 580.6 | 3,587.1 |
| fake-chat-small | 92.5 | 270.2 | 3,077.8 |
| fake-assistant | 84.5 | 185.5 | 3,173 |
| fake-chat-large | 0 | 15.4 | 159.9 |
| demo-pc GPU 0, GPU 1 | 35 % | 32.3 % | 35 % |

Running · queued 0 · 0. In flight at router 2.

**Service level (15 min):** Availability, Ready of not Stopped: 4 / 6, watch. Error budget, under 2 % failed:
100 % left, on target. Latency, First token p95 under 1 s: no latency samples.

**Fleet totals:** Served 69 req since 23 Dec · Tokens 136.4k today · Failed 0 % of 71 · Crash-free 2 min, no crash yet.

**Calm frame** (from `overview-calm-text.txt`): 2 nodes, demo-dgx and demo-pc, both Online. 4 Ready models, none
stopped. Tiles: 128 tok/s · 60 req/min · Busiest GPU 35 % demo-pc · For a new model 120 GiB on demo-dgx, 175 GiB
free on 2 of 2 nodes · Failed 0 % of 1,523 · First token p95, no latency samples. Totals: 1,865 req, 207.7k
tokens, 0 % failed, Crash-free 18 min.

## Not checked

- Heights and "first window" contents are estimates. The mockups must measure them at 1366 × 768.
- The "since" time for fake-vision and an "offline since" for demo-old are not in the captures. Leave them out of
  the mockups unless the coordinator reads them from the product.
- I did not see Astra's round 3. Where our frozen wording differs, the facts in section 3 are the same; pick one
  wording and use it in all three mockups.
- The brief mentions "an update that failed". It is not in the busy Overview text or its Activity panel, so it is
  not in this data.
