# Collapse

Pattern: [Disclosure (Show/Hide)](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/)

Familiar apps: "Advanced filters" panels opened from a search toolbar, "Show more options" under a form

## Keyboard

Nothing of its own: the app's button opens and closes it, and keys in its content work as anywhere.

## Pointer

- [x] It opens and closes only when the app sets `Expanded`, so the app's button decides what a click does. `TbCollapseTests.Render_ShouldMarkItselfOpeningOrClosing_WhenExpandedChanges`
- [x] It slides open and closed only when motion is allowed. `CollapseTests.Collapse_ShouldSlideOnlyWhenMotionIsAllowed_WhenItOpensAndCloses`
- [x] It reads opening or closing while it moves and open or closed once it stops, or at once when motion is reduced. `CollapseTests.Collapse_ShouldMarkItselfOpenOnceItStops_WhenItOpensAndCloses`, `CollapseTests.Collapse_ShouldMarkItselfOpenAtOnce_WhenMotionIsReduced`
- [x] A move reversed partway settles only when the last one stops. `CollapseTests.Collapse_ShouldMarkItselfOpenOnlyOnceItsLastMoveStops_WhenItIsReversedPartway`
- [x] It starts open or closed as `Expanded` first says, without moving. `TbCollapseTests.Render_ShouldStartOpenOrClosedWithoutMoving_WhenFirstRendered`
- [x] Its content stays rendered while it's closed. `TbCollapseTests.Render_ShouldKeepItsContentRendered_WhenClosed`

## Touch

Nothing of its own: the app's button handles taps.

## Focus

- [x] Closed content is out of the tab order and the accessibility tree. `CollapseTests.Collapse_ShouldKeepItsContentOutOfReach_WhenClosed`, `TbCollapseTests.Render_ShouldMakeItsContentInert_WhenClosed`
- [x] When it closes with focus inside, focus moves to the control whose `aria-controls` names it. `CollapseTests.Collapse_ShouldMoveFocusToItsButton_WhenItClosesWithFocusInside`
- [x] When it closes with focus outside it, focus stays where it is. `CollapseTests.Collapse_ShouldLeaveFocusAlone_WhenItClosesWithFocusOutsideIt`
- [x] An open collapse inside hidden content, such as a loading [skeleton](skeleton.md) or a collapsed [splitter](splitter.md) pane, stays hidden with it. `HiddenContentTests.HiddenContent_ShouldHideAnOpenCollapse_WhenLoadingOrInACollapsedPane`
- [x] Once open and still, it no longer clips its content, so a focus ring at its edge shows whole. `CollapseTests.Collapse_ShouldStopClippingItsContent_WhenItHasOpened`
- [x] Visually hidden text in it doesn't make the page scroll past its content while it's closed. `ScrollingPartsTests.Stylesheets_ShouldPositionEachPart_WhenItScrollsOrClips`
- [x] Screen readers hear the app's button as expanded or collapsed through its `aria-expanded`, which the app sets. `CollapseScenarioTests.AdvancedFilters_ShouldNarrowTheTrails_WhenOpenedAndADifficultyIsChosen`

## Not applicable

- Its own toggle button: the point is a region a control elsewhere opens; a section with its own header is a standalone accordion item.
- Browser find opening it while closed: its content is inert until opened, as an interactive accordion panel's is.
- Forced colors: it draws no border, fill or text of its own.
