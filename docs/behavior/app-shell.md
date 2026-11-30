# App shell

Pattern: [Disclosure navigation menu](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/examples/disclosure-navigation/), in a page of banner, navigation and main landmarks

Familiar apps: the sidebar and top bar of a mail app, and of a cloud provider's console

## Keyboard

- [x] The skip link shows when it has focus, and Enter on it moves focus to the page's content, where Tab goes on. `AppShellTests.SkipLink_ShouldShowAndMoveFocusToTheContent_WhenItIsUsed`
- [x] Tab moves between the links and group buttons, each its own tab stop, a disabled link or group too. `TbNavLink.razor`, `TbNavGroup.razor`, `TbNavMenuTests.Disabled_ShouldKeepTheLinkFocusableButNeverFollowedOrCurrent_WhenSet`
- [x] Enter or Space on a group's button opens or closes it, even a group holding the current page. `TbNavMenuTests.Group_ShouldOpenItsLinks_WhenItsButtonIsPressed`, `TbNavMenuTests.Group_ShouldClose_WhenItsButtonIsPressedWhileItHoldsTheCurrentPage`
- [x] Escape closes the navigation drawer and gives focus back to the menu button, as any drawer does. `DrawerTests.Drawer_ShouldCloseAndGiveFocusBack_WhenEscapeIsPressed`
- [x] Escape closes the aside's drawer and gives focus back to the button that opened it, and the aside stays closed. `AppShellTests.Aside_ShouldOpenInADrawerAndGiveFocusBackOnEscape_WhenOpenedOnANarrowWindow`

## Pointer

- [x] Following a link marks it as the current page and unmarks the one before. `AppShellTests.AppShell_ShouldMarkTheLinkToThePageItIsOn_WhenALinkIsFollowed`, `TbNavMenuTests.Render_ShouldMoveTheCurrentMark_WhenTheAddressChanges`
- [x] A disabled link or group can't be followed or opened and is never current; a disabled group stays closed even when it holds the current page, and opens once it's enabled again. `TbNavMenuTests.Disabled_ShouldKeepTheLinkFocusableButNeverFollowedOrCurrent_WhenSet`, `TbNavMenuTests.Group_ShouldStayClosedAndRefuseToOpen_WhenDisabled`, `TbNavMenuTests.Group_ShouldOpen_WhenItIsEnabledAgainWhileItHoldsTheCurrentPage`
- [x] A `NewTab` link opens a new tab and tells screen readers so, `ForceLoad` loads a whole new page, and `OnClick` runs as it's followed. `TbNavMenuTests.NewTab_ShouldOpenANewTabAndSaySo_WhenSet`, `TbNavMenuTests.OnClick_ShouldRun_WhenTheLinkIsFollowed`, `TbNavMenuTests.ForceLoad_ShouldMarkTheLink_WhenSet`, `LinkTests.Link_ShouldLoadAWholeNewPageOnlyWithForceLoad_WhenFollowed`
- [x] Attributes the link doesn't know, such as `target` or `data-testid`, go on its `a`, and its `Class` and `Style` on its list item. `TbNavMenuTests.Render_ShouldPutClassAndStyleOnTheItemAndAttributesOnTheLink_WhenTheyArePassed`
- [x] A link matches the address as Blazor's `NavLink` does: under its address by default, or exactly with `NavLinkMatch.All`. `TbNavMenuTests.IsCurrent_ShouldMatchAsBlazorsNavLinkDoes_WhenGivenAnAddress`
- [x] A group holding the current page is open as the page arrives, before it is interactive. `AppShellTests.AppShell_ShouldOpenTheGroupHoldingThePage_WhenThePageLoads`, `TbNavMenuTests.Group_ShouldOpenByItself_WhenItHoldsTheCurrentPage`
- [x] On a wide window, the menu button narrows the navigation to a rail of icons and labels. `AppShellTests.MenuButton_ShouldNarrowTheNavigationToARail_WhenTheWindowIsWide`, `TbAppShellTests.CollapseButton_ShouldNarrowTheNavigationToARail_WhenPressed`
- [x] On a narrow window, the navigation leaves the page, the menu button opens it in a drawer, and following a link closes the drawer. `AppShellTests.MenuButton_ShouldOpenTheNavigationInADrawer_WhenTheWindowIsNarrow`, `TbAppShellTests.Navigation_ShouldCloseTheDrawer_WhenTheAddressChanges`
- [x] On a wide window, an open aside sits beside the page at its end and narrows it, without taking focus. `AppShellTests.Aside_ShouldSitBesideThePageAtTheEnd_WhenOpenedOnAWideWindow`, `TbAppShellTests.Aside_ShouldSitBesideThePageAsANamedLandmark_WhenOpenOnAWideWindow`, `TbAppShellTests.Aside_ShouldBeLeftOut_WhenClosed`
- [x] On a narrow window, the aside opens in a drawer from the end, and dismissing the drawer closes the aside. `TbAppShellTests.Aside_ShouldOpenInADrawerFromTheEnd_WhenOpenedOnANarrowWindow`, `TbAppShellTests.Aside_ShouldCloseAndSaySo_WhenItsDrawerIsDismissed`
- [x] Narrowing the window past the breakpoint closes an open aside, as does a page that opens on a narrow window or a `DrawerBelow` that rises past the window, so its drawer never opens by itself; widening past it moves an aside open in its drawer to beside the page. `AppShellTests.Aside_ShouldCloseOnNarrowingAndMoveBesideThePageOnWidening_WhenTheWindowIsResized`, `TbAppShellTests.Aside_ShouldCloseAndSaySo_WhenTheWindowNarrows`, `TbAppShellTests.Aside_ShouldClose_WhenThePageOpensOnANarrowWindow`, `TbAppShellTests.Aside_ShouldMoveFromItsDrawerToBesideThePage_WhenTheWindowWidens`, `TbAppShellTests.Aside_ShouldStayInItsDrawer_WhenTheWindowChangesBreakpointButStaysNarrow`, `TbAppShellTests.DrawerBelow_ShouldCloseTheAsideRatherThanOpenItsDrawer_WhenItRisesPastTheWindow`, `TbAppShellTests.Aside_ShouldCloseRatherThanReopenItsDrawer_WhenItsContentComesBack`, `TbAppShellTests.DrawerBelow_ShouldKeepTheDrawerShutAndFocusTheContent_WhenTheFocusCheckAnswersLater`
- [x] `DrawerBelow` sets the window width below which the navigation and the aside open in drawers, 768px by default; from that width up they sit beside the page, and `Xs` keeps them there at every width. `AppShellTests.DrawerBelow_ShouldKeepTheNavigationBesideOnlyFromIt_WhenTheWindowIsAtIt`, `AppShellTests.DrawerBelow_ShouldOpenTheAsideInADrawer_WhenTheWindowIsNarrowerThanIt`, `AppShellTests.DrawerBelow_ShouldMoveTheNavigationIntoItsDrawer_WhenTheWindowNarrowsPastIt`, `AppShellTests.DrawerBelow_ShouldLayOutTheShell_WhenThePageIsNotInteractiveYet`, `AppShellTests.AppShell_ShouldKeepItsNavigationBesideOnlyFrom768px_WhenTheWindowIsAtTheBreakpoint`, `TbAppShellTests.DrawerBelow_ShouldChooseTheStylesheetsRules_WhenGiven`, `TbAppShellTests.DrawerBelow_ShouldOpenTheAsideInADrawer_WhenTheWindowIsNarrowerThanIt`, `TbAppShellTests.DrawerBelow_ShouldKeepTheAsideBesideThePage_WhenItIsXsOnAPhone`
- [x] Below `DrawerBelow`, `BottomNavigation` shows its links in a bar along the bottom of the window, which stays there as the page scrolls; following one marks it as the current page. On a wider window the bar is hidden. `AppShellTests.BottomNavigation_ShouldStayAtTheBottomAndMarkThePage_WhenTheWindowIsNarrow`, `AppShellTests.BottomNavigation_ShouldBeHidden_WhenTheWindowIsWide`, `TbAppShellTests.BottomNavigation_ShouldBeLeftOut_WhenNotGiven`
- [x] A control focused under the bar along the bottom, such as by Tab, scrolls out from under it. `AppShellTests.BottomNavigation_ShouldScrollAFocusedControlOutFromUnderTheBar_WhenTheBarCoversIt`
- [x] The app bar and the navigation stay in view as the page scrolls. `AppShellTests.AppShell_ShouldKeepTheBarAndNavigationInView_WhenThePageScrolls`
- [x] `--tb-app-shell-height` and `--tb-app-shell-navigation-width` set on the root size the shell and its navigation. `AppShellTests.AppShell_ShouldTakeItsHeightAndNavigationWidth_WhenTheRootSetsThem`
- [x] A control focused under the sticky app bar, such as by Shift+Tab, scrolls out from under it, also when an app sets `--tb-app-bar-height` on the root. `AppShellTests.AppShell_ShouldScrollAFocusedControlOutFromUnderTheBar_WhenTheBarCoversIt`, `AppShellTests.AppShell_ShouldScrollAFocusedControlOutFromUnderATallerBar_WhenTheRootSetsItsHeight`
- [x] A nav link's hover fill fades in over the fast motion token, and changes at once with reduced motion; its press fill does the same. `MotionTests.ItemFill_ShouldFadeIn_WhenHovered`, `MotionTests.ItemFill_ShouldChangeAtOnce_WhenHoveredWithReducedMotion`, `trailblazor.css`

## Touch

- [x] Tapping does what clicking does, and nothing depends on hover. `TbNavLink.razor`

## Focus

- [x] Screen readers hear a banner, a navigation landmark named "Main" and the main content, plus a skip link before them. `TbAppShellTests.Render_ShouldLayOutTheLandmarksAndASkipLink_WhenGivenEachPart`
- [x] Screen readers hear the aside as a complementary landmark named by `Labels.Aside`, "Side panel" by default, both beside the page and in its drawer, and the same name titles the drawer. `TbAppShellTests.Aside_ShouldSitBesideThePageAsANamedLandmark_WhenOpenOnAWideWindow`, `TbAppShellTests.Aside_ShouldUseTheAppsTextForItsName_WhenNoLabelIsSet`, `TbAppShellTests.Aside_ShouldOpenInADrawerFromTheEnd_WhenOpenedOnANarrowWindow`
- [x] When narrowing the window takes the aside off the page while focus is in it, or while nothing has focus, focus moves to the page's content; focus elsewhere in the page stays put. `AppShellTests.Aside_ShouldGiveFocusToTheContent_WhenTheWindowNarrowsWithFocusInIt`, `AppShellTests.Aside_ShouldLeaveFocusInThePage_WhenTheWindowNarrowsWithFocusThere`
- [x] Screen readers hear the bar along the bottom as a navigation landmark with the navigation's name, and the bar hides while the navigation drawer is open. `TbAppShellTests.BottomNavigation_ShouldBeANavigationLandmarkNamedLikeTheNavigation_WhenGiven`, `TbAppShellTests.BottomNavigation_ShouldHide_WhileTheNavigationDrawerIsOpen`
- [x] The testing kits' `NavMenu("Main")` finds the drawer's menu while it's open, and otherwise the menu beside the page in bUnit, or the one shown in Playwright. `TrailblazorMarkupTests.NavMenu_ShouldFindTheMenuBesideThePage_WhenTheAppShellHasABottomBar`, `AppShellTests.Helper_ShouldReadTheBottomBarOrFollowTheDrawersLink_WhenTheWindowIsNarrow`
- [x] The aside's drawer is modal: focus moves into it, to its first field, and stays there until it closes. `AppShellTests.Aside_ShouldOpenInADrawerAndGiveFocusBackOnEscape_WhenOpenedOnANarrowWindow`, `DialogTests.Dialog_ShouldFocusTheFirstFieldAndKeepFocusOffThePage_WhenModal`
- [x] The current page's link has `aria-current="page"`, and group and menu buttons say whether they're open with `aria-expanded`. `TbNavMenuTests.Render_ShouldListItsLinksAndMarkTheCurrentPage_WhenCalled`, `TbAppShellTests.MenuButton_ShouldOpenTheNavigationInADrawer_WhenPressed`
- [x] A disabled link or group says it's unavailable with `aria-disabled`. `TbNavMenuTests.Disabled_ShouldKeepTheLinkFocusableButNeverFollowedOrCurrent_WhenSet`, `TbNavMenuTests.Group_ShouldStayClosedAndRefuseToOpen_WhenDisabled`
- [ ] In forced-colors mode, a disabled link or group takes the system's gray. UNCONFIRMED
- [x] In forced-colors mode, the current link takes the system's highlight. `AppShellTests.AppShell_ShouldHighlightTheCurrentLink_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`

## Not applicable

- Arrow keys between the links: the disclosure navigation pattern leaves them optional, and Tab reaches every link.
- Remembering whether the navigation was collapsed: the app binds `NavigationCollapsed` and keeps it where it likes.
