# Breadcrumbs

Pattern: [Breadcrumb](https://www.w3.org/WAI/ARIA/apg/patterns/breadcrumb/)

Familiar apps: the folder trail above a file list, and the category trail on a shop's product page

## Keyboard

- [x] Tab moves between the links and the items with `OnClick`, each its own tab stop, and skips plain-text items and separators. `TbBreadcrumb.razor`
- [x] Enter follows the focused link, since it is a real anchor. `TbBreadcrumb.razor`
- [x] Enter and Space run the `OnClick` of a focused item without an `Href`, since it is a real button. `BreadcrumbsTests.Breadcrumbs_ShouldRunAClickItemWithTheKeyboard_WhenItHasNoAddress`
- [x] With `MaxItems`, the "…" button opens a menu of the folded steps, in order, and the keyboard can follow one. `BreadcrumbsTests.Breadcrumbs_ShouldOpenTheFoldedStepsAndFollowOneWithTheKeyboard_WhenTheTrailIsFolded`

## Pointer

- [x] Clicking a link goes to its address. `TbBreadcrumbsTests.Render_ShouldListTheLinksAndMarkTheCurrentPage_WhenGivenATrail`
- [x] Clicking an item with `OnClick` and no `Href` runs it and counts as a use, as following a link does, whether it shows or is folded into the "…" menu. `TbBreadcrumbsTests.OnClick_ShouldRenderAButtonThatRunsTheClick_WhenTheItemHasNoAddress`, `TbBreadcrumbsTests.OnClick_ShouldRunFromTheFoldedMenu_WhenTheItemIsFolded`, `TelemetryNameTests.Breadcrumbs_ShouldCountEachClickItemUsedOnce_WhenItShowsOrIsFolded`
- [x] An item with both `Href` and `OnClick` is a link that runs `OnClick` and then goes to its address. `TbBreadcrumbsTests.OnClick_ShouldRunAndFollowTheLink_WhenTheItemAlsoHasAnAddress`
- [x] Ctrl, Cmd, Shift, middle and right clicks do what they do on any link, since nothing cancels them. `TbBreadcrumb.razor`
- [x] A separator shows only between items, never before the first. `BreadcrumbsTests.Breadcrumbs_ShouldShowSeparatorsOnlyBetweenItems_WhenRendered`
- [x] A trail too long for its line wraps onto the next. `trailblazor.css`
- [x] Past `MaxItems`, the middle steps fold into a "…" button, keeping the first step and the last `MaxItems - 2`, the current page among them when the trail ends at it. Steps added after the trail first renders fold the same way, before or between the steps it has. `TbBreadcrumbsTests.MaxItems_ShouldFoldTheMiddleStepsIntoAMenu_WhenTheTrailIsLonger`, `TbBreadcrumbsTests.MaxItems_ShouldShowEveryStep_WhenTheTrailFitsOrHasNoLimit`, `TbBreadcrumbsTests.MaxItems_ShouldFoldByMarkupOrder_WhenStepsAreAddedLater`, `TbBreadcrumbsTests.MaxItems_ShouldKeepTheFirstStep_WhenStepsAreAddedBeforeTheCurrentPage`

## Touch

- [x] Tapping does what clicking does, and nothing depends on hover. `TbBreadcrumb.razor`
- [x] Each link and button is at least 24px tall and wide, the target WCAG 2.5.8 asks for, even a short one such as Home, at any density. `trailblazor.css`, `AxeTests.Example_ShouldHaveNoAccessibilityViolations_WhenTheDensityIsCompact`

## Focus

- [x] Screen readers hear a named navigation landmark holding a list of links, and buttons for items with `OnClick`, without the separators. `BreadcrumbsTests.Breadcrumbs_ShouldReadAsAListOfLinksWithoutTheSeparators_WhenRendered`, `TbBreadcrumbsTests.Render_ShouldHideEachSeparatorFromScreenReaders_WhenCalled`
- [x] The current item is marked `aria-current="page"`, whether it is a link, a button or plain text. `TbBreadcrumbsTests.Render_ShouldListTheLinksAndMarkTheCurrentPage_WhenGivenATrail`, `TbBreadcrumbsTests.Render_ShouldMarkTheLinkAsTheCurrentPage_WhenTheCurrentItemHasAnAddress`, `TbBreadcrumbsTests.OnClick_ShouldRenderAButtonThatRunsTheClick_WhenTheItemHasNoAddress`
- [x] The "…" button is named "More steps", or `MoreLabel`. `TbBreadcrumbsTests.MaxItems_ShouldFoldTheMiddleStepsIntoAMenu_WhenTheTrailIsLonger`
- [x] A static trail arrives folded, and its "…" button opens its menu and the links in it work. `BreadcrumbsTests.Breadcrumbs_ShouldArriveFoldedAndFollowAFoldedStep_WhenThePageIsStatic`
- [x] In right-to-left text the trail runs from right to left, and the chevrons point left. `BreadcrumbsTests.Breadcrumbs_ShouldRunFromRightToLeftWithMirroredChevrons_WhenTheTextIsRightToLeft`

## Not applicable

- Choosing the current page from the address: the app marks it with `Current`.
