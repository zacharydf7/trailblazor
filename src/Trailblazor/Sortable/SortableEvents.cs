using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears drags and move keys from sortable.js, so the public components needn't expose [JSInvokable] methods. Items are
// named by their key's id, not their place, since a key pressed before the last move shows would name a stale place.
// Only a sortable list in a group hears moves to another list, named by its id, and only one that draws just the
// items near the view hears the view and the item the browser holds, and only a tree grid hears rows dropped before,
// inside or after another.
internal sealed class SortableEvents(Func<Exception, Task> onException,
    Func<string, string, bool, Task<MoveCheck>> onDragOver, Func<string, string, bool, Task> onDrop,
    Func<string, string, Task> onKey,
    Func<string, string, string?, TreeMovePosition, Task<MoveCheck>>? onDragOverList = null,
    Func<string, string, string?, TreeMovePosition, Task>? onDropList = null,
    Func<string, string, Task<string?>>? onListKey = null, Action<int, int>? onView = null,
    Action<string>? onHold = null,
    Func<string, string, TreeMovePosition, Task<MoveCheck>>? onTreeDragOver = null,
    Func<string, string, TreeMovePosition, Task>? onTreeDrop = null)
    : ScriptListener(onException)
{
    // The list's or grid's accessible name, by which the bUnit drivers tell whose drags these are.
    public Func<string?> Name { get; init; } = () => null;

    [JSInvokable]
    public Task<MoveCheck> OnDragOver(string id, string targetId, bool before) =>
        Run(() => onDragOver(id, targetId, before), new MoveCheck(false));

    [JSInvokable]
    public Task OnDrop(string id, string targetId, bool before) => Run(() => onDrop(id, targetId, before));

    [JSInvokable]
    public Task OnKey(string id, string key) => Run(() => onKey(id, key));

    // The item goes before or after the target, or into it in a tree view; the target is null for a drop past the
    // other list's last item, or on an empty list.
    [JSInvokable]
    public Task<MoveCheck> OnDragOverList(string id, string listId, string? targetId, TreeMovePosition position) =>
        Run(() => onDragOverList?.Invoke(id, listId, targetId, position) ?? Task.FromResult(new MoveCheck(false)),
            new MoveCheck(false));

    [JSInvokable]
    public Task OnDropList(string id, string listId, string? targetId, TreeMovePosition position) =>
        Run(() => onDropList?.Invoke(id, listId, targetId, position) ?? Task.CompletedTask);

    // Gives the id the item has in the other list, or null when it didn't move.
    [JSInvokable]
    public Task<string?> OnListKey(string id, string listId) =>
        Run(() => onListKey?.Invoke(id, listId) ?? Task.FromResult<string?>(null), null);

    [JSInvokable]
    public Task<MoveCheck> OnTreeDragOver(string id, string targetId, TreeMovePosition position) =>
        Run(() => onTreeDragOver?.Invoke(id, targetId, position) ?? Task.FromResult(new MoveCheck(false)),
            new MoveCheck(false));

    [JSInvokable]
    public Task OnTreeDrop(string id, string targetId, TreeMovePosition position) =>
        Run(() => onTreeDrop?.Invoke(id, targetId, position) ?? Task.CompletedTask);

    // The first item to draw and how many to draw from there: those in view, with some to spare either side.
    [JSInvokable]
    public Task OnView(int start, int count) => Run(() => onView?.Invoke(start, count));

    // The item whose handle has focus or is being dragged.
    [JSInvokable]
    public Task OnHold(string id) => Run(() => onHold?.Invoke(id));
}
