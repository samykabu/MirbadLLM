## 1. Shell, Overview, system messages, sign-in, profile and error pages

Read to the end for this area: every file in `Layout/`, `Pages/Dashboard.razor`, `Pages/Monitoring.razor`,
`Pages/Login.razor`, `Pages/Profile.razor`, `Pages/Error.razor`, `Pages/NotFound.razor`,
`Widgets/FleetStatsPanel.razor`, `Widgets/ServiceLevelPanel.razor`, `Widgets/ModelTable.razor`,
`Ui/AttentionItems.cs`, `wwwroot/js/tour.js`, and the login, profile and rate-limit code in
`src/MirbadLLM.Web/Program.cs`, `AdminCredential.cs` and `SessionCookieValidation.cs`. `Widgets/SignalChart.razor`,
`Widgets/NodeScopeRail.razor`, `Ui/NodeGroup.razor` and `wwwroot/js/shell.js` were read for their markup and
messages only. Paths below are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or
`Program.cs` (which is `src/MirbadLLM.Web/Program.cs`).

### Option B shows it wrongly

1. **B's Availability reads 3 of 6. The product divides by the models that should run.** A Stopped model is left
   out: the denominator counts Ready, Starting and Failed (Pages/Dashboard.razor:775, :881). For the sample fleet
   that is 3 of 5. C shows "3 / 5" and labels the bar "Ready of not Stopped" (`overview.html`).
2. **B says the TTFT tile covers all Ready models.** It is the p95 of the slowest Ready model
   (Pages/Dashboard.razor:86). C's tile names that model.
3. **B's reset steps for a forgotten password do not work once the password was changed in the console.** B says a
   new `MirbadLLM__AdminPassword` replaces a password changed on the page. The code checks the saved hash file
   first and ignores the setting while the file exists (src/MirbadLLM.Web/AdminCredential.cs:18-21). The product's
   own steps say to delete `admin-password.hash` (Pages/Profile.razor:23). C lists four steps, with the file
   (`profile.html`, `login.html#lg-reset`).
4. **B's sign-in error says the pause comes "after several wrong tries".** The limiter counts every try, right or
   wrong, 5 a minute per address, and shares the count with the password checks on the Services page
   (Program.cs:170-171, :312, :326). C says "5 tries within a minute" and says the count is shared.
5. **B's Error page says the fleet is not affected and jobs keep running.** The page knows only the request ID
   (Pages/Error.razor:11-14, :25-26). C does not make that claim (`error.html`).
6. **B leaves out four things the Overview has today.** The three Next links (Pages/Dashboard.razor:229-236), the
   "No requests" traffic tile with its reason (:91-98, :444-446), the "monitoring isn't running" state (:46-52) and
   the All models link in the header (:33). All four are in C (`overview.html`, states "No traffic" and "No
   history").

### The review or the map names one place, the code has more

7. **AC-12 names one message for two causes. There are three causes and two different answers.** A wrong password
   and an expired form token both redirect to the page with the same message (Program.cs:286-289, :298). The rate
   limit never reaches the page: it answers with a text-only page, "Too many attempts. Try again in a minute."
   (Program.cs:159-171). So the sentence "or too many attempts" on the page (Pages/Login.razor:21) describes a
   case the page is never shown for. C has one state per cause (`login.html`).
8. **AC-13 names one merged error on Profile. The endpoint has four more outcomes with no message.** A new
   password equal to the current one is refused (src/MirbadLLM.Web/AdminCredential.cs:36) and shows the same
   paragraph, which does not mention it (Pages/Profile.razor:14). An expired token returns a bare 400
   (Program.cs:319), the rate limit a bare 429 (:326), and success redirects to Sign in with no message (:325).
   C shows each (`profile.html`, `login.html` state "Password changed").
9. **FL-02 names two request figures. The page has three failure figures.** The KPI tile "Error rate" is the
   router's count since the master started (Pages/Dashboard.razor:454-458). The Signal fact "Errors" is the share
   in the window (:1019, :1048-1050). The Leaderboard column is per model since start
   (Widgets/ModelTable.razor:77-91). C keeps one of each kind and labels it: the tile counts the window, Fleet
   totals hold the since-start figure, the Leaderboard column says "since start".
10. **SH-05 and D-16 are about the attention count. Its definition is narrower than the pages suggest.** It counts
    models that are Failed, Starting, Stopping, stalled or slow, and nodes that are not Online or are draining. A
    node waiting for approval, a revoked node and every job are left out (Ui/AttentionItems.cs:16-34). A fleet
    whose only problem is a node waiting for approval reads 0.

### Not in the map

11. **The tour starts by itself.** On the first visit to `/` it opens after 900 ms (wwwroot/js/tour.js:316-320).
    The map lists only the buttons.
12. **The forgotten-password steps are behind the sign-in.** They exist only on Admin profile
    (Pages/Profile.razor:23), which needs a session. C repeats them on Sign in (`login.html#lg-reset`).
13. **A password change ends every session.** The cookie carries a stamp of the saved password and is rejected
    when the stamp no longer matches (src/MirbadLLM.Web/SessionCookieValidation.cs:40; Program.cs:306). The button
    says "and sign out" but nothing says other browsers are signed out too.
14. **The admin appears in the audit log as `admin:` plus a hash of the session id** (Program.cs:301-305). No page
    tells the admin this name. C prints it on Admin profile.
15. **What's new shows nothing when the browser cannot store its marker, and nothing on a first visit**
    (Layout/WhatsNew.razor:49-62). C's page says both (`system-states.html#whatsnew`).
16. **Both recovery notices are announced as alerts** (Layout/RecoveryBanner.razor:9, :19). The second one, "the
    option is still set", stays on every page, so a screen reader hears it on every page. C makes it a status
    line.
17. **The node chips exist only with several nodes.** "N nodes not serving" and "N nodes degraded" are inside the
    multi-node branch (Layout/StatusReadout.razor:9, :35-48); a single node shows Free and GPU instead (:51-80).
18. **The shortcuts dialog has a note** that the keys work anywhere except while typing in a field
    (Layout/MainLayout.razor:159).
19. **A node's "stopped models" count includes failed ones.** It is the model count minus the Ready count
    (Pages/Dashboard.razor:210). C names failed, starting and stopped apart on each node row.
20. **The Overview one-time tip explains the dash**: "a '—' means the node does not report that value"
    (wwwroot/js/tour.js:72). C writes "not reported" in the cell.

### Not verified

- The Signal help says the samples are 2 seconds apart (Pages/Dashboard.razor:271-275) while the lead of the same
  card says "last 5 s" from the bucket size (:123, :312). Which one the running product shows was not checked;
  the application was not started.
- Whether the KPI strip keeps live values when monitoring is not running. C's "No history" state keeps the tiles
  and empties Signal and the Leaderboard, following the message at Pages/Dashboard.razor:46-52.
- The figures C adds to the sample fleet for this page (42 req/min, TTFT 0.88 s, 6 of 630 failed, 133,823 routed,
  1.84 M served, node temperatures and power) are made up to be consistent with the other screens. They come from
  no running system.
- The sample is not consistent about versions: the Help menu and What's new say v1.0.0, and the Activity item for
  node-b says the master is 0.9.4. Both texts come from the shared shell and the other areas' screens and were
  left as they are.
