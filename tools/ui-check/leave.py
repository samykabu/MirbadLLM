"""Leaving a page that has unsaved changes, in a browser: Back, Forward, a link, a shortcut and a reload.

  python tools/ui-check/leave.py [--url http://127.0.0.1:8090] [--route /scenarios] [--field CSS] [--dialog TESTID]
                                 [--shot FILE]

The page must mount Ui/LeaveGuard (the history hook of wwwroot/js/shell.js reads it) and ask its own question in a
ConfirmDialog. The defaults are Scenarios in the demo's `library` state (DEMO_STATES=library): its test prompt makes the
form dirty and `scenario-leave-dialog` is its question. Another page passes its own route, field and dialog test id.
Fails (exit code 1) when:

  forward   Forward with a change does not ask, or the address moves; Stay loses the change or the address; the
            question's yes does not go forward
  back      the same for Back
  clean     Back with no change asks, or does not go back
  link      a link of the bars leaves with no question from the browser (beforeunload), or dismissing it loses the change
  key       a "g" shortcut leaves with no question from the browser
  reload    a reload gets no question from the browser

--shot saves the page with the Back question open (1366x768, dark). Run it against the demo preview only.
"""
import argparse
import sys

from playwright.sync_api import sync_playwright

from signin import sign_in

OPEN = "t => !!document.querySelector(`[data-testid=${t}][data-open=true]`)"
PATH = "p => location.pathname === p"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--url", default="http://127.0.0.1:8090")
    ap.add_argument("--route", default="/scenarios")
    ap.add_argument("--field", default="[data-testid=scenario-prompt]")
    ap.add_argument("--dialog", default="scenario-leave-dialog")
    ap.add_argument("--before", default="/models", help="a page to come from")
    ap.add_argument("--after", default="/evaluate", help="a page to go on to")
    ap.add_argument("--link", default="[data-testid=goal-serve]", help="a link of the bars that leaves the page")
    ap.add_argument("--shot")
    a = ap.parse_args()
    base = a.url.rstrip("/")
    problems = []
    asked = []  # the browser's own questions (beforeunload), each dismissed: the page stays

    def check(name, ok, what):
        print(f"  {'ok  ' if ok else 'FAIL'} {name}: {what}")
        if not ok:
            problems.append(f"{name}: {what}")

    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page(viewport={"width": 1366, "height": 768}, color_scheme="dark")
        sign_in(page.context, base)
        page.on("dialog", lambda d: (asked.append(d.type), d.dismiss()))

        def at(path, timeout=10000):
            try:
                page.wait_for_function(PATH, arg=path, timeout=timeout)
                return True
            except Exception:
                return False

        def go(path):  # an enhanced navigation, as a link of the console makes one
            page.evaluate("u => Blazor.navigateTo(u)", base + path)
            at(path)
            page.wait_for_selector("[data-leave-guard]" if path == a.route else "main", state="attached")

        def dirty():
            field = page.locator(a.field)
            for _ in range(10):  # the circuit may still be starting: type until the page says it has a change
                field.fill((field.input_value() or "").removesuffix(" (edited)") + " (edited)")
                try:
                    page.wait_for_selector('[data-leave-guard="dirty"]', state="attached", timeout=1500)
                    return
                except Exception:
                    page.wait_for_timeout(500)
            raise SystemExit("the page never said it had a change: is the field right, and does it mount LeaveGuard?")

        def question(timeout=5000):
            try:
                page.wait_for_function(OPEN, arg=a.dialog, timeout=timeout)
                return True
            except Exception:
                return False

        def answer(button):
            page.click(f"[data-testid={a.dialog}-{button}]")
            page.wait_for_function(f"!({OPEN})(`{a.dialog}`)", timeout=5000)
            page.wait_for_timeout(600)  # a step that wrongly went on would show by now

        def press(button):  # the browser's own Back or Forward (as its button; a script's history.back() is not the same)
            try:
                (page.go_back if button == "back" else page.go_forward)(timeout=2500, wait_until="commit")
            except Exception:
                pass  # a held step never commits

        def kept():
            return page.evaluate(PATH, a.route) and page.locator(a.field).input_value().endswith(" (edited)") \
                and page.locator('[data-leave-guard="dirty"]').count() == 1

        page.goto(base + a.before)
        page.wait_for_load_state("networkidle")
        go(a.route)
        go(a.after)
        press("back")
        check("setup", at(a.route), f"Back from {a.after} returns to {a.route} with no change")

        print("forward")
        dirty()
        press("forward")
        check("forward", question(), "Forward with a change asks the page's question")
        check("forward", page.evaluate(PATH, a.route), "the address is the page's own while it asks")
        answer("cancel")
        check("forward", kept(), "Stay keeps the change and the address")
        press("forward")
        check("forward", question(), "Forward asks again")
        answer("confirm")
        check("forward", at(a.after), f"the yes goes forward to {a.after}")

        print("back")
        press("back")
        check("back", at(a.route), f"Back from {a.after} (no guard there) returns to {a.route}")
        page.wait_for_selector("[data-leave-guard]", state="attached")
        dirty()
        press("back")
        check("back", question(), "Back with a change asks the page's question")
        check("back", page.evaluate(PATH, a.route), "the address is the page's own while it asks")
        if a.shot:
            page.wait_for_timeout(400)
            page.screenshot(path=a.shot)
        answer("cancel")
        check("back", kept(), "Stay keeps the change and the address")
        press("back")
        check("back", question(), "Back asks again")
        answer("confirm")
        check("back", at(a.before), f"the yes goes back to {a.before}")

        print("clean")
        press("forward")
        check("clean", at(a.route), f"Forward from {a.before} returns to {a.route}")
        page.wait_for_selector("[data-leave-guard]", state="attached")
        page.wait_for_timeout(800)
        press("back")
        check("clean", at(a.before, 5000) and not page.evaluate(OPEN, a.dialog), "Back with no change goes back at once, with no question")

        print("link, key, reload")
        press("forward")
        at(a.route)
        page.wait_for_selector("[data-leave-guard]", state="attached")
        dirty()
        before = len(asked)
        page.click(a.link, no_wait_after=True)
        page.wait_for_timeout(1500)
        check("link", len(asked) > before and "beforeunload" in asked[before:], "a link of the bars gets the browser's question")
        check("link", kept(), "dismissing it keeps the change and the address")

        before = len(asked)
        page.locator("main h1").first.click()  # out of the field: a key typed in a field is text
        page.keyboard.press("g")
        page.keyboard.press("m")
        page.wait_for_timeout(1500)
        check("key", len(asked) > before and "beforeunload" in asked[before:], "\"g m\" gets the browser's question")
        check("key", kept(), "dismissing it keeps the change and the address")

        before = len(asked)
        page.evaluate("setTimeout(() => location.reload(), 0)")
        page.wait_for_timeout(1500)
        check("reload", len(asked) > before and "beforeunload" in asked[before:], "a reload gets the browser's question")
        check("reload", kept(), "dismissing it keeps the change and the address")
        browser.close()

    print(f"{len(problems)} problem(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
