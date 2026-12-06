using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbRecurrenceEditor</c>, found by its label or a locator. Its fields are found by their place in the
/// editor, so the methods work in any language, and each change waits until the app has the new rule.</summary>
public sealed class TbRecurrenceEditorLocator(ILocator scope, ILocator root) : TbFieldLocator
{
    private const string ReadOnlyError = "This editor is read-only, so its choices can't be changed.";
    private static readonly string[] Codes = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];

    private protected override ILocator Control => Root;

    private ILocator Root => root.And(scope.Locator("fieldset.tb-recurrence-editor"));

    /// <summary>The fields inside the editor, found by their labels, for what the methods here don't cover:
    /// <c>Fields.Select("Repeats").OptionsAsync()</c>.</summary>
    public TrailblazorPage Fields => new(Root);

    /// <summary>The rule the editor holds, as an RRULE such as <c>FREQ=WEEKLY;BYDAY=MO,WE</c>, which
    /// <c>Recurrence.Parse</c> reads, or null for an event that doesn't repeat.</summary>
    public async Task<string?> RuleAsync() =>
        await OnceFoundAsync(() => Root.GetAttributeAsync("data-rule")) is { Length: > 0 } rule ? rule : null;

    /// <summary>Chooses how often the event repeats in the editor's first list, or "Doesn't repeat" for null.</summary>
    public Task SetFrequencyAsync(RecurrenceFrequency? frequency) =>
        ChooseAsync("frequency", frequency is { } chosen ? (int)chosen + 1 : 0);

    /// <summary>Enters the interval: how many days, weeks, months or years apart the event repeats.</summary>
    public Task SetIntervalAsync(int interval) =>
        Number("interval").EnterAsync(interval.ToString(CultureInfo.InvariantCulture));

    /// <summary>Presses and releases a weekly rule's weekday buttons so that these days, and only these, are pressed,
    /// waiting until the app has each change.</summary>
    public async Task SetWeekdaysAsync(params DayOfWeek[] days)
    {
        await FoundAsync();
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var button = Root.Locator($"[data-part=weekdays] [data-day={Codes[(int)day]}]");
            var pressed = days.Contains(day) ? "true" : "false";
            if (await button.GetAttributeAsync("aria-pressed") != pressed)
            {
                // Playwright counts aria-disabled as disabled, so read-only is told apart first.
                if (await button.GetAttributeAsync("aria-disabled") == "true")
                {
                    throw new InvalidOperationException(ReadOnlyError);
                }

                if (await button.IsDisabledAsync())
                {
                    throw new InvalidOperationException(
                        "This input is read-only or disabled, so a user can't change it.");
                }

                await Commit.WaitAsync(Root, async () =>
                {
                    await button.ClickAsync();
                    return true;
                });
            }

            await Assertions.Expect(button).ToHaveAttributeAsync("aria-pressed", pressed);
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
        var first = int.Parse((await Root.GetAttributeAsync("data-first-day"))!, CultureInfo.InvariantCulture);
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
        await new TbDatePickerLocator(Root, Root.Locator("[data-part=until] input[data-part=input]")).ChooseAsync(date);
    }

    private TbNumberFieldLocator Number(string part) =>
        new(Root, Root.Locator($"[data-part={part}] input[data-part=input]"));

    private async Task ChooseAsync(string part, int index)
    {
        await FoundAsync();
        var select = new TbSelectLocator(Root, Root.Locator($"[data-part={part}] [role=combobox]"));
        await select.ChooseAsync((await select.OptionsAsync())[index]);
    }

    private async Task ChooseRadioAsync(string part, int index)
    {
        await FoundAsync();
        var group = Root.Locator($"fieldset[data-part={part}]");
        if (await group.GetAttributeAsync("aria-readonly") == "true")
        {
            throw new InvalidOperationException(ReadOnlyError);
        }

        var radio = group.Locator("[data-part=options] input[type=radio]").Nth(index);
        await Commit.WaitAsync(group, async () =>
        {
            var changes = !await radio.IsCheckedAsync();
            await radio.CheckAsync();
            return changes;
        });
    }
}
