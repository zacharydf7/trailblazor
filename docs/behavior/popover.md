# Popover

Pattern: none of its own; the closest are a non-modal [Dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/) opened by a [Disclosure](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/)

Familiar apps: filter panels in Google Sheets and GitHub, Slack's profile cards

## Keyboard

- [x] Enter on the trigger opens the panel and moves focus to its first control. `PopoverTests.Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard`
- [x] Space on the trigger does the same. `TbPopover.razor`
- [x] An Enter held on the trigger opens the panel without pressing anything in it, and one held on a button that closes the panel doesn't open it again. `DialogHeldEnterTests.Popconfirm_ShouldWaitForAnAnswer_WhenEnterIsHeldOnItsButton`, `DialogHeldEnterTests.Popconfirm_ShouldStayClosed_WhenEnterIsHeldOnItsConfirmButton`
- [x] Escape closes the panel and focus goes back to the trigger. `PopoverTests.Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard`
- [x] Escape closes a panel the pointer opened. `PopoverTests.Popover_ShouldOpenWithoutTakingFocusAndCloseOnEscape_WhenHovered`
- [x] Tab past the last control closes the panel. `PopoverTests.Popover_ShouldClose_WhenTabMovesFocusOutOfThePanel`
- [x] Shift+Tab from the first control goes to the trigger and leaves the panel open. From the trigger it closes the panel, also when focus goes to an element around the popover. `popover.js`, `PopoverTests.Popover_ShouldClose_WhenShiftTabFocusesAnElementAroundIt`
- [x] A disabled popover's built-in trigger with a `DisabledReason` stays a tab stop, marked `aria-disabled` and described by the reason, and opens nothing. `TbPopoverTests.Render_ShouldKeepTheTriggerATabStopAndSayWhy_WhenDisabledWithAReason`
- [x] A natively disabled trigger opens nothing. `PopoverTests.Popover_ShouldOpenNeitherOnAClickNorOnHover_WhenDisabled`
- [x] Tab past the last control closes the panel when nothing on the page follows it. `PopoverTests.Popover_ShouldClose_WhenTabLeavesItsLastControlAndNothingFollowsOnThePage`
- [x] With `ShowArrow`, a panel with nothing to tab to gives focus to the body that scrolls its content, so the keys scroll it while the arrow stays put. `PopoverTests.Arrow_ShouldStayVisibleAndInPlace_WhenThePanelsContentScrollsWithTheKeyboard`

## Pointer

- [x] A `Placement`, `Align`, `OpenOnHover` or `Offset` changed after the page is interactive takes effect, since the script attaches again with it. `LiveOptionsTests.Popover_ShouldOpenOnItsNewSide_WhenPlacementChangesLater`, `TbPopoverTests.Placement_ShouldAttachTheScriptAgainWithTheNewOptions_WhenPlacementAlignOrOpenOnHoverChanges`, `TbPopoverTests.Placement_ShouldCloseThePanelFirst_WhenTheParentClosesItAlongWithAPlacementChange`, `TbPopoverTests.Render_ShouldAttachTheScriptAgain_WhenTheOffsetChanges`
- [x] A click on the trigger opens the panel, and a second click closes it, also when the press moves focus to an element around the popover, as in Safari. `TbPopover.razor`, `PopoverTests.Popover_ShouldClose_WhenAPressOnItsTriggerFocusesAnElementAroundIt`
- [x] A click elsewhere closes the panel. `PopoverTests.Popover_ShouldCloseFromCodeAndOnAClickElsewhere_WhenItsOpenIsBound`
- [x] A click in the panel keeps it open. `PopoverTests.Popover_ShouldStayOpen_WhenTheUserWorksInAHoverOpenedPanelAndThePointerLeaves`
- [x] With `OpenOnHover`, resting on the trigger opens the panel without taking focus. `PopoverTests.Popover_ShouldOpenWithoutTakingFocusAndCloseOnEscape_WhenHovered`
- [x] With `OpenOnHover`, the panel closes a moment after the pointer leaves both it and the trigger. `popover.js`
- [x] A click on the trigger keeps a panel the pointer opened, and moves focus in. `PopoverTests.Popover_ShouldStayOpenAndTakeFocus_WhenTheTriggerIsClickedAfterAHover`
- [x] With `OpenOnHover`, a panel that's clicked open and closed with Escape before the hover delay ends stays closed. `PopoverTests.Popover_ShouldStayClosed_WhenEscapeClosesItBeforeTheHoverDelayEnds`
- [x] Resting on a trigger doesn't close another popover that's open. `PopoverTests.Popover_ShouldNotCloseAnotherPopover_WhenAHoverTriggerIsRestedOn`
- [x] A popover inside an open one opens on hover and leaves the outer one open. `PopoverTests.Popover_ShouldOpenOnHover_WhenItSitsInsideAnotherOpenPopover`
- [x] The panel flips when there's no room. `AnchoredPositionTests.CreateAsync_ShouldFlipToTop_WhenThereIsNoRoomBelow`
- [x] A panel placed to the side in a narrow window stays on screen, overlapping its trigger if it must. `NarrowPlacementTests.Popover_ShouldStayInsideTheWindow_WhenNeitherSideHasRoom`
- [x] A panel wrapped to fit that scrolls keeps its place when the page moves it. `NarrowPlacementTests.Popover_ShouldKeepItsScrollPlace_WhenPlacedAgainWhileWrapped`
- [x] A trigger that's off opens on no hover, including a custom one that stays focusable. `OffTriggerTests.Popover_ShouldStayClosed_WhenTheMouseRestsOnACustomTriggerThatIsOff`

## Arrow

- [x] `ShowArrow` puts the panel's content in a body beside an arrow, and leaves the markup as it was without it. `TbPopoverTests.ShowArrow_ShouldMoveTheContentIntoABodyBesideAnArrow_WhenSet`, `TbPopoverTests.ShowArrow_ShouldLeaveTheContentInThePanel_WhenNotSet`
- [x] The arrow sits on the panel's edge that faces the trigger, on every side and in right-to-left text, points at the trigger's middle, and shows outside the panel. `PopoverTests.Arrow_ShouldPointAtTheTriggerFromThePanelsEdge_WhenThePanelOpensOnEachSide`
- [x] `Offset` is the gap to the arrow's tip, so the script places the panel farther out by the arrow's length. `TbPopoverTests.ShowArrow_ShouldAttachTheScriptAgainWithRoomForTheArrow_WhenTurnedOn`
- [x] The panel's content scrolls in its body, and the arrow stays visible and in place. `PopoverTests.Arrow_ShouldStayVisibleAndInPlace_WhenThePanelsContentScrollsWithTheKeyboard`
- [x] A body scrolled to a place keeps it when the page moves the panel. `anchored-position.js`
- [x] The arrow hides until the panel is placed, and when a narrow window forces the panel over its trigger. `trailblazor.css`
- [x] In forced colors, the arrow takes the panel's system colors and keeps its border on its two outer edges. `PopoverTests.Arrow_ShouldTakeThePanelsSystemColors_WhenColorsAreForced`

## Anchor

- [x] With an `Anchor` and no `Label`, `Icon` or `Trigger`, the popover renders no trigger, its panel is named by its `Title`, and the script gets the anchor. `TbPopoverTests.Anchor_ShouldLeaveOutTheTriggerAndNameThePanelByItsTitle_WhenThePopoverHasNoTrigger`
- [x] Without a trigger, a given id goes on the panel, and `PanelLabelledBy` can name it. `TbPopoverTests.Anchor_ShouldPutAGivenIdOnThePanelAndNameItByPanelLabelledBy_WhenThePopoverHasNoTrigger`
- [x] A popover without a trigger and without a `Title` or `PanelLabelledBy` throws, and so does one that opens on hover. `TbPopoverTests.Render_ShouldThrow_WhenThePopoverHasNoTriggerAndNothingNamesItsPanel`, `TbPopoverTests.Render_ShouldThrow_WhenItOpensOnHoverWithoutATrigger`
- [x] TB001 asks a popover with an anchor and no trigger for a `Title` or `PanelLabelledBy`. `ComponentAnalyzerTests.ComponentAnalyzer_ShouldAskForThePanelsName_WhenAPopoverHasAnAnchorAndNoTrigger`
- [x] An anchor element the app captures after the popover's first render reaches the script before the panel opens, without attaching the script again. `TbPopoverTests.Anchor_ShouldMoveThePanelBeforeOpeningItWithoutAttachingAgain_WhenTheAppCapturesTheElementLater`
- [x] Opened from code, the panel sits beside its anchor, takes focus, and Escape gives focus back to what had it before. `PopoverTests.Popover_ShouldOpenBesideItsAnchorAndGiveFocusBack_WhenOpenedFromCodeWithoutATrigger`
- [x] A panel beside an anchor with no room below flips above it, for an element and for a point. `PopoverTests.Popover_ShouldFlipAboveItsAnchor_WhenThereIsNoRoomBelowIt`
- [x] `AnchorPoint` opens the panel at a viewport point, and the testing helper closes it. `PopoverTests.Popover_ShouldOpenAtThePointAndCloseThroughTheHelper_WhenGivenAnAnchorPoint`
- [x] `AnchorPoint` wins over `Anchor`, both reach the script, and a panel at a point keeps its own width under `MatchTriggerWidth`. `TbPopoverTests.AnchorPoint_ShouldPassThePointWithTheElementAndKeepThePanelsOwnWidth_WhenBothAreSet`
- [x] An open panel moves when its anchor changes. `popover.js`
- [x] Both testing helpers find a popover without a trigger by its panel's name, close it, and refuse to open it. `TrailblazorMarkupTests.Popover_ShouldFindAPopoverWithoutATriggerByItsTitle_WhenItOpensBesideAnAnchor`, `PopoverTests.Popover_ShouldOpenAtThePointAndCloseThroughTheHelper_WhenGivenAnAnchorPoint`

## Touch

- [x] A tap on the trigger opens the panel and moves focus in, as a click does. `TbPopover.razor`
- [x] A tap elsewhere closes it, through the browser's popover handling. `TbPopover.razor`
- [x] A finger held on an `OpenOnHover` trigger opens nothing, and a tap opens the panel to stay. `TouchTests.Popover_ShouldOpenToStayOnceTheFingerLifts_WhenItsHoverTriggerIsPressed`

## Focus

- [x] A panel with no controls takes focus itself. `PopoverTests.Popover_ShouldStayOpenAndTakeFocus_WhenTheTriggerIsClickedAfterAHover`
- [x] A panel clicked open before its script has loaded is placed and takes focus once it has, and an opening reported twice doesn't move focus a second time. `PopoverTests.Popover_ShouldPlaceItselfAndTakeFocus_WhenClickedBeforeItsScriptHasLoaded`, `PopoverTests.Popover_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice`
- [x] With `AttachOnFirstUse`, the popover's script starts when its trigger is first focused, pointed at or clicked, or the panel is opened from code, so a popover on every row costs no call to the browser until it's used. `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet`, `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScript_WhenThePointerReachesTheTrigger`, `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScript_WhenTheTriggerIsClickedWithoutFocus`, `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScriptAndOpen_WhenTheParentOpensItBeforeUse`, `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScript_WhenTurnedOffBeforeUse`
- [x] A trigger that waits for its first use listens for it only until then: its focus and pointer handlers are removed along with its `data-attach-on-use` mark, so later focus or a hover on the trigger no longer calls into .NET. `TbPopoverTests.AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet`
- [x] With `AttachOnFirstUse`, a popover that opens on hover opens on the hover that sets up its script. `PopoverTests.Popover_ShouldOpenOnTheFirstHover_WhenItAttachesOnFirstUseAndOpensOnHover`
- [x] With `AttachOnFirstUse`, the testing helper focuses the trigger to set up the script before it opens the popover. `PopoverTests.Popover_ShouldOpenThroughTheTestingHelper_WhenItAttachesOnFirstUse`
- [x] A panel opened from code and closed before its opening was reported still tells the parent it closed. `PopoverTests.Popover_ShouldTellTheParentItClosed_WhenItClosesBeforeTheOpeningFromCodeIsReported`
- [x] When the app opens a panel from code just as the user opens and closes it, the app's `Open` says whether the panel ended up open. `SlowLinkTests.Popup_ShouldStayOpenOnThePageToo_WhenCodeOpensItAsTheUserOpensAndClosesIt`
- [x] A panel opened from code takes focus too. `PopoverTests.Popover_ShouldOpenFromAnIconTriggerAndFromCode_WhenAskedEitherWay`
- [x] Closing returns focus to the trigger only if it was in the panel. `popover.js`
- [x] A panel that closes with the focus inside it gives the focus to its trigger as it starts to close, before the browser hides it. A panel opened from code or by hovering gives it to its trigger too, not to what had the focus as it opened, whether or not that control is still there. A control that takes the focus after that keeps it. `PopoverTests.Popover_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeThePopoverHearsItClosed`, `PopoverTests.Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard`, `PopoverTests.Popover_ShouldGiveFocusToItsTrigger_WhenItWasOpenedFromCodeAndEscapeClosesIt`, `PopoverTests.Popover_ShouldGiveFocusToItsTrigger_WhenTheControlItWasOpenedFromIsGoneAsItCloses`
- [x] When the trigger takes the focus back, it shows a focus ring only if the keyboard closed the panel. That holds in WebKit on Linux too: that browser rings whatever it gives the focus back to as a popover hides, but the panel has already moved the focus by then. A date picker's calendar is a popover. `DatePickerTests.Picker_ShouldRingItsButtonOnlyForTheKeyboard_WhenADayIsPicked`
- [x] A panel that closes and opens again before the browser has reported either, as two calls from code in one task do, takes focus again. `PopoverTests.Popover_ShouldTakeFocusAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither`
- [x] Focus in a panel the pointer opened keeps it open after the pointer leaves. `PopoverTests.Popover_ShouldStayOpen_WhenTheUserWorksInAHoverOpenedPanelAndThePointerLeaves`
- [x] A button click closing the panel from code returns focus to the trigger. `popover.js`
- [x] When a button in the panel removes the popover, such as with its row, at once or just after the panel closes, focus moves to the first control in what took its place, such as the next row, instead of falling to the page. With no control left in the list, focus goes to the list if it has a `tabindex`, and to the page if not. `FocusFallbackTests.Popover_ShouldFocusTheNextRow_WhenAButtonInItRemovesTheRowItIsIn`, `focus-scope.js`
- [x] When a virtualized list drops the popover's row as it scrolls out of view, focus falls to the page rather than pulling the list back. `FocusFallbackTests.Popover_ShouldLeaveFocusOnThePage_WhenItsRowScrollsOutOfAVirtualizedList`
- [x] Opening puts focus on a radio group's checked radio, not its first. `RadioStopsTests.Popover_ShouldTakeFocusOnTheCheckedRadio_WhenItOpens`
- [x] In forced colors, the popover has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] Its page says what it counts with a `TelemetryName`: shown, and each time the user opens its panel. `ExampleCatalogTests.Example_ShouldDocumentTelemetry_WhenAComponentCountsUses`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`
- [x] A word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`

## Testing helpers

- [x] With an `OpenChanged`, the popover counts each open and close in `data-open-commits` on its root once it has finished, and Playwright's `OpenAsync` and `CloseAsync` wait for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`
- [x] In bUnit, `OpenAsync` and `CloseAsync` wait up to `BunitContext.DefaultWaitTimeout` for the popover's script when its panel has `data-reports-toggles`, as an interactive popover with a bound `Open` or a `TelemetryName` does, and return at once without it. `ScriptWaitTests.Popover_ShouldWaitForItsScript_WhenABoundOpenAttachesItLate`, `ScriptWaitTests.Popover_ShouldNotWait_WhenNothingListensForItsToggles`

## Not applicable

- Keeping Tab inside the panel: it's non-modal, so Tab moves on and closes it. For a decision that blocks the page, use a dialog.
- Opening on keyboard focus: a hover trigger opens with Enter or Space, so moving through the page doesn't open panels.
