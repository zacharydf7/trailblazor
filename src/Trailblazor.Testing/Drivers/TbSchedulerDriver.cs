using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbScheduler</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbSchedulerDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSchedulerDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The scheduler, around its toolbar and grid.</summary>
    public IElement Element => _find();

    /// <summary>The view shown.</summary>
    public SchedulerView View => SchedulerMarks.Parse(_find().GetAttribute("data-view"));

    /// <summary>The dates shown, in order. In the agenda view, all seven days of its period, those without events
    /// included, and in the timeline all its days, those not drawn included.</summary>
    public IReadOnlyList<DateOnly> Days => View switch
    {
        SchedulerView.Agenda => AgendaDays,
        SchedulerView.Timeline => TimelineDays,
        _ => [.. _find().QuerySelectorAll(SchedulerMarks.Days)
            .Select(day => SchedulerMarks.Date(day.GetAttribute("data-date"))).Distinct()],
    };

    /// <summary>The names of the resources drawn, in order: the timeline's rows near the view, or those of the
    /// resource columns. Empty in a view that shows no resources.</summary>
    public IReadOnlyList<string> Resources => [.. _find().QuerySelectorAll(SchedulerMarks.Resources)
        .Select(resource => resource.TextContent.Trim()).Distinct()];

    /// <summary>The text of each event shown, once each, in the order they show: all-day events, then the others by
    /// the time and day they start. In the month and agenda views, each day's events in turn, those behind "+N more"
    /// included. In the timeline, only the events drawn, near the view.</summary>
    public IReadOnlyList<string> Events => [.. _find().QuerySelectorAll(SchedulerMarks.Starts)
        .Select(item => item.GetAttribute("data-text") ?? "")];

    private IReadOnlyList<DateOnly> Period => View switch
    {
        SchedulerView.Agenda => AgendaDays,
        SchedulerView.Timeline => TimelineDays,
        _ => [.. _find().QuerySelectorAll(SchedulerMarks.Period)
            .Select(day => SchedulerMarks.Date(day.GetAttribute("data-date"))).Distinct()],
    };

    private IReadOnlyList<DateOnly> TimelineDays => _find().QuerySelector("[role=grid]") is { } grid
        ? SchedulerMarks.TimelineDays(grid.GetAttribute("data-first-date"), grid.GetAttribute("data-days")) : [];

    private IReadOnlyList<DateOnly> AgendaDays =>
        SchedulerMarks.Dates(_find().QuerySelector(SchedulerMarks.Agenda)!.GetAttribute("data-dates"));

    /// <summary>Shows the period that holds <paramref name="date"/>, pressing Previous or Next as a user would until
    /// it shows. A date already in the period changes nothing; in the month view, a shaded day of the month before or
    /// after shows that month. A day <c>WorkDays</c> leaves out of the work week view throws.</summary>
    public async Task GoToAsync(DateOnly date)
    {
        string? pressed = null;
        while (Period is var days && !days.Contains(date))
        {
            var part = date < days[0] ? "previous" : "next";
            if (pressed is not null && part != pressed)
            {
                throw new InvalidOperationException(SchedulerMarks.NeverShown(date));
            }

            pressed = part;
            await _find().QuerySelector($"[data-part=toolbar] [data-part={part}]")!
                .ClickAsync(new MouseEventArgs { Detail = 1 });
            if (Period.SequenceEqual(days))
            {
                throw new InvalidOperationException($"The scheduler stayed on {days[0]:yyyy-MM-dd}.");
            }
        }
    }

    /// <summary>Shows <paramref name="view"/>, pressing its button as a user would. A view not among the scheduler's
    /// <c>Views</c> throws.</summary>
    public async Task ShowViewAsync(SchedulerView view)
    {
        var button = _find().QuerySelector($"[data-part=views] [data-view={SchedulerMarks.Mark(view)}]")
            ?? throw new InvalidOperationException($"The scheduler doesn't offer the {view} view.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Clicks the first event shown with this text, as a user would, which raises <c>OnItemClick</c>. In the
    /// month view or the timeline, that may be in a "+N more" list. In the timeline, a drawn event with that text is
    /// used first; otherwise the scheduler's first, the earliest in the top row that has one, is drawn by reporting the
    /// view at its row and start, as the grid's script does when it scrolls. With a <c>DataProvider</c>, when the rows
    /// loaded have no event with that text, it reports views of a hundred rows from the top, awaiting each load, until
    /// it finds one. Throws when no event has that text.</summary>
    public async Task OpenEventAsync(string text)
    {
        await ShowEventAsync(text);
        await (Drawn(text) ?? throw new InvalidOperationException($"No event shown reads \"{text}\"."))
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement? Drawn(string text) => _find().QuerySelectorAll("[data-part=event]")
        .FirstOrDefault(item => item.GetAttribute("data-text") == text);

    // The timeline draws only the rows and columns near the view, so with no event of this text drawn, the scheduler
    // is asked where the first one is, and the view at its row and column is reported, as the script reports a scroll.
    // With a data provider, the scheduler holds the events of only the rows drawn, so when it has none with this text,
    // views of a hundred rows are reported from the top, each awaiting its rows' load, until it has.
    private async Task ShowEventAsync(string text)
    {
        if (View != SchedulerView.Timeline || Drawn(text) is not null)
        {
            return;
        }

        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        var grid = _find().QuerySelector("[role=grid]")!;
        var (rows, provider) = (Number(grid, "data-rows"), grid.HasAttribute("data-provider"));
        await _scripts.InvokeAsync(async () =>
        {
            var place = await scheduler.FindEvent(text);
            for (var next = 0; place is null && provider && next < rows; next += 100)
            {
                await scheduler.OnWindow(next, Math.Min(next + 100, rows) - 1, 0, 0);
                place = await scheduler.FindEvent(text);
            }

            if (place is [var row, var column])
            {
                await scheduler.OnWindow(row, row, column, column);
            }
        });
        if (Drawn(text) is null)
        {
            throw new InvalidOperationException(SchedulerMarks.NotDrawn(text, rows, provider && rows > 0 ? rows : null));
        }
    }

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/>, wall times in the scheduler's
    /// zone on one day, as a user dragging over its slots would, after going to that day; it raises
    /// <c>OnSlotSelect</c>. <paramref name="end"/> may be the next midnight. Both must fall on slot boundaries,
    /// within the hours the scheduler shows. The month view has no times and throws, as do the agenda view and a view
    /// that shows resources, where the overload that takes a resource names one.</summary>
    public Task SelectAsync(DateTime start, DateTime end) => SelectInAsync(start, end, null);

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/> in the row or column of the
    /// resource with this name, as <see cref="SelectAsync(DateTime, DateTime)"/> does; <c>OnSlotSelect</c> gets that
    /// resource's key. The resource must be drawn, in the timeline or a resource's column.</summary>
    public Task SelectAsync(DateTime start, DateTime end, string resource) =>
        SelectInAsync(start, end, resource);

    private async Task SelectInAsync(DateTime start, DateTime end, string? resource)
    {
        if (View is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(View == SchedulerView.Month ? SchedulerMarks.NoTimesInMonth
                : SchedulerMarks.NothingInAgenda);
        }

        var (first, last) = SchedulerMarks.Slots(start, end, int.Parse(_find().QuerySelector("[role=grid]")!
            .GetAttribute("data-slots")!, CultureInfo.InvariantCulture));
        var date = DateOnly.FromDateTime(start);
        await GoToAsync(date);
        if (resource is null && _find().QuerySelector(SchedulerMarks.Resources) is not null)
        {
            throw new InvalidOperationException(SchedulerMarks.ResourceNeeded);
        }

        ThrowOutsideHours(first, last);
        var place = resource is null ? -1 : ResourcePlace(resource);
        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => scheduler.OnSelect(date, first, last, place));
    }

    /// <summary>Selects the whole of <paramref name="date"/>, as a user picking its all-day cell, or its day in the
    /// month view, would, after going to that day; it raises <c>OnSlotSelect</c> with an all-day slot. The agenda view
    /// and the timeline throw, as does a view with resource columns, where the overload that takes a resource names
    /// one.</summary>
    public Task SelectAllDayAsync(DateOnly date) => SelectAllDayInAsync(date, null);

    /// <summary>Selects the whole of <paramref name="date"/> in the column of the resource with this name, as
    /// <see cref="SelectAllDayAsync(DateOnly)"/> does, by its all-day cell in that resource's column;
    /// <c>OnSlotSelect</c> gets that resource's key. The view must have resource columns.</summary>
    public Task SelectAllDayAsync(DateOnly date, string resource) => SelectAllDayInAsync(date, resource);

    private async Task SelectAllDayInAsync(DateOnly date, string? resource)
    {
        if (View is SchedulerView.Agenda or SchedulerView.Timeline)
        {
            throw new InvalidOperationException(View == SchedulerView.Agenda ? SchedulerMarks.NothingInAgenda
                : SchedulerMarks.NoAllDayInTimeline);
        }

        await GoToAsync(date);
        if (resource is null && _find().QuerySelector(SchedulerMarks.Resources) is not null)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayResourceNeeded);
        }

        var place = resource is null ? -1 : ResourcePlace(resource);
        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => scheduler.OnSelect(date, -1, -1, place));
    }

    /// <summary>Moves the first event shown with this text to start in the slot that holds <paramref name="start"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it starts, as a keyboard user picking it up
    /// with Space, moving it with the arrow keys and dropping it with Enter would; it asks <c>CanMove</c> and raises
    /// <c>OnMove</c>. The day must be shown with the event. The month and agenda views throw, as do an all-day event,
    /// which moves by days, an event that can't move, and a time <c>DayStart</c> or <c>DayEnd</c> leaves out. In the
    /// timeline, an event that isn't drawn is drawn first, as <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveAsync(string text, DateTime start) => MoveAsync(text, start, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveAsync(string, DateTime)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task MoveAsync(string text, DateTime start, RecurrenceScope scope) =>
        MoveAsync(text, start, "keyboard", scope);

    /// <summary>Moves the first event shown with this text to <paramref name="date"/>, keeping its time of day, as a
    /// keyboard user picking it up with Space, moving it with the Left and Right Arrow keys and dropping it with Enter
    /// would; it asks <c>CanMove</c> and raises <c>OnMove</c>. The day must be shown with the event. The agenda view
    /// throws, as does an event that can't move. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveAsync(string text, DateOnly date) => MoveAsync(text, date, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveAsync(string, DateOnly)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task MoveAsync(string text, DateOnly date, RecurrenceScope scope) =>
        MoveAsync(text, date, "keyboard", scope);

    /// <summary>Moves the end of the first event shown with this text to the slot that holds <paramref name="end"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it ends, as a keyboard user picking it up with
    /// Space, moving its end with Shift and Up or Down Arrow, or Left or Right Arrow in the timeline, and dropping it
    /// with Enter would; it asks <c>CanMove</c> and raises <c>OnMove</c>. The month and agenda views throw, as does an
    /// event that can't be resized, and so does the timeline for a time <c>DayStart</c> or <c>DayEnd</c> leaves out. In
    /// the timeline, an event that isn't drawn is drawn first, as <see cref="OpenEventAsync(string)"/> draws
    /// it.</summary>
    public Task ResizeAsync(string text, DateTime end) => ResizeAsync(text, end, null);

    /// <summary>Moves the event's end as <see cref="ResizeAsync(string, DateTime)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task ResizeAsync(string text, DateTime end, RecurrenceScope scope) =>
        ResizeAsync(text, end, (RecurrenceScope?)scope);

    private async Task ResizeAsync(string text, DateTime end, RecurrenceScope? scope)
    {
        ThrowUnlessTimes(SchedulerMarks.NoResizeInMonth);
        var item = await MovableAsync(text);
        if (!item.HasAttribute("data-resizable"))
        {
            throw new InvalidOperationException(SchedulerMarks.CantResize(text));
        }

        if (View == SchedulerView.Timeline)
        {
            var last = SchedulerMarks.LastSlot(end, Slots, item.HasAttribute("data-end-inside"));
            ThrowOutsideHours(last, last);
        }

        var date = SchedulerMarks.Date(item.GetAttribute("data-start"));
        await ReportAsync(text, item, date, Number(item, "data-start-slot"),
            SchedulerMarks.Grow(date, Number(item, "data-end-slot"), end, Slots), "keyboard", scope);
    }

    /// <summary>Drags the first event shown with this text to start in the slot that holds <paramref name="start"/>,
    /// as <see cref="MoveAsync(string, DateTime)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>. The checks along the way aren't made; <c>CanMove</c> is asked once, at the drop.</summary>
    public Task DragAsync(string text, DateTime start) => MoveAsync(text, start, "pointer", null);

    /// <summary>Drags the event as <see cref="DragAsync(string, DateTime)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task DragAsync(string text, DateTime start, RecurrenceScope scope) =>
        MoveAsync(text, start, "pointer", scope);

    /// <summary>Drags the first event shown with this text to <paramref name="date"/>, as
    /// <see cref="MoveAsync(string, DateOnly)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>. The checks along the way aren't made; <c>CanMove</c> is asked once, at the drop.</summary>
    public Task DragAsync(string text, DateOnly date) => MoveAsync(text, date, "pointer", null);

    /// <summary>Drags the event as <see cref="DragAsync(string, DateOnly)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task DragAsync(string text, DateOnly date, RecurrenceScope scope) =>
        MoveAsync(text, date, "pointer", scope);

    /// <summary>Moves the first event shown with this text to the resource with this name, keeping its times, as a
    /// keyboard user picking it up with Space, moving it with Up or Down Arrow in the timeline, or Left or Right Arrow
    /// between resource columns, and dropping it with Enter would; it asks <c>CanMove</c> and raises <c>OnMove</c> with
    /// the new <c>ResourceKey</c>. The resource must be drawn. A view without resources throws, as does an event that
    /// can't move or is on that resource already. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveToResourceAsync(string text, string resource) =>
        MoveToResourceAsync(text, resource, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveToResourceAsync(string, string)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task MoveToResourceAsync(string text, string resource, RecurrenceScope scope) =>
        MoveToResourceAsync(text, resource, "keyboard", scope);

    /// <summary>Drags the first event shown with this text to the resource with this name, as
    /// <see cref="MoveToResourceAsync(string, string)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>.</summary>
    public Task DragToResourceAsync(string text, string resource) =>
        MoveToResourceAsync(text, resource, "pointer", null);

    /// <summary>Drags the event as <see cref="DragToResourceAsync(string, string)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task DragToResourceAsync(string text, string resource, RecurrenceScope scope) =>
        MoveToResourceAsync(text, resource, "pointer", scope);

    private async Task MoveToResourceAsync(string text, string resource, string input, RecurrenceScope? scope)
    {
        var item = await MovableAsync(text);
        var place = ResourcePlace(resource);
        var current = item.Closest("[data-resource]")?.GetAttribute("data-resource");
        if (current == place.ToString(CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException(SchedulerMarks.Unchanged(text));
        }

        await DropAsync(text, item, scope, scheduler => scheduler.OnMove(item.GetAttribute("data-key")!,
            SchedulerMarks.Date(item.GetAttribute("data-start")), Number(item, "data-start-slot"), 0, place, input));
    }

    // The place among the scheduler's resources of the one with this name, read from its drawn header.
    private int ResourcePlace(string name)
    {
        var headers = _find().QuerySelectorAll(SchedulerMarks.Resources);
        if (headers.Length == 0)
        {
            throw new InvalidOperationException(SchedulerMarks.NoResources);
        }

        var header = headers.FirstOrDefault(each => each.TextContent.Trim() == name)
            ?? throw new InvalidOperationException(SchedulerMarks.NoResource(name));
        return Number(header, "data-resource");
    }

    private int Slots => int.Parse(_find().QuerySelector("[role=grid]")!.GetAttribute("data-slots")!,
        CultureInfo.InvariantCulture);

    private async Task MoveAsync(string text, DateTime start, string input, RecurrenceScope? scope)
    {
        ThrowUnlessTimes(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(text);
        if (Number(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        var slot = SchedulerMarks.Slot(start, Slots);
        ThrowOutsideHours(slot, slot);
        await ReportAsync(text, item, DateOnly.FromDateTime(start), slot, 0, input, scope);
    }

    private void ThrowOutsideHours(int first, int last)
    {
        var grid = _find().QuerySelector("[role=grid]")!;
        if (SchedulerMarks.OutsideHours(first, last, grid.GetAttribute("data-first-slot"),
            grid.GetAttribute("data-last-slot")) is { } error)
        {
            throw new InvalidOperationException(error);
        }
    }

    // A move by days keeps the slot the event starts in, as the Left and Right Arrow keys do.
    private async Task MoveAsync(string text, DateOnly date, string input, RecurrenceScope? scope)
    {
        if (View == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(text);
        await ReportAsync(text, item, date, Number(item, "data-start-slot"), 0, input, scope);
    }

    private void ThrowUnlessTimes(string inMonth)
    {
        if (View is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(View == SchedulerView.Month ? inMonth : SchedulerMarks.NoMovesInAgenda);
        }
    }

    private async Task<IElement> MovableAsync(string text)
    {
        await ShowEventAsync(text);
        var item = _find().QuerySelectorAll(SchedulerMarks.Starts)
            .FirstOrDefault(each => each.GetAttribute("data-text") == text)
            ?? throw new InvalidOperationException($"No event shown reads \"{text}\".");
        return item.HasAttribute("data-movable") ? item
            : throw new InvalidOperationException(SchedulerMarks.CantMove(text));
    }

    private static int Number(IElement item, string attribute) =>
        int.Parse(item.GetAttribute(attribute)!, CultureInfo.InvariantCulture);

    private async Task ReportAsync(string text, IElement item, DateOnly date, int slot, int grow, string input,
        RecurrenceScope? scope)
    {
        if (!Days.Contains(date))
        {
            throw new InvalidOperationException(SchedulerMarks.NotShown(date));
        }

        if (date == SchedulerMarks.Date(item.GetAttribute("data-start")) && slot == Number(item, "data-start-slot")
            && grow == 0)
        {
            throw new InvalidOperationException(SchedulerMarks.Unchanged(text));
        }

        await DropAsync(text, item, scope,
            scheduler => scheduler.OnMove(item.GetAttribute("data-key")!, date, slot, grow, -1, input));
    }

    // A recurring event's move asks which events of its series it changes, which the scope answers.
    private Task DropAsync(string text, IElement item, RecurrenceScope? scope, Func<SchedulerEvents, Task> drop)
    {
        var recurring = item.HasAttribute("data-recurring");
        if (recurring != scope.HasValue)
        {
            throw new InvalidOperationException(recurring ? SchedulerMarks.ScopeNeeded(text)
                : SchedulerMarks.NotRecurring(text));
        }

        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        return scope is { } chosen ? _scripts.AnswerScopeAsync(chosen, () => drop(scheduler))
            : _scripts.InvokeAsync(() => drop(scheduler));
    }
}
