using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A list, always shown, for choosing one of its <see cref="TbOption{TValue}"/>s. Bind it with
/// <c>@bind-Value</c>.</summary>
public class TbListBox<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue> : TbListBoxBase<TValue>
{
    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality.</summary>
    [Parameter]
    public IEqualityComparer<TValue>? Comparer { get; set; }

    private protected override bool SameValue(TValue? value, TValue? other) => OptionValues.Same(Comparer, value, other);

    /// <summary>The values to offer, such as a list loaded from a database, in place of or after
    /// <see cref="TbOption{TValue}"/> children. They render without a component each.</summary>
    [Parameter]
    public IEnumerable<TValue>? Items { get; set; }

    /// <summary>An item's text. The list shows it, type-ahead and the filter match it, screen readers read it, and a
    /// <see cref="TbSmartPaste"/> names the item by it. Defaults to the value's text.</summary>
    [Parameter]
    public Func<TValue, string>? ItemText { get; set; }

    /// <summary>Shows an item in the list in place of its text. The text still names the item for screen readers,
    /// type-ahead and the filter, and shows on a static page. Give the text any words the template adds, such as a
    /// count, so screen reader and voice control users get them too.</summary>
    [Parameter]
    public RenderFragment<TValue>? ItemTemplate { get; set; }

    /// <summary>Whether an item can't be chosen.</summary>
    [Parameter]
    public Func<TValue, bool>? ItemDisabled { get; set; }

    /// <summary>The name of the group an item is listed under, or null for none. Each group's items are shown together
    /// under its name as a heading, in the order the groups first appear, and screen readers hear the group's name.
    /// Items with no group are listed together, without a heading, where the first of them appears.</summary>
    [Parameter]
    public Func<TValue, string?>? ItemGroup { get; set; }

    private protected override void UseItems() => UseItems(Items, ItemText, ItemTemplate, ItemDisabled, ItemGroup);

    private protected override bool Multiple => false;

    private protected override Type ItemType => Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);

    private protected override bool IsChosen(object? item) => OptionValues.Same(Comparer, item, Value);

    private protected override TValue? Choose(object? item) => (TValue?)item;

    private protected override string? FormatItem(object? item) => FormatValue((TValue?)item);
}
