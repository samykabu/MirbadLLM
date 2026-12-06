# TensorFold on DGX Spark

## Install or move the Qwen4 FP8 recipe

Open **Models → Install from recipe**, select **Qwen4 35B FP8 · TensorFold + DFlash2**, then choose the target. The preview checks the target’s platform, TensorFold support, engine image, both checkpoint folders, available disk and serving memory. Install stages the target and drafter using their pinned revisions and leaves the new model stopped. A model installed this way keeps its recipe ID and resolved settings. Its Move dialog runs the same preview. A running model follows the existing Move confirmation and cutover flow.

Install and Move ask the selected node to build or verify Mia’s unmodified `TensorFold/Dockerfile.source` from the pinned upstream commit for `linux/arm64`. The agent tags that build `tensorfold:mia-upstream-0add00a630ae`. TensorFold’s vision path loads JPEG images through `libturbojpeg.so.0`, which Mia’s image does not include. The agent therefore builds one small layer on top that adds the official libjpeg-turbo 3.1.4.1 Debian package ([`libjpeg-turbo-official_3.1.4.1_arm64.deb`](https://github.com/libjpeg-turbo/libjpeg-turbo/releases/tag/3.1.4.1), SHA-256 `d3f9d7ddd998758e1850b37153a7904bdcdeb8cf54a782c772780b0bc50dd553`). The build checks the hash before it installs the package. It registers `/opt/libjpeg-turbo` with `ldconfig` and fails unless the loader then finds `libturbojpeg.so.0` and `/opt/libjpeg-turbo/lib64/libturbojpeg.so.0` exists. TensorFold’s JPEG loader opens the file named by `TENSORFOLD_LIBTURBOJPEG` whenever that variable is set and only searches the `ldconfig` cache when it is unset. Mia’s Dockerfile sets it to a distribution library path, so the layer sets `TENSORFOLD_LIBTURBOJPEG=/opt/libjpeg-turbo/lib64/libturbojpeg.so.0` to select the verified 3.1.4.1 library. That is the only environment variable the layer changes. It keeps Mia’s entrypoint, command, other environment (including the CUDA `LD_LIBRARY_PATH`), working directory, user and engine. Its labels record the upstream revision, the package URL and hash, and the library path.

Docker reuses cached layers. The agent moves `tensorfold:source` to the overlay only in four cases. The tag is absent. The tag already names the exact overlay image ID this build produced. The tag names the exact upstream image ID the same build just produced, which is how an install from before the overlay looks. Or the tag names the exact image ID of the first libjpeg-turbo layer, the one without `TENSORFOLD_LIBTURBOJPEG`. The agent identifies that last case by rebuilding the first layer’s unchanged Dockerfile on the same upstream build and comparing image IDs, and it only does so when the tag matches neither of the others. It never tags that rebuilt image. The overlay’s labels record provenance only and never authorize a retag, because an image built from the overlay inherits them. Any other image under the tag stops the build and leaves the tag unchanged, including your own derived builds. Retagging does not touch a running container or the model files.

The check is deliberately conservative. If Docker’s build cache was pruned, or the node was built from a different base image, the upstream build can produce a new image ID. An existing `tensorfold:source` from an earlier install then no longer matches and the build fails. Before resolving this, confirm independently where the existing image came from, for example with `docker image inspect tensorfold:source` and your own records of the earlier install. Note its image ID and keep it under a tag of your own with `docker tag <image-id> <your-repo>:<your-tag>` before any host maintenance. Never delete or retag a `tensorfold:source` you have not identified. A model that is running keeps its container regardless. The agent prepares the compatibility tokenizer before the first start. The DGX needs space for the CUDA build layers and network access to GitHub, the CUDA base images, Ubuntu package repositories, and Zig. The controller builds the recipe image only on agents that report `recipes.mia-qwen4-tensorfold.libjpeg-turbo.v2`. Those agents also report `recipes.mia-qwen4-tensorfold.v1` and `recipes.mia-qwen4-tensorfold.libjpeg-turbo.v1`, so an older controller keeps working with them. The preview shows **Agent upgrade required** for an older agent, including one that reports `libjpeg-turbo.v1` but not `v2`, because its layer leaves TensorFold’s loader on Mia’s distribution path.

If a refresh fails because the first layer’s rebuilt image ID does not match, for example after the build cache was pruned, the tag is left unchanged. Follow the provenance check above.

The MCP equivalents are `mirbad_list_recipes`, `mirbad_preview_recipe` and `mirbad_install_recipe`. Poll `mirbad_get_recipe_install` for completion. Pass the saved model ID to preview its Move.

## Add JPEG support to an installed Qwen4 model

Install refuses a model that is already placed, and Move cannot target the node the model is already on. Use the image refresh instead. A model already refreshed by an agent that reports only `libjpeg-turbo.v1` needs another refresh, because its image still points TensorFold’s loader at Mia’s distribution path. The refresh rebuilds the recipe image on the model’s current node and does not change placement, settings or checkpoints. The agent only adds tokenizer compatibility files that are missing. The refresh starts and stops nothing. The model keeps serving from its old image until you restart it.

1. Update the MirbadLLM controller, then update the DGX agent. Confirm that the agent reports `recipes.mia-qwen4-tensorfold.libjpeg-turbo.v2`, for example with `mirbad_preview_recipe` for the model and its node. The **Engine image** row must not show **Agent upgrade required**.
2. With an MCP Operator key, call `mirbad_refresh_recipe_image` with the model ID. Keep the returned `operationId`. If a refresh of the model is still open, the call returns that refresh rather than starting another. A second call for the same model while the first is still being submitted is refused. The call is refused while a move or other placement operation holds the model, and when the model is unplaced, customized away from the recipe, or on an agent without the fix. The audit log records the request and the agent operation’s outcome under your MCP key’s actor, `mcp:{key id}`.
3. Poll `mirbad_get_recipe_install` with the model ID and that `operationId` until the returned `refresh` reports the outcome Succeeded. On a failure, `refresh.error` and `refresh.status` hold the agent’s reason. If the reason says `tensorfold:source` refers to a different image, follow the provenance check above before changing anything on the host. A different model’s ID or an operation that is not this model’s refresh is refused.
4. Restart the model to recreate its container from the rebuilt image. Use `POST /api/models/{id}/restart` or, over MCP, `mirbad_stop_model` followed by `mirbad_start_model`. Clients get 503 until the model is Ready again.
5. Send a chat request with a JPEG image and confirm that the model describes it.

MirbadLLM runs a TensorFold CUDA container on a node that reports the TensorFold runtime. The image supplies `tensorfold-native`. MirbadLLM supplies the read-only models mount, a writable CUDA cache, GPU access, host IPC, the serving command, and the routed API.

## Prepare Mia’s Inkling 2 Mini image

Update the MirbadLLM controller and DGX agent to builds with TensorFold support. Confirm that `mirbad_list_node_runtimes` reports `tensorfold` for the Spark. On the Spark host, build from the pinned recipe checkout below. Set `MODELS_ROOT` to the host path the agent maps to `/models`, which defaults to `/srv/mirbadllm/models` in the DGX compose deployment. Reuse a verified `Inkling-2-Mini` folder there if present. Otherwise the recipe fetches the checkpoint and the drafter into that root. The build needs about 40 GB under Docker’s root, plus disk space for any missing weights.

```bash
git clone https://github.com/MiaAI-Lab/Inkling-2-Mini-DGX-Spark-TensorFold.git
cd Inkling-2-Mini-DGX-Spark-TensorFold
git checkout --detach 3c1c460cc9e0d1aeee97060f99c76ea45c8de92d
MODEL_DIR="${MODELS_ROOT:?Set MODELS_ROOT to the MirbadLLM models root}/Inkling-2-Mini" \
  DRAFTER_DIR="$MODELS_ROOT/Inkling-2-Mini-DFlash2" ./scripts/prepare.sh
```

`prepare.sh` builds `tensorfold-inkling2:c4-dc2ca8a` and checks the weight hashes without starting the inference server. For a node with digest-pinned image policy, publish the image to an approved registry and configure its repository digest. [Mia’s recipe](https://mia-ai.net/models/Inkling-2-Mini-DGX-Spark-TensorFold) · [Pinned scripts and patches](https://github.com/MiaAI-Lab/Inkling-2-Mini-DGX-Spark-TensorFold/tree/3c1c460cc9e0d1aeee97060f99c76ea45c8de92d)

## Configure a separate Inkling deployment

Add a model in the portal or use `mirbad_deploy_model` with the settings below. In the portal, set the target checkpoint in **Checkpoint** and add the drafter in **Extra checkpoints**. In the **TensorFold container** section, set the draft model path to `/models/Inkling-2-Mini-DFlash2`.

| Setting | Value |
| --- | --- |
| Model ID | `inkling-2-mini-tensorfold` |
| Served name | `thinkingmachines/Inkling-2-Mini-TensorFold` |
| Runtime and image | TensorFold, `tensorfold-inkling2:c4-dc2ca8a` |
| Target repo, revision, and folder | `thinkingmachines/Inkling-2-Mini` · `7a67ae2314b44ef05c87fd1d4d311c58aaeb18f6` · `Inkling-2-Mini` |
| Draft repo, revision, and folder | `incoai/Inkling-2-Mini-DFlash2` · `4f9088ea66c21f2b99ed657d1941c306b03e84d2` · `Inkling-2-Mini-DFlash2` |
| Context and slots | 262,144 prompt-plus-output tokens per slot, 8 concurrent slots |
| KV cache and speculative method | FP8, DFlash2 |
| MirbadLLM memory budget | 80 GiB for an isolated comparison |

For MCP, the equivalent fields are `runtime: "tensorfold"`, `image`, `repoId`, `revision`, `folder`, `draftRepoId`, `draftRevision`, `draftFolder`, `contextSize: 262144`, `parallelSlots: 8`, `kvCacheDtype: "fp8"`, `speculativeMethod: "dflash2"`, and `memoryBudgetGiB: 80`. Supply the model ID, served name, and your node ID. If you use a shared checkpoint folder, keep the verified revision aligned across deployments.

In **Extra args**, enter one flag with its value per line. In MCP, send each flag and each value as a separate `extraArgs` array item.

```text
--max-tokens 32768
--temperature 1.0
--top-p 1.0
--top-k 0
--thinking
--vision
```

In **Environment variables**, set the recipe’s engine options before starting the model.

```text
TENSORFOLD_MEMORY_RESERVE_GIB=9
TF_INKLING2_ATTN_FP8=1
TF_INKLING2_PREFILL_TC=1
TF_INKLING2_ATTN_FP8_TC=1
```

The 80 GiB admission budget is based on Mia’s measurements of about 59.8 GiB for the engine and 18.5 GiB for the opportunistic prompt cache on an idle Spark. The runtime allocates all eight active context windows at startup. DSpark uses the checkpoint’s bundled draft head and its per-slot cache is larger. Lower the slot count or context if the node has less memory available. [Recipe memory breakdown](https://mia-ai.net/models/Inkling-2-Mini-DGX-Spark-TensorFold#memory)

## Compare with SGLang

Run the models one at a time on the same Spark. After each reaches Ready, run a chat completion and the same **Agents & tools** benchmark on both models. Compare concurrency 1 and 4, using aggregate and per-request decode tok/s, p50 and p95 time to first token, cold long-prompt results, and tool-call validity. Record noise flags and keep the checkpoint, request parameters, and workload fixed. Use TensorFold’s concurrency 8 result separately to measure the full recipe. The four-slot SGLang deployment queues requests past four, while TensorFold rejects requests when all its slots are busy.

To compare with Mia’s published figures, use the same sparkDash workload and sampling settings. The published 72.5 single-stream and 229.9 aggregate tok/s figures use the Derisked checkpoint. Mia reports about 69 single-stream tok/s with the official checkpoint on the same recipe settings. [Published results](https://mia-ai.net/models/Inkling-2-Mini-DGX-Spark-TensorFold)
