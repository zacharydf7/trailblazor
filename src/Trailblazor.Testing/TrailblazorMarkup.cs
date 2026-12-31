using AngleSharp.Dom;
using Bunit;
using Bunit.Web.AngleSharp;

namespace Trailblazor.Testing;

/// <summary>The Trailblazor components in a rendered component's markup. Each helper finds its component again on every
/// call, so it sees the markup as it is after the last render.</summary>
public sealed class TrailblazorMarkup
{
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TrailblazorMarkup(Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_findAll, _scripts) = (findAll, scripts);

    /// <summary>The Trailblazor components inside the element <paramref name="scope"/> finds, such as a grid's row,
    /// so a field that repeats in every row can be told apart:
    /// <c>cut.Tb().Within(() =&gt; cut.Tb().Grid("Orders").Row("Tent")).Select("Size")</c>. The element is found again
    /// each time a helper looks for a component, since one found before a render is stale after it.</summary>
    public TrailblazorMarkup Within(Func<IElement> scope) =>
        new(selector => scope().QuerySelectorAll(selector).ToList(), _scripts);

    /// <summary>Every component that <typeparamref name="TDriver"/> drives in the markup, in document order, as bUnit's
    /// <c>FindComponents</c> finds components: <c>cut.Tb().All&lt;TbSelectDriver&gt;()</c>. It works for the fields,
    /// toggle groups, buttons, links, data grids, trees and tabs, and returns an empty list when there are none.
    /// Fields, buttons and other components a component renders for itself, such as a data grid's search box, aren't
    /// listed. Pick from the list with LINQ over the drivers' reads, as in
    /// <c>All&lt;TbSelectDriver&gt;().Where(select =&gt; select.Label.StartsWith("Ship"))</c>. Each driver finds its
    /// component again by its place in the list whenever it's used, as Playwright's locators from <c>AllAsync</c> do,
    /// so a component added or removed before it shifts which one it finds.</summary>
    /// <exception cref="NotSupportedException"><typeparamref name="TDriver"/> drives another kind of component, which
    /// its own helper finds by name.</exception>
    public IReadOnlyList<TDriver> All<TDriver>()
        where TDriver : class
    {
        if (!Kinds.TryGetValue(typeof(TDriver), out var kind))
        {
            throw new NotSupportedException("All lists fields, toggle groups, buttons, links, data grids, trees and "
                + $"tabs, not {typeof(TDriver).Name}s; find one by its name instead.");
        }

        return [.. Enumerable.Range(0, Listed(kind.Selector).Count)
            .Select(index => (TDriver)kind.Create(this, () => Nth(kind.Selector, index)))];
    }

    private List<IElement> Listed(string selector) => [.. _findAll(selector).Where(found => found.Matches(Unowned))];

    private IElement Nth(string selector, int index) => Listed(selector) is var found && index < found.Count
        ? found[index] : throw new InvalidOperationException($"The component listed at position {index + 1} is "
            + $"gone; only {found.Count} are in the markup now.");

    // What a component renders for itself in these parts, such as a data grid's search box, belongs to that component.
    private const string Unowned = ":not(.tb-transfer-list *):not(nav[data-page-count] *)"
        + ":not([data-part=query-builder] *):not(.tb-data-grid__search *):not(.tb-data-grid__group-by-bar *)"
        + ":not(.tb-data-grid__filters *):not([data-part=grid] [data-part=filter-menu] *)"
        + ":not(.tb-data-grid__editor *):not(.tb-data-grid__pager *):not(.tb-ai-prompt *)"
        + ":not(.tb-recurrence-editor *)";

    // For each driver All lists, what finds the element its own helper hands it and how the driver is made. The
    // selectors leave out the parts of other components, such as the calendar inside a date picker.
    private static readonly Dictionary<Type, (string Selector, Func<TrailblazorMarkup, Func<IElement>, object> Create)>
        Kinds = new()
        {
            [typeof(TbTextFieldDriver)] = (".tb-text-field input[data-part=input], "
                + ".tb-text-field textarea[data-part=input], input.tb-code-field__input",
                (markup, find) => new TbTextFieldDriver(find, markup._scripts)),
            [typeof(TbSelectDriver)] = (".tb-select__trigger[role=combobox]:not(.tb-tree-select__trigger), "
                + "select.tb-select__native",
                (markup, find) => new TbSelectDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbListBoxDriver)] = (".tb-listbox[data-part=input]",
                (_, find) => new TbListBoxDriver(find)),
            [typeof(TbTransferListDriver)] = ("fieldset.tb-transfer-list", (_, find) => new TbTransferListDriver(find)),
            [typeof(TbRecurrenceEditorDriver)] = ("fieldset.tb-recurrence-editor",
                (markup, find) => new TbRecurrenceEditorDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbCheckboxDriver)] = (".tb-checkbox input[type=checkbox][data-part=input], "
                + ".tb-switch input[role=switch][data-part=input]", (_, find) => new TbCheckboxDriver(find)),
            [typeof(TbCheckboxGroupDriver)] = ("fieldset.tb-checkbox-group",
                (_, find) => new TbCheckboxGroupDriver(find)),
            [typeof(TbRadioGroupDriver)] = ("fieldset.tb-radio-group", (_, find) => new TbRadioGroupDriver(find)),
            [typeof(TbRatingDriver)] = ("fieldset.tb-rating", (_, find) => new TbRatingDriver(find)),
            [typeof(TbToggleGroupDriver)] = (".tb-toggle-group[role=group]",
                (_, find) => new TbToggleGroupDriver(find)),
            [typeof(TbNumberFieldDriver)] = ("input[data-part=input][type=number], "
                + "input[data-part=input][role=spinbutton]:not(.tb-duration-field *)",
                (_, find) => new TbNumberFieldDriver(find)),
            [typeof(TbDurationFieldDriver)] = (".tb-duration-field input[data-part=input]",
                (_, find) => new TbDurationFieldDriver(find)),
            [typeof(TbSliderDriver)] = (".tb-slider input[type=range][data-part=input]",
                (_, find) => new TbSliderDriver(find)),
            [typeof(TbRangeSliderDriver)] = (".tb-slider--range input[type=range][data-part=start-thumb]",
                (_, find) => new TbRangeSliderDriver(find)),
            [typeof(TbMultiSliderDriver)] = (".tb-slider--multi",
                (_, find) => new TbMultiSliderDriver(find)),
            [typeof(TbAutocompleteDriver)] = (".tb-autocomplete input[data-part=input]",
                (markup, find) => new TbAutocompleteDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbMentionInputDriver)] = (".tb-mention-input__input",
                (markup, find) => new TbMentionInputDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbCascaderDriver)] = (".tb-cascader input[data-part=input]",
                (markup, find) => new TbCascaderDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbColorPickerDriver)] = (".tb-color-picker input[data-part=input]",
                (_, find) => new TbColorPickerDriver(find)),
            [typeof(TbFileUploadDriver)] = (".tb-file-upload input[type=file][data-part=input]",
                (markup, find) => new TbFileUploadDriver(find, markup._scripts)),
            [typeof(TbTagInputDriver)] = ("input.tb-tag-input__input[data-part=input]",
                (_, find) => new TbTagInputDriver(find)),
            // A date picker's calendar is part of the picker.
            [typeof(TbCalendarDriver)] = (".tb-calendar[role=group]:not(.tb-field *)",
                (_, find) => new TbCalendarDriver(find)),
            [typeof(TbSignaturePadDriver)] = (".tb-signature-pad", (_, find) => new TbSignaturePadDriver(find)),
            [typeof(TbRichTextEditorDriver)] = (".tb-rich-text-editor__content[role=textbox]",
                (markup, find) => new TbRichTextEditorDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbMarkdownEditorDriver)] = ("textarea.tb-markdown-editor__input",
                (_, find) => new TbMarkdownEditorDriver(find)),
            // A time picker's box is a combobox that suggests no text, or the browser's own time box on a static page.
            [typeof(TbTimePickerDriver)] = ("input[data-part=input][role=combobox][aria-autocomplete=none], "
                + "input[data-part=input][type=time]", (_, find) => new TbTimePickerDriver(find)),
            [typeof(TbDatePickerDriver)] = ("input[data-part=input][data-format], "
                + "input[data-part=input][type=date]:not(.tb-calendar__input)",
                (markup, find) => new TbDatePickerDriver(find, markup._scripts)),
            [typeof(TbDateTimePickerDriver)] = (".tb-date-time__boxes[role=group], "
                + "input[data-part=input][type=datetime-local]",
                (markup, find) => new TbDateTimePickerDriver(find, markup._scripts)),
            [typeof(TbDateRangePickerDriver)] = (".tb-date-range__boxes[role=group]",
                (markup, find) => new TbDateRangePickerDriver(find, markup._scripts)),
            [typeof(TbTreeSelectDriver)] = (".tb-tree-select__trigger",
                (markup, find) => new TbTreeSelectDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbButtonDriver)] = ("button.tb-button, a.tb-button",
                (markup, find) => new TbButtonDriver(find, markup._scripts)),
            [typeof(TbLinkDriver)] = ("a.tb-link, button.tb-link",
                (markup, find) => new TbLinkDriver(find, markup._scripts)),
            [typeof(TbGridDriver)] = ("div[data-part=grid] table:not([data-part])",
                (markup, find) => new TbGridDriver(markup._findAll, find, markup._scripts)),
            // A tree select's tree is part of the tree select.
            [typeof(TbTreeDriver)] = (".tb-tree:not(.tb-tree-select__tree)",
                (markup, find) => new TbTreeDriver(find, markup._scripts, markup._findAll)),
            // A ribbon's tabs are part of the ribbon.
            [typeof(TbTabsDriver)] = (".tb-tabs:not(.tb-ribbon *) > [role=tablist]",
                (markup, find) => new TbTabsDriver(find, markup._findAll, markup._scripts)),
        };

    /// <summary>The fields of the <c>TbPropertyGrid</c> with this label, found by their labels as anywhere else:
    /// <c>cut.Tb().PropertyGrid("Trail properties").NumberField("Length (km)")</c>. Given a <paramref name="path"/>,
    /// only that property's fields, so a label that repeats in another nested object can be told apart:
    /// <c>PropertyGrid("Trail properties", "Start.City").TextField("City")</c>. A nested object's properties show
    /// once its button is clicked. A <c>Searchable</c> grid's search box is a text field too, named "Search properties"
    /// unless the grid's <c>Labels</c> word it: <c>PropertyGrid("Trail properties").TextField("Search properties")
    /// .EnterAsync("city")</c> searches at once.</summary>
    public TrailblazorMarkup PropertyGrid(string label, string? path = null) => Within(() =>
    {
        var grids = _findAll(".tb-property-grid[role=group]").Where(grid => Choices.AriaLabel(grid) == label)
            .ToList();
        if (grids.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected one property grid labeled \"{label}\", found {grids.Count}.");
        }

        if (path is null)
        {
            return grids[0];
        }

        return grids[0].QuerySelectorAll("[data-part=property]")
            .FirstOrDefault(property => property.GetAttribute("data-name") == path)
            ?? throw new InvalidOperationException($"The property grid labeled \"{label}\" shows no property "
                + $"\"{path}\"; click the button of each object it is in first.");
    });

    /// <summary>The <c>TbViewport</c> whose box has this <c>Label</c>, or the only one in the markup when no label is
    /// given.</summary>
    public TbViewportDriver Viewport(string? label = null) => new(() =>
    {
        var viewports = _findAll("[data-part=viewport]").Where(viewport => label is null
            || Choices.AriaLabel(viewport.QuerySelector(":scope > [data-part=surface]")) == label).ToList();
        return viewports.Count == 1 ? viewports[0]
            : throw new InvalidOperationException(label is null
                ? $"Expected one viewport, found {viewports.Count}; name the one to use."
                : $"Expected one viewport labeled \"{label}\", found {viewports.Count}.");
    }, _findAll);

    /// <summary>The <c>TbQueryBuilder</c> with this <c>Label</c>, or the only one in the markup when no label is
    /// given.</summary>
    public TbQueryBuilderDriver QueryBuilder(string? label = null) => new(() =>
    {
        var builders = _findAll("[data-part=query-builder]")
            .Where(builder => label is null || Choices.AriaLabel(builder) == label).ToList();
        return builders.Count == 1 ? builders[0]
            : throw new InvalidOperationException(label is null
                ? $"Expected one query builder, found {builders.Count}; name the one to use."
                : $"Expected one query builder labeled \"{label}\", found {builders.Count}.");
    }, _findAll, _scripts);

    /// <summary>The <c>TbDockManager</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbDockDriver Dock(string? name = null) => new(() =>
    {
        var docks = _findAll("[data-part=dock]").Where(dock => name is null || Choices.AriaLabel(dock) == name)
            .ToList();
        return docks.Count == 1 ? docks[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one dock, found {docks.Count}; name the one to use."
                : $"Expected one dock named \"{name}\", found {docks.Count}.");
    }, _findAll, _scripts);

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbTextFieldDriver TextField(string label) => new(() => Field(label, ".tb-text-field input[data-part=input]",
        ".tb-text-field textarea[data-part=input]", "input.tb-code-field__input"), _scripts);

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> that <paramref name="field"/> finds: either its input,
    /// such as one found by the id the field was given, or an element that holds just one such field, such as one of
    /// several rows whose fields share their labels. It's found again each time, as with <see cref="Within"/>. Most
    /// other field helpers take a function in the same way.</summary>
    public TbTextFieldDriver TextField(Func<IElement> field) => At<TbTextFieldDriver>(field);

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbSelectDriver Select(string label) =>
        new(() => Field(label, "[role=combobox]", "select"), _findAll, _scripts);

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSelectDriver Select(Func<IElement> field) => At<TbSelectDriver>(field);

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbListBoxDriver ListBox(string label) => new(() => Field(label, "[role=listbox]", "select"));

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbListBoxDriver ListBox(Func<IElement> field) => At<TbListBoxDriver>(field);

    /// <summary>The <c>TbTransferList</c> with this label.</summary>
    public TbTransferListDriver TransferList(string label) => new(() =>
    {
        var lists = _findAll("fieldset.tb-transfer-list").Where(list =>
            list.QuerySelector("legend[data-part=label]") is { } legend && LabelText(legend) == label).ToList();
        return lists.Count == 1 ? lists[0] : throw new InvalidOperationException(lists.Count == 0
            ? $"No transfer list is labeled \"{label}\"." : $"{lists.Count} transfer lists are labeled \"{label}\".");
    });

    /// <summary>The <c>TbTransferList</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTransferListDriver TransferList(Func<IElement> field) => At<TbTransferListDriver>(field);

    /// <summary>The <c>TbRecurrenceEditor</c> with this label.</summary>
    public TbRecurrenceEditorDriver RecurrenceEditor(string label) => new(() =>
    {
        var editors = _findAll("fieldset.tb-recurrence-editor").Where(editor =>
            editor.QuerySelector(":scope > legend[data-part=label]") is { } legend && LabelText(legend) == label)
            .ToList();
        return editors.Count == 1 ? editors[0] : throw new InvalidOperationException(editors.Count == 0
            ? $"No recurrence editor is labeled \"{label}\"."
            : $"{editors.Count} recurrence editors are labeled \"{label}\".");
    }, _findAll, _scripts);

    /// <summary>The <c>TbRecurrenceEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRecurrenceEditorDriver RecurrenceEditor(Func<IElement> field) => At<TbRecurrenceEditorDriver>(field);

    /// <summary>The <c>TbCheckbox</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCheckboxDriver Checkbox(string label) =>
        new(() => Field(label, "input[type=checkbox][data-part=input]:not([role=switch])"));

    /// <summary>The <c>TbCheckbox</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxDriver Checkbox(Func<IElement> field) =>
        new(() => ComponentAt(field, ".tb-checkbox input[type=checkbox][data-part=input]"));

    /// <summary>The <c>TbSwitch</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCheckboxDriver Switch(string label) => new(() => Field(label, "input[type=checkbox][role=switch]"));

    /// <summary>The <c>TbSwitch</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxDriver Switch(Func<IElement> field) =>
        new(() => ComponentAt(field, ".tb-switch input[role=switch][data-part=input]"));

    /// <summary>The <c>TbCheckboxGroup</c> with this label.</summary>
    public TbCheckboxGroupDriver CheckboxGroup(string label) => new(() => Group(label, "fieldset.tb-checkbox-group"));

    /// <summary>The <c>TbCheckboxGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxGroupDriver CheckboxGroup(Func<IElement> field) => At<TbCheckboxGroupDriver>(field);

    /// <summary>The <c>TbRadioGroup</c> with this label.</summary>
    public TbRadioGroupDriver RadioGroup(string label) => new(() => Group(label, "fieldset.tb-radio-group"));

    /// <summary>The <c>TbRadioGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRadioGroupDriver RadioGroup(Func<IElement> field) => At<TbRadioGroupDriver>(field);

    /// <summary>The <c>TbRating</c> with this label.</summary>
    public TbRatingDriver Rating(string label) => new(() => Group(label, "fieldset.tb-rating"));

    /// <summary>The <c>TbRating</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRatingDriver Rating(Func<IElement> field) => At<TbRatingDriver>(field);

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> with this label, or with this
    /// <c>AriaLabel</c> when it has no label.</summary>
    public TbToggleGroupDriver ToggleGroup(string label) => new(() =>
        _findAll(".tb-toggle-group[role=group]").Where(group => (Choices.AriaLabel(group)
                ?? (_findAll($"[id='{group.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } named
                    ? Choices.NameOf(named) : null))
            == label).ToList() is [var group] ? group
            : throw new InvalidOperationException($"Expected one toggle group named \"{label}\"."));

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbToggleGroupDriver ToggleGroup(Func<IElement> field) => At<TbToggleGroupDriver>(field);

    /// <summary>The <c>TbOverlay</c> with this <c>aria-label</c>, or the only one in the markup when no name is
    /// given. A closed overlay renders nothing, so it is found only while open.</summary>
    public TbOverlayDriver Overlay(string? name = null) => new(() =>
        _findAll(".tb-overlay").Where(overlay => name is null || Choices.AriaLabel(overlay) == name).ToList(),
        name, _scripts);

    /// <summary>The <c>TbList</c> with this <c>aria-label</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbListDriver List(string? name = null) => new(() =>
    {
        var all = _findAll(".tb-list[role=list]");
        var lists = all.Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        if (lists.Count == 0 && all.Count > 0)
        {
            throw new InvalidOperationException($"No list is named \"{name}\". The lists are named: "
                + string.Join(", ", all.Select(list => Choices.AriaLabel(list) is { } label ? $"\"{label}\""
                    : "one without a name")) + ".");
        }

        return Only(lists, "list", name);
    }, _scripts);

    /// <summary>The <c>TbNumberField</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbNumberFieldDriver NumberField(string label) =>
        new(() => Field(label, "input[type=number]", "input[role=spinbutton]:not(.tb-duration-field *)"));

    /// <summary>The <c>TbNumberField</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbNumberFieldDriver NumberField(Func<IElement> field) => At<TbNumberFieldDriver>(field);

    /// <summary>The <c>TbDurationField</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDurationFieldDriver DurationField(string label) =>
        new(() => Field(label, ".tb-duration-field input[data-part=input]"));

    /// <summary>The <c>TbDurationField</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDurationFieldDriver DurationField(Func<IElement> field) => At<TbDurationFieldDriver>(field);

    /// <summary>The <c>TbSlider</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbSliderDriver Slider(string label) => new(() => Field(label, "input[type=range][data-part=input]"));

    /// <summary>The <c>TbSlider</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSliderDriver Slider(Func<IElement> field) => At<TbSliderDriver>(field);

    /// <summary>The <c>TbSplitter</c> separator with this name, such as "Resize Trails".</summary>
    public TbSplitterDriver Splitter(string separator) => new(() =>
    {
        var found = _findAll(".tb-splitter__separator")
            .Where(element => Choices.AriaLabel(element) == separator).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"No separator is named \"{separator}\"." : $"{found.Count} separators are named \"{separator}\".");
    }, _scripts);

    /// <summary>The <c>TbRangeSlider</c> with this label.</summary>
    public TbRangeSliderDriver RangeSlider(string label) =>
        new(() => Field(label, "input[type=range][data-part=start-thumb]"));

    /// <summary>The <c>TbRangeSlider</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRangeSliderDriver RangeSlider(Func<IElement> field) => At<TbRangeSliderDriver>(field);

    /// <summary>The <c>TbMultiSlider</c> with this label.</summary>
    public TbMultiSliderDriver MultiSlider(string label) => new(() =>
    {
        var sliders = _findAll(".tb-slider--multi").Where(slider =>
            slider.QuerySelector("[data-part=label]") is { } name && LabelText(name) == label).ToList();
        return sliders.Count == 1 ? sliders[0] : throw new InvalidOperationException(sliders.Count == 0
            ? $"No multi slider is labeled \"{label}\"." : $"{sliders.Count} multi sliders are labeled \"{label}\".");
    });

    /// <summary>The <c>TbMultiSlider</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbMultiSliderDriver MultiSlider(Func<IElement> field) => At<TbMultiSliderDriver>(field);

    /// <summary>The <c>TbAutocomplete</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbAutocompleteDriver Autocomplete(string label) =>
        new(() => Field(label, ".tb-autocomplete input[data-part=input]"), _findAll, _scripts);

    /// <summary>The <c>TbAutocomplete</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbAutocompleteDriver Autocomplete(Func<IElement> field) => At<TbAutocompleteDriver>(field);

    /// <summary>The <c>TbMentionInput</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbMentionInputDriver MentionInput(string label) =>
        new(() => Field(label, ".tb-mention-input__input"), _findAll, _scripts);

    /// <summary>The <c>TbMentionInput</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbMentionInputDriver MentionInput(Func<IElement> field) => At<TbMentionInputDriver>(field);

    /// <summary>The <c>TbCascader</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCascaderDriver Cascader(string label) =>
        new(() => Field(label, ".tb-cascader input[data-part=input]"), _findAll, _scripts);

    /// <summary>The <c>TbCascader</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCascaderDriver Cascader(Func<IElement> field) => At<TbCascaderDriver>(field);

    /// <summary>The <c>TbColorPicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbColorPickerDriver ColorPicker(string label) =>
        new(() => Field(label, ".tb-color-picker input[data-part=input]"));

    /// <summary>The <c>TbColorPicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbColorPickerDriver ColorPicker(Func<IElement> field) => At<TbColorPickerDriver>(field);

    /// <summary>The <c>TbFileUpload</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbFileUploadDriver FileUpload(string label) =>
        new(() => Field(label, "input[type=file][data-part=input]"), _scripts);

    /// <summary>The <c>TbFileUpload</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbFileUploadDriver FileUpload(Func<IElement> field) => At<TbFileUploadDriver>(field);

    /// <summary>The open dialog with this title, or the only open dialog when no title is given: a <c>TbDialog</c> or
    /// <c>TbDrawer</c>, or one from <c>IDialogService</c> such as a confirm. A dialog from the service renders in the
    /// <c>DialogHost</c> that <c>TbRoot</c> holds, so look for it in the markup of the component that renders the
    /// host.</summary>
    public TbDialogDriver Dialog(string? title = null) => new(title, _findAll, _scripts);

    /// <summary>The open <c>TbLightbox</c> with this title, or the only open one when no title is given.</summary>
    public TbLightboxDriver Lightbox(string? title = null) => new(Dialog(title));

    /// <summary>The <c>TbTagInput</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbTagInputDriver TagInput(string label) =>
        new(() => Field(label, "input[data-part=input].tb-tag-input__input"));

    /// <summary>The <c>TbTagInput</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTagInputDriver TagInput(Func<IElement> field) => At<TbTagInputDriver>(field);

    /// <summary>The <c>TbCalendar</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCalendarDriver Calendar(string label) =>
        // On a static page the label names the calendar's date box.
        new(() => Field(label, ".tb-calendar", ".tb-calendar input[data-static]").Closest(".tb-calendar")!);

    /// <summary>The <c>TbCalendar</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCalendarDriver Calendar(Func<IElement> field) => At<TbCalendarDriver>(field);

    /// <summary>The <c>TbSignaturePad</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbSignaturePadDriver SignaturePad(string label) => new(() =>
        _findAll(".tb-signature-pad").Where(pad => pad.QuerySelector(":scope > [data-part=label]") is { } named
            && LabelText(named) == label).ToList() is [var pad]
            ? pad : throw new InvalidOperationException($"No signature pad is labeled \"{label}\"."));

    /// <summary>The <c>TbSignaturePad</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSignaturePadDriver SignaturePad(Func<IElement> field) => At<TbSignaturePadDriver>(field);

    /// <summary>The <c>TbRichTextEditor</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbRichTextEditorDriver RichTextEditor(string label) =>
        new(() => Field(label, "[role=textbox][contenteditable]"), _findAll, _scripts);

    /// <summary>The <c>TbRichTextEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRichTextEditorDriver RichTextEditor(Func<IElement> field) => At<TbRichTextEditorDriver>(field);

    /// <summary>The <c>TbTour</c> on the page; a page shows one tour at a time.</summary>
    public TbTourDriver Tour() => new(() => _findAll(".tb-tour"));

    /// <summary>The <c>TbMarkdownEditor</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbMarkdownEditorDriver MarkdownEditor(string label) =>
        new(() => Field(label, "textarea.tb-markdown-editor__input"));

    /// <summary>The <c>TbMarkdownEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbMarkdownEditorDriver MarkdownEditor(Func<IElement> field) => At<TbMarkdownEditorDriver>(field);

    /// <summary>The <c>TbTimePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbTimePickerDriver TimePicker(string label) => new(() => Field(label, "input[data-part=input]"));

    /// <summary>The <c>TbTimePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTimePickerDriver TimePicker(Func<IElement> field) => At<TbTimePickerDriver>(field);

    /// <summary>The <c>TbDatePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbDatePickerDriver DatePicker(string label) =>
        new(() => Field(label, "input[data-format]", "input[type=date][data-static]:not(.tb-calendar__input)"),
            _scripts);

    /// <summary>The <c>TbDatePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDatePickerDriver DatePicker(Func<IElement> field) => At<TbDatePickerDriver>(field);

    /// <summary>The <c>TbDateTimePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDateTimePickerDriver DateTimePicker(string label) =>
        new(() => Field(label, "[role=group][data-format]:has([data-part=time-input])",
            "input[type=datetime-local][data-static]"), _scripts);

    /// <summary>The <c>TbDateTimePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDateTimePickerDriver DateTimePicker(Func<IElement> field) => At<TbDateTimePickerDriver>(field);

    /// <summary>The <c>TbDateRangePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDateRangePickerDriver DateRangePicker(string label) =>
        new(() => Field(label, "[role=group][data-format]:has([data-part=end-input])"), _scripts);

    /// <summary>The <c>TbDateRangePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDateRangePickerDriver DateRangePicker(Func<IElement> field) => At<TbDateRangePickerDriver>(field);

    /// <summary>The <c>TbPagination</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbPaginationDriver Pagination(string? name = null) => new(() =>
    {
        var navs = _findAll("nav[data-page-count]")
            .Where(nav => name is null || Choices.AriaLabel(nav) == name).ToList();
        return navs.Count == 1 ? navs[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one pagination, found {navs.Count}; name the one to use."
                : $"No pagination is named \"{name}\".");
    });

    /// <summary>The <c>TbBreadcrumbs</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbBreadcrumbsDriver Breadcrumbs(string? name = null) => new(() =>
    {
        var trails = _findAll("nav.tb-breadcrumbs")
            .Where(nav => name is null || Choices.AriaLabel(nav) == name).ToList();
        return trails.Count == 1 ? trails[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one breadcrumb trail, found {trails.Count}; name the one to use."
                : $"No breadcrumb trail is named \"{name}\".");
    }, _scripts);

    /// <summary>The <c>TbStepper</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbStepperDriver Stepper(string? name = null) => new(() =>
    {
        var steppers = _findAll("ol[data-part=stepper]")
            .Where(stepper => name is null || Choices.AriaLabel(stepper) == name).ToList();
        return steppers.Count == 1 ? steppers[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one stepper, found {steppers.Count}; name the one to use."
                : $"No stepper is named \"{name}\".");
    });

    /// <summary>The <c>TbForm</c> with this accessible name, or the only one in the markup when no name is given.
    /// </summary>
    public TbFormDriver Form(string? name = null) => new(() =>
    {
        var forms = _findAll("form.tb-form").Where(form => name is null || name == (Choices.AriaLabel(form)
            ?? (_findAll($"[id='{form.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } heading
                ? Choices.NameOf(heading) : null)))
            .ToList();
        return forms.Count == 1 ? forms[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one form, found {forms.Count}; name the one to use."
                : $"No form is named \"{name}\".");
    });

    /// <summary>The <c>TbAccordionItem</c>, in an accordion or on its own, whose header reads this: its full name, or,
    /// when the header shows a badge, any run of text in its title outside the badge, such as the title beside a
    /// count.</summary>
    public TbAccordionItemDriver AccordionItem(string header) => new(header, _findAll);

    /// <summary>The <c>TbAccordionItem</c> that <paramref name="item"/> finds, given the item or its header's button,
    /// such as one with custom <c>TitleContent</c> and an id: <c>cut.Tb().AccordionItem(() =&gt; cut.Find("#gear"))</c>.
    /// The element is found again each time, as with <see cref="Within"/>.</summary>
    public TbAccordionItemDriver AccordionItem(Func<IElement> item) => new(item, _findAll);

    /// <summary>The <c>TbAlert</c> whose text contains this, ignoring case and treating any run of whitespace as one
    /// space.</summary>
    public TbAlertDriver Alert(string text) => new(() =>
    {
        var alerts = _findAll(".tb-alert").Where(alert => Notices.Collapsed(alert.TextContent)
            .Contains(Notices.Collapsed(text), StringComparison.OrdinalIgnoreCase)).ToList();
        return alerts.Count == 1 ? alerts[0] : throw new InvalidOperationException(alerts.Count == 0
            ? $"No alert shows \"{text}\"." : $"{alerts.Count} alerts show \"{text}\".");
    });

    /// <summary>Every <c>TbAlert</c>'s message, in page order, as <c>Alert(text).Text</c> reads each.</summary>
    public IReadOnlyList<string> Alerts => [.. _findAll(".tb-alert").Select(Notices.Message)];

    /// <summary>The <c>TbBanner</c> with this accessible name (its <c>Title</c>, or its <c>AriaLabel</c> when it has
    /// no title), or the only one in the markup when no name is given.</summary>
    public TbBannerDriver Banner(string? name = null) => new(() => Only(_findAll("section.tb-banner")
        .Where(banner => name is null || (banner.GetAttribute("aria-labelledby") is { } id
            ? (banner.QuerySelector($"[id='{id}']") is { } title ? Choices.NameOf(title) : null)
            : Choices.AriaLabel(banner)) == name)
        .ToList(), "banner", name));

    /// <summary>The <c>TbChat</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbChatDriver Chat(string? name = null) => new(() => Only(_findAll("section.tb-chat")
        .Where(chat => name is null || Choices.AriaLabel(chat) == name).ToList(), "chat", name), _scripts);

    /// <summary>The <c>TbAiPrompt</c> with this <c>Label</c>, or the only one in the markup when no label is given.
    /// </summary>
    public TbAiPromptDriver AiPrompt(string? label = null) => new(() => Only(_findAll("section.tb-ai-prompt")
        .Where(prompt => label is null
            || Choices.NameOf(prompt.QuerySelector(":scope > [data-part=composer] > [data-part=label]")!) == label)
        .ToList(), "AI prompt", label), _scripts);

    /// <summary>The <c>TbChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the markup when no
    /// name is given.</summary>
    public TbChartDriver Chart(string? name = null) => new(() => Only(_findAll("figure.tb-chart")
        .Where(chart => name is null || name == (Choices.AriaLabel(chart)
            ?? (chart.QuerySelector(":scope > [data-part=title]") is { } title ? Choices.NameOf(title) : null)))
            .ToList(), "chart", name), _scripts);

    /// <summary>The <c>TbPieChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the markup when
    /// no name is given.</summary>
    public TbPieChartDriver PieChart(string? name = null) => new(() => Only(_findAll("figure.tb-pie")
        .Where(chart => name is null || name == (Choices.AriaLabel(chart)
            ?? (chart.QuerySelector(":scope > [data-part=title]") is { } title ? Choices.NameOf(title) : null)))
            .ToList(), "pie chart", name),
        _scripts);

    /// <summary>The <c>TbCarousel</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbCarouselDriver Carousel(string? name = null) => new(() => Only(_findAll("section.tb-carousel")
        .Where(carousel => name is null || Choices.AriaLabel(carousel) == name).ToList(), "carousel", name));

    /// <summary>The <c>TbVirtualList</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbVirtualListDriver VirtualList(string? name = null) => new(() =>
    {
        var lists = _findAll(".tb-virtual-list[data-part=feed]")
            .Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is not null
                ? lists.Count == 0 ? $"No virtual list is named \"{name}\"."
                    : $"Expected one virtual list named \"{name}\", found {lists.Count}."
                : lists.Count == 0 ? "No virtual list is in the markup."
                : $"Expected one virtual list, found {lists.Count}; name the one to use.");
    });

    /// <summary>The <c>TbCard</c> with this title. The title of one with <c>NewTab</c> includes the hint, as in
    /// <c>Card("Park map (opens in a new tab)")</c>.</summary>
    public TbCardDriver Card(string title) => new(() =>
    {
        var all = _findAll(".tb-card").Select(card => (Card: card, Title: TbCardDriver.TitleOf(card)))
            .Where(card => card.Title is not null).ToList();
        var cards = all.Where(card => Choices.NameOf(card.Title!) == title).ToList();
        return cards.Count == 1 ? cards[0].Card : throw new InvalidOperationException(cards.Count == 0
            ? $"No card is titled \"{title}\".{Choices.Present("cards", "titled", all.Select(card => Choices.NameOf(card.Title!)))}"
            : $"{cards.Count} cards are titled \"{title}\"; look inside one part of the page with Within.");
    }, _scripts);

    /// <summary>The <c>TbChip</c> whose text is this.</summary>
    public TbChipDriver Chip(string text) => new(() => ChipParts.Find(_findAll(".tb-chip"), text), _scripts);

    /// <summary>The <c>TbChipGroup</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbChipGroupDriver ChipGroup(string? name = null) => new(() => Only(_findAll(".tb-chip-group")
        .Where(group => name is null || Choices.AriaLabel(group) == name).ToList(), "chip group", name),
        _scripts);

    /// <summary>The <c>TbButton</c> or <c>TbIconButton</c> with this accessible name, a button or a link.</summary>
    public TbButtonDriver Button(string name) => new(() =>
    {
        var all = _findAll("button.tb-button, a.tb-button");
        var buttons = all.Where(button => Choices.NameOf(button) == name).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"No button is named \"{name}\".{Choices.Present("buttons", "named", all.Select(Choices.NameOf))}"
                + PopoverTriggerHint(name)
            : Several(buttons.Count, "buttons", name, nameof(Button)));
    }, _scripts);

    /// <summary>The <c>TbButton</c> or <c>TbIconButton</c> that <paramref name="button"/> finds, such as one of
    /// several that share a name, as <c>Button(() =&gt; cut.Find("#edit-2"))</c>, or the only one inside the element it
    /// finds. It's found again each time, as with <see cref="Within"/>.</summary>
    public TbButtonDriver Button(Func<IElement> button) => At<TbButtonDriver>(button);

    // A popover's own Trigger can be a plain button, which Button doesn't find.
    private string PopoverTriggerHint(string name) =>
        _findAll("[data-part=trigger][aria-haspopup=dialog]").Any(trigger => Choices.NameOf(trigger) == name)
            ? $" The popover trigger named \"{name}\" isn't a TbButton; use Popover(\"{name}\") to open it." : "";

    /// <summary>The <c>TbLink</c> with this accessible name, a link or, without an address, a button.</summary>
    public TbLinkDriver Link(string name) => new(() =>
    {
        var all = _findAll("a.tb-link, button.tb-link");
        var links = all.Where(link => Choices.NameOf(link) == name).ToList();
        return links.Count == 1 ? links[0] : throw new InvalidOperationException(links.Count == 0
            ? $"No link is named \"{name}\".{Choices.Present("links", "named", all.Select(Choices.NameOf))}"
            : Several(links.Count, "links", name, nameof(Link)));
    }, _scripts);

    /// <summary>The <c>TbLink</c> that <paramref name="link"/> finds, as for <see cref="Button(Func{IElement})"/>.
    /// </summary>
    public TbLinkDriver Link(Func<IElement> link) => At<TbLinkDriver>(link);

    /// <summary>The <c>TbNavMenu</c> in the navigation landmark with this name, or the only one in the markup when no
    /// name is given. While a <c>TbAppShell</c>'s drawer is open, the menu in the drawer is the one found, and
    /// otherwise the menu beside the page rather than the one in the shell's bar along the bottom.</summary>
    public TbNavMenuDriver NavMenu(string? name = null) => new(() =>
    {
        var menus = _findAll("ul.tb-nav-menu").Where(menu => name is null
            || menu.Closest("nav, [role=navigation]") is { } landmark && name == (Choices.AriaLabel(landmark)
                ?? (_findAll($"[id='{landmark.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } named
                    ? Choices.NameOf(named) : null))).ToList();
        // An app shell's open drawer holds a second copy of its menu, the one a user sees on a narrow window.
        var drawn = menus.Where(menu => menu.Closest("dialog[data-part=dialog]") is not null).ToList();
        menus = drawn.Count == 1 ? drawn : menus;
        // The markup holds the shell's bar along the bottom too, which only a narrow window shows.
        var beside = menus.Where(menu => menu.Closest("[data-part=bottom-navigation]") is null).ToList();
        menus = beside.Count == 1 ? beside : menus;
        return menus.Count == 1 ? menus[0] : throw new InvalidOperationException(name is null
            ? $"Expected one nav menu, found {menus.Count}; name the one to use by its navigation landmark."
            : $"Expected one nav menu in a navigation landmark named \"{name}\", found {menus.Count}.");
    }, _scripts);

    /// <summary>The <c>TbSpeechToText</c> whose button has this <c>Label</c>, such as "Dictate".</summary>
    public TbSpeechToTextDriver SpeechToText(string label) => new(() =>
    {
        var buttons = _findAll(".tb-speech-to-text [data-part=button]")
            .Where(button => Choices.AriaLabel(button) == label).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"No dictation button is labeled \"{label}\"."
            : $"{buttons.Count} dictation buttons are labeled \"{label}\".");
    }, _scripts);

    /// <summary>The <c>TbText</c> whose whole text is this.</summary>
    public TbTextDriver Text(string text) => new(() =>
    {
        var texts = _findAll(".tb-text").Where(element => TbTextDriver.FullTextOf(element) == text).ToList();
        return texts.Count == 1 ? texts[0] : throw new InvalidOperationException(texts.Count == 0
            ? $"No TbText reads \"{text}\"."
            : $"{texts.Count} texts read \"{text}\".");
    }, _scripts);

    /// <summary>The <c>TbSmartPaste</c> whose button has this <c>Label</c>, or the only one when no label is given.
    /// </summary>
    public TbSmartPasteDriver SmartPaste(string? label = null) => new(() => Only(_findAll(".tb-smart-paste")
        .Where(paste => label is null
            || Choices.NameOf(paste.QuerySelector("[data-part=button] [data-part=label]")!) == label)
        .ToList(), "smart paste button", label), _findAll);

    /// <summary>The only <c>TbDescriptionList</c> in the scope, leaving out one inside another's value;
    /// <see cref="Within"/> tells several apart.</summary>
    public TbDescriptionListDriver DescriptionList() => new(() =>
    {
        var lists = _findAll(".tb-description-list");
        return Only([.. lists.Where(list => !lists.Any(outer => outer != list && outer.Contains(list)))],
            "description list", null, takesName: false);
    });

    /// <summary>The <c>TbStatistic</c> with this <c>Label</c>, such as "Revenue".</summary>
    public TbStatisticDriver Statistic(string label) => new(() => Only([.. _findAll(".tb-statistic").Where(statistic =>
        Notices.Collapsed(statistic.QuerySelector(":scope > [data-part=label]")!.TextContent) == label)],
        "statistic", label));

    /// <summary>The <c>TbBadge</c> with this <c>Label</c> while it shows, or on the button or link with this
    /// accessible name whether it shows or not; the only one in the scope when no name is given.</summary>
    public TbBadgeDriver Badge(string? name = null) => new(() => Only([.. _findAll(".tb-badge-host").Where(host =>
        name is null || host.QuerySelector(":scope > [data-part=badge] > .tb-visually-hidden")?.TextContent == name
        || host.QuerySelectorAll("button, a").Any(marked => marked.Closest("[data-part=badge]") is null
            && Choices.NameOf(marked) == name))],
        "badge", name));

    /// <summary>The <c>TbEmptyState</c> with this title, such as "No trails saved yet", or the only one when none is
    /// given.</summary>
    public TbEmptyStateDriver EmptyState(string? title = null) => new(() => Only([.. _findAll(".tb-empty-state")
        .Where(state => title is null
            || Notices.Collapsed(state.QuerySelector(":scope > [data-part=title]")!.TextContent) == title)],
        "empty state", title));

    /// <summary>The only <c>TbRatingDisplay</c> in the scope; <see cref="Within"/> tells several apart.</summary>
    public TbRatingDisplayDriver RatingDisplay() =>
        new(() => Only([.. _findAll(".tb-rating-display")], "rating display", null, takesName: false));

    /// <summary>The <c>TbValidationSummary</c> in the scope, which shows only while its form has messages.</summary>
    public TbValidationSummaryDriver ValidationSummary() => new(() => _findAll(".tb-validation-summary"));

    /// <summary>The <c>TbCopyButton</c> with these words, its <c>Labels.Copy</c>, such as "Copy", or the only one
    /// when none are given.</summary>
    public TbCopyButtonDriver CopyButton(string? label = null) => new(() => Only(_findAll(".tb-copy-button")
        .Where(button => label is null || button.GetAttribute("data-label") == label).ToList(), "copy button", label),
        _scripts);

    /// <summary>The <c>TbAsyncContent</c> with this <c>Label</c>, such as "groups", or the only one when no label is
    /// given.</summary>
    public TbAsyncContentDriver AsyncContent(string? label = null) => new(() => Only(_findAll(".tb-async-content")
        .Where(region => label is null || region.GetAttribute("data-label") == label).ToList(),
        "async content region", label), _scripts);

    /// <summary>The <c>TbErrorBoundary</c> that shows its message, which it does once it has caught an error; the only
    /// one in the scope. <see cref="Within"/> tells several apart.</summary>
    public TbErrorBoundaryDriver ErrorBoundary() =>
        new(() => Only([.. _findAll(".tb-error-boundary")], "error boundary showing its message", null,
            takesName: false));

    /// <summary>The <c>TbInPlaceEditor</c> with this <c>Label</c>.</summary>
    public TbInPlaceEditorDriver InPlaceEditor(string label) => new(() =>
    {
        var editors = _findAll(".tb-in-place-editor").Where(editor =>
            editor.QuerySelector("[data-part=label]") is { } named && Choices.NameOf(named) == label).ToList();
        return editors.Count == 1 ? editors[0] : throw new InvalidOperationException(editors.Count == 0
            ? $"No in-place editor is labeled \"{label}\"."
            : $"{editors.Count} in-place editors are labeled \"{label}\".");
    });

    /// <summary>The page's <c>TbBackToTop</c>.</summary>
    public TbBackToTopDriver BackToTop() => new(() =>
    {
        var buttons = _findAll(".tb-back-to-top").ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? "No back to top button is on the page."
            : $"{buttons.Count} back to top buttons are on the page.");
    });

    /// <summary>The <c>TbInsertDivider</c> whose insert button has this <c>Label</c>.</summary>
    public TbInsertDividerDriver InsertDivider(string label) => new(() =>
    {
        var dividers = _findAll(".tb-insert-divider").Where(divider =>
            Choices.AriaLabel(divider.QuerySelector("[data-part=insert]")) == label).ToList();
        return dividers.Count == 1 ? dividers[0] : throw new InvalidOperationException(dividers.Count == 0
            ? $"No insert divider is labeled \"{label}\"."
            : $"{dividers.Count} insert dividers are labeled \"{label}\".");
    });

    /// <summary>The <c>TbToolbar</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbToolbarDriver Toolbar(string? name = null) => new(() => Only(_findAll(".tb-toolbar[role=toolbar]")
        .Where(toolbar => name is null || Choices.AriaLabel(toolbar) == name).ToList(), "toolbar", name));

    /// <summary>The <c>TbRibbon</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbRibbonDriver Ribbon(string? name = null) => new(() => Only(_findAll(".tb-ribbon")
        .Where(ribbon => name is null
            || Choices.AriaLabel(ribbon.QuerySelector(":scope > .tb-tabs > [role=tablist]")) == name)
        .ToList(), "ribbon", name), _findAll, _scripts);

    // A helper that takes no name, such as DescriptionList(), points at Within to pick one of several.
    private static IElement Only(List<IElement> found, string kind, string? name, bool takesName = true) =>
        found.Count switch
        {
            1 => found[0],
            0 => throw new InvalidOperationException(name is null ? $"No {kind} is in the markup."
                : $"No {kind} is named \"{name}\"."),
            _ => throw new InvalidOperationException(name is not null ? $"{found.Count} {kind}s are named \"{name}\"."
                : takesName ? $"Expected one {kind}, found {found.Count}; name the one to use."
                : $"Expected one {kind}, found {found.Count}; scope it with Within to pick one."),
        };

    /// <summary>The <c>TbTooltip</c> around the button or link with this accessible name.</summary>
    public TbTooltipDriver Tooltip(string trigger) => new(() =>
    {
        var controls = _findAll(".tb-tooltip-anchor button, .tb-tooltip-anchor a[href]")
            .Where(control => Choices.NameOf(control) == trigger).ToList();
        return controls.Count == 1 ? controls[0].Closest(".tb-tooltip-anchor")! : throw new InvalidOperationException(
            controls.Count == 0 ? $"No tooltip's trigger is named \"{trigger}\"."
                : $"{controls.Count} tooltips' triggers are named \"{trigger}\".");
    });

    /// <summary>The <c>TbTooltip</c> around the element <paramref name="trigger"/> finds, such as a chip or an icon
    /// that isn't a button or link: <c>cut.Tb().Tooltip(() =&gt; cut.Find("#permit"))</c>. The element is found again
    /// each time, as with <see cref="Within"/>.</summary>
    public TbTooltipDriver Tooltip(Func<IElement> trigger) => new(() =>
        trigger().ParentElement?.Closest(".tb-tooltip-anchor")
        ?? throw new InvalidOperationException("The element isn't inside a tooltip's anchor."));

    /// <summary>The <c>TbPopconfirm</c> whose trigger has this name.</summary>
    public TbPopconfirmDriver Popconfirm(string trigger) => new(trigger, _findAll);

    /// <summary>The toasts from <c>IToastService</c>, which the rendered <c>TbRoot</c> shows.</summary>
    public TbToastsDriver Toasts => new(_findAll, _scripts);
    /// <summary>The <c>TbPopover</c> whose trigger has this name, or, for a popover without a trigger, whose panel
    /// does.</summary>
    public TbPopoverDriver Popover(string trigger) => new(trigger, _findAll, _scripts);

    /// <summary>The <c>TbMenu</c> whose trigger has this name.</summary>
    public TbMenuDriver Menu(string trigger) => new(trigger, _findAll, _scripts);

    /// <summary>The <c>TbMenu</c> whose trigger <paramref name="trigger"/> finds, or the only one inside the element it
    /// finds, as for <see cref="Button(Func{IElement})"/>. An id given to the menu goes on its trigger.</summary>
    public TbMenuDriver Menu(Func<IElement> trigger) =>
        new(() => ComponentAt(trigger, TbMenuDriver.Triggers), _findAll, _scripts);

    /// <summary>The open <c>TbHotkeysHelp</c>.</summary>
    public TbHotkeysHelpDriver HotkeysHelp() =>
        new(() => Only(_findAll("dialog.tb-hotkeys-help").ToList(), "open hotkeys help", null, takesName: false));

    /// <summary>The <c>TbMenubar</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbMenubarDriver Menubar(string? name = null) => new(() => Only(_findAll("[role=menubar].tb-menubar")
        .Where(bar => name is null || Choices.AriaLabel(bar) == name).ToList(), "menubar", name), _scripts);

    /// <summary>The <c>TbHotkey</c> with these keys, written as its <c>Keys</c> are, such as <c>"Mod+S"</c>, or one of
    /// its alternates.</summary>
    public TbHotkeyDriver Hotkey(string keys) => new(() =>
    {
        // The marker holds the chords as the hotkey reads them, without spaces around a plus sign.
        var chords = string.Join(' ', KeyShortcut.Chords(keys));
        var hotkeys = _findAll("[data-part=hotkey]").Where(hotkey => hotkey.GetAttribute("data-keys") is { } listed
            && (listed == chords || listed.Split(' ').Contains(chords))).ToList();
        return hotkeys.Count == 1 ? hotkeys[0]
            : throw new InvalidOperationException($"Expected one hotkey with the keys \"{keys}\", found "
                + $"{hotkeys.Count}; write the keys as its Keys are, or use Within when several match.");
    });

    /// <summary>The <c>TbContextMenu</c> whose menu has this <c>AriaLabel</c>, or the only one in the markup when no
    /// name is given.</summary>
    public TbContextMenuDriver ContextMenu(string? name = null) => new(() =>
    {
        var targets = _findAll(".tb-context-menu[data-part=target]")
            .Where(target => name is null || Choices.AriaLabel(TbContextMenuDriver.Menu(target)) == name)
            .ToList();
        return targets.Count == 1 ? targets[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one context menu, found {targets.Count}; name the one to use."
                : $"Expected one context menu named \"{name}\", found {targets.Count}.");
    }, _scripts);

    /// <summary>The <c>TbTabs</c> with this accessible name, or the only tabs in the markup when no name is given.
    /// </summary>
    // A name and a function are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    public TbTabsDriver Tabs(string? name = null) => new(() =>
    {
        // With no name, only outer tab lists count, so tabs nested in a panel don't make the lookup ambiguous. A
        // panel outside the scope doesn't count, so the helpers scoped to a panel find the tabs in it.
        var panels = _findAll("[role=tabpanel]");
        var lists = _findAll("[role=tablist]").Where(list => name is null
            ? !panels.Any(panel => panel.Contains(list)) : Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one tab list, found {lists.Count}; name the one to use."
                : lists.Count == 0 ? $"No tab list is named \"{name}\"."
                : Several(lists.Count, "tab lists", name, nameof(Tabs)));
    }, _findAll, _scripts);
#pragma warning restore RS0027

    /// <summary>The <c>TbTabs</c> that <paramref name="tabs"/> finds, by its tab list or the tabs around it, as for
    /// <see cref="Button(Func{IElement})"/>.</summary>
    public TbTabsDriver Tabs(Func<IElement> tabs) =>
        At<TbTabsDriver>(() => OwnPart(tabs(), ".tb-tabs", "[role=tablist]"));

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> with this label, or with this <c>AriaLabel</c>
    /// when it has no label.</summary>
    public TbTreeSelectDriver TreeSelect(string label) =>
        new(() => Field(label, ".tb-tree-select__trigger"), _findAll, _scripts);

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTreeSelectDriver TreeSelect(Func<IElement> field) => At<TbTreeSelectDriver>(field);

    /// <summary>The <c>TbTreeView</c> with this accessible name, or the only tree in the markup when no name is given.
    /// </summary>
    // A name and a function are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    public TbTreeDriver Tree(string? name = null) => new(() =>
    {
        var trees = _findAll(".tb-tree").Where(tree => name is null || Choices.AriaLabel(tree) == name)
            .ToList();
        return trees.Count == 1 ? trees[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one tree, found {trees.Count}; name the one to use."
                : trees.Count == 0 ? $"No tree is named \"{name}\"."
                : Several(trees.Count, "trees", name, nameof(Tree)));
    }, _scripts, _findAll);
#pragma warning restore RS0027

    /// <summary>The <c>TbTreeView</c> that <paramref name="tree"/> finds, as for
    /// <see cref="Button(Func{IElement})"/>.</summary>
    public TbTreeDriver Tree(Func<IElement> tree) => At<TbTreeDriver>(tree);

    /// <summary>The <c>TbDataGrid</c> whose table has this accessible name, or the only grid in the markup when no
    /// name is given.</summary>
    // A name and a function are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    public TbGridDriver Grid(string? name = null) => new(_findAll, () =>
    {
        var tables = _findAll("[data-part=grid] table")
            .Where(table => name is null || Choices.AriaLabel(table) == name).ToList();
        return tables.Count == 1 ? tables[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one data grid, found {tables.Count}; name the one to use."
                : tables.Count == 0 ? $"No data grid is named \"{name}\"."
                : Several(tables.Count, "data grids", name, nameof(Grid)));
    }, _scripts);
#pragma warning restore RS0027

    /// <summary>The <c>TbDataGrid</c> that <paramref name="grid"/> finds, by its table or the grid around it, as for
    /// <see cref="Button(Func{IElement})"/>.</summary>
    public TbGridDriver Grid(Func<IElement> grid) =>
        At<TbGridDriver>(() => OwnPart(grid(), "[data-part=grid]", ".tb-data-grid__table"));

    /// <summary>The <c>TbCommandPalette</c> with this label, or the only one in the markup when no label is given.
    /// </summary>
    public TbCommandPaletteDriver CommandPalette(string? name = null) => new(() =>
    {
        var markers = _findAll("[data-command-palette]")
            .Where(marker => name is null || marker.GetAttribute("data-command-palette") == name).ToList();
        return markers.Count == 1 ? markers[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one command palette, found {markers.Count}; name the one to use."
                : $"No command palette is named \"{name}\".");
    }, _findAll);

    /// <summary>The <c>TbKanban</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbKanbanDriver Kanban(string? name = null) => new(() => Only(_findAll("section.tb-kanban")
        .Where(board => name is null || Choices.AriaLabel(board) == name).ToList(), "Kanban board", name),
        _findAll, _scripts);

    /// <summary>The <c>TbSortable</c> with this label, or the only one in the markup when no label is given.
    /// </summary>
    public TbSortableDriver Sortable(string? name = null) => new(() =>
    {
        var lists = _findAll("[data-part=list][data-sortable]")
            .Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one sortable list, found {lists.Count}; name the one to use."
                : $"No sortable list is named \"{name}\".");
    }, _findAll, _scripts);

    /// <summary>The <c>TbScheduler</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbSchedulerDriver Scheduler(string? name = null) => new(() => Only([.. _findAll("[role=group].tb-scheduler")
        .Where(scheduler => name is null || Choices.AriaLabel(scheduler) == name)], "scheduler", name), _scripts);

    /// <summary>The <c>TbDropZone</c> with this <c>Label</c>, such as "Trash".</summary>
    public TbDropZoneDriver DropZone(string label) => new(() => Only([.. _findAll(".tb-drop-zone")
        .Where(zone => Choices.AriaLabel(zone) == label)], "drop zone", label), _findAll, _scripts);

    // A field's label names its control by for or aria-labelledby; a required field's label ends with an asterisk. A
    // field with no label, such as one editing a grid's cell, is named by its aria-label, or by any one of the
    // elements its own aria-labelledby names, as Playwright's GetByLabel finds it too.
    private IElement Field(string label, params string[] controls)
    {
        // A label for an id names that element, as in a browser, such as a TbLabel's beside its field.
        var all = _findAll("label[data-part=label], label[for]");
        var labels = all.Where(element => LabelText(element) == label).ToList();
        var candidates = _findAll(string.Join(", ", controls));
        var unlabeled = labels.Count > 0 ? [] : candidates.Where(control =>
            Choices.AriaLabel(control) == label || Choices.Labels(control).Contains(label)).ToList();
        if (unlabeled is [var found])
        {
            return found;
        }

        if (labels.Count == 0)
        {
            throw new InvalidOperationException(unlabeled.Count > 1
                ? $"{unlabeled.Count} fields are labeled \"{label}\"."
                : $"No field is labeled \"{label}\"." + Choices.Present("fields", "labeled", all.Select(LabelText)
                    .Concat(candidates.SelectMany(control =>
                        Choices.Labels(control).Prepend(Choices.AriaLabel(control) ?? "")))));
        }

        var named = labels.Select(ControlOf).OfType<IElement>().ToList();
        if (named.Count == 0)
        {
            throw new InvalidOperationException($"The label \"{label}\" names no control a browser labels. A label's "
                + "for names only an input, select, textarea or button; name another control, such as a combobox, "
                + "with aria-labelledby and the label's id.");
        }

        // A slider or checkbox can share the label, so only the fields of the kind asked for count.
        var fields = named.Where(control => controls.Any(control.Matches)).ToList();
        return fields.Count switch
        {
            1 => fields[0],
            0 => throw new InvalidOperationException(labels.Count == 1
                ? $"The field labeled \"{label}\" isn't the kind asked for."
                : $"None of the {labels.Count} fields labeled \"{label}\" is the kind asked for."),
            _ => throw new InvalidOperationException($"{fields.Count} fields are labeled \"{label}\"."),
        };
    }

    internal static string Several(int count, string kind, string name, string helper) => $"{count} {kind} are named "
        + $"\"{name}\"; look inside one part of the page with Within, or give {helper} a function that finds the one "
        + "to use.";

    // The component the function finds, by the selector All uses for its kind, so the parts of others don't count.
    private TDriver At<TDriver>(Func<IElement> find)
    {
        var (selector, create) = Kinds[typeof(TDriver)];
        return (TDriver)create(this, () => ComponentAt(find, selector));
    }

    // The part of a component given by its root, which comes before any part of another nested in it.
    private static IElement OwnPart(IElement element, string root, string part) =>
        element.Matches(root) ? element.QuerySelector(part) ?? element : element;

    // The element itself, such as a field's input found by its id, or the only component of its kind inside it.
    private static IElement ComponentAt(Func<IElement> find, string selector)
    {
        // cut.Find wraps its element, and a wrapper never equals the element the drivers look for.
        var given = find();
        var element = given is IElementWrapper<IElement> wrapper ? wrapper.WrappedElement : given;
        if (element.Matches(selector))
        {
            return element;
        }

        var inside = element.QuerySelectorAll(selector).Where(found => found.Matches(Unowned)).ToList();
        return inside.Count == 1 ? inside[0] : throw new InvalidOperationException(inside.Count == 0
            ? "The element given isn't a component of the kind asked for, and holds none."
            : $"The element given holds {inside.Count} components of the kind asked for.");
    }

    // A checkbox's label holds its input. A label's for names only what a browser labels, not a div with a role.
    private IElement? ControlOf(IElement label) => label.GetAttribute("for") is { Length: > 0 } target
        ? _findAll($"[id='{target}']").FirstOrDefault(element => element.Matches(Labelable))
        : _findAll($"[aria-labelledby~='{label.Id}']").FirstOrDefault() ?? label.QuerySelector("input");

    // A group is named by the text in its legend, not the info button beside it.
    private IElement Group(string label, string selector)
    {
        var groups = _findAll(selector).Where(group =>
            group.QuerySelector(":scope > legend[data-part=label] > span") is { } name && LabelText(name) == label)
            .ToList();
        return groups.Count == 1 ? groups[0] : throw new InvalidOperationException(groups.Count == 0
            ? $"No group is labeled \"{label}\"." : $"{groups.Count} groups are labeled \"{label}\".");
    }

    private const string Labelable = "input:not([type=hidden]), select, textarea, button, meter, output, progress";

    private static string LabelText(IElement label) => Choices.ContentNameOf(label).TrimEnd('*').Trim();
}
