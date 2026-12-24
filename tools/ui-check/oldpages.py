"""Proves that pages a phase did not rebuild still look as before.

  python tools/ui-check/oldpages.py capture <out-dir> [--url http://127.0.0.1:8090] [--root SELECTOR] [route ...]
  python tools/ui-check/oldpages.py compare <before-dir> <after-dir>

capture: opens each route at 1366 x 768 in the dark theme, saves <name>.png (full page) and <name>.json: for every
visible element its place in the document, its box and the computed styles that decide how it looks.
compare: reads two capture folders and prints, per page, how many elements exist on one side only, how many changed
a style, how many moved or changed size by more than 1 px (a changed left or right margin counts here), and the share of pixels that differ. Exit code 1 when a
style differs or an element exists on one side only.

The demo is live (figures change every few seconds), so boxes and pixels are reported and not failed: a number that
grows by a digit moves its neighbours. Styles and structure do not depend on the figures, so they must be equal.
Run the capture before the change (image built from the base branch) and after it (image built from your branch).

--root records only what is inside the first element that matches the selector, keyed from that element. Use it when
the change is the frame around the page: "--root .page" compares the page bodies and leaves the shell out. The
screenshot is then of that element alone.
"""
import json
import pathlib
import sys

from signin import session_for

AUTO = ("margin-left", "margin-right")
ROUTES = ["/models", "/nodes/demo-dgx", "/backup", "/models/fake-coder/settings", "/jobs"]

JS = r"""(rootSelector) => {
  const props = ['display','position','color','background-color','font-family','font-size','font-weight','font-style',
    'line-height','letter-spacing','text-transform','text-decoration-line','text-align','white-space',
    'padding-top','padding-right','padding-bottom','padding-left','margin-top','margin-right','margin-bottom','margin-left',
    'border-top-width','border-right-width','border-bottom-width','border-left-width',
    'border-top-style','border-right-style','border-bottom-style','border-left-style',
    'border-top-color','border-right-color','border-bottom-color','border-left-color',
    'border-top-left-radius','border-top-right-radius','border-bottom-left-radius','border-bottom-right-radius',
    'box-shadow','opacity','row-gap','column-gap','flex-direction','flex-wrap','align-items','justify-content',
    'overflow-x','overflow-y','z-index','fill','stroke','stroke-width','outline-style','cursor','vertical-align'];
  const out = [];
  const walk = (el, path) => {
    const counts = {};
    for (const child of el.children) {
      const tag = child.tagName.toLowerCase();
      if (tag === 'script' || tag === 'style' || tag === 'link' || tag === 'template') continue;
      counts[tag] = (counts[tag] || 0) + 1;
      const cls = (child.className.baseVal ?? child.className ?? '').toString().trim().split(/\s+/).filter(Boolean).sort().join('.');
      const key = `${path}>${tag}[${counts[tag]}]`;
      const r = child.getBoundingClientRect();
      const cs = getComputedStyle(child);
      if (cs.display === 'none') { out.push({key, cls, hidden: true}); continue; }
      const style = {};
      for (const p of props) style[p] = cs.getPropertyValue(p);
      out.push({key, cls, box: [Math.round(r.left), Math.round(r.top + window.scrollY), Math.round(r.width), Math.round(r.height)], style});
      if (tag !== 'svg') walk(child, key);
    }
  };
  const root = rootSelector ? document.querySelector(rootSelector) : document.body;
  if (!root) return null;
  walk(root, rootSelector ? 'root' : 'body');
  return out;
}"""


def name_of(route):
    return route.strip("/").replace("/", "_").replace("?", "_").replace("=", "-") or "home"


def capture(out, url, routes, root=None):
    from playwright.sync_api import sync_playwright
    out.mkdir(parents=True, exist_ok=True)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        ctx = browser.new_context(viewport={"width": 1366, "height": 768}, color_scheme="dark")
        ctx.add_init_script("try{localStorage.setItem('mirbadllm-theme','dark');localStorage.setItem('mirbadllm-tour-seen','1')}catch(e){}")
        page = ctx.new_page()
        for route in routes:
            session_for(ctx, url.rstrip("/"), route)
            page.goto(url.rstrip("/") + route)
            page.wait_for_load_state("networkidle")
            page.wait_for_timeout(2500)  # the circuit's first live reading
            data = page.evaluate(JS, root)
            name = name_of(route)
            if data is None:
                print(f"{route:36s} nothing matches {root}")
                continue
            (out / f"{name}.json").write_text(json.dumps(data), encoding="utf-8")
            if root:
                page.locator(root).first.screenshot(path=str(out / f"{name}.png"))
            else:
                page.screenshot(path=str(out / f"{name}.png"), full_page=True)
            print(f"{route:36s} {len(data):5d} elements  {name}.png")
        browser.close()


def pixel_share(a, b):
    try:
        from PIL import Image, ImageChops
    except ImportError:
        return None
    ia, ib = Image.open(a).convert("RGB"), Image.open(b).convert("RGB")
    w, h = min(ia.width, ib.width), min(ia.height, ib.height)
    diff = ImageChops.difference(ia.crop((0, 0, w, h)), ib.crop((0, 0, w, h))).convert("L")
    changed = diff.point(lambda v: 255 if v > 8 else 0).histogram()[255]
    extra = abs(ia.width * ia.height - ib.width * ib.height)
    return (changed + extra) / max(ia.width * ia.height, ib.width * ib.height), (ia.size, ib.size)


def compare(before, after):
    failed = False
    for fb in sorted(before.glob("*.json")):
        fa = after / fb.name
        if not fa.exists():
            print(f"{fb.stem}: missing in {after}")
            failed = True
            continue
        b = {e["key"]: e for e in json.loads(fb.read_text(encoding="utf-8"))}
        a = {e["key"]: e for e in json.loads(fa.read_text(encoding="utf-8"))}
        only_b, only_a = sorted(set(b) - set(a)), sorted(set(a) - set(b))
        style, cls, moved, shown = [], [], 0, []
        for key in b.keys() & a.keys():
            eb, ea = b[key], a[key]
            if eb["cls"] != ea["cls"]:
                cls.append(f"{key}: class {eb['cls']!r} -> {ea['cls']!r}")
            if eb.get("hidden") != ea.get("hidden"):
                shown.append(f"{key} .{ea['cls']}: {'hidden' if eb.get('hidden') else 'shown'} -> {'hidden' if ea.get('hidden') else 'shown'}")
                continue
            if eb.get("hidden"):
                continue
            d = {p: (eb["style"][p], ea["style"][p]) for p in eb["style"] if eb["style"][p] != ea["style"].get(p)}
            if any(p in AUTO for p in d):  # "auto" margins compute to the space left over, which follows the live text
                d = {p: v for p, v in d.items() if p not in AUTO}
                moved += 1
            if d:
                style.append(f"{key} .{ea['cls']}: " + "; ".join(f"{p}: {x} -> {y}" for p, (x, y) in list(d.items())[:4]))
            if any(abs(x - y) > 1 for x, y in zip(eb["box"], ea["box"])):
                moved += 1
        px = pixel_share(before / f"{fb.stem}.png", after / f"{fb.stem}.png")
        pxt = "pixels not compared (Pillow missing)" if px is None else f"{px[0] * 100:.2f} % of pixels differ (sizes {px[1][0]} and {px[1][1]})"
        print(f"{fb.stem}: {len(b)} elements before, {len(a)} after; only before {len(only_b)}, only after {len(only_a)}, "
              f"class changed {len(cls)}, shown/hidden changed {len(shown)}, style changed {len(style)}, moved or resized {moved}; {pxt}")
        for line in (only_b[:6] and ["  only before: " + k for k in only_b[:6]]) + (only_a[:6] and ["  only after: " + k for k in only_a[:6]]) \
                + ["  " + s for s in cls[:6]] + ["  " + s for s in shown[:6]] + ["  " + s for s in style[:10]]:
            print(line)
        if only_b or only_a or style or cls:
            failed = True
    print("differences found" if failed else "same structure and styles on every page")
    return 1 if failed else 0


def main(argv):
    if len(argv) >= 2 and argv[0] == "capture":
        url = "http://127.0.0.1:8090"
        rest = argv[2:]
        if "--url" in rest:
            i = rest.index("--url")
            url = rest[i + 1]
            rest = rest[:i] + rest[i + 2:]
        root = None
        if "--root" in rest:
            i = rest.index("--root")
            root = rest[i + 1]
            rest = rest[:i] + rest[i + 2:]
        capture(pathlib.Path(argv[1]), url, rest or ROUTES, root)
        return 0
    if len(argv) == 3 and argv[0] == "compare":
        return compare(pathlib.Path(argv[1]), pathlib.Path(argv[2]))
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
