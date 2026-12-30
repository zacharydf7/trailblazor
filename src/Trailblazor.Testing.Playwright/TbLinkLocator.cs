using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbLink</c>, found by its accessible name or a locator.</summary>
public sealed class TbLinkLocator(ILocator scope, string name)
{
    // A link found by a locator, or listed by AllAsync, has no name to look for.
    private readonly ILocator? _given;

    internal TbLinkLocator(ILocator scope, ILocator given) : this(scope, "") =>
        _given = given.And(scope.Locator(".tb-link"));

    /// <summary>The link, or the button a link without an address renders.</summary>
    public ILocator Element => _given ?? scope.GetByRole(AriaRole.Link, new() { Name = name, Exact = true })
        .Or(scope.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })).And(scope.Locator(".tb-link"));

    /// <summary>Whether the link is disabled.</summary>
    public async Task<bool> IsDisabledAsync()
    {
        await FoundAsync();
        return await Element.IsDisabledAsync() || await Element.GetAttributeAsync("aria-disabled") == "true";
    }

    /// <summary>Clicks the link, as a user does, once the page is interactive, and waits until the app has run its
    /// <c>OnClick</c>, until the page the link goes to replaces this one, or until a dialog opens. On a static page, a
    /// link with an address is followed without the wait. Throws for a disabled link, or for a link without an address
    /// on a static page, where it does nothing. When no link has the name within five seconds, it throws a
    /// <see cref="TimeoutException"/> that lists the links there.</summary>
    public async Task ClickAsync()
    {
        await FoundAsync();
        if (await Element.GetAttributeAsync("data-static") is not null)
        {
            await ThrowIfDisabledAsync();
            if (await Element.GetAttributeAsync("href") is null)
            {
                throw new InvalidOperationException("On a static page a link without an address does nothing; render "
                    + "the page interactively to use it.");
            }

            await Element.ClickAsync();
            return;
        }

        // A prerendered link is replaced once the page is interactive, and would lose the click's OnClick.
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-clicks", new Regex(@"^\d+$"));
        await ThrowIfDisabledAsync();
        await Commit.ClickedAsync(Element);
    }

    private async Task FoundAsync()
    {
        if (_given is null)
        {
            await Lookup.FoundAsync(Element, scope.GetByRole(AriaRole.Link).Or(scope.GetByRole(AriaRole.Button))
                .And(scope.Locator(".tb-link")), "link", name);
        }

        await Element.WaitForAsync();
    }

    private async Task ThrowIfDisabledAsync()
    {
        if (await IsDisabledAsync())
        {
            throw new InvalidOperationException("The link is disabled, so a user can't click it.");
        }
    }
}
