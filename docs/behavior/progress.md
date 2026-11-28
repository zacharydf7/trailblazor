# Progress

Pattern: none in the Authoring Practices; it uses the [progressbar role](https://www.w3.org/TR/wai-aria-1.2/#progressbar)

Familiar apps: a browser's download bar, File Explorer's copy dialog

## Keyboard

Nothing of its own. It only shows how far along work is, so it has no keys.

## Pointer

Nothing of its own. A slider is for setting a value.

## Touch

Nothing of its own, for the same reason.

## Focus

- [x] It is never a tab stop. `TbProgress.razor`
- [x] Screen readers find it by its name, from `Label` or `AriaLabel`. `TbProgressTests.Render_ShouldBeNamedByItsLabel_WhenItHasNoAriaLabel`
- [x] They read its value, or the formatted text in its place. `TbProgressTests.Render_ShouldShowAndAnnounceTheFormattedValue_WhenGivenAValueFormatter`
- [x] Work with no known end has no value to read. `TbProgressTests.Render_ShouldBeAnIndeterminateLinearBar_WhenNoValueIsSet`
- [x] Zero total work, with `Min` equal to `Max`, shows and reads as finished. `TbProgressTests.Render_ShouldShowTheWorkAsFinished_WhenMinEqualsMax`
- [x] The track, linear or circular, reaches 3:1 against the surface in every palette and theme, and a gap of the surface parts it from the fill, so what's left shows (WCAG 1.4.11). An indeterminate ring has no track. `TokensTests.ProgressTrack_ShouldReachThreeToOneOnTheSurfaceAndKeepAGapFromTheFill_WhenAPaletteAndThemeAreApplied`, `FeedbackTests.Progress_ShouldPartTheFillFromTheTrack_WhenShown`
- [x] A `Buffer` is drawn behind the filled part but not read out; screen readers hear only `Value`. `TbProgressTests.Render_ShouldDrawTheBufferBehindTheIndicatorButNotAnnounceIt_WhenGivenABuffer`
- [x] A striped bar's stripes move in the reading direction, and hold still with reduced motion. `FeedbackTests.Progress_ShouldMoveItsStripesInTheReadingDirection_WhenStriped`, `FeedbackTests.Progress_ShouldMoveItsStripesOnlyWithoutReducedMotion_WhenStriped`

## Not applicable

- Saying each new value aloud: it would interrupt everything else, so screen readers read the value when they reach the bar, and the app announces when work ends.
