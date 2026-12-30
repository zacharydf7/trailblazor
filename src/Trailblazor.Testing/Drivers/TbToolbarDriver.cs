using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbToolbar</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbToolbarDriver
{
    private readonly Func<IElement> _find;

    internal TbToolbarDriver(Func<IElement> find) => _find = find;

    /// <summary>The toolbar.</summary>
    public IElement Element => _find();

    /// <summary>Whether the toolbar's button with this name is disabled. Throws for a name the toolbar doesn't have.
    /// </summary>
    public bool IsDisabled(string button) => Choices.IsDisabled(Button(button));

    /// <summary>Clicks the toolbar's button with this name, as a user does. bUnit lays nothing out, so no button moves
    /// into the overflow menu. Throws for a disabled button, or on a static page, where the buttons do nothing.
    /// </summary>
    public async Task ClickAsync(string button)
    {
        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the toolbar's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        var only = Button(button);
        if (Choices.IsDisabled(only))
        {
            throw new InvalidOperationException($"The toolbar button \"{button}\" is disabled.");
        }

        await only.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Button(string name)
    {
        // The overflow menu's button, hidden until a button moves into the menu, isn't one of the toolbar's own, and
        // a menu's items are <button> elements with a menu item role.
        var buttons = _find().QuerySelectorAll("button:not([role]), button[role=button]")
            .Where(found => found.Closest("[data-part=overflow]") is null && Choices.NameOf(found) == name).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"The toolbar has no button named \"{name}\"."
            : $"The toolbar has {buttons.Count} buttons named \"{name}\".");
    }
}
