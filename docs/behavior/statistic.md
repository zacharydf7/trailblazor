# Statistic

Pattern: none; it is text read in order, a description list with its label as the term.

Familiar apps: the headline figures on Google Analytics, Stripe's and GitHub Insights' dashboards, Ant Design's Statistic

## Keyboard

Nothing of its own. It only shows a figure, so it has no keys.

## Pointer

Nothing of its own: it has no tooltip and no script.

## Touch

Nothing of its own, for the same reason.

## Focus

- [x] It is never a tab stop. `TbStatistic.razor`
- [x] It is a description list: the label is the term, and the value, the change and the trend are its definitions, in that order. `TbStatisticTests.Render_ShouldPutTheLabelOverTheValueInADescriptionList_WhenGivenAValue`, `TbStatisticTests.Trend_ShouldShowUnderTheChange_WhenGiven`
- [x] It throws without a label. `TbStatisticTests.Render_ShouldThrow_WhenItHasNoLabel`
- [x] The value is written with group separators and up to two decimals in the current culture, or in its `Format` and `Culture`. `TbStatisticTests.Render_ShouldWriteTheValueAsTheCurrentCultureDoes_WhenGivenNoCulture`, `TbStatisticTests.Render_ShouldWriteTheValueAndChangeInTheirFormatsAndCulture_WhenGivenThem`
- [x] `Text` shows in place of the value. `TbStatisticTests.Render_ShouldShowTextInPlaceOfTheValue_WhenGivenText`
- [x] `Start` and `End` sit before and after the value. `TbStatisticTests.Render_ShouldShowStartAndEndAroundTheValue_WhenGivenThem`
- [x] Without a value, or with one that isn't finite, it shows a dash that screen readers hear as "Not set", without `Start` and `End`. `TbStatisticTests.Render_ShouldShowADashThatScreenReadersHearAsNotSet_WhenItHasNoValue`
- [x] The change shows an arrow and its text without a sign, and screen readers hear it in words with its label, as in "up 12% from last month", not the arrow. `TbStatisticTests.Delta_ShouldShowItsDirectionWithAToneAndSayItInWords_WhenGiven`, `TbStatisticTests.Delta_ShouldPointTheArrowTheWayItWent_WhenItRisesOrFalls`
- [x] Plus signs a `DeltaFormat` writes are left out, since the arrow gives the direction; quoted text, escaped characters other than `+` and an exponent's sign stay. `TbStatisticTests.Delta_ShouldLeaveOutThePlusSign_WhenItsFormatWritesOne`, `TbStatisticTests.Delta_ShouldKeepTheFormatsText_WhenItIsQuotedEscapedOrAnExponentsSign`
- [x] The words for the change place its label where the language puts it, as in a translation that says the label first. `TbStatisticTests.Delta_ShouldPutItsLabelWhereTheWordsPlaceIt_WhenTheyPutItFirst`
- [x] A rise is in the success tone and a fall in the danger tone, swapped when `HigherIsBetter` is off. `TbStatisticTests.Delta_ShouldShowItsDirectionWithAToneAndSayItInWords_WhenGiven`
- [x] A change that its format writes as zero has no arrow, is neutral and is heard as "no change". `TbStatisticTests.Delta_ShouldShowItsDirectionWithAToneAndSayItInWords_WhenGiven`, `TbStatisticTests.Delta_ShouldShowNoChange_WhenItsFormatHasAZeroSectionAndWritesTheChangeAsZero`
- [x] `DeltaTone` replaces the tone the direction gives. `TbStatisticTests.DeltaTone_ShouldReplaceTheToneFromTheDirection_WhenGiven`
- [x] A missing or non-finite change shows no change line. `TbStatisticTests.Delta_ShouldBeLeftOut_WhenItIsMissingOrNotFinite`
- [x] Without a `DeltaLabel`, the change is heard alone. `TbStatisticTests.Delta_ShouldBeSaidAlone_WhenItHasNoDeltaLabel`
- [x] `Labels` rewords what screen readers hear. `TbStatisticTests.Labels_ShouldRewordWhatScreenReadersHear_WhenGiven`
- [x] While loading, the label stays, skeletons stand in for the value, the change and the trend, screen readers hear "Loading…" for the value, and the statistic is busy. `TbStatisticTests.Loading_ShouldShowSkeletonsUnderTheLabelAndMarkItselfBusy_WhenLoading`
- [x] While loading, a line for the change shows only when there is a change or a `DeltaLabel`. `TbStatisticTests.Loading_ShouldKeepALineForTheChange_WhenOnlyItsLabelIsKnown`, `TbStatisticTests.Loading_ShouldLeaveOutTheChangesLine_WhenItHasNoChange`
- [x] Each line is as tall loading as loaded, so the page doesn't move when the data arrives. `StatisticTests.Statistic_ShouldKeepEachLinesHeight_WhenItsDataLoads`
- [x] In forced-colors mode, the change is in the system's text color and keeps its arrow. `StatisticTests.Change_ShouldKeepItsArrowInTheTextColor_WhenColorsAreForced`
- [x] Its skeletons stay still when reduced motion is preferred, as every skeleton does. `SkeletonTests.Skeleton_ShouldStayStill_WhenReducedMotionIsPreferred`

## Not applicable

- Saying each new value aloud: it would interrupt everything else, so screen readers read the figure when they reach it, and the app announces a change people must not miss.
- Counting up to the value as it appears: the motion adds nothing a reader needs, and a screen reader could hear a number on the way.
- A tooltip or a click-through: the figure is already written out, and a card or a link around it can take people further.
