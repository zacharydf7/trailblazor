# Empty state

Pattern: none; it is a heading and text, with ordinary buttons and links as its actions

Familiar apps: the "No files yet" page of a new cloud drive folder, an inbox with no messages, a search with no results

## Keyboard

Nothing of its own: it handles no keys, and its actions are native buttons and links in the tab order.

## Pointer

- [x] With `Fill`, it is as tall as its container and centered there, from top to bottom as well as from side to side. `FillTests.EmptyState_ShouldCenterItselfInItsPane_WhenItFills`

## Touch

Nothing of its own: it holds no gestures, only its actions.

## Focus

- [x] Screen readers find it by its title, a heading at level 3 unless `HeadingLevel` says otherwise. `TbEmptyStateTests.Render_ShouldShowTheTitleAsAHeadingWithItsDescriptionAndActions_WhenGivenThem`, `TbEmptyStateTests.Render_ShouldUseTheGivenHeadingLevel_WhenHeadingLevelIsSet`
- [x] The icon is decoration and hidden from screen readers. `EmptyStateTests.EmptyState_ShouldHideItsIconFromScreenReaders_WhenRendered`
- [x] `Status` gives a result page its title, icon and, except for `NotFound`, tone; `Title`, `Icon` and `Tone` replace them. `TbEmptyStateTests.Status_ShouldGiveATitleAnIconAndATone_WhenSet`, `TbEmptyStateTests.Status_ShouldGiveWayToTheTitleIconAndTone_WhenTheyAreGiven`
- [x] A status's title is the app's text, so it can be translated. `TbEmptyStateTests.Status_ShouldUseTheAppsText_WhenTheTitleIsLocalized`
- [x] A tone colors only the icon, through the icon's own tone, in the tone's text color. `TbEmptyStateTests.Status_ShouldGiveATitleAnIconAndATone_WhenSet`, `IconTests.Icon_ShouldTakeItsTonesTextColor_WhenGivenATone`
- [x] A word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`

## Not applicable

- Announcing itself as it appears: an empty state can be on the page from the start, so announcing it is the app's job when the user's own action empties a list.
