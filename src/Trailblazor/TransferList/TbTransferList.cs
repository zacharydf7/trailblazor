using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

/// <summary>Two lists side by side for moving items between those available and those chosen, such as the hikers on
/// a trip. Buttons between the lists move the items marked in one list to the other, or every item it shows. Bind it
/// with <c>@bind-Value</c> to an <see cref="IReadOnlyList{T}"/> of the chosen items, which keep the order of
/// <see cref="Items"/> unless <see cref="Reorderable"/> lets the user put them in another.</summary>
public partial class TbTransferList<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>
{
    private TbMultiListBox<TItem>? _available;
    private IReadOnlyList<TItem> _markedAvailable = [];
    private IReadOnlyList<TItem> _markedChosen = [];
    private string _filterAvailable = "";
    private string _filterChosen = "";
    private readonly ItemHandlers<TItem, IReadOnlyDictionary<string, object>> _availableOptions;
    private readonly ItemHandlers<TItem, IReadOnlyDictionary<string, object>> _chosenOptions;
    private readonly ItemHandlers<TItem, int> _optionNumbers;
    private int _lastNumber;

    /// <summary>Creates the transfer list.</summary>
    public TbTransferList()
    {
        _availableOptions = new(item => OptionAttributes("available", item, args => MoveToChosenAsync([item], args)));
        _chosenOptions = new(item => OptionAttributes("chosen", item, args => MoveToAvailableAsync([item], args)));
        _optionNumbers = new(_ => _lastNumber++, byValue: true);
    }

    // An option keeps its id as others come into its list or leave it, and as the app loads equal items again, so the
    // active option stays the same item.
    private Dictionary<string, object> OptionAttributes(string list, TItem item,
        Func<MouseEventArgs, Task> move) => new()
    {
        ["id"] = $"{FieldId}-{list}-{_optionNumbers.For(item)}",
        ["ondblclick"] = EventCallback.Factory.Create(this, move),
    };

    /// <summary>Every item the lists can hold, each one distinct. The chosen items, in <c>Value</c>, are taken from
    /// these; a chosen value that matches no item stays chosen, though neither list shows it. It goes to the end, or
    /// keeps its place with <see cref="Reorderable"/>.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>The text each item shows and is filtered by. Defaults to the item's own text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>Other words the filter boxes find an item by, such as a code or an old name. They match as the item's
    /// text does, but aren't shown, and type-ahead and screen readers leave them out. An item found by one keeps its
    /// place in its list.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>Shows an item in place of its text, in both lists. The text still names the item for screen readers,
    /// type-ahead and the filter boxes. Give the text any words the template adds, such as a count, so screen reader
    /// and voice control users get them too.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Whether an item has to stay in the list it's in. Buttons, a double-click and pasted text leave it
    /// there.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Why an item can't be moved, shown under it and read as its description. The arrow keys then stop on
    /// the item, though they skip a disabled one with no reason. It applies only while <see cref="ItemDisabled"/> says
    /// the item is off.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemDisabledReason { get; set; }

    /// <summary>Decides whether two items are the same, such as entities matched by id, so a chosen item loaded again
    /// still matches its item. Defaults to the items' own equality. With <see cref="Virtualize"/> or
    /// <see cref="Reorderable"/> it also needs a hash function: pass one as the second argument of
    /// <see cref="EqualityComparer{T}.Create"/>.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    private protected override bool SameValue(IReadOnlyList<TItem>? value, IReadOnlyList<TItem>? other) =>
        SameItems(value, other, Comparer)
            && (!Reorderable || value is null || value.SequenceEqual(other!, Comparer));

    /// <summary>Adds a filter box above each list; the list then shows only the items whose text or
    /// <see cref="ItemKeywords"/> contain what's typed. Moving every item moves only the ones shown.</summary>
    [Parameter]
    public bool Filterable { get; set; }

    /// <summary>Lets the user put the chosen items in order, with Move up and Move down buttons beside their list or
    /// Alt+Up and Alt+Down in it. The chosen list then shows the order of <c>Value</c>, and an item moved to it goes to
    /// its end. Off by default, so the chosen items keep the order of <see cref="Items"/>.</summary>
    [Parameter]
    public bool Reorderable { get; set; }

    /// <summary>Draws only the items in view in each list, and a few either side, so lists of thousands stay quick. It
    /// scrolls best when the items are all one height. The keys, typing and the filter boxes reach every item, but the
    /// browser's own find in page reaches only those drawn. A static or prerendered page draws them all.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>The size of the lists, their filter boxes and the buttons. Defaults to
    /// <see cref="Trailblazor.Size.Medium"/>.</summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>How many items each list shows before it scrolls.</summary>
    [Parameter]
    public int Rows { get; set; } = 8;

    /// <summary>The words the field shows and says to screen readers: the lists' titles, what an empty list shows,
    /// the filter boxes' labels, the move buttons' names and what is read out after a move. Each one left null uses
    /// the app's text.</summary>
    [Parameter]
    public TransferListLabels Labels { get; set; } = new();

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) =>
        _available?.FocusAsync(preventScroll) ?? ValueTask.CompletedTask;

    // The group has no one control, so a link to it points at the group, which keeps an id it was given.
    private string GroupId => GivenId ?? FieldId;

    private protected override string ControlId => GroupId;

    private bool Editable => !Disabled && !ReadOnly;

    private string AvailableTitle => Labels.Available ?? Localizer[TbStrings.TransferListAvailable];

    private string ChosenTitle => Labels.Chosen ?? Localizer[TbStrings.TransferListChosen];

    private string FilterLabel => Labels.Filter ?? Localizer[TbStrings.TransferListFilter];

    private string MoveLabel => Labels.Move ?? Localizer[TbStrings.TransferListMove];

    private string MoveAllLabel => Labels.MoveAll ?? Localizer[TbStrings.TransferListMoveAll];

    private string MoveUpLabel => Labels.MoveUp ?? Localizer[TbStrings.SortableMoveUp];

    private string MoveDownLabel => Labels.MoveDown ?? Localizer[TbStrings.SortableMoveDown];

    private ListBoxLabels ListLabels => new() { Empty = Labels.Empty };

    private IEnumerable<TItem> AvailableShown => Matching(Items.Where(Outside(Value)), _filterAvailable);

    private IEnumerable<TItem> ChosenShown =>
        Matching(Reorderable ? InTheirOrder() : Items.Where(Among(Value)), _filterChosen);

    private IEnumerable<TItem> InTheirOrder()
    {
        var items = new HashSet<TItem>(Items, Comparer);
        foreach (var chosen in (Value ?? []).Distinct(Comparer))
        {
            if (items.TryGetValue(chosen, out var item))
            {
                yield return item;
            }
        }
    }

    // Whether an item is one of these. With Virtualize, which is for long lists, it's looked up in a set, which needs
    // the comparer's hash.
    private Func<TItem, bool> Among(IReadOnlyList<TItem>? items) => Virtualize
        ? new HashSet<TItem>(items ?? [], Comparer).Contains
        : item => items?.Any(other => Same(other, item)) ?? false;

    private Func<TItem, bool> Outside(IReadOnlyList<TItem>? items)
    {
        var among = Among(items);
        return item => !among(item);
    }

    private bool IsOff(TItem item) => ItemDisabled?.Invoke(item) ?? false;

    private bool Same(TItem one, TItem other) => (Comparer ?? EqualityComparer<TItem>.Default).Equals(one, other);

    private string TextOf(TItem item) => ItemText?.Invoke(item) ?? Convert.ToString(item, CultureInfo.CurrentCulture)
        ?? "";

    private IEnumerable<TItem> Matching(IEnumerable<TItem> items, string filter) => string.IsNullOrWhiteSpace(filter)
        ? items : items.Where(item => TextFold.Contains(
            $"{TextOf(item)}\n{ItemOption.KeywordsOf(ItemKeywords?.Invoke(item))}", filter.Trim()));

    private static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    // Marked items that a filter hides, a move takes away or the app has since turned off aren't moved.
    private IReadOnlyList<TItem> Shown(IReadOnlyList<TItem> marked, IReadOnlyList<TItem> shown) =>
        [.. marked.Where(item => !IsOff(item)).Where(Among(shown))];

    private protected override IEnumerable<(string? Text, object? Value)> PasteChoices =>
        Items.Where(item => !IsOff(item)).Select(item => ((string?)TextOf(item), (object?)item));

    private protected override bool PastesSeveral => true;

    private protected override IReadOnlyList<TItem> ChoosePasted(IReadOnlyList<object?> named,
        IReadOnlyList<object?> offered) => InOrder(OptionValues.Pasted(Comparer, Value, named, offered));

    // Unless the user orders them, the chosen items keep the order of Items, and a value that matches no item comes
    // last.
    private IReadOnlyList<TItem> InOrder(IReadOnlyList<TItem> chosen) => Reorderable ? chosen :
        [.. Items.Where(Among(chosen)), .. chosen.Where(Outside(Items))];

    private Task MoveToChosenAsync(IEnumerable<TItem> moving, MouseEventArgs args) =>
        MoveAsync(moving, toChosen: true, args);

    private Task MoveToAvailableAsync(IEnumerable<TItem> moving, MouseEventArgs args) =>
        MoveAsync(moving, toChosen: false, args);

    private async Task MoveAsync(IEnumerable<TItem> moving, bool toChosen, MouseEventArgs args)
    {
        var moved = moving.Where(item => !IsOff(item)).ToList();
        if (!Editable || moved.Count == 0)
        {
            return;
        }

        var value = Value ?? [];
        var chosen = InOrder(toChosen ? [.. value, .. Items.Where(Among(moved)).Where(Outside(value))]
            : [.. value.Where(Outside(moved))]);
        Telemetry.Clicked(TelemetryName, args, "move");
        _markedAvailable = [];
        _markedChosen = [];
        await SetValueAsync(chosen, edit: ValueEdit.Uncounted);
        Announcer.Polite(Format(Labels.Moved ?? Localizer.Plural(TbStrings.TransferListMoved, moved.Count), moved.Count,
            toChosen ? ChosenTitle : AvailableTitle));
    }

    // Marked items can move until they're all at that end of the list.
    private bool CanReorder(IEnumerable<TItem> shown, IReadOnlyList<TItem> marked, int by) => Editable
        && (by < 0 ? shown.Take(marked.Count) : shown.TakeLast(marked.Count)).Any(Outside(marked));

    // Each marked item changes places with the one shown beside it, so those a filter hides keep theirs. Marked items
    // next to each other move together.
    private async Task ReorderAsync(int by, MouseEventArgs args)
    {
        var shown = ChosenShown.ToList();
        var marked = Shown(_markedChosen, shown);
        if (!CanReorder(shown, marked, by))
        {
            return;
        }

        var isMarked = Among(marked);
        var order = (Value ?? []).Distinct(Comparer).ToList();
        int PlaceOf(TItem item) => order.FindIndex(other => Same(other, item));
        var moved = new List<TItem>();
        for (var place = by < 0 ? 1 : shown.Count - 2; place >= 0 && place < shown.Count; place -= by)
        {
            var (item, passed) = (shown[place], shown[place + by]);
            if (isMarked(item) && !isMarked(passed))
            {
                var (from, to) = (PlaceOf(item), PlaceOf(passed));
                (order[from], order[to]) = (passed, item);
                (shown[place], shown[place + by]) = (passed, item);
                moved.Add(item);
            }
        }

        Telemetry.Clicked(TelemetryName, args, "reorder");
        await SetValueAsync(order, edit: ValueEdit.Uncounted);
        Announcer.Polite(string.Join(' ', shown.Index().Where(row => moved.Contains(row.Item)).Select(row => Format(
            Labels.Reordered ?? Localizer[TbStrings.SortableMoved], TextOf(row.Item), row.Index + 1, shown.Count))));
    }
}
