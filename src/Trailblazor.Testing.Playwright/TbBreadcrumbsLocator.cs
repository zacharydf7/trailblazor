using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbBreadcrumbs</c> trail, found by its name.</summary>
public sealed class TbBreadcrumbsLocator(ILocator scope, string? name)
{
    // Each item holds its separator, then its link, its button or its text.
    private const string Labels = "[data-part=breadcrumb] > [data-part=link], "
        + "[data-part=breadcrumb] > [data-part=button], [data-part=breadcrumb] > [data-part=text]";

    /// <summary>The trail's navigation landmark.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Navigation, name).And(scope.Locator(".tb-breadcrumbs"));

    /// <summary>The items' texts, from the top of the site down to the current page. Steps folded into the "…"
    /// button aren't included.</summary>
    public async Task<IReadOnlyList<string>> ItemsAsync()
    {
        await Element.WaitForAsync();
        return [.. (await Element.Locator(Labels).AllTextContentsAsync()).Select(text => text.Trim())];
    }

    /// <summary>The text of the item marked as the current page, or null when none is.</summary>
    public async Task<string?> CurrentAsync()
    {
        await Element.WaitForAsync();
        var current = Element.Locator(Labels).And(scope.Locator("[aria-current=page]"));
        return await current.CountAsync() == 0 ? null : (await current.TextContentAsync())?.Trim();
    }

    /// <summary>Clicks the item with this text, which follows its link or runs its <c>OnClick</c>, as
    /// <c>TbLinkLocator.ClickAsync</c> does: once the page is interactive, and then it waits until the app has run its
    /// <c>OnClick</c> or the page the link goes to has replaced this one. On a static page it follows a link without
    /// the wait and throws for an item with only <c>OnClick</c>, which does nothing there. A step folded into the "…"
    /// button is chosen from its menu. It throws for a plain-text item.</summary>
    public async Task FollowAsync(string item)
    {
        await Element.WaitForAsync();
        var label = Element.Locator(Labels).Filter(new() { HasTextRegex = new Regex($@"^\s*{Regex.Escape(item)}\s*$") });
        var count = await label.CountAsync();
        var fold = Element.Locator("[data-part=breadcrumb-fold] [aria-haspopup=menu]");
        if (count == 0 && await fold.CountAsync() == 1)
        {
            await new TbMenuLocator(Element, fold).ChooseAsync(item);
            return;
        }

        if (count != 1)
        {
            throw new InvalidOperationException(count == 0
                ? $"The breadcrumb trail has no item that reads \"{item}\"." : $"{count} items read \"{item}\".");
        }

        if (await label.GetAttributeAsync("data-part") == "text")
        {
            throw new InvalidOperationException(
                $"\"{item}\" is plain text; only an item with an Href or an OnClick can be followed.");
        }

        await new TbLinkLocator(Element, label).ClickAsync();
    }
}
