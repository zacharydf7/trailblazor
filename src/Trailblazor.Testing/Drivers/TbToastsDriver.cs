using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>The toasts from <c>IToastService</c>, which the rendered <c>TbRoot</c> shows.</summary>
public sealed class TbToastsDriver
{
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbToastsDriver(Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_findAll, _scripts) = (findAll, scripts);

    /// <summary>The toaster that shows the toasts: the topmost modal dialog's while one is open, or else
    /// <c>TbRoot</c>'s.</summary>
    public IElement Element => _findAll(".tb-toaster[data-active]") is var toasters && toasters.Count == 1 ? toasters[0]
        : throw new InvalidOperationException($"Expected one toaster showing toasts, found {toasters.Count}; render "
            + "TbRoot.");

    /// <summary>Waits for a toast whose text contains this and returns it, to read it or click its action. Like
    /// Playwright's text match, it ignores case and runs of whitespace. When several match, as when the same action
    /// ran twice, this returns the newest. When none shows within bUnit's wait timeout, this throws bUnit's
    /// <c>WaitForFailedException</c>.</summary>
    public async Task<IElement> WaitForAsync(string text)
    {
        var wanted = Collapsed(text);
        // A toast that is leaving stays in the markup while it fades. The newest has the highest order, whichever
        // position's list it is in.
        IElement? Newest() => _findAll("[data-part=toast]:not([data-leaving])")
            .Where(toast => Collapsed(toast.TextContent).Contains(wanted, StringComparison.OrdinalIgnoreCase))
            .MaxBy(toast => long.Parse(toast.GetAttribute("data-order")!, CultureInfo.InvariantCulture));
        await _scripts.WaitForAsync(() => Newest() is not null);
        return Newest()!;
    }

    /// <summary>Waits for a toast whose text contains this, as <see cref="WaitForAsync"/> does, and reads its
    /// <c>Tone</c>, the color of what it means, such as <see cref="Tone.Danger"/> for an error.</summary>
    public async Task<Tone> ToneAsync(string text) => Tones.Of(await WaitForAsync(text), "tb-toast");

    /// <summary>Waits for a toast whose text contains this, as <see cref="WaitForAsync"/> does, and closes it with its
    /// dismiss button.</summary>
    public async Task DismissAsync(string text)
    {
        var toast = await WaitForAsync(text);
        await toast.QuerySelector("[data-part=close]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Waits for a toast whose text contains this, as <see cref="WaitForAsync"/> does, and clicks its action
    /// button, such as <c>Undo</c>, which closes the toast and runs the action. Throws when the toast's action has
    /// another name, or it has none.</summary>
    public async Task ChooseAsync(string text, string action)
    {
        var button = (await WaitForAsync(text)).QuerySelector("[data-part=action]");
        if (button is null || Choices.NameOf(button) != action)
        {
            throw new InvalidOperationException($"The toast showing \"{text}\" has no action named \"{action}\".");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private static string Collapsed(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
