using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser select slots, move to a day outside the shown period and move events, so the public scheduler
// needn't expose [JSInvokable] methods. A slot of -1 is the day's all-day cell. A move names the event by its key's id,
// the date and slot it would start in, and how many slots its end moves on top of that.
internal sealed class SchedulerEvents(Func<Exception, Task> onException, Func<DateOnly, int, int, Task> onSelect,
    Func<DateOnly, Task> onShowDate, Func<string> name, Func<string, DateOnly, int, int, Task<MoveCheck>> onMoveCheck,
    Func<string, DateOnly, int, int, Task<MoveCheck>> onMoveStep, Action<string> onPickUp, Action<string> onPutBack,
    Func<string, DateOnly, int, int, string, Task> onMove)
    : ScriptListener(onException)
{
    // The scheduler's accessible name, by which the testing library finds it.
    public string Name() => name();

    [JSInvokable]
    public Task OnSelect(DateOnly date, int first, int last) => Run(() => onSelect(date, first, last));

    [JSInvokable]
    public Task OnShowDate(DateOnly date) => Run(() => onShowDate(date));

    // Asked as a drag reaches a new place, only when the app checks moves.
    [JSInvokable]
    public Task<MoveCheck> OnMoveCheck(string id, DateOnly date, int slot, int grow) =>
        Run(() => onMoveCheck(id, date, slot, grow), new MoveCheck(false));

    // A key moved a picked-up event: reads out where it would go, or why it can't.
    [JSInvokable]
    public Task<MoveCheck> OnMoveStep(string id, DateOnly date, int slot, int grow) =>
        Run(() => onMoveStep(id, date, slot, grow), new MoveCheck(false));

    [JSInvokable]
    public Task OnPickUp(string id) => Run(() => onPickUp(id));

    [JSInvokable]
    public Task OnPutBack(string id) => Run(() => onPutBack(id));

    // The drop: input is how the user moved it, pointer or keyboard.
    [JSInvokable]
    public Task OnMove(string id, DateOnly date, int slot, int grow, string input) =>
        Run(() => onMove(id, date, slot, grow, input));
}
