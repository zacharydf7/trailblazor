using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCard</c>, found by its title.</summary>
public sealed class TbCardDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbCardDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The card.</summary>
    public IElement Element => _find();

    /// <summary>Clicks the card, as a user does, which raises its <c>OnClick</c> and waits until it has run; a card with
    /// an <c>Href</c> that opens in the same tab also takes the test's <c>NavigationManager</c> there. Throws for a card
    /// with neither, and on a static page for one with only an <c>OnClick</c>, since there it does nothing.</summary>
    public async Task ClickAsync()
    {
        var action = TitleOf(_find())!.QuerySelector(":scope > [data-part=link], :scope > [data-part=button]")
            ?? throw new InvalidOperationException("This card does nothing when clicked; give it an OnClick or an Href.");
        if (action.LocalName != "a" && action.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page a card without an address does nothing; render the "
                + "page interactively to use it.");
        }

        await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(action);
    }

    // The card's own title, not that of a card inside it.
    internal static IElement? TitleOf(IElement card) =>
        card.QuerySelector(":scope > [data-part=header] > .tb-card__heading > [data-part=title]");
}
