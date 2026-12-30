using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCalendar</c>, <c>TbRangeCalendar</c> or <c>TbMultiCalendar</c>, found by its label.</summary>
public sealed class TbCalendarDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCalendarDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The date the calendar holds, or null when it has none. A range or multiple calendar throws; read its
    /// <see cref="Range"/> or <see cref="Dates"/>.</summary>
    public DateOnly? Value => Testing.Dates.ReadIso(Held(null));

    /// <summary>The range a range calendar holds; either end is null when it has none. A start still waiting for its
    /// end isn't part of it. Any other calendar throws.</summary>
    public (DateOnly? Start, DateOnly? End) Range
    {
        get
        {
            var dates = Held("range").Split('/');
            return (Testing.Dates.ReadIso(dates[0]), Testing.Dates.ReadIso(dates[1]));
        }
    }

    /// <summary>The dates a multiple calendar holds, in the value's order. Any other calendar throws.</summary>
    public IReadOnlyList<DateOnly> Dates => [.. Held("multiple").Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(date => Testing.Dates.ReadIso(date)!.Value)];

    /// <summary>Picks this date as a user would: up to the years, over to its decade, then down through its year and
    /// month to the day. A calendar with <c>Pick</c> stops at the month or the year, which it holds as their first
    /// day, or the first day <c>Min</c> allows. A multiple calendar adds the date, and leaves one already chosen
    /// alone. A range calendar throws, since it takes two dates, and so does a disabled or read-only calendar, or a
    /// date it can't choose.</summary>
    public async Task ChooseAsync(DateOnly date)
    {
        var selection = Unlocked().GetAttribute("data-selection");
        if (selection == "range")
        {
            throw new InvalidOperationException(
                "This calendar chooses a range, so give ChooseAsync its start and end.");
        }

        var pick = Grid().GetAttribute("data-pick");
        var cell = await GoToAsync(date, pick);
        if (selection != "multiple" || cell.ParentElement!.GetAttribute("aria-selected") != "true")
        {
            await ClickCellAsync(cell, date);
        }
    }

    /// <summary>Picks a range calendar's start and then its end, each as <see cref="ChooseAsync(DateOnly)"/> picks a
    /// date. The end can be the start, for a range of one day. It throws for a calendar that doesn't choose a range,
    /// an end before the start, a disabled or read-only calendar, or a date it can't choose, such as an end
    /// <c>MinDays</c> or <c>MaxDays</c> rules out.</summary>
    public async Task ChooseAsync(DateOnly start, DateOnly end)
    {
        if (Unlocked().GetAttribute("data-selection") != "range")
        {
            throw new InvalidOperationException("This calendar doesn't choose a range, so give ChooseAsync one date.");
        }

        if (end < start)
        {
            throw new ArgumentException("The end comes before the start, which would start the range again there.",
                nameof(end));
        }

        await ClickCellAsync(await GoToAsync(start, null), start);
        await ClickCellAsync(await GoToAsync(end, null), end);
        // The start picked again is refused when MinDays rules out a one-day range, so the start still waits.
        if (Grid().HasAttribute("data-anchor"))
        {
            throw new InvalidOperationException($"The calendar can't choose {end:yyyy-MM-dd}.");
        }
    }

    /// <summary>Takes this date out of a multiple calendar, as picking it again does, and leaves a date that isn't
    /// chosen alone. A calendar that takes one date or a range throws, and so does a disabled or read-only one.
    /// </summary>
    public async Task UnchooseAsync(DateOnly date)
    {
        if (Unlocked().GetAttribute("data-selection") != "multiple")
        {
            throw new InvalidOperationException("Only a multiple calendar can take a date out.");
        }

        var cell = await GoToAsync(date, null);
        if (cell.ParentElement!.GetAttribute("aria-selected") == "true")
        {
            await ClickAsync(cell);
        }
    }

    // What the calendar holds, from its grid or, on a static page, from its date boxes.
    private string Held(string? selection)
    {
        var root = _find();
        var grid = root.QuerySelector("[role=grid]");
        var start = root.QuerySelector("[data-part=start-input]");
        var box = root.QuerySelector("[data-part=input]");
        var actual = grid is not null ? grid.GetAttribute("data-selection") : start is not null ? "range"
            : box!.GetAttribute("type") == "text" ? "multiple" : null;
        if (actual != selection)
        {
            throw new InvalidOperationException(actual switch
            {
                "range" => "This calendar chooses a range, so read its Range.",
                "multiple" => "This calendar chooses several dates, so read its Dates.",
                _ => "This calendar chooses one date, so read its Value.",
            });
        }

        return (grid ?? box)?.GetAttribute("data-value") ?? (start is null ? box!.GetAttribute("value") ?? ""
            : $"{start.GetAttribute("value")}/{root.QuerySelector("[data-part=end-input]")!.GetAttribute("value")}");
    }

    private IElement Unlocked()
    {
        var grid = Grid();
        if (grid.GetAttribute("aria-disabled") == "true" || grid.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This calendar is disabled or read-only, so no date can be chosen.");
        }

        return grid;
    }

    // Goes up to the years and back down to the cell that holds the date: the day, or with Pick its month or year.
    private async Task<IElement> GoToAsync(DateOnly date, string? pick)
    {
        while (Grid().GetAttribute("data-view") != "years")
        {
            await ClickAsync(_find().QuerySelector("[data-part=title]")!);
        }

        var year = $"{date.Year:0000}-01-01";
        while (Cell(year) is null)
        {
            var shown = int.Parse(Grid().QuerySelector("[data-date]")!.GetAttribute("data-date")![..4],
                CultureInfo.InvariantCulture);
            await ClickAsync(_find().QuerySelector(shown > date.Year ? "[data-part=previous]" : "[data-part=next]")!);
        }

        if (pick == "year")
        {
            return Cell(year)!;
        }

        await ClickCellAsync(Cell(year)!, date);
        var month = $"{date.Year:0000}-{date.Month:00}-01";
        if (pick == "month")
        {
            return Cell(month)!;
        }

        await ClickCellAsync(Cell(month)!, date);
        return Cell(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))!;
    }

    private IElement Grid() => _find().QuerySelector("[role=grid]")
        ?? throw new InvalidOperationException("This calendar isn't interactive, so it shows no grid to pick from.");

    private IElement? Cell(string iso) => Grid().QuerySelector($"[data-date='{iso}']");

    private static Task ClickCellAsync(IElement cell, DateOnly date) => cell.GetAttribute("aria-disabled") != "true"
        ? ClickAsync(cell) : throw new InvalidOperationException($"The calendar can't choose {date:yyyy-MM-dd}.");

    private static Task ClickAsync(IElement button) => button.ClickAsync(new MouseEventArgs { Detail = 1 });
}
