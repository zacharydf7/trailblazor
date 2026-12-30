using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbVirtualList</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbVirtualListLocator(ILocator scope, string? name)
{
    /// <summary>The list: a feed, or a group while it has no items or shows a failed load.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Feed, name).Or(Scope.ByRole(scope, AriaRole.Group, name))
        .And(scope.Locator(".tb-virtual-list"));

    /// <summary>How many items the list has, drawn or not, once it has drawn its first items or its empty content,
    /// or shows a failed load. With a <c>PageProvider</c> that hasn't said where its items end, it's the items loaded so far.</summary>
    public async Task<int> CountAsync()
    {
        await Element.WaitForAsync();
        // Virtualize asks an ItemsProvider for items only once the browser reports the view, so until it draws what
        // came back, the count is still 0.
        if (await Element.GetAttributeAsync("data-static") is null)
        {
            await Element.Locator(":scope > :is([data-part=item], [data-part=empty], [data-part=failed])").First
                .WaitForAsync();
            await Assertions.Expect(Element).ToHaveAttributeAsync("aria-busy", "false");
        }

        return int.Parse((await Element.GetAttributeAsync("data-count"))!, CultureInfo.InvariantCulture);
    }

    /// <summary>The item at this index, from 0. The list draws only the items near its view, so this scrolls the
    /// list to the item, as a user does, and waits until it is drawn. With a <c>PageProvider</c> that hasn't said where
    /// its items end, it reaches as far as a page past the items loaded.</summary>
    public async Task<ILocator> ItemAsync(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var count = await CountAsync();
        var room = await Element.GetAttributeAsync("data-room") is { } more
            ? int.Parse(more, CultureInfo.InvariantCulture) : count;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, room);
        var item = Element.Locator($":scope > [data-part=item][data-index='{index}']");
        // A static page draws every item.
        if (await Element.GetAttributeAsync("data-static") is null)
        {
            await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
            // A list opening at its InitialIndex goes there first.
            await Assertions.Expect(Element).Not.ToHaveAttributeAsync("data-positioning", "");
            await Element.EvaluateAsync(
                "(feed, index) => feed.dispatchEvent(new CustomEvent('tb-scroll-to', { detail: index }))", index);
        }

        await item.WaitForAsync();
        return item;
    }
}
