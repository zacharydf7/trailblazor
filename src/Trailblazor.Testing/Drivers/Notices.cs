using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

internal static class Notices
{
    // A banner's title sits inside its message part, so the text is read from a copy with the title removed.
    internal static string Message(IElement notice)
    {
        var message = (IElement)notice.QuerySelector("[data-part=message]")!.Clone();
        message.QuerySelector("[data-part=title]")?.Remove();
        return Collapsed(message.TextContent);
    }

    internal static async Task CloseAsync(IElement notice)
    {
        if (notice.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the close button does nothing; render the page "
                + "interactively to close it.");
        }

        var close = notice.QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException("There's no close button; it shows only when OnClose is set.");
        await close.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    internal static string Collapsed(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
