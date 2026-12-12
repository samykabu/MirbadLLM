# UI checks for the option C build

These scripts open the running console in a browser and check what the redesign promised: no page wider than its
window, cards of a row on one line, no clipped figure, no button without behaviour, no disabled control without a
visible reason, and enough contrast. They are the checks the design passed
(`docs/design/2026-12-redesign/option-c/_work/check.py`), changed to read a URL and the product's `c-` class names.

They run against the demo image: a master and two fake nodes in one container, no GPU, no password. They never
need the live console and must not be pointed at it, because `check.py` presses tabs, switches and dialog buttons.

## What you need

- Docker, for the preview.
- Python 3 with Playwright (`pip install playwright`, then `playwright install chromium`). Pillow is optional;
  `oldpages.py` uses it for the pixel figure.

## Start the preview

    tools/ui-check/preview.sh          # Git Bash, Linux, macOS
    tools/ui-check/preview.ps1         # PowerShell

Either one builds the demo image from the current checkout, stops a MirbadLLM preview that already holds the port,
starts the new one on `http://127.0.0.1:8090` and waits until it is healthy. The build takes about 80 seconds on the
development PC. `--stop` (`-Stop`) stops it. A container on the port that is not a MirbadLLM preview is left
running and the script stops with a message; set `PORT` (`-Port`) to use another port.

The demo has no admin password, so Sign in, Admin profile's password form and Sign out cannot be used in it. To see
them, start the image that `preview.sh` built with admin login on:

    tools/ui-check/preview-signin.sh   # same PORT, NAME and IMAGE as preview.sh; prints the password

It seeds the fake fleet as usual, then restarts the master with `MirbadLLM__AdminPassword` set. Run `check.py` and
`contrast.py` against the ordinary preview: with login on they are sent to Sign in.

## Run the checks

    python tools/ui-check/check.py        # layout, clipping, dead controls, script errors
    python tools/ui-check/contrast.py     # text contrast, both themes

Both read `routes.json`. A route under `rebuilt` is checked in full and a finding fails the run (exit code 1). A
route under `others` is a page a later phase rebuilds: it is only counted, for information, and never fails the
run. When a phase rebuilds a page it moves the route from `others` to `rebuilt` in the same pull request.

`check.py` opens each rebuilt route at 400, 1366 and 1920 px, dark and light. At 1366 and 400 px it also presses
every tab and segmented switch and checks each state, and at 1366 px it opens every dialog. It finds a dialog
through its opener: a control that opens a dialog or a drawer carries `aria-haspopup="dialog"`. The line it prints
for a route says how many states it pressed and how many dialogs it opened, so a page with a switch the script
could not see shows as a low count.

Useful options: `--only dev/kit,models` checks just those routes as rebuilt; `--no-others` skips the count of the
other pages (the full run took 1 min 18 s on the development PC, with one rebuilt route); `--shots <dir>` saves
screenshots; `--url` points at another port. Write a route without its leading slash in Git Bash, which rewrites
an argument that starts with one into a file path.

A control counts as alive when the page gives it behaviour: a Blazor click handler, a popover target, a submit
button inside a form, or one of the hooks of `wwwroot/js/shell.js`. The handler test reads a property Blazor keeps
on the element (`_blazorEvents_*`). That is an internal detail of the framework: if a framework update renames it,
every button will read as dead and `blazorClick` in `check.py` is the one place to change.

## The shell's keys

    python tools/ui-check/keys.py --url http://127.0.0.1:8090

`keys.py` drives the shell with the keyboard: the Activity panel, Find, every key of the shortcuts list, the tour and
what `shell.js` did before the redesign that the pages still need (theme, skip link, row menus, stamps). It is the
check of `wwwroot/js/shell.js` and `wwwroot/js/tour.js`, which no unit test can run. It reads the shortcuts list from
the page and fails when a listed key has no check or does not do what the list says, so the list, the script and
this check stay one. `--tour-steps N` says how many of the nine tour steps the build can show (a step whose element
is not on the page is skipped); `--shots <dir>` saves each layer at 400, 1366 and 1920 px in both themes. It sends
one chat message to a demo model, so run it against the preview only.

## Two more tools

    python tools/ui-check/measure.py                  # the built sample against the design
    python tools/ui-check/oldpages.py capture <dir>   # before a change, and again after it
    python tools/ui-check/oldpages.py compare <before> <after>

`measure.py` compares a built route with a design page (by default `/dev/kit` with `serve.html`) at 1366 and
1920 px in both themes: box, type and spacing of about 150 parts, matched by class name. Use it when a phase's
screen should have the design's measurements; `--route` and `--design` choose another pair, and the `PARTS` list
at the top says which selectors are compared.

`oldpages.py` proves that a page nobody rebuilt still looks the same. It records, for five pages at 1366 px dark,
a screenshot and every element's computed styles, and compares two recordings. Styles and structure must be
equal. Positions and pixels are reported and do not fail, because the demo's figures change every few seconds and
a longer number moves its neighbours.

`oldpages.py capture <dir> --root .page` records only the page body, keyed from that element. Use it when the change
is the frame around the page (phase 1): the bodies must keep their classes and styles, while their place and width
change.

    python tools/ui-check/shellwidth.py                                    # the top bar, every 10 px from 360 to 1920
    python tools/ui-check/shellwidth.py --routes all --widths 400,1366,1920 --no-stress

`shellwidth.py` checks that the top bar gives up content before it scrolls: at every width nothing in the bar is cut
or wraps, the five goals are on screen with a name, and the document is not wider than the window. It measures each
width twice, as the page is and "stressed" with what a busy fleet adds (counts, a third chip, the Activity words),
and prints the widths at which the bar changes what it shows. With `--routes all --widths ...` it is the check that
no route is wider than its window because of the shell; a "wide" line says whether the widest element is in the
shell or in the page.

`prefix.py html <fragment>` turns a design fragment (`_src/pages/<name>.html`) into markup with the product's
class names and `<Icon>` tags, as a starting point for a screen. `prefix.py css` documents how `wwwroot/c.css` was
first produced; the product file is the source of truth now.

## Limits

- The demo has two nodes and four fake models, all Ready, and no jobs. States it cannot show (a failed model, a
  pending node, a job to recover) are covered by unit tests, not by these scripts.
- `contrast.py` reads the default state of a page only, and does not measure text over gradients, images or charts.
- `check.py` presses the switches of a page's first state and, one level down, the switches that only appear after
  a press. A state three presses deep is not visited.
