"""Turns option C design sources into the product's names (the style decision of phase 0: every class is `c-`).

  python tools/ui-check/prefix.py html <fragment.html>     prints the fragment with product class names
  python tools/ui-check/prefix.py css  <c.css>             prints the stylesheet body with product selectors

html: `class="card s4"` becomes `class="c-card c-s4"`, `{i:name}` becomes `<Icon Name="name" />`, and the mock-up
hooks of app.js (data-toast, data-dialog, data-drawer, data-close, data-toggle, data-seg, data-pane, data-tabs, ...)
are left in place with a marker comment at the top listing them, because each one has to become real behaviour
(an @onclick, a ConfirmDialog, an Outcome) when the screen is built. Use it to start a screen from
docs/design/2026-12-redesign/option-c/_src/pages/<name>.html; the result is markup to edit, not a finished page.

css: how src/MirbadLLM.Web/wwwroot/c.css was first produced from the design's c.css. Kept so the step can be
checked and repeated; the product file is the source of truth from phase 0 on and has hand-written parts (its
header and the "inside .c-ui" block), so do not overwrite it with this output.
  - every class selector gets the prefix;
  - a selector made of an element name only (h2, p, a, code ...) is limited to the inside of `.c-ui` with
    `:where(.c-ui)`, which adds no specificity, so the order of rules means what it meant in the design;
  - `body.app` and `body.lock` become `.c-app` and `.c-lock`;
  - `.icon` and `.icon--lg` keep their names: they are the product's classes, written by the Icon component;
  - rules the product already has (box-sizing, [hidden], ::selection, :focus-visible, html, body, .icon) and the rules
    for the design's own documentation pages (.anno, .annos, .doc, .docpage) are left out.
"""
import re
import sys

PREFIX = "c-"
SCOPE = ":where(.c-ui)"
DROP_SELECTORS = {"*, *::before, *::after", "[hidden]", "html", "html[data-bs-theme=dark]", "body", "::selection", ":focus-visible",
                  ".icon", ".icon--lg"}
KEEP = {"icon", "icon--lg"}  # the product's own classes, written by <Icon>; app.css holds the same rule
DOC_ONLY = re.compile(r"\.(anno|annos|doc|docpage)\b|html\.show-notes")
HOOKS = ("data-toast", "data-dialog", "data-drawer", "data-close", "data-close-drawer", "data-copy", "data-toggle",
         "data-seg", "data-pane", "data-pane-of", "data-tabs", "data-radio", "data-select", "data-row", "data-show")
CLASS = re.compile(r"\.(-?[_a-zA-Z][\w-]*)")
ELEMENT_ONLY = re.compile(r"^[a-z][a-z0-9]*(::?[a-z-]+)?$")


def prefix_selector(selector):
    """One selector (no commas at the top level)."""
    s = selector.strip()
    s = re.sub(r"^body\.(app|lock)\b", lambda m: f".{m.group(1)}", s)
    s = re.sub(r"^\.bare\b", ".bare", s)
    if ELEMENT_ONLY.match(s):
        return f"{SCOPE} {s}"
    # leave attribute values alone: [style*="--wn"], [data-bs-theme=dark]
    parts = re.split(r"(\[[^\]]*\])", s)
    return "".join(p if p.startswith("[") else CLASS.sub(lambda m: m.group(0) if m.group(1) in KEEP else f".{PREFIX}{m.group(1)}", p) for p in parts)


def split_top(text, sep=","):
    out, depth, cur = [], 0, ""
    for ch in text:
        if ch in "([":
            depth += 1
        elif ch in ")]":
            depth -= 1
        if ch == sep and depth == 0:
            out.append(cur)
            cur = ""
        else:
            cur += ch
    out.append(cur)
    return out


def port_css(css):
    out, i, n = [], 0, len(css)
    stack = []  # at-rule names of the open blocks

    def keyframes():
        return any(a.startswith("@keyframes") for a in stack)

    while i < n:
        if css.startswith("/*", i):
            j = css.index("*/", i) + 2
            out.append(css[i:j])
            i = j
            continue
        if css[i] == "}":
            stack.pop()
            out.append("}")
            i += 1
            continue
        if css[i].isspace():
            out.append(css[i])
            i += 1
            continue
        j = css.index("{", i)
        head = css[i:j].strip()
        if head.startswith("@"):
            stack.append(head)
            out.append(head + " {")
            i = j + 1
            continue
        k = css.index("}", j)
        body = css[j:k + 1]
        i = k + 1
        if keyframes() or head == ":root":
            out.append(f"{head} {body}")
            continue
        if stack and stack[-1].startswith("@media (prefers-reduced-motion") and head.startswith("*"):
            head = ", ".join(f".c-ui {s.strip()}" for s in split_top(head))
            out.append(f"{head} {body}")
            continue
        if head in DROP_SELECTORS or DOC_ONLY.search(head):
            out.append(f"/* left out: {head} */")
            continue
        out.append(", ".join(prefix_selector(s) for s in split_top(head)) + " " + body)
    return "".join(out)


def port_html(html):
    used = sorted({h for h in HOOKS if re.search(rf"\b{h}\b", html)})

    def classes(m):
        return m.group(1) + " ".join(c if c in KEEP else PREFIX + c for c in m.group(2).split()) + m.group(3)

    html = re.sub(r'(class=")([^"]*)(")', classes, html)
    html = re.sub(r"\{i:([\w-]+)\}", r'<Icon Name="\1" />', html)
    note = ""
    if used:
        note = "@* Mock-up hooks still in this markup; each becomes real behaviour: " + ", ".join(used) + " *@\n"
    return note + html


def main(argv):
    if len(argv) != 2 or argv[0] not in ("html", "css"):
        print(__doc__)
        return 2
    text = open(argv[1], encoding="utf-8").read()
    sys.stdout.reconfigure(encoding="utf-8", newline="\n")
    sys.stdout.write(port_css(text) if argv[0] == "css" else port_html(text))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
