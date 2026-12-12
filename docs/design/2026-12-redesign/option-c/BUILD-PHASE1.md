# Option C build, phase 1: shell, Overview, system messages, sign-in, profile, error pages

Branch `redesign/c-phase1`, pull request into `redesign/option-c`. Read `BUILD-PHASE0.md` first; this phase follows
its style decision and uses its parts.

Status: in progress. The work is split into packages; each has its own branch and worktree and is merged into
`redesign/c-phase1` by the session that leads the phase. "Where it stands" below is kept current.

## 1. Where it stands

| Package | Branch | Owner of | State |
|---|---|---|---|
| Spine | `redesign/c-phase1` | `Layout/NavMap.cs`, `Ui/RebuiltPageAttribute.cs`, `Ui/AttentionWords.cs`, their tests, this file | done (7ea22bc) |
| A1 Frame | merged, branch and worktree removed | `Layout/MainLayout.razor`, top bar, second bar, counts, readouts, chips, Help and account menus, the old pages inside the frame, `App.razor`, `wwwroot/c.css`, `wwwroot/js/frame.js`, `tools/ui-check/shellwidth.py` | done; notes in `phase1/frame.md`. On the merge with the keys package: 5,995 tests, 0 failed; `keys.py` 186 of 186 (nine tour steps, the tour and the list started from Help); `shellwidth.py` on every route at 400, 1366 and 1920 px: no page wider than its window |
| A2 Panels and keys | merged (3c41c5a), branch and worktree removed | Activity button and panel, Find, shortcuts and their dialog, the tour, `wwwroot/js/shell.js`, `wwwroot/js/tour.js`, `tools/ui-check/keys.py` | done; notes in `phase1/keys.md`. To look at again once the frame is merged: `keys.py` without `--tour-steps` (nine steps), the layers over the new top bar at 400 px, the tour started from Help |
| C Overview | merged (67f9b4d), branch and worktree removed | `Pages/Dashboard.razor`, `Widgets/*`, `wwwroot/js/overview.js` | done; notes in `phase1/overview.md`. On the merge: 6,038 tests, 0 failed, 13 skipped. The lead saw the page in `DEMO_STATES=attention` at 400 and 1366 px (Needs you with four items, the Not running group with a failed, a starting and two stopped models, the pending and the offline node, scoped to a node, the readout) and fixed two things there: a Not running row ended in a separator with nothing after it, and the scoped Service level note was clipped. |
| B System messages | `redesign/c-phase1-messages` (worktree `work/c-p1-messages`) | the banners, the reconnect dialog, What's new, the page error bar | a worker is building it (port 8092) |
| D Sign in and the rest | `redesign/c-phase1-auth` (worktree `work/c-p1-auth`, cut from 3c41c5a) | `Pages/Login`, `Profile`, `Error`, `NotFound`, the login and password endpoints in `Program.cs` | a worker is building it (port 8094) |
| E Demo states | merged (a7e31fb), branch and worktree removed | `deploy/demo/demo.sh`, `deploy/demo/agent.demo-lab.json`, `tools/ui-check/preview.sh` and `.ps1` | done; notes in `phase1/demo.md`. `DEMO_STATES=attention` (also `takeover`, `empty`, `password`, `recovery`) starts the preview with a failed, a starting and a stopped model, a pending and an offline node and a job that needs recovery. Nothing under `src/` changed |

**Handover, 11 Dec 2026.** The session that wrote the spine and started the first wave stopped at an account limit.
Its unfinished work is the three WIP commits above, one per package worktree (`work/c-p1-frame`, `work/c-p1-keys`,
`work/c-p1-overview`). A second lead session continues from them: each first-wave package has a worker that reads the
WIP diff against 7ea22bc, keeps what is sound and finishes it. The rules every package worker follows are in
`work/briefs/phase1-package-common.md` (outside the repository, next to the phase briefs). Order of work: first wave
(frame, keys, overview) in parallel, merged into `redesign/c-phase1` frame first; then the second wave (messages,
auth, demo) cut from the merged branch; then the checks of the whole phase in `work/option-c`, the screenshots and
the pull request. A merged package's worktree and branch are removed.

**Third lead session, 12 Dec 2026.** The frame is merged (two test files conflicted with the keys package; both
sides' assertions are kept). The two colour rules of the Activity button's label moved from its scoped style to
`c.css`, as the keys notes asked. Workers for the overview, auth and demo packages run in their worktrees; each merges
`origin/redesign/c-phase1` into its branch before its last checks, so the lead's merge is a fast one. The messages
package starts when one of them ends (three workers at most). The lead's preview is on port 8090
(`NAME=mirbadllm-c-phase1`). The demo package is merged and the messages package started after it. Draft pull request: #81 (CI green on the frame merge, Linux and Windows).

Each package writes its notes, its decisions and its coverage list (row, met or not met, how checked) to
`docs/design/2026-12-redesign/option-c/phase1/<package>.md`. The lead folds them into this file at the end.

## 2. The menu: every route and its place

The source is `src/MirbadLLM.Web/Components/Layout/NavMap.cs`; `NavMapTests` fails the build when a routable page has
no place, when the map names a route that does not exist, or when a menu link does not mark itself as current.

| Route | Goal (top bar) | Page (second bar) | Right end of the second bar |
|---|---|---|---|
| `/` | Overview | Fleet now | |
| `/monitoring` (redirects to `/`) | Overview | Fleet now | |
| `/models` | Serve | Models | |
| `/models/new` | Serve | Add model | |
| `/models/install` | Serve | Install from recipe | |
| `/models/{Id}`, `/models/{Id}/settings`, `/overview`, `/logs`, `/benchmark`, `/tune` | Serve | Models | the model's served name |
| `/chat` | Serve | Playground | |
| `/benchmark-jobs` | Evaluate | Run a suite | |
| `/jobs` | Evaluate | Evidence Board | the job, with `?job=` |
| `/benchmarks` | Evaluate | Results library | |
| `/scenarios` | Evaluate | Scenarios | |
| `/scenario-reviews` | Evaluate | Reviews | |
| `/benchmark-history`, `/benchmark-history/{ModelId}` | Evaluate | Saved runs | the model's served name |
| `/almanac-publisher` | Evaluate | Publishing | |
| `/nodes` | Operate | Nodes | |
| `/nodes/{Id}` | Operate | Nodes | the node's name |
| `/services` | Operate | Services | |
| `/backup` | Operate | Backups | |
| `/backup?tab=restore` | Operate | Restore | |
| `/releases` | Operate | Releases | |
| `/access`, `/connect` | Access | Connect | |
| `/access/keys`, `/keys` | Access | API keys | |
| `/access/tokens` | Access | Tokens | |
| `/access/mcp` | Access | MCP | |
| `/profile` | Account (account menu, not the top bar) | Admin profile | |
| `/dev/kit` (Development only) | Development (not in the top bar) | Option C parts | |
| `/login` | none, no shell | | |
| `/Error`, `/not-found`, any unknown address | none, top bar only | | |

Three entries of the design's sub-menus have no route today and are left out until their phase builds them:
Evaluate › Summary (the Evaluate link opens the Evidence Board until then), Operate › Add node (a dialog of the
Nodes page today) and Overview › System messages (a page of the design documents, not of the product).

## 3. Contracts between the packages

A package may rely on these and must keep its side of them.

1. **Scope.** The frame writes `c-ui` on each of its own pieces (top bar, second bar, banners, panels), never on
   an element around the page body: a page that is not rebuilt must stay outside `.c-ui`, or the element rules of
   `c.css` would restyle it.
2. **Rebuilt pages.** A page whose root is `<CPage>` carries `@attribute [RebuiltPage]`. The layout reads
   `NavMap.Find(address).Rebuilt`: a rebuilt page is rendered straight into `<main id="main">`, any other page
   inside the old frame (`<div class="page">`, the padding of app.css's `.main`).
3. **Hooks a page or a banner may put on its own buttons and links** (the keys package gives them behaviour in
   `wwwroot/js/shell.js` and `tour.js`):
   - `data-activity-open`: opens the Activity panel.
   - `data-find-open`: opens Find.
   - `data-shortcuts-open`: opens the shortcuts list (exists today).
   - `data-tour-start`: starts the tour (exists today).
   - `data-whatsnew-open`: shows the What's new notice again (the messages package gives it behaviour).
4. **Banners.** A banner that needs an action from the operator before anything else carries `data-needs-action`;
   the tour does not start, and waits, while one is on the page.
5. **Attention items.** The sentence, tone, icon and buttons of an `AttentionItem` come from `AttentionWords`; the
   Activity panel and the Overview's "Needs you" card both use it. `AttentionWords.On(items, nodeId)` scopes the
   list to a node.
6. **Styles.** `wwwroot/c.css` belongs to the frame package. Another package puts the layout rules of its own
   component in that component's `.razor.css` (BUILD-PHASE0 rule 5) and lists in its notes any shared rule it
   wants added.

## 4. Decisions

- **Evaluate's link** opens the Evidence Board (`/jobs`) until the Summary screen exists; the count on the goal is
  about jobs, and the board is where they are.
- **A failed model is said "failed"**, not "failed to start" as drawn: the Failed state does not say whether the
  model had started.
