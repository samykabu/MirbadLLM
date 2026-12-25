"""Signs the checks in to the demo (deploy/demo/demo.sh): the users admin, operator and viewer, one per role.

Every check runs as the demo's Admin. Set UI_USER to run one as another user:

  UI_USER=viewer python tools/ui-check/check.py

The password is the demo's and public. Never point a check at a real console.
"""
import os

USER = os.environ.get("UI_USER", "admin")
PASSWORD = "demo-password"
# Pages for a visitor who is not signed in; a session would be sent on from Sign in.
SIGNED_OUT = ("/login", "/forgot-password", "/set-password", "/first-admin")

_cookies = {}


def signed_out(route):
    return route.split("?")[0] in SIGNED_OUT


def sign_in(ctx, url, user=None):
    """Gives a browser context the session of the user: one sign-in per run, because the product allows few a minute."""
    user = user or USER
    if (url, user) not in _cookies:
        own = ctx.browser.new_context()
        page = own.new_page()
        page.goto(url + "/login")
        page.fill("input[name=username]", user)
        page.fill("input[name=password]", PASSWORD)
        page.click("form[action$='login/submit'] button[type=submit]")
        page.wait_for_url(lambda u: "/login" not in u)
        _cookies[url, user] = own.cookies()
        own.close()
    ctx.add_cookies(_cookies[url, user])


def session_for(ctx, url, route):
    """The session a route is looked at with: none on the pages of a visitor, else the user's."""
    if signed_out(route):
        ctx.clear_cookies()
    else:
        sign_in(ctx, url)
