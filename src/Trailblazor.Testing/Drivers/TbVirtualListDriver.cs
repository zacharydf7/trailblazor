using System.Globalization;
using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbVirtualList</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbVirtualListDriver
{
    private readonly Func<IElement> _find;

    internal TbVirtualListDriver(Func<IElement> find) => _find = find;

    /// <summary>The virtual list.</summary>
    public IElement Element => _find();

    /// <summary>How many items the list has, drawn or not; 0 while its <c>ItemsProvider</c> or <c>PageProvider</c>
    /// first loads, and with a <c>PageProvider</c> that hasn't said where its items end, the items loaded so far.
    /// </summary>
    public int Count => int.Parse(_find().GetAttribute("data-count")!, CultureInfo.InvariantCulture);

    /// <summary>The item at this index, from 0. bUnit runs no script, so the list draws only the items its first
    /// view holds; an item it hasn't drawn throws; test that one with the Playwright driver, which scrolls to it.
    /// </summary>
    public IElement Item(int index)
    {
        var list = _find();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return list.QuerySelector($":scope > [data-part=item][data-index='{index}']")
            ?? throw new InvalidOperationException($"Item {index} isn't drawn. bUnit runs no script, so the list "
                + "draws only the items its first view holds; test a far item with the Playwright driver.");
    }
}
