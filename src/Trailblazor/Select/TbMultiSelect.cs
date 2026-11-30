using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A field for choosing any number of its <see cref="TbOption{TValue}"/>s. Bind it with <c>@bind-Value</c>
/// to an <see cref="IReadOnlyList{T}"/>. Values chosen interactively keep the order they were chosen in; a static form
/// post lists them in the options' order.</summary>
public class TbMultiSelect<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>
    : TbSelectBase<IReadOnlyList<TItem>>
{
    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    private protected override bool SameValue(IReadOnlyList<TItem>? value, IReadOnlyList<TItem>? other) =>
        SameItems(value, other, Comparer);

    /// <summary>Shows the chosen options as chips, each with a button that removes it; Backspace removes the last.
    /// </summary>
    [Parameter]
    public bool Chips { get; set; }

    /// <summary>Starts the list with an option that chooses every enabled option, or takes them all out once they are
    /// all chosen. It is hidden while the filter has text or with <see cref="MaxSelected"/>, and a statically rendered
    /// select has none.</summary>
    [Parameter]
    public bool SelectAll { get; set; }

    /// <summary>The most options the user can choose: null, the default, sets no limit; set 1 or more. Once that many
    /// are chosen, the rest are disabled until one is taken out, and reaching the limit is read out. Options a
    /// <see cref="TbSmartPaste"/> fills past the limit are left out. A value the app sets, or a static form posts,
    /// isn't held to it, so check the limit on the server too.</summary>
    [Parameter]
    public int? MaxSelected { get; set; }

    /// <summary>How many chosen options the field names, as text or <see cref="Chips"/>, before it counts the rest, as
    /// in "Cheese, Ham, 2 more", which keeps the field and what screen readers hear short. It names the first ones in
    /// the list's order. Null, the default, shows them all; set 1 or more, as a lower number counts as 1. With chips,
    /// Backspace removes the last chip shown.</summary>
    [Parameter]
    public int? MaxShown { get; set; }

    /// <summary>The values to offer, such as a long list or one loaded from a database, in place of
    /// <see cref="TbOption{TValue}"/> children. They render without a component each. Past 100, only those in view
    /// are in the page, though the keys, type-ahead and the filter still reach them all.</summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>An item's text, which the list shows, type-ahead matches, screen readers read and a
    /// <see cref="TbSmartPaste"/> names the item by. Defaults to the value's text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>Shows an item in the list and, once chosen, in the select, in place of its text. The text still names
    /// the item for screen readers and type-ahead.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Whether an item can't be chosen.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>The name of the group an item is listed under, or null for none. Each group's items are shown together
    /// under its name as a heading, in the order the groups first appear, and screen readers hear the group's name.
    /// Items with no group are listed together, without a heading, where the first of them appears.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemGroup { get; set; }

    private protected override void UseItems() => UseItems(Items, ItemText, ItemTemplate, ItemDisabled, ItemGroup);

    private protected override bool ShowChips => Chips;

    private protected override bool ShowSelectAll => SelectAll && MaxSelected is null;

    private protected override int? Limit => MaxSelected;

    private protected override int? MaxShownCount => MaxShown is int most ? Math.Max(most, 1) : null;

    private protected override bool AtLimit => MaxSelected is int most && (Value?.Count ?? 0) >= most;

    private protected override bool Multiple => true;

    private protected override Type ItemType => Nullable.GetUnderlyingType(typeof(TItem)) ?? typeof(TItem);

    private protected override bool HasChoice => Value is { Count: > 0 };

    private protected override IReadOnlyList<TItem> Cleared => [];

    private protected override bool IsChosen(object? item) =>
        Value?.Any(chosen => OptionValues.Same(Comparer, chosen, item)) ?? false;

    // Choosing an option that's already chosen takes it out again.
    private protected override IReadOnlyList<TItem> Choose(object? item) => IsChosen(item)
        ? Value!.Where(chosen => !OptionValues.Same(Comparer, chosen, item)).ToList()
        : [.. Value ?? [], (TItem)item!];

    private protected override IReadOnlyList<TItem> ChooseAll(IEnumerable<object?> items, bool choose) => choose
        ? [.. Value ?? [], .. items.Where(item => !IsChosen(item)).Cast<TItem>()]
        : (Value ?? []).Where(chosen => !items.Any(item => OptionValues.Same(Comparer, chosen, item))).ToList();

    private protected override IReadOnlyList<TItem> ChoosePasted(IReadOnlyList<object?> named,
        IReadOnlyList<object?> offered)
    {
        var pasted = OptionValues.Pasted(Comparer, Value, named, offered);
        return MaxSelected is int most && pasted.Count > most ? [.. pasted.Take(most)] : pasted;
    }

    private protected override string? FormatItem(object? item) =>
        BindConverter.FormatValue((TItem?)item, CultureFor(typeof(TItem)))?.ToString();
}
