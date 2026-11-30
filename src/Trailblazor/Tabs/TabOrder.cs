using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser report the tabs' markup order, the tab the arrow keys select, the tab a key closes and the tab a
// drag or a key moves, so the public TbTabs needn't expose a [JSInvokable] method. A moved tab comes with its name as
// screen readers read it, which only the browser knows for a tab with TextContent.
internal sealed class TabOrder(Func<Exception, Task> onException, Func<string[], Task> onReorder,
    Func<string, Task> onSelect, Func<string, Task> onClose, Func<string, string, string, Task> onMove,
    Func<string, string, bool, string, Task> onDrop, Func<string, bool> holds)
    : ScriptListener(onException)
{
    // Whether these tabs hold the tab with this element id, by which the bUnit driver finds the tabs' callback.
    public bool Holds(string tabId) => holds(tabId);

    [JSInvokable]
    public Task OnReorder(string[] tabIds) => Run(() => onReorder(tabIds));

    [JSInvokable]
    public Task OnSelect(string tabId) => Run(() => onSelect(tabId));

    [JSInvokable]
    public Task OnClose(string tabId) => Run(() => onClose(tabId));

    // The key is ArrowUp or ArrowDown for a place back or on, whichever way the list runs, or Home or End.
    [JSInvokable]
    public Task OnMove(string tabId, string key, string name) => Run(() => onMove(tabId, key, name));

    [JSInvokable]
    public Task OnDrop(string tabId, string targetId, bool before, string name) =>
        Run(() => onDrop(tabId, targetId, before, name));
}
