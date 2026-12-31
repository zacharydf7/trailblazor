# Form from a model

Pattern: none; each property is a labeled field of a form, and each group a `fieldset` named by its `legend`

Familiar apps: an admin site's generated edit page, a scaffolded record form

## Keyboard

- [x] Tab moves through the fields in the order they show, row by row, then on to the rest of the form. `ModelFieldsTests.Tab_ShouldVisitEachFieldInTheOrderItShows_WhenPressedThroughTheForm`
- [x] Each field is the same component used elsewhere, so it takes the same keys, such as the arrows in a number field or a select. `PropertyEditor.cs`

## Pointer

- [x] A change in any field sets the model's property, including a `[Flags]` enum's checkboxes and the color picker of a `string` marked `[DataType("Color")]`. `TbModelFieldsTests.Fields_ShouldSetTheModel_WhenTheUserChangesAField`
- [x] A `bool?`, a `float`, a `short`, a `byte`, a `DateTimeOffset` and a `TimeSpan` each have a field, and a collection shows how many items it holds. `TbModelFieldsTests.Fields_ShouldSetTheModel_WhenAPropertyIsOneOfTheLessCommonTypes`
- [x] Deleting a field's text sets an empty string, or `null` in a `string?` property whose annotations refuse an empty string but accept `null`, as an optional `[EmailAddress]` does. `TbModelFieldsTests.Field_ShouldGiveNullForAnEmptiedText_WhenItsAnnotationsTakeOnlyThat`
- [x] A number outside its `[Range]` isn't set, and the message is the attribute's own when it has one. `TbModelFieldsTests.Fields_ShouldSetTheModel_WhenAPropertyIsOneOfTheLessCommonTypes`
- [x] `Labels` rewords a `bool?`'s Yes and No and a collection's count. `TbModelFieldsTests.Fields_ShouldUseTheGivenWords_WhenLabelsNameTheChoicesAndTheCount`
- [x] A failed submit shows each annotation's message under its field, including an enum's list and a date or time that can't be empty, and focuses the first field with an error. `ModelFieldsTests.Submit_ShouldFocusTheFirstFieldWithAnError_WhenARequiredPropertyIsEmpty`, `TbModelFieldsTests.Fields_ShouldShowTheAnnotationsMessages_WhenTheFormIsSubmitted`, `TbModelFieldsTests.Fields_ShouldShowAndPointToAnAnnotationsMessage_WhenAFieldThatCantBindToItsPropertyFails`, `TbModelFieldsTests.Fields_ShouldClearAnAnnotationsMessage_WhenAnEnumFieldThatFailedIsFixed`
- [x] On .NET 11, an async data annotation that rejects a property's value keeps the form from submitting and shows its message under the field. `TbFormAsyncAnnotationsTests.ModelFields_ShouldShowTheMessageAndBlockTheSubmit_WhenAPropertysAnnotationIsAsync`
- [x] With `options.Fields.AnnotationText`, the labels, helper texts, placeholders, group names and messages that are keys show the app's texts. `AnnotationTextTests.ModelFields_ShouldShowTheAppsTexts_WhenTheModelsAnnotationsUseKeys`

## Touch

- [x] Each field works by touch as it does on its own, and the fields stack in one column when the form is too narrow for two. `ModelFieldsTests.Fields_ShouldStackInOneColumn_WhenTheFormIsTooNarrowForTwo`

## Focus

- [x] Each field is labeled by its property's display name, or its name split into words, with its description as help text, and a `[Required]` one that can be left empty is marked required. `TbModelFieldsTests.Fields_ShouldFollowTheAnnotations_WhenTheyNameDescribeAndLimitAProperty`, `TbModelFieldsTests.Fields_ShouldShowTheAnnotationsMessages_WhenTheFormIsSubmitted`
- [x] A `TbModelField` changes a field's label, place, width or editor, or hides it. `TbModelFieldsTests.Fields_ShouldApplyAnOverride_WhenAModelFieldChangesALabelPlaceOrWidth`, `TbModelFieldsTests.Fields_ShouldDrawTheOverridesEditor_WhenAModelFieldGivesOne`

## Layout

- [x] With `LabelPosition="FieldLabelPosition.Start"`, each label sits beside its box in a column of its own, so the boxes and a switch line up, and the labels move to the right in right-to-left. `ModelFieldsTests.LabelsAtStart_ShouldSitBesideTheBoxesAndLineThemUp_WhenTheFieldsAreWide`, `ModelFieldsTests.LabelsAtStart_ShouldSitOnTheRight_WhenThePageRunsRightToLeft`, `TbModelFieldsTests.LabelPosition_ShouldMarkTheFields_WhenTheLabelsSitAtTheStart`
- [x] A field narrower than 20rem, in a narrow form or a narrow column, puts its label back above its box. `ModelFieldsTests.LabelsAtStart_ShouldGoBackAboveTheBoxes_WhenTheFieldsAreNarrow`, `ModelFieldsTests.LabelsAtStart_ShouldGoBackAboveTheBoxes_WhenAColumnIsNarrow`

## Not applicable

- Keys of its own: the fields are a form's fields, which Tab moves through.
- Folding groups away: a form shows every field it asks for.
