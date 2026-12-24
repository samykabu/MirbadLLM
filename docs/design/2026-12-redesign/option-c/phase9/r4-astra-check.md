## Verdict

| Mockup | Verdict |
|---|---|
| `v1.html` | Matches with fixes. Best for incident recovery. |
| `v1-stopped-open.html` | Matches with fixes. Correct expanded alternative. |
| `v2.html` | Matches with fixes. Best for placement, but scoping is incomplete. |
| `v3.html` | Matches with fixes. Best for monitoring. |

All four show the interruption, affected model and **Open job** without scrolling at 1366 × 768. I reviewed all 29 screenshots. I found no clipped primary actions at 400 px or obvious theme-specific layout failures.

## Fixes

1. **All four files, 1920 px, dark.** The shell says `Ready 4/18` while the verdict says `4 of 6 Ready`. Both are mathematically correct but measure different things. Use **4 Ready · 1 failed · 1 starting · 12 stopped** in the verdict. Keep **4 of 6** in Service level. This resolves the disagreement between the two frozen specs.

2. **All four files, all widths and themes.** The recovery explanation omits what prevents recovery. Replace it with **Recovery is waiting for demo-old to reconcile. fake-archive remains paused.** Shorten the failed-model explanation to **The model server could not bind to port 18102.** Keep the raw error in Activity. This also eliminates V3’s unnecessary “more” at 400 px.

3. **`v1.html`, `v1-stopped-open.html`, `v2.html`, 400 px, dark.** The six figures push Needs you below the first screen. Move the figures below Needs you and In progress on phones. V3 already puts urgent actions first.

4. **All four files, all widths and themes.** `fake-embed` says “no on-request policy.” The capture does not establish that. Change it to **Start policy not reported**.

5. **All four files, both themes.** Supply the missing calm and scoped DGX views. V2’s selected-machine screenshot still shows fleet-wide figures without identifying their scope. Add **Showing demo-dgx**, **2 on demo-dgx · 5 across the fleet**, and clearly distinguish scoped measurements from fleet-wide incidents.

6. **`ov.js` and all four HTML files, all widths and themes.** Selecting 5 or 60 minutes changes labels while retaining the 15-minute data. Sort again always reports fastest-first. Either implement those interactions against matching sample data or disable the unavailable choices in the review build.

## What the owner should know

**I would choose V1 with Stopped closed.** Opening it adds 527 px at 1366 and leaves 972 px of empty space beside the lower content. The failed, starting, paused and blocked models remain visible when closed.

V2 has the highest implementation and testing cost. It maintains two presentations of the same models, machine cards and fleet comparison, plus scoped history. Both presentations must stay synchronized through placement and state changes.

The new layouts need no demonstrated backend changes. Reliable historical incident markers, unsupported offline timestamps and guaranteed fit predictions remain separate backend questions.

The chart shape and memory-bar denominators are illustrative. The fit-check dialog also describes the check without performing it. These mockups support a layout decision, but they do not establish operational correctness.

I kept the review read-only and did not rerun `check.py` because it overwrites a screenshot.

<<<DELEGATION_RESULT>>>
status: successful
summary: I reviewed all 29 screenshots, both frozen specifications, the mockup notes and the relevant HTML and JavaScript. I identified six concrete fixes and recommended V1 with Stopped closed. I kept the workspace unchanged.
files_changed: none
<<<END_DELEGATION_RESULT>>>