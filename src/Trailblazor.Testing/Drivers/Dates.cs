using System.Globalization;
using AngleSharp.Dom;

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
}
