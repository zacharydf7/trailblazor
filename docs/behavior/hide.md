# Hide

Pattern: none; `TbHide` and `TbMediaQuery` only choose which content shows

Familiar apps: none; they aren't controls

## Keyboard

Nothing of its own. Hidden content is out of the tab order, and what shows keeps its own keys.

## Pointer

- [x] `TbHide`'s content shows only in its range of the window's width, at each `--tb-breakpoint-*` token's default width, with `Below`, `From` or both. `HideTests.Hide_ShouldShowEachButtonOnlyInItsRange_WhenTheWindowCrossesTheBreakpoints`, `TbHideTests.Render_ShouldAddTheHideBelowClass_WhenGivenBelow`, `TbHideTests.Render_ShouldAddTheHideFromClass_WhenGivenFrom`, `TbHideTests.Render_ShouldAddBothClassesAndTheContent_WhenGivenBelowAndFrom`
- [x] Inside an element with the `tb-own-breakpoints` class, `TbHide` follows that element's width instead of the window's. `LayoutTests.Layout_ShouldFollowItsBoxInsteadOfTheWindow_WhenTheBoxHasItsOwnBreakpoints`
- [x] `Below="Breakpoint.Xs"` hides nothing, and `From="Breakpoint.Xs"` leaves the content out. `TbHideTests.Render_ShouldHideNothing_WhenGivenNoBreakpointOrBelowXs`, `TbHideTests.Render_ShouldLeaveOutTheContent_WhenGivenFromXs`
- [x] `TbHide` draws no box, so its content stays the items of the stack or grid around it, with the gap between them. `HideTests.Hide_ShouldLeaveItsContentTheItemsOfTheRowAroundIt_WhenShown`
- [x] `tb-hide-light` hides an element in light mode and `tb-hide-dark` hides it in dark mode, whether the mode comes from the page, a region inside it (up to two regions deep) or, in System mode, the device. Both work before the page is interactive too. What shows keeps its own `display`, and a breakpoint class on the same element still hides it. `HideTests.HideByMode_ShouldShowEachPictureOnlyInItsMode_WhenThePageOrARegionSetsTheTheme`, `HideTests.HideByMode_ShouldFollowTheDevice_WhenTheThemeIsSystem`, `HideTests.HideByMode_ShouldLeaveTheElementsOwnDisplay_WhenItShows`
- [x] `TbMediaQuery` renders only the content that fits the browser's answer, and switches as the window is resized or a media feature, such as reduced motion, changes. `HideTests.MediaQuery_ShouldRenderOnlyWhatMatches_WhenTheWindowIsResized`, `HideTests.MediaQuery_ShouldFollowAMediaFeature_WhenTheBrowserChangesIt`, `TbMediaQueryTests.Render_ShouldShowWhatFitsTheAnswer_WhenTheQueryStartsAndStopsMatching`, `TbMediaQueryTests.Render_ShouldMatchTheBreakpointRange_WhenTheWindowIsResized`
- [x] `@bind-Matches` follows the browser's first answer and each change, and a failing `MatchesChanged` reaches the error boundary. `TbMediaQueryTests.MatchesChanged_ShouldBindTheFirstAnswerAndEachChange_WhenTheBrowserReports`, `TbMediaQueryTests.MatchesChanged_ShouldReachTheErrorBoundary_WhenItThrows`
- [x] A new `Query` replaces the old observation, and a media query that goes away stops observing. `TbMediaQueryTests.Render_ShouldFollowTheNewQueryAlone_WhenTheQueryChanges`, `TbMediaQueryTests.Dispose_ShouldStopObserving_WhenTheComponentGoesAway`
- [x] On a phone, the media query example shows the trails as cards and leaves out the table. `HideScenarioTests.TrailConditions_ShouldShowCardsInPlaceOfTheTable_WhenTheWindowIsAPhonesWidth`

## Touch

Nothing of its own. What shows keeps its own touch behavior.

## Focus

- [x] Hidden content has `display: none`, so it is out of the tab order and the accessibility tree, and `TbHide`'s wrapper has no role. `trailblazor.css`
- [x] Before the page is interactive, `TbHide` shows the right content, and `TbMediaQuery` renders what `InitialMatches` assumes, or nothing without it. `HideTests.Hide_ShouldShowTheRightContent_WhenThePageIsNotInteractiveYet`, `TbMediaQueryTests.Render_ShouldRenderWhatInitialMatchesAssumes_WhenRenderedBeforeThePageIsInteractive`

## Not applicable

- Keeping focus when the window crosses a breakpoint: a focused control that hides loses focus as any hidden control does, and the app gives both versions the same actions.
- Following a dock panel popped out to its own window: `TbMediaQuery` asks the app's main window, as `IBrowserService`'s observers do.
