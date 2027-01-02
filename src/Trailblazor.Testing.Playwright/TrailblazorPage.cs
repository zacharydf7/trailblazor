using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>Playwright helpers that find Trailblazor components by role and label, as a user would, so tests keep
/// working when the markup inside a component changes.</summary>
public static class TrailblazorPageExtensions
{
    /// <summary>The Trailblazor helpers for this page.</summary>
    public static TrailblazorPage Tb(this IPage page) => new(page.Locator(":root"));

    /// <summary>The Trailblazor helpers for the components inside what this finds, such as an open dialog or a grid
    /// row, so a label used again elsewhere on the page doesn't get in the way. Dialogs, toasts, announcements and the
    /// lists a field opens are still found anywhere on the page, but only while the scope is on it; once it's gone,
    /// as when a dialog you scoped to has closed, use <c>page.Tb()</c> for them.</summary>
    public static TrailblazorPage Tb(this ILocator scope) => new(scope);

    /// <summary>The Trailblazor helpers for the page in this frame.</summary>
    public static TrailblazorPage Tb(this IFrameLocator frame) => new(frame.Locator(":root"));
}

internal static class Scope
{
    // What a component's aria-controls names, and what lives at the page's root, such as dialogs, toasts and the
    // announcer, can be outside a scope, so they're found in the scope's document.
    public static ILocator Document(ILocator scope) => scope.Locator("xpath=ancestor-or-self::html").First;

    // With no name, any element with the role, so a scope with one component finds it without naming it.
    public static ILocator ByRole(ILocator scope, AriaRole role, string? name) =>
        name is null ? scope.GetByRole(role) : scope.GetByRole(role, new() { Name = name, Exact = true });

    // The nearest element with this class around this one, or itself, as Element.closest finds it.
    public static ILocator Closest(ILocator element, string className) => element.Locator(
        $"xpath=ancestor-or-self::*[contains(concat(' ', normalize-space(@class), ' '), ' {className} ')][1]");

    // A closed popup stays on screen while it fades out, so it counts as open only while the browser has it open.
    public static async Task<bool> IsOpenAsync(ILocator popup) => await popup.IsVisibleAsync()
        && await popup.EvaluateAllAsync<bool>(
            "found => found.some(popup => !popup.closest('[popover]:not(:popover-open)'))");

    // A component's name for a message, or nothing for one found without a name.
    public static string Called(string? name) => name is null ? "" : $" \"{name}\"";

}

/// <summary>The Trailblazor components on a page, or in one part of it.</summary>
public sealed class TrailblazorPage(ILocator scope)
{
    /// <summary>Every component that <typeparamref name="TLocator"/> drives in the scope, in document order:
    /// <c>await page.Tb().AllAsync&lt;TbSelectLocator&gt;()</c>. It works for the fields, toggle groups, buttons,
    /// links, data grids, trees and tabs, and returns an empty list when there are none. Fields, buttons and other
    /// components a component renders for itself, such as a data grid's search box, aren't listed. Like Playwright's
    /// <c>Locator.AllAsync</c>, it doesn't wait: it lists what is on the page as it's called, so wait for the page to
    /// show what you expect first. Each locator finds its component by its place in the list, so a component added or
    /// removed before it shifts which one it finds. Pick from the list by awaiting the locators' reads, such as
    /// <c>LabelAsync</c>, in a loop.</summary>
    /// <exception cref="NotSupportedException"><typeparamref name="TLocator"/> drives another kind of component, which
    /// its own helper finds by name.</exception>
    public async Task<IReadOnlyList<TLocator>> AllAsync<TLocator>()
        where TLocator : class
    {
        var kind = Kinds.Find(typeof(TLocator)) ?? throw new NotSupportedException("AllAsync lists fields, toggle "
            + $"groups, buttons, links, data grids, trees and tabs, not {typeof(TLocator).Name}s; find one by its name "
            + "instead.");
        var found = await Kinds.In(scope, kind).AllAsync();
        return [.. found.Select(element => (TLocator)kind.Create(scope, element))];
    }

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> with this label.</summary>
    public TbSelectLocator Select(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> this finds, inside the scope, such as one in a row of
    /// fields that share their labels, as <c>row.GetByLabel("Size")</c>, or one with an id, as
    /// <c>page.Locator("#size")</c>.</summary>
    public TbSelectLocator Select(ILocator field) => new(scope, field);

    /// <summary>The <c>TbAutocomplete</c> with this label.</summary>
    public TbAutocompleteLocator Autocomplete(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbMentionInput</c> with this label.</summary>
    public TbMentionInputLocator MentionInput(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label))) { FoundBy = (scope, label) };

    /// <summary>The <c>TbMentionInput</c> whose field this finds, inside the scope, such as one with an id, as
    /// <c>page.Locator("#comment")</c>.</summary>
    public TbMentionInputLocator MentionInput(ILocator field) => new(scope, field);

    /// <summary>The <c>TbCascader</c> with this label.</summary>
    public TbCascaderLocator Cascader(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbAutocomplete</c> this finds, inside the scope, such as one in a row of fields that share their
    /// labels, as <c>row.GetByLabel("Town")</c>, or one with an id, as <c>page.Locator("#town")</c>.</summary>
    public TbAutocompleteLocator Autocomplete(ILocator field) => new(scope, field);

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> with this label.</summary>
    public TbListBoxLocator ListBox(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> whose list this finds, inside the scope, such as one
    /// whose label the app draws itself, as <c>page.Locator("#stops")</c>.</summary>
    public TbListBoxLocator ListBox(ILocator list) => new(scope, list);

    /// <summary>The <c>TbTransferList</c> with this label.</summary>
    public TbTransferListLocator TransferList(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbTransferList</c> whose root this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#crew")</c>.</summary>
    public TbTransferListLocator TransferList(ILocator root) => new(scope, root);

    /// <summary>The <c>TbRecurrenceEditor</c> with this label.</summary>
    public TbRecurrenceEditorLocator RecurrenceEditor(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbRecurrenceEditor</c> whose root this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#repeat")</c>.</summary>
    public TbRecurrenceEditorLocator RecurrenceEditor(ILocator root) => new(scope, root);

    /// <summary>The <c>TbColorPicker</c> with this label.</summary>
    public TbColorPickerLocator ColorPicker(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbColorPicker</c> this finds, inside the scope, such as one in a row of fields that share their
    /// labels, as <c>row.GetByLabel("Color")</c>, or one with an id, as <c>page.Locator("#color")</c>.</summary>
    public TbColorPickerLocator ColorPicker(ILocator field) => new(scope, field);

    /// <summary>The <c>TbFileUpload</c> with this label.</summary>
    public TbFileUploadLocator FileUpload(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbFileUpload</c> whose file input this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#maps")</c>.</summary>
    public TbFileUploadLocator FileUpload(ILocator input) => new(scope, input);

    /// <summary>The <c>TbSignaturePad</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbSignaturePadLocator SignaturePad(string label) =>
        new(scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbSignaturePad</c> whose root this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#signed")</c>.</summary>
    public TbSignaturePadLocator SignaturePad(ILocator root) => new(root.And(scope.Locator(".tb-signature-pad")));

    /// <summary>The <c>TbDateRangePicker</c> with this label.</summary>
    public TbDateRangePickerLocator DateRangePicker(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { Name = label, Exact = true })) { FoundBy = (scope, label) };

    /// <summary>The <c>TbDateRangePicker</c> this finds, by its group of boxes or the field around it, inside the
    /// scope, such as one whose label the app draws itself, as <c>page.Locator("#trip")</c>.</summary>
    public TbDateRangePickerLocator DateRangePicker(ILocator group) => new(scope, group);

    /// <summary>The <c>TbForm</c> with this accessible name, or the only one in the scope when no name is given.
    /// </summary>
    public TbFormLocator Form(string? name = null) => new(scope, name);

    /// <summary>The <c>TbAccordion</c> item with this header: its full name, or, when the header shows a badge, any run
    /// of text in its title outside the badge, such as the title beside a count.</summary>
    public TbAccordionItemLocator AccordionItem(string header) =>
        new(scope, scope.GetByRole(AriaRole.Button, new() { Name = header, Exact = true }).Or(scope.Locator(
            "xpath=.//button[contains(concat(' ', normalize-space(@class), ' '), ' tb-accordion__trigger ')]"
            + "[.//*[@data-part='badge']][.//*[contains(concat(' ', normalize-space(@class), ' '), "
            + "' tb-accordion__title ')]//text()"
            + $"[normalize-space()={TbTreeLocator.XPathText(header)}][not(ancestor::*[@data-part='badge'])]]")));


    /// <summary>The <c>TbAccordionItem</c> this finds, by the item or its header's button, inside the scope, such as
    /// one with custom <c>TitleContent</c>, as <c>page.Locator("#gear")</c>.</summary>
    public TbAccordionItemLocator AccordionItem(ILocator item) => new(scope, item);

    /// <summary>The <c>TbTooltip</c> around this trigger.</summary>
    public TbTooltipLocator Tooltip(ILocator trigger) => new(trigger);

    /// <summary>The <c>TbTooltip</c> around the button or link with this accessible name.</summary>
    public TbTooltipLocator Tooltip(string trigger) => new(scope.GetByRole(AriaRole.Button, new() { Name = trigger,
        Exact = true }).Or(scope.GetByRole(AriaRole.Link, new() { Name = trigger, Exact = true }))
        .And(scope.Locator(".tb-tooltip-anchor button, .tb-tooltip-anchor a[href]")));

    /// <summary>The <c>TbSplitter</c> separator with this name, such as "Resize Trails".</summary>
    public TbSplitterLocator Splitter(string separator) => new(scope, separator);

    /// <summary>The <c>TbDockManager</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbDockLocator Dock(string? name = null) => new(scope, name);

    /// <summary>The <c>TbQueryBuilder</c> with this <c>Label</c>, or the only one in the scope when no label is
    /// given.</summary>
    public TbQueryBuilderLocator QueryBuilder(string? label = null) => new(scope, label);

    /// <summary>The <c>TbViewport</c> whose box has this <c>Label</c>, or the only one in the scope when no label is
    /// given.</summary>
    public TbViewportLocator Viewport(string? label = null) => new(scope, label);

    /// <summary>The <c>TbSlider</c> with this label.</summary>
    public TbSliderLocator Slider(string label) =>
        new(scope, scope.GetByRole(AriaRole.Slider, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbSlider</c> whose range input this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#pace")</c>.</summary>
    public TbSliderLocator Slider(ILocator slider) => new(scope, slider);

    /// <summary>The <c>TbRangeSlider</c> with this label.</summary>
    public TbRangeSliderLocator RangeSlider(string label) => new(scope, TbRangeSliderLocator.Named(scope, label))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbRangeSlider</c> whose root this finds, inside the scope, such as one whose label the app draws
    /// itself, as <c>page.Locator("#elevation")</c>.</summary>
    public TbRangeSliderLocator RangeSlider(ILocator slider) => new(scope, slider);

    /// <summary>The <c>TbMultiSlider</c> with this label.</summary>
    public TbMultiSliderLocator MultiSlider(string label) => new(scope, TbMultiSliderLocator.Named(scope, label))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbMultiSlider</c> whose root this finds, inside the scope, such as one whose label the app draws
    /// itself, as <c>page.Locator("#guides")</c>.</summary>
    public TbMultiSliderLocator MultiSlider(ILocator slider) => new(scope, slider);

    /// <summary>The <c>TbTimePicker</c> with this label.</summary>
    public TbTimePickerLocator TimePicker(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbTimePicker</c> whose time box this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#start")</c>.</summary>
    public TbTimePickerLocator TimePicker(ILocator input) => new(scope, input);

    /// <summary>The <c>TbDatePicker</c> with this label.</summary>
    public TbDatePickerLocator DatePicker(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbDatePicker</c> whose date box this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#departure")</c>.</summary>
    public TbDatePickerLocator DatePicker(ILocator input) => new(scope, input);

    /// <summary>The <c>TbDateTimePicker</c> with this label.</summary>
    public TbDateTimePickerLocator DateTimePicker(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) })
            .Or(scope.GetByLabel(FieldLabel.Matching(label)).And(scope.Locator("input[data-static]"))))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbDateTimePicker</c> this finds, by its group of boxes or the field around it, inside the
    /// scope, such as one whose label the app draws itself, as <c>page.Locator("#start")</c>.</summary>
    public TbDateTimePickerLocator DateTimePicker(ILocator field) => new(scope, field);

    /// <summary>The <c>TbCalendar</c> with this label.</summary>
    public TbCalendarLocator Calendar(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbCalendar</c> this finds, by its grid or any other element in it, inside the scope, such as one
    /// whose label the app draws itself, as <c>page.Locator("#hike")</c>.</summary>
    public TbCalendarLocator Calendar(ILocator calendar) => new(scope, calendar);

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> with this label.</summary>
    public TbTreeSelectLocator TreeSelect(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> whose button this finds, inside the scope, such as
    /// one whose label the app draws itself, as <c>page.Locator("#region")</c>.</summary>
    public TbTreeSelectLocator TreeSelect(ILocator field) => new(scope, field);

    /// <summary>The <c>TbTreeView</c> with this accessible name, or the only one in the scope when no name is
    /// given.</summary>
    // A name and a locator are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    // A tree with no rows is a group, so that it can hold its message.
    public TbTreeLocator Tree(string? name = null) =>
        new(scope, Scope.ByRole(scope, AriaRole.Tree, name).Or(Scope.ByRole(scope, AriaRole.Group, name)));
#pragma warning restore RS0027

    /// <summary>The <c>TbTreeView</c> this finds, inside the scope, such as one of several that have no accessible
    /// name or share one, as <c>page.Locator("#places")</c>.</summary>
    public TbTreeLocator Tree(ILocator tree) => new(scope, tree);

    /// <summary>The <c>TbStepper</c> with this accessible name, or the only one in the scope when no name is
    /// given.</summary>
    public TbStepperLocator Stepper(string? name = null) => new(scope, name);

    /// <summary>The <c>TbBreadcrumbs</c> with this accessible name, or the only one in the scope when no name is
    /// given.</summary>
    public TbBreadcrumbsLocator Breadcrumbs(string? name = null) => new(scope, name);

    /// <summary>The <c>TbPagination</c> with this accessible name, or the only one in the scope when no name is
    /// given.</summary>
    public TbPaginationLocator Pagination(string? name = null) => new(scope, name);

    /// <summary>The <c>TbDataGrid</c> whose table has this accessible name, or the only one in the scope when no name
    /// is given.</summary>
    // A name and a locator are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    // With cell navigation the table is a grid to assistive technology, and with child rows a tree grid.
    public TbGridLocator Grid(string? name = null) => new(scope, Scope.ByRole(scope, AriaRole.Table, name)
        .Or(Scope.ByRole(scope, AriaRole.Grid, name)).Or(Scope.ByRole(scope, AriaRole.Treegrid, name)));
#pragma warning restore RS0027

    /// <summary>The <c>TbDataGrid</c> this finds, by its table or the grid around it, inside the scope, such as one of
    /// several that have no accessible name or share one, as <c>page.Locator("#trails")</c>.</summary>
    public TbGridLocator Grid(ILocator grid) => new(scope, grid);

    /// <summary>The <c>TbCommandPalette</c> with this label, or the only one in the scope.</summary>
    public TbCommandPaletteLocator CommandPalette(string? name = null) => new(scope, name);

    /// <summary>The <c>TbHotkey</c> with these keys, written as the hotkey's <c>Keys</c> are, such as
    /// <c>"Mod+S"</c>, or one of its alternates.</summary>
    public TbHotkeyLocator Hotkey(string keys) => new(scope, keys);

    /// <summary>The open <c>TbHotkeysHelp</c>.</summary>
    public TbHotkeysHelpLocator HotkeysHelp() => new(Scope.Document(scope));

    /// <summary>The <c>TbSortable</c> with this label, or the only one in the scope when no label is given.</summary>
    public TbSortableLocator Sortable(string? name = null) => new(scope, name);

    /// <summary>The <c>TbScheduler</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbSchedulerLocator Scheduler(string? name = null) => new(scope, name);

    /// <summary>The <c>TbDropZone</c> with this <c>Label</c>, such as "Trash".</summary>
    public TbDropZoneLocator DropZone(string label) => new(scope, label);

    /// <summary>The <c>TbKanban</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is given.
    /// </summary>
    public TbKanbanLocator Kanban(string? name = null) => new(scope, name);

    /// <summary>The <c>TbAlert</c> whose text contains this, ignoring case and treating any run of whitespace as one
    /// space.</summary>
    public TbAlertLocator Alert(string text) => new(scope, text);

    /// <summary>Every <c>TbAlert</c>'s message, in page order, as <c>Alert(text).TextAsync()</c> reads each.</summary>
    public async Task<IReadOnlyList<string>> AlertsAsync()
    {
        var alerts = new List<string>();
        foreach (var alert in await scope.Locator(".tb-alert").AllAsync())
        {
            alerts.Add(await Notices.MessageAsync(alert));
        }

        return alerts;
    }

    /// <summary>The <c>TbBanner</c> with this accessible name (its <c>Title</c>, or its <c>AriaLabel</c> when it has
    /// no title), or the only one in the scope when no name is given.</summary>
    public TbBannerLocator Banner(string? name = null) => new(scope, name);

    /// <summary>The <c>TbCarousel</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbCarouselLocator Carousel(string? name = null) => new(scope, name);

    /// <summary>The <c>TbChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the scope when no
    /// name is given.</summary>
    public TbChartLocator Chart(string? name = null) => new(scope, name);

    /// <summary>The <c>TbPieChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the scope when
    /// no name is given.</summary>
    public TbPieChartLocator PieChart(string? name = null) => new(scope, name);

    /// <summary>The <c>TbChat</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is given.
    /// </summary>
    public TbChatLocator Chat(string? name = null) => new(scope, name);

    /// <summary>The <c>TbAiPrompt</c> with this <c>Label</c>, or the only one in the scope when no label is given.
    /// </summary>
    public TbAiPromptLocator AiPrompt(string? label = null) => new(scope, label);

    /// <summary>The <c>TbVirtualList</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbVirtualListLocator VirtualList(string? name = null) => new(scope, name);

    /// <summary>The <c>TbCard</c> with this title.</summary>
    public TbCardLocator Card(string title) => new(scope, title);

    /// <summary>The <c>TbChip</c> whose text is this.</summary>
    public TbChipLocator Chip(string text) => new(scope.Locator(".tb-chip"), text);

    /// <summary>The <c>TbChipGroup</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbChipGroupLocator ChipGroup(string? name = null) => new(scope, name);

    /// <summary>The <c>TbPopover</c> whose trigger has this name, or, for a popover without a trigger, whose panel
    /// does.</summary>
    public TbPopoverLocator Popover(string trigger) => new(scope, trigger);

    /// <summary>The <c>TbPopconfirm</c> whose trigger has this name.</summary>
    public TbPopconfirmLocator Popconfirm(string trigger) => new(new TbPopoverLocator(scope, trigger));

    /// <summary>The fields of the <c>TbPropertyGrid</c> with this label, found by their labels as anywhere else:
    /// <c>page.Tb().PropertyGrid("Trail properties").NumberField("Length (km)")</c>. Given a <paramref name="path"/>,
    /// only that property's fields, so a label that repeats in another nested object can be told apart:
    /// <c>PropertyGrid("Trail properties", "Start.City").TextField("City")</c>. A nested object's properties show
    /// once its button is clicked. A <c>Searchable</c> grid's search box is a text field too, named "Search properties"
    /// unless the grid's <c>Labels</c> word it: <c>PropertyGrid("Trail properties").TextField("Search properties")
    /// .EnterAsync("city")</c> searches at once.</summary>
    public TrailblazorPage PropertyGrid(string label, string? path = null)
    {
        var grid = scope.GetByRole(AriaRole.Group, new() { Name = label, Exact = true })
            .And(scope.Locator(".tb-property-grid"));
        return new(path is null ? grid : grid.Locator(
            $"[data-part=property][data-name=\"{path.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]"));
    }

    /// <summary>The <c>TbLink</c> with this name, a link or, without an address, a button.</summary>
    public TbLinkLocator Link(string name) => new(scope, name);

    /// <summary>The <c>TbLink</c> this finds, inside the scope, such as one of several that share a name, as
    /// <c>page.Locator("#route-2")</c>.</summary>
    public TbLinkLocator Link(ILocator link) => new(scope, link);

    /// <summary>The <c>TbMenu</c> whose trigger has this name.</summary>
    public TbMenuLocator Menu(string trigger) =>
        new(scope, scope.GetByRole(AriaRole.Button, new() { Name = trigger, Exact = true }));

    /// <summary>The <c>TbMenu</c> whose trigger this finds, inside the scope, such as one of several whose triggers
    /// share a name, as <c>page.Locator("#actions")</c>.</summary>
    public TbMenuLocator Menu(ILocator trigger) => new(scope, trigger);

    /// <summary>The <c>TbMenubar</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is given.
    /// </summary>
    public TbMenubarLocator Menubar(string? name = null) => new(scope, name);

    /// <summary>The <c>TbContextMenu</c> whose menu has this <c>AriaLabel</c>, or the only one in the scope when no
    /// name is given. It opens on its whole area, or on an element in it picked with <c>On</c>.</summary>
    public TbContextMenuLocator ContextMenu(string? name = null) => TbContextMenuLocator.Named(scope, name);

    /// <summary>The <c>TbButton</c> or <c>TbIconButton</c> with this accessible name, a button or a link.</summary>
    public TbButtonLocator Button(string name) => new(scope, name);

    /// <summary>The <c>TbButton</c> or <c>TbIconButton</c> this finds, inside the scope, such as one of several that
    /// share a name, as <c>page.Locator("#edit-2")</c>.</summary>
    public TbButtonLocator Button(ILocator button) => new(scope, button);

    /// <summary>The <c>TbNavMenu</c> in the navigation landmark with this name, or the only one shown when no name
    /// is given. While a <c>TbAppShell</c>'s drawer is open on a narrow window, the menu in the drawer is the one
    /// shown; otherwise a narrow window shows the menu in the shell's bar along the bottom, if it has one.</summary>
    public TbNavMenuLocator NavMenu(string? name = null) => new(scope, name);

    /// <summary>The <c>TbSpeechToText</c> whose button has this <c>Label</c>, such as "Dictate".</summary>
    public TbSpeechToTextLocator SpeechToText(string label) => new(scope, label);

    /// <summary>The <c>TbText</c> whose whole text is this.</summary>
    public TbTextLocator Text(string text) => new(scope, text);

    /// <summary>The <c>TbSmartPaste</c> whose button has this <c>Label</c>, or the only one in the scope when no
    /// label is given.</summary>
    public TbSmartPasteLocator SmartPaste(string? label = null) => new(scope, label);

    /// <summary>The only <c>TbDescriptionList</c> in the scope, leaving out one inside another's value; scope the page
    /// to tell several apart.</summary>
    public TbDescriptionListLocator DescriptionList() => new(scope);

    /// <summary>The <c>TbStatistic</c> with this <c>Label</c>, such as "Revenue".</summary>
    public TbStatisticLocator Statistic(string label) => new(scope, label);

    /// <summary>The only <c>TbRatingDisplay</c> in the scope; scope the page to tell several apart.</summary>
    public TbRatingDisplayLocator RatingDisplay() => new(scope);

    /// <summary>The <c>TbBadge</c> with this <c>Label</c> while it shows, or on the button or link with this
    /// accessible name whether it shows or not; the only one in the scope when no name is given.</summary>
    public TbBadgeLocator Badge(string? name = null) => new(scope, name);

    /// <summary>The <c>TbEmptyState</c> with this title, such as "No trails saved yet", or the only one when none is
    /// given.</summary>
    public TbEmptyStateLocator EmptyState(string? title = null) => new(scope, title);

    /// <summary>The <c>TbAsyncContent</c> with this <c>Label</c>, such as "groups", or the only one in the scope when
    /// no label is given.</summary>
    public TbAsyncContentLocator AsyncContent(string? label = null) => new(scope, label);

    /// <summary>The only <c>TbErrorBoundary</c> in the scope that shows its message; scope the page to tell several
    /// apart.</summary>
    public TbErrorBoundaryLocator ErrorBoundary() => new(scope);

    /// <summary>The <c>TbCopyButton</c> with these words, its <c>Labels.Copy</c>, such as "Copy", or the only one in
    /// the scope when none are given.</summary>
    public TbCopyButtonLocator CopyButton(string? label = null) => new(scope, label);

    /// <summary>The <c>TbValidationSummary</c> in the scope, which shows only while its form has messages.</summary>
    public TbValidationSummaryLocator ValidationSummary() => new(scope);

    /// <summary>The <c>TbInPlaceEditor</c> with this <c>Label</c>.</summary>
    public TbInPlaceEditorLocator InPlaceEditor(string label) => new(scope, label);

    /// <summary>The page's <c>TbBackToTop</c>.</summary>
    public TbBackToTopLocator BackToTop() => new(scope);

    /// <summary>The <c>TbInsertDivider</c> whose insert button has this <c>Label</c>.</summary>
    public TbInsertDividerLocator InsertDivider(string label) => new(scope, label);

    /// <summary>The <c>TbToolbar</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbToolbarLocator Toolbar(string? name = null) => new(scope, name);

    /// <summary>The <c>TbRibbon</c> with this <c>AriaLabel</c>, or the only one in the scope when no name is
    /// given.</summary>
    public TbRibbonLocator Ribbon(string? name = null) => new(scope, name);

    /// <summary>The dialog or drawer with this title, or the only open one when no title is given.</summary>
    public TbDialogLocator Dialog(string? title = null) => new(Scope.Document(scope), title);

    /// <summary>The open <c>TbLightbox</c> with this title, or the only open one when no title is given.</summary>
    public TbLightboxLocator Lightbox(string? title = null) => new(Scope.Document(scope), title);

    /// <summary>Waits for a <c>data-tb-interactive</c> mark. <c>TbRoot</c> renders one once its dialogs, toasts and
    /// announcements run interactively, which they do once the session that serves the page's interactive components
    /// starts, and a <c>TbInteractiveMark</c> renders one once its part of the page runs interactively. When
    /// interactivity is set page by page, <c>TbRoot</c>'s mark speaks only for the first page: an enhanced navigation
    /// takes it off, and this method passes over it from then on, even when the mark first renders after the
    /// navigation. So after one, wait for the new page to show, then call this to wait for that page's
    /// <c>TbInteractiveMark</c>. With no mark on the page, the wait times out.</summary>
    public Task InteractiveAsync() => VersionHint.WaitAsync(scope.Page, () => Scope.Document(scope)
        .Locator("xpath=.//*[@data-tb-interactive][not(@data-tb-session) or not(ancestor::html[@data-tb-navigated])]")
        .First.WaitForAsync(new() { State = WaitForSelectorState.Attached }));

    /// <summary>Waits until a component on an interactive page takes clicks and keys, for a test that uses Playwright's
    /// own methods on it: <c>await page.Tb().ReadyAsync(page.GetByLabel("Photos"))</c>. The helpers here wait by
    /// themselves. Give it the element that gets <c>data-ready</c>, which the Testing section of the component's page
    /// names; for a component without one, such as a button, wait with <see cref="InteractiveAsync"/>. A trigger with
    /// <c>AttachOnFirstUse</c> gets focus, which starts its script. With an element that never gets the mark, as on a
    /// static page, the wait times out. If an element inside or around it has the mark, the error names it: a data
    /// grid's is on its outer element, <c>page.Tb().Grid("Trails").Element</c>, not on the table.</summary>
    public Task ReadyAsync(ILocator component) => Ready.GivenAsync(component);

    /// <summary>Waits until the page looks as it will stay, for a screenshot. It moves the pointer off the page (by way of
    /// its top left corner when something still shows as hovered half a second later, as can happen in Firefox), then
    /// waits until nothing shows as hovered, the page's web fonts have loaded, nothing is fading out
    /// (<c>data-leaving</c>), no tooltip or hover popover is waiting out its hide delay (<c>data-hiding</c>), no
    /// animation or transition that ends is running, and the page has gone two animation frames without a change (a
    /// script marking its component <c>data-ready</c> counts as one). An animation that repeats forever, such as a
    /// spinner's, keeps running; <see cref="ScreenshotAsync"/> stops it for the shot. A page that doesn't settle within
    /// Playwright's timeout throws a <see cref="TimeoutException"/> that says what it was still waiting for.</summary>
    public Task SettleAsync() => Settle.PageAsync(scope);

    /// <summary>Settles the page, as <see cref="SettleAsync"/> does, then takes a screenshot of what
    /// <paramref name="locator"/> finds and returns it as PNG bytes. Animations are stopped and the caret hidden unless
    /// <paramref name="options"/> say otherwise; use them to save the file, or to mask a part that changes, such as a
    /// clock.</summary>
    public Task<byte[]> ScreenshotAsync(ILocator locator, LocatorScreenshotOptions? options = null) =>
        Settle.ScreenshotAsync(locator, options);

    /// <summary>Moves the app's server clock on by <paramref name="by"/>, firing each timer that comes due on the way,
    /// and returns its new time. The app must call <c>AddTrailblazorTestClock</c> and <c>MapTrailblazorTestClock</c>
    /// from Trailblazor.Testing.Server; pass <paramref name="path"/> when it maps the clock elsewhere. The request
    /// goes to the page's address, so open the app first. It returns once the timers have fired on the server, before
    /// the page shows what they changed, so check the page with <c>Expect</c>, which waits for it.</summary>
    /// <exception cref="InvalidOperationException">The page has no app open, or the app doesn't answer at
    /// <paramref name="path"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="by"/> is negative.</exception>
    public Task<DateTimeOffset> AdvanceTimeAsync(TimeSpan by, string path = ServerClock.Path)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);
        return ServerClock.PostAsync(scope.Page, path, "advance", "by",
            by.ToString("c", CultureInfo.InvariantCulture));
    }

    /// <summary>Sets the date and time on the app's server clock, as changing the system's clock does, and returns it.
    /// Timers keep the time they have left, so a component that shows the time keeps its text until its next timer
    /// fires; follow with <see cref="AdvanceTimeAsync"/> to fire it. The app maps the clock as for
    /// <see cref="AdvanceTimeAsync"/>.</summary>
    /// <exception cref="InvalidOperationException">The page has no app open, or the app doesn't answer at
    /// <paramref name="path"/>.</exception>
    public Task<DateTimeOffset> SetTimeAsync(DateTimeOffset to, string path = ServerClock.Path) =>
        ServerClock.PostAsync(scope.Page, path, "set", "to", to.ToString("O", CultureInfo.InvariantCulture));

    /// <summary>The <c>TbTabs</c> with this accessible name, or the only one in the scope when no name is
    /// given.</summary>
    // A name and a locator are never confused, and the name stays optional as on the other helpers.
#pragma warning disable RS0027
    // With no name, only visible tab lists count, so tabs nested in a hidden panel don't make the lookup ambiguous.
    public TbTabsLocator Tabs(string? name = null) => new(scope, Scope.ByRole(scope, AriaRole.Tablist, name));
#pragma warning restore RS0027

    /// <summary>The <c>TbTabs</c> this finds, by its tab list or the tabs around it, inside the scope, such as one of
    /// several that have no accessible name or share one, as <c>page.Locator("#views")</c>.</summary>
    public TbTabsLocator Tabs(ILocator tabs) => new(scope, tabs);

    /// <summary>The toasts on the page.</summary>
    public TbToastsLocator Toasts => new(Scope.Document(scope));

    /// <summary>What the page's components say to screen readers.</summary>
    public TbAnnouncementsLocator Announcements => new(Scope.Document(scope));

    /// <summary>What the page copied and saved, and how the user answers its save dialog and eyedropper, while
    /// <see cref="FakeBrowser.UseFakeBrowserAsync"/> stands in for the browser.</summary>
    public TbBrowserLocator Browser => new(Scope.Document(scope));

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> with this label.</summary>
    public TbTextFieldLocator TextField(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> this finds, inside the scope, such as one in a row of
    /// fields that share their labels, as <c>row.GetByLabel("Name")</c>, or one with an id, as
    /// <c>page.Locator("#name")</c>.</summary>
    public TbTextFieldLocator TextField(ILocator field) => new(scope, field);

    /// <summary>The <c>TbCheckbox</c> with this label.</summary>
    public TbCheckboxLocator Checkbox(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label)), isSwitch: false) { FoundBy = (scope, label) };

    /// <summary>The <c>TbCheckbox</c> whose box this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#terms")</c>.</summary>
    public TbCheckboxLocator Checkbox(ILocator box) => new(scope, box, isSwitch: false);

    /// <summary>The <c>TbSwitch</c> with this label.</summary>
    public TbCheckboxLocator Switch(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label)), isSwitch: true) { FoundBy = (scope, label) };

    /// <summary>The <c>TbSwitch</c> whose switch this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#alerts")</c>.</summary>
    public TbCheckboxLocator Switch(ILocator box) => new(scope, box, isSwitch: true);

    /// <summary>The <c>TbCheckboxGroup</c> with this label.</summary>
    public TbCheckboxGroupLocator CheckboxGroup(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbCheckboxGroup</c> whose group this finds, inside the scope, such as one whose label the app
    /// draws itself, as <c>page.Locator("#gear")</c>.</summary>
    public TbCheckboxGroupLocator CheckboxGroup(ILocator group) => new(scope, group);

    /// <summary>The <c>TbRadioGroup</c> with this label.</summary>
    public TbRadioGroupLocator RadioGroup(string label) =>
        new(scope, scope.GetByRole(AriaRole.Radiogroup, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbRadioGroup</c> whose group this finds, inside the scope, such as one whose label the app draws
    /// itself, as <c>page.Locator("#route")</c>.</summary>
    public TbRadioGroupLocator RadioGroup(ILocator group) => new(scope, group);

    /// <summary>The <c>TbRating</c> with this label.</summary>
    public TbRatingLocator Rating(string label) =>
        new(scope, scope.GetByRole(AriaRole.Radiogroup, new() { NameRegex = FieldLabel.Matching(label) }))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbRating</c> whose group this finds, inside the scope, such as one whose label the app draws
    /// itself, as <c>page.Locator("#effort")</c>.</summary>
    public TbRatingLocator Rating(ILocator rating) => new(scope, rating);

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> with this label, or with this
    /// <c>AriaLabel</c> when it has no label.</summary>
    public TbToggleGroupLocator ToggleGroup(string label) =>
        new(scope, scope.GetByRole(AriaRole.Group, new() { Name = label, Exact = true })) { FoundBy = (scope, label) };

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> this finds, by its group or the field around it,
    /// inside the scope, such as one whose label the app draws itself, as <c>page.Locator("#view")</c>.</summary>
    public TbToggleGroupLocator ToggleGroup(ILocator group) => new(scope, group);

    /// <summary>The <c>TbList</c> with this <c>aria-label</c>, or the only one in the scope when no name is given.
    /// </summary>
    public TbListLocator List(string? name = null) => new(scope, name);

    /// <summary>The <c>TbOverlay</c> with this <c>aria-label</c>, or the only one open when no name is given. A closed
    /// overlay renders nothing, so it is found only while open.</summary>
    public TbOverlayLocator Overlay(string? name = null) => new(scope, name);

    /// <summary>The <c>TbNumberField</c> with this label.</summary>
    public TbNumberFieldLocator NumberField(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbNumberField</c> this finds, inside the scope, such as one in a row of fields that share their
    /// labels, as <c>row.GetByLabel("Count")</c>, or one with an id, as <c>page.Locator("#count")</c>.</summary>
    public TbNumberFieldLocator NumberField(ILocator field) => new(scope, field);

    /// <summary>The <c>TbDurationField</c> with this label.</summary>
    public TbDurationFieldLocator DurationField(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label))) { FoundBy = (scope, label) };

    /// <summary>The <c>TbDurationField</c> this finds, inside the scope, such as one in a timesheet's row of fields
    /// that share their labels, as <c>row.GetByLabel("Hours")</c>, or one with an id, as
    /// <c>page.Locator("#worked")</c>.</summary>
    public TbDurationFieldLocator DurationField(ILocator field) => new(scope, field);

    /// <summary>The <c>TbTagInput</c> with this label.</summary>
    public TbTagInputLocator TagInput(string label) => new(scope, scope.GetByLabel(FieldLabel.Matching(label)))
        { FoundBy = (scope, label) };

    /// <summary>The <c>TbTagInput</c> whose input this finds, inside the scope, such as one whose label the app draws
    /// itself, as <c>page.Locator("#tags")</c>.</summary>
    public TbTagInputLocator TagInput(ILocator input) => new(scope, input);

    /// <summary>The <c>TbRichTextEditor</c> with this label.</summary>
    public TbRichTextEditorLocator RichTextEditor(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label))) { FoundBy = (scope, label) };

    /// <summary>The <c>TbRichTextEditor</c> whose editing area this finds, inside the scope, such as one whose label
    /// the app draws itself, as <c>page.Locator("#notes")</c>.</summary>
    public TbRichTextEditorLocator RichTextEditor(ILocator input) => new(scope, input);

    /// <summary>The <c>TbTour</c> on the page; a page shows one tour at a time.</summary>
    public TbTourLocator Tour() => new(Scope.Document(scope));

    /// <summary>The <c>TbMarkdownEditor</c> with this label.</summary>
    public TbMarkdownEditorLocator MarkdownEditor(string label) =>
        new(scope, scope.GetByLabel(FieldLabel.Matching(label))) { FoundBy = (scope, label) };

    /// <summary>The <c>TbMarkdownEditor</c> whose text area this finds, inside the scope, such as one whose label the
    /// app draws itself, as <c>page.Locator("#notes")</c>.</summary>
    public TbMarkdownEditorLocator MarkdownEditor(ILocator input) => new(scope, input);
}

/// <summary>A <c>TbPopover</c>, found by its trigger's name, or by its panel's name when it has no trigger.</summary>
public sealed class TbPopoverLocator(ILocator scope, string trigger)
{
    private ILocator Trigger => scope.GetByRole(AriaRole.Button, new() { Name = trigger, Exact = true });

    // A popover without a trigger, such as one opened beside an anchor, goes by its panel's name: a panel whose id no
    // control in its popover names.
    private ILocator PanelWithoutTrigger => scope
        .Locator("xpath=//*[contains(concat(' ', @class, ' '), ' tb-popover ')]/*[@data-part='panel']"
            + "[not(@id = ..//@aria-controls)]")
        .And(scope.GetByRole(AriaRole.Dialog, new() { Name = trigger, Exact = true, IncludeHidden = true }));

    /// <summary>The popover, around its trigger and panel.</summary>
    public ILocator Element => Scope.Closest(Trigger, "tb-popover").Or(PanelWithoutTrigger.Locator("xpath=.."));

    /// <summary>Opens the popover, if it isn't open, waits for the app's <c>OpenChanged</c> to finish, and returns its
    /// panel. On a statically rendered page it opens natively, without the script. A popover without a trigger throws,
    /// since the app opens it.</summary>
    public async Task<ILocator> OpenAsync()
    {
        if (!await HasTriggerAsync())
        {
            throw new InvalidOperationException(
                $"The popover \"{trigger}\" has no trigger, so open it as the app does, then read its Panel.");
        }

        var panel = await ReadyPanelAsync();
        await Commit.ToggledAsync(Element, async () =>
        {
            if (await Scope.IsOpenAsync(panel))
            {
                return false;
            }

            await Trigger.ClickAsync();
            return true;
        });
        await Assertions.Expect(panel).ToBeVisibleAsync();
        await SettledAsync(open: true);
        return panel;
    }

    /// <summary>Closes the popover with Escape, as a keyboard user would, if it is open, and waits for the app's
    /// <c>OpenChanged</c> to finish.</summary>
    public async Task CloseAsync()
    {
        var panel = await ReadyPanelAsync();
        if (await Scope.IsOpenAsync(panel))
        {
            await Commit.ToggledAsync(Element, async () =>
            {
                await scope.Page.Keyboard.PressAsync("Escape");
                return true;
            });
            await Assertions.Expect(panel).ToBeHiddenAsync();
            await SettledAsync(open: false);
        }
    }

    // Waits until the panel has closed by itself, as a popconfirm's does once it's answered. The answer may remove the
    // trigger, as a delete in a list does, so a trigger that's gone counts as closed.
    internal async Task ClosedAsync(ILocator panel)
    {
        await Assertions.Expect(panel).ToBeHiddenAsync();
        await Assertions.Expect(Trigger.And(scope.Locator("[aria-expanded=true]"))).ToHaveCountAsync(0);
    }

    // A browser can show or hide the panel before its toggle handler moves focus and sets aria-expanded, so that is
    // waited for.
    private async Task SettledAsync(bool open)
    {
        if (await HasTriggerAsync() && await Trigger.GetAttributeAsync("data-static") is null)
        {
            await Assertions.Expect(Trigger).ToHaveAttributeAsync("aria-expanded", open ? "true" : "false");
        }
    }

    // Found from the trigger each time, since a prerendered popover's panel is replaced, with a new id, once the page is
    // interactive.
    /// <summary>The popover's panel, open or not, to read what it holds without opening it, as with
    /// <c>Expect(Panel).ToContainTextAsync(...)</c>. The panel is on the page while closed, so text assertions see it;
    /// visibility assertions see what a user does.</summary>
    public ILocator Panel => Trigger.Locator(
        "xpath=ancestor::*[contains(concat(' ', @class, ' '), ' tb-popover ')][1]/*[@data-part='panel']")
        .Or(PanelWithoutTrigger);

    // Focus and hover work once the popover's script has attached, and a static page has no script to wait for. A
    // popover without a trigger is open only once its script has opened it.
    private async Task<ILocator> ReadyPanelAsync()
    {
        if (await HasTriggerAsync() && await Trigger.GetAttributeAsync("data-static") is null)
        {
            await Ready.StartedAsync(Trigger);
        }

        return Panel;
    }

    // Waits for the trigger, or for the panel of a popover without one, so a page still rendering isn't taken for one
    // without a trigger.
    private async Task<bool> HasTriggerAsync()
    {
        await Trigger.Or(PanelWithoutTrigger).First.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return await Trigger.CountAsync() > 0;
    }
}

/// <summary>A <c>TbPopconfirm</c>, found by its trigger's name.</summary>
public sealed class TbPopconfirmLocator
{
    private readonly TbPopoverLocator _popover;

    internal TbPopconfirmLocator(TbPopoverLocator popover) => _popover = popover;

    /// <summary>The popconfirm, around its trigger and panel.</summary>
    public ILocator Element => _popover.Element;

    /// <summary>Opens the confirmation, presses its confirm button and waits until it has closed, which it does once
    /// the app's <c>OnConfirm</c> has run.</summary>
    public Task ConfirmAsync() => PressAsync("confirm");

    /// <summary>Opens the confirmation, presses its cancel button and waits until it has closed and the app's
    /// <c>OnCancel</c> has run.</summary>
    public Task CancelAsync() => PressAsync("cancel");

    private async Task PressAsync(string part)
    {
        var panel = await _popover.OpenAsync();
        // The panel closes before the app's OnCancel runs, so the wait follows the button's count instead.
        await Commit.ClickedAsync(panel.Locator($"[data-part={part}]"));
        await _popover.ClosedAsync(panel);
    }
}

/// <summary>What every field's locator reads: the messages the field shows and whether it's marked invalid.</summary>
public abstract class TbFieldLocator
{
    // The messages that describe the control, or each part inside it that users act on, such as a date range's boxes.
    private const string Messages = """
        control => {
            const described = control.hasAttribute('aria-describedby') ? [control]
                : [...control.querySelectorAll('[aria-describedby]')];
            const ids = new Set(described.flatMap(element => element.getAttribute('aria-describedby').split(/\s+/)));
            return [...document.querySelectorAll('[data-part=error] > [data-part=message]')]
                .filter(message => ids.has(message.id) || ids.has(message.parentElement.id))
                .map(message => message.textContent.trim());
        }
        """;

    // Whether the control, or a part of it such as a date range's end, is marked invalid.
    private const string Marked =
        "control => control.matches('[aria-invalid=true]') || !!control.querySelector('[aria-invalid=true]')";

    // Blurs whatever has focus inside the field, as tabbing away would; focus elsewhere is left alone. A grid's editor
    // or row has a root of its own, which isn't the field's.
    private const string Leave = """
        control => {
            const field = control.closest('[data-tb-focus-root=field], [data-tb-leave]') ?? control;
            if (field.contains(document.activeElement)) {
                document.activeElement.blur();
            }
        }
        """;

    // Whether the field is turned off, read-only and required, as its root says, whatever parts it has.
    private const string States = """
        control => {
            const root = control.closest('[data-commits]');
            return ['data-disabled', 'data-readonly', 'data-required'].map(state => root.hasAttribute(state));
        }
        """;

    private protected TbFieldLocator()
    {
    }

    private protected abstract ILocator Control { get; }

    // The scope and label a helper found the field by, so a label no field has fails after a short wait.
    internal (ILocator Scope, string Label)? FoundBy { get; init; }

    /// <summary>The field's root, around its label, control and messages.</summary>
    public ILocator Element => Control.Locator("xpath=ancestor-or-self::*[@data-commits][1]");

    /// <summary>The field's label, as its helper finds it: the label's text without a required field's asterisk, or
    /// the field's <c>AriaLabel</c> when it shows no label.</summary>
    public Task<string> LabelAsync() => OnceFoundAsync(() => Control.EvaluateAsync<string>(Lookup.Label));

    /// <summary>Whether the field is turned off, by its own <c>Disabled</c> or its form's. A prerendered field is
    /// replaced once the page is interactive, so this waits for that.</summary>
    public async Task<bool> IsDisabledAsync() => (await StatesAsync())[0];

    /// <summary>Whether the field is read-only, by its own <c>ReadOnly</c> or its form's. A prerendered field is
    /// replaced once the page is interactive, so this waits for that.</summary>
    public async Task<bool> IsReadOnlyAsync() => (await StatesAsync())[1];

    /// <summary>Whether the field is required, by its <c>Required</c> or a <c>[Required]</c> on its model property that
    /// rejects an empty value. A prerendered field is replaced once the page is interactive, so this waits for that.
    /// </summary>
    public async Task<bool> IsRequiredAsync() => (await StatesAsync())[2];

    private async Task<bool[]> StatesAsync()
    {
        await FoundAsync();
        await SettleAsync();
        return await Control.EvaluateAsync<bool[]>(States);
    }

    // A prerendered field is replaced by the interactive one, whose state may differ.
    private protected virtual Task SettleAsync() =>
        Assertions.Expect(Control).Not.ToHaveAttributeAsync("data-prerender", "");

    /// <summary>The field's first error message, such as "Name is required.", or null when it shows none.</summary>
    public async Task<string?> ErrorAsync() => (await ErrorsAsync()).FirstOrDefault();

    /// <summary>The error messages the field shows, in order.</summary>
    public async Task<IReadOnlyList<string>> ErrorsAsync() =>
        await OnceFoundAsync(() => Control.EvaluateAsync<string[]>(Messages));

    /// <summary>Whether the field's control, or a part of it such as a date range's end, is marked invalid through
    /// <c>aria-invalid</c>, which screen readers announce.</summary>
    public Task<bool> IsInvalidAsync() => OnceFoundAsync(() => Control.EvaluateAsync<bool>(Marked));

    /// <summary>Moves focus out of the field, as tabbing away does, which raises its <c>OnBlur</c>, checks the field where
    /// <c>ValidateOn</c> is <c>Blur</c>, and commits what was typed in an editor that commits on leaving, such as a
    /// markdown editor or a mention input. Does nothing when focus isn't in the field, since a user who isn't in a field
    /// can't leave it. Wait for what the app does next with <c>Expect</c>.</summary>
    public Task LeaveAsync() => OnceFoundAsync(() => Control.EvaluateAsync(Leave));

    // When the field was found by its label, waits a short while for it, then fails, listing the labels of the fields
    // of its kind that are there, so a misspelled label doesn't cost the action's whole timeout.
    private protected Task FoundAsync()
    {
        if (FoundBy is not { } found)
        {
            return Task.CompletedTask;
        }

        var kind = Kinds.Find(GetType()) ?? throw new InvalidOperationException(
            $"{GetType().Name} is missing from the testing kit's kinds of field, so it can't list the labels there.");
        // It lists every field of the kind that this helper can find, those a component renders for itself included.
        return Lookup.LabeledAsync(Control, found.Scope.Locator(kind.Selector), kind.Noun!, kind.Nouns!,
            found.Label);
    }

    private protected async Task<T> OnceFoundAsync<T>(Func<Task<T>> read)
    {
        await FoundAsync();
        return await read();
    }

    private protected async Task OnceFoundAsync(Func<Task> act)
    {
        await FoundAsync();
        await act();
    }
}

/// <summary>A <c>TbSelect</c> or <c>TbMultiSelect</c>, found by its label or a locator.</summary>
public sealed class TbSelectLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    /// <summary>Chooses the options with these names: the one option of a select, or each one not yet chosen in a
    /// multiple select, keeping what is already chosen. It waits until the app has each option, and until the app's
    /// <c>OpenChanged</c> has finished for each open and close of the list. A multiple select's list that was open
    /// before the call stays open; otherwise the list is closed once they're chosen. A statically rendered select is
    /// a native one, and is chosen the native way; one still prerendering is waited for. A disabled or read-only
    /// select throws, and so do a disabled option and a name it doesn't have, listing the options it does have; in a
    /// list long enough to show only those in view, a missing name times out instead.</summary>
    public async Task ChooseAsync(params string[] options)
    {
        ArgumentOutOfRangeException.ThrowIfZero(options.Length, nameof(options));
        await FoundAsync();
        if (await NativeSelect.TryChooseAsync(Control, options, "select"))
        {
            return;
        }

        await SetChosenAsync(options, choose: true);
    }

    /// <summary>Unchooses the options with these names in a multiple select, as clicking them again does, leaving the
    /// others chosen. It opens the list as <see cref="OpenAsync"/> does, and closes it as <see cref="CloseAsync"/>
    /// does unless it was open before the call, so the app's <c>OpenChanged</c> has finished. A select that takes one
    /// option throws; clear it with <see cref="ClearAsync"/>. On a static page this throws too, since a native select
    /// posts with its form. A disabled or read-only select throws as well, and so does a disabled option.</summary>
    public async Task UnchooseAsync(params string[] options)
    {
        ArgumentOutOfRangeException.ThrowIfZero(options.Length, nameof(options));
        await FoundAsync();
        await NativeSelect.ThrowIfStaticAsync(Control);
        await SetChosenAsync(options, choose: false);
    }

    /// <summary>Clears the select with its clear button, as a user does, and waits until nothing is chosen. A select
    /// that isn't <c>Clearable</c>, or has nothing chosen, shows no clear button, so this throws, as it does on a
    /// static page.</summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        var control = Control;
        await NativeSelect.ThrowIfStaticAsync(control);
        await Ready.StartedAsync(control);
        var clear = control.Locator("xpath=ancestor::*[@data-part='control'][1]").Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException(
                "The select shows no clear button; make it Clearable, and choose an option first.");
        }

        await Commit.WaitAsync(control, async () =>
        {
            await clear.ClickAsync();
            return true;
        });
        await Assertions.Expect(control.Locator("[data-part=value], [data-part=chip]")).ToHaveCountAsync(0);
    }

    /// <summary>The name of the select's value, as a screen reader hears it, or null while it shows its placeholder. A
    /// multiple select's chosen options are joined with ", ", ending with the count of those <c>MaxShown</c> leaves
    /// out.</summary>
    public async Task<string?> TextAsync()
    {
        await FoundAsync();
        var shown = await Control.EvaluateAsync<string[]>(Choices.ShownNames);
        return shown.Length > 0 ? string.Join(", ", shown) : null;
    }

    /// <summary>The options' names, in order, leaving out a static select's placeholder, the extra option it adds to
    /// keep a value that matches no option, and the message an empty list shows. An option with content of its own is
    /// named by its <c>Text</c>. After <see cref="SearchAsync"/>, it leaves out the options the box hides. A list of
    /// more than 100 options shows only those in view, so for one that long this throws.</summary>
    public async Task<IReadOnlyList<string>> OptionsAsync() =>
        await (await ListAsync()).EvaluateAsync<string[]>(Choices.OptionNames);

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name, or if the list has more than 100 options, since it then shows only those
    /// in view.</summary>
    public async Task<OptionInfo> OptionAsync(string name) => await Choices.DescribeAsync(await ListAsync(), name);

    /// <summary>Whether the select's list is open. One still fading out after it closed isn't.</summary>
    public async Task<bool> IsOpenAsync()
    {
        await FoundAsync();
        return await Scope.IsOpenAsync(await ListboxAsync(Control));
    }

    /// <summary>Types the text in the box above the list, opening the list first as <see cref="OpenAsync"/> does, so
    /// the app's <c>OpenChanged</c> has finished, and waits for the options: the results of a <c>TbMultiSelect</c>'s
    /// <c>Search</c>, or with <c>NewItem</c> the option that adds the text. On a <c>Filterable</c> select the box
    /// narrows the options in the browser. Choose one of them next with <see cref="ChooseAsync"/>, which keeps the list
    /// as it is. A statically rendered select, and one with no box, throw.</summary>
    public async Task SearchAsync(string text)
    {
        await FoundAsync();
        await NativeSelect.ThrowIfStaticAsync(Control, "type in its box");
        await OpenAsync();
        var control = Control;
        var filter = Scope.Document(scope).Locator($"[id='{await control.GetAttributeAsync("aria-controls")}']")
            .Locator("[data-part=filter]");
        if (await filter.CountAsync() == 0)
        {
            throw new InvalidOperationException("This select has no box to type in; give it Filterable, or a Search or "
                + "NewItem on a multiple select.");
        }

        var listbox = await ListboxAsync(control);
        await filter.FillAsync(text);
        // A search's results, and the offer to add, come from the server, which marks the text they answer.
        if (await listbox.GetAttributeAsync("data-search") is not null
            || await listbox.GetAttributeAsync("data-results-for") is not null)
        {
            await Assertions.Expect(listbox).ToHaveAttributeAsync("data-results-for", text);
            await Assertions.Expect(listbox).Not.ToHaveAttributeAsync("aria-busy", "true");
        }
    }

    /// <summary>Types the text in the box above a <c>TbMultiSelect</c>'s list, as <see cref="SearchAsync"/> does,
    /// chooses the option that adds it as a new value through the select's <c>NewItem</c>, waits until the app has
    /// it, and closes the list as <see cref="CloseAsync"/> does, so the app's <c>OpenChanged</c> has finished. It
    /// throws when the list offers no such option, as when the select has no <c>NewItem</c> or an option already has
    /// that text, and when the option is disabled, as at <c>MaxSelected</c>.</summary>
    public async Task AddAsync(string text)
    {
        await SearchAsync(text);
        var control = Control;
        var add = (await ListboxAsync(control)).Locator("[data-part=add]");
        if (await add.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The list offers no option to add \"{text}\": give the select a "
                + "NewItem, and check that no option has that text already.");
        }

        if (await add.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The option that adds \"{text}\" is disabled.");
        }

        await Commit.WaitAsync(control, async () =>
        {
            await add.ClickAsync();
            return true;
        });
        await CloseAsync();
    }

    /// <summary>Opens the select's list, as pressing Down on it does, and waits until it shows and the app's
    /// <c>OpenChanged</c> has finished. A statically rendered, disabled or read-only select throws, since its list
    /// can't open.</summary>
    public async Task OpenAsync()
    {
        await FoundAsync();
        var control = Control;
        await NativeSelect.ThrowIfStaticAsync(control, "open its list");
        // The keys work once the select's script has attached.
        await Ready.StartedAsync(control);
        if (await control.EvaluateAsync<bool>(Choices.Disabled)
            || await control.GetAttributeAsync("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This select is disabled or read-only, so its list can't open.");
        }

        var listbox = await ListboxAsync(control);
        // The keyboard opens the list, since a click could land on a chip's remove button.
        await Commit.ToggledAsync(control, async () =>
        {
            if (await Scope.IsOpenAsync(listbox))
            {
                return false;
            }

            await control.FocusAsync();
            await control.PressAsync("ArrowDown");
            return true;
        });
        await Assertions.Expect(listbox).ToBeVisibleAsync();
    }

    /// <summary>Closes the select's list, as pressing Escape does, and waits until it's hidden and the app's
    /// <c>OpenChanged</c> has finished. A closed list is left as it is.</summary>
    public async Task CloseAsync()
    {
        await FoundAsync();
        var control = Control;
        var listbox = await ListboxAsync(control);
        await Commit.ToggledAsync(control, async () =>
        {
            if (!await Scope.IsOpenAsync(listbox))
            {
                return false;
            }

            // Focus may be in a filterable select's filter box, which closes the list on Escape too.
            await scope.Page.Keyboard.PressAsync("Escape");
            return true;
        });
        await Assertions.Expect(listbox).ToBeHiddenAsync();
    }

    /// <summary>The names of the selected options, in order. A list of more than 100 options shows only those in
    /// view, so for one that long this throws; read <see cref="TextAsync"/> instead. It leaves out a chosen value that
    /// no option has and, with a <c>Search</c>, those not in the current results; <see cref="TextAsync"/> names
    /// them.</summary>
    public async Task<IReadOnlyList<string>> SelectedAsync()
    {
        var list = await ListAsync();
        return await list.EvaluateAsync<bool>("list => list.localName === 'select'")
            ? await list.Locator(NativeSelect.Chosen).AllInnerTextsAsync()
            : await list.EvaluateAsync<string[]>(Choices.ChosenNames);
    }

    /// <summary>Waits until the selected options are these, in order, as <see cref="SelectedAsync"/> reads them, such
    /// as when the app chooses them once a load has finished. Throws after five seconds, as Playwright's <c>Expect</c>
    /// does, naming the options last read.</summary>
    public async Task ExpectSelectedAsync(params string[] options)
    {
        var waited = Stopwatch.StartNew();
        await FoundAsync();
        await Retry.UntilAsync(Control, SelectedAsync, selected => selected.SequenceEqual(options),
            "the selected options", Retry.Quoted(options), Retry.Quoted, waited);
    }

    // The native select itself, or the listbox an interactive one shows.
    private async Task<ILocator> ListAsync()
    {
        await FoundAsync();
        var control = Control;
        // A prerendered select is replaced by the interactive one, which holds its own list.
        await Assertions.Expect(control).Not.ToHaveAttributeAsync("data-prerender", "");
        if (await control.EvaluateAsync<bool>("control => control.localName === 'select'"))
        {
            return control;
        }

        var listbox = await ListboxAsync(control);
        if (await listbox.GetAttributeAsync("data-count") is not null)
        {
            throw new InvalidOperationException(
                "The list shows only the options in view, so their names can't all be read; read TextAsync instead.");
        }

        return listbox;
    }

    // The list shares the label, so only the combobox, or the native select it replaces, counts as the field.
    private protected override ILocator Control => @field.And(scope.Locator("[role=combobox], select"));

    // A filterable select points to the dialog that holds its filter and listbox.
    private async Task<ILocator> ListboxAsync(ILocator control)
    {
        var controls = await control.GetAttributeAsync("aria-controls");
        return Scope.Document(scope).Locator($"[id='{controls}'][role=listbox], [id='{controls}'] [role=listbox]");
    }

    private async Task SetChosenAsync(string[] options, bool choose)
    {
        var control = Control;
        // The keys and clicks work once the select's script has attached.
        await Ready.StartedAsync(control);
        var listbox = await ListboxAsync(control);
        var wasOpen = await Scope.IsOpenAsync(listbox);
        var multiple = await listbox.GetAttributeAsync("aria-multiselectable") == "true";
        if (choose)
        {
            NativeSelect.ThrowIfSeveral(options, multiple, "select");
        }
        else if (!multiple)
        {
            throw new InvalidOperationException("A select that takes one option can't unchoose it; clear it instead.");
        }

        var state = choose ? "true" : "false";
        foreach (var name in options)
        {
            // An app that re-keys the select as it takes a choice replaces the list with a closed one under a new
            // id, so open and find the list again for each option.
            await OpenAsync();
            var list = await ListboxAsync(control);
            var option = list.GetByRole(AriaRole.Option, new() { Name = name, Exact = true });
            // An app may load the options as the list opens, so wait for the option before calling it missing. A long
            // list shows only the options in view, so only a short one is checked, even if it grew long meanwhile.
            if (await list.GetAttributeAsync("data-count") is null)
            {
                try
                {
                    await option.WaitForAsync(new() { State = WaitForSelectorState.Attached });
                }
                catch (TimeoutException)
                {
                    if (await list.GetAttributeAsync("data-count") is not null)
                    {
                        throw;
                    }

                    throw Choices.NoOption(name, await list.EvaluateAsync<string[]>(Choices.OptionNames));
                }
            }

            if (await option.GetAttributeAsync("aria-selected") != state)
            {
                await Choices.ThrowIfDisabledAsync(option, name);
                // The server applies the choice, so wait for its answer before reading the next option's state.
                // A select that takes one option closes its list as it takes it, so that close is waited for too.
                Func<Task<bool>> click = async () =>
                {
                    await option.ClickAsync();
                    return true;
                };
                var counter = Commit.CounterOf(control);
                await (multiple ? Commit.WaitAsync(control, click)
                    : Commit.CountedAsync(counter, "data-commits", control, "data-open-commits", click));
            }
        }

        // A multiple select stays open for more choices, so close it here unless it was open before the call.
        if (wasOpen && multiple)
        {
            return;
        }

        var open = await ListboxAsync(control);
        await Commit.ToggledAsync(control, async () =>
        {
            if (!await Scope.IsOpenAsync(open))
            {
                return false;
            }

            await control.PressAsync("Escape");
            return true;
        });
    }
}

/// <summary>A <c>TbAutocomplete</c>, found by its label or a locator.</summary>
public sealed class TbAutocompleteLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => @field.And(scope.Locator("input"));

    /// <summary>The text the field shows.</summary>
    public Task<string> TextAsync() => OnceFoundAsync(() => Control.InputValueAsync());

    /// <summary>The names of the suggestions in the field's list, in order, from its last search; they stay after a
    /// choice closes the list.</summary>
    public async Task<IReadOnlyList<string>> SuggestionsAsync() =>
        await (await ListboxAsync()).EvaluateAsync<string[]>(Choices.OptionNames);

    /// <summary>The suggestion with this name, whether it's disabled and chosen, and the group it's in. Throws if no
    /// suggestion or more than one has this name. A suggestion drawn by an <c>ItemTemplate</c> or <c>Columns</c> can also
    /// be found by its <c>ItemText</c>.</summary>
    public async Task<OptionInfo> SuggestionAsync(string name) =>
        await Choices.DescribeAsync(await ListboxAsync(), name, skipsUse: true);

    /// <summary>Types the text and waits for the suggestions and the app's <c>OnTextChanged</c> and <c>OpenChanged</c>,
    /// without choosing one. A statically rendered field is a plain input, which just gets the text.</summary>
    public async Task TypeAsync(string text) => await TypeAndSearchAsync(text);

    /// <summary>Types the text, waits for the suggestions, and chooses the option with this name, which in a
    /// <c>FreeText</c> field can be the one that takes the typed text, such as "Use “Bear Creek”". A suggestion drawn by
    /// an <c>ItemTemplate</c> or <c>Columns</c> can also be found by its <c>ItemText</c>. It waits until the field has taken
    /// it and the app's <c>ValueChanged</c>, <c>OnTextChanged</c> and <c>OpenChanged</c> have run. A statically rendered
    /// field is a plain input, which just gets the text. It throws for a disabled suggestion.</summary>
    public async Task ChooseAsync(string text, string option)
    {
        if (!await TypeAndSearchAsync(text))
        {
            return;
        }

        var listbox = await ListboxAsync();
        if ((await Choices.DescribeAsync(listbox, option)).Disabled)
        {
            throw new InvalidOperationException($"The suggestion \"{option}\" is disabled.");
        }

        // The server takes the choice a round trip later. An app may re-key the field as it does, replacing the list
        // and its id, which ends the wait too.
        await HandledAsync(listbox, async () =>
        {
            await (await Choices.NamedAsync(listbox, option)).ClickAsync();
            return true;
        });
    }

    /// <summary>Types the text, waits for the suggestions, and leaves the field without choosing one, which commits the
    /// text: a suggestion it matches is taken; failing that, a <c>FreeText</c> field takes the text itself, and any
    /// other field puts back its value's text. Then waits until the app's <c>ValueChanged</c>, <c>OnTextChanged</c>
    /// and <c>OpenChanged</c> have run. A statically rendered field just gets the text.</summary>
    public async Task EnterAsync(string text)
    {
        if (await TypeAndSearchAsync(text))
        {
            await CommitTypedAsync();
        }
    }

    /// <summary>Clears the field with its clear button, as a user does, and waits until the app's <c>ValueChanged</c>,
    /// <c>OnTextChanged</c> and <c>OpenChanged</c> have run. A field that isn't <c>Clearable</c>, shows no text, or is
    /// read-only or disabled has no clear button, so this throws.</summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        if (await Control.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("An autocomplete on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to clear it.");
        }

        // A prerendered field is replaced once the page is interactive, and would lose the click.
        await Ready.MarkedAsync(Control);
        var clear = Control.Locator("xpath=ancestor::*[@data-part='control'][1]").Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException(
                "The field has no clear button; make it Clearable, give it some text, and leave it editable.");
        }

        // The click takes focus from the field first, which commits typed text as leaving it does. Text that matches
        // nothing is replaced by the value's text, and when that's empty the button goes away and the field is already
        // clear.
        await CommitTypedAsync();
        if (await clear.CountAsync() == 0)
        {
            return;
        }

        await HandledAsync(await ListboxAsync(), async () =>
        {
            await clear.ClickAsync();
            return true;
        });
    }

    // Leaving commits only when the text differs from what the field held as it took focus, which the browser tells
    // with a change event during the blur.
    private async Task CommitTypedAsync() =>
        await HandledAsync(await ListboxAsync(), () => Control.EvaluateAsync<bool>("""
            input => {
                let changed = false;
                const mark = () => changed = true;
                input.addEventListener('change', mark);
                input.blur();
                input.removeEventListener('change', mark);
                return changed;
            }
            """));

    // The list counts each answered change in data-handled. It also opens and closes as the user types, and the script
    // reports those separately, so the wait also covers the app's OpenChanged for each.
    private static async Task HandledAsync(ILocator listbox, Func<Task<bool>> act)
    {
        await Commit.CountedAsync(listbox, "data-handled", act);
        await Commit.ReportedAsync(listbox);
    }

    private async Task<ILocator> ListboxAsync()
    {
        await FoundAsync();
        return Scope.Document(scope).Locator($"[id='{await Control.GetAttributeAsync("aria-controls")}']");
    }

    // Whether the field is interactive and searched; a static one just gets the text.
    private async Task<bool> TypeAndSearchAsync(string text)
    {
        await FoundAsync();
        var input = Control;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            await input.FillAsync(text);
            return false;
        }

        // Typing opens the list once the field's script has attached.
        await Ready.MarkedAsync(input);
        // A user types only into a field in view, and the list opens beside it. WebKit's fill doesn't scroll the field
        // into view, and a list in the top layer can't be scrolled to, so its options would be out of reach.
        await input.ScrollIntoViewIfNeededAsync();
        await HandledAsync(await ListboxAsync(), async () =>
        {
            // Filling raises an input even with the text the field holds, unless both are empty.
            var changes = text.Length > 0 || await input.InputValueAsync() != "";
            await input.FillAsync(text);
            return changes;
        });
        // A fill that raised no input skipped the wait above, so wait here for results that answer this text.
        await Assertions.Expect(await ListboxAsync()).ToHaveAttributeAsync("data-results-for", text);
        return true;
    }
}

/// <summary>A <c>TbColorPicker</c>, found by its label or a locator.</summary>
public sealed partial class TbColorPickerLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => @field.And(scope.Locator("input"));

    /// <summary>The color the field holds, as it was given or last committed, such as <c>#rrggbb</c>, or <c>null</c>
    /// when it holds none. Text typed but not yet committed doesn't count, except on a static page, where the field is
    /// a plain input whose text posts with its form.</summary>
    public async Task<string?> ValueAsync()
    {
        await FoundAsync();
        var input = Control;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            return await input.InputValueAsync() is { Length: > 0 } text ? text : null;
        }

        // A prerendered field is replaced once the page is interactive, and only the interactive one has data-value.
        await Assertions.Expect(input).Not.ToHaveAttributeAsync("data-prerender", "");
        return await input.GetAttributeAsync("data-value");
    }

    /// <summary>Types the color, as <c>#rrggbb</c>, or <c>#rrggbbaa</c> for a field with <c>Alpha</c>, and waits until
    /// the field has taken it. A statically rendered field just gets the text.</summary>
    public async Task ChooseAsync(string color)
    {
        if (!HexColor().IsMatch(color))
        {
            throw new ArgumentException($"Pass the color as #rrggbb or #rrggbbaa, not {color}.", nameof(color));
        }

        await FoundAsync();
        var input = Control;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            await input.FillAsync(color);
            return;
        }

        // A prerendered field is replaced once the page is interactive, so the interactive one is waited for.
        await Assertions.Expect(input).Not.ToHaveAttributeAsync("data-prerender", "");
        // The field writes an opaque color without its alpha.
        var expected = color.ToLowerInvariant();
        // Text the box already holds raises no change for the app to answer.
        await Commit.WaitAsync(input, async () =>
        {
            var changes = await input.InputValueAsync() != color;
            await input.FillAsync(color);
            await input.PressAsync("Enter");
            return changes;
        });
        await Assertions.Expect(input).ToHaveAttributeAsync("data-value",
            expected.Length == 9 && expected.EndsWith("ff", StringComparison.Ordinal) ? expected[..7] : expected);
    }

    /// <summary>Clears the field with its clear button, as a user does, and waits until the field is empty. A color
    /// picker that isn't <c>Clearable</c>, holds no color, or is read-only or disabled has no clear button, so this
    /// throws, as it does on a static page.</summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        // A prerendered field is replaced once the page is interactive, and would lose the click.
        await Assertions.Expect(Control).Not.ToHaveAttributeAsync("data-prerender", "");
        var clear = Control.Locator("xpath=ancestor::*[@data-part='control'][1]").Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException("The color picker has no clear button; make it Clearable, choose a color "
                + "first, and leave it editable.");
        }

        await Commit.WaitAsync(Control, async () =>
        {
            await clear.ClickAsync();
            return true;
        });
        await Assertions.Expect(clear).ToHaveCountAsync(0);
    }

    [GeneratedRegex("^#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexColor();
}

/// <summary>A <c>TbSignaturePad</c>, found by its label or a locator.</summary>
public sealed class TbSignaturePadLocator(ILocator root) : TbFieldLocator
{
    private protected override ILocator Control => root;

    // While the full-screen dialog is open, the pad behind it is inert, so the helpers work in the dialog, but not in
    // one fading out, which is inert too.
    private async Task<ILocator> ScopeAsync()
    {
        await FoundAsync();
        var dialog = root.Locator("dialog[open]:not([data-leaving])");
        return await dialog.CountAsync() > 0 ? dialog : root;
    }

    private ILocator Strokes =>
        root.Locator("[data-part=surface]").First.Locator(":scope > svg:not([data-part=draft]) > path");

    /// <summary>Whether something is drawn or a name is typed.</summary>
    public async Task<bool> IsSignedAsync()
    {
        await FoundAsync();
        var typed = root.Locator("[data-part=typed-name] input");
        return await Strokes.CountAsync() > 0
            || (await typed.CountAsync() > 0 && !string.IsNullOrWhiteSpace(await typed.InputValueAsync()));
    }

    /// <summary>Draws a stroke with the mouse through these points in the space the pad shows, 600 wide and as high as
    /// its <c>SpaceHeight</c> (200 by default), or as the signature it was given, and waits until the pad has taken it
    /// and the app's <c>ValueChanged</c> has run. While the full-screen dialog is open, it draws there.</summary>
    public async Task DrawAsync(params (double X, double Y)[] points)
    {
        var surface = (await ScopeAsync()).Locator("[data-part=surface]").First;
        if (await surface.CountAsync() == 0)
        {
            throw new InvalidOperationException("The signature pad is set to typing a name, so it can't be drawn on.");
        }

        // A press before the pad's script is ready would draw nothing.
        await Ready.MarkedAsync(surface);
        // The mouse only reaches what's in view.
        await surface.ScrollIntoViewIfNeededAsync();
        var box = (await surface.BoundingBoxAsync())!;
        var viewBox = await surface.Locator(":scope > svg").First.GetAttributeAsync("viewBox");
        var height = double.Parse(viewBox!.Split(' ')[3], CultureInfo.InvariantCulture);
        var before = await Strokes.CountAsync();
        var mouse = root.Page.Mouse;
        (float X, float Y) At((double X, double Y) point) =>
            ((float)(box.X + point.X / 600 * box.Width), (float)(box.Y + point.Y / height * box.Height));
        await Commit.WaitAsync(root, async () =>
        {
            await mouse.MoveAsync(At(points[0]).X, At(points[0]).Y);
            await mouse.DownAsync();
            foreach (var point in points.Skip(1))
            {
                await mouse.MoveAsync(At(point).X, At(point).Y, new() { Steps = 2 });
            }

            await mouse.UpAsync();
            return true;
        });
        await Assertions.Expect(Strokes).ToHaveCountAsync(before + 1);
    }

    /// <summary>Clicks Undo, and waits until the last stroke is gone and the app has the change.</summary>
    public async Task UndoAsync()
    {
        var before = await Strokes.CountAsync();
        await Commit.ClickedAsync((await ScopeAsync()).Locator("[data-part=undo]").First);
        await Assertions.Expect(Strokes).ToHaveCountAsync(Math.Max(before - 1, 0));
    }

    /// <summary>Clicks Clear, and waits until the pad is empty and the app has the change.</summary>
    public async Task ClearAsync()
    {
        var clear = (await ScopeAsync()).Locator("[data-part=clear]").First;
        await Commit.ClickedAsync(clear);
        await Assertions.Expect(clear).ToBeDisabledAsync();
    }

    /// <summary>Switches to typing a name if the pad isn't already, and types this one, which the pad takes as focus
    /// leaves the field. Waits until the app's <c>ValueChanged</c> has run for the switch and for the name.</summary>
    public async Task TypeNameAsync(string name)
    {
        await FoundAsync();
        var toggle = root.Locator("[data-part=type-name]");
        if (await toggle.GetAttributeAsync("aria-pressed") != "true")
        {
            await Commit.ClickedAsync(toggle);
        }

        var field = root.Locator("[data-part=typed-name] input");
        // A name the field already holds raises no change for the app to answer.
        await Commit.WaitAsync(root, async () =>
        {
            var changes = await field.InputValueAsync() != name;
            await field.FillAsync(name);
            await field.BlurAsync();
            return changes;
        });
        await Assertions.Expect(root.Locator("[data-part=clear]")).ToBeEnabledAsync();
    }
}

/// <summary>A <c>TbFileUpload</c>, found by its label or a locator.</summary>
public sealed class TbFileUploadLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => @field.And(scope.Locator("input[type=file]"));

    /// <summary>Chooses the files at these paths, or for a field with <c>Folder</c> the folder's path, as dropping them
    /// or picking them in the file dialog would, and waits until the field has taken the choice and the app's
    /// <c>ValueChanged</c> has run. A statically rendered field just gets the files.</summary>
    public Task ChooseAsync(params string[] paths) => ChooseAsync(input => input.SetInputFilesAsync(paths));

    /// <summary>Chooses files made in the test, each with a <c>Name</c>, <c>MimeType</c> and <c>Buffer</c>, and waits
    /// until the field has taken the choice and the app's <c>ValueChanged</c> has run.</summary>
    public Task ChooseAsync(params FilePayload[] files) => ChooseAsync(input => input.SetInputFilesAsync(files));

    /// <summary>The names of the files the field lists, in order: its <c>SavedFiles</c>, then the chosen ones. A field
    /// with <c>Hidden</c> set lists none, and one on a static page only its saved files, since the chosen ones post with
    /// the form.</summary>
    public async Task<IReadOnlyList<string>> FilesAsync() => await OnceFoundAsync(() => Root.Locator("[data-part=file]")
        .EvaluateAllAsync<string[]>("files => files.map(file => file.dataset.name)"));

    /// <summary>Why files of the last choice were left out, such as "photo.png is larger than 512 KB.", in the order
    /// shown, or why a saved file wasn't removed.</summary>
    public async Task<IReadOnlyList<string>> RejectedAsync() => await OnceFoundAsync(() =>
        Root.Locator("[data-part=rejected] > *").EvaluateAllAsync<string[]>(
            "reasons => reasons.map(reason => reason.textContent.trim())"));

    /// <summary>Where the listed file with this name stands: <c>Uploaded</c> for one of the field's <c>SavedFiles</c>,
    /// and <c>Chosen</c> for any other in a field without <c>Upload</c>. It reads the field as it is; to wait for
    /// uploads to end, call <see cref="WaitForUploadsAsync"/> first.</summary>
    public async Task<FileUploadStatus> StatusAsync(string file) =>
        await OnceFoundAsync(() => Listed(file).GetAttributeAsync("data-status")) is { } status
            ? Enum.Parse<FileUploadStatus>(status, ignoreCase: true) : FileUploadStatus.Chosen;

    /// <summary>Waits until no file is being sent or waiting its turn, so the app's <c>Upload</c> has finished with each.
    /// </summary>
    public Task WaitForUploadsAsync() =>
        OnceFoundAsync(() => Assertions.Expect(Root).Not.ToHaveAttributeAsync("data-uploading", ""));

    /// <summary>Sends the chosen files that haven't been sent, as the Upload button does when <c>AutoUpload</c> is
    /// off.</summary>
    public Task UploadAsync() => OnceFoundAsync(() => Commit.ClickedAsync(Root.Locator("[data-part=upload]")));

    /// <summary>Stops the upload of the listed file with this name, as its cancel button does.</summary>
    public Task CancelAsync(string file) =>
        OnceFoundAsync(() => Commit.ClickedAsync(Listed(file).Locator("[data-part=cancel]")));

    /// <summary>Sends the listed file with this name again, as its retry button does.</summary>
    public Task RetryAsync(string file) =>
        OnceFoundAsync(() => Commit.ClickedAsync(Listed(file).Locator("[data-part=retry]")));

    /// <summary>Takes the listed file with this name off the field, as its remove button does, and waits until the app
    /// has the files left. For one of the field's <c>SavedFiles</c>, it waits until the app's
    /// <c>OnSavedFileRemove</c>, which decides whether the file goes, has run.</summary>
    public Task RemoveAsync(string file) =>
        OnceFoundAsync(() => TakeOffAsync(Listed(file).Locator("[data-part=remove]")));

    /// <summary>Takes every chosen file off the field, as its Clear button does, and waits until the app has the empty
    /// value.</summary>
    public Task ClearAsync() => OnceFoundAsync(() => TakeOffAsync(Root.Locator("[data-part=clear]")));

    // The button leaves with the files it takes off, so the wait is on the field's own count of what the app has.
    private Task TakeOffAsync(ILocator button) => Commit.WaitAsync(Root, async () =>
    {
        await button.ClickAsync();
        return true;
    });

    private ILocator Root =>
        Control.Locator("xpath=ancestor::*[contains(concat(' ', @class, ' '), ' tb-file-upload ')][1]");

    private ILocator Listed(string file) => Root.Locator(
        $"[data-part=file][data-name=\"{file.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]");

    private async Task ChooseAsync(Func<ILocator, Task> choose)
    {
        await FoundAsync();
        var input = Control;
        if (await input.GetAttributeAsync("data-static") is not null)
        {
            await choose(input);
            return;
        }

        // A prerendered field is replaced once the page is interactive, and its script listens only once
        // data-ready is set.
        await Ready.MarkedAsync(input);
        await Commit.WaitAsync(input, async () =>
        {
            await choose(input);
            return true;
        });
    }
}

/// <summary>A <c>TbDateRangePicker</c>, found by its label or a locator.</summary>
public sealed class TbDateRangePickerLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    // An id goes on the field around the group of boxes, so the group is also looked for inside the match.
    private protected override ILocator Control => @field
        .Locator("xpath=descendant-or-self::*[contains(concat(' ', normalize-space(@class), ' '), "
            + "' tb-date-range__boxes ')][1]")
        .And(scope.Locator(".tb-date-range__boxes"));

    private ILocator StartInput => Control.Locator("input").First;

    /// <summary>Types both dates in the field's own format and waits until the field has taken them and, for a range
    /// that starts in another month, until the app's <c>MonthChanged</c> has run; null leaves a box empty. A
    /// statically rendered field gets them in the browser's own date boxes.</summary>
    public async Task ChooseAsync(DateOnly? start, DateOnly? end)
    {
        await FoundAsync();
        var group = Control;
        var boxes = group.Locator("input");
        if (await boxes.First.GetAttributeAsync("data-static") is not null)
        {
            await boxes.Nth(0).FillAsync(Iso(start));
            await boxes.Nth(1).FillAsync(Iso(end));
            return;
        }

        // A prerendered field is replaced once the page is interactive, so the calendar's script is waited for.
        await Ready.MarkedAsync(Dates.Trigger(boxes.First));
        var format = await group.GetAttributeAsync("data-format");
        var culture = GregorianCulture.Named(await group.GetAttributeAsync("data-culture"));
        // Each box commits on its own, and text a box already holds raises no change for the app to answer.
        foreach (var (box, text, key) in new[]
        {
            (boxes.Nth(0), start?.ToString(format, culture) ?? "", "Tab"),
            (boxes.Nth(1), end?.ToString(format, culture) ?? "", "Enter"),
        })
        {
            await Commit.WaitAsync(box, async () =>
            {
                var changes = await box.InputValueAsync() != text;
                await box.FillAsync(text);
                await box.PressAsync(key);
                return changes;
            });
        }
        await Assertions.Expect(group).ToHaveAttributeAsync("data-value", $"{Iso(start)}/{Iso(end)}");
    }

    /// <summary>Whether the calendar is showing.</summary>
    public Task<bool> IsOpenAsync() => OnceFoundAsync(() => Dates.IsOpenAsync(StartInput));

    /// <summary>Opens the calendar and waits until it shows and takes keys and the app's <c>OpenChanged</c> has
    /// finished. An open calendar is left open. A statically rendered field, which has no calendar, throws, and so does
    /// a read-only or disabled one.</summary>
    public Task OpenAsync() => OnceFoundAsync(() => Dates.OpenAsync(StartInput));

    /// <summary>Closes the calendar, as pressing Escape does, and waits until it's hidden and the app's
    /// <c>OpenChanged</c> has finished. A closed calendar is left as it is.</summary>
    public Task CloseAsync() => OnceFoundAsync(() => Dates.CloseAsync(StartInput));

    /// <summary>Opens the calendar, clicks the preset with this text and waits until the field has taken it, the app's
    /// <c>ValueChanged</c> has run and the calendar has closed. Throws for a statically rendered field, and for a
    /// read-only or disabled one.</summary>
    public Task ChoosePresetAsync(string label) => OnceFoundAsync(() => Dates.ChoosePresetAsync(StartInput, label));

    /// <summary>Types this text in each box as it is, leaving the box, and waits until the field has taken it, so a
    /// test can enter text the field can't read and see its error; null leaves that box unchanged. For a range that
    /// starts in another month, it also waits until the app's <c>MonthChanged</c> has run. A statically rendered field
    /// throws, and so does a read-only or disabled one.</summary>
    public async Task EnterAsync(string? start, string? end)
    {
        await FoundAsync();
        var group = Control;
        var boxes = group.Locator("input");
        foreach (var (box, text) in new[] { (boxes.Nth(0), start), (boxes.Nth(1), end) })
        {
            if (text is not null)
            {
                // The boxes read typed text once the calendar's script is ready, which marks the trigger.
                await Dates.EnterAsync(box, text, () => Ready.MarkedAsync(Dates.Trigger(boxes.First)));
            }
        }
    }

    /// <summary>The range the field holds; either date is null when the field has none. For a statically rendered
    /// field, this reads the browser's own date boxes.</summary>
    public async Task<(DateOnly? Start, DateOnly? End)> RangeAsync()
    {
        await FoundAsync();
        var group = Control;
        var boxes = group.Locator("input");
        if (await boxes.First.GetAttributeAsync("data-static") is not null)
        {
            return (TbDatePickerLocator.ReadIso(await boxes.Nth(0).InputValueAsync()),
                TbDatePickerLocator.ReadIso(await boxes.Nth(1).InputValueAsync()));
        }

        var value = await group.GetAttributeAsync("data-value")
            ?? throw new InvalidOperationException("This date range picker doesn't report its range.");
        var dates = value.Split('/');
        return (TbDatePickerLocator.ReadIso(dates[0]), TbDatePickerLocator.ReadIso(dates[1]));
    }

    private static string Iso(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
}

/// <summary>A <c>TbTreeView</c>, found by its accessible name or a locator. Rows are named by their path of texts
/// from a root, such as <c>("North", "Ridge")</c>, or from a branch's row.</summary>
public sealed class TbTreeLocator(ILocator scope, ILocator tree)
{
    private int? _depth;
    private string[] _branch = [];

    private ILocator Tree => tree.And(scope.Locator(".tb-tree"));

    /// <summary>The tree.</summary>
    public ILocator Element => Tree;

    /// <summary>The texts of the rows that show, in order, as the app gives them, spaces included: the texts a path
    /// matches. In a branch, only the rows inside it count.</summary>
    public async Task<IReadOnlyList<string>> TextsAsync()
    {
        // Wait for the tree, not a row, since a tree with no rows has none.
        await Ready.FoundAsync(Tree);
        await Assertions.Expect(Tree).Not.ToHaveAttributeAsync("aria-busy", "true");
        return await Tree.EvaluateAsync<string[]>($"(tree, key) => ({ShownRows})(tree, key)"
            + ".map(row => row.dataset.text ?? '')", await BranchKeyAsync());
    }

    /// <summary>The rows inside the row at this path, as a locator whose paths start there, such as
    /// <c>Branch("North").SelectAsync("Ridge")</c>. Its steps open the branch's row as they open the rows above.
    /// </summary>
    public TbTreeLocator Branch(params string[] path) =>
        new(scope, tree) { _branch = [.. _branch, .. path] };

    /// <summary>The row with this text at any depth, which must be showing. It throws when no row or several rows show
    /// the text; <see cref="ItemAsync"/> tells them apart by their path. A virtualized tree doesn't render every row,
    /// so it can't look through them.</summary>
    public async Task<ILocator> RowAsync(string text)
    {
        await EveryRowRenderedAsync("look through every row for a text");
        var keys = await Tree.EvaluateAsync<string[]>($"(tree, [key, text]) => ({ShownRows})(tree, key)"
            + ".filter(row => row.dataset.text === text).map(row => row.dataset.key)",
            new object?[] { await BranchKeyAsync(), text });
        return keys.Length == 1 ? await RowByKeyAsync(keys[0]) : throw new InvalidOperationException(keys.Length == 0
            ? $"No row shows {text}." : $"{keys.Length} rows show {text}, so find it by its path with ItemAsync.");
    }

    /// <summary>The row at this path, which must be showing. When several rows match, as rows with the same text
    /// do, it is the first.</summary>
    public Task<ILocator> ItemAsync(params string[] path) => RowAsync(path);

    /// <summary>Whether the user can drag the row at this path.</summary>
    public async Task<bool> IsMovableAsync(params string[] path) =>
        await (await RowAsync(path)).GetAttributeAsync("data-draggable") is not null;

    /// <summary>Every row at this path, for rows that share their text, such as several "P" rows under a heading. Their
    /// parents must be open. A virtualized tree doesn't render every row, so it can't list them.</summary>
    public async Task<IReadOnlyList<ILocator>> ItemsAsync(params string[] path)
    {
        await EveryRowRenderedAsync("list every row at a path");
        var keys = await Tree.EvaluateAsync<string[]>(FindRows, Full(path));
        return [.. await Task.WhenAll(keys.Select(RowByKeyAsync))];
    }

    private async Task EveryRowRenderedAsync(string task)
    {
        await RowsBuiltAsync();
        if (await Tree.GetAttributeAsync("data-virtual") is not null)
        {
            throw new InvalidOperationException($"This tree is virtualized, so it can't {task}.");
        }
    }

    private string[] Full(string[] path) => [.. _branch, .. path];

    private async Task<string?> BranchKeyAsync() => _branch.Length == 0 ? null : await Key(_branch);

    // This tree's rows, or in a branch the rows after its row that sit deeper than it.
    private const string ShownRows = """
        (tree, key) => {
            const rows = [...tree.querySelectorAll('[role=treeitem][data-key]')]
                .filter(row => row.closest('[role=tree]') === tree);
            if (key === null) {
                return rows;
            }

            const at = rows.findIndex(row => row.dataset.key === key);
            if (at < 0) {
                throw new Error("The branch's row isn't showing.");
            }

            const level = Number(rows[at].getAttribute('aria-level'));
            const end = rows.findIndex((row, index) => index > at && Number(row.getAttribute('aria-level')) <= level);
            return rows.slice(at + 1, end < 0 ? rows.length : end);
        }
        """;

    /// <summary>Opens every row, and the rows that appear inside them as they open, waiting for children that load; a
    /// row whose children load empty becomes a leaf. A virtualized tree opens the rows it has rendered. In a branch,
    /// it opens the branch's row and the rows inside it. A tree inside a row is a tree of its own, which this leaves
    /// closed; open it with its own helper.</summary>
    public async Task ExpandAllAsync()
    {
        await ExpandAsync();
        await Assertions.Expect(Tree).Not.ToHaveAttributeAsync("aria-busy", "true");
        while (await Tree.EvaluateAsync<string?>($"(tree, key) => ({ShownRows})(tree, key)"
                   + ".find(row => row.getAttribute('aria-expanded') === 'false')?.dataset.key ?? null",
                   await BranchKeyAsync()) is { } key)
        {
            var row = await RowByKeyAsync(key);
            await HandledAsync(() => row.Locator("[data-part=toggle]").ClickAsync());
            await OpenedAsync(row);
            await RowsBuiltAsync();
        }
    }

    // Rows written as TbTreeItems that a row renders once open register as rows a render later, and the tree is busy
    // until they do.
    private async Task RowsBuiltAsync()
    {
        await Assertions.Expect(Tree.Locator("[role=treeitem]").First).ToBeAttachedAsync();
        await Assertions.Expect(Tree).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    /// <summary>Opens each row along the path, waiting for children that load. A row whose children load empty
    /// becomes a leaf, and the helper returns.</summary>
    public async Task ExpandAsync(params string[] path)
    {
        await Ready.MarkedAsync(Tree);
        var full = Full(path);
        for (var depth = 1; depth <= full.Length; depth++)
        {
            var row = await RowByKeyAsync(await Key(full[..depth]));
            if (await row.GetAttributeAsync("aria-expanded") == "false")
            {
                await HandledAsync(() => row.Locator("[data-part=toggle]").ClickAsync());
            }

            await OpenedAsync(row);
        }
    }

    // A row that loaded no children has no aria-expanded at all, so the wait is for it to stop being closed.
    private async Task OpenedAsync(ILocator row)
    {
        await Assertions.Expect(row).Not.ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(Tree.Locator("[data-part=loading]")).ToHaveCountAsync(0);
    }

    /// <summary>Closes the row at this path, as clicking its toggle does. It must be showing.</summary>
    public async Task CollapseAsync(params string[] path)
    {
        await Ready.MarkedAsync(Tree);
        var row = await RowAsync(path);
        if (await row.GetAttributeAsync("aria-expanded") == "true")
        {
            await HandledAsync(() => row.Locator("[data-part=toggle]").ClickAsync());
        }

        await Assertions.Expect(row).Not.ToHaveAttributeAsync("aria-expanded", "true");
    }

    /// <summary>Opens the rows above the one at this path and activates it, as double-clicking it does, and waits
    /// until the app has run the tree's <c>OnActivate</c>. It also opens or closes a row with children, unless the
    /// row is disabled, or can be selected and the tree has an <c>OnActivate</c>.</summary>
    public async Task ActivateAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        var row = await RowAsync(path);
        // A double-click is two clicks and then the double-click, each handled in turn.
        await HandledAsync(() => row.DblClickAsync(), handlers: 3);
    }

    /// <summary>Opens the rows above the one at this path, clicks it, and waits until it is selected and the app has
    /// run its callbacks.</summary>
    public async Task SelectAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        var row = await RowAsync(path);
        await HandledAsync(() => row.ClickAsync());
        await Assertions.Expect(row).ToHaveAttributeAsync("aria-selected", "true");
    }

    /// <summary>Opens the rows above the one at this path and checks it, as clicking its box does, unless it is checked
    /// already. Waits until the app has run its callbacks, and throws when the row doesn't end up checked, such as when
    /// it, or a row under it, is disabled.</summary>
    public Task CheckAsync(params string[] path) => SetCheckedAsync(path, "true", click => HandledAsync(click));

    /// <summary>Opens the rows above the one at this path and unchecks it, as clicking its box does, unless it is
    /// unchecked already. Waits until the app has run its callbacks, and throws when the row doesn't end up unchecked,
    /// such as when it, or a checked row under it, is disabled.</summary>
    public Task UncheckAsync(params string[] path) => SetCheckedAsync(path, "false", click => HandledAsync(click));

    /// <summary>Drags the row at <paramref name="row"/> onto the top edge of the row at <paramref name="target"/>,
    /// to move it just before that row, or where the tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send that
    /// edge. Both rows must be showing, with their parents open.</summary>
    public Task DragBeforeAsync(string[] row, string[] target) => DragAsync(row, target, 0.1f);

    /// <summary>Drags the row at <paramref name="row"/> onto the bottom edge of the row at <paramref name="target"/>,
    /// to move it just after that row, or where the tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send that
    /// edge. Both rows must be showing, with their parents open.</summary>
    public Task DragAfterAsync(string[] row, string[] target) => DragAsync(row, target, 0.9f);

    /// <summary>Drags the row at <paramref name="row"/> onto the middle of the row at <paramref name="target"/>, to
    /// move it inside that row, or where the tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send the middle.
    /// Both rows must be showing, with their parents open.</summary>
    public Task DragIntoAsync(string[] row, string[] target) => DragAsync(row, target, 0.5f);

    /// <summary>Drags the row at <paramref name="row"/> onto the bottom edge of the last row inside the open row at
    /// <paramref name="target"/>, with the pointer under the open row's indent, to move it just after that row and
    /// every row inside it, or where the tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send that place. When
    /// the row at <paramref name="target"/> is closed, or has no rows showing inside it, this does what
    /// <c>DragAfterAsync</c> does. Both rows must be showing, with their parents open, and in a virtualized tree the
    /// branch's last row too.</summary>
    public Task DragAfterBranchAsync(string[] row, string[] target) => DragAsync(row, target, 0.9f, branch: true);

    /// <summary>Opens the rows above the one at this path and moves it up past its neighbor, choosing Move up from its
    /// move handle's menu as a user would, and waits for the app's answer. Throws when the row has no handle, or the
    /// menu doesn't offer the move or has it turned off.</summary>
    public Task MoveUpAsync(params string[] path) => MoveFromMenuAsync(path, "up");

    /// <summary>Opens the rows above the one at this path and moves it down past its neighbor, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveDownAsync(params string[] path) => MoveFromMenuAsync(path, "down");

    /// <summary>Opens the rows above the one at this path and moves it into the row above it, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveInAsync(params string[] path) => MoveFromMenuAsync(path, "in");

    /// <summary>Opens the rows above the one at this path and moves it out of its parent, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveOutAsync(params string[] path) => MoveFromMenuAsync(path, "out");

    /// <summary>Opens the rows above the one at <paramref name="row"/> and renames it as a user would: F2 on the row,
    /// then <paramref name="text"/> typed into its box and Enter, and waits for the app's answer to the tree's
    /// <c>OnRename</c>. When the app refuses the name, the box stays open with its message. Throws when the row can't
    /// be renamed.</summary>
    public async Task RenameAsync(string[] row, string text)
    {
        await ExpandAsync(row[..^1]);
        var element = await RowAsync(row);
        if (await element.GetAttributeAsync("data-renamable") is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be renamed: the tree "
                + "needs an OnRename and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemRenamable.");
        }

        await element.FocusAsync();
        await element.PressAsync("F2");
        var box = element.Locator("[data-part=rename]");
        await box.FillAsync(text);
        await HandledAsync(() => box.PressAsync("Enter"));
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and moves it to the end of the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, through its move handle's menu as a user would, and waits for the app's answer. Throws when the
    /// row has no handle or no other list in the group has that label.</summary>
    public async Task MoveToListAsync(string[] row, string list)
    {
        await ExpandAsync(row[..^1]);
        var name = string.Join(" > ", row);
        await HandleMoves.ChooseListAsync(Tree, await HandleAsync(row, name), name, list);
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and drags it into the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it; in a tree, the top edge of the row that shows it) to land just before it, or past that list's last
    /// item (in a tree, onto its last row's bottom edge) when <paramref name="before"/> is null, and waits for the
    /// app's answer. Only the row dragged moves, even when other rows are selected. Throws when the row can't be
    /// dragged, when the other list can't take items, when no other list in the group has that label, or when the
    /// item <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string[] row, string list, string? before = null)
    {
        await ExpandAsync(row[..^1]);
        var source = await RowAsync(row);
        if (await source.GetAttributeAsync("data-draggable") is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        await HandleMoves.DragToListAsync(scope, Tree, Tree, Tree, source, string.Join(" > ", row), list, before);
    }

    private async Task<ILocator> HandleAsync(string[] path, string name)
    {
        var trigger = (await RowAsync(path)).Locator(
            ":scope > .tb-tree__handle > [data-part=handle] > [aria-haspopup=menu]");
        return await trigger.CountAsync() > 0 ? trigger : throw new InvalidOperationException($"The row at {name} has "
            + "no move handle: the tree needs an OnMove and ShowMoveHandles and mustn't be disabled, and the row must "
            + "be enabled, have a value and be allowed by ItemMovable.");
    }

    // The menu's items are found by their data-move, whatever the app's labels call them.
    private async Task MoveFromMenuAsync(string[] path, string step)
    {
        await ExpandAsync(path[..^1]);
        var name = string.Join(" > ", path);
        var trigger = await HandleAsync(path, name);
        await HandleMoves.ChooseAsync(Tree, trigger, name, async menu =>
        {
            var choice = menu.Locator($"[role=menuitem][data-move={step}]");
            return await choice.CountAsync() > 0 ? choice : throw new InvalidOperationException(
                $"The move handle of {name} doesn't offer that move, which the tree's MovePositions doesn't allow.");
        });
    }

    // A drag near the window's edge scrolls the page, so the target is brought to the middle first.
    private async Task DragAsync(string[] row, string[] target, float at, bool branch = false)
    {
        await Ready.MarkedAsync(Tree);
        var sourceKey = await Key(Full(row));
        var source = await RowByKeyAsync(sourceKey);
        if (await source.GetAttributeAsync("data-draggable") is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        var destination = await RowAsync(target);
        Func<LocatorBoundingBoxResult, float>? across = null;
        if (branch && await destination.EvaluateAsync<BranchEnd?>(BranchEndOf) is { } end)
        {
            destination = await RowByKeyAsync(end.Key);
            across = box => end.RightToLeft ? box.X + box.Width - end.Inset : box.X + end.Inset;
        }

        await destination.EvaluateAsync("row => row.scrollIntoView({ block: 'center' })");
        if (!await ShowsAsync(sourceKey))
        {
            throw new InvalidOperationException(
                $"This tree can't show {string.Join(" > ", row)} and "
                + $"{string.Join(" > ", target)} together, so one can't be dragged onto the other.");
        }

        await source.ScrollIntoViewIfNeededAsync();
        var box = await BoxAsync(source, row);
        // A drop onto a moving row, or where the tree allows no place, marks no row and isn't sent to the app.
        await Commit.CountedAsync(Tree, "data-commits", () => PointerDrag.DragAsync(scope.Page, box,
            () => BoxAsync(destination, target), at,
            landing: async () => await Tree.Locator("[data-drop]").CountAsync() > 0, dropX: across));
    }

    // The last row of an open row's branch, and how far from that row's start edge the pointer must be (the middle of
    // the open row's indent) for a drop on its bottom edge to go after the open row. Null when no rows show inside it.
    private const string BranchEndOf = """
        row => {
            const tree = row.closest('[role=tree]');
            const rows = [...tree.querySelectorAll('[role=treeitem][data-key]')]
                .filter(other => other.closest('[role=tree]') === tree);
            const level = other => Number(other.getAttribute('aria-level'));
            let at = rows.indexOf(row);
            while (at + 1 < rows.length && level(rows[at + 1]) > level(row)) {
                at++;
            }

            const end = rows[at];
            if (end === row) {
                return null;
            }

            const style = getComputedStyle(end);
            const indent = parseFloat(style.paddingInlineStart) / (level(end) - 1);
            return { key: end.dataset.key, inset: indent * (level(row) - 0.5), rightToLeft: style.direction === 'rtl' };
        }
        """;

    private sealed class BranchEnd
    {
        public string Key { get; set; } = "";

        public float Inset { get; set; }

        public bool RightToLeft { get; set; }
    }

    // The caller runs each click and waits for what follows it, since a tree select waits for its field instead.
    internal async Task SetCheckedAsync(string[] path, string wanted, Func<Func<Task>, Task> handledAsync)
    {
        await ExpandAsync(path[..^1]);
        var row = await RowAsync(path);
        // A partly checked row checks everything it can under it first, so unchecking it can take a second click.
        var clicks = wanted == "false" && await row.GetAttributeAsync("aria-checked") == "mixed" ? 2 : 1;
        for (; clicks > 0 && await row.GetAttributeAsync("aria-checked") != wanted; clicks--)
        {
            await handledAsync(() => row.Locator("[data-part=check]").ClickAsync());
        }

        await Assertions.Expect(row).ToHaveAttributeAsync("aria-checked", wanted);
    }

    // A row shows the change before the app's callback runs, so the helpers wait for the tree's count of finished
    // clicks, toggles and drops, the app's callbacks included.
    private Task HandledAsync(Func<Task> act, int handlers = 1) =>
        Commit.CountedAsync(Tree, "data-commits", async () =>
        {
            await act();
            return true;
        }, handlers);

    // A virtualized tree renders only the rows in view, so a row it still has must show, clipped by the tree and the
    // page as the browser measures it, to stay rendered through the drag. It checks once and never waits.
    private Task<bool> ShowsAsync(string key) => Tree.EvaluateAsync<bool>("""
        (tree, key) => {
            const row = tree.querySelector(`[role=treeitem][data-key="${CSS.escape(key)}"]`);
            if (!row || !('virtual' in tree.dataset)) {
                return !!row;
            }

            return new Promise(resolve => {
                const observer = new IntersectionObserver(([entry]) => {
                    observer.disconnect();
                    resolve(entry.intersectionRatio > 0);
                });
                observer.observe(row);
            });
        }
        """, key);

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator row, string[] path) =>
        await row.BoundingBoxAsync() ?? throw new InvalidOperationException(
            $"The row {string.Join(" > ", path)} isn't showing.");

    private async Task<ILocator> RowAsync(string[] path) => await RowByKeyAsync(await Key(Full(path)));

    // A tree inside a row numbers its keys afresh, so this tree's rows are the ones inside as many trees as this tree
    // is.
    private async Task<ILocator> RowByKeyAsync(string key)
    {
        _depth ??= await Tree.EvaluateAsync<int>("""
            tree => {
                let depth = 0;
                for (let at = tree; at; at = at.parentElement?.closest('[role=tree]')) {
                    depth++;
                }

                return depth;
            }
            """);
        return Tree.Locator(
            $"xpath=.//*[@role='treeitem'][@data-key={XPathText(key)}][count(ancestor::*[@role='tree'])={_depth}]");
    }

    // An XPath string literal, which has no escapes, so text holding both quotes is joined from pieces.
    internal static string XPathText(string text) => !text.Contains('\'') ? $"'{text}'"
        : !text.Contains('"') ? $"\"{text}\""
        : $"concat('{text.Replace("'", "',\"'\",'", StringComparison.Ordinal)}')";

    private async Task<string> Key(string[] path)
    {
        await RowsBuiltAsync();
        if (await Tree.GetAttributeAsync("data-virtual") is not null)
        {
            return await VirtualKeyAsync(path);
        }

        return (await Tree.EvaluateAsync<string[]>(FindRows, path)).FirstOrDefault() ?? throw NoRow(path);
    }

    // Each name is looked for after its parent row and before the next row at the parent's level, in every match.
    private const string FindRows = """
        (tree, path) => {
            const rows = [...tree.querySelectorAll('[role=treeitem][data-key]')]
                .filter(row => row.closest('[role=tree]') === tree);
            const found = [];
            const walk = (start, depth) => {
                for (let index = start; index < rows.length; index++) {
                    const level = Number(rows[index].getAttribute('aria-level'));
                    if (level <= depth) {
                        break;
                    }

                    if (level === depth + 1 && rows[index].dataset.text === path[depth]) {
                        if (depth === path.length - 1) {
                            found.push(rows[index].dataset.key);
                        } else {
                            walk(index + 1, depth + 1);
                        }
                    }
                }
            };
            walk(0, 0);
            return found;
        }
        """;

    // A virtualized tree renders only the rows in view. Each row says how many rows its branch holds, so the walk
    // steps from sibling to sibling over branches it doesn't need, and scrolls on only when its next row isn't there.
    private async Task<string> VirtualKeyAsync(string[] path)
    {
        var step = new PathStep();
        while (step.Found is null)
        {
            await Tree.EvaluateAsync("""
                (tree, index) => {
                    let scroller = tree;
                    while (scroller && !(scroller.scrollHeight > scroller.clientHeight
                        && getComputedStyle(scroller).overflowY !== 'visible')) {
                        scroller = scroller.parentElement;
                    }

                    const row = tree.querySelector(':scope > .tb-tree__item');
                    const offset = index * parseFloat(getComputedStyle(row).height);
                    if (scroller === tree) {
                        tree.scrollTop = offset;
                        return;
                    }

                    scroller ??= document.scrollingElement;
                    const top = scroller === document.scrollingElement ? 0 : scroller.getBoundingClientRect().top;
                    scroller.scrollTop += tree.getBoundingClientRect().top + tree.clientTop + offset - top;
                }
                """, step.Index);
            await Assertions.Expect(Tree.Locator($"[role=treeitem][data-index=\"{step.Index}\"]")).ToBeAttachedAsync();
            step = await Tree.EvaluateAsync<PathStep>("""
                (tree, { path, index, depth }) => {
                    const total = Number(tree.dataset.rows);
                    while (index < total) {
                        const row = tree.querySelector(`[role=treeitem][data-index="${index}"]`);
                        if (!row) {
                            return { index, depth, found: null };
                        }

                        const level = Number(row.getAttribute('aria-level'));
                        if (level <= depth) {
                            break;
                        }

                        if (row.dataset.key && row.dataset.text === path[depth]) {
                            if (depth === path.length - 1) {
                                return { index, depth, found: row.dataset.key };
                            }

                            depth++;
                            index++;
                        } else {
                            index += 1 + Number(row.dataset.inside);
                        }
                    }

                    return { index, depth, found: '' };
                }
                """, new { path, index = step.Index, depth = step.Depth });
        }

        return step.Found.Length > 0 ? step.Found : throw NoRow(path);
    }

    private InvalidOperationException NoRow(string[] path) =>
        new($"This tree shows no row at {string.Join(" > ", path)}; open the rows above it first.");

    // Where a walk through a virtualized tree has reached; Found is the row's key, or empty when there's no such row.
    // Playwright fills in a result's properties, so they are settable.
    private sealed class PathStep
    {
        public int Index { get; set; }

        public int Depth { get; set; }

        public string? Found { get; set; }
    }
}

/// <summary>A <c>TbListBox</c> or <c>TbMultiListBox</c>, found by its label or a locator.</summary>
public sealed class TbListBoxLocator(ILocator scope, ILocator list) : TbFieldLocator
{
    private protected override ILocator Control => Field;

    /// <summary>Chooses the options with these names: the one option of a list box, or each one not yet chosen in a
    /// multiple list box, keeping what is already chosen. A statically rendered list box is a native list, and is
    /// chosen the native way; one still prerendering is waited for. A disabled option throws.</summary>
    public async Task ChooseAsync(params string[] options)
    {
        ArgumentOutOfRangeException.ThrowIfZero(options.Length, nameof(options));
        await FoundAsync();
        if (await NativeSelect.TryChooseAsync(Field, options, "listbox"))
        {
            return;
        }

        await SetChosenAsync(options, choose: true);
    }

    /// <summary>Unchooses the options with these names in a multiple list box, as clicking them again does, leaving
    /// the others chosen. A list box that takes one option throws, since a click can't unchoose its option, and so
    /// does a static one, whose native list posts with its form, and a disabled option.</summary>
    public async Task UnchooseAsync(params string[] options)
    {
        ArgumentOutOfRangeException.ThrowIfZero(options.Length, nameof(options));
        await FoundAsync();
        await NativeSelect.ThrowIfStaticAsync(Field);
        await SetChosenAsync(options, choose: false);
    }

    /// <summary>Unchooses every chosen option in a multiple list box.</summary>
    public async Task ClearAsync()
    {
        if (await SelectedAsync() is { Count: > 0 } chosen)
        {
            await UnchooseAsync([.. chosen]);
        }
    }

    /// <summary>The options' names, in order, leaving out the message an empty list shows and the options a
    /// <c>Filterable</c> list box's filter hides. An option with content of its own is named by its <c>Text</c>. A list
    /// box with <c>Virtualize</c> is scrolled through to read them all.</summary>
    public async Task<IReadOnlyList<string>> OptionsAsync()
    {
        await FoundAsync();
        // A prerendered list box is replaced by the interactive one.
        await Assertions.Expect(Field).Not.ToHaveAttributeAsync("data-prerender", "");
        return await IsVirtualizedAsync() ? await Field.EvaluateAsync<string[]>(LongList.OptionNames)
            : await Field.EvaluateAsync<string[]>(Choices.OptionNames);
    }

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name.</summary>
    public async Task<OptionInfo> OptionAsync(string name)
    {
        await FoundAsync();
        // A prerendered list box is replaced by the interactive one.
        await Assertions.Expect(Field).Not.ToHaveAttributeAsync("data-prerender", "");
        await ReachAsync(name);
        return await Choices.DescribeAsync(Field, name);
    }

    /// <summary>The names of the selected options, in order. A list box with <c>Virtualize</c> is scrolled through to
    /// find them.</summary>
    public async Task<IReadOnlyList<string>> SelectedAsync()
    {
        await FoundAsync();
        // A prerendered list box is replaced by the interactive one.
        await Assertions.Expect(Field).Not.ToHaveAttributeAsync("data-prerender", "");
        if (await IsVirtualizedAsync())
        {
            return await Field.EvaluateAsync<string[]>(LongList.ChosenNames);
        }

        // A native list box has no placeholder, so every chosen option counts.
        return await Field.EvaluateAsync<bool>("list => list.localName === 'select'")
            ? await Field.Locator("option:checked").AllInnerTextsAsync()
            : await Field.EvaluateAsync<string[]>(Choices.ChosenNames);
    }

    private ILocator Field => list.And(scope.Locator("[role=listbox], select"));

    private async Task<bool> IsVirtualizedAsync() => await Field.GetAttributeAsync("data-count") is not null;

    // Only the options in view are in the page of a virtualized list, so it's scrolled until this one is.
    private async Task ReachAsync(string name)
    {
        if (await IsVirtualizedAsync() && !await Field.EvaluateAsync<bool>(LongList.Reach, name))
        {
            var count = await Field.GetAttributeAsync("data-count");
            throw new InvalidOperationException($"No option reads \"{name}\" in this virtualized list of {count}.");
        }
    }

    private async Task SetChosenAsync(string[] options, bool choose)
    {
        var field = Field;
        // The keys and clicks work once the listbox's script has attached.
        await Ready.MarkedAsync(field);
        var multiple = await field.GetAttributeAsync("aria-multiselectable") == "true";
        if (choose)
        {
            NativeSelect.ThrowIfSeveral(options, multiple, "listbox");
        }
        else if (!multiple)
        {
            throw new InvalidOperationException("A list box that takes one option can't unchoose it by clicking.");
        }

        var state = choose ? "true" : "false";
        foreach (var name in options)
        {
            await ReachAsync(name);
            var option = field.GetByRole(AriaRole.Option, new() { Name = name, Exact = true });
            if (await option.GetAttributeAsync("aria-selected") != state)
            {
                await Choices.ThrowIfDisabledAsync(option, name);
                // The server applies the choice, so wait for its answer before reading the next option's state.
                await Commit.WaitAsync(field, async () =>
                {
                    await option.ClickAsync();
                    return true;
                });
            }
        }
    }
}

/// <summary>A <c>TbTransferList</c>, found by its label or a locator.</summary>
public sealed class TbTransferListLocator(ILocator scope, ILocator root) : TbFieldLocator
{
    private protected override ILocator Control => Root;

    private ILocator Root => root.And(scope.Locator("fieldset.tb-transfer-list"));

    /// <summary>The chosen items' text, in order, even when an <c>ItemTemplate</c> draws them.</summary>
    public Task<IReadOnlyList<string>> ChosenAsync() => OnceFoundAsync(() => ListOf("chosen").OptionsAsync());

    /// <summary>Marks the available items with this text, and no others, moves them to the chosen list with its
    /// button, and waits until the app has them.</summary>
    public Task MoveAsync(params string[] items) => MoveAsync("available", "move-chosen", items);

    /// <summary>Marks the chosen items with this text, and no others, moves them back to the available list with its
    /// button, and waits until the app has the items still chosen.</summary>
    public Task MoveBackAsync(params string[] items) => MoveAsync("chosen", "move-available", items);

    /// <summary>Marks the chosen items with this text, and no others, moves them up one place with the Move up button,
    /// and waits until the app has the new order. Throws when the transfer list isn't <c>Reorderable</c>, or when the
    /// items are at the top already.</summary>
    public Task MoveUpAsync(params string[] items) => MoveAsync("chosen", "move-up", items);

    /// <summary>Marks the chosen items with this text, and no others, moves them down one place with the Move down
    /// button, and waits until the app has the new order. Throws when the transfer list isn't <c>Reorderable</c>, or
    /// when the items are at the bottom already.</summary>
    public Task MoveDownAsync(params string[] items) => MoveAsync("chosen", "move-down", items);

    private TbListBoxLocator ListOf(string side) =>
        new(Root, Root.Locator($"[data-part={side}]").Locator("[role=listbox], select"));

    private async Task MoveAsync(string from, string button, string[] items)
    {
        ArgumentOutOfRangeException.ThrowIfZero(items.Length, nameof(items));
        await FoundAsync();
        var list = ListOf(from);
        // Items moved up or down stay marked, so the others are unmarked first.
        if ((await list.SelectedAsync()).Except(items).ToArray() is { Length: > 0 } others)
        {
            await list.UnchooseAsync(others);
        }

        await list.ChooseAsync(items);
        var move = Root.Locator($"[data-part={button}]");
        if (await move.CountAsync() == 0)
        {
            throw new InvalidOperationException("This transfer list isn't Reorderable.");
        }

        // A button still busy with the last move isn't off; the click waits for it.
        if (await move.GetAttributeAsync("data-disabled") is not null)
        {
            throw new InvalidOperationException($"\"{await move.GetAttributeAsync("aria-label")}\" is off: the transfer "
                + "list is read-only, or the items can't move further.");
        }

        // The app may still be handling the move after the list shows it, so wait for its answer.
        await Commit.WaitAsync(Root, async () =>
        {
            await move.ClickAsync();
            return true;
        });
    }
}

/// <summary>A <c>TbDataGrid</c>, found by its table's accessible name or a locator. The row helpers take a
/// <see cref="GridRowMatch"/>: a plain string finds the row with a cell whose text is exactly that, and a match can
/// also name a column or a key. A virtualized grid is scrolled from the top until such a row is drawn, unless one is
/// drawn already. Columns are found by their header's title.</summary>
public sealed class TbGridLocator(ILocator scope, ILocator grid)
{
    // An id goes on the grid around the table, so the table is also looked for inside the match.
    private ILocator Table => grid.Locator("xpath=descendant-or-self::*[contains(concat(' ', normalize-space(@class), "
        + "' '), ' tb-data-grid__table ')][1]").And(scope.Locator(".tb-data-grid__table"));

    private ILocator Root => Table.Locator("xpath=ancestor::*[@data-part='grid'][1]");

    /// <summary>The grid, around its toolbar, table and pager.</summary>
    public ILocator Element => Root;

    // A grid nested in a detail row has its own rows, headers, totals and pager, so selectors reach this grid's parts
    // with :scope > from its own table or root. A row being added is left out, since it isn't an item yet.
    private const string OwnRows = ":scope > tbody > tr[data-part=row]:not([data-new])";

    // Cut-off text holds a tooltip that repeats it while the pointer or focus is on it.
    private const string TextOf = """
        cell => (cell.querySelector(':scope > [data-part=cell-text]')?.firstChild ?? cell).textContent
        """;

    // A merged cell reads in each row it spans, so the rows read as they would unmerged.
    private const string Texts = $$"""
        rows => rows.map(row => {
            const textOf = {{TextOf}};
            const keys = [...row.closest('table').tHead.querySelectorAll(':scope > tr > th[data-column]')]
                .map(header => header.dataset.column);
            const cellIn = key => {
                for (let above = row, gap = 0; above; gap++) {
                    const cell = [...above.cells].find(one => one.localName === 'td' && one.dataset.column === key);
                    if (cell) {
                        return gap === 0 || cell.rowSpan > gap ? cell : null;
                    }

                    above = above.previousElementSibling?.dataset.part === 'row' ? above.previousElementSibling : null;
                }

                return null;
            };
            return keys.map(cellIn).filter(cell => cell).map(cell => textOf(cell).trim());
        })
        """;

    /// <summary>The rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="ColumnsAsync"/>. Leaves out a row being added until it's saved; that row is in <see cref="NewRow"/>.
    /// </summary>
    public Task<IReadOnlyList<IReadOnlyList<string>>> RowsAsync() => TextsAsync(OwnRows);

    private async Task<IReadOnlyList<IReadOnlyList<string>>> TextsAsync(string rows)
    {
        await Lookup.InPageAsync(Table);
        return await TextsNowAsync(rows);
    }

    private async Task<IReadOnlyList<IReadOnlyList<string>>> TextsNowAsync(string rows) =>
        await Table.Locator(rows).EvaluateAllAsync<string[][]>(Texts);

    /// <summary>How many rows the grid shows on its current page, leaving out a row being added.</summary>
    public async Task<int> RowCountAsync()
    {
        await Lookup.InPageAsync(Table);
        return await Table.Locator(OwnRows).CountAsync();
    }

    /// <summary>The rows the grid's <c>PinnedTopItems</c> pin above its other rows, each as its data cells' texts, in
    /// the order of <see cref="ColumnsAsync"/>. <see cref="RowsAsync"/> leaves them out.</summary>
    public Task<IReadOnlyList<IReadOnlyList<string>>> PinnedTopRowsAsync() =>
        TextsAsync(":scope > thead > tr[data-part=pinned-row]");

    /// <summary>The rows the grid's <c>PinnedBottomItems</c> pin below its other rows, each as its data cells' texts,
    /// in the order of <see cref="ColumnsAsync"/>. <see cref="RowsAsync"/> leaves them out.</summary>
    public Task<IReadOnlyList<IReadOnlyList<string>>> PinnedBottomRowsAsync() =>
        TextsAsync(":scope > tfoot > tr[data-part=pinned-row]");

    /// <summary>Waits until the grid shows these rows, each as its data cells' texts, as <see cref="RowsAsync"/> reads
    /// them, such as once a search or a load has finished. Throws after five seconds, as Playwright's <c>Expect</c>
    /// does, naming the rows last read.</summary>
    public Task ExpectRowsAsync(params string[][] rows) => Retry.UntilAsync(Table,
        () => TextsNowAsync(OwnRows),
        shown => shown.Count == rows.Length && shown.Zip(rows).All(pair => pair.First.SequenceEqual(pair.Second)),
        "the rows", Retry.Rows(rows), Retry.Rows);

    /// <summary>Waits until the grid shows this many rows, as <see cref="RowCountAsync"/> reads them. Throws after five
    /// seconds, as Playwright's <c>Expect</c> does, naming the count last read.</summary>
    public Task ExpectRowCountAsync(int count) => Retry.UntilAsync(Table,
        () => Table.Locator(OwnRows).CountAsync(),
        shown => shown == count, "the row count", $"{count}", shown => $"{shown}");

    /// <summary>The selected rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="ColumnsAsync"/>.</summary>
    public Task<IReadOnlyList<IReadOnlyList<string>>> SelectedAsync() => TextsAsync($"{OwnRows}[data-selected]");

    /// <summary>Whether the grid is loading rows, as it marks with <c>aria-busy</c>.</summary>
    public async Task<bool> IsBusyAsync() => await Table.GetAttributeAsync("aria-busy") == "true";

    /// <summary>Waits until the grid has loaded its rows, such as from a <c>DataProvider</c> that answers later.
    /// </summary>
    public Task WaitForRowsAsync() => Assertions.Expect(Table).Not.ToHaveAttributeAsync("aria-busy", "true");

    /// <summary>The row with a cell whose text is exactly this.</summary>
    public ILocator Row(string cell) => Table.Locator(":scope > tbody > tr[data-part=row] > td")
        .Filter(new() { HasTextRegex = new Regex($"^{Regex.Escape(cell)}$") })
        .Or(Table.Locator($"xpath=./tbody/tr[@data-part='row']/td[{CutText(cell)}]")).Locator("xpath=parent::tr");

    // Matches cut-off text without the tooltip it may hold.
    private static string CutText(string text) =>
        $"span[@data-part='cell-text'][normalize-space(text())={TbTreeLocator.XPathText(text)}]";

    /// <summary>The row whose cell under the column with this title has exactly this text, such as
    /// <c>Row("City", "Oslo")</c> for one of two rows that share a value in another column. It finds only a row the
    /// grid has drawn.</summary>
    public ILocator Row(string column, string text) => Table.Locator("xpath=./tbody/tr[@data-part='row']"
        + $"[td[@data-column=string(ancestor::table[1]/thead//th[@data-title={TbTreeLocator.XPathText(column)}]"
        + $"/@data-column)][normalize-space(.)={TbTreeLocator.XPathText(text)} or {CutText(text)}]]");

    /// <summary>The row whose <c>data-key</c> is this, the text of its <c>KeySelector</c> key, such as
    /// <c>"1042"</c>. It finds only a row the grid has drawn.</summary>
    public ILocator RowByKey(string key) =>
        Table.Locator($":scope > tbody > tr[data-part=row][data-key=\"{CssText(key)}\"]");

    // A CSS string's backslashes and quotes are escaped.
    private static string CssText(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    // The keys of the drawn rows the match finds: by key, or by a cell's text in any column or in the one titled.
    private const string MatchingKeys = $$"""
        (table, [column, text, key]) => {
            const textOf = {{TextOf}};
            const id = column === null ? null : [...table.tHead.querySelectorAll('th[data-title]')]
                .find(header => header.dataset.title === column)?.dataset.column;
            return [...table.tBodies].flatMap(body => [...body.rows]).filter(row => row.dataset.part === 'row'
                && (key !== null ? row.dataset.key === key
                : [...row.cells].some(cell => (column === null || cell.dataset.column === id)
                    && textOf(cell).replace(/\s+/g, ' ').trim() === text))).map(row => row.dataset.key);
        }
        """;

    // A virtualized grid draws only the rows in view, so the walk scrolls from the top a screenful at a time until a
    // matching row is drawn, and leaves that row at the top of the box, unless a row the grid was already scrolling to
    // matches. It answers the keys of the matching rows drawn then, or null.
    private const string VirtualKey = $$"""
        async (table, match) => {
            const matching = {{MatchingKeys}};
            const scroll = table.closest('[data-part=scroll]');
            // A virtualized grid's rows being added sit in a body of their own above the rows it walks.
            const body = table.tBodies[table.tBodies.length - 1];
            const added = [...table.tBodies].slice(0, -1);
            const lines = () => [...body.rows];
            const lineAt = index => lines().find(line => Number(line.getAttribute('aria-rowindex')) === index);
            const height = () => {
                const rows = lines().filter(row => row.dataset.part === 'row');
                return rows.reduce((sum, row) => sum + row.getBoundingClientRect().height, 0) / rows.length || 44;
            };
            const until = async condition => {
                for (const end = performance.now() + 5000; performance.now() < end;) {
                    if (condition()) {
                        return true;
                    }

                    await new Promise(requestAnimationFrame);
                }

                return false;
            };
            // The grid can scroll on its own while the walk runs, so a matching row drawn anywhere ends a step too.
            const drawn = index => until(() => lineAt(index) || matching(table, match).length > 0);
            // Where the rows show, under the header and the rows being added.
            const top = () => scroll.getBoundingClientRect().top + table.tHead.getBoundingClientRect().height
                + added.reduce((sum, rows) => sum + rows.getBoundingClientRect().height, 0);
            const above = Math.max(0, ...[...table.tHead.rows, ...added.flatMap(rows => [...rows.rows])]
                .map(row => Number(row.getAttribute('aria-rowindex'))));
            const count = Number(table.getAttribute('aria-rowcount'));
            const below = [...(table.tFoot?.rows ?? [])].filter(row => row.hasAttribute('aria-rowindex')).length;
            const last = count < 0 ? Infinity : count - below;
            // A key may have sent the grid to a row it hasn't drawn, so the walk waits until the rows drawn fill the box.
            await until(() => {
                const rows = lines().filter(row => row.hasAttribute('aria-rowindex'));
                const index = row => Number(row.getAttribute('aria-rowindex'));
                // A provider's rows still loading show as placeholders, which have no place among the rows.
                return !lines().some(line => line.dataset.part === 'placeholder') && (rows.length === 0
                    || (rows[0].getBoundingClientRect().top <= top() + 1 || index(rows[0]) === above + 1)
                    && (rows.at(-1).getBoundingClientRect().bottom >= scroll.getBoundingClientRect().bottom - 1
                        || index(rows.at(-1)) >= last));
            });
            const settled = matching(table, match);
            if (settled.length > 0) {
                return settled;
            }

            // A taller box draws more rows at once, up to the hundred or so Virtualize draws at most, so the walk takes
            // fewer steps; the box gets its size back at the end.
            const { minBlockSize, maxBlockSize } = scroll.style;
            scroll.style.minBlockSize = scroll.style.maxBlockSize = `${100 * height()}px`;
            try {
                for (let next = above + 1; next <= last;) {
                    if (!lineAt(next)) {
                        scroll.scrollTop = (next - above - 1) * height();
                        if (!await drawn(next)) {
                            return null;
                        }
                    }

                    const found = matching(table, match);
                    if (found.length > 0) {
                        const row = lines().find(line => line.dataset.key === found[0]);
                        scroll.scrollTop += row.getBoundingClientRect().top - top();
                        return found;
                    }

                    while (lineAt(next)) {
                        next++;
                    }
                }

                return null;
            } finally {
                scroll.style.minBlockSize = minBlockSize;
                scroll.style.maxBlockSize = maxBlockSize;
            }
        }
        """;

    // The one row the match finds, located by its key, so it stays found while its cells are edited or its text
    // changes. It waits for the row to be drawn, as a locator would, except in a virtualized grid, which is walked
    // when no drawn row matches; there, only the rows drawn are checked for a second match.
    private async Task<ILocator> FindRowAsync(GridRowMatch row)
    {
        if (row.Column is { } column && await Header(column).CountAsync() == 0)
        {
            throw new InvalidOperationException($"No column is titled \"{column}\".");
        }

        var match = new[] { row.Column, row.Text, row.KeyText };
        await using var table = await Table.ElementHandleAsync();
        string[] keys;
        if (await table.GetAttributeAsync("data-virtual-rows") is not null)
        {
            keys = await table.EvaluateAsync<string[]>(MatchingKeys, match);
            if (keys.Length == 0)
            {
                // Before the walk, a grid still saving an edit, or drawing rows it scrolled to, as it does to the row
                // it saved, is left to finish, so the walk doesn't undo its scroll and the focus that follows it.
                await Assertions.Expect(Root).Not.ToHaveAttributeAsync("data-saving", "");
                await Assertions.Expect(Table).Not.ToHaveAttributeAsync("data-scrolling", "");
                keys = await table.EvaluateAsync<string[]>(MatchingKeys, match);
            }

            if (keys.Length == 0 && await table.EvaluateAsync<string[]?>(VirtualKey, match) is { Length: > 0 } drawn)
            {
                await Assertions.Expect(RowByKey(drawn[0])).ToBeAttachedAsync();
                keys = drawn;
            }
        }
        else
        {
            try
            {
                var found = await (await table.OwnerFrameAsync())!.WaitForFunctionAsync($$"""
                    ([table, match]) => {
                        const keys = ({{MatchingKeys}})(table, match);
                        return keys.length > 0 ? keys : null;
                    }
                    """, new object[] { table, match });
                keys = await found.JsonValueAsync<string[]>();
            }
            catch (TimeoutException)
            {
                keys = [];
            }
        }

        return keys.Length switch
        {
            1 => RowByKey(keys[0]),
            0 => throw new InvalidOperationException($"No row has {row}."),
            _ => throw new InvalidOperationException(
                $"{keys.Length} rows have {row}; match it by a column's cell or by its key."),
        };
    }

    /// <summary>The cell in the column with this title, of the row <paramref name="row"/> matches. In a row a merged
    /// cell covers, that's the merged cell.</summary>
    public async Task<ILocator> CellAsync(GridRowMatch row, string column)
    {
        var found = await FindRowAsync(row);
        var id = await ColumnIdAsync(column);
        var cell = $"td[@data-column={TbTreeLocator.XPathText(id)}]";
        // A row a merged cell covers has none of its own there, so the nearest row above that has one holds it.
        return found.Locator($"xpath=(./{cell} | ./preceding-sibling::tr[{cell}][1]/{cell})[last()]");
    }

    /// <summary>Presses the Delete button of the row <paramref name="row"/> matches, as a user does, and waits until
    /// the grid has run <c>OnRowDelete</c> and shown the rows again or, in a grid that edits in batches, until it has
    /// marked the row deleted, restored a row already marked, or removed a row added and not yet saved. Throws when the
    /// grid offers no Delete button, which takes an <c>OnRowDelete</c> or, in a grid that edits in batches,
    /// <c>Deletable</c> and an <c>OnBatchSave</c>, or when <c>RowDeletable</c> returns false for the row.</summary>
    public async Task DeleteRowAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var button = (await FindRowAsync(row)).Locator(":scope > td > [data-part=delete]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The row with {row} has no Delete button. The grid needs an "
                + "OnRowDelete or, in a batch grid, Deletable and an OnBatchSave, and its RowDeletable, if it has one, "
                + "must return true for the row.");
        }

        await AnsweredAsync(() => button.ClickAsync());
    }

    /// <summary>Whether the row <paramref name="row"/> matches has a Delete button. False when the grid's
    /// <c>RowDeletable</c> returns false for it, or the grid deletes no rows.</summary>
    public async Task<bool> IsDeletableAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        return await (await FindRowAsync(row)).Locator(":scope > td > [data-part=delete]").CountAsync() > 0;
    }

    /// <summary>Whether the user can edit the cell under <paramref name="column"/> in the row <paramref name="row"/>
    /// matches. False when the grid's <c>RowEditable</c> returns false for the row, or the column isn't
    /// <c>Editable</c>.</summary>
    public async Task<bool> IsEditableAsync(GridRowMatch row, string column)
    {
        await Ready.MarkedAsync(Root);
        return await (await CellAsync(row, column)).GetAttributeAsync("data-editable") is not null;
    }

    /// <summary>Whether the user can select the row <paramref name="row"/> matches. False when the grid's
    /// <c>RowSelectable</c> returns false for it, or the grid's rows can't be selected.</summary>
    public async Task<bool> IsSelectableAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        return await (await FindRowAsync(row)).Locator("[data-part=select] input:enabled").CountAsync() > 0;
    }

    /// <summary>Chooses the action labeled <paramref name="label"/> in the row <paramref name="row"/> matches, as a
    /// user does, wherever its <c>TbActionColumn</c> shows it: it clicks the action's button or, when the action
    /// doesn't fit, chooses it from the row's More actions menu. It first waits until the rows show the column's latest
    /// measure, and then until the app has run the action's <c>OnClick</c>.
    /// Throws when the row shows no action with that label, or when the action is off or loading for the row.</summary>
    public async Task ChooseRowActionAsync(GridRowMatch row, string label)
    {
        var actions = await RowActionsOfAsync(row);
        foreach (var button in await actions.Locator(":scope > .tb-button").AllAsync())
        {
            if (await IsLabeledAsync(button, label))
            {
                await ThrowIfOffAsync(button);
                await new TbButtonLocator(scope, button).ClickAsync();
                return;
            }
        }

        foreach (var trigger in await actions.Locator("[aria-haspopup=menu]").AllAsync())
        {
            var menu = new TbMenuLocator(scope, trigger);
            foreach (var item in await (await menu.DrawnMenuAsync()).Locator("[role=menuitem]").AllAsync())
            {
                if (await IsLabeledAsync(item, label))
                {
                    await ThrowIfOffAsync(item);
                    await menu.ChooseAsync(await item.GetAttributeAsync("aria-label") ?? label);
                    return;
                }
            }
        }

        throw new InvalidOperationException($"The row with {row} shows no action labeled \"{label}\".");

        async Task ThrowIfOffAsync(ILocator action)
        {
            if (await action.GetAttributeAsync("data-loading") is not null)
            {
                throw new InvalidOperationException($"The action \"{label}\" is loading for the row with {row}.");
            }

            if (await action.GetAttributeAsync("data-disabled") is not null)
            {
                throw new InvalidOperationException($"The action \"{label}\" is off for the row with {row}.");
            }
        }
    }

    /// <summary>The actions of the row <paramref name="row"/> matches, in the order its <c>TbActionColumn</c> shows
    /// them, its buttons and then its More actions menu, each with the label it shows, whether it is off or loading, and
    /// its <c>DisabledReason</c>. It first waits until the rows show the column's latest measure.</summary>
    public async Task<IReadOnlyList<RowActionInfo>> RowActionsAsync(GridRowMatch row)
    {
        var actions = await RowActionsOfAsync(row);
        var found = new List<RowActionInfo>();
        foreach (var button in await actions.Locator(":scope > .tb-button").AllAsync())
        {
            found.Add(await InfoAsync(button));
        }

        foreach (var trigger in await actions.Locator("[aria-haspopup=menu]").AllAsync())
        {
            var menu = await new TbMenuLocator(scope, trigger).DrawnMenuAsync();
            foreach (var item in await menu.Locator("[role=menuitem]").AllAsync())
            {
                found.Add(await InfoAsync(item));
            }
        }

        return found;

        static async Task<RowActionInfo> InfoAsync(ILocator action) => new(await ActionLabelAsync(action),
            await action.GetAttributeAsync("data-disabled") is not null,
            await action.GetAttributeAsync("data-loading") is not null)
        {
            // A button holds the reason beside its label, and a menu's item shows it as its description.
            DisabledReason = await action.EvaluateAsync<string?>("""
                action => action.querySelector('[data-part=reason], [data-part=description]')?.textContent ?? null
                """),
        };
    }

    // An action is found by the label it shows or, while it loads, by its Label, which data-loading holds.
    private static async Task<bool> IsLabeledAsync(ILocator action, string label) =>
        await ActionLabelAsync(action) == label || await action.GetAttributeAsync("data-loading") == label;

    private static async Task<string> ActionLabelAsync(ILocator action) =>
        Regex.Replace(await action.Locator("[data-part=label]").TextContentAsync() ?? "", @"\s+", " ").Trim();

    // A row's actions, once the rows show the column's latest measure. One poll reads both, since a second measure can
    // replace the first before the rows show it.
    private async Task<ILocator> RowActionsOfAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var table = await Table.ElementHandleAsync();
        await (await table.OwnerFrameAsync())!.WaitForFunctionAsync("""
            table => [...table.querySelectorAll(':scope > thead [data-part=actions-ruler]')].every(ruler =>
                /^\d+$/.test(ruler.dataset.measured ?? '') && ruler.dataset.measured === ruler.dataset.shown)
            """, table);
        return (await FindRowAsync(row)).Locator(":scope > td > [data-part=actions]");
    }

    /// <summary>Waits until the page is interactive, types this text into the search field of a grid with
    /// <c>ShowSearch</c> and presses Enter, and waits until the grid has the new search and the app has answered. An
    /// empty text clears the search. Throws when the grid has no search field.</summary>
    public async Task SearchAsync(string text)
    {
        await Ready.MarkedAsync(Root);
        var search = Root.Locator(":scope > [data-part=toolbar] [data-part=search]");
        if (await search.CountAsync() == 0)
        {
            throw new InvalidOperationException("The grid has no search field; set ShowSearch to add one.");
        }

        // Searching for the text the grid already has raises no change, so there's nothing for the app to answer.
        var changes = (await search.GetAttributeAsync("data-value") ?? "") != text.Trim();
        await Commit.CountedAsync(Root, "data-commits", async () =>
        {
            var input = search.Locator("input");
            await input.FillAsync(text);
            await input.PressAsync("Enter");
            return changes;
        });
    }

    /// <summary>Presses the Add row button of a grid with a <c>NewItem</c>, whose <c>EditMode</c> is <c>Row</c> or
    /// <c>Form</c> and that has an <c>OnRowAdd</c>, or is <c>Batch</c> and has an <c>OnBatchSave</c>, and waits until
    /// the grid has opened the new row, in <see cref="NewRow"/>, or in a grid whose <c>EditMode</c> is <c>Form</c>, in
    /// the form's dialog. Throws when the grid offers no Add row button.</summary>
    public async Task AddRowAsync()
    {
        await Ready.MarkedAsync(Root);
        var button = Root.Locator(":scope > [data-part=toolbar] [data-part=add-row]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("The grid offers no Add row button; give it a NewItem, an editable "
                + "column, and either an EditMode of Row or Form with an OnRowAdd, or an EditMode of Batch with an "
                + "OnBatchSave.");
        }

        await AnsweredAsync(() => button.ClickAsync());
    }

    /// <summary>The row the user is adding, at the top of the rows, with a field for each editable cell and the row's
    /// Save and Cancel buttons; in a grid that edits in batches, the newest row added. A grid whose <c>EditMode</c> is
    /// <c>Form</c> opens its new row in the form's dialog instead.</summary>
    public ILocator NewRow => Table.Locator(":scope > tbody > tr[data-new]").First;

    /// <summary>Pastes this text at the cell under <paramref name="column"/> in the row <paramref name="row"/>
    /// matches, as Ctrl+V does, and waits until the grid has handled it. Tabs separate the cells
    /// and line breaks the rows, as a spreadsheet copies them. With a range of cells selected, the paste starts at the
    /// range's first cell, and one value fills the range. A grid whose <c>EditMode</c> is <c>Cell</c> takes a
    /// single value into that cell and saves it through <c>OnCellEdit</c> as a typed value. The text never goes through the
    /// system clipboard. Throws when the grid doesn't take pasted cells; only a grid that edits in batches or a cell at
    /// a time does.</summary>
    public async Task PasteAsync(GridRowMatch row, string column, string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        await Ready.MarkedAsync(Root);
        if (await Table.GetAttributeAsync("data-paste") is null)
        {
            throw new InvalidOperationException("The grid doesn't take pasted cells; set its EditMode to Batch or "
                + "Cell and give it an editable column.");
        }

        var cell = await CellAsync(row, column);
        await cell.FocusAsync();
        await AnsweredAsync(() => cell.EvaluateAsync(PasteText, text));
    }

    // Ctrl+V sends focus to the box the grid pastes into, which then gets the text as the browser would hand it over.
    private const string PasteText = """
        (cell, text) => {
            const keys = { key: 'v', ctrlKey: true, bubbles: true, cancelable: true };
            cell.dispatchEvent(new KeyboardEvent('keydown', keys));
            const data = new DataTransfer();
            data.setData('text/plain', text);
            const paste = new Event('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(paste, 'clipboardData', { value: data });
            cell.ownerDocument.activeElement.dispatchEvent(paste);
        }
        """;

    /// <summary>Selects the cells from the one under <paramref name="fromColumn"/> in the row <paramref name="fromRow"/>
    /// to a different one under <paramref name="toColumn"/> in the row <paramref name="toRow"/>, by clicking the first and
    /// Shift-clicking the second, then waits until the grid marks the range. In a virtualized grid, both rows must be
    /// drawn together.</summary>
    public async Task SelectCellsAsync(GridRowMatch fromRow, string fromColumn, GridRowMatch toRow, string toColumn)
    {
        // Finding the second row can scroll the first out of a virtualized grid, so the first cell is clicked before
        // the second row is found, and the range can't start from a row that has gone.
        var from = await CellAsync(fromRow, fromColumn);
        await from.ClickAsync();
        var to = await CellAsync(toRow, toColumn);
        if (await from.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The grid can't draw the rows with {fromRow} and {toRow} together, so "
                + "no range can span them.");
        }

        await to.ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Assertions.Expect(to).ToHaveAttributeAsync("aria-selected", "true");
    }

    /// <summary>The text of the selected range's cells, row by row, as Ctrl+C copies them; empty without a range.
    /// </summary>
    public async Task<IReadOnlyList<IReadOnlyList<string>>> SelectedCellsAsync()
    {
        await Lookup.InPageAsync(Table);
        return await Root.Locator(":scope > [data-part=copy] tr").EvaluateAllAsync<string[][]>(
            "rows => rows.map(row => [...row.cells].map(cell => cell.textContent))");
    }

    /// <summary>Presses Ctrl+Z (Cmd+Z on a Mac) in a grid whose <c>EditMode</c> is <c>Batch</c>, undoing its last
    /// typed edit, paste or fill down, and waits until the grid has handled it. The keys go to the row cell in focus,
    /// or to the first row's first cell when focus is elsewhere. Throws when the grid doesn't edit in batches, or when
    /// a cell's edit is open, since the keys then go to its field; save or cancel the edit first.</summary>
    public Task UndoAsync() => PressOnCellAsync("ControlOrMeta+z");

    /// <summary>Presses Ctrl+Y (Cmd+Y on a Mac) on the cell <see cref="UndoAsync"/> would use, redoing the last change
    /// it or Ctrl+Z undid, and waits until the grid has handled it. Throws when the grid doesn't edit in batches, or
    /// when a cell's edit is open.</summary>
    public Task RedoAsync() => PressOnCellAsync("ControlOrMeta+y");

    /// <summary>Presses Ctrl+D (Cmd+D on a Mac) in a grid whose <c>EditMode</c> is <c>Batch</c>, filling the selected
    /// range of cells down from its first row, and waits until the grid has handled it. Select the range first with
    /// <see cref="SelectCellsAsync"/>. Throws when the grid doesn't edit in batches, no range is selected, or a cell's
    /// edit is open.</summary>
    public Task FillDownAsync() => PressOnCellAsync("ControlOrMeta+d", needsRange: true);

    private async Task PressOnCellAsync(string keys, bool needsRange = false)
    {
        await Ready.MarkedAsync(Root);
        if (await Table.GetAttributeAsync("data-batch") is null)
        {
            throw new InvalidOperationException("The grid doesn't edit in batches; set its EditMode to Batch.");
        }

        if (await Table.Locator(":scope > tbody > tr > td > [data-part=editor]").CountAsync() > 0)
        {
            throw new InvalidOperationException("A cell's edit is open, and the keys would go to its field; save "
                + "or cancel the edit first.");
        }

        if (needsRange && await Table.GetAttributeAsync("data-cell-range") is null)
        {
            throw new InvalidOperationException("The grid has no range of cells selected; select one with "
                + "SelectCellsAsync first.");
        }

        // The grid takes these keys only on one of its row cells.
        const string Cells = ":scope > tbody > tr[data-part=row] > td[data-column]";
        if (await Table.Locator($"{Cells}:focus-within").CountAsync() == 0)
        {
            await Table.Locator(Cells).First.FocusAsync();
        }

        await AnsweredAsync(() => Root.Page.Keyboard.PressAsync(keys));
    }

    /// <summary>Presses Ctrl+C (Cmd+C on a Mac) on the grid's cell in focus and returns the text it copied, as
    /// tab-separated lines. The text is read from the copy as it happens, so the test needs no clipboard permission.
    /// Throws when nothing was copied, such as when focus isn't in a grid with <c>CellSelection</c>.</summary>
    public async Task<string> CopyAsync()
    {
        // Run on the grid, so that the window is its own when it's in an iframe.
        await Root.EvaluateAsync("""
            () => {
                window.tbCopied = null;
                addEventListener('copy', event => window.tbCopied = event.clipboardData.getData('text/plain'),
                    { once: true });
            }
            """);
        await Root.Page.Keyboard.PressAsync("ControlOrMeta+c");
        return await Root.EvaluateAsync<string?>("() => window.tbCopied")
            ?? throw new InvalidOperationException("Nothing was copied; focus a cell of a grid with CellSelection.");
    }

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, by
    /// double-clicking it as a user does, unless it's open already; runs
    /// <paramref name="fill"/> with the helpers scoped to the cell's field, which is named for its column, such as
    /// <c>cell =&gt; cell.NumberField("Length (km)").EnterAsync("12")</c>; then presses Enter in the field and waits
    /// until the grid has saved the edit, through <c>OnCellEdit</c> or, in a row or form edit, <c>OnRowEdit</c>, or
    /// shown why it can't. A grid that edits in batches keeps the edit as a change. Throws when the cell isn't
    /// editable.</summary>
    public async Task EditCellAsync(GridRowMatch row, string column, Func<TrailblazorPage, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Enter");

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, as
    /// <see cref="EditCellAsync"/> does, and runs <paramref name="fill"/>, but then presses
    /// Escape and waits until the grid has closed the edit, so the cell keeps its value. In a row or form edit,
    /// Escape cancels the whole row's edit. Throws when the cell isn't editable.</summary>
    public async Task CancelCellEditAsync(GridRowMatch row, string column, Func<TrailblazorPage, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Escape");

    private async Task EndCellEditAsync(GridRowMatch row, string column, Func<TrailblazorPage, Task> fill, string key)
    {
        await Ready.MarkedAsync(Root);
        var cell = await CellAsync(row, column);
        if (await cell.GetAttributeAsync("data-editable") is null)
        {
            throw new InvalidOperationException(
                $"The \"{column}\" cell of the row with {row} can't be edited. Its column must be Editable, and the "
                    + "grid's RowEditable, if it has one, must return true for the row.");
        }

        var rowKey = (await cell.Locator("xpath=parent::tr").GetAttributeAsync("data-key"))!;
        var id = (await cell.GetAttributeAsync("data-column"))!;
        var editor = RowByKey(rowKey).Locator($":scope > td[data-column=\"{id}\"] > [data-part=editor]")
            .Or(InForm($"[data-part=form] > [data-column=\"{id}\"] > [data-part=editor]"));
        if (await editor.CountAsync() == 0)
        {
            await cell.DblClickAsync();
        }

        await Assertions.Expect(editor).ToBeVisibleAsync();
        await Commit.CountedAsync(Root, "data-edits", async () =>
        {
            await fill(editor.Tb());
            await PressInEditAsync(rowKey, id, key);
            return true;
        });
    }

    // Focuses a field of the edit, preferring the one already focused, then one in the cell, then any in the row or
    // form, and presses the key there; an edit the fill already closed gets no key press. Enter on a field's own button
    // or list belongs to that field, so only an input or text area takes Enter.
    private async Task PressInEditAsync(string rowKey, string column, string key)
    {
        var focused = await Table.EvaluateAsync<string>("""
            (table, [rowKey, column, key]) => {
                const row = [...table.tBodies].flatMap(body => [...body.rows]).find(line => line.dataset.part === 'row'
                    && line.dataset.key === rowKey);
                const place = `[data-column="${CSS.escape(column)}"] > [data-part=editor]`;
                const editor = row?.querySelector(`:scope > td${place}`)
                    ?? table.closest('[data-part=grid]')
                        .querySelector(`:scope > dialog [data-part=form] > ${place}`);
                if (!editor) {
                    return 'closed';
                }

                const edit = editor.closest('[data-part=form], [data-tb-focus-root=edit]') ?? editor;
                const takes = key === 'Enter' ? 'input:not([type=hidden]), textarea'
                    : 'input:not([type=hidden]), textarea, button, [role=combobox], [tabindex]:not([tabindex="-1"])';
                const page = editor.ownerDocument;
                const fields = [page.activeElement, ...editor.querySelectorAll(takes), ...edit.querySelectorAll(takes)]
                    .filter(field => field?.matches(takes) && edit.contains(field) && !field.disabled);
                const field = fields.find(field => !['checkbox', 'radio'].includes(field.type)) ?? fields[0];
                if (!field) {
                    return 'none';
                }

                field.focus();
                return 'focused';
            }
            """, new[] { rowKey, column, key });
        if (focused == "none")
        {
            throw new InvalidOperationException("The edit has no field that takes Enter; save a row's edit with "
                + "EditRowAsync and SaveAsync.");
        }

        if (focused == "focused")
        {
            await Root.Page.Keyboard.PressAsync(key);
        }
    }

    /// <summary>In a grid whose <c>EditMode</c> is <c>Row</c> or <c>Form</c>, opens the row <paramref name="row"/>
    /// matches for editing, by double-clicking its first editable cell as a user does, unless it's open already. The
    /// edit it returns finds the row's fields, named for their columns, with <c>Tb()</c>, and saves or cancels the
    /// row. Throws when the row has no editable cell, or the grid edits cells one at a time;
    /// edit those with <see cref="EditCellAsync"/>.</summary>
    public async Task<TbGridRowEditLocator> EditRowAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var keyed = await FindRowAsync(row);
        var rowKey = (await keyed.GetAttributeAsync("data-key"))!;
        var cell = keyed.Locator(":scope > td[data-editable]").First;
        if (await cell.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The row with {row} has no editable cell. At least one column "
                + "must be Editable, and the grid's RowEditable, if it has one, must return true for the row.");
        }

        var rowSave = keyed.Locator(":scope > td > [data-part=row-actions] > [data-part=row-save]");
        var form = InForm("[data-part=form]");
        if (await rowSave.Or(form).CountAsync() == 0)
        {
            await cell.DblClickAsync();
        }

        var cellEditor = cell.Locator(":scope > [data-part=editor]");
        await Assertions.Expect(rowSave.Or(form).Or(cellEditor).First).ToBeVisibleAsync();
        if (await rowSave.CountAsync() > 0)
        {
            return new(keyed, rowSave, keyed.Locator(":scope > td > [data-part=row-actions] > [data-part=row-cancel]"),
                Root);
        }

        if (await form.CountAsync() > 0)
        {
            return new(form, InForm("[data-part=form-save]"), InForm("[data-part=form-cancel]"), Root);
        }

        await Commit.CountedAsync(Root, "data-edits", async () =>
        {
            await PressInEditAsync(rowKey, (await cell.GetAttributeAsync("data-column"))!, "Escape");
            return true;
        });
        throw new InvalidOperationException("The grid edits one cell at a time; edit it with EditCellAsync, or set "
            + "its EditMode to Row or Form.");
    }

    /// <summary>Clicks the Save changes button of a grid whose <c>EditMode</c> is <c>Batch</c>, and waits until the app
    /// has taken the changes or shown why it can't. Throws when the grid holds no changes or doesn't edit in
    /// batches; an edit still open doesn't count as a change until it ends.</summary>
    public async Task SaveChangesAsync()
    {
        var save = await BatchButtonAsync("save-changes");
        await Commit.WaitAsync(save, async () =>
        {
            await save.ClickAsync();
            return true;
        });
    }

    /// <summary>Clicks the Discard changes button of a grid whose <c>EditMode</c> is <c>Batch</c>, and waits until every
    /// cell shows its item's value again. Throws when the grid holds no changes or doesn't edit in batches;
    /// an edit still open doesn't count as a change until it ends.</summary>
    public async Task DiscardChangesAsync()
    {
        var discard = await BatchButtonAsync("discard-changes");
        await discard.ClickAsync();
        await Assertions.Expect(discard).ToHaveAttributeAsync("aria-disabled", "true");
    }

    private ILocator InForm(string selector) => Root.Locator($":scope > dialog {selector}");

    // A change that just landed enables the button only after the app re-renders, so wait briefly for that, then throw
    // if it's still disabled, since clicking a disabled button would wait forever.
    private async Task<ILocator> BatchButtonAsync(string part)
    {
        await Ready.MarkedAsync(Root);
        var button = Root.Locator($":scope > [data-part=batch-bar] [data-part={part}]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("The grid has no batch bar; set its EditMode to Batch.");
        }

        try
        {
            await Assertions.Expect(button).Not.ToHaveAttributeAsync("aria-disabled", "true", new() { Timeout = 2000 });
        }
        catch (PlaywrightException exception)
        {
            throw new InvalidOperationException("The grid holds no changes.", exception);
        }

        return button;
    }

    /// <summary>Opens the tree grid row this matches, with its button, and waits for its
    /// child rows to show, those <c>LoadChildren</c> loads included. A row already open stays open, and a row whose
    /// children turn out to be none loses its button.</summary>
    public Task ExpandAsync(GridRowMatch row) => SetExpandedAsync(row, true);

    /// <summary>Closes the tree grid row this matches, with its button, and waits for its
    /// child rows to hide. A row already closed stays closed.</summary>
    public Task CollapseAsync(GridRowMatch row) => SetExpandedAsync(row, false);

    /// <summary>Opens the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, and waits for its rows to show, including those a <c>DataProvider</c> that groups the rows loads for
    /// it. Name the groups it sits in first, outermost first, when its heading shows under more than one. A group
    /// already open stays open.</summary>
    public Task ExpandGroupAsync(params string[] path) => SetGroupOpenAsync(path, true);

    /// <summary>Closes the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, and waits for its rows to hide. Name the groups it sits in first, outermost first, when its heading
    /// shows under more than one. A group already closed stays closed.</summary>
    public Task CollapseGroupAsync(params string[] path) => SetGroupOpenAsync(path, false);

    // A heading is found by its name and those of the headings above it, level by level.
    private const string GroupsNamed = $$"""
        (rows, path) => {
            const above = [];
            const found = [];
            rows.forEach((row, at) => {
                above.length = Math.min(above.length, Number(row.dataset.level) - 1);
                const name = row.querySelector('[data-part=group-toggle] > span:not([aria-hidden])');
                above.push(name ? ({{Lookup.Name}})(name) : '');
                const tail = above.slice(-path.length);
                if (tail.length === path.length && tail.every((part, index) => part === path[index])) {
                    found.push(at);
                }
            });
            return found;
        }
        """;

    private async Task SetGroupOpenAsync(string[] path, bool open)
    {
        await Ready.MarkedAsync(Root);
        var rows = Table.Locator(":scope > tbody > tr[data-part=group]");
        var found = await rows.EvaluateAllAsync<int[]>(GroupsNamed, path);
        var named = string.Join(" > ", path);
        var toggle = found.Length == 1 ? rows.Nth(found[0]).Locator("[data-part=group-toggle]")
            : throw new InvalidOperationException(found.Length == 0 ? $"No group is headed \"{named}\"."
                : $"{found.Length} groups are headed \"{named}\"; name the groups it sits in first.");
        await SetToggleAsync(toggle, open);
    }

    private async Task SetToggleAsync(ILocator toggle, bool open)
    {
        var wanted = open ? "true" : "false";
        if (await toggle.GetAttributeAsync("aria-expanded") != wanted)
        {
            await AnsweredAsync(() => toggle.ClickAsync());
        }

        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-expanded", wanted);
    }

    private async Task SetExpandedAsync(GridRowMatch row, bool expanded)
    {
        var found = await FindRowAsync(row);
        var wanted = expanded ? "true" : "false";
        if (await found.GetAttributeAsync("aria-expanded") != wanted)
        {
            var toggle = found.Locator("[data-part=tree-toggle]");
            if (await toggle.CountAsync() == 0 && await found.Locator(DetailToggle).CountAsync() > 0)
            {
                throw new InvalidOperationException($"The row with {row} has details rather than child rows; use "
                    + "ExpandDetailsAsync and CollapseDetailsAsync.");
            }

            await Lookup.PartAsync(toggle, $"The row with {row} has no child rows to show; a tree grid's row needs "
                + "children from its ChildrenSelector or LoadChildren.");
            await AnsweredAsync(() => toggle.ClickAsync());
        }

        if (!expanded)
        {
            await Assertions.Expect(found).ToHaveAttributeAsync("aria-expanded", wanted);
            return;
        }

        // A lazy row is busy while its children load, and one that loaded none has no aria-expanded at all. The busy
        // check waits for the click's render first, or it could pass before the load starts.
        await Assertions.Expect(found).Not.ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(found).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    private const string DetailToggle = ":scope > td > [data-part=detail-toggle]";

    /// <summary>Opens the details of the row this matches, with the row's button, as a user does, and waits until the
    /// app's <c>ExpandedItemsChanged</c> has run. Details already open stay open. Throws for a grid without a
    /// <c>DetailTemplate</c>.</summary>
    public Task ExpandDetailsAsync(GridRowMatch row) => SetDetailsExpandedAsync(row, true);

    /// <summary>Closes the details of the row this matches, with the row's button, and waits until the app's
    /// <c>ExpandedItemsChanged</c> has run. Details already closed stay closed. Throws for a grid without a
    /// <c>DetailTemplate</c>.</summary>
    public Task CollapseDetailsAsync(GridRowMatch row) => SetDetailsExpandedAsync(row, false);

    /// <summary>Whether the details of the row this matches are open. Throws for a grid without a <c>DetailTemplate</c>.
    /// </summary>
    public async Task<bool> IsShowingDetailsAsync(GridRowMatch row) =>
        await (await DetailToggleAsync(row)).GetAttributeAsync("aria-expanded") == "true";

    /// <summary>The open details of the row this matches. Call <c>Tb()</c> on them to find components inside. Throws
    /// while they're closed; open them with <see cref="ExpandDetailsAsync"/>.</summary>
    public async Task<ILocator> DetailsAsync(GridRowMatch row) =>
        await (await DetailToggleAsync(row)).GetAttributeAsync("aria-controls") is { } id
            ? Table.Locator($":scope > tbody > tr[id='{id}'] > td")
            : throw new InvalidOperationException($"The details of the row with {row} are closed; open them with "
                + "ExpandDetailsAsync.");

    private async Task<ILocator> DetailToggleAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var toggle = (await FindRowAsync(row)).Locator(DetailToggle);
        return await toggle.CountAsync() > 0 ? toggle
            : throw new InvalidOperationException("The grid's rows have no details; give it a DetailTemplate.");
    }

    private async Task SetDetailsExpandedAsync(GridRowMatch row, bool expanded) =>
        await SetToggleAsync(await DetailToggleAsync(row), expanded);

    /// <summary>Moves the row <paramref name="row"/> matches to <paramref name="index"/>
    /// among all the rows, on every page, through its handle's menu as a user would: Move to start or Move to end for
    /// the first or last place, else Move up or Move down a place at a time, so <c>CanMove</c> and
    /// <c>OnMove</c> see each step. Waits for each step's answer, and a step the app doesn't make ends the move. The
    /// row must be on the page shown, and the grid shows the page it lands on. Throws when the rows can't move,
    /// <paramref name="index"/> is past the last row, or the menu has a step turned off, as it is for a move
    /// <c>CanMove</c> refuses; the steps made before it are kept.</summary>
    public async Task MoveRowAsync(GridRowMatch row, int index)
    {
        var found = await FindRowAsync(row);
        await HandleMoves.MoveAsync(Root, Handle(found), () => PlaceAsync(found),
            async () => int.Parse(await Table.GetAttributeAsync("data-count") ?? "0", CultureInfo.InvariantCulture),
            index, row.Name);
    }

    /// <summary>Clicks the row this matches, on the cell whose text it matched, or on its first data cell when it
    /// matched the key, away from the row's controls: the grid raises <c>OnRowClick</c> and, with
    /// <c>RowClickSelects</c>, selects the row.</summary>
    public async Task ClickRowAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var found = await FindRowAsync(row);
        var cells = row.Text is { } text
            ? found.Locator(":scope > td").Filter(new() { HasTextRegex = new($"^\\s*{Regex.Escape(text)}\\s*$") })
                .Or(found.Locator($"xpath=./td[{CutText(text)}]"))
            : found.Locator(":scope > td[data-column]");
        await AnsweredAsync(() => cells.First.ClickAsync());
    }

    // A row, header or filter shows the user's change before the app's callbacks run, so the helpers wait for the
    // grid's count of the changes the app has answered.
    private Task AnsweredAsync(Func<Task> act) => Commit.CountedAsync(Root, "data-commits", async () =>
    {
        await act();
        return true;
    });

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the top half of the row
    /// <paramref name="target"/> matches, to move it just before that row, and waits for the app's answer. In a tree
    /// grid it drops on the row's top edge, which goes before the row or where the grid's <c>TreeMovePositions</c> and
    /// <c>TreeRowMovePositions</c> send that edge. Both rows must be on the page shown.</summary>
    public Task DragRowBeforeAsync(GridRowMatch row, GridRowMatch target) => DragRowAsync(row, target, 0.1f);

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the bottom half of the row
    /// <paramref name="target"/> matches, to move it just after that row, and waits for the app's answer. In a tree
    /// grid it drops on the row's bottom edge, which goes after the row, above the first child of an open row, or
    /// where the grid's <c>TreeMovePositions</c> and <c>TreeRowMovePositions</c> send that edge. Both rows must be on
    /// the page shown.</summary>
    public Task DragRowAfterAsync(GridRowMatch row, GridRowMatch target) => DragRowAsync(row, target, 0.9f);

    /// <summary>Drags the tree grid row <paramref name="row"/> matches by its handle onto the middle of the row
    /// <paramref name="target"/> matches, to move it into that row, or where the grid's <c>TreeMovePositions</c> and
    /// <c>TreeRowMovePositions</c> send the middle, and waits for the app's answer. Both rows must be showing. Throws
    /// for a grid that isn't a tree grid with an <c>OnTreeMove</c>.</summary>
    public Task DragRowIntoAsync(GridRowMatch row, GridRowMatch target) => DragRowAsync(row, target, 0.5f);

    /// <summary>Moves the tree grid row <paramref name="row"/> matches up past its neighbor, choosing Move up from its
    /// handle's menu as a user would, and waits for the app's answer. Throws when the rows can't move, or the menu
    /// doesn't offer the move or has it turned off.</summary>
    public Task MoveRowUpAsync(GridRowMatch row) => MoveTreeRowAsync(row, "up");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches down past its neighbor, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowDownAsync(GridRowMatch row) => MoveTreeRowAsync(row, "down");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches into the row above it, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowInAsync(GridRowMatch row) => MoveTreeRowAsync(row, "in");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches out of its parent, from its handle's menu, as
    /// <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowOutAsync(GridRowMatch row) => MoveTreeRowAsync(row, "out");

    /// <summary>Moves the row <paramref name="row"/> matches to the end of the list labeled <paramref name="list"/> in
    /// the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, through the row's handle's menu as a
    /// user would, and waits for the app's answer. The row must be on the page shown. Throws when the rows can't move
    /// or no other list in the group has that label.</summary>
    public async Task MoveRowToListAsync(GridRowMatch row, string list)
    {
        var found = await FindRowAsync(row);
        // A row that can't move has no place, which throws the reason.
        await PlaceAsync(found);
        await HandleMoves.ChooseListAsync(Root, Handle(found), row.Name, list);
    }

    /// <summary>Drags the row <paramref name="row"/> matches by its handle into the list labeled
    /// <paramref name="list"/> in the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, onto the
    /// first half of the item <paramref name="before"/> (in a grid, the row with a cell that reads it; in a tree view,
    /// onto the top edge of the row with that text) to land just before it, or past that list's last item when
    /// <paramref name="before"/> is null, and waits for the app's answer. The row must be on the page shown. Throws
    /// when this grid's rows or the other list can't take part in the move, when no other list in the group has that
    /// label, or when the item <paramref name="before"/> isn't there.</summary>
    public async Task DragRowToListAsync(GridRowMatch row, string list, string? before = null)
    {
        var found = await FindRowAsync(row);
        await PlaceAsync(found);
        await HandleMoves.DragToListAsync(scope, Root, Root, Table.Locator(":scope > tbody[data-sortable]"),
            Handle(found), row.Name, list, before);
    }

    // The menu's items are found by their data-move, whatever the app's labels call them.
    private async Task MoveTreeRowAsync(GridRowMatch row, string step)
    {
        var trigger = await TreeHandleAsync(row);
        await HandleMoves.ChooseAsync(Root, trigger, row.Name, async menu =>
        {
            var choice = menu.Locator($"[role=menuitem][data-move={step}]");
            return await choice.CountAsync() > 0 ? choice : throw new InvalidOperationException(
                $"The handle of the row with {row} doesn't offer that move, which the grid's TreeMovePositions doesn't "
                + "allow.");
        });
    }

    private async Task<ILocator> TreeHandleAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var trigger = Handle(await FindRowAsync(row));
        return await Table.Locator(":scope > tbody[data-move-positions]").CountAsync() > 0
            && await trigger.CountAsync() > 0 ? trigger : throw new InvalidOperationException("The tree grid's rows "
                + "can't move: it needs an OnTreeMove and a ChildrenSelector, and mustn't be sorted.");
    }

    // A tree grid's script decides where the drop goes from where on the row it lands, so the drag lands there and
    // waits for an answer only when the script marked a row to drop on.
    private async Task DragRowAsync(GridRowMatch row, GridRowMatch target, float at)
    {
        await Ready.MarkedAsync(Root);
        if (at == 0.5f || await Table.Locator(":scope > tbody[data-move-positions]").CountAsync() > 0)
        {
            var trigger = await TreeHandleAsync(row);
            var onto = await FindRowAsync(target);
            await onto.EvaluateAsync("row => row.scrollIntoView({ block: 'center' })");
            await trigger.ScrollIntoViewIfNeededAsync();
            var start = (await trigger.BoundingBoxAsync())!;
            await Commit.CountedAsync(Root, "data-commits", () => PointerDrag.DragAsync(scope.Page, start,
                async () => (await onto.BoundingBoxAsync())!, at, alongSource: true,
                landing: async () => await Table.Locator(":scope > tbody > tr[data-drop]").CountAsync() > 0));
            return;
        }

        await DragFlatRowAsync(row, target, before: at < 0.5f);
    }

    private async Task DragFlatRowAsync(GridRowMatch row, GridRowMatch target, bool before)
    {
        var (source, onto) = (await FindRowAsync(row), await FindRowAsync(target));
        if (await source.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The grid can't draw the rows with {row} and {target} together, so "
                + "one can't be dragged onto the other.");
        }

        await HandleMoves.DragAsync(Root, Root, Handle(source), onto, before, await PlaceAsync(source),
            await PlaceAsync(onto), row.Name);
    }

    private static ILocator Handle(ILocator row) =>
        row.Locator(":scope > td > [data-part=handle] > [aria-haspopup=menu]");

    private static async Task<int> PlaceAsync(ILocator row) => int.Parse(await row.GetAttributeAsync("data-index")
        ?? throw new InvalidOperationException("The grid's rows can't move: it needs an OnMove and in-memory "
            + "Items, and mustn't be sorted, filtered or grouped. A tree grid's rows move with OnTreeMove and the "
            + "tree helpers, such as DragRowIntoAsync and MoveRowInAsync."), CultureInfo.InvariantCulture);

    /// <summary>Sorts the rows by this column alone, ascending or descending, clicking its header until it shows that
    /// order, and waits for a <c>DataProvider</c>'s rows. Throws for a column that isn't <c>Sortable</c>.</summary>
    public async Task SortAsync(string column, bool descending = false)
    {
        await Ready.MarkedAsync(Root);
        var header = await HeaderAsync(column);
        var sort = header.Locator("[data-part=sort]");
        var wanted = descending ? "descending" : "ascending";
        // A plain click sorts by the column alone; after that it reverses the order, then stops sorting by the column.
        const string state = "header => `${header.getAttribute('aria-sort')}|${header.closest('thead')"
            + ".querySelectorAll('[data-part=sort-order]').length}`";
        for (var clicks = 0; clicks < 4; clicks++)
        {
            var before = await header.EvaluateAsync<string>(state);
            if (before == $"{wanted}|0")
            {
                break;
            }

            await Lookup.PartAsync(sort, $"The \"{column}\" column can't be sorted; make it Sortable.");
            await AnsweredAsync(() => sort.ClickAsync());
        }

        await Assertions.Expect(header).ToHaveAttributeAsync("aria-sort", wanted);
        await WaitForRowsAsync();
    }

    /// <summary>Selects the row this matches, with its checkbox or radio button. Throws when the grid has no
    /// <c>SelectionMode</c>, or <c>RowSelectable</c> returns false for the row.</summary>
    public async Task SelectAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var found = await FindRowAsync(row);
        var box = found.Locator("[data-part=select] input");
        await Lookup.PartAsync(box, "The grid's rows can't be selected; set its SelectionMode.");
        // A row already selected raises no change for the app to answer.
        var changes = !await box.IsCheckedAsync();
        await ThrowIfFixedAsync(box, row, changes);
        await Commit.CountedAsync(Root, "data-commits", async () =>
        {
            await box.CheckAsync();
            return changes;
        });
        await Assertions.Expect(found).ToHaveAttributeAsync("data-selected", "");
    }

    private static async Task ThrowIfFixedAsync(ILocator box, GridRowMatch row, bool changes)
    {
        if (changes && await box.IsDisabledAsync())
        {
            throw new InvalidOperationException($"The row with {row} can't be selected or unselected: the grid's "
                + "RowSelectable returns false for it.");
        }
    }

    /// <summary>Unselects the row this matches, with its checkbox, if it's selected. Throws when the grid's
    /// <c>SelectionMode</c> isn't <c>Multiple</c>, or <c>RowSelectable</c> returns false for the row.</summary>
    public async Task UnselectAsync(GridRowMatch row)
    {
        await Ready.MarkedAsync(Root);
        var found = await FindRowAsync(row);
        var box = found.Locator("[data-part=select] input[type=checkbox]");
        await Lookup.PartAsync(box, "The grid's rows can't be unselected; set its SelectionMode to Multiple.");
        // A row already unselected raises no change for the app to answer.
        var changes = await box.IsCheckedAsync();
        await ThrowIfFixedAsync(box, row, changes);
        await Commit.CountedAsync(Root, "data-commits", async () =>
        {
            await box.UncheckAsync();
            return changes;
        });
        await Assertions.Expect(found).Not.ToHaveAttributeAsync("data-selected", "");
    }

    /// <summary>Checks the header's checkbox, unless it's checked already, as a user does: it selects every row on the
    /// page, or every row that matches when the grid binds <c>AllMatching</c> or sets <c>SelectAllPages</c>. The grid
    /// needs <c>SelectionMode.Multiple</c> and, with a <c>DataProvider</c> and <c>Virtualize</c>, <c>AllMatching</c>.
    /// Throws when no row can be selected.</summary>
    public async Task SelectAllAsync()
    {
        await Ready.MarkedAsync(Root);
        var box = Table.Locator(":scope > thead [data-part=select-all]");
        await Lookup.PartAsync(box, "The grid has no checkbox that selects every row; set its SelectionMode to "
            + "Multiple, and with a DataProvider and Virtualize, bind AllMatching.");
        try
        {
            // A DataProvider's rows may still be loading.
            await Assertions.Expect(box).ToBeEnabledAsync();
        }
        catch (PlaywrightException exception)
        {
            throw new InvalidOperationException("The header's checkbox is disabled: the grid shows no rows, or "
                + "RowSelectable returns false for all of them.", exception);
        }

        var changes = !await box.IsCheckedAsync();
        await Commit.CountedAsync(Root, "data-commits", async () =>
        {
            await box.CheckAsync();
            return changes;
        });
        await Assertions.Expect(box).ToBeCheckedAsync();
    }

    /// <summary>Filters the column with this title by this text, then waits for a <c>DataProvider</c>'s rows. In the
    /// filter row it types the text and presses Enter, so a text filter applies without waiting for typing to pause;
    /// in a filter menu it types the text as the value and applies the menu. For a text or number filter; choose a
    /// row's choice filter with <c>page.Tb().Select("Filter Status")</c>, a list filter's choices with
    /// <see cref="FilterChoicesAsync"/>, or a date column's range with <see cref="FilterDatesAsync"/>. Empty text
    /// clears the filter.</summary>
    public async Task FilterAsync(string column, string text)
    {
        await Ready.MarkedAsync(Root);
        var menu = Menu(column);
        if (await menu.CountAsync() > 0)
        {
            var panel = await OpenAsync(menu);
            await RemoveSecondConditionAsync(panel);
            var first = panel.Locator("[data-part=filter-condition]").First;
            await (await first.CountAsync() > 0 ? first.Locator(ValueSelector) : panel.Locator(ValueSelector))
                .FillAsync(text);
            await ApplyAsync(panel);
            return;
        }

        var cell = FilterCell(await ColumnIdAsync(column));
        var input = cell.Locator("input");
        await Lookup.PartAsync(input, $"The \"{column}\" column has no filter; make it Filterable.");
        // The cell shows the filter the grid applied, as invariant text, in the render that starts loading its rows. A
        // number box holds invariant text too, but rewrites what was typed, such as .5 as 0.5.
        var applied = text.Length == 0 ? null : await input.GetAttributeAsync("type") == "number"
            && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(CultureInfo.InvariantCulture) : text;
        // The filter the grid already has raises no change for the app to answer.
        var changes = await cell.GetAttributeAsync("data-value") != applied;
        await Commit.CountedAsync(Root, "data-commits", async () =>
        {
            await input.FillAsync(text);
            await input.PressAsync("Enter");
            return changes;
        });
        if (applied is null)
        {
            await Assertions.Expect(cell).Not.ToHaveAttributeAsync("data-value", new Regex(""));
        }
        else
        {
            await Assertions.Expect(cell).ToHaveAttributeAsync("data-value", applied);
        }

        await WaitForRowsAsync();
    }

    /// <summary>In the filter menu of the column with this title, chooses the condition with this name, such as
    /// "At least", types the text as the value, unless the condition takes none, applies the menu, and waits for a
    /// <c>DataProvider</c>'s rows. A second condition the menu holds is removed first.</summary>
    public async Task FilterAsync(string column, string condition, string text)
    {
        await Ready.MarkedAsync(Root);
        var panel = await OpenAsync(Menu(column));
        await RemoveSecondConditionAsync(panel);
        await SetConditionAsync(panel, 0, condition, text);
        await ApplyAsync(panel);
    }

    /// <summary>In the filter menu of the column with this title, chooses the range condition with this name, such as
    /// "Between", types the range's start and end, applies the menu, and waits for a <c>DataProvider</c>'s rows. A
    /// second condition the menu holds is removed first.</summary>
    public async Task FilterAsync(string column, string condition, string from, string to)
    {
        await Ready.MarkedAsync(Root);
        var panel = await OpenAsync(Menu(column));
        await RemoveSecondConditionAsync(panel);
        await SetConditionAsync(panel, 0, condition, from);
        await panel.Locator("[data-part=filter-condition]").First.Locator(ValueSelector).Nth(1).FillAsync(to);
        await ApplyAsync(panel);
    }

    /// <summary>In the filter menu of the column with this title, sets two conditions, each named as the menu shows
    /// it and with its value unless it takes none, joins them by And or Or, applies the menu, and waits for a
    /// <c>DataProvider</c>'s rows.</summary>
    public async Task FilterAsync(string column, string condition, string text, FilterJoin join,
        string secondCondition, string secondText)
    {
        await Ready.MarkedAsync(Root);
        var panel = await OpenAsync(Menu(column));
        if (await panel.Locator("[data-part=filter-add-condition]").CountAsync() > 0)
        {
            await panel.Locator("[data-part=filter-add-condition]").ClickAsync();
            // The grid then moves focus to the second condition, which mustn't land while a value is being typed.
            await Assertions.Expect(panel.Locator("[data-part=filter-condition]").Nth(1).Locator("[role=combobox]"))
                .ToBeFocusedAsync();
        }

        await SetConditionAsync(panel, 0, condition, text);
        await panel.Locator("[data-part=filter-join] input[type=radio]").Nth(join == FilterJoin.Or ? 1 : 0)
            .CheckAsync();
        await SetConditionAsync(panel, 1, secondCondition, secondText);
        await ApplyAsync(panel);
    }

    private static async Task RemoveSecondConditionAsync(ILocator panel)
    {
        if (await panel.Locator("[data-part=filter-remove-condition]").CountAsync() > 0)
        {
            await panel.Locator("[data-part=filter-remove-condition]").ClickAsync();
            // The grid then moves focus back to Add a condition, which mustn't land while a value is being typed.
            await Assertions.Expect(panel.Locator("[data-part=filter-add-condition]")).ToBeFocusedAsync();
        }
    }

    private async Task SetConditionAsync(ILocator panel, int index, string condition, string text)
    {
        var part = panel.Locator("[data-part=filter-condition]").Nth(index);
        await new TbSelectLocator(scope, part.Locator("[role=combobox]")).ChooseAsync(condition);
        if (await part.Locator(ValueSelector).CountAsync() > 0)
        {
            await part.Locator(ValueSelector).First.FillAsync(text);
        }
    }

    /// <summary>Leaves exactly these choices picked in the list filter of the column with this title, naming each as
    /// the filter shows it; pass none to clear the filter. Works with the filter row's multiple select and with a
    /// filter menu's checkboxes, such as a date column's Blank, and then applies the menu. A date column's range stays
    /// as it is, unless the choices include Not blank, which clears it. Then it waits for a <c>DataProvider</c>'s rows.
    /// </summary>
    public async Task FilterChoicesAsync(string column, params string[] choices)
    {
        await Ready.MarkedAsync(Root);
        var menu = Menu(column);
        if (await menu.CountAsync() == 0)
        {
            var cell = FilterCell(await ColumnIdAsync(column));
            // Clearing first leaves only the choices asked for; the filter's value goes in the same render.
            if (await cell.GetAttributeAsync("data-value") is not null)
            {
                await AnsweredAsync(() => cell.Locator("[data-part=clear]").ClickAsync());
                await Assertions.Expect(cell).Not.ToHaveAttributeAsync("data-value", new Regex(""));
            }

            if (choices.Length > 0)
            {
                await new TbSelectLocator(scope, cell.Locator("[role=combobox]")).ChooseAsync(choices);
            }

            await WaitForRowsAsync();
            return;
        }

        // A menu without checkboxes isn't a list, so reject it before opening the menu.
        var labels = await menu.Locator("[data-part=panel] label:has(input[type=checkbox])").AllAsync();
        if (labels.Count == 0)
        {
            throw new InvalidOperationException(
                $"The \"{column}\" column's filter isn't a list; give the column FilterChoices.");
        }

        var names = new List<string>();
        foreach (var label in labels)
        {
            names.Add((await label.TextContentAsync() ?? "").Trim());
        }

        if (choices.FirstOrDefault(choice => !names.Contains(choice)) is { } missing)
        {
            throw new InvalidOperationException($"The \"{column}\" column's filter has no choice \"{missing}\".");
        }

        var panel = await OpenAsync(menu);
        for (var at = 0; at < labels.Count; at++)
        {
            var check = choices.Contains(names[at]);
            await Ticks.SetAsync(labels[at].Locator("input"), check);
        }

        await ApplyAsync(panel);
    }

    /// <summary>Filters the date column with this title to the dates from <paramref name="from"/> to
    /// <paramref name="to"/>, both included; null leaves that end open, and two nulls clear the range. In the filter
    /// row it types the dates, and in a filter menu it applies the menu too. A checked Blank stays, and a checked Not
    /// blank gives way to the range. Then it waits for a <c>DataProvider</c>'s rows.</summary>
    public async Task FilterDatesAsync(string column, DateOnly? from, DateOnly? to)
    {
        await Ready.MarkedAsync(Root);
        var menu = Menu(column);
        var inMenu = await menu.CountAsync() > 0;
        var filter = inMenu ? menu : FilterCell(await ColumnIdAsync(column));
        var range = filter.Locator(".tb-date-range__boxes");
        // Looked for before the menu opens, so a column of another kind throws at once.
        if (await range.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The \"{column}\" column has no date range filter. Make a date column "
                + "Filterable; for another kind of column, use FilterAsync or FilterChoicesAsync.");
        }

        var dates = new TbDateRangePickerLocator(scope, range);
        if (!inMenu)
        {
            await dates.ChooseAsync(from, to);
            await WaitForRowsAsync();
            return;
        }

        var panel = await OpenAsync(menu);
        await dates.ChooseAsync(from, to);
        await ApplyAsync(panel);
    }

    private const string ValueSelector =
        "[data-part=input]:not([role=combobox]):not([type=checkbox]):not([type=radio])";

    private ILocator Menu(string column) => Header(column).Locator("[data-part=filter-menu]");

    private ILocator FilterCell(string? column) =>
        Table.Locator($":scope > thead [data-part=filter][data-column=\"{column}\"]");

    private static async Task<ILocator> OpenAsync(ILocator menu)
    {
        // A date column's menu holds its range picker's panel too.
        var panel = menu.Locator("[data-part=panel]").First;
        await menu.Locator("button").First.ClickAsync();
        await Assertions.Expect(panel).ToBeVisibleAsync();
        return panel;
    }

    // Applying closes the menu in the render that starts loading the rows.
    private async Task ApplyAsync(ILocator panel)
    {
        if (await panel.Locator("[data-part=filter-apply]").CountAsync() == 0)
        {
            throw new InvalidOperationException("The column's filter is a template; use the controls it draws.");
        }

        await AnsweredAsync(() => panel.Locator("[data-part=filter-apply]").ClickAsync());
        await Assertions.Expect(panel).ToBeHiddenAsync();
        await WaitForRowsAsync();
    }

    /// <summary>The page the grid shows, counting from 1; 1 when its pager shows no page buttons, or it has no pager.
    /// </summary>
    public async Task<int> PageAsync()
    {
        await Ready.MarkedAsync(Root);
        var pages = Root.Locator(":scope > [data-part=pager] nav");
        return await pages.CountAsync() == 0 ? 1
            : int.Parse((await pages.GetAttributeAsync("data-page"))!, CultureInfo.InvariantCulture);
    }

    /// <summary>The pager's summary of the rows shown, such as "1–10 of 42", or null when the grid has no pager.
    /// </summary>
    public async Task<string?> RangeTextAsync()
    {
        await Ready.MarkedAsync(Root);
        var summary = Root.Locator(":scope > [data-part=pager] > [data-part=summary]");
        return await summary.CountAsync() == 0 ? null : (await summary.TextContentAsync())!.Trim();
    }

    /// <summary>Goes to this page of the rows and waits until it is current and a <c>DataProvider</c>'s rows have
    /// loaded.</summary>
    public async Task GoToPageAsync(int number)
    {
        await new TbPaginationLocator(Root.Locator(":scope > [data-part=pager]"), null).GoToPageAsync(number);
        await WaitForRowsAsync();
    }

    /// <summary>The columns' titles, in the order they show.</summary>
    public async Task<IReadOnlyList<string>> ColumnsAsync()
    {
        await Lookup.InPageAsync(Table);
        return await Table.Locator(":scope > thead > tr > th[data-title]")
            .EvaluateAllAsync<string[]>("headers => headers.map(header => header.dataset.title)");
    }

    /// <summary>The text of the totals row's cell under the column with this title, such as <c>"Sum 42.1"</c>, or
    /// null when the column shows no total.</summary>
    public async Task<string?> TotalAsync(string column)
    {
        var key = await ColumnIdAsync(column);
        var texts = await TotalTextsAsync(Table.Locator(
            $":scope > tfoot > [data-part=totals] > td[data-column=\"{key}\"]"));
        return TotalText(string.Join(' ', texts));
    }

    /// <summary>The text of each open group's totals cell under the column with this title, in the order the groups
    /// show, with null for a group that shows no total there. The grid shows these rows with <c>GroupTotals</c>.
    /// </summary>
    public async Task<IReadOnlyList<string?>> GroupTotalsAsync(string column)
    {
        var key = await ColumnIdAsync(column);
        var texts = await TotalTextsAsync(Table.Locator(
            $":scope > tbody > [data-part=group-totals] > td[data-column=\"{key}\"]"));
        return [.. texts.Select(TotalText)];
    }

    // The row's name for screen readers isn't part of the total.
    private static Task<string[]> TotalTextsAsync(ILocator cells) => cells.EvaluateAllAsync<string[]>("""
        cells => cells.map(cell => {
            const name = cell.querySelector('[data-part=totals-name]');
            return name ? cell.innerText.replace(name.innerText, '') : cell.innerText;
        })
        """);

    private static string? TotalText(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? null : string.Join(' ', words);
    }

    /// <summary>Resizes the column with this title to this many pixels by dragging its header's edge, and waits until
    /// the grid keeps the width and the app's <c>StateChanged</c> has run. The column stops at its <c>MinWidth</c>. A
    /// column that is already this wide stays as it is.</summary>
    public async Task ResizeColumnAsync(string column, double width)
    {
        var header = await ResizableHeaderAsync(column);
        var edge = header.Locator("[data-part=resize]");
        await header.ScrollIntoViewIfNeededAsync();
        var box = (await edge.BoundingBoxAsync())!;
        var by = width - (await header.BoundingBoxAsync())!.Width;
        // A drag of less than a pixel moves nothing, so the grid would have no change to answer.
        if (Math.Abs(by) < 1)
        {
            return;
        }

        var rtl = await RightToLeftAsync(header);
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
        // The render that counts the change also carries the width the grid keeps.
        await AnsweredAsync(async () =>
        {
            await scope.Page.Mouse.MoveAsync(x, y);
            await scope.Page.Mouse.DownAsync();
            await scope.Page.Mouse.MoveAsync(x + (float)(rtl ? -by : by), y, new() { Steps = 5 });
            await scope.Page.Mouse.UpAsync();
        });
    }

    /// <summary>Fits the column with this title to its heading, the rows drawn and its totals, by double-clicking its
    /// header's edge, and waits until the grid keeps the width and the app's <c>StateChanged</c> has run.</summary>
    public async Task FitColumnAsync(string column)
    {
        var header = await ResizableHeaderAsync(column);
        await AnsweredAsync(() => header.Locator("[data-part=resize]").DblClickAsync());
    }

    /// <summary>Resizes the column with this title with the keys: Alt+R on its header, then the key that widens it
    /// (Right, or Left in a right-to-left grid) this many times, or the other key for a negative number, then Enter.
    /// Each step is 16 pixels, and the column stops at its <c>MinWidth</c>. Waits until the grid keeps the width and
    /// the app's <c>StateChanged</c> has run.</summary>
    public async Task ResizeColumnWithKeysAsync(string column, int steps)
    {
        var header = await ResizableHeaderAsync(column);
        var (wider, narrower) =
            await RightToLeftAsync(header) ? ("ArrowLeft", "ArrowRight") : ("ArrowRight", "ArrowLeft");
        await AnsweredAsync(async () =>
        {
            // The header's menu button is in every resizable header, with cell navigation or without.
            await header.Locator("[data-part=column-menu] button").First.FocusAsync();
            await scope.Page.Keyboard.PressAsync("Alt+KeyR");
            for (var step = 0; step < Math.Abs(steps); step++)
            {
                await scope.Page.Keyboard.PressAsync(steps > 0 ? wider : narrower);
            }

            await scope.Page.Keyboard.PressAsync("Enter");
        });
    }

    private async Task<ILocator> ResizableHeaderAsync(string column)
    {
        await Ready.MarkedAsync(Root);
        var header = Header(column);
        return await header.Locator("[data-part=resize]").CountAsync() > 0 ? header
            : throw new InvalidOperationException($"The \"{column}\" column can't be resized; set the grid's "
                + "ResizableColumns and leave the column's Resizable on.");
    }

    private static Task<bool> RightToLeftAsync(ILocator header) =>
        header.EvaluateAsync<bool>("header => getComputedStyle(header).direction === 'rtl'");

    private ILocator Header(string column) =>
        Table.Locator($":scope > thead > tr > th[data-title=\"{column}\"]");

    private async Task<ILocator> HeaderAsync(string column)
    {
        await Lookup.PartAsync(Header(column), $"No column is titled \"{column}\".");
        return Header(column);
    }

    private async Task<string> ColumnIdAsync(string column) =>
        await (await HeaderAsync(column)).GetAttributeAsync("data-column") ?? "";
}

/// <summary>A <c>TbPagination</c>, found by its accessible name.</summary>
public sealed class TbPaginationLocator(ILocator scope, string? name)
{
    private ILocator Navigation => Scope.ByRole(scope, AriaRole.Navigation, name).And(scope.Locator(".tb-pagination"));

    /// <summary>The pagination.</summary>
    public ILocator Element => Navigation;

    /// <summary>The page shown.</summary>
    public async Task<int> PageAsync() =>
        int.Parse((await Navigation.GetAttributeAsync("data-page"))!, CultureInfo.InvariantCulture);

    /// <summary>The items the page holds, such as "21–40 of 340", or null for a pagination without a
    /// <c>TotalCount</c>.</summary>
    public async Task<string?> RangeTextAsync()
    {
        // Waiting for the current page it renders also waits for the pagination to be on the page.
        await Assertions.Expect(Navigation).ToHaveAttributeAsync("data-page", new Regex(@"^\d+$"));
        var summary = Navigation.Locator("[data-part=summary]");
        return await summary.CountAsync() == 0 ? null : (await summary.TextContentAsync())!.Trim();
    }

    /// <summary>Goes to this page and waits until it is current. A pagination showing its page box, with
    /// <c>Compact</c> or for lack of room, gets the number typed into the box; otherwise the page's button is clicked,
    /// after stepping toward it through the shown pages when it isn't among them. Buttons wait for the page to be
    /// interactive; links, from <c>PageHref</c>, are followed at once. Throws for a page past the last.</summary>
    public async Task GoToPageAsync(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        // Waiting for the current page and page count it renders also waits for the pagination to be on the page.
        await Assertions.Expect(Navigation).ToHaveAttributeAsync("data-page", new Regex(@"^\d+$"));
        var count = int.Parse((await Navigation.GetAttributeAsync("data-page-count"))!, CultureInfo.InvariantCulture);
        if (number > count)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number,
                $"The pagination{Scope.Called(name)} has {count} pages.");
        }

        var box = Navigation.Locator("[data-part=page-box] input");
        var pages = Navigation.Locator("[data-part=page]");
        // The current page typed again raises no change for the app to answer, so it ends here too.
        while (await CurrentAsync() is var current && current != number)
        {
            await FittedAsync();
            if (await box.CountAsync() > 0)
            {
                await GoAsync(number, async () =>
                {
                    await box.FillAsync(number.ToString(CultureInfo.InvariantCulture));
                    await box.PressAsync("Enter");
                });
                continue;
            }

            var shown = (await pages.AllInnerTextsAsync())
                .Select(shownPage => int.Parse(shownPage, CultureInfo.InvariantCulture)).ToList();
            // The page itself, or the shown page closest to it on the way there; with no page shown in between, as
            // with no siblings, the Next or Previous button.
            var between = shown.Where(step => number > current ? step > current && step < number
                : step < current && step > number).ToList();
            if (shown.Contains(number) || between.Count > 0)
            {
                var next = shown.Contains(number) ? number : number > current ? between.Max() : between.Min();
                await GoAsync(next, () => pages.Filter(new() { HasTextRegex = new Regex($"^{next}$") }).ClickAsync());
            }
            else
            {
                var step = Navigation.Locator(number > current ? "[data-part=next]" : "[data-part=previous]");
                await GoAsync(number > current ? current + 1 : current - 1, () => step.ClickAsync());
            }
        }
    }

    private async Task<int> CurrentAsync() =>
        int.Parse((await Navigation.GetAttributeAsync("data-page"))!, CultureInfo.InvariantCulture);

    // With little room a pagination shows fewer pages, or its page box, once its script has measured it, and again a
    // frame after a resize, so this waits for the fit to show before a page is chosen.
    private async Task FittedAsync()
    {
        await ReadyAsync();
        await Navigation.EvaluateAsync("pager => new Promise(done => requestAnimationFrame(() => setTimeout(done)))");
        await Assertions.Expect(Navigation).Not.ToHaveAttributeAsync("data-fitting", "");
    }

    // Blazor attaches its handlers once the page is interactive, so a button or the box waits for that; a link
    // navigates without it.
    private async Task ReadyAsync()
    {
        if (await Navigation.Locator("a[data-part=page]").CountAsync() == 0
            || await Navigation.Locator("[data-part=page-box]").CountAsync() > 0)
        {
            await Ready.MarkedAsync(Navigation);
        }
    }

    private async Task GoAsync(int number, Func<Task> act)
    {
        await ReadyAsync();
        // The page shown changes before the app's PageChanged runs, so the wait follows the count of finished changes.
        await Commit.CountedAsync(Navigation, "data-commits", async () =>
        {
            await act();
            return true;
        });
        await Assertions.Expect(Navigation)
            .ToHaveAttributeAsync("data-page", number.ToString(CultureInfo.InvariantCulture));
    }
}

// Scrolls through a virtualized list box, whose page holds only the options in view, each with its place.
internal static class LongList
{
    // Reads the options from the top as they're drawn, stopping once stop(name) is true, and gives each one's name and
    // whether it's chosen.
    private const string Walk = $$"""
        async (list, stop) => {
            const name = {{Lookup.Name}};
            const read = new Map();
            let count = list.dataset.count;
            let wanted = 0;
            let since = performance.now();
            for (;;) {
                // A filter answered meanwhile gives the options other places.
                if (count !== list.dataset.count) {
                    count = list.dataset.count;
                    read.clear();
                }

                const drawn = [...list.querySelectorAll('[role=option][data-index]')];
                for (const option of drawn) {
                    const found = { name: name(option), chosen: option.getAttribute('aria-selected') === 'true' };
                    read.set(Number(option.dataset.index), found);
                    if (stop(found.name)) {
                        option.scrollIntoView({ block: 'nearest' });
                        return [found];
                    }
                }

                let next = 0;
                while (read.has(next)) next++;
                if (next >= Number(count)) {
                    return [...read].sort(([one], [other]) => one - other).map(([, found]) => found);
                }

                if (next !== wanted) {
                    wanted = next;
                    since = performance.now();
                } else if (performance.now() - since > 5000) {
                    throw new Error(`The list didn't draw option ${next + 1}.`);
                }

                // Focus arriving late can scroll the list back, so it scrolls again when nothing is drawn for a while.
                const changed = new Promise(resolve => {
                    const done = () => {
                        watch.disconnect();
                        clearTimeout(timer);
                        resolve();
                    };
                    const timer = setTimeout(done, 500);
                    const watch = new MutationObserver(done);
                    watch.observe(list, { childList: true, subtree: true });
                });
                if (drawn.length > 0) {
                    const [first] = drawn;
                    list.scrollTop += (next - Number(first.dataset.index)) * first.offsetHeight
                        + first.getBoundingClientRect().top - list.getBoundingClientRect().top;
                }

                await changed;
            }
        }
        """;

    public const string OptionNames = $"async list => (await ({Walk})(list, () => false)).map(option => option.name)";

    public const string ChosenNames = $"async list => (await ({Walk})(list, () => false))"
        + ".filter(option => option.chosen).map(option => option.name)";

    // Whether an option has this name, which is then in view.
    public const string Reach = $"async (list, wanted) => (await ({Walk})(list, name => name === wanted))"
        + ".some(option => option.name === wanted)";
}

// Option names as the helpers read them: what a screen reader hears.
internal static class Choices
{
    // A disabled option's click would wait for it to be enabled until the action timed out.
    public static async Task ThrowIfDisabledAsync(ILocator option, string name)
    {
        if (await option.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The option \"{name}\" is disabled.");
        }
    }

    // Waits for the option with this name in a checkbox or radio group.
    public static async Task<ILocator> InGroupAsync(ILocator group, AriaRole role, string name)
    {
        var option = group.GetByRole(role, new() { Name = name, Exact = true });
        await Lookup.FoundAsync(option, group.Locator("[data-part=options] label > [data-part=label]"), "option", name);
        return option;
    }

    // Why an option or item is off, or null when it shows no reason.
    public static async Task<string?> ReasonOfAsync(ILocator option)
    {
        await option.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        var reason = option.Locator(":scope > [data-part=reason]");
        return await reason.CountAsync() == 0 ? null : await reason.TextContentAsync();
    }

    // A native select shows its chosen options other than the placeholder, including one that keeps a value no option
    // has.
    public const string ShownNames = "control => control.localName === 'select' "
        + "? [...control.selectedOptions].filter(option => option.value !== '' && !option.hidden)"
        + ".map(option => option.text.trim()) "
        + ": [...control.querySelectorAll('[data-part=value], [data-part=chip], [data-part=more]')]"
        + ".map(" + Lookup.Name + ")";

    public const string ChosenNames = "list => [...list.querySelectorAll("
        + "'[role=option][aria-selected=true]:not([data-part=select-all])')].map(" + Lookup.Name + ")";

    public const string PressedNames = "group => [...group.querySelectorAll("
        + "'[data-part=item][aria-pressed=true]')].map(" + Lookup.Name + ")";

    public const string CheckedNames = "group => [...group.querySelectorAll("
        + "'[data-part=options] label:has(input:checked) > [data-part=label]')].map(" + Lookup.Name + ")";

    // Leaves out a native select's placeholder, its empty list's message, the option that keeps a value no option has,
    // and a free-text autocomplete's option that takes the typed text.
    public const string OptionNames = "list => [...list.querySelectorAll("
        + "'[role=option]:not([data-part=use]):not([hidden]), "
        + "option:not([value=\"\"]):not([data-unmatched]):not([data-part=status])')].map(" + Lookup.Name + ")";

    // An interactive field or option is turned off the ARIA way, and a static one natively.
    public const string Disabled =
        "element => element.getAttribute('aria-disabled') === 'true' || element.disabled === true";

    // A tree select's item is chosen when selected, or in a multi tree select when checked.
    public const string State = "option => [(" + Disabled + ")(option), "
        + "option.getAttribute('aria-selected') === 'true' || option.selected === true "
        + "|| option.getAttribute('aria-checked') === 'true']";

    // A native option's group is its optgroup, and an interactive one's is the group around it inside its list, named
    // by Lookup.Name as any other element is.
    public const string GroupOf = """
        option => {
            const group = option.closest('optgroup, [role=group], [role=listbox]');
            if (group?.localName === 'optgroup') return group.label;
            if (group?.getAttribute('role') !== 'group') return null;
            return (
        """ + Lookup.Name + ")(group); }";

    // The bUnit drivers' message: the name asked for and the names there are.
    public static InvalidOperationException NoOption(string name, IReadOnlyCollection<string> names) =>
        new(names.Count == 0 ? $"No option reads \"{name}\": there are none."
            : $"No option reads \"{name}\". The options read: {Retry.Quoted(names)}.");

    public static InvalidOperationException SameText(string text, IReadOnlyCollection<string> names) =>
        new($"{names.Count} options have the text \"{text}\"; give the whole name of one: {Retry.Quoted(names)}.");

    // The option with this name or, failing that, the one a template draws for an item with this text.
    public static async Task<ILocator> NamedAsync(ILocator list, string name)
    {
        var named = list.GetByRole(AriaRole.Option, new() { Name = name, Exact = true });
        var withText = WithText(list, name);
        await named.Or(withText).First.WaitForAsync();
        return await named.CountAsync() > 0 ? named : withText;
    }

    private static ILocator WithText(ILocator list, string text) =>
        list.Locator($"[role=option][data-part=option][data-text={HandleMoves.Quote(text)}]");

    public static async Task<OptionInfo> DescribeAsync(ILocator list, string name, bool skipsUse = false)
    {
        // A select's list is hidden while closed, so hidden options are read too. It skips the same options
        // OptionNames does, except that a choice can still find a free-text autocomplete's option for the typed text.
        var option = list.GetByRole(AriaRole.Option, new() { Name = name, Exact = true, IncludeHidden = true })
            .And(list.Locator(":not([data-part=status]):not([value='']):not([data-unmatched])"
                + (skipsUse ? ":not([data-part=use])" : "")));
        var count = await option.CountAsync();
        if (count > 1)
        {
            throw new InvalidOperationException(
                $"{count} options read \"{name}\"; give each option a name of its own.");
        }

        if (count == 0)
        {
            option = WithText(list, name);
            count = await option.CountAsync();
        }

        if (count == 0)
        {
            throw NoOption(name, await list.EvaluateAsync<string[]>(OptionNames));
        }

        if (count > 1)
        {
            throw SameText(name, await option.EvaluateAllAsync<string[]>("options => options.map(" + Lookup.Name + ")"));
        }

        var state = await option.EvaluateAsync<bool[]>(State);
        return new(name, state[0], state[1])
        {
            Group = await option.EvaluateAsync<string?>(GroupOf),
            DisabledReason = await option.EvaluateAsync<string?>(
                "option => option.querySelector(':scope > [data-part=reason]')?.textContent ?? null"),
        };
    }
}

// What the select and listbox helpers share: a statically rendered field is the browser's own select.
internal static class NativeSelect
{
    // The chosen options, less a static select's placeholder and the option that keeps a value no option has.
    public const string Chosen = "option:checked:not([value='']):not([data-unmatched])";

    public static async Task ThrowIfStaticAsync(ILocator field, string action = "unchoose or clear options")
    {
        if (await field.EvaluateAsync<bool>(
                "field => field.localName === 'select' && !field.hasAttribute('data-prerender')"))
        {
            throw new InvalidOperationException("On a static page this field renders as a native select, which posts "
                + $"with its form; render it on an interactive page to {action}.");
        }
    }

    // Chooses on a native select, unless the field is the interactive one or a prerendered select it will replace.
    public static async Task<bool> TryChooseAsync(ILocator field, string[] options, string kind)
    {
        var native = await field.EvaluateAsync<string?>(
            "field => field.localName !== 'select' || field.hasAttribute('data-prerender') ? null " +
            ": field.multiple ? 'multiple' : 'single'");
        if (native is null)
        {
            return false;
        }

        ThrowIfSeveral(options, native == "multiple", kind);
        var names = await field.EvaluateAsync<string[]>(Choices.OptionNames);
        if (options.FirstOrDefault(option => !names.Contains(option)) is { } missing)
        {
            throw Choices.NoOption(missing, names);
        }

        // Choosing in a native multiple select replaces the selection, so the options already chosen are kept, by value
        // because two values no option has can share a label.
        var chosen = await field.EvaluateAsync<string[]>(
            "select => select.multiple ? [...select.selectedOptions].map(option => option.value) : []");
        // The native call would wait for a disabled option to be enabled until the action timed out.
        var disabled = await field.EvaluateAsync<string[]>(
            "select => [...select.options].filter(option => option.disabled && !option.selected)"
            + ".map(option => option.label)");
        if (options.FirstOrDefault(disabled.Contains) is { } off)
        {
            throw new InvalidOperationException($"The option \"{off}\" is disabled.");
        }

        await field.SelectOptionAsync([.. chosen.Union(options)]);
        return true;
    }

    public static void ThrowIfSeveral(string[] options, bool multiple, string kind)
    {
        if (options.Length > 1 && !multiple)
        {
            throw new ArgumentException($"Only a multiple {kind} takes more than one option.", nameof(options));
        }
    }
}
