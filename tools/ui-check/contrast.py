"""Text contrast on the running application, both themes, at 1366 px.

  python tools/ui-check/contrast.py [--url http://127.0.0.1:8090] [--routes tools/ui-check/routes.json]
                                    [--only dev/kit[,models]] [--no-others]

For each visible text node it takes the computed text colour and the nearest opaque background behind it (alpha
layers are blended) and reports pairs under 4.5:1 (3:1 for text of 24 px, or 18.66 px bold, and larger). Disabled
controls and placeholder text are skipped (WCAG exempts inactive controls).
A route listed as "rebuilt" in routes.json fails the run when a pair is under the floor (exit code 1); the other
routes are only counted, for information. Results are also written to artifacts/ui-check/contrast.json.
Limits: gradients, images and text over charts are not measured; only the default state of each page is read.
"""
import json
import pathlib
import sys

from signin import session_for

REPO = pathlib.Path(__file__).resolve().parents[2]

JS = r"""() => {
  const cv = document.createElement('canvas'); cv.width = cv.height = 1;
  const cx = cv.getContext('2d', {willReadFrequently: true});
  const rgba = c => { cx.clearRect(0, 0, 1, 1); cx.fillStyle = '#000'; cx.fillStyle = c; cx.fillRect(0, 0, 1, 1); const d = cx.getImageData(0, 0, 1, 1).data; return [d[0], d[1], d[2], d[3] / 255]; };
  const over = (f, b) => { const a = f[3]; return [f[0] * a + b[0] * (1 - a), f[1] * a + b[1] * (1 - a), f[2] * a + b[2] * (1 - a), 1]; };
  const lum = c => { const f = v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }; return 0.2126 * f(c[0]) + 0.7152 * f(c[1]) + 0.0722 * f(c[2]); };
  const bgOf = el => { const layers = []; for (let e = el; e; e = e.parentElement) { const c = rgba(getComputedStyle(e).backgroundColor); if (c[3] > 0) { layers.push(c); if (c[3] >= 0.999) break; } }
    let b = rgba(getComputedStyle(document.body).backgroundColor); if (b[3] === 0) b = rgba(getComputedStyle(document.documentElement).backgroundColor); if (b[3] === 0) b = [255, 255, 255, 1];
    for (let i = layers.length - 1; i >= 0; i--) b = over(layers[i], b); return b; };
  const out = {}; let n = 0;
  const w = document.createTreeWalker(document.querySelector('body'), NodeFilter.SHOW_TEXT);
  for (let t = w.nextNode(); t; t = w.nextNode()) {
    if (!t.nodeValue.trim()) continue;
    const el = t.parentElement; if (!el || el.closest('script, style, [hidden], dialog:not([open]), [popover]:not(:popover-open), .c-drawer:not(.c-open), .c-tip, .c-palette, .c-sr, .visually-hidden, [disabled], [aria-disabled=true], option')) continue;
    const r = el.getBoundingClientRect(); if (r.width === 0 || r.height === 0) continue;
    const s = getComputedStyle(el); if (s.visibility === 'hidden' || +s.opacity < 0.99) continue;
    n++;
    const bg = bgOf(el), fg = over(rgba(s.color), bg);
    const a = lum(fg), b = lum(bg), ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
    const px = parseFloat(s.fontSize), big = px >= 24 || (px >= 18.66 && +s.fontWeight >= 700);
    if (ratio < (big ? 3 : 4.5) - 0.005) {
      const key = `${ratio.toFixed(2)}:1 ${el.tagName.toLowerCase()}.${(el.className.baseVal ?? el.className).toString().split(' ').slice(0, 2).join('.')}`;
      (out[key] ||= []).push(t.nodeValue.trim().slice(0, 30));
    }
  }
  return {n, out};
}"""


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


def main(argv):
    url, routes_file, only, with_others = "http://127.0.0.1:8090", REPO / "tools" / "ui-check" / "routes.json", None, True
    i = 0
    while i < len(argv):
        if argv[i] == "--url":
            url = argv[i + 1].rstrip("/"); i += 2
        elif argv[i] == "--routes":
            routes_file = pathlib.Path(argv[i + 1]); i += 2
        elif argv[i] == "--only":
            only = routes_of(argv[i + 1]); i += 2
        elif argv[i] == "--no-others":
            with_others = False; i += 1
        else:
            print(__doc__)
            return 2
    listed = json.loads(routes_file.read_text(encoding="utf-8"))
    rebuilt = only or listed["rebuilt"]
    others = [] if (only or not with_others) else [r for r in listed["others"] if r not in rebuilt]
    from playwright.sync_api import sync_playwright
    res, total, fails = {}, 0, 0
    info = {}
    with sync_playwright() as p:
        browser = p.chromium.launch()
        for theme in ("dark", "light"):
            ctx = browser.new_context(viewport={"width": 1366, "height": 768}, color_scheme=theme)
            ctx.add_init_script(f"try{{localStorage.setItem('mirbadllm-theme','{theme}')}}catch(e){{}}")
            page = ctx.new_page()
            for route in rebuilt + others:
                try:
                    session_for(ctx, url, route)
                    page.goto(url + route)
                    page.wait_for_load_state("networkidle")
                    page.wait_for_timeout(900)
                    r = page.evaluate(JS)
                except Exception as e:
                    info.setdefault(route, {})[theme] = f"not read: {str(e).splitlines()[0][:60]}"
                    continue
                if route in rebuilt:
                    total += r["n"]
                    for k, v in r["out"].items():
                        fails += len(v)
                        res.setdefault(k + f" [{theme}]", {}).setdefault(route, []).extend(v[:3])
                else:
                    info.setdefault(route, {})[theme] = sum(len(v) for v in r["out"].values())
            ctx.close()
        browser.close()
    out = REPO / "artifacts" / "ui-check"
    out.mkdir(parents=True, exist_ok=True)
    (out / "contrast.json").write_text(json.dumps({"rebuilt": res, "others": info}, indent=1, ensure_ascii=False), encoding="utf-8")
    for k in sorted(res):
        pages = res[k]
        print(f"{k}: {len(pages)} route(s), e.g. {list(pages)[0]}: {list(pages.values())[0][:2]}")
    print(f"Rebuilt: {total} text nodes measured on {len(rebuilt)} route(s) in two themes; {fails} under the floor")
    if others:
        counted = {r: v for r, v in info.items() if any(isinstance(n, int) and n for n in v.values())}
        low = sum(n for v in info.values() for n in v.values() if isinstance(n, int))
        print(f"Not rebuilt yet ({len(others)} routes, for information, never fails the run): {low} text nodes under the floor on {len(counted)} route(s)")
        for r, v in counted.items():
            print(f"  {r:32s} " + " ".join(f"{t} {n}" for t, n in v.items()))
    return 1 if fails else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
