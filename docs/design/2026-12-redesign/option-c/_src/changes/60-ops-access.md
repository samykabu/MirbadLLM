## 7. Backups, restore, releases and Access

Items 58 to 65 (Backups) and 66 to 69 and 73 (Access) of option B's `changes.md` are kept; each is named where it
applies. Paths are relative to `src/MirbadLLM.Web/Components/` unless they start with `src/` or name a file
outside `Components/`.

### Backups

1. **Backups and Restore are two pages of Operate.** Today they are two tabs of one page (Pages/Backup.razor:28,
   query key `tab`). A file's Restore… opens the Restore page with that file chosen.
2. **The schedule can be edited on the page** (B 58): time, number of files kept, scheduled passphrase. Today
   they come from configuration and the page only prints them
   (`src/MirbadLLM.Orchestration/Recovery/BackupDocument.cs:8-31`; Pages/Backup.razor:82).
3. **Every backup file has Restore… and Delete…** (B 59, OP-05). Today a file can be downloaded and then uploaded
   again (Pages/Backup.razor:304-308). Delete asks first.
4. **A failed Back up now is caught and explained** (B 60). `RunNowAsync` has `try` and `finally` and no `catch`
   (Pages/Backup.razor:1274-1286). C prints what failed, what the newest good file is and what happens to the
   scheduled runs.
5. **Back up now says why it is off** (OP-01). Today it is disabled when the folder is not ready, with the cause
   further down in the Setup list (Pages/Backup.razor:40, :1553-1609).
6. **The destination is stated once** (OP-02), as the figure "Stored on". Today the path, the schedule sentence,
   the effective destination and the status badge say it in four places (Pages/Backup.razor:80-91).
7. **One primary button** (OP-03). Download a copy… is a plain button that opens its form as a dialog; today the
   form is a panel beside the files (Pages/Backup.razor:319-391). Its fields, strength meter and messages are
   unchanged.
8. **The SMB password is asked for only when it changes** (B 65). Today the hint says "Needed every time you
   save" (Pages/Backup.razor:167-169).
9. **Save destination, Disconnect and Download say why they are off** (needs the admin login, passphrases do not
   match). Today the admin-login hint is a separate paragraph (Pages/Backup.razor:217).
10. **Each Setup item links the setting on this page and its documentation page** (OP-07). Today the fix text
    names config keys and commands (Pages/Backup.razor:1553-1609).

### Restore

11. **Four steps on a step bar, each a button; going back keeps what was chosen** (B 62). Today the step list is
    static and Choose another file resets the file, the passphrase and every tick (Pages/Backup.razor:1636,
    :1787-1797). The steps are File, Preview, Choose, Run; the product's step 2 is split into what the file holds
    and what to restore.
12. **Step 1 lists the backup files on the controller** (OP-05); upload stays for a file from elsewhere. Today
    upload is the only source (Pages/Backup.razor:645-650).
13. **The passphrase is kept between previews and can be typed beside the API keys line** (B 61, OP-06). Today it
    is cleared after each preview and the message "enter the passphrase and preview again" sends the reader back
    to a form that has lost the file (Pages/Backup.razor:702, :1783, :1794).
14. **A restore can run with no model ticked** (OP-04, D-20). The button is off only when no model and no part is
    ticked, and says so. Today it counts models only (Pages/Backup.razor:1043-1047).
15. **Each option says what it does, and Cancel restore asks first** (B 63). Today the options are bare ticks and
    Cancel acts at once (Pages/Backup.razor:598, :964-1042).
16. **Fleet recovery and Install say why they are off** (B 64): the master is not in recovery mode, this master
    is not empty, the file has no CA (Pages/Backup.razor:495, :625, :629-642).
17. **The file-size limit is stated before the upload** (16 MiB,
    `src/MirbadLLM.Orchestration/Recovery/BackupService.cs:61`).
18. **A finished restore sums up the models by outcome and says what a cancel or a failure left in place.** Today
    the page prints the job's state, its notes and its error (Pages/Backup.razor:532-553). The words of the
    summary need the service's support; the sample text is made up.
19. **The token picker has "Add a token"** (B 73) beside it; C links to Tokens in the same tab. B opened the Add
    dialog in place; that needs the dialog on a second page and is left for the build.

### Releases

20. **The list is paged and the notes of one release are beside it** (OP-08). Today every release is a card on
    one timeline, grouped by UTC day (Pages/Releases.razor:32-70). Each row carries its merge date and time.
21. **Search, and a kind filter that stays in the address.** Search reads titles and note lines. Today there is
    no search and the filter is lost on reload (Pages/Releases.razor:24-29).
22. **A commit id of any length is printed safely** (OP-09, D-21): as it is when it has fewer than 7 characters,
    "no commit id" when it is missing, and Pull request is off with the reason when there is no link. Today
    `entry.Commit[..7]` throws on a shorter id (Pages/Releases.razor:54).
23. **The page says which agents run this version.** New on this page: a count and one line per node that is
    behind, with a link to the node and to the update on Nodes. The data is the agent version Nodes already
    shows.
24. **A build that is not in the notes is a state of its own** (review aid Build not in notes), next to the
    product's "No release notes in this build" (Pages/Releases.razor:12-19).

### Access: Connect

25. **The four Access pages are the sub-menu** (AC-11). The shared title, subtitle and tab row are gone
    (Ui/AccessHeader.razor:7-28); the active-key count moves to the head of API keys.
26. **Served models are one table with three groups and one row style** (AC-08). Every served name is a link and
    has Copy; today only Ready rows have Copy (Pages/Connect.razor:73) and only the other two lists link the
    name. The colour swatch (:64) is not drawn.
27. **The availability sentence follows the lists** (AC-07). "Nothing to call" appears only when no model is
    Ready and none starts on request (Pages/Connect.razor:52-56).
28. **An embedding model is called at `/v1/embeddings`** (D-04): its row names the path, the curl tab sends
    `input`, the VS Code entry lists chat models only, and Cline, Continue and Ollama say they need a chat model
    (Pages/Connect.razor:365-369; `VsCodeSnippet.cs`). The page needs the model's kind for this.
29. **"Model in the snippets" keeps its label and hint at every width** (AC-06; Pages/Connect.razor.css:91-95),
    and each option says chat or embeddings.
30. **A refused copy prints a message beside the button** (B 66). Today a failed copy does nothing
    (Pages/Connect.razor:404-417; Pages/McpSetup.razor:302-313; Pages/ApiKeys.razor:380-385).

### Access: API keys

31. **A new key stays on screen until "I have copied it" is ticked** (AC-01). Esc and a click outside do not
    close that view, and Done is off with the reason. Today both clear the key (Pages/ApiKeys.razor:109,
    :265-278).
32. **Active keys first; revoked keys under their own group row with the revoked date** (AC-02, B 68). Today the
    order is newest first and the two are mixed (Pages/ApiKeys.razor:283). The revoked date needs to be stored.
33. **Created and Last used are columns in UTC, labelled in the column head.** Today they are the server's local
    time without a zone (Pages/ApiKeys.razor:63, :73).
34. **Edit scopes says what the client loses, and Save scopes says why it is off** (B 68;
    Pages/ApiKeys.razor:168-179).
35. **Form errors sit under their field and Create key is off with the reason** (name taken, no scope). Today
    they appear after Create is pressed (Pages/ApiKeys.razor:292-301).
36. **A refused change names the key, the cause and the next step** (Pages/ApiKeys.razor:332-333, :370).

### Access: Tokens

37. **The table says where each token is used, and Delete lists what depends on it** (AC-04, B 67). Today the
    confirm text is the same for every token (Pages/Tokens.razor:110-113).
38. **A refused save keeps the name and the pasted value** (AC-03, D-22). Today the value is cleared after every
    attempt (Pages/Tokens.razor:208-211).
39. **A new token needs a value** (B 67). Today `Value` is not required (Pages/Tokens.razor:236).
40. **Focus returns to the row that was edited** (AC-05); after Add it lands on the new row. Today it goes to Add
    token (Pages/Tokens.razor:137-147).
41. **"Deleted meanwhile" offers Save as a new token** and keeps the form (Pages/Tokens.razor:194-199).
42. **Updated is in UTC, labelled in the column head.**

### Access: MCP

43. **Two parts, Setup and Tools, named in the page head and kept in the address.** Today the page is one column,
    5.2 windows long (Pages/McpSetup.razor:14-181).
44. **The environment variable is one snippet per shell** (AC-09, B 69), each with its own Copy; the shell is
    chosen once for Codex and Claude Code. Today bash and PowerShell lines share one block and one Copy
    (Pages/McpSetup.razor:187-193).
45. **The tools table has a search box, six filters, a pager and a Risk column** (AC-10): Read only, Changes
    state, Destructive, as icon and word. Today the 26 tools are one unpaged table and Destructive is a chip in
    the Scope column (Pages/McpSetup.razor:141-179).
46. **"Ask your agent to set it up" is the fourth client tab.** Today it is a panel above the tabs
    (Pages/McpSetup.razor:65-69). The prompt text is unchanged.
47. **Claude Desktop asks which network first** and shows one path at a time. Today both paths are printed under
    each other (Pages/McpSetup.razor:93-113).
48. **With no MCP key the Key and scope card says so in its head** and the client tabs keep working with the
    placeholder (Pages/McpSetup.razor:42-62).
