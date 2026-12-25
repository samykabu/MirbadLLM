"""The shell's panels and keys, driven with the keyboard in a browser.

  python tools/ui-check/keys.py [--url http://127.0.0.1:8090] [--tour-steps 9] [--shots DIR]

What wwwroot/js/shell.js and wwwroot/js/tour.js do cannot be checked by the unit tests (there is no JavaScript test
runner in this repository), so this script presses the keys against a running preview and fails (exit code 1) when:

  activity   the Activity button's count is not the panel's list; the panel does not open from its button and the
             "." key, keep Tab inside, close with Esc, "." and a press outside, or give the focus back
  find       Find does not open with Ctrl K (also from a field) and with "/" on a page without a filter; "/" does not
             focus the filter of a page that has one; typing, the arrows, Enter, Esc or the "no match" line fail
  keys       a key of the shortcuts list (read from the page: #shortcuts-dialog dt[data-key]) does not do what the list
             says, a key is listed that this script has no check for, or this script checks a key that is not listed;
             a key acts while typing in a field or while a dialog is open; "n" does not ask first when a chat is open
  tour       the tour starts by itself; it does not start from a [data-tour-start] element; it starts while a
             [data-needs-action] banner is on the page; its card covers a banner or leaves the window; the arrows,
             Enter and Esc fail; fewer steps show than --tour-steps; the one-time tip does not stay dismissed
  kept       what the old shell.js did and the pages still need: the theme toggle (kept across navigation), the skip
             link, the row menus' keyboard, the "Updated … ago" stamps
  fit        at 400, 1366 and 1920 px, dark and light: the panel, Find, the shortcuts list or the tour card is wider
             than the window
  contrast   text of an open layer is under 4.5:1 (3:1 for large text) in either theme; the measurement is
             contrast.py's, which reads closed pages only

Run it against the demo preview only (tools/ui-check/preview.sh): it sends a chat message and presses buttons.
"""
import pathlib
import sys

from playwright.sync_api import sync_playwright

from signin import USER, sign_in

import contrast

SIZES = [(1366, 768), (1920, 1080), (400, 800)]
NINE = ["Find your way by goal", "What needs you", "Memory a new model can get", "Service level at a glance", "Run a model",
        "Add a model", "Grow the fleet", "One endpoint for every model", "That is the tour"]
BANNERS = "[data-needs-action], .c-banner, .maintenance-banner, .takeover-banner"

STATE = """() => {
  const at = document.activeElement;
  return {
    find: !!document.querySelector('[data-find].c-open'),
    act: !!document.querySelector('[data-activity].c-open'),
    keys: !!document.querySelector('#shortcuts-dialog[open]'),
    ask: !!document.querySelector('#newchat-dialog[open], dialog[data-testid=chat-newchat][open]'),
    tour: !!document.querySelector('[data-tour-card][open]'),
    dialog: !!document.querySelector('dialog[open]:not([data-tour-card])'),
    focus: at ? (at.getAttribute('data-testid') || at.id || at.tagName) : '',
    inAct: !!(at && at.closest('[data-activity]')),
    inFind: !!(at && at.closest('[data-find]')),
  };
}"""

RECT = """sel => { const e = document.querySelector(sel); if (!e) return null; const r = e.getBoundingClientRect();
  return {l: r.left, t: r.top, r: r.right, b: r.bottom, w: window.innerWidth, h: window.innerHeight, sw: e.scrollWidth, cw: e.clientWidth}; }"""


def layer_contrast():
    """contrast.py's measurement, for the text inside one open layer (it skips Find and reads the whole page)."""
    js = contrast.JS
    for old, new in (("() => {", "(sel) => {"), (".c-tip, .c-palette, ", ".c-tip, "), ("document.querySelector('body')", "document.querySelector(sel)")):
        if js.count(old) != 1:
            raise SystemExit(f"tools/ui-check/contrast.py changed: '{old}' is not in its script once")
        js = js.replace(old, new)
    return js


def options(argv):
    opt = {"url": "http://127.0.0.1:8090", "tour_steps": 9, "shots": None}
    i = 0
    while i < len(argv):
        if argv[i] == "--url":
            opt["url"] = argv[i + 1].rstrip("/"); i += 2
        elif argv[i] == "--tour-steps":
            opt["tour_steps"] = int(argv[i + 1]); i += 2
        elif argv[i] == "--shots":
            opt["shots"] = pathlib.Path(argv[i + 1]); i += 2
        else:
            raise SystemExit(__doc__)
    return opt


class Run:
    def __init__(self, opt):
        self.opt, self.fails, self.count, self.notes = opt, [], 0, []
        self.page = None

    def ok(self, area, name, cond, detail=""):
        self.count += 1
        if not cond:
            self.fails.append(f"{area}: {name}" + (f" ({detail})" if detail else ""))
            print(f"FAIL {area}: {name}" + (f" ({detail})" if detail else ""))

    def note(self, text):
        self.notes.append(text)

    def open(self, route):
        self.page.goto(self.opt["url"] + "/" + route.lstrip("/"), wait_until="networkidle")
        self.page.wait_for_timeout(900)  # the interactive islands replace their first markup

    def state(self):
        return self.page.evaluate(STATE)

    def press(self, *keys, wait=250):
        for key in keys:
            self.page.keyboard.press(key)
        self.page.wait_for_timeout(wait)

    def at(self, href):
        """True once the address is the one a relative href leads to."""
        want = self.page.evaluate("h => new URL(h, document.baseURI).href", href)
        try:
            self.page.wait_for_url(want, timeout=8000)
        except Exception:
            return False
        self.page.wait_for_timeout(500)
        return True

    def blur(self):
        self.page.evaluate("document.activeElement && document.activeElement.blur()")


def new_page(run, browser, w=1366, h=768, theme="dark", storage=True):
    ctx = browser.new_context(viewport={"width": w, "height": h}, color_scheme=theme)
    sign_in(ctx, run.opt["url"])
    if storage:
        # A returning operator: the theme is chosen and the one-time tips were dismissed.
        ctx.add_init_script(f"try{{localStorage.setItem('mirbadllm-theme','{theme}');"
                            "localStorage.setItem('mirbadllm-tips','{\"overview\":true,\"tune\":true}')}catch(e){}")
    page = ctx.new_page()
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    run.page = page
    return ctx, errors


def start_tour(run):
    """Presses what starts the tour: a visible [data-tour-start], or the one inside the Help menu."""
    page = run.page
    starter = page.locator("[data-tour-start]:visible").first
    if starter.count() == 0 and page.locator('[data-tour="help"]:visible').count() > 0:
        page.locator('[data-tour="help"]:visible').first.click()
        page.wait_for_timeout(200)
        starter = page.locator("[data-tour-start]:visible").first
    if starter.count() == 0:
        return False
    starter.click()
    return True


def check_activity(run):
    page = run.page
    run.open("")
    button = page.locator("[data-testid=activity-button]")
    run.ok("activity", "the Activity button is on the page", button.count() == 1)
    if button.count() != 1:
        return
    label = button.get_attribute("aria-label") or ""
    needs = page.locator("[data-testid=activity-needs] .c-act-item").count()
    running = page.locator("[data-testid=activity-running] .c-act-item").count()
    said = "nothing needs you" if needs == 0 else ("1 needs you" if needs == 1 else f"{needs} need you")
    run.ok("activity", "the button's name is the panel's list", label == f"Activity: {said}, {'nothing running' if running == 0 else str(running) + ' running'}", label)
    dot = page.locator("[data-testid=activity-count]")
    run.ok("activity", "the count on the button is the number of items listed", (dot.count() == 0) if needs == 0 else (dot.count() == 1 and dot.inner_text() == str(needs)))
    run.ok("activity", "closed until asked for", not run.state()["act"] and page.locator("[data-activity]").get_attribute("aria-hidden") == "true")

    if button.is_visible():
        button.focus()
        run.press("Enter")
        s = run.state()
        run.ok("activity", "Enter on the button opens the panel and moves the focus into it", s["act"] and s["inAct"], str(s))
        run.ok("activity", "the button says it is expanded", button.get_attribute("aria-expanded") == "true")
        inside = True
        for _ in range(12):
            run.press("Tab", wait=40)
            inside = inside and run.state()["inAct"]
        run.press("Shift+Tab", wait=40)
        run.ok("activity", "Tab stays inside the open panel", inside and run.state()["inAct"])
        run.press("Escape")
        s = run.state()
        run.ok("activity", "Esc closes the panel and the focus is back on the button", not s["act"] and s["focus"] == "activity-button", str(s))
    else:
        run.note("the Activity button is not visible at this width in this shell: opened with the key only")

    run.press(".")
    run.ok("activity", "\".\" opens the panel", run.state()["act"])
    run.press("a")
    run.ok("activity", "no other shortcut acts while the panel is open", run.state()["act"] and page.url.rstrip("/") == run.opt["url"])
    run.press(".")
    s = run.state()
    run.ok("activity", "\".\" closes the panel and the focus leaves it", not s["act"] and not s["inAct"], str(s))
    run.press(".")
    page.mouse.click(40, 400)  # outside the panel: the scrim
    page.wait_for_timeout(250)
    run.ok("activity", "a press outside closes the panel", not run.state()["act"])


def check_find(run):
    page = run.page
    run.open("")
    run.press("Control+k")
    s = run.state()
    run.ok("find", "Ctrl K opens Find with the focus in its field", s["find"] and s["focus"] == "find-input", str(s))
    options_ = page.locator("[data-find-list] [role=option]")
    run.ok("find", "it lists pages, models and nodes",
           all(page.locator(f"[data-find-in={g}]").count() > 0 for g in ("go", "models", "nodes")))
    run.ok("find", "it lists the actions of the role; a Viewer has none on the Overview", (page.locator("[data-find-in=actions]").count() > 0) == (USER != "viewer"))
    first = options_.first.get_attribute("id")
    run.ok("find", "the first line is the current one", page.locator("#find-input").get_attribute("aria-activedescendant") == first)
    run.press("ArrowDown")
    second = page.locator("#find-input").get_attribute("aria-activedescendant")
    run.ok("find", "the down arrow moves to the next line", second not in (None, first) and page.locator(f"[id='{second}']").get_attribute("aria-selected") == "true")
    run.press("ArrowUp")
    run.ok("find", "the up arrow moves back", page.locator("#find-input").get_attribute("aria-activedescendant") == first)
    inside = True
    for _ in range(4):
        run.press("Tab", wait=40)
        inside = inside and run.state()["inFind"]
    run.ok("find", "Tab stays inside Find", inside)

    model = page.locator("[data-find-in=models] [role=option]").first
    model_id = (model.get_attribute("id") or "")[len("find-model-"):]
    model_href = model.get_attribute("href")
    page.locator("#find-input").focus()
    page.keyboard.type(model_id)
    page.wait_for_timeout(200)
    shown = page.locator("[data-find-in]:not([hidden]) [role=option]")
    run.ok("find", "typing leaves only the lines that match", 0 < shown.count() < options_.count()
           and all(model_id in (shown.nth(i).get_attribute("data-find-words") or "") for i in range(shown.count())))
    page.keyboard.type(" zzzz-no-such-thing")
    page.wait_for_timeout(200)
    none = page.locator("[data-find-none]")
    run.ok("find", "no match says so and offers a next step", none.is_visible() and "zzzz-no-such-thing" in none.inner_text()
           and none.locator("a[href]").count() > 0 and not page.locator("[data-find-list]").is_visible())
    page.locator("#find-input").fill(model_id)
    page.wait_for_timeout(200)
    run.press("Enter")
    run.ok("find", "Enter opens the current line (a model's address from the server)", run.at(model_href), page.url)
    s = run.state()
    run.ok("find", "Find is closed on the page it opened and the focus is out of it", not s["find"] and not s["inFind"], str(s))

    # "/" keeps its meaning on a page with a filter, and Ctrl K works from a field.
    run.open("models")
    run.press("/")
    s = run.state()
    on_filter = page.evaluate("!!document.activeElement && document.activeElement.matches('[data-shortcut-filter]')")
    run.ok("find", "\"/\" focuses the filter of a page that has one and does not open Find", on_filter and not s["find"], str(s))
    run.press("a", "n", ".", "?")
    s = run.state()
    run.ok("keys", "no shortcut acts while typing in a field",
           page.url.endswith("/models") and not (s["act"] or s["keys"] or s["find"]) and page.evaluate("document.activeElement.value") == "an.?", str(s))
    run.press("Control+k")
    run.ok("find", "Ctrl K opens Find from a field", run.state()["find"])
    run.press("Escape")
    s = run.state()
    run.ok("find", "Esc closes Find and the focus is back in the field", not s["find"]
           and page.evaluate("document.activeElement.matches('[data-shortcut-filter]')"), str(s))
    run.open("releases")
    run.press("/")
    s = run.state()
    run.ok("find", "\"/\" opens Find on a page without a filter", s["find"] and s["focus"] == "find-input", str(s))
    run.press("Escape", "?", wait=0)  # no pause: the focus must have left Find's field at once
    page.wait_for_timeout(250)
    s = run.state()
    run.ok("find", "a key pressed right after Esc is a shortcut again, not text for the closed field", s["keys"] and not s["find"], str(s))
    run.press("Escape")
    run.press("/")
    page.mouse.click(page.viewport_size["width"] - 8, page.viewport_size["height"] - 8)  # outside the box
    page.wait_for_timeout(200)
    run.ok("find", "a press outside closes Find", not run.state()["find"])
    opener = page.locator("[data-find-open]:visible").first
    if opener.count() > 0:
        opener.click()
        page.wait_for_timeout(200)
        run.ok("find", "a [data-find-open] element opens Find", run.state()["find"])
        run.press("Escape")
    return model_id


def check_keys(run, model_id):
    page = run.page
    run.open("releases")
    listed = page.evaluate("""() => [...document.querySelectorAll('#shortcuts-dialog dt[data-key]')].map(d =>
        ({id: d.getAttribute('data-key'), href: d.getAttribute('data-href'), alias: d.getAttribute('data-alias')}))""")
    ids = [k["id"] for k in listed]
    run.ok("keys", "the shortcuts list is on the page", len(ids) > 0)
    checked = set()

    def home():
        if not page.url.endswith("/releases"):
            run.open("releases")

    # Go to: every "g, then a letter" the list has, and the older key that still works.
    for key in [k for k in listed if k["id"].startswith("g ")]:
        for name in [key["id"]] + ([key["alias"]] if key["alias"] else []):
            home()
            run.press("g", name.split(" ")[1], wait=0)
            run.ok("keys", f"{name} opens what the list says", key["href"] is not None and run.at(key["href"]), f"{page.url}, listed {key['href']!r}")
        checked.add(key["id"])

    by_id = {k["id"]: k for k in listed}

    if "a" in by_id:
        home(); run.press("a", wait=0)
        run.ok("keys", "a opens Add model", run.at(by_id["a"]["href"]), page.url)
        checked.add("a")

    if "ctrl+k" in by_id:
        home(); run.press("Control+k")
        run.ok("keys", "Ctrl K opens Find", run.state()["find"])
        run.press("Control+k")
        run.ok("keys", "Ctrl K closes Find again", not run.state()["find"])
        checked.add("ctrl+k")

    if "." in by_id:
        home(); run.press(".")
        run.ok("keys", ". opens Activity", run.state()["act"])
        run.press("Escape")
        checked.add(".")

    if "?" in by_id:
        home(); run.press("?")
        s = run.state()
        run.ok("keys", "? opens the shortcuts list", s["keys"], str(s))
        run.ok("keys", "the focus is inside the list", page.evaluate("!!document.activeElement.closest('#shortcuts-dialog')"))
        run.press("a", ".", "g", "m")
        s = run.state()
        run.ok("keys", "no other shortcut acts while a dialog is open", s["keys"] and not s["act"] and page.url.endswith("/releases"), str(s))
        run.press("?")
        run.ok("keys", "? closes the list", not run.state()["keys"])
        opener = page.locator("[data-shortcuts-open]:visible").first
        if opener.count() == 0 and page.locator('[data-tour="help"]:visible').count() > 0:
            page.locator('[data-tour="help"]:visible').first.click()
            page.wait_for_timeout(200)
            opener = page.locator("[data-shortcuts-open]:visible").first
        if opener.count() > 0:
            opener.click(); page.wait_for_timeout(250)
            run.ok("keys", "a [data-shortcuts-open] element opens the list", run.state()["keys"])
            page.locator("[data-shortcuts-close]").click(); page.wait_for_timeout(250)
            s = run.state()
            run.ok("keys", "its Close button closes it and the focus leaves it", not s["keys"]
                   and not page.evaluate("!!document.activeElement.closest('#shortcuts-dialog')"), str(s))
        checked.add("?")

    if "esc" in by_id:
        home()
        for key, what in (("Control+k", "find"), (".", "act"), ("?", "keys")):
            run.press(key)
            opened = run.state()[what]
            run.press("Escape")
            run.ok("keys", f"Esc closes what {key} opened", opened and not run.state()[what])
        checked.add("esc")

    if "/" in by_id:
        checked.add("/")  # checked with Find: the filter where there is one, else Find

    if "arrows" in by_id:
        run.open("nodes/demo-dgx")  # a page with a tab row in every demo state (Backups lost its tabs in phase 7)
        tabs = page.locator("[data-roving-tabs] [role=tab]:not([disabled])")
        if tabs.count() > 1:
            tabs.first.focus()
            run.press("ArrowRight", wait=600)
            run.ok("keys", "the right arrow moves to the next tab and selects it",
                   page.evaluate("document.activeElement === [...document.querySelectorAll('[data-roving-tabs] [role=tab]:not([disabled])')][1]")
                   and page.evaluate("document.activeElement.getAttribute('aria-selected')") == "true")
            run.press("ArrowLeft", wait=600)
            run.ok("keys", "the left arrow moves back",
                   page.evaluate("document.activeElement === document.querySelector('[data-roving-tabs] [role=tab]:not([disabled])')"))
        else:
            run.ok("keys", "a page with tabs to check the arrows on", False, "/nodes/demo-dgx has no tab row")
        checked.add("arrows")

    # b and t: on a model's pages only. From another page of the model they open its Benchmark or Tune page (the
    # address the server wrote); there they press the page's own button, which opens its confirmation.
    for letter, kind in (("b", "benchmark"), ("t", "tune")):
        if letter not in by_id:
            continue
        home(); run.press(letter)
        run.ok("keys", f"{letter} does nothing on a page that is not about a model", page.url.endswith("/releases") and by_id[letter]["href"] is None)
        run.open(f"models/{model_id}/logs")
        href = page.evaluate(f"document.querySelector('#shortcuts-dialog dt[data-key={letter}]').getAttribute('data-href')")
        run.press(letter, wait=0)
        run.ok("keys", f"{letter} opens the model's {kind} page", href is not None and run.at(href), f"{page.url}, listed {href!r}")
        page.wait_for_timeout(600)
        button = page.locator(f'[data-shortcut="{kind}"]:visible').first
        if button.count() == 0:
            run.note(f"the {kind} page shows no [data-shortcut={kind}] button in this build: its press was not checked")
        else:
            off = button.is_disabled()
            run.press(letter, wait=600)
            s = run.state()
            if off:
                # A button that is off takes no focus: the key shows it and moves to the reason written beside it.
                shown = page.evaluate("""k => { const b = document.querySelector('[data-shortcut="' + k + '"]'); const r = b.getBoundingClientRect();
                    const why = document.getElementById(b.getAttribute('aria-describedby') || '');
                    return {inView: r.top >= 0 && r.bottom <= innerHeight, onReason: !!why && document.activeElement === why, reason: why ? why.textContent.trim().slice(0, 60) : null}; }""", kind)
                run.ok("keys", f"{letter} shows the page's own button when it is off and moves to its reason", shown["inView"] and shown["onReason"], str(shown))
            else:
                run.ok("keys", f"{letter} presses the page's own button, which asks first", s["dialog"] and page.url.endswith(f"/{kind}"), str(s))
                run.press("Escape")
        checked.add(letter)

    if "n" in by_id:
        home(); run.press("n", wait=0)
        run.ok("keys", "n opens the Playground from another page", run.at(by_id["n"]["href"]), page.url)
        run.press("n", wait=500)
        run.ok("keys", "n does not ask when no chat is open", not run.state()["ask"])
        real = False
        box = page.locator("[data-testid=chat-input]")
        if box.count() > 0 and box.is_enabled():
            box.fill("Say hello.")
            page.wait_for_timeout(300)
            send = page.locator("[data-testid=chat-send]")
            if send.count() > 0 and send.is_enabled():
                send.click()
                try:
                    page.wait_for_selector("#chat-conversation [data-testid^=chat-message-]", timeout=15000)
                    real = True
                except Exception:
                    pass
        if not real:
            run.note("no chat could be opened in this build: the question was checked with a [data-chat-open] marker")
            page.evaluate("document.body.appendChild(document.createElement('i')).setAttribute('data-chat-open', '')")
        page.wait_for_timeout(1500)
        run.blur()
        run.press("n", wait=400)
        s = run.state()
        run.ok("keys", "n asks first when a chat is open, with the focus on Keep this chat", s["ask"] and s["focus"].endswith("newchat-cancel"), str(s))
        run.press("Escape", wait=400)
        kept = page.locator("#chat-conversation [data-testid^=chat-message-]").count()
        run.ok("keys", "Esc keeps the chat", not run.state()["ask"] and (kept > 0 or not real))
        if real:
            run.blur()
            run.press("n", wait=400)
            page.locator("dialog[open] [data-testid$=newchat-confirm]").click()
            try:
                page.wait_for_function("document.querySelectorAll('#chat-conversation [data-testid^=chat-message-]').length === 0", timeout=8000)
                cleared = True
            except Exception:
                cleared = False
            run.ok("keys", "New chat in the question clears the chat", cleared)
        checked.add("n")

    run.ok("keys", "every listed key has a check here", set(ids) == checked,
           f"listed and not checked: {sorted(set(ids) - checked)}; checked and not listed: {sorted(checked - set(ids))}")
    expected = {"g o", "g m", "g c", "g e", "g n", "g s", "g b", "g k", "ctrl+k", "a", "n", ".", "?", "esc", "/", "arrows", "b", "t"}
    run.ok("keys", "the list is the 18 keys of the design", set(ids) == expected, f"differs by {sorted(set(ids) ^ expected)}")


def card_ok(run, where):
    """The tour card is inside the window, beside its element and over no banner."""
    return run.page.evaluate("""(banners) => {
      const card = document.querySelector('[data-tour-card][open]'); if (!card) return 'no card';
      const c = card.getBoundingClientRect();
      if (c.left < 0 || c.top < 0 || c.right > window.innerWidth + 1 || c.bottom > window.innerHeight + 1) return 'outside the window';
      const hit = r => c.left < r.right && c.right > r.left && c.top < r.bottom && c.bottom > r.top;
      for (const b of document.querySelectorAll(banners)) { const r = b.getBoundingClientRect(); if (r.width > 0 && r.height > 0 && hit(r)) return 'over a banner'; }
      return '';
    }""", BANNERS)


def check_tour(run, browser, model_id):
    ctx, errors = new_page(run, browser, storage=False)  # a first visit: nothing stored
    page = run.page
    run.open("")
    page.wait_for_timeout(1600)
    run.ok("tour", "it does not start by itself on the first visit", page.locator("[data-testid=tour]").count() == 0)
    tip = page.locator("[data-testid=tip-overview]")
    if page.locator("[data-tip=overview]").count() > 0:
        run.ok("tour", "the one-time tip of the Overview shows on the first visit", tip.count() == 1 and tip.is_visible())
        if tip.count() == 1:
            tip.locator("[data-tip-close]").click()
            run.open("")
            run.ok("tour", "Got it dismisses the tip for good", page.locator("[data-testid=tip-overview]").count() == 0)
    else:
        run.note("the Overview carries no [data-tip=overview] host: the tip was not checked")
    run.open(f"models/{model_id}/tune")
    if page.locator("[data-tip=tune]").count() > 0:
        tip = page.locator("[data-testid=tip-tune]")
        run.ok("tour", "the one-time tip of the Tune page shows on the first visit", tip.count() == 1 and tip.is_visible()
               and tip.locator("[data-tip-close]").count() == 1)
    else:
        run.note("the Tune page carries no [data-tip=tune] host: the tip was not checked")
    run.open("")

    # While a banner needs the operator the tour waits. The banner is a stand-in written by this script.
    fake = """() => { const b = document.createElement('div'); b.id = 'keys-fake-banner'; b.setAttribute('data-needs-action', '');
      b.textContent = 'A notice that needs you (written by tools/ui-check/keys.py)'; b.style.cssText = 'padding:8px 16px';
      const main = document.getElementById('main'); main.insertBefore(b, main.firstChild); }"""
    page.evaluate(fake)
    if not start_tour(run):
        run.ok("tour", "something on the page starts the tour ([data-tour-start])", False)
        ctx.close()
        return
    page.wait_for_timeout(900)
    waiting = page.locator("[data-testid=tour-waiting]")
    run.ok("tour", "it waits while a banner needs action, and says so", page.locator("[data-tour-card][open]").count() == 0 and waiting.count() == 1 and waiting.is_visible())
    waiting.locator("[data-tour-wait-cancel]").click()
    page.evaluate("document.getElementById('keys-fake-banner').remove()")
    page.wait_for_timeout(1200)
    run.ok("tour", "\"Do not start\" calls the start off", page.locator("[data-tour-card][open]").count() == 0 and page.locator("[data-testid=tour-waiting]").count() == 0)
    page.evaluate(fake)
    start_tour(run)
    page.wait_for_timeout(600)
    page.evaluate("document.getElementById('keys-fake-banner').remove()")
    try:
        page.wait_for_selector("[data-tour-card][open]", timeout=4000)
        started = True
    except Exception:
        started = False
    run.ok("tour", "it starts when the banner is gone", started)
    if not started:
        ctx.close()
        return

    # Walk the steps with the keyboard.
    seen = []

    def step():
        page.wait_for_timeout(1100)
        if page.locator("[data-tour-card][open]").count() == 0:
            return None
        return page.locator("[data-testid=tour-count]").inner_text().strip(), page.locator("#tour-title").inner_text().strip()

    current = step()
    run.ok("tour", "the focus is on Next", run.state()["focus"] == "tour-next", str(run.state()))
    # A banner arrives under the card: the card moves off it.
    page.evaluate("""() => { const c = document.querySelector('[data-tour-card]').getBoundingClientRect(); const b = document.createElement('div');
      b.id = 'keys-fake-banner'; b.className = 'c-banner'; b.textContent = 'notice';
      b.style.cssText = `position:fixed;z-index:1;left:${c.left}px;top:${c.top}px;width:${c.width}px;height:${Math.min(40, c.height)}px`; document.body.appendChild(b); }""")
    page.wait_for_timeout(500)
    problem = card_ok(run, "banner")
    run.ok("tour", "the card moves off a banner that arrives under it", problem == "", problem)
    page.evaluate("document.getElementById('keys-fake-banner').remove()")
    page.wait_for_timeout(300)

    moved_back = False
    guard = 0
    while current is not None and guard < 12:
        guard += 1
        seen.append(current)
        problem = card_ok(run, current[1])
        run.ok("tour", f"the card of \"{current[1]}\" is inside the window and over no banner", problem == "", problem)
        if len(seen) == 2 and not moved_back:
            run.press("ArrowLeft", wait=0)
            back = step()
            run.ok("tour", "the left arrow goes back a step", back == seen[0], str(back))
            run.press("ArrowRight", wait=0)
            again = step()
            run.ok("tour", "the right arrow goes on", again == seen[1], str(again))
            moved_back = True
        page.locator("[data-tour-card]").focus() if len(seen) == 3 else None
        run.press("Enter" if len(seen) == 3 else "ArrowRight", wait=0)
        current = step()

    titles = [t for _, t in seen]
    run.ok("tour", "the steps are the design's, in order", titles == [t for t in NINE if t in titles] and len(set(titles)) == len(titles), str(titles))
    run.ok("tour", f"{run.opt['tour_steps']} steps showed", len(titles) == run.opt["tour_steps"],
           f"{len(titles)} showed; skipped (their element is not on the page): {[t for t in NINE if t not in titles]}")
    run.ok("tour", "each card says its step of 9", all(c.lower() == f"step {NINE.index(t) + 1} of 9" for c, t in seen), str(seen))
    run.ok("tour", "after the last step the tour is gone and remembered as done",
           page.locator("[data-testid=tour]").count() == 0 and page.evaluate("localStorage.getItem('mirbadllm-tour')") == "done")

    run.open("")
    start_tour(run)
    page.wait_for_selector("[data-tour-card][open]", timeout=4000)
    page.wait_for_timeout(400)
    run.press("Escape", wait=400)
    focus = page.evaluate("(() => { const a = document.activeElement; return !!a && (a.matches('[data-tour-start]') || a.matches('[data-tour=\"help\"]')); })()")
    run.ok("tour", "Esc closes the tour and the focus is back on what started it (or on Help)", page.locator("[data-testid=tour]").count() == 0 and focus, str(run.state()))
    run.ok("tour", "no script error during the tour", not errors, "; ".join(errors[:3]))
    ctx.close()


def check_kept(run):
    page = run.page
    run.open("")
    stamp = page.locator("[data-live-at] [data-live-text]").first
    if stamp.count() > 0:
        run.ok("kept", "the \"Updated … ago\" stamp counts", stamp.inner_text().startswith("Updated"), stamp.inner_text())
    toggle = page.locator("[data-theme-toggle]:visible").first
    if toggle.count() > 0:
        before = page.evaluate("document.documentElement.getAttribute('data-bs-theme')")
        toggle.click(); page.wait_for_timeout(200)
        after = page.evaluate("document.documentElement.getAttribute('data-bs-theme')")
        run.ok("kept", "the theme toggle switches the theme", {before, after} == {"dark", "light"}, f"{before} to {after}")
        run.blur()
        run.press("g", "m", wait=0)
        run.at("models")
        run.ok("kept", "the theme survives moving to another page", page.evaluate("document.documentElement.getAttribute('data-bs-theme')") == after)
        page.locator("[data-theme-toggle]:visible").first.click()
    else:
        run.note("no theme toggle is visible at this width: not checked")
    run.open("models")
    run.press("Tab")
    is_skip = page.evaluate("!!document.activeElement && document.activeElement.matches('[data-skip-link]')")
    run.ok("kept", "the first Tab stop is the skip link", is_skip)
    if is_skip:
        run.press("Enter")
        run.ok("kept", "the skip link moves the focus to the page", page.evaluate("document.activeElement.id") == "main")
    trigger = page.locator("[data-row-menu-trigger]:visible").first
    if trigger.count() > 0:
        trigger.focus()
        run.press("ArrowDown", wait=400)
        run.ok("kept", "the down arrow opens a row menu with the focus on its first entry",
               page.evaluate("!!document.activeElement.closest('[data-row-menu]:popover-open') && document.activeElement.getAttribute('role') === 'menuitem'"))
        run.press("Escape", wait=300)
        run.ok("kept", "Esc closes the row menu and the focus is back on its button",
               page.evaluate("!document.querySelector('[data-row-menu]:popover-open') && document.activeElement.matches('[data-row-menu-trigger]')"))
    else:
        run.note("no row menu on /models in this build: not checked")


def check_fit(run, browser):
    measure = layer_contrast()
    for theme in ("dark", "light"):
        for w, h in SIZES:
            ctx, errors = new_page(run, browser, w, h, theme)
            page = run.page
            run.open("")
            tag = f"{w} {theme}"

            def inside(sel, name):
                read = page.evaluate(measure, sel)
                run.ok("contrast", f"the text of {name} has enough contrast at {tag}", read["n"] > 0 and not read["out"], str(read))
                r = page.evaluate(RECT, sel)
                run.ok("fit", f"{name} is inside the window at {tag}", r is not None and r["l"] >= -1 and r["r"] <= r["w"] + 1 and r["sw"] <= r["cw"] + 1, str(r))
                run.ok("fit", f"the page is no wider than the window with {name} open at {tag}",
                       page.evaluate("document.documentElement.scrollWidth <= window.innerWidth + 1"))
                if run.opt["shots"]:
                    run.opt["shots"].mkdir(parents=True, exist_ok=True)
                    page.screenshot(path=str(run.opt["shots"] / f"{name.replace(' ', '-')}-{w}-{theme}.png"))

            run.press(".", wait=450)
            inside("[data-activity]", "the Activity panel")
            run.press("Escape")
            run.press("Control+k", wait=300)
            inside("[data-find] .c-box", "Find")
            run.press("Escape")
            run.press("?", wait=300)
            inside("#shortcuts-dialog", "the shortcuts list")
            run.press("Escape")
            page.evaluate("window.mirbadllmTour.start(document.querySelector('[data-tour-start]'))")
            try:
                page.wait_for_selector("[data-tour-card][open]", timeout=5000)
                page.wait_for_timeout(500)
                inside("[data-tour-card]", "the tour card")
                problem = card_ok(run, tag)
                run.ok("fit", f"the tour card covers no banner at {tag}", problem == "", problem)
            except Exception:
                run.ok("fit", f"the tour shows a card at {tag}", False)
            run.press("Escape")
            run.ok("fit", f"no script error at {tag}", not errors, "; ".join(errors[:3]))
            ctx.close()


def main(argv):
    opt = options(argv)
    run = Run(opt)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        ctx, errors = new_page(run, browser)
        check_activity(run)
        model_id = check_find(run)
        check_keys(run, model_id)
        check_kept(run)
        run.ok("keys", "no script error", not errors, "; ".join(errors[:3]))
        ctx.close()
        check_tour(run, browser, model_id)
        check_fit(run, browser)
        browser.close()
    for text in run.notes:
        print("note", text)
    print(f"{'ok' if not run.fails else 'FAILED'}: {run.count - len(run.fails)} of {run.count} checks passed")
    return 1 if run.fails else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
