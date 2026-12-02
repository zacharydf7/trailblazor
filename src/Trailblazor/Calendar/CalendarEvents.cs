using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser ask for a cell that isn't shown, pick a cell the keys reached before it showed, and drop a range's
// start with Escape, so the public calendar needn't expose [JSInvokable] methods.
internal sealed class CalendarEvents(Func<Exception, Task> onException, Func<DateOnly, Task> onShowDate,
    Func<DateOnly, Task> onPick, Action onCancelRange)
    : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnShowDate(DateOnly date) => Run(() => onShowDate(date));

    [JSInvokable]
    public Task OnPick(DateOnly date) => Run(() => onPick(date));

    [JSInvokable]
    public Task OnCancelRange() => Run(onCancelRange);
}
