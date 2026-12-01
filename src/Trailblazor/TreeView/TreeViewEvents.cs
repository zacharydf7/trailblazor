using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser move focus, press the keys that change the tree, report the tree items' order, drag rows over
// others, in the tree or in another list of its MoveGroup, and scroll a virtualized tree, so the public tree needn't
// expose [JSInvokable] methods.
internal sealed class TreeViewEvents(Func<Exception, Task> onException, Func<string, Task> onFocus,
    Func<string, string, bool, bool, Task> onKey, Func<string, string, Task> onExtend, Func<string[], Task> onItemOrder,
    Func<string[], string, TreeMovePosition, Task<MoveCheck>> onDragOver, Func<int, int, Task> onView,
    Func<string, string, Task> onFind, Func<string, string, string?, TreeMovePosition, Task<MoveCheck>> onDragOverList,
    Func<string, string, string?, TreeMovePosition, Task> onDropList)
    : ScriptListener(onException)
{
    // The tree's accessible name, by which the bUnit driver tells whose keys these are.
    public Func<string?> Name { get; init; } = () => null;

    [JSInvokable]
    public Task OnFocus(string key) => Run(() => onFocus(key));

    [JSInvokable]
    public Task OnKey(string key, string pressed, bool shift, bool ctrl) => Run(() => onKey(key, pressed, shift, ctrl));

    [JSInvokable]
    public Task OnExtend(string key, string from) => Run(() => onExtend(key, from));

    [JSInvokable]
    public Task OnItemOrder(string[] ids) => Run(() => onItemOrder(ids));

    [JSInvokable]
    public Task<MoveCheck> OnDragOver(string[] ids, string targetId, TreeMovePosition position) =>
        Run(() => onDragOver(ids, targetId, position), new MoveCheck(false));

    // A row dragged over another list of the group goes before or after that list's item, into a tree's row too, or
    // with no target to that list's end.
    [JSInvokable]
    public Task<MoveCheck> OnDragOverList(string key, string listId, string? targetId, TreeMovePosition position) =>
        Run(() => onDragOverList(key, listId, targetId, position), new MoveCheck(false));

    [JSInvokable]
    public Task OnDropList(string key, string listId, string? targetId, TreeMovePosition position) =>
        Run(() => onDropList(key, listId, targetId, position));

    [JSInvokable]
    public Task OnView(int start, int count) => Run(() => onView(start, count));

    [JSInvokable]
    public Task OnFind(string key, string typed) => Run(() => onFind(key, typed));
}
