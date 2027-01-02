# Chat

Pattern: [Feed](https://www.w3.org/WAI/ARIA/apg/patterns/feed/) of messages, with a composer

Familiar apps: a team chat such as Slack or Teams, a support chat on a store's site, an assistant whose replies stream in

## Keyboard

- [x] Tab reaches the messages at the one focus last rested on, or else the newest. `ChatTests.Chat_ShouldMoveBetweenMessagesAndLeaveTheFeed_WhenPageKeysAndCtrlEndOrHomeArePressed`, `ChatTests.Feed_ShouldKeepItsTabStopOnTheNewest_WhenAMessageArrivesBeforeAnyIsFocused`
- [x] Page Down and Page Up move to the next or previous message. `ChatTests.Chat_ShouldMoveBetweenMessagesAndLeaveTheFeed_WhenPageKeysAndCtrlEndOrHomeArePressed`
- [x] With `HasOlder`, Page Up on the first message loads older messages; focus stays on that message, and the next Page Up moves into them. `ChatTests.Feed_ShouldLoadOlderMessagesAndKeepFocus_WhenPageUpIsPressedOnTheFirstMessageAfterAFailedLoad`
- [x] Ctrl+End moves to the first control after the messages, and Ctrl+Home to the last one before them. `ChatTests.Chat_ShouldMoveBetweenMessagesAndLeaveTheFeed_WhenPageKeysAndCtrlEndOrHomeArePressed`
- [x] Enter sends, Shift+Enter starts a new line, and the box clears once the message is sent. `ChatTests.Composer_ShouldSendOnEnterAndStartALineOnShiftEnter_WhenTyping`, `TbChatTests.Send_ShouldRaiseOnSendWithTheTrimmedTextAndClearTheBox_WhenSubmitted`
- [x] The Enter that ends an input method's composition doesn't send. `ChatTests.Composer_ShouldNotSend_WhenEnterEndsAnInputMethodsComposition`
- [x] While Stop shows, Enter doesn't send and the text stays in the box. `TbChatTests.Stop_ShouldTakeTheSendButtonsPlaceAndRaiseOnStop_WhenAReplyStreams`
- [x] A table or code too wide for its message scrolls sideways in a box of its own, which Tab reaches, the arrow keys scroll and screen readers hear as "Table" or "Code"; one that fits is no stop. `ChatTests.Markdown_ShouldScrollOnlyWideTablesAndCodeWithTheArrowKeys_WhenTheyDoNotFit`
- [x] `Draft` follows the box and the app both ways: typing raises `DraftChanged`, a draft the app sets shows in the box, and sending clears it. An app that doesn't bind it keeps what was typed as the chat renders again. `TbChatTests.Draft_ShouldFollowBothTheBoxAndTheApp_WhenBound`, `TbChatTests.Draft_ShouldStayAsTyped_WhenAnAppThatDoesNotBindItRendersAgain`, `ChatTests.ChatLocator_ShouldReadTheDraftAndFindAMessage_WhenAskedTo`
- [x] Typing fast keeps every character. `ChatTests.Composer_ShouldSendOnEnterAndStartALineOnShiftEnter_WhenTyping`

## Pointer

- [x] Without `OnStop`, the send button stays off while the box is blank and no file is chosen. `TbChatTests.Send_ShouldDoNothingAndStayOff_WhenTheBoxIsBlank`
- [x] `Suggestions` show as a group of buttons above the box; picking one raises `OnSuggestion` with its text, or without it sends the text as a message and leaves the box as it was; such sends wait, with the buttons off but focusable, while a message is being sent or Stop shows. `TbChatTests.Suggestions_ShouldRaiseOnSuggestionWithTheText_WhenOneIsPicked`, `TbChatTests.Suggestions_ShouldSendTheTextAndKeepTheBox_WhenOneIsPickedWithoutOnSuggestion`, `TbChatTests.Suggestions_ShouldWaitAndStayFocusable_WhenAReplyStreamsInAChatWithOnStop`, `ChatTests.Suggestion_ShouldSendItsText_WhenPickedInAChatWithoutOnSuggestion`
- [x] With `OnStop`, the send button turns into Stop while a reply streams, and pressing it raises `OnStop`; without `OnStop`, Send stays. `TbChatTests.Stop_ShouldTakeTheSendButtonsPlaceAndRaiseOnStop_WhenAReplyStreams`, `TbChatTests.Stop_ShouldNotShow_WhenTheChatHasNoOnStop`
- [x] The attach button chooses files to go with the next message, and each chosen file can be taken back out. `TbChatTests.Attach_ShouldSendTheChosenFilesAndLetOneBeRemoved_WhenFilesAreChosen`, `ChatTests.Helper_ShouldSendWithAFileAndReadTheMessages_WhenUsed`
- [x] Each choice adds to the files already chosen, `OnSend` can read all of them, and the browser lets go of them at the first choice for the next message. `TbChatTests.Attach_ShouldAddToTheFilesAlreadyChosen_WhenFilesAreChosenAgain`, `ChatTests.Attach_ShouldSendEveryFileReadably_WhenFilesAreChosenTwice`
- [x] A file that `Accept`, `MaxFileSize` or `MaxFiles` doesn't allow, or one already chosen, is left out with a reason, which goes away once the chat message is sent. `TbChatTests.Attach_ShouldLeaveOutEachFilePastALimitAndSayWhy_WhenTheChatHasLimits`, `TbChatTests.Send_ShouldTakeTheReasonsAway_WhenAFileWasLeftOut`
- [x] A file pasted into the box or dropped on the chat is added as a chosen one is, and the chat is marked while a file is dragged over it. A file dropped beside the chat is refused, so the browser doesn't open it and leave the page. Cells copied from a spreadsheet paste as text, not as the picture that comes with them. `ChatTests.Attach_ShouldTakeAPastedOrDroppedFile_WhenItIsWithinTheLimits`, `ChatTests.Drop_ShouldBeRefusedAndUnmarkTheChat_WhenTheFileIsDraggedOffIt`, `ChatTests.Paste_ShouldLeaveTheTextToTheBox_WhenAPictureComesWithCopiedCells`
- [x] Canceling the file picker keeps the chosen files and the reasons, also on .NET 11, where it arrives as a choice of no files. `TbChatTests.Attach_ShouldChangeAndSayNothing_WhenTheChoiceIsEmpty`
- [x] The view follows new messages while the newest is in view; scrolled up, it stays put for other people's messages, and a "Newest messages" button takes the user back. `ChatTests.Feed_ShouldFollowNewMessagesOnlyWhileAtTheNewest_WhenTheyArrive`
- [x] The user's own new message brings the view to it, and the view follows from there. `ChatTests.Feed_ShouldGoToTheUsersOwnMessageAndFollowFromThere_WhenItIsSentWhileScrolledUp`
- [x] Pressing "Newest messages" hides it and moves focus from it to the newest message. `ChatTests.Newest_ShouldMoveFocusToTheNewestMessage_WhenPressedFromTheKeyboard`
- [x] With `HasOlder`, scrolling near the top raises `OnLoadOlder`, and the older messages show above while the view stays on the message the reader was on; both testing kits can load them. `ChatTests.Feed_ShouldLoadOlderMessagesAndKeepTheReaderOnTheSameMessage_WhenScrolledToTheTop`, `ChatTests.ChatLocator_ShouldLoadOlderMessages_WhenAskedTo`, `TbChatTests.LoadOlder_ShouldPrependTheMessagesQuietlyAndKeepTheFeedBusyMeanwhile_WhenHasOlderIsOn`
- [x] While older messages load, a spinner shows over the top of the messages and moves none of them; with reduced motion it stands still. `ChatTests.Feed_ShouldShowASpinnerWithoutMovingTheMessages_WhenOlderOnesLoad`
- [x] A load of older messages that leaves the reader near the top is followed by another. `ChatTests.Feed_ShouldLoadAgain_WhenALoadLeavesTheReaderNearTheTop`
- [x] A feed too short to scroll loads older messages as the chat opens or its first messages arrive. `ChatTests.Feed_ShouldLoadOlderMessages_WhenTheChatOpensWithAFeedTooShortToScroll`, `ChatTests.Feed_ShouldLoadOlderMessages_WhenTheFirstMessagesArriveInAFeedTooShortToScroll`
- [x] Turning `HasOlder` on near the top loads at once; a load that adds nothing, as when it fails, starts no other, and Page Up on the first message tries again. `ChatTests.Feed_ShouldLoadOlderMessagesAndKeepFocus_WhenPageUpIsPressedOnTheFirstMessageAfterAFailedLoad`
- [x] One load of older messages runs at a time, and without `HasOlder`, or once it turns off, none is asked for. `TbChatTests.LoadOlder_ShouldRunOneLoadAtATime_WhenAskedAgainWhileOneRuns`, `TbChatTests.LoadOlder_ShouldRequestNothing_WhenHasOlderTurnsOff`
- [x] With `OnRetry`, a failed message has a Retry button that raises `OnRetry` with the message, and both testing kits can press it; a second press while the app handles the first does nothing. `TbChatTests.Retry_ShouldRaiseOnRetryWithTheMessage_WhenItsButtonIsPressed`, `TbChatTests.Retry_ShouldIgnoreASecondPress_WhenTheAppIsStillHandlingTheFirst`, `ChatTests.ChatLocator_ShouldRetryAFailedMessage_WhenAskedTo`
- [x] What `MessageEndTemplate` adds shows under each message, isn't read out with a new one, and both testing kits can find it by the message's text. `TbChatTests.MessageEndTemplate_ShouldShowUnderEachMessageAndNotBeReadOut_WhenGiven`, `ChatTests.ChatLocator_ShouldReadTheDraftAndFindAMessage_WhenAskedTo`
- [x] `EmptyContent` shows while there are no messages, unless `HasOlder` says there are some to come. `TbChatTests.EmptyContent_ShouldShowOnlyWhileThereAreNoMessagesAndNoneToCome_WhenGiven`
- [x] `ComposerEnd` shows between the box and the attach and send buttons. `TbChatTests.ComposerEnd_ShouldComeBetweenTheBoxAndTheButtons_WhenGiven`

## Touch

- [x] Tapping the box and the send button does what clicking does. The other buttons and a file's link are native controls, so a tap on one is a click. `TouchTests.Chat_ShouldSendTheMessage_WhenItsBoxAndSendButtonAreTapped`, `TbChat.razor`

## Focus

- [x] When a suggestion, or a button in `EmptyContent`, goes away after it's pressed, focus moves to the newest message, never to the page, even when the button goes before the first message comes. `ChatTests.Starter_ShouldGiveItsFocusToTheNewestMessage_WhenItGoesOnceItIsPressed`
- [x] `FocusAsync` moves focus to the box, and throws in a chat without one. `TbChatTests.FocusAsync_ShouldFocusTheBoxAndThrowWithoutOne_WhenCalled`
- [x] When a retry works and its Retry button goes away, focus moves to the message. `ChatTests.ChatLocator_ShouldRetryAFailedMessage_WhenAskedTo`
- [x] A message's `Status` shows under it, and a change to failed, or a new message that arrives failed, is read out once; a failed message in history, there when the chat first shows or loaded later, isn't. `TbChatTests.Status_ShouldShowUnderEachMessageAndReadOutAFailure_WhenItChanges`, `TbChatTests.Status_ShouldNotReadOutAFailedMessage_WhenItComesInHistoryLoadedLater`
- [x] A message with `IsMarkdown` shows its text formatted and is read out as its words, without its marks. `TbChatTests.Render_ShouldFormatAMarkdownMessageAndReadOutItsWords_WhenItIsMarkdown`
- [x] A Markdown message shows tables and blocks of code, while it streams in too. `TbChatTests.Render_ShouldShowATableAndABlockOfCode_WhenAMarkdownMessageHasThem`
- [x] The steps of a numbered list keep counting after a block of code between them. `RichTextMarkdownTests.FromMarkdown_ShouldReadFencedCodeAsABlock_WhenTheSchemaAllowsCodeBlocks`
- [x] A table or code scrolled sideways in a reply keeps its place and its focus as the reply streams in. `ChatTests.Markdown_ShouldKeepAScrolledBoxsPlaceAndFocus_WhenItsTextIsWrittenAnew`
- [x] HTML in a Markdown message never becomes markup: images, scripts, event handlers and `javascript:` links are left out. `TbChatTests.Render_ShouldKeepHtmlInAMarkdownMessageFromBecomingMarkup_WhenItIsMarkdown`
- [x] Screen readers hear a region named by the label and a feed named "Messages", so the chat's name isn't heard twice, and each message as an article named by its author and time, with its place and the total. A chat without messages has no feed unless some are loading. `TbChatTests.Render_ShouldShowEachMessageAsAnArticleNamedByItsAuthorAndTime_WhenGivenMessages`, `TbChatTests.EmptyContent_ShouldShowOnlyWhileThereAreNoMessagesAndNoneToCome_WhenGiven`, `TbChatTests.Feed_ShouldBeABusyFeed_WhenTheFirstMessagesLoad`
- [x] The first message of each day shows the day in the chat's `TimeZone`, and is named by the day too, so screen readers hear it once. `TbChatTests.Render_ShouldLabelEachDayInTheChatsTimeZone_WhenMessagesSpanTwoDays`
- [x] A later message in a run by one author on one day hides the author's name from sight but keeps it in the message's name; a new day starts a new run. `TbChatTests.Render_ShouldHideTheAuthorOfALaterMessageInARunOnlyFromSight_WhenOneAuthorSendsSeveralInADay`
- [x] With `ShowAvatars`, each run from someone else starts with the author's avatar, or their initials, hidden from screen readers; the user's own messages show none. `TbChatTests.Render_ShouldShowAnAvatarBesideEachRunFromOthersOnly_WhenShowAvatarsIsOn`
- [x] A new message from someone else is read out with its author; the user's own and the ones there at first aren't. `TbChatTests.Messages_ShouldReadOutOnlyNewOnesFromOthers_WhenTheyArrive`
- [x] Older messages loaded through `OnLoadOlder` aren't read out, even into a chat that had none, and the feed is busy while they load. `TbChatTests.LoadOlder_ShouldPrependTheMessagesQuietlyAndKeepTheFeedBusyMeanwhile_WhenHasOlderIsOn`, `TbChatTests.LoadOlder_ShouldReadOutNoneOfTheHistory_WhenTheChatHadNoMessages`
- [x] With `OnStop`, Send and Stop are one button that nothing but `Disabled` turns off, so focus on it stays put as a reply starts and ends. `ChatTests.Stop_ShouldEndTheReplyAndKeepFocusOnTheButton_WhenPressedWhileItStreams`
- [x] A reply that streams in is read out once it ends, and it and the feed are busy meanwhile. `TbChatTests.Streaming_ShouldReadOutTheReplyOnceAndMarkItBusyMeanwhile_WhenItStopsStreaming`
- [x] Who is typing shows under the messages. `TbChatTests.Typing_ShouldNameWhoIsTyping_WhenGivenAuthors`
- [x] Someone who starts typing is read out once, along with anyone else typing then, and not again until a message of theirs arrives. Anyone already typing when the chat first shows, or shows another conversation, isn't read out (WCAG 4.1.3). `TbChatTests.Typing_ShouldBeReadOutOnceUntilTheirMessageArrives_WhenSomeoneStartsTyping`
- [x] A message's files show as links. `TbChatTests.Attachments_ShouldShowAsLinks_WhenAMessageHasFiles`
- [x] A message's time shows in the chat's `TimeZone`, else the shared time zone. `TbTimestampTests.Chat_ShouldShowTimesInTheCascadedTimeZone_WhenOneIsCascaded`, `TbChatTests.Time_ShouldShowInTheChatsTimeZone_WhenOneIsGiven`
- [x] In forced colors, each message keeps its border. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`
- [x] Its page says what it counts with a `TelemetryName`: shown, each message sent with the action `send`, each press of Stop with `stop`, each press of Retry with `retry`, and each suggestion picked with `choose_suggestion`, along with `send` when the pick sends it. `ExampleCatalogTests.Example_ShouldDocumentTelemetry_WhenAComponentCountsUses`
- [x] The chosen files are a list named "Attachments" (`Labels.Attachments`). `TbChatTests.Attach_ShouldListTheChosenFilesInANamedChipGroup_WhenFilesAreChosen`
- [x] Screen readers hear how many files were added and why any was left out, and the attach button is described by the reasons. `TbChatTests.Attach_ShouldLeaveOutEachFilePastALimitAndSayWhy_WhenTheChatHasLimits`
- [x] The suggestions are a group named "Suggestions" (`Labels.Suggestions`), and each suggestion is named by its text. `TbChatTests.Suggestions_ShouldRaiseOnSuggestionWithTheText_WhenOneIsPicked`
- [x] Removing a chosen file moves focus to the file in its place, or the one before it, and removing the only one left moves it to the message box, never to the page. `ChatTests.Attach_ShouldMoveFocusToTheNextFileThenTheBox_WhenAttachmentsAreRemoved`

## Not applicable

- Arrow keys between messages: the feed pattern leaves them to scrolling and to the controls inside each message.
- Editing or deleting a sent message: the app owns its messages, and can offer that in a `MessageEndTemplate`.
