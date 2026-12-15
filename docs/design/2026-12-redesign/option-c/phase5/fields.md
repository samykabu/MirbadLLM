# Phase 5: every field of the model editor (first form)

Written by the parity package. One line per row of `_work/fields25.tsv` (197 rows, Settings) and
`_work/fields25-new.tsv` (48 rows, Add model with vLLM), numbered as in those files (the new-model rows carry an `N`).
Then the fields the editor has today that neither file names, and the settings that are saved but have no field.

"Today" is the old editor at commit `111c4a0` (branch `redesign/c-phase5-parity`). Paths are under
`src/MirbadLLM.Web/Components/`. The two columns "Rebuilt place" and "Checked" are empty: waves 2 and 3 fill them in.

Parity tests, all in `tests/MirbadLLM.UnitTests/Web/ModelEditorSaveParityTests.cs`:

- `S(<runtime>)`: `Settings_EveryFieldGetsANewValue_SavesWhatTheOldEditorSaved`, fixture `settings-<runtime>.json`.
- `U(<runtime>)`: `Settings_SaveWithoutAChange_WritesTheSeededDefinitionBack` (the field's stored value comes back).
- `N(<runtime>)`: `AddModel_FromAFolder_WithEveryInput_SavesWhatTheOldEditorSaved`, fixture `new-<runtime>.json`.
- `N-dl`: `AddModel_Vllm_FromADownload_SavesWhatTheOldEditorSaved`, fixture `new-vllm-download.json`.
- `N-gguf`: `AddModel_LlamaCpp_FromAGgufRepoVariantAndProjector_SavesWhatTheOldEditorSaved`, fixture
  `new-llamacpp-download.json`.
- `N-recipe`: `AddModel_Vllm_FromARecipeFile_SavesWhatTheOldEditorSaved`, fixture `new-vllm-recipe.json`.

Runtime keys: vllm, llamacpp, mlx, sglang, nim, tensorfold, basalt. Every Settings row of a runtime is also given a
new value by `N(<runtime>)` when the wizard shows it.

Rows that do not match the editor today:

- Rows 121, 138, 166, 192 "Registry login: saved token": the design draws a select of saved tokens. Today the field
  is free text (`field-registry-token`) holding a token name.
- Row 187 "KV cache type" for Basalt: listed as text, and it is text today. TensorFold's (row 158) is a select.
- Row 37 "GPUs on node-b" exists for every runtime with separate GPUs, not only llama.cpp (see the extra fields).
- Settings has no tabs today: the "Tab / card" column is the design's. Settings is one long form.

## Settings (`fields25.tsv`, rows 1 to 197)

| # | Runtime | Tab / card (design) | Field | Control and `data-testid` today | Source today | Parity test | Rebuilt place | Checked | Note |
|---|---|---|---|---|---|---|---|---|---|
| 1 | vLLM | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(vllm), U(vllm) |  |  |  |
| 2 | vLLM | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(vllm), U(vllm) |  |  |  |
| 3 | vLLM | Where and what / Identity and tags | Reasoning effort | select `field-reasoning-effort` | Pages/ModelEditor.razor:511 | S(vllm), U(vllm) |  |  |  |
| 4 | vLLM | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(vllm), U(vllm) |  |  |  |
| 5 | vLLM | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(vllm), U(vllm) |  |  |  |
| 6 | vLLM | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(vllm), U(vllm) |  |  | `tag-add-suggested` is not pressed by the tests |
| 7 | vLLM | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(vllm), U(vllm) |  |  |  |
| 8 | vLLM | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(vllm), U(vllm) |  |  |  |
| 9 | vLLM | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(vllm), U(vllm) |  |  |  |
| 10 | vLLM | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(vllm), U(vllm) |  |  |  |
| 11 | vLLM | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(vllm), U(vllm) |  |  |  |
| 12 | vLLM | How it runs / Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:896 | S(vllm), U(vllm) |  |  |  |
| 13 | vLLM | How it runs / Memory and context | Context per request | select `field-max-model-len` + number `field-max-model-len-custom` | Pages/ModelEditor.razor:949, :959 | S(vllm), U(vllm) |  |  |  |
| 14 | vLLM | How it runs / Memory and context | Concurrent requests | select `field-max-num-seqs` + number `field-max-num-seqs-custom` | Pages/ModelEditor.razor:966, :976 | S(vllm), U(vllm) |  |  |  |
| 15 | vLLM | How it runs / Memory and context | Max batched tokens | select `field-max-num-batched-tokens` | Pages/ModelEditor.razor:983 | S(vllm), U(vllm) |  |  |  |
| 16 | vLLM | How it runs / Memory and context | KV cache type | select `field-kv-cache-dtype` | Pages/ModelEditor.razor:993 | S(vllm), U(vllm) |  |  |  |
| 17 | vLLM | How it runs / Memory and context | Quantization | select `field-quantization` | Pages/ModelEditor.razor:1009 | S(vllm), U(vllm) |  |  |  |
| 18 | vLLM | How it runs / Parsers | Tool call parser | select `field-tool-call-parser` | Pages/ModelEditor.razor:1032 | S(vllm), U(vllm) |  |  |  |
| 19 | vLLM | How it runs / Parsers | Reasoning parser | select `field-reasoning-parser` | Pages/ModelEditor.razor:1042 | S(vllm), U(vllm) |  |  |  |
| 20 | vLLM | How it runs / Performance | CUDA graph mode | select `field-cuda-graph-mode` | Pages/ModelEditor.razor:1061 | S(vllm), U(vllm) |  |  |  |
| 21 | vLLM | How it runs / Performance | Prefix caching | select `field-prefix-caching` | Pages/ModelEditor.razor:1075 | S(vllm), U(vllm) |  |  |  |
| 22 | vLLM | How it runs / Performance | Async scheduling | select `field-async-scheduling` | Pages/ModelEditor.razor:1083 | S(vllm), U(vllm) |  |  |  |
| 23 | vLLM | How it runs / Performance | Mamba cache mode | select `field-mamba-cache-mode` | Pages/ModelEditor.razor:1093 | S(vllm), U(vllm) |  |  | shown only for a hybrid checkpoint or a stored mode |
| 24 | vLLM | How it runs / Performance | Other compilation-config keys | text `field-compilation-config` | Pages/ModelEditor.razor:1104 | S(vllm), U(vllm) |  |  |  |
| 25 | vLLM | How it runs / Speculative decoding | Speculative decoding | switch `field-speculative-enabled` | Pages/ModelEditor.razor:1111 | S(vllm), U(vllm) |  |  |  |
| 26 | vLLM | How it runs / Speculative decoding | Method | select `field-speculative-method` | Pages/ModelEditor.razor:1121 | S(vllm), U(vllm) |  |  |  |
| 27 | vLLM | How it runs / Speculative decoding | Speculative tokens | number `field-speculative-num-tokens` | Pages/ModelEditor.razor:1140 | S(vllm), U(vllm) |  |  |  |
| 28 | vLLM | How it runs / Speculative decoding | Draft model path | text `field-speculative-draft-model` | Pages/ModelEditor.razor:1146 | S(vllm), U(vllm) |  |  |  |
| 29 | vLLM | How it runs / Speculative decoding | Advanced speculative keys | text `field-speculative-extra` | Pages/ModelEditor.razor:1151 | S(vllm), U(vllm) |  |  |  |
| 30 | vLLM | Server and lifecycle / Server and image | Image | select `field-image` | Pages/ModelEditor.razor:1182 | S(vllm), U(vllm) |  |  | changing the image clears a digest equal to the stored one |
| 31 | vLLM | Server and lifecycle / Server and image | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:1194 | S(vllm), U(vllm) |  |  |  |
| 32 | vLLM | Server and lifecycle / Server and image | Extra args | textarea `field-extra-args` | Pages/ModelEditor.razor:1209 | S(vllm), U(vllm) |  |  |  |
| 33 | vLLM | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:1243 | S(vllm), U(vllm) |  |  |  |
| 34 | vLLM | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(vllm), U(vllm) |  |  |  |
| 35 | vLLM | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(vllm), U(vllm) |  |  |  |
| 36 | vLLM | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(vllm), U(vllm) |  |  |  |
| 37 | llama.cpp | Where and what / Placement | GPUs on node-b | checkbox `placement-gpus-check-<uuid>` | ModelEditor/GpuPicker.razor:26 (in ModelEditor/PlacementSection.razor:119) | S(llamacpp), U(llamacpp) |  |  |  |
| 38 | llama.cpp | Where and what / Placement | Per-GPU budgets | number `placement-gpus-budget-<slot>` | ModelEditor/GpuPicker.razor:70 | S(llamacpp), U(llamacpp) |  |  |  |
| 39 | llama.cpp | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(llamacpp), U(llamacpp) |  |  |  |
| 40 | llama.cpp | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(llamacpp), U(llamacpp) |  |  |  |
| 41 | llama.cpp | Where and what / Identity and tags | Reasoning effort | select `field-reasoning-effort` | Pages/ModelEditor.razor:511 | S(llamacpp), U(llamacpp) |  |  |  |
| 42 | llama.cpp | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(llamacpp), U(llamacpp) |  |  |  |
| 43 | llama.cpp | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(llamacpp), U(llamacpp) |  |  |  |
| 44 | llama.cpp | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(llamacpp), U(llamacpp) |  |  | `tag-add-suggested` is not pressed by the tests |
| 45 | llama.cpp | Where and what / Source | GGUF file | select or text `field-gguf-file` + `gguf-read-button` | ModelEditor/GgufPicker.razor:88, :102 | S(llamacpp), U(llamacpp) |  |  | Settings types a new file name; `gguf-read-button` is not pressed (no agent in the tests) |
| 46 | llama.cpp | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(llamacpp), U(llamacpp) |  |  |  |
| 47 | llama.cpp | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(llamacpp), U(llamacpp) |  |  |  |
| 48 | llama.cpp | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(llamacpp), U(llamacpp) |  |  |  |
| 49 | llama.cpp | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(llamacpp), U(llamacpp) |  |  |  |
| 50 | llama.cpp | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(llamacpp), U(llamacpp) |  |  |  |
| 51 | llama.cpp | How it runs / Memory and context | Memory budget | number `field-memory-budget` + `use-estimate` | ModelEditor/LlamaCppSection.razor:195, :204 | S(llamacpp), U(llamacpp) |  |  | `use-estimate` is not pressed |
| 52 | llama.cpp | How it runs / Memory and context | Context per request | number `field-llama-context` | ModelEditor/LlamaCppSection.razor:19 | S(llamacpp), U(llamacpp) |  |  |  |
| 53 | llama.cpp | How it runs / Memory and context | Concurrent requests | number `field-llama-parallel` | ModelEditor/LlamaCppSection.razor:28 | S(llamacpp), U(llamacpp) |  |  |  |
| 54 | llama.cpp | How it runs / Memory and context | GPU layers | number `field-llama-gpu-layers` | ModelEditor/LlamaCppSection.razor:33 | S(llamacpp), U(llamacpp) |  |  |  |
| 55 | llama.cpp | How it runs / Memory and context | KV cache type · keys | select `field-llama-ctk` | ModelEditor/LlamaCppSection.razor:61 | S(llamacpp), U(llamacpp) |  |  |  |
| 56 | llama.cpp | How it runs / Memory and context | KV cache type · values | select `field-llama-ctv` | ModelEditor/LlamaCppSection.razor:71 | S(llamacpp), U(llamacpp) |  |  |  |
| 57 | llama.cpp | How it runs / llama.cpp tuning | Flash attention | select `field-llama-flash` | ModelEditor/LlamaCppSection.razor:53 | S(llamacpp), U(llamacpp) |  |  |  |
| 58 | llama.cpp | How it runs / llama.cpp tuning | Threads | number `field-llama-threads` | ModelEditor/LlamaCppSection.razor:111 | S(llamacpp), U(llamacpp) |  |  |  |
| 59 | llama.cpp | How it runs / llama.cpp tuning | Batch | number `field-llama-batch` | ModelEditor/LlamaCppSection.razor:81 | S(llamacpp), U(llamacpp) |  |  |  |
| 60 | llama.cpp | How it runs / llama.cpp tuning | Micro-batch | number `field-llama-ubatch` | ModelEditor/LlamaCppSection.razor:91 | S(llamacpp), U(llamacpp) |  |  |  |
| 61 | llama.cpp | How it runs / llama.cpp tuning | Draft model | text `field-llama-draft` | ModelEditor/LlamaCppSection.razor:292 | S(llamacpp), U(llamacpp) |  |  |  |
| 62 | llama.cpp | How it runs / llama.cpp tuning | Model kind | switch `field-llama-embedding` | ModelEditor/LlamaCppSection.razor:119 | S(llamacpp), U(llamacpp) |  |  | embedding on; Batch is then disabled, yet the value typed before stays saved (BatchSize 1024 in settings-llamacpp.json) |
| 63 | llama.cpp | How it runs / llama.cpp tuning | Chat template | select `field-llama-template` + text `field-llama-template-name` / `field-llama-template-file` | ModelEditor/LlamaCppSection.razor:154, :162, :167 | S(llamacpp), U(llamacpp) |  |  | the tests pick builtin + a name; the file-name input is not driven |
| 64 | llama.cpp | How it runs / llama.cpp tuning | Reasoning | select `field-llama-reasoning` | ModelEditor/LlamaCppSection.razor:177 | S(llamacpp), U(llamacpp) |  |  |  |
| 65 | llama.cpp | How it runs / llama.cpp tuning | Pooling | select `field-llama-pooling` | ModelEditor/LlamaCppSection.razor:130 | S(llamacpp), U(llamacpp) |  |  |  |
| 66 | llama.cpp | How it runs / llama.cpp tuning | Dimensions | switch `field-llama-dimensions` | ModelEditor/LlamaCppSection.razor:142 | S(llamacpp), U(llamacpp) |  |  |  |
| 67 | llama.cpp | Server and lifecycle / Server and image | llama.cpp version | select `field-llama-version` | ModelEditor/LlamaCppSection.razor:273 | S(llamacpp), U(llamacpp) |  |  |  |
| 68 | llama.cpp | Server and lifecycle / Server and image | Extra args | textarea `field-llama-extra-args` | ModelEditor/LlamaCppSection.razor:297 | S(llamacpp), U(llamacpp) |  |  |  |
| 69 | llama.cpp | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-llama-autostart` | ModelEditor/LlamaCppSection.razor:324 | S(llamacpp), U(llamacpp) |  |  |  |
| 70 | llama.cpp | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(llamacpp), U(llamacpp) |  |  |  |
| 71 | llama.cpp | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(llamacpp), U(llamacpp) |  |  |  |
| 72 | llama.cpp | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(llamacpp), U(llamacpp) |  |  |  |
| 73 | MLX | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(mlx), U(mlx) |  |  |  |
| 74 | MLX | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(mlx), U(mlx) |  |  |  |
| 75 | MLX | Where and what / Identity and tags | Reasoning effort | select `field-reasoning-effort` | Pages/ModelEditor.razor:511 | S(mlx), U(mlx) |  |  |  |
| 76 | MLX | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(mlx), U(mlx) |  |  |  |
| 77 | MLX | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(mlx), U(mlx) |  |  |  |
| 78 | MLX | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(mlx), U(mlx) |  |  | `tag-add-suggested` is not pressed by the tests |
| 79 | MLX | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(mlx), U(mlx) |  |  |  |
| 80 | MLX | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(mlx), U(mlx) |  |  |  |
| 81 | MLX | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(mlx), U(mlx) |  |  |  |
| 82 | MLX | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(mlx), U(mlx) |  |  |  |
| 83 | MLX | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(mlx), U(mlx) |  |  |  |
| 84 | MLX | How it runs / Memory and context | Memory budget | number `field-memory-budget` + `mlx-use-estimate` | ModelEditor/MlxSection.razor:113, :122 | S(mlx), U(mlx) |  |  | `mlx-use-estimate` is not pressed |
| 85 | MLX | How it runs / Memory and context | Context per request | number `mlx-context` | ModelEditor/MlxSection.razor:19 | S(mlx), U(mlx) |  |  |  |
| 86 | MLX | How it runs / Memory and context | Concurrent requests | number `mlx-parallel` | ModelEditor/MlxSection.razor:28 | S(mlx), U(mlx) |  |  |  |
| 87 | MLX | How it runs / Memory and context | KV cache type | select `mlx-kv-bits` | ModelEditor/MlxSection.razor:43 | S(mlx), U(mlx) |  |  |  |
| 88 | MLX | How it runs / Memory and context | Prompt cache | number `mlx-prompt-cache` | ModelEditor/MlxSection.razor:33 | S(mlx), U(mlx) |  |  |  |
| 89 | MLX | How it runs / Memory and context | Default answer length | number `mlx-max-tokens` | ModelEditor/MlxSection.razor:38 | S(mlx), U(mlx) |  |  |  |
| 90 | MLX | How it runs / MLX tuning | Chat template arguments | text `mlx-chat-template-args` | ModelEditor/MlxSection.razor:55 | S(mlx), U(mlx) |  |  |  |
| 91 | MLX | How it runs / MLX tuning | Remote code | switch `mlx-trust-remote-code` | ModelEditor/MlxSection.razor:68 | S(mlx), U(mlx) |  |  |  |
| 92 | MLX | How it runs / MLX tuning | Adapter folder | text `mlx-adapter` | ModelEditor/MlxSection.razor:99 | S(mlx), U(mlx) |  |  |  |
| 93 | MLX | How it runs / MLX tuning | Speculative: draft folder | text `mlx-draft-model` | ModelEditor/MlxSection.razor:88 | S(mlx), U(mlx) |  |  |  |
| 94 | MLX | How it runs / MLX tuning | Draft tokens | number `mlx-draft-tokens` | ModelEditor/MlxSection.razor:93 | S(mlx), U(mlx) |  |  |  |
| 95 | MLX | Server and lifecycle / Server and image | mlx-lm version | select `mlx-version` | ModelEditor/MlxSection.razor:167 | S(mlx), U(mlx) |  |  |  |
| 96 | MLX | Server and lifecycle / Server and image | Extra args | textarea `mlx-extra-args` | ModelEditor/MlxSection.razor:186 | S(mlx), U(mlx) |  |  |  |
| 97 | MLX | Server and lifecycle / Start and stop | With MirbadLLM | switch `mlx-autostart` | ModelEditor/MlxSection.razor:210 | S(mlx), U(mlx) |  |  |  |
| 98 | MLX | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(mlx), U(mlx) |  |  |  |
| 99 | MLX | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(mlx), U(mlx) |  |  |  |
| 100 | MLX | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(mlx), U(mlx) |  |  |  |
| 101 | SGLang | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(sglang), U(sglang) |  |  |  |
| 102 | SGLang | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(sglang), U(sglang) |  |  |  |
| 103 | SGLang | Where and what / Identity and tags | Reasoning effort | select `field-reasoning-effort` | Pages/ModelEditor.razor:511 | S(sglang), U(sglang) |  |  |  |
| 104 | SGLang | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(sglang), U(sglang) |  |  |  |
| 105 | SGLang | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(sglang), U(sglang) |  |  |  |
| 106 | SGLang | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(sglang), U(sglang) |  |  | `tag-add-suggested` is not pressed by the tests |
| 107 | SGLang | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(sglang), U(sglang) |  |  |  |
| 108 | SGLang | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(sglang), U(sglang) |  |  |  |
| 109 | SGLang | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(sglang), U(sglang) |  |  |  |
| 110 | SGLang | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(sglang), U(sglang) |  |  |  |
| 111 | SGLang | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(sglang), U(sglang) |  |  |  |
| 112 | SGLang | How it runs / Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:757 | S(sglang), U(sglang) |  |  |  |
| 113 | SGLang | How it runs / Environment | Environment variables | textarea `field-container-env` | Pages/ModelEditor.razor:773 | S(sglang), U(sglang) |  |  |  |
| 114 | SGLang | How it runs / Environment | Secret variables | textarea `field-container-secret-env` | Pages/ModelEditor.razor:774 | S(sglang), U(sglang) |  |  |  |
| 115 | SGLang | How it runs / Speculative decoding | Speculative decoding | switch `field-speculative-enabled` | Pages/ModelEditor.razor:838 | S(sglang), U(sglang) |  |  |  |
| 116 | SGLang | How it runs / Speculative decoding | Algorithm | select `field-speculative-method` | Pages/ModelEditor.razor:848 | S(sglang), U(sglang) |  |  |  |
| 117 | SGLang | How it runs / Speculative decoding | Draft depth | number `field-speculative-num-tokens` | Pages/ModelEditor.razor:864 | S(sglang), U(sglang) |  |  |  |
| 118 | SGLang | How it runs / Speculative decoding | Draft model path | text `field-speculative-draft-model` | Pages/ModelEditor.razor:871 | S(sglang), U(sglang) |  |  |  |
| 119 | SGLang | Server and lifecycle / Server and image | Image | text `field-image` (suggestions `field-image-suggestions`) | Pages/ModelEditor.razor:760-761 | S(sglang), U(sglang) |  |  |  |
| 120 | SGLang | Server and lifecycle / Server and image | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:768 | S(sglang), U(sglang) |  |  |  |
| 121 | SGLang | Server and lifecycle / Server and image | Registry login: saved token | text `field-registry-token` (free text today, not a select) | Pages/ModelEditor.razor:775 | S(sglang), U(sglang) |  |  | the design draws a select of saved tokens; today it is free text |
| 122 | SGLang | Server and lifecycle / Server and image | Registry login: username | text `field-registry-username` | Pages/ModelEditor.razor:776 | S(sglang), U(sglang) |  |  |  |
| 123 | SGLang | Server and lifecycle / Server and image | Extra args | textarea `field-extra-args` | Pages/ModelEditor.razor:771 | S(sglang), U(sglang) |  |  |  |
| 124 | SGLang | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:882 | S(sglang), U(sglang) |  |  |  |
| 125 | SGLang | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(sglang), U(sglang) |  |  |  |
| 126 | SGLang | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(sglang), U(sglang) |  |  |  |
| 127 | SGLang | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(sglang), U(sglang) |  |  |  |
| 128 | NIM | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(nim), U(nim) |  |  |  |
| 129 | NIM | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(nim), U(nim) |  |  |  |
| 130 | NIM | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(nim), U(nim) |  |  |  |
| 131 | NIM | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(nim), U(nim) |  |  |  |
| 132 | NIM | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(nim), U(nim) |  |  | `tag-add-suggested` is not pressed by the tests |
| 133 | NIM | How it runs / Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:757 | S(nim), U(nim) |  |  |  |
| 134 | NIM | How it runs / Environment | Environment variables | textarea `field-container-env` | Pages/ModelEditor.razor:773 | S(nim), U(nim) |  |  |  |
| 135 | NIM | How it runs / Environment | Secret variables | textarea `field-container-secret-env` | Pages/ModelEditor.razor:774 | S(nim), U(nim) |  |  |  |
| 136 | NIM | Server and lifecycle / Server and image | Image | text `field-image` (suggestions `field-image-suggestions`) | Pages/ModelEditor.razor:760-761 | S(nim), U(nim) |  |  |  |
| 137 | NIM | Server and lifecycle / Server and image | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:768 | S(nim), U(nim) |  |  |  |
| 138 | NIM | Server and lifecycle / Server and image | Registry login: saved token | text `field-registry-token` (free text today, not a select) | Pages/ModelEditor.razor:775 | S(nim), U(nim) |  |  | the design draws a select of saved tokens; today it is free text |
| 139 | NIM | Server and lifecycle / Server and image | Registry login: username | text `field-registry-username` | Pages/ModelEditor.razor:776 | S(nim), U(nim) |  |  |  |
| 140 | NIM | Server and lifecycle / Server and image | Extra args | textarea `field-extra-args` | Pages/ModelEditor.razor:771 | S(nim), U(nim) |  |  |  |
| 141 | NIM | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:882 | S(nim), U(nim) |  |  |  |
| 142 | NIM | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(nim), U(nim) |  |  |  |
| 143 | NIM | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(nim), U(nim) |  |  |  |
| 144 | NIM | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(nim), U(nim) |  |  |  |
| 145 | TensorFold | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(tensorfold), U(tensorfold) |  |  |  |
| 146 | TensorFold | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(tensorfold), U(tensorfold) |  |  |  |
| 147 | TensorFold | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(tensorfold), U(tensorfold) |  |  |  |
| 148 | TensorFold | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(tensorfold), U(tensorfold) |  |  |  |
| 149 | TensorFold | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(tensorfold), U(tensorfold) |  |  | `tag-add-suggested` is not pressed by the tests |
| 150 | TensorFold | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(tensorfold), U(tensorfold) |  |  |  |
| 151 | TensorFold | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(tensorfold), U(tensorfold) |  |  |  |
| 152 | TensorFold | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(tensorfold), U(tensorfold) |  |  |  |
| 153 | TensorFold | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(tensorfold), U(tensorfold) |  |  |  |
| 154 | TensorFold | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(tensorfold), U(tensorfold) |  |  |  |
| 155 | TensorFold | How it runs / Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:757 | S(tensorfold), U(tensorfold) |  |  |  |
| 156 | TensorFold | How it runs / Memory and context | Context per request | number `field-tensorfold-context` | Pages/ModelEditor.razor:815 | S(tensorfold), U(tensorfold) |  |  |  |
| 157 | TensorFold | How it runs / Memory and context | Concurrent requests | number `field-tensorfold-slots` | Pages/ModelEditor.razor:820 | S(tensorfold), U(tensorfold) |  |  |  |
| 158 | TensorFold | How it runs / Memory and context | KV cache type | select `field-tensorfold-kv` | Pages/ModelEditor.razor:825 | S(tensorfold), U(tensorfold) |  |  |  |
| 159 | TensorFold | How it runs / Environment | Environment variables | textarea `field-container-env` | Pages/ModelEditor.razor:773 | S(tensorfold), U(tensorfold) |  |  |  |
| 160 | TensorFold | How it runs / Environment | Secret variables | textarea `field-container-secret-env` | Pages/ModelEditor.razor:774 | S(tensorfold), U(tensorfold) |  |  |  |
| 161 | TensorFold | How it runs / Speculative decoding | Speculative decoding | switch `field-speculative-enabled` | Pages/ModelEditor.razor:838 | S(tensorfold), U(tensorfold) |  |  | TensorFold saves no speculative token count (always 0) |
| 162 | TensorFold | How it runs / Speculative decoding | Algorithm | select `field-speculative-method` | Pages/ModelEditor.razor:848 | S(tensorfold), U(tensorfold) |  |  | dflash2; with dspark the draft path is hidden and not saved |
| 163 | TensorFold | How it runs / Speculative decoding | Draft model path | text `field-speculative-draft-model` | Pages/ModelEditor.razor:871 | S(tensorfold), U(tensorfold) |  |  |  |
| 164 | TensorFold | Server and lifecycle / Server and image | Image | text `field-image` (suggestions `field-image-suggestions`) | Pages/ModelEditor.razor:760-761 | S(tensorfold), U(tensorfold) |  |  |  |
| 165 | TensorFold | Server and lifecycle / Server and image | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:768 | S(tensorfold), U(tensorfold) |  |  |  |
| 166 | TensorFold | Server and lifecycle / Server and image | Registry login: saved token | text `field-registry-token` (free text today, not a select) | Pages/ModelEditor.razor:775 | S(tensorfold), U(tensorfold) |  |  | the design draws a select of saved tokens; today it is free text |
| 167 | TensorFold | Server and lifecycle / Server and image | Registry login: username | text `field-registry-username` | Pages/ModelEditor.razor:776 | S(tensorfold), U(tensorfold) |  |  |  |
| 168 | TensorFold | Server and lifecycle / Server and image | Extra args | textarea `field-extra-args` | Pages/ModelEditor.razor:771 | S(tensorfold), U(tensorfold) |  |  |  |
| 169 | TensorFold | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:882 | S(tensorfold), U(tensorfold) |  |  |  |
| 170 | TensorFold | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(tensorfold), U(tensorfold) |  |  |  |
| 171 | TensorFold | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(tensorfold), U(tensorfold) |  |  |  |
| 172 | TensorFold | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(tensorfold), U(tensorfold) |  |  |  |
| 173 | Basalt | Where and what / Placement | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | S(basalt), U(basalt) |  |  |  |
| 174 | Basalt | Where and what / Identity and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | S(basalt), U(basalt) |  |  |  |
| 175 | Basalt | Where and what / Identity and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | S(basalt), U(basalt) |  |  |  |
| 176 | Basalt | Where and what / Identity and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | S(basalt), U(basalt) |  |  |  |
| 177 | Basalt | Where and what / Identity and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | S(basalt), U(basalt) |  |  | `tag-add-suggested` is not pressed by the tests |
| 178 | Basalt | Where and what / Source | Repo id | text `field-source-repo` | Pages/ModelEditor.razor:633 | S(basalt), U(basalt) |  |  |  |
| 179 | Basalt | Where and what / Source | Revision | text `field-source-revision` | Pages/ModelEditor.razor:641 | S(basalt), U(basalt) |  |  |  |
| 180 | Basalt | Where and what / Source | Allow patterns | text `field-source-patterns` | Pages/ModelEditor.razor:646 | S(basalt), U(basalt) |  |  |  |
| 181 | Basalt | Where and what / Source | Model path | text `field-model-path` | Pages/ModelEditor.razor:544 | S(basalt), U(basalt) |  |  |  |
| 182 | Basalt | Where and what / Source | Pack filename | text `field-basalt-pack` | Pages/ModelEditor.razor:783 | S(basalt), U(basalt) |  |  |  |
| 183 | Basalt | Where and what / Source | Extra checkpoints | rows `extra-source-{repo,folder,revision,patterns}-<n>`, `remove-extra-source-<n>`; `add-extra-source` | Pages/ModelEditor.razor:660-692 | S(basalt), U(basalt) |  |  |  |
| 184 | Basalt | How it runs / Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:757 | S(basalt), U(basalt) |  |  |  |
| 185 | Basalt | How it runs / Memory and context | Context per request | number `field-basalt-context` | Pages/ModelEditor.razor:787 | S(basalt), U(basalt) |  |  |  |
| 186 | Basalt | How it runs / Memory and context | Concurrent requests | number `field-basalt-slots` | Pages/ModelEditor.razor:791 | S(basalt), U(basalt) |  |  |  |
| 187 | Basalt | How it runs / Memory and context | KV cache type | text `field-basalt-kv` | Pages/ModelEditor.razor:795 | S(basalt), U(basalt) |  |  |  |
| 188 | Basalt | How it runs / Environment | Environment variables | textarea `field-container-env` | Pages/ModelEditor.razor:773 | S(basalt), U(basalt) |  |  |  |
| 189 | Basalt | How it runs / Environment | Secret variables | textarea `field-container-secret-env` | Pages/ModelEditor.razor:774 | S(basalt), U(basalt) |  |  |  |
| 190 | Basalt | Server and lifecycle / Server and image | Image | text `field-image` (suggestions `field-image-suggestions`) | Pages/ModelEditor.razor:760-761 | S(basalt), U(basalt) |  |  |  |
| 191 | Basalt | Server and lifecycle / Server and image | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:768 | S(basalt), U(basalt) |  |  |  |
| 192 | Basalt | Server and lifecycle / Server and image | Registry login: saved token | text `field-registry-token` (free text today, not a select) | Pages/ModelEditor.razor:775 | S(basalt), U(basalt) |  |  | the design draws a select of saved tokens; today it is free text |
| 193 | Basalt | Server and lifecycle / Server and image | Registry login: username | text `field-registry-username` | Pages/ModelEditor.razor:776 | S(basalt), U(basalt) |  |  |  |
| 194 | Basalt | Server and lifecycle / Start and stop | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:882 | S(basalt), U(basalt) |  |  |  |
| 195 | Basalt | Server and lifecycle / Start and stop | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | S(basalt), U(basalt) |  |  |  |
| 196 | Basalt | Server and lifecycle / Start and stop | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | S(basalt), U(basalt) |  |  |  |
| 197 | Basalt | Server and lifecycle / Start and stop | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | S(basalt), U(basalt) |  |  |  |

## Add model (`fields25-new.tsv`, rows N1 to N48)

| # | Runtime | Tab / card (design) | Field | Control and `data-testid` today | Source today | Parity test | Rebuilt place | Checked | Note |
|---|---|---|---|---|---|---|---|---|---|
| N1 | Add model (vLLM) | Add model / 1 Where | Node | select `field-node` (options `node-option-<id>`) | ModelEditor/PlacementSection.razor:18, :24 | N(all), N-dl, N-gguf, N-recipe |  |  |  |
| N2 | Add model (vLLM) | Add model / 1 Where | Runtime | radios `placement-runtime-<vllm\|llamacpp\|mlx\|sglang\|nim\|tensorfold\|basalt>` | ModelEditor/RuntimePicker.razor:59-107 | N(all but vllm), N-gguf |  |  | vLLM is the default; N(vllm) picks it again |
| N3 | Add model (vLLM) | Add model / 1 Where | GPUs | checkbox `placement-gpus-check-<uuid>` | ModelEditor/GpuPicker.razor:26 (in ModelEditor/PlacementSection.razor:119) | N(all but mlx), N-dl, N-gguf, N-recipe |  |  |  |
| N4 | Add model (vLLM) | Add model / 1 Where | During jobs on this node | switch `field-keep-serving` | ModelEditor/PlacementSection.razor:167 | N(all) |  |  |  |
| N5 | Add model (vLLM) | Add model / 2 Checkpoint | Checkpoint source | radios labelled `source-folder-tab` / `source-download-tab`; recipe: file `field-recipe-file` + `apply-recipe` | Pages/ModelEditor.razor:223, :231, :94, :99 | N(all but nim), N-dl, N-gguf, N-recipe |  |  | the testid is on the label; the radio has none |
| N6 | Add model (vLLM) | Add model / 2 Checkpoint | Folder | select `field-source-folder` | Pages/ModelEditor.razor:246 | N(vllm, mlx, sglang, tensorfold, basalt) |  |  |  |
| N7 | Add model (vLLM) | Add model / 2 Checkpoint | Repo id | text `field-repo-id` | Pages/ModelEditor.razor:302 | N-dl, N-gguf |  |  |  |
| N8 | Add model (vLLM) | Add model / 2 Checkpoint | Revision | text `field-revision` | Pages/ModelEditor.razor:306 | N-dl |  |  |  |
| N9 | Add model (vLLM) | Add model / 2 Checkpoint | Folder | text `field-download-folder` | Pages/ModelEditor.razor:310 | N-dl, N-gguf |  |  |  |
| N10 | Add model (vLLM) | Add model / 2 Checkpoint | Access token | select `field-token` (TokenPicker) | Ui/TokenPicker.razor:6; Pages/ModelEditor.razor:314 | not saved |  |  | goes only to the download request; checked by `ModelEditorTests.Download_SendsThePickedSavedTokensValue_AndNeverRendersIt` |
| N11 | Add model (vLLM) | Add model / 2 Checkpoint | Allow patterns | text `field-allow-patterns` | Pages/ModelEditor.razor:318 | N-dl |  |  |  |
| N12 | Add model (vLLM) | Add model / 2 Checkpoint | GGUF variant of the repo | radios `gguf-variant-<slug>-radio` | ModelEditor/GgufPicker.razor:33 | N-gguf |  |  |  |
| N13 | Add model (vLLM) | Add model / 2 Checkpoint | Vision projector (mmproj) | radios `gguf-projector-<slug>` / `gguf-projector-none` | ModelEditor/GgufPicker.razor:65, :72 | N-gguf |  |  |  |
| N14 | Add model (vLLM) | Add model / 2 Checkpoint | Folder on node-b | select `field-source-folder` | Pages/ModelEditor.razor:246 | N(llamacpp) |  |  |  |
| N15 | Add model (vLLM) | Add model / 2 Checkpoint | GGUF file | select or text `field-gguf-file` + `gguf-read-button` | ModelEditor/GgufPicker.razor:88, :102 | N(llamacpp) |  |  | text input in the tests (no agent); Read header not pressed |
| N16 | Add model (vLLM) | Add model / 2 Checkpoint | Recipe file | file `field-recipe-file` + `apply-recipe` | Pages/ModelEditor.razor:94, :99 | N-recipe |  |  | the generated id `recipe-<guid>` is normalised |
| N17 | Add model (vLLM) | Add model / 3 Name and tags | Id | text `field-id` | Pages/ModelEditor.razor:500 | N(all) |  |  |  |
| N18 | Add model (vLLM) | Add model / 3 Name and tags | Served name | text `field-served-name` | Pages/ModelEditor.razor:506 | N(all) |  |  |  |
| N19 | Add model (vLLM) | Add model / 3 Name and tags | Reasoning effort | select `field-reasoning-effort` | Pages/ModelEditor.razor:511 | N(vllm, llamacpp, mlx, sglang) |  |  |  |
| N20 | Add model (vLLM) | Add model / 3 Name and tags | Model family | text `field-almanac-family` | Pages/ModelEditor.razor:521 | N(all) |  |  |  |
| N21 | Add model (vLLM) | Add model / 3 Name and tags | Advertised context | number `field-advertised-context` | Pages/ModelEditor.razor:522 | N(all) |  |  |  |
| N22 | Add model (vLLM) | Add model / 3 Name and tags | Source repo id | text `field-source-repo`, `field-source-revision`, `field-source-patterns`; extra rows as in Settings; `field-model-path` | Pages/ModelEditor.razor:544, :633-692 | N(all but nim) |  |  |  |
| N23 | Add model (vLLM) | Add model / 3 Name and tags | Tags | buttons `tag-toggle-<id>`, `tag-remove-<tag>`; text `field-tag-input` + `tag-add`; `tag-add-suggested` | Pages/ModelEditor.razor:559-598 | N(all) |  |  | `tag-add-suggested` is not pressed by the tests |
| N24 | Add model (vLLM) | Add model / 4 Memory and context | Memory budget | number `field-memory-budget` | Pages/ModelEditor.razor:896 | N(vllm) |  |  |  |
| N25 | Add model (vLLM) | Add model / 4 Memory and context | Context per request | select `field-max-model-len` + number `field-max-model-len-custom` | Pages/ModelEditor.razor:949, :959 | N(vllm) |  |  |  |
| N26 | Add model (vLLM) | Add model / 4 Memory and context | Concurrent requests | select `field-max-num-seqs` + number `field-max-num-seqs-custom` | Pages/ModelEditor.razor:966, :976 | N(vllm) |  |  |  |
| N27 | Add model (vLLM) | Add model / 4 Memory and context | Max batched tokens | select `field-max-num-batched-tokens` | Pages/ModelEditor.razor:983 | N(vllm) |  |  |  |
| N28 | Add model (vLLM) | Add model / 4 Memory and context | KV cache type | select `field-kv-cache-dtype` | Pages/ModelEditor.razor:993 | N(vllm) |  |  |  |
| N29 | Add model (vLLM) | Add model / 4 Memory and context | Quantization | select `field-quantization` | Pages/ModelEditor.razor:1009 | N(vllm) |  |  |  |
| N30 | Add model (vLLM) | Add model / 4 Memory and context | On request | switch `field-start-on-request` | Pages/ModelEditor.razor:1263 | N(all) |  |  |  |
| N31 | Add model (vLLM) | Add model / 4 Memory and context | Stop after idle | number `field-idle-stop-minutes` | Pages/ModelEditor.razor:1274 | N(all) |  |  |  |
| N32 | Add model (vLLM) | Add model / 4 Memory and context | When memory is short | switch `field-stop-to-make-room` | Pages/ModelEditor.razor:1282 | N(all) |  |  |  |
| N33 | Add model (vLLM) | Add model / 5 Tuning | Tool call parser | select `field-tool-call-parser` | Pages/ModelEditor.razor:1032 | N(vllm) |  |  |  |
| N34 | Add model (vLLM) | Add model / 5 Tuning | Reasoning parser | select `field-reasoning-parser` | Pages/ModelEditor.razor:1042 | N(vllm) |  |  |  |
| N35 | Add model (vLLM) | Add model / 5 Tuning | CUDA graph mode | select `field-cuda-graph-mode` | Pages/ModelEditor.razor:1061 | N(vllm) |  |  |  |
| N36 | Add model (vLLM) | Add model / 5 Tuning | Prefix caching | select `field-prefix-caching` | Pages/ModelEditor.razor:1075 | N(vllm) |  |  |  |
| N37 | Add model (vLLM) | Add model / 5 Tuning | Async scheduling | select `field-async-scheduling` | Pages/ModelEditor.razor:1083 | N(vllm) |  |  |  |
| N38 | Add model (vLLM) | Add model / 5 Tuning | Mamba cache mode | select `field-mamba-cache-mode` | Pages/ModelEditor.razor:1093 | S(vllm) only |  |  | not driven in Add model: shown for a hybrid checkpoint only, the test checkpoint is not hybrid |
| N39 | Add model (vLLM) | Add model / 5 Tuning | Other compilation-config keys | text `field-compilation-config` | Pages/ModelEditor.razor:1104 | N(vllm) |  |  |  |
| N40 | Add model (vLLM) | Add model / 5 Tuning | Speculative decoding | switch `field-speculative-enabled` | Pages/ModelEditor.razor:1111 | N(vllm) |  |  |  |
| N41 | Add model (vLLM) | Add model / 5 Tuning | Method | select `field-speculative-method` | Pages/ModelEditor.razor:1121 | N(vllm) |  |  |  |
| N42 | Add model (vLLM) | Add model / 5 Tuning | Speculative tokens | number `field-speculative-num-tokens` | Pages/ModelEditor.razor:1140 | N(vllm) |  |  |  |
| N43 | Add model (vLLM) | Add model / 5 Tuning | Draft model path | text `field-speculative-draft-model` | Pages/ModelEditor.razor:1146 | N(vllm) |  |  |  |
| N44 | Add model (vLLM) | Add model / 5 Tuning | Advanced speculative keys | text `field-speculative-extra` | Pages/ModelEditor.razor:1151 | N(vllm) |  |  |  |
| N45 | Add model (vLLM) | Add model / 5 Tuning | Image | select `field-image` | Pages/ModelEditor.razor:1182 | N(vllm) |  |  | changing the image clears a digest equal to the stored one |
| N46 | Add model (vLLM) | Add model / 5 Tuning | Image digest | text `field-image-digest` | Pages/ModelEditor.razor:1194 | N(vllm) |  |  |  |
| N47 | Add model (vLLM) | Add model / 5 Tuning | Extra args | textarea `field-extra-args` | Pages/ModelEditor.razor:1209 | N(vllm) |  |  |  |
| N48 | Add model (vLLM) | Add model / 5 Tuning | With MirbadLLM | switch `field-autostart` | Pages/ModelEditor.razor:1243 | N(all) |  |  |  |

## Fields today that neither file names

Same columns. The `#` is `X<n>`.

| # | Runtime | Where today | Field | Control and `data-testid` today | Source today | Parity test | Rebuilt place | Checked | Note |
|---|---|---|---|---|---|---|---|---|---|
| X1 | all | Settings, identity | Id (read-only on Settings) | text `field-id`, disabled | Pages/ModelEditor.razor:500 | S(all), U(all) | | | the saved id is the stored one |
| X2 | vLLM, SGLang, NIM, TensorFold, Basalt | Settings and Add model, Placement | GPUs | checkbox `placement-gpus-check-<uuid>` | ModelEditor/GpuPicker.razor:26 (in ModelEditor/PlacementSection.razor:119) | S(vllm, sglang, nim, tensorfold, basalt), N(same) | | | fields25.tsv names GPUs only for llama.cpp |
| X3 | Basalt | Settings and Add model, container section | Short read | number `field-basalt-short-read` | Pages/ModelEditor.razor:799 | S(basalt), N(basalt), U(basalt) | | | saved as `Basalt.ShortRead` |
| X4 | Basalt | Settings and Add model, container section | Image input (vision) | select `field-basalt-vision` | Pages/ModelEditor.razor:803 | S(basalt), N(basalt), U(basalt) | | | saved as `Basalt.Vision` |
| X5 | vLLM | Settings and Add model, Performance | Set PIECEWISE (MTP advice) | button `set-piecewise` | Pages/ModelEditor.razor:1163 | none | | | sets CUDA graph mode to PIECEWISE; the select itself is driven |
| X6 | vLLM | Add model, Checkpoint (GGUF repo) | GGUF variant of a vLLM repo | select `field-gguf-variant` | Pages/ModelEditor.razor:373 | none | | | narrows the allow patterns of the download |
| X7 | all but NIM | Add model, Checkpoint | Inspect repo | button `inspect-repo-button` | Pages/ModelEditor.razor:323 | N-gguf | | | fills the variants and projectors |
| X8 | all but NIM | Add model, Checkpoint | Start download | button `start-download-button` | Pages/ModelEditor.razor:413 | N-dl, N-gguf | | | the finished download's folder becomes the model path |
| X9 | all | Add model, one-node fleet | Node (read-only) | text `field-node-readonly` | Pages/ModelEditor.razor:529 | none | | | the tests run a three-node fleet |
| X10 | all | Settings, Placement | Node (read-only), Move, Unplace | `placement-node`, `move-button`, `unplace-button` | ModelEditor/PlacementSection.razor:45, :67, :72 | none | | | Move and Unplace save through their own dialogs, not through Save |
| X11 | all | Settings, Placement | Runtime (locked on Settings) | radios `placement-runtime-<kind>`, disabled | ModelEditor/RuntimePicker.razor:59-107 | S(all) (runtime saved unchanged) | | | the "pending" and fixed radios have no testid; they take no value |
| X12 | llama.cpp | Settings and Add model, Memory | GPU layers on a node with no GPU | hint `field-llama-gpu-layers-cpu` | ModelEditor/LlamaCppSection.razor:39 | none | | | a hint, not a field; listed so it is not lost |

## Saved, with no field

These members of `ModelDefinition` are written by Save but no field sets them. The rebuild must keep writing them.

| # | Member | What Save writes today | Checked by |
|---|---|---|---|
| Y1 | `Runtime` | the runtime picked in Add model; the stored one on Settings | every fixture |
| Y2 | `InstallRecipeId` | kept from the stored model (Settings) | U(all): the seed carries one |
| Y3 | `HostMemoryBudgetGiB` | kept from the stored model (Settings) | U(all): the seed carries one |
| Y4 | `Placement.GpuIndices`, `Placement.Generation` | indices of the ticked GPUs; generation kept | S(all), N(all) |
| Y5 | `LlamaCpp.Delivery` | from the node's llama.cpp runtime (process here) | S(llamacpp), N(llamacpp) |
| Y6 | `LlamaCpp.SplitMode`, `LlamaCpp.Image`, `LlamaCpp.ImageDigest` | kept from the stored model | U(llamacpp) for SplitMode |
| Y7 | `LlamaCpp.ProjectorFile` | Add model: the projector picked in a GGUF repo; Settings: kept | N-gguf, U(llamacpp) |
| Y8 | `Mlx.ModelFolder` | the model path | S(mlx), N(mlx) |
| Y9 | `Basalt.Delivery`, `Basalt.ExecutableVersion` | from the node (container here; version only for a process) | S(basalt), N(basalt) |
| Y10 | `Container.RegistryLogin.Host` | the registry host of the image (`docker.io`, `nvcr.io`, `ghcr.io`) | S(sglang, nim, tensorfold, basalt) |
| Y11 | vLLM members on a model of another runtime (`KvCacheDtype`, `MaxModelLen`, `MaxNumSeqs`, `EnablePrefixCaching`) | kept from the stored model or the defaults; TensorFold and Basalt reuse `MaxModelLen`, `MaxNumSeqs`, `KvCacheDtype` for their context, slots and KV fields | every fixture |
| Y12 | `Sources[0].Folder` | the model path | every fixture with a source |
