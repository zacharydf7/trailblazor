# Menu

Pattern: [Menu button](https://www.w3.org/WAI/ARIA/apg/patterns/menu-button/), [Menu](https://www.w3.org/WAI/ARIA/apg/patterns/menubar/)

Familiar apps: Windows and macOS menus, VS Code's and Google Docs' menus

## Keyboard

- [x] Enter or Space on the trigger opens the menu on its first item. `TbMenu.razor`
- [x] Down on the trigger opens it on its first item. `MenuTests.Menu_ShouldOpenFromACustomTriggerWithTheKeyboard_WhenGivenATrigger`
- [x] Up on the trigger opens it on its last item. `MenuTests.Menu_ShouldMoveFocusWithTheKeyboard_WhenOpen`
- [x] Up and Down move through the items and wrap at the ends. `MenuTests.SubMenu_ShouldKeepTheKeysWithinEachList_WhenOpenedAndClosedWithTheArrowKeys`
- [x] Home and End jump to the first and last item, and a letter to the next item that starts with it. `MenuTests.Menu_ShouldMoveFocusWithTheKeyboard_WhenOpen`
- [x] Enter chooses the item, closes the menu and refocuses the trigger. `MenuTests.Menu_ShouldRunTheItemCloseAndRefocusTheTrigger_WhenAnItemIsChosenWithEnter`
- [x] Space chooses the item too. `MenuTests.Menu_ShouldChooseTheItem_WhenSpaceIsPressed`
- [x] Enter and Space follow a link item. `MenuTests.LinkItem_ShouldFollowItsAddress_WhenChosenWithEnterOrSpace`
- [x] A disabled item can be reached, and Enter or Space on it does nothing. `MenuTests.Menu_ShouldFocusADisabledItemButNotChooseIt_WhenEnterOrSpaceIsPressed`
- [x] A disabled item's `DisabledReason` takes its description's place, shown and read after its text; an enabled item keeps its own description. `DisabledReasonTests.Render_ShouldShowTheReasonAsTheItemsDescription_WhenAMenuItemIsDisabled`, `DisabledReasonTests.Render_ShouldKeepTheItemsOwnDescription_WhenAMenuItemIsEnabled`
- [x] Right opens a submenu on its first item, and Left closes it back to its item. `MenuTests.SubMenu_ShouldKeepTheKeysWithinEachList_WhenOpenedAndClosedWithTheArrowKeys`
- [x] In right-to-left text, Left opens a submenu and Right closes it. `MenuTests.SubMenu_ShouldOpenWithTheLeftArrow_WhenThePageIsRightToLeft`
- [x] Escape closes one level at a time, and each level returns focus to what opened it. `MenuTests.SubMenu_ShouldCloseOneLevelAtATime_WhenEscapeIsPressed`
- [x] Tab closes the menu and moves on. `MenuTests.Menu_ShouldCloseAndMoveOn_WhenTabIsPressed`
- [x] A `KeepOpen` item leaves the menu open on a click, Enter or Space. `MenuTests.Menu_ShouldStayOpen_WhenAKeepOpenItemIsChosenByClickSpaceOrEnter`
- [x] Enter or Space on an item whose submenu the pointer opened goes into the submenu. `MenuTests.SubMenu_ShouldGoIntoTheSubmenu_WhenEnterIsPressedOnItsItemAfterThePointerOpenedIt`, `MenuTests.SubMenu_ShouldGoIntoTheSubmenu_WhenSpaceIsPressedOnItsItemAfterThePointerOpenedIt`
- [x] Alt, Ctrl, Shift or Cmd with an arrow on the trigger leaves the menu closed, and the key stays with the browser. `MenuTests.Menu_ShouldStayClosed_WhenAnArrowIsPressedWithAModifierOnTheTrigger`
- [x] A trigger that's off opens by no key, including a custom one that stays focusable or is loading. `OffTriggerTests.Menu_ShouldStayClosed_WhenAnArrowIsPressedOnACustomTriggerThatIsOff`
- [x] A trigger that waits for its first use listens for it only until then: its focus and pointer handlers are removed along with its `data-attach-on-use` mark, so later focus or a hover on the trigger no longer calls into .NET. `TbMenuTests.AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet`
- [x] With `AttachOnFirstUse`, the menu's script starts once its trigger is first focused, pointed at or clicked, so a row's move handle costs no call to the browser until it's used. A menu the parent opens before it's used starts its script at once, and its trigger carries no first-use marker. `TbMenuTests.AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet`, `TbMenuTests.AttachOnFirstUse_ShouldStartTheScript_WhenThePointerReachesTheTrigger`, `TbMenuTests.AttachOnFirstUse_ShouldStartTheScript_WhenTheTriggerIsClickedWithoutFocus`, `TbMenuTests.AttachOnFirstUse_ShouldStartTheScriptAndOpen_WhenTheParentOpensItBeforeUse`, `SortableTests.Handle_ShouldChooseFromItsMenu_WhenTheTestingHelperUsesItAsThePageLoads`
- [x] With `AttachOnFirstUse`, only the trigger is on the page until that first use, so a move handle in a data grid, a tree or a sortable list draws no menu until it's used. A statically rendered menu, which can't hear of its first use, draws its items at once; a prerendered one opens nothing until the page is interactive. A menubar's menus, which open from one another, are drawn at once too. `TbMenubarTests.Menu_ShouldBeDrawnAtOnce_WhenItAttachesOnFirstUse`, `TbMenuTests.AttachOnFirstUse_ShouldDrawOnlyTheTrigger_WhenNotUsedYet`, `TbMenuTests.AttachOnFirstUse_ShouldDrawTheMenuAtOnce_WhenThePageIsStatic`, `TbDataGridTests.RowMove_ShouldDrawAndStartNoMenuForItsHandles_WhenALongGridRenders`, `TreeReorderTests.Menu_ShouldNotBeDrawn_WhenItsHandleIsNotUsedYet`, `TbSortableTests.Menu_ShouldNotBeDrawn_WhenItsHandleIsNotUsedYet`
- [x] With `AttachOnFirstUse`, a click or Enter that comes before the menu is on the page, as over a slow link, still opens it once, with its first item focused, and later clicks close and open it as on any menu. An opening that comes late leaves the menu closed if the user has closed it since, or moved the focus elsewhere. `MenuOnUseTests.Menu_ShouldStayClosed_WhenClosedBeforeTheServerAnswersTheClickThatOpenedIt`, `MenuOnUseTests.Menu_ShouldStayClosed_WhenTheFocusMovesOnBeforeTheMenuIsDrawn`, `MenuOnUseTests.Menu_ShouldOpenOnceWithItsFirstItemFocused_WhenClickedBeforeTheServerHearsOfIt`, `MenuOnUseTests.Menu_ShouldOpen_WhenEnterIsPressedBeforeTheServerHearsOfTheFocus`, `MenuOnUseTests.Menu_ShouldOpenAndCloseByClicks_WhenItHasBeenOnlyPointedAt`, `MenuOnUseTests.Menu_ShouldOpen_WhenAnAssistiveToolClicksItInWebAssembly`, `TbMenuTests.AttachOnFirstUse_ShouldOpenTheMenuOnce_WhenTheTriggerIsClickedBeforeItIsDrawn`
- [x] With `AttachOnFirstUse`, the testing helpers draw the menu themselves, so a test reads and chooses its items as on any menu. `MenuOnUseTests.Menu_ShouldBeReadChosenFromAndClosedByTheTestingHelper_WhenNotUsedYet`, `TrailblazorMarkupTests.Menu_ShouldReadAndChooseItsItems_WhenItAttachesOnFirstUse`
- [x] An item's `Shortcut` shows its keys at its end and sets `aria-keyshortcuts`, and its `Description` is read after its name; neither changes the name a test or a screen reader finds the item by. A checkbox item takes `Description`, `Shortcut` and `DisabledReason` too, and raises `CheckedChanged` and then `OnClick` when chosen. `TbMenuCheckboxItemTests.Click_ShouldDescribeItselfShowItsKeysAndRunOnClickLast_WhenGivenThem`, `TbMenuCheckboxItemTests.Render_ShouldDescribeTheItemByItsReason_WhenDisabledWithOne`, `MenuTests.Item_ShouldKeepItsNameAndDescribeItsHintAndShortcut_WhenGivenADescriptionAndAShortcut`, `TbMenuTests.Item_ShouldDescribeItselfAndShowItsShortcut_WhenGivenADescriptionAndAShortcut`

## Pointer

- [x] A `Placement` or `Align` changed after the page is interactive takes effect, since the script attaches again with it. `TbMenuTests.Placement_ShouldAttachTheScriptAgainWithTheNewOptions_WhenPlacementOrAlignChanges`, `TbMenuTests.Placement_ShouldOpenTheMenuAgain_WhenItChangesWhileOpen`
- [x] A click on the trigger opens the menu with its first item focused. `MenuTests.Menu_ShouldOpenWithTheFirstItemFocused_WhenTheTriggerIsClicked`
- [x] A second click on the trigger, or a click outside, closes it. `TbMenu.razor`
- [x] A click on an item runs it and closes every open list. `MenuTests.SubMenu_ShouldRunTheItemAndCloseEveryMenu_WhenOneOfItsItemsIsChosen`
- [x] With a `TelemetryName`, an item records how long its `OnClick` took in `trailblazor.handler.duration`. `HandlerDurationTests.MenuItem_ShouldRecordHowLongItsHandlerTook_WhenChosen`
- [x] With `TimeInteractions` on and a `TelemetryName`, the browser times an item's click to the paint after the app has handled it, not at the menu's own close or a quicker item's answer, and it's recorded in `trailblazor.interaction.duration` under `TbMenuItem`. `InteractionTimingTests.MenuItem_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile`, `InteractionTimingTests.MenuItem_ShouldTimeTheSlowChoiceToItsAnswer_WhenAQuickOneIsChosenWhileItRuns`, `InteractionDurationTests.Root_ShouldRecordTheMenuItemsTime_WhenItWasChosen`
- [x] With `TimeInteractions` on and a `TelemetryName`, an item with an `Href` chosen with Space, which the menu's script clicks, is timed from the key, with `trailblazor.input` `keyboard`. `InteractionTimingTests.MenuItem_ShouldTimeTheChoiceFromTheKey_WhenALinkItemIsChosenWithSpace`
- [x] With `TimeInteractions` on, a disabled item, or one rendered statically, carries no `data-tb-telemetry` mark, so a click on it isn't timed. `InteractionDurationTests.Mark_ShouldBeLeftOff_WhenTheButtonOrMenuItemIsDisabled`, `InteractionDurationTests.Mark_ShouldBeLeftOff_WhenTheControlsRenderStatically`
- [x] A click on a disabled item leaves the menu open and runs nothing. `MenuTests.Menu_ShouldStayOpenAndDoNothing_WhenADisabledItemIsChosen`
- [x] With a `Comparer` on a radio group, such as one matching entities by id, a value loaded again still checks its item. `ComparerTests.MenuRadioGroup_ShouldCheckTheReloadedValuesItem_WhenGivenAComparer`
- [x] Resting on a submenu's item opens the submenu, and focus doesn't go into it. `MenuTests.SubMenu_ShouldOpenWithoutTakingFocus_WhenThePointerRestsOnItsItem`
- [x] Crossing an item quickly doesn't open its submenu. `MenuTests.SubMenu_ShouldNotOpen_WhenThePointerCrossesItsItemAndLeavesTheMenu`
- [x] Resting on another item closes an open submenu. `MenuTests.SubMenu_ShouldClose_WhenThePointerRestsOnAnotherItem`
- [x] A submenu stays open while the pointer heads for it across other items. `MenuTests.SubMenu_ShouldStayOpen_WhenThePointerPausesOnAnotherItemOnItsWayToTheSubmenu`
- [x] A click on an item whose submenu is open goes into the submenu. `MenuTests.SubMenu_ShouldGoIntoTheSubmenu_WhenItsItemIsClickedAfterThePointerOpenedIt`
- [x] A menu too long for the window scrolls and stays on screen. `MenuTests.Menu_ShouldStayOnScreenAndScroll_WhenNoSideHasRoomForAllItsItems`
- [x] The item under the pointer is the active one, so a key pressed next acts on it. `MenuTests.Menu_ShouldChooseTheItemUnderThePointer_WhenEnterIsPressedAfterHovering`, `MenuTests.Menu_ShouldMoveOnFromTheItemUnderThePointer_WhenAnArrowIsPressedAfterHovering`, `MenuTests.Menu_ShouldFocusTheItemUnderThePointer_WhenTheItemIsDisabled`, `MenuTests.SubMenu_ShouldCloseAndFocusTheItemUnderThePointer_WhenThePointerStaysOnAnotherItemPastTheGraceTime`
- [x] Only one item is highlighted, whether the pointer or a key moved last, besides any item whose submenu is open. `MenuTests.Menu_ShouldHighlightOnlyTheFocusedItem_WhenAKeyMovesFocusOffTheItemUnderThePointer`
- [x] The item Enter would choose stays highlighted after the pointer leaves the menu. `MenuTests.Menu_ShouldKeepTheItemEnterWouldChooseHighlighted_WhenThePointerLeaves`, `MenuTests.Menu_ShouldOutlineTheItemEnterWouldChoose_WhenColorsAreForced`
- [x] An item focused before the script attaches keeps the focus once it does. `MenuOnUseTests.Menu_ShouldLeaveFocusOnTheItem_WhenItIsReachedBeforeTheScriptArrives`
- [x] Before the script attaches, or on a static page, the item under the pointer is highlighted. `MenuTests.Menu_ShouldHighlightTheItemUnderThePointer_WhenThePageIsStatic`
- [x] A key that moves focus off an item closes the submenu open from it. `MenuTests.SubMenu_ShouldCloseAndLoseItsItemsHighlight_WhenAKeyMovesFocusOffItsItem`, `MenuTests.SubMenu_ShouldClose_WhenALetterMovesFocusOffItsItem`
- [x] A key press stops the pointer's timers, so no submenu opens or closes late. `MenuTests.SubMenu_ShouldKeepFocusInside_WhenEnterGoesInBeforeTheGraceTimeRunsOut`, `MenuTests.SubMenu_ShouldNotOpen_WhenAKeyMovesFocusBeforeTheHoverDelayEnds`
- [x] A key that doesn't move focus still closes a submenu open from another item, and Escape closes only that submenu. `MenuTests.SubMenu_ShouldClose_WhenAKeyThatMovesNothingIsPressedBeforeTheHoverDelayEnds`, `MenuTests.SubMenu_ShouldCloseOneLevel_WhenEscapeIsPressedBeforeTheHoverDelayEnds`
- [x] Once a key has moved focus off an item, moving the pointer over it reopens its submenu after the hover delay. `MenuTests.SubMenu_ShouldReopenAfterTheHoverDelay_WhenThePointerMovesOnItsItemAfterAKeyClosedIt`
- [x] Moving the pointer after a key press brings focus back to the item under the pointer, unless the key went into that item's submenu. `MenuTests.Menu_ShouldFocusTheItemUnderThePointerAgain_WhenThePointerMovesAfterAKey`, `MenuTests.SubMenu_ShouldKeepFocusInside_WhenThePointerMovesOnItsItem`, `MenuTests.SubMenu_ShouldLeaveFocusOnTheItemUnderThePointer_WhenThePointerMovesOffToAnotherItem`, `MenuTests.SubMenu_ShouldClose_WhenThePointerMovesOnAnotherItemAfterAKeyWentIntoIt`
- [x] While the pointer crosses other items on the way to a submenu, focus stays on the item that opened it, then moves to the item where the pointer arrives. `MenuTests.SubMenu_ShouldKeepFocusOnItsItemUntilThePointerArrives_WhenThePointerCrossesAnotherItem`

## Touch

- [x] A tap on the trigger or an item works as a click, and a tap outside closes the menu through the browser's popover handling. `TbMenu.razor`
- [x] A tap on a submenu's item opens it, and a second tap goes in; hover handling ignores anything but a mouse. `menu.js`
- [x] A submenu in a narrow window, such as a phone's, stays on screen and usable, overlapping its menu if it must. `NarrowPlacementTests.SubMenu_ShouldStayInsideTheWindowAndUsable_WhenNeitherSideHasRoom`
- [x] `ItemSize` sets the height and text of the items in a menu and its submenus, in steps that follow the density; `Large` also enlarges the icon, check and chevron, which stay one size, and the description stays a step smaller than the text. A small item stays at least 24px high. `Size` sizes the trigger alone. `SizeTests.Menu_ShouldStepItsItemsWithDensityAndKeepTheirPartsInLine_WhenItemSizeIsSet`, `TbMenuTests.ItemSize_ShouldSizeTheListThatHoldsItsSubmenusAndLeaveTheTrigger_WhenGiven`
- [x] `--tb-menu-item-height`, `--tb-menu-item-font-size` and `--tb-menu-item-icon-size`, set on `:root` or around a menu, size every menu's items with no other CSS. A menu with an `ItemSize` other than `Medium` keeps its own steps, an icon the app puts in an item keeps its own size, and a speed dial's actions keep theirs. `TokensTests.ComponentToken_ShouldRestyleOnlyItsComponent_WhenSetAroundIt`

## Focus

- [x] A menu or submenu clicked open before its script has loaded is placed and takes focus once it has, and an opening reported twice doesn't move focus a second time. `MenuTests.Menu_ShouldPlaceItselfAndFocusTheFirstItem_WhenClickedBeforeItsScriptHasLoaded`, `MenuTests.SubMenu_ShouldPlaceItselfAndTakeFocus_WhenClickedBeforeTheScriptHasLoaded`, `MenuTests.Menu_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice`
- [x] A disabled menu's built-in trigger with a `DisabledReason` stays a tab stop, marked `aria-disabled` and described by the reason, and a click, Enter, Space or Down on it opens nothing. `TbMenuTests.Render_ShouldKeepTheTriggerATabStopAndSayWhy_WhenDisabledWithAReason`, `OffTriggerTests.Menu_ShouldStayClosedAndSayWhy_WhenItsBuiltInTriggerIsOffWithAReason`
- [x] A menu opened from code and closed before its opening was reported still tells the parent it closed. `MenuTests.Menu_ShouldTellTheParentItClosed_WhenItClosesBeforeTheOpeningFromCodeIsReported`
- [x] A click outside leaves focus where the click put it. `menu.js`
- [x] A menu that closes with the focus inside it gives the focus to its trigger as it starts to close, before the browser hides it. A menu opened from code gives it to its trigger too, not to what had the focus as it opened. A control that takes the focus after that keeps it. `MenuTests.Menu_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeTheMenuHearsItClosed`, `MenuTests.Menu_ShouldGiveFocusToItsTrigger_WhenItWasOpenedFromCodeAndEscapeClosesIt`
- [x] An item that opens a dialog leaves the trigger as the place focus returns to. `pointer-origin.js`
- [x] After an item is chosen the trigger has the focus again, with a focus ring only if the keyboard chose. That holds in WebKit on Linux too: that browser rings whatever it gives the focus back to as a popover hides, but the menu has already moved the focus to the trigger by then. `MenuTests.Menu_ShouldRingItsTriggerOnlyForTheKeyboard_WhenAnItemIsChosenWhileAFieldHadFocus`
- [x] A menu that closes and opens again before the browser has reported either, as two calls from code in one task do, takes focus on its first item again. `MenuTests.Menu_ShouldFocusItsFirstItemAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither`
- [x] A letter typed on an item to jump to another has its default prevented, as the menu's other keys do, so a single-letter shortcut of the app's doesn't also run. `MenuTests.Menu_ShouldKeepALetterFromThePagesOwnShortcuts_WhenItJumpsToAnItem`
- [x] In forced colors, the open menu has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the item whose submenu is open takes the system's highlight colors, so it stays marked once focus moves into the submenu. `MenuTests.SubMenu_ShouldHighlightTheItemThatOpenedIt_WhenColorsAreForced`
- [x] When the chosen item's handler removes the trigger, such as a Delete item that removes the trigger's row, focus moves to the first control in what took its place, such as the next row, instead of falling to the page; focus the user has moved elsewhere stays there. `FocusFallbackTests.Menu_ShouldFocusTheNextRow_WhenItsItemRemovesTheRowItWasOpenedFrom`, `FocusFallbackTests.Menu_ShouldLeaveFocusAlone_WhenTheTriggerGoesAfterFocusHasMovedOn`
- [x] The menu fades in. In Chrome and Edge it fades out once closed, inert and hidden from screen readers and role queries, with focus already back on the trigger and the testing helpers reading it as closed; other browsers take it away at once. With reduced motion it opens and closes at once. `MotionTests.Popup_ShouldStartFaded_WhenItOpens`, `MotionTests.Popup_ShouldStayShownButInertHiddenAndClosedWhileItFadesOut_WhenEscapeIsPressed`, `MotionTests.Popup_ShouldCloseAtOnce_WhenTheBrowserCantHoldItWhileItFades`, `MotionTests.Popup_ShouldOpenAndCloseAtOnce_WhenMotionIsReduced`

## Testing helpers

- [x] The menu counts each open and close in `data-open-commits` on its list once the app's `OpenChanged` has finished, and Playwright's `OpenAsync` and `CloseAsync` wait for it, as `ChooseAsync` does for the close a choice causes, unless the item has `KeepOpen`. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`
- [x] `IsDisabled(path)` reads whether an item is disabled, in a submenu too, without opening the menu. `TbMenuTests.Driver_ShouldReadWhetherAnItemIsDisabled_WhenItIsInASubmenuOfAClosedMenu`, `MenuTests.Helper_ShouldReadWhetherAnItemIsDisabled_WhenTheMenuIsClosed`

## Not applicable

- Guarding a long menu against the move a browser sends after the menu scrolls under a resting pointer, as the lists are guarded: WebKit's move for such a scroll was seen to land on the menu's own element, not on an item, so it takes nothing from the keys, and no test could be written that fails without such a guard.
- A menu bar, and hover switching between open menus: a menu opens from one button.
- A context menu: `TbContextMenu` covers it.
- Press, drag and release: a menu opens with a click, and an item is chosen with a second one.
- Typing several letters to match a label: the pattern asks for one, and menus are short.
- Space toggling a checkbox or radio item without closing, which the pattern makes optional: `KeepOpen` decides, for Enter and Space alike.
