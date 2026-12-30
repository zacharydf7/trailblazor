using System.Diagnostics.CodeAnalysis;

namespace Trailblazor;

/// <summary>A form field that opens a tree under it for choosing one item from a hierarchy, such as a folder or a
/// region, with an optional filter. The key type's default, such as 0 for an <c>int</c>, means nothing is chosen. For
/// an optional choice, bind a nullable key, such as an <c>int?</c>: null then means nothing is chosen, and 0 is a key
/// like any other.</summary>
#pragma warning disable CS8714 // A nullable TKey is for the value alone; an item with a null key is refused.
public class TbTreeSelect<TItem, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TKey>
    : TbTreeSelectBase<TItem, TKey, TKey>
#pragma warning restore CS8714
{
    private protected override string? ValueText => IsMissing(Value) ? null : TextOf(Value!, ByKey());

    private protected override Task ClearValueAsync() => SetValueAsync(default);

    private protected override IReadOnlyCollection<TKey> SelectedKeys => IsMissing(Value) ? [] : [Value!];

    private protected override bool IsMissing(TKey? value) =>
        value is null || EqualityComparer<TKey>.Default.Equals(value, default);

    // Choosing an item closes the tree, as a select closes its list, even when it's the item already chosen.
    private protected override async Task ChosenAsync(TKey key)
    {
        await CloseAsync();
        await SetValueAsync(key);
        StateHasChanged();
    }
}
