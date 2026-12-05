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
