# Phase 1, package D: Sign in and the rest

Branch `redesign/c-phase1-auth`, cut from the spine at 3c41c5a, with `origin/redesign/c-phase1` (104a4f9, the
frame) merged in at d8caa6c. Files: `Components/Pages/Login.razor`, `Profile.razor`, `Error.razor`,
`NotFound.razor` and their `.razor.css`, `ProfilePasswordChange.razor`, `ResetPasswordSteps.razor`,
`Components/Ui/Closest.cs`, `SignInPages.cs`, `wwwroot/js/auth.js`, the login, logout and password endpoints and
the rate limiter's refusal in `Program.cs`, the tests `Auth/SignInPagesTests.cs` and `Web/AuthPagesTests.cs`, and
`tools/ui-check/preview-signin.sh`.

**Lead's note at the merge.** `tools/ui-check/preview-signin.sh` is removed: `DEMO_STATES=password
tools/ui-check/preview.sh` (package E, Bash and PowerShell) starts the same preview, and its password is `demo`.
Where these notes name the script, read that command.

## 1. State

Done in this branch: Sign in, Admin profile, Error and Not found as the design draws them, with every state of the
design's review aid. Each page has `<CPage>` at its root and `@attribute [RebuiltPage]`. Sign in has no shell;
Admin profile, Error and Not found sit in the frame's shell.

What sign-in protects is unchanged: 5 tries a minute per address (the same limiter for sign-in and the password
change), the antiforgery token on every form, the session cookie and its check on each request, the end of every
session when the password changes, and the audit name `admin:` plus 12 hex characters. Each of these has a test
(section 4).

Last full run of `dotnet test tests/MirbadLLM.UnitTests`, on the merged tree at 31792ef: 6,062 tests, 0 failed, 6,049
passed, 13 skipped. The build of the test project has 0 warnings and 0 errors.

Seen in a browser on the merged tree, port 8094: the four pages at 400, 1366 and 1920 px, dark and light, by
keyboard; the whole signed-in flow on a container started with a throwaway admin password
(`tools/ui-check/preview-signin.sh`). `check.py` and `contrast.py` results are in section 5.

By test only, because the demo cannot produce them: Error for a request that really failed (the demo runs in
Development, where the framework shows its own error page), Error without a request ID, Not found when the fleet
cannot be read, the server's refusal of a new password equal to the current one (the browser check stops it
first), and the old password being refused after a change.

## 2. Earlier work

None. This package started from the spine; there was no unfinished work to keep or change.

## 3. Decisions, and where this differs from the design

### How a refusal becomes a state of the page

A refused form redirects to its page with one word in the address: `/login?state=wrong|limit|expired|out|changed`
and `/profile?state=wrong|length|nomatch|same|limit|expired`. Two more values may ride along: `until` (Unix
seconds, when the pause ends) and `returnUrl`. Nothing secret is in the address: no password, no token, no count
of characters.

- **One answer for a wrong password.** Any wrong password gets `state=wrong` and the same page, however close it
  was.
- **Only local addresses.** `returnUrl` is kept only if `LocalAddress.Is` accepts it: it starts with `/`, its
  second character is not `/` or `\`, and it has no control character. Anything else is dropped and sign-in lands
  on Overview. The printed address is escaped and cut at 120 characters.
- **Sign out reads the Referer.** The frame's Sign out form has no fields, so `/logout` takes the page to return
  to from the Referer, and only when the Referer is this host. Otherwise Sign in shows "You are signed out"
  with no address.
- **The pause.** The limiter's refusal redirects the two password forms to their page's paused state; every
  other rejected request keeps the plain 429 text. The paused Sign in page itself answers 429. `until` in the
  address is trusted only up to 60 s from now, so a made-up link can show the notice for a minute at most. It
  pauses nobody, because only the limiter refuses a try.
- **The password change asks first.** The island `ProfilePasswordChange` holds the phase 0 `ActionButton` and
  `ConfirmDialog`. `auth.js` checks the three fields before the dialog opens (empty, length, match, same as
  current) and checks the match while typing. The server checks everything again and the passwords never pass
  through the island: confirming submits the plain form.

### Differences from the design

| Where | The design | This branch | Why |
|---|---|---|---|
| Admin profile and Sign in, Tries | "counted together for sign-in and the checks inside the console" (`missed.md` point 4 names the Services page) | "counted together for sign-in and password changes" | Only these two forms take from the limiter. Sensitive actions check the session (`AdminReauthenticator.Verify`), never the password. |
| Admin profile, Used for | "confirming Add node, Re-pair, Revoke, takeover and service changes" | These actions "work only in a signed-in session, so they are refused while admin login is off" | The code asks for a session, never for the password again. |
| Admin profile, Session | Ends on Sign out or a password change | Adds "or after 7 days without use" | The cookie's sliding expiry. |
| Admin profile, In the audit log | "admin: plus a short code" | Prints the session's real name, for example `admin:9e14c22bda74` | It is the text to search the audit log for. |
| Admin profile, too short | The notice counts the characters | The browser check counts them; the server's refusal says "Use 12 to 256 characters" | A count in the address would describe the password. |
| Admin profile, same as current | "Same as the current password" | "The same as the current password you entered" | The browser compares the two fields; only the server knows the real one. |
| Admin profile, login off | A button "What the top bar shows" | Left out | It opened the review aid's chip sample, which is no page of the product. |
| Sign in, pause | A fixed minute | Until the limiter's window ends, shown as at most 60 s | The limiter is a fixed window; the page prints the limiter's own wait. |
| Sign in, sent from a protected page | Not drawn | The plain form with the address to return to, under "You are signed out" | The visitor has no session; the line also says where sign-in leads. |
| Sign in, login off | Not drawn | No such state | With login off no page redirects to Sign in. |
| Error and Not found, head | Badge, then stamp | Stamp, then badge | `PageHeader`'s fixed order. |
| Error, stamp | "10 Dec 14:06" | "12 Dec 20:05 UTC" | The time is the master's, and it is what the log is searched by. |
| Error, Ways out foot | Under the list | At the bottom of the card | The shared card foot. |
| Error, request ID | A short connection id | The trace id the page printed before | It is the id already in the master's log. |
| Not found, a model address | `/models/coder-31b/overview` ends on Not found | Only an address no page answers ends there, for example `/models/fake-codr/zzz` | `/models/{id}/overview` is answered by the model page, which has its own "No model called" state. See section 5. |
| Not found, closest names | Two names | Only names that share more than half of their letter pairs with the address, three at most; a model is listed by its served name | A far name is noise. With nothing close the list is left out. |
| Not found, right foot | "a page that moved in this redesign" | "A bookmark to one of these opens the page's place today" | The product does not talk about the redesign. |
| `EmptyState` on Not found (cov row 135) | Named in the row | Not used | The design's fragment draws two cards, and the build follows the fragment. |

### Two things found on the way

- **A page shown in place of a 404 is sent as first rendered.** ASP.NET Core 10.0.16 does not wait for an async
  `OnInitializedAsync` there. Not found therefore reads the fleet in `OnInitialized` with a 2 s limit, marked
  `shortcut:` in the code. Any static part with async work shows its first render on a 404.
- **With admin login on, Sign in logs one script error.** `blazor.web.js` asks for `/_blazor/initializers`, gets
  the redirect to Sign in and fails to parse it. The page works without Blazor. Making that address anonymous is
  a decision about what is reachable without a session, so it is left for the lead.

## 4. Coverage

"Seen" means seen in a browser on port 8094, on the merged tree. Tests are in `SignInPagesTests` (S) and
`AuthPagesTests` (A).

### What the lead asked to be tested

| Point | Test |
|---|---|
| No hint how close a password was | S `AWrongPassword_GetsTheSameAnswer_HoweverCloseItWas` |
| No open redirect | S `OnlyAnAddressOfThisConsole_IsLocal`, `SignIn_NeverLeadsToAnotherSite_ThroughTheAddressToReturnTo`, `SignOut_KeepsNoAddress_FromAnotherSite_OrThatLeadsNowhereNew`; A `Error_GoesBackOnlyToAPageOfThisConsole` |
| No secret in a query string | S `ARefusedPasswordChange_SaysWhyOnItsField_AndChangesNothing`; A `ThePasswordChange_IsSentOnlyAfterTheConfirmation_AndTheServerNeverSeesThePasswords` |
| Rate limit | S `TooManyTries_PauseSignIn_WithTheTimeLeft_AndThePageTurnsItsButtonOff`, `TooManyPasswordChanges_PauseOnAdminProfile_AndShareTheLimitWithSignIn`, `OnlyTheTwoPasswordForms_GetAPage_EveryOtherRejectedRequestKeepsThePlain429`, `TheTimeLeft_IsNeverNegative_AndNeverLongerThanARealPause` |
| Antiforgery | S `AnExpiredSignInForm_IsItsOwnState_AndTheRightPasswordDoesNotSignIn`, `APasswordChange_NeedsASession_AndAFreshForm` |
| Session cookie, every session ends | S `AChangedPassword_EndsEverySession_AndSignInSaysItWasChanged`, `SignOut_EndsTheSession_AndSignInSaysSo_WithThePageToReturnTo` |
| Audit name | S `AdminProfile_SignedIn_HasTheForm_SignOut_AndTheNameTheAuditLogUses` |
| The printed address is text | S `SignIn_KeepsALocalAddressToReturnTo_AcrossAWrongPassword_AndPrintsItEscaped`; A `NotFound_InTheRealApp_Answers404_AndPrintsTheAddressAsText`, `Error_PrintsTheFailedAddressAsText_AndNeverLinksToAnotherSite` |

### `_src/cov/10-shell-overview.tsv`

| Row | State | How checked |
|---|---|---|
| 8 chip "Admin login is off" | met (the chip is the frame's) | Seen: the chip opens Admin profile, which says what to set |
| 13 account button | met (the frame's) | Seen: its menu holds "Admin profile and password" |
| 14 Sign out | met | Seen from the account menu and from the page head, by keyboard; both land on "You are signed out" with the address; `/api/models` answers 401 after |
| 40 pages outside the rail | met (the frame's) | Seen: Admin profile has its own second-bar entry |
| 48 Take over dialog | not this package | Not checked |
| 107 `/monitoring` | met | Seen: `/monitoring?node=demo-pc` opens `/?node=demo-pc`; Not found lists it with what it keeps |
| 108 Sign in without the shell | met | Seen at three widths, two themes |
| 109 password field, returnUrl | met | Seen: sign-in lands on the page first asked for |
| 110 one error for everything | met | Seen: wrong password under the field; pause and expired form each with a notice and the button off with its reason |
| 111 foot note on API clients | met | Seen |
| 112 rate limit text page | met | Seen: the paused state counts down from 60 s and reloads itself to the plain form |
| 113 expired form | met | Seen: its own notice with Reload; the password was not checked |
| 114 no message after Sign out or a change | met | Seen: both notices |
| 115 change password panel | met | Seen: three fields, the hint, the dialog before anything is sent |
| 116 one error paragraph | met | Seen: wrong current, too short and no match each on its field |
| 117 "Admin login is disabled" | met | Seen: a notice in place of the form, Sign out off with the reason |
| 118 reset steps | met | Seen: the card on Admin profile and the dialog behind the link on Sign in |
| 119 reached from the icon only | met | Seen: account menu, second bar, and Find lists "Account › Admin profile" |
| 120 same as current | met | The browser check seen; the server's refusal by test only |
| 121 bare 429 or 400 on Admin profile | met | Seen: both states on the page, the session kept |
| 122 a change ends every session | met | Seen with two browsers signed in: both answer 401 after the change |
| 123 audit name | met | Seen on the page; that it is the name in the audit log by test only |
| 124 Error: message and request ID | met | Seen with Copy (the clipboard holds the ID); without an ID by test only |
| 125 Error: no way out | met | Seen: Reload, Overview, Activity, Back, Find; the object's link by test only |
| 126 Not found: message | met | Seen: the address, the missing model named, the closest name |
| 127 Not found: buttons | met | Seen: Overview, All models, All nodes, Find |
| 128 `PageHeader` | met | Seen on the three pages with the shell; the badge follows the stamp |
| 129 `ConfirmDialog` | met | Seen: focus on Cancel, Esc returns it; what a refusal does is a row of the dialog's body |
| 135 `EmptyState` | partly | Not found is two cards, as the fragment draws it |

### Findings

| Row | State | How checked |
|---|---|---|
| SH-02 | met for Admin profile (the menu is the frame's) | Seen |
| SH-06 | met for Admin profile | Seen |
| SH-13 | met | Seen, the object's link by test only |
| OP-10 | met | Seen: both pages say Overview |
| AC-12 | met | Seen: all five states |
| AC-13 | met | Seen; the server's "same as current" by test only |
| XC-01 | met for Admin profile | Seen: "Account / Admin profile" at the right of the second bar |
| XC-02 | met for Not found | Seen: Open leads to the model's Overview |
| XC-09 | met | Seen: the shared card, field, dialog and date format on the four pages |

### `changes.md`, section 0 and items 33 to 39 of section 1

| Item | State | How checked |
|---|---|---|
| 0.1 one navigation | met for Admin profile (the frame's) | Seen: its entry in the second bar and "Account / Admin profile" |
| 0.2 one destination per link | met | Seen: a close model opens its Overview, a close node opens the node |
| 0.3 one confirmation rule | met | Seen: the password change asks first and names what ends |
| 0.4 the outcome where the user is | met | Seen: every refusal comes back to the page it was sent from |
| 0.5 a control that is off says why | met | Seen: Sign in and the change button during a pause and with an expired form, Sign out with login off; `check.py` finds no control without a reason |
| 0.6 one definition of each count | not this package | |
| 0.7 no sideways scrolling | met | Seen: 12 states at three widths in two themes, none scrolls sideways |
| 0.8 shared classes in the shared stylesheet | met | Each page's layout rules are in its own `.razor.css`; see section 5, point 8 |
| 33 one state per cause on Sign in | met | Seen: all five states, the button off with its reason in two |
| 34 "Forgot the password?" on Sign in | met | Seen: the dialog with the four steps |
| 35 each refusal on its field; the match checked first; pause and expired form on the page | met | Seen; the server's "same as current" by test only |
| 36 changing the password asks first; Sign in says it was changed | met | Seen |
| 37 what the account is; Sign out | met | Seen |
| 38 Error has ways out | met | Seen by its own address; a really failed request and the object's link by test only |
| 39 Not found: the address, closest names, old addresses; both pages say Overview | met | Seen for a model, a node, a page and a hostile address; "fleet not read" by test only |

### `missed.md`, section 1

| Point | State | How checked |
|---|---|---|
| 3 the reset steps name the hash file | met | Seen: four steps on both pages |
| 4 the pause counts every try | met, with other words | Seen: the sixth try was refused with the right password. The count is shared with password changes; see section 3 |
| 5 Error makes no claim about the fleet | met | Seen |
| 7 three causes on Sign in | met | Item 33 |
| 8 four more outcomes on Admin profile | met | Item 35 |
| 12 the steps are behind the sign-in | met | Item 34 |
| 13 other browsers are signed out too | met | Seen in the card head, the dialog and the This account card, and with two browsers |
| 14 the audit name | met | Seen on the page |

### Screenshots at 1366 dark, next to the design's

`login-1366.png`, `profile-1366.png`, `error-1366.png`, `not-found-1366.png` in this folder. Differences seen:

- All four: no review aid strip. The top bar is the frame's and shows the demo's counts and chips.
- Sign in: none, apart from the focus colour on the field.
- Admin profile: the four texts of the table above; the fields sit 2 to 4 px further apart.
- Error: taken at `/Error` itself, so the address is `/Error` and the model's row is missing; the badge follows
  the stamp; the stamp says UTC; the Ways out foot is at the card's bottom.
- Not found: the badge follows the address; one close name, since the demo has one; the foot text.

## 5. For the lead, when integrating

Files of other packages changed here, each as small as it could be:

| File | Change | Why |
|---|---|---|
| `Components/App.razor` | One `<script>` line for `js/auth.js` | The countdown, Copy and the form checks |
| `Components/Layout/EmptyLayout.razor` | `<main class="c-bare">` | `c.css` centres Sign in through this class |
| `Components/Layout/NavMap.cs` | `NavAlias` has an optional `Keeps`; `/monitoring` sets it | Not found prints what an old address keeps |
| `tools/ui-check/check.py` | `data-copy` added to the known hooks | The Copy button is not a dead button |
| `tools/ui-check/routes.json` | `/login`, `/profile`, `/not-found` are rebuilt; `/Error` added | |
| `tools/ui-check/README.md` | A paragraph on `preview-signin.sh` | |
| `tests/.../Auth/AuthFlowTests.cs`, `Web/HardeningTests.cs` | Four tests follow the new addresses | They asserted `?error=1` and the text 429 |
| `tests/.../Web/ShellMarkupTests.cs` (the frame's) | `SignIn_HasNoShell` looks for `main.c-bare`; `/profile` left the list of pages still in the old frame and has its own test, with the same checks of its place in the second bar | Both asserted the markup from before the rebuild and failed after the merge |

To know:

1. **The address contract** of `/login` and `/profile` is in section 3. `/logout` needs no field from the frame's
   form.
2. **`check.py --only login,profile,not-found,Error --no-others`**: `/login` is clean. The three pages with the
   shell each report one button with no behaviour, "What's new in v1.0.0". It belongs to the Help menu.
   `contrast.py`: 298 text nodes in two themes, 0 under the floor.
3. **A model or node address with a wrong name** is answered by that object's own page when the rest of the
   address is one of its tabs. Not found sees only addresses no page answers. If the design's Not found should
   also answer `/models/<wrong>/overview`, the model and node pages must hand over.
4. **The 404 first render** and the **`/_blazor/initializers` error** of section 3.
5. **`preview-signin.sh`** starts the demo image with an admin password:
   `PORT=… NAME=… IMAGE=… bash tools/ui-check/preview-signin.sh`. There is no PowerShell twin.
6. **A field in focus** shows it by its border colour (`c.css`, `.c-input:focus`), with no ring. Buttons and
   links have the ring.
7. **A stale comment.** `Program.cs`, above the limiter, still says the count is shared with the Services page's
   re-authentication. Nothing there takes from it. The comment is left as found.
8. **Rules wanted in `c.css`:** none is needed. Two would save copies: wrapping for a printed address
   (`.c-lg-address`, `.c-er-address`, `.c-nf-address` do the same) and `white-space: nowrap` on
   `[data-countdown]`.
