using AngleSharp.Dom;

namespace Trailblazor.Testing;

// A drag by a handle within one list or grid: the script reports the item over the target, then drops it there.
internal static class Drag
{
    public static async Task DropAsync(ScriptCalls scripts, string? list, IElement item, IElement target, bool before)
    {
        var events = scripts.Sortable(list);
        var (id, targetId) = (item.GetAttribute("data-key")!, target.GetAttribute("data-key")!);
        await scripts.InvokeAsync(async () =>
        {
            await events.OnDragOver(id, targetId, before);
            await events.OnDrop(id, targetId, before);
        });
    }

    // A tree grid's row goes before, inside or after the target.
    public static async Task DropInTreeAsync(ScriptCalls scripts, string? list, IElement item, IElement target,
        TreeMovePosition position)
    {
        var events = scripts.Sortable(list);
        var (id, targetId) = (item.GetAttribute("data-key")!, target.GetAttribute("data-key")!);
        await scripts.InvokeAsync(async () =>
        {
            await events.OnTreeDragOver(id, targetId, position);
            await events.OnTreeDrop(id, targetId, position);
        });
    }
}
