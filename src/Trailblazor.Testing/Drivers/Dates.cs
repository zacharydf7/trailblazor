using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

internal static class Dates
{
    internal static DateOnly? ReadIso(string? text) => string.IsNullOrEmpty(text) ? null
        : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The date fields read and show dates in their culture's Gregorian calendar, so typed text has to use it too.
    internal static CultureInfo CultureOf(IElement field) =>
        CalendarDates.Gregorian(CultureInfo.GetCultureInfo(field.GetAttribute("data-culture") ?? ""));

    internal static void ThrowIfStaticOrLocked(IElement input)
    {
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This field renders as the browser's own date box on a static page, "
                + "which posts with its form; render it on an interactive page to choose a date.");
        }

        Typing.ThrowIfLocked(input, "a date");
    }

    // Clicks the preset with this text in the calendar of the field the box is in.
    internal static async Task ChoosePresetAsync(IElement box, string label)
    {
        ThrowIfStaticOrLocked(box);
        var preset = box.Closest("[data-part=control]")!.QuerySelectorAll("[data-part=preset]")
            .FirstOrDefault(each => each.TextContent.Trim() == label)
            ?? throw new InvalidOperationException($"The field has no preset named \"{label}\".");
        if (Locks.IsLocked(preset))
        {
            throw new InvalidOperationException($"The preset \"{label}\" is turned off, since the field's limits, "
                + "such as Min and Max, rule it out.");
        }

        await preset.ClickAsync(new MouseEventArgs());
    }
}
