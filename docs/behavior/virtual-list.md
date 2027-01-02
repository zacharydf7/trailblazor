# Virtual list

Pattern: [Feed](https://www.w3.org/WAI/ARIA/apg/patterns/feed/), drawing only the items near the view

Familiar apps: a social feed or news reader that scrolls on and on, a chat history, a long activity log

## Keyboard

- [x] Page Down and Page Up move to the next or previous item, of any height, and bring it into view. `VirtualListTests.VirtualList_ShouldMoveBetweenItemsOfAnyHeight_WhenPageDownAndPageUpArePressed`
- [x] One item holds the tab stop: the one focus last rested on. `VirtualListTests.VirtualList_ShouldMoveBetweenItemsOfAnyHeight_WhenPageDownAndPageUpArePressed`
- [x] Ctrl+End moves to the first control after the list, and Ctrl+Home to the last one before it. `VirtualListTests.VirtualList_ShouldLeaveTheFeed_WhenCtrlEndOrCtrlHomeIsPressed`
- [x] These keys stay with a text field inside an item, and the feed leaves alone the tab stops of a component inside one, such as a toggle group. `VirtualListTests.VirtualList_ShouldLeaveTheKeysAndTabStopsOfItsItemsControls_WhenTheyHaveFocus`
- [x] When the focused item scrolls out and is no longer drawn, focus moves to the list, and Page Down goes on from that item. `VirtualListTests.VirtualList_ShouldKeepTheKeysWorking_WhenTheFocusedItemScrollsOutOfTheList`

## Pointer

- [x] Scrolling draws the items coming into view. `VirtualListTests.VirtualList_ShouldKeepTheKeysWorking_WhenTheFocusedItemScrollsOutOfTheList`
- [x] `ScrollToAsync` draws a far item, scrolls it into view and can focus it. `VirtualListTests.ScrollToAsync_ShouldDrawAndFocusAFarItem_WhenCalled`, `TbVirtualListTests.ScrollToAsync_ShouldAskTheBrowserToScrollAndFocus_WhenCalled`
- [x] `ScrollToAsync` with `focus` leaves focus alone if the user has gone on to another control, in the list or outside it, by the time the list's script or the item has loaded, and still scrolls. Focus that the page moved by itself, such as back to the opener when a dialog closed, doesn't count. Page Down then moves on from the item that has focus. `AskedFocusTests.VirtualList_ShouldLeaveFocusInTheItemsFieldTheUserWentTo_WhenItsScriptArrivesLater`, `AskedFocusTests.VirtualList_ShouldLeaveFocusInTheIframeTheUserWentTo_WhenItsScriptArrivesLater`, `AskedFocusTests.VirtualList_ShouldMoveOnFromTheItemTheUserWentTo_WhenItsScriptArrivesLater`, `AskedFocusTests.VirtualList_ShouldLeaveFocusOnTheControlTheUserWentTo_WhenTheItemLoadsSlowly`, `AskedFocusTests.VirtualList_ShouldFocusTheItem_WhenTheUserStaysOnTheButtonThatAsked`, `AskedFocusTests.VirtualList_ShouldFocusTheItem_WhenTheDialogThatAskedClosesAndGivesFocusBack`
- [x] A `ScrollToAsync` call made before the list's script has attached, such as in the page's first render, waits for the script and then scrolls, and calls made while the list opens at its `InitialIndex` run after it, in turn. `VirtualListTests.ScrollToAsync_ShouldWaitForTheScriptAndScroll_WhenCalledInTheFirstRender`, `TbVirtualListTests.ScrollToAsync_ShouldRunEachCallInTurn_WhenCalledWhileTheListOpensAtItsInitialIndex`
- [x] `InitialIndex` opens the list with that item at the top of the view, without scrolling the page. The list stays hidden until it gets there, even while the page prerenders, so it doesn't jump from the first items; a provider's list waits for the provider's first answer, and shows its empty content at once when that has no items. A negative `InitialIndex` throws. `VirtualListTests.InitialIndex_ShouldShowTheListFirstWithThatItemAtTheTop_WhenSet`, `VirtualListTests.InitialIndex_ShouldWaitForTheProvidersCount_WhenTheListHasAProvider`, `VirtualListTests.InitialIndex_ShouldShowTheEmptyContentWithoutWaiting_WhenTheProviderHasNoItems`, `TbVirtualListTests.InitialIndex_ShouldScrollItToTheTopAndThenShowTheList_WhenTheScriptAttaches`, `TbVirtualListTests.Render_ShouldThrow_WhenTheInitialIndexIsNegative`
- [x] When the script that scrolls the list to its `InitialIndex` hasn't arrived after 5 seconds, the list shows from its first item. `ScriptRetryTests.VirtualList_ShouldShowItsItemsAfterAWhile_WhenItsScriptDoesntArrive`
- [x] With a `KeySelector`, each item carries its key as `data-context-key`, so a context menu around the list opens for the item that was right-clicked, or the focused item when Shift+F10 is pressed, far down the list too, and `TryGetItem` turns the key back into the item. Without a `KeySelector`, items carry no key and `TryGetItem` throws. `ListContextMenuTests.Menu_ShouldActOnTheDrawnItem_WhenAVirtualListHasScrolled`, `TbVirtualListTests.TryGetItem_ShouldFindTheItemOfAContextKey_WhenTheListHasAKeySelector`, `TbVirtualListTests.TryGetItem_ShouldAskForAKeySelector_WhenTheListHasNone`

## Touch

- [x] Swiping scrolls the list and draws the items coming into view, in Chromium. `TouchTests.VirtualList_ShouldDrawTheItemsComingIntoView_WhenAFingerSwipesIt`

## Focus

- [x] Screen readers hear a feed named by its label, and each item as an article with its place and the total, named by `ItemLabel`. `TbVirtualListTests.Render_ShouldBeANamedFeedOfArticlesWithTheirPlaces_WhenGivenItems`
- [x] A `PageProvider` that doesn't count its items loads a page more as the list scrolls near the end, with each item's `aria-setsize` -1 until a page says no more follow and the items are counted, and `ScrollToAsync`, Page Down and the Playwright helper's `ItemAsync(index)` reach as far as a page past the items loaded; `RefreshDataAsync` starts the count again. It takes the place of `Items` and `ItemsProvider`, and only one of the three may be set. `VirtualListTests.PageProvider_ShouldLoadMoreItemsAsTheyScrollIntoView_WhenItDoesntCountThem`, `TbVirtualListTests.PageProvider_ShouldCountTheItems_WhenThePageItAskedForSaysNoMoreFollow`, `TbVirtualListTests.Render_ShouldThrow_WhenGivenItemsAndAPageProvider`, `TbVirtualListTests.RefreshDataAsync_ShouldLeaveTheCountUnknownAgain_WhenThePagesNowSayMoreFollow`, `VirtualListTests.ItemAsync_ShouldReachAnItemPastThoseLoaded_WhenThePageProviderHasntSaidWhereTheyEnd`, `UncountedReachTests.Take_ShouldEndTheItemsWhereAnEmptyPageStarts_WhenThePageBeforeFilledUpToIt`
- [x] The feed is busy while a provider loads, and the total comes from the provider. `TbVirtualListTests.Render_ShouldBeBusyWhileItLoadsAndThenShowTheTotal_WhenGivenAProvider`
- [x] Once the page is interactive, the feed stays busy until its first items are drawn, so it's never empty without being busy. `VirtualListTests.Feed_ShouldBeBusyUntilItsFirstItemsAreDrawn_WhenThePageTurnsInteractive`
- [x] After each provider load, such as a jump to a far item, the feed stays busy until the loaded items replace the placeholders. A load that gives no items ends the wait itself. `VirtualListTests.Feed_ShouldBeBusyUntilTheItemsItJumpedToAreDrawn_WhenAProviderLoadsThem`, `TbVirtualListTests.Render_ShouldStopBeingBusy_WhenAProviderLoadGivesNoItems`
- [x] A provider that throws shows a message with Retry at the bottom of the view, reads it out and raises `OnLoadFailed`, and the rest of the page keeps working. The items already loaded stay, `EmptyContent` isn't shown, and the list is a `group` while it holds the button. Retry loads the items in view and moves focus to the list. `TbVirtualListTests.ItemsProvider_ShouldKeepItsItemsAndOfferToTryAgain_WhenALaterLoadFails`, `TbVirtualListTests.ItemsProvider_ShouldShowTheFailureAndNoEmptyContent_WhenTheFirstLoadFails`, `FailedLoadTests.VirtualList_ShouldLeaveThePageAnsweringAndLoadOnRetry_WhenItsItemsFailToLoad`, `FailedLoadTests.VirtualList_ShouldLeaveThePageAnsweringAndLoadOnRetry_WhenAPageFailsToLoad`
- [x] A list with an `InitialIndex` shows the message right away when its first load fails, and going from a provider to `Items` drops it. `FailedLoadTests.VirtualList_ShouldShowTheFailureWithoutWaiting_WhenItOpensAtAnItem`, `TbVirtualListTests.Items_ShouldDropTheFailure_WhenTheAppStopsUsingItsProvider`
- [x] Items changed in place show again on the next render. `TbVirtualListTests.Render_ShouldShowTheItemsAgain_WhenTheListChangesInPlace`
- [x] With no items, the empty content shows, in a group named like the list, since a feed holds only articles. `TbVirtualListTests.Render_ShouldShowTheEmptyContent_WhenThereAreNoItems`
- [x] Before the page is interactive, every item in `Items` shows. `VirtualListTests.VirtualList_ShouldShowEveryItem_WhenThePageIsStatic`
- [x] `ScrollToAsync` refuses a place past the last item, or with a `PageProvider` whose end isn't known, past a page beyond the items loaded. `TbVirtualListTests.ScrollToAsync_ShouldThrow_WhenThePlaceIsPastTheLastItem`, `TbVirtualListTests.ScrollToAsync_ShouldReachAPagePastTheItemsLoaded_WhenThePageProviderHasntSaidWhereTheyEnd`
- [x] When the focused item is removed, by a button in it or a choice in the context menu, focus goes to the item that takes its place, or to the new last one. `VirtualListTests.VirtualList_ShouldFocusTheNextPostOrTheNewLastOne_WhenTheFocusedOneIsRemoved`, `ListContextMenuTests.Menu_ShouldActOnTheDrawnItem_WhenAVirtualListHasScrolled`
- [x] With a `KeySelector`, an item keeps what it holds, such as text typed in a reply box, and focus when another arrives above it, for as long as it is drawn, and Page Down goes on from that item. Items with the same key all show. `VirtualListTests.VirtualList_ShouldKeepTheReplyAndFocusInTheirPost_WhenAnotherArrivesAbove`, `TbVirtualListTests.Items_ShouldKeepWhatTheyHold_WhenAnotherIsAddedAboveThem`, `TbVirtualListTests.Render_ShouldShowEveryItem_WhenTwoHaveTheSameKey`

## Telemetry

- [x] With a `TelemetryName`, each `ItemsProvider` or `PageProvider` call is traced, with the number of items that came back, and timed with the action `load`, one that throws counts in `trailblazor.control.failed` and is logged as a warning, and a press on Retry counts as `retry`. `LoadFailureTests.VirtualList_ShouldLogAWarningAndCountTheFailure_WhenItsProviderThrows`, `TbVirtualListTests.PageProvider_ShouldCountTraceAndTimeTheFailedLoad_WhenItThrows`, `TbVirtualListTests.Load_ShouldBeTracedAndTimedWithTheItemsThatCameBack_WhenTheListHasATelemetryName`

## Not applicable

- Choosing items: a feed is for reading; use a list box to choose.
- Arrow keys between items: the feed pattern leaves them to scrolling and to the controls inside each item.
