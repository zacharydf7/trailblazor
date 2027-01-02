# Alert

Pattern: [Alert](https://www.w3.org/WAI/ARIA/apg/patterns/alert/)

Familiar apps: the banners at the top of a settings page or a form that failed to save

## Keyboard

- [x] Tab reaches the alert's actions and then its close button. `TbAlert.razor`
- [x] Enter on the close button closes it. `FeedbackTests.Alert_ShouldClose_WhenItsCloseButtonIsActivatedByKeyboard`

## Pointer

- [x] A click on the close button asks to close the alert. `TbAlertTests.Click_ShouldRaiseOnClose_WhenTheCloseButtonIsClicked`
- [x] With no `OnClose` there is no close button. `TbAlertTests.Render_ShouldBeAPoliteInfoAlertWithoutAClose_WhenNoParametersAreSet`

## Touch

Nothing of its own. The close button and actions are native buttons, so a tap is a click.

## Focus

- [x] An alert that appears doesn't take focus. `TbAlert.razor`
- [x] Screen readers hear a danger or warning alert at once, without focus moving. `TbAlertTests.Render_ShouldUseTheAlertRole_WhenGivenAnUrgentTone`
- [x] Other tones are polite. `TbAlertTests.Render_ShouldBeAPoliteInfoAlertWithoutAClose_WhenNoParametersAreSet`
- [x] The close button has a name. `TbAlertTests.Click_ShouldRaiseOnClose_WhenTheCloseButtonIsClicked`
- [x] In forced colors, a soft or filled alert has a border on every side, since its fill is dropped there; the start bar stays. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`
- [x] The text of a link, or of a hovered or pressed button, in a filled alert has 4.5:1 contrast in every palette and theme (WCAG 1.4.3). `StateContrastTests.Text_ShouldMeetContrastMinimum_WhenItsLinkOrButtonIsInAFilledAlertOrToast`
- [x] A word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`
- [x] A `role` the app passes, such as `note` for an alert that's part of the page's content, replaces the live role, so a standing warning isn't read out as the page loads. `TbAlertTests.Render_ShouldKeepTheConsumerRole_WhenRoleIsPassed`

## Testing helpers

- [x] `Tone` reads an alert's tone. `ToneTests.Tone_ShouldReadAComponentsTone_WhenItHasOne`, `ToneTests.ToneAsync_ShouldReadEachComponentsTone_WhenAskedByItsHelper`

## Not applicable

- Moving focus when an alert closes: only the app knows what should take it, and the browser keeps Tab in place.
- Closing by itself after a time: an alert stays until it's closed, and a toast is for messages that go away.
- Escape closing it: the alert pattern has no keys, and an alert doesn't hold focus the way a dialog does.
