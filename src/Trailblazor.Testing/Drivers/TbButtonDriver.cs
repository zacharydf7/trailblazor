using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbButton</c> or <c>TbIconButton</c>, found by its accessible name or its
/// element.</summary>
public sealed class TbButtonDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbButtonDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The button.</summary>
    public IElement Element => _find();

    /// <summary>The button's <c>Tone</c>, its own or the one its <c>TbButtonGroup</c> gives it.</summary>
    public Tone Tone => Tones.Of(_find(), "tb-button");

    /// <summary>Whether the button is busy, as <c>Loading</c> or a click still running makes it; a busy button ignores
    /// clicks.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";

    /// <summary>Whether a toggle button is pressed.</summary>
    public bool IsPressed => _find().GetAttribute("aria-pressed") == "true";

    /// <summary>Whether a toggle button shows its mixed state, on for only part of what it acts on.</summary>
    public bool IsMixed => _find().GetAttribute("aria-pressed") == "mixed";

    /// <summary>Whether the button is off, by its own <c>Disabled</c>, its group's or its form's, including one that
    /// stays focusable to show its <c>DisabledReason</c>. A busy button isn't disabled.</summary>
    public bool IsDisabled => _find().HasAttribute("data-disabled");

    /// <summary>The <c>DisabledReason</c> a disabled button shows and is described by, or null when it shows none.
    /// </summary>
    public string? DisabledReason => Choices.ReasonOf(_find());

    /// <summary>Clicks the button, as a user does, which raises its <c>OnClick</c>; a link button that opens in the
    /// same tab also takes the test's <c>NavigationManager</c> to its address. Throws for a busy or disabled button, and
    /// on a static page for any button but a link, since there it does nothing or the browser posts its form.</summary>
    public async Task ClickAsync()
    {
        var button = _find();
        ThrowIfOff(button);
        if (button.LocalName != "a" && button.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the button does nothing, or the browser posts its "
                + "form; render the page interactively to use it.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(button);
    }

    // bUnit runs a disabled button's own handler, which no browser does.
    internal static void ThrowIfOff(IElement button)
    {
        if (button.GetAttribute("aria-busy") == "true")
        {
            throw new InvalidOperationException("The button is busy, so it ignores clicks until its Loading, its "
                + "form's submit or its running click ends.");
        }

        if (Choices.IsDisabled(button))
        {
            throw new InvalidOperationException("The button is disabled, so a user can't click it.");
        }
    }
}
