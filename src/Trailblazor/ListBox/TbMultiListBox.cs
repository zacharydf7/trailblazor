using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A list, always shown, for choosing any number of its <see cref="TbOption{TValue}"/>s. Bind it with
/// <c>@bind-Value</c> to an <see cref="IReadOnlyList{T}"/>. Values chosen interactively keep the order they were
/// chosen in; a static form post lists them in the options' order.</summary>
public class TbMultiListBox<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>
    : TbListBoxBase<IReadOnlyList<TItem>>
{
    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality. With <c>Virtualize</c> it also needs a hash
    /// function: pass one as the second argument of <see cref="EqualityComparer{T}.Create"/>.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    private protected override bool SameValue(IReadOnlyList<TItem>? value, IReadOnlyList<TItem>? other) =>
        SameItems(value, other, Comparer);

    /// <summary>The values to offer, such as a list loaded from a database, in place of or after
    /// <see cref="TbOption{TValue}"/> children. They render without a component each.</summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>An item's text. The list shows it, type-ahead and the filter match it, screen readers read it, and a
    /// <see cref="TbSmartPaste"/> names the item by it. Defaults to the value's text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>Other words that find an item in a <c>Filterable</c> list, such as a code or an old name. They match as
    /// the item's text does, but aren't shown, and type-ahead and screen readers leave them out. An item found by one
    /// keeps its place in the list.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>Shows an item in the list in place of its text. The text still names the item for screen readers,
    /// type-ahead and the filter, and shows on a static page. Give the text any words the template adds, such as a
    /// count, so screen reader and voice control users get them too.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Whether an item can't be chosen.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Why an item can't be chosen, shown under it and read as its description, so the item is still found by
    /// its text alone. The arrow keys then stop on the item, though they skip a disabled one with no reason. It's asked
    /// for only while <see cref="ItemDisabled"/> says the item is off.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemDisabledReason { get; set; }

    /// <summary>The name of the group an item is listed under, or null for none. Each group's items are shown together
    /// under its name as a heading, in the order the groups first appear, and screen readers hear the group's name.
    /// Items with no group are listed together, without a heading, where the first of them appears.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemGroup { get; set; }

    /// <summary>Extra attributes for an item's option, such as an <c>id</c> or a hook a test finds it by. A
    /// <c>class</c> or <c>aria-describedby</c> joins the option's own, and an <c>id</c> replaces it. Any other attribute
    /// the list sets itself wins, such as its role.</summary>
    [Parameter]
    public Func<TItem, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    private protected override void UseItems() => UseItems(new ItemSource<TItem>(Items, ItemText, ItemTemplate,
        ItemDisabled, ItemDisabledReason, ItemGroup, ItemAttributes, ItemKeywords));

    private protected override bool Multiple => true;

    private protected override Type ItemType => Nullable.GetUnderlyingType(typeof(TItem)) ?? typeof(TItem);

    private protected override bool IsChosen(object? item) =>
        Value?.Any(chosen => OptionValues.Same(Comparer, chosen, item)) ?? false;

    // Only a virtualized list looks values up in a set, since that needs the comparer's hash, which other lists have
    // never needed.
    private protected override Func<object?, bool> ChosenTest()
    {
        if (!Virtualize)
        {
            return IsChosen;
        }

        var chosen = new HashSet<TItem>(Value ?? [], Comparer);
        var chosenNull = Value?.Any(value => value is null) ?? false;
        return item => item is TItem value ? chosen.Contains(value) : chosenNull;
    }

    // Choosing an option that's already chosen takes it out again.
    private protected override IReadOnlyList<TItem> Choose(object? item) => IsChosen(item)
        ? Value!.Where(chosen => !OptionValues.Same(Comparer, chosen, item)).ToList()
        : [.. Value ?? [], (TItem)item!];

    private protected override IReadOnlyList<TItem> ChooseMany(IReadOnlyList<object?> items) =>
        [.. Value ?? [], .. items.Cast<TItem>()];

    private protected override IReadOnlyList<TItem> ChoosePasted(IReadOnlyList<object?> named,
        IReadOnlyList<object?> offered) => OptionValues.Pasted(Comparer, Value, named, offered);

    private protected override string? FormatItem(object? item) =>
        BindConverter.FormatValue((TItem?)item, CultureFor(typeof(TItem)))?.ToString();
}
