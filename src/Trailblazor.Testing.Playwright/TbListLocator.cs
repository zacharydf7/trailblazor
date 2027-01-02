using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbList</c>, found by its <c>aria-label</c>, or the only one in the scope. Its items are named by
/// their text, leaving out their description and end content.</summary>
public sealed class TbListLocator(ILocator scope, string? name)
{
    private ILocator List => Scope.ByRole(scope, AriaRole.List, name).And(scope.Locator(".tb-list"));

    /// <summary>The list.</summary>
    public ILocator Element => List;

    private ILocator Items => List.Locator(":scope > li");

    /// <summary>The items' names, in order.</summary>
    public async Task<IReadOnlyList<string>> ItemsAsync()
    {
        await Lookup.InPageAsync(List);
        return await Lookup.NamesAsync(Items.Locator("[data-part=text]"));
    }

    /// <summary>Whether the item with this text is disabled. Throws for a text the list doesn't have.</summary>
    public async Task<bool> IsDisabledAsync(string item) => await IsDisabledAsync(await ItemAsync(item));

    /// <summary>Clicks the item with this text once the page is interactive and, if the item has an <c>OnClick</c>,
    /// waits until it has run. The item must be a button or a link, which it is when it has an <c>OnClick</c> or an
    /// <c>Href</c>. A disabled item throws, and so does a button on a static page, where it does nothing.</summary>
    public async Task ClickAsync(string item)
    {
        var row = await ItemAsync(item);
        if (await IsDisabledAsync(row))
        {
            throw new InvalidOperationException($"\"{item}\" is disabled.");
        }

        var action = row.Locator(":scope > [data-part=action]");
        if (await action.CountAsync() != 1)
        {
            throw new InvalidOperationException(
                $"\"{item}\" is neither a button nor a link; give it an OnClick or an Href.");
        }

        if (await row.GetAttributeAsync("data-static") is not null)
        {
            if (await action.EvaluateAsync<string>("action => action.localName") == "button")
            {
                throw new InvalidOperationException($"On a static page \"{item}\" does nothing; render the page "
                    + "interactively to use it.");
            }

            await action.ClickAsync();
            return;
        }

        // A prerendered item is replaced once the page is interactive, and its button would lose the click. An item
        // with no OnClick has no count, so following its link doesn't wait.
        await Ready.MarkedAsync(row);
        await Commit.CountedAsync(row, "data-commits", async () =>
        {
            await action.ClickAsync();
            return true;
        });
    }

    private async Task<ILocator> ItemAsync(string item)
    {
        // The list renders with its items, so once it's attached, an item that isn't there won't appear later.
        await Assertions.Expect(List).ToBeAttachedAsync();
        return await Lookup.NamedAsync(Items, item, "[data-part=text]") is [var row] ? row
            : throw new InvalidOperationException($"The list has no item that reads \"{item}\".");
    }

    // A disabled button has the disabled attribute; a disabled link or plain item renders as content with aria-disabled.
    private static async Task<bool> IsDisabledAsync(ILocator row) => await row.Locator(
        ":scope > [data-part=action][disabled], :scope > [data-part=content][aria-disabled=true]").CountAsync() > 0;
}
