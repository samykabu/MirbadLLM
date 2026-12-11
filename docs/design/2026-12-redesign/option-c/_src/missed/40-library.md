## 5. Library: results library, scenarios, reviews, saved runs, publishing

Read for this area: `Pages/BenchmarkLibrary.razor`, `Pages/Scenarios.razor`, `Pages/ScenarioReviews.razor`,
`Pages/SavedRuns.razor`, `Pages/AlmanacSettings.razor`, `Ui/ScenarioRubric.razor`, `Ui/ReviewOutput.razor`,
`Ui/TrialReviewSummary.razor`, `Ui/AlmanacSubmit.razor`, `Ui/AlmanacWithdrawal.razor`, and in
`src/MirbadLLM.Orchestration/Benchmarking/`: `Scenarios.cs`, `ScenarioInputs.cs`, `ScenarioReviews.cs`,
`ScenarioBatches.cs`, `ScenarioSuites.cs`, `AlmanacPublisher.cs`, `PublicationLedger.cs`. Paths below are relative
to `src/MirbadLLM.Web/Components/` unless they start with `Orchestration/`.

### Option B shows it wrongly

1. **B's scenario list has an "Archived" group with a way to restore.** Archiving writes a marker for the
   scenario id and nothing in the code clears it (Orchestration/Benchmarking/Scenarios.cs:52-59). C's archive
   confirmation says that this screen cannot bring the scenario back (`scenarios.html`, "Archive…").
2. **B's example dialog says four fields are overwritten.** The preset button first resets the form to a new
   scenario, which clears the input files, the expected fields and the review criteria, and then fills title,
   description and prompt (Pages/Scenarios.razor:127-133, 109-114). C's dialog says that a new scenario is started
   and names what starts empty.
3. **B publishes a benchmark "as revision 3" and its Publishing page has a Revision column with "2 of 2".** A
   benchmark is published with no previous publication (Pages/SavedRuns.razor:194), and the tuning panel on Saved
   runs does not allow revisions (Pages/SavedRuns.razor:134; Ui/AlmanacSubmit.razor:11, 22, 38). The portal is asked
   with a key made from the run, and a second, different snapshot of the same run is answered "The portal already
   has a different snapshot for this run." (Orchestration/Benchmarking/AlmanacPublisher.cs:109-111, 121). C has no
   revision wording on Saved runs or Publishing.
4. **B's Publishing page offers "Publish it again from Saved runs" on a withdrawn record.** The publisher has an
   answer for exactly that case, "This snapshot was withdrawn." (AlmanacPublisher.cs:122). C's withdraw
   confirmation says that publishing again can be refused.
5. **B's Publishing page shows "Last check 1 min · all statuses read" and "Paired since 2 Dec 10:40".** Nothing
   checks all publications: a record changes only when an admin publishes, withdraws or checks one run
   (Orchestration/Benchmarking/PublicationLedger.cs:7-12). The pairing page reads only whether a credential exists
   (Pages/AlmanacSettings.razor:21). C shows neither.
6. **B's pairing errors include "the portal could not be reached".** Every refused pairing request gives one
   message, "Pairing failed. Check the invitation and its expiry." (AlmanacPublisher.cs:51); a network failure
   prints the framework's own text (Pages/AlmanacSettings.razor:26). C has one failed state, written at the field.

### The review or the map names one place, the code has more

7. **BT-10 says Pair is enabled with an empty field. The rule is a length rule.** An invitation shorter than 32 or
   longer than 256 characters is refused, with the same sentence that also covers a missing portal address:
   "Enter a valid invitation and configure a portal origin." (AlmanacPublisher.cs:42-43). C separates the two
   cases: the length rule is at the field, and a missing portal address is its own state.
8. **BT-10 says the credential cannot be seen once paired.** It is a saved token named "Almanac " plus the portal
   address, or a publisher token in the master's configuration, which wins (AlmanacPublisher.cs:16, 29-36). C names
   which one is in use and links to Saved tokens. With a configured token, pairing from the page is refused
   ("This instance already has a publisher credential.", AlmanacPublisher.cs:44), so C shows that state without
   Pair again or Unpair.
9. **RV-01 describes a link to an unavailable trial. A plain visit has the same gap.** With no `run` in the
   address nothing is opened at all and the page shows only selectors (Pages/ScenarioReviews.razor:83). C opens the
   newest group on arrival.
10. **RV-02 concerns the prompt. The difference exists only for built-in scenarios.** The trial prompt comes from
    the catalogue for a built-in scenario and is the saved prompt otherwise (Orchestration/Benchmarking/
    Scenarios.cs:7-8). C always shows the trial's prompt and names the window and repetition.
11. **SD-01 says Archive gives no warning. Its effect on suites is also unstated.** An archived scenario cannot be
    added to a suite (Orchestration/Benchmarking/ScenarioSuites.cs:33), and a saved suite that already holds it
    keeps running it (Orchestration/Benchmarking/ScenarioBatches.cs:117). C's confirmation says both.
12. **BT-07 concerns the publication filter. The check behind it is skipped when unpaired.** With no credential
    every row reads "Publisher unpaired" and no status is asked (Pages/BenchmarkLibrary.razor:135-136). C shows a
    dash in that state and one line that says why, with a link to Publishing.

### Not in the map

13. **The results library has no loading state**, so the empty text can show before the data arrives
    (Pages/BenchmarkLibrary.razor:65-66). C has a loading state.
14. **The tuning winner sentence is hidden until a profile is chosen** when a family has more than one winning
    profile (Pages/BenchmarkLibrary.razor:40-54). C preselects the newest.
15. **A run with no hardware record reads "Hardware unrecorded"** (Pages/BenchmarkLibrary.razor:79). C's hardware
    filter has an "Unrecorded" choice for those runs.
16. **Saving a scenario needs a title, a description and a prompt**, and the refusal is the framework's own
    sentence (Orchestration/Benchmarking/Scenarios.cs:73-75; Pages/Scenarios.razor:125). C marks the empty field.
17. **Limits the designer never states:** at most 4 input files with unique names (Scenarios.cs:79); a file up to
    4 MiB with a portable name and a selection up to 150 characters (Orchestration/Benchmarking/
    ScenarioInputs.cs:66-67); a PDF page from 1 to 10,000 (:83); a worksheet range up to 4,096 cells (:129);
    expected answer as a JSON object of 1 to 32 named fields, each name up to 80 and each value up to 4,096
    characters (:41-44). C prints each limit at its field.
18. **Attached files are listed with internal mode words** such as "pdf-text" and "pdf-image"
    (Pages/Scenarios.razor:44). C says "Document text" and "Rendered image (vision models)".
19. **Save is off while a file is picked or being added, with no reason shown** (Pages/Scenarios.razor:55). C
    prints the reason beside Save.
20. **Only finished runs of a scenario with review criteria are listed for review**, and only trials that have an
    output (Pages/ScenarioReviews.razor:80-81). C's empty state and its "Trial gone" state say so.
21. **The lowest score is 0 for one criterion**, "Functional checks" of the built-in game scenario, and 1 for
    every other (Orchestration/Benchmarking/ScenarioReviews.cs:17-18; Pages/ScenarioReviews.razor:42).
22. **A blind vote is saved on the click and the form is then locked**; the two model names appear only after it
    (Pages/ScenarioReviews.razor:54, 57, 33). The reviewer then has to find the next group in the selector. C adds
    "Next comparison".
23. **Blind comparison is off for a group with one model, with no reason** (Pages/ScenarioReviews.razor:16).
24. **The preview starts closed** and is a sandboxed frame with no network access (Ui/ReviewOutput.razor:22, 10,
    19). C keeps that and gives one control for Off, Mobile and Desktop.
25. **The review summary holds wins, losses, ties, "cannot judge" and comments** and the page shows only reviewer
    counts and mean scores (Orchestration/Benchmarking/ScenarioReviews.cs, `ReviewSummary`;
    Ui/TrialReviewSummary.razor). C shows the mean beside each criterion and does not show the blind counts on the
    review screen, where they could steer a vote.
26. **Saved runs has no delete and no compare.** No code path deletes a saved benchmark or tuning run. C adds
    neither; "Compare…" is a link to the model's Benchmark page, which has the comparison.
27. **The optional evidence of a benchmark is offered per run and only when the run has that evidence**, and only
    for a run that completed with a result (Pages/SavedRuns.razor:64-84). A tick never carries over to another
    run (:170).
28. **Changing the family override resets the export preview** (Pages/SavedRuns.razor:47, 157).
29. **A snapshot larger than 256 KiB is refused before sending** ("Snapshot exceeds 256 KiB. Share fewer outputs.",
    AlmanacPublisher.cs:105).
30. **The publish errors are five fixed sentences**: credential rejected, a different snapshot already exists for
    the run, the snapshot was withdrawn, the format was not accepted, not confirmed with the HTTP status
    (AlmanacPublisher.cs:118-126), and an invalid receipt (:132).
31. **The installation keeps a ledger of what it published**: source, publication id, when recorded, when
    withdrawn. A publication made before the ledger existed appears after a status check. No page lists it
    (Orchestration/Benchmarking/PublicationLedger.cs:7-16, 60). C lists it on Publishing.
32. **The public link of a record can be built from its id** (AlmanacPublisher.cs:134), so the list can offer
    "Open publication" although the ledger stores only the id.
33. **A failed pairing leaves a saved token named "… pending" behind**, which the next attempt reuses
    (AlmanacPublisher.cs:45-47). The page does not mention it.
34. **The withdrawal panel catches every error and prints its raw text** (Ui/AlmanacWithdrawal.razor:37, 55), and
    "Confirm withdrawal" is a plain button under one sentence, with no dialog (:8-9).
35. **The portal address must be https with no path** (http only for the local machine); any other value counts as
    not set (AlmanacPublisher.cs:18-27). The page then shows an empty destination.

### Not verified

36. What Model Almanac does with a withdrawn run that is published again. The code only holds the sentence for
    the refusal (AlmanacPublisher.cs:122); the portal is another system.
37. Whether a saved token keeps its creation time. C shows no pairing date for that reason.
38. Whether deleting the "Almanac …" token on the Saved tokens page is possible today. The publisher would then
    read as unpaired (AlmanacPublisher.cs:34-35, 38). C's Unpair is described as deleting that token.
39. What makes a model's history unreadable ("No readable runs for this model.", Pages/SavedRuns.razor:50). C's
    state repeats the fact and gives no cause.
40. The contents of a published snapshot. The JSON in the mock-up is a shortened illustration; the real fields
    come from `BenchmarkPublicationPreview`, which was not read.
