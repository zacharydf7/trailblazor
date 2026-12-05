using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>What <see cref="TbSelect{TValue}"/> and <see cref="TbMultiSelect{TItem}"/> share: a combobox that opens
/// a list of <see cref="TbOption{TValue}"/>s, or a native select when rendered statically.</summary>
public abstract partial class TbSelectBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : TbBoxedFieldBase<TValue>, ISelect, IAsyncDisposable
{
    private readonly List<ISelectOption> _options = [];

    // Past this many options from Items, only those in view are in the page.
    private const int VirtualizeAbove = 100;

    // A first guess at an option's height, in pixels, which Virtualize corrects as it measures them.
    private const float OptionSize = 36;

    // Options drawn beyond each end of the view, so a key press usually finds its option already there.
    private const int OptionsBeyondView = 10;

    private IReadOnlyList<ItemOption> _itemOptions = [];
    // One click handler per option id that looks the option up when it runs, since options are rebuilt on each render.
    private readonly ItemHandlers<string, Func<MouseEventArgs, Task>> _chooseItem;
    private List<ShownOption>? _shown;
    // The rows the virtualizer draws: the shown options, each group's after a row for its heading.
    private List<ShownRow>? _rows;
    private string _query = "";
    private ElementReference _combobox;
    private ElementReference _listbox;
    private SelectDisplay? _display;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<SelectToggle>? _toggle;
    private bool _open;
    // The opens and closes the script reported whose OpenChanged has finished, shown as data-open-commits.
    private int _openCommits;
    private bool _lastOpen;
    private bool _openFromParent;
    private bool _attaching;
    // How the list was laid out when the script was attached: filtered, in a popup of its own, or searched, which
    // leaves out the filter's statuses. A change to any replaces the elements the script holds.
    private (bool ShowsFilter, bool InPopup, bool Searches) _attachedTo;
    private bool _disposed;

    /// <summary>Creates the parts a single or multiple select shares.</summary>
    protected TbSelectBase() => _chooseItem = new(id => args => ChooseItemAsync(id, args));

    /// <summary>The <see cref="TbOption{TValue}"/>s to choose from.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Sets up the select's script when it is first focused or pointed at, or its list is opened from code,
    /// not when the select first renders. That saves a call to the browser for each select on a page with many of them,
    /// such as a select on every row.</summary>
    [Parameter]
    public bool AttachOnFirstUse { get; set; }

    /// <summary>Content before the input, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the input, such as a unit or a button. It comes before the field's own buttons.
    /// </summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Content above the options in the list's popup, such as a note on what the list holds. It isn't an
    /// option: the arrow keys pass it by, and a control in it is reached with Tab while the list is open.</summary>
    [Parameter]
    public RenderFragment? Header { get; set; }

    /// <summary>Content below the options in the list's popup, such as a button that adds what the list lacks. It isn't
    /// an option: the arrow keys pass it by, and a control in it is reached with Tab while the list is open.</summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    // The list sits in a popup of its own when something else shares it.
    private bool InPopup => ShowsFilter || Header is not null || Footer is not null;

    // The box above the list filters the options, or hands the server what is typed.
    private bool ShowsFilter => Filterable || TakesText;

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <summary>Text shown while no option is chosen. It is not a label.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Shows a button that clears the choice. A single select bound to a value type clears to its default,
    /// such as <c>Guid.Empty</c> or an enum's <c>None</c>, which shows as no choice; bind the nullable form instead
    /// when the default is one of the options.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>Puts a text box above the options that narrows them to those containing what is typed, for long
    /// lists. The options are all on the page; to search a server as the user types, use
    /// <see cref="TbAutocomplete{TValue}"/>, or <c>Search</c> on a <see cref="TbMultiSelect{TItem}"/>.</summary>
    [Parameter]
    public bool Filterable { get; set; }

    /// <summary>The words it shows and says, such as the filter box's name and the clear button's.</summary>
    [Parameter]
    public SelectLabels Labels { get; set; } = new();

    private string FilterText => Labels.Filter ?? Localizer[TbStrings.SelectFilter];

    /// <summary>Whether the list is open. Bind it with <c>@bind-Open</c> to open or close the list from code, or to
    /// load options when it opens.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the user opens or closes the list, or when it can't open as asked because the select is
    /// disabled or read only.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    // Whether several options can be chosen at once.
    private protected abstract bool Multiple { get; }

    // The type every option's value must have.
    private protected abstract Type ItemType { get; }

    private protected override IEnumerable<(string? Text, object? Value)> PasteChoices =>
        _options.Where(option => !option.Disabled).Select(option => (option.PlainText, option.Value));

    private protected override bool PastesSeveral => Multiple;

    private protected abstract bool HasChoice { get; }

    // Whether the chosen options show as removable chips, and what is said when one is removed, with {0} for it.
    private protected virtual bool ShowChips => false;

    private string RemovedFormat => Labels.Removed ?? Localizer[TbStrings.MultiSelectRemoved];

    // Whether the list starts with an option that chooses every enabled option, or clears them once all are chosen.
    private protected virtual bool ShowSelectAll => false;

    private string SelectAllText => Labels.SelectAll ?? Localizer[TbStrings.MultiSelectSelectAll];

    // How many chosen options the field shows before it counts the rest, or null to show them all.
    private protected virtual int? MaxShownCount => null;

    // The most options that can be chosen, or null for no limit. At the limit, the options not chosen are blocked.
    private protected virtual int? Limit => null;

    private protected virtual bool AtLimit => false;

    private bool Blocks(object? value) => AtLimit && !IsChosen(value);

    private bool HasEnabledOptions => _options.Any(option => !option.Disabled);

    private bool AllChosen => HasEnabledOptions
        && _options.Where(option => !option.Disabled).All(option => IsChosen(option.Value));

    // The text shown for a chosen value that no option has, or null when an option has it or nothing is chosen.
    private protected virtual string? UnmatchedValueText => null;

    // The shorter text a chosen option's value shows in the field and its chip, or null to show the option's content.
    private protected virtual string? ChosenTextOf(object? value) => null;

    // The field's value once nothing is chosen.
    private protected abstract TValue? Cleared { get; }

    private protected IReadOnlyList<ISelectOption> SelectedOptions =>
        ChosenOptions(_options) ?? _options.Where(option => IsChosen(option.Value)).ToList();

    // The options the field shows as chosen when it also names values no option has, or null for the chosen options.
    private protected virtual IReadOnlyList<ISelectOption>? ChosenOptions(IReadOnlyList<ISelectOption> options) => null;

    // Whether the server hears what is typed in the box above the list, to search with it or to offer to add it.
    private protected virtual bool TakesText => false;

    // Whether the options are the results of a search the server runs, which the browser leaves unfiltered.
    private protected virtual bool Searches => false;

    // How long, in milliseconds, the browser holds typed text back until typing pauses, or null to send each key.
    private protected virtual string? TypingDelay => null;

    // The text the list's options answer, so a test or script can tell they're for what was typed.
    private protected virtual string? ResultsFor => null;

    private protected virtual bool Busy => false;

    // What the list says in place of options while a search runs, after one fails or finds nothing, or until enough is
    // typed, or without a search when typed text matches nothing and can't be added.
    private protected virtual string? SearchStatus => null;

    private string? ListStatus =>
        SearchStatus ?? (!Searches && _options.Count == 0 && AddText is null ? EmptyText : null);

    // The typed text the list offers to add as a new value, or null.
    private protected virtual string? AddText => null;

    private string AddFormat => Labels.Add ?? Localizer[TbStrings.MultiSelectAdd];

    // The add option's name, such as "Add “Bear Creek”", or null while there's none.
    private protected string? AddOptionName =>
        AddText is { } text ? string.Format(CultureInfo.CurrentCulture, AddFormat, text) : null;

    private protected virtual Task OnTypedAsync(string text) => Task.CompletedTask;

    // Makes a value from the typed text and chooses it.
    private protected virtual Task AddAsync(string text, string input) => Task.CompletedTask;

    private protected virtual Task OnListToggledAsync(bool open) => Task.CompletedTask;

    // Whether an option's text contains this text, ignoring case and accents, as the browser's filter matches it.
    private protected bool AnyOptionContains(string text) =>
        _options.Any(option => TextFold.Contains(option.PlainText ?? option.Name ?? "", text));

    // Whether an option, or a chosen value the field names, has this text, ignoring case.
    private protected bool HasOptionNamed(string text) => _options.Concat(SelectedOptions).Any(option =>
        string.Equals(option.PlainText ?? option.Name, text, StringComparison.CurrentCultureIgnoreCase));

    private string ListboxId => $"{FieldId}-listbox";

    private string PopupId => $"{FieldId}-popup";

    // Razor only finds public components by tag, so the internal display is added here.
    private RenderFragment Display => builder =>
    {
        builder.OpenComponent<SelectDisplay>(0);
        builder.AddComponentParameter(1, nameof(SelectDisplay.Selected),
            (Func<IReadOnlyList<ISelectOption>>)(() => SelectedOptions));
        builder.AddComponentParameter(2, nameof(SelectDisplay.Placeholder), Placeholder);
        builder.AddComponentParameter(3, nameof(SelectDisplay.Chips), ShowChips);
        builder.AddComponentParameter(4, nameof(SelectDisplay.Disabled), Disabled || ReadOnly);
        builder.AddComponentParameter(5, nameof(SelectDisplay.Unmatched), (Func<string?>)(() => UnmatchedValueText));
        builder.AddComponentParameter(7, nameof(SelectDisplay.MaxShown), MaxShownCount);
        builder.AddComponentParameter(8, nameof(SelectDisplay.MoreFormat),
            Labels.More ?? Localizer[TbStrings.MultiSelectMore]);
        builder.AddComponentParameter(9, nameof(SelectDisplay.ChosenText),
            (Func<ISelectOption, string?>)(option => ChosenTextOf(option.Value)));
        builder.AddComponentReferenceCapture(6, display => _display = (SelectDisplay)display);
        builder.CloseComponent();
    };

    // A label's for attribute can't point at the interactive combobox, which names itself with aria-labelledby.
    private protected override bool LabelTargetsInput => !RendererInfo.IsInteractive;

    private protected abstract bool IsChosen(object? item);

    // The field's value after the user chooses this option.
    private protected abstract TValue? Choose(object? item);

    private protected abstract string? FormatItem(object? item);

    // The field's value after choosing these options, or taking them out when choose is false.
    private protected virtual TValue? ChooseAll(IEnumerable<object?> items, bool choose) =>
        throw new NotSupportedException();

    // A disabled combobox stays focusable so screen readers can find it; FocusAsync leaves it alone.
    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) =>
        Disabled ? ValueTask.CompletedTask : _combobox.FocusAsync(preventScroll);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        UseItems();
        // Only a new value from the parent opens or closes the list, so re-rendering with the old one keeps the
        // list as the user left it.
        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            if (Open != _open)
            {
                _open = Open;
                _openFromParent = true;
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        try
        {
            if ((!AttachOnFirstUse || _openFromParent) && !_attaching)
            {
                _attaching = true;
                await AttachAsync();
            }
            else if (_handle is not null && _attachedTo != (ShowsFilter, InPopup, Searches))
            {
                // Taken out first, so a render during the awaits neither disposes it twice nor skips the new one.
                var old = _handle;
                _handle = null;
                await old.DisposeHandleAsync();
                _toggle?.Dispose();
                await AttachAsync();
                // A list that was open opens again through the new script.
                _openFromParent = _open;
            }

            if (_handle is not null && _openFromParent)
            {
                _openFromParent = false;
                // A disabled or read-only select stays closed, and the parent hears so rather than keeping a value
                // that didn't apply.
                var opened = await _handle.InvokeAsync<bool>("setOpen", _open);
                if (opened != _open)
                {
                    _open = opened;
                    await OpenChanged.InvokeAsync(opened);
                }

                // The script's own toggle event finds the list already in this state, so it's handled here.
                await OnListToggledAsync(opened);
                StateHasChanged();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the select went with it.
        }
    }

    // A select that waits for its first use listens on its combobox and marks it, so tests know to focus it first. One
    // opened from code isn't marked: it attaches right after this render, and no later render would remove the mark.
    private bool WaitsForUse => AttachOnFirstUse && !_attaching && !_openFromParent;

    private EventCallback AttachOnUse => WaitsForUse ? EventCallback.Factory.Create(this, AttachOnUseAsync) : default;

    private async Task AttachOnUseAsync()
    {
        if (_attaching)
        {
            return;
        }

        _attaching = true;
        try
        {
            await AttachAsync();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the select went with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/select.js");
        if (_disposed)
        {
            return;
        }

        _toggle = DotNetObjectReference.Create(new SelectToggle(DispatchExceptionAsync, OnToggleAsync,
            OnRemoveChipAsync, OnFilterAsync, OnFindAsync, InputId));
        _attachedTo = (ShowsFilter, InPopup, Searches);
        var handle = await module.InvokeAsync<IJSObjectReference?>("createSelect", _combobox, _listbox, _toggle);
        if (handle is null)
        {
            return;
        }

        if (_disposed)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
        // A Filterable, Search, Header or Footer that changed during the awaits takes effect on the next render.
        if (_attachedTo != (ShowsFilter, InPopup, Searches))
        {
            StateHasChanged();
        }
    }

    bool ISelect.IsSelected(object? value) => IsChosen(value);

    bool ISelect.Blocks(object? value) => Blocks(value);

    // TbSelect and TbMultiSelect hand over their Items here.
    private protected abstract void UseItems();

    // Options are made again on each render, as TbOption children are, so items added to a list in place,
    // and an ItemDisabled that reads the page's state, take effect.
    private protected void UseItems<TItem>(IEnumerable<TItem>? items, Func<TItem, string>? itemText,
        RenderFragment<TItem>? itemTemplate, Func<TItem, bool>? itemDisabled, Func<TItem, string?>? itemGroup)
    {
        _options.RemoveAll(option => option is ItemOption);

        var grouped = (items ?? []).Select(item => (Item: item, Group: itemGroup?.Invoke(item)));
        _itemOptions = (itemGroup is null ? grouped : ItemGroups.Order(grouped, each => each.Group)).Select(
            (each, index) => MakeOption($"{FieldId}-item-{index}", each.Item, itemText, itemTemplate, itemDisabled,
                each.Group)).ToList();
        _chooseItem.KeepOnly(_itemOptions.Select(option => option.Id));
        _options.AddRange(_itemOptions);
        Show();
    }

    private protected ItemOption MakeOption<TItem>(string id, TItem item, Func<TItem, string>? itemText,
        RenderFragment<TItem>? itemTemplate, Func<TItem, bool>? itemDisabled, string? group)
    {
        var text = itemText?.Invoke(item) ?? FormatItem(item) ?? "";
        return new ItemOption(id, item, text, itemDisabled?.Invoke(item) ?? false,
            itemTemplate?.Invoke(item) ?? (builder => builder.AddContent(0, text)), itemTemplate is null ? null : text,
            group);
    }

    // A long list is virtualized, so its filter runs here: most of its options aren't in the page for the script.
    private void Show()
    {
        if (!RendererInfo.IsInteractive || _itemOptions.Count <= VirtualizeAbove)
        {
            _shown = null;
            _rows = null;
            return;
        }

        var query = TextFold.Fold(_query);
        _shown = _itemOptions.Where(option => query == ""
                || TextFold.Fold(option.Text).Contains(query, StringComparison.Ordinal))
            .Select((option, index) => new ShownOption(index, option)).ToList();
        // A heading is a row of its own, so the virtualizer counts it as it places the rows.
        _rows = [.. _shown.GroupBy(shown => shown.Option.Group).SelectMany(run => run.Key is null
            ? run.Select(shown => new ShownRow(null, shown))
            : [new ShownRow(run.Key, default), .. run.Select(shown => new ShownRow(null, shown))])];
    }

    // Where the list opens: the chosen option's place, which may not be in the page.
    private int? ChosenIndex => _shown?.FindIndex(shown => IsChosen(shown.Option.Value)) is >= 0 and var index
        ? index : null;

    private Task OnFilterAsync(string query)
    {
        _query = query;
        Show();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // The script calls this only for a virtualized list, so _shown is never null.
    private Task<int> OnFindAsync(int from, string typed) => Task.FromResult(Typeahead.Find(_shown!.Count,
        place => _shown[place].Option.Text,
        place => _shown[place].Option.Disabled || Blocks(_shown[place].Option.Value), from, typed));

    private readonly record struct ShownOption(int Index, ItemOption Option);

    // A row of a virtualized list: a group's heading, or a shown option.
    private readonly record struct ShownRow(string? Heading, ShownOption Shown);

    // A choice the script makes for a key, such as Enter, is a click with no count of presses.
    private async Task ChooseItemAsync(string id, MouseEventArgs args)
    {
        if (_itemOptions.FirstOrDefault(option => option.Id == id) is { Disabled: false } option)
        {
            await ((ISelect)this).ChooseAsync(option.Value, args.Detail > 0 ? "pointer" : "keyboard");
        }
    }

    bool ISelect.ShowsCheck => !Multiple;

    bool ISelect.ShowsBox => Multiple;

    string? ISelect.Format(object? value) => FormatItem(value);

    async Task<bool> ISelect.ChooseAsync(object? value, string input)
    {
        if (Disabled || ReadOnly || Blocks(value))
        {
            return false;
        }

        var chosen = Choose(value);
        if (!SameValue(chosen, Value))
        {
            Telemetry.Used(TelemetryName, "change", input);
        }

        await SetValueAsync(chosen, edit: ValueEdit.Uncounted);
        StateHasChanged();
        SayIfAtLimit();
        return true;
    }

    private void SayIfAtLimit()
    {
        if (AtLimit && Limit is int most)
        {
            Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                Labels.LimitReached ?? Localizer.Plural(TbStrings.MultiSelectLimitReached, most), most));
        }
    }

    // At the limit the add option is disabled, as the options not chosen are.
    private async Task OnAddClickedAsync(MouseEventArgs args)
    {
        if (Disabled || ReadOnly || AtLimit || AddText is not { } text)
        {
            return;
        }

        await AddAsync(text, args.Detail > 0 ? "pointer" : "keyboard");
        StateHasChanged();
        SayIfAtLimit();
    }

    // A method group keeps its handler id between renders.
    private EventCallback<ChangeEventArgs> FilterTyped =>
        TakesText ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnFilterTypedAsync) : default;

    private Task OnFilterTypedAsync(ChangeEventArgs args) => OnTypedAsync(args.Value as string ?? "");

    void ISelect.Add(ISelectOption option)
    {
        if (option.Value is not null && !ItemType.IsInstanceOfType(option.Value))
        {
            throw new InvalidOperationException($"A TbOption's value must be a {ItemType.Name}, the type of its " +
                $"select, but {option.Value} is a {option.Value.GetType().Name}.");
        }

        _options.Add(option);
        StateHasChanged();
    }

    void ISelect.Remove(ISelectOption option)
    {
        _options.Remove(option);
        StateHasChanged();
    }

    void ISelect.Refresh() => _display?.Refresh();

    // Each report is counted in finally, after the app's callback, since the script shows the list before it runs.
    private async Task OnToggleAsync(bool open)
    {
        try
        {
            if (open == _open)
            {
                return;
            }

            _open = open;
            await OpenChanged.InvokeAsync(open);
            await OnListToggledAsync(open);
        }
        finally
        {
            _openCommits++;
            // The script shows the list; the render marks the combobox data-open for tests that have no script, and
            // drops what closing the list cleared.
            StateHasChanged();
        }
    }

    // The script reports a chip removed by its button or by Backspace, with the text the chip shows, which is said
    // aloud unless ChosenText or the option's Text names it; focus returns to the combobox, since the button went with its chip.
    // A second removal can arrive before the first reaches the page, so a chip whose option is no longer chosen is
    // ignored rather than removing another.
    private async Task OnRemoveChipAsync(string optionId, string text)
    {
        // A chip can name a value no option has, so its option is looked up among those the field names.
        var option = SelectedOptions.FirstOrDefault(each => each.Id == optionId);
        if (!ShowChips || Disabled || ReadOnly || option is null || option.Disabled || !IsChosen(option.Value))
        {
            return;
        }

        Telemetry.Used(TelemetryName, "remove");
        await SetValueAsync(Choose(option.Value), edit: ValueEdit.Uncounted);
        StateHasChanged();
        Announcer.Polite(string.Format(CultureInfo.CurrentCulture, RemovedFormat,
            ChosenTextOf(option.Value) ?? option.Name ?? text));
        if (!_disposed)
        {
            await _combobox.FocusAsync();
        }
    }

    // Disabled options keep their state, as they do when chosen one at a time.
    private async Task SelectAllAsync(MouseEventArgs args)
    {
        if (Disabled || ReadOnly || !HasEnabledOptions)
        {
            return;
        }

        Telemetry.Used(TelemetryName, "select_all", args.Detail > 0 ? "pointer" : "keyboard");
        var enabled = _options.Where(option => !option.Disabled).Select(option => option.Value);
        await SetValueAsync(ChooseAll(enabled, !AllChosen), edit: ValueEdit.Uncounted);
        StateHasChanged();
    }

    // The clear button goes away with the value, so focus moves to the combobox instead of the page.
    private async Task ClearAsync()
    {
        await SetValueAsync(Cleared);
        StateHasChanged();
        // An async ValueChanged handler may have removed the select, and a removed element can't take focus.
        if (!_disposed)
        {
            await _combobox.FocusAsync();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        _disposed = true;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _toggle?.Dispose();
    }
}
