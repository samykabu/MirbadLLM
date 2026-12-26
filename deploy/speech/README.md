# Speech on an ARM64 DGX

This optional worker loads Qwen3-ASR and two OmniVoice checkpoints on one NVIDIA GPU.
The worker starts cold. Recognition, Syrian speech and Saudi speech each load on first use.
The agent reserves 3 GiB for recognition or 4 GiB for a voice through the unified-memory
start gate, in addition to the configured node reserve. It releases the reservation once the
worker finishes loading. Subsequent probes see the actual allocation. Leave one worker process
per DGX and attach only the controller, agent and trusted services to the private network.

The controller sweeps every 15 seconds. By default each checkpoint unloads after five idle minutes.
Set `MIRBADLLM_SPEECH_IDLE_MINUTES` in the controller deployment environment to change this
limit (zero disables idle expiry). Under pressure the scheduler considers the worker's measured
resident tensor sizes alongside eligible models on the same node, oldest use first. Active or
queued speech is protected, and each unload requires a matching usage token. A cold request
can retry once after eviction. CUDA context memory can remain until the worker exits.

This integration requires unified memory and a fixed worker on the configured node. Health
and discovery do not load weights. An unavailable agent prevents new loads. To check
residency run `docker exec mirbad-speech curl -fsS http://localhost:9000/scheduler/state`.
Run the offline concurrency checks with `python3 -B -m unittest discover -s deploy/speech`.
For a real memory regression check on a staging DGX, run the following with at least 4 GiB
free above the node reserve. It starts a separate temporary process and loads one voice
at a time. Do not run it against a busy production node.

```sh
docker compose -f deploy/speech/compose.yaml run --rm -T --no-deps --entrypoint python3 speech - < deploy/speech/check_cuda.py
```

## Dashboard

When the speech endpoint and node are configured, **Models** lists Qwen3 ASR 0.6B,
Harf Syrian and Harf Saudi. Filter by the `speech`, `asr` or `tts` tag, or search
for `harf-arabic` to see both voices. The budget column shows the reservation for
startup. The loaded figure is the worker's measured tensor allocation.

An Operator can start a checkpoint without sending audio. This uses the same agent
reservation as a cold request. If memory is too low, free space and try again.
Stop unloads just that checkpoint. A request that uses the model after the dialog
opens invalidates the stop. A later request can load it again. Unknown means the
inventory could not be read. A stopped model remains available through the API.

Open the clock on a model row to set **Memory**. Enter a positive number of idle
minutes or clear the field to follow the server default. The timeout runs from
the last use, so shortening it can take effect at the next 15-second sweep.
Settings persist in `speech-policies.json` in the controller data directory.

**Keep loaded** requests a start even without an audio request. It preserves the
previous timeout and excludes those weights from idle and memory-pressure eviction.
Turn it off to stop the model manually. The controller checks again on each sweep,
including after a restart. A load waits for the worker, maintenance to end and
enough free memory. It never overrides the DGX reserve. Keeping weights loaded
reduces the space available for other models.

The worker owns the fixed model files. Keep the controller, agent and worker on matching releases. After
upgrading the controller and agent, copy the release's `deploy/speech/server.py`
and `speech_pool.py` to the worker Compose directory. With the worker idle, run
`docker compose -p mirbad-speech up -d --no-deps --force-recreate --wait speech`
there. A controller-only upgrade leaves an old worker without the Start route.

## Installation

Use an ARM64 GPU host with Docker Compose GPU support and the NVIDIA container runtime.
Provide the following files under `deploy/speech/models/` on that host. Weights and reference
audio are not distributed with this repository. Review license terms before use.

- `qwen3-asr-hf/` contains the Transformers-format Qwen/Qwen3-ASR-0.6B-hf checkpoint
  (tested revision 7f1569a48a89f3e3f4dc3a5c9d28bddd903bc76c).
- `harf-sy/` and `harf-sa/` hold the local Syrian and Saudi OmniVoice models with their
  configuration, tokenizers, weights and `audio_tokenizer/` directories.
- `voices/replica-sy.wav` and `voices/replica-sa.wav` are the synthetic reference clips.
  Their transcript must match the prompt in `server.py`. Do not use student recordings.

Ensure UID 1000 can read the model and worker files. Use the usual controller deployment
environment, with an inference key required and a controller built from this revision.
Run from the repository root. Create the internal network once.

```sh
docker network create --internal mirbad-audio
docker compose -p mirbad-speech -f deploy/speech/compose.yaml up -d --wait
docker compose -p mirbadllm -f deploy/compose.multinode.yaml -f deploy/speech/controller.yaml up -d --no-deps --wait master agent
```

Set `MIRBADLLM_SPEECH_ENABLED=1` in the host deployment env file for
`ci-deploy-multinode.sh` to keep the overlay on upgrades. For manual upgrades keep the
second compose file. Deploy the controller and agent before replacing an existing worker. Update
both Python files and the worker compose file together, then recreate the worker. The worker has no published
ports. Use a trusted HTTPS reverse proxy for remote clients. Keep the token on the application
server. To roll back, redeploy the previous controller image and original environment without
the overlay, then stop the speech Compose project.

## Contract

The authenticated `GET /v1/models` lists the audio models when the private worker is ready.
Use the same bearer token as for inference. Only the two routes below reach the worker.

- `POST /v1/audio/transcriptions` accepts multipart form fields `model=qwen3-asr-0.6b`,
  `language=ar` or `en`, and a mono PCM16 WAV `file` up to 60 seconds at 8, 16, 22.05,
  24, 44.1 or 48 kHz. Returns JSON with a `text` field.
- `POST /v1/audio/speech` accepts JSON with `model` set to `harf-arabic`, `voice` set to
  `sy` or `sa`, `input` containing Arabic text, and `response_format` set to `wav`.
  Returns 24 kHz mono PCM16 WAV. Send short sentences for low latency. Streaming clients
  can queue subsequent sentences during playback.

The endpoints do not accept arbitrary model paths, URLs, voice samples or custom prompts.
Invalid audio and unsupported voices return 400. An unavailable worker returns 503.
