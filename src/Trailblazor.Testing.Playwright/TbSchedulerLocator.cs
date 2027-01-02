using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbScheduler</c>, found by its <c>AriaLabel</c>, or the only one in the scope. The helpers that act on
/// an event find it with a <see cref="SchedulerEventMatch"/>: a plain string finds the first event shown with exactly
/// that text, and a match can also name the date or time it starts.</summary>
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
    /// included, and in the timeline all its days, those not drawn included.</summary>
    public async Task<IReadOnlyList<DateOnly>> DaysAsync() => await ViewAsync() switch
    {
        SchedulerView.Agenda => await AgendaDaysAsync(),
        SchedulerView.Timeline => await TimelineDaysAsync(),
        _ => await DatesAsync(SchedulerMarks.Days),
    };

    /// <summary>The names of the resources drawn, in order: the timeline's rows near the view, or those of the
    /// resource columns. Empty in a view that shows no resources.</summary>
    public async Task<IReadOnlyList<string>> ResourcesAsync()
    {
        await Lookup.InPageAsync(Element);
        return [.. (await Element.Locator(SchedulerMarks.Resources).EvaluateAllAsync<string[]>(
            "headers => headers.map(header => header.textContent.trim())")).Distinct()];
    }

    /// <summary>The text of each event shown, once each, in the order they show: all-day events, then the others by
    /// the time and day they start. In the month and agenda views, each day's events in turn, those behind "+N more"
    /// included. In the timeline, only the events drawn, near the view.</summary>
    public async Task<IReadOnlyList<string>> EventsAsync()
    {
        await Lookup.InPageAsync(Element);
        return await Element.Locator(SchedulerMarks.Starts)
            .EvaluateAllAsync<string[]>("events => events.map(item => item.dataset.text ?? '')");
    }

    /// <summary>Each event <see cref="EventsAsync"/> lists, in the same order, with when it starts and ends, so a test
    /// can check where a move put it.</summary>
    public async Task<IReadOnlyList<SchedulerEventInfo>> EventDetailsAsync()
    {
        await Lookup.InPageAsync(Element);
        return [.. (await TextsAndTimesAsync(SchedulerMarks.Starts))
            .Select(item => SchedulerMarks.Info(item[0], item[1]))];
    }

    // The data-text and data-when of each event this selector finds.
    private Task<string[][]> TextsAndTimesAsync(string events) => Element.Locator(events).EvaluateAllAsync<string[][]>(
        "events => events.map(item => [item.dataset.text, item.dataset.when])");

    private async Task<IReadOnlyList<DateOnly>> PeriodAsync() => await ViewAsync() switch
    {
        SchedulerView.Agenda => await AgendaDaysAsync(),
        SchedulerView.Timeline => await TimelineDaysAsync(),
        _ => await DatesAsync(SchedulerMarks.Period),
    };

    private async Task<IReadOnlyList<DateOnly>> DatesAsync(string selector) => [.. (await Element.Locator(selector)
        .EvaluateAllAsync<string[]>("days => days.map(day => day.dataset.date)")).Select(SchedulerMarks.Date)
        .Distinct()];

    private async Task<IReadOnlyList<DateOnly>> TimelineDaysAsync() => SchedulerMarks.TimelineDays(
        await Grid.GetAttributeAsync("data-first-date"), await Grid.GetAttributeAsync("data-days"));

    private async Task<IReadOnlyList<DateOnly>> AgendaDaysAsync() =>
        SchedulerMarks.Dates(await Element.Locator(SchedulerMarks.Agenda).GetAttributeAsync("data-dates"));

    /// <summary>Shows the period that holds <paramref name="date"/>, pressing Previous or Next as a user would until
    /// it shows, and waits for the app's <c>DateChanged</c> and data to load. A date already in the period changes
    /// nothing; in the month view, a shaded day of the month before or after shows that month. A day <c>WorkDays</c>
    /// leaves out of the work week view throws.</summary>
    public async Task GoToAsync(DateOnly date)
    {
        await ReadyAsync();
        string? pressed = null;
        while (await PeriodAsync() is var days && !days.Contains(date))
        {
            var part = date < days[0] ? "previous" : "next";
            if (pressed is not null && part != pressed)
            {
                throw new InvalidOperationException(SchedulerMarks.NeverShown(date));
            }

            pressed = part;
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

    /// <summary>Clicks the event, as a user would, and waits for the app's <c>OnItemClick</c>. In the month view, or a
    /// timeline slot, an event that shows only in a "+N more" list is clicked there, after pressing "+N more". In the
    /// timeline, a drawn event that matches is used first, otherwise the scheduler's first, the earliest in the top row
    /// that has one, and it first scrolls that event's row and start into view, wherever they are. With a
    /// <c>DataProvider</c>, when the rows loaded have no event that matches, it scrolls through the rows from the top,
    /// waiting for each view's events to load, until it finds one. Throws when no event matches, or when a load doesn't
    /// finish within 5 seconds. The error lists the start times of the events found with the match's text.</summary>
    public async Task OpenEventAsync(SchedulerEventMatch match)
    {
        await ReadyAsync();
        await ShowEventAsync(match);
        var events = Element.Locator("[data-part=event]");
        // [index, listed]: the first event in the grid that matches, or else the first in a "+N more" list.
        var found = await events.EvaluateAllAsync<int[]>("(events, [text, start]) => { "
            + "const matches = item => item.dataset.text === text && item.dataset.when.startsWith(start); "
            + "const listed = item => item.closest('[data-part=panel]') !== null; "
            + "const shown = events.findIndex(item => matches(item) && !listed(item)); "
            + "return shown >= 0 ? [shown, 0] : [events.findIndex(matches), 1]; }", Sent(match));
        var index = found[0];
        if (index < 0)
        {
            throw await NotFoundAsync(match);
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
    /// <paramref name="end"/> may be the next midnight. Both must fall on slot boundaries, within the hours the
    /// scheduler shows. The month view has no times and throws, as do the agenda view and a view that shows resources,
    /// where the overload that takes a resource names one.</summary>
    public Task SelectAsync(DateTime start, DateTime end) => SelectInAsync(start, end, null);

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/> in the row or column of the
    /// resource with this name, as <see cref="SelectAsync(DateTime, DateTime)"/> does, widening it with Shift+Right
    /// Arrow in the timeline; <c>OnSlotSelect</c> gets that resource's key. The resource must be drawn, in the timeline
    /// or a resource's column. In the timeline, it first scrolls the slot into view, as its time may not be drawn yet.
    /// </summary>
    public Task SelectAsync(DateTime start, DateTime end, string resource) =>
        SelectInAsync(start, end, resource);

    private async Task SelectInAsync(DateTime start, DateTime end, string? resource)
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
        if (resource is null && await Element.Locator(SchedulerMarks.Resources).CountAsync() > 0)
        {
            throw new InvalidOperationException(SchedulerMarks.ResourceNeeded);
        }

        await ThrowOutsideHoursAsync(first, last);
        await PressAsync(date, first, last - first, resource is null ? null : await ResourcePlaceAsync(resource));
    }

    /// <summary>Selects the whole of <paramref name="date"/>, after going to that day: it focuses the day's all-day
    /// cell, or its day in the month view, and presses Space, as a keyboard user would, then waits for the app's
    /// <c>OnSlotSelect</c>. The agenda view and the timeline throw, as does a view with resource columns, where the
    /// overload that takes a resource names one.</summary>
    public Task SelectAllDayAsync(DateOnly date) => SelectAllDayInAsync(date, null);

    /// <summary>Selects the whole of <paramref name="date"/> in the column of the resource with this name, as
    /// <see cref="SelectAllDayAsync(DateOnly)"/> does, by its all-day cell in that resource's column;
    /// <c>OnSlotSelect</c> gets that resource's key. The view must have resource columns.</summary>
    public Task SelectAllDayAsync(DateOnly date, string resource) => SelectAllDayInAsync(date, resource);

    private async Task SelectAllDayInAsync(DateOnly date, string? resource)
    {
        await ReadyAsync();
        var view = await ViewAsync();
        if (view is SchedulerView.Agenda or SchedulerView.Timeline)
        {
            throw new InvalidOperationException(view == SchedulerView.Agenda ? SchedulerMarks.NothingInAgenda
                : SchedulerMarks.NoAllDayInTimeline);
        }

        await GoToAsync(date);
        if (resource is null && await Element.Locator(SchedulerMarks.Resources).CountAsync() > 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayResourceNeeded);
        }

        await PressAsync(date, -1, 0, resource is null ? null : await ResourcePlaceAsync(resource));
    }

    /// <summary>Moves the event to start in the slot that holds <paramref name="start"/>, a wall time in the
    /// scheduler's zone, keeping how far into its slot it starts: it focuses the event, picks it up with Space, moves
    /// it with the arrow keys and drops it with Enter, as a keyboard user would, then waits for the app's answer. The
    /// day must be shown with the event. The month and agenda views throw, as do an all-day event, which moves by days,
    /// an event that can't move, and a time <c>DayStart</c> or <c>DayEnd</c> leaves out. In the timeline, it first
    /// scrolls the event's row and start into view, wherever they are, as
    /// <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task MoveAsync(SchedulerEventMatch match, DateTime start) => MoveAsync(match, start, (RecurrenceScope?)null);

    /// <summary>Moves the event as <see cref="MoveAsync(SchedulerEventMatch, DateTime)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task MoveAsync(SchedulerEventMatch match, DateTime start, RecurrenceScope scope) =>
        MoveAsync(match, start, (RecurrenceScope?)scope);

    private async Task MoveAsync(SchedulerEventMatch match, DateTime start, RecurrenceScope? scope)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(match);
        if (await NumberAsync(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        var slot = SchedulerMarks.Slot(start, await SlotsAsync());
        await ThrowOutsideHoursAsync(slot, slot);
        await PressMoveAsync(match.Text, item, DateOnly.FromDateTime(start), slot, 0, scope);
    }

    private async Task ThrowOutsideHoursAsync(int first, int last)
    {
        if (SchedulerMarks.OutsideHours(first, last, await Grid.GetAttributeAsync("data-first-slot"),
            await Grid.GetAttributeAsync("data-last-slot")) is { } error)
        {
            throw new InvalidOperationException(error);
        }
    }

    /// <summary>Moves the event to <paramref name="date"/>, keeping its time of day: it focuses the event, picks it up
    /// with Space, moves it with the Left and Right Arrow keys (and Up and Down Arrow by weeks in the month view) and
    /// drops it with Enter, as a keyboard user would, then waits for the app's answer. The day must be shown with the
    /// event. The agenda view throws, as does an event that can't move. In the timeline, it first scrolls the event's
    /// row and start into view, wherever they are, as <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task MoveAsync(SchedulerEventMatch match, DateOnly date) => MoveAsync(match, date, (RecurrenceScope?)null);

    /// <summary>Moves the event as <see cref="MoveAsync(SchedulerEventMatch, DateOnly)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task MoveAsync(SchedulerEventMatch match, DateOnly date, RecurrenceScope scope) =>
        MoveAsync(match, date, (RecurrenceScope?)scope);

    private async Task MoveAsync(SchedulerEventMatch match, DateOnly date, RecurrenceScope? scope)
    {
        await ReadyAsync();
        if (await ViewAsync() == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(match);
        await PressMoveAsync(match.Text, item, date, await NumberAsync(item, "data-start-slot"), 0, scope);
    }

    /// <summary>Moves the end of the event to the slot that holds <paramref name="end"/>, a wall time in the
    /// scheduler's zone, keeping how far into its slot it ends: it focuses the event, picks it up with Space, moves its
    /// end with Shift and Up or Down Arrow, or Left or Right Arrow in the timeline, and drops it with Enter, as a
    /// keyboard user would, then waits for the app's answer. The month and agenda views throw, as does an event that
    /// can't be resized, and so does the timeline for a time <c>DayStart</c> or <c>DayEnd</c> leaves out. In the
    /// timeline, it first scrolls the event's row and start into view, wherever they are, as
    /// <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task ResizeAsync(SchedulerEventMatch match, DateTime end) => ResizeAsync(match, end, (RecurrenceScope?)null);

    /// <summary>Moves the event's end as <see cref="ResizeAsync(SchedulerEventMatch, DateTime)"/> does, for an
    /// occurrence of a recurring series, then answers the scheduler's question of which events change with
    /// <paramref name="scope"/>, choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the
    /// answer in <c>Scope</c>.</summary>
    public Task ResizeAsync(SchedulerEventMatch match, DateTime end, RecurrenceScope scope) =>
        ResizeAsync(match, end, (RecurrenceScope?)scope);

    private async Task ResizeAsync(SchedulerEventMatch match, DateTime end, RecurrenceScope? scope)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.NoResizeInMonth);
        var item = await MovableAsync(match);
        if (await item.GetAttributeAsync("data-resizable") is null)
        {
            throw new InvalidOperationException(SchedulerMarks.CantResize(match.Text));
        }

        if (await ViewAsync() == SchedulerView.Timeline)
        {
            var last = SchedulerMarks.LastSlot(end, await SlotsAsync(),
                await item.GetAttributeAsync("data-end-inside") is not null);
            await ThrowOutsideHoursAsync(last, last);
        }

        var (date, slot) = (SchedulerMarks.Date(await item.GetAttributeAsync("data-start")),
            await NumberAsync(item, "data-start-slot"));
        var grow = SchedulerMarks.Grow(date, await NumberAsync(item, "data-end-slot"), end, await SlotsAsync());
        await PressMoveAsync(match.Text, item, date, slot, grow, scope);
    }

    /// <summary>Drags the event with the mouse so it starts in the slot that holds
    /// <paramref name="start"/>, as <see cref="MoveAsync(SchedulerEventMatch, DateTime)"/> moves it, then waits for the
    /// app's answer. Both the event and that slot must be in view; in the timeline, it first scrolls the event's row
    /// and start into view, wherever they are, as <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task DragAsync(SchedulerEventMatch match, DateTime start) => DragAsync(match, start, (RecurrenceScope?)null);

    /// <summary>Drags the event as <see cref="DragAsync(SchedulerEventMatch, DateTime)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task DragAsync(SchedulerEventMatch match, DateTime start, RecurrenceScope scope) =>
        DragAsync(match, start, (RecurrenceScope?)scope);

    private async Task DragAsync(SchedulerEventMatch match, DateTime start, RecurrenceScope? scope)
    {
        await ReadyAsync();
        await ThrowUnlessTimesAsync(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(match);
        if (await NumberAsync(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        var slot = SchedulerMarks.Slot(start, await SlotsAsync());
        await ThrowOutsideHoursAsync(slot, slot);
        await DragToAsync(match.Text, item, DateOnly.FromDateTime(start), slot, scope);
    }

    /// <summary>Drags the event with the mouse to <paramref name="date"/>, as
    /// <see cref="MoveAsync(SchedulerEventMatch, DateOnly)"/> moves it, then waits for the app's answer. Both the event
    /// and that day must be in view; in the timeline, it first scrolls the event's row and start into view, wherever
    /// they are, as <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task DragAsync(SchedulerEventMatch match, DateOnly date) => DragAsync(match, date, (RecurrenceScope?)null);

    /// <summary>Drags the event as <see cref="DragAsync(SchedulerEventMatch, DateOnly)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task DragAsync(SchedulerEventMatch match, DateOnly date, RecurrenceScope scope) =>
        DragAsync(match, date, (RecurrenceScope?)scope);

    private async Task DragAsync(SchedulerEventMatch match, DateOnly date, RecurrenceScope? scope)
    {
        await ReadyAsync();
        if (await ViewAsync() == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(match);
        await DragToAsync(match.Text, item, date, await NumberAsync(item, "data-start-slot"), scope);
    }

    /// <summary>Moves the event to the resource with this name, keeping its times: it focuses the event, picks it up
    /// with Space, moves it with Up or Down Arrow in the timeline, or Left or Right Arrow between resource columns, and
    /// drops it with Enter, as a keyboard user would, then waits for the app's answer. The resource must be drawn. A
    /// view without resources throws, as does an event that can't move or is on that resource already. In the timeline,
    /// it first scrolls the event's row and start into view, wherever they are, as
    /// <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task MoveToResourceAsync(SchedulerEventMatch match, string resource) =>
        MoveToResourceAsync(match, resource, (RecurrenceScope?)null);

    /// <summary>Moves the event as <see cref="MoveToResourceAsync(SchedulerEventMatch, string)"/> does, for an
    /// occurrence of a recurring series, then answers the scheduler's question of which events change with
    /// <paramref name="scope"/>, choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the
    /// answer in <c>Scope</c>.</summary>
    public Task MoveToResourceAsync(SchedulerEventMatch match, string resource, RecurrenceScope scope) =>
        MoveToResourceAsync(match, resource, (RecurrenceScope?)scope);

    private async Task MoveToResourceAsync(SchedulerEventMatch match, string resource, RecurrenceScope? scope)
    {
        await ReadyAsync();
        var item = await MovableAsync(match);
        var (from, to) = await ResourceStepsAsync(match.Text, item, resource);
        await CheckScopeAsync(match.Text, item, scope);
        var keyboard = Grid.Page.Keyboard;
        await item.FocusAsync();
        await keyboard.PressAsync(" ");
        var timeline = await ViewAsync() == SchedulerView.Timeline;
        var rtl = await Grid.EvaluateAsync<bool>("grid => getComputedStyle(grid).direction === 'rtl'");
        var key = timeline ? to > from ? "ArrowDown" : "ArrowUp" : (to > from) != rtl ? "ArrowRight" : "ArrowLeft";
        await PressTimesAsync(keyboard, key, Math.Abs(to - from));
        await DropAsync(() => keyboard.PressAsync("Enter"), scope);
    }

    /// <summary>Drags the event with the mouse to the resource with this name, keeping its times, as
    /// <see cref="MoveToResourceAsync(SchedulerEventMatch, string)"/> moves it, then waits for the app's answer. Both
    /// the event and that resource's row or column must be in view; in the timeline, it first scrolls the event's row
    /// and start into view, wherever they are, as <see cref="OpenEventAsync(SchedulerEventMatch)"/> does.</summary>
    public Task DragToResourceAsync(SchedulerEventMatch match, string resource) =>
        DragToResourceAsync(match, resource, (RecurrenceScope?)null);

    /// <summary>Drags the event as <see cref="DragToResourceAsync(SchedulerEventMatch, string)"/> does, for an
    /// occurrence of a recurring series, then answers the scheduler's question of which events change with
    /// <paramref name="scope"/>, choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the
    /// answer in <c>Scope</c>.</summary>
    public Task DragToResourceAsync(SchedulerEventMatch match, string resource, RecurrenceScope scope) =>
        DragToResourceAsync(match, resource, (RecurrenceScope?)scope);

    private async Task DragToResourceAsync(SchedulerEventMatch match, string resource, RecurrenceScope? scope)
    {
        await ReadyAsync();
        var item = await MovableAsync(match);
        var (_, to) = await ResourceStepsAsync(match.Text, item, resource);
        await CheckScopeAsync(match.Text, item, scope);
        var points = await item.EvaluateAsync<double[]?>(DragPoints, new object?[] { null, null, to })
            ?? throw new InvalidOperationException($"\"{match.Text}\" can't be dragged to {resource}: it or the "
                + "resource's row or column is out of view or covered. Move it with MoveToResourceAsync.");
        await DragBetweenAsync(points, scope);
    }

    // The places among the resources of the one the event is on and the one with this name, which must differ.
    private async Task<(int From, int To)> ResourceStepsAsync(string text, ILocator item, string resource)
    {
        var to = await ResourcePlaceAsync(resource);
        var from = int.Parse((await item.EvaluateAsync<string>(
            "item => item.closest('[data-resource]').dataset.resource"))!, CultureInfo.InvariantCulture);
        return from == to ? throw new InvalidOperationException(SchedulerMarks.Unchanged(text)) : (from, to);
    }

    // The place among the scheduler's resources of the one with this name, read from its drawn header.
    private async Task<int> ResourcePlaceAsync(string name)
    {
        var places = await Element.Locator(SchedulerMarks.Resources).EvaluateAllAsync<string?[]>(
            "(headers, name) => headers.map(header => header.textContent.trim() === name ? header.dataset.resource "
            + ": null)", name);
        if (places.Length == 0)
        {
            throw new InvalidOperationException(SchedulerMarks.NoResources);
        }

        return places.FirstOrDefault(place => place is not null) is { } found
            ? int.Parse(found, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException(SchedulerMarks.NoResource(name));
    }

    private async Task<int> SlotsAsync() =>
        int.Parse((await Grid.GetAttributeAsync("data-slots"))!, CultureInfo.InvariantCulture);

    // The first and last slot each day shows, counted from midnight.
    private async Task<(int First, int Last)> HoursAsync() =>
        (await NumberAsync(Grid, "data-first-slot"), await NumberAsync(Grid, "data-last-slot"));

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

    private async Task<ILocator> MovableAsync(SchedulerEventMatch match)
    {
        await ShowEventAsync(match);
        var starts = Element.Locator(SchedulerMarks.Starts);
        var index = await starts.EvaluateAllAsync<int>(
            "(events, [text, start]) => events.findIndex("
            + "item => item.dataset.text === text && item.dataset.when.startsWith(start))", Sent(match));
        if (index < 0)
        {
            throw await NotFoundAsync(match);
        }

        var item = starts.Nth(index);
        return await item.GetAttributeAsync("data-movable") is null
            ? throw new InvalidOperationException(SchedulerMarks.CantMove(match.Text)) : item;
    }

    // What a script matches an event by: its whole text, and what its data-when starts with.
    private static string[] Sent(SchedulerEventMatch match) => [match.Text, match.Start];

    // Only a move misses an event that's drawn: it began before the days shown, and a move needs its first piece.
    private async Task<InvalidOperationException> NotFoundAsync(SchedulerEventMatch match)
    {
        var shown = await TextsAndTimesAsync("[data-part=event]");
        return new(shown.Any(item => match.Matches(item[0], item[1])) ? SchedulerMarks.StartsBefore(match.Text)
            : SchedulerMarks.NotFound(match, shown.Where(item => item[0] == match.Text)
                .Select(item => SchedulerMarks.Info(item[0], item[1]))));
    }

    // How many days, or columns with resource columns, and slots the event moves, after checking the day is shown and
    // the move changes something. Between resource columns, it stays in its resource's.
    private async Task<(int Days, int Slots)> StepsAsync(string text, ILocator item, DateOnly date, int slot, int grow)
    {
        var resource = await item.EvaluateAsync<string?>(
            "item => item.closest('[data-resource]')?.dataset.resource ?? null");
        var timeline = await ViewAsync() == SchedulerView.Timeline;
        var days = timeline
            ? [.. (await TimelineDaysAsync()).Select(day => $"{day:yyyy-MM-dd}")]
            : await Element.Locator(SchedulerMarks.Days).EvaluateAllAsync<string[]>(
                "(days, resource) => days.filter(day => (day.dataset.resource ?? null) === resource)"
                + ".map(day => day.dataset.date)", resource);
        var (from, to) = (Array.IndexOf(days, await item.GetAttributeAsync("data-start")),
            Array.IndexOf(days, $"{date:yyyy-MM-dd}"));
        // Between resource columns each arrow moves one column, so a day takes one press per resource.
        var perDay = resource is null || timeline || days.Length == 0 ? 1 : await Element
            .Locator($"[role=columnheader][data-resource][data-date=\"{days[0]}\"]").CountAsync();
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
            ? throw new InvalidOperationException(SchedulerMarks.Unchanged(text)) : ((to - from) * perDay, slots);
    }

    private async Task PressMoveAsync(string text, ILocator item, DateOnly date, int slot, int grow,
        RecurrenceScope? scope)
    {
        var (days, slots) = await StepsAsync(text, item, date, slot, grow);
        await CheckScopeAsync(text, item, scope);
        var view = await ViewAsync();
        var month = view == SchedulerView.Month;
        var rtl = await Grid.EvaluateAsync<bool>("grid => getComputedStyle(grid).direction === 'rtl'");
        var keyboard = Grid.Page.Keyboard;
        await item.FocusAsync();
        await keyboard.PressAsync(" ");
        if (view == SchedulerView.Timeline)
        {
            // Time runs across the timeline: Left and Right Arrow move a slot, or a day for an all-day event. They skip
            // the hours left out between two days.
            var (first, last) = await HoursAsync();
            var (perDay, whole) = (last - first + 1, await SlotsAsync());
            int Column(int end) => end / whole * perDay + Math.Clamp(end % whole - first, 0, perDay);
            var along = slot < 0 ? days : days * perDay + Column(slot) - Column(slot - slots);
            await PressTimesAsync(keyboard, (along > 0) != rtl ? "ArrowRight" : "ArrowLeft", Math.Abs(along));
            if (grow != 0)
            {
                var end = await NumberAsync(item, "data-end-slot");
                var wider = Column(end + grow) - Column(end);
                await PressTimesAsync(keyboard, (wider > 0) != rtl ? "Shift+ArrowRight" : "Shift+ArrowLeft",
                    Math.Abs(wider));
            }

            await DropAsync(() => keyboard.PressAsync("Enter"), scope);
            return;
        }

        // In the month view Up and Down Arrow move a week, so they take the whole weeks and the arrows across the rest.
        var (weeks, across) = month ? (days / 7, days % 7) : (0, days);
        await PressTimesAsync(keyboard, (across > 0) != rtl ? "ArrowRight" : "ArrowLeft", Math.Abs(across));
        await PressTimesAsync(keyboard, weeks + slots > 0 ? "ArrowDown" : "ArrowUp", Math.Abs(weeks + slots));
        await PressTimesAsync(keyboard, grow > 0 ? "Shift+ArrowDown" : "Shift+ArrowUp", Math.Abs(grow));
        await DropAsync(() => keyboard.PressAsync("Enter"), scope);
    }

    // A recurring event's move asks which events of its series it changes, which the scope answers.
    private static async Task CheckScopeAsync(string text, ILocator item, RecurrenceScope? scope)
    {
        var recurring = await item.GetAttributeAsync("data-recurring") is not null;
        if (recurring != scope.HasValue)
        {
            throw new InvalidOperationException(recurring ? SchedulerMarks.ScopeNeeded(text)
                : SchedulerMarks.NotRecurring(text));
        }
    }

    // Drops the event and waits for the app's answer. For a recurring event, the question that opens at the drop
    // ends the first wait, so it's answered here and waited on again.
    private async Task DropAsync(Func<Task> drop, RecurrenceScope? scope)
    {
        await Commit.WaitAsync(Element, async () =>
        {
            await drop();
            return true;
        });
        if (scope is not { } chosen)
        {
            return;
        }

        var question = Scope.Document(Grid).Locator("dialog[open]:has([data-part=scope])");
        var choice = question.Locator("[data-part=scope] input[type=radio]").Nth((int)chosen);
        await Commit.WaitAsync(question.Locator("[data-part=scope]"), async () =>
        {
            var changes = !await choice.IsCheckedAsync();
            await choice.CheckAsync();
            return changes;
        });
        await Commit.WaitAsync(Element, async () =>
        {
            await question.Locator("[data-part=scope-confirm]").ClickAsync();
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

    // A bar across days is pressed in its start day, since the move counts from the day pressed.
    private async Task DragToAsync(string text, ILocator item, DateOnly date, int slot, RecurrenceScope? scope)
    {
        await StepsAsync(text, item, date, slot, 0);
        await CheckScopeAsync(text, item, scope);
        var points = await item.EvaluateAsync<double[]?>(DragPoints, new object?[] { $"{date:yyyy-MM-dd}", slot, null })
            ?? throw new InvalidOperationException($"\"{text}\" can't be dragged there: it or its target is out of "
                + "view or covered. Move it with MoveAsync.");
        await DragBetweenAsync(points, scope);
    }

    // Where a drag presses an event and lets it go, in the cell of the date and slot (null for the event's own) in the
    // row or column of the resource at the place given (null for its own), or null when either is out of view.
    private const string DragPoints = """
        (item, [date, slot, place]) => {
            const grid = item.closest('[role=grid]');
            const cell = item.closest('[role=gridcell]');
            const month = grid.dataset.month !== undefined;
            const timeline = grid.dataset.timeline !== undefined;
            const resource = place === null ? item.closest('[data-resource]')?.dataset.resource : String(place);
            date ??= cell.dataset.date;
            slot ??= Number(cell.dataset.slot);
            const row = timeline ? `[role=row][data-resource="${resource}"] ` : '';
            const column = resource === undefined ? '' : `[data-resource="${resource}"]`;
            const target = grid.querySelector(month ? `[data-part=day][data-date="${date}"]`
                : `${row}[role=gridcell][data-date="${date}"][data-slot="${slot}"]${column}`);
            if (!target) {
                return null;
            }

            const [box, from, to] = [item, cell, target].map(element => element.getBoundingClientRect());
            const byDays = month || slot < 0;
            const y = byDays || timeline ? box.top + box.height / 2 : box.top + 2;
            const bare = x => item.contains(document.elementFromPoint(x, y))
                && !document.elementFromPoint(x, y).closest('[data-part=resize]');
            const x = timeline ? [...Array(Math.ceil(box.width / 4)).keys()].map(step => box.left + 2 + step * 4)
                    .find(bare) ?? box.left + 2
                : (Math.max(box.left, from.left) + Math.min(box.right, from.right)) / 2;
            const dropX = timeline ? to.left + x - from.left : to.left + to.width / 2;
            const dropY = byDays && !timeline ? to.top + to.height / 2 : to.top + y - from.top;
            // Another event can lie over the target slot, so the drop point only has to be in view.
            const view = grid.parentElement.getBoundingClientRect();
            const shown = dropX >= Math.max(view.left, 0) && dropX < Math.min(view.right, innerWidth)
                && dropY >= Math.max(view.top, 0) && dropY < Math.min(view.bottom, innerHeight);
            return item.contains(document.elementFromPoint(x, y)) && shown ? [x, y, dropX, dropY] : null;
        }
        """;

    // Presses at the first point and lets go at the second, after a short first move that starts the drag.
    private async Task DragBetweenAsync(double[] points, RecurrenceScope? scope)
    {
        var mouse = Grid.Page.Mouse;
        // The points count from the corner of the scheduler's own frame, and the mouse's from the page's.
        var onPage = (await Grid.BoundingBoxAsync())!;
        var inFrame = await Grid.EvaluateAsync<double[]>(
            "grid => [grid.getBoundingClientRect().left, grid.getBoundingClientRect().top]");
        var (left, top) = (onPage.X - (float)inFrame[0], onPage.Y - (float)inFrame[1]);
        var (fromX, fromY) = (left + (float)points[0], top + (float)points[1]);
        await DropAsync(async () =>
        {
            await mouse.MoveAsync(fromX, fromY);
            await mouse.DownAsync();
            await mouse.MoveAsync(fromX, fromY + 8, new() { Steps = 2 });
            await mouse.MoveAsync(left + (float)points[2], top + (float)points[3], new() { Steps = 10 });
            await mouse.UpAsync();
        }, scope);
    }

    // Focuses a slot, in a resource's row or column when given, widens the selection along the time and presses Space.
    // In the timeline, the slot is scrolled into view first.
    private async Task PressAsync(DateOnly date, int slot, int wider, int? resource)
    {
        var place = resource is { } given ? $"[data-resource=\"{given}\"]" : "";
        var cell = Grid.Locator($"[role=gridcell][data-date=\"{date:yyyy-MM-dd}\"][data-slot=\"{slot}\"]{place}");
        var timeline = await ViewAsync() == SchedulerView.Timeline;
        if (timeline)
        {
            var (first, last) = await HoursAsync();
            await ScrollToAsync((date.DayNumber - (await TimelineDaysAsync())[0].DayNumber) * (last - first + 1)
                + slot - first, centered: false);
            await Assertions.Expect(cell).ToHaveCountAsync(1);
        }

        await cell.FocusAsync();
        // On a slot that's still selected, the keys would widen that selection instead of starting a new one.
        if (await cell.GetAttributeAsync("aria-selected") == "true")
        {
            await Grid.Page.Keyboard.PressAsync("Escape");
        }

        var key = !timeline ? "Shift+ArrowDown"
            : await Grid.EvaluateAsync<bool>("grid => getComputedStyle(grid).direction === 'rtl'") ? "Shift+ArrowLeft"
            : "Shift+ArrowRight";
        for (var step = 0; step < wider; step++)
        {
            await Grid.Page.Keyboard.PressAsync(key);
        }

        await Commit.WaitAsync(Element, async () =>
        {
            await Grid.Page.Keyboard.PressAsync(" ");
            return true;
        });
    }

    // Scrolls to a column, which counts the slots shown from the first day's first one: to the start of the view unless
    // it already shows, or when centered, to the middle unless it already shows in the middle half. Then waits until the
    // columns at both edges of the view are drawn, once the script reports the scroll.
    private async Task ScrollToAsync(int column, bool centered)
    {
        var edges = await Grid.EvaluateAsync<int[]>("""
            (grid, [column, centered]) => {
                const scroller = grid.parentElement;
                const width = grid.querySelector('[data-slot-head]').getBoundingClientRect().width;
                const names = grid.querySelector('[role=row][aria-rowindex="2"] [role=columnheader]').offsetWidth;
                const view = scroller.clientWidth - names;
                const left = column * width;
                const margin = centered ? view / 4 : 0;
                if (left < Math.abs(scroller.scrollLeft) + margin
                    || left + width > Math.abs(scroller.scrollLeft) + view - margin) {
                    scroller.scrollLeft = (getComputedStyle(grid).direction === 'rtl' ? -1 : 1)
                        * Math.max(0, centered ? left - (view - width) / 2 : left);
                }

                const scrolled = Math.abs(scroller.scrollLeft);
                const last = Number(grid.getAttribute('aria-colcount')) - 2;
                return [Math.floor(scrolled / width), Math.min(last, Math.ceil((scrolled + view) / width) - 1)];
            }
            """, new object[] { column, centered });
        foreach (var edge in edges)
        {
            await Assertions.Expect(Grid.Locator($"[data-slot-head=\"{edge}\"]")).ToHaveCountAsync(1);
        }
    }

    // The timeline draws only the rows and columns near the view, so it finds the first drawn event that matches, or
    // asks the scheduler when none is drawn, then brings that event's row into view and its cell to the middle of the
    // view, leaving room to drag it either way. With a data provider, the scheduler holds the events of only the rows
    // drawn, so when none of those matches, the rows are walked from the top until one does.
    private async Task ShowEventAsync(SchedulerEventMatch match)
    {
        if (await ViewAsync() != SchedulerView.Timeline)
        {
            return;
        }

        var found = await Grid.EvaluateAsync<Search>(FindEvent, Sent(match));
        var rows = int.Parse((await Grid.GetAttributeAsync("data-rows"))!, CultureInfo.InvariantCulture);
        if (found.Place is null && rows > 0 && await Grid.GetAttributeAsync("data-provider") is not null)
        {
            found = await Grid.EvaluateAsync<Search>(WalkRows, Sent(match));
        }

        if (found.Place is not [var row, var column])
        {
            throw new InvalidOperationException(SchedulerMarks.NotDrawn(match,
                found.Times.Select(when => SchedulerMarks.Info(match.Text, when)), rows, found.Searched));
        }

        await ScrollToRowAsync(row);
        await ScrollToAsync(column, centered: true);
    }

    // Makes the view a hundred rows tall, as TbGridLocator's row walk does, so each step loads more rows, and scrolls
    // it from the top a view at a time, waiting each time until the rows in view are drawn and their events loaded,
    // then asks the scheduler for the event. It counts the rows searched when none has it, fewer than all of them when
    // a load didn't finish within 5 seconds. The view gets its size back at the end.
    private const string WalkRows = """
        async (grid, [text, start]) => {
            const scroller = grid.parentElement;
            const rows = Number(grid.dataset.rows);
            const drawn = grid.querySelector('[role=row][data-resource]');
            const height = drawn.getBoundingClientRect().height;
            const head = drawn.offsetTop - Number(drawn.dataset.resource) * height;
            const drawnRows = () => grid.dataset.rowWindow.split(',').map(Number);
            const loaded = async () => {
                for (const end = performance.now() + 5000; performance.now() < end;) {
                    const [first, last] = drawnRows();
                    const top = Math.min(Math.floor(scroller.scrollTop / height), rows - 1);
                    const bottom = Math.min(Math.floor((scroller.scrollTop + scroller.clientHeight - head - 1) / height),
                        rows - 1);
                    if (first <= top && last >= bottom && grid.getAttribute('aria-busy') !== 'true') {
                        return true;
                    }

                    await new Promise(requestAnimationFrame);
                }

                return false;
            };
            const times = [];
            const { minBlockSize, maxBlockSize } = scroller.style;
            scroller.style.minBlockSize = scroller.style.maxBlockSize = `${head + 100 * height}px`;
            try {
                for (let next = 0; next < rows; next = drawnRows()[1] + 1) {
                    scroller.scrollTop = next * height;
                    if (!await loaded()) {
                        return { searched: next, times };
                    }

                    const places = await new Promise(found => grid.dispatchEvent(
                        new CustomEvent('tb-find-events', { detail: { text, found } })));
                    const place = places.find(each => each.when.startsWith(start));
                    if (place) {
                        return { place: [place.row, place.column], times };
                    }

                    times.push(...places.map(each => each.when));
                }

                return { searched: rows, times };
            } finally {
                scroller.style.minBlockSize = minBlockSize;
                scroller.style.maxBlockSize = maxBlockSize;
            }
        }
        """;

    // Finds the cell of the first event drawn that matches, or else of the first one the scheduler holds, which its
    // script asks .NET for.
    private const string FindEvent = """
        async (grid, [text, start]) => {
            const cell = [...grid.querySelectorAll('[data-part=event]')]
                .find(item => item.dataset.text === text && item.dataset.when.startsWith(start))
                ?.closest('[role=gridcell]');
            if (cell) {
                return { place: [Number(cell.dataset.resource), Number(cell.getAttribute('aria-colindex')) - 2],
                    times: [] };
            }

            const places = await new Promise(found => grid.dispatchEvent(
                new CustomEvent('tb-find-events', { detail: { text, found } })));
            const place = places.find(each => each.when.startsWith(start));
            return { place: place ? [place.row, place.column] : null, times: places.map(each => each.when) };
        }
        """;

    // What a search of the timeline gives: the event's row and column, or null when none matches; the data-when of the
    // events with its text; and, when the rows were walked without finding it, how many were searched.
    private sealed class Search
    {
        public int[]? Place { get; set; }

        public int? Searched { get; set; }

        public string[] Times { get; set; } = [];
    }

    // Unless it already shows, scrolls the timeline's row with this index to the middle of the view, then waits until
    // the rows at both edges of the view are drawn, once the script reports the scroll, and with a data provider their
    // events are loaded, so the events drawn don't change after.
    private async Task ScrollToRowAsync(int row)
    {
        var edges = await Grid.EvaluateAsync<int[]>("""
            (grid, row) => {
                const scroller = grid.parentElement;
                const drawn = grid.querySelector('[role=row][data-resource]');
                const height = drawn.getBoundingClientRect().height;
                const head = drawn.offsetTop - Number(drawn.dataset.resource) * height;
                const top = head + row * height;
                if (top < scroller.scrollTop + head || top + height > scroller.scrollTop + scroller.clientHeight) {
                    scroller.scrollTop = top - head - (scroller.clientHeight - head - height) / 2;
                }

                const last = Number(grid.dataset.rows) - 1;
                const clamp = value => Math.min(Math.max(value, 0), last);
                return [clamp(Math.floor(scroller.scrollTop / height)),
                    clamp(Math.floor((scroller.scrollTop + scroller.clientHeight - head - 1) / height))];
            }
            """, row);
        foreach (var edge in edges)
        {
            await Assertions.Expect(Grid.Locator($"[role=row][data-resource=\"{edge}\"]")).ToHaveCountAsync(1);
        }

        await Assertions.Expect(Grid).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    // A prerendered scheduler is replaced once the page is interactive, and its script attaches after that.
    private async Task ReadyAsync()
    {
        if (await Element.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("On a static page the scheduler's toolbar and grid do nothing; render "
                + "the page interactively to use it.");
        }

        await Ready.MarkedAsync(Body);
    }
}
