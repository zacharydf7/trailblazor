# Toast

Pattern: none; a toast is read out through live regions, as an
[alert](https://www.w3.org/WAI/ARIA/apg/patterns/alert/) is

Familiar apps: Gmail's Undo bar, Android snackbars, Windows and macOS notifications

## Keyboard

- [x] F8 moves focus to the newest toast's first button. Each toast carries the order it was shown in, so F8 finds the newest with `NewestFirst` too, and at whichever position it shows. `ToastTests.Toaster_ShouldTakeFocusOnF8AndGiveItBackOnEscape_WhenAToastIsOpen`, `ToastTests.Toaster_ShouldTakeFocusToTheNewestToastAtAnyPosition_WhenF8IsPressed`, `ToastServiceTests.NewestFirst_ShouldOrderTheToasts_WhenSetOrNot`, `toaster.js`
- [x] Escape sends focus back to where it was and leaves the toast open. `ToastTests.Toaster_ShouldTakeFocusOnF8AndGiveItBackOnEscape_WhenAToastIsOpen`
- [x] F8 with no toast open, or with a modifier key, is left to the browser. `toaster.js`
- [x] Enter on the close button closes the toast and gives focus back. `ToastTests.Toaster_ShouldGiveFocusBack_WhenTheFocusedToastIsDismissed`
- [x] In a modal, F8 and Escape stay in the dialog and don't close it. `ToastTests.Toaster_ShouldAnnounceAndGiveFocusBackInsideTheDialog_WhenShownFromAModal`
- [x] Escape on a toast reached without F8 hands focus to the dialog around it. `ToastTests.Toaster_ShouldHandFocusToTheDialog_WhenEscapeIsPressedOnAToastReachedWithoutF8`

## Pointer

- [x] The close button, named "Close", closes the toast, which fades out of reach. `ToastTests.Toast_ShouldFadeOutOfReachBeforeItGoes_WhenClosed`
- [x] An action runs and closes the toast. `ToastServiceTests.Action_ShouldRunAndCloseTheToast_WhenClicked`
- [x] Resting on a toast pauses its timer, and leaving resumes it. `ToastTests.Toast_ShouldStayOpen_WhenThePointerRestsOnIt`
- [x] Resting on a toast pauses the others too, so a neighbor timing out doesn't move it from under the pointer. `ToastTests.Toasts_ShouldAllStayOpen_WhenThePointerRestsOnOne`, `ToastServiceTests.Toast_ShouldWaitToStartItsTime_WhenShownWhileTheToasterIsPaused`, `ToastServiceTests.Toast_ShouldStayPaused_WhenThePointerCrossesFromOneToastToAnother`
- [x] A toast shown from a modal can be clicked above it. `ToastTests.Toast_ShouldBeUsableAboveAModalDialog_WhenShownFromIt`
- [x] The gaps between toasts don't block the page. `trailblazor.css`
- [x] A toast at any position, in either text direction, holds still as a modal opens and takes away the page's scrollbar, including one Firefox drew on the left. `ScrollLockTests.Toast_ShouldHoldStill_WhenAModalTakesAwayTheScrollbar`, `ScrollLockTests.Toaster_ShouldHoldStill_WhenAModalTakesAwayTheScrollbarAtAnyPosition`, `ScrollLockTests.Modal_ShouldPadTheLeftEdgeAndMoveToastersThere_WhenTheScrollbarWasOnTheLeft`
- [x] A danger toast stays until dismissed. `ToastServiceTests.Toast_ShouldStayUntilDismissedAndBeAnnouncedAssertively_WhenGivenAnError`
- [x] A toast with an action stays until dismissed, so the action can't time out unseen. `ToastServiceTests.Toast_ShouldStayOpenAndSayItsActionAndKey_WhenGivenAnAction`
- [x] With an `Action` and a `SecondaryAction`, both buttons sit under the message, each runs its own action, and both are read out with the key that reaches them. A `SecondaryAction` alone is the toast's only button, and keeps it open too. `ToastServiceTests.SecondaryAction_ShouldAddASecondButtonAndRunOnItsOwn_WhenClicked`, `ToastServiceTests.SecondaryAction_ShouldActAsTheOnlyAction_WhenThereIsNoOther`, `ToastTests.Toast_ShouldPutItsTwoActionsUnderTheMessage_WhenItHasASecondaryAction`
- [x] With `IToastService.StayOpen`, which an app's settings can offer each user, every toast stays until dismissed, even one with a `Duration` (WCAG 2.2.1). `ToastServiceTests.StayOpen_ShouldKeepEveryToastUntilDismissed_WhenTurnedOn`
- [x] Turning `StayOpen` on while toasts show stops their timers, and turning it off gives each its full time again. Neither reads the toasts out again. `ToastServiceTests.StayOpen_ShouldStopAndRestartTheOpenToastsTimers_WhenSwitchedWhileTheyShow`
- [x] With the app's `Toasts.Duration` null, as `UseTestDefaults()` sets it, a toast stays until dismissed. `TrailblazorOptionsTests.UseTestDefaults_ShouldShowTooltipsAtOnceKeepToastsAndStopCarousels_WhenCalled`
- [x] Toasts past the maximum wait their turn. `ToastServiceTests.Show_ShouldQueueToastsBeyondTheMaximum_WhenMoreAreOpen`
- [x] A danger or warning toast shows at once even when the maximum number of other toasts stays open, and waits only behind the maximum number of danger and warning toasts. The same goes for a waiting toast that an update makes danger or warning. `ToastServiceTests.Show_ShouldShowAnUrgentToastAtOnce_WhenTheMaximumOfOthersStaysOpen`, `ToastServiceTests.Update_ShouldShowAWaitingToastAtOnce_WhenItTurnsUrgent`
- [x] A toast on screen stays until it closes, even when an update makes it less urgent, or makes a waiting one urgent, or a modal opens or closes. `ToastServiceTests.Update_ShouldKeepTheToastsOnScreen_WhenAnUrgentOneTurnsPlain`, `ToastServiceTests.Update_ShouldKeepTheToastsOnScreen_WhenAWaitingOneTurnsUrgent`, `ToastServiceTests.Modal_ShouldShowTheSameToasts_WhenItOpensAndClosesWithMoreThanTheMaximumOnScreen`
- [x] A toast with its own `Position` shows there, in a list of its own with its own maximum, while the others stay at the app's position. `ToastServiceTests.Position_ShouldShowEachPositionsToastsInAListOfItsOwn_WhenToastsAskForOtherPositions`, `ToastTests.Toaster_ShouldTakeFocusToTheNewestToastAtAnyPosition_WhenF8IsPressed`
- [x] An update replaces a toast's options, so one updated without a `Position` moves to the app's position. `ToastServiceTests.Update_ShouldMoveTheToastToTheAppsPosition_WhenItsNewOptionsGiveNone`
- [x] A toast with the same key updates in place and gets its full time again. `ToastServiceTests.Show_ShouldUpdateTheOpenToastAndRestartItsTimer_WhenGivenTheKeyOfOne`
- [x] Dismissing a toast with the mouse leaves focus alone, so the other toasts' timers keep running. `ToastTests.Toasts_ShouldKeepTiming_WhenAnotherIsDismissedWithTheMouse`
- [x] With `ClickRunsAction`, a click on a toast's title or message runs its action and closes it; without it, or without an action, a click there does nothing. `ToastServiceTests.ClickRunsAction_ShouldRunTheActionAndCloseTheToast_WhenItsMessageIsClicked`, `ToastServiceTests.ClickRunsAction_ShouldLeaveTheMessageUnclickable_WhenOffOrTheToastHasNoAction`
- [x] A dialog that opens or closes while no toast shows doesn't call the toaster's script. `ToastServiceTests.Toaster_ShouldLeaveItsScriptAlone_WhenADialogOpensAndClosesWithNoToastShowing`
- [x] `Filled` fills a toast with its tone's color, from its options or the app's settings. `ToastServiceTests.Filled_ShouldFillAToast_WhenTheAppOrItsOptionsSaySo`
- [x] `Changed` is raised as toasts open, change and close. `ToastServiceTests.Changed_ShouldBeRaised_WhenAToastOpensChangesOrCloses`

## Touch

- [x] A tap on the close button, an action, or a `ClickRunsAction` toast's title or message works as a click. `ToastFrame.cs`
- [x] A finger sliding a toast sideways, either way, takes it along, and letting go past a third of its width closes it as the close button does; it keeps going the same way as it fades out. Nothing goes to .NET while it slides. `ToastSwipeTests.Toast_ShouldFollowTheFingerAndCloseAsWithDismiss_WhenSlidPastAThirdOfItsWidth`, `toaster.js`
- [x] A flick closes it short of a third of the way, once it has moved at least 48 pixels. `ToastSwipeTests.Toast_ShouldClose_WhenFlickedShortOfAThirdOfItsWidth`
- [x] Letting go slowly before a third of the way, or after a flick of less than 48 pixels, slides it back, at once under reduced motion, and so does a touch the browser takes over. `ToastSwipeTests.Toast_ShouldSlideBack_WhenLetGoTooSoonOrTheBrowserTakesTheTouchOver`
- [x] Sliding up or down from a toast scrolls the page, in Chromium. `ToastSwipeTests.Toast_ShouldCloseOrLetThePageScroll_WhenARealFingerSlidesItSidewaysOrUp`
- [x] A mouse or pen drag doesn't move a toast, and neither does a finger on an input or a drag surface in its content, such as a slider. `ToastSwipeTests.Toast_ShouldStayPut_WhenAMouseOrPenDragsItOrAFingerDragsASliderInIt`
- [ ] A real swipe on a phone closes a toast, and a real drag up or down scrolls the page. UNCONFIRMED #332
- [x] A tap on a toast doesn't hold the timers, since a finger leaves the toast as it lifts. `ToastTests.Toast_ShouldStillCloseByItself_WhenTapped`

## Focus

- [x] A toast never takes focus by appearing. `ToastTests.Toast_ShouldAppearAnnouncedWithoutTakingFocusAndCloseByItself_WhenShown`
- [x] A toast that covers a control completely as it takes keyboard focus, or once the page has scrolled to it, turns see-through until focus moves on, and is opaque again while the pointer or the focus is on it. A toast that opens over a control already in focus stays opaque, so its message can be read. `ToastTests.Toast_ShouldShowTheControlUnderIt_WhenThatControlTakesKeyboardFocus`, `ToastTests.Toast_ShouldShowTheControlUnderIt_WhenThePageScrollsSmoothlyToIt`, `ToastTests.Toast_ShouldStayOpaque_WhenItOpensOverTheControlThatHasFocus`
- [x] Focus in a toast pauses its timer. `ToastServiceTests.Toast_ShouldKeepItsRemainingTime_WhenTheToasterPausesOrFocusRestsOnIt`
- [x] A toast's time doesn't run out while its tab is hidden. `ToastTests.Toast_ShouldStayOpen_WhileThePageIsHidden`
- [x] While a dock panel is in a browser window of its own, the toasts show in the window the user is working in, with F8 and Escape working there, and go back to the page when the user works there again or that window closes. `DockManagerPopOutTests.Toast_ShouldShowInTheWindowTheUserIsWorkingIn_WhenAPanelIsInAWindowOfItsOwn`, `DockManagerPopOutTests.Toast_ShouldGoWhereTheUserWorks_WhenAPressAKeyOrTheFocusIsInAnotherWindow`, `DockManagerPopOutTests.Toast_ShouldComeBackToItsPlaceOnThePage_WhenTheWindowItShowsInCloses`
- [x] While the toasts show in a dock panel's window, their timers pause when that window is hidden, not when the page is; CI also runs `ToastTests` inside a panel's window. `DockManagerPopOutTests.Toast_ShouldRunItsTime_WhenThePageIsHiddenAndTheUserWorksInAPanelsWindow`, `ToastTests.Toast_ShouldStayOpen_WhileThePageIsHidden`
- [x] A toaster that changes windows forgets that the pointer or the focus was on it, so its toasts' time runs on. `DockManagerPopOutTests.Toast_ShouldRunItsTime_WhenItLeavesTheWindowWhereThePointerAndTheFocusWereOnIt`
- [x] While an element is full screen, the toasts and the announcer's live regions move inside it and work there. They go back to their place when it leaves full screen, even if the element was removed. An image, a video or an `iframe` can't hold them. `ToastTests.Toasts_ShouldBeUsableAndAnnounced_WhenAnElementFillsTheScreen`, `ToastTests.Toasts_ShouldComeBackToThePage_WhenTheElementThatFillsTheScreenIsRemoved`, `full-screen.js`
- [x] Focus on a toast stays there as full screen starts or ends, and Escape still sends it back to where it was. `ToastTests.Toaster_ShouldKeepTheFocus_WhenFullScreenEnds`
- [x] While an element in a modal dialog is full screen, that dialog's toasts and live regions are inside the element; in a non-modal dialog, the page's are. `ToastTests.Toast_ShouldBeUsable_WhenAnElementInAModalDialogFillsTheScreen`, `ToastTests.Toast_ShouldBeUsable_WhenAnElementInANonModalDialogFillsTheScreen`
- [x] In forced colors, each toast has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] The text of a link, or of a hovered or pressed button, in a filled toast has 4.5:1 contrast in every palette and theme (WCAG 1.4.3). `StateContrastTests.Text_ShouldMeetContrastMinimum_WhenItsLinkOrButtonIsInAFilledAlertOrToast`
- [x] A word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`
- [x] The announcer's live regions, which toasts are announced through, aren't atomic, so a screen reader reads only the new message, not the ones still in the region. `AnnouncerTests.AnnouncerHost_ShouldMarkBothRegionsNotAtomic_WhenRendered`
- [ ] With NVDA and Firefox, and VoiceOver and Safari, a second message said within seven seconds of the first is the only one spoken. UNCONFIRMED
- [x] Focus anywhere in the toaster pauses every toast, as the pointer does, so none runs out while a keyboard user reads the others (WCAG 2.2.1). `ToastTests.Toasts_ShouldAllStayOpen_WhenFocusIsOnOne`, `ToastTests.Toasts_ShouldTimeOutAgain_WhenTheFocusedToastIsDismissed`
- [x] With `NewestFirst`, the newest toast is first in the markup too, so Tab and screen readers meet the toasts in the order they show. `ToastServiceTests.NewestFirst_ShouldOrderTheToasts_WhenSetOrNot`

## Testing helpers

- [x] `ToneAsync` reads a toast's tone. `ToneTests.ToneAsync_ShouldReadAToastsTone_WhenItShows`, `ToneTests.ToneAsync_ShouldReadEachComponentsTone_WhenAskedByItsHelper`

## Not applicable

- Escape dismissing a toast: it only sends focus back, so it can't close a message by accident.
- F8 moving on to older toasts: from the newest one's button, Shift+Tab goes through the older toasts, or Tab with `NewestFirst`, and Tab or Shift+Tab reaches the other positions' lists, which come top positions first.
