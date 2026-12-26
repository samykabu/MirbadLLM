# Configuration

MirbadLLM reads standard ASP.NET Core configuration: `appsettings.json`, then environment variables, then command-line
arguments. The master's settings live in the `MirbadLLM` section. The same key has three spellings:

| Where | Spelling | Example |
|---|---|---|
| `appsettings.json` | nested JSON | `{ "MirbadLLM": { "Backup": { "Keep": 30 } } }` |
| Environment variable | `__` between levels | `MirbadLLM__Backup__Keep=30` |
| Documentation | `:` between levels | `MirbadLLM:Backup:Keep` |

The container deployment sets the environment variables from `deploy/.env` through the compose files, so most
operators only edit that file.

### Delete a model and reclaim disk space

Stop the model and delete it from its settings. MirbadLLM queues cleanup of the checkpoint and draft folders and the identified container image on that node. Shared artifacts stay available while another deployment references them. Docker keeps images that its containers still use. Pending cleanup retries when the node is online.

### Publish a saved benchmark

Set `MIRBADLLM_ALMANAC_PUBLISHER_TOKEN` in the master's private Compose environment to the credential issued for this installation. For a native master use `MirbadLLM__Almanac__PublisherToken`. Protect the console with its normal administrator login before enabling publication. A custom portal can be selected with `MIRBADLLM_ALMANAC_ORIGIN` (native setting `MirbadLLM__Almanac__Origin`). Use an HTTPS origin, or HTTP on loopback for local development.

Alternatively, open **Models → Saved runs → Publisher settings** and enter the portal operator's ten-minute pairing invitation. Paired credentials are saved in the master's encrypted token store. A new installation has its own publication history.

Under **Benchmarks → Scenario designer**, save a prompt revision. Open **Benchmark job runner**, choose the scenarios, targets, context windows and repetitions, then select **Check serving impact**. A target at its current context can keep serving. For a different context, the job can pause and restart the selected target with your approval, then restore the original settings. Select **Allow this benchmark to use the node’s memory reserve** before checking impact to make that reserve available to this job. The agent still checks memory admission. Each model restart has up to an hour by default, configurable using `MirbadLLM:Jobs:ScenarioStartupTimeout`. The preview names the deployments that can stay online, any capacity blocker and each proposed pause. To accept a pause, select **Allow only the listed deployments to pause for this run** and then **Queue benchmark job**.

For example, if Qwen is serving your editor and Inkling needs the same GPU, inspect the proposed pause before starting. The job runs the selected scenarios on each target, finishes one node before moving to the next and continues when the browser closes. Between deployments on the same node, the job unloads the one it finished and waits until the node's memory reading shows room for the next one (up to `MirbadLLM:Jobs:ScenarioMemorySettleTimeout`, two minutes by default). A deployment that cannot start, or fails, is recorded with its reason and the job continues with the next deployment. The Evidence Board lists each deployment that did not complete, the reason and what to do next. Cancel stops the remaining trials and starts restoration. Check the evaluation and restoration outcomes separately. **Retry serving restoration** retries an unfinished recovery when the node is available. An administrator can disable new scheduling pauses with `MirbadLLM:Jobs:AllowScenarioPauses=false`. Each response stays private. To collect files, request a JSON object with a `files` array containing a `name` and either UTF-8 `content` or canonical `base64` for binary files. Review a completed trial to publish its prompt and metrics, and choose whether to include its response or files. The portal accepts up to 256 KiB per snapshot.

MirbadLLM includes five private benchmark scenarios and makes them available at startup. Existing revisions and archives are preserved. In **Benchmark job runner**, select the scenarios and target deployments. **Use suite protocol** runs three trials per window. The invoice PNG, two sheet ranges from the same XLSX, and dispatch-rule task use 4096 tokens. The policy packet uses 4096, 16384 and 65536 with different evidence positions. The HTML game uses 8192 with a 4096-token output budget. The same trial prompt goes to each deployment. Input token counts depend on the model tokenizer. Requests use temperature zero with thinking disabled and no explicit seed.

Open a completed execution for trial scores, response text, elapsed time and time to first token. For the game, open **Review this output**, try the keyboard and pointer in the isolated preview, and count the five functional checks named in the brief. Record this count separately from clarity and playability. Use blind comparison for preferences. Edits create a private revision with the same suite fixtures, trial protocol and grading key. Create a new scenario for a different answer key.

**Archive or delete.** Archive a scenario in Scenarios, or a run in Saved runs, to take it out of the default lists: it keeps its results, cannot be started, and is listed under **Archived**, where **Unarchive** brings it back. A suite with an archived scenario cannot run until the scenario is unarchived. **Delete…** is permanent. The dialog counts the results and evidence items that go with it; deleting a scenario deletes the results made from it. **Clear the board…** on the Evidence Board under All jobs deletes every job and standalone record except those that are running or wait for recovery. What is published on Model Almanac stays there until you withdraw it.

**Test a document or image.** Choose a file under **Input attachments** and select **Add input**. A revision accepts four files of up to 4 MiB each. PNG, JPEG and WebP use vision input. For a PDF, select a page and either extract its text or render the page for vision. For Word, upload a DOCX. For Excel, upload an XLSX and select a worksheet range such as `Sales!A1:D20` (up to 4096 cells). The runner sends cell addresses and stored values, including cached formula results where available. To test a chart visually, attach its image. The console container includes Poppler. A native console installation needs `pdftotext` and `pdftoppm` on its service PATH to use PDFs.

For example, attach an invoice, enter **Return only a JSON object with the invoice ID and total**, then enter `{"invoice":"A17","total":120.50}` under **Expected answer fields**. Save the revision, select a compatible running model, and run it. Private executions show which fields matched, response text and timing. Vision runs list chat deployments tagged **vision** or **multimodal**. Their serving endpoint must also accept image content.

Publishing a scored trial includes the number of matched and checked fields. Field names and match results have a separate opt-in. Select individual original inputs to make them publicly downloadable. Sharing an original Office file shares the whole file, including content outside the tested range. Generated outputs have their own sharing control.

Open **Models → Saved runs**, select a completed benchmark, and choose **Preview export**. Inspect its fields and destination, then click **Publish to Model Almanac**. The receipt links to the public result. Retry after a timeout to recover the same link. Keep the installation's publisher identity stable when rotating its credential. Use **Check publication status → Confirm withdrawal** to remove a published snapshot and its downloads. Without a credential, local preview and JSON download are still available.

## `deploy/.env`

Copy `deploy/.env.example` to `deploy/.env` and adjust it. An installation from the published images keeps the same
settings in `.env` next to `compose.release.yaml`, starting from the release's `env.example`. The compose files read
these variables:

| Variable | Default | What it does |
|---|---|---|
| `DOCKER_GID` | none, required | Group id of `/var/run/docker.sock` (`stat -c %g /var/run/docker.sock`); the agent container joins this group to start model containers |
| `MIRBADLLM_PORT` | `8080` | Host port of the UI, `/api`, `/v1`, `/metrics`, `/mcp` and `/healthz` |
| `MIRBADLLM_ENROLL_PORT` | `8443` | Host port of the enroll listener that joining nodes use (multi-node compose file) |
| `MIRBADLLM_DATA` | `/srv/mirbadllm/data` | Master state: the registry, API keys, nodes, the CA, history. Owned by uid 1654 |
| `MIRBADLLM_MODELS` | `/srv/mirbadllm/models` | Checkpoints root, mounted at `/models` in the agent and the model containers |
| `MIRBADLLM_CACHE` | `/srv/mirbadllm/cache` | Download, compile and autotune caches |
| `MIRBADLLM_BACKUPS` | `/srv/mirbadllm/backups` | Scheduled backups, mounted at `/backups`. Owned by uid 1654 |
| `MIRBADLLM_MEMORY_RESERVE_GIB` | `8` | Memory kept free for the operating system and other workloads when admitting a model |
| `MIRBADLLM_VLLM_IMAGE` | a locally built image name | vLLM image for models without their own image; the agent's Hugging Face download helper runs in it too. Set it to an image the machine has |
| `MIRBADLLM_API_KEY` | empty | Optional static bearer key for `/v1`. Prefer keys created on the **Access** page |
| `MIRBADLLM_REQUIRE_API_KEY` | `false` | `true` = `/v1` requires a key even before the first key exists |
| `MIRBADLLM_ADMIN_PASSWORD` | empty | Password of the first Admin, user name `admin`, and the emergency way in after that. Empty on a new installation: the first visitor makes the first Admin ([users.md](users.md)) |
| `MIRBADLLM_MAIL_HOST`, `_PORT`, `_STARTTLS`, `_USER`, `_PASSWORD`, `_FROM`, and `MIRBADLLM_PUBLIC_URL` | empty: no mail | Mail for invites and forgotten passwords ([users.md](users.md#mail)) |
| `MIRBADLLM_BACKUP_PASSPHRASE` | empty | Encrypts the secrets section of scheduled backups. Empty = scheduled backups carry no secrets. Keep a copy elsewhere: a restore needs it |
| `MIRBADLLM_BACKUP_HOSTNAME` | `dgx-spark` | Host name written into backup file names |
| `MIRBADLLM_VERSION` | `latest` | Release of the published images that `compose.release.yaml` runs: `1.2.0`, or `1.2` for the newest 1.2.x. The compose files that build ignore it |

## Master settings

The settings below are the ones operators change most. Each class in the code documents the rest next to its
property.

| Key | Default | What it does |
|---|---|---|
| `MirbadLLM:VllmImage` | `vllm/vllm-openai:v0.34.0` | Default vLLM image (see `MIRBADLLM_VLLM_IMAGE`) |
| `MirbadLLM:MemoryReserveGiB` | `8` | Seed for each node's memory reserve on first boot |
| `MirbadLLM:AdminPassword` | empty | The first Admin's password and the emergency way in ([users.md](users.md)) |
| `MirbadLLM:Mail:*` | empty | Mail for invites and forgotten passwords ([users.md](users.md#mail)) |
| `MirbadLLM:RequireApiKey` | `false` | Require an API key on `/v1` from the start |
| `MirbadLLM:AutoStartOnRequest` | `false` | Start any stopped model when a request names it; the request waits until the model is ready or times out. A model's own **Start when a request names it** switch does the same for that model alone (see [Swap on demand](#swap-on-demand-per-model)) |
| `MirbadLLM:StartupTimeout` | `00:10:00` | How long a start may take before the model is marked Failed |
| `MirbadLLM:CrashRestart` | `true` | Restart a model whose process or container died on its own |
| `MirbadLLM:CrashRestartLimit` | `3` | Consecutive crashes after which automatic restarts pause |
| `MirbadLLM:MtpArchitectures` | empty | Model architectures the vLLM image can run with MTP speculative decoding; the tuner offers MTP only for these or for a saved MTP configuration |
| `MirbadLLM:Backup:DailyAt` | `03:00` | Time of the daily scheduled backup, in the container's local time (UTC unless you set `TZ`) |
| `MirbadLLM:Backup:Keep` | `14` | Number of scheduled backup files kept |
| `MirbadLLM:Backup:IncludeCa` | `true` | Put the master's CA into the encrypted section of a backup |
| `MirbadLLM:NodeApi:EnrollUrl` | the browser's host on port 8443 | Enroll listener URL written into join commands; set it when nodes reach the master by another name or port |
| `MirbadLLM:NodeApi:AgentBundleUrl` | the address the browser used | Base URL that join commands download agent bundles from |

## Swap on demand (per model)

Three settings on a model let a node that holds one model at a time serve several. Set them in the model editor under
**On demand**, with `PUT /api/models/{id}`, or with the MCP tools `mirbad_deploy_model` and `mirbad_update_model`. All
three are off by default. None is a launch argument, so a change applies at once and needs no restart.

| Setting in the editor | JSON field | Default | What it does |
|---|---|---|---|
| **Start when a request names it** | `startOnRequest` | `false` | A `/v1` request that names the model while it is Stopped or Failed starts it and waits until it is Ready or `MirbadLLM:StartupTimeout` passes. `MirbadLLM:AutoStartOnRequest` turns this on for every model |
| **Stop after idle (minutes)** | `idleStopMinutes` | not set: never | Stops the model once it has been Ready this many minutes without a request. The count starts at its last request, or at the moment it became Ready if it has had none. At least 1 |
| **May be stopped to make room** | `stopToMakeRoom` | `false` | When memory admission refuses a start on request, idle models on the same node that carry this setting are stopped, least recently used first, and the start is tried once more |

What to expect:

- The waiting request stays open while the model loads. llama.cpp and MLX suit this. vLLM, SGLang and NIM take 2–5
  minutes to start, so a client whose own timeout is shorter gives up before the answer arrives.
- A model with a request in flight, or with a request waiting for it to start, is never stopped. Neither is a model on
  a node where a benchmark or tuning job is running.
- Making room stops only as many models as the missing memory needs, and nothing when the idle models that may be
  stopped do not cover it. If the start still does not fit, the request gets 503 `model_not_ready`, as it does without
  these settings. Memory admission on the node is unchanged and decides every start.
- On a node with discrete GPUs, only models placed on the GPU that is short of memory are stopped. A refusal about
  host RAM on such a node stops nothing.
- A stopped model that a request starts stays in `/v1/models` and in Ollama's `/api/tags`, so a client with a model
  picker can choose it. A stopped model without the setting is left out, as before.
- A model stopped for being idle or to make room stays stopped after a node or master restart, like a model you
  stopped by hand. It starts again when a request names it (with start on request), when you start it, or at master
  boot if its **Start when the controller boots** switch is on.
- The idle count is kept in the master's memory. After a master restart it starts again for every running model.
- Both kinds of stop are written to the audit log as `model.stop`, with the actor `system:idle-stop` or
  `system:make-room`.

## Stable names

A client such as n8n or a bot is set up with one model name. When you test many models, every switch means opening
the client and changing that name. A stable name moves the choice into MirbadLLM: the client is set up once with a name
such as `home`, and you decide here which real model answers it.

```
POST /v1/chat/completions   {"model": "home", ...}
home  ->  [qwen-a, qwen-b, small-8b]     the list, in order
```

A stable name has an ordered list of models and one of two modes. You manage them on **Models**, in the **Stable
names** card under the table: each name with its mode, its list, and which model answers right now and why.

| Mode | Who answers |
|---|---|
| **Failover** (default) | The first model in the list that is Ready. A list of one pins the name to that model |
| **Balance** | Every Ready model in the list takes requests. **Least busy** (default) sends a request to the model with the fewest requests in flight through the router, ties going to list order. **Round robin** takes the models in turn |

In Balance mode, **Keep a conversation on one model** is on by default. Requests whose conversation starts the same
way go to the same model while it stays Ready, so that model's prompt cache is reused. "Starts the same way" means the
first system message and the first user message of a chat request, or the first 2,000 characters of a completion's
prompt. With the option off, every request is placed on its own. Embedding requests are always placed on their own.

What to expect:

- **The request runs as the real model.** The router picks the model, rewrites the request's `model` to that model's
  served name, and from there nothing differs from a request that named the model itself: maintenance windows, start
  on request, the default reasoning effort and the request statistics are the real model's. The answer carries the
  real model's name, and every proxied answer has the header `X-MirbadLLM-Model: <served name>`, so a log shows what
  answered.
- **A change applies to the next request.** Saving a list, or a model becoming Ready or stopping, takes effect on the
  next request. A request already running stays on its model. Nothing restarts.
- **Nothing in the list is Ready.** The router looks at the first model of the list only. If that model starts on
  request (its own switch or `MirbadLLM:AutoStartOnRequest`), the request starts it and waits, as a request naming
  that model would. Otherwise the answer is 503 `model_not_ready` naming the stable name and its list:
  `No model behind 'home' is ready: qwen-a (Stopped), qwen-b (Failed).`
- **One second try.** If the chosen model fails before anything was answered (its node cannot be reached, the node
  answers 502 or 503, or the model itself answers 503), the request goes once to the next model that can answer. It
  never moves after the answer started, and an error the model answered itself (400, 500) is passed on as it is.
- **Maintenance.** A model paused by a node's maintenance window is passed over like a model that is not Ready.
- **`<stable name>-nothink`** works as it does for a served name: the stable name is resolved first, then thinking is
  switched off on the model that was picked.
- **Models that always think.** Muse Glimmer and Mistral 5 on Basalt have no way to turn thinking off, so no `-nothink`
  name is listed for them. A request that turns it off anyway (that name, `enable_thinking: false`, Ollama's
  `"think": false`) is answered with their lowest reasoning effort, and the master logs it once per model.
- **Names.** A stable name is 1 to 100 letters, digits, `.`, `_`, `-` or `/`, and is matched without regard to case.
  It cannot be a model's served name or end in `-nothink`, and a model cannot be saved under a served name that is a
  stable name. The list needs at least one model.
- **Lists.** `GET /v1/models` keeps every real model and adds each stable name, marked with
  `"stable_name": {"mode": "failover", "models": ["qwen-a", "qwen-b"]}`. Its capabilities and context length are those
  of the model that answers now. Ollama's `/api/tags` lists the stable names too, with that model in
  `details.parent_model`. A stable name stays listed while nothing behind it is Ready, so a client that checks the
  list at startup still finds it. The Playground and **Access** offer the stable names next to the models.
- **A deleted model** stays in the list as its id, shown as Deleted, and is passed over. Remove it from the list in
  the card.

A stable name does not check that the models of a list are interchangeable. If one model of the list has a shorter
context, no tool calling or no vision, a request that needs it fails on that model and works on the others. Put
models in one list that your client can use the same way. A chat name and an embedding name are two stable names.

**The file.** The stable names are kept in `stable-names.json` in the master's data folder (`MIRBADLLM_DATA`). It is
included in backups and restored with them; a configuration import skips a stable name whose models are not all on
this master and says so. Every save and delete is written to the audit log as `stable-names.settings`. The file can
be edited by hand, and the next request reads it:

```json
{
  "names": [
    { "name": "home", "models": ["qwen-a", "qwen-b"], "mode": "failover" },
    { "name": "home-fast", "models": ["small-8b", "small-8b-pc"], "mode": "balance", "balancing": "leastBusy", "keepConversation": true }
  ]
}
```

`models` holds model ids, not served names. `mode` is `failover` or `balance`; `balancing` is `leastBusy` or
`roundRobin`; `keepConversation` is `true` or `false`. Only `name` and `models` are required. A file edited by hand
is not checked the way a save is: if it gives a stable name the served name of a model, the model wins.

**API and MCP.** `GET /api/stable-names` lists them with what each does right now, `GET /api/stable-names/{name}`
returns one, `PUT /api/stable-names/{name}` creates or replaces one
(`{"models": ["qwen-a"], "mode": "balance", "balancing": "roundRobin", "keepConversation": false}`), and
`DELETE /api/stable-names/{name}` removes it. They need a signed-in user like the rest of `/api`, and a change needs the Operator role. The MCP tools
are `mirbad_list_stable_names`, `mirbad_get_stable_name`, `mirbad_set_stable_name` and `mirbad_delete_stable_name`;
the last two need an **MCP Operator** key.

## MCP clients

The master exposes a stateless Streamable HTTP endpoint at `/mcp`. It has no environment-variable key setting: create revocable keys with the **MCP Read** or **MCP Operator** scope in **Access → API keys**. Keys without an MCP scope and browser credentials do not authenticate MCP. Requests are limited to 256 KiB and 120 per minute per server instance; tool pagination is capped at 100 items.

**Access → MCP** lists every tool and gives setup steps filled in with your address, plus a prompt that asks an agent to configure itself.

Use `bearer_token_env_var = "MIRBAD_MCP_KEY"` in Codex rather than static headers. For Claude Code, pass `--transport http` and a single-quoted `'Authorization: Bearer ${MIRBAD_MCP_KEY}'` header, so the saved configuration holds a reference to the variable, not the key. Claude Desktop connectors connect from Anthropic's cloud, so they need a public HTTPS URL and a `Bearer` value under **Request headers**, which is in beta. On a private network, use the `mcp-remote` community bridge in `claude_desktop_config.json`; that file then holds the key as plain text. Never put credentials in query strings.

MirbadLLM serves plain HTTP for trusted LAN deployment. Bearer credentials are visible to anyone able to intercept that traffic. For access beyond a trusted LAN, terminate TLS at a reverse proxy, restrict source networks, and configure clients with the resulting HTTPS `/mcp` URL.

## Ollama clients

The master answers Ollama's API on its main port, the port of the UI and `/v1` (8080 by default; Ollama's own default
is 11434), for clients that have an Ollama setting and no OpenAI one. Point the client at `http://<host>:8080`. The
**Access** page has the settings for your address under **Client settings > Ollama**. There is nothing to switch on.

A chat, generate or embedding request is translated to its `/v1` form and takes the `/v1` path through the router, so
model resolution, the `<served-name>-nothink` names, maintenance windows, start-on-request and the request statistics
behave as they do there.

| Route | What it does |
|---|---|
| `POST /api/chat` | Chat completion (`/v1/chat/completions`): messages, base64 `images`, `tools` and tool results, `think`, `format` |
| `POST /api/generate` | The prompt, with `system` when given, as a chat completion; with `raw: true` a plain completion (`/v1/completions`) |
| `POST /api/embed`, `POST /api/embeddings` | Embeddings (`/v1/embeddings`) |
| `GET /api/tags` | The models `/v1/models` lists: the Ready ones, and the stopped ones a request starts |
| `GET /api/ps` | The Ready models with their context length |
| `POST /api/show` | A model's capabilities and details. For a chat template supporting low, medium and high, select **Default reasoning effort for chat requests** in the model settings to advertise those levels and the selected default in `thinking.values` and `thinking.default`. With **Runtime default**, the levels are unknown and omitted. The virtual `-nothink` alias reports only `false`. |
| `GET /api/version` | MirbadLLM's version |

**API key.** The rule is the one of `/v1`: open until the first key exists (unless `MIRBADLLM_REQUIRE_API_KEY=true`),
then `Authorization: Bearer <key>` with a key that has the **Inference** scope. A client that cannot send that header
works only while no key is required. The `ollama` command line is such a client: `OLLAMA_HOST=http://<host>:8080`
points it at the master, and it has no setting for a bearer key. `ollama list`, `ollama ps`, `ollama show` and
`ollama run` were checked with version 0.40.16.

**Model names.** Clients send the served name, as on `/v1`. Ollama clients append `:latest` to a name without a tag,
so `<served-name>:latest` is accepted when no model is served under that exact name and `<served-name>` is.

**Streaming.** Answers stream as newline-delimited JSON unless the request says `"stream": false`, as with Ollama.

**Options.** `temperature`, `top_p`, `top_k`, `min_p`, `seed`, `stop`, `presence_penalty`, `frequency_penalty` and
`num_predict` (as `max_tokens`) are passed on. Boolean `think` controls `chat_template_kwargs.enable_thinking`.
Deployments with a configured reasoning effort advertise `low`, `medium`, and `high` and their default in `/api/show`.
Use these level names with `/api/chat` or templated `/api/generate`. The request returns 400 with the accepted values when the level is unsupported.
`format` becomes `response_format`: JSON mode for `"json"`, a JSON
schema for a schema. Fields with no OpenAI equivalent are ignored without an error: `num_ctx` and the other load-time
options (the context length is the model's own setting in MirbadLLM), `repeat_penalty`, `keep_alive`, `truncate`,
`template` and `context`.

### Qualifying a staged deployment

On the staging console, start a Qwen SGLang deployment and confirm that it is Ready. Open the model’s **Overview**
and select **Check chat support** in **Capabilities**. The same panel offers checks for the deployment’s other tasks.
The admin endpoint
`GET /api/models/{id}/qualification` shows the configured task and cached evidence. Inference clients can request
task states and probe summaries with `GET /v1/models?include=mirbad`. Run one bounded request with
`POST /api/models/{id}/qualification/Chat` using the same authenticated admin session. The endpoint uses the deployed
model's agent data path. It records the runtime, launched configuration digest, time and outcome. A changed digest
requires a new probe. Offline or unreachable deployments report evidence as unavailable. A rejection or malformed
response suppresses the tested capability for that digest until a later explicit probe succeeds.

After chat succeeds, run one short text scenario with a 4,096-token window. Verify that its trial records the SGLang
context and that the original deployment recovers. Then use the tuning preview to select a single reversible SGLang
candidate. Compare the effective setting and verify the baseline recovery before considering **Apply**. Probe
`Vision`, `ToolCalling`, `Embedding` and `Reranking` separately on suitable staging deployments. Run the vision probe
against a text-only staging model to verify that an unsupported image request does not qualify vision.

**Numbers.** `prompt_eval_count` and `eval_count` are the token counts the runtime reports. `total_duration` is
measured on the master, from the request's arrival to the end of the answer. `prompt_eval_duration` and
`eval_duration` are present only when the runtime's answer carries them (llama.cpp's `timings`); otherwise they are
left out, and `load_duration` always is. In `/api/ps` `expires_at` is a date far in the future, which `ollama ps`
shows as "Forever": Ollama's keep-alive unloads nothing here. The registry stores no file size, digest or modification time, so in
`/api/tags` `size` is 0 and `modified_at` is the zero time. `digest` is the SHA-256 of the served name, a stand-in:
`ollama list` shortens the digest to 12 characters and fails on an empty one. `details` carries only what the
registry holds: `gguf` as the format of a llama.cpp model, and the quantization when the model definition sets one.

**Not offered.**

- `/api/pull`, `/api/push`, `/api/create`, `/api/copy` and `/api/delete` answer 501 with an error that points to the
  **Models** page. Models are added and removed there, or through the admin API.
- A request to unload a model (`keep_alive: 0` with an empty prompt) is refused. Stop the model on **Models**.
- A load request (an empty prompt or message list) is answered for a model that is Ready. It does not start a stopped
  model. With `MirbadLLM:AutoStartOnRequest`, the first chat or generate request starts it.
- `suffix` (fill-in-the-middle) on `/api/generate` is refused with 400.
- The root path serves the UI, so a client that checks it for Ollama's "Ollama is running" text does not find it,
  and nothing listens on port 11434. A client that needs either one needs a reverse proxy in front. `HEAD /` is
  answered with 200 and no key, because the `ollama` command line sends it before every command.

Errors use Ollama's shape, `{"error": "<message>"}`, with the status code `/v1` would have answered.

## Node agent settings

Each agent reads its own `agent.json` (section `Agent`), written by the installer. The examples in
`deploy/agent/` show every field the installers set:

- `deploy/agent/agent.dgx.json`: the agent container on a DGX Spark-style unified-memory host
- `deploy/agent/agent.linux.example.json`: a Linux PC with discrete NVIDIA GPUs (systemd service)
- `deploy/agent/agent.windows.example.json`: a Windows PC (Windows service, llama.cpp processes)
- `deploy/agent/agent.macos.example.json`: an Apple Silicon Mac (LaunchDaemon, llama.cpp and MLX)

In the agent container, environment variables with the prefix `MIRBADLLM_AGENT_` override `agent.json`, for example
`MIRBADLLM_AGENT_Agent__MemoryReserveGiB=8`. The operator guides explain the node settings that the master manages
from the node's page, such as the memory reserve and approved images. `Agent:EnableNim=true` opts a Linux/DGX agent
into NIM capability reporting only when `ApprovedImages` also contains at least one pinned repository digest; NIM
launches always require an explicit model image and matching approved digest.

For container models, select `ghcr.io/ggml-org/llama.cpp:server-cuda-b12375` for NVIDIA llama.cpp or
`lmsysorg/sglang:v0.5.23` for SGLang. Use the matching repository digest on nodes that require image approval.
For NIM, choose the image tag for the model and GPU from the [NVIDIA support matrix](https://docs.nvidia.com/nim/large-language-models/latest/reference/support-matrix.html).
An existing model with its own image or an existing per-node default keeps that selection until you edit it.

## Development settings

`src/MirbadLLM.Web/appsettings.Development.json` puts the master's data in `./.data` and points the enroll listener and
the bootstrap agent at loopback. Two switches exist only for development, and both refuse to start outside the
`Development` environment: the agent's `DevFakeRuntime` (fake models, no Docker or GPU) and the master's
`MirbadLLM:DevJoinTokens`. See [setup.md](setup.md#development-fleet).

## Hugging Face LAN mirror

| Key | Default | Behaviour |
|---|---|---|
| `MirbadLLM:HuggingFace:Endpoint` | `https://huggingface.co/` | Fleet download default and the master’s repo inspection origin |
| `Agent:HuggingFace:Endpoint` | Fleet default | Overrides the master for downloads on this node. Set the official Hub explicitly to opt out |
| `MirbadLLM:HuggingFace:Trust`, `Agent:HuggingFace:Trust` | `FleetCa` for custom origins, `System` for the official Hub | Select the fleet roots or system public roots for that origin |
| `MirbadLLM:HubMirror:Enabled` | `false` | Enables the master’s dedicated HTTPS listener |
| `MirbadLLM:HubMirror:Port` | `8444` | Port inside the master container |
| `MirbadLLM:HubMirror:ModelsRoot` | Unset | Absolute path to the read-only bootstrap node models mount in the master |

Use an absolute HTTPS origin with no credentials, query, fragment or path prefix. Agents
advertising `downloads.hf-endpoint` accept the fenced fleet setting per operation.
An older agent uses the official Hub. A node override works with an older master.
Token-bearing jobs go directly to the official Hub. The mirror authorizes anonymous
public files for up to five minutes. A size-matching local file can be served
while a bounded background worker verifies its digest. A failed verdict sends
later requests for that file identity to the Hub. Consumers pin the official
commit, verify files before completion, and retry suspect mirror bytes at the
official origin.

### Enable the mirror listener

Add `models.lan` to `MirbadLLM:Enrollment:ListenerAddresses` alongside any existing
enrollment names. Configure LAN DNS and the Docker network so the master, agents and
helpers can reach the same name. Bind the host port to the fleet interface and limit
ingress to fleet clients. The dedicated listener uses the rotating enrollment server
certificate and the models mount is read-only. Add this override to either Compose
deployment file, replacing the LAN bind address and preserving the enrollment names
for your deployment.

```yaml
services:
  master:
    ports:
      - "${MIRBADLLM_LAN_BIND:?set the fleet LAN bind address}:8444:8444"
    volumes:
      - "${MIRBADLLM_MODELS:-/srv/mirbadllm/models}:/mirror-models:ro"
    environment:
      MirbadLLM__HuggingFace__Endpoint: https://models.lan:8444/
      MirbadLLM__HubMirror__Enabled: "true"
      MirbadLLM__HubMirror__ModelsRoot: /mirror-models
      MirbadLLM__Enrollment__ListenerAddresses__0: mirbadllm
      MirbadLLM__Enrollment__ListenerAddresses__1: localhost
      MirbadLLM__Enrollment__ListenerAddresses__2: models.lan
```

Docker agents need `Agent:CacheRoot` and `Agent:CacheHostPath` to refer to the same
cache mount from the agent and daemon. A fleet mirror helper reads a per-job public
CA bundle through a read-only bind. Let active downloads finish before removing
the endpoint, listener, or models mount.

## Model move bandwidth

| Key | Default | Behaviour |
|---|---|---|
| `MirbadLLM:Moves:MaxTransferMiBPerSecond` | `64` | Positive integer. Per-node checkpoint relay budget in MiB/s, charging both legs of a remote-to-remote copy |

A move uses the existing master-to-agent mTLS connections. See [Move](multinode/operations-p2.md#62-move).
