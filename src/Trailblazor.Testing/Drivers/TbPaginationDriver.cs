using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbPagination</c>, found by its name.</summary>
public sealed class TbPaginationDriver
{
    private readonly Func<IElement> _find;

    internal TbPaginationDriver(Func<IElement> find) => _find = find;

    /// <summary>The pagination.</summary>
    public IElement Element => _find();

    /// <summary>The page shown.</summary>
    public int Page => int.Parse(_find().GetAttribute("data-page")!, CultureInfo.InvariantCulture);

    /// <summary>The items the page holds, such as "21–40 of 340", or null for a pagination without a
    /// <c>TotalCount</c>.</summary>
    public string? RangeText => _find().QuerySelector("[data-part=summary]")?.TextContent.Trim();

    private int PageCount => int.Parse(_find().GetAttribute("data-page-count")!, CultureInfo.InvariantCulture);

    /// <summary>Goes to this page as a user would: types it into a compact pagination's page box, or else clicks the
    /// page's button, the visible page nearest it, or Next or Previous, until it's current. A disabled pagination
    /// throws.</summary>
    public async Task GoToPageAsync(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, PageCount);
        if (_find().QuerySelector("[data-part=page-box] input") is { } box)
        {
            if (box.HasAttribute("disabled"))
            {
                throw new InvalidOperationException("The pagination is disabled.");
            }

            await new TbNumberFieldDriver(() => _find().QuerySelector("[data-part=page-box] input")!)
                .EnterAsync(number.ToString(CultureInfo.InvariantCulture));
            if (Page != number)
            {
                throw new InvalidOperationException($"The pagination stayed on page {Page}.");
            }

            return;
        }

        while (Page is var current && current != number)
        {
            var shown = _find().QuerySelectorAll("[data-part=page]")
                .ToDictionary(page => int.Parse(page.TextContent.Trim(), CultureInfo.InvariantCulture));
            var between = shown.Keys.Where(page => number > current ? page > current && page < number
                : page < current && page > number).ToList();
            var next = shown.ContainsKey(number) ? shown[number]
                : between.Count > 0 ? shown[number > current ? between.Max() : between.Min()]
                : _find().QuerySelector(number > current ? "[data-part=next]" : "[data-part=previous]")
                ?? throw new InvalidOperationException(
                    $"The pagination can't reach page {number} from page {current}.");
            await next.ClickAsync(new MouseEventArgs { Detail = 1 });
            if (Page == current)
            {
                throw new InvalidOperationException($"The pagination stayed on page {current}; is it disabled?");
            }
        }
    }
}
