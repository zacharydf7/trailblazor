# Grid

Pattern: none; it's a layout helper, not the interactive [Grid](https://www.w3.org/WAI/ARIA/apg/patterns/grid/) pattern, which is the data grid's

Familiar apps: none; it isn't a control

## Keyboard

Nothing of its own. It only arranges its items, with no arrow keys between them.

## Pointer

- [x] Spans and offsets change at each breakpoint of the window's width, or of the width of an element around the grid that has the `tb-own-breakpoints` class. `LayoutTests.Layout_ShouldFollowItsBoxInsteadOfTheWindow_WhenTheBoxHasItsOwnBreakpoints`
- [x] With `MinColumnWidth`, it shows as many equal columns at least that wide as fit. `LayoutTests.Grid_ShouldShowAsManyEqualColumnsAsFit_WhenGivenAMinColumnWidth`, `TbGridTests.Render_ShouldFitColumnsOfThatWidth_WhenGivenAMinColumnWidth`

## Touch

Nothing of its own. It only arranges its items.

## Focus

- [x] It takes no focus, and the tab order follows the markup at every width, since spans and offsets don't reorder items. `TbGridItem.cs`
- [x] `Align` moves items only up and down within their row, so the tab order still follows the markup. `TbGridTests.Render_ShouldAlignTheItemsAcrossEachRow_WhenGivenAnAlign`, `LayoutTests.Grid_ShouldKeepEachItemAtItsOwnHeightUntilStretched_WhenAlignedToTheStart`

## Not applicable

- Reordering items at a breakpoint: it has no order setting, so what shows and what's read stay in the same order.
