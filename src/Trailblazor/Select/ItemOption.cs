using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// An option made from one of a select's or list box's Items, so a long list keeps no component per option. Text
// names it, and Content shows in the list and, in a select, once chosen.
internal sealed class ItemOption(string id, object? value, string text, bool disabled, RenderFragment content,
    string? name, string? group) : ISelectOption
{
    public string Id => id;

    public object? Value => value;

    public string Text => text;

    public bool Disabled => disabled;

    public RenderFragment Content => content;

    public string? Name => name;

    public string? PlainText => text;

    // The group ItemGroup puts it in, or null.
    public string? Group => group;

    // The options a list's Items make, with each group's items together. An option's id is the list's id and the
    // item's index.
    public static List<ItemOption> FromItems<TItem>(string listId, IEnumerable<TItem>? items,
        Func<TItem, string>? itemText, RenderFragment<TItem>? itemTemplate, Func<TItem, bool>? itemDisabled,
        Func<TItem, string?>? itemGroup, Func<object?, string?> format)
    {
        var grouped = (items ?? []).Select(item => (Item: item, Group: itemGroup?.Invoke(item)));
        return [.. (itemGroup is null ? grouped : ItemGroups.Order(grouped, each => each.Group)).Select((each, index) =>
            For($"{listId}-item-{index}", each.Item, itemText, itemTemplate, itemDisabled, each.Group, format))];
    }

    public static ItemOption For<TItem>(string id, TItem item, Func<TItem, string>? itemText,
        RenderFragment<TItem>? itemTemplate, Func<TItem, bool>? itemDisabled, string? group,
        Func<object?, string?> format)
    {
        var text = itemText?.Invoke(item) ?? format(item) ?? "";
        return new ItemOption(id, item, text, itemDisabled?.Invoke(item) ?? false,
            itemTemplate?.Invoke(item) ?? (builder => builder.AddContent(0, text)), itemTemplate is null ? null : text,
            group);
    }
}
