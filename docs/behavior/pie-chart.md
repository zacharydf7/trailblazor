# Pie chart

Pattern: none; the WAI-ARIA Authoring Practices have no chart pattern. The picture and its table follow the [WAI tutorial on complex images](https://www.w3.org/WAI/tutorials/images/complex/), and the keys are the ones the [chart](chart.md) uses.

Familiar apps: Excel and Google Sheets pie charts, Grafana pie panels

## Keyboard

- [x] The pie is one tab stop, on the slice last visited or else the first. `PieChartTests.Table_ShouldOpenFromTheKeyboard_WhenItsDisclosureHasFocus`, `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] Right and Down move to the next slice, and Left and Up to the previous one. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] Left and Right swap in right-to-left layouts, where the pie is mirrored. `PieChartTests.Keys_ShouldSwapLeftAndRight_WhenThePieRunsRightToLeft`
- [x] Home and End move to the first and last slice. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] An item with no slice has no point for the keys to stop on, and the script passes over a place with none. `TbPieChartTests.Render_ShouldLeaveAnItemOutOfThePieAndTheLegend_WhenItsValueIsMissingOrNotAboveZero`, `ChartTests.Keys_ShouldStepOverAGap_WhenASeriesHasNoValueAtAPlace`
- [x] Enter or Space on a slice raises `OnSliceClick`. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] Escape hides the tooltip and leaves focus where it is. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] Tab reaches the data table's disclosure, and Enter opens it. `PieChartTests.Table_ShouldOpenFromTheKeyboard_WhenItsDisclosureHasFocus`

## Pointer

- [x] Moving over a slice shows a tooltip with its label, its value and its share, level with the slice, with a key in the slice's color and no line through the plot. `PieChartTests.Tooltip_ShouldShowTheSliceUnderThePointerAndHideOffThePie_WhenThePointerMoves`
- [x] While a slice has focus, the tooltip goes back to it when the pointer leaves the slices. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] Once the tooltip has shown a slice for a moment, the pointer can go onto it, past other slices on the way, and it stays as it is while the pointer is on it (WCAG 1.4.13). `PieChartTests.Tooltip_ShouldShowTheSliceUnderThePointerAndHideOffThePie_WhenThePointerMoves`
- [x] A click on the tooltip, or where it came up under a resting pointer, is for the slice under it. `PieChartTests.Tooltip_ShouldLetAPressGoToTheSliceUnderIt_WhenThePointerIsOnIt`, `PieChartTests.Slice_ShouldTakeAPress_WhenItsTooltipCameUpUnderARestingPointer`
- [x] When the slice under a resting pointer goes, the tooltip shows the slice that is there then. `PieChartTests.Tooltip_ShouldShowTheSliceNowUnderThePointer_WhenTheSliceItWasOnGoes`
- [x] Off the pie, and in a donut's hole, there is no tooltip, unless the pointer is on the one it was reading or on its way there. `PieChartTests.Tooltip_ShouldShowTheSliceUnderThePointerAndHideOffThePie_WhenThePointerMoves`, `PieChartTests.Donut_ShouldShowItsContentInTheHoleAndHaveNoSliceThere_WhenDrawn`
- [x] With `TooltipText`, the tooltip shows the app's text beside the slice's key, in place of its value and share, keeping its line breaks, and follows the pointer and the keys; an item with no slice gets no text. `PieChartTests.TooltipText_ShouldShowTheAppsTextForTheSlice_WhenThePointerOrTheKeysMove`, `TbChartTooltipTests.TooltipText_ShouldGetEachSliceWithItsValueAndShare_WhenGivenOnAPie`, `TbChartTooltipTests.TooltipText_ShouldGiveNoText_WhenThePieHasNoTooltipText`
- [x] A click on a slice raises `OnSliceClick` with its item, its label and its value. `PieChartScenarioTests.RescuesByCause_ShouldShowTheRangersAdvice_WhenACausesSliceIsClicked`, `TbPieChartTests.Click_ShouldTellTheAppTheItemItsLabelAndItsValue_WhenASliceIsActivated`
- [x] Moving over the pie sends nothing to the server. `chart.js`
- [x] The pie is a circle that fills a square plot, 16rem wide by default, with its legend beside it. `PieChartTests.Pie_ShouldBeARoundDrawingBesideItsLegend_WhenThereIsRoom`
- [x] On a narrow page the pie is as wide as its container, still square, and its legend is under it. `PieChartTests.Pie_ShouldStaySquareAboveItsLegend_WhenThePageIsNarrow`
- [x] In a container sized to its content, such as a float or an inline block, the pie still has its full diameter where there is room, with its legend beside it, and shrinks where there isn't. `PieChartTests.Pie_ShouldKeepItsDiameterWhereThereIsRoom_WhenItsContainerIsSizedToItsContent`
- [x] A donut shows the app's content in the middle of its hole. `PieChartTests.Donut_ShouldShowItsChildContentInTheHoleAndHaveNoSliceThere_WhenGivenMarkup`
- [x] A donut shows its `CenterText` in the middle of its hole, keeping its line breaks, with the first line larger and in bold, and shows `ChildContent` in its place when it has both. `PieChartTests.Donut_ShouldShowItsContentInTheHoleAndHaveNoSliceThere_WhenDrawn`, `PieChartTests.CenterText_ShouldStackItsLinesWithTheFirstLargerAndBolder_WhenItHasTwoLines`, `TbPieChartTests.Render_ShouldShowTheCenterText_WhenADonutHasNoChildContent`
- [x] A slice with a tone is drawn in the tone's color, as are its legend key and its tooltip's key. `PieChartTests.Tone_ShouldColorItsSliceItsLegendKeyAndItsTooltipKey_WhenAnItemHasOne`
- [x] A slice past the eighth takes the color of the slice eight before it, as a tint inside an outline of that color, as does its legend key, unless it has a tone. `TbPieChartTests.Render_ShouldMarkSlicesPastTheEighthAsRepeats_WhenTheyHaveNoToneOfTheirOwn`, `ChartColorTests.RepeatedSeries_ShouldBeDashedOrOutlined_WhenPastTheEighth`
- [x] An item whose value is missing, zero or below zero has no slice and no legend entry, and the others keep their colors. `TbPieChartTests.Render_ShouldLeaveAnItemOutOfThePieAndTheLegend_WhenItsValueIsMissingOrNotAboveZero`, `ChartArcTests.Slices_ShouldLeaveAValueOut_WhenItIsMissingOrNotAboveZero`
- [x] A pie with no slices shows its empty text centered in a dashed box, clear of the box's sides even in a small pie. `PieChartTests.Pie_ShouldKeepItsEmptyTextClearOfTheSidesOfItsBox_WhenThePieIsSmall`

## Touch

- [x] A tap on a slice shows its tooltip and activates it as a click does, and the tooltip stays until a tap elsewhere. `PieChartTests.Tap_ShouldShowTheTooltipAndPickTheSlice_WhenASliceIsTouched`

## Focus

- [x] The focus ring is drawn in the middle of the slice that has focus, right to left too. `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`, `PieChartTests.Keys_ShouldSwapLeftAndRight_WhenThePieRunsRightToLeft`
- [x] Each slice that takes focus is named by its label, its value, its share and its position, such as "Week: 260 (33%), 2 of 3". `PieChartTests.Keys_ShouldMoveBetweenNamedSlicesAndChooseOne_WhenThePieHasFocus`
- [x] With `TooltipText`, a slice's name has the app's text in place of its value and share. `PieChartTests.TooltipText_ShouldShowTheAppsTextForTheSlice_WhenThePointerOrTheKeysMove`
- [x] The drawing is one image named by its kind and its slices, inside a figure named by the chart's title. `TbPieChartTests.Render_ShouldNameTheFigureByItsTitleAndTheDrawingByItsKindAndSlices_WhenGivenATitle`
- [x] The legend lists each slice with its share, and its keys are hidden from screen readers. `TbPieChartTests.Render_ShouldListEachSliceWithItsShareInTheLegend_WhenDrawn`
- [x] The data table under the chart holds every item's value and share. `TbPieChartTests.Render_ShouldHoldEveryValueAndShareInATableUnderTheChart_WhenDrawn`
- [x] On a static page the pie, its legend and its table are drawn, and no script is attached. `TbPieChartTests.Render_ShouldDrawWithoutItsScript_WhenThePageIsStatic`
- [x] In forced-colors mode slices are filled, hollow, dashed or dotted in the text color, as their legend keys are. `PieChartTests.Slices_ShouldDifferWithoutColor_WhenColorsAreForced`
- [ ] A screen reader speaks a slice's name as focus moves between slices. UNCONFIRMED #332
- [ ] A screen reader's own command for activating a slice reaches it. UNCONFIRMED #332
- [x] A picture of the chart from `ToSvgAsync` or `ToPngAsync` has the chart's `Title` as its `title` and the drawing's name as its `desc`, and writes each slice's label and share in its legend as text, in the colors the page shows. `TbChartPictureTests.ToSvgAsync_ShouldWriteThePiesTitleSummarySlicesAndLegend_WhenCalled`, `ChartPictureTests.ToPngAsync_ShouldBringAPngOfTheAskedSizeToDotNet_WhenCalled`
- [x] A donut's picture writes its `CenterText` centered in the middle, the first line larger and in bold, and leaves out `ChildContent`. `TbChartPictureTests.ToSvgAsync_ShouldWriteTheDonutsCenterTextInItsMiddle_WhenGivenCenterText`, `TbChartPictureTests.ToSvgAsync_ShouldLeaveTheMiddleEmpty_WhenTheDonutHasOnlyChildContent`
- [x] Right to left, a picture is mirrored as the pie is: its slices run counterclockwise, its legend is at the left, and its text stays upright. `TbChartPictureTests.ToSvgAsync_ShouldMirrorThePieAndItsLegend_WhenThePageRunsRightToLeft`

## Styles

- [x] Its styles are in `chart.css`, which it links as it renders. On a static or prerendered page, the link is in the HTML the server sends, so it loads before the page is interactive. On an interactive page only one of the charts and pie charts links it, however many the page shows. Until the file applies, the pie chart is invisible, though it keeps its space, so it never shows unstyled. `StylesheetLinkTests.Component_ShouldLinkItsOwnStylesheetBeforeItsContent_WhenRendered`, `StylesheetLinkTests.StylesheetLink_ShouldLinkEachStylesheetOnce_WhenSeveralComponentsShareIt`, `trailblazor.css`, `chart.css`

## Not applicable

- Hiding a slice from the legend: the legend is text. An app that lets people leave a part out takes it out of `Items`, and the other shares follow.
- Selecting several slices: a chart reports the slice activated, and an app keeps what is selected.
- A context menu: the chart has none of its own.
