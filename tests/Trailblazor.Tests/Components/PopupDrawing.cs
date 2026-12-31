using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

internal static class PopupDrawing
{
    // Focuses each date picker's and tree select's button, as Tab does on the way to opening it, which draws the
    // calendar or tree a test then reads.
    public static IRenderedComponent<T> DrawPopups<T>(this IRenderedComponent<T> cut) where T : IComponent
    {
        while (cut.FindAll("[data-draw-on-use]") is [var trigger, ..])
        {
            trigger.Focus();
        }

        return cut;
    }
}
