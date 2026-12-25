"""The top bar gives up content before it scrolls (redesign changes.md shell item 11; review SH-09, CC-03).

  python tools/ui-check/shellwidth.py [--url http://127.0.0.1:8090] [--routes models,nodes/demo-dgx] [--from 360] [--to 1920]
                                      [--step 10] [--widths 400,1366,1920] [--no-stress] [--shots DIR]

Opens each route and resizes the window from 360 to 1920 px in steps of 10 px. At every width it fails when
  wide     the document is wider than the window
  cut      a child of the top bar (or a link, readout, chip or button inside it) ends beyond the bar, is clipped by
           its own box, or is squeezed so that its words wrap
  rows     at 640 px and wider the top bar is not one row of 44 px, or the second bar is not 36 px
  goals    one of the five goals is not on screen, or has no name a screen reader can read
  hidden   a part that must show at every width does not: the brand, Find, Help, the theme and the account
It prints, per route, the widths at which the bar changes what it shows, so the breakpoints can be read off.
--widths measures only the widths named, in place of the range; "--routes all" takes every route of routes.json. A
"wide" line names the widest element that reaches beyond the window and says whether it is in the shell or in the page.

The demo fleet has no failed model, no job and nothing paused, so by default every width is measured twice: as the
page is, and "stressed" with what a busy fleet adds to the bar: a count on Serve, Evaluate and Operate (two digits
on one of them), a third status chip ("2 nodes paused · 1 h 05 min") and an Activity button with its label. The
stress parts are copies of the bar's own elements, so they take the room the real ones take. --no-stress skips it.
Exit code 1 when anything is found. Results are also written to artifacts/ui-check/shellwidth.json.
"""
import json
import pathlib
import sys

from signin import session_for

REPO = pathlib.Path(__file__).resolve().parents[2]

STRESS = r"""() => {
  const bar = document.querySelector('header.c-topbar');
  if (!bar || bar.dataset.stressed) return;
  bar.dataset.stressed = '1';
  const count = (a, text, cls) => { if (a && !a.querySelector('.c-count')) { const s = document.createElement('span'); s.className = 'c-count ' + cls; s.textContent = text; a.appendChild(s); } };
  const goals = bar.querySelectorAll('.c-goals a');
  count(goals[1], '12', 'c-bad'); count(goals[2], '1', 'c-warn'); count(goals[3], '2', 'c-warn');
  let chips = bar.querySelector('.c-chips');
  if (!chips) { chips = document.createElement('div'); chips.className = 'c-chips'; bar.querySelector('.c-searchbtn').before(chips); }
  const texts = ['Recovery mode', '/v1 open: no API key', '2 nodes paused · 1 h 05 min'];
  for (let i = chips.children.length; i < 3; i++) {
    const a = document.createElement('a'); a.className = 'c-badge c-badge--busy'; a.href = 'nodes';
    a.innerHTML = '<svg class="icon" viewBox="0 0 24 24"></svg><span class="c-lbl"></span>';
    a.querySelector('.c-lbl').textContent = texts[i]; chips.appendChild(a);
  }
  if (!bar.querySelector('.c-actbtn')) {
    const b = document.createElement('button'); b.type = 'button'; b.className = 'c-btn c-btn--ghost c-btn--icon c-actbtn';
    b.innerHTML = '<svg class="icon icon--lg" viewBox="0 0 24 24"></svg><span class="c-lbl">12 need you</span><span class="c-dot c-bad">12</span>';
    bar.querySelector('.c-searchbtn').after(b);
  }
}"""

MEASURE = r"""() => {
  const out = [];
  const de = document.documentElement, w = window.innerWidth;
  const bar = document.querySelector('header.c-topbar'), sub = document.querySelector('nav.c-subnav');
  const vis = el => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== 'hidden'; };
  const name = el => (el.getAttribute('aria-label') || el.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 28) || el.className;
  if (de.scrollWidth > w) {
    // who is it: the element that reaches furthest right, and whether it is a piece of the shell or of the page
    let worst = null, far = w;
    for (const el of document.body.querySelectorAll('*')) {
      const r = el.getBoundingClientRect();
      if (r.width > 0 && r.right > far + 0.5 && getComputedStyle(el).position !== 'fixed') { far = r.right; worst = el; }
    }
    const where = !worst ? 'unknown' : worst.closest('.c-topbar, .c-subnav, .c-notices') ? 'shell' : 'page';
    const what = worst ? `${worst.tagName.toLowerCase()}.${(worst.className.baseVal ?? worst.className ?? '').toString().trim().split(/\s+/).slice(0, 2).join('.')}` : '';
    out.push(`wide: document ${de.scrollWidth}px in a ${w}px window (${where}: ${what})`);
  }
  if (!bar) { out.push('hidden: no top bar'); return {out, shows: ''}; }
  const br = bar.getBoundingClientRect();
  const parts = [...bar.children, ...bar.querySelectorAll('.c-goals a, .c-readout, .c-chips a, .c-searchbtn, .c-btn, .c-brand')].filter((e, i, a) => a.indexOf(e) === i);
  for (const el of parts) {
    if (!vis(el) || el.matches('.c-grow') || el.closest('[popover]')) continue;
    const r = el.getBoundingClientRect();
    if (r.right > br.right + 0.5 || r.left < br.left - 0.5) out.push(`cut: "${name(el)}" ends at ${Math.round(r.right)}px, the bar at ${Math.round(br.right)}px`);
    if (r.right > w + 0.5) out.push(`cut: "${name(el)}" is beyond the window`);
    if (el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).overflowX !== 'visible') out.push(`cut: "${name(el)}" is clipped by its own box`);
    if (!el.matches('header > nav, header > div') && r.height > 46 && w >= 641) out.push(`cut: "${name(el)}" is ${Math.round(r.height)}px tall: its words wrap`);
  }
  // one line of words in every label of the bar
  for (const el of bar.querySelectorAll('.c-lbl, kbd, .c-readout, .c-count')) {
    if (!vis(el) || el.closest('[popover]')) continue;
    const lh = parseFloat(getComputedStyle(el).lineHeight) || parseFloat(getComputedStyle(el).fontSize) * 1.3;
    if (el.getClientRects().length > 1 || el.getBoundingClientRect().height > lh * 1.9) out.push(`cut: "${name(el)}" wraps`);
  }
  if (w >= 641) {
    if (Math.abs(br.height - 44) > 1) out.push(`rows: the top bar is ${Math.round(br.height)}px tall, not 44`);
    if (sub && Math.abs(sub.getBoundingClientRect().height - 36) > 1) out.push(`rows: the second bar is ${Math.round(sub.getBoundingClientRect().height)}px tall, not 36`);
    if (getComputedStyle(bar).position !== 'sticky') out.push('rows: the top bar is not sticky');
  } else if (getComputedStyle(bar).position === 'sticky') out.push('rows: the top bar is sticky on a phone');
  const goals = [...bar.querySelectorAll('.c-goals a')];
  if (goals.length !== 5) out.push(`goals: ${goals.length} goals in the bar`);
  for (const a of goals) {
    const r = a.getBoundingClientRect();
    if (!vis(a) || r.right > w + 0.5) out.push(`goals: "${name(a)}" is not on screen`);
    if (!(a.getAttribute('aria-label') || '').trim()) out.push('goals: a goal without a name');
    if (!a.querySelector('svg') || !vis(a.querySelector('svg'))) out.push(`goals: "${name(a)}" shows no icon`);
    if (w <= 640 && !vis(a.querySelector('.c-lbl'))) out.push(`goals: "${name(a)}" has no visible name on a phone`);
  }
  for (const [sel, what] of [['.c-brand img', 'the brand'], ['.c-searchbtn', 'Find'], ['[data-testid=help-toggle]', 'Help'], ['[data-theme-toggle]', 'the theme'], ['[data-testid=account-toggle]', 'the account']]) {
    const el = bar.querySelector(sel);
    if (!el || !vis(el)) out.push(`hidden: ${what}`);
  }
  // what the bar shows at this width, so the breakpoints can be read off
  const on = (sel) => { const el = bar.querySelector(sel); return !!el && vis(el); };
  const chipLabels = [...bar.querySelectorAll('.c-chips .c-lbl')], chipCount = chipLabels.length, worded = chipLabels.filter(vis).length;
  const shows = [on('.c-brand span') && 'brand word', on('.c-goals a .c-lbl') && 'goal names', on('.c-readouts') && 'readouts', on('.c-readouts .c-opt') && 'Gen',
    on('.c-chips') && (worded === chipCount ? 'chips' : worded ? `chips (${worded} of ${chipCount} with words)` : 'chip icons'), on('.c-searchbtn .c-lbl') && 'Find label', on('.c-searchbtn kbd') && 'Ctrl K',
    on('.c-actbtn .c-lbl') && 'Activity words', on('.c-acctbtn .c-lbl') && 'account name'].filter(Boolean).join(', ');
  return {out, shows, fit: bar.getAttribute('data-fit') || ''};
}"""


# Pages drawn without the shell (Components/Layout/NavMap.cs: NavFrame.None).
NO_SHELL = {"/login", "/forgot-password", "/set-password"}


def main(argv):
    url, routes, lo, hi, step, stress, shots, only = "http://127.0.0.1:8090", ["/models", "/nodes/demo-dgx", "/not-found"], 360, 1920, 10, True, None, None
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--url":
            url = argv[i + 1].rstrip("/"); i += 2
        elif a == "--routes":
            if argv[i + 1] == "all":
                listed = json.loads((REPO / "tools" / "ui-check" / "routes.json").read_text(encoding="utf-8"))
                routes = listed["rebuilt"] + listed["others"]
            else:
                routes = ["/" + r.strip().lstrip("/") for r in argv[i + 1].split(",") if r.strip()]
            i += 2
        elif a == "--widths":
            only = sorted(int(w) for w in argv[i + 1].split(",") if w.strip()); i += 2
        elif a == "--from":
            lo = int(argv[i + 1]); i += 2
        elif a == "--to":
            hi = int(argv[i + 1]); i += 2
        elif a == "--step":
            step = int(argv[i + 1]); i += 2
        elif a == "--no-stress":
            stress = False; i += 1
        elif a == "--shots":
            shots = pathlib.Path(argv[i + 1]); i += 2
        else:
            print(__doc__)
            return 2
    from playwright.sync_api import sync_playwright
    report, total = {}, 0
    with sync_playwright() as p:
        browser = p.chromium.launch()
        ctx = browser.new_context(viewport={"width": hi, "height": 900}, color_scheme="dark")
        ctx.add_init_script("try{localStorage.setItem('mirbadllm-theme','dark');localStorage.setItem('mirbadllm-tour-seen','1')}catch(e){}")
        page = ctx.new_page()
        for route in routes:
            for mode in (("as it is", "stressed") if stress else ("as it is",)):
                page.set_viewport_size({"width": hi, "height": 900})
                session_for(ctx, url, route)
                page.goto(url + route)
                page.wait_for_load_state("networkidle")
                page.wait_for_timeout(1200)  # the circuit's first live reading
                page.evaluate("document.fonts.ready")
                if mode == "stressed":
                    page.evaluate(STRESS)
                found, changes, last = {}, [], None
                for w in (only or range(lo, hi + 1, step)):
                    page.set_viewport_size({"width": w, "height": 900})
                    page.wait_for_timeout(60)  # one frame for the bar to settle
                    if mode == "stressed":
                        page.evaluate(STRESS)  # a live update may have redrawn the island
                        page.wait_for_timeout(40)
                    r = page.evaluate(MEASURE)
                    for item in r["out"]:
                        if route in NO_SHELL and item == "hidden: no top bar":
                            continue  # Sign in is drawn without the shell; only its width is checked
                        found.setdefault(item if item.startswith("wide") and only else item.split(" ends at")[0].split(": document")[0], []).append(w)
                    if r["shows"] != last:
                        changes.append((w, r["shows"]))
                        last = r["shows"]
                    if shots and w in (360, 400, 640, 700, 1000, 1240, 1366, 1600, 1920):
                        shots.mkdir(parents=True, exist_ok=True)
                        page.screenshot(path=str(shots / f"{route.strip('/').replace('/', '_') or 'home'}-{mode.replace(' ', '-')}-{w}.png"),
                                        clip={"x": 0, "y": 0, "width": w, "height": 160})
                report[f"{route} ({mode})"] = {"problems": found, "changes": changes}
                widths = len(only) if only else (hi - lo) // step + 1
                span = "at " + ", ".join(str(w) for w in only) if only else f"from {lo} to {hi}"
                print(f"{route} ({mode}): {widths} widths {span} px, " + (f"{len(found)} problem(s)" if found else "ok"))
                for item, ws in found.items():
                    total += 1
                    span = f"{ws[0]} px" if len(ws) == 1 else f"{ws[0]} to {ws[-1]} px ({len(ws)} widths)"
                    print(f"    {item}  [{span}]")
                for w, shows in changes:
                    print(f"    from {w:4d} px: {shows}")
        browser.close()
    out = REPO / "artifacts" / "ui-check"
    out.mkdir(parents=True, exist_ok=True)
    (out / "shellwidth.json").write_text(json.dumps(report, indent=1), encoding="utf-8")
    print("the top bar fits at every width" if not total else f"{total} problem(s)")
    return 1 if total else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
