# Phase 5, package demo: the `runtimes` demo state

Branch `redesign/c-phase5-demo`, cut from `redesign/c-phase5` at 996c1a0. Files: `deploy/demo/demo.sh`,
`deploy/demo/runtimes/*.json` (new: one model definition per runtime), `deploy/demo/gguf.sh` (new: writes a GGUF header),
`deploy/demo/agent.demo-mac.json` (new: the third node), `tools/ui-check/README.md` (its demo part),
`tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Release.cs` and `DeployArtifactsTests.Runtimes.cs` (new), and one
change to the agent's development fake runtime (`src/MirbadLLM.Agent/Fakes/DevFakeRuntime.cs`,
`DevFakeRuntimeOptions.cs`, test `tests/MirbadLLM.UnitTests/Multinode/DevSetup/DevFakeProcessRuntimesTests.cs`; section 3
says why). `deploy/Dockerfile` and the preview scripts did not need to change.

## 1. State

Done. A new word for `DEMO_STATES`:

    DEMO_STATES=runtimes tools/ui-check/preview.sh
    DEMO_STATES=attention,jobs,library,runtimes tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States runtimes

`runtimes` goes alone and with every other state; it is refused with `empty` (like `attention`, `jobs`, `running` and
`library`). With `recovery` it does nothing, as every other state (recovery starts the master alone).

Start times measured here (container start to the health file): `runtimes` 20 s (the calm fleet is about 17 s),
`attention,jobs,library,runtimes` 138 s. Both within the 300 s start period and the 330 s preview wait.

Without `runtimes` nothing changes: every step sits behind `has runtimes`, and the only line the other states run
differently is that the two agents start through `env` with an empty list of settings (`start agent-demo-dgx env
"${dgx_settings[@]}" "$AGENT" …`), which runs the same agent with the same environment.

## 2. What another package can rely on: the models, their nodes and addresses

All ids are fixed. Every model is **Stopped** and stays so: none has `autoStart` (a master start or the `attention`
restart does not start it) and the script's traffic never names them, so "Start when a request names it" never fires.
They are registered through `POST /api/models` (the call the editor's save makes) from `deploy/demo/runtimes/<id>.json`,
so the stored definition is what the registry made of that file (`GET /api/models/<id>`).

| Model id | Runtime | Node | Settings | Overview |
|---|---|---|---|---|
| `fake-vllm` | vLLM (container) | `demo-pc`, GPUs 0 and 1 (tensor parallel 2) | `/models/fake-vllm/settings` | `/models/fake-vllm/overview` |
| `fake-llamacpp` | llama.cpp, native process | `demo-pc`, GPUs 0 and 1, per-GPU budgets 4 + 6 GiB | `/models/fake-llamacpp/settings` | `/models/fake-llamacpp/overview` |
| `fake-mlx` | MLX, native process | `demo-mac` (unified 64 GiB) | `/models/fake-mlx/settings` | `/models/fake-mlx/overview` |
| `fake-sglang` | SGLang (container) | `demo-dgx` | `/models/fake-sglang/settings` | `/models/fake-sglang/overview` |
| `fake-nim` | NIM (container) | `demo-dgx` | `/models/fake-nim/settings` | `/models/fake-nim/overview` |
| `fake-tensorfold` | TensorFold (container) | `demo-dgx` | `/models/fake-tensorfold/settings` | `/models/fake-tensorfold/overview` |
| `fake-basalt` | Basalt, container | `demo-pc`, GPU 1 (compute capability 12.0) | `/models/fake-basalt/settings` | `/models/fake-basalt/overview` |

No earlier demo model showed a full vLLM form (the calm models have id, served name, path, budget, context, concurrency
and placement only), so `fake-vllm` is new.

What is filled in, per model (non-default values; "every model" first):

- **Every model:** served name, model family (`almanacFamily`), advertised context, tags (built-in ones plus the custom
  tag `demo-runtime`), On request on, Stop after idle (minutes), May be stopped to make room on, Keep serving during
  benchmarks and tuning on. Start with MirbadLLM stays **off** on purpose (see above). Every model but `fake-nim` has a
  download source (repo id, revision, allow patterns on most) and one extra checkpoint row; NIM takes no repo.
  Reasoning effort is set where the editor offers it (vLLM `medium`, llama.cpp `low`, MLX `high`, SGLang `medium`).
- **`fake-vllm`:** checkpoint `demo-qwen3-4b-fp8` (Qwen/Qwen3-4B-FP8, revision `main`, patterns `*.json, *.safetensors,
  tokenizer*`; extra checkpoint `demo-org/Qwen3-4B-EAGLE3` → `demo-qwen3-4b-eagle3`, `v1.0`); budget 14 GiB; context
  32,768; 8 concurrent; max batched tokens 8,192; KV cache `auto`; quantization `fp8`; parsers `hermes` and
  `deepseek_r1`; CUDA graph `PIECEWISE`; prefix caching off; async scheduling on; compilation keys
  `{"max_cudagraph_capture_size":256}`; speculative on: method `eagle3` (not in the catalog's list, so it shows as its
  own option), 3 tokens, draft `/models/demo-qwen3-4b-eagle3`, advanced keys `{"draft_tensor_parallel_size":1}`; image
  override `vllm/vllm-openai:v0.11.2` with a digest; extra args `--disable-log-stats`, `--max-logprobs=5`.
- **`fake-llamacpp`:** folder `demo-qwen3-8b-gguf`, GGUF `Qwen3-8B-Q4_K_M.gguf` (the folder also has a `Q8_0` variant and
  the draft), draft model `demo-qwen3-8b-gguf/Qwen3-0.6B-Q8_0.gguf`; context 16,384 per slot, 2 slots, 36 GPU layers;
  flash attention on; K and V cache `q8_0`; batch 1,024, micro-batch 256; threads 8; chat template `builtin:chatml`;
  reasoning on; llama.cpp version pinned to `b7050` (the node's second version; `b7120` is its default); extra args
  `--no-mmap`, `--spec-draft-n-max 8`; budget 10 GiB split 4 + 6 over the two GPUs.
- **`fake-mlx`:** folder `demo-qwen3-8b-mlx-4bit` (4-bit MLX checkpoint); context 16,384; 2 parallel; prompt cache 1.5 GiB;
  default answer length 2,048; KV cache 8-bit; chat template arguments `{"enable_thinking":true}`; remote code on (its
  warning shows, as it does on any model with it on); draft folder `demo-qwen3-0.6b-mlx-4bit` with 4 draft tokens;
  adapter folder `demo-qwen3-8b-lora`; mlx-lm version pinned to `0.30.1` (node default `0.31.2`); extra args
  `--log-level INFO`; budget 9 GiB.
- **`fake-sglang`:** folder `demo-qwen3-8b`; budget 20 GiB; speculative on: `EAGLE3`, depth 4, draft
  `/models/demo-qwen3-8b-eagle3`; image `lmsysorg/sglang:v0.5.4` with a digest; registry login: token name `docker-hub`,
  username `demo-user`; environment `SGLANG_LOG_LEVEL=info`, `NCCL_DEBUG=WARN`; secret `HF_TOKEN=huggingface`; extra
  args `--mem-fraction-static 0.8`, `--chunked-prefill-size 4096`.
- **`fake-nim`:** image `nvcr.io/nim/meta/llama-3.1-8b-instruct:1.8.4` with its digest (the one demo-dgx approves);
  registry login token `ngc`, username `$oauthtoken`; environment `NIM_LOG_LEVEL=INFO`, `NIM_MAX_MODEL_LEN=32768`;
  secret `NGC_API_KEY=ngc`; extra args `--max-model-len 32768`; budget 24 GiB.
- **`fake-tensorfold`:** folder `demo-qwen3-8b`; context 16,384; 4 slots; KV cache `bf16`; budget 18 GiB; speculative on:
  `dflash2` with draft `/models/demo-qwen3-8b-dflash`; image `ghcr.io/demo-org/tensorfold:0.4.1` with a digest; registry
  login token `github`, username `demo-user`; environment `TENSORFOLD_LOG=info`; secret `HF_TOKEN=huggingface`; extra
  args `--log-requests`.
- **`fake-basalt`:** folder `demo-qwen3-8b-basalt`, pack `qwen3-8b.basalt`, container delivery; context 8,192; 4
  requests; KV cache `fp8`; short read 128; image input `cpu`; budget 6 GiB on GPU 1; image
  `ghcr.io/demo-org/basalt:1.2.0` with a digest; registry login token `github`, username `demo-user`; environment
  `BASALT_LOG=info`; secret `HF_TOKEN=huggingface`.

Not filled, and why: vLLM's **Mamba cache mode** (offered for hybrid checkpoints only; the demo checkpoint is a plain
transformer); llama.cpp's **embedding model, pooling and dimensions** (they apply to an embedding GGUF; this one is a
chat model, so turning them on would contradict the header) and its **projector** (Qwen3 has no vision tower); Basalt's
**native executable version** (process delivery only; this one is a container). The image digests are made-up
`sha256:` values; the token names (`ngc`, `github`, `docker-hub`, `huggingface`) are not saved under Access > Tokens,
since only the Tokens page saves one.

What the nodes offer in this state (and only in it):

| Node | Runtimes | How |
|---|---|---|
| `demo-dgx` | vLLM, llama.cpp, SGLang, TensorFold (containers), **NIM** | `Agent:EnableNim` and `Agent:ApprovedImages` (fake-nim's image and digest), a real node's settings, given as environment to its agent |
| `demo-pc` | vLLM, llama.cpp, SGLang, TensorFold, Basalt (containers), **llama.cpp native process** (b7120 default, b7050), `gguf.inspect` | `DevFakeRuntime:ProcessRuntimes:llamacpp`, as environment |
| `demo-mac` (new, port 9449, models ports 18200–18249) | **MLX native process** (0.31.2 default, 0.30.1), `gguf.inspect`, no Docker | `deploy/demo/agent.demo-mac.json` |

The checkpoint folders the editor reads, created in the container under each node's models root:
`demo-pc/models/demo-qwen3-4b-fp8` (config.json, FP8, 4.4 GB sparse weights), `demo-dgx/models/demo-qwen3-8b`
(config.json, bf16, 16.4 GB sparse), `demo-pc/models/demo-qwen3-8b-basalt` (config.json and a 5.2 GB sparse
`qwen3-8b.basalt`), `demo-mac/models/demo-qwen3-8b-mlx-4bit` (config.json with an MLX `quantization` block, 4.6 GB
sparse), `demo-pc/models/demo-qwen3-8b-gguf` (three GGUF headers from `gguf.sh`: Qwen3 8B Q4_K_M and Q8_0, Qwen3 0.6B
Q8_0). Sparse files take no disk. The draft, adapter and extra-checkpoint folders are names only, as on a node that has
not downloaded them.

Seen in the old editor at 1366 dark (screenshots `phase5/demo-<runtime>-settings-1366.png`, full page; `demo-new-1366.png`
is Add model): every page opens without an error callout and without a "this node does not offer" state; the runtime
picker shows the model's runtime selected and names the node's other runtimes; the fit line reads "Fits"; vLLM shows the
two GPUs and tensor parallel 2; llama.cpp shows the GGUF header (qwen3, Q4_K_M, 36 layers, 40,960 trained context, chat
template in the file), the estimate (weights 4.3, KV 2.4, compute 0.3, CUDA 0.9, budget 8.5 GiB, per GPU 3.4 + 5.1),
the per-GPU budgets and the version list; MLX shows the estimate from its folder (4.3 weights + 1.1 KV + 1.5 prompt cache
+ 0.5 overhead = 8.0 GiB) and the version list. Page heights at 1366 (old editor): vLLM 3,888, llama.cpp 4,767, MLX
3,644, SGLang 3,307, NIM 2,430, TensorFold 3,260, Basalt 3,287 px.

What the old editor cannot show from this demo, and why:

- **The GGUF file size** reads 0.0 MiB: the headers carry no tensor data (the estimate uses the tensor shapes, so it is
  right). A real file would need gigabytes.
- **The GGUF variant picks** of Add model come from the Hugging Face repo listing of a download, which the demo cannot
  reach. Settings shows the GGUF file as a field with Read header, as for any existing model.
- **Saved tokens** for registry logins and secrets: no API saves one (see above), so the token selects of the rebuilt
  editor will list none.

## 3. Decisions

- **One change to the agent's development fake runtime, for MLX.** No configuration makes a Linux agent report MLX: only
  a macOS agent with an installed `mlx-lm-server` does (`MlxRuntimeContributor`, registered on macOS only), and the
  master refuses an MLX model on a node that does not report `mlx/process` (`runtime_unavailable`). So the fake runtime
  got one setting, `DevFakeRuntime:ProcessRuntimes` (`llamacpp` or `mlx` → installed versions, the first the default):
  the node then reports those runtimes as native processes with their versions verified, plus `gguf.inspect` with the
  product's own GGUF reader registered, as a native node does. It is Development-only like the rest of the fake runtime
  (`DevFakeRuntime.Configure` refuses to start outside Development or off loopback), it is off unless set, and the fake
  driver still launches containers only, so such a model would be refused if started. Tested by
  `DevFakeProcessRuntimesTests` (parsing, refusals, the report).
- **llama.cpp as a native process on demo-pc, through the same setting.** The container llama.cpp the demo nodes
  already reported has no GGUF reader (`gguf.inspect` is a native node's feature; the real DGX does not have it either),
  so the editor said "cannot read GGUF headers" and showed no estimate, and it has no version list. A native llama.cpp
  on the discrete node is what a Windows PC reports, and shows the header, the estimate, the per-GPU budgets and the
  version pin.
- **NIM by configuration only.** `Agent:EnableNim` with a non-empty `Agent:ApprovedImages` is how a real node offers NIM.
  On demo-dgx the calm models are unaffected: they launch without a digest, which needs no approval on these nodes
  (`AllowTagPulls`).
- **A third node for MLX**, `demo-mac`, with Docker off (`Agent:Docker:Enabled = false`), so it reports MLX alone as a Mac
  does, instead of making the DGX report MLX. It joins with the join-token helper like demo-lab; with it the script
  approves nodes itself, as with `attention`.
- **GGUF headers written by a script, not committed binaries.** `gguf.sh` writes a version 3 header with the qwen3 keys and
  one tensor whose shape carries the parameter count; `DemoRuntimes_GgufHeaders_AreReadByTheAgentsReader` reads its output
  with the product's `GgufReader`.
- **Smaller vLLM checkpoint (Qwen3 4B FP8)**, so its 14 GiB budget fits both of demo-pc's GPUs beside the two Ready
  models there (7 GiB per GPU; GPU 1 has 7.5 GiB free) and the fit line reads "Fits".

## 4. Coverage

This package builds no screen; it makes the per-runtime rows visible in the demo. The rows that need it, from
`_src/cov/25-model-editor.tsv` (row number in the file):

- 13 "RuntimePicker: vLLM always offered; the other runtimes when the node reports them; locked on an existing model":
  shared with parts. My part, the nodes reporting every runtime: met, seen at 1366 dark (vLLM, llama.cpp, SGLang, Basalt,
  TensorFold on demo-pc; vLLM, llama.cpp, SGLang, TensorFold, NIM on demo-dgx; vLLM and MLX on demo-mac).
- 14 "RuntimePicker: hint per runtime (process or container, which node), '<node> also runs …'": shared with parts. My
  part: met, seen at 1366 dark for each of the seven models (process hints on llama.cpp and MLX, container on the rest).
- 18 "GpuPicker: hint describing split mode or tensor parallel per runtime": shared with parts. My part: met, seen
  (`--tensor-parallel-size 2` on fake-vllm, `--split-mode layer --tensor-split 0.4,0.6` on fake-llamacpp, one GPU on
  fake-basalt).
- 45 "Add model · 1 Where: field Runtime (choice of the runtimes the chosen node reports)": shared with new. My part: the
  three nodes report different sets; not pressed through in the browser (read in the code: `RuntimePicker` reads
  `PlacementNode.RuntimeKinds`, which now differ per node).

Every runtime's row of `_work/fields25.tsv` can now be seen with a value in the demo, except those listed as "not filled"
in section 2. No findings row of `_src/findings/25-model-editor.tsv` or `00-cross.tsv` is this package's.

## 5. What the lead must do when integrating

- Add the seven settings routes of section 2 (and their overview routes if wanted) to `tools/ui-check/routes.json` when
  the settings package's rebuild is merged; they exist only with `runtimes` in `DEMO_STATES`. The `routes.json` header
  note names the calm fleet only; add `runtimes` there if you list states.
- **A clip on `/evaluate` with the extra models.** `check.py` on `runtimes` (and on `attention,jobs,library,runtimes`, see
  the run below) finds one problem: the "Every model" card's note on `/evaluate` (`EvaluateSummary.razor:151`, "the
  latest attempt of each kind, also when it failed · not measured yet: …") lists every unmeasured model on one line and is
  cut off once the list is long (11 names here: scroll width 1,738 px in a 1,006 px box). Every other rebuilt route of
  phases 1 to 4 passes with the extra models. This is the phase 3 Evaluate page, not this package's file: the note needs
  to wrap, or the list to be shortened ("… and 7 more"). Not fixed here.
- **The Overview models table scrolls sideways at 1366 in `attention,jobs,library,runtimes`** (`/` and `/monitoring`,
  5 problems in `check.py`: 905 to 923 px of table in an 883 px card, at 1366 dark and light, with and without dialogs).
  Its rows show the served name, which does not wrap; in this combination the model column is set by
  `demo/qwen3-8b-tensorfold` (197 px at min-content; the longest calm name is 169 px) and the state column by
  `Starting 13:38` (128 px, from `attention`). `runtimes` alone passes (checked here; no model is Starting there); `attention` without `runtimes` was not re-run
  here. Served names of
  this length are normal (`meta/llama-3.1-8b-instruct` is NIM's own), so the table needs to let the name cell wrap or
  truncate with a title. This is the phase 1 Overview, not this package's file; not fixed here. I kept the demo's names,
  since shorter ones would hide the problem.
- The calm fleet and the other states are unchanged: the agents get no setting and no model or node is added without
  `runtimes` (section 1; `DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState` and the calm demo run below).

### Checks run

- `DEMO_STATES=runtimes`, image built from this branch, port 8093: `check.py --no-others` on the 42 rebuilt routes:
  1 problem (the `/evaluate` clip above); `contrast.py --no-others`: 6,184 text nodes in two themes, 0 under the floor.
- `DEMO_STATES=attention,jobs,library,runtimes`: 15 models, 6 nodes, every runtimes model Stopped. `check.py`: 6
  problems (the `/evaluate` clip and the Overview table above); `contrast.py`: 13,418 text nodes, 0 under the floor. The
  SGLang and NIM screenshots were taken in this state (the job banner of `jobs` shows on them).
- Calm demo (no `DEMO_STATES`), same image: nodes demo-dgx and demo-pc only, the 4 calm models; `check.py`: 0 problems on
  the 42 rebuilt routes; `contrast.py`: 5,492 text nodes, 0 under the floor; `keys.py`: 186 of 186 checks passed.
- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests`: 6,648 tests, 6,635 passed, 13 skipped, 0 failed (8 of them new: 6 in `DevFakeProcessRuntimesTests`, 2 in `DeployArtifactsTests.Runtimes`).
- Container `mirbadllm-p5-demo` stopped at the end; port 8090 was not touched.

## demo2: `attention` with `runtimes` starts

**State: done.** `DEMO_STATES=attention,runtimes` stopped at the `attention` joins with "join failed (RateLimited): Too
many enroll attempts from this address". Every demo node enrolls once on the master's enroll listener, all from
127.0.0.1: demo-dgx from its bootstrap bundle, demo-pc and the joiners with `join`. The product allows
`EnrollmentOptions.RateLimitPermits` (5) attempts per address in a fixed one-minute window. `attention` and `runtimes`
together enroll 6 nodes, and with no benchmark runs between them all 6 fall in one window. With `jobs` or `library`
the runs sit between the `runtimes` join and the `attention` joins, so that combination worked already.

What changed (`deploy/demo/demo.sh` only): when more than 5 nodes enroll (`${#JOINERS[@]} + 2`), the script adds
`MirbadLLM__Enrollment__RateLimitPermits=<that count>` to the master's settings. Both master starts (the first one and
the restart of `attention`/`password`) take the same `settings` array. Fewer nodes add nothing, so the calm demo and
every combination of 5 nodes or fewer (`attention`, `runtimes`, `takeover`, ...) run the product's own limit. The
product's code and its default (5 a minute) are unchanged; the setting exists only in this script's environment.

Read in the code: `EnrollmentOptions.SectionName` is `MirbadLLM:Enrollment`, bound in `AddMirbadLLMEnrollment` from the
master's configuration (`WebApplication.CreateBuilder`, so environment variables with `__` bind as the other
`MirbadLLM__Enrollment__*` settings of `start_master` do). `EnrollRateLimiter` is a singleton that reads
`RateLimitPermits` once, when it is created, so the value must be there when the process starts: it is, as an
environment variable of the master's process. `/enroll/rekey` shares the same budget; the demo makes no rekey calls.

Tests (`DeployArtifactsTests.Release.cs`): the calm demo test checks the master's settings keep the product's limit;
`DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState` checks the script's line raises it only above the
product's default, that the setting it names binds to `EnrollmentOptions.RateLimitPermits` through configuration, that
the states together enroll more nodes than the default, and that both master starts take the settings.

### Checks run (demo2)

- The script's line run in bash for each joiner set: none, `attention`, `runtimes` add nothing; `attention,runtimes`
  adds 6; `attention,takeover,runtimes` adds 7.
- `DEMO_STATES=attention,runtimes`, image built from this branch, port 8093: healthy. The master's environment has
  `MirbadLLM__Enrollment__RateLimitPermits=6`; no log has "Too many" or "RateLimited". Nodes: demo-dgx, demo-pc,
  demo-mac, demo-lab, demo-old approved, demo-new pending approval (demo-away belongs to `takeover`, not run). 15
  models: the 4 calm ones Ready, the 7 `fake-<runtime>` Stopped, fake-reasoner Starting, fake-vision Failed, fake-embed
  and fake-archive Stopped.
- `DEMO_STATES=attention,jobs,library,runtimes`: healthy, the same 6 nodes and 15 models, limit 6.
- `check.py --only models/fake-vision/settings,models/fake-vllm/settings --no-others` in both: the pages render; one
  problem each, "wide" at 400 px (405 and 442 px: the Runtime field's hint "demo-dgx also runs llama.cpp, ..." and a
  stamp). That is the model settings page, not the demo; left for the packages that rebuild it.
- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests`: 6,729 tests,
  6,716 passed, 13 skipped, 0 failed.
- Not run here: the calm demo in a container (the line adds nothing there, checked in bash and by the test), `contrast.py`
  and `keys.py` (no page changed).

What the lead must know: `attention,runtimes` now starts on its own; nothing else to integrate. A new state that adds
a joining node raises the count by itself.
