# Property grid

Pattern: none; each property is a labeled field, and each group and nested object a [disclosure](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/)

Familiar apps: Visual Studio's and Figma's properties panels, a game engine's inspector

## Keyboard

- [x] Tab moves through the editors and the group headings, in the order the properties come. `PropertyGridTests.Tab_ShouldVisitEachEditorAndGroupHeadingInOrder_WhenPressedThroughTheGrid`
- [x] Enter or Space on a group heading folds the group away and opens it again. `PropertyGridTests.Group_ShouldFoldAwayAndOpenAgain_WhenItsHeadingIsPressedWithTheKeyboard`
- [x] Tab reaches a nested object's button, which starts closed; Enter shows its properties, Tab moves into them, and Space on the button hides them again. `PropertyGridTests.Object_ShouldShowAndHideItsProperties_WhenItsButtonIsPressedWithTheKeyboard`
- [ ] A search box filters the properties by name, opens the groups and nested objects with a match, and announces the count. #768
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
- [x] Only a class whose type or property is marked `[TypeConverter(typeof(ExpandableObjectConverter))]` gets a button that shows its properties; any other class and a null object show as one read-only value. `TbPropertyGridTests.Render_ShouldGiveOnlyMarkedObjectsAButton_WhenTheirTypeOrPropertyIsMarkedExpandable`
- [x] Clicking a nested object's button shows its properties in a group under it, and clicking again hides them. `TbPropertyGridTests.Toggle_ShouldShowAndHideTheObjectsProperties_WhenItsButtonIsClicked`
- [x] An object nested inside another of its own type shows as a read-only value, so a type that holds itself never expands without end. `TbPropertyGridTests.Render_ShouldShowATypeAsAValueInsideItself_WhenAnObjectHoldsAnotherOfItsType`
- [x] A change inside a nested object sets that object's property, and `OnChange` names it by its path, such as `Base.City`. `TbPropertyGridTests.Change_ShouldSetTheNestedPropertyAndReportItsPath_WhenAFieldInsideAnObjectIsEdited`
- [x] A nested object marked read-only makes its properties read-only; one with no setter keeps them editable. `TbPropertyGridTests.Render_ShouldMakeAnObjectsPropertiesReadOnly_WhenTheObjectIsMarkedReadOnly`
- [x] A struct stays one read-only value even when marked, since a change would set a copy. `TbPropertyGridTests.Render_ShouldShowAStructAsOneReadOnlyValue_WhenItsPropertyIsMarkedExpandable`
- [x] A hand-built field's `Fields` show under its button in order, without group headings, each labeled by the last part of its path when it has no label, and a change reports the path. `TbPropertyGridTests.Fields_ShouldListAHandBuiltObjectsFieldsInOrderAndReportTheirPath_WhenItsButtonIsClicked`
- [x] A hand-built object whose `Get` returns null shows an empty read-only value. `TbPropertyGridTests.Fields_ShouldShowAnEmptyReadOnlyValue_WhenTheObjectIsNull`
- [x] A field with both `Fields` and an `EditorTemplate` shows the template. `TbPropertyGridTests.Fields_ShouldGiveWayToTheTemplate_WhenAFieldHasBothFieldsAndAnEditorTemplate`

## Touch

- [x] Each editor works by touch as it does on its own. `TbPropertyGrid.cs`

## Focus

- [x] Each editor is labeled by its property's display name, or its name split into words, with its description as help text. `TbPropertyGridTests.Render_ShouldListEachVisiblePropertyWithAnEditorForItsTypeUnderItsGroup_WhenGivenAModel`
- [x] A nested object's properties are in a `group` named by the object, so screen readers say which object each field belongs to, and its button says whether they're shown. `TbPropertyGridTests.Toggle_ShouldShowAndHideTheObjectsProperties_WhenItsButtonIsClicked`
- [x] In forced colors, each property's field keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Not applicable

- Arrow keys between rows, as in a grid: the properties are a form of fields, which Tab moves through.
