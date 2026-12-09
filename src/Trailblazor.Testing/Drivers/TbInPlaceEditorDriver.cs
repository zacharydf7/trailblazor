using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbInPlaceEditor</c>, found by its <c>Label</c>.</summary>
public sealed class TbInPlaceEditorDriver
{
    private readonly Func<IElement> _find;

    internal TbInPlaceEditorDriver(Func<IElement> find) => _find = find;

    /// <summary>The editor.</summary>
    public IElement Element => _find();

    /// <summary>Whether the editor shows, rather than the value.</summary>
    public bool IsEditing => _find().HasAttribute("data-editing");

    /// <summary>The value's text while it shows, or the placeholder while it's empty.</summary>
    public string Text => _find().QuerySelector("[data-part=value]")?.TextContent.Trim()
        ?? throw new InvalidOperationException("The in-place editor is editing; save or cancel it to read its value.");

    /// <summary>The error the editor shows after its <c>OnSave</c> failed to save the draft, or null. A field's own
    /// message is read through the field's helper.</summary>
    public string? Error => _find().QuerySelector(":scope > [data-part=error]")?.TextContent.Trim();

    /// <summary>Presses the value to start editing it. Throws while it's editing already, or disabled.</summary>
    public async Task EditAsync()
    {
        var display = _find().QuerySelector("[data-part=display]")
            ?? throw new InvalidOperationException("The in-place editor is editing already.");
        if (display.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This in-place editor is disabled.");
        }

        await display.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Presses the save button and waits until the save has finished, the app's <c>OnSave</c> included. The
    /// value then shows the draft. If a field rejects the draft, the editor stays open with the field's message; if
    /// <c>OnSave</c> fails, it stays open and <see cref="Error"/> reads the message. Throws while the value shows.
    /// </summary>
    public Task SaveAsync() => PressAsync("save");

    /// <summary>Presses the cancel button, which throws the draft away. Throws while the value shows.</summary>
    public Task CancelAsync() => PressAsync("cancel");

    private async Task PressAsync(string part)
    {
        var button = _find().QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException("The in-place editor isn't editing; call EditAsync first.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
