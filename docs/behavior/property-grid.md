# Property grid

Pattern: none; each property is a labeled field, and each group a [disclosure](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/)

Familiar apps: Visual Studio's and Figma's properties panels, a game engine's inspector

## Keyboard

- [x] Tab moves through the editors and the group headings, in the order the properties come. `PropertyGridTests.Tab_ShouldVisitEachEditorAndGroupHeadingInOrder_WhenPressedThroughTheGrid`
- [x] Enter or Space on a group heading folds the group away and opens it again. `PropertyGridTests.Group_ShouldFoldAwayAndOpenAgain_WhenItsHeadingIsPressedWithTheKeyboard`
- [x] Each editor is the same field component used elsewhere, so it takes the same keys, such as the arrows in a number field or a select. `TbPropertyGrid.cs`

## Pointer

- [x] A change in any editor sets the property and raises `OnChange` with it. `TbPropertyGridTests.Change_ShouldSetThePropertyAndRaiseOnChange_WhenTheUserEditsIt`
- [x] A property that can't be set, an init-only one, or a type with no editor shows read-only. `TbPropertyGridTests.Render_ShouldMakeThePropertyReadOnly_WhenItHasNoSetterIsMarkedReadOnlyOrHasNoEditor`
- [x] A `[Flags]` enum is a group of checkboxes, one per name: checking a name adds its bits, unchecking it takes them out, a name that stands for several is checked while all of them are, and a name worth 0, such as `None`, is checked while no other is and clears the rest when checked. `TbPropertyGridTests.Flags_ShouldCombineAndClearTheEnumsNames_WhenTheirBoxesAreCheckedAndUnchecked`
- [x] A `string` marked `[DataType("Color")]`, or a field with `IsColor`, is a color picker that sets it to hex. `TbPropertyGridTests.Color_ShouldSetTheHex_WhenAColorIsChosenForAStringMarkedAsAColor`
- [x] A `System.Drawing.Color` is a color picker with an opacity slider, and keeps the color's opacity. `TbPropertyGridTests.Color_ShouldSetADrawingColorWithItsOpacity_WhenAColorIsChosen`
- [x] A field's `EditorTemplate` replaces the built-in editor; its context holds the name, value, label, description and read-only state, and `SetAsync` sets the property and raises `OnChange`. `TbPropertyGridTests.EditorTemplate_ShouldReplaceTheBuiltInEditorAndRaiseOnChange_WhenAFieldGivesOne`
- [x] A template is told the value is read-only when the grid is `ReadOnly` or the field has no `Set`, and then `SetAsync` sets nothing and raises no `OnChange`. `TbPropertyGridTests.EditorTemplate_ShouldBeToldItIsReadOnlyAndSetNothing_WhenTheGridIsReadOnlyOrTheFieldCantBeSet`
- [x] A nullable `[Flags]` enum starts with nothing checked and takes a value from its first check, and an enum whose underlying type is `ulong` keeps its high bits. `TbPropertyGridTests.Flags_ShouldSetTheValue_WhenANullableEnumOrOneOnUlongIsChecked`
- [x] Emptying the picker clears a nullable `Color` and leaves a `Color` that can't be empty as it was. `TbPropertyGridTests.Color_ShouldClearANullableColorButLeaveAColor_WhenThePickerIsEmptied`
- [x] Unchecking a name worth 0 while nothing else is checked leaves the value as it was and raises no `OnChange`. `TbPropertyGridTests.Flags_ShouldLeaveTheValue_WhenNoneIsUncheckedWhileNothingElseIs`
- [x] Clearing an editor whose property can't be empty leaves the property as it was. `TbPropertyGridTests.Change_ShouldSetADateButLeaveIt_WhenAnEditorForAValueThatCantBeEmptyIsCleared`

## Touch

- [x] Each editor works by touch as it does on its own. `TbPropertyGrid.cs`

## Focus

- [x] Each editor is labeled by its property's display name, or its name split into words, with its description as help text. `TbPropertyGridTests.Render_ShouldListEachVisiblePropertyWithAnEditorForItsTypeUnderItsGroup_WhenGivenAModel`
- [x] In forced colors, each property's field keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Not applicable

- Arrow keys between rows, as in a grid: the properties are a form of fields, which Tab moves through.
- Searching the properties: a grid lists one object's properties, usually few enough to scan.
