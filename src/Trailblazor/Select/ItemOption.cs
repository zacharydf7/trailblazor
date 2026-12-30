using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// An option made from one of a select's or list box's Items, so a long list keeps no component per option. Text
// names it, and Content shows in the list and, in a select, once chosen.
internal sealed class ItemOption(string id, object? value, string text, bool disabled, string? reason,
    RenderFragment content, string? name, string? group, IReadOnlyDictionary<string, object>? attributes,
    string? keywords = null)
    : ISelectOption
{
    public string Id => id;

    public object? Value => value;

    public string Text => text;

    public bool Disabled => disabled;

    // Why it's off, or null when it's on or no reason is given.
    public string? Reason => reason;

    // A native option can't hold a line of its own for the reason.
    public string NativeText => Reason is null ? text : $"{text} ({Reason})";

    public string ReasonId => ReasonIdOf(id);

    public string? DescribedBy => DescribedByOf(attributes, id, Reason);

    // The app's own attributes, whose class joins the option's.
    public IReadOnlyDictionary<string, object>? Attributes => attributes;

    public string? Class => Given(attributes, "class");

    public string? Style => Given(attributes, "style");

    public RenderFragment Content => content;

    public string? Name => name;

    public string? PlainText => text;

    public string? Keywords => keywords;

    // Whether it stands for a chosen value that no option has.
    public bool IsUnmatched { get; private init; }

    // The group ItemGroup puts it in, or null.
    public string? Group => group;

    // The options a list's Items make, with each group's items together. An option's id is the list's id and the
    // item's index.
    public static List<ItemOption> FromItems<TItem>(string listId, ItemSource<TItem> source,
        Func<object?, string?> format)
    {
        var grouped = (source.Items ?? []).Select(item => (Item: item, Group: source.Group?.Invoke(item)));
        return [.. (source.Group is null ? grouped : ItemGroups.Order(grouped, each => each.Group))
            .Select((each, index) => For($"{listId}-item-{index}", each.Item, each.Group, source, format))];
    }

    public static ItemOption For<TItem>(string id, TItem item, string? group, ItemSource<TItem> source,
        Func<object?, string?> format)
    {
        var text = source.Text?.Invoke(item) ?? format(item) ?? "";
        var attributes = source.Attributes?.Invoke(item);
        var disabled = source.Disabled?.Invoke(item) ?? false;
        var reason = disabled ? source.DisabledReason?.Invoke(item) : null;
        return new ItemOption(Given(attributes, "id") ?? id, item, text, disabled,
            string.IsNullOrWhiteSpace(reason) ? null : reason,
            source.Template?.Invoke(item) ?? (builder => builder.AddContent(0, text)),
            source.Template is null ? null : text, group, attributes, KeywordsOf(source.Keywords?.Invoke(item)));
    }

    // Joined by line breaks, which typed text never holds, so a match can't run from one keyword into the next.
    public static string? KeywordsOf(IEnumerable<string>? keywords) =>
        string.Join('\n', keywords ?? []) is { Length: > 0 } lines ? lines : null;

    // Known by its text alone, since the app's own functions may know only the items it offers.
    public static ItemOption Unmatched(string id, object? value, string text) =>
        new(id, value, text, false, null, builder => builder.AddContent(0, text), null, null, null)
        {
            IsUnmatched = true,
        };

    public static string ReasonIdOf(string optionId) => $"{optionId}-reason";

    // Keeps what the app describes the option by, and adds the reason it's off.
    public static string? DescribedByOf(IReadOnlyDictionary<string, object>? attributes, string optionId,
        string? reason) =>
        ClassNames.Joined([Given(attributes, "aria-describedby"), reason is null ? null : ReasonIdOf(optionId)], " ");

    private static string? Given(IReadOnlyDictionary<string, object>? attributes, string name) =>
        Convert.ToString(attributes?.GetValueOrDefault(name), CultureInfo.InvariantCulture) is { Length: > 0 } value
            ? value : null;
}
