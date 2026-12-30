using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbCard</c>, found by its title. The title of one with <c>NewTab</c> includes the hint, as in
/// <c>Card("Park map (opens in a new tab)")</c>.</summary>
public sealed class TbCardLocator(ILocator scope, string title)
{
    // The card's own title, not that of a card inside it.
    private const string Title = ":scope > [data-part=header] > .tb-card__heading > [data-part=title]";

    /// <summary>The card.</summary>
    public ILocator Element => scope.Locator(".tb-card").Filter(new()
    {
        Has = scope.Page.Locator(Title).And(scope.Page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })),
    });

    /// <summary>Clicks the card, as a user does, once the page is interactive, and waits until the app has run its
    /// <c>OnClick</c>, until the page its <c>Href</c> goes to replaces this one, or until a dialog opens. On a static
    /// page, a card with an <c>Href</c> is followed without the wait. Throws for a card with neither, and on a static
    /// page for one with only an <c>OnClick</c>, where it does nothing.</summary>
    public async Task ClickAsync()
    {
        await Element.WaitForAsync();
        var action = Element.Locator($"{Title} > [data-part=link], {Title} > [data-part=button]");
        if (await action.CountAsync() == 0)
        {
            throw new InvalidOperationException("This card does nothing when clicked; give it an OnClick or an Href.");
        }

        if (await action.GetAttributeAsync("data-static") is not null)
        {
            if (await action.GetAttributeAsync("href") is null)
            {
                throw new InvalidOperationException("On a static page a card without an address does nothing; render "
                    + "the page interactively to use it.");
            }

            await action.ClickAsync();
            return;
        }

        // A prerendered card is replaced once the page is interactive, and would lose the click's OnClick.
        await Assertions.Expect(action).ToHaveAttributeAsync("data-clicks", new Regex(@"^\d+$"));
        await Commit.ClickedAsync(action);
    }
}
