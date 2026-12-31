using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser choose several options at once, and asks about options that aren't in the page, so the public
// listbox needn't expose [JSInvokable] methods.
internal sealed class ListBoxEvents(Func<Exception, Task> onException, Func<Task> onChooseAll,
    Func<string[], bool, bool, bool, Task> onChooseRange, Func<string?, string, bool, Task> onChooseBetween,
    Func<string, Task> onChooseOnly, Func<string, Task> onFilter, Func<int, string, Task<int>> onFind)
    : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnChooseAll() => Run(() => onChooseAll());

    // all marks the range as Ctrl+A over the options a filter shows, and keyboard as chosen by keys, Ctrl+A or
    // Shift+Arrow; with neither, it's a Shift+click.
    [JSInvokable]
    public Task OnChooseRange(string[] ids, bool last, bool all, bool keyboard) =>
        Run(() => onChooseRange(ids, last, all, keyboard));

    // A range in a virtualized list goes by the ids of its ends, since the options between may not be in the page.
    [JSInvokable]
    public Task OnChooseBetween(string? fromId, string toId, bool keyboard) =>
        Run(() => onChooseBetween(fromId, toId, keyboard));

    // Alt+Up and Alt+Down in a transfer list choose the active option before moving it, in place of the one they chose
    // before.
    [JSInvokable]
    public Task OnChooseOnly(string id) => Run(() => onChooseOnly(id));

    // A virtualized list filters, and finds typed text, on the server, where all its options are.
    [JSInvokable]
    public Task OnFilter(string query) => Run(() => onFilter(query));

    [JSInvokable]
    public Task<int> OnFind(int from, string typed) => Run(() => onFind(from, typed), -1);
}
