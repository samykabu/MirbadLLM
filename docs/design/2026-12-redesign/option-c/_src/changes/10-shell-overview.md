## 1. Shell, Overview, system messages, sign-in, profile and error pages

Items 1 to 13 and 71, 72 and 74 of option B's `changes.md` are kept; each is named where it applies. Paths are
relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or `Program.cs`
(`src/MirbadLLM.Web/Program.cs`).

### The shell

1. **The menu is five goals in the top bar with the goal's pages in a second bar** (B 1). The side rail and its
   drawer go (Layout/MainLayout.razor:68-127). Both bars stay at the top of every page. Under 640 px the goals are
   a second row of the top bar with their names and counts, so Operate is on it (SH-08); today the phone bar has
   Overview, Models, Playground and Menu (:143-148). From 640 to 1,000 px the goals show as icons with counts
   and keep their names for screen readers.
2. **One count says what needs the operator, and it opens the list** (B 3, SH-03, SH-05). Today the number is a
   `<details>` menu of models and nodes (Layout/StatusReadout.razor:116-130), the rail badge on Overview shows
   the same number or the fleet tok/s (Layout/RailCounts.razor:6-16), and a node problem is a separate chip
   (Layout/StatusReadout.razor:35-48). In C the Activity button carries the count and opens a panel that names
   each item with its cause and its button. The node chips fold into that count and into the Operate count.
3. **The count covers more than models and nodes.** Today a node waiting for approval and a job that needs
   recovery are not counted, and a model that is Starting is (Ui/AttentionItems.cs:16-34). In C the pending node
   and the job are counted, and a model that is only Starting is listed under Running. For the sample fleet the
   product would say 3; C says 4.
4. **Ready is counted one way** (D-16). The status bar counts models that have a KPI reading
   (Layout/StatusReadout.razor:160) and the rail counts models in the Ready state (Layout/RailCounts.razor:50).
   C uses the Ready state in the top bar, on Overview and on Models.
5. **Every status chip is a link and says what to do** (SH-06, SH-10, SH-11, D-14, D-15). "Admin login is off"
   opens Admin profile; today it is text with a tooltip (Layout/MainLayout.razor:30-33). "/v1 open" follows the
   live key count; today it is computed once (:209-216). The paused chip opens the job, and Restore for a
   restore; today a restore builds `models//benchmark` (Layout/StatusReadout.razor:81-87).
6. **Tour, shortcuts and What's new have one entry point, the Help menu** (SH-07). Today the tour and the
   shortcuts each have a status bar button and a rail foot button (Layout/MainLayout.razor:46-53, :114-124).
   The version card of the rail foot becomes "What's new in v1.0.0" and Releases in the same menu.
7. **The account has a label.** The person icon (Layout/MainLayout.razor:59) becomes a button that reads "admin"
   from 1,360 px and is named "Account: admin" at every width. Its menu holds Admin profile and Sign out (AC-13).
8. **Find opens with Ctrl K, and with `/` on a page that has no filter** (B 2). Where a page has a filter, `/`
   keeps its present meaning and focuses it (Layout/MainLayout.razor:151-192).
9. **Shortcuts: two keys move, four are new** (B 8, SH-15). `a` and `n` are listed under Anywhere because they
   work on every page (wwwroot/js/shell.js:760-762). New: `g o` for Overview (`g d` still works), `g e` for
   Evaluate, Ctrl K, and `.` for Activity. `n` asks first when a chat is open.
10. **The tour does not start by itself and never covers a banner** (SH-01, SH-02). Today it opens 900 ms after
    the first visit to `/` (wwwroot/js/tour.js:316-320). In C it starts from Help or from the first-run card on
    Overview, waits while a banner needs action, and its nine steps follow the five goals.
11. **The top bar gives up content before it scrolls.** The fleet readouts leave the bar under 1,240 px, the
    search label under 1,760 px, the goal names under 1,000 px. The same figures are the first tiles of Overview.

### System messages

12. **The recovery banner has a button to Restore and its own styles** (SH-14, D-13). Today it names the Restore
    tab without a link and borrows the takeover banner's classes (Layout/RecoveryBanner.razor:9-13, :19). The
    notice that stays on every page, "the option is still set", becomes a status line; today both are alerts.
13. **Stop in the pause banner asks first and shows a refusal** (B 5). Today it cancels at once
    (Layout/MaintenanceBanner.razor:51-55, :135-141). The restore notice gets a button to Restore, where a
    restore is stopped.
14. **What's new holds six lines in total** (SH-12). Today the limit of six applies to each group
    (Layout/WhatsNew.razor:17). Help reopens the notice after Got it.
15. **Every dead end of the reconnect dialog offers Reload page.** Today two messages say "Retry, or reload the
    page" and offer only Retry or Resume (Layout/ReconnectModal.razor:17-43). The countdown state gets Try now.
16. **The page error bar has a second way out.** Reload and Dismiss today (Layout/MainLayout.razor:198-203);
    C adds Overview, and Dismiss says the page still needs a reload.
17. **The takeover dialog prints the real folder** (B 6) in place of the literal `{DataPath}/takeover`
    (Layout/TakeoverBanner.razor:168-170).

### Overview

18. **Each request figure says what it counts, and each shows once** (B 10, FL-02). The tile "Failed requests"
    counts the selected window; today the tile is the router's count since the master started
    (Pages/Dashboard.razor:454-458). That figure moves to Fleet totals, next to "Served since 3 Nov". The
    Leaderboard column says "since start". Error budget shows in Service level only; today it is also in Fleet
    today (Widgets/FleetStatsPanel.razor:24-26).
19. **"Fleet today" is called Fleet totals** (B 10), because only Tokens is of today
    (Widgets/FleetStatsPanel.razor:6-16). The card says it never follows the scope.
20. **Availability says what it divides by.** The bar reads "Ready of not Stopped: 3 / 5"
    (Pages/Dashboard.razor:775, :881).
21. **The node scope is one control, and everything follows it** (FL-20). A segmented control replaces the row of
    cards (Widgets/NodeScopeRail.razor:9-35) and includes the node that waits for approval. The KPI strip, Needs
    you, the Leaderboard, Signal, Nodes and Service level follow it; today "Ready of N models" stays fleet-wide
    (Pages/Dashboard.razor:187, :210).
22. **What needs the operator is a card on the page.** It is the same list as the Activity panel, scoped with the
    page, each item with its button.
23. **Models that are not running are always listed, each with its action** (FL-04). Today they are behind a fold
    with no link and no action (Widgets/ModelTable.razor:98-127). Failed has Fix, Starting has Logs, Stopped has
    Start, which shows the fit check first.
    Revised by the owner on 24 Dec 2026 (phase 9, Overview V3): failed, starting, paused and start-blocked rows
    are always shown; the ordinary stopped models sit in a closed, counted section ("10 stopped · 9 start on
    request · Show") at the end of the Models card, opened with one action, each row keeping its link, Start and
    the fit check. The owner said yes to this form of FL-04.
24. **The readout is a side panel opened by a button** (FL-05, B 9). The "Select a model" panel goes
    (Pages/Dashboard.razor:1339-1351). The note that says why a Ready model has no metrics stays until the panel
    is closed; today the next refresh closes it (:856-859).
25. **The Leaderboard is sorted with a select in the card head.** Today each column header is a sort button
    (Widgets/ModelTable.razor:24-25). The keys are the same.
26. **A node row names its models' failures** (FL-22): "1 Ready of 2 · 1 failed", with a link. Today the row
    counts "stopped models" as all minus Ready (Pages/Dashboard.razor:210).
27. **A node's history opens in the Nodes card when the node is scoped.** Today it is a collapsed section under
    the node panels (Pages/Dashboard.razor:1562-1617).
28. **An empty fleet leads with the next step** (FL-03). Today the tiles, Signal and Fleet today render first
    (Pages/Dashboard.razor:76-166).
29. **A failed reading keeps the last one and offers Read again** (B 12). The notice names what was not read and
    the stamp gives the age. Today the callout shows the exception and there is no retry
    (Pages/Dashboard.razor:38-44).
30. **The time window stays visible without history, switched off** (B 11), and the notice says why
    (Pages/Dashboard.razor:18).
31. **The "model added" notice can be dismissed** (B 13; Pages/Dashboard.razor:54-67).
32. **The streak chips fold into figures that already exist.** "Zero-error streak" is the note of Service level,
    crash-free is in Fleet totals, Ready is the first tile (Pages/Dashboard.razor:887-902).

### Sign in, Admin profile, Error, Not found

33. **Sign in has one state per cause** (B 71, AC-12): wrong password under the field; too many tries with the
    time left; an expired form with Reload; signed out, with the address you return to; password changed. During
    the pause and with a stale form the button is off and says why. Today the rate limit answers with a text page
    and an expired form reads as a wrong password (Program.cs:159-171, :286-289).
34. **"Forgot the password?" is on Sign in.** Today the steps are only on Admin profile
    (Pages/Profile.razor:23).
35. **Admin profile prints each refusal on its field** (B 71, AC-13): wrong current password, too short, same as
    the current one, no match. The match is checked before anything is sent. The rate limit and an expired form
    show on the page; today they are a bare 429 and 400 (Program.cs:319, :326).
36. **Changing the password asks first**, because it ends every session
    (src/MirbadLLM.Web/SessionCookieValidation.cs:40). Sign in then says the password was changed.
37. **Admin profile says what the account is.** One account, what it is needed for, how it appears in the audit
    log (Program.cs:301-305), the limit on tries. It has a Sign out button.
38. **The Error page has ways out** (B 72, SH-13): Reload, Overview, Activity, Back, the object of the failed
    address and Find, and the request ID with Copy. Today it has no button or link (Pages/Error.razor:6-16).
39. **Not found shows the address, the closest names and the old addresses that still work** (B 74, OP-10). Both
    pages say Overview (B 7).
