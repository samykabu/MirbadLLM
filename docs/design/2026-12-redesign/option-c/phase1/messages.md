# Phase 1, package B: System messages

Branch `redesign/c-phase1-messages`, with `origin/redesign/c-phase1` merged in twice (1e10b40 at e2cc263, 8bc410d
at 03ee303). Files: `Components/Layout/RecoveryBanner.razor`, `MaintenanceBanner.razor`, `TakeoverBanner.razor`
(+ `.razor.css`), `WhatsNew.razor` (+ new `.razor.css`, `.razor.js`), `ReconnectModal.razor` (+ `.razor.css`,
`.razor.js`), the `#blazor-error-ui` block of `Layout/MainLayout.razor`, one section at the end of
`wwwroot/c.css`, and the tests `Web/SystemMessagesTests.cs` (new), `Web/TakeoverBannerTests.cs`,
`Web/HardeningTests.cs`, `Web/MaintenanceBannerNodeScopeTests.cs`, `Benchmarking/PerNodeJobTests.cs`.

## 1. State

Done in this branch: every message the shell shows above or over a page is an option C part.

| Message | What it is now |
|---|---|
| Recovery mode | Full-width `c-banner--bad`, `role="alert"`, `data-needs-action`, primary link **Open Restore** |
| Recovery option still set | `c-banner--warn`, `role="status"`, link to Restore, no `data-needs-action` |
| Takeover needed | `c-banner--bad`, `role="alert"`, `data-needs-action`, one line per node, node names link to the node |
| Takeover option still set | `c-banner--warn`, `role="status"` |
| Takeover done | `c-banner--ok`, `role="status"`, Dismiss |
| Take over… / Continue… dialogs | `c-dlg` with the same plan, typed phrase and refusals; the login-off note prints the real flag file |
| API paused (a job) | `c-banner--warn`, `role="status"`, View progress, **Stop** opens a `ConfirmDialog` |
| API paused (recovery mode) | Same banner, no time, no Stop, **Open Restore** |
| API paused (serving restoration) | Same banner, names the paused models, **Open job** only |
| What's new | `c-callout--info`, six lines in total, "n of m" per group, Help opens it again |
| Connection lost | Full-width `c-banner--warn` status line under the two bars, then a `c-dlg` with five states |
| Page error | `c-banner--bad` at the foot of the window: Reload, Overview, Dismiss |

The takeover's safeties are the code that was there: the typed phrase and node id, the session check, the budget
key, the refusal texts, the login-off rule. Only markup and words around them changed. `TakeoverBannerTests` keeps
every earlier test, updated to the new markup.

Banner order is unchanged: recovery, takeover, API paused, What's new, tip.

Last full run, at fde7c18 (after the second merge): `dotnet build tests/MirbadLLM.UnitTests` 0 warnings, 0 errors;
`dotnet test tests/MirbadLLM.UnitTests` 6,126 tests, 0 failed, 6,113 passed, 13 skipped.

## 2. Earlier work

None. No work in progress existed for these parts.

## 3. Decisions, and where this differs from the design

### The words follow what the product does

- **Serving restoration (the phase 0 defect).** A window whose id starts with `recover-` has no job to stop and
  its "model" is the literal text "serving restoration". It gets its own sentence: which node, which models are
  paused, that other nodes keep serving, and that the job's page has **Retry serving restoration** when it reads
  Recovery required. It has **Open job** and no Stop. Demo state `attention` shows it.
- **Restore window.** The only window of kind Restore is recovery mode. Its end is a rolling estimate, so no time
  is printed, and nothing can be stopped from the banner. The design's "a restore is stopped on Restore" is left
  out because it is not true for this window.
- **Stop dialog.** A benchmark's dialog says the measurement is not saved and no model restarts. A tuning run's
  dialog says the saved settings come back. Both name the node whose models serve again. A stop that finds no
  job stays in the dialog: "Nothing was stopped: no … on X is running any more."
- **What's new.** The groups take a line in turn (Added, Fixed, Changed), each its newest first, up to six in
  total. With the real notes the newest pull request alone held six long lines of one group and the notice was
  503 px high. A line shows its first three rows; the pull request number comes first so the cut never hides it.
- **Missed 15.** A foot line says when the notice opens: once per browser after an update, not on a first visit,
  and not by itself when the browser cannot store the marker. Help › What's new opens it in all three cases.

### Differences from the design

| Where | Design | Here | Why |
|---|---|---|---|
| Pause notice | Short sentence | Keeps "clients get 503 with a Retry-After"; model and node are links; the end as a local time | It is what a client sees, and rule 0.2 (one destination per link) |
| Restore window | "N min left", "stopped on Restore" | No time, no Stop, Open Restore | See above |
| Restoration window | Not drawn | A third sentence with Open job | Phase 0 defect |
| Takeover done | Dismiss | Dismiss, no toast | Nothing happened that needs a report |
| What's new | The six newest lines overall, no pull request numbers | A line per group in turn, cut after three rows, a foot line; the pull request number of today's notice is kept and leads the line | See above. To go back to newest first, change `Groups` in `WhatsNew.razor` |
| Page error bar | What Dismiss leaves is said under the bar | Said in the bar's sentence and in the button's name | The review aid's text is not on the product page |
| Recovery mode | Two notices | Recovery banner and the API paused banner, each with Open Restore | Both are true at once in the product |
| Connection | Banner first, dialog if the first retry fails | Browser offline: banner alone, dialog about 9 s later. Server gone: both at once | Blazor reports "retrying" at once when the server is gone |
| What's new, tip | Inside the page column | Margins on the callout and the tip slot, in my c.css section | Replaces the frame's `.c-notices:has(...)` padding rules, which also padded banners |
| Focus | Not drawn | When a notice or its dialog goes away with the focused button, `#main` takes the focus | Otherwise the next Tab starts at the top bar |

### Found on the way

- A Razor `@:` text line that holds a tag compiles to half a tag per render frame. bUnit joins the frames and
  passes; the interactive browser prints the attributes as text. The five components use no `@:` with tags, and
  `TheNoticesOwnRulesAreInTheirSectionOfTheStylesheet_AndTheTourKnowsEveryBanner` guards it.
- Razor drops whitespace-only text between an element and a code block. The sentence tests compare whole
  sentences, so a missing space fails a test.
- On Sign in (`c-bare`) there are no bars: `:root:has(.c-bare) { --c-bars: 0px; }` puts the connection banner at
  the top of the window.

## 4. Coverage

"Seen" means seen in a browser on port 8092 at 1366 dark, on the merged tree, and measured at 400, 1366 and 1920,
dark and light, above Models and `/dev/kit` (full width, no sideways scroll, every button inside the window).
Tests are in `SystemMessagesTests` (S), `TakeoverBannerTests` (T), `HardeningTests` (H),
`MaintenanceBannerNodeScopeTests` (N), `PerNodeJobTests` (P).

### `_src/cov/10-shell-overview.tsv`

| Row | State | How checked |
|---|---|---|
| 25 connection banner with the age | met | Seen: browser offline, banner alone, "from 12 s ago"; pushes the page down 33 px; H `Reconnect_ShowsANonBlockingBannerFirst_AndTheDialogCannotBeEscapedWhileDown` |
| 26 five states and messages | met | Seen: "retrying" with my container stopped; failed, paused, resume-failed forced with the state event; same H test |
| 27 Retry, Resume, Try now, Reload page, no Esc | met | Seen: Try now focused, Esc does not close, Try now closes the dialog once the server is back; Reload page reloads; focus moves to the first button of each state |
| 28 page error bar | met | Seen with the bar forced visible: Reload, Overview, Dismiss by Tab, Overview opens `/`; H `ThePageErrorBar_OffersReloadAndOverview_AndSaysWhatDismissLeaves`. Reload and Dismiss after a real error: not checked |
| 43 banner order | met | Seen: order of `.c-notices` children; read in the code |
| 44 recovery mode | met | Seen in `recovery`; keyboard to Open Restore, Enter opens `backup?tab=restore`; S `RecoveryMode_IsAnAlertBannerThatNeedsActionFirst_WithAButtonToRestore` |
| 45 recovery option still set | met | S `TheRecoveryOptionStillSet_IsAStatusLine_NotAnAlert_AndTheTourDoesNotWaitForIt`; not seen in a browser |
| 46 takeover option still set | met | Seen with `MirbadLLM__Fencing__Takeover=true`; T `TheTakeoverOptionWithoutAnIdShowsTheEveryBootWarningAsAStatusLine`, `TheOneShotOptionOnceUsedSaysItIsIgnoredAndShouldBeRemoved` |
| 47 takeover action banner | met | Seen in `takeover,password`; node link opens `nodes/demo-away`; T `AStaleNodeShowsTheFailedBannerWithTheCachesReasonAndATakeOverAction` |
| 48 Take over… dialog | met | Seen: Enter opens, focus on Cancel, confirm on only with the whole phrase, Esc returns to the button, input empty on reopen; login-off note prints `/tmp/mirbadllm-demo/master/takeover`; T `TheTakeoverDialogIsOptionCsAndKeepsItsPlanAndTypedPhrase`, `WithAdminLoginDisabledTheDialogPrintsTheRealFolderOfTheFlagFile` |
| 49 Continue… dialog | met | T `AReturningNodeWithAHigherEpochIsContinuedWithTheTakeoverIdAndEpochTheOperatorSaw`, `AContinuationWhoseAgentEpochMovedIsRefusedInPlace`; not seen in a browser (no demo state has a returning node) |
| 50 takeover done | met | Seen: the takeover was performed on my own throwaway container; the notice, Dismiss by keyboard, focus on `#main` after |
| 51 notice for a restore | met, with the difference above | Seen in `recovery`; S `TheRecoveryModeWindow_SaysWhyTheApiIsPaused_WithoutATimeOrAStop_AndOpensRestore` |
| 52 a job pauses the whole API | met | N `TwoWindows_RenderOneNoticeEach_GlobalOneKeepsTodaysText`; not seen in a browser |
| 53 a job pauses one node | met | Seen with a benchmark started by hand; N `NodeWindow_NamesTheNode_AndListsTheExemptModelsStillServing` |
| 54 View progress | met | Seen: link to `models/fake-coder/benchmark` |
| 55 Stop asks first | met | Seen: dialog, focus on "Keep it running", cancel and Esc keep the job, confirm stops it, button reads "Stopping…" with its reason; S `ThePauseNotice_IsAStatusBanner_AndStopAsksBeforeAnythingIsStopped`, `ABenchmarksStopDialog_SaysNothingRestarts_AndNamesTheNodeThatServesAgain`, `AStopThatStopsNothing_StaysInTheDialogAndSaysSo`; P `TheBannersStopButtonStopsItsOwnWindowsJobNotTheOtherNodes`. The refusal: test only |
| 56 read every 2 s | met | Read in the code (the timer is unchanged); the banner left within 6 s of the stop |
| 57 What's new, six lines | met | Seen on a build with its commit and notes: 2 of 11, 2 of 5, 2 of 9; S `AfterAnUpdate_WhatsNewHoldsSixLinesInTotal_TheNewestOfEachGroup_AndEachGroupSaysNOfM`, `AGroupWithFewLinesLeavesItsTurnsToTheOthers_AndAShortListIsShownWhole` |
| 58 All releases, Got it, Help reopens | met | Seen by keyboard: Got it stores the build, Help › What's new opens it, focus returns to Help; S `GotIt_RemembersTheBuild_AndHelpOpensTheNoticeAgain` |
| 59 tip slot | met for its place and margins (the tip is the tour's) | Seen: the Overview and Tune tips alone and under What's new, at the three widths |

Phase 0 defect, serving restoration: S `AServingRestorationWindow_NamesThePausedModelsAndOpensTheJob_WithNothingToStop`;
seen in `attention`, Open job by keyboard lands on the job with Retry serving restoration.

### Findings

| Row | State | How checked |
|---|---|---|
| SH-12 | met | Row 57 |
| SH-14, D-13 | met | Rows 44, 45 |
| SH-11 / D-14, the banner's part | met | Rows 44, 51: both banners link to Restore |
| SH-01, my part | met | `data-needs-action` on recovery mode and the takeover banner only; seen in the DOM; S and T tests |
| XC-03 | met for Stop | Row 55 |
| XC-04 | met | The refusal stays in the dialog; the done notice stays above the page |
| XC-12, XC-13 | met | Rows 26 to 28: every dead end has Reload page, the error bar has Overview |

### `changes.md`, section 0 and items 12 to 17; `missed.md` 15, 16

| Item | State | How checked |
|---|---|---|
| 0.2 one destination per link | met | Model names open the model's Overview, node names the node, the job its page; seen |
| 0.3 one confirmation rule | met | Row 55 |
| 0.4 outcome where the user is | met | Row 55, row 50 |
| 0.5 a disabled control says why | met | "Type the phrase to confirm", "Needs admin login", "The job is being cancelled", visible beside the button; `check.py` 0 problems |
| 12 | met | Rows 44, 45 |
| 13 | met | Rows 51, 55 |
| 14 | met | Rows 57, 58 |
| 15 | met | Rows 25 to 27 |
| 16 | met | Row 28 |
| 17 | met | Rows 47, 48 |
| missed 15 | met | Seen: first visit shows nothing and Help opens it with the foot line; a browser without storage gets its own foot line; S `AFirstVisit_OnlyRemembersTheBuild_AndTheNoticeSaysSoWhenHelpOpensIt`, `ABrowserThatCannotStoreTheMarker_GetsNoNoticeByItself_AndTheNoticeSaysWhy`, `ABuildWithoutNotes_ShowsNothingByItself_AndHelpStillGetsAnAnswer` |
| missed 16 | met | Row 45: the "still set" notice is a status line |

### Checks run on the final image

| Check | State of the demo | Result |
|---|---|---|
| `check.py --only dev/kit --no-others` | `attention` | 0 problems, 13 states pressed, 5 dialogs |
| `check.py --only dev/kit --no-others` | `takeover` (earlier image) | 0 problems, 6 dialogs |
| `contrast.py --only dev/kit,models --no-others` | `attention` | 808 text nodes, 0 under the floor |
| `contrast.py --only dev/kit --no-others` | `recovery` | 106 text nodes, 0 under the floor |
| `contrast.py --only dev/kit,models --no-others` | `takeover` (earlier image) | 700 text nodes, 0 under the floor |
| contrast.py's measure, run by hand | What's new; connection banner and the four dialog states; page error bar | 0 under the floor, both themes, both pages |
| `keys.py` | calm | 186 of 186 |
| `keys.py` | `attention` | 184 of 184 (two notes: the Tune page there has no Tune button and no tip) |

### Screenshots at 1366 dark, next to the design's

`messages-recovery.png`, `messages-takeover-banner.png`, `messages-takeover-option.png`,
`messages-takeover-dialog.png`, `messages-takeover-done.png`, `messages-paused.png`, `messages-restoration.png`,
`messages-stop-dialog.png`, `messages-whats-new.png`, `messages-connection-banner.png`,
`messages-reconnect-dialog.png`, `messages-page-error.png` in this folder. Differences seen against
`design-ss-*.png`:

- All: no review aid around the message. The top bar is the frame's and shows the demo's counts and chips.
- Paused: the longer sentence with the 503 and the links; the time is a clock time.
- Takeover: the headline is the product's for one stale node; the node's reason comes from the product and ends
  "(design §4.2)"; the option line names `MirbadLLM__Fencing__Takeover` where the design says "the option".
- What's new: the pull request number leads each line; long lines end in "…"; the foot line.
- Connection: none in the banner and the dialog, apart from the age that counts.
- Page error: the sentence is longer by "the page no longer reacts, and Dismiss only hides this bar".

## 5. For the lead, when integrating

Files of other packages changed here, each as small as it could be:

| File | Change | Why |
|---|---|---|
| `Components/Layout/MainLayout.razor` | Only the `#blazor-error-ui` block | Item 16 |
| `wwwroot/c.css` | The section "product additions, phase 1: system messages" at the end. The frame's two `.c-notices:has(> :not(:empty):not(.c-ui):not(dialog))` padding rules are removed; a comment points to my section | Every notice is rebuilt now; the padding also moved full-width banners |
| `tools/ui-check/check.py` | `'data-whatsnew-open'` added to `hooks` | The hook has behaviour now |
| `Web/HardeningTests.cs`, `Benchmarking/PerNodeJobTests.cs`, `Web/MaintenanceBannerNodeScopeTests.cs` | Assertions follow the new markup; one new test for the error bar | A test that named old markup is updated, none is deleted |

Things to know:

1. **`:root:has(.c-bare) { --c-bars: 0px; }`** is in my section. If the frame sets `--c-bars` for Sign in itself,
   drop mine.
2. **Top bar chips in two states are the frame's and read oddly.** In `recovery` the chip reads "API paused · 5
   min" though the end is a rolling estimate. In `attention` it reads "demo-old paused · 4 min" for a restoration
   that has no end time. The banners print no time for these two windows.
3. **`tour.js` `BANNERS` is unchanged.** What's new and the tip are callouts and are not in it. Add them if the
   tour must step around them.
4. **The focus rule lives in `WhatsNew.razor.js`** and covers everything in `.c-notices`. It is loaded on every
   page because the notice listens for the Help entry. `shell.js` would be a more natural home.
5. **The typed phrase can lose characters when the server is slow.** Seen once while the test suite ran on the
   same machine: fast typing gave "the previomatopped". The input's binding (`value` plus `@oninput`) is the one
   that was there, and I left it, since the brief says to keep the takeover's safeties as they are. Confirm stays
   off until the phrase is right, so the failure is safe, but an operator on a slow link will meet it.
6. **"(design §4.2)"** at the end of a node's reason is the fencing cache's text, shown to operators. Not mine.
7. **Console error on Sign in**, signed out: "Unexpected token '<' … is not valid JSON". `/_blazor/initializers`
   is redirected to `/login`. Not mine.
8. **What's new needs a build with `SOURCE_REVISION` and a generated `deploy/release-notes.json`** (demo.md §4).
   The generated file is not committed.
9. **`keys.py` failed once under load** ("fit: the Activity panel is inside the window at 1366 dark") and passed
   on the next run.

Not checked: Reload and Dismiss after a real unhandled error; the Stop refusal, the Continue dialog, the
whole-API pause and the "recovery option still set" line in a browser (tests only); "failed", "paused" and
"resume-failed" by themselves (forced with the state event; "failed" did not come by itself within 100 s); a
tuning run's stop dialog in a browser; a screen reader.
