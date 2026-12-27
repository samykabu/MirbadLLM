# Runtime images on the DGX Spark

Four one-off workflows (PRs #89 to #92) built or checked these images on the DGX Spark. They ran from pushes to their own
branches, never from main. This page keeps the record of how each image was made once those branches are
deleted. The image IDs are the ones the DGX reported on 23 December 2026.

"Not pinned" means the workflow names the input by tag or not at all, so a rebuild can produce a different image. An
image that a workflow only checks or tags was not built by it; the table says so.

| Image | Image ID | Built from | Workflow | Used by |
|---|---|---|---|---|
| `tensorfold:1.4.7` | `sha256:fd9974eec787b1c865bc2235e02e0b5997af74de180830ced5ec8d9c75fcc6e5` | Not built by the workflow. It checks this ID before building the vision image. Build inputs not pinned. | `prepare-tf-147.yml`, #89 | TensorFold models on the standalone 1.4.7 release |
| `tensorfold:1.4.7-vision` | `sha256:4272be44f77be9a1606ac4c36b0d9aa792958e2c2d2391b68a4f3fb5b307e8f8` | `tensorfold:1.4.7` (ID checked as above, no pull), plus `/opt/vision-libs` copied from `tensorfold:mia-upstream-9d5ad0d9143a` (ID checked as below). Sets `TENSORFOLD_LIBTURBOJPEG` and `TENSORFOLD_LIBWEBP` to those libraries. | `prepare-tf-147.yml`, #89 | TensorFold 1.4.7 models that take JPEG or WebP image input |
| `tensorfold:mia-upstream-9d5ad0d9143a`, also tagged `tensorfold:source` | `sha256:10ea8ba94e0a591b5c60b4b70eac9e98727c4a1a9f767ada491e007a641c86a2` | Not built by the workflow. It checks this ID and the JPEG, WebP and grammar libraries, then moves `tensorfold:source` to it. Build inputs not pinned here; [tensorfold.md](tensorfold.md) describes how the agent builds it. | `prepare-tf-147.yml`, #89 | The Qwen4 35B FP8 recipe (`qwen4-35b-fp8-tensorfold-v1`), which runs `tensorfold:source` |
| `tensorfold:mirbad-0add00a630ae-jpeg` | `sha256:af6e0ebcea0c1c63cdc8355603e13307e52f2546c1c34fa10a16afe8e8f0c767` | Not built by the workflow. It tags the previous `tensorfold:source` image by this ID before moving `tensorfold:source`. Build inputs not pinned. | `prepare-tf-147.yml`, #89 | Rollback only: the Qwen4 build that ran before 9d5ad0d9143a |
| `tensorfold-inkling2:fa47a7e065de-mirbad` | `sha256:c3b8fca776f659233f0ea77a435babf67c0e4839d57fae6581b1508c9a7eccfd` | Not built by the workflow. It checks this ID, the grammar library and `TF_INKLING2_ATTN_FP8=1`. Build inputs not pinned. | `prepare-tf-147.yml`, #89 | Inkling 2 Mini on TensorFold |
| `basalt:0.10.0` | `sha256:2414f89ad1ef1e0890dba1df3346b7e488813578b65ce05563ef133cc98ea54a` | Base `nvidia/cuda:13.0.2-runtime-ubuntu24.04` (tag; digest not pinned). Release `basalt-v0.10.0-linux-arm64.tar.gz` from `github.com/jesdga95/basalt`, SHA-256 `990e5b1fca0d971cc3c59ab9aca50104a191e9641bcc100cc43fb10123e541f7`. `uv` 0.12.19, Python packages from the release's lock file (`uv sync --frozen`). apt packages not pinned. | `prepare-basalt-glimmer.yml`, #90 | Basalt packs |
| `basalt:0.10.0-glimmer-high` | `sha256:d6117a6ae60d55441163c611fd85ff728cf4e87147fcf3e89ad0a6d2a6eae3c8` | `basalt:0.10.0` from the same run. Only the entrypoint changes: `serve` gets `--reasoning-effort high --spec 16`. | `prepare-basalt-glimmer.yml`, #90 | The Glimmer Basalt pack. Retire, see below. |
| `mirbadllm/muse-glimmer-15:8716dad-opt5a-gb10` | `sha256:201cdc0765b7e50f9f633cb3f3df8d564ebf89399a3da6df10c82d83bd6a0449` | Base `vllm/vllm-openai@sha256:2abda28d50bf84be954eb207cbe0f0bae70579b7c457761cdf0b4131b86e0c1e`. `overlay/vllm` from `github.com/tonyd2wild/Muse-Glimmer-1.5-30B-NVFP4-DGX-Spark` at commit `8716dadcf5fdba35ac9b812168a957b29f14e734`, which replaces four vLLM files (`muse_glimmer.py`, `prompt_logprob.py`, `kv_cache_planning.py`, `adaptive_verification.py`). | `muse-glimmer-dgx-prepare.yml`, #91 | Muse Glimmer 1.5 30B NVFP4 on vLLM |
| `mirbadllm/nemochonk-e32:340d87d-gb10-mirbad` | `sha256:a467610757438a9e34179909ada1832df8090acf3dc80bd2ae4690724ca10ae5` | As the unpatched image below, plus a patch to `vllm/tokenizers/mistral.py`: a request whose only template switch is `enable_thinking: false` loses that switch and gets `reasoning_effort` "low" unless it set its own. | `nemochonk-dgx-prepare.yml`, #92 (commit `41b927f7a3b22496711b26a2a7aa3ceedfe7aac4`) | Mistral5 NemoChonk Nano (E32) on vLLM. Retire, see below. |
| `mirbadllm/nemochonk-e32:340d87d-gb10` | `sha256:175945c603f759d589b51001ca0f2ec989ed7cf412b7a4fbfe8133f4e2544422` | Base `vllm/vllm-omni@sha256:1d7eac304a83716f29254befd22426305bc4b34cec471f865507982d070014fe`. Recipe `github.com/tonyd2wild/Mistral5-NemoChonk-Nano-DGX-Spark` at commit `340d87d68cd44bc9f7c4ee44d89de993028b1b9a` (its patches and pip constraints). Source `github.com/mistral/Mistral5-NemoChonk-Preview` at commit `16916ca8d880553d3fa46e40715654c1b6d2f2c3`, with the recipe's patches applied. Precompiled vLLM wheel from commit `5443de9e975463966b139b7d0432f074b3f0cfc2`, CUDA 13.2. Build tools by version range only. | `nemochonk-dgx-prepare.yml`, #92 (earlier commit `78f21c38402329c2687bf1370716826dbe61ce2f`) | Mistral5 NemoChonk Nano (E32) on vLLM |

The workflow files are on the PR branches: #89 at commit `3337b661e687e5eda1e6bafc14eb5618ee584886`, #90 at
`fb456df646f44427738aec673571f226a82f9e11`, #91 at `27382b75c3523346b69058ee3523be31b8c3fe8f`, and #92 at the two
commits named in the table.

## Versioned Install and Move recipes

Install resolves a bundled recipe to a stopped model. Move checks the saved recipe against the destination before
downloading checkpoints or stopping the source. A versioned alternative has its own ID. Installing it leaves the
previous profile, aliases and start policy intact. The two matching Mistral Basalt 0.11.0 and E32 profiles also
acquire their recipe IDs on read. An edited image, checkpoint revision or draft path prevents automatic adoption.

The stock TensorFold 1.5.0 ARM64 image lacks the JPEG and WebP decoder libraries used by the Mia recipe.
Its separate Qwen4 profile serves text. Keep the Mia profile for image inputs.

For Basalt and E32 the controller can supply a private mirror. Set `MIRBADLLM_RECIPE_MIRROR` to a registry host
and namespace without a URL scheme, and set `MIRBADLLM_RECIPE_MIRROR_USER` and `MIRBADLLM_RECIPE_MIRROR_PASSWORD`
to a pull-only login in the controller deployment environment. Publish the original images under `basalt` and
`nemochonk-e32` in that namespace, preserving their manifest digests. Check each by pulling the exact digest
from a Linux ARM64 node. The controller passes the login over the authenticated agent connection only for these
pinned recipes. An agent with an image allowlist must approve the local repository and digest. The agent refuses
to overwrite a different local build. Without a mirror, a cached exact image still works and preflight blocks a
target that lacks it. Model weights are fetched separately from the pinned Hugging Face revisions.

Use `mirbad_preview_recipe` with the recipe and destination node IDs, adding the model ID for Move. A successful
preflight checks inventory and configuration. Install and Move verify content during staging. Free memory is
checked again when an operator starts serving.

## Images to retire

- `basalt:0.10.0-glimmer-high` exists only to pass `--reasoning-effort high --spec 16`. Once Basalt models can set
  reasoning effort and draft depth themselves, move the Glimmer model to `basalt:0.10.0` with those two settings and
  remove this image.
- `mirbadllm/nemochonk-e32:340d87d-gb10-mirbad` exists only for its tokenizer patch. Once a model can choose what
  "thinking off" sends (`lowestEffort`), move NemoChonk to the unpatched `mirbadllm/nemochonk-e32:340d87d-gb10` with
  that setting and remove this image.
