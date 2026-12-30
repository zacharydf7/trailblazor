using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbChip</c>, found by its text.</summary>
public sealed class TbChipDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChipDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chip.</summary>
    public IElement Element => _find();

    /// <summary>The chip's <c>Tone</c>, the color of what it means.</summary>
    public Tone Tone => Tones.Of(_find(), "tb-chip");

    /// <summary>Whether a chip that toggles is selected.</summary>
    public bool IsSelected => _find().QuerySelector("[data-part=action]")!.GetAttribute("aria-pressed") == "true";

    /// <summary>Whether the chip is disabled.</summary>
    public bool IsDisabled => ChipParts.IsDisabled(_find());

    /// <summary>Clicks the chip, as a user does: a chip that toggles is selected or cleared, one with an
    /// <c>OnClick</c> runs it, and one with an <c>Href</c> follows its link, taking the test's
    /// <c>NavigationManager</c> to its address unless it opens in a new tab. It throws for a chip that does nothing when
    /// clicked, a disabled chip, or one on a static page.</summary>
    public async Task ClickAsync()
    {
        var action = ChipParts.Unlocked(_find()).QuerySelector("[data-part=action]")!;
        if (action.LocalName is not ("button" or "a"))
        {
            throw new InvalidOperationException("This chip does nothing when clicked; give it an OnClick, an Href or a "
                + "SelectedChanged.");
        }

        // A link chip with no OnClick renders no click handler, so following its link is all a click does.
        if (action.HasAttribute("blazor:onclick"))
        {
            await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        _scripts.Follow(action);
    }

    /// <summary>Presses the chip's remove button, which raises <c>OnRemove</c>. A chip with no <c>OnRemove</c> has no
    /// remove button, so this throws, as it does for a disabled chip or one on a static page.</summary>
    public async Task RemoveAsync()
    {
        var remove = ChipParts.Unlocked(_find()).QuerySelector("[data-part=remove]") ?? throw new
            InvalidOperationException("This chip has no remove button; it shows only when OnRemove is set.");
        await remove.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
