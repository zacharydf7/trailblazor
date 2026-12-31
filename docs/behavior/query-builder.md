# Query builder

Pattern: none; a form of labeled fields in nested `group`s, with buttons that add and remove conditions and groups

Familiar apps: Jira's advanced search builder, Notion's and Airtable's filter groups, Outlook's search rules

## Keyboard

- [x] Tab moves through each group's Not button and Match list, its conditions' fields and remove buttons, and its Add buttons, in order. `QueryBuilderTests.Tab_ShouldReachEachGroupsControlsInOrder_WhenPressed`
- [x] Enter on Add condition adds a condition and moves focus to its Field list. `QueryBuilderTests.Focus_ShouldFollowAddedAndRemovedConditions_WhenTheButtonsArePressedWithTheKeyboard`
- [x] Enter on a condition's remove button removes it and moves focus to its group's Add condition button. `QueryBuilderTests.Focus_ShouldFollowAddedAndRemovedConditions_WhenTheButtonsArePressedWithTheKeyboard`
- [x] Each field takes the keys it takes anywhere else, since it is the same select, number field, date picker or text field. `TbQueryBuilder.razor`

## Pointer

- [x] A condition filters the items once its field, comparison and value are filled in. `QueryBuilderTests.Condition_ShouldFilterTheItems_WhenItsFieldComparisonAndValueAreFilledIn`
- [x] A group nests with its own join, so a query can match all of some conditions and any of others. `QueryBuilderTests.Group_ShouldJoinItsConditionsItsOwnWay_WhenNestedInTheQuery`
- [x] Each field offers the comparisons that suit it: text ones for text, Before, After and Between for a date, Between for a number, and Is any of and Is none of for a choice. `TbQueryBuilderTests.Condition_ShouldOfferDayComparisonsAndAChoiceList_WhenItsFieldIsADateOrAChoice`, `TbQueryBuilderTests.Condition_ShouldTakeARangeInTwoEditors_WhenItsComparisonIsBetween`, `TbQueryBuilderTests.Condition_ShouldKeepItsChoices_WhenItsComparisonSwitchesFromIsAnyOfToIsNoneOf`
- [x] Between takes a range's start and end in two editors, either of which can be left empty. `TbQueryBuilderTests.Condition_ShouldTakeARangeInTwoEditors_WhenItsComparisonIsBetween`, `QueryBuilderTests.Between_ShouldFilterTheItemsInTheRange_WhenBothEndsAreFilledIn`, `QueryGroupTests.ToExpression_ShouldMatchARangeWithBothEndsIncluded_WhenTheConditionIsBetween`
- [x] A choice or yes/no field with `CanBeEmpty` offers Is empty and Isn't empty. `TbQueryBuilderTests.Condition_ShouldOfferIsEmpty_WhenAChoiceOrYesNoFieldCanBeEmpty`
- [x] `QueryField.For` names, orders and leaves out properties by their attributes as a property grid does, makes a date of a `DateTimeOffset`, and sets `CanBeEmpty` for a nullable property. `QueryGroupTests.For_ShouldReadTheModelAsAPropertyGridDoes_WhenItsPropertiesHaveAttributes`
- [x] With `options.Fields.AnnotationText`, a name that is a key shows the app's text in the list of fields. A name the app sets on a `QueryField` stays as it is. `AnnotationTextTests.QueryBuilder_ShouldNameItsFieldsInTheAppsWords_WhenTheTypesAnnotationsUseKeys`, `AnnotationTextTests.QueryBuilder_ShouldKeepTheAppsOwnName_WhenItsFieldSetsOne`
- [x] A field's `ValueTemplate` takes the value in its own editor, named Value or To like the built-in editors, once for each end of a range. `TbQueryBuilderTests.ValueTemplate_ShouldTakeTheConditionsValueInTheFieldsOwnEditor_WhenTheFieldHasOne`, `TbQueryBuilderTests.ValueTemplate_ShouldDrawOncePerEndNamedLikeTheBuiltInEditors_WhenTheComparisonIsBetween`
- [x] Switching between Is any of and Is none of keeps the chosen values. `TbQueryBuilderTests.Condition_ShouldKeepItsChoices_WhenItsComparisonSwitchesFromIsAnyOfToIsNoneOf`
- [x] A condition drops its value when its field changes or its comparison takes none. `TbQueryBuilderTests.Condition_ShouldDropItsValue_WhenItsFieldChangesOrItsComparisonTakesNone`
- [x] A group's Not button makes it match the items its conditions leave out, and the query and its expression carry it. `QueryBuilderTests.Not_ShouldMatchTheItemsAGroupLeavesOut_WhenItsButtonIsPressed`, `TbQueryBuilderTests.NotAsync_ShouldPressTheGroupsNotButtonAndCarryItIntoTheQuery_WhenPressed`, `QueryGroupTests.ToExpression_ShouldMatchTheItemsAGroupLeavesOut_WhenTheGroupHasNot`
- [x] Groups nest no deeper than `MaxDepth`. `TbQueryBuilderTests.AddGroupAsync_ShouldThrow_WhenTheGroupIsAtTheDeepestLevel`
- [x] A query read back from JSON shows as it was saved, with its Not buttons and its ranges' ends. `TbQueryBuilderTests.Value_ShouldShowAQueryReadBackFromJson_WhenTheParentSetsIt`, `TbQueryBuilderTests.Value_ShouldPressTheNotButton_WhenTheParentSetsAGroupWithNot`, `TbQueryBuilderTests.Value_ShouldShowARangesEnds_WhenTheParentSetsABetweenConditionInCodeOrFromJson`
- [x] A query writes as an OData `$filter` that compares as its expression does, with quotes in text doubled and missing text meeting only the negative comparisons. `QueryGroupTests.ToODataFilter_ShouldWriteEachTextAndEmptyComparison_WhenGivenOne`, `QueryGroupTests.ToODataFilter_ShouldWrapInnerGroupsAndLeaveOutWaitingConditions_WhenTheQueryNests`, `QueryGroupTests.ToODataFilter_ShouldWrapAGroupInNot_WhenTheGroupHasNot`
- [x] A condition's key can be a path such as `Shipping.City`, written `Shipping/City` in OData. A null anywhere on the path counts as a missing value and doesn't throw, in memory and through EF Core. A path that isn't there throws an error that names it whole. `QueryGroupTests.ToExpression_ShouldFollowAPathAndTakeANullOnItAsAMissingValue_WhenAColumnIsNested`, `QueryGroupTests.ToExpression_ShouldTakeANullAsAMissingValue_WhenAStructOnThePathIsNullable`, `GridRequestSqliteTests.ToExpression_ShouldFilterInSql_WhenAConditionNamesAMemberOfAnother`, `QueryGroupTests.ToODataFilter_ShouldWriteAPathWithSlashes_WhenAColumnIsNested`, `QueryGroupTests.ToExpression_ShouldNameTheWholePath_WhenAPartOfItIsNotThere`
- [x] A day condition on a `DateTimeOffset` property matches its expression's items anywhere on that day in UTC. `QueryGroupTests.ToExpression_ShouldMatchTheDayInUtc_WhenADayMeetsATimeWithAnOffset`
- [x] `Labels` words the lists, buttons (the Not button among them), comparisons (with a date's before and after), a range's To field and a yes/no field's choices. `TbQueryBuilderTests.Labels_ShouldReplaceTheListsAndButtonsWords_WhenGiven`, `TbQueryBuilderTests.Labels_ShouldReplaceTheComparisonsAndChoicesWords_WhenGiven`, `TbQueryBuilderTests.Value_ShouldPressTheNotButton_WhenTheParentSetsAGroupWithNot`, `TbQueryBuilderTests.Condition_ShouldTakeARangeInTwoEditors_WhenItsComparisonIsBetween`
- [x] A read-only builder shows the query with its lists and values locked, only the Not buttons that are pressed, and no buttons to add or remove; a disabled one turns everything off. A form's `ReadOnly` and `Disabled` do the same, and the builder follows them as they change. `TbQueryBuilderTests.ReadOnly_ShouldShowTheQueryWithNothingToAddOrRemove_WhenSetOnTheBuilderOrItsForm`, `TbQueryBuilderTests.Disabled_ShouldTurnOffEveryFieldAndButton_WhenSetOnTheBuilderOrItsForm`, `TbQueryBuilderTests.FormReadOnly_ShouldBringBackTheButtons_WhenTheFormTurnsItOff`
- [x] A `ValueTemplate` hears that the builder is read-only or disabled, and a value it sets then is ignored. `TbQueryBuilderTests.ValueTemplate_ShouldHearItsLockedStateAndChangeNothing_WhenTheBuilderIsLocked`
- [x] A condition whose field isn't in `Fields` names the field, keeps its place in the query and can only be removed. `TbQueryBuilderTests.Value_ShouldKeepAConditionOnAMissingFieldThatCanOnlyBeRemoved_WhenTheQueryChanges`
- [x] Fields, or a field's choices, that load after the query fill in its conditions; until there are fields, the Add buttons are off but keep focus. `TbQueryBuilderTests.Fields_ShouldFillInTheSavedConditions_WhenTheyArriveAfterTheQuery`, `TbQueryBuilderTests.Choices_ShouldShowTheSavedChoice_WhenTheyArriveAfterTheQuery`
- [x] When the app makes the builder read-only as it hears of a removal, nothing takes focus, since the Add condition button is gone. `TbQueryBuilderTests.Remove_ShouldFocusNothing_WhenTheAppMakesTheBuilderReadOnlyAsItHears`

## Touch

- [x] Each button and field works by touch as it does on its own. `TbQueryBuilder.razor`

## Focus

- [x] A new group's Match list takes focus. `QueryBuilderTests.Focus_ShouldMoveToTheNewGroupsMatchList_WhenAddGroupIsPressedWithTheKeyboard`
- [x] The Not button is a toggle button, so screen readers say whether it's pressed. `TbQueryBuilderTests.NotAsync_ShouldPressTheGroupsNotButtonAndCarryItIntoTheQuery_WhenPressed`
- [x] Removing a group moves focus to its parent group's Add condition button. `TbQueryBuilderTests.Remove_ShouldTakeOutTheConditionOrGroupAndFocusItsGroupsAddButton_WhenClicked`
- [x] In forced colors, each condition's fields keep their borders. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Testing helpers

- [x] The builder counts each change in `data-commits` once the app's `ValueChanged` has finished, and Playwright's helpers that add and remove conditions and groups, and `NotAsync`, wait for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAnEditorBuilderTourLightboxOrMentionIsSlow`
- [x] The helpers' methods that click a button throw, saying why, when it's disabled or isn't there. `TbQueryBuilderTests.ReadOnly_ShouldShowTheQueryWithNothingToAddOrRemove_WhenSetOnTheBuilderOrItsForm`, `QueryBuilderTests.Helper_ShouldSayWhyAButtonCantBeClicked_WhenTheBuilderIsReadOnlyOrDisabled`

## Not applicable

- Dragging conditions between groups: a condition is quick to remove and add again, and the keyboard reaches every button.
- Free-text query syntax: the builder writes the query from fields, so nothing has to be typed in a query language.
