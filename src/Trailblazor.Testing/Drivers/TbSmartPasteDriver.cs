using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSmartPaste</c>, found by its button's <c>Label</c>.</summary>
public sealed class TbSmartPasteDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbSmartPasteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The smart paste, around its button and status.</summary>
    public IElement Element => _find();

    /// <summary>What it last showed beside the button, such as "Filled 3 fields", or an empty string before the first
    /// paste.</summary>
    public string Status => _find().QuerySelector("[data-part=status]")!.TextContent.Trim();

    /// <summary>Presses the button, enters this text in the box that opens, and fills the form from it, which calls
    /// <c>Extract</c>. bUnit has no clipboard to read, so the box opens as it does where the browser won't share the
    /// clipboard. A disabled button throws.</summary>
    public async Task PasteAsync(string text)
    {
        var button = _find().QuerySelector("[data-part=button]")!;
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("The smart paste button is disabled.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await Box().QuerySelector("[data-part=text]")!.ChangeAsync(new ChangeEventArgs { Value = text });
        await Box().QuerySelector("[data-part=fill]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A modal box opens one at a time, so the open one is this button's.
    private IElement Box() => _findAll("dialog.tb-smart-paste__box:not([data-leaving])").SingleOrDefault()
        ?? throw new InvalidOperationException("The paste box didn't open. It opens only when the clipboard can't be "
            + "read, so a test that sets up the script's readClipboard to return a stream fills the form without it.");
}
