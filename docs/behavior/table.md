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
- [x] With `StackBelow`, while the box around the table is narrower than the breakpoint, each row is a card: its row header is the title, each cell shows its `data-label` above its value, and the header row is hidden from view only. A narrow box in a wide window stacks too, and a box at or past the breakpoint shows the table. `Breakpoint.Xs`, or none, leaves the table unwrapped. `TableTests.Table_ShouldStackItsRowsAndKeepTheirRoles_WhenItsBoxIsNarrowerThanStackBelow`, `TbTableTests.Render_ShouldPutTheTableInABoxItsStackedLayoutMeasures_WhenGivenStackBelow`, `TbTableTests.Render_ShouldLeaveTheTableUnwrapped_WhenGivenNoStackBelowOrXs`
- [x] With `tb-hide-below-md` on the table and `tb-hide-from-md` on a list of cards, a window narrower than 768px shows the cards and a wider one the table, before the page is interactive too, and the hidden one is out of the accessibility tree. The classes hide and show at each `--tb-breakpoint-*` token's width, even on an element that sets its own `display`. `TableTests.Example_ShouldShowCardsInPlaceOfTheTable_WhenTheWindowIsNarrowerThanMd`, `SpacingTests.HideClasses_ShouldSwapWhatShowsAtEachBreakpointToken_WhenTheWindowCrossesIt`, `SpacingTests.HideClasses_ShouldHideTheRightLines_WhenThePageIsNotInteractiveYet`, `SpacingTests.HideClasses_ShouldHideAnElement_WhenItSetsItsOwnDisplay`

## Focus

- [x] Stacked rows keep their roles, in Chromium's own accessibility tree too, so screen readers still read a table with each cell's column header, the `data-label` is left out of what they read, and axe finds nothing. `TableTests.Table_ShouldStackItsRowsAndKeepTheirRoles_WhenItsBoxIsNarrowerThanStackBelow`
- [x] The table itself takes no focus. `TbTable.razor`
- [x] A link or button in a row scrolls clear of a sticky header when it takes focus, at any `Size` and wherever `--tb-table-sticky-top` puts it. `TableTests.Table_ShouldScrollAFocusedLinkClearOfTheHeader_WhenItLandsBehindIt`
- [x] Items in a row's menu get no room for the header, since the menu scrolls on its own. `TableTests.Table_ShouldLeaveAMenusItemsOutOfTheHeadersRoom_WhenARowHoldsAMenu`
- [x] In forced colors, each cell keeps the border under it, so the rows stay apart. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`
- [x] Two lines of text in a small table's cell don't touch the row's borders, and a row of plain text or small controls keeps the small row height. `GridCellsTests.SmallGrid_ShouldLeaveAGapAboveAndBelowItsContent_WhenComfortableOrCompact`, `DensityTests.Density_ShouldResizeEachPart_WhenThePageTurnsCompact`
- [x] A small button in a small table's cell leaves a gap above and below it, at the comfortable and the compact density, as in a small data grid. `GridCellsTests.SmallGrid_ShouldLeaveAGapAboveAndBelowItsContent_WhenComfortableOrCompact`, `DensityTests.Density_ShouldResizeEachPart_WhenThePageTurnsCompact`

## Not applicable

- Arrow keys between cells: the table pattern has none, and the data grid is for rows people act on.
- Sorting, selecting and row clicks: those belong to the data grid too.
- A tab stop on a scrolling area: the area is the app's markup, so the docs ask the app to give it `tabindex="0"`, a role and a name.
