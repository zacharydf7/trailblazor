using Microsoft.AspNetCore.Components;

namespace Trailblazor;

public partial class TbScheduler<TEvent>
{
    // The events on show, with each series through ItemRecurrence replaced by its occurrences in the period.
    private IReadOnlyList<TEvent> _shown = [];
    // The series event and original start of each occurrence the scheduler made.
    private readonly Dictionary<object, (TEvent Series, DateTimeOffset OriginalStart)> _occurrences = [];
    // The occurrences made, kept while their times stay, so an event keeps its key and focus across renders.
    private Dictionary<(object Series, DateTimeOffset OriginalStart, DateTimeOffset Start, DateTimeOffset End), TEvent>
        _made = [];

    /// <summary>The series an event repeats by, or null for an event that happens once. The scheduler shows each of
    /// the series' occurrences in the period, made by <see cref="ItemOccurrence"/>, in place of the event itself, so
    /// <see cref="Items"/>, or the events a <see cref="DataProvider"/> loads, can hold each series once. A move's
    /// <see cref="SchedulerMove{TEvent}.Series"/> and <see cref="SchedulerMove{TEvent}.OriginalStart"/> then say which
    /// series and occurrence moved.</summary>
    [Parameter]
    public Func<TEvent, RecurrenceSeries?>? ItemRecurrence { get; set; }

    /// <summary>Makes the event that shows one occurrence of a series from the series' event and the occurrence's
    /// start and end, such as <c>(e, start, end) =&gt; e with { Start = start, End = end, Series = null }</c>.
    /// <see cref="ItemRecurrence"/> must return null for the event it makes, or the series would show again when the
    /// app saves the occurrence as an event of its own. Required with <see cref="ItemRecurrence"/>.</summary>
    [Parameter]
    public Func<TEvent, DateTimeOffset, DateTimeOffset, TEvent>? ItemOccurrence { get; set; }

    /// <summary>Whether an event is an occurrence of a series, for an app that expands its series itself, such as in
    /// its <see cref="DataProvider"/>. Events the scheduler expands through <see cref="ItemRecurrence"/> are marked
    /// without it. A recurring event is named with "repeats", shows a repeat mark, and asks the user which events of
    /// the series a move changes before <see cref="CanMove"/> and <see cref="OnMove"/>.</summary>
    [Parameter]
    public Func<TEvent, bool>? ItemRecurring { get; set; }

    // Replaces each series with its occurrences in the period, widened by a day each way for every series to catch
    // all-day events, whose dates are the same in every zone.
    private IReadOnlyList<TEvent> Expand(IEnumerable<TEvent> given)
    {
        _occurrences.Clear();
        if (ItemRecurrence is null || ItemOccurrence is null)
        {
            return [.. given];
        }

        var from = WallTime.ToInstant(_days[0].AddDays(-1).ToDateTime(TimeOnly.MinValue), Zone);
        var to = WallTime.ToInstant(_days[^1].AddDays(2).ToDateTime(TimeOnly.MinValue), Zone);
        var made = new Dictionary<(object, DateTimeOffset, DateTimeOffset, DateTimeOffset), TEvent>();
        var shown = new List<TEvent>();
        foreach (var item in given)
        {
            if (ItemRecurrence(item) is not { } series)
            {
                shown.Add(item);
                continue;
            }

            foreach (var occurrence in series.Occurrences(from, to))
            {
                var key = ((object)item!, occurrence.OriginalStart, occurrence.Start, occurrence.Start + series.Length);
                var each = _made.TryGetValue(key, out var kept) ? kept : ItemOccurrence(item, key.Item3, key.Item4);
                made[key] = each;
                _occurrences[each!] = (item, occurrence.OriginalStart);
                shown.Add(each);
            }
        }

        _made = made;
        return shown;
    }

    private bool IsRecurring(TEvent item) => ItemRecurring?.Invoke(item) == true || _occurrences.ContainsKey(item!);

    private (TEvent Series, DateTimeOffset OriginalStart)? OccurrenceOf(TEvent item) =>
        _occurrences.TryGetValue(item!, out var occurrence) ? occurrence : null;

    // Asks which events of a series a move changes, as calendars do, with the event's text in the title. Null when
    // the user cancels.
    private async Task<RecurrenceScope?> AskScopeAsync(TEvent item)
    {
        var title = Format(Labels.ScopeTitle ?? Localizer[TbStrings.SchedulerScopeTitle], ItemText(item));
        var result = await Dialogs.ShowAsync<SchedulerScopeDialog, RecurrenceScope>(title,
            dialog => dialog.Set(scope => scope.Labels, Labels));
        return result.Confirmed ? result.Value : null;
    }

    // A recurring event's name ends with "repeats", which its repeat mark shows.
    private string WithRepeats(TEvent item, string name) =>
        IsRecurring(item) ? Join(name, Labels.Repeats ?? Localizer[TbStrings.SchedulerRepeats]) : name;

    // The hidden text after a templated event's content, which completes its name.
    private string HiddenText(TEvent item, string text) => " " + WithRepeats(item, text);
}
