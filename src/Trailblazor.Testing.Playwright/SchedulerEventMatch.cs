namespace Trailblazor.Testing.Playwright;

/// <summary>Which event of a <c>TbScheduler</c> a helper acts on: the first one shown with exactly some text, as a
/// plain string finds it, or the one with that text that starts on a date or at a time, such as one occurrence of a
/// repeating event.</summary>
public sealed class SchedulerEventMatch
{
    private readonly string _reads;

    private SchedulerEventMatch(string text, string start, string reads) =>
        (Text, Start, _reads) = (text, start, reads);

    internal string Text { get; }

    // What the event's data-when starts with: its start, its date alone, or nothing for the first event shown.
    internal string Start { get; }

    /// <summary>The event with exactly this text that starts on <paramref name="date"/>, or the first when several do,
    /// such as <c>SchedulerEventMatch.On("Stand-up", new(2026, 3, 11))</c> for one occurrence of a repeating event.
    /// </summary>
    public static SchedulerEventMatch On(string text, DateOnly date) =>
        new(text, SchedulerMarks.Iso(date), $"reads \"{text}\" and starts on {SchedulerMarks.Iso(date)}");

    /// <summary>The event with exactly this text that starts at <paramref name="start"/>, a wall time in the
    /// scheduler's zone. Use it when a day has more than one. An all-day event has no start time; find it with
    /// <see cref="On"/>.</summary>
    public static SchedulerEventMatch At(string text, DateTime start) =>
        new(text, $"{start:s}", $"reads \"{text}\" and starts at {SchedulerMarks.Iso(start)}");

    /// <summary>The first event shown with exactly this text.</summary>
    public static implicit operator SchedulerEventMatch(string text) => new(text, "", $"reads \"{text}\"");

    internal bool Matches(string? text, string? when) =>
        text == Text && when?.StartsWith(Start, StringComparison.Ordinal) == true;

    /// <summary>What the match looks for, as the helpers' messages say it, such as
    /// <c>reads "Stand-up" and starts on 2026-03-11</c>.</summary>
    public override string ToString() => _reads;
}
