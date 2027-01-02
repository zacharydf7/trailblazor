# Code field

Pattern: none in the Authoring Practices; a single text input like the [text field](text-field.md), not one per box, so the code has one name

Familiar apps: the sign-in code steps of banking apps, GitHub's two-factor prompt and the phone-number check in messaging apps

## Keyboard

- [x] Typing fills the boxes in turn, and a key outside the code's characters, such as a letter in a code of digits, does nothing, even with the caret mid-code. `CodeFieldTests.Field_ShouldTakeOnlyTheCodesCharacters_WhenTyped`
- [x] A `Masked` field shows dots for what's typed, and still takes only the code's characters. `CodeFieldTests.Masked_ShouldTakeOnlyTheCodesCharactersWhileHidingThem_WhenTyped`
- [x] Backspace removes the character before the caret, whichever box it is in. `CodeFieldTests.Field_ShouldTakeOnlyTheCodesCharacters_WhenTyped`
- [x] Typing the last character raises `OnComplete`, and so does changing a full code to another or retyping its last character after deleting it, but not an input that leaves the full code unchanged. `TbCodeFieldTests.Input_ShouldKeepOnlyTheCodesCharactersAndRaiseOnComplete_WhenTyped`, `TbCodeFieldTests.Input_ShouldRaiseOnCompleteAgain_WhenAFullCodeChangesToAnother`, `TbCodeFieldTests.Input_ShouldRaiseOnCompleteAgain_WhenTheLastCharacterIsDeletedAndRetyped`
- [x] A code of letters and digits shows them in capitals. `TbCodeFieldTests.Input_ShouldTakeLettersInCapitals_WhenLettersAreAllowed`
- [x] Digits from another number system, such as Arabic-Indic, Persian or full-width ones, count as 0 to 9, whether typed, pasted or composed. `CodeFieldTests.Field_ShouldTakeEachDigitAsItsAsciiDigit_WhenTypedOrComposedInAnotherScript`, `TbCodeFieldTests.Input_ShouldTakeEachDigitAsItsAsciiDigit_WhenTypedInAnotherScript`
- [x] Enter commits text the field's script put in, such as the "246" it keeps from a pasted "24-6", so a form's submit sees a partial code as incomplete and doesn't go through. Enter that ends an input method's composition commits nothing. `CodeFieldTests.Enter_ShouldShowThatThePastedCodeIsIncompleteAndNotSubmit_WhenItsScriptPutTheTextIn`, `CodeFieldTests.Enter_ShouldCommitNothing_WhenItEndsAComposition`

## Pointer

- [x] A paste keeps only the code's characters, so "123-456" fills six digit boxes, and a read-only field takes none. `CodeFieldTests.Paste_ShouldKeepOnlyTheDigits_WhenTheCodeHasADash`, `TbCodeFieldTests.Input_ShouldLeaveTheValue_WhenTheFieldIsReadOnly`
- [x] On a static page, the library's script filters typing and pasting as on an interactive page, so "123 456" pasted or "123-456" typed posts all six digits rather than the first six characters. `CodeFieldTests.Field_ShouldPostEveryDigit_WhenAGroupedCodeIsPastedOnAStaticPage`, `CodeFieldTests.Field_ShouldPostEveryDigit_WhenAGroupedCodeIsTypedOnAStaticPage`
- [x] On a static page, the script capitalizes letters as they're typed or pasted and leaves the caret where it was, so the form posts the code as the field shows it. `CodeFieldTests.Field_ShouldPostCapitals_WhenLettersAreTypedAndPastedOnAStaticPage`
- [x] In forced-colors mode, the boxes are drawn in the system's text color. `CodeFieldTests.Field_ShouldDrawItsSlotsInTheTextColor_WhenColorsAreForced`

## Touch

- [x] The input asks for a one-time code, so a phone offers one it received, and a code of digits brings up a number keyboard. `TbCodeFieldTests.Render_ShouldOfferOneInputForAOneTimeCode_WhenShown`
- [ ] A code offered from a text message fills the field on a real phone. UNCONFIRMED

## Focus

- [x] Clicking the label focuses the input. `TbCodeFieldTests.Render_ShouldOfferOneInputForAOneTimeCode_WhenShown`
- [x] In forced colors, the field keeps its border around the boxes. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Screen readers

- [x] A `Masked` field is a password input, so screen readers don't read out what's typed. `TbCodeFieldTests.Render_ShouldMakeTheInputAPasswordField_WhenMasked`
- [x] The whole code has one name, its label, and is read as one value. `TbCodeFieldTests.Render_ShouldOfferOneInputForAOneTimeCode_WhenShown`
- [x] The input is described by its length, such as "6 digits" or "8 characters", which otherwise only its boxes show. `Labels.Length` and `Labels.Incomplete` reword the description and the error. `TbCodeFieldTests.Render_ShouldDescribeTheInputByItsLength_WhenShown`, `TbCodeFieldTests.Labels_ShouldWordTheLengthAndTheIncompleteMessage_WhenGiven`
- [x] A partly typed code is invalid and says how many characters it needs once the field commits, not while it is typed. `TbCodeFieldTests.Validate_ShouldAskForEveryCharacter_WhenAPartlyTypedCodeCommits`
- [x] A code that arrives without typing, such as from a static form post, is invalid when it's short or holds other characters. `TbCodeFieldTests.Form_ShouldBeInvalid_WhenTheCodeArrivesShortOrWithOtherCharacters`
- [x] Removing the field from a form takes its errors with it. `TbCodeFieldTests.Dispose_ShouldLeaveTheFormValid_WhenAFieldWithAnErrorIsRemoved`

## Testing helpers

- [x] A complete code's commit counts once the app's `OnComplete` has finished, so Playwright's `EnterAsync` waits for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenACallbackComesApartFromTheChange`

## Telemetry

- [x] With a `TelemetryName`, typed text counts one `change` once it's committed, when the field is left or Enter is pressed, not one for each key, even with `UpdateOnInput`, or once the whole code is typed, before `OnComplete`, with nothing more on leaving; text typed back to what it was, a value the app sets, a form reset or a smart paste counts nothing. `FieldTelemetryTests.CodeField_ShouldCountACompleteCodeOnce_WhenItIsTypedAndTheFieldIsLeftLater`, `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- A box per character, each its own input: screen readers would read six fields with one character each, and paste and autofill would need rebuilding by hand.
