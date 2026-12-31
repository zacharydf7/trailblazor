using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRecurrenceEditor</c>, found by its label. Its fields are found by their place in the editor, so the
/// methods work in any language.</summary>
public sealed class TbRecurrenceEditorDriver : TbFieldDriver
{
    private const string ReadOnlyError = "This editor is read-only, so its choices can't be changed.";
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbRecurrenceEditorDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The rule the editor holds, as an RRULE such as <c>FREQ=WEEKLY;BYDAY=MO,WE</c>, which
    /// <c>Recurrence.Parse</c> reads, or null for an event that doesn't repeat.</summary>
    public string? Rule => _find().GetAttribute("data-rule") is { Length: > 0 } rule ? rule : null;

    /// <summary>The fields inside the editor, found by their labels, for what the methods here don't cover:
    /// <c>Fields.Select("Repeats").Options</c>.</summary>
    public TrailblazorMarkup Fields => new TrailblazorMarkup(_findAll, _scripts).Within(_find);

    /// <summary>Chooses how often the event repeats in the editor's first list, or "Doesn't repeat" for null.</summary>
    public Task SetFrequencyAsync(RecurrenceFrequency? frequency) =>
        ChooseAsync("frequency", frequency is { } chosen ? (int)chosen + 1 : 0);

    /// <summary>Enters the interval: how many days, weeks, months or years apart the event repeats.</summary>
    public Task SetIntervalAsync(int interval) =>
        Number("interval").EnterAsync(interval.ToString(CultureInfo.InvariantCulture));

    /// <summary>Presses and releases a weekly rule's weekday buttons so that these days, and only these, are pressed.
    /// </summary>
    public async Task SetWeekdaysAsync(params DayOfWeek[] days)
    {
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var button = Part("weekdays").QuerySelector($"[data-day={RecurrenceDay.Codes[(int)day]}]")!;
            if ((button.GetAttribute("aria-pressed") == "true") != days.Contains(day))
            {
                Choices.ThrowIfLocked(button);
                if (button.GetAttribute("aria-disabled") == "true")
                {
                    throw new InvalidOperationException(ReadOnlyError);
                }

                await button.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    /// <summary>Makes a monthly rule repeat on this day of the month, 1 to 31, or -1 for the month's last day.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="day"/> is none of those.</exception>
    public async Task SetMonthDayAsync(int day)
    {
        if (day is not (>= 1 and <= 31 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "A day of the month is 1 to 31, or -1 for the last.");
        }

        await ChooseRadioAsync("monthly", 0);
        await ChooseAsync("month-day", day < 0 ? 31 : day - 1);
    }

    /// <summary>Makes a monthly rule repeat on a weekday of the month, such as the third Tuesday: a
    /// <paramref name="week"/> of 1 to 4, or -1 for the month's last such weekday.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="week"/> is none of those.</exception>
    public async Task SetWeekdayOfMonthAsync(int week, DayOfWeek day)
    {
        if (week is not (>= 1 and <= 4 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(week), week, "A week of the month is 1 to 4, or -1 for the last.");
        }

        await ChooseRadioAsync("monthly", 1);
        await ChooseAsync("week", week < 0 ? 4 : week - 1);
        var first = int.Parse(_find().GetAttribute("data-first-day")!, CultureInfo.InvariantCulture);
        await ChooseAsync("weekday", ((int)day - first + 7) % 7);
    }

    /// <summary>Makes the series go on with no end.</summary>
    public Task EndNeverAsync() => ChooseRadioAsync("ends", 0);

    /// <summary>Makes the series end after this many occurrences.</summary>
    public async Task EndAfterAsync(int count)
    {
        await ChooseRadioAsync("ends", 1);
        await Number("count").EnterAsync(count.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Makes the series end on this date, the last an occurrence may fall on.</summary>
    public async Task EndOnAsync(DateOnly date)
    {
        await ChooseRadioAsync("ends", 2);
        await new TbDatePickerDriver(() => Part("until").QuerySelector("input[data-part=input]")!, _scripts)
            .ChooseAsync(date);
    }

    private IElement Part(string part) => _find().QuerySelector($"[data-part={part}]")
        ?? throw new InvalidOperationException($"The recurrence editor shows no \"{LabelOf(part)}\" field for the "
            + "rule it holds.");

    // The field's label as the editor shows it in English, which names it in an error better than its data part.
    private static string LabelOf(string part) => part switch
    {
        "weekdays" or "monthly" => "Repeat on",
        "month-day" => "Day",
        "week" => "Week",
        "weekday" => "Weekday",
        "ends" => "Ends",
        "count" => "Number of times",
        "until" => "End date",
        "interval" => "Every",
        _ => "Repeats",
    };

    private TbNumberFieldDriver Number(string part) =>
        new(() => Part(part).QuerySelector("input[data-part=input]")!);

    private async Task ChooseAsync(string part, int index)
    {
        var select = new TbSelectDriver(() => Part(part).QuerySelector("[role=combobox]")!, _findAll, _scripts);
        await select.ChooseAsync(select.Options[index]);
    }

    private async Task ChooseRadioAsync(string part, int index)
    {
        var group = Part(part);
        if (group.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException(ReadOnlyError);
        }

        var input = group.QuerySelectorAll("[data-part=options] input[type=radio]")[index];
        Choices.ThrowIfLocked(input);
        if (!input.HasAttribute("checked"))
        {
            await input.ChangeAsync(new ChangeEventArgs());
        }
    }
}
