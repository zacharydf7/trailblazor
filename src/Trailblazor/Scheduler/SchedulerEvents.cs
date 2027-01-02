using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser select slots, move to a day outside the shown period, move events and scroll the timeline, so the
// public scheduler needn't expose [JSInvokable] methods. A slot of -1 is the day's all-day cell. A move names the event
// by its key's id, the date and slot it would start in, how many slots its end moves on top of that, and the place of
// the resource it would be on among the scheduler's resources, or -1 to keep its own. A selection names its resource
// the same way.
internal sealed class SchedulerEvents(Func<Exception, Task> onException, Func<DateOnly, int, int, int, Task> onSelect,
    Func<DateOnly, Task> onShowDate, Func<string> name,
    Func<string, DateOnly, int, int, int, Task<MoveCheck>> onMoveCheck,
    Func<string, DateOnly, int, int, int, Task<MoveCheck>> onMoveStep, Action<string> onPickUp,
    Action<string> onPutBack, Action<string, bool> onHold, Func<string, DateOnly, int, int, int, string, Task> onMove,
    Func<int, int, int, int, Task> onWindow, Func<string, EventPlace[]> findEvents)
    : ScriptListener(onException)
{
    // The scheduler's accessible name, by which the testing library finds it.
    public string Name() => name();

    [JSInvokable]
    public Task OnSelect(DateOnly date, int first, int last, int resource) =>
        Run(() => onSelect(date, first, last, resource));

    [JSInvokable]
    public Task OnShowDate(DateOnly date) => Run(() => onShowDate(date));

    // Asked as a drag reaches a new place, only when the app checks moves.
    [JSInvokable]
    public Task<MoveCheck> OnMoveCheck(string id, DateOnly date, int slot, int grow, int resource) =>
        Run(() => onMoveCheck(id, date, slot, grow, resource), new MoveCheck(false));

    // A key moved a picked-up event: reads out where it would go, or why it can't.
    [JSInvokable]
    public Task<MoveCheck> OnMoveStep(string id, DateOnly date, int slot, int grow, int resource) =>
        Run(() => onMoveStep(id, date, slot, grow, resource), new MoveCheck(false));

    [JSInvokable]
    public Task OnPickUp(string id) => Run(() => onPickUp(id));

    [JSInvokable]
    public Task OnPutBack(string id) => Run(() => onPutBack(id));

    // A pointer drag started or was cancelled, so the timeline keeps the event drawn while it's dragged.
    [JSInvokable]
    public Task OnHold(string id, bool held) => Run(() => onHold(id, held));

    // The drop: input is how the user moved it, pointer or keyboard.
    [JSInvokable]
    public Task OnMove(string id, DateOnly date, int slot, int grow, int resource, string input) =>
        Run(() => onMove(id, date, slot, grow, resource, input));

    // The timeline's rows and columns in view, sent when they leave those drawn.
    [JSInvokable]
    public Task OnWindow(int firstRow, int lastRow, int firstColumn, int lastColumn) =>
        Run(() => onWindow(firstRow, lastRow, firstColumn, lastColumn));

    // Where the timeline's events with this text are, asked by the testing libraries, since the timeline draws only the
    // rows and columns near the view.
    [JSInvokable]
    public Task<EventPlace[]> FindEvents(string text) => Run(() => Task.FromResult(findEvents(text)), []);
}

// The timeline row an event is in, the column it starts in, and when it starts and ends, as its data-when shows it.
internal sealed record EventPlace(int Row, int Column, string When);
