using MirbadLLM.Core;

namespace MirbadLLM.Web;

/// <summary>What a field's info panel shows: what it is, why it matters, and a concrete example.</summary>
public sealed record FieldHelpText(string What, string Why, string Example);

/// <summary>
/// Every field-level help text of the model editor (Model settings and Add model), in one place so the wording is
/// reviewable and testable. The texts describe the product and name no installation (changes.md B 30): no particular
/// node, board or measurement session; the labels and hints of the form name the node the user picked.
/// <see cref="ByField"/> maps each field's <c>data-testid</c> to its help (changes.md "new 9", review MO-13).
/// The llama.cpp and MLX fields keep their texts in <see cref="LlamaCppFieldHelp"/> and <see cref="MlxFieldHelp"/>.
/// </summary>
public static class ModelFieldHelp
{
    // --- Source (Add model) ---

    public static readonly FieldHelpText SourceMode = new(
        What: "Where the model files come from: a folder already on the node, a download from Hugging Face, or a recipe file.",
        Why: "A folder is used as it is; a download fetches a repo to the node first; a recipe file fills in the runtime, the repo " +
             "and the measured settings.",
        Example: "A folder on the node for a checkpoint copied there before; a download for a new release.");

    public static readonly FieldHelpText RepoId = new(
        What: "The Hugging Face repository to download: \"{owner}/{name}\".",
        Why: "It is also saved as the model's source, so a restore or a move can fetch it again. A wrong id fails before any " +
             "file is downloaded.",
        Example: "owner/Example-QA-7B.");

    public static readonly FieldHelpText Revision = new(
        What: "A branch, tag or commit of the repo. Empty means the repo's default branch.",
        Why: "Pinning it makes a later download fetch the same files, even when the repo changes.",
        Example: "main, or a commit id.");

    public static readonly FieldHelpText Token = new(
        What: "A saved Hugging Face access token, picked by name (Access, Tokens).",
        Why: "A gated or private repo answers 401 or 403 without it. The token's value is read only when the download starts, is " +
             "passed to it as HF_TOKEN, and never leaves the server: it is not logged and not sent to the browser.",
        Example: "hf-personal, for a gated repo. A public repo needs none.");

    public static readonly FieldHelpText Folder = new(
        What: "The folder the files are downloaded into, under the node's models root.",
        Why: "It becomes the model path, so it must be unique. Left empty, it is the part of the repo id after the last \"/\".",
        Example: "example-qa-7b.");

    public static readonly FieldHelpText SourceFolder = new(
        What: "The checkpoint folder under the node's models root.",
        Why: "The runtime loads the model from it, and its files (config.json, the weights, a GGUF header) fill in the next steps.",
        Example: "example-qa-7b.");

    public static readonly FieldHelpText GgufVariant = new(
        What: "The quantization to download from a GGUF repo. It keeps the split files of that variant together.",
        Why: "A GGUF repo holds many quantizations; picking one downloads only its files. Smaller variants need less memory and " +
             "answer a little worse.",
        Example: "Q4_K_M for a middle ground; Q8_0 is closer to full quality and larger.");

    public static readonly FieldHelpText AllowPatterns = new(
        What: "File patterns to download, separated by commas. Every other file of the repo is skipped.",
        Why: "Narrowing them skips files the runtime never reads, such as other formats or sample images.",
        Example: "*.json, *.safetensors, tokenizer*.");

    public static readonly FieldHelpText RecipeFile = new(
        What: "A recipe: a measured, published setup of one model, as a .recipe.json file.",
        Why: "It fills in the runtime, the repo and revision, the context and the concurrency that were measured. A node that " +
             "lacks the recipe's runtime or image is named before anything is created.",
        Example: "example-qa-7b.recipe.json.");

    // --- Identity ---

    public static readonly FieldHelpText Id = new(
        What: "The short name MirbadLLM uses in addresses, logs and backups: lowercase letters, digits and hyphens, up to 40 characters.",
        Why: "Results and files are filed under it, so it can't change once the model exists. The container is named ss-{id}.",
        Example: "example-qa-7b.");

    public static readonly FieldHelpText ServedName = new(
        What: "The model name API clients send in the \"model\" field on /v1.",
        Why: "The router matches requests by this name, and /v1/models lists it. Renaming it breaks every client that still sends " +
             "the old name. Two models can't share one.",
        Example: "example-8b-instruct.");

    public static readonly FieldHelpText ReasoningEffort = new(
        What: "The reasoning effort a chat request gets when it names none.",
        Why: "It needs a checkpoint or chat template that supports effort levels; otherwise it has no effect. A request that names " +
             "its own effort keeps it.",
        Example: "low, for a fast assistant.");

    public static readonly FieldHelpText ThinkingOff = new(
        What: "What a request that turns thinking off (enable_thinking: false) sends to the runtime.",
        Why: "The switch passes the request's enable_thinking false through. Lowest effort removes it and sends reasoning_effort low " +
             "instead, for a model whose chat template has no off and misreads the switch. A request that names its own effort is " +
             "left alone. The router applies it to the next request: no restart.",
        Example: "Lowest effort, for a model that keeps thinking when a client turns thinking off.");

    public static readonly FieldHelpText AlmanacFamily = new(
        What: "The family this model belongs to on Model Almanac. Up to 120 characters.",
        Why: "Published results are grouped by it. It is optional and changes nothing on the node.",
        Example: "Gemma 3 12B.");

    public static readonly FieldHelpText AdvertisedContext = new(
        What: "The largest context the checkpoint says it supports, in tokens.",
        Why: "It is published with results. It is not the context the model is served with: that is Context per request.",
        Example: "40,960.");

    public static readonly FieldHelpText ModelPath = new(
        What: "The checkpoint folder under the models root of the node (mounted read-only at /models in a container).",
        Why: "The runtime loads the model from here; a wrong folder fails at start.",
        Example: "example-8b.");

    // --- Memory and context (one name per setting on every runtime, SettingNames) ---

    public static readonly FieldHelpText MemoryBudgetGiB = new(
        What: "The memory MirbadLLM sets aside for this model, in GiB: weights, KV cache and runtime overhead.",
        Why: "It is checked against the node's free memory before the model starts; a start that does not fit asks first. vLLM on " +
             "unified memory gets it as --gpu-memory-utilization (the budget divided by the node's total), and it must hold at " +
             "least one request of the full context, or vLLM refuses to start.",
        Example: "24.0 GiB for a 15.9 GiB checkpoint.");

    public static readonly FieldHelpText ContextPerRequest = new(
        What: "The longest prompt plus answer one request may use, in tokens.",
        Why: "A larger context needs more KV cache memory; a request longer than this is refused, not cut. The choices stop at " +
             "what the checkpoint says it supports.",
        Example: "32,768.");

    public static readonly FieldHelpText ConcurrentRequests = new(
        What: "How many requests the model works on at the same time.",
        Why: "More raises total throughput and memory use, and slows each single request. Each request holds its own share of " +
             "the KV cache.",
        Example: "16.");

    public static readonly FieldHelpText KvCacheType = new(
        What: "The number format of the KV cache: auto (the weights' format) or a smaller one such as fp8.",
        Why: "The KV cache, not the weights, usually limits how much context fits. A smaller format holds more context in the " +
             "same memory, at a small quality cost.",
        Example: "fp8.");

    public static readonly FieldHelpText Quantization = new(
        What: "Quantizes full-precision weights while the model loads. None means the checkpoint is already quantized.",
        Why: "FP8 roughly halves the weight memory of a BF16 checkpoint, at a small quality cost and a longer start.",
        Example: "fp8 for a BF16 checkpoint; None for an NVFP4 or FP8 checkpoint.");

    public static readonly FieldHelpText MaxModelLen = ContextPerRequest;

    public static readonly FieldHelpText MaxNumSeqs = ConcurrentRequests;

    public static readonly FieldHelpText KvCacheDtype = KvCacheType;

    public static readonly FieldHelpText MaxNumBatchedTokens = new(
        What: "The most tokens vLLM processes in one step across all requests (--max-num-batched-tokens); also the chunk size of a long prompt.",
        Why: "Higher reads long prompts faster and makes other requests' next tokens wait longer behind them. Default lets vLLM pick.",
        Example: "8,192.");

    public static readonly FieldHelpText TensorFoldContext = new(
        What: "The longest prompt plus answer one request may use, in tokens (TensorFold --context).",
        Why: "TensorFold reserves a full context window for each concurrent request when it starts.",
        Example: "32,768.");

    public static readonly FieldHelpText TensorFoldSlots = new(
        What: "How many requests TensorFold serves at the same time (--parallel).",
        Why: "Each one adds a full context window to the memory used. A request that finds every slot taken is refused.",
        Example: "8.");

    public static readonly FieldHelpText TensorFoldKv = new(
        What: "The number format of TensorFold's KV cache (--kv-cache).",
        Why: "A smaller format holds more context in the same memory. auto is sent as fp8.",
        Example: "fp8.");

    // --- Parsers ---

    public static readonly FieldHelpText ToolCallParser = new(
        What: "The vLLM parser that turns the model's raw output into OpenAI tool calls.",
        Why: "Model families write tool calls in different formats; a wrong parser returns them as plain text.",
        Example: "hermes, or qwen3_coder for Qwen3 coder models.");

    public static readonly FieldHelpText ReasoningParser = new(
        What: "The vLLM parser that moves the model's thinking into reasoning_content.",
        Why: "Without it the thinking is printed inside the answer. Leave it unset for a family that is not in the list.",
        Example: "qwen3.");

    // --- Performance ---

    public static readonly FieldHelpText EnablePrefixCaching = new(
        What: "Keeps the processed start of earlier prompts. On passes --enable-prefix-caching, Off --no-enable-prefix-caching, " +
              "vLLM default neither.",
        Why: "Agents and long system prompts answer much faster when their start is already processed.",
        Example: "On.");

    public static readonly FieldHelpText AsyncScheduling = new(
        What: "Lets vLLM schedule the next step while the GPU works. On passes --async-scheduling, Off --no-async-scheduling, " +
              "vLLM default neither.",
        Why: "It can raise throughput under load; whether it helps depends on the model.",
        Example: "vLLM default.");

    public static readonly FieldHelpText MambaCacheMode = new(
        What: "How the recurrent state of a hybrid (Mamba or linear-attention) model is cached (--mamba-cache-mode).",
        Why: "Only hybrid architectures have this state. Prefix caching on a hybrid model needs it cached at block boundaries (align).",
        Example: "align, with prefix caching on.");

    public static readonly FieldHelpText CompilationConfig = new(
        What: "Other keys of vLLM's compilation config, as a JSON object, merged with the CUDA graph mode into one argument.",
        Why: "For options that have no field of their own. A raw --compilation-config in Extra args would override the graph mode.",
        Example: "{\"mode\":3}.");

    public static readonly FieldHelpText CudaGraphMode = new(
        What: "How vLLM captures the model into CUDA graphs.",
        Why: "It changes speed and start time. Some boards fail with FULL graphs and speculative decoding together; PIECEWISE " +
             "avoids that, and the form offers it when MTP is on.",
        Example: "PIECEWISE.");

    // --- Speculative decoding ---

    public static readonly FieldHelpText SpeculativeEnabled = new(
        What: "Drafts several tokens ahead and verifies them in one step.",
        Why: "It is faster when most drafts are accepted, and slower when they are not. It needs a method the runtime image " +
             "supports: a save only proves the settings are valid, so check it with a benchmark.",
        Example: "MTP with 1 token.");

    public static readonly FieldHelpText SpeculativeMethod = new(
        What: "How the draft tokens are produced: mtp, ngram, or a draft model.",
        Why: "MTP uses the checkpoint's own extra head and needs a checkpoint that has one; n-gram looks the next tokens up in " +
             "the prompt; a draft model predicts them. Left empty, vLLM reads the method from the draft model.",
        Example: "mtp.");

    public static readonly FieldHelpText SpeculativeNumTokens = new(
        What: "How many tokens are drafted per step.",
        Why: "More is faster while drafts are accepted, slower when they are not.",
        Example: "2.");

    public static readonly FieldHelpText SpeculativeDraftModel = new(
        What: "The small model that drafts tokens, as the container sees it under /models.",
        Why: "It must be on the node. List it under Extra checkpoints so a move or a restore takes it along.",
        Example: "/models/example-8b-draft.");

    public static readonly FieldHelpText SpeculativeExtra = new(
        What: "Any other key of vLLM's speculative config, as a JSON object, merged with the fields above.",
        Why: "For options that have no field of their own; they are kept as typed.",
        Example: "{\"moe_backend\":\"triton\"}.");

    public static readonly FieldHelpText SglangSpeculativeEnabled = new(
        What: "SGLang speculative decoding: a draft proposes several tokens and the model verifies them in one step.",
        Why: "It is faster when most drafts are accepted. Whether it works depends on the SGLang image and the drafter, and only a " +
             "start shows that.",
        Example: "EAGLE3 with an EAGLE3 draft checkpoint listed under Extra checkpoints.");

    public static readonly FieldHelpText SglangSpeculativeAlgorithm = new(
        What: "How SGLang drafts tokens (--speculative-algorithm).",
        Why: "Each needs a matching draft model: DFLASH a DFlash checkpoint, EAGLE and EAGLE3 an EAGLE checkpoint, STANDALONE a " +
             "small ordinary model. NGRAM needs none.",
        Example: "EAGLE3.");

    public static readonly FieldHelpText SglangSpeculativeDepth = new(
        What: "How much is drafted per step: --speculative-num-draft-tokens for DFLASH and NGRAM, --speculative-num-steps for EAGLE, " +
              "EAGLE3 and STANDALONE.",
        Why: "More is faster while drafts are accepted; a drafter's block size also limits it.",
        Example: "3 for EAGLE3, 16 for DFLASH.");

    public static readonly FieldHelpText SglangSpeculativeDraftModel = new(
        What: "The draft checkpoint as the container sees it under /models. Empty for NGRAM.",
        Why: "It must be on the node. List the same folder under Extra checkpoints: a move is refused without it.",
        Example: "/models/example-8b-draft.");

    public static readonly FieldHelpText TensorFoldSpeculative = new(
        What: "How TensorFold drafts tokens: dflash2 with a draft checkpoint, or dspark with the checkpoint's bundled draft head.",
        Why: "dflash2 needs a draft model on the node; dspark needs none. TensorFold reads the draft depth from the checkpoint.",
        Example: "dflash2.");

    public static readonly FieldHelpText TensorFoldDraftModel = new(
        What: "The dflash2 draft checkpoint under /models inside the TensorFold container.",
        Why: "It must be on the node. List the same folder under Extra checkpoints so a move or a restore takes it along.",
        Example: "/models/example-8b-dflash2.");

    // --- Server, image and container ---

    public static readonly FieldHelpText Image = new(
        What: "The container image the model runs in. Empty uses the node's default image for the runtime.",
        Why: "It decides the runtime version and which options work. A node pulls the image at the model's start when it lacks it.",
        Example: "The node's default image.");

    public static readonly FieldHelpText ImageDigest = new(
        What: "The image's sha256 digest: sha256: and 64 hex characters.",
        Why: "A node that runs only approved digests refuses an image without one. Changing it needs a restart.",
        Example: "sha256:4f0c… as printed by docker buildx imagetools inspect.");

    /// <summary>The image of a container runtime (SGLang, NIM, TensorFold, Basalt); <see cref="Image"/> is vLLM's.</summary>
    public static readonly FieldHelpText ContainerImage = new(
        What: "The container image the runtime runs in, with its tag.",
        Why: "MirbadLLM owns the model path, served name, host and port; the image decides the runtime's version.",
        Example: "lmsysorg/sglang with a pinned tag rather than latest.");

    public static readonly FieldHelpText ContainerImageDigest = new(
        What: "The sha256 digest the image must match.",
        Why: "A node that only runs approved images refuses an image without a digest it knows.",
        Example: "sha256:… copied from the registry page of that tag.");

    public static readonly FieldHelpText ContainerExtraArgs = new(
        What: "More flags for the server, one flag and its value per line.",
        Why: "They are appended last, after the flags MirbadLLM sets.",
        Example: "--mem-fraction-static 0.8");

    public static readonly FieldHelpText ExtraArgs = new(
        What: "Raw arguments appended after the ones MirbadLLM builds, one per line.",
        Why: "For options that have no field. A flag that has a field is moved into it on save, in any spelling, because a raw " +
             "copy would override the field; a flag MirbadLLM owns is refused.",
        Example: "--log-level debug.");

    public static readonly FieldHelpText ContainerEnv = new(
        What: "Variables set inside the container, one NAME=value per line.",
        Why: "Images read options from them. A secret belongs in Secret variables, where its value is never shown.",
        Example: "NCCL_P2P_DISABLE=1.");

    public static readonly FieldHelpText SecretEnv = new(
        What: "Variables whose value comes from a saved token, one NAME=token-name per line.",
        Why: "The value is read on the server when the model starts and is never shown in the portal; a name that matches no " +
             "saved token refuses the save.",
        Example: "NGC_API_KEY=ngc-team.");

    public static readonly FieldHelpText RegistryToken = new(
        What: "The saved token used to log in to the image's registry. The registry is the image's own host.",
        Why: "A private image can't be pulled without it. Empty pulls without a login.",
        Example: "ngc-team, for an image on nvcr.io.");

    public static readonly FieldHelpText RegistryUsername = new(
        What: "The user name for the registry login.",
        Why: "Most registries that take a token expect a fixed name. Empty sends $oauthtoken.",
        Example: "$oauthtoken.");

    public static readonly FieldHelpText BasaltPack = new(
        What: "The .basalt file Basalt serves, in the model folder.",
        Why: "Basalt loads one pack; without it the model is refused at save.",
        Example: "model.basalt.");

    public static readonly FieldHelpText BasaltShortRead = new(
        What: "Basalt's --short-read: prompt parts up to this many tokens are read through decode windows.",
        Why: "Empty leaves Basalt's default (64); 0 reads every part through the batched prompt path. It is a launch argument, so " +
             "it needs a restart.",
        Example: "Empty.");

    public static readonly FieldHelpText BasaltVision = new(
        What: "Whether Basalt reads images (--vision): off, in the engine (dynamic) or on the CPU.",
        Why: "A vision pack answers text only while it is off. Off sends no flag.",
        Example: "Off for a text model.");

    public static readonly FieldHelpText BasaltReasoningEffort = new(
        What: "Basalt's --reasoning-effort: the effort for a request that names no effort, thinking switch or budget.",
        Why: "Empty lets the model's chat template decide. It needs Basalt 0.10.0 or later; a node with an older Basalt, or a native " +
             "Basalt under an older agent, refuses it. It is a launch argument, so it needs a restart.",
        Example: "medium.");

    public static readonly FieldHelpText BasaltSpecDepth = new(
        What: "Basalt's --spec: the draft depth, verify windows of at most this many tokens, 0 to 16. 0 or 1 turns drafting off.",
        Why: "Empty lets the pack's drafter decide. It needs Basalt 0.10.0 or later; a node with an older Basalt, or a native Basalt " +
             "under an older agent, refuses it. It is a launch argument, so it needs a restart.",
        Example: "Empty; 0 to measure the model without drafting.");

    public static readonly FieldHelpText PinnedImage = new(
        What: "The local image id the image tag named when the recipe image refresh last finished. It is set by the refresh, never typed.",
        Why: "While the node reports the tag on another image the model says Image changed and a start is refused. Refresh the " +
             "recipe image to pin the new build. Saving another image drops the pin.",
        Example: "sha256:4f1c….");

    public static readonly FieldHelpText BasaltKv = new(
        What: "The number format of Basalt's KV cache (--kv). auto sends no flag.",
        Why: "A smaller format holds more context in the same memory, at a small quality cost.",
        Example: "auto.");

    // --- Start and stop ---

    public static readonly FieldHelpText AutoStart = new(
        What: "Starts the model when the controller boots.",
        Why: "A model people rely on is back after a reboot without anyone pressing Start. Without it the model stays stopped " +
             "until someone starts it, or a request names it when it starts on request.",
        Example: "On for the main chat model.");

    public static readonly FieldHelpText StartOnRequest = new(
        What: "Starts a stopped model when a request names it. The request waits until the model is Ready, then gets its answer.",
        Why: "Several models can share one node's memory, loaded only while used. The wait is the model's start time, up to the " +
             "startup timeout (10 minutes unless configured). llama.cpp and MLX suit this; vLLM, SGLang and NIM take 2–5 minutes " +
             "to start, so a waiting client may time out. The AutoStartOnRequest setting turns this on for every model; this " +
             "switch turns it on for one. Off, the client gets 503 model_not_ready.",
        Example: "On for a rarely used llama.cpp model.");

    public static readonly FieldHelpText IdleStopMinutes = new(
        What: "Stops the model after this many minutes without a request. Empty: it is never stopped for being idle.",
        Why: "A stopped model gives its memory back to the node. The count starts at the last request, or when the model became " +
             "Ready if it has had none. It is not stopped while a request is in flight or a benchmark or tuning job runs on its " +
             "node. An idle stop counts as a stop: the model does not come back after a restart of the node or the controller.",
        Example: "30, on a model that starts on request.");

    public static readonly FieldHelpText StopToMakeRoom = new(
        What: "Lets MirbadLLM stop this model when another model on the same node needs its memory to start on request.",
        Why: "When a start on request does not fit, the router stops idle models that have this on, least recently used first and " +
             "only as many as needed, then tries once more. A model with a request in flight is never stopped; on a node with " +
             "separate GPUs only models on the GPU that is short count. Without it, a start that does not fit is refused.",
        Example: "On for a model that starts on request.");

    // --- Tags ---

    /// <summary>The ten built-in tags and what each means (they were tooltips on the tag buttons; changes.md new 9).</summary>
    public static readonly FieldHelpText Tags = new(
        What: "Labels that say what the model can do: the built-in ones and your own, lowercase letters, digits or hyphens, up to " +
              "24 characters, at most 12 per model.",
        Why: "They filter the model list and tell the Playground and the checks which abilities to offer. Changing them never " +
             "restarts the model. Suggested tags come from the parsers, the extra args and the checkpoint's config.json, and are " +
             "applied only when you pick them. When the tags contradict what the model's checks found, the reason is printed under them.",
        Example: "Chat: generates text. Reasoning: thinks first. Tool calling: returns tool calls. Vision: reads images. " +
                 "Multimodal: more than one input kind. Embedding: text to vectors. Reranker: scores documents. Code: tuned for " +
                 "code. Speculative: decodes speculatively. Planner: plans or routes work.");

    // --- Source (Settings) ---

    public static readonly FieldHelpText SourceRepo = new(
        What: "The Hugging Face repository the checkpoint came from.",
        Why: "A restore from a backup, or a move to another node, downloads it again from here. A model without it can't be " +
             "downloaded again. A download or a recipe fills it in.",
        Example: "owner/Example-8B-Instruct.");

    public static readonly FieldHelpText SourceRevision = new(
        What: "The branch, tag or commit a restore or a move downloads. Empty means the repo's default branch.",
        Why: "Pinning a commit makes a later download fetch exactly the files the model ran with.",
        Example: "main, or a commit id.");

    public static readonly FieldHelpText SourceAllowPatterns = new(
        What: "File patterns a restore or a move downloads, separated by commas. Empty uses the download defaults.",
        Why: "It keeps a download from pulling files the model never used, such as other GGUF quantizations in the same repo.",
        Example: "model-Q4_K_M.gguf, *.json.");

    public static readonly FieldHelpText ExtraSources = new(
        What: "Other folders this model needs, with the repo each comes from.",
        Why: "A move or a restore takes them along; a draft model that is not listed blocks a move. A row needs a repo id and a folder.",
        Example: "owner/Example-8B-Draft into example-8b-draft.");

    // --- Placement ---

    public static readonly FieldHelpText Node = new(
        What: "The node the model runs on.",
        Why: "It decides the memory, the GPUs, the runtimes on offer and the checkpoint folders of every other setting. Once the " +
             "model exists, changing the node is a move (the checkpoint is copied there first), never a side effect of saving.",
        Example: "A node with separate GPUs for a small embedding model; a node with a large unified memory for a large model.");

    public static readonly FieldHelpText Gpus = new(
        What: "The GPUs of a node with separate GPUs the model may use, saved by their UUID; the index is shown for orientation.",
        Why: "A model is admitted against the free memory of exactly these GPUs. vLLM and SGLang need GPUs of the same model and " +
             "memory (tensor parallel, the budget split evenly); llama.cpp takes cards of any size. The UUID keeps the model on its " +
             "card when a driver update renumbers the GPUs. Changing GPUs needs a restart.",
        Example: "GPU 0 alone, or GPU 0 and GPU 1 for a model that needs both.");

    public static readonly FieldHelpText Runtime = new(
        What: "The server program that loads the checkpoint, from the runtimes the node reports.",
        Why: "Each runtime has its own settings, so it is fixed when the model is added. A node offers only the runtimes it reports.",
        Example: "vLLM for a safetensors folder, llama.cpp for a GGUF file.");

    public static readonly FieldHelpText KeepServing = new(
        What: "Whether this model keeps answering while a benchmark or tuning run measures another model on the same node.",
        Why: "Off, a job pauses every model on its node so its figures are not disturbed. On keeps clients working but makes that " +
             "run's figures noisy; the run records that. The model under test always pauses.",
        Example: "On for a small embedding model that is always in use.");

    public static readonly FieldHelpText MoveTarget = new(
        What: "The node the model moves to. Only nodes that are online, not draining and run the model's runtime can take it.",
        Why: "The target checks every checkpoint folder the model needs: it reuses matching files, copies from the current node or " +
             "downloads the pinned sources. The model keeps serving here until that is done.",
        Example: "A node with more free memory, to make room here for a larger model.");

    public static readonly FieldHelpText MoveToken = new(
        What: "A saved Hugging Face access token for a gated or private repo, picked by name (Access, Tokens), for this move's download.",
        Why: "Its value is read as the move starts, kept in memory until the download ends and passed to the target node; it is " +
             "never logged or sent to the browser. A move resumed after a master restart has no token: if its download then " +
             "fails, start the move again.",
        Example: "Needed for a gated repo; empty for a public one.");

    /// <summary>
    /// The help of every field of the editor, by the field's <c>data-testid</c> (the ids <c>phase5/fields.md</c> lists, with
    /// a <c>&lt;…&gt;</c> part for ids that carry a row, a GPU or a node). A field drawn on several runtimes has one entry;
    /// where the runtime changes the help (speculative decoding), the editor picks the runtime's own text.
    /// </summary>
    public static IReadOnlyDictionary<string, FieldHelpText> ByField { get; } = new Dictionary<string, FieldHelpText>(StringComparer.Ordinal)
    {
        // Placement
        ["field-node"] = Node,
        ["node-option-<id>"] = Node,
        ["field-node-readonly"] = Node,
        ["placement-node"] = Node,
        ["placement-runtime"] = Runtime,
        ["placement-runtime-<kind>"] = Runtime,
        ["placement-gpus-check-<uuid>"] = Gpus,
        ["placement-gpus-budget-<slot>"] = LlamaCppFieldHelp.GpuBudgets,
        ["field-keep-serving"] = KeepServing,

        // Add model: checkpoint
        ["source-folder-tab"] = SourceMode,
        ["source-download-tab"] = SourceMode,
        ["source-recipe-tab"] = SourceMode,
        ["field-recipe-file"] = RecipeFile,
        ["field-source-folder"] = SourceFolder,
        ["field-repo-id"] = RepoId,
        ["inspect-repo-button"] = RepoId,
        ["start-download-button"] = RepoId,
        ["field-revision"] = Revision,
        ["field-download-folder"] = Folder,
        ["field-token"] = Token,
        ["field-allow-patterns"] = AllowPatterns,
        ["gguf-variant-<slug>-radio"] = GgufVariant,
        ["field-gguf-variant"] = GgufVariant,
        ["gguf-projector-<slug>"] = LlamaCppFieldHelp.Projector,
        ["field-gguf-file"] = LlamaCppFieldHelp.GgufFile,

        // Identity and tags
        ["field-id"] = Id,
        ["field-served-name"] = ServedName,
        ["field-reasoning-effort"] = ReasoningEffort,
        ["field-thinking-off"] = ThinkingOff,
        ["field-almanac-family"] = AlmanacFamily,
        ["field-advertised-context"] = AdvertisedContext,
        ["field-tag-input"] = Tags,
        ["tag-toggle-<id>"] = Tags,

        // Source
        ["field-source-repo"] = SourceRepo,
        ["field-source-revision"] = SourceRevision,
        ["field-source-patterns"] = SourceAllowPatterns,
        ["field-model-path"] = ModelPath,
        ["add-extra-source"] = ExtraSources,
        ["extra-source-{repo,folder,revision,patterns}-<n>"] = ExtraSources,
        ["field-basalt-pack"] = BasaltPack,

        // Memory and context, vLLM
        ["field-memory-budget"] = MemoryBudgetGiB,
        ["field-max-model-len"] = ContextPerRequest,
        ["field-max-num-seqs"] = ConcurrentRequests,
        ["field-max-num-batched-tokens"] = MaxNumBatchedTokens,
        ["field-kv-cache-dtype"] = KvCacheType,
        ["field-quantization"] = Quantization,
        ["field-tool-call-parser"] = ToolCallParser,
        ["field-reasoning-parser"] = ReasoningParser,
        ["field-cuda-graph-mode"] = CudaGraphMode,
        ["set-piecewise"] = CudaGraphMode,
        ["field-prefix-caching"] = EnablePrefixCaching,
        ["field-async-scheduling"] = AsyncScheduling,
        ["field-mamba-cache-mode"] = MambaCacheMode,
        ["field-compilation-config"] = CompilationConfig,
        ["field-speculative-enabled"] = SpeculativeEnabled,
        ["field-speculative-method"] = SpeculativeMethod,
        ["field-speculative-num-tokens"] = SpeculativeNumTokens,
        ["field-speculative-draft-model"] = SpeculativeDraftModel,
        ["field-speculative-extra"] = SpeculativeExtra,

        // TensorFold and Basalt
        ["field-tensorfold-context"] = TensorFoldContext,
        ["field-tensorfold-slots"] = TensorFoldSlots,
        ["field-tensorfold-kv"] = TensorFoldKv,
        ["field-basalt-context"] = ContextPerRequest,
        ["field-basalt-slots"] = ConcurrentRequests,
        ["field-basalt-kv"] = BasaltKv,
        ["field-basalt-short-read"] = BasaltShortRead,
        ["field-basalt-vision"] = BasaltVision,
        ["field-basalt-reasoning-effort"] = BasaltReasoningEffort,
        ["field-basalt-spec-depth"] = BasaltSpecDepth,
        ["field-pinned-image"] = PinnedImage,

        // Server, image and container
        ["field-image"] = Image,
        ["field-image-digest"] = ImageDigest,
        ["field-extra-args"] = ExtraArgs,
        ["field-container-env"] = ContainerEnv,
        ["field-container-secret-env"] = SecretEnv,
        ["field-registry-token"] = RegistryToken,
        ["field-registry-username"] = RegistryUsername,

        // Start and stop
        ["field-autostart"] = AutoStart,
        ["field-llama-autostart"] = AutoStart,
        ["mlx-autostart"] = AutoStart,
        ["field-start-on-request"] = StartOnRequest,
        ["field-idle-stop-minutes"] = IdleStopMinutes,
        ["field-stop-to-make-room"] = StopToMakeRoom,

        // llama.cpp
        ["use-estimate"] = MemoryBudgetGiB,
        ["gguf-read-button"] = LlamaCppFieldHelp.GgufFile,
        ["field-llama-context"] = LlamaCppFieldHelp.ContextSize,
        ["field-llama-parallel"] = LlamaCppFieldHelp.Parallel,
        ["field-llama-gpu-layers"] = LlamaCppFieldHelp.GpuLayers,
        ["field-llama-gpu-layers-cpu"] = LlamaCppFieldHelp.GpuLayers,
        ["field-llama-ctk"] = LlamaCppFieldHelp.CacheType,
        ["field-llama-ctv"] = LlamaCppFieldHelp.CacheType,
        ["field-llama-flash"] = LlamaCppFieldHelp.FlashAttention,
        ["field-llama-threads"] = LlamaCppFieldHelp.Threads,
        ["field-llama-batch"] = LlamaCppFieldHelp.Batch,
        ["field-llama-ubatch"] = LlamaCppFieldHelp.Batch,
        ["field-llama-draft"] = LlamaCppFieldHelp.DraftModel,
        ["field-llama-embedding"] = LlamaCppFieldHelp.Embedding,
        ["field-llama-template"] = LlamaCppFieldHelp.ChatTemplate,
        ["field-llama-reasoning"] = LlamaCppFieldHelp.Reasoning,
        ["field-llama-pooling"] = LlamaCppFieldHelp.Pooling,
        ["field-llama-dimensions"] = LlamaCppFieldHelp.EmulateDimensions,
        ["field-llama-version"] = LlamaCppFieldHelp.Version,
        ["field-llama-extra-args"] = LlamaCppFieldHelp.ExtraArgs,

        // MLX
        ["mlx-use-estimate"] = MemoryBudgetGiB,
        ["mlx-context"] = MlxFieldHelp.ContextSize,
        ["mlx-parallel"] = MlxFieldHelp.Parallel,
        ["mlx-kv-bits"] = MlxFieldHelp.KvBits,
        ["mlx-prompt-cache"] = MlxFieldHelp.PromptCache,
        ["mlx-max-tokens"] = MlxFieldHelp.MaxTokens,
        ["mlx-chat-template-args"] = MlxFieldHelp.ChatTemplateArgs,
        ["mlx-trust-remote-code"] = MlxFieldHelp.TrustRemoteCode,
        ["mlx-adapter"] = MlxFieldHelp.Adapter,
        ["mlx-draft-model"] = MlxFieldHelp.DraftModel,
        ["mlx-draft-tokens"] = MlxFieldHelp.DraftModel,
        ["mlx-version"] = MlxFieldHelp.Version,
        ["mlx-extra-args"] = MlxFieldHelp.ExtraArgs,
    };
}

/// <summary>
/// Each field's default, as its hint says it (owner's answer on phase 5, missed 4), by runtime and by the field's
/// <c>data-testid</c>. "Default …" is the value a new model gets and the launch applies; "Empty: … decides" says that
/// nothing is sent and the runtime uses its own. Every sentence comes from the code that applies the value
/// (<see cref="ModelDefinition"/>, <see cref="LlamaCppSettings"/>, <see cref="MlxSettings"/>, the launch-argument builders and
/// the editor's values for a new model of each runtime); <c>ModelFieldDefaultsTests</c> reads that code and fails when a
/// default changes without its sentence. A field missing here has no default to state: a name, a path, a list that is empty
/// until filled in, or a value the runtime requires.
/// </summary>
public static class ModelFieldDefaults
{
    private const string Never = "Empty: never.";
    private const string Budget = "Default 36 GiB.";
    private const string RegistryUser = "Empty: $oauthtoken.";
    private const string ThinkingOffDefault = "Default: the switch.";

    public static readonly IReadOnlyDictionary<RuntimeKind, IReadOnlyDictionary<string, string>> ByRuntime = new Dictionary<RuntimeKind, IReadOnlyDictionary<string, string>>
    {
        [RuntimeKind.Vllm] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-memory-budget"] = Budget,
            ["field-max-model-len"] = "Default 262,144.",
            ["field-max-num-seqs"] = "Default 16.",
            ["field-max-num-batched-tokens"] = "Empty: vLLM decides.",
            ["field-kv-cache-dtype"] = "Default fp8.",
            ["field-quantization"] = "Default none.",
            ["field-thinking-off"] = ThinkingOffDefault,
            ["field-tool-call-parser"] = "Default qwen3_coder.",
            ["field-reasoning-parser"] = "Default qwen3.",
            ["field-cuda-graph-mode"] = "Empty: vLLM decides.",
            ["field-prefix-caching"] = "Default on.",
            ["field-async-scheduling"] = "Empty: vLLM decides.",
            ["field-mamba-cache-mode"] = "Empty: vLLM decides.",
            ["field-speculative-method"] = "Empty: vLLM decides.",
            ["field-speculative-num-tokens"] = "Default 1.",
            ["field-image"] = "Empty: the node's default image.",
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.LlamaCpp] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-thinking-off"] = ThinkingOffDefault,
            ["field-llama-context"] = "Default 32,768.",
            ["field-llama-parallel"] = "Default 4.",
            ["field-llama-gpu-layers"] = "Default 999.",
            ["field-llama-ctk"] = "Empty: llama.cpp decides.",
            ["field-llama-ctv"] = "Empty: llama.cpp decides.",
            ["field-llama-flash"] = "Default auto.",
            ["field-llama-threads"] = "Empty: llama.cpp decides.",
            ["field-llama-batch"] = "Empty: llama.cpp decides.",
            ["field-llama-ubatch"] = "Empty: llama.cpp decides.",
            ["field-llama-pooling"] = "Empty: the GGUF's own.",
            ["field-llama-dimensions"] = "On by default for an embedding model.",
            ["field-llama-template"] = "Default: the GGUF's own.",
            ["field-llama-reasoning"] = "Default auto: llama.cpp decides.",
            ["field-llama-version"] = "Empty: the node's default.",
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.Mlx] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["mlx-context"] = "Default 8,192.",
            ["mlx-parallel"] = "Default 4.",
            ["mlx-kv-bits"] = "Default full precision.",
            ["mlx-prompt-cache"] = "Default 0.5 GiB.",
            ["mlx-max-tokens"] = "Empty: mlx-lm decides.",
            ["mlx-draft-tokens"] = "Empty: mlx-lm decides.",
            ["mlx-version"] = "Empty: the node's default.",
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.Sglang] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-memory-budget"] = Budget,
            ["field-speculative-num-tokens"] = "Default 1.",
            ["field-thinking-off"] = ThinkingOffDefault,
            ["field-registry-username"] = RegistryUser,
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.Nim] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-memory-budget"] = Budget,
            ["field-registry-username"] = RegistryUser,
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.TensorFold] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-memory-budget"] = Budget,
            ["field-tensorfold-context"] = "Default 262,144.",
            ["field-tensorfold-slots"] = "Default 4.",
            ["field-tensorfold-kv"] = "Default fp8.",
            ["field-registry-username"] = RegistryUser,
            ["field-idle-stop-minutes"] = Never,
        },
        [RuntimeKind.Basalt] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field-memory-budget"] = Budget,
            ["field-basalt-context"] = "Default 8,192.",
            ["field-basalt-slots"] = "Default 1.",
            ["field-basalt-kv"] = "Default auto: Basalt decides.",
            ["field-basalt-short-read"] = "Empty: Basalt decides.",
            ["field-basalt-vision"] = "Default off.",
            ["field-basalt-reasoning-effort"] = "Empty: the template decides.",
            ["field-basalt-spec-depth"] = "Empty: the pack's drafter decides.",
            ["field-thinking-off"] = ThinkingOffDefault,
            ["field-registry-username"] = RegistryUser,
            ["field-idle-stop-minutes"] = Never,
        },
    };

    /// <summary>The default sentence of <paramref name="field"/> on <paramref name="runtime"/>; null when the field states none.</summary>
    public static string? For(RuntimeKind runtime, string field) =>
        ByRuntime.TryGetValue(runtime, out var fields) && fields.TryGetValue(field, out var text) ? text : null;
}
