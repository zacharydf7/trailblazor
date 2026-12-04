using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser select slots and move to a day outside the shown period, so the public scheduler needn't expose
// [JSInvokable] methods. A slot of -1 is the day's all-day cell.
internal sealed class SchedulerEvents(Func<Exception, Task> onException, Func<DateOnly, int, int, Task> onSelect,
    Func<DateOnly, Task> onShowDate, Func<string> name)
    : ScriptListener(onException)
{
    // The scheduler's accessible name, by which the testing library finds it.
    public string Name() => name();

    [JSInvokable]
    public Task OnSelect(DateOnly date, int first, int last) => Run(() => onSelect(date, first, last));

    [JSInvokable]
    public Task OnShowDate(DateOnly date) => Run(() => onShowDate(date));
}
