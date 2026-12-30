using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbToolbar</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbToolbarLocator(ILocator scope, string? name)
{
    /// <summary>The toolbar.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Toolbar, name).And(scope.Locator(".tb-toolbar"));

    /// <summary>Whether the toolbar's button with this name is disabled, whether it shows in the toolbar or has moved
    /// into the overflow menu. Throws for a name the toolbar doesn't have.</summary>
    public async Task<bool> IsDisabledAsync(string button)
    {
        await Element.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        // A button that has moved into the overflow menu stays in the toolbar, hidden.
        var found = Own(button, hidden: true);
        return await found.CountAsync() > 0 ? await found.IsDisabledAsync() : throw NoButton(button);
    }

    /// <summary>Clicks the toolbar's button with this name, as a user does, once the toolbar has fitted its buttons,
    /// and waits until the app's handler has run. A button that moved into the overflow menu is chosen from that menu
    /// instead. Throws for a disabled button, a name
    /// the toolbar doesn't have, or a static page, where the buttons do nothing.</summary>
    public async Task ClickAsync(string button)
    {
        if (await IsStaticAsync())
        {
            throw new InvalidOperationException("On a static page the toolbar's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        await FittedAsync();
        var shown = Own(button, hidden: false);
        if (await shown.CountAsync() > 0)
        {
            if (await shown.IsDisabledAsync())
            {
                throw new InvalidOperationException($"The toolbar button \"{button}\" is disabled.");
            }

            await Commit.ClickedAsync(shown);
            return;
        }

        await (await OverflowAsync(button)).ChooseAsync(button);
    }

    private async Task<bool> IsStaticAsync()
    {
        await Element.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return await Element.GetAttributeAsync("data-static") is not null;
    }

    private async Task FittedAsync()
    {
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        // A resize refits the toolbar a frame later and can move a button into the overflow menu, so this waits a frame
        // for the toolbar's resize observer to mark the fit, then for that fit to finish.
        await Element.EvaluateAsync("toolbar => new Promise(done => requestAnimationFrame(() => setTimeout(done)))");
        await Assertions.Expect(Element).Not.ToHaveAttributeAsync("data-fitting", "");
    }

    // The overflow menu's button, shown once a button moves into the menu, isn't one of the toolbar's own.
    private ILocator Own(string button, bool hidden) =>
        Element.GetByRole(AriaRole.Button, new() { Name = button, Exact = true, IncludeHidden = hidden })
            .And(Element.Locator(":not([data-part=overflow] *)"));

    // The overflow menu, where a button that doesn't show has to be.
    private async Task<TbMenuLocator> OverflowAsync(string button)
    {
        var overflow = Element.Locator("[data-part=overflow][data-shown]");
        return await overflow.CountAsync() > 0 ? new(overflow, overflow.Locator("[data-part=trigger]"))
            : throw NoButton(button);
    }

    private static InvalidOperationException NoButton(string button) =>
        new($"The toolbar has no button named \"{button}\".");
}
