using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// For each locator AllAsync lists, what finds the element its own helper hands it, what a field's failed lookup calls
// the kind, and how the locator is made. The selectors leave out the parts of other components, such as the calendar
// inside a date picker.
internal static class Kinds
{
    private static readonly Dictionary<Type, Kind> All = new()
    {
        [typeof(TbTextFieldLocator)] = new(".tb-text-field input[data-part=input], "
            + ".tb-text-field textarea[data-part=input], input.tb-code-field__input", "text field", "text fields",
            (scope, found) => new TbTextFieldLocator(scope, found)),
        [typeof(TbSelectLocator)] = new(".tb-select__trigger[role=combobox]:not(.tb-tree-select__trigger), "
            + "select.tb-select__native", "select", "selects", (scope, found) => new TbSelectLocator(scope, found)),
        [typeof(TbListBoxLocator)] = new(".tb-listbox[data-part=input]", "list box",
            "list boxes", (scope, found) => new TbListBoxLocator(scope, found)),
        [typeof(TbTransferListLocator)] = new("fieldset.tb-transfer-list", "transfer list", "transfer lists",
            (scope, found) => new TbTransferListLocator(scope, found)),
        [typeof(TbRecurrenceEditorLocator)] = new("fieldset.tb-recurrence-editor", "recurrence editor",
            "recurrence editors", (scope, found) => new TbRecurrenceEditorLocator(scope, found)),
        [typeof(TbCheckboxLocator)] = new(".tb-checkbox input[type=checkbox][data-part=input], "
            + ".tb-switch input[role=switch][data-part=input]", "checkbox or switch", "checkboxes and switches",
            (scope, found) => new TbCheckboxLocator(scope, found, isSwitch: null)),
        [typeof(TbCheckboxGroupLocator)] = new("fieldset.tb-checkbox-group", "checkbox group", "checkbox groups",
            (scope, found) => new TbCheckboxGroupLocator(scope, found)),
        [typeof(TbRadioGroupLocator)] = new("fieldset.tb-radio-group", "radio group", "radio groups",
            (scope, found) => new TbRadioGroupLocator(scope, found)),
        [typeof(TbRatingLocator)] = new("fieldset.tb-rating", "rating", "ratings",
            (scope, found) => new TbRatingLocator(scope, found)),
        [typeof(TbToggleGroupLocator)] = new(".tb-toggle-group[role=group]", null, null,
            (scope, found) => new TbToggleGroupLocator(scope, found)),
        [typeof(TbNumberFieldLocator)] = new("input[data-part=input][type=number], "
            + "input[data-part=input][role=spinbutton]:not(.tb-duration-field *)", "number field", "number fields",
            (scope, found) => new TbNumberFieldLocator(scope, found)),
        [typeof(TbDurationFieldLocator)] = new(".tb-duration-field input[data-part=input]", "duration field",
            "duration fields", (scope, found) => new TbDurationFieldLocator(scope, found)),
        [typeof(TbSliderLocator)] = new(".tb-slider input[type=range][data-part=input]", "slider", "sliders",
            (scope, found) => new TbSliderLocator(scope, found)),
        [typeof(TbRangeSliderLocator)] = new(TbRangeSliderLocator.Root, "range slider", "range sliders",
            (scope, found) => new TbRangeSliderLocator(scope, found)),
        [typeof(TbMultiSliderLocator)] = new(".tb-slider--multi", "multi slider", "multi sliders",
            (scope, found) => new TbMultiSliderLocator(scope, found)),
        [typeof(TbAutocompleteLocator)] = new(".tb-autocomplete input[data-part=input]", "autocomplete",
            "autocompletes", (scope, found) => new TbAutocompleteLocator(scope, found)),
        [typeof(TbMentionInputLocator)] = new(".tb-mention-input__input", "mention input", "mention inputs",
            (scope, found) => new TbMentionInputLocator(scope, found)),
        [typeof(TbCascaderLocator)] = new(".tb-cascader input[data-part=input]", "cascader", "cascaders",
            (scope, found) => new TbCascaderLocator(scope, found)),
        [typeof(TbColorPickerLocator)] = new(".tb-color-picker input[data-part=input]", "color picker",
            "color pickers", (scope, found) => new TbColorPickerLocator(scope, found)),
        [typeof(TbFileUploadLocator)] = new(".tb-file-upload input[type=file][data-part=input]", "file upload",
            "file uploads", (scope, found) => new TbFileUploadLocator(scope, found)),
        [typeof(TbTagInputLocator)] = new("input.tb-tag-input__input[data-part=input]", "tag input", "tag inputs",
            (scope, found) => new TbTagInputLocator(scope, found)),
        // A date picker's calendar is part of the picker.
        [typeof(TbCalendarLocator)] = new(".tb-calendar[role=group]:not(.tb-field *)", "calendar", "calendars",
            (scope, found) => new TbCalendarLocator(scope, found)),
        [typeof(TbSignaturePadLocator)] = new(".tb-signature-pad", "signature pad", "signature pads",
            (_, found) => new TbSignaturePadLocator(found)),
        [typeof(TbRichTextEditorLocator)] = new(".tb-rich-text-editor__content[role=textbox]", "rich text editor",
            "rich text editors", (scope, found) => new TbRichTextEditorLocator(scope, found)),
        [typeof(TbMarkdownEditorLocator)] = new("textarea.tb-markdown-editor__input", "markdown editor",
            "markdown editors", (scope, found) => new TbMarkdownEditorLocator(scope, found)),
        // A time picker's box is a combobox that suggests no text, or the browser's own time box on a static page.
        [typeof(TbTimePickerLocator)] = new("input[data-part=input][role=combobox][aria-autocomplete=none], "
            + "input[data-part=input][type=time]", "time picker", "time pickers",
            (scope, found) => new TbTimePickerLocator(scope, found)),
        [typeof(TbDatePickerLocator)] = new("input[data-part=input][data-format], "
            + "input[data-part=input][type=date]:not(.tb-calendar__input)", "date picker", "date pickers",
            (scope, found) => new TbDatePickerLocator(scope, found)),
        [typeof(TbDateTimePickerLocator)] = new(".tb-date-time__boxes[role=group], "
            + "input[data-part=input][type=datetime-local]", "date and time picker", "date and time pickers",
            (scope, found) => new TbDateTimePickerLocator(scope, found)),
        [typeof(TbDateRangePickerLocator)] = new(".tb-date-range__boxes[role=group]", "date range picker",
            "date range pickers", (scope, found) => new TbDateRangePickerLocator(scope, found)),
        [typeof(TbTreeSelectLocator)] = new(".tb-tree-select__trigger", "tree select", "tree selects",
            (scope, found) => new TbTreeSelectLocator(scope, found)),
        [typeof(TbButtonLocator)] = new("button.tb-button, a.tb-button", null, null,
            (scope, found) => new TbButtonLocator(scope, found)),
        [typeof(TbLinkLocator)] = new("a.tb-link, button.tb-link", null, null,
            (scope, found) => new TbLinkLocator(scope, found)),
        [typeof(TbGridLocator)] = new("div[data-part=grid] table:not([data-part])", null, null,
            (scope, found) => new TbGridLocator(scope, found)),
        // A tree select's tree is part of the tree select.
        [typeof(TbTreeLocator)] = new(".tb-tree:not(.tb-tree-select__tree)", null, null,
            (scope, found) => new TbTreeLocator(scope, found)),
        // A ribbon's tabs are part of the ribbon.
        [typeof(TbTabsLocator)] = new(".tb-tabs:not(.tb-ribbon *) > [role=tablist]", null, null,
            (scope, found) => new TbTabsLocator(scope, found)),
    };

    // What a component renders for itself in these parts, such as a data grid's search box, belongs to that component.
    private const string Unowned = ":not(.tb-transfer-list *):not(nav[data-page-count] *)"
        + ":not([data-part=query-builder] *):not(.tb-data-grid__search *):not(.tb-data-grid__group-by-bar *)"
        + ":not(.tb-data-grid__filters *):not([data-part=grid] [data-part=filter-menu] *)"
        + ":not(.tb-data-grid__editor *):not(.tb-data-grid__pager *):not(.tb-ai-prompt *)"
        + ":not(.tb-recurrence-editor *)";

    public static Kind? Find(Type locator) => All.GetValueOrDefault(locator);

    // Every component of the kind in the scope, as AllAsync lists them.
    public static ILocator In(ILocator scope, Kind kind) => scope.Locator(kind.Selector).And(scope.Locator(Unowned));

    internal sealed record Kind(string Selector, string? Noun, string? Nouns, Func<ILocator, ILocator, object> Create);
}
