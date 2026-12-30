using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbLink</c>, found by its accessible name or its element.</summary>
public sealed class TbLinkDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbLinkDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The link.</summary>
    public IElement Element => _find();

    /// <summary>Whether the link is disabled.</summary>
    public bool IsDisabled => Choices.IsDisabled(_find());

    /// <summary>Clicks the link, as a user does, which raises its <c>OnClick</c> and waits until it has run; a link
    /// with an address that opens in the same tab also takes the test's <c>NavigationManager</c> there. Throws for a
    /// disabled link, and on a static page for a link without an address, since there it does nothing.</summary>
    public async Task ClickAsync()
    {
        var link = _find();
        if (IsDisabled)
        {
            throw new InvalidOperationException("The link is disabled, so a user can't click it.");
        }

        if (link.LocalName != "a" && link.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page a link without an address does nothing; render the "
                + "page interactively to use it.");
        }

        await link.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(link);
    }
}
