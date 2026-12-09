using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDescriptionList</c>: terms and their values.</summary>
public sealed class TbDescriptionListDriver
{
    private readonly Func<IElement> _find;

    internal TbDescriptionListDriver(Func<IElement> find) => _find = find;

    /// <summary>The description list.</summary>
    public IElement Element => _find();

    /// <summary>The terms, in order.</summary>
    public IReadOnlyList<string> Terms =>
        [.. Items().Select(item =>
            Notices.Collapsed(item.QuerySelector(":scope > [data-part=term]")!.TextContent))];

    /// <summary>The value of the term with this text, as it shows, or an empty string for a blank value, which shows a
    /// dash. Throws when no term has the text.</summary>
    public string ValueOf(string term)
    {
        var item = Items().FirstOrDefault(each =>
                Notices.Collapsed(each.QuerySelector(":scope > [data-part=term]")!.TextContent) == term)
            ?? throw new InvalidOperationException($"No term reads \"{term}\"; the terms are "
                + string.Join(", ", Terms.Select(each => $"\"{each}\"")) + ".");
        // A blank value's dash and the words screen readers hear for it, and a tooltip's bubble, aren't shown text.
        var value = (IElement)item.QuerySelector(":scope > [data-part=value]")!.Clone();
        foreach (var hidden in value.QuerySelectorAll("[aria-hidden=true], .tb-visually-hidden, [role=tooltip]"))
        {
            hidden.Remove();
        }

        return Notices.Collapsed(value.TextContent);
    }

    // The list's own pairs, not those of another list inside a value.
    private IEnumerable<IElement> Items() =>
        _find().QuerySelectorAll(":scope > [data-part=list] > [data-part=item]");
}
