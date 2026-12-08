using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests;

// Draws the menus that wait for their first use, such as those of move handles, for a test that reads their items.
internal static class MenuDrawing
{
    public static IRenderedComponent<TComponent> DrawMenus<TComponent>(this IRenderedComponent<TComponent> cut)
        where TComponent : IComponent
    {
        foreach (var id in cut.FindAll("[aria-haspopup=menu][data-attach-on-use]").Select(each => each.Id).ToList())
        {
            cut.Find($"[id='{id}']").PointerEnter();
        }

        return cut;
    }
}
