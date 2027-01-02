# List

Pattern: none; it's a native list of links or buttons. For a list people choose from with the arrow keys, see [Listbox](https://www.w3.org/WAI/ARIA/apg/patterns/listbox/)

Familiar apps: a settings page's list, a mail app's folder list

## Keyboard

- [x] Tab reaches each item, then the item's own buttons, in order. `ListTests.List_ShouldReachEachItemThenItsOwnButton_WhenTabbing`
- [x] Enter or Space runs an item that is a button, and Enter follows one that is a link. `TbListItem.razor`
- [x] Tab skips a disabled item. `ListTests.List_ShouldSkipTheItem_WhenItIsDisabled`

## Pointer

- [x] A click anywhere on an item runs it. `ListTests.List_ShouldMarkTheChosenItemCurrent_WhenItIsClicked`
- [x] A button in an item's end runs alone, without choosing the item. `ListTests.List_ShouldRunTheItemsOwnButtonAlone_WhenItIsPressed`
- [x] A link item is a real link, so Ctrl+click and a middle click open a new tab. `TbListTests.Render_ShouldKeepTheEndOutsideTheAction_WhenTheItemIsALink`
- [x] On a link item, `NewTab` opens a new tab and tells screen readers so, and `ForceLoad` loads a whole new page. `NewTabLinkTests.NewTab_ShouldOpenANewTabAndSaySo_WhenSet`, `NewTabLinkTests.ForceLoad_ShouldMarkTheLink_WhenSet`
- [x] A disabled link stops being a link. `TbListTests.Render_ShouldDropTheLink_WhenDisabled`
- [x] Items show hover and press states. `trailblazor.css`

## Touch

Nothing of its own. Items are native links and buttons, so a tap is a click.

## Focus

- [x] A focused item shows a ring inside its edges. `trailblazor.css`
- [x] As well as its tint, the current item has heavier text and a bar at its start with 3:1 contrast in every palette and theme (WCAG 1.4.1 and 1.4.11). `MoreContrastTests.ChosenPart_ShouldHaveAMarkBesideItsTint_WhenNoContrastPreferenceIsSet`, `TokensTests.TextTokens_ShouldMeetContrastMinimum_WhenAPaletteAndThemeAreApplied`
- [x] Muted and toned text on the current item's tint has 4.5:1 contrast in every palette and theme (WCAG 1.4.3). `StateContrastTests.Text_ShouldMeetContrastMinimum_WhenItsRowCardOrOptionIsChosen`
- [x] In forced-colors mode, the current item is outlined in the system's highlight color, and focus doubles that outline, since its ring would sit on it. `ListTests.SelectedItem_ShouldDoubleItsOutline_WhenFocusedWithColorsForced`
- [x] The current item says so to screen readers, as the page on a link and as current on a button. `TbListTests.Render_ShouldMarkTheActionCurrent_WhenSelected`
- [x] An item is named by its text and then its description. `ListTests.List_ShouldNameEachItemByItsTextThenItsDescription_WhenItHasOne`
- [x] Its page says what an item counts with a `TelemetryName`: shown, and each click on an item that is a link or a button. `ExampleCatalogTests.Example_ShouldDocumentTelemetry_WhenAComponentCountsUses`

## Testing helpers

- [x] The testing helpers say whether an item is disabled, whether it's a button, a link or plain. `HelperReadTests.Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs`

## Not applicable

- Arrow keys and typing to jump: those belong to a listbox, and each item here is its own tab stop.
- Selecting several items: that belongs to a listbox too.
- Focus after a button in an item's end removes the item: the button and the removal are the app's, so the app places focus.
