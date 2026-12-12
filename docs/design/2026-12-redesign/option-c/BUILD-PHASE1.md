# Option C build, phase 1: shell, Overview, system messages, sign-in, profile, error pages

Branch `redesign/c-phase1`, pull request #81 into `redesign/option-c`. Read `BUILD-PHASE0.md` first; this phase
follows its style decision and uses its parts.

Status: built, merged into the phase branch and checked as section 5 says. The pull request waits for the
owner's review. The phase does not merge it.

## 1. Where it stands

The work was split into packages. Each had its own branch and worktree, wrote its notes to
`phase1/<package>.md`, and was merged into `redesign/c-phase1` by the session that led the phase. Every package
branch and worktree is removed.

| Package | Merge | Owner of | Notes |
|---|---|---|---|
| Spine | 7ea22bc | `Layout/NavMap.cs`, `Ui/RebuiltPageAttribute.cs`, `Ui/AttentionWords.cs`, their tests, this file | this file |
| A2 Panels and keys | 3c41c5a | Activity button and panel, Find, shortcuts and their dialog, the tour, `wwwroot/js/shell.js`, `wwwroot/js/tour.js`, `tools/ui-check/keys.py` | `phase1/keys.md` |
| A1 Frame | 104a4f9 | `Layout/MainLayout.razor`, top bar, second bar, counts, readouts, chips, Help and account menus, the old pages inside the frame, `App.razor`, `wwwroot/c.css`, `wwwroot/js/frame.js`, `tools/ui-check/shellwidth.py` | `phase1/frame.md` |
| E Demo states | a7e31fb | `deploy/demo/demo.sh`, `deploy/demo/agent.demo-lab.json`, `tools/ui-check/preview.sh` and `.ps1` | `phase1/demo.md` |
| C Overview | 67f9b4d | `Pages/Dashboard.razor`, `Widgets/*` (`wwwroot/js/overview.js` is deleted) | `phase1/overview.md` |
| D Sign in and the rest | e2cc263 | `Pages/Login`, `Profile`, `Error`, `NotFound`, `SignInPages.cs`, `wwwroot/js/auth.js`, the login, logout and password endpoints in `Program.cs` | `phase1/auth.md` |
| B System messages | 1fbb372 | the recovery, takeover and pause banners, the reconnect dialog and connection banner, What's new, the page error bar | `phase1/messages.md` |

Changes the lead made on top of the packages, each seen in a browser first:

- The two colour rules of the Activity button's label moved from its scoped style to `c.css` (the keys notes asked).
- `b` and `t` on a model's page: when the page's own button is off, the page scrolls to it and the focus goes to
  its reason. A disabled button takes no focus, and `keys.py` failed on it in the `attention` state.
- `shellwidth.py` no longer reports Sign in for having no top bar.
- Overview: a "Not running" row with nothing more to say ended in a separator; the scoped Service level note was
  clipped ("nothing should run here" now); in the first run the Nodes card was a third of the row and its table
  scrolled inside the card (half the row under 1700 px now).
- Sign in: a request the limiter rejected has its form read for the return address only when the body is at most
  16 KiB. `tools/ui-check/preview-signin.sh` is dropped: `DEMO_STATES=password` starts the same preview.
- The paused chip prints no time for a restore or a serving restoration. It read "under a minute" for as long as
  such a window stayed open.

History: the first lead session wrote the spine and started frame, keys and overview; it and the second were
stopped by account limits. The third merged the frame and ran the demo, overview, auth and messages workers to the
end (12 and 13 Dec 2026). The rules every package worker followed are in `work/briefs/phase1-package-common.md`,
outside the repository, next to the phase briefs.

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

More decisions, each from the package that took it. The full reasoning is in that package's notes.

- **Chips against readouts (frame).** When a chip does not fit beside the Ready and Nodes readouts, the readouts
  give way: they are repeated on the Overview, and a chip's message is nowhere else. With two chips (the demo as it
  starts) the readouts show from 1,500 px. To let the readouts win, move `'readouts'` after `'chip3'` in `ORDER`
  in `frame.js`.
- **Account menu with admin login off (frame).** It says "No sign-out: admin login is off" where the old shell
  had a Log out that led to a Sign in page nobody could pass. `changes.md` does not name this change.
- **Evaluate's count (frame).** It counts running jobs, as the design's own count does ("1 job running"). A job
  that needs recovery is in Activity and in Needs you, and on no goal's count.
- **One list of keys (keys).** `Shortcuts.cs` is the source; the dialog prints it, `shell.js` reads addresses from
  the page, and `keys.py` fails when the list and the behaviour differ. `keys.py` is not part of `dotnet test`.
- **The tour card is not modal (keys).** A banner that arrives during the tour can be answered.
- **No dash stands alone on the Overview (overview).** Each has its reason beside it: "not reported", "not
  measured", "no samples".
- **A model's state decides where it is listed (overview).** A stopped or failed model left the Leaderboard up to
  a minute late, because its last sample still counted as fresh.
- **A refusal is a state of its page (auth).** `/login?state=…` and `/profile?state=…` carry one word; nothing
  secret is in an address. A return address is kept only when it is local.
- **Serving restoration has its own pause sentence (messages).** It has Open job and no Stop. This is the phase 0
  defect: Stop called `CancelJob` on an id that is no job.
- **What's new takes a line of each group in turn (messages).** With the real release notes, the six newest lines
  were six long lines of one pull request.

## 5. Checks of the whole phase

Run by the lead in `work/option-c` on the merged tree, with the preview on `http://127.0.0.1:8090`. "Final
build" is the tree of 1fbb372, all packages merged. The demo states are those of `phase1/demo.md`.

| Check | Where | Result |
|---|---|---|
| `dotnet build tests/MirbadLLM.UnitTests` | final build | 0 warnings, 0 errors |
| `dotnet test tests/MirbadLLM.UnitTests` | final build | 6,126 tests, 0 failed, 6,113 passed, 13 skipped |
| The shell and banner tests after the chip fix (c6e6050) | filter on six classes | 182 passed; the whole suite ran in CI |
| `check.py --no-others` (seven rebuilt routes, 400, 1366 and 1920 px, dark and light, every state pressed, every dialog opened) | final build, calm | 0 problems |
| the same | final build, `attention` | 0 problems |
| the same | before the messages merge, `empty` | only "What's new has no behaviour", which the messages package then gave |
| `contrast.py --no-others` | calm; `attention`; `empty` | 1,860; 2,388; 1,244 text nodes, 0 under the floor |
| `keys.py` | final build, calm | 186 of 186, nine tour steps |
| `keys.py` | final build, `attention` | 184 of 184; two notes: the Tune page of the model it picks has no Tune button and no tip host |
| `shellwidth.py --routes all --widths 400,1366,1920 --no-stress` | final build, calm | no route wider than its window |
| `shellwidth.py` (three routes, plain and stressed, every 10 px) | final build, calm | the top bar fits at every width |
| 26 routes of pages not rebuilt, at 1366 and 400 px, dark (lead's Playwright script) | final build, `attention` | each has one H1, no console error, no sideways scroll, the right goal and page marked, the right trail |
| Help and account menus by keyboard at 1366 and 400 (lead's script) | after the frame merge | Enter and Space open, arrows, Home and End move, Esc closes and the focus returns |
| Sign-in flow (lead's script, `DEMO_STATES=attention,password`) | after the auth merge | signed-out visit lands on Sign in with the address kept; wrong password under the field; a return address of another site is dropped; sign-in opens the page first asked for; Sign out from the account menu; the session is gone after it |
| CI on the pull request | 74c346c (every package and every fix; the only later commit changes this line) | Build and test on Linux and on Windows, Deploy artifacts (lint), Changed files: success. macOS is skipped by the workflow |

Seen by the lead in a browser, besides the scripts: the Overview in `attention` at 1366 dark and 400 light (Needs
you with four items, the Not running group, the pending and the offline node, scoped to a node, the readout), the
first run in `empty` at 1366 and 400, the Activity panel with items at 1920 light, the serving restoration banner at
1366 and 400, the two recovery banners above Restore in `recovery` (after the chip fix: the chip reads "API paused"
with no time), Sign in in its wrong-password state, Admin profile signed in, and the screenshots of the packages
next to their designs. The `takeover` state was not started again by the lead; its worker's screenshots were read.

Not checked by the lead: the keyboard paths of the system messages and of the four rebuilt pages (their workers
drove them; `keys.py` covers the shell's), any browser but Chromium, a screen reader, and the states the demo
cannot produce (section 6).

## 6. Coverage and findings

The list is `phase1/coverage.md`: 182 rows, each with its state and how it was checked.

| Table | Rows | met | partly | not met | not this phase |
|---|---|---|---|---|---|
| `_src/cov/10-shell-overview.tsv` | 138 | 137 | 1 | 0 | 0 |
| `_src/findings/10-shell-overview.tsv` | 31 | 31 | 0 | 0 | 0 |
| `_src/findings/00-cross.tsv` | 13 | 1 | 11 | 0 | 1 |

`met` does not always mean seen in a browser: 54 rows say that a part of the row, or all of it, is held by a test
only. The states nobody saw in a browser, because no demo state produces them: a degraded or draining node, a
returning node (the Continue takeover dialog), a pause of the whole API, a tuning run's Stop dialog, the "recovery
option is still set" line, a request that really fails (Error under the product's own handler), a fleet of one
node, the red "could not be read" and amber "no history" callouts of the Overview, and a download in progress.

The eleven cross findings marked `partly` are met on this phase's screens; the other screens they name are
rebuilt in later phases. Row 134 (the agent update panel) is on the node's page, also a later phase.

## 7. Where the build differs from the design

Each package's notes have its full table (section 3 of each). The ones a reviewer will notice:

- **Top bar at 1366 px.** The design's sample has no chip. With the demo's two chips the Ready and Nodes readouts
  do not show at this width, and with one chip only "Ctrl K" goes.
- **Under 640 px the bars scroll away** with the page; the design keeps them on screen.
- **Nodes readout** leaves out a node that waits for approval; the design's sample counts it.
- **Overview.** The tile is "Memory free" (on discrete GPUs it is free VRAM). A starting model says "loading; its
  log shows the progress", with no "2-5 min". A failed model says "failed", and a degraded node's button is "Open
  node". The first run uses the Nodes card, not a "This host" card. In `attention` (five nodes, four notices) the
  page is 1,458 px high at 1366; the calm page is 891 px with the tip, the design's 903.
- **Admin profile and Sign in** say what the code does: tries are counted for sign-in and password changes
  together, the session also ends after 7 days without use, and the audit name is printed as it is in the log.
- **Not found** answers only an address no page answers. `/models/<wrong>/overview` is the model page's own "No
  model called" state.
- **Pause notices.** The sentence keeps "clients get 503 with a Retry-After". The recovery-mode pause has no time
  and no Stop. The serving restoration notice is not drawn in the design.
- **What's new** takes a line of each group in turn, cut after three rows, with the pull request number first.
- **Connection lost.** With the server gone the banner and the dialog come at once, because Blazor reports
  "retrying" immediately. The banner comes alone when the browser is offline.
- **Left out, as review aids of the design documents:** the "Review aid" strips, Help's "Show design notes", and
  Overview's "System messages" entry. Evaluate's Summary and Operate's Add node have no route yet (section 2).

## 8. What is left

For the owner to decide:

1. Chips or readouts first at 1366 px (one line in `frame.js`, above).
2. Whether a job that needs recovery should count on Evaluate. Today Activity says 4 while the goals say 1 and 2.
3. The account menu without Sign out while admin login is off.
4. The order of What's new (`Groups` in `WhatsNew.razor`).
5. Whether CI should run `keys.py`, `check.py` and `contrast.py`. They need the demo image and a browser.

Known and left as found:

- Not found reads the fleet with a blocking wait of at most 2 s for a model or node address, marked `shortcut:`.
  ASP.NET Core 10.0.16 sends a page run in place of a 404 as first rendered.
- Two workers saw one console error on Sign in with admin login on (`/_blazor/initializers` is redirected to Sign
  in). The lead's sign-in run logged none. The page works either way.
- The takeover's typed phrase lost characters once while the test suite loaded the machine. The binding is the one
  that was there; confirm stays off until the phrase is right.
- A node's fencing reason ends "(design §4.2)", the cache's own text.
- A comment above the password limiter in `Program.cs` still names the Services page.
- After a model was stopped and started, Fleet totals read "Crash-free < 1 min · since a crash". Not looked into.
- The focus rule for notices that go away lives in `WhatsNew.razor.js`; `shell.js` would be a more natural home.
- At 400 px the Leaderboard scrolls sideways inside its card, as in the design.

Not done in this phase: a screen reader pass, any browser but Chromium, and the states listed in section 6.
