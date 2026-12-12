# Phase 1, package E: demo states

Branch `redesign/c-phase1-demo`, cut from `redesign/c-phase1` at beba343 and merged with it again at 1e24d1d (the
new frame). Files: `deploy/demo/demo.sh`, `deploy/demo/agent.demo-lab.json` (new), `tools/ui-check/preview.sh`,
`tools/ui-check/preview.ps1`, `tools/ui-check/README.md`, and the tests in
`tests/MirbadLLM.UnitTests/Deploy/DeployArtifactsTests.Release.cs`. Nothing under `src/` changed.

## 1. State

Done. The demo image starts in other states when `DEMO_STATES` is set:

    DEMO_STATES=attention tools/ui-check/preview.sh
    tools/ui-check/preview.ps1 -States attention
    docker run --rm -p 127.0.0.1:8080:8080 -e DEMO_STATES=attention,password mirbadllm-demo:preview

It is a list of words, separated by commas or spaces. Without it `demo.sh` does what it did: the same two nodes,
four models, settings and log lines, and no file a state writes. An unknown word, or `empty` with `attention`, stops
the script with exit code 1 before it starts anything.

Last full run of `dotnet test tests/MirbadLLM.UnitTests`, after the merge: 5,996 tests, 0 failed, 13 skipped. The
build has 0 warnings and 0 errors.

## 2. What each state shows

Read in a browser at 1366 px, dark, in the new frame (image built from this branch after the merge).

| State | Top bar | Activity | Banner |
|---|---|---|---|
| none | Ready 4 / 4, Nodes 2 / 2, no count on a goal | "Nothing needs you" | none |
| `attention` | Ready 4 / 8, Nodes 3 / 4, Serve 1 ("1 model failed"), Operate 2 ("2 nodes need you"), chip "demo-old paused · 4 min" | 4 need you, 2 running | pause banner for demo-old |
| `takeover` | Ready 4 / 4, Nodes 2 / 3, Operate 1 ("1 node needs you") | 1 needs you | takeover banner, "Take over…" opens its dialog |
| `empty` | Ready 0 / 0, Nodes 2 / 2 | "Nothing needs you" | none |
| `password` | as the fleet it is combined with | the same | none; every page redirects to Sign in first, `/api/*` answers 401 without a session, `/v1` stays open |
| `recovery` | Ready 0 / 0, Nodes 0 / 0, chip "API paused · 5 min" | "Nothing needs you" | recovery banner and "API paused while a backup is restored"; `/v1/models` answers 503 |

The four items of `attention` under "Needs you": "fake-vision failed" (Fix, Logs), "demo-new waits for approval"
(Review), "demo-old is Offline" (Open node), "Benchmark job · <time> UTC needs recovery" (Open job). Under
"Running": "A job waits for its serving restoration" and "fake-reasoner is starting on demo-lab", with its elapsed
time. The other models: `fake-embed` and `fake-archive` Stopped, the four calm models Ready with traffic.

Screenshots, 1366 dark: `demo-attention.png`, `demo-attention-activity.png` (the open panel),
`demo-attention-models.png`, `demo-attention-nodes.png`, `demo-attention-jobs.png` (the job on the Evidence Board),
`demo-takeover-signin.png`, `demo-takeover.png`, `demo-takeover-dialog.png` (from `takeover,password`),
`demo-empty.png`, `demo-empty-models.png`, `demo-recovery.png`.

## 3. How each state is produced

Everything goes through what the product offers: more fake agents, and the same API calls the calm fleet uses
(`POST /api/models`, `/api/models/{id}/start`, `/api/nodes/{id}/approve`). The pages read it from `FleetStatus`,
`ShellStatus` and the stores as they read a real fleet.

| What | How |
|---|---|
| Starting (`fake-reasoner`) | A third node `demo-lab` whose fake runtime takes an hour to load a model (`StartDelay` in `agent.demo-lab.json`). |
| Failed (`fake-vision`) | `demo-lab`'s port range is the one port 18102, which is also the third port of `demo-dgx`'s range. `fake-reasoner` holds it, so the third model on `demo-dgx` cannot listen: the fake runtime reports the error a container gives when its published port is taken. The test pins the port arithmetic. |
| Stopped (`fake-embed`) | Added and never started. |
| Pending approval (`demo-new`) | Enrolled with a join token and never approved. Its agent does not run. |
| Offline (`demo-old`) | Enrolled, approved, given the model `fake-archive`, and its agent never runs. |
| Job that needs recovery | Two files in the master's data folder, written as a master leaves them when it stops in the middle of a job on `demo-old`: the job's record (`scenario-jobs/<id>.json`, Running, with its roster) and its hold on the model (`ownership.json`). The script then restarts the master. The product does the rest at boot: it marks the job "Interrupted / Recovery required", holds the pause on `demo-old` and waits for the node. |
| Takeover (`demo-away`) | Enrolled and approved; before its agent starts, the script writes the agent's `fencing.json` naming another master at epoch 7. The agent refuses this master (epoch 2) with "stale master". |
| `password` | The fleet is seeded without a password (the API calls need none), then the master restarts with `MirbadLLM__AdminPassword=demo`. |
| `recovery` | The master starts alone with `MirbadLLM__Recovery__Mode=FleetRestore`. |
| `empty` | The model list is empty. |

Decisions:

- **Three files are written by hand**, in the product's formats: the job record, the ownership record and the
  fencing file. No API creates them. A benchmark job is queued only from the page, and a job that really runs in
  the demo finishes "Verified" in seconds. A job record alone is not enough either: with a node that answers, the
  master restores an empty roster at once and the job leaves the list within 45 s. So the job sits on the node
  that never answers, and "Retry serving restoration" fails with "demo-old has not reconciled its runtime
  operations.", which is what the product says in that case.
- **The script approves nodes itself** when a state adds nodes (`MirbadLLM__DevJoinTokens__AutoApprove=false`), with
  the call the Nodes page makes. The join helper's own approval would also approve `demo-new`.
- **No generic pass-through of settings.** The preview scripts pass `DEMO_STATES` only. `demo.sh` hands the
  container's environment to the master as before, so `docker run -e MirbadLLM__…` still works for one-off needs.
- **`docs/setup.md` is unchanged**: the demo an operator starts from it behaves as before.

`attention` restarts the master once (about 10 s more), and so does `password`. The health file is written last in
every state, so `deploy/release.sh` and the image's health check wait as before. In `attention` the file appeared
29 s after the container started.

## 4. By hand

| To see | Steps |
|---|---|
| Pause banner for a running benchmark, "View progress" and "Stop benchmark" | `curl -X POST http://127.0.0.1:8095/api/models/fake-coder/benchmark` (it ran 58 s here); `curl -X DELETE http://127.0.0.1:8095/api/benchmark` stops it. With `attention` the bar then reads "2 nodes paused" and two banners show. |
| A benchmark job that runs | Evaluate, "Run a job": pick "Reconcile two ledgers" and fake-coder, allow the pause, queue. It ends "Completed", restoration "Verified". Done once, in the old shell. |
| "MirbadLLM__Fencing__Takeover is still set" | `docker run -d --rm --name mirbadllm-p1-demo -p 127.0.0.1:8095:8080 -e MirbadLLM__Fencing__Takeover=true mirbadllm-demo:p1-demo` |
| What's new | See below. |
| The takeover itself | `DEMO_STATES=takeover,password`, sign in with `demo`, "Take over…", type the sentence. Not pressed in this package. |
| A draining node | `curl -X POST http://127.0.0.1:8095/api/nodes/demo-pc/drain`, and `…/undrain` to end it. With `attention`: "5 need you", Operate 3, the item "demo-pc is draining". |

**What's new** needs a build that knows its commit and carries release notes. A local build has neither
(`1.0.0+unknown`, an empty `deploy/release-notes.json`). This worked:

    GITHUB_TOKEN="$(gh auth token)" python deploy/release-notes.py --repo samykabu/MirbadLLM \
      --head "$(git rev-parse HEAD)" --output deploy/release-notes.json
    docker build -f deploy/Dockerfile --target demo \
      --build-arg "SOURCE_REVISION=$(git rev-parse --short=12 HEAD)" -t mirbadllm-demo:whatsnew .
    git checkout deploy/release-notes.json

Start that image and open the console once: the browser stores the build and shows nothing. Then run
`localStorage.setItem('mirbadllm.seenBuild', '0000000')` in the browser's console and reload. The notice read
"MirbadLLM was updated to 1.0.0 · beba343 · 15 changes since this browser last saw it". I checked this in the old
shell, before the merge, and not again in the new frame. The generated notes file must not be committed.

## 5. Not shown, and why

- **A Degraded node.** It needs a certificate that expires within 14 days, a clock more than 30 s off, or an agent
  that reports bad health. The fake agent offers none of them without product code.
- **A stalled or slow Ready model** (the other two reasons a model needs the operator). They come from serving
  measurements the fake model server does not produce.
- **"The recovery option is still set" warning.** It shows after a finished fleet restore, which needs a version-2
  backup of a fleet.
- **A job whose restoration fails on a node that is online.** The job of `attention` waits for a node that is away.
- **A model that fails after it was Ready**, and the failed state of a download or an image pull: the demo has no
  downloads or pulls.

## 6. Checks run

Against my own container on port 8095.

Before the merge (the old shell), image built from this branch:

- Default demo: `check.py --url http://127.0.0.1:8095 --only dev/kit --no-others` printed
  "13 states pressed, 4 dialogs opened ok, 0 problem(s)". Ready 4 / 4, 2 / 2 nodes, attention 0. The data folder
  holds no `scenario-jobs` and no `ownership.json`.
- `attention`: the status bar read 4 / 8, 3 / 4 online, attention 4; the Activity button "4 need you" with the
  four items above; the pause banner; the job's page with "Retry serving restoration", pressed once. Four minutes
  after the start the eight model states and the job were unchanged.
- `attention`: `check.py --only dev/kit --no-others` ok; `keys.py --tour-steps 7`: 180 of 181 (see section 7).
- `takeover,password`, `attention,password`, `recovery`, `empty`: the data in section 2, in the old status bar.
- The refusals: `DEMO_STATES=bogus` and `DEMO_STATES="empty attention"` exit with 1 and one line on stderr. The
  unit test runs these too.

After the merge (the new frame), image rebuilt:

- Each state of section 2 read again by test id (`status-ready`, `status-nodes`, `goal-count-*`, `status-chips`,
  `activity-label`, `activity-count`, the items of the panel, the banners), and the screenshots taken.
- Default demo: Ready 4 / 4, Nodes 2 / 2, "Nothing needs you". `check.py --only dev/kit --no-others` now prints
  1 problem: "no behaviour: button. What's new in v1.0.0". It is the Help entry of the frame, listed in
  `frame.md` section 6 as waiting for the messages package. The `attention` state prints the same one.
- `attention`: `contrast.py --only dev/kit --no-others`: 492 text nodes, 0 under the floor.
- `attention`: `keys.py --tour-steps 9`: 183 of 184 checks. The one that fails is in section 7. With
  `--tour-steps 7` the tour check fails too, because the merged frame shows 9 steps.

Unit tests: `DemoImage_RunsTheMasterAndTwoFakeNodes_OnLoopback_InDevelopmentOnly` (the join line moved into a
function; the assertion follows it) and the new `DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState`: the
list of states in the script, each one documented in the script and in the README, the pass-through in
`preview.sh`, `demo-lab` loopback and Development-only, the port arithmetic of the Failed model, the names of the
nodes and models a state adds (none of the calm ones), and the refusals run with bash.

Not checked: `oldpages.py`, `shellwidth.py`, `measure.py` and the full `check.py` route list against a state;
`preview.ps1 -States` (written, not run); the states at 400 and 1920 px and in the light theme; `fake-reasoner`
past the ten-minute start timeout of the health monitor (seen Starting for four minutes).

## 7. For the lead, when integrating

- **`keys.py` fails one check against `attention`,** and the state is not the cause: "b moves to the page's own
  button when it is off". The script picks the first model Find lists, which is `fake-archive` there; its
  Run benchmark button is disabled, `shell.js` calls `focus()` on it, and a disabled button does not take focus
  (the focus stayed on the page title). The calm fleet never reaches this branch. For package keys: move the focus
  somewhere that can take it, or change the check.
- **`keys.py --tour-steps`**: the merged frame shows 9 steps, so 7 (the number in `keys.md`) now fails. 9 is the
  script's default.
- **The pause banner of `attention` is the restoration case**: "Node demo-old paused for benchmarking … running a
  benchmark on serving restoration", with "Stop benchmark". `BUILD-PHASE0.md` lists it as seen and not fixed (the
  button calls `CancelJob("recover-…")`, which matches no job; phase 1 rebuilds the banner). This state is where to
  see the rebuilt one.
- **Counts.** The Activity button says 4; the goals say Serve 1 and Operate 2. The fourth item, the job, is on no
  goal: Evaluate counts running jobs only. Decide if that is wanted.
- **The recovery banner has no box in the new frame**: an icon on its own line, then plain text
  (`demo-recovery.png`). For package messages.
- **The tour** is held by `tour.js` while a `[data-needs-action]` element is on the page. No banner carries that
  attribute in this branch. When package messages adds it, `takeover` is the state to check it with.
- `attention` always carries the demo-old pause. For a fleet with attention items and no pause there is no state.
- The released demo image accepts `DEMO_STATES` too (`docker run -e`). The password of `password` is the word
  `demo`, on a Development build: loopback only, as the demo already says.
