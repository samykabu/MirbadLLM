# Phase 4, package reviews: Reviews (`/scenario-reviews`)

Branch `redesign/c-phase4-reviews`, cut from `redesign/c-phase4` at 836ee9f. Files: `Pages/ScenarioReviews.razor` and
`.css`, `Ui/ReviewOutput.razor`, `tests/MirbadLLM.UnitTests/Web/ScenarioReviewsPageTests.cs` (new). One shared file:
`Ui/ObjectLinks.cs` gained `Review(run, window, repetition)`, with a test in `ObjectLinksTests.cs`.
`Ui/TrialReviewSummary.razor` and `Orchestration/Benchmarking/ScenarioReviews.cs` are unchanged.

## 1. State

Done. Built, tested (bUnit), seen in the browser at 400, 1366 and 1920 px, dark and light, `check.py`, `contrast.py`
and `keys.py` clean in `library`, `attention,jobs,library` and the calm fleet. Screenshots at 1366 dark:
`reviews-reviews-1366.png` (an HTML output, preview open at 390 px), `-blind.png` (blind comparison, desktop preview
scaled), `-gone.png` (a link to a trial that does not exist), `-empty.png` (calm fleet, nothing to review).

Height (KIT rule 1): 768 px at 1366x768 (1.00x) in every state, 1080 at 1920x1080. The page is the design's "lock"
layout from 1101 px wide and 640 px tall: the groups, the prompt, the output and the rating form scroll inside their
cards. Narrower or shorter windows let the page flow (400 px: about 2,250 px for one output with three criteria).

## 2. What another package may rely on

- **Address of one trial:** `ObjectLinks.Review(runId, window, repetition)` =
  `scenario-reviews?run=<run id, "D" format>&window=<tokens>&repetition=<n>`. It is the address the job page's
  "Review this output" already writes by hand (`Ui/JobTrials.razor:234`, `TestId="trial-review"`); that link lands on
  exactly that trial. The page also reads `?run=` alone (it then says the link names no window and trial).
- **A plain visit** (`/scenario-reviews`) opens the newest group's first output.
- `data-testid`s: `reviews` (page), `reviews-stamp`, `review-groups`, `review-group` (a group row; `.c-sel` when open),
  `review-outputs` / `review-output-row` (outputs of the open group), `review-mode` (Rate one output / Blind
  comparison), `review-blind` and `review-blind-why` (Blind comparison off with its reason), `review-preview-size`,
  `review-prompt`, `review-prompt-text`, `review-prompt-trial`, `review-job`, `review-output`, `review-output-a`,
  `review-output-b`, `out-tabs-*` / `a-tabs-*` / `b-tabs-*` (an output's tabs; tab ids `tab-<prefix>-preview`,
  `-text`, `-images`), `out-preview-off`, `out-preview-open`, `out-preview`, `out-text`, `out-no-images`, `out-facts`,
  `review-rating`, `review-name`, `review-criterion`, `review-comment`, `review-share`, `review-save`,
  `review-outcome`, `review-for`, `review-look-for`, `review-blind-bar`, `review-vote-A`, `-B`, `-Tie`,
  `-Cannot-judge`, `review-next`, `review-blind-about`, `review-gone`, `review-gone-callout`, `review-gone-reason`,
  `review-gone-job`, `review-gone-instead`, `reviews-nothing`, `reviews-empty`, `reviews-loading`, `reviews-error`,
  `reviews-reload`. The old page had no `data-testid`s and no tests.

## 3. Decisions, and where the build differs from the design

- **Nothing saves on load, and `check.py` cannot save.** `check.py` presses `[role=tab]` and `.c-seg button` and
  opens `[aria-haspopup=dialog]`. The score buttons and the mode and preview switches are `.c-seg` buttons: they only
  choose. Save private rating and the four vote buttons are plain buttons (no `.c-seg`, no role, no `aria-haspopup`),
  so the script never presses them. A blind vote still saves on the click, as before (missed 22). Checked: the
  container held the demo's two ballots before and after every `check.py` run.
- **A link to a trial that cannot be reviewed** (5.17, RV-01, D-24) shows "Trial from the link · Not available" with
  the trial ("8K·3 of Landing page for a bakery on fake-coder"), the reason in words, the job it came from, and no
  output and no rating form. The reasons, from the code's own rules (`ScenarioReviews.razor` before: finished run,
  review criteria, a trial with an output): no run with that id; the link names no window and trial; the run has no
  finish record; the revision has no review criteria; the trial was Not reached (no record); Skipped; Failed (with
  the runtime's message through `BenchmarkJobResults.PlainReason`, never the raw body). "Open the job" opens the job's
  Trials tab; "Review 4K·1 instead" opens the nearest reviewable trial: the same run (same window first, then the
  nearest trial), else another output of the same group. The job's name is its suite name and `ShortDate` (read from
  the saved jobs only in this state).
- **The output picker is the list "Output of 4K·1"** under the groups (model, started, reviewers), as the design's
  later drawing (`reviews-x`), not the select of `reviews.html`. The output card's note is the model's name.
- **One preview control for both blind outputs is in the page head** (changes.md 5.20 says one control; the drawing
  has one per card). In single mode it is in the output card's header, as drawn. Off is the start, and a new output
  or pair starts Off again (as before). The "Preview is off" state has a button "Open at 390 px" (the UI check wants a
  next step in every empty state).
- **The desktop preview is scaled to its pane with CSS only**: the frame is laid out at 1024 (or 390) px and scaled by
  the pane's width over that, `min(1, tan(atan2(100cqw, 1024px)))` in a container query. Nothing scrolls sideways.
  Not built: the two blind panes "scroll together" (design annotation). Each preview is a sandboxed document the page
  cannot script, and the text panes have different lengths; RV-03's own words (one control, scaled, nothing sideways)
  are met.
- **The frame's `background: white`** stays inline on the iframe, as before: a page with no background of its own
  would otherwise be drawn on the dark pane.
- **Tabs of an output**: Preview only when the response holds an HTML page; Response text with the output tokens;
  Images with their count. The one that shows the output is open on arrival (Preview, else Images, else Response
  text; 5.19, row 47). The token count is a bare number in the pill ("402", read as "402 output tokens"): the shared
  `Tabs` part prints an int; the design wrote "402 tok". With no image, the Images tab says so in a line, not an empty
  state.
- **Group table**: Scenario (title, "4K·1 · 9 Dec 10:30", the revision's save date), Outputs, Awaiting (outputs with no
  rating). No blind win, loss or tie count anywhere on the screen (missed 25); the rating card shows reviewers and the
  mean of each criterion ("mean 4.0 of 5").
- **The rating card names its trial**: "Saves for 4K·1 of fake-coder." beside Save, replaced by the outcome after a
  save ("Saved for 4K·1 of fake-coder." / "Not saved: 1 criterion has no score.", the criterion marked). The note reads
  "private · 1 reviewer so far" or "private · awaiting review" (the old page's words for none).
- **Refusals in words**: a refused save says what to fix; the store's `ArgumentException` text is not shown (it can be
  the framework's own parameter text); an I/O failure says the master could not write to its data folder.
- **Blind comparison off** for a group with one model is an `ActionButton` with its reason, not a disabled segment:
  `check.py` would try to press a disabled `.c-seg` button and report it.
- **After a blind vote** the four buttons give way to "Next comparison" (primary; a new random pair of the group, as
  Start blind comparison drew it), the outcome names both models, and each output card names its model. The name
  stays. Keyboard: when the pressed control leaves the page (a vote, Next, a group or output row that becomes the open
  one) the focus goes to what took its place (the preference bar, the open row), not to the top of the page.
- **In-page choices do not change the address** (a group, an output, the mode). Only a link names a trial.
- **"Scenario"** on the prompt card opens `/scenarios`: there is no address of one scenario (the scenarios package may
  add one).
- **Prompt card**: the task (the scenario's description), the prompt this trial sent (`ScenarioRevision.TrialPrompt`,
  which gives the catalogue's per-trial packet for a built-in scenario, missed 10), and "4K window · trial 1 · scenario
  revision 00d4a103, saved 9 Dec 10:30". In blind mode the card has no note (it was cut at 1366).
- **Scoped CSS** is in `ScenarioReviews.razor.css` only (ReviewOutput is drawn only on this page), layout only.

## 4. Coverage

Rows of `_src/cov/40-library.tsv` (line number in the file):

| Row | Met | How checked |
|---|---|---|
| 2 Model benchmarks header actions (…Review outputs…) | not mine | library package (the sub-menu has Reviews) |
| 36 Title "Review outputs", back link | met | page title "Reviews"; Scenario and Job and trial on the prompt card; seen 1366 dark |
| 37 Message line for saved / errors | met | `Save_IsRefusedBesideTheButton…`, `ABlindVote_…`; outcome beside Save and in the preference bar; seen |
| 38 Empty text | met | `NothingToReview_…`; seen in the calm fleet (screenshot `-empty`) |
| 39 Review group select | met | group table with outputs and awaiting; `APlainVisit_…`; seen |
| 40 Rate an output / Start blind comparison (off with one model) | met | `BlindComparison_IsOffWithItsReason…`, `ABlindVote_…`; seen (badge group: off with reason) |
| 41 Title and collapsed Task and prompt | met | prompt card open with the trial's prompt; `ALink_OpensExactly…`; seen |
| 42 Execution select | met | "Output of 4K·1" list; `BlindComparison_…` (two rows); seen, keyboard |
| 43 Reviewers / Awaiting review, mean per criterion | met | `Save_IsRefused…` (note and mean); seen ("mean 4.0 of 5") |
| 44 Output / Output A / Output B | met | `ABlindVote_…`; seen |
| 45 Preview size and open/close, sandboxed 540 px frame | met | `ThePreview_IsClosedOnArrival…`; seen at 390 and 1024 px, 1366 and 400 |
| 46 Generated images | met | `AnOutputWithImagesOrText…`; seen (the badge, `…d4c201`) |
| 47 Response text expander | met | `AnOutputWithImagesOrText…`; seen (`…d4c102`) |
| 48 Private rating form, reviewer name and note | met | `Save_IsRefused…`; seen |
| 49 Anchors 1/3/5, score from the lowest allowed to 5 | met | `TheLowestScoreIsPerCriterion…`; seen |
| 50 Comment, Allow…, Save private rating | met | `Save_IsRefused…` (comment saved), seen, keyboard drive |
| 51 Blind preference: name, anchors, four buttons | met | `ABlindVote_…`; seen |
| 52 After a vote: locked, models shown | met | `ABlindVote_…`; seen with the keyboard drive (the name stays editable; it saves nothing until the next vote) |
| 53 A link that matches no trial opens the first entry | met (changed as 5.17) | `ALinkToATrialWithoutOutput…`, `EachReasonALinkStopsWorking…`; seen (screenshot `-gone`) |

Findings:

| Finding | Met | How checked |
|---|---|---|
| RV-01 exact trial or why | met | `ALinkToATrialWithoutOutput…`, `EachReason…`; seen |
| RV-02 prompt open, window, repetition, revision | met | `ALink_OpensExactly…`, `APlainVisit_…`; seen |
| RV-03 side by side, one control, scaled, nothing sideways | met (no scroll-together) | `ThePreview_…`, `ABlindVote_…`; seen at 1366 blind desktop; `check.py` no sideways scroll at 1366/1920 with the switches pressed |
| RV-04 dates, groups table, empty state | met | `APlainVisit_…` (ShortDate), `NothingToReview_…`; seen |
| D-24 no form for a trial the link did not name; card names its trial | met | `ALinkToATrialWithoutOutput…` (no rating, no Save), `review-for` in `APlainVisit_…` |
| XC-04 outcome beside the control | met (my part) | Save and vote outcomes in place; tests above |
| XC-06 disabled control says why | met (my part) | Blind comparison off with reason; `check.py` dead check clean |
| XC-09 one date format | met (my part) | `UiFormat.ShortDate` for revisions, runs and the job |
| XC-11 no sideways scroll at 1366+ | met (my part) | `check.py` at 1366 and 1920, every switch pressed |
| XC-12 icon and word, selected state, status announcements | met (my part) | "Not available" badge, selected rows `c-sel`, `ResultLine` role status/alert; `contrast.py` 0 under the floor; no screen reader run |

missed.md section 5: 9 (plain visit opens the newest group) met, `APlainVisit_…`; 10 (built-in prompt from the
catalogue) met, `ALink_OpensExactly…`; 20 (only finished runs with criteria, trials with output; said in the empty and
gone states) met, `NothingToReview_…`, gone page; 21 (lowest score per criterion) met, `TheLowestScore…`; 22 (vote
saves on click, Next comparison) met, `ABlindVote_…`; 23 (blind off with a reason) met, `BlindComparison_IsOff…`; 24
(preview closed until asked, sandboxed) met, `ThePreview_…`; 25 (no blind counts on the review screen) met,
`ABlindVote_…`.

## 5. For the lead

- `routes.json`, `rebuilt`: `/scenario-reviews` and, with `library`,
  `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c101&window=4096&repetition=1` (HTML), `…d4c102…` (text),
  `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c201&window=4096&repetition=1` (image) and a trial that does
  not exist, `/scenario-reviews?run=00000000-0000-0000-0000-000000d4c101&window=8192&repetition=3`. In a state without
  `library` the run addresses show the "no saved scenario run" state, which also passes.
- `Ui/JobTrials.razor:234` could use `ObjectLinks.Review(run.Id, cell.Window, cell.Repetition)` (the same address; one
  line in a file of the jobs/evidence owners).
- A `c.css` wish, not needed: the design draws a line under an output's tabs (`.rv-out .tabs { border-bottom }`); a
  colour cannot go in scoped CSS, so the tabs sit on the card without it.
- Rows that rest on tests only: the refusal and I/O failure sentences, "no finish record", "no review criteria",
  Skipped, the read error state (the demo has none of these).

## 6. Checks run

- `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. Full `dotnet test tests/MirbadLLM.UnitTests`: 6,593
  tests, 6,579 passed, 13 skipped, 1 failed: `LogsTests.AnOpenStreamWithNoLine_WaitsThenSaysNoOutputYet_AndAskAgainOpensItAnew`
  (not a file of this package; it passed when run again alone). The page's tests (16, with the Skipped case added after
  the full run) and `ObjectLinksTests` pass.
- Preview `mirbadllm-p4-reviews` on 8094: `check.py` and `contrast.py` on the five routes of section 5 in `library` and
  `attention,jobs,library` (0 problems, 0 under the floor), and on `/scenario-reviews` plus one run address in the calm
  fleet (0, 0). `keys.py` 186 of 186 in `library` and `attention,jobs,library`. Ballot files in the container: the
  demo's two before and after every `check.py` run.
- Playwright: every state at 400, 1366 and 1920 px, dark and light; keyboard only through both modes (a group and an
  output from the lists, the preview switch, the tabs with the arrow keys, scores with Space, Save, Blind comparison,
  a vote, Next comparison); no console error.
