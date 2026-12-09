using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTextField</c> or <c>TbCodeField</c>, found by its label.</summary>
public sealed class TbTextFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbTextFieldDriver(Func<IElement> find, ScriptCalls scripts) : base(find) =>
        (_find, _scripts) = (find, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>Waits until the field shows this text, such as once the app has filled it in after a load. Throws once
    /// bUnit's wait times out, naming the text last read.</summary>
    public Task ExpectTextAsync(string text) => Retry.UntilAsync(_scripts, () => Text, shown => shown == text,
        "the text", $"\"{text}\"", shown => $"\"{shown}\"");

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does. It sends
    /// whichever of the input and change events the field listens for, so a mask or check runs as in a browser. A
    /// read-only or disabled field throws, since a user can't type into it.</summary>
    public async Task EnterAsync(string text)
    {
        Typing.ThrowIfLocked(_find(), "text");
        if (_find().HasAttribute("blazor:oninput"))
        {
            await _find().InputAsync(new ChangeEventArgs { Value = text });
        }

        if (_find().HasAttribute("blazor:onchange"))
        {
            await _find().ChangeAsync(new ChangeEventArgs { Value = text });
        }

        await LeaveAsync();
    }

    /// <summary>Presses Enter in the field, as a user does, and waits until its <c>OnEnter</c> has run. Throws for a
    /// field without an <c>OnEnter</c>, a multi-line field, where Enter adds a line, and a disabled field.</summary>
    public async Task PressEnterAsync()
    {
        var input = _find();
        if (Choices.IsDisabled(input))
        {
            throw new InvalidOperationException("This field is disabled, so a user can't press Enter in it.");
        }

        if (!input.HasAttribute("blazor:ontbenter"))
        {
            throw new InvalidOperationException("This field has no OnEnter for Enter to raise, or takes several "
                + "lines, where Enter adds a line.");
        }

        await input.TriggerEventAsync("ontbenter", EventArgs.Empty);
    }

    /// <summary>Whether a <c>Revealable</c> password field shows its password.</summary>
    public bool IsPasswordShown => RevealButton()?.GetAttribute("aria-pressed") == "true";

    /// <summary>Shows the password with the field's show-password button, as a user does, unless it shows already. A
    /// field that isn't <c>Revealable</c>, or is read-only or disabled, throws.</summary>
    public async Task ShowPasswordAsync() => await RevealAsync(true);

    /// <summary>Hides the password with the field's show-password button, unless it's hidden already, and throws as
    /// <see cref="ShowPasswordAsync"/> does.</summary>
    public async Task HidePasswordAsync() => await RevealAsync(false);

    private IElement? RevealButton() => _find().Closest(".tb-field")?.QuerySelector("[data-part=reveal]");

    private async Task RevealAsync(bool shown)
    {
        var button = RevealButton() ?? throw new InvalidOperationException(
            "The field has no show-password button; make it Revealable, with Type set to Password.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("The field is read-only or disabled, so its password stays hidden.");
        }

        if (IsPasswordShown != shown)
        {
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }
}
