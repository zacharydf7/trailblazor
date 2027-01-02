using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbInPlaceEditor</c>, found by its <c>Label</c>.</summary>
public sealed class TbInPlaceEditorLocator(ILocator scope, string label)
{
    /// <summary>The editor's root, which has <c>data-editing</c> while the editor shows.</summary>
    public ILocator Element => scope.Locator(".tb-in-place-editor").Filter(new()
    {
        Has = scope.Page.Locator("[data-part=label]").GetByText(label, new() { Exact = true }),
    });

    /// <summary>Whether the editor shows, rather than the value.</summary>
    public async Task<bool> IsEditingAsync() => await Element.GetAttributeAsync("data-editing") is not null;

    /// <summary>The value's text while it shows, or the placeholder while it's empty.</summary>
    public async Task<string> TextAsync() =>
        (await Element.Locator("[data-part=value]").TextContentAsync())!.Trim();

    /// <summary>The error the editor shows after its <c>OnSave</c> failed to save the draft, or null. A field's own
    /// message is read through the field's helper.</summary>
    public async Task<string?> ErrorAsync()
    {
        await Lookup.InPageAsync(Element);
        var error = Element.Locator(":scope > [data-part=error]");
        return await error.CountAsync() == 0 ? null : (await error.TextContentAsync())!.Trim();
    }

    /// <summary>Presses the value once the page is interactive, and waits until the app's <c>EditingChanged</c> has
    /// finished and the editor shows with focus in it, so the test can type straight away.</summary>
    public async Task EditAsync()
    {
        await Ready.MarkedAsync(Element);
        await PressAsync("display");
        await Assertions.Expect(Element.Locator("[data-part=editor]:focus-within")).ToHaveCountAsync(1);
    }

    /// <summary>Presses the save button and waits until the save has finished, the app's <c>OnSave</c>,
    /// <c>ValueChanged</c> and <c>EditingChanged</c> included. The value then shows again. If a field rejects the draft,
    /// the editor stays open with the field's message; if <c>OnSave</c> fails, it stays open and
    /// <see cref="ErrorAsync"/> reads the message.</summary>
    public Task SaveAsync() => PressAsync("save");

    /// <summary>Presses the cancel button, and waits until the value shows again and the app's <c>EditingChanged</c> has
    /// finished.</summary>
    public Task CancelAsync() => PressAsync("cancel");

    private Task PressAsync(string part) => Commit.WaitAsync(Element, async () =>
    {
        await Element.Locator($"[data-part={part}]").ClickAsync();
        return true;
    });
}
