"""The checks option C's design passed, run against the running application.

  python tools/ui-check/check.py [--url http://127.0.0.1:8090] [--routes tools/ui-check/routes.json]
                                 [--only dev/kit[,models]] [--no-others] [--shots DIR] [--quiet]

routes.json lists the routes that are rebuilt in option C ("rebuilt") and the rest ("others"). A rebuilt route is
checked in full and every finding is printed and fails the run (exit code 1). The others are pages a later phase
rebuilds: they are opened once at 1366 px in the dark theme and only a count per kind is printed, for information;
they never fail the run. When a phase rebuilds a page it moves the route from "others" to "rebuilt".

On every rebuilt route at 400, 1366 and 1920 px wide, in the dark and the light theme:
  wide     the document is wider than the window, or (1366 and wider) something scrolls sideways inside a card
  error    a script error or a console error
  align    cards in one grid row (c-g, c-kpis, c-figs, c-option-cards, c-stepper) differ in top or height
  clip     a state word, figure, label, note, button or table cell is cut off, or text spills out of its box
  dead     a button or link without a name or without behaviour; a disabled control with no visible reason tied
           to it by aria-describedby; an empty or error state that offers no next step
At 1366 and 400 px (dark) it also presses every tab and every segmented switch and repeats wide, align and clip in
each state, and at 1366 it opens every dialog and drawer (a control with aria-haspopup="dialog"), repeats the
checks with it open, and closes it with Esc.
It prints the page height at 1366 and 1920 (the target is one window: 1.00x) and the largest inner scroll.

"Behaviour" of a control is read from the page: a Blazor click handler on it, a popover target, a submit button in
a form, a tab with its pane, or one of the hooks of wwwroot/js/shell.js. So run it against a build of the
application, not a static file. Results are also written to artifacts/ui-check/check.json.
"""
import json
import pathlib
import sys

from signin import session_for

REPO = pathlib.Path(__file__).resolve().parents[2]
SIZES = [(1366, 768), (1920, 1080), (400, 800)]

JS = r"""(rebuilt) => {
  const out = {wide: [], align: [], clip: [], dead: []};
  const de = document.documentElement;
  const root = rebuilt ? '.c-ui' : 'body';
  const all = sel => [...document.querySelectorAll(root)].flatMap(r => [...r.querySelectorAll(sel)]).filter((e, i, a) => a.indexOf(e) === i);
  const cls = el => (el.className.baseVal ?? el.className ?? '').toString();
  const vis = el => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
  const closedLayer = 'dialog:not([open]), [popover]:not(:popover-open), .c-drawer:not(.c-open), .side-panel:not(.side-panel--open)';
  if (de.scrollWidth > window.innerWidth + 1) {
    const bad = [];
    for (const el of document.querySelectorAll('main *')) {
      const r = el.getBoundingClientRect();
      if (r.width > 0 && r.right > window.innerWidth + 1 && !el.closest('.c-drawer, dialog, [popover], .c-tip, .c-palette')) bad.push(el);
    }
    const leaf = bad.filter(e => !bad.some(o => o !== e && e.contains(o))).slice(0, 4);
    out.wide.push(`doc ${de.scrollWidth}px > ${window.innerWidth}px: ` + leaf.map(e => e.tagName.toLowerCase() + '.' + cls(e) + ' "' + (e.textContent || '').trim().slice(0, 30) + '"').join(' | '));
  }
  // rows of cards
  for (const g of all('.c-g, .c-kpis, .c-figs, .c-option-cards, .c-stepper')) {
    if (!vis(g) || g.closest('dialog, .c-drawer')) continue;
    // an open dialog or drawer is drawn in the top layer, over the row, so it is no card of the row
    const kids = [...g.children].filter(el => vis(el) && !el.matches('dialog, .c-drawer')).map(el => ({el, r: el.getBoundingClientRect()}));
    const rows = [];
    for (const k of kids) {
      // same row = vertical overlap of more than half the shorter one
      const row = rows.find(x => Math.min(x[0].r.bottom, k.r.bottom) - Math.max(x[0].r.top, k.r.top) > 0.5 * Math.min(x[0].r.height, k.r.height));
      if (row) row.push(k); else rows.push([k]);
    }
    for (const row of rows) {
      if (row.length < 2) continue;
      const t = row.map(k => Math.round(k.r.top)), h = row.map(k => Math.round(k.r.height));
      if (Math.max(...t) - Math.min(...t) > 1 || Math.max(...h) - Math.min(...h) > 1)
        out.align.push(`${cls(g).split(' ').slice(0, 2).join('.')}: tops ${t.join('/')} heights ${h.join('/')} "${(row[0].el.textContent || '').trim().slice(0, 30)}"`);
    }
  }
  // clipped state words and figures
  for (const el of all('.c-badge, .c-st, .c-num, .c-kpi .c-v, .c-kpi .c-k, .c-kpi .c-d, .c-card > .c-ch .c-note, .c-unitv, td.c-r, th, .c-btn, .c-tag, .c-chip, h1, .c-card > .c-ch h2, .c-tabs a, .c-tabs button, .c-subnav a, .c-stepper b')) {
    // .c-sr is drawn for screen readers only (a 1 px box by design): it is never cut text on screen
    if (!vis(el) || el.closest(closedLayer + ', .c-clip, .c-sr')) continue;
    if (el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).overflowX !== 'visible')
      out.clip.push(`${el.tagName.toLowerCase()}.${cls(el)}: "${el.textContent.trim().slice(0, 40)}"`);
  }
  // table cells whose content is cut by a fixed layout
  for (const el of all('.c-tbl td, .c-tbl th')) {
    if (vis(el) && el.scrollWidth > el.clientWidth + 2 && !el.closest('.c-clip')) {
      const w = el.closest('.c-tbl-wrap, .c-cb--flush, .c-scroll');
      const fixed = getComputedStyle(el.closest('table')).tableLayout === 'fixed';
      if (!w || fixed || getComputedStyle(el).overflowX !== 'visible') out.clip.push(`cell${fixed ? ' spills over the next column' : ''}: "${el.textContent.trim().slice(0, 40)}"`);
    }
  }
  // text that spills out of its box over a neighbour: values in a definition grid, items of a grid row
  for (const el of all('dl.c-kv > dd, dl.c-kv > dt, .c-g > *')) {
    if (!vis(el) || el.closest(closedLayer + ', .c-clip, .c-scroll')) continue;
    const cs = getComputedStyle(el);
    if (el.scrollWidth > el.clientWidth + 2 && cs.overflowX === 'visible' && el.clientWidth > 0)
      out.clip.push(`spill sideways ${el.tagName.toLowerCase()}.${cls(el)}: "${el.textContent.trim().slice(0, 40)}"`);
    if (el.matches('.c-g > *') && el.scrollHeight > el.clientHeight + 2 && cs.overflowY === 'visible' && el.clientHeight > 0)
      out.clip.push(`spill down ${el.tagName.toLowerCase()}.${cls(el)} by ${el.scrollHeight - el.clientHeight}px: "${el.textContent.trim().slice(0, 40)}"`);
  }
  // controls
  const blazorClick = el => Object.keys(el).some(k => k.startsWith('_blazorEvents_') && el[k] && el[k].handlers && ('click' in el[k].handlers || 'change' in el[k].handlers));
  const hooks = ['data-theme-toggle', 'data-nav-toggle', 'data-nav-close', 'data-tour-start', 'data-tour-back', 'data-tour-next', 'data-tour-skip',
    'data-shortcuts-open', 'data-shortcuts-close', 'data-skip-link', 'data-row-menu-trigger', 'popovertarget', 'commandfor',
    'data-activity-open', 'data-activity-close', 'data-find-open', 'data-tip-close', 'data-tour-wait-cancel', 'data-copy', 'data-whatsnew-open'];
  for (const b of all('button, a[href="#"], a:not([href]), [role=button]')) {
    if (!vis(b) && !b.closest('[popover]')) continue; // not on screen now: another state of the page
    const label = (b.getAttribute('aria-label') || b.textContent || b.getAttribute('title') || '').trim().slice(0, 40);
    if (!label) { out.dead.push(`unlabelled ${b.tagName.toLowerCase()}.${cls(b)}`); }
    if (b.disabled || b.getAttribute('aria-disabled') === 'true') {
      // a disabled control must say why, right next to it, in text that can be seen
      const why = b.getAttribute('aria-describedby');
      const reason = why && why.split(/\s+/).map(id => document.getElementById(id)).find(e => e && (vis(e) || !vis(b)) && e.textContent.trim());
      if (!reason) out.dead.push(`disabled without a visible reason (aria-describedby): "${label}"`);
      continue;
    }
    let ok = blazorClick(b) || hooks.some(h => b.hasAttribute(h)) || ((b.type === 'submit' || b.type === 'reset') && !!b.closest('form'))
      || (!!b.closest('label') && !!b.closest('label').querySelector('input, select, textarea'));
    if (b.getAttribute('role') === 'tab') {
      // the selected tab's pane is in the page; another tab's pane arrives when it is pressed
      const pane = document.getElementById(b.getAttribute('aria-controls'));
      if (b.getAttribute('aria-selected') === 'true' && !pane) out.dead.push(`tab without pane: "${label}"`);
    }
    if (!ok) out.dead.push(`no behaviour: ${b.tagName.toLowerCase()}.${cls(b)} "${label}"`);
  }
  // no dead ends: an empty state and a failed reading offer the next step
  for (const el of all('.c-empty, [data-region=error]')) {
    // a role that may not take the step reads which one may ("Needs the Operator role"): that is its next step
    const asks = [...el.querySelectorAll('[aria-describedby]')].some(b => b.getAttribute('aria-describedby').split(' ').some(id => /^Needs the \w+ role/.test(document.getElementById(id)?.textContent.trim() ?? '')));
    if (vis(el) && !asks && !el.querySelector('a[href], button:not([disabled])'))
      out.dead.push(`no next step in ${el.matches('.c-empty') ? 'the empty state' : 'the error state'}: "${el.textContent.trim().slice(0, 40)}"`);
  }
  // sideways scrolling inside a card at desktop widths hides columns (XC-11)
  if (window.innerWidth >= 1366) for (const el of document.querySelectorAll('main *')) {
    if (!vis(el) || el.matches('pre, .c-log, .c-tabs, .c-subnav, textarea, input, .tabs-list') || el.closest('pre, .c-log, ' + closedLayer)) continue;
    if (el.scrollWidth > el.clientWidth + 1 && /(auto|scroll)/.test(getComputedStyle(el).overflowX))
      out.wide.push(`sideways scroll inside ${el.tagName.toLowerCase()}.${cls(el)}: ${el.scrollWidth}px in ${el.clientWidth}px`);
  }
  let inner = 0;
  for (const el of document.querySelectorAll('main *')) {
    const s = getComputedStyle(el);
    if (/(auto|scroll)/.test(s.overflowY) && el.clientHeight > 0) inner = Math.max(inner, el.scrollHeight - el.clientHeight);
  }
  out.doc = de.scrollHeight; out.inner = inner; out.kit = document.querySelectorAll('.c-ui').length;
  return out;
}"""

KINDS = ("wide", "align", "clip", "dead")
SWITCHES = "[role=tab]:visible:not([disabled]), .c-seg button:visible:not([disabled])"  # a switch that is off says why (the dead rule) and cannot be pressed
OPENERS = "[aria-haspopup=dialog]:visible:not(:disabled)"  # an opener that is off is checked by "dead" (its reason), not pressed
OPENED = "dialog[open], .c-drawer.c-open"
# The circuit has attached its handlers; a page without Blazor's script (before sign-in) has none to wait for.
LIVE = "() => !window.Blazor || [...document.querySelectorAll('button')].some(b => Object.keys(b).some(k => k.startsWith('_blazorEvents_')))"
IS_OPEN = f"() => !!document.querySelector('{OPENED}')"
IS_CLOSED = f"() => !document.querySelector('{OPENED}')"


def options(argv):
    opt = {"url": "http://127.0.0.1:8090", "routes": REPO / "tools" / "ui-check" / "routes.json", "only": None,
           "others": True, "shots": None, "quiet": False}
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--url":
            opt["url"] = argv[i + 1].rstrip("/"); i += 2
        elif a == "--routes":
            opt["routes"] = pathlib.Path(argv[i + 1]); i += 2
        elif a == "--only":
            opt["only"] = routes_of(argv[i + 1]); i += 2
        elif a == "--shots":
            opt["shots"] = pathlib.Path(argv[i + 1]); i += 2
        elif a == "--no-others":
            opt["others"] = False; i += 1
        elif a == "--quiet":
            opt["quiet"] = True; i += 1
        else:
            print(__doc__)
            sys.exit(2)
    return opt


def routes_of(text):
    """--only dev/kit,models: with or without the leading slash (Git Bash rewrites an argument that starts with one)."""
    out = []
    for r in (x.strip() for x in text.split(",")):
        if not r:
            continue
        if len(r) > 1 and r[1] == ":":
            sys.exit(f"'{r}' is a file path: Git Bash rewrote the route. Write it without the leading slash: --only dev/kit")
        out.append(r if r.startswith("/") else "/" + r)
    return out


def name_of(route):
    return route.strip("/").replace("/", "_").replace("?", "_").replace("=", "-") or "home"


def open_route(page, url, route):
    session_for(page.context, url, route)
    page.goto(url + route)
    page.wait_for_load_state("networkidle")
    settle(page, LIVE)  # a stall of the machine is not a dead button
    page.wait_for_timeout(900)  # the first live reading arrives


def settle(page, condition):
    """Waits until the condition holds; after 10 s the checks report what they see."""
    try:
        page.wait_for_function(condition, timeout=10000)
    except Exception:
        pass


def main(argv):
    opt = options(argv)
    listed = json.loads(opt["routes"].read_text(encoding="utf-8"))
    rebuilt = opt["only"] or listed["rebuilt"]
    others = [] if (opt["only"] or not opt["others"]) else [r for r in listed["others"] if r not in rebuilt]
    from playwright.sync_api import sync_playwright
    report, heights, info, did = {}, {}, {}, {}

    def note(route, key, kind, items):
        for it in items:
            report.setdefault(route, {}).setdefault(kind, {}).setdefault(it, []).append(key)

    with sync_playwright() as p:
        browser = p.chromium.launch()
        for theme in ("dark", "light"):
            for w, h in SIZES:
                ctx = browser.new_context(viewport={"width": w, "height": h}, color_scheme=theme)
                ctx.add_init_script(f"try{{localStorage.setItem('mirbadllm-theme','{theme}')}}catch(e){{}}")
                page = ctx.new_page()
                errs = []
                page.on("pageerror", lambda e: errs.append(str(e)))
                page.on("console", lambda m: errs.append(m.text) if m.type == "error" else None)
                key = f"{w}{theme[0]}"
                for route in rebuilt:
                    errs.clear()
                    open_route(page, opt["url"], route)
                    if "/login" in page.url and not route.startswith("/login"):
                        note(route, key, "error", ["the application asks for a sign-in: run the check against the demo image, whose users signin.py knows"])
                        continue
                    r = page.evaluate(JS, True)
                    if r["kit"] == 0:
                        note(route, key, "error", ["listed as rebuilt, but the page has no option C region (.c-ui)"])
                    for kind in KINDS:
                        note(route, key, kind, r[kind])
                    if theme == "dark" and w != 400:
                        heights.setdefault(route, {})[str(w)] = {"doc": r["doc"], "inner": r["inner"]}
                    if opt["shots"] and ((theme == "dark" and w in (1366, 400)) or (theme == "light" and w == 1920)):
                        opt["shots"].mkdir(parents=True, exist_ok=True)
                        page.screenshot(path=str(opt["shots"] / f"{name_of(route)}-{w}.png"), full_page=True)
                    if w in (1366, 400) and theme == "dark":
                        # every state of the page: tabs and segmented switches. Pressing one can change which
                        # switches exist (a state without the filter bar), so each switch of the first state is
                        # pressed from the first state, and a switch that only shows after a press is pressed once.
                        def labels():
                            return [(t or "").strip()[:24] for t in page.locator(SWITCHES).all_text_contents()]

                        def press(i, label, tag):
                            try:
                                page.locator(SWITCHES).nth(i).click(timeout=10000)
                                page.wait_for_timeout(250)
                            except Exception:
                                note(route, key, "dead", [f"could not press tab or switch \"{label}\""])
                                return False
                            rr = page.evaluate(JS, True)
                            did.setdefault(route, {"states": set(), "dialogs": set()})["states"].add(tag)
                            for kind in KINDS:
                                note(route, f"{key}@{tag}", kind, rr[kind])
                            if w == 1366:
                                hh = heights[route]["1366"]
                                hh["max_state"] = max(hh.get("max_state", hh["doc"]), rr["doc"])
                            return True

                        first = labels()
                        for i, label in enumerate(first):
                            if labels() != first:
                                open_route(page, opt["url"], route)
                                if labels() != first:
                                    break  # the page itself changed (live data); the next run will see it
                            if not press(i, label, label):
                                continue
                            after = labels()
                            for j, inner in enumerate(after):
                                if inner not in first and labels() == after:
                                    press(j, inner, f"{label} > {inner}")
                        if w == 1366:
                            open_route(page, opt["url"], route)
                            for i in range(page.locator(OPENERS).count()):
                                loc = page.locator(OPENERS).nth(i)
                                try:
                                    label = (loc.get_attribute("aria-label") or loc.text_content() or "").strip()[:24]
                                    if loc.get_attribute("data-password-ask") is not None:
                                        for n, field in enumerate(page.locator("input[type=password]:visible").all()):
                                            field.fill("not-sent-current" if n == 0 else "not-sent-password")  # it asks only when the fields are filled; Esc below sends nothing
                                    loc.click(timeout=10000)
                                    settle(page, IS_OPEN)
                                    page.wait_for_timeout(300)
                                    if page.locator(OPENED).count() == 0:
                                        note(route, key, "dead", [f"\"{label}\" has aria-haspopup=dialog and opened nothing"])
                                    else:
                                        rr = page.evaluate(JS, True)
                                        did.setdefault(route, {"states": set(), "dialogs": set()})["dialogs"].add(f"{i} {label}")
                                        for kind in KINDS:
                                            note(route, f"{key}@dialog {label}", kind, rr[kind])
                                    page.keyboard.press("Escape")
                                    settle(page, IS_CLOSED)
                                    page.wait_for_timeout(200)
                                    if page.locator(OPENED).count() > 0:
                                        note(route, key, "dead", [f"Esc does not close what \"{label}\" opened"])
                                        open_route(page, opt["url"], route)
                                except Exception:
                                    note(route, key, "dead", [f"opener #{i} could not be pressed (covered or off screen)"])
                                    open_route(page, opt["url"], route)
                    if page.locator("[data-testid=needs-role]").count():
                        errs[:] = [e for e in errs if "403 (Forbidden)" not in e]  # the page's own answer to this role
                    note(route, key, "error", list(dict.fromkeys(errs)))
                if theme == "dark" and w == 1366:
                    for route in others:
                        errs.clear()
                        try:
                            open_route(page, opt["url"], route)
                            r = page.evaluate(JS, False)
                        except Exception as e:
                            info[route] = {"error": 1, "note": str(e).splitlines()[0][:80]}
                            continue
                        info[route] = {kind: len(r[kind]) for kind in KINDS}
                        info[route]["error"] = len(set(errs))
                        info[route]["doc"] = r["doc"]
                ctx.close()
        browser.close()

    out = REPO / "artifacts" / "ui-check"
    out.mkdir(parents=True, exist_ok=True)
    (out / "check.json").write_text(json.dumps({"rebuilt": report, "heights": heights, "others": info}, indent=1), encoding="utf-8")

    total = 0
    print(f"Rebuilt routes ({len(rebuilt)}), checked in full:")
    for route in rebuilt:
        r = report.get(route, {})
        hh = heights.get(route, {})
        a, b = hh.get("1366", {}), hh.get("1920", {})
        line = (f"  {route:32s} 1366: {a.get('doc', 0):5d} ({a.get('doc', 0) / 768:4.2f}x) inner+{a.get('inner', 0):4d} "
                f"| 1920: {b.get('doc', 0):5d} ({b.get('doc', 0) / 1080:4.2f}x)")
        probs = sum(len(v) for v in r.values())
        total += probs
        d = did.get(route, {"states": (), "dialogs": ()})
        print(line + f"   {len(d['states'])} states pressed, {len(d['dialogs'])} dialogs opened" + (f"   {probs} problem(s)" if probs else "   ok"))
        if not opt["quiet"]:
            for kind, items in r.items():
                for it, keys in items.items():
                    print(f"      {kind}: {it}  [{' '.join(keys[:6])}{' …' if len(keys) > 6 else ''}]")
    print(f"{total} problem(s) on {len(rebuilt)} rebuilt route(s)")
    if others:
        sums = {k: sum(v.get(k, 0) for v in info.values()) for k in KINDS + ("error",)}
        pages = sum(1 for v in info.values() if any(v.get(k, 0) for k in KINDS + ("error",)))
        print(f"Not rebuilt yet ({len(others)} routes, 1366 dark only, for information, never fails the run): "
              f"{pages} with findings; " + ", ".join(f"{k} {sums[k]}" for k in KINDS + ("error",)))
        if not opt["quiet"]:
            for route in others:
                v = info.get(route, {})
                if any(v.get(k, 0) for k in KINDS + ("error",)):
                    print(f"  {route:32s} " + " ".join(f"{k} {v.get(k, 0)}" for k in KINDS + ("error",)) + (f"  ({v['note']})" if "note" in v else ""))
    return 1 if total else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
