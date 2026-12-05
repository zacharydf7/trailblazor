using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbScheduler</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbSchedulerLocator(ILocator scope, string? name)
{
    /// <summary>The scheduler, around its toolbar and grid.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Group, name).And(scope.Locator(".tb-scheduler"));

    private ILocator Grid => Element.Locator("[role=grid]");

    // The grid, or in the agenda view the element around its list of days, which carries the ready mark.
    private ILocator Body => Element.Locator("[data-part=grid]");

    /// <summary>The view shown.</summary>
    public async Task<SchedulerView> ViewAsync() => SchedulerMarks.Parse(await Element.GetAttributeAsync("data-view"));

    /// <summary>The dates shown, in order. In the agenda view, all seven days of its period, those without events
    /// included.</summary>
    public async Task<IReadOnlyList<DateOnly>> DaysAsync() => await ViewAsync() == SchedulerView.Agenda
        ? await AgendaDaysAsync()
        : [.. (await Element.Locator(SchedulerMarks.Days).EvaluateAllAsync<string[]>(
            "days => days.map(day => day.dataset.date)")).Select(SchedulerMarks.Date)];

    /// <summary>The text of each event shown, once each, in the order they show: all-day events, then the others by
    /// the time and day they start. In the month and agenda views, each day's events in turn, those behind "+N more"
    /// included.</summary>
    public async Task<IReadOnlyList<string>> EventsAsync() => await Element.Locator(SchedulerMarks.Starts)
        .EvaluateAllAsync<string[]>("events => events.map(item => item.dataset.text ?? '')");

    private async Task<IReadOnlyList<DateOnly>> PeriodAsync() => await ViewAsync() == SchedulerView.Agenda
        ? await AgendaDaysAsync()
        : [.. (await Element.Locator(SchedulerMarks.Period).EvaluateAllAsync<string[]>(
            "days => days.map(day => day.dataset.date)")).Select(SchedulerMarks.Date)];

    private async Task<IReadOnlyList<DateOnly>> AgendaDaysAsync() =>
        SchedulerMarks.Dates(await Element.Locator(SchedulerMarks.Agenda).GetAttributeAsync("data-dates"));

    /// <summary>Shows the period that holds <paramref name="date"/>, pressing Previous or Next as a user would until
    /// it shows, and waits for the app's <c>DateChanged</c> and data to load. A date already in the period changes
    /// nothing; in the month view, a shaded day of the month before or after shows that month.</summary>
    public async Task GoToAsync(DateOnly date)
    {
        await ReadyAsync();
        while (await PeriodAsync() is var days && !days.Contains(date))
        {
            var part = date < days[0] ? "previous" : "next";
            await Commit.WaitAsync(Element, async () =>
            {
                await Element.Locator($"[data-part=toolbar] [data-part={part}]").ClickAsync();
                return true;
            });
            if ((await PeriodAsync()).SequenceEqual(days))
            {
                throw new InvalidOperationException($"The scheduler stayed on {days[0]:yyyy-MM-dd}.");
            }
        }
    }

    /// <summary>Shows <paramref name="view"/>, pressing its button as a user would, and waits for the app's
    /// <c>ViewChanged</c> and data to load. A view not among the scheduler's <c>Views</c> throws.</summary>
    public async Task ShowViewAsync(SchedulerView view)
    {
        await ReadyAsync();
        var button = Element.Locator($"[data-part=views] [data-view={SchedulerMarks.Mark(view)}]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The scheduler doesn't offer the {view} view.");
        }

        await Commit.WaitAsync(Element, async () =>
        {
            if (await button.GetAttributeAsync("aria-pressed") == "true")
            {
                return false;
            }

            await button.ClickAsync();
            return true;
        });
    }

    /// <summary>Clicks the first event shown with this text, as a user would, and waits for the app's
    /// <c>OnItemClick</c>. In the month view, an event that shows only in a day's "+N more" list is clicked there,
    /// after pressing "+N more". Throws when no event shown has that text.</summary>
    public async Task OpenEventAsync(string text)
    {
        await ReadyAsync();
        var events = Element.Locator("[data-part=event]");
        // [index, listed]: the first event in the grid with this text, or else the first in a "+N more" list.
        var found = await events.EvaluateAllAsync<int[]>("(events, text) => { "
            + "const listed = item => item.closest('[data-part=panel]') !== null; "
            + "const shown = events.findIndex(item => item.dataset.text === text && !listed(item)); "
            + "return shown >= 0 ? [shown, 0] : [events.findIndex(item => item.dataset.text === text), 1]; }", text);
        var index = found[0];
        if (index < 0)
        {
            throw new InvalidOperationException($"No event shown reads \"{text}\".");
        }

        if (found[1] == 1)
        {
            await events.Nth(index).Locator("xpath=ancestor::*[@role='gridcell'][1]//*[@data-part='more']")
                .ClickAsync();
        }

        await Commit.WaitAsync(Element, async () =>
        {
            await events.Nth(index).ClickAsync();
            return true;
        });
    }

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/>, wall times in the scheduler's
    /// zone on one day, after going to that day: it focuses the first slot, widens the selection with Shift+Down Arrow
    /// and presses Space, as a keyboard user would, then waits for the app's <c>OnSlotSelect</c>.
    /// <paramref name="end"/> may be the next midnight. Both must fall on slot boundaries. The month view has no times
    /// and throws, as does the agenda view.</summary>
    public async Task SelectAsync(DateTime start, DateTime end)
    {
        await ReadyAsync();
        var view = await ViewAsync();
        if (view is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(view == SchedulerView.Month ? SchedulerMarks.NoTimesInMonth
                : SchedulerMarks.NothingInAgenda);
        }

        var slots = int.Parse((await Grid.GetAttributeAsync("data-slots"))!, CultureInfo.InvariantCulture);
        var (first, last) = SchedulerMarks.Slots(start, end, slots);
        var date = DateOnly.FromDateTime(start);
        await GoToAsync(date);
        await PressAsync(date, first, last - first);
    }

    /// <summary>Selects the whole of <paramref name="date"/>, after going to that day: it focuses the day's all-day
    /// cell, or its day in the month view, and presses Space, as a keyboard user would, then waits for the app's
    /// <c>OnSlotSelect</c>. The agenda view throws.</summary>
    public async Task SelectAllDayAsync(DateOnly date)
    {
        await ReadyAsync();
        if (await ViewAsync() == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NothingInAgenda);
        }

        await GoToAsync(date);
        await PressAsync(date, -1, 0);
    }

    /// <summary>Moves the first event shown with this text to start in the slot that holds <paramref name="start"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it starts: it focuses the event, picks it up
    /// with Space, moves it with the arrow keys and drops it with Enter, as a keyboard user would, then waits for the
    /// app's answer. The day must be shown with the event. The month and agenda views throw, as do an all-day event,
    /// which moves by days, and an event that can't move.</summary>
    public async Task MoveAsync(string text, DateTime start)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(text);
        if (await NumberAsync(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        var slot = SchedulerMarks.Slot(start, await SlotsAsync());
        await PressMoveAsync(text, item, DateOnly.FromDateTime(start), slot, 0);
    }

    /// <summary>Moves the first event shown with this text to <paramref name="date"/>, keeping its time of day: it
    /// focuses the event, picks it up with Space, moves it with the Left and Right Arrow keys (and Up and Down Arrow
    /// by weeks in the month view) and drops it with Enter, as a keyboard user would, then waits for the app's answer.
    /// The day must be shown with the event. The agenda view throws, as does an event that can't move.</summary>
    public async Task MoveAsync(string text, DateOnly date)
    {
        await ReadyAsync();
        if (await ViewAsync() == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(text);
        await PressMoveAsync(text, item, date, await NumberAsync(item, "data-start-slot"), 0);
    }

    /// <summary>Moves the end of the first event shown with this text to the slot that holds <paramref name="end"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it ends: it focuses the event, picks it up with
    /// Space, moves its end with Shift and Up or Down Arrow and drops it with Enter, as a keyboard user would, then
    /// waits for the app's answer. The month and agenda views throw, as does an event that can't be resized.</summary>
    public async Task ResizeAsync(string text, DateTime end)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.NoResizeInMonth);
        var item = await MovableAsync(text);
        if (await item.GetAttributeAsync("data-resizable") is null)
        {
            throw new InvalidOperationException(SchedulerMarks.CantResize(text));
        }

        var (date, slot) = (SchedulerMarks.Date(await item.GetAttributeAsync("data-start")),
            await NumberAsync(item, "data-start-slot"));
        var grow = SchedulerMarks.Grow(date, await NumberAsync(item, "data-end-slot"), end, await SlotsAsync());
        await PressMoveAsync(text, item, date, slot, grow);
    }

    /// <summary>Drags the first event shown with this text with the mouse so it starts in the slot that holds
    /// <paramref name="start"/>, as <see cref="MoveAsync(string, DateTime)"/> moves it, then waits for the app's
    /// answer. Both the event and that slot must be in view.</summary>
    public async Task DragAsync(string text, DateTime start)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(text);
        if (await NumberAsync(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        await DragToAsync(text, item, DateOnly.FromDateTime(start), SchedulerMarks.Slot(start, await SlotsAsync()));
    }

    /// <summary>Drags the first event shown with this text with the mouse to <paramref name="date"/>, as
    /// <see cref="MoveAsync(string, DateOnly)"/> moves it, then waits for the app's answer. Both the event and that
    /// day must be in view.</summary>
    public async Task DragAsync(string text, DateOnly date)
    {
        await ReadyAsync();
        if (await ViewAsync() == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(text);
        await DragToAsync(text, item, date, await NumberAsync(item, "data-start-slot"));
    }

    private async Task<int> SlotsAsync() =>
        int.Parse((await Grid.GetAttributeAsync("data-slots"))!, CultureInfo.InvariantCulture);

    private static async Task<int> NumberAsync(ILocator item, string attribute) =>
        int.Parse((await item.GetAttributeAsync(attribute))!, CultureInfo.InvariantCulture);

    private async Task ThrowUnlessTimesAsync(string inMonth)
    {
        var view = await ViewAsync();
        if (view is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(view == SchedulerView.Month ? inMonth : SchedulerMarks.NoMovesInAgenda);
        }
    }

    private async Task<ILocator> MovableAsync(string text)
    {
        var starts = Element.Locator(SchedulerMarks.Starts);
        var index = await starts.EvaluateAllAsync<int>(
            "(events, text) => events.findIndex(item => item.dataset.text === text)", text);
        if (index < 0)
        {
            throw new InvalidOperationException($"No event shown reads \"{text}\".");
        }

        var item = starts.Nth(index);
        return await item.GetAttributeAsync("data-movable") is null
            ? throw new InvalidOperationException(SchedulerMarks.CantMove(text)) : item;
    }

    // How many days and slots the event moves, after checking the day is shown and the move changes something.
    private async Task<(int Days, int Slots)> StepsAsync(string text, ILocator item, DateOnly date, int slot, int grow)
    {
        var days = await Element.Locator(SchedulerMarks.Days).EvaluateAllAsync<string[]>(
            "days => days.map(day => day.dataset.date)");
        var (from, to) = (Array.IndexOf(days, await item.GetAttributeAsync("data-start")),
            Array.IndexOf(days, $"{date:yyyy-MM-dd}"));
        if (to < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.NotShown(date));
        }

        // The keys and the pointer move an event by the days between the day pressed and the day reached.
        if (from < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.StartsBefore(text));
        }

        var slots = slot - await NumberAsync(item, "data-start-slot");
        return to == from && slots == 0 && grow == 0
            ? throw new InvalidOperationException(SchedulerMarks.Unchanged(text)) : (to - from, slots);
    }

    private async Task PressMoveAsync(string text, ILocator item, DateOnly date, int slot, int grow)
    {
        var (days, slots) = await StepsAsync(text, item, date, slot, grow);
        var month = await ViewAsync() == SchedulerView.Month;
        var rtl = await Grid.EvaluateAsync<bool>("grid => getComputedStyle(grid).direction === 'rtl'");
        var keyboard = Grid.Page.Keyboard;
        await item.FocusAsync();
        await keyboard.PressAsync(" ");
        // In the month view Up and Down Arrow move a week, so they take the whole weeks and the arrows across the rest.
        var (weeks, across) = month ? (days / 7, days % 7) : (0, days);
        await PressTimesAsync(keyboard, (across > 0) != rtl ? "ArrowRight" : "ArrowLeft", Math.Abs(across));
        await PressTimesAsync(keyboard, weeks + slots > 0 ? "ArrowDown" : "ArrowUp", Math.Abs(weeks + slots));
        await PressTimesAsync(keyboard, grow > 0 ? "Shift+ArrowDown" : "Shift+ArrowUp", Math.Abs(grow));
        await Commit.WaitAsync(Element, async () =>
        {
            await keyboard.PressAsync("Enter");
            return true;
        });
    }

    private static async Task PressTimesAsync(IKeyboard keyboard, string key, int times)
    {
        for (var press = 0; press < times; press++)
        {
            await keyboard.PressAsync(key);
        }
    }

    // Presses the event near its top, in the slot it starts in, and lets go at the same height in the target slot, or
    // in the middle of the target day for an event that moves by days. A bar across days is pressed in its start day,
    // since the move counts from the day pressed. A short first move starts the drag.
    private async Task DragToAsync(string text, ILocator item, DateOnly date, int slot)
    {
        await StepsAsync(text, item, date, slot, 0);
        var points = await item.EvaluateAsync<double[]?>("""
            (item, [date, slot]) => {
                const grid = item.closest('[role=grid]');
                const month = grid.dataset.month !== undefined;
                const target = grid.querySelector(month ? `[data-part=day][data-date="${date}"]`
                    : `[role=gridcell][data-date="${date}"][data-slot="${slot}"]`);
                const [box, from, to] = [item, item.closest('[role=gridcell]'), target]
                    .map(element => element.getBoundingClientRect());
                const byDays = month || slot < 0;
                const x = (Math.max(box.left, from.left) + Math.min(box.right, from.right)) / 2;
                const y = byDays ? box.top + box.height / 2 : box.top + 2;
                const dropX = to.left + to.width / 2;
                const dropY = byDays ? to.top + to.height / 2 : to.top + y - from.top;
                // Another event can lie over the target slot, so the drop point only has to be in view.
                const view = grid.parentElement.getBoundingClientRect();
                const shown = dropX >= Math.max(view.left, 0) && dropX < Math.min(view.right, innerWidth)
                    && dropY >= Math.max(view.top, 0) && dropY < Math.min(view.bottom, innerHeight);
                return item.contains(document.elementFromPoint(x, y)) && shown ? [x, y, dropX, dropY] : null;
            }
            """, new object[] { $"{date:yyyy-MM-dd}", slot })
            ?? throw new InvalidOperationException($"\"{text}\" can't be dragged there: it or its target is out of "
                + "view or covered. Move it with MoveAsync.");
        var mouse = Grid.Page.Mouse;
        await Commit.WaitAsync(Element, async () =>
        {
            await mouse.MoveAsync((float)points[0], (float)points[1]);
            await mouse.DownAsync();
            await mouse.MoveAsync((float)points[0], (float)points[1] + 8, new() { Steps = 2 });
            await mouse.MoveAsync((float)points[2], (float)points[3], new() { Steps = 10 });
            await mouse.UpAsync();
            return true;
        });
    }

    private async Task PressAsync(DateOnly date, int slot, int wider)
    {
        var cell = Grid.Locator($"[role=gridcell][data-date=\"{date:yyyy-MM-dd}\"][data-slot=\"{slot}\"]");
        await cell.FocusAsync();
        for (var step = 0; step < wider; step++)
        {
            await Grid.Page.Keyboard.PressAsync("Shift+ArrowDown");
        }

        await Commit.WaitAsync(Element, async () =>
        {
            await Grid.Page.Keyboard.PressAsync(" ");
            return true;
        });
    }

    // A prerendered scheduler is replaced once the page is interactive, and its script attaches after that.
    private async Task ReadyAsync()
    {
        if (await Element.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("On a static page the scheduler's toolbar and grid do nothing; render "
                + "the page interactively to use it.");
        }

        await Assertions.Expect(Body).ToHaveAttributeAsync("data-ready", "");
    }
}
