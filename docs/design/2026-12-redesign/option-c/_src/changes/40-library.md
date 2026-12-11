## 5. Library: results library, scenarios, reviews, saved runs, publishing

Items 40 to 44 of option B's `changes.md` are kept; each is named where it applies. Paths are relative to
`src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`
(`src/MirbadLLM.Orchestration/Benchmarking/`). The publication words on all five screens are Published, Not
published here, Withdrawn and Checking; two more are used where a check could not run: "Not checked" (Model Almanac
did not answer) and a dash (no publisher credential).

### Results library

1. **Each row opens its own run** (B 42; NAV-05). Today a benchmark or tuning row opens the model's saved runs
   with nothing selected (Pages/BenchmarkLibrary.razor:97). In C the row opens Saved runs with that run selected,
   which needs the run in the address of Saved runs. A scenario row opens its job, as today (:111).
2. **Every family's runs are one table that is visible on arrival** (XC-07). Today each family is a collapsed
   block "Explore deployments and runs" (Pages/BenchmarkLibrary.razor:55). The families are a list beside the
   table and work as a filter.
3. **Hardware is one segmented control for the page** (BT-08). Today each family has its own row of buttons in the
   primary style (Pages/BenchmarkLibrary.razor:31-37).
4. **The publication filter has fixed options and is off, with the reason, until every row is checked** (BT-07).
   Today its options are built from the rows while they still read "Checking…" (Pages/BenchmarkLibrary.razor:15-17,
   83).
5. **One publication vocabulary** (BT-06). "Private" reads "Not published here"; "Publisher unpaired" is a dash
   with one line that links to Publishing; "Status unavailable" reads "Not checked" with "Check again"
   (Pages/BenchmarkLibrary.razor:128-146).
6. **New: a kind filter and a headline figure per row** (1-client tok/s, the best candidate's gain, or the median
   decode rate of a scenario run), so runs can be compared without opening them.
7. **The newest measured tuning winner is shown without a choice first.** Today nothing is shown until a profile
   is picked (Pages/BenchmarkLibrary.razor:40-54).
8. **Loading, empty, no match and "could not be read" are separate states.** Today there is no loading state and
   one empty text (Pages/BenchmarkLibrary.razor:65-66).

### Scenarios

9. **The scenarios are a list beside the editor, and revisions are numbered** (BT-09). Today one select holds every
   revision of every scenario as "title · time" (Pages/Scenarios.razor:15-21). Each revision row names the jobs
   that used it.
10. **Unsaved edits are protected** (BT-09). Opening another scenario or revision, starting a new one, loading the
    example or leaving the page asks first when the form has changes. Today the form is replaced at once
    (Pages/Scenarios.razor:109-114, 127-133).
11. **"Archive…" asks first and says that every revision is archived** (B 41; SD-01, XC-03). The confirmation also
    says what stays, that saved suites keep running the scenario (Orchestration/ScenarioBatches.cs:117), that it
    can no longer be added to a suite (Orchestration/ScenarioSuites.cs:33), and that this screen cannot bring it
    back (Orchestration/Scenarios.cs:52-59). Today the button archives at once (Pages/Scenarios.razor:56, 101-108).
12. **Loading the example asks first and says that it starts a new scenario** (B 41, corrected: the example clears
    the files, expected fields and criteria; Pages/Scenarios.razor:127-133).
13. **Save says why it is off, and the outcome is beside it** (XC-04, XC-06). Today Save is off while a file is
    picked with no reason (Pages/Scenarios.razor:55) and messages appear at the top of the page (:12).
14. **A refused save marks the field** (XC-05). Title, description and prompt are required
    (Orchestration/Scenarios.cs:73-75); today the framework's sentence is printed (Pages/Scenarios.razor:125).
15. **Limits are printed at their fields**: character counts, 4 files, 4 MiB, page 1 to 10,000, 4,096 cells, 1 to
    32 expected fields, 8 criteria (Orchestration/Scenarios.cs:77-79; Orchestration/ScenarioInputs.cs:41-44, 66-67,
    83, 129; Ui/ScenarioRubric.razor).
16. **Attached files are listed in plain words** ("Document text", "Rendered image") in place of "pdf-text" and
    "pdf-image" (Pages/Scenarios.razor:44).

### Reviews

17. **A link opens the exact trial or says why it cannot** (B 40; RV-01, D-24). Today the first entry opens and
    takes the rating (Pages/ScenarioReviews.razor:82-83). The "Trial gone" state has no rating form and links to
    the job and to the nearest reviewable trial.
18. **The trial's prompt is shown, open** (B 40; RV-02). Today the scenario's saved prompt sits in a collapsed
    section (Pages/ScenarioReviews.razor:20).
19. **An output is open on arrival.** Today nothing opens without a `run` in the address
    (Pages/ScenarioReviews.razor:83).
20. **Two outputs fit side by side** (RV-03): each preview is scaled to its pane and one control sets Off, Mobile
    or Desktop for both. The preview stays sandboxed and closed until asked for (Ui/ReviewOutput.razor:10, 19, 22).
21. **The rating form is beside the output**, the outcome of Save is beside the button (XC-04), and Blind
    comparison says why it is off for a group with one model (XC-06; Pages/ScenarioReviews.razor:16).
22. **New: "Next comparison" after a blind vote.** Today the form locks and the reviewer picks the next group by
    hand (Pages/ScenarioReviews.razor:33, 57).
23. **Dates and the empty state follow the rest of the console** (RV-04; Pages/ScenarioReviews.razor:13, 24).

### Saved runs

24. **Benchmark and tuning runs of a model are one table, with the selected run beside it** (NAV-01, XC-07). Today
    each run is a collapsed block (Pages/SavedRuns.razor:54, 119).
25. **One Publish tab for both kinds** (B 43). Today a benchmark has an inline flow with a preview step and a
    tuning run has a different panel (Pages/SavedRuns.razor:85-111, 134). The snapshot is shown without a preview
    step.
26. **A tuning run shows each candidate's figures and score** (B 43). Today the candidates are "label · outcome"
    (Pages/SavedRuns.razor:126-131).
27. **Publish and Withdraw ask first and name the consequence** (XC-03). Today "Publish to Model Almanac" and
    "Confirm withdrawal" act at once (Pages/SavedRuns.razor:102; Ui/AlmanacWithdrawal.razor:8-9).
28. **A publication that was not confirmed says that nothing is public** (XC-05), and Publish is off with a link
    to Publishing when there is no credential (XC-06). Today that case is a sentence with no link
    (Pages/SavedRuns.razor:105).
29. **The bare address lists the models with their counts, newest run and publications.** Today it lists model ids
    with "Registered" or "Archived" (Pages/SavedRuns.razor:33-41). "Archived" reads "Removed model", so that it is
    not taken for an archived scenario.
30. **The run that a library row names is selected on arrival** (NAV-05); needs a run id in the address.
31. **Not added: delete.** The product has no way to delete a saved run, and C adds none. "Compare…" links to the
    model's Benchmark page, which has the comparison.

### Publishing (today "Publisher settings")

32. **Publishing is in the menu and says what publishing does** (BT-10, NAV-02). Today the page is reached from
    two links and shows the destination and one sentence (Pages/AlmanacSettings.razor:5-9).
33. **An empty or too short invitation is refused at the field, and the invitation stays after a failure**
    (B 44; BT-10). Today the button is live on an empty field, the answer is "Enter a valid invitation and
    configure a portal origin." (Orchestration/AlmanacPublisher.cs:42-43), and the field is erased
    (Pages/AlmanacSettings.razor:27).
34. **A missing portal address is its own state** and names the setting to change
    (Orchestration/AlmanacPublisher.cs:15, 18-27).
35. **New: "Pair again…" and "Unpair…", each with a confirmation** (B 44; XC-03). Today pairing is refused while
    a credential exists (Orchestration/AlmanacPublisher.cs:44) and nothing on the page drops it. Unpair deletes the
    saved token that holds the credential (:29-35). When the credential comes from the configuration, both are
    absent and the card says why.
36. **New: the list "Published from this installation"**, from the ledger the product already keeps
    (Orchestration/PublicationLedger.cs:7-16, 60): each record with its run, when it was published, Published or
    Withdrawn, "Open publication" (the link is built from the record's id, Orchestration/AlmanacPublisher.cs:134),
    "Check status" and "Withdraw…".
37. **Check and Withdraw are off with the reason when there is no credential** (XC-06).
