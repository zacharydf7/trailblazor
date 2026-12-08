# Field row

Pattern: none; it lays out other controls

Familiar apps: none; it isn't a control

## Keyboard

Nothing of its own. Tab moves through the fields and buttons in the order of the markup.

## Pointer

Nothing of its own.

## Touch

Nothing of its own.

## Focus

- [x] It takes no focus and has nothing to read. `TbFieldRow.cs`

## Layout

- [x] Every field's box sits on one line, whether or not the fields show helper text or errors. `LayoutTests.FieldRow_ShouldPutEveryBoxOnOneLineAndCenterTheButtons_WhenFieldsShowDifferentMessages`
- [x] A button beside the fields is centered on the boxes' line. `LayoutTests.FieldRow_ShouldPutEveryBoxOnOneLineAndCenterTheButtons_WhenFieldsShowDifferentMessages`
- [x] A taller box, such as a field with several lines, keeps the other boxes at their own height. `LayoutTests.FieldRow_ShouldKeepEachBoxItsOwnHeightAndPutABoxlessFieldOnTheirLine_WhenOneBoxIsTaller`
- [x] A field with no box, such as a file upload, sits on the boxes' line like a button. `LayoutTests.FieldRow_ShouldKeepEachBoxItsOwnHeightAndPutABoxlessFieldOnTheirLine_WhenOneBoxIsTaller`
- [x] Labels share the line above the boxes, so a field with no visible label or a label on two lines still lines up with the others. `LayoutTests.FieldRow_ShouldPutEveryBoxOnOneLineAndCenterTheButtons_WhenFieldsShowDifferentMessages`
- [x] Labels set beside the boxes go back above them in a window narrower than 640px, or in an element that narrow with the `tb-own-breakpoints` class. `LayoutTests.Layout_ShouldFollowItsBoxInsteadOfTheWindow_WhenTheBoxHasItsOwnBreakpoints`
- [x] A field's box shrinks to its column, even one narrower than the input's natural width, rather than spilling into the next column. `LayoutTests.FieldRow_ShouldKeepEachBoxInsideItsColumn_WhenTheColumnIsNarrowerThanTheInput`
- [x] With `LabelPosition="FieldLabelPosition.Start"`, each label sits before its own box on the boxes' line, and goes back above it below 640px wide. `LayoutTests.FieldRow_ShouldPutEachLabelBeforeItsBoxUntilTheWindowIsNarrow_WhenLabelPositionIsStart`, `TbFieldRowTests.Render_ShouldMarkTheRow_WhenItsLabelsSitAtTheStart`

## Not applicable

- Everything else: all it does is line up what it holds.
