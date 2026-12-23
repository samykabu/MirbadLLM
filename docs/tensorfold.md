# TensorFold on DGX Spark

[TensorFold 1.4.7](https://github.com/ashhart/TensorFold/releases/tag/v1.4.7) is the standalone release. On DGX Spark, use the Linux aarch64 archive (SHA-256 `6083bfb04371858f87b5a4f3831ffe34d89aadf2201f1fb4bae350241bc32571`). Preserve its `bin`, `lib` and `share` directories together. A generic MirbadLLM image needs `tensorfold-native` on PATH and no fixed entrypoint. For JPEG support, include libjpeg-turbo 3.1.4.1 and point `TENSORFOLD_LIBTURBOJPEG` at its shared library. The two Mia recipes below build their own engines. Keep their image tags separate from `tensorfold:1.4.7` to preserve the model-specific kernels and launch settings.

## Install or move the Qwen4 FP8 recipe

Open **Models → Install from recipe**, select **Qwen4 35B FP8 · TensorFold + DFlash2**, then choose the target. The preview checks the target’s platform, TensorFold support, engine image, both checkpoint folders, available disk and serving memory. Install stages the target and drafter using their pinned revisions and leaves the new model stopped. A model installed this way keeps its recipe ID and resolved settings. Its Move dialog runs the same preview. A running model follows the existing Move confirmation and cutover flow.

The node builds [Mia’s Qwen4 revision 9d5ad0d9143a](https://github.com/MiaAI-Lab/Qwen4-35B-FP8-DGX-Spark/tree/9d5ad0d9143afea23876a37e557eddc2b4670fc4/TensorFold) for `linux/arm64` from `Dockerfile.source`. The binary reports 1.3.8. The image includes libjpeg-turbo 3.1.4.1, libwebp 1.6.0 and the CUDA graph fix for SharedKey. Docker tags the result `tensorfold:mia-upstream-9d5ad0d9143a`. The model continues to use `tensorfold:source`.

The agent can assign a missing tag or reuse the exact current build. To replace an older image, it rebuilds revision `0add00a630ae` and compares the image ID with the previous upstream build and, if needed, each of the two historical JPEG layers. Inherited labels alone cannot authorize a replacement. If the cache was pruned or the IDs differ, the agent leaves the tag in place. Check its origin with `docker image inspect tensorfold:source` and preserve it under a separate tag before resolving the conflict.

The MCP equivalents are `mirbad_list_recipes`, `mirbad_preview_recipe` and `mirbad_install_recipe`. Poll `mirbad_get_recipe_install` for completion. Pass the saved model ID to preview its Move.

## Refresh an installed Qwen4 model

Refresh keeps the placement, settings and checkpoints. The agent adds missing tokenizer compatibility files. A running model keeps its current image until you restart it.

1. Update the controller and DGX agent. Confirm that the agent reports `recipes.mia-qwen4-tensorfold.vision.9d5ad0d9143a` and that the **Engine image** row in `mirbad_preview_recipe` allows the build.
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
git checkout --detach fa47a7e065de169688586a31c24e97284dd3bedd
IMAGE=tensorfold-inkling2:fa47a7e065de MODEL_DIR="${MODELS_ROOT:?Set MODELS_ROOT to the MirbadLLM models root}/Inkling-2-Mini" \
  DRAFTER_DIR="$MODELS_ROOT/Inkling-2-Mini-DFlash2" ./scripts/prepare.sh
```

`prepare.sh` builds `tensorfold-inkling2:fa47a7e065de` from TensorFold commit `dc2ca8a1785df6ee5c8489ee7cd18e29cf7b4568` with Mia’s 54 patches and checks the weight hashes without starting the inference server. The binary reports 1.3.2. The explicit image tag identifies the patch set even when the base commit stays the same. For a node with digest-pinned image policy, publish the image to an approved registry and configure its repository digest. [Mia’s recipe](https://mia-ai.net/models/Inkling-2-Mini-DGX-Spark-TensorFold) · [Pinned scripts and patches](https://github.com/MiaAI-Lab/Inkling-2-Mini-DGX-Spark-TensorFold/tree/fa47a7e065de169688586a31c24e97284dd3bedd)

## Configure a separate Inkling deployment

Add a model in the portal or use `mirbad_deploy_model` with the settings below. In the portal, set the target checkpoint in **Checkpoint** and add the drafter in **Extra checkpoints**. In the **TensorFold container** section, set the draft model path to `/models/Inkling-2-Mini-DFlash2`.

| Setting | Value |
| --- | --- |
| Model ID | `inkling-2-mini-tensorfold` |
| Served name | `thinkingmachines/Inkling-2-Mini-TensorFold` |
| Runtime and image | TensorFold, `tensorfold-inkling2:fa47a7e065de` |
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
