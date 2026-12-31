# Table of contents

Pattern: none in the Authoring Practices; a named navigation landmark of links, the current one marked `aria-current="location"`

Familiar apps: the "On this page" panel of documentation sites, GitHub's outline of a README

## Keyboard

- [x] Tab moves through the links in order, since they are plain links. `TableOfContentsTests.Links_ShouldTakeFocusInOrder_WhenTabbedThrough`
- [x] Enter on a link scrolls to its section and moves focus there, as a click does. `TableOfContentsTests.Link_ShouldMoveFocusToItsSection_WhenEnterIsPressedOnIt`

## Pointer

- [x] Clicking a link scrolls to the section and updates the address. `TableOfContentsTests.TableOfContents_ShouldScrollToTheSectionAndFocusIt_WhenANestedLinkIsFollowed`
- [x] With reduced motion, it jumps instead of scrolling smoothly. `TableOfContentsTests.TableOfContents_ShouldJumpWithoutScrollingSmoothly_WhenReducedMotionIsPreferred`
- [x] Ctrl, Cmd, Shift, Alt and middle clicks stay with the browser. `table-of-contents.js`
- [x] Before the script attaches, the links are real addresses that still jump. `TbTableOfContentsTests.Render_ShouldListLinksToEachSectionInANamedLandmark_WhenGivenItems`
- [x] Scrolling marks the link to the section in view, in the page or a scrolling panel. `TableOfContentsTests.TableOfContents_ShouldMarkTheSectionInView_WhenThePanelScrolls`
- [x] Scrolled to the end, the last section showing is marked. `TableOfContentsTests.TableOfContents_ShouldMarkTheLastSectionShowing_WhenThePanelIsScrolledToTheEnd`
- [x] Following a link marks that link until the page or panel holding the sections scrolls again, even when a later section is also near the top or the scroll can't bring it there, and a key, a click or a scroll somewhere else keeps it. `TableOfContentsTests.TableOfContents_ShouldKeepTheFollowedLinkMarked_WhenALaterSectionWouldWinByPosition`
- [x] A scroll that starts before a followed link's own scroll settles, and takes its section out of view, marks the section in view once it settles. `TableOfContentsTests.TableOfContents_ShouldMarkTheSectionInView_WhenAScrollAwayStartsBeforeTheFollowedOneSettles`
- [x] Contents in a scrolling element of their own keep the marked link in view, except while the mouse is over them or focus is in them. `TableOfContentsTests.Contents_ShouldKeepTheMarkedLinkInView_WhenTheyScrollByThemselves`, `TableOfContentsTests.Contents_ShouldHoldStill_WhenTheMouseIsOverThem`, `TableOfContentsTests.Contents_ShouldHoldStill_WhenFocusIsInThem`
- [x] Contents that were hidden as the section changed, such as in a closed `<details>`, scroll to the marked link as they show. `TableOfContentsTests.Contents_ShouldShowTheMarkedLink_WhenTheyOpenAfterTheSectionChanged`
- [x] Contents that only scroll back into view keep their place. `TableOfContentsTests.Contents_ShouldHoldStill_WhenTheyScrollBackIntoView`
- [x] The contents scroll to the link of the last section reported, even when the app's `ActiveKeyChanged` handler for an earlier one finishes later. `TableOfContentsTests.Contents_ShouldKeepTheLastMarkedLinkInView_WhenAnEarlierHandlerFinishesLater`
- [x] `ActiveKeyChanged` reports each section that comes into view. `TableOfContentsTests.TableOfContents_ShouldReportTheSection_WhenAnotherComesIntoView`

## Touch

- [x] Tapping a link follows it, since it listens for the click. `table-of-contents.js`
- [x] A swipe marks the section in view, since it listens for scrolling, whatever caused it. `table-of-contents.js`

## Focus

- [x] Following a link moves focus to the section, so Tab goes on from there. `TableOfContentsTests.TableOfContents_ShouldScrollToTheSectionAndFocusIt_WhenANestedLinkIsFollowed`
- [x] A focused link shows a focus ring. `trailblazor.css`
- [x] In forced colors, the current section's link has a border in the system's highlight color. `TableOfContentsTests.CurrentLink_ShouldTakeTheHighlightBorder_WhenColorsAreForced`

## Not applicable

- Back after following a link: the address is replaced, not pushed, because Blazor's router can't read an entry it didn't make. Back leaves the page.
