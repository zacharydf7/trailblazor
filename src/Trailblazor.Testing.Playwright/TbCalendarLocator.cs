using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbCalendar</c>, <c>TbRangeCalendar</c> or <c>TbMultiCalendar</c>, found by its label or a
/// locator.</summary>
public sealed class TbCalendarLocator(ILocator scope, ILocator calendar) : TbFieldLocator
{
    private protected override ILocator Control => Root;

    // An id goes on the calendar's grid, or on its date box on a static page, so the calendar is the nearest one up.
    private ILocator Root => calendar
        .Locator("xpath=ancestor-or-self::*[contains(concat(' ', normalize-space(@class), ' '), ' tb-calendar ')][1]")
        .And(scope.Locator(".tb-calendar"));

    private const string TwoDates = "This calendar chooses a range, so give ChooseAsync its start and end.";

    private const string OneDate = "This calendar doesn't choose a range, so give ChooseAsync one date.";

    private const string StaticDates =
        "This multiple calendar is static, so its dates can't change until the page is interactive.";

    private const string OnlyMultiple = "Only a multiple calendar can take a date out.";

    private ILocator Grid => Root.Locator("[role=grid]");

    /// <summary>The date the calendar holds, or null when it has none. A statically rendered calendar's is read from
    /// the browser's own date box. A range or multiple calendar throws; read it with <see cref="RangeAsync"/>
    /// or <see cref="DatesAsync"/>.</summary>
    public async Task<DateOnly?> ValueAsync() => TbDatePickerLocator.ReadIso(await HeldAsync(null));

    /// <summary>The range a range calendar holds; either end is null when it has none. A start still waiting for its
    /// end isn't part of it. A statically rendered calendar's is read from the browser's own date boxes. Any other
    /// calendar throws.</summary>
    public async Task<(DateOnly? Start, DateOnly? End)> RangeAsync()
    {
        var dates = (await HeldAsync("range")).Split('/');
        return (TbDatePickerLocator.ReadIso(dates[0]), TbDatePickerLocator.ReadIso(dates[1]));
    }

    /// <summary>The dates a multiple calendar holds, in the value's order. Any other calendar throws.</summary>
    public async Task<IReadOnlyList<DateOnly>> DatesAsync() =>
        [.. (await HeldAsync("multiple")).Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(date => TbDatePickerLocator.ReadIso(date)!.Value)];

    /// <summary>Picks this date as a user would, up to the years, over to its decade, then down through its year and
    /// month to the day, or with <c>Pick</c> to the month or the year, and waits until the calendar has taken it and
    /// the app's <c>ValueChanged</c> has run. A multiple calendar adds the date, and leaves one already chosen alone.
    /// A statically rendered calendar gets it in the browser's own date box, except a multiple calendar, which throws
    /// until the page is interactive. A range calendar throws, since it takes two dates, and so does a read-only or
    /// disabled calendar, or a date it doesn't let the user choose.</summary>
    public async Task ChooseAsync(DateOnly date)
    {
        await FoundAsync();
        if (await Root.Locator("input[data-static][data-part=start-input]").CountAsync() > 0)
        {
            throw new InvalidOperationException(TwoDates);
        }

        var input = Root.Locator("input[data-static][data-part=input]");
        if (await input.CountAsync() > 0)
        {
            // A multiple calendar's static box only lists its dates.
            if (await input.GetAttributeAsync("type") != "date")
            {
                throw new InvalidOperationException(StaticDates);
            }

            await input.FillAsync(Iso(date));
            return;
        }

        var selection = await UnlockedAsync();
        if (selection == "range")
        {
            throw new InvalidOperationException(TwoDates);
        }

        var pick = await Grid.GetAttributeAsync("data-pick");
        var (cell, iso) = await GoToAsync(date, pick);
        if (selection != "multiple" || await Selected(iso).GetAttributeAsync("aria-selected") != "true")
        {
            await PickAsync(cell, iso);
        }
    }

    /// <summary>Picks a range calendar's start and then its end, each as <see cref="ChooseAsync(DateOnly)"/> picks a
    /// date, and waits until the calendar has taken the range and the app's <c>ValueChanged</c> has run. The end can
    /// be the start, for a range of one day. A statically rendered calendar gets them in the browser's own date boxes.
    /// It throws for a calendar that doesn't choose a range, an end before the start, a read-only or disabled
    /// calendar, or a date the calendar doesn't let the user choose.</summary>
    public async Task ChooseAsync(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            throw new ArgumentException("The end comes before the start, which would start the range again there.",
                nameof(end));
        }

        await FoundAsync();
        if (await Root.Locator("input[data-static]").CountAsync() > 0)
        {
            var startBox = Root.Locator("input[data-part=start-input]");
            if (await startBox.CountAsync() == 0)
            {
                throw new InvalidOperationException(OneDate);
            }

            await startBox.FillAsync(Iso(start));
            await Root.Locator("input[data-part=end-input]").FillAsync(Iso(end));
            return;
        }

        if (await UnlockedAsync() != "range")
        {
            throw new InvalidOperationException(OneDate);
        }

        // The start picked again is refused when MinDays rules out a one-day range, so no commit would come.
        if (start == end && int.TryParse(await Grid.GetAttributeAsync("data-min-days"), out var minDays) && minDays > 1)
        {
            throw new InvalidOperationException($"The calendar can't choose {Iso(end)}.");
        }

        var (first, startIso) = await GoToAsync(start, null);
        await first.ClickAsync();
        await Assertions.Expect(Grid).ToHaveAttributeAsync("data-anchor", startIso);
        var (last, endIso) = await GoToAsync(end, null);
        await PickAsync(last, endIso);
    }

    /// <summary>Takes this date out of a multiple calendar, as picking it again does, and waits until the app's
    /// <c>ValueChanged</c> has run; a date that isn't chosen is left alone. A calendar that takes one date or a range
    /// throws, and so does a read-only or disabled one, or a multiple calendar until the page is interactive.</summary>
    public async Task UnchooseAsync(DateOnly date)
    {
        await FoundAsync();
        if (await Root.Locator("input[data-static]").CountAsync() > 0)
        {
            throw new InvalidOperationException(
                await Root.Locator("input[data-static][data-part=input][type=text]").CountAsync() > 0
                    ? StaticDates : OnlyMultiple);
        }

        if (await UnlockedAsync() != "multiple")
        {
            throw new InvalidOperationException(OnlyMultiple);
        }

        var (cell, iso) = await GoToAsync(date, null);
        if (await Selected(iso).GetAttributeAsync("aria-selected") == "true")
        {
            await Commit.WaitAsync(Root, async () =>
            {
                await cell.ClickAsync();
                return true;
            });
            await Assertions.Expect(Selected(iso)).Not.ToHaveAttributeAsync("aria-selected", "true");
        }
    }

    // What the calendar holds, from its grid once the page is interactive or, on a static page, from its date boxes.
    private async Task<string> HeldAsync(string? selection)
    {
        await FoundAsync();
        var boxes = Root.Locator("input[data-static]");
        var isStatic = await boxes.CountAsync() > 0;
        if (!isStatic)
        {
            await Assertions.Expect(Grid).ToBeAttachedAsync();
        }

        var actual = !isStatic ? await Grid.GetAttributeAsync("data-selection") : await boxes.CountAsync() == 2 ? "range"
            : await boxes.GetAttributeAsync("type") == "text" ? "multiple" : null;
        if (actual != selection)
        {
            throw new InvalidOperationException(actual switch
            {
                "range" => "This calendar chooses a range, so read it with RangeAsync.",
                "multiple" => "This calendar chooses several dates, so read it with DatesAsync.",
                _ => "This calendar chooses one date, so read it with ValueAsync.",
            });
        }

        if (!isStatic || actual == "multiple")
        {
            return await (isStatic ? boxes : Grid).GetAttributeAsync("data-value")
                ?? throw new InvalidOperationException("This calendar doesn't report its value.");
        }

        return actual is null ? await boxes.InputValueAsync()
            : $"{await boxes.Nth(0).InputValueAsync()}/{await boxes.Nth(1).InputValueAsync()}";
    }

    // A prerendered calendar is replaced once the page is interactive, so the calendar's script is waited for.
    private async Task<string?> UnlockedAsync()
    {
        await Assertions.Expect(Grid).ToHaveAttributeAsync("data-ready", "");
        if (await Grid.GetAttributeAsync("aria-readonly") == "true"
            || await Grid.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException("This calendar is read-only or disabled, so it can't take a date.");
        }

        return await Grid.GetAttributeAsync("data-selection");
    }

    // Goes up to the years and back down to the cell that holds the date: the day, or with Pick its month or year.
    private async Task<(ILocator Cell, string Iso)> GoToAsync(DateOnly date, string? pick)
    {
        foreach (var (from, to) in new[] { ("days", "months"), ("months", "years") })
        {
            if (await Grid.GetAttributeAsync("data-view") == from)
            {
                await Root.Locator("[data-part=title]").ClickAsync();
                await Assertions.Expect(Grid).ToHaveAttributeAsync("data-view", to);
            }
        }

        var firstOfYear = $"{date.Year:0000}-01-01";
        var year = Grid.Locator($"[data-date='{firstOfYear}']");
        while (await year.CountAsync() == 0)
        {
            var first = Grid.Locator("[data-date]").First;
            var shown = await first.GetAttributeAsync("data-date");
            var earlier = int.Parse(shown![..4], CultureInfo.InvariantCulture) > date.Year;
            await Root.Locator(earlier ? "[data-part=previous]" : "[data-part=next]").ClickAsync();
            await Assertions.Expect(first).Not.ToHaveAttributeAsync("data-date", shown);
        }

        var offeredYear = await OfferedAsync(year, date);
        if (pick == "year")
        {
            return (offeredYear, firstOfYear);
        }

        await offeredYear.ClickAsync();
        await Assertions.Expect(Grid).ToHaveAttributeAsync("data-view", "months");
        var firstDay = $"{date.Year:0000}-{date.Month:00}-01";
        var month = await OfferedAsync(Grid.Locator($"[data-date='{firstDay}']"), date);
        if (pick == "month")
        {
            return (month, firstDay);
        }

        await month.ClickAsync();
        await Assertions.Expect(Grid).ToHaveAttributeAsync("data-view", "days");
        return (await OfferedAsync(Grid.Locator($"[data-date='{Iso(date)}']"), date), Iso(date));
    }

    private ILocator Selected(string iso) => Grid.Locator($"td:has([data-date='{iso}'])");

    // Waits until the app has taken the pick and the calendar marks the cell chosen.
    private async Task PickAsync(ILocator cell, string iso)
    {
        await Commit.WaitAsync(Root, async () =>
        {
            await cell.ClickAsync();
            return true;
        });
        await Assertions.Expect(Selected(iso)).ToHaveAttributeAsync("aria-selected", "true");
    }

    // The calendar ignores a click on a year, month or day it doesn't offer, so the app would have nothing to answer.
    private async Task<ILocator> OfferedAsync(ILocator cell, DateOnly date) =>
        await cell.GetAttributeAsync("aria-disabled") == "true"
            ? throw new InvalidOperationException($"This calendar doesn't let {Iso(date)} be chosen.")
            : cell;

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
