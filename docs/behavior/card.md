# Card

Pattern: none; a card is an article, and with an `Href` its title is a link

Familiar apps: the listings on a rental site, and the video tiles on a video site

## Keyboard

- [x] A card with an `Href` is one tab stop, its title's link; Tab goes on to the controls inside it. `CardTests.Card_ShouldBeOneTabStopRingedAllAround_WhenItsLinkIsFocused`
- [x] Enter on the title's link follows it, since it is a real anchor. `TbCard.razor`
- [x] A card without an `Href` takes no focus of its own. `TbCard.razor`

## Pointer

- [x] Clicking anywhere on a card with an `Href` follows its link. `CardTests.Card_ShouldFollowItsLink_WhenClickedAwayFromTheTitle`
- [x] Clicking on the card's content follows the link too when the content is positioned, as text cut off by `MaxLines` is. `HeldInTests.Card_ShouldFollowItsLink_WhenItsContentIsPositioned`
- [x] Clicking a button inside a card with an `Href` presses the button and doesn't follow the link. `CardTests.Card_ShouldPressItsButtonWithoutFollowingTheLink_WhenTheButtonIsClicked`
- [x] A chart or a signature pad in a card with an `Href` still gets the pointer, and so does something of the app's own that lies over the card. `CardTests.Card_ShouldLeaveThePressToAChartInItAndAButtonOverIt_WhenItLinks`, `trailblazor.css`
- [x] Ctrl, Cmd, Shift, middle and right clicks on the card do what they do on any link, since the link is what's clicked. `TbCard.razor`
- [x] Hovering a card with an `Href` underlines its title. `trailblazor.css`
- [x] The picture shows above the title, though it comes after it in the markup. `CardTests.Card_ShouldShowItsPictureAboveTheTitle_WhenItHasMedia`
- [x] With `MediaAspectRatio`, the picture area takes that shape, and the picture fills it and is cropped to fit, unless the picture's own `Fit` says otherwise. `CardTests.Card_ShouldFillAndCropItsPictureToTheMediaShape_WhenGivenAMediaAspectRatio`, `CardTests.Card_ShouldLetThePicturesOwnFitWin_WhenTheMediaHasAShape`, `TbCardTests.Render_ShouldShapeTheMediaArea_WhenGivenAMediaAspectRatio`
- [x] In the dark theme, where its shadow barely shows, a card at the `Low` elevation with no border has a hairline edge. `StatesTests.Surface_ShouldDrawAnEdgeAroundItsLowElevation_WhenThePageIsDark`, `TbCard.razor`
- [x] On a `Medium` or `High` surface, in a dialog or in a popover's panel, a `Low` card with no border has the hairline edge in the light theme too, since both are white. `DarkSurfaceTests.Card_ShouldStandApartFromTheRaisedSurfaceUnderIt_WhenItIsLow`
- [x] In forced-colors mode, each card keeps a border. `CardTests.Card_ShouldKeepABorder_WhenColorsAreForced`
- [x] With `Fill`, a card is as tall as its container, and its content takes the height its other parts leave and scrolls. A filling grid in it, in a tab or in a dialog, scrolls only its own rows. `FillTests.Card_ShouldFillItsContainerAndScrollOnlyItsGridsRows_WhenItHoldsAFillingGrid`

## Touch

- [x] Tapping does what clicking does, and nothing depends on hover. `TbCard.razor`

## Focus

- [x] The focus ring on a card's link goes around the whole card. `CardTests.Card_ShouldBeOneTabStopRingedAllAround_WhenItsLinkIsFocused`
- [x] Screen readers hear an article named by its title, which is a heading at `HeadingLevel`. `TbCardTests.Render_ShouldNameTheArticleByItsHeading_WhenGivenATitle`, `TbCardTests.Render_ShouldUseTheGivenHeadingLevel_WhenOneIsSet`
- [x] A card's link is named by its title alone. `TbCardTests.Render_ShouldMakeTheTitleTheCardsLink_WhenGivenAnAddress`
- [x] A `TitleContent`, such as the title with a count badge, is the heading's content and names the card, and with an `Href` it is the link's content. `TbCardTests.Render_ShouldShowTitleContentInTheHeadingAndNameTheCard_WhenGivenTitleContent`
- [x] An element with an id of the app's own in `TitleContent` keeps it, so `aria-labelledby` can name something in the card by its title. `TbCardTests.Render_ShouldShowTitleContentInTheHeadingAndNameTheCard_WhenGivenTitleContent`
- [x] With a `TitleId`, the title's heading has that id, so something in the card can be named by the title. `TbCardTests.Render_ShouldGiveTheHeadingTheTitleId_WhenOneIsSet`
- [x] A card rendered as a list item isn't given a name, which a list item can't take. `TbCardTests.Render_ShouldLeaveTheCardUnnamed_WhenItIsAListItem`
- [x] A `Footer` comes after the actions, last in reading and tab order. `TbCardTests.Render_ShouldPutTheFooterLast_WhenItHasActionsAndAFooter`, `CardTests.Footer_ShouldReachTheCardsEdgesAndSquareItsTopElement_WhenGiven`

## Not applicable

- Selecting text on a card with an `Href`: the link covers the card, so dragging starts a link drag, as on most sites' cards.
- Selectable cards, chosen like radio buttons or checkboxes: a card is content, not a form control.
- Making a filling card's scrolling content a tab stop: the app does it for content that has no controls.
