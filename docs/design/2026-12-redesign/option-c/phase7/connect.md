# Phase 7, package connect: Connect and MCP

Branch `redesign/c-phase7-connect`, cut from `redesign/c-phase7` at 220c663. Files:

- `src/MirbadLLM.Web/Components/Pages/Connect.razor` and `.css` (rebuilt), `Pages/McpSetup.razor` and `.css` (rebuilt).
- Deleted: `Components/Ui/AccessHeader.razor`, `AccessHeader.razor.css`, `Ui/AccessPage.cs` (no page used them any more).
- New shared part, outside my files: `Components/Ui/CopyButton.razor` (section 3 says why).
- `src/MirbadLLM.Web/ModelPlaces.cs`: `ModelPlace.Pooling` (the model's kind), `src/MirbadLLM.Web/VsCodeSnippet.cs`: chat models only.
- Tests: `tests/MirbadLLM.UnitTests/Web/ConnectTests.cs` (updated to the new markup; 14 new tests, one of them replacing the AccessHeader test), `Web/McpSetupTests.cs`
  (updated, 7 new), `Web/StableNamesCardTests.cs` (one option text), `Web/ShellMarkupTests.cs` (Connect and MCP left the
  old-frame theory and joined the rebuilt Access theory, renamed `AccessPages_AreRebuilt_…`).
- `Mcp/McpToolCatalog.cs` and the tool classes: read only, not changed.

## 1. State

Done. Connect (`/access`, `/connect`) and MCP (`/access/mcp`, `/access/mcp?tab=tools`) are option C pages; the four Access
pages are the shell's sub-menu and `AccessHeader` is gone. Commits: 9a89295 (pages, tests), b75717c (fixes found in the
browser), and the notes commit.

Checks run (my container `mirbadllm-p7-connect` on 8092, image of this branch):

- `DEMO_STATES=attention,runtimes,access`: `check.py --only access,connect,access/mcp,access/mcp?tab=tools,access/keys,access/tokens
  --no-others` **0 problems** (400, 1366, 1920, dark and light; Connect 5 states pressed, MCP 16 and 13); `contrast.py` same
  routes **3,268 text nodes, 0 under the floor**; `keys.py` **186 of 186**.
- Calm fleet (no keys: `/v1` open, no MCP key): `check.py` same six routes **0 problems**; `contrast.py` **1,436 text
  nodes, 0 under the floor**.
- The first `check.py` run found two problems, both fixed: `mirbad_apply_tuning_candidate` spilled over its column at
  1366 (the name now breaks after its underscores) and, seen in the screenshots, the tools rows overlapped at 400 (a
  block cell kept the table's row height).
- **Height (KIT rule 1)**, measured with Playwright at 1366x768 and 1920x1080:

  | Page | 1366 | 1920 | Inside the cards |
  |---|---|---|---|
  | Connect, calm | 768 (1.00x) | 1080 | the VS Code entry scrolls in Client settings (725 px) |
  | Connect, attention+runtimes+access (16 models, the maintenance banner) | 768 (1.00x) | 1080 | models table 615 px, Client settings 2,694 px (the VS Code entry of 11 models and their -nothink entries) |
  | MCP Setup, calm | 768 (1.00x) | 1080 | Key and scope 18 px |
  | MCP Setup, with the banner and one MCP key | 768 (1.00x) | 1080 | Key and scope 52 px: "Your keys" is below the fold of that card and scrolls into view |
  | MCP Tools, every filter | 768 (1.00x) | 1080 | 0 (10 rows a page) |

  At 400 px the pages flow as one column (the lock applies from 1101 px, as c.css does): Connect is 2,467 to 6,170 px with
  16 models (the VS Code entry is the long one), MCP Setup 1,806 to 2,511, Tools 1,456 to 2,504.

Seen at 1366 dark (screenshots looked at), each also at 400 dark: Connect's five client tabs (VS Code, Cline / Roo Code,
Continue, Ollama, curl) in `attention,runtimes,access` (key required) and Ollama in the calm fleet (open); MCP's Codex,
Claude Code with PowerShell, Claude Desktop on the private path and on the public path, Ask your agent, Tools with
Destructive and with MCP Operator; Setup with one MCP key and with none (calm). An embedding model and a reranker: the demo
has neither (its `fake-embed` is a chat model by its definition), so I added `demo-embed` (tag embedding, starts on request)
and `demo-rerank` (tag reranker) to my container through `POST /api/models`, and looked at Connect with each: the rows
"embeddings · /v1/embeddings" and "reranker · /v1/rerank", the select "demo-embed · embeddings · demo-dgx · vLLM · starts on
request", Cline's "demo-embed is an embedding model: Cline needs a chat model", curl's `POST /v1/embeddings` with `input`,
the VS Code line "demo-embed is left out: it is an embedding model and this file lists chat models." A refused copy: with
`navigator.clipboard.writeText` and `execCommand` made to fail in the page, Connect printed the three refusals (beside the
curl snippet's Copy, in the Endpoint card's footer, in the Models card's footer) and MCP the one beside Codex's Copy; the
page stayed 768 px.

Committed screenshots (`phase7/`): `connect-access-1366.png`, `connect-mcp-1366.png`, `connect-mcp-tools-1366.png`, 1366 dark,
`attention,runtimes,access`. No key value is in them: the only key shown is the MCP key's name and prefix in "Your keys",
and the prefix is blurred.

Not checked: a screen reader; any browser but Chromium; Connect in the "nothing callable" state in a browser (every demo
state has a Ready model; bUnit `Availability_WithNothingCallable_…`); a stable name in a browser (no demo state has one;
bUnit `StableNamesCardTests.Connect_ListsTheStableNames_…`).

Full test run: section 5.

## 2. What another package may rely on

- **Addresses.** `/access` and `/connect` (Connect), `/access/mcp` (MCP Setup), `/access/mcp?tab=tools` (MCP Tools; `?tab=setup`
  is Setup). Client tabs: `?client=vscode|cline|continue|ollama|curl` on Connect, `?mcp-client=codex|claude-code|claude-desktop|agent`
  on MCP. `?model=<served name>` picks the snippet model. The tools pager writes `?tools-page=` and `?tools-size=`.
- Both pages carry `[RebuiltPage]`, sit in `<CPage>` and have their own `PageHeader` title ("Connect", "MCP").
  `Ui/AccessHeader.razor` and `Ui/AccessPage.cs` are deleted (contract 4).
- **`CopyButton`** (`Components/Ui/CopyButton.razor`): `Text` (copied exactly), `AriaLabel`, `What` ("the text", "the
  address", "the name"), `TestId`, `OutcomeChanged` (`EventCallback<Outcome?>`). It says "Copied" for 2 s and a refused copy
  as "Not copied: the browser refused. Select {What} and press Ctrl+C." in a `ResultLine` beside it (`{TestId}-result`);
  with `OutcomeChanged` set it prints nothing itself and hands the refusal (or null) to the parent.
- **`ModelPlace.Pooling`** (`PoolingMode`): `PoolingDetection.Detect(definition)`, `None` when the definition is unknown.
  `VsCodeSnippet.Build` lists the places whose `Pooling` is `None`. `Connect.KindWord(pooling)` ("chat", "embeddings",
  "reranker") and `Connect.PathOf(pooling)` ("/v1/chat/completions", "/v1/embeddings", "/v1/rerank").
- **`McpSetup`**: `Filters` (all, read, operator, readonly, changes, destructive), `Matches(tool, filter)`, `Found(tool, search)`,
  `Risk(tool)` (Read only / Changes state / Destructive with tone and icon), `ScopeWord(tool)`.
- **Tour anchor kept**: `data-tour="access-base-url"` on the Base URL line (tour.js step "One endpoint for every model").
- **`data-testid`s kept** where the element still exists: `base-url`, `metrics-url`, `api-key-required`, `ready-models`,
  `ready-model-{id}`, `ready-model-where-{id}`, `copy-served-{id}`, `on-request-models`, `on-request-model-{id}`,
  `on-request-state-{id}`, `not-ready-models`, `not-ready-model-{id}`, `not-ready-state-{id}`, `stable-names`,
  `stable-name-{name}`, `copy-stable-{name}`, `ready-models-empty` (now the "nothing to call" callout), `nothink-hint`,
  `snippet-model`, `snippet-model-select`, `snippet-model-placeholder`, `client-tabs-*`, `vscode-snippet`, `cline-snippet`,
  `continue-snippet`, `ollama-snippet`, `ollama-hint`, `ollama-key-required`, `ollama-key-open`, `curl-snippet`; MCP:
  `mcp-url`, `mcp-scopes`, `mcp-keys`, `mcp-keys-none`, `mcp-client-tabs-*`, `copy-mcp-{id}`, `mcp-{id}-snippet` (codex,
  claude-code, claude-desktop, prompt), `mcp-tool-count`, `mcp-tools`, `mcp-tool-{name}`. New: `connect-page`,
  `connect-endpoint`, `endpoint-key-state`, `endpoint-keys`, `api-key-open`, `copy-base-url`, `copy-metrics-url`,
  `endpoint-copy-result`, `connect-models`, `served-models`, `{group}-kind-{id}`, `ready-models-none-ready`,
  `ready-models-start`, `models-copy-result`, `connect-clients`, `copy-{snippet}` and `copy-{snippet}-result`,
  `vscode-limits`, `vscode-left-out`, `chat-only`, `ollama-embedding`; MCP: `mcp-page`, `mcp-parts-*`, `mcp-setup-part`,
  `mcp-tools-part`, `mcp-endpoint`, `mcp-http-warning`, `mcp-keys-state`, `mcp-api-keys`, `mcp-clients`, `mcp-shell`,
  `mcp-shell-bash`, `mcp-shell-powershell`, `mcp-env-bash-snippet`, `mcp-env-powershell-snippet`, `copy-mcp-env-*`,
  `mcp-desktop-warning`, `mcp-network`, `mcp-network-private`, `mcp-network-public`, `mcp-desktop-private`,
  `mcp-desktop-public`, `mcp-tools-card`, `mcp-tools-search`, `mcp-tools-filter`, `mcp-filter-{id}`, `mcp-scope-{name}`,
  `mcp-risk-{name}`, `mcp-tools-none`, `mcp-tools-clear`, `mcp-tools-pager`. Gone with their element: `access-tabs`,
  `access-tab-*`, `ready-models` as a `<ul>` (now a `<tbody>`), `copy-mcp-env` and `mcp-env-snippet` (one per shell now).

## 3. Decisions, and where the build differs from the design

- **The model's kind needed no stored data.** `PoolingDetection.Detect(definition)` already tells an embedding model and a
  reranker from a chat model (Models uses it for "an embedding model cannot chat"); `ModelPlaces.LoadAsync` now copies it
  into `ModelPlace.Pooling`. No service or store changed. A unit test reads it for a llama.cpp embedding model and a
  reranker-tagged model (`ConnectTests.ModelPlaces_ReadTheKindOfEachModel_FromItsDefinition`).
- **A reranker** is said too (the design draws only chat and embeddings): the gateway proxies every `/v1/{**path}` and the
  agent allows `score` and `rerank` (`Protocol.cs:139`); the product's own capability check calls `v1/rerank` with
  `model`, `query` and `documents` (`DeploymentQualificationService.cs:219`). So its row reads "reranker · /v1/rerank", curl
  sends that body, it is left out of the VS Code entry, and Cline, Continue and Ollama say they need a chat model.
- **Ollama with an embedding model keeps its settings**, with the notice "… is an embedding model: an Ollama chat client
  needs a chat model" and "An Ollama client can send it to /api/embed with these settings". The design hides Ollama's
  settings as for Cline and Continue, but the product's Ollama routes serve `/api/embed` and `/api/embeddings` for an
  embedding model (`OllamaApi.cs:53-54`, `:256`), so the settings work for it. A reranker on Ollama has no route: the
  settings are replaced by the chat-only notice.
- **A Failed model that starts on request is callable** (missed 5, "Not verified"): `ProxyHandler.StartsOnRequestAsync`
  (the global switch or the model's own setting) and `StartAndWaitAsync` start a model whose state is Stopped *or Failed*
  (`needsStart = state is ModelState.Stopped or ModelState.Failed`) and wait until it settles; `/v1/models` lists it too
  (`ModelsEndpoint.ListServedAsync`). So the page keeps today's rule: such a model is in "Start when a request names them"
  with its Failed state and "starts on request" under it. The design's sample put its failed model under "Not callable"; that
  model does not start on request, which the page also does.
- **Stable names stay**, as a fourth group "Stable names · n" of the same table (same row style, Copy, the sentence "Set a
  client up with a stable name once…"), linking to `models?view=names`. The design does not draw them; the product lists
  them today (cov rows do not name them, but nothing is removed).
- **The availability sentence** (AC-07): with a Ready model, nothing; with none Ready and some that start on request, a
  warning "No model is Ready. 1 model starts when a request names it" naming the models a client can call now; with nothing
  callable, the failure "Clients have nothing to call: no model is Ready and none starts on request" with Start one on Models.
- **The default snippet model** is the first callable chat model (before: the first callable model), so the four chat
  clients are filled in on arrival when the first name in the list is an embedding model. `?model=` still wins.
- **Starting "1:42 so far" and Failed "4 min ago"** under the state are not drawn: `ModelPlace` carries no time of the state
  change, and the router's view (`IModelEndpointResolver`) has none. The state word is there.
- **Copy outcomes**: a new shared `Ui/CopyButton.razor`, because Connect and MCP have 13 copy buttons between them and
  BUILD-PHASE0 section 3 says a part two screens need becomes a component. A refused copy of an address or a served name
  is printed in that card's footer (as the design draws it), of a snippet beside its Copy (changes.md 7.30). It catches
  what the JS call can throw and says the cause in words; nothing is logged.
- **MCP's two parts** are a `Tabs` in the page head with `QueryKey="tab"`; the Tools tab shows the count and "4
  destructive" (badge, failed tone). The part's body is the page's one fill row, carrying `role="tabpanel"`.
- **The tool counts are the catalog's**, not the design's: 30 tools, 4 destructive (`mirbad_delete_stable_name` besides
  cancel job, delete model, stop model), MCP Read 16, MCP Operator 14, Read only 17, Changes state 9. The design counted 26
  tools from an older tree. Filters and search are page state (not in the address); search reads name, description and
  arguments, any case. The pager shows 10 rows (Rows 10, 25, All) at every width; the design drew 9 at 1366 and 14 from
  1,700 px. A search that matches nothing replaces the table with "No tool matches" and Show all tools.
- **Risk** is the server's own hints: `Destructive` → Destructive (failed tone, warning icon, the row tinted), `ReadOnly` →
  Read only (idle, check), else Changes state (busy, edit). The logs tool reads "MCP Operator" and "Read only" with "logs can
  hold prompts" under it.
- **The environment variable**: one snippet per shell with its own Copy, the shell chosen once in the card head ("Your
  shell": bash or zsh, PowerShell), shared by Codex and Claude Code; not kept in the address. The two lines are the old
  block's two halves, unchanged.
- **Claude Desktop** asks "On a private network" / "On a public HTTPS address" (private first) and shows one path; not kept
  in the address. Its warning is a callout with today's text split into title and cause. The private path adds the design's
  sentence "With an http:// address the entry also carries "--allow-http" after the URL." (`DesktopText` does that).
- **Ask your agent** is the fourth client tab; the prompt (`PromptText`) is unchanged, with `--allow-http` for an http
  address as before.
- **Key and scope**: the head says "n key(s) with MCP access" or "No key with MCP access" (a state only when the key store
  is there, as the list was). "Your keys" is a line of the list; each key name links to API keys (keys have no address of
  their own), with its prefix and its scope tag. The footer is the design's sentence: "Any API key works here once it holds an
  MCP scope; the same key can also hold Inference and Metrics. Create one on API keys, or add a scope there with Edit
  scopes." Two clauses of today's two sentences are not repeated here: "so one key can serve a client everywhere" and "A
  key is shown once and can be revoked there" (API keys says both).
- **Connect's API key line**: "Manage API keys" / "Create a key to require one" moved to the Endpoint card's head as a button
  ("API keys" or "Create a key"), beside the badge "Key required" / "Open: no key required".
- **Words kept from the product** where the design shortened them: VS Code step 2 ("… each named with the node and runtime
  that serve it"), the whole token-limit sentence, the Ollama hint, the steps "Use your API key from API keys." / "No API
  key is required yet.", the tools note "…can list them all, but without MCP Operator…".
- The Model-in-the-snippets label and hint show at every width (AC-06; the old rule that hid them from 1,200 px went with
  the old stylesheet). Each option reads "name · chat|embeddings|reranker · node · runtime[ · starts on request]", a stable
  name "name · chat · stable name, now X".

## 4. Coverage

Rows of `_src/cov/60-ops-access.tsv` (line numbers of the file). "C" names a test in `ConnectTests`, "M" in
`McpSetupTests`, "S" in `ShellMarkupTests`. "Seen" means at 1366 dark in my container, unless it says otherwise. Every item
needed only page work; the one model-side addition (`ModelPlace.Pooling`) reads the definition and stores nothing.

| Row / item | State | How checked |
|---|---|---|
| cov 67 Access header title and subtitle | met: the goal Access in the top bar; titles Connect and MCP; the stamp "one OpenAI-compatible endpoint for every model" | seen; C `ThePageIsRebuilt_…`, M `TheTwoParts_…` |
| cov 68 Access tabs with the active-key count (shared with keys) | met: the shell's sub-menu (all four in view at 400); the count is the sub-menu's (`subnav-count-keys`) and the API keys head (keys package); `AccessHeader`/`AccessPage` deleted | seen at 1366 and 400; S `AccessPages_AreRebuilt_…` |
| cov 69 Base URL with Copy | met: first line of the Endpoint card, address and Copy on one line | seen; C `ShowsBaseUrlFromRequest…`, `AWorkingCopy_…` |
| cov 70 Metrics URL with Copy | met | seen |
| cov 71 API key sentence | met: same two sentences, the badge, API keys / Create a key | seen in both fleets; C `ThePageIsRebuilt_…`, `OllamaTab_WithAKeyRequired_…` |
| cov 72 Served models heading and note | met: Models card; "sent as model · called at" in the first column head | seen |
| cov 73 "No model is Ready yet…" | met: split by the lists (AC-07), each with Start one on Models where nothing is callable | C `Availability_WithAReadyModel_…`, `…ButOneThatStartsOnRequest_…`, `…WithNothingCallable_…` (no demo state lacks a Ready model) |
| cov 74 Ready list | met: group Ready; name link, kind and path, node link and runtime, state, Copy; no swatch | seen; C `ServedModels_AreOneTable_…`, `ServedNameCopy_…` |
| cov 75 No-thinking hint | met: in the select's hint; the -nothink names in VS Code, Cline, Continue, Ollama | seen; C `VsCodeSnippetListsReadyModels…` |
| cov 76 Start when a request names them | met: second group, same row style, "starts on request"; Manage on Models in the card head | seen (7 models in `runtimes`); C `ClientSettings_OfferAStoppedModel…`, `AFailedModelThatStartsOnRequest_…` |
| cov 77 Not callable right now | met: third group (Starting, Failed, Stopped seen) | seen; C `ServedModels_ShowTheirRealNodeAndRuntime_…` |
| cov 78 Model in the snippets select | met: label and hint at every width, chat or embeddings in each option, `?model=` kept | seen at 1366 and 400; C `SnippetModel_IsChosenByTheUser_…`, `AnEmbeddingModel_IsNamedWithItsPath_…` |
| cov 79 Placeholder when nothing is callable | met: same text in place of the select, snippets with `<served-name>` | C `Availability_WithNothingCallable_…`, `ShowsEmptyStateWhenNoModelsAreReady` |
| cov 80 Steps above the snippet | met: numbered steps at the top of each tab | seen; C `OllamaTab_GivesTheAddressWithoutV1_…` |
| cov 81 Client tabs, `?client=` | met | seen; C `EverySnippet_IsInItsOwnTab_…`, `ClientTab_IsReadFromTheUrl_…` |
| cov 82 VS Code steps, entry, token-limit note | met: entry scrolls inside the card; embedding and reranker left out with a line | seen (also with demo-embed); C `VsCodeSnippetListsReadyModels…`, `AnEmbeddingModel_IsLeftOutOfTheVsCodeEntry_…` |
| cov 83 Cline / Roo Code | met: same text; chat-only notice for an embedding model or a reranker | seen; C `AnEmbeddingModel_InTheSnippets_…` |
| cov 84 Continue | met; same notice | as above |
| cov 85 Ollama settings and hint | met in both key states; an embedding model keeps the settings with a notice (section 3) | seen in both fleets; C `OllamaTab_…` (two), `AnEmbeddingModel_InTheSnippets_…` |
| cov 86 curl | met: chat `/v1/chat/completions` with messages, embedding `/v1/embeddings` with input, reranker `/v1/rerank` | seen (chat, demo-embed); C `AnEmbeddingModel_InTheSnippets_…`, `AReranker_…` |
| cov 87 Copy feedback | met: "Copied" for 2 s, hidden status, a refused copy printed | seen (forced refusal); C `ARefusedCopy_…`, `AWorkingCopy_…`; M `ARefusedCopy_…` |
| cov 88 MCP Endpoint | met; the plain-HTTP warning is its footer | seen; M `ThePlainHttpWarning_…` |
| cov 89 Key and scope | met: Read and Operator descriptions; the note is the footer (section 3: two clauses not repeated) | seen |
| cov 90 Your keys with MCP access / none | met: line "Your keys" with links, prefix and scope; none says so with a link; state in the head | seen with one key and with none; M `KeyPanel_…`, `WithNoMcpKey_…` |
| cov 91 Ask your agent | met: fourth tab, prompt unchanged, scrolls in the card | seen; M `CopyPrompt_…`, `DesktopBridge_…` |
| cov 92 Client tabs `?mcp-client=` | met (and `agent`) | seen; M `ClientTabs_FillInThisAddress_…` |
| cov 93 Environment variable | met: one snippet per shell, own Copy, shell chosen once | seen; M `TheEnvironmentVariable_…` |
| cov 94 Codex | met | seen; M `ClientTabs_FillInThisAddress_…` |
| cov 95 Claude Code | met | seen; M `ClientTabs_FillInThisAddress_…` |
| cov 96 Claude Desktop private path, `mcp-remote@0.1.38` | met: warning, network choice, steps beside the entry, plain-text note | seen; M `ClaudeDesktop_AsksWhichNetworkFirst_…`, `DesktopBridge_…` |
| cov 97 Claude Desktop public path | met: second choice; beta note and Connector docs | seen; M `ClaudeDesktop_…` |
| cov 98 Plain HTTP warning | met: footer of the Endpoint card, always on Setup | seen; M `ThePlainHttpWarning_…` |
| cov 99 Tools count and note | met: count and destructive count in the head's Tools tab and the card note; the note in the filter bar | seen; M `TheTwoParts_…` |
| cov 100 Tools table | met: same four columns plus Risk, destructive rows tinted, search, six filters, pager | seen; M `ListsEveryTool_…`, `TheToolsTable_…` |
| cov 101 Argument note, long-work note | met: "? = optional" in the column head; long-work note in the footer | seen; M `ListsEveryTool_…` |
| AC-06 | met | as cov 78 |
| AC-07 | met | as cov 73 |
| AC-08 | met | as cov 74, 76, 77 |
| AC-09 | met | as cov 93 |
| AC-10 | met (the counts are the catalog's: 30, 4 destructive) | as cov 100 |
| AC-11 (Connect, MCP; keys did API keys and Tokens) | met | seen at 400: Connect, API keys, Tokens, MCP in view |
| D-04 | met (and a reranker) | as cov 82-86 |
| XC-01 (access.html, mcp.html) | met: each page has its place in the sub-menu, its own title, the trail "Access / Connect", "Access / MCP" | S `AccessPages_AreRebuilt_…`; seen |
| XC-04 (access.html, mcp.html) | met: "Copied" on the button; a refused copy said in words | as cov 87 |
| XC-08 (mcp.html) | met: the tools table is paged with a stated size ("1–10 of 30 tools", Rows); the page is one window (heights in section 1). The tool count is in the Tools tab, the card note and the All filter, as the design draws it | seen; M `TheToolsTable_…` |
| changes 7.25 (Connect, MCP) | met; AccessHeader and AccessPage deleted, the tests that rendered them rewritten (C `ThePageIsRebuilt_…`, M `TheTwoParts_…`, `ConnectPage_NoLongerCarriesTheMcpPanel`) | S `AccessPages_AreRebuilt_…` |
| changes 7.26 | met | as AC-08 |
| changes 7.27 | met | as AC-07 |
| changes 7.28 | met; Ollama keeps its settings for an embedding model (section 3) | as D-04 |
| changes 7.29 | met | as AC-06 |
| changes 7.30 (Connect, MCP) | met | as cov 87 |
| changes 7.43 | met: Setup and Tools in the head, `?tab=` | M `TheTwoParts_…`; seen |
| changes 7.44 | met | as AC-09 |
| changes 7.45 | met | as AC-10 |
| changes 7.46 | met | as cov 91 |
| changes 7.47 | met | as cov 96-97 |
| changes 7.48 | met | M `WithNoMcpKey_…`; seen in the calm fleet |
| missed 4 | met: curl and VS Code both follow the kind | as D-04 |
| missed 5 | met, settled by reading the gateway (section 3): a Failed model that starts on request is started by a request, so it stays callable | C `AFailedModelThatStartsOnRequest_…`; code read |
| missed 15 | met: one entry per callable chat model, the token rule, `${input:mirbadApiKey}` / `not-required`, the -nothink entry | C `VsCodeSnippetListsReadyModels…`, `ClientSettings_WithOnlyAModelThatStartsOnRequest_…` |
| missed 16 | met | as cov 85 |
| missed 22 | met with the catalog's numbers (30 / 4 / 16 / 14 / 17); Scope and Risk two columns; `mcp-remote@0.1.38`; `--allow-http` | M `Catalog_…`, `ListsEveryTool_…`, `DesktopBridge_…` |
| missed 23 | met | as cov 98 |
| missed "Not verified": a Failed model that starts on request | settled: callable (`ProxyHandler.cs:614-617`, `:619-628`) | code read |
| missed "Not verified": the embedding kind | settled: `PoolingDetection.Detect`, through `ModelPlace.Pooling` | C `ModelPlaces_ReadTheKindOfEachModel_…` |

Coverage tally for this package: 35 cov rows met; findings AC-06 to AC-10, D-04 met, AC-11 met for my two pages; XC-01,
XC-04, XC-08 met on access.html and mcp.html; changes 7.25-7.30 and 7.43-7.48 met; missed 4, 5, 15, 16, 22, 23 and the two
"Not verified" lines met or settled. No item needed a backend change (the kind is read from the definition).

## 5. What the lead must do when integrating

- **Routes to move to `rebuilt` in `tools/ui-check/routes.json`:** `/access`, `/access/mcp` (from `others`), and add
  `/connect` and `/access/mcp?tab=tools`. I did not edit `routes.json`; `check.py --only` ran them.
- **`ShellMarkupTests`**: `/access/mcp` left the old-frame theory `APage_MarksItsGoalAndItsPage_AndKeepsItsOldFrameUntilItIsRebuilt`;
  only `/releases` is left in it. When the update package moves `/releases` out too, the theory has no data and xUnit fails
  it: delete the theory then. The rebuilt theory is renamed `AccessPages_AreRebuilt_KeepTheirPlaceUnderAccess_AndLeaveTheOldFrame`
  and holds the four Access pages (six addresses).
- **Shared file added**: `Components/Ui/CopyButton.razor` (a part two screens need; section 2 has its parameters). Other
  pages' Copy buttons (Chat, model pages, the join command, API keys' created key) are not moved to it.
- **Wanted in `c.css` (none required).** The two `.razor.css` files hold layout only: the lock rows (as Chat and Logs do),
  `position: relative` on the scrolled card bodies (a Copy button's hidden status is absolutely placed and stretched the
  page to 1,330 px before), column widths and the phone layout of the tools table, the Claude Desktop two-column path.
  A shared `.c-scroll { position: relative; }` in c.css would make the second rule unnecessary on every page.
- **Demo wish:** an embedding model (and a reranker) in a demo state, so D-04 is seen without adding models by hand (the
  demo's `fake-embed` is a chat model by its definition). Two lines in `demo.sh` with `"tags":["embedding"]`.
- **Full test run** (`dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors). `dotnet test tests/MirbadLLM.UnitTests`,
  whole project, of b75717c:
  - in this worktree (`work/c-p7-connect`): 7,026 tests, 7,010 passed, 14 skipped, **2 failed**:
    `PublishingPageTests.Withdraw_AsksFirst_SayingPublishingAgainCanBeRefused_ThenTheRecordReadsWithdrawn` (the withdraw dialog
    read `data-open="false"` right after the click; the test does not wait for it) and `LogsTests.LeavingThePage_ClosesItsStream`
    (10 s wait, "closed 0 of 1 stream"). Neither touches a file of this package. Both pass alone; run together the two
    classes fail here 3 times of 3, **and the Publishing one fails the same way at the base commit 220c663 checked out in this
    worktree** (1 of 2 runs), so it is not this package's change.
  - the same source and tests in a second worktree at `C:/tmp/p7c-base`: 7,026 tests, 7,012 passed, 14 skipped, **0 failed**.
  So the two are timing-sensitive tests that fail in this directory under load. Not fixed (other packages' tests); the
  Publishing test would want a `WaitForAssertion` around its first `data-open` check.
- **Keys and secrets.** No key value is printed by either page (only a key's name, its prefix and scope); the committed MCP
  screenshot blurs the prefix. After the checks in `access`, the container's logs held no full key (`ssk_` and 20 or more
  characters: 0 lines).
- **Not done: "Your keys" first.** With the maintenance banner of `attention` at 1366, "Your keys" is under the fold of the
  Key and scope card (it scrolls). Moving it above MCP Read would keep it in view; the design's order was kept.
