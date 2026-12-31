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

    internal static bool IsOpen(IElement box) => Trigger(box)?.HasAttribute("data-open") == true;

    // Opens or closes the calendar of the field the box is in.
    internal static async Task SetOpenAsync(IElement box, ScriptCalls scripts, bool open)
    {
        if (open && box.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This field renders as the browser's own date box on a static page, "
                + "which has no calendar to open; render it on an interactive page to open one.");
        }

        if (open && Locks.IsLocked(box))
        {
            throw new InvalidOperationException("This field is read-only or disabled, so its calendar can't open.");
        }

        if (IsOpen(box) != open)
        {
            await scripts.ToggleCalendarAsync(Trigger(box)!.GetAttribute("aria-controls")!, open);
        }
    }

    // The calendar's own button, not one of a popover in the field's Start or End. A static page's box has none.
    private static IElement? Trigger(IElement box) => box.Closest("[data-part=control]")!.QuerySelector(
        "[data-tb-field-anchor] > [data-part=trigger], [data-part=end] > [data-part=trigger]");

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
