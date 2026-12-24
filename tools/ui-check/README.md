# UI checks for the option C build

These scripts open the running console in a browser and check what the redesign promised: no page wider than its
window, cards of a row on one line, no clipped figure, no button without behaviour, no disabled control without a
visible reason, and enough contrast. They are the checks the design passed
(`docs/design/2026-12-redesign/option-c/_work/check.py`), changed to read a URL and the product's `c-` class names.

They run against the demo image: a master and two fake nodes in one container, no GPU, no password. They never
need the live console and must not be pointed at it, because `check.py` presses tabs, switches and dialog buttons.

## What you need

- Docker, for the preview.
- Python 3 with Playwright (`pip install playwright`, then `playwright install chromium`). Pillow is optional;
  `oldpages.py` uses it for the pixel figure.

## Start the preview

    tools/ui-check/preview.sh          # Git Bash, Linux, macOS
    tools/ui-check/preview.ps1         # PowerShell

Either one builds the demo image from the current checkout, stops a MirbadLLM preview that already holds the port,
starts the new one on `http://127.0.0.1:8090` and waits until it is healthy. The build takes about 80 seconds on the
development PC. `--stop` (`-Stop`) stops it. A container on the port that is not a MirbadLLM preview is left
running and the script stops with a message; set `PORT` (`-Port`) to use another port.

## States the default demo does not show

The default demo is a calm fleet: two nodes, four Ready models, no password, no job, no saved benchmark or tuning run. `DEMO_STATES` starts the same
image in other states, so a screen can be seen in a browser with something wrong in the fleet:

    DEMO_STATES=attention tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States attention
    DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail tools/ui-check/preview.sh

It is a list of words, separated by commas or spaces. The preview scripts pass it to the container, and
`deploy/demo/demo.sh` reads it (the comment at its top is the reference). Without it the demo starts as before.

| State | What the preview shows |
|---|---|
| `attention` | The calm fleet, plus: `fake-vision` Failed (its port is taken), `fake-reasoner` Starting for an hour on a third node `demo-lab`, `fake-embed` Stopped, the node `demo-new` waiting for approval, the node `demo-old` Offline with the model `fake-archive`, and a benchmark job on `demo-old` that needs recovery. That job keeps `demo-old` paused, so the pause banner shows too. Ready 4 of 8, 3 of 4 nodes online, 4 items need the operator. |
| `takeover` | A node `demo-away` that follows another master: the takeover banner and its dialog. Taking over needs a signed-in session, so use `takeover,password` to go through with it. |
| `empty` | The two nodes and no model: the first run. Not together with `attention`. |
| `password` | The admin password is `demo`: Sign in, Sign out and the password change. The script seeds the fleet, then restarts the master with `MirbadLLM__AdminPassword`. |
| `recovery` | The master alone in recovery mode: the recovery banner, the "backup is restored" pause and the Restore tab. No fleet. |
| `jobs` | The calm fleet with finished evaluation work. `fake-coder` has two completed benchmark runs (Compare), one failed run and a finished Quick tuning run whose four candidates are all rejected (the fake model makes no tool call, so there is no winner). The Evidence Board has four finished jobs of the suite "Ledger suite" (table below). The fake models answer at 4 ms a token in this state, and the start takes about 2 min 10 s. Not with `empty`. |
| `running` | A tuning run of `fake-coder` that keeps going: a Full search of seven candidates (about 6 min, 3 with `jobs`), and the next one when it ends. demo-dgx stays paused for tuning. Not with `empty`. |
| `library` | What the library screens show (tables below): saved benchmark and tuning runs under fixed ids, publication records (Published, Withdrawn, one whose status the portal does not give), a removed model `fake-retired`, scenarios with revisions (one archived, review criteria, a PDF and a spreadsheet input, expected answer fields), two finished jobs whose outputs wait for review (HTML, text, an image) with a rating and a blind preference. The publisher is paired with the fake portal by a configured credential. About 2 min to start (real runs first, at 4 ms a token). Goes with `attention` and `jobs`; not with `empty`. |
| `unpaired` | The publisher has no credential (with or without `library`). Pairing on `/almanac-publisher` with any invitation of 32 characters or more works against the fake portal and saves the token "Almanac http://127.0.0.1:9900", as a real pairing does. |
| `noportal` | No portal origin is configured: the publisher has no destination and no credential is read. |
| `runtimes` | A **stopped** model of each runtime the model editor knows, every card of its Settings filled (table below), on a node that offers that runtime: `demo-dgx` also offers NIM (with the model's image approved), `demo-pc` also a native llama.cpp (versions b7120 and b7050) and reads GGUF headers, and a third node `demo-mac` (64 GiB unified, no Docker) offers MLX (mlx-lm 0.31.2 and 0.30.1). Also an embedding model `fake-embedding` and a reranker `fake-reranker` (vLLM on `demo-pc`, start on request), so Connect shows each kind with its path (the fake model server answers `/v1/embeddings`, not `/v1/rerank`). Their checkpoints are small fakes the product's readers accept (a `config.json` with sparse weight files, GGUF headers without tensor data). Nothing starts them: none starts with MirbadLLM and no traffic asks for them. Adds about 20 s to the start. Goes with every other state except `empty`. |
| `operate` | What the Operate screens (Nodes, a node, Services) are for, on two more nodes (table below): `demo-edge` Degraded with three reasons, an agent from another build that can be updated from here, host services (running, failed, protected, stopped, and discovered ones), an open operation and commands in its history; `demo-rack` with an agent from another build that can only be updated by hand. Nodes shows "2 awaiting update". Needs an image that knows its commit: the preview scripts build it so when the list has `operate` (the agent bundles are then rebuilt once per commit). Adds about 5 s to the start (22 s alone, 29 s with `attention`). Goes with every other state except `empty`. |
| `backups` | Backups after a failed run: three earlier daily backups in `/tmp/mirbadllm-demo/backups` (`mirbadllm-backup-demo-<yyyyMMdd>-030000.json` of the last three days, written by the script in the product's format from `deploy/demo/backups/fleet.json`), then a run at the master's start that fails because the directory is read-only: Last run Failed, with the product's cause ("… is not writable by mirbadllm (uid 1654): …"). Back up now fails the same way. The run is the Development seed's (`MirbadLLM:DevSeed:BackUp`), so Last run is in memory as on a real master. Goes with every other state. |
| `restoring` | A restore that keeps running (`/backup?tab=restore`, `/restore` once built): the newest of those backups is restored when the master starts (the seed's `MirbadLLM:DevSeed:Restore`; the master restarts once for it): `fake-big` Downloading on `demo-pc` (a fake download of 8.0 GiB that takes three hours: `DevFakeRuntime:DownloadTime`, nothing is fetched), `fake-translator` Queued behind it, `fake-chat-small` Skipped (already here), `fake-summarizer` Ready, `fake-legacy` Unplaced (its node `old-pc` is not here), `fake-vision-old` Failed (its GPU is not on `demo-pc`). The master restarts once for it (about 15 s). Not with `restored` or `empty`. |
| `restored` | The same restore, finished (its fake download takes 20 s): `fake-big` Ready ("Downloaded 1 checkpoint folder"), `fake-translator` Started, the rest as in `restoring`. Not with `restoring` or `empty`. |
| `releases` | Made-up release notes (`deploy/demo/release-notes.json`, five entries) in which this build is #1190 and Running, #1193 is "Not deployed yet", #1184 is the build of `operate`'s agents (4f0c2a9) and #1180 that of `updatefail`'s (3c9d1e0). Needs an image that knows its commit (the preview scripts build it so). Not with `unlisted`. |
| `unlisted` | The same notes without this build's entry: the running build is in no release. Not with `releases`. |
| `access` | API keys (`/access/keys`): Open WebUI (Inference, used by the generated traffic, so it has a last use), Grafana (Metrics), Claude Code (MCP Operator), and Old laptop (Inference) and CI script (MCP Read) revoked, all through `/api/keys`. From then on `/v1` needs a key: the script's traffic sends the Open WebUI one. Saved tokens (`/access/tokens`): `huggingface`, `ngc`, `github` and `old-hf`, made-up values saved by the seed (`MirbadLLM:DevSeed:Tokens`); `huggingface` is named by a stopped SGLang model `fake-gated` on `demo-dgx` (its HF_TOKEN), and with `runtimes` also by `fake-sglang`, `fake-basalt` and `fake-tensorfold`; `ngc` by `fake-nim` and `github` by `fake-basalt` and `fake-tensorfold` (with `runtimes`); `old-hf` by none. No key or token value is printed or logged. Not with `empty`. |
| `updatefail` | Two more nodes of another build (3c9d1e0) that can be updated from here: `demo-bad`, whose agent update fails without the agent restarting (the script answers the helper's part with exit code 1), and `demo-dark`, whose agent goes quiet once the update is in its spool (the script stops it: Offline). The master's automatic agent updates send both after its last start (the script turns the setting on, then off again before it reaches `demo-edge`); until the update package's fix the node pages stay on "Waiting for agent progress" and "Waiting for the agent to reconnect". Needs an image that knows its commit. Adds up to about two minutes. Not with `empty` or `password`. |
| `imagepin` | A stopped SGLang model `fake-pinned` on `demo-dgx` whose recipe image pin names another image than the one `demo-dgx` now reports for its tag (`DevFakeRuntime:Images`): the model page, the Models list and Overview's "Needs you" say "Image changed", and a start is refused. Its "Refresh the recipe image" is refused in the dialog (not installed from a recipe), so nothing changes. Not with `empty`. |

Model Almanac is never called from the demo. In every state the master's portal origin is a fake portal the
container serves on its own loopback (`deploy/demo/portal.pl`, `http://127.0.0.1:9900`), which answers the status
check, publish, withdraw and pair calls from files; its log is `/tmp/mirbadllm-demo/logs/portal.log` in the container.

The records of `library`, with their addresses (`phase4/demo.md` in the option C design folder says what each shows):

| What | Address | Publication |
|---|---|---|
| `fake-coder` benchmark, Completed | `/benchmark-history/fake-coder?run=20261212T091500Z` | Published |
| `fake-coder` benchmark, Failed | `/benchmark-history/fake-coder?run=20261211T143000Z` | — (not publishable) |
| `fake-coder` tuning, Completed | `/benchmark-history/fake-coder?run=20261210T100000Z` | Withdrawn |
| `fake-assistant` benchmark, Completed | `/benchmark-history/fake-assistant?run=20261212T100000Z` | Not published |
| `fake-retired` (removed) benchmark | `/benchmark-history/fake-retired?run=20261208T090000Z` | The portal answers 503: "Not checked" |
| `fake-retired` (removed) tuning | `/benchmark-history/fake-retired?run=20261208T093000Z` | Not published |
| Review job: landing page on `fake-coder` and `fake-assistant` | `/jobs?job=00000000000000000000000000d4b001` | `fake-coder`'s trial Published |
| Review job: badge on `fake-assistant` | `/jobs?job=00000000000000000000000000d4b002` | — |
| The landing page outputs to review | `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c101&window=4096&repetition=1` | — |

The models of `runtimes` (`phase5/demo.md` in the option C design folder lists every setting each one has):

| Model | Runtime | Node | Settings |
|---|---|---|---|
| `fake-vllm` | vLLM | `demo-pc`, GPUs 0 and 1 | `/models/fake-vllm/settings` |
| `fake-llamacpp` | llama.cpp, native process | `demo-pc`, GPUs 0 and 1 with per-GPU budgets | `/models/fake-llamacpp/settings` |
| `fake-mlx` | MLX, native process | `demo-mac` | `/models/fake-mlx/settings` |
| `fake-sglang` | SGLang | `demo-dgx` | `/models/fake-sglang/settings` |
| `fake-nim` | NIM | `demo-dgx` | `/models/fake-nim/settings` |
| `fake-tensorfold` | TensorFold | `demo-dgx` | `/models/fake-tensorfold/settings` |
| `fake-basalt` | Basalt, container | `demo-pc`, GPU 1 | `/models/fake-basalt/settings` |

The nodes of `operate` (`phase6/demo.md` in the option C design folder says what each tab shows and what the demo cannot):

| Node | Address | What it shows |
|---|---|---|
| `demo-edge` | `/nodes/demo-edge` (tabs `?tab=gpus`, `services`, `operations`, `settings`), `/services?node=demo-edge` | Degraded: the models and the cache volume have 3.3 % free (a fake disk of 1,862 GiB), and `fake-speech` is placed on GPU 1, which was replaced (another UUID) since. Agent `1.0.0 · 4f0c2a9`, another build than the master's: Update now is offered (it is refused without a signed-in session; with `password`, an update is sent, the agent downloads the bundle and the stand-in helper fails it, nothing is installed; the page then keeps "Waiting for agent progress", see `phase6/demo.md`). Two 16 GiB GPUs. `fake-ocr` Starting for twelve hours on GPU 0: the open `launch` operation. Services from a fake hostd: ComfyUI running (3.1 GiB RAM, 6.4 GiB GPU), Ollama failed, Open WebUI running and protected, JupyterLab stopped; discovered and not managed: nginx (can be added), ssh and docker (refused by the deny list). Starting, stopping, protecting or adding one changes only the fake's state. History: Enroll, Approve, Settings change, Drain, Undrain, and an agent update Refused. |
| `demo-rack` | `/nodes/demo-rack` | Online, 64 GiB unified, no model. Agent `1.0.0 · 4f0c2a9` with no update helper: "This node has no update helper yet", and Update by hand. |

The jobs of `jobs` (and of `attention`), with their addresses:

| Job | Address | What it shows |
|---|---|---|
| Completed | `/jobs?job=00000000000000000000000000d3b001` | Three deployments on two nodes (`fake-coder`; `fake-assistant`, `fake-chat-small`), 4K and 8K, 3 repetitions: 18 trials done, a technical baseline at both windows, restoration Verified. |
| Failed | `/jobs?job=00000000000000000000000000d3b002` | `fake-chat-large` done; `fake-coder`'s second 4K trial failed (HTTP 503 from the loading model), so it reads Partial; the job then failed on demo-dgx, so demo-pc was not reached and `fake-chat-small`'s six trials did not run. Restoration Verified. |
| Baseline only | `/jobs?job=00000000000000000000000000d3b003` | A technical baseline of `fake-chat-small` at 8K, no scenario. |
| Cancelled | `/jobs?job=00000000000000000000000000d3b004` | Cancelled after two of `fake-coder`'s trials; restoration "Operator takeover" (left with the operator); demo-pc not reached. |
| Needs recovery (`attention`) | `/jobs?job=00000000000000000000000000d3a001` | Interrupted on the Offline node demo-old, "Recovery required". |

Completed, Failed and Cancelled share the suite `00000000000000000000000000d3b100`, so "Compare with another run of this suite"
lists the others. The calm top bar does not change with `jobs`: no job is running and none needs recovery.

The states come from the product's own code paths: more fake nodes and models, added through the same API as the
calm fleet. Some things are written as files, in the formats the product writes, because no API produces them: the
record of the interrupted job, the file in which `demo-away`'s agent names the master it obeys, and the suite, jobs,
scenario runs and failed benchmark run of `jobs` (only the job runner page queues a job), and the saved runs, ledger,
scenarios, jobs and reviews of `library` (filed again from real runs, or saved by hand where only a page saves them). The benchmark and tuning
runs of `jobs` and `running` are real runs through the API. `demo.sh` says
why at each. `docs/design/2026-12-redesign/option-c/phase1/demo.md` has how each state is produced and what was
checked; `phase3/demo.md` the same for `jobs` and `running`; `phase4/demo.md` for `library`, `unpaired` and `noportal`;
`phase5/demo.md` for `runtimes`.

Four things need a step by hand:

- **Pause banner for a running benchmark.** `curl -X POST http://127.0.0.1:8090/api/models/fake-coder/benchmark`
  starts one (about a minute on the fake model); `curl -X DELETE http://127.0.0.1:8090/api/benchmark` stops it. Or
  press Run benchmark on the model's Benchmark page.
- **"MirbadLLM__Fencing__Takeover is still set".** The script hands its environment to the master, so start the
  image with that setting: `docker run -d --rm --name mirbadllm-preview -p 127.0.0.1:8090:8080
  -e MirbadLLM__Fencing__Takeover=true mirbadllm-demo:preview`.
- **A draining node.** `curl -X POST http://127.0.0.1:8090/api/nodes/demo-pc/drain`, and `…/undrain` to end it.
- **What's new.** It needs a build that knows its commit and carries release notes; a local build has neither.
  Collect the notes as the deploy job does, build with the commit, then put the placeholder back:

      GITHUB_TOKEN="$(gh auth token)" python deploy/release-notes.py --repo samykabu/MirbadLLM \
        --head "$(git rev-parse HEAD)" --output deploy/release-notes.json
      docker build -f deploy/Dockerfile --target demo \
        --build-arg "SOURCE_REVISION=$(git rev-parse --short=12 HEAD)" -t mirbadllm-demo:preview .
      git checkout deploy/release-notes.json

  Start that image, open the console once, then run `localStorage.setItem('mirbadllm.seenBuild', '0000000')` in
  the browser's console and reload. The notice lists the latest 15 changes until "Got it" is pressed.

The check scripts run against `attention` as they do against the calm fleet: its four models and two nodes keep
their names. `keys.py` picks the first model Find lists, which is `fake-archive` there.

With `password` in the list, `check.py` and `contrast.py` are sent to Sign in: run them against a preview without it.

## Run the checks

    python tools/ui-check/check.py        # layout, clipping, dead controls, script errors
    python tools/ui-check/contrast.py     # text contrast, both themes

Both read `routes.json`. A route under `rebuilt` is checked in full and a finding fails the run (exit code 1). A
route under `others` is a page a later phase rebuilds: it is only counted, for information, and never fails the
run. When a phase rebuilds a page it moves the route from `others` to `rebuilt` in the same pull request.

`check.py` opens each rebuilt route at 400, 1366 and 1920 px, dark and light. At 1366 and 400 px it also presses
every tab and segmented switch and checks each state, and at 1366 px it opens every dialog. It finds a dialog
through its opener: a control that opens a dialog or a drawer carries `aria-haspopup="dialog"`. The line it prints
for a route says how many states it pressed and how many dialogs it opened, so a page with a switch the script
could not see shows as a low count.

Useful options: `--only dev/kit,models` checks just those routes as rebuilt; `--no-others` skips the count of the
other pages (the full run took 1 min 18 s on the development PC, with one rebuilt route); `--shots <dir>` saves
screenshots; `--url` points at another port. Write a route without its leading slash in Git Bash, which rewrites
an argument that starts with one into a file path.

A control counts as alive when the page gives it behaviour: a Blazor click handler, a popover target, a submit
button inside a form, or one of the hooks of `wwwroot/js/shell.js`. The handler test reads a property Blazor keeps
on the element (`_blazorEvents_*`). That is an internal detail of the framework: if a framework update renames it,
every button will read as dead and `blazorClick` in `check.py` is the one place to change.

## How CI runs the checks

The job "UI checks (demo)" (`ui-check` in `.github/workflows/ci.yml`) runs them on pull requests only (not on a push
to main or a manual run), on the self-hosted Windows runner (label `mirbadllm-win`), never on the DGX runner: no image
is built there for a pull request, so the checks never compete with a serving model. It stops after 60 minutes, so it
cannot hold the only Windows runner for long. It runs when the `changes` job says the change is more than Markdown, when
the repository variable `WINDOWS_CI` is 1, like the Windows tests, and when `UI_CHECK_CI` is 1.
`UI_CHECK_CI` stays unset until the Windows runner has a Docker engine that runs Linux containers for the runner's
account: in December 2026 it has Docker's command line only (`//./pipe/docker_engine` does not exist), so the job could
not start its demo and would fail every pull request. Its steps:

1. Python 3.13.17 from its nuget.org package (version and SHA-256 pinned, unpacked into the job's temp folder; the
   runner's execution policy stops `actions/setup-python`'s PowerShell script), then `playwright==1.62.0` and its
   Chromium (kept in the runner user's Playwright cache, so it downloads once). Nothing is installed on the machine by
   hand.
2. A check that Docker on the runner runs Linux containers; the job fails here, with that sentence, when it does not.
3. The demo image built from the checkout with its commit, as `preview.sh` does for `operate`, `releases` and
   `updatefail`, tagged for the run (`mirbadllm-demo:ci-<run id>-<attempt>`).
4. `ci-demo.py` starts it on `127.0.0.1:18090` as `mirbadllm-ci-ui-<run id>-<attempt>` with
   `DEMO_STATES=attention,jobs,library,runtimes,operate,backups,restoring,releases,access,updatefail,imagepin` (every
   state that goes with the others; `restored` and `unlisted` replace `restoring` and `releases`) and waits until it
   is healthy (about 5 minutes).
5. `check.py --no-others`, `contrast.py --no-others`, `keys.py` and `shellwidth.py --routes all --widths 400,1366,1920
   --no-stress` against it, with the routes of `routes.json`. Each runs even when an earlier one failed, and any failure
   fails the job.
6. Whatever happened, the last step prints the container's last lines and removes the container and the image.

To see what CI saw, run the same states with `preview.sh` and the same commands on your port. A route added to
`routes.json` is checked by CI from the next pull request on.

## The shell's keys

    python tools/ui-check/keys.py --url http://127.0.0.1:8090

`keys.py` drives the shell with the keyboard: the Activity panel, Find, every key of the shortcuts list, the tour and
what `shell.js` did before the redesign that the pages still need (theme, skip link, row menus, stamps). It is the
check of `wwwroot/js/shell.js` and `wwwroot/js/tour.js`, which no unit test can run. It reads the shortcuts list from
the page and fails when a listed key has no check or does not do what the list says, so the list, the script and
this check stay one. `--tour-steps N` says how many of the nine tour steps the build can show (a step whose element
is not on the page is skipped); `--shots <dir>` saves each layer at 400, 1366 and 1920 px in both themes. It sends
one chat message to a demo model, so run it against the preview only.

## Two more tools

    python tools/ui-check/measure.py                  # the built sample against the design
    python tools/ui-check/oldpages.py capture <dir>   # before a change, and again after it
    python tools/ui-check/oldpages.py compare <before> <after>

`measure.py` compares a built route with a design page (by default `/dev/kit` with `serve.html`) at 1366 and
1920 px in both themes: box, type and spacing of about 150 parts, matched by class name. Use it when a phase's
screen should have the design's measurements; `--route` and `--design` choose another pair, and the `PARTS` list
at the top says which selectors are compared.

`oldpages.py` proves that a page nobody rebuilt still looks the same. It records, for five pages at 1366 px dark,
a screenshot and every element's computed styles, and compares two recordings. Styles and structure must be
equal. Positions and pixels are reported and do not fail, because the demo's figures change every few seconds and
a longer number moves its neighbours.

`oldpages.py capture <dir> --root .page` records only the page body, keyed from that element. Use it when the change
is the frame around the page (phase 1): the bodies must keep their classes and styles, while their place and width
change.

    python tools/ui-check/shellwidth.py                                    # the top bar, every 10 px from 360 to 1920
    python tools/ui-check/shellwidth.py --routes all --widths 400,1366,1920 --no-stress

`shellwidth.py` checks that the top bar gives up content before it scrolls: at every width nothing in the bar is cut
or wraps, the five goals are on screen with a name, and the document is not wider than the window. It measures each
width twice, as the page is and "stressed" with what a busy fleet adds (counts, a third chip, the Activity words),
and prints the widths at which the bar changes what it shows. With `--routes all --widths ...` it is the check that
no route is wider than its window because of the shell; a "wide" line says whether the widest element is in the
shell or in the page.

`prefix.py html <fragment>` turns a design fragment (`_src/pages/<name>.html`) into markup with the product's
class names and `<Icon>` tags, as a starting point for a screen. `prefix.py css` documents how `wwwroot/c.css` was
first produced; the product file is the source of truth now.

## Limits

- The default demo has two nodes and four fake models, all Ready, and no jobs. `DEMO_STATES` (above) shows a failed
  model, a pending node, an offline node, a job to recover and a Degraded node (`operate`). Still not shown by any
  state: a stalled or slow model, a certificate close to expiry, the "recovery option still set" warning, and a job whose restoration fails on a
  node that is online.
- `contrast.py` reads the default state of a page only, and does not measure text over gradients, images or charts.
- `check.py` presses the switches of a page's first state and, one level down, the switches that only appear after
  a press. A state three presses deep is not visited.
