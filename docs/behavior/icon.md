# Icon

Pattern: none; it's a picture, named only when it carries meaning

Familiar apps: none; it isn't a control

## Keyboard

Nothing of its own. It isn't a control.

## Pointer

- [x] An icon set to mirror turns around on a right-to-left page; any other keeps its direction. `IconTests.Icon_ShouldTurnAroundOnlyRightToLeft_WhenItMirrorsInRightToLeft`, `TbIconTests.Render_ShouldMarkTheIconToTurnAroundRightToLeft_WhenTheIconSaysSo`
- [x] A font or class icon set to mirror turns around on a right-to-left page too. `IconTests.FontIcon_ShouldTurnAround_WhenItMirrorsOnARightToLeftPage`, `TbIconTests.Render_ShouldMarkTheClassIconToTurnAroundRightToLeft_WhenTheIconSaysSo`

An icon that acts is an [icon button](icon-button.md).

## Touch

Nothing of its own. It isn't a control.

## Focus

- [x] It takes no focus, and without a `Label` it's hidden from assistive technology. `TbIconTests.Render_ShouldHideTheIconFromAssistiveTechnology_WhenItHasNoLabel`
- [x] With a `Label` it's exposed as a named image. `TbIconTests.Render_ShouldExposeTheIconAsAnImage_WhenItHasALabel`
- [x] A font or class icon is hidden or named the same way, so a ligature's word isn't read out. `TbIconTests.Render_ShouldDrawAHiddenSpanWithTheClassAndSize_WhenGivenAClassIcon`, `TbIconTests.Render_ShouldExposeTheClassIconAsAnImage_WhenItHasALabel`

## Not applicable

- A tooltip on hover: a [tooltip](tooltip.md) can wrap it where the app wants one, with `Focusable` so the keyboard can show it too.
