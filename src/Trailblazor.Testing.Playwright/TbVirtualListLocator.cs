using System.Diagnostics;
using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbVirtualList</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbVirtualListLocator(ILocator scope, string? name)
{
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1);

    // Read in one go, so an item that is drawn as the list settles isn't passed over. data-room is there while a
    // PageProvider hasn't said where its items end.
    private const string Read = """
        feed => {
            const drawn = [...feed.querySelectorAll(':scope > [data-part=item]')]
                .map(item => ({ index: Number(item.dataset.index), text: item.textContent }));
            return { drawn, count: Number(feed.dataset.count), ended: feed.dataset.room === undefined };
        }
        """;

    /// <summary>The list: a feed, or a group while it has no items or shows a failed load.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Feed, name).Or(Scope.ByRole(scope, AriaRole.Group, name))
        .And(scope.Locator(".tb-virtual-list"));

    /// <summary>How many items the list has, drawn or not, once it has drawn its first items or its empty content,
    /// or shows a failed load. With a <c>PageProvider</c> that hasn't said where its items end, it's the items loaded so far.</summary>
    public async Task<int> CountAsync()
    {
        await Ready.FoundAsync(Element);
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
            await ScrollToAsync(index);
        }

        await item.WaitForAsync();
        return item;
    }

    /// <summary>The item whose text contains this, whatever its case: one that is drawn already, or else the first the
    /// helper finds as it scrolls through the list from the start. That reads every item on the way, so in a long list
    /// a far item is found faster by its index. With a <c>PageProvider</c>, it loads page after page until it finds
    /// the item or the list ends. The search stops after a minute, since such a list may never end.</summary>
    /// <exception cref="InvalidOperationException">No item contains the text.</exception>
    /// <exception cref="TimeoutException">A minute's search didn't find the item, or the next items didn't load.
    /// </exception>
    public async Task<ILocator> ItemAsync(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        await CountAsync();
        var words = Lookup.Words(text);
        var next = 0;
        var searched = Stopwatch.StartNew();
        while (true)
        {
            var seen = await Element.EvaluateAsync<Seen>(Read);
            if (seen.Drawn.FirstOrDefault(item => Lookup.Words(item.Text)
                .Contains(words, StringComparison.OrdinalIgnoreCase)) is { } match)
            {
                return await ItemAsync(match.Index);
            }

            while (seen.Drawn.Any(item => item.Index == next))
            {
                next++;
            }

            if (next >= seen.Count && seen.Ended)
            {
                throw new InvalidOperationException($"None of the list's {seen.Count} items contains \"{text}\".");
            }

            if (searched.Elapsed > Longest)
            {
                throw new TimeoutException($"None of the list's first {next} items contains \"{text}\", and the search "
                    + $"stopped after {Longest.TotalSeconds} seconds. Go to a far item by its index.");
            }

            await ScrollToAsync(next);
            // The next item, or the end of the list where the last page brought no more.
            await Element.Locator($"xpath=./*[@data-part='item'][@data-index='{next}']"
                + $" | self::*[not(@data-room)][@data-count <= {next}]").First
                .WaitForAsync(new() { State = WaitForSelectorState.Attached });
        }
    }

    private async Task ScrollToAsync(int index)
    {
        await Ready.MarkedAsync(Element);
        // A list opening at its InitialIndex goes there first.
        await Assertions.Expect(Element).Not.ToHaveAttributeAsync("data-positioning", "");
        await Element.EvaluateAsync(
            "(feed, index) => feed.dispatchEvent(new CustomEvent('tb-scroll-to', { detail: index }))", index);
    }

    private sealed class Seen
    {
        public SeenItem[] Drawn { get; set; } = [];
        public int Count { get; set; }
        public bool Ended { get; set; }
    }

    private sealed class SeenItem
    {
        public int Index { get; set; }
        public string Text { get; set; } = "";
    }
}
