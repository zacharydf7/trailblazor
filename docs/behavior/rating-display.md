# Rating display

Pattern: none; it is one image (`role="img"`) named with its value.

Familiar apps: the average stars on a shop's product page and an app store's listing, MUI's Rating with `readOnly` and `precision`

## Keyboard

Nothing of its own. It only shows a value, so it has no keys and is never a tab stop.

## Pointer

Nothing of its own: pointing at it previews nothing, and clicking it chooses nothing.

## Touch

Nothing of its own, for the same reason.

## Focus

- [x] It is never a tab stop and holds nothing focusable. `TbRatingDisplayTests.Render_ShouldBeOneImageNamedForItsRating_WhenCalled`
- [x] Screen readers hear one image named "Rated 4.3 out of 5", from the `RatingDisplay.Rated` string, with the value in the current culture. `TbRatingDisplayTests.Render_ShouldBeOneImageNamedForItsRating_WhenCalled`, `TbRatingDisplayTests.Render_ShouldWriteTheValueAsTheCurrentCultureDoes_WhenCalled`
- [x] `ImageLabel` words the name from the rounded value the stars show. `TbRatingDisplayTests.ImageLabel_ShouldNameTheStarsWithTheRoundedValue_WhenGiven`
- [x] Whole stars are filled, the next star is filled for the value's fraction, and the rest are outlines, so it doesn't rely on color. `TbRatingDisplayTests.Render_ShouldFillWholeStarsAndPartOfTheNext_WhenGivenAFraction`, `RatingDisplayTests.PartialStar_ShouldFillItsFractionFromTheStart_WhenTheTextRunsEitherWay`
- [x] The value is rounded to the nearest tenth, with halves rounded up, and the stars, the name and the shown value all use it. `TbRatingDisplayTests.Render_ShouldRoundToTheNearestTenth_WhenGivenMoreDecimals`
- [x] A value below 0, above `Max` or not finite is clamped: NaN and negative infinity to 0, positive infinity to `Max`. `TbRatingDisplayTests.Render_ShouldClampTheValue_WhenItIsOutOfRangeOrNotFinite`
- [x] `Max` sets how many stars there are, and is at least 1. `TbRatingDisplayTests.Max_ShouldSetHowManyStarsThereAre_WhenGiven`, `TbRatingDisplayTests.Max_ShouldThrow_WhenBelowOne`
- [x] `Icon` sets the shape, an SVG icon, since the unfilled part is its outline; a font or class icon throws. `TbRatingDisplayTests.Icon_ShouldDrawEachStar_WhenGivenAnSvgIcon`, `TbRatingDisplayTests.Icon_ShouldThrow_WhenGivenAClassIcon`
- [x] `Tone` and `Size` take the same values as the rating's, gold and medium by default. `TbRatingDisplayTests.Render_ShouldTakeTheRatingsToneAndSize_WhenGivenThem`
- [x] `ShowValue` shows the value with one decimal after the stars, hidden from screen readers, since the image says it. `TbRatingDisplayTests.ShowValue_ShouldShowTheValueWithOneDecimal_WhenSet`
- [x] `End` shows after the stars and the value, outside the image, so screen readers read it, such as "(128 reviews)". `TbRatingDisplayTests.End_ShouldShowAfterTheStarsOutsideTheImage_WhenGiven`
- [x] In a right-to-left page the stars run from the right and a part-filled star fills from its right. `RatingDisplayTests.PartialStar_ShouldFillItsFractionFromTheStart_WhenTheTextRunsEitherWay`
- [x] In forced-colors mode, filled stars and the filled part take the system's highlight, and the other stars, including the outline of the part-filled one, take the text color, so a part-filled star still reads. `RatingDisplayTests.PartialStar_ShouldStillRead_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, it counts `trailblazor.control.shown` as it first renders, and nothing else, since nothing about it can be used. `TbRatingDisplayTests.Telemetry_ShouldCountAShow_WhenGivenATelemetryName`

## Not applicable

- Choosing a rating: that's the job of the [rating](rating.md), where people pick a whole number of stars.
- A `precision` parameter: a tenth matches how averages are written, and an app that wants halves rounds its value to a half before passing it.
- Announcing a new value: it would interrupt everything else, so screen readers read the image when they reach it.
- A tooltip with the exact value: `ShowValue` writes it out, and a tooltip on something that can't take focus is out of reach of the keyboard.
