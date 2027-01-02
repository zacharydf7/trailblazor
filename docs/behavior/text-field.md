# Text field

Pattern: none in the Authoring Practices; a native `<input>` or `<textarea>` with its own browser behavior

Familiar apps: any web form, Windows and macOS text boxes, the search box in a mail app

## Keyboard

- [x] Enter in a single-line field commits the text and submits its form. `FormTests.Form_ShouldSubmit_WhenEnterIsPressedInASingleLineField`
- [x] Enter in a single-line field raises `OnEnter` after the value updates, and only for an Enter pressed in the field. `TextFieldTests.OnEnter_ShouldSeeTheTypedValue_WhenEnterIsPressedBeforeTheFieldLosesFocus`, `TextFieldTests.OnEnter_ShouldStaySilent_WhenEnterWasPressedOutsideTheField`
- [x] Enter in a text area adds a line. `TbTextField.razor`
- [x] Tab out of the field commits the text. `TextFieldTests.TextField_ShouldUpdateAtOnce_WhenEnterOrLeavingTheFieldEndsTheDelay`
- [x] With `UpdateDelay`, quick typing sends the server only the text typed before the pause. `TextFieldTests.TextField_ShouldSendOnlyTheTextTypedBeforeAPause_WhenGivenAnUpdateDelay`
- [x] A hotkey pressed in the field during its `UpdateDelay` runs after the value has updated. `TextFieldTests.TextField_ShouldUpdateBeforeTheHotkeysPress_WhenOneIsPressedDuringTheDelay`
- [x] Keystrokes aren't lost while updates are slow to come back. `TextFieldTests.TextField_ShouldKeepEveryKeystroke_WhenEachUpdateIsSlowToComeBack`
- [x] Tab reaches the clear button, and Enter or Space presses it. `TbTextField.razor`
- [x] Tab reaches the show-password button, and Enter or Space shows or hides the password. `TbTextField.razor`
- [x] In a mask, typing or deleting mid-text keeps the caret in place. `TextFieldTests.TextField_ShouldKeepTheCaretInPlace_WhenADigitIsTypedOrDeletedMidMask`
- [x] In a mask, Backspace just after a literal removes the character before it. `text-mask.js`
- [x] In a mask, Enter that ends an input method's composition commits nothing; the next Enter commits. `TextFieldTests.TextField_ShouldCommitOnlyAfterTheComposition_WhenEnterEndsOneInAMaskedField`
- [x] In a mask with optional slots, the text is complete without them, the literals before them show once something is typed into them, and typing mid-text or deleting from the end keeps the caret in place. `TextFieldTests.TextField_ShouldFillOptionalSlotsAndKeepTheCaret_WhenTheMaskHasOptionalSlots`, `TextMaskTests.Fit_ShouldBeCompleteWithOrWithoutTheOptionalSlots_WhenGivenEachOptionalToken`
- [x] With `Masks`, typing switches to the pattern the text fits as each character arrives, also for a character typed at the start, and the caret stays after it. `TextFieldTests.TextField_ShouldSwitchMasksAsTheUserTypes_WhenGivenMasks`
- [x] With `Masks`, the separators the current pattern shows don't hold the text in it, so a number that outgrows `000-0000` moves to `(000) 000-0000`, and a pattern the text fills wins a tie. `TextFieldTests.TextField_ShouldMoveToTheLongerMask_WhenTypingOutgrowsTheMaskWhoseSeparatorsItShows`, `TextMaskTests.Fit_ShouldFitTheTextAsTheSharedCaseSays_WhenGivenASharedCase`
- [x] A token pattern JavaScript can't read throws an error that names the token and its pattern. `TextFieldTests.Mask_ShouldThrowNamingTheToken_WhenJavaScriptCantReadItsPattern`
- [x] A `MaskToken`'s case change applies to typed, pasted and composed text, and Enter that ends the composition commits nothing; the next Enter commits. `TextFieldTests.TextField_ShouldFitComposedTextAndCommitAfterTheComposition_WhenATokenChangesCase`, `TextFieldTests.TextField_ShouldFitPastedTextToTheMaskItMatches_WhenGivenMasksOptionalSlotsOrTokens`, `TextFieldMaskTests.Change_ShouldTakeTheCharacterInTheTokensCase_WhenATokenChangesCase`
- [x] The field throws for a `Mask` given with `Masks`, an empty `Masks`, a `\` or `?` token, or a token pattern .NET can't read. `TextFieldMaskTests.Render_ShouldThrow_WhenGivenAMaskAndMasks`, `TextMaskTests.Constructor_ShouldThrow_WhenATokenIsACharacterTheMaskUsesItself`, `TextMaskTests.Constructor_ShouldThrow_WhenGivenNoPatternsOrATokenPatternThatIsntARegularExpression`
- [x] The placeholder shows the first pattern's slots as underscores, optional ones included. `TextMaskTests.Hint_ShouldShowTheFirstMasksSlotsAsUnderscores_WhenSlotsAreOptional`, `TextFieldMaskTests.Render_ShouldShowEachValueFittedToTheMaskItMatches_WhenThePageIsStaticAndGivenMasks`
- [x] The browser's script fits text as the server does, for every shared case of optional slots, tokens and alternatives. `TextFieldTests.Mask_ShouldFitEachSharedCaseAsTheServerDoes_WhenGivenTheSharedCases`, `TextMaskTests.Fit_ShouldFitTheTextAsTheSharedCaseSays_WhenGivenASharedCase`
- [x] In a mask, leaving the field commits the text the mask rewrote, even after Enter committed earlier in the same focus, so a short number pasted after Enter still says it's short. If the field already had focus when the mask attached, leaving it unchanged commits nothing. `TextFieldTests.TextField_ShouldCommitTheTextTheMaskRewrote_WhenEnterCommittedEarlierInTheSameFocus`, `TextFieldTests.Mask_ShouldCommitNothing_WhenItAttachesToAFocusedFieldThatIsLeftUnchanged`
- [x] With `Format` or `Culture`, the value shows in that format and culture and typed text is read back the same way; a date is read only in its format, so its day and month can't swap, though one digit is allowed where the format has two. A pasted value keeps what the format would round off. A static page keeps the invariant culture its form post needs. `TbTextFieldTests.Format_ShouldShowTheDateInItAndReadItBack_WhenGivenADateFormat`, `TbTextFieldTests.Format_ShouldShowAndReadEachDateType_WhenGivenATimeOrDateFormat`, `TbTextFieldTests.Format_ShouldReadAStandardFormatAsTheCultureWritesIt_WhenGivenOne`, `TbTextFieldTests.Culture_ShouldShowTheNumberInItAndReadItBack_WhenGivenAGermanCulture`, `TbTextFieldTests.Paste_ShouldKeepWhatTheFormatRoundsOff_WhenTheFieldHasAFormat`, `TbTextFieldTests.Format_ShouldLeaveTheInvariantText_WhenThePageIsStatic`
- [x] A field bound to a number or a date reads any script's digits, and one bound to text keeps them. `TbTextFieldTests.Change_ShouldReadAnyDigitsButKeepThemInText_WhenTypedInAnotherScript`
- [x] A time typed as Canadian French writes it, such as 21 h 45, keeps its minutes. `TbTextFieldTests.Change_ShouldKeepTheMinutes_WhenATimeIsTypedAsCanadianFrenchWritesIt`
- [x] In a read-only field, the keys move the caret but change nothing. `ReadOnlyTests.ReadOnlyField_ShouldKeepItsValueButTakeFocus_WhenTheUserTriesToEditIt`
- [ ] In Safari, Enter in a masked field commits the fitted text before `OnEnter` runs or the form submits; `TextFieldTests.OnEnter_ShouldSeeTheFittedText_WhenEnterIsPressedInAMaskedField` checks it once WebKit runs it. UNCONFIRMED
- [x] Typed text runs the way its first letter does, whichever way the page runs, and lines up on the right of a right-to-left page, digits included. A `dir` on the field turns this off, and an empty field still shows its placeholder. `TextDirectionTests.Text_ShouldRunTheWayItsFirstLetterDoes_WhenThePageRunsTheOtherWay`, `TextDirectionTests.Text_ShouldRunTheAppsWay_WhenTheFieldHasADirectionOfItsOwn`, `TextDirectionTests.Placeholder_ShouldStillShow_WhenAnEmptyFieldIsOnARightToLeftPage`

## Pointer

- [x] Clicking the label focuses the input. `TbTextFieldTests.Render_ShouldLinkTheLabelAndHelperToTheInput_WhenBothAreSet`
- [x] Clicking anywhere in the box outside its controls, such as its padding or a start icon, focuses the input, also when something around the field can take the focus itself, such as a tab's or a dock's panel. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsPressed`, `FieldBoxTests.Box_ShouldFocusItsInput_WhenSomethingAroundTheFieldCanTakeTheFocusToo`, `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsStartIconIsPressed`
- [x] The clear button empties the field and puts focus back in the input. `TextFieldTests.TextField_ShouldEmptyAndKeepFocus_WhenTheClearButtonIsPressed`
- [x] Typing and pasting stop at `MaxLength`, and the counter follows each keystroke with no round trip, even while `UpdateDelay` holds the text back. `TextFieldTests.TextField_ShouldCountEachKeystrokeAndStopAtTheLimit_WhenItShowsACount`
- [x] As the text nears the limit, the field announces the characters left at 20 and 0, once each. `TextFieldTests.TextField_ShouldAnnounceTheCharactersLeft_WhenTheTextReachesAThreshold`
- [x] The counter follows the server's text after typing, such as when the clear button empties the field, a commit writes the value back or the app sets new text. `TextFieldTests.TextField_ShouldCountTheServersText_WhenTheServerChangesItAfterTyping`, `TextFieldTests.TextField_ShouldCountTheServersText_WhenACommitKeepsTheValue`, `TextFieldTests.TextField_ShouldCountTheServersText_WhenTheAppSetsTextOfTheSameLengthWhileTyping`
- [x] A longer value set from code shows an error and blocks the form. `TbTextFieldTests.Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength`
- [x] A line break counts as one character toward the count and `MaxLength`, also in a value that holds it as two, as a static form posts it. `TbTextFieldTests.Submit_ShouldCountALineBreakAsOneCharacter_WhenTheValueWritesItAsTwo`
- [x] With `ConvertEmptyStringToNull`, on the field or for the whole app, deleting the text gives `null` in place of an empty string, in a mask too. The field's own setting wins. `TbTextFieldTests.Change_ShouldGiveNullForAnEmptiedText_WhenTheFieldOrElseTheAppConvertsIt`, `TbTextFieldTests.Change_ShouldGiveNullForAnEmptiedMask_WhenTheFieldConvertsIt`
- [x] The clear button shows only for text that can change, and not on a static page; the `End` content's components stay as it comes and goes. `TbTextFieldTests.Render_ShouldShowTheClearButtonOnlyForTextThatCanChange_WhenClearable`, `TbTextFieldTests.Render_ShouldLeaveOutTheClearButton_WhenThePageIsStatic`, `TbTextFieldTests.Render_ShouldKeepTheEndContentsComponents_WhenTheClearButtonComesAndGoes`
- [x] The show-password button shows and hides the password, leaving focus and the selection in the input. `TextFieldTests.TextField_ShouldKeepFocusAndTheSelection_WhenTheShowPasswordButtonIsPressed`
- [x] A read-only or disabled field hides its password and disables the show-password button. `TbTextFieldTests.Render_ShouldHideThePasswordAndTurnTheButtonOff_WhenTheFieldCantChange`
- [x] On a static page, the show-password button shows and hides the password and updates its pressed state and icon. `TextFieldTests.TextFieldLocator_ShouldShowAndHideThePassword_WhenThePageIsStatic`, `TbTextFieldTests.Render_ShouldAddAShowPasswordButton_WhenRevealableOnAStaticPage`
- [x] A field shows Edge's own show-password button only when it has none of its own and nothing else in the `End` slot. `trailblazor.css`
- [x] Pasted text fits the mask, and a short paste says so. `TextFieldTests.TextField_ShouldFitPastedTextAndFlagAShortOne_WhenItHasAMask`
- [x] A mask takes a digit of any script as 0 to 9, unless the slot's own pattern takes it as it is. `TextFieldTests.Mask_ShouldFitEachSharedCaseAsTheServerDoes_WhenGivenTheSharedCases`, `TextMaskTests.Fit_ShouldFitTheTextAsTheSharedCaseSays_WhenGivenASharedCase`
- [x] Pasted text fits the one of the `Masks` it matches, fills optional slots past words such as "ext.", and takes a token's case. `TextFieldTests.TextField_ShouldFitPastedTextToTheMaskItMatches_WhenGivenMasksOptionalSlotsOrTokens`
- [x] On a static page, a posted value shows fitted to the one of the `Masks` it matches. `TextFieldMaskTests.Render_ShouldShowEachValueFittedToTheMaskItMatches_WhenThePageIsStaticAndGivenMasks`, `TextMaskTests.Fit_ShouldChooseTheCardsMaskFromItsFirstDigits_WhenAStaticPostSendsTheTextAsTyped`
- [x] Text that doesn't parse stays in the input with its message, so it can be fixed. `TextFieldTests.TextField_ShouldKeepTheTextAndExplain_WhenTheTextDoesNotParse`
- [x] An error message keeps its line breaks, as plain info text does. `TextFieldTests.Error_ShouldKeepTheMessagesLineBreaks_WhenItHasTwoLines`

- [x] `Copyable` adds a button at the end that copies the text, heard with the field's visible label. `TbCopyButtonTests.Copyable_ShouldCopyTheFieldsText_WhenTheTextFieldsButtonIsPressed`
- [x] An inline AI prompt in `End` opens under the field's box, and Accept puts its suggestion in as typed text, with the focus back in the field; its button is off while the field is disabled or read-only. `AiPromptInlineTests.Open_ShouldShowThePromptUnderTheFieldWithTheFocusInIt_WhenItsButtonIsPressed`, `TbAiPromptInlineTests.Accept_ShouldPutTheSuggestionInTheFieldAndClose_WhenPressed`, `TbAiPromptInlineTests.Open_ShouldBeOff_WhenTheFieldIsDisabledOrReadOnly`

## Touch

- [x] A tap on the box's padding focuses the input. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsTapped`
- [x] A tap focuses the native input and opens the on-screen keyboard, which `Type` chooses. `TbTextField.razor`
- [ ] A tap on the show-password button keeps the on-screen keyboard open. UNCONFIRMED
- [x] A mask of digits asks for the number keyboard. `TextFieldMaskTests.Render_ShouldShowTheValueInTheMaskAndHintItsShape_WhenGivenAMask`

## Focus

- [x] The whole box shows the focus ring while focus is inside it. `trailblazor.css`
- [x] A text area's scrollbar and resize handle are at the box's edge, unless `End` content or a clear or copy button follows the text. `FieldSizeTests.TextArea_ShouldReachItsBoxsEndWithItsTextStillInset_WhenNothingIsAfterIt`
- [x] A disabled field can't take focus. `TbTextField.razor`
- [x] A read-only field takes focus, and its text can be selected. `ReadOnlyTests.ReadOnlyField_ShouldKeepItsValueButTakeFocus_WhenTheUserTriesToEditIt`
- [x] `FocusAsync` moves focus to the input. `FieldFocusTests.FocusAsync_ShouldMoveFocusToTheFieldsInput_WhenCalled`
- [x] `SelectTextAsync` moves focus and selects all the text. `FieldFocusTests.SelectTextAsync_ShouldFocusTheFieldAndSelectAllItsText_WhenCalled`
- [x] `AutoFocus` takes focus as the field appears, unless the user is typing in another field. `FieldFocusTests.AutoFocus_ShouldLeaveFocusInTheFieldTheUserIsTypingIn_WhenAnotherFieldAppears`
- [x] `AutoFocus` takes focus as a static page loads, with no circuit. `FieldFocusTests.AutoFocus_ShouldFocusTheField_WhenThePageIsStatic`, `FieldFocusTests.AutoFocus_ShouldFocusTheField_WhenEnhancedNavigationReachesAStaticPage`
- [x] In forced colors, the box keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`
- [x] A masked field is described by its format in words, such as "Enter it as (123) 456-7890.", while no error message shows, and a partly filled one says it isn't complete and how to enter it. `TextFieldMaskTests.Render_ShouldDescribeTheFormatInWords_WhenMasked`, `TextFieldMaskTests.Change_ShouldSayTheFieldIsntCompleteAndKeepTheText_WhenSlotsAreEmpty`
- [x] With `Masks`, the description and the incomplete message say every format, as in "Enter it as 3412 345678 90123 or 1234 5678 9012 3456." `TextFieldMaskTests.Render_ShouldDescribeEveryMasksFormat_WhenGivenMasks`, `TextFieldMaskTests.Change_ShouldSayEveryFormat_WhenTheTextFillsNoMask`
- [x] With no helper text, message, count or mask, the input has no `aria-describedby`, rather than an empty one, on a static page too. `ComponentContractTests.Render_ShouldLeaveAriaDescribedByOff_WhenNothingDescribesAnElement`
- [x] `HelperContent` shows in place of `HelperText` on any field, and describes the input as it does. `TbTextFieldTests.HelperContent_ShouldShowInPlaceOfTheHelperTextAndDescribeTheInput_WhenSet`
- [x] In the texts under a field, a word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`

## Telemetry

- [x] With a `TelemetryName`, typed text counts one `change` once it's committed, when the field is left or Enter is pressed, not one for each key, even with `UpdateOnInput`; text typed back to what it was, a value the app sets, a form reset or a smart paste counts nothing. `FieldTelemetryTests.TextField_ShouldCountOneChangeWithoutTheValue_WhenTheUserCommitsANewValue`, `FieldTelemetryTests.TextField_ShouldCountTheTypingOnceOnCommitNotPerKey_WhenItUpdatesOnInput`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTypingIsUndoneBeforeTheCommit`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`
- [x] A value its validation refuses still counts its `change`, and isn't counted in `trailblazor.control.failed`. `FieldTelemetryTests.TextField_ShouldCountTheChangeButNoFailure_WhenItsValidationFails`

## Testing helpers

- [x] A field with an `OnEnter` counts in `data-enter` each Enter whose `OnEnter` has finished, and `PressEnterAsync` waits for it, even when Enter first commits typed text. `TbTextFieldTests.PressEnter_ShouldRaiseOnEnterAndCountIt_WhenTheFieldHasOne`, `TextFieldTests.Helper_ShouldPressEnterAndWaitForOnEnter_WhenTheFieldHasOne`, `HelperWaitTests.TextField_ShouldReturnOnceOnEnterHasRun_WhenEnterAlsoCommitsTypedText`

## Not applicable

- Escape: a plain text box has no action for it. A browser's search box may clear on it, and `Clearable` adds a button.
- Ctrl+Enter to submit from a text area: a chat convention, which an app can add.
