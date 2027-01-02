# Popconfirm

Pattern: none of its own; it is a [popover](popover.md), a non-modal dialog opened by its trigger, holding a question
and two buttons

Familiar apps: the "Delete this?" bubble beside a row's delete button in admin dashboards, GitHub's confirmations
beside a button

## Keyboard

- [x] Enter on the trigger opens the confirmation with focus on Cancel, Tab moves to the confirm button, and Enter there confirms and gives focus back to the trigger. `PopconfirmTests.Popconfirm_ShouldStartOnCancelAndConfirmWithTheKeyboard_WhenOpenedWithEnter`
- [x] An Enter held on the trigger opens the confirmation without answering it, and one held on an answer doesn't open it again. `DialogHeldEnterTests.Popconfirm_ShouldWaitForAnAnswer_WhenEnterIsHeldOnItsButton`, `DialogHeldEnterTests.Popconfirm_ShouldStayClosed_WhenEnterIsHeldOnItsConfirmButton`
- [x] Escape cancels and gives focus back to the trigger. `PopconfirmTests.Popconfirm_ShouldCancelAndGiveFocusBack_WhenEscapeIsPressed`
- [x] Tab past the confirm button closes the confirmation, which counts as canceling. `PopconfirmTests.Popconfirm_ShouldCancel_WhenTabLeavesThePanel`
- [x] Space on the trigger opens it, as on a popover. `TbPopover.razor`
- [x] A disabled popconfirm's built-in trigger with a `DisabledReason` stays a tab stop, marked `aria-disabled` and described by the reason, and opens nothing. `TbPopconfirmTests.Render_ShouldSayWhyTheTriggerIsOff_WhenDisabledWithAReason`

## Pointer

- [x] Clicking the cancel button closes the confirmation and raises `OnCancel`. `TbPopconfirmTests.Cancel_ShouldCloseAndRaiseOnCancel_WhenClicked`, `PopconfirmTests.Helper_ShouldCancel_WhenCancelAsyncIsCalled`
- [x] Clicking elsewhere cancels. `PopconfirmTests.Popconfirm_ShouldCancel_WhenAClickLandsElsewhere`
- [x] The confirm button shows it's busy, and Cancel is off, until `OnConfirm` finishes; then the confirmation closes. `TbPopconfirmTests.Confirm_ShouldBeBusyUntilOnConfirmFinishesAndThenClose_WhenClicked`, `TbPopconfirmTests.Confirm_ShouldStayOpenAndBusy_WhenAParentThatDoesntBindOpenRendersAgain`, `PopconfirmTests.Popconfirm_ShouldStayOpenAndBusyUntilASlowConfirmFinishes_WhenConfirmed`

## Touch

- [x] Tapping the trigger and the buttons does what clicking does, and tapping elsewhere cancels, through the browser's popover handling. `TbPopover.razor`

## Focus

- [x] A control outside the confirmation that takes focus after the confirmation starts to close keeps it, as with a popover. `popover.js`
- [x] The confirmation is a dialog named by its question and described by its description, and its Cancel button comes first. `TbPopconfirmTests.Render_ShouldDescribeThePanelByItsDescription_WhenItHasOne`, `TbPopconfirmTests.Render_ShouldNameThePanelByItsQuestionAndPutCancelFirst_WhenCalled`
- [x] The trigger is named by its `Label`, with an `Icon` shown before it, or by `AriaLabel` when it shows only an `Icon`. `TbPopconfirmTests.Render_ShouldShowTheIconBesideTheLabel_WhenGivenBoth`, `TbPopconfirmTests.Render_ShouldNameItselfInTheError_WhenAnIconTriggerHasNoLabelOrAriaLabel`
- [x] With `AttachOnFirstUse`, the script starts when the trigger is first focused, pointed at or clicked, or the app opens the confirmation. `TbPopconfirmTests.AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet`
- [x] Closing the confirmation by any answer gives focus back to the trigger. `PopconfirmTests.Popconfirm_ShouldStayOpenAndBusyUntilASlowConfirmFinishes_WhenConfirmed`, `PopconfirmTests.Popconfirm_ShouldCancelAndGiveFocusBack_WhenEscapeIsPressed`
- [x] When confirming removes the trigger, such as with its row, at once or just after the confirmation closes, focus moves to the first control in what took its place, such as the next row, or the one before when the last row went. With no control left in the list, focus goes to the list if it has a `tabindex`, and to the page if not. `FocusFallbackTests.Popover_ShouldFocusTheNextRow_WhenAButtonInItRemovesTheRowItIsIn`, `focus-scope.js`
- [x] In forced colors, the confirmation has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Not applicable

- Keeping Tab inside the confirmation: it's non-modal, like a popover, so Tab moves on and cancels. For a decision that blocks the page, use a dialog's `ConfirmAsync`.
- Opening on hover: a question about an action opens only when the user asks for it.
