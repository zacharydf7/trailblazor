# Toggle group

Pattern: toggle buttons from [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/), with the one tab stop of [Toolbar](https://www.w3.org/WAI/ARIA/apg/patterns/toolbar/)

Familiar apps: Word's text alignment and its bold, italic and underline buttons

## Keyboard

- [x] Tab enters on the pressed item and leaves in one stop. `ToggleGroupTests.ToggleGroup_ShouldBeOneTabStopLandingOnThePressedItem_WhenTabbedThrough`
- [x] With nothing pressed, Tab enters on the first enabled item. `roving-focus.js`
- [x] Left and Right move focus and wrap, and Home and End go to the first and last. `ToggleGroupTests.ToggleGroup_ShouldMoveFocusAndPressWithTheKeys_WhenTheArrowsHomeEndAndSpaceAreUsed`
- [x] The arrows only move focus; the value changes on Enter or Space. `ToggleGroupTests.ToggleGroup_ShouldMoveFocusAndPressWithTheKeys_WhenTheArrowsHomeEndAndSpaceAreUsed`
- [x] Enter and Space press the focused item, and the arrows skip disabled items without a `DisabledReason`. `ToggleGroupTests.MultiToggleGroup_ShouldSkipDisabledItemsAndPressSeveral_WhenUsedWithTheKeys`
- [x] A vertical group moves with Up and Down, and Left and Right do nothing. `ToggleGroupTests.ToggleGroup_ShouldMoveWithUpAndDown_WhenVertical`
- [x] Left and Right swap in right-to-left text. `ToggleGroupTests.ToggleGroup_ShouldSwapLeftAndRight_WhenTheGroupIsRightToLeft`
- [x] Alt, Ctrl or Cmd with an arrow stays with the browser. `roving-focus.js`
- [x] In a toolbar, the toolbar's arrows move through the items. `ToolbarTests.Toolbar_ShouldMoveAcrossEveryControlWithTheArrows_WhenControlsAreNested`
- [x] In a popup inside a toolbar, the group keeps its own arrows. `ToolbarTests.ToggleGroup_ShouldKeepItsOwnKeys_WhenInAPopupInsideAToolbar`

## Pointer

- [x] With a `Comparer`, such as one matching entities by id, a value loaded again still presses its item in a single or multiple group. In a multiple group, pressing that item again releases it. `ComparerTests.ToggleGroup_ShouldPressTheReloadedValuesItem_WhenGivenAComparer`, `ComparerTests.MultiToggleGroup_ShouldPressAndReleaseTheReloadedItem_WhenGivenAComparer`
- [x] An item whose value is a number of another type, such as `Value="5"` in a group of `decimal`, presses and chooses that number in the group's type. `NumberLiteralOptionsTests.ToggleGroups_ShouldChooseByLiteral_WhenTheyHoldAnotherNumberType`
- [x] A click presses only that item in a single-selection group. `TbToggleGroupTests.Click_ShouldPressOnlyTheClickedItem_WhenAnotherItemIsClicked`
- [x] Clicking the pressed item keeps it pressed and raises nothing. `TbToggleGroupTests.Click_ShouldKeepTheItemPressedWithoutRaisingValueChanged_WhenThePressedItemIsClickedAgain`
- [x] Clicking the pressed item clears a clearable group. `ToggleGroupTests.ToggleGroup_ShouldClearThePressedItem_WhenItIsPressedAgainInAClearableGroup`
- [x] Clicks add and remove items in a multiple-selection group. `TbToggleGroupTests.Click_ShouldAddAndRemoveItems_WhenAMultipleGroupsItemsAreClicked`
- [x] A disabled group's items ignore clicks. `TbToggleGroupTests.Render_ShouldTurnEveryItemOff_WhenTheGroupIsDisabled`
- [x] A disabled item with a `DisabledReason` ignores clicks and stays focusable, so the arrows stop on it, and a tooltip shows the reason, which describes the item. `TbToggleGroupTests.Click_ShouldLeaveTheItemFocusableAndDescribedButUnpressed_WhenDisabledWithAReason`, `ToggleGroupTests.ToggleGroup_ShouldStopOnADisabledItemAndShowItsReason_WhenItHasOne`
- [x] A read-only group's items ignore clicks but stay focusable, and are marked `aria-disabled`. `TbToggleGroupTests.Click_ShouldLeaveTheItemsFocusableButUnchanged_WhenTheGroupIsReadOnly`
- [x] A read-only group's items aren't dimmed as disabled ones are, and its pressed item keeps its fill, or the system highlight in forced-colors mode. `ToggleGroupTests.ChooseAsync_ShouldSayWhyAndLeaveOnlyDisabledItemsDimmed_WhenTheGroupIsDisabledOrReadOnly`, `ToggleGroupTests.ToggleGroup_ShouldFillAReadOnlyGroupsPressedItemWithTheHighlight_WhenColorsAreForced`
- [x] The bUnit and Playwright drivers refuse a read-only group's items and a disabled item, each with its own message. `TbToggleGroupTests.ChooseAsync_ShouldSayWhyTheItemCantBePressed_WhenTheGroupIsReadOnlyOrTheItemDisabled`, `ToggleGroupTests.ChooseAsync_ShouldSayWhyAndLeaveOnlyDisabledItemsDimmed_WhenTheGroupIsDisabledOrReadOnly`
- [x] A hovered item that isn't pressed looks different from a pressed one, so turning an item off shows at once under the pointer. `ToggleItemsTests.Item_ShouldLookDifferentFromAPressedOne_WhenItIsHovered`, `ToggleItemsTests.Item_ShouldShowItTurnedOff_WhenClickedWithThePointerStillOnIt`
- [x] Hover shows the name of an item that has only an icon. `ToggleItemsTests.Item_ShouldShowItsName_WhenAnIconOnlyItemIsHovered`
- [x] Icon-only items stay joined, and a pressed one stays lifted, even though each is wrapped in a tooltip. `ToggleItemsTests.Item_ShouldStayJoinedToItsNeighbors_WhenInARow`, `ToggleItemsTests.Item_ShouldStayJoinedToItsNeighbors_WhenInAColumn`, `ToggleItemsTests.Item_ShouldLiftAPressedOneOverItsNeighbors_WhenJoined`
- [x] In a text group, a pressed item takes the quiet look, whose bar stands out by at least 3:1 from its tint, the page, a hovered item and a hovered or selected tree row. `TokensTests.PressedToggle_ShouldStandOutAndKeepItsTextReadable_WhenAPaletteAndThemeAreApplied`, `TbToggleGroupTests.Items_ShouldTakeTheQuietPressedLook_WhenTheGroupIsText`
- [x] In forced-colors mode, a pressed item keeps the system highlight, at rest and while hovered. `ToggleGroupTests.ToggleGroup_ShouldFillThePressedItemWithTheHighlight_WhenColorsAreForced`, `ToggleGroupTests.ToggleGroup_ShouldKeepThePressedItemsHighlight_WhenHoveredWithColorsForced`

## Touch

- [x] A tap presses an item through the same click a mouse sends, at a target at least 26px high. `TbToggleItem.razor`
- [x] The hover color doesn't stay on after a tap, which would make an item just turned off look pressed. `TouchTests.Button_ShouldLookAsBefore_WhenTappedOnAPhone`

## Focus

- [x] The tab stop stays on the last focused item when focus leaves and comes back. `ToggleGroupTests.ToggleGroup_ShouldKeepTheTabStopOnTheLastFocusedItem_WhenFocusLeavesAndComesBack`
- [x] When the item holding the tab stop turns off while the group is hidden, the pressed or first enabled item takes it. `ToggleItemsTests.ToggleGroup_ShouldKeepATabStop_WhenTheFocusedItemTurnsOffWhileHidden`
- [x] A click moves the tab stop to the clicked item. `roving-focus.js`
- [x] Until focus has been inside the group, the tab stop follows a value set from code. `roving-focus.js`
- [x] A focused item is lifted over its neighbors, so all of its ring shows. `ToggleItemsTests.Item_ShouldLiftAFocusedOneOverItsNeighbors_WhenJoined`
- [x] Keyboard focus shows the name of an item that has only an icon. `ToggleItemsTests.Item_ShouldShowItsName_WhenTheKeysMoveFocusToAnIconOnlyItem`
- [x] `HelperContent` shows in place of `HelperText`, and describes the group as it does. `TbToggleGroupTests.HelperContent_ShouldShowInPlaceOfTheHelperTextAndDescribeTheGroup_WhenSet`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`

## Testing helpers

- [x] The testing helpers say whether one item is disabled. `HelperReadTests.Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs`

## Telemetry

- [x] With a `TelemetryName`, a press of an item says in its input whether it came from a `pointer` or the `keyboard`. `InputTelemetryTests.ToggleItem_ShouldSayWhatPressedIt_WhenGivenAClicksDetail`

## Mistakes

- [x] A `Clearable` group whose type isn't nullable throws, and names the group by its label. `TbToggleGroupTests.Render_ShouldThrow_WhenAClearableGroupsValueTypeIsNotNullable`

## Not applicable

- Wrapping on a narrow screen: wrapped items would lose their joined look, so a horizontal group stays on one line. The page says to keep labels short or use `Vertical`.
- Arrows that press as they move: a [radio group](radio-group.md) does that, and an item here may start something costly such as a map reload.
- Typing a letter to jump to an item: a group has a handful of items and no familiar app does it.
