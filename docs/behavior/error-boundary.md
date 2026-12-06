# Error boundary

Pattern: [Alert](https://www.w3.org/WAI/ARIA/apg/patterns/alert/), for the message it shows once it catches an error

Familiar apps: a dashboard card that says it couldn't be shown with a Retry button, while the rest of the dashboard works

## Keyboard

Nothing of its own: it handles no keys, and its Retry button is a native button in the tab order.

## Pointer

- [x] Retry renders the content again, and shows the message again when the content throws again. `TbErrorBoundaryTests.Retry_ShouldRenderTheContentAgain_WhenPressed`, `TbErrorBoundaryTests.Retry_ShouldShowTheMessageAgain_WhenTheContentThrowsAgain`, `ErrorBoundaryTests.TbErrorBoundary_ShouldShowItsMessageAndTheContentAgain_WhenRetryIsPressed`
- [x] Retry starts the base's error count over, so `MaximumErrorCount` caps errors between retries. `TbErrorBoundaryTests.Retry_ShouldStartTheErrorCountOver_WhenPressed`
- [x] `OnRecovered` runs once the content has rendered again after Retry or the app's own `Recover()`, so the app can move focus into it. Content that fails as it renders raises nothing; content that fails later, such as after an await, can still show the message again after `OnRecovered`. `TbErrorBoundaryTests.OnRecovered_ShouldBeRaisedOnceTheContentShowsAgain_WhenRetryIsPressed`, `TbErrorBoundaryTests.OnRecovered_ShouldBeRaisedOnceTheContentShowsAgain_WhenTheAppCallsRecover`, `TbErrorBoundaryTests.OnRecovered_ShouldNotBeRaised_WhenTheContentRendersWithoutAnError`, `TbErrorBoundaryTests.OnRecovered_ShouldNotBeRaised_WhenTheContentThrowsAgain`
- [x] After Retry, focus moves to the report in the Catching an error example. `ErrorBoundaryScenarioTests.TrailReport_ShouldShow_WhenRetriedAfterTheFirstReadFails`

## Touch

Nothing of its own: it holds no gestures, only its Retry button.

## Focus

- [x] An error from a component inside it, as it renders or from an event handler, shows a danger alert with `role="alert"`, which screen readers read out, in place of the content. `TbErrorBoundaryTests.Render_ShouldShowTheMessageAndRetryInADangerAlert_WhenAComponentInsideThrows`, `TbErrorBoundaryTests.Render_ShouldShowTheMessage_WhenAnEventHandlerInsideThrows`, `TbErrorBoundaryTests.Render_ShouldShowTheMessage_WhenItsOwnChildContentThrows`
- [x] The message and Retry are in the app's language, and `Labels` replaces them. `TbErrorBoundaryTests.Render_ShouldShowTheAppsWords_WhenTheAppIsInAnotherLanguage`, `TbErrorBoundaryTests.Labels_ShouldReplaceTheWords_WhenGiven`
- [x] `ErrorContent` takes the message's place and gets the exception; `ShowRetry="false"` leaves Retry out. `TbErrorBoundaryTests.ErrorContent_ShouldTakeTheMessagesPlace_WhenGiven`, `TbErrorBoundaryTests.ShowRetry_ShouldLeaveRetryOut_WhenFalse`

## Errors

- [x] It logs the exception as Blazor's `ErrorBoundary` does. `TbErrorBoundaryTests.Render_ShouldLogTheException_WhenAComponentInsideThrows`
- [x] On a static page it shows the message without Retry. `TbErrorBoundaryTests.Render_ShouldOfferNoRetry_WhenThePageIsStatic`, `ErrorBoundaryTests.TbErrorBoundary_ShouldShowItsMessageWithoutRetry_WhenThePageIsStatic`
- [x] With a `TelemetryName` it counts itself shown, each error it catches with the exception's type, and each Retry. `TbErrorBoundaryTests.Telemetry_ShouldCountTheBoundaryItsErrorsAndRetries_WhenNamed`

## Styles

- [x] A plain `ErrorBoundary` with no `ErrorContent` shows "An error has occurred." in the theme's danger colors without the template's `app.css`, and `--tb-error-boundary-text` words it. `ErrorBoundaryTests.PlainErrorBoundary_ShouldShowTheFallbackTextInTheDangerColors_WhenItCatchesAnError`, `ErrorBoundaryTests.PlainErrorBoundary_ShouldShowTheAppsText_WhenTheAppSetsTheToken`
- [x] In forced-colors mode, the message and a plain `ErrorBoundary`'s box keep a border on every side. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`

## Not applicable

- Moving focus to the content after Retry: the boundary renders no element of its own around its content, so it has nothing to focus. Retry goes with the message, so the docs page's app duties ask the app to move focus into the content in `OnRecovered`.
- Dismissing the message: it stands in for content that failed, so only Retry, or the app's own `ErrorContent`, replaces it.
