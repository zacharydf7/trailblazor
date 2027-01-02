# Markdown editor

Pattern: a text field with a [toolbar](https://www.w3.org/WAI/ARIA/apg/patterns/toolbar/)

Familiar apps: GitHub's comment box, with its Write and Preview tabs; Reddit's and Stack Overflow's markdown editors

## Keyboard

- [x] Ctrl+B, Ctrl+I, Ctrl+Shift+X and Ctrl+E put marks around the selection and take them off again, and the selection stays on the text. `MarkdownEditorTests.Shortcuts_ShouldPutMarksAroundTheSelectionAndTakeThemOff_WhenPressed`
- [x] Italic comes off bold text, and bold off italic text, leaving the other's marks, with text selected or not. `MarkdownEditorTests.Shortcuts_ShouldTakeOffOnlyTheirOwnMarks_WhenTextIsBoldAndItalic`
- [x] Ctrl+Alt+1 to 3, Ctrl+Shift+7, 8 and 9 make the selected lines headings, lists or a quote, and plain lines again. `MarkdownEditorTests.Shortcuts_ShouldPrefixTheSelectedLines_WhenPressed`
- [x] Ctrl+K makes the selection a link, with the address selected to type over; with nothing selected, the caret waits for the label. `MarkdownEditorTests.Link_ShouldSelectTheAddress_WhenPressed`, `MarkdownEditorTests.Link_ShouldKeepBracketsAndWaitForALabel_WhenPressed`
- [x] Line commands keep each line's indentation, and code fences go on lines of their own. `MarkdownEditorTests.Shortcuts_ShouldKeepIndentationAndPutFencesOnTheirOwnLines_WhenPressed`
- [x] Enter in a list starts the next item, with the next number in a numbered list, and in a quote the next line, as one step for Ctrl+Z. A list in a quote counts as the quote's text, as the preview reads it. `MarkdownEditorTests.Enter_ShouldStartTheNextItem_WhenTheCaretIsInAListOrQuote`, `MarkdownEditorTests.Undo_ShouldTakeANewItemOff_WhenPressedAfterEnter`
- [x] Enter on an empty item ends the list or quote with a blank line, and a nested item moves out to the list around it. `MarkdownEditorTests.Enter_ShouldEndTheListOrMoveOut_WhenTheItemIsEmpty`
- [x] Enter only breaks the line when Shift is held, before an item's text, in fenced code, in a list or quote the `Schema` leaves out, and where the next item's mark would go past `MaxLength`. `MarkdownEditorTests.Enter_ShouldBreakTheLinePlainly_WhenTheLineIsNoItemOrShiftIsHeld`, `MarkdownEditorTests.Shortcuts_ShouldDoNothing_WhenTheSchemaLeavesTheirMarkOut`
- [x] AltGr, which Windows reports as Ctrl+Alt, still types its characters, and on macOS, where the shortcuts use Cmd, Ctrl keeps its own text-editing keys. `MarkdownEditorTests.Shortcuts_ShouldLeaveAltGrAlone_WhenItTypesACharacter`
- [x] Ctrl+Z undoes a mark as it undoes typing. `MarkdownEditorTests.Undo_ShouldTakeAMarkOff_WhenPressedAfterIt`
- [x] Typing and pasting stop at `MaxLength`, and a format that would go past it isn't applied, so the end of the text is never cut off; screen readers hear how many characters are left. `MentionSearchTests.MarkdownEditor_ShouldLeaveTheTextAlone_WhenAFormatWouldPassItsMaxLength`
- [x] Tab leaves the editor, from its plain `textarea`. `TbMarkdownEditor.razor`
- [x] The toolbar is one tab stop whose arrow keys move between its buttons, as a `TbToolbar`. `TbMarkdownEditor.razor`
- [x] A line of code too wide for the preview scrolls sideways in a box of its own, which Tab reaches and the arrow keys scroll, and a wide table does the same. `ChatTests.Markdown_ShouldScrollOnlyWideTablesAndCodeWithTheArrowKeys_WhenTheyDoNotFit`

## Pointer

- [x] Only the marks the preview's `Schema` keeps get a button or a shortcut. `TbMarkdownEditorTests.Render_ShouldOfferOnlyTheMarksThePreviewKeeps_WhenGivenASchema`, `MarkdownEditorTests.Shortcuts_ShouldDoNothing_WhenTheSchemaLeavesTheirMarkOut`
- [x] Each toolbar button marks up the selected text, and the value updates. `MarkdownEditorTests.Helper_ShouldPressAToolbarButtonAndReadThePreview_WhenFoundByLabel`
- [x] With `RichTextBlocks.Tables` or `RichTextBlocks.Images` in the `Schema`, the toolbar has a Table button, which puts an empty table under the selected text with the caret in its first header, and an Image button, which makes the selection an image's description, in a block of its own so the preview shows it. `TbMarkdownEditorTests.Render_ShouldOfferTableAndImageButtons_WhenTheSchemaAllowsThem`, `MarkdownEditorTests.Buttons_ShouldPutInATableOrAnImage_WhenTheSchemaAllowsThem`
- [x] `End` shows the app's content at the end of the toolbar's row, with the text under both, or beside the text without a toolbar. An inline AI prompt there works on all of the markdown, and its button is off while the preview shows in place of the text. The toolbar and shortcuts still change the editor's own text. `MarkdownEditorTests.Editor_ShouldChangeItsOwnText_WhenAnAiPromptIsInItsEnd`, `AiPromptInlineTests.End_ShouldSitInTheToolbarsRowWithTheTextUnderBoth_WhenInAnEditor`, `TbMarkdownEditorTests.End_ShouldBeInTheToolbarsRowOrBesideTheText_WhenTheToolbarIsShownOrNot`, `TbAiPromptInlineTests.Accept_ShouldReplaceTheWholeMarkdown_WhenThePromptIsInAMarkdownEditor`
- [x] The Preview button shows the preview in place of the text and hides it again, and the format buttons are off meanwhile. `TbMarkdownEditorTests.ShowPreviewAsync_ShouldShowTheMarkdownAsHtmlInPlaceOfTheText_WhenPressed`
- [x] With `RichTextBlocks.Tables` in the `Schema`, the preview shows a pipe table as a table with a header row. `TbMarkdownEditorTests.ShowPreviewAsync_ShouldShowAPipeTableAsATable_WhenTheSchemaAllowsTables`
- [x] The preview shows fenced code as a block that keeps its lines and spaces. `TbMarkdownEditorTests.EnterAsync_ShouldShowFencedCodeAsABlock_WhenTheSchemaIsTheDefault`
- [x] In the preview, a numbered list starts at its first item's number and goes on counting after code indented under an item. `RichTextMarkdownTests.FromMarkdown_ShouldReadTheMarkdownsBlocksAndFormats_WhenGivenMarkdown`, `RichTextMarkdownTests.FromMarkdown_ShouldReadFencedCodeAsABlock_WhenTheSchemaAllowsCodeBlocks`
- [x] Code scrolled sideways in the preview keeps its place as the text is typed. `ChatTests.Markdown_ShouldKeepAScrolledBoxsPlaceAndFocus_WhenItsTextIsWrittenAnew`
- [x] A preview beside the text follows it as it's typed. `TbMarkdownEditorTests.EnterAsync_ShouldUpdateThePreviewBesideTheText_WhenPreviewIsBeside`

## Touch

- [x] Tapping the buttons does what clicking does, and nothing needs hover. `TbMarkdownEditor.razor`

## Focus

- [x] Screen readers hear the text area named by the field's label. `TbMarkdownEditorTests.Render_ShouldShowALabeledTextAreaAndAToolbarOfMarks_WhenCalled`
- [x] The preview is a region named "Preview", which the Preview button controls. `TbMarkdownEditorTests.ShowPreviewAsync_ShouldShowTheMarkdownAsHtmlInPlaceOfTheText_WhenPressed`
- [x] With `ShowCount`, the count under the editor follows each keystroke and describes the text area, with the limit when it has a `MaxLength`. Screen readers hear the characters left as they reach 20 and 0. `TbMarkdownEditorTests.Render_ShouldLimitCountAndGrowTheTextArea_WhenGivenMaxLengthShowCountAndMaxLines`, `TbMarkdownEditorTests.CharactersLeft_ShouldBeSaidInTheLabelsWords_WhenTheScriptReportsThem`, `MentionSearchTests.TextArea_ShouldCountTypingAndGrowUpToMaxLinesThenScroll_WhenGivenShowCountAndMaxLines`
- [x] A value set from code that is longer than `MaxLength` shows an error and blocks the form. `TbMarkdownEditorTests.Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength`
- [x] A line break counts as one character toward the count and `MaxLength`, also in a value that holds it as two, as a static form posts it. `TbMarkdownEditorTests.Submit_ShouldCountALineBreakAsOneCharacter_WhenTheValueWritesItAsTwo`
- [x] With `MaxLines`, the text area grows with its text up to that many lines, then scrolls. `MentionSearchTests.TextArea_ShouldCountTypingAndGrowUpToMaxLinesThenScroll_WhenGivenShowCountAndMaxLines`
- [x] A link or HTML that would run script shows as text in the preview. `TbMarkdownEditorTests.ShowPreviewAsync_ShouldShowLinksAndHtmlThatRunScriptAsText_WhenTheMarkdownHasThem`
- [x] In forced colors, the editor keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, typed text counts one `change` when focus leaves the editor, not one for each key. `FieldTelemetryTests.MarkdownEditor_ShouldCountTheTypingOnce_WhenTheUserLeavesIt`

## Not applicable

- Showing the formats while typing, without marks: that's the rich text editor.
