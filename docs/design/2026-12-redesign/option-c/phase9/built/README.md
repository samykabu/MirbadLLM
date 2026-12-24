# Phase 9: the built Overview beside the V3 mockup

Screenshots of the final phase 9 tree (the demo image built from `redesign/c-phase9`), taken by the lead with
Playwright on 24 Dec 2026. Busy is the demo with `DEMO_STATES=attention,runtimes,imagepin`, the mockups' fleet; calm is
the demo with no state. Files: `built-<busy|calm>-<dark|light>-<1366|1920|400>.png` (the first window) and `…-full.png`
(the whole page), plus `built-busy-dark-1366-scoped-full.png` (`?node=demo-dgx`; it was taken without the theme
setting, so it is light). The mockups' screenshots are in `../shots/v3-*.png`.

The demo's figures move between captures (speeds, request counts, the clock of the starting model, the job's date),
so those numbers differ from the mockup's frozen capture. They are not listed below.

| Page | Built | Mockup |
|---|---|---|
| busy, 1366 | 1,776 px | 1,856 px (with two review-aid lines, about 80 px) |
| busy, 1920 | 1,741 px | 1,832 px (with the review aid) |
| busy, 400 | 3,611 px | 3,675 px |
| calm, 1366 | 1,438 px (with the one-time tip) | 1,473 px |
| calm, 400 | 2,438 px | not measured |

## Visible differences from the mockup, and why

1. **Needs you, the job's cause** reads "Waiting for node reconciliation.", the product's own sentence for that state.
   The mockup's "Recovery is waiting for demo-old to reconcile. fake-archive remains paused." (round 5 fix 2) is a new
   wording; the brief says to use the product's existing explanations and add no translation layer.
2. **Needs you, the failed model's cause** is the engine's first sentence, whole ("The fake model server could not
   listen on 127.0.0.1:18102: Failed to bind to address …"), cut at two lines with "more" that opens Activity. The
   product does not recognise a bind error, so it has no plain sentence for it (brief item 4). The mockup's "could not
   bind to port 18102" would need a new translation.
3. **The verdict's red line** is the product's short sentence per maintenance window ("fake-archive is paused. Its
   clients get 503 until the benchmark job restores it.") with the banner's buttons. The other pages keep the
   banner's long text.
4. **The one-time tip** (calm) sits above the verdict, in the layout's tip slot that every page uses; the mockup puts
   it under the verdict. The slot is outside the page's Blazor markup on purpose (`tour.js`), so the page cannot place
   it lower without changing that mechanism for every page.
5. **The 5 / 15 / 60 control** heads the "Last 15 min" group of figures, beside the figures it changes; the mockup
   puts it in the Load card's head.
6. **The figures** are two sunken groups (the kit's `c-figs`), not one bordered strip of six cells.
7. **The GPU legend** has one row per GPU without a colour swatch (common change 29: a dot only for a model drawn
   in the chart); the mockup joins equal GPUs on one row with a swatch.
8. **The chart's scale** is a round number over the window's highest stacked total (500 in the demo now); the
   mockup's capture had a spike to 5,000.
9. **The Nodes card note** starts with the node sentence ("4 online · 1 offline · 1 awaiting approval · 4 of 5 nodes
   report memory · scope a node for its history"); the mockup has the coverage only. The node order is the lists
   package's: pending first, then offline, then by name (the mockup puts demo-old first).
10. **Scope with two nodes** (calm) is the segmented control; its buttons print a state word only for a node that is
    not Online (the product's rule for node choices). The mockup prints "· Online" on each.
11. **Needs you's count badge** is not drawn when calm; the head says "Nothing needs you · nothing in progress".
12. **At 400 px** the six figures come before the chart (DOM order is the reading order and the tab order); the
    mockup draws the chart first. The Models rows are two-line items (name and action, then state and figures), as
    common change 32 asks; Running · queued, KV cache and Requests are left out at that width, as on every phone
    table of option C (`c-p2`), and stay in the Readout.
13. **The second bar** wraps below 1,101 px on the Overview (Scope, Updated and the four links do not fit one row),
    and between 641 and 1,100 px it scrolls away with the page instead of staying pinned (`phase9/shell.md` says why).
14. **Nodes, calm**: a node row shows its budget line ("budget 72.0 · 0.0 used") under the memory bar, as the product
    does today; the mockup leaves it out.
15. **Not drawn because the product has no data for it** (common change 34): event marks on the chart's time axis,
    a count of affected clients, a recovery time, a promise that a model fits.
