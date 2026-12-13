# Phase 2 package "chat": the Playground

Branch `redesign/c-phase2-chat`, cut from `redesign/c-phase2` at 8eda342. Worktree `work/c-p2-chat`, preview port
8093. Files: `Components/Pages/Chat.razor` and `Chat.razor.css` (rewritten), the new `src/MirbadLLM.Web/ChatSession.cs`,
the tests `tests/MirbadLLM.UnitTests/Web/ChatTests.cs` (rewritten). `ChatContentSplitter.cs` and its tests are
unchanged. Small changes in files of the lead or of another package are listed in section 5.

## 1. State

Done. Route `/chat` is option C's screen `chat`: `<CPage>` at the root, `@attribute [RebuiltPage]`, three cards in one
window (model list, conversation with the composer at its bottom, settings always open).

- Build of the test project: 0 warnings, 0 errors.
- Last full run of `dotnet test tests/MirbadLLM.UnitTests`: 6,231 tests, 0 failed, 13 skipped.
- `tools/ui-check/check.py --only chat --no-others` and `contrast.py` the same way: 0 problems in the calm demo and in
  `DEMO_STATES=attention`.
- `tools/ui-check/keys.py`: 186 of 186, with a real chat sent to a demo model (not the marker fallback).
- Height (KIT rule 1): the page is 768 px tall in a 1366x768 window (1.00x) and 1080 px in 1920x1080, in the calm demo,
  in `attention` (with the pause banner above it) and with a conversation of six messages. Only the transcript
  scrolls; in `attention` the model list is longer than its card and scrolls inside it. At 400 px the page flows:
  model list, conversation, settings.

Seen in a browser (Playwright, the demo on port 8093), at 400, 1366 and 1920 px, dark and light, in calm and
`attention`: the empty state; choosing a model by keyboard; Enter sends; a reply with its stats, Copy (the clipboard
held the reply) and Regenerate; Stop and the mark "Stopped by you"; the conversation still there after a visit to
Models, through the menu; a reply that went on while Models was open; New chat by the button and by the `n` key
(question, focus on "Keep this chat", Esc keeps the chat and returns the focus to the button, confirm clears and
shows the toast); `n` on an empty chat opens nothing; `?model=` for a Ready model, an unknown name, a Stopped model
and a Failed model; a stable name made through the API, chosen by the link and answered; a model stopped and
started through the API while the page was open (it left the cards, was listed under Not Ready with its link, came
back with the notice, no reload); the clock of "Starting 1:08"; a benchmark started through the API, a reply that
failed with "the API is paused for a benchmark", then Retry after the job; Max tokens over the model's context;
seven files selected at once on a vision model that I added to my own demo container through the API.

By bUnit test only, because the demo cannot produce them (section 4 names the test for each):

- the table "Ready, cannot chat" and the state "No model is Ready for chat" that names such a model. The demo has no
  Ready model that takes no chat: its `fake-embed` is an ordinary chat model;
- the Reasoning toggle (the fake runtime sends no reasoning) and an enabled Reasoning effort (no demo model has a
  default effort);
- a failed reply for a model that stopped or failed during the request, for no answer, and for a refusal;
- the "Replying" state on return to the page (the fake runtime ends a reply in about a second);
- Max tokens for a model whose definition cannot be read; the notice when the model list cannot be read.

Full runs of the unit tests: 6,230 tests, 0 failed at 7e97b91; 6,231 tests, 0 failed, 6,218 passed, 13 skipped
on the final tree (section 5, "Last run").

## 2. What another package may rely on

**The address.** `chat?model=<served name>` is unchanged. A served name or a stable name that can chat is chosen. A
name that cannot chat is not replaced: the page says so (`data-testid="chat-asked"`), marks the model's row, and
chooses no model. If that model becomes Ready while the page is open and nothing else is chosen, it is chosen.

**`ChatSession`** (`src/MirbadLLM.Web/ChatSession.cs`, registered `AddScoped` in `Program.cs` next to `Toasts`): one
per browser tab (circuit). It holds the messages, the waiting images, the chosen model, the settings and the draft,
and it owns the stream of a reply. Public: `Messages`, `Attachments`, `Model`, `ModelDecided`, `Temperature`,
`MaxTokens`, `Thinking`, `Effort`, `SystemPrompt`, `Draft`, `Sending`, `Announcement`, `event Changed`,
`SendAsync(client, send, text)`, `AskAgainAsync(client, send, reply)`, `Stop()`, `Clear()`. Without the registration
the page makes its own session (bUnit tests that do not register it keep working). `ChatFailures.ExplainAsync` turns
a failed request into cause, detail and link, and never uses the exception's text.

**Hooks for the shell.** The New chat button carries `data-shortcut="new-chat" data-shortcut-asks="true"`; `shell.js`
already presses such a button without its own question. While the chat is empty the button is disabled, so the key
goes to the Playground and does nothing more.

**`data-testid`s.** Kept from the old page where the element still exists: `chat-input`, `chat-send`, `chat-stop`,
`chat-conversation` (also `id`), `chat-message-user`, `chat-message-assistant`, `chat-message-error`,
`chat-message-images`, `chat-reasoning`, `chat-reasoning-toggle`, `chat-announcer`, `chat-attach`,
`chat-attach-button`, `chat-attachments`, `chat-attachment-remove`, `chat-error` (now the notice of files that were
not attached), `chat-empty`, `chat-suggestion`, `chat-settings`, `chat-temperature`, `chat-max-tokens`,
`chat-thinking`, `chat-effort`, `chat-system-prompt`, `chat-new`, `chat-main`, `chat-stable-names`.
Gone with their elements: `chat-model-select`, `chat-model-where`, `chat-live-rate`, `chat-settings-toggle`.
New: `chat-picker`, `chat-ready-models`, `chat-pick-{model id}`, `chat-pick-stable-{name}`, `chat-rate-{model id}`,
`chat-other-models`, `chat-cannot-{model id}`, `chat-not-ready`, `chat-not-ready-{model id}`, `chat-none`,
`chat-asked`, `chat-became-ready`, `chat-list-failed`, `chat-connect`, `chat-stats-{index}`, `chat-copy`,
`chat-copy-result`, `chat-regenerate`, `chat-retry`, `chat-failure-link`, `chat-replying`, `chat-stopped`,
`chat-send-reason` (`id` too), `chat-image-reason` (`id`), `chat-image-note`, `chat-attachment-count`,
`chat-temperature-value`, `chat-max-tokens-hint`, `chat-max-tokens-error`, and the question `chat-newchat`,
`chat-newchat-body`, `chat-newchat-cancel`, `chat-newchat-confirm`.

**What this page uses from others.** `ModelPlaces.LoadAsync` and `StableAsync`, `LiveDataService`
(`LiveNeeds.Statuses`), `ObjectLinks.Model`, `ModelLogs` and `Paused`, `IMaintenanceMode`, and the shared parts
`CPage`, `PageHeader`, `GridRow`, `Card`, `Callout`, `EmptyState`, `StateBadge`, `ActionButton`, `ResultLine`,
`ConfirmDialog`, `Toasts`. None of them is changed.

## 3. Decisions, and where this differs from the design

### Decisions

1. **The conversation lives in the tab's circuit.** It is still there after any visit to another page of the console.
   A reload of the browser, a new tab or a lost circuit starts an empty chat: nothing is written to storage.
   shortcut: images are kept as data URLs in the session for the life of the tab (at most 4 of 8 MB per message).
2. **A reply that is still arriving when the user leaves keeps arriving.** It stops on Stop, on New chat, or when the
   tab's circuit ends. Reason: the user asked for the reply, and "kept until New chat" would be untrue if leaving cut
   it. Tests: `AReplyThatIsStillArriving_KeepsArrivingWhileTheUserIsOnAnotherPage`,
   `AReplyFinishesWhileNoPlaygroundIsOpen_AndTheSessionEndingStopsOne`.
3. **The page locks itself.** `c.css` has rules for `.c-lock`, and nothing in the layout writes that class. The row of
   the three cards takes the height left through `flex: 1 1 0` in `Chat.razor.css`, from 1101 px wide and 640 px
   tall, with no fixed offset; a banner above takes its height from the row.
4. **The `n` key needs no change in `shell.js`.** The button says `data-shortcut-asks`, and the page puts the
   question with the shared `ConfirmDialog`.
5. **The page chooses a model once per tab**: the first that can chat, unless a link named one. After that only the
   user changes the choice. A chosen model that stops being Ready stays chosen; Send is off with
   "{model} is not Ready now. Choose a Ready model, or start it." and its row under Not Ready is marked.
6. **Max tokens** is bounded by `MaxModelLen` when the console can read the model's definition. When it cannot
   (`ModelPlace.Runtime` is null) no upper limit is checked and the hint says so: "At least 1. The context of {model}
   is not known here, so no upper limit is checked." A value out of range turns Send off with the reason.
7. **Why a reply failed** is worked out after the failure, in this order: an open maintenance window that pauses the
   model (benchmark, tuning run, restore), the model's state now (Starting, Stopping, Failed, Stopped), no answer
   (connection, timeout, node unreachable), else a refusal from the server. The list is read again at once.
8. **Regenerate and Retry** ask the chosen model, with the conversation before that reply, and the new reply takes
   the old one's place from its first token.
9. **Images**: each file is checked for type, then size, then the limit of four, so every refused file gets its own
   reason. Thumbnails are kept, as today, beside the name and size.
10. **The message box stays enabled with no Ready model**, so a prompt can be written while a model starts.

### Differences from the design

- "Reasoning · 214 tokens": the product has no count of reasoning tokens. The toggle reads "Reasoning".
- "Failed · out of memory" in the Not Ready table: this page does not have the cause. It reads "Failed · its page says
  why", with Fix leading to the model.
- "embedding model, takes no chat": the product knows only that the model takes no chat. It reads "takes no chat
  messages".
- "no requests yet" on a model card: it reads "speed not reported yet" when no figure exists, else the figure, which
  can be "0 tok/s now, all its clients".
- "44.1 tok/s so far" while a reply arrives: no figure is made up mid-reply. The line shows "— tok/s" until the reply
  ends.
- "Added to the list 4 s ago": the notice has no age. It reads "Added to the list without a reload."
- The failed reply names the job's kind, its model and its node, and when the job should end. The design's job name
  and "8 of 15 trials left" are not known to this page.
- The design's toast for Regenerate ("the new reply replaces this one when it ends") is not shown: the reply is
  replaced at once.
- The Max tokens hint names the model ("1 to 8,192, the context of fake-assistant") and has the second wording of
  decision 6.
- The group "Stable names" is not in the design. It stays (lead's instruction), as cards under the Ready models.
- Reasoning effort is always drawn, off with its hint, as the design shows; the old page hid it.
- Copy says "Reply copied" beside the button (`ResultLine`); the design shows no result.
- A row of a Stopped model reads "start it to chat" even when a job holds its node (`fake-archive` in `attention`).
  The list does not know that; the Start link opens the model's page, which does.

## 4. Coverage

"Seen" means seen in the browser at 1366 dark in the demo unless a width is given. Test names are in
`ChatTests` unless another class is named.

### `_src/cov/20-serve.tsv`, rows 108 to 129

| Row | Met | How checked |
|---|---|---|
| 108 ways in | my part met | `?model=` seen and `ALinkThatNamesAModel_ChoosesIt`; `n` by keys.py. The menu item, the Overview card, the model header and the row menu belong to the lead and to the models and header packages |
| 109 header, New chat | met | Seen; `NewChat_IsOffWhileTheChatIsEmpty_AsksFirstWithTheNumberOfMessages_AndKeepsModelAndSettings` |
| 110 settings panel | met | Seen at 400, 1366, 1920; `TheSettingsAreAlwaysOpen_WithTheirDefaults_AndEveryControlIsLabelled` |
| 111 Temperature | met | Seen, moved by the arrow key; same test |
| 112 Max tokens | met | Seen (99999 refused); `MaxTokens_IsBoundedByTheContextOfTheChosenModel_WhenThatIsKnown` |
| 113 Thinking, Reasoning effort | met | Switch seen by Space; the enabled select by test only, `ReasoningEffort_IsOfferedWhileThinkingIsOnAndTheModelHasADefaultEffort_AndIsSent` |
| 114 System prompt | met | Seen; kept over New chat in the New chat test |
| 115 model picker | met | Cards and Not Ready table seen in `attention`; "Ready, cannot chat" by test only, `ModelsThatCannotBeChosen_AreListedWithTheReasonAndALinkToTheirOwnPages`; cards in `ReadyChatModels_AreCardsToChoose_...` |
| 116 live rate | met | Seen; `ReadyChatModels_AreCardsToChoose_...` |
| 117 conversation log | met | Seen (text, code block, stats, Copy, Regenerate, image thumbnails); Reasoning by test only, `TheReasoningToggle_HidesAndShowsTheReasoning`; `SendingStreamsTheReplyIntoTheTranscriptWithItsStats_AndCopyAndRegenerate` |
| 118 empty states | met | "New chat" state seen; "No Ready model" by test only, `WithNoChatModel_ThePageSaysWhichModelIsReadyAndCannotChat_...` |
| 119 composer | met | Seen; `TheImageButton_IsShownForEveryModel_OffWithItsReasonForATextOnlyModel`, `AVisionModelTakesAnImageAndSendsIt` |
| 120 image limits | met | Seen with seven files on a vision model added to my container; `MoreFilesThanTheLimit_AttachTheFirstFour_AndNameEveryOtherFileWithItsReason` |
| 121 announcer | met | Text read from the page after a reply and after a failure; `StreamingReplyIsSilentWhileInFlightAndTheFinishedReplyIsAnnouncedOnce` |
| 122 actions | met | A model becoming Ready seen (API start); Stop seen; `AModelThatBecomesReady_JoinsTheListWithoutAReload_AndTheChoiceStays`, `AStoppedReply_KeepsWhatArrived_AndIsMarkedStoppedByYou`. "Refreshed on focus" is replaced by the live list |
| 123 `?model=` | met | Seen for unknown, Stopped and Failed; a model that cannot chat by test, `ALinkThatNamesAModelWhichCannotChat_ShowsItAsSuch_AndNoOtherModelTakesItsPlace`. Connect in the Models menu is the models package's |
| 124 image types | met | Seen ("notes.txt: only PNG, JPEG, WebP or GIF can be sent."); same test as row 120 |
| 125 more than 4 files | met | Seen: four attached, the others named, the page went on; same test |
| 126 four reasons for Send | met | Three seen (nothing typed, no model chosen, images on a text-only model), the fourth by test; `Send_SaysInVisibleTextWhyItIsOff_...` and the tests of the model list |
| 127 Max tokens minimum, defaults | met | Seen; the settings test (0.7, step 0.05, 0 to 2, 1024, minimum 1) |
| 128 only Ready chat models listed | met | Seen in `attention`: "4 of 8 can chat now" and the four others with reasons |
| 129 failed request | met | The benchmark pause seen with Retry and "See the job"; the other causes by test, `AFailedReply_NamesTheStateTheModelIsInNow`, `AFailedReply_TellsNoAnswerFromARefusal_NeverWithTheExceptionText_AndRetryAsksAgain` |

### Findings

| Finding | Met | How checked |
|---|---|---|
| MO-23 | met | By test only (rows 115 and 118) |
| MO-24 | met | Seen: "64 tok/s now, all its clients" and the footer of the list |
| MO-25 | met | Seen: stop and start through the API, the notice, no reload, the chat stayed on its model |
| MO-26 | met | Seen and keys.py; "kept until New chat" in the card head; the conversation after a visit to Models |
| MO-27 | met | Measured: 768 of 768 and 1080 of 1080, also under the pause banner; check.py |
| D-01 (Playground half) | met | Row 123. The row menu on Models is the models package's |
| D-03 | met | Row 125 |
| D-27 | met | By test only (row 118) |
| XC-02 (my part) | met | The page is called Playground; runtime names come from `ModelPlace.Where`; model names in the tables link to `ObjectLinks.Model`, read from the page |
| XC-03 (my part) | met | New chat asks, by button and by key; destructive confirm seen |
| XC-05 (my part) | met | Row 129; no test finds the exception text in the page |
| XC-09 (my part) | met | Read in the code: shared parts only, layout rules only in `Chat.razor.css` |
| XC-11 (my part) | met | check.py at three widths: no sideways scroll, no clipped figure; the tables have two columns and drop none |

### `changes.md`

Section 0: 0.1 is the lead's; 0.2 met (ObjectLinks for every model and job link); 0.3 met (New chat); 0.4 met (toast
after New chat, result beside Copy, the failure in the reply); 0.5 met (New chat, Send, Image, Retry and Regenerate
print their reason; check.py); 0.6 met ("{ready} of {all} can chat now" is counted from the same list as the rows);
0.7 met (XC-11); 0.8 met (XC-09).
Section 2: 38 met (row 110); 39 met (rows 115, 122, 123, 128); 40 met (row 116); 41 met (row 112); 42 met (row 109,
MO-26, decision 2); 43 met (rows 117, 122); 44 met (row 129); 45 met (rows 120, 124, 125); 46 met (row 119).

### `missed.md`, section 2

9 met (row 123; a Stopped on-demand model is listed with "start it to chat" and Start). 10 met (row 126). 21 met
(rows 112, 124, 127; the levels of Reasoning effort are unchanged). 22 met (rows 122, 129).

### Screenshots, 1366 dark, in this folder

`chat-reply-1366.png`, `chat-new-chat-1366.png` (the empty state), `chat-new-chat-dialog-1366.png`,
`chat-not-ready-1366.png` (`attention`, the list scrolled to its table), and two more for the lead:
`chat-reply-failed-1366.png` (under the pause banner) and `chat-images-1366.png`.

## 5. For the lead, when integrating

**Files outside the package that this branch changes**, each as little as it could be:

- `src/MirbadLLM.Web/Program.cs`: one line, `builder.Services.AddScoped<ChatSession>();`, after `Toasts`.
- `tools/ui-check/keys.py`, six lines: the `ask` state also reads `dialog[data-testid=chat-newchat][open]`; the three
  `#chat-conversation .msg` selectors read `[data-testid^=chat-message-]`; the focus check accepts
  `chat-newchat-cancel`; the confirm is pressed inside the open dialog.
- `tests/.../Web/ShortcutsTests.cs`: in `N_AsksFirstWhenAChatIsOpen_...` the two asserts on the old markup of
  `Chat.razor` are one assert on `data-shortcut="new-chat" data-shortcut-asks="true"`.
- `tests/.../Web/ShellMarkupTests.cs`: `/chat` leaves the theory of pages in the old frame and has its own fact,
  `ThePlayground_IsRebuilt_KeepsItsPlaceUnderServe_AndLeavesTheOldFrame`. The `/models` row is the next line, so the
  models package's change there will conflict in git; both changes are wanted.
- `tests/.../Web/StableNamesCardTests.cs` (models package): the Playground test reads the stable name's card in
  place of the old `option`.

Nothing is changed in `c.css`, `shell.js`, `Layout/*`, the shared `Components/Ui/` parts or `deploy/demo/*`. No rule
is wanted in `c.css`.

**Now unused, yours to remove or keep.** The shell's own question `#newchat-dialog` (`Layout/ShortcutsDialog.razor`),
`chatIsOpen()` and the `newchat-dialog` branch in `shell.js`: no page has a `data-shortcut="new-chat"` button without
`data-shortcut-asks` any more. `ShortcutsTests` still asserts them. The rules `.chat-*` and `.msg*` in `app.css` are
no longer used by this page.

**`.c-lock`.** If the layout later writes it for this route, the media block in `Chat.razor.css` can go; until then
the page needs it.

**Needs the other packages.** The model header's Chat and the row menu's "Chat in the Playground" must keep
`chat?model=<served name>`. After the merge, look once at a link for a model that cannot chat from the Models page.

**Not checked.** The live console and real runtimes (not allowed here): real reasoning output, a real vision model, a
real 503 from a node other than the demo's benchmark pause. A browser reload in the middle of a reply. Screen
readers themselves; only the announcer's text was read.

**Wishes for the demo.** A Ready vision model and a Ready model that takes no chat in the calm fleet, and a model
with a default reasoning effort, so the states that rest on tests alone can be seen.

**Last run.** `dotnet build tests/MirbadLLM.UnitTests`: 0 warnings, 0 errors. `dotnet test tests/MirbadLLM.UnitTests`
on the final tree (0bc2869): 6,231 tests, 0 failed, 6,218 passed, 13 skipped. The browser checks of section 1 were
run on previews built from that tree, calm and `attention`; the preview is stopped.
