# Accordion

Pattern: [Accordion](https://www.w3.org/WAI/ARIA/apg/patterns/accordion/)

Familiar apps: FAQ pages, settings pages with collapsible sections, the sections of VS Code's sidebar

## Keyboard

- [x] Enter or Space on a header opens or closes its item. `AccordionTests.Accordion_ShouldOpenOneItemAtATimeFromTheKeyboard_WhenEnterOrSpaceIsPressed`
- [x] Down and Up move between headers, wrapping at the ends, and Home and End go to the first and last. `AccordionTests.Accordion_ShouldMoveBetweenItsHeadersWithTheArrowsHomeAndEnd_WhenOneHasFocus`
- [x] The arrows skip disabled headers. `accordion.js`
- [x] Alt, Ctrl or Cmd with these keys stays with the browser. `accordion.js`
- [x] Keys in a panel's menu or nested accordion stay with them. `AccordionTests.Accordion_ShouldLeaveTheKeysToAMenuAndANestedAccordion_WhenTheyAreInAPanel`

## Pointer

- [x] Clicking a header opens its item and closes the open one. `TbAccordionTests.Click_ShouldOpenTheItemAndCloseTheOpenOne_WhenOnlyOneMayBeOpen`
- [x] With `Multiple`, the other items stay open. `TbAccordionTests.Click_ShouldLeaveOtherItemsOpen_WhenMultipleIsSet`
- [x] Clicking an open item's header closes it. `TbAccordionTests.Click_ShouldCloseTheItem_WhenItIsOpen`
- [x] A disabled header can't be used. `TbAccordionTests.Render_ShouldDisableTheTrigger_WhenDisabledIsSet`
- [x] Header actions run without opening or closing the item. `AccordionTests.AccordionItem_ShouldReachItsActionsAfterItsHeaderButLeaveThemToTab_WhenItHasHeaderActions`
- [x] Opening an item inside a panel leaves the item around it open. `TbAccordionTests.Click_ShouldLeaveTheItemAroundItOpen_WhenAnItemInItsPanelOpens`
- [x] A panel slides open only when motion is allowed. `AccordionTests.AccordionPanel_ShouldSlideOnlyWhenMotionIsAllowed_WhenAnItemOpens`
- [x] An item reads opening or closing while its panel moves and open or closed once it stops, or at once when motion is reduced. A move reversed partway settles only when the last one stops. `TbAccordionTests.Render_ShouldMarkTheItemOpeningOrClosing_WhenItsHeaderOrItsParentMovesIt`, `AccordionTests.AccordionItem_ShouldMarkItselfOpenOnceItsPanelStops_WhenItOpensAndCloses`, `AccordionTests.AccordionItem_ShouldMarkItselfOpenAtOnce_WhenMotionIsReduced`, `AccordionTests.AccordionItem_ShouldMarkItselfOpenOnlyOnceItsLastMoveStops_WhenItIsReversedPartway`
- [x] What was typed in a panel survives closing and opening it. `AccordionTests.Accordion_ShouldKeepWhatWasTyped_WhenAnItemIsClosedAndOpenedAgain`
- [x] Before the page is interactive, a header still opens its item and closes the open one, or leaves the others open with `Multiple`. `AccordionTests.Accordion_ShouldOpenAnItemAndCloseTheOthers_WhenThePageIsStatic`, `AccordionTests.Accordion_ShouldLeaveTheOthersOpen_WhenThePageIsStaticAndSeveralMayBeOpen`
- [x] Before the page is interactive, the browser's find opens the item whose closed panel holds a match, unless the item is disabled. `AccordionTests.Accordion_ShouldOpenTheItemHoldingTheText_WhenTheBrowserFindsItOnAStaticPage`, `TbAccordionTests.Render_ShouldKeepADisabledItemsPanelOutOfFind_WhenThePageIsStatic`
- [x] A header's hover fill fades in over the fast motion token, and changes at once with reduced motion; its press fill does the same. `MotionTests.ItemFill_ShouldFadeIn_WhenHovered`, `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `trailblazor.css`

## Touch

- [x] Tapping a header opens or closes its item, since it listens for the click. `TbAccordionItem.razor`
- [x] Opening an item below a taller open one keeps the tapped header where it was as that one closes, unless the page can't scroll that far. It does so in a browser without scroll anchoring too, as Safari was before version 27. `TouchTests.Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenATallerItemAboveItCloses`, `TouchTests.Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenAnItemAboveTheOpenOneIsInView`
- [x] That also holds at the very end of the page, even while a phone's address bar is hidden, and in an accordion with a scrollbar of its own. `TouchTests.Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenThePageOrTheAccordionIsScrolledToItsEnd`, `TouchTests.Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenThePageEndsUnderAHiddenAddressBar`
- [x] In something that stays put as the page scrolls, such as a fixed sidebar, the header moves up and the page behind it stays where it is. `TouchTests.Accordion_ShouldLeaveThePageWhereItIs_WhenItSitsInASidebarThatStaysPut`
- [x] Closing an item by its own header keeps that header where it was. `TouchTests.AccordionItem_ShouldKeepItsHeaderWhereItWas_WhenItsHeaderIsTappedToCloseIt`

## Focus

- [x] Focus stays on the header when its item opens or closes. `TbAccordionItem.razor`
- [x] Tab reaches every enabled header, and an item's actions after its header. `AccordionTests.AccordionItem_ShouldReachItsActionsAfterItsHeaderButLeaveThemToTab_WhenItHasHeaderActions`
- [x] A closed panel's content can't be reached. `TbAccordionTests.Render_ShouldLinkEachHeaderButtonToItsHiddenRegion_WhenCollapsed`
- [x] Visually hidden text in a closed panel doesn't make the page scroll past its content. `HeldInTests.Accordion_ShouldLeaveThePageItsHeight_WhenAClosedPanelEndsInHiddenText`
- [x] An open panel inside hidden content, such as a loading [skeleton](skeleton.md) or a collapsed [splitter](splitter.md) pane, stays hidden with it. `HiddenContentTests.HiddenContent_ShouldHideAnOpenAccordionsPanel_WhenLoadingOrInACollapsedPane`
- [x] A focused header shows a focus ring. `trailblazor.css`
- [x] A disabled item's chevron is as gray as its title. `AccordionTests.Chevron_ShouldGrayWithTheTitle_WhenTheItemIsDisabled`
- [x] An item with an `Error`, or with `Invalid` set, describes its header by that message, or by "Has errors", while the header's name stays its title, so a closed item still says it needs attention. The header takes the danger color and a warning mark before the chevron, and both go when the error is cleared. `TbAccordionTests.Error_ShouldDescribeTheItemWithoutRenamingIt_WhenAnItemHasOne`, `TbAccordionTests.Error_ShouldFollowTheItem_WhenItIsSetInvalidOrCleared`, `AccordionTests.Error_ShouldDescribeTheHeaderAndTakeTheDangerTone_WhenAnItemHasOne`
- [x] An `Error` or `Invalid` that appears or changes is read out after the item's `Title` (WCAG 4.1.3). `TbAccordionTests.Error_ShouldFollowTheItem_WhenItIsSetInvalidOrCleared`, `TbTabsTests.Error_ShouldBeReadOutWithTheTabsText_WhenItAppearsOrChanges`
- [x] Hovering an item's warning mark, or focusing its header with the keyboard, shows its message in a tooltip that screen readers skip, so the message is heard once, as the header's description. `TbAccordionTests.Error_ShouldDescribeTheItemWithoutRenamingIt_WhenAnItemHasOne`, `AccordionTests.Error_ShouldShowInATooltipOnHoverAndKeyboardFocus_WhenAnItemHasOne`
- [x] When code closes an item while focus is in its panel, focus moves to the item's header, unless the header is disabled and can't take it. `AccordionTests.AccordionItem_ShouldMoveFocusToItsHeader_WhenCodeClosesItWithFocusInItsPanel`, `AccordionTests.AccordionItem_ShouldMoveFocusToItsHeader_WhenCodeClosesAnItemOnItsOwn`, `AccordionTests.AccordionItem_ShouldLeaveFocusAlone_WhenCodeClosesItWithFocusOutsideItsPanel`
- [x] In forced colors, each item keeps the border under it, so the items stay apart. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`
- [x] In forced colors, an outlined accordion keeps the border around its box, and a separated one keeps the border around each item, so they stay set off from the page. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`

## From code

- [x] `ExpandAllAsync()` opens every enabled item of a `Multiple` accordion and `CollapseAllAsync()` closes them, raising `ExpandedChanged` for each item they open or close; without `Multiple`, expanding all does nothing, and a disabled item stays as the app set it. `TbAccordionTests.ExpandAllAsync_ShouldOpenEveryItemAndRaiseEachChange_WhenMultipleIsSet`, `TbAccordionTests.ExpandAllAsync_ShouldDoNothing_WhenOnlyOneItemMayBeOpen`, `TbAccordionTests.CollapseAllAsync_ShouldCloseEveryOpenItemAndRaiseEachChange_WhenCalled`, `TbAccordionTests.ExpandAllAsync_ShouldLeaveADisabledItemAsItIs_WhenMultipleIsSet`

## Not applicable

- Keeping the only open item open: the pattern allows it, but here an open item always closes, so all may be closed.
- Browser find opening a closed panel once the page is interactive: the panel is inert until opened, which keeps its content out of find.
