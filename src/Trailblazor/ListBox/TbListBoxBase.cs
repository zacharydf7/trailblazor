using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>What <see cref="TbListBox{TValue}"/> and <see cref="TbMultiListBox{TItem}"/> share: a list of
/// <see cref="TbOption{TValue}"/>s that is always shown, or a native list when rendered statically.</summary>
public abstract partial class TbListBoxBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : TbFieldBase<TValue>, ISelect, IAsyncDisposable
{
    private ElementReference _listbox;
    private readonly List<ISelectOption> _options = [];
    private IReadOnlyList<ItemOption> _itemOptions = [];
    // With Virtualize, the options that match the filter.
    private VirtualOptions? _virtual;
    private string _query = "";
    private readonly ItemHandlers<string, Func<MouseEventArgs, Task>> _chooseItem;
    private IJSObjectReference? _handle;
    private readonly HashSet<string> _range = [];
    private DotNetObjectReference<ListBoxEvents>? _events;
    private bool _disposed;

    /// <summary>Creates the parts that single- and multiple-selection list boxes share.</summary>
    protected TbListBoxBase() => _chooseItem = new(id => args => ChooseItemAsync(id, args));

    /// <summary>
    /// The height of the options and the size of their text. Defaults to <see cref="Trailblazor.Size.Medium"/>.
    /// </summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>The <see cref="TbOption{TValue}"/>s to choose from. Options made from items follow them.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <summary>How many options show before the list scrolls. Defaults to 5. <see cref="Fill"/> takes its
    /// place.</summary>
    [Parameter]
    public int Rows { get; set; } = 5;

    /// <summary>Makes the list as tall as its container, which needs a height of its own, such as a side panel or a
    /// full dialog's body. The label, helper text and messages keep their height, and the options scroll in the rest,
    /// however many there are.</summary>
    [Parameter]
    public bool Fill { get; set; }

    private protected override string? FieldModifiers => Fill ? "tb-field--fill" : null;

    /// <summary>The words it shows and says, such as the message for an empty list.</summary>
    [Parameter]
    public ListBoxLabels Labels { get; set; } = new();

    /// <summary>Adds a box above the options that narrows them as the user types, ignoring case and accents, as
    /// <see cref="TbSelectBase{TValue}.Filterable"/> does. Down Arrow moves from the box into the list.</summary>
    [Parameter]
    public bool Filterable { get; set; }

    /// <summary>Draws only the options in view, and a few either side, so a list of thousands stays quick. It needs the
    /// options as <c>Items</c>, and throws when given <see cref="TbOption{TValue}"/> children. It scrolls best when the
    /// options are all one height. The keys, typing and the filter reach every option, but the browser's own find in
    /// page reaches only those drawn. A static or prerendered page draws them all.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    private string EmptyText => Labels.Empty ?? Localizer[TbStrings.ListBoxEmpty];

    private string EmptyId => $"{InputId}-empty";

    private string FilterText => Labels.Filter ?? Localizer[TbStrings.SelectFilter];

    private string NoResultsText => Labels.NoResults ?? Localizer[TbStrings.SelectNoResults];

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    // Whether several options can be chosen at once.
    private protected abstract bool Multiple { get; }

    // The type every option's value must have.
    private protected abstract Type ItemType { get; }

    private protected override IEnumerable<(string? Text, object? Value)> PasteChoices =>
        _options.Where(option => !option.Disabled).Select(option => (option.PlainText, option.Value));

    private protected override bool PastesSeveral => Multiple;

    private protected override InputChecks InputChecks => InputChecks.Required;

    // A label's for attribute can't point at the interactive listbox, which names itself with aria-labelledby.
    private protected override bool LabelTargetsInput => !RendererInfo.IsInteractive;

    private protected abstract bool IsChosen(object? item);

    // The same test for checking many options in a row, which a virtualized multiple list answers from a set.
    private protected virtual Func<object?, bool> ChosenTest() => IsChosen;

    // The field's value after the user chooses this option.
    private protected abstract TValue? Choose(object? item);

    // The field's value after the user chooses several options at once, which only multiple selection can do.
    private protected virtual TValue? ChooseMany(IReadOnlyList<object?> items) => throw new NotSupportedException();

    private protected abstract string? FormatItem(object? item);

    // The browser times a click on an option, or the key its script clicks one for, by the field's data-commits. A
    // disabled or read-only list box chooses nothing, and a multiple one's ranges move that count without a click.
    private string? TimedName => Multiple || Disabled || ReadOnly ? null : Telemetry.Timed(TelemetryName);

    // A disabled listbox stays focusable so screen readers can find it; FocusAsync leaves it alone.
    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) =>
        Disabled ? ValueTask.CompletedTask : _listbox.FocusAsync(preventScroll);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (Virtualize && ChildContent is not null)
        {
            throw new InvalidOperationException($"{GetType().Name.Split('`')[0]} with {nameof(Virtualize)} takes its "
                + "options as Items, not as TbOption children, which are always drawn.");
        }

        UseItems();
    }

    // TbListBox and TbMultiListBox hand over their Items here.
    private protected abstract void UseItems();

    // Options are made again on each render, as TbOption children are, so items added to a list in place, and an
    // ItemDisabled that reads the page's state, take effect.
    private protected void UseItems<TItem>(ItemSource<TItem> source)
    {
        _options.RemoveAll(option => option is ItemOption);
        _itemOptions = ItemOption.FromItems(FieldId, source, FormatItem);
        _chooseItem.KeepOnly(_itemOptions.Select(option => option.Id));
        _options.AddRange(_itemOptions);
        Show();
    }

    private void Show() =>
        _virtual = Virtualize && RendererInfo.IsInteractive ? new VirtualOptions(_itemOptions, _query) : null;

    // The place of the first chosen option, which focus goes to and which may not be in the page.
    private int? ChosenPlace()
    {
        if (_virtual is null)
        {
            return null;
        }

        var chosen = ChosenTest();
        return _virtual.PlaceOf(option => !option.Disabled && chosen(option.Value));
    }

    private Task OnFilterAsync(string query)
    {
        _query = query;
        Show();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // Virtualize can be turned off while the script's call is on its way.
    private Task<int> OnFindAsync(int from, string typed) =>
        Task.FromResult(_virtual?.Find(from, typed, option => option.Disabled) ?? -1);

    // With the start gone or hidden by a filter, only the end is chosen; without the end, nothing is.
    private Task ChooseBetweenAsync(string? fromId, string toId, bool keyboard)
    {
        if (_virtual?.PlaceOf(option => option.Id == toId) is not { } to)
        {
            return Task.CompletedTask;
        }

        var from = _virtual.PlaceOf(option => option.Id == fromId) ?? to;
        return ChooseManyAsync(_virtual.Shown[Math.Min(from, to)..(Math.Max(from, to) + 1)], "select_range",
            keyboard ? "keyboard" : "pointer");
    }

    private async Task ChooseItemAsync(string id, MouseEventArgs args)
    {
        if (_itemOptions.FirstOrDefault(option => option.Id == id) is { Disabled: false } option)
        {
            await ((ISelect)this).ChooseAsync(option.Value, ControlTelemetry.InputOf(args));
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (!firstRender)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/listbox.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(new ListBoxEvents(DispatchExceptionAsync, ChooseAllAsync,
                ChooseRangeAsync, ChooseBetweenAsync, ChooseOnlyAsync, OnFilterAsync, OnFindAsync));
            var handle = await module.InvokeAsync<IJSObjectReference?>("attachListBox", _listbox, _events);
            if (handle is not null && _disposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the listbox went with it.
        }
    }

    bool ISelect.IsSelected(object? value) => IsChosen(value);

    bool ISelect.ShowsCheck => false;

    bool ISelect.ShowsBox => Multiple;

    string? ISelect.Format(object? value) => FormatItem(value);

    async Task<bool> ISelect.ChooseAsync(object? value, string input)
    {
        // Unlike a select's, a disabled or read-only listbox's options are still on the page to be clicked.
        if (Disabled || ReadOnly)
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
        return true;
    }

    // A virtualized list chooses the options its filter shows. For any other list, the script sends those as a range,
    // and calls this only when no filter narrows it.
    private Task ChooseAllAsync() => ChooseManyAsync(_virtual is null ? _options : _virtual.Shown,
        "select_all", "keyboard");

    // A long range arrives in batches, and they make one change to the value once the last is in. A second range can
    // arrive alongside the first, so an id may come twice; more ids than options can only come from a bad client. A
    // range that is Ctrl+A over a filter's options counts as choosing all.
    private Task ChooseRangeAsync(string[] ids, bool last, bool all, bool keyboard)
    {
        _range.UnionWith(ids);
        if (_range.Count > _options.Count)
        {
            _range.Clear();
            return Task.CompletedTask;
        }

        if (!last)
        {
            return Task.CompletedTask;
        }

        var options = _options.Where(option => _range.Contains(option.Id)).ToList();
        _range.Clear();
        return all ? ChooseManyAsync(options, "select_all", "keyboard")
            : ChooseManyAsync(options, "select_range", keyboard ? "keyboard" : "pointer");
    }

    private async Task ChooseOnlyAsync(string id)
    {
        if (Multiple && !Disabled && !ReadOnly
            && _options.FirstOrDefault(option => option.Id == id) is { Disabled: false } only)
        {
            Telemetry.Used(TelemetryName, "select_range", "keyboard");
            await SetValueAsync(ChoosePasted([only.Value], [.. _options.Select(option => option.Value)]),
                edit: ValueEdit.Uncounted);
            StateHasChanged();
        }
    }

    private async Task ChooseManyAsync(IEnumerable<ISelectOption> options, string action, string input)
    {
        if (Disabled || ReadOnly || !Multiple)
        {
            return;
        }

        var chosen = ChosenTest();
        var items = options.Where(option => !option.Disabled && !chosen(option.Value))
            .Select(option => option.Value).ToList();
        if (items.Count > 0)
        {
            Telemetry.Used(TelemetryName, action, input);
            await SetValueAsync(ChooseMany(items), edit: ValueEdit.Uncounted);
            StateHasChanged();
            // One option chosen is heard on that option; several say how many are chosen now.
            if (items.Count > 1)
            {
                chosen = ChosenTest();
                Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                    Labels.SelectedCount ?? Localizer[TbStrings.ListBoxSelectedCount],
                    _options.Count(option => chosen(option.Value))));
            }
        }
    }

    object? ISelect.Fit(object? value)
    {
        var fitted = GroupValues.ToType(value, ItemType);
        if (fitted is not null && !ItemType.IsInstanceOfType(fitted))
        {
            throw new InvalidOperationException($"A TbOption's value must be a {ItemType.Name}, the type of its " +
                $"listbox, but {fitted} is a {fitted.GetType().Name}.");
        }

        return fitted;
    }

    void ISelect.Add(ISelectOption option)
    {
        _options.Add(option);
        // The empty list's message goes once the first option comes, and comes back once the last one goes.
        if (_options.Count == 1)
        {
            StateHasChanged();
        }
    }

    void ISelect.Remove(ISelectOption option)
    {
        if (_options.Remove(option) && _options.Count == 0)
        {
            StateHasChanged();
        }
    }

    // The options show themselves, so there is no chosen option to show elsewhere.
    void ISelect.Refresh()
    {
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

        _events?.Dispose();
    }
}
