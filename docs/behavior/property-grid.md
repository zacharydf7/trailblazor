# Property grid

Pattern: none; each property is a labeled field, and each group and nested object a [disclosure](https://www.w3.org/WAI/ARIA/apg/patterns/disclosure/)

Familiar apps: Visual Studio's and Figma's properties panels, a game engine's inspector

## Keyboard

- [x] Tab moves through the search box, the editors and the group headings, in the order the properties come. `PropertyGridTests.Tab_ShouldVisitEachEditorAndGroupHeadingInOrder_WhenPressedThroughTheGrid`
- [x] Enter or Space on a group heading folds the group away and opens it again. `PropertyGridTests.Group_ShouldFoldAwayAndOpenAgain_WhenItsHeadingIsPressedWithTheKeyboard`
- [x] Tab reaches a nested object's button, which starts closed; Enter shows its properties, Tab moves into them, and Space on the button hides them again. `PropertyGridTests.Object_ShouldShowAndHideItsProperties_WhenItsButtonIsPressedWithTheKeyboard`
- [x] With `Searchable`, a search box above the properties shows only those whose labels contain what's typed, ignoring case, accents and the spaces around it, each under its group, which is open. `TbPropertyGridTests.Search_ShouldShowOnlyThePropertiesWhoseLabelsHoldTheTextUnderTheirGroup_WhenTextIsTyped`, `PropertyGridTests.Search_ShouldOpenAFoldedGroupWithAMatchAndShowEveryPropertyAgain_WhenTheBoxIsCleared`
- [x] The box searches once typing pauses for 300 ms, or at once on Enter. `TbPropertyGridTests.Search_ShouldLeaveThePauseToTheBrowserAndSearchAtOnceOnEnter_WhenTextIsTyped`, `TextFieldTests.TextField_ShouldSendOnlyTheTextTypedBeforeAPause_WhenGivenAnUpdateDelay`, `TextFieldTests.TextField_ShouldUpdateAtOnce_WhenEnterOrLeavingTheFieldEndsTheDelay`
- [x] A group folded before a search opens when it holds a match, and clearing the box shows every property again. `PropertyGridTests.Search_ShouldOpenAFoldedGroupWithAMatchAndShowEveryPropertyAgain_WhenTheBoxIsCleared`
- [x] A match inside a nested object keeps the objects it's in, which open to show only the match. `TbPropertyGridTests.Search_ShouldOpenTheObjectsAMatchIsInAndShowOnlyTheMatch_WhenANestedPropertyMatches`
- [x] An object whose own label matches keeps all its properties, and stays closed while none of them matches. `TbPropertyGridTests.Search_ShouldKeepEveryPropertyOfTheObject_WhenTheObjectsOwnLabelMatches`
- [x] Clearing the box shows every property again, with each object as open or closed as it was before the search, and announces nothing. `TbPropertyGridTests.Search_ShouldShowEveryPropertyWithItsObjectsAsTheyWere_WhenTheBoxIsCleared`
- [x] Before the page is interactive, the search box is disabled. `TbPropertyGridTests.Render_ShouldOfferTheSearchBoxOnlyOnceInteractive_WhenSearchableIsSet`
- [x] Each editor is the same field component used elsewhere, so it takes the same keys, such as the arrows in a number field or a select. `TbPropertyGrid.cs`

## Pointer

- [x] A change in any editor sets the property and raises `OnChange` with it. `TbPropertyGridTests.Change_ShouldSetThePropertyAndRaiseOnChange_WhenTheUserEditsIt`
- [x] A value that fails the property's validation attributes, or a field's own `Validate`, isn't set and raises no `OnChange`. It stays in the editor with the message under it until the user fixes it. An annotation of the app's own can ask the app's services. `TbPropertyGridTests.Change_ShouldKeepThePropertyAndSayWhy_WhenATextFailsItsAnnotations`, `AnnotationServicesTests.TbPropertyGrid_ShouldRefuseAValue_WhenItsAnnotationAsksAService`, `TbPropertyGridTests.Change_ShouldKeepThePropertyAndSayWhy_WhenAnotherKindOfEditorFailsItsAnnotations`, `TbPropertyGridTests.Change_ShouldFollowTheFieldsOwnChecks_WhenAFieldIsWrittenByHand`
- [x] On .NET 11, a value the other checks accept waits for the property's async annotations: the editor shows "Checking…", and the property is set and `OnChange` raised only once they pass. `TbPropertyGridAsyncAnnotationsTests.Change_ShouldShowTheValueBeingCheckedAndSetItOnlyIfItPasses_WhenAnAsyncAnnotationIsAsked`, `TbPropertyGridAsyncAnnotationsTests.Change_ShouldNotAskAnAsyncAnnotation_WhenAnotherCheckRefusesTheValue`
- [x] On .NET 11, that "Checking…" is read out once the check has run for `Busy.ShowDelay`, as in a form (WCAG 4.1.3). `FieldValidationStatusTests.Status_ShouldReadOutOnceThatItChecks_WhenAGridAroundTheFieldsDoes`
- [x] A newer value, the app's own change, another object, or the property turning read-only or going away ends the wait, and the old value is never set. `TbPropertyGridAsyncAnnotationsTests.Change_ShouldSetOnlyTheNewestValue_WhenItChangesWhileAnAsyncAnnotationIsAsked`, `TbPropertyGridAsyncAnnotationsTests.Change_ShouldKeepThePropertyAndAskNoLonger_WhenTheValueIsReplacedBeforeTheAnswerComes`
- [x] A value that passes is still refused when another property's change has made it wrong for the other checks meanwhile. `TbPropertyGridAsyncAnnotationsTests.Change_ShouldRefuseTheValue_WhenAnotherPropertyMakesItWrongBeforeTheAnswerComes`
- [x] When an async annotation throws, the property keeps its value, the editor says "Couldn't check Name. Try again.", and it's asked again the next time focus leaves an editor. `TbPropertyGridAsyncAnnotationsTests.Change_ShouldKeepThePropertyAndAskAgainWhenFocusLeaves_WhenAnAsyncAnnotationThrows`
- [x] With `options.Fields.AnnotationText`, the labels, descriptions, placeholders, group names and messages that are keys show the app's texts. A text the app sets on a `PropertyGridField` stays as it is. `AnnotationTextTests.PropertyGrid_ShouldShowTheAppsTexts_WhenTheModelsAnnotationsUseKeys`, `AnnotationTextTests.PropertyGrid_ShouldKeepTheAppsOwnTexts_WhenItsFieldsSetThem`, `AnnotationTextTests.PropertyGrid_ShouldShowTheAppsTexts_WhenTheyAreForAnObjectInsideTheModel`
- [x] A number outside its `[Range]` isn't set, and the message is the attribute's own when it has one. `TbPropertyGridTests.Change_ShouldKeepTheNumberAndSayWhy_WhenItIsOutOfRange`
- [x] Emptying a `[Required]` property's editor keeps the property as it was and says once that it's required. `TbPropertyGridTests.Change_ShouldSayTheValueIsRequiredOnce_WhenARequiredTextIsEmptied`
- [x] Typing the property's old value over a refused one clears the message and raises no `OnChange`. `TbPropertyGridTests.Change_ShouldClearTheMessageWithoutRaisingOnChange_WhenTheUserGoesBackToTheOldValue`
- [x] An optional property's text can be emptied, even when its attribute, such as `[EmailAddress]`, refuses empty text. `TbPropertyGridTests.Change_ShouldEmptyAnOptionalText_WhenItsAnnotationRefusesEmptyText`
- [x] A value that fails its check gives way when the app sets the property or shows another object. A number out of range, or text that doesn't parse, stays until the property's value differs. `TbPropertyGridTests.Render_ShouldDropARefusedValue_WhenTheAppSetsThePropertyOrShowsAnotherObject`
- [x] A refused value is set, and raises `OnChange`, once a change to another property makes it allowed. `TbPropertyGridTests.Change_ShouldSetARefusedValueToo_WhenAChangeToAnotherPropertyMakesItAllowed`
- [x] A refused value isn't set later when its box has since been emptied or holds text it can't read. `TbPropertyGridTests.Change_ShouldLeaveARefusedValueAlone_WhenItsEditorHoldsOtherTextByThen`
- [x] A refused value and its message are still there after a search hid the property. `TbPropertyGridTests.Search_ShouldKeepTheMessage_WhenAnEmptiedRequiredPropertyComesBack`
- [x] A model's field given its own label or `Validate` still follows the property's attributes, whose messages name it by that label. `TbPropertyGridTests.Change_ShouldNameTheFieldAndRunItsOwnCheckToo_WhenAModelsFieldIsGivenALabelAndACheck`
- [x] A `bool?` is a list of Yes and No that can be cleared, and a `TimeSpan` a duration of days, hours, minutes and seconds, which can be below zero. `TbPropertyGridTests.Change_ShouldSetTheProperty_WhenItIsOneOfTheLessCommonTypes`
- [x] A collection shows how many items it holds, such as "3 items", read-only. `TbPropertyGridTests.Render_ShouldCountACollectionsItems_WhenAPropertyHoldsOne`
- [x] `Labels` rewords a `bool?`'s Yes and No and a collection's count. `TbPropertyGridTests.Render_ShouldUseTheGivenWords_WhenLabelsNameTheChoicesAndTheCount`
- [x] A property that can't be set, an init-only one, or a type with no editor shows read-only. `TbPropertyGridTests.Render_ShouldMakeThePropertyReadOnly_WhenItHasNoSetterIsMarkedReadOnlyOrHasNoEditor`
- [x] A `[Flags]` enum is a group of checkboxes, one per name: checking a name adds its bits, unchecking it takes them out, a name that stands for several is checked while all of them are, and a name worth 0, such as `None`, is checked while no other is and clears the rest when checked. `TbPropertyGridTests.Flags_ShouldCombineAndClearTheEnumsNames_WhenTheirBoxesAreCheckedAndUnchecked`
- [x] A `string` marked `[DataType("Color")]`, or a field with `IsColor`, is a color picker that sets it to hex. `TbPropertyGridTests.Color_ShouldSetTheHex_WhenAColorIsChosenForAStringMarkedAsAColor`
- [x] A `System.Drawing.Color` is a color picker with an opacity slider, and keeps the color's opacity. `TbPropertyGridTests.Color_ShouldSetADrawingColorWithItsOpacity_WhenAColorIsChosen`
- [x] A field's `EditorTemplate` replaces the built-in editor; its context holds the name, value, label, description and read-only state, and `SetAsync` sets the property and raises `OnChange`. `TbPropertyGridTests.EditorTemplate_ShouldReplaceTheBuiltInEditorAndRaiseOnChange_WhenAFieldGivesOne`
- [x] A template's context says in `Error` why the value given to `SetAsync` was refused. `TbPropertyGridTests.EditorTemplate_ShouldBeToldWhyAValueIsRefused_WhenSetAsyncFailsTheCheck`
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
- [x] An object opened or closed with its button during a search goes back to how it was before the search once the box is cleared. `TbPropertyGridTests.Search_ShouldPutAnObjectBackAsItWasBeforeTheSearch_WhenItsButtonWasPressedDuringIt`
- [x] An object the search opened closes and opens again with its button, and a new search opens each object with a match again. `TbPropertyGridTests.Search_ShouldOpenEachObjectWithAMatchAgain_WhenTheTextChangesAfterOneWasClosed`

## Touch

- [x] Each editor works by touch as it does on its own. `TbPropertyGrid.cs`

## Focus

- [x] Each editor is labeled by its property's display name, or its name split into words, with its description as help text. `TbPropertyGridTests.Render_ShouldListEachVisiblePropertyWithAnEditorForItsTypeUnderItsGroup_WhenGivenAModel`
- [x] `[Required]`, `[DataType]` and a `[Display]` prompt mark an editor as required, pick its kind and give it a placeholder. `TbPropertyGridTests.Render_ShouldFollowTheAnnotations_WhenTheyHintAtOrLimitAValue`
- [x] A nested object's properties are in a `group` named by the object, so screen readers say which object each field belongs to, and its button says whether they're shown. `TbPropertyGridTests.Toggle_ShouldShowAndHideTheObjectsProperties_WhenItsButtonIsClicked`
- [x] A group's heading has a chevron, as a nested object's button does, that points down while the group is open and toward its name while it's closed. `PropertyGridTests.Group_ShouldFoldAwayAndOpenAgain_WhenItsHeadingIsPressedWithTheKeyboard`
- [x] Screen readers hear why a value was refused, once. `TbPropertyGridTests.Change_ShouldReadOutEachMessageOnce_WhenValuesAreRefusedAndFixed`
- [x] The search box is named "Search properties", or by `Labels.Search`. `TbPropertyGridTests.Search_ShouldUseTheGivenWordsAndCountEachSearch_WhenLabelsAndATelemetryNameAreGiven`
- [x] After a search, the number of matches is announced politely, as "Results: 2". `TbPropertyGridTests.Search_ShouldOpenTheObjectsAMatchIsInAndShowOnlyTheMatch_WhenANestedPropertyMatches`
- [x] When nothing matches, the grid shows and announces "No matches". `TbPropertyGridTests.Search_ShouldShowAndSayNoMatches_WhenNoPropertyMatches`
- [x] In forced colors, each property's field keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Not applicable

- Arrow keys between rows, as in a grid: the properties are a form of fields, which Tab moves through.
- Escape clearing the search, as in VS Code's settings: the box doesn't handle Escape, as the data grid's search and the select's filter don't, so Escape does whatever the browser does in a field of type search.
