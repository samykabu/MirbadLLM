"""Compares a built page with its design page: same boxes, same type.

  python tools/ui-check/measure.py [--url http://127.0.0.1:8090] [--route dev/kit] [--design serve] [--shots DIR]

Opens the built route and docs/design/2026-12-redesign/option-c/<design>.html at 1366 x 768 and 1920 x 1080, dark
and light, and for each kind of part listed in PARTS compares, element by element in document order: the box (left
and top measured from the page frame, width, height) and the computed type and spacing (font family, size, weight,
line height, letter spacing, text transform, padding, border widths, radius, gap). The built page's class names are
the design's with the "c-" prefix, which is how the two are matched.

It prints every part that differs by more than 0.6 px or in a style, and a count per width and theme. Exit code 1
when anything differs that is not on the ALLOWED list below (each entry says why it may differ).
--shots saves <dir>/built-<width>-<theme>.png and design-<width>-<theme>.png.
"""
import json
import pathlib
import sys

from signin import sign_in

REPO = pathlib.Path(__file__).resolve().parents[2]
DESIGN = REPO / "docs" / "design" / "2026-12-redesign" / "option-c"

# Design selectors; the built page is asked for the same with every class prefixed.
PARTS = [
    ".topbar", ".subnav", "main", ".page", ".pagehead", ".pagehead h1", ".stamp", ".pagehead > .btns .btn",
    ".kpis", ".kpi", ".kpi .k", ".kpi .v", ".kpi .v small", ".kpi .d",
    ".g", ".g > .card", ".tools", ".tools .input", ".tools > .seg", ".tools > .seg button", ".tools .right",
    ".tbl", ".tbl th", ".tbl th small", ".tbl tbody tr", ".tbl tr.group td", ".tbl td .name", ".tbl td:first-child .sub",
    ".tbl .st", ".tbl td.act", ".tbl td.act .btn", ".tbl td.r", ".tbl .meter", ".tbl .spark",
    ".card > .cf", ".card > .cf > span", ".pager", ".pager select",
]

# Differences that are meant, each with its reason. A part named here is still printed, marked "allowed".
ALLOWED = {}

STYLE = ["font-family", "font-size", "font-weight", "line-height", "letter-spacing", "text-transform",
         "padding-top", "padding-right", "padding-bottom", "padding-left",
         "border-top-width", "border-right-width", "border-bottom-width", "border-left-width",
         "border-top-left-radius", "row-gap", "column-gap", "display"]

JS = r"""([parts, style, prefix]) => {
  const map = sel => prefix ? sel.replace(/\.(-?[_a-zA-Z][\w-]*)/g, (m, c) => (c === 'icon' || c === 'icon--lg') ? m : '.' + prefix + c) : sel;
  const frame = document.querySelector(map('.page')).getBoundingClientRect();
  const out = {};
  for (const sel of parts) {
    const list = [];
    for (const el of document.querySelectorAll(map(sel))) {
      const r = el.getBoundingClientRect();
      if (r.width === 0 && r.height === 0) continue;
      if (el.closest('dialog, [popover]')) continue;
      const cs = getComputedStyle(el), st = {};
      for (const p of style) st[p] = cs.getPropertyValue(p);
      st['font-family'] = st['font-family'].split(',')[0].trim().replace(/"/g, '');
      list.push({box: [r.left - frame.left, r.top - frame.top, r.width, r.height].map(v => Math.round(v * 10) / 10),
                 text: (el.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 28), st});
    }
    out[sel] = list;
  }
  out.__doc = [document.documentElement.scrollWidth, document.documentElement.scrollHeight];
  return out;
}"""


def main(argv):
    url, route, design, shots = "http://127.0.0.1:8090", "/dev/kit", "serve", None
    i = 0
    while i < len(argv):
        if argv[i] == "--url":
            url = argv[i + 1]; i += 2
        elif argv[i] == "--route":
            route = argv[i + 1] if argv[i + 1].startswith("/") else "/" + argv[i + 1]; i += 2
        elif argv[i] == "--design":
            design = argv[i + 1]; i += 2
        elif argv[i] == "--shots":
            shots = pathlib.Path(argv[i + 1]); i += 2
        else:
            print(__doc__)
            return 2
    from playwright.sync_api import sync_playwright
    failed = 0
    with sync_playwright() as p:
        browser = p.chromium.launch()
        for w, h in ((1366, 768), (1920, 1080)):
            for theme in ("dark", "light"):
                ctx = browser.new_context(viewport={"width": w, "height": h}, color_scheme=theme)
                ctx.add_init_script(f"try{{localStorage.setItem('mirbad-c-theme','{theme}');localStorage.setItem('mirbadllm-theme','{theme}')}}catch(e){{}}")
                page = ctx.new_page()
                page.goto((DESIGN / f"{design}.html").as_uri())
                page.wait_for_timeout(300)
                page.evaluate("document.fonts.ready")
                d = page.evaluate(JS, [PARTS, STYLE, ""])
                if shots:
                    shots.mkdir(parents=True, exist_ok=True)
                    page.screenshot(path=str(shots / f"design-{w}-{theme}.png"), full_page=True)
                sign_in(ctx, url.rstrip("/"))
                page.goto(url.rstrip("/") + route)
                page.wait_for_load_state("networkidle")
                page.wait_for_timeout(1200)
                page.evaluate("document.fonts.ready")
                b = page.evaluate(JS, [PARTS, STYLE, "c-"])
                if shots:
                    page.screenshot(path=str(shots / f"built-{w}-{theme}.png"), full_page=True)
                ctx.close()
                diffs, allowed, same = [], [], 0
                for sel in PARTS:
                    dl, bl = d[sel], b[sel]
                    lines = []
                    if len(dl) != len(bl):
                        lines.append(f"  {sel}: {len(dl)} in the design, {len(bl)} built")
                    for k, (x, y) in enumerate(zip(dl, bl)):
                        box = [f"{n} {u} -> {v}" for n, u, v in zip(("left", "top", "width", "height"), x["box"], y["box"]) if abs(u - v) > 0.6]
                        st = [f"{prop}: {x['st'][prop]} -> {y['st'][prop]}" for prop in STYLE if x["st"][prop] != y["st"][prop]]
                        if box or st:
                            lines.append(f"  {sel} #{k + 1} \"{x['text']}\": " + "; ".join(box + st))
                        else:
                            same += 1
                    (allowed if sel in ALLOWED else diffs).extend(lines)
                if d["__doc"] != b["__doc"]:
                    diffs.append(f"  document size: design {d['__doc']}, built {b['__doc']}")
                print(f"{w} {theme}: {same} parts equal, {len(diffs)} differ, {len(allowed)} differ as allowed; document {b['__doc'][0]} x {b['__doc'][1]}")
                for line in diffs[:60]:
                    print(line)
                for line in allowed[:8]:
                    print(line + "   (allowed)")
                failed += len(diffs)
        browser.close()
    for sel, why in ALLOWED.items():
        print(f"allowed: {sel}: {why}")
    print("the built sample matches the design" if not failed else f"{failed} difference(s)")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
