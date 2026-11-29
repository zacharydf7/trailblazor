# Table

Pattern: [Table](https://www.w3.org/WAI/ARIA/apg/patterns/table/)

Familiar apps: tables in documentation and on Wikipedia

## Keyboard

Nothing of its own. It is a native table with no keys, and links or buttons written in it keep theirs.

## Pointer

- [x] With `StickyHeader`, the header stays in view as the rows scroll. `TableTests.Table_ShouldKeepItsHeaderInView_WhenItsRowsScrollWithStickyHeader`
- [x] With `Striped`, every other row is shaded across, its row header cell included. The stripe is a tint of the text's color, so it shows alike in light and dark themes and on any surface, and `--tb-table-stripe-color` sets another. `TableTests.Table_ShouldShadeAStripedRowsHeaderCellWithTheRow_WhenStriped`
- [x] With `Hover`, the row under the pointer is shaded. `TbTableTests.Render_ShouldMarkTheRowsToShadeOnHoverOnlyWhenAsked_WhenGivenHover`, `TableTests.Table_ShouldDrawItsGridLinesAndShadeTheHoveredRow_WhenAsked`
- [x] `GridLines` draws lines between rows, columns, both or neither, and the header row keeps its line. In forced colors the lines take the system's text color. `TbTableTests.Render_ShouldSetTheGridLinesClass_WhenGivenGridLines`, `TableTests.Table_ShouldDrawItsGridLinesAndShadeTheHoveredRow_WhenAsked`, `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`

## Touch

- [x] A wide table in an area with `overflow: auto` scrolls sideways there, and the page doesn't. `TableTests.Table_ShouldScrollInItsAreaAndLeaveThePageAlone_WhenItIsWiderThanAPhone`

## Focus

- [x] The table itself takes no focus. `TbTable.razor`
- [x] A link or button in a row scrolls clear of a sticky header when it takes focus, at any `Size` and wherever `--tb-table-sticky-top` puts it. `TableTests.Table_ShouldScrollAFocusedLinkClearOfTheHeader_WhenItLandsBehindIt`
- [x] Items in a row's menu get no room for the header, since the menu scrolls on its own. `TableTests.Table_ShouldLeaveAMenusItemsOutOfTheHeadersRoom_WhenARowHoldsAMenu`
- [x] In forced colors, each cell keeps the border under it, so the rows stay apart. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`

## Not applicable

- Arrow keys between cells: the table pattern has none, and the data grid is for rows people act on.
- Sorting, selecting and row clicks: those belong to the data grid too.
- A tab stop on a scrolling area: the area is the app's markup, so the docs ask the app to give it `tabindex="0"`, a role and a name.
