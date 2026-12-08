# Stack

Pattern: none; it's a layout helper

Familiar apps: none; it isn't a control

## Keyboard

Nothing of its own. It only arranges its items.

## Pointer

- [x] With `RowFrom`, it's a column until a breakpoint of the window's width, or of the width of an element around it that has the `tb-own-breakpoints` class. `LayoutTests.Layout_ShouldFollowItsBoxInsteadOfTheWindow_WhenTheBoxHasItsOwnBreakpoints`

## Touch

Nothing of its own. It only arranges its items.

## Focus

- [x] It takes no focus, and the tab order follows the markup in a column or a row, at every width. `trailblazor.css`
- [x] A `TbStackItem` takes no focus either; `Grow` changes only its size, never its place in the tab order. `TbStackTests.StackItem_ShouldGrowAsTheGivenElement_WhenGrowAndAsAreSet`, `LayoutTests.StackItem_ShouldTakeTheRoomTheOtherItemsLeave_WhenGrown`

## Not applicable

- Reordering items: it has no reversed form, so what shows and what's read stay in the same order.
