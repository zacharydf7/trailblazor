using System.Text.Json;
using AngleSharp.Dom;

namespace Trailblazor.Testing;

// The app's tooltip text that a chart writes on a series' marks, as a JSON array with an entry for each place.
internal static class TooltipTexts
{
    internal static string? At(IElement? marks, int place)
    {
        if (marks?.GetAttribute("data-tooltips") is not { } texts)
        {
            return null;
        }

        using var document = JsonDocument.Parse(texts);
        return document.RootElement[place].GetString();
    }
}
