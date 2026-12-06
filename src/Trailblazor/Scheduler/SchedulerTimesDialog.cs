using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// An event's new start and end, and its resource's key, as "Change time…" returns them.
internal sealed record SchedulerTimes(DateTimeOffset Start, DateTimeOffset End, object? ResourceKey = null);

// The dialog behind a scheduler event's "Change time…", the way to move an event without dragging: its start and end
// in the scheduler's zone, or the first and last day of an all-day event, and its resource when there are resources.
// C#, so it can stay internal.
internal sealed class SchedulerTimesDialog : TbDialogContent<SchedulerTimes>
{
    private DateTimeOffset? _start;
    private DateTimeOffset? _end;
    private DateOnly? _firstDay;
    private DateOnly? _lastDay;
    private SchedulerResource? _resource;
    private string? _error;

    [Parameter]
    public SchedulerTimes Times { get; set; } = default!;

    [Parameter]
    public bool AllDay { get; set; }

    [Parameter]
    public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    [Parameter]
    public CultureInfo Culture { get; set; } = CultureInfo.CurrentCulture;

    [Parameter]
    public TimeSpan Step { get; set; }

    [Parameter]
    public SchedulerLabels Labels { get; set; } = new();

    // The resources to choose among; with none, the dialog has no resource field.
    [Parameter]
    public IReadOnlyList<SchedulerResource> Resources { get; set; } = [];

    // The app's CanMove for the times chosen; a refusal keeps the dialog open with its reason.
    [Parameter]
    public Func<SchedulerTimes, Task<MoveCheck>> Check { get; set; } = _ => Task.FromResult(MoveCheck.Allow);

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    // An all-day event's end is the midnight after its last day, so the last day is the day before it.
    protected override void OnInitialized() => (_start, _end, _firstDay, _lastDay, _resource) = (Times.Start, Times.End,
        DateOnly.FromDateTime(Times.Start.DateTime), DateOnly.FromDateTime(Times.End.DateTime).AddDays(-1),
        Resources.FirstOrDefault(resource => Equals(resource.Key, Times.ResourceKey)));

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var (startLabel, endLabel) = AllDay ? (Labels.FirstDay ?? Localizer[TbStrings.SchedulerFirstDay],
                Labels.LastDay ?? Localizer[TbStrings.SchedulerLastDay])
            : (Labels.Start ?? Localizer[TbStrings.SchedulerStart], Labels.End ?? Localizer[TbStrings.SchedulerEnd]);
        builder.OpenComponent<TbStack>(0);
        builder.AddComponentParameter(1, nameof(TbStack.ChildContent), (RenderFragment)(fields =>
        {
            if (AllDay)
            {
                AddDay(fields, 0, startLabel, _firstDay, day => _firstDay = day, autoFocus: true, error: null);
                AddDay(fields, 10, endLabel, _lastDay, day => _lastDay = day, autoFocus: false, error: _error);
            }
            else
            {
                AddTime(fields, 0, startLabel, _start, time => _start = time, autoFocus: true, error: null);
                AddTime(fields, 10, endLabel, _end, time => _end = time, autoFocus: false, error: _error);
            }

            if (Resources.Count > 0)
            {
                AddResource(fields, 20);
            }
        }));
        builder.CloseComponent();
        builder.OpenComponent<TbDialogActions>(2);
        builder.AddComponentParameter(3, nameof(TbDialogActions.ChildContent), (RenderFragment)(actions =>
        {
            DialogButtons.Add(actions, 0, this, Labels.ChangeTimeCancel ?? Localizer[TbStrings.DialogCancel],
                Variant.Outlined, Tone.Neutral, Dialog.CancelAsync);
            DialogButtons.Add(actions, 10, this, Labels.ChangeTimeSave ?? Localizer[TbStrings.SchedulerChangeTimeSave],
                Variant.Filled, Tone.Primary, SaveAsync);
        }));
        builder.CloseComponent();
    }

    private void AddTime(RenderTreeBuilder builder, int sequence, string label, DateTimeOffset? value,
        Action<DateTimeOffset?> changed, bool autoFocus, string? error)
    {
        builder.OpenComponent<TbDateTimePicker<DateTimeOffset>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbDateTimePicker<DateTimeOffset>.Label), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbDateTimePicker<DateTimeOffset>.Value), value);
        builder.AddComponentParameter(sequence + 3, nameof(TbDateTimePicker<DateTimeOffset>.ValueChanged),
            EventCallback.Factory.Create<DateTimeOffset?>(this, time => Changed(changed, time)));
        builder.AddComponentParameter(sequence + 4, nameof(TbDateTimePicker<DateTimeOffset>.TimeZone), Zone);
        builder.AddComponentParameter(sequence + 5, nameof(TbDateTimePicker<DateTimeOffset>.Culture), Culture);
        builder.AddComponentParameter(sequence + 6, nameof(TbDateTimePicker<DateTimeOffset>.Step), Step);
        builder.AddComponentParameter(sequence + 7, nameof(TbDateTimePicker<DateTimeOffset>.AutoFocus), autoFocus);
        builder.AddComponentParameter(sequence + 8, nameof(TbDateTimePicker<DateTimeOffset>.Error), error);
        builder.CloseComponent();
    }

    private void AddDay(RenderTreeBuilder builder, int sequence, string label, DateOnly? value,
        Action<DateOnly?> changed, bool autoFocus, string? error)
    {
        builder.OpenComponent<TbDatePicker<DateOnly>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbDatePicker<DateOnly>.Label), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbDatePicker<DateOnly>.Value), value);
        builder.AddComponentParameter(sequence + 3, nameof(TbDatePicker<DateOnly>.ValueChanged),
            EventCallback.Factory.Create<DateOnly?>(this, day => Changed(changed, day)));
        builder.AddComponentParameter(sequence + 4, nameof(TbDatePicker<DateOnly>.Culture), Culture);
        builder.AddComponentParameter(sequence + 5, nameof(TbDatePicker<DateOnly>.AutoFocus), autoFocus);
        builder.AddComponentParameter(sequence + 6, nameof(TbDatePicker<DateOnly>.Error), error);
        builder.CloseComponent();
    }

    private void AddResource(RenderTreeBuilder builder, int sequence)
    {
        builder.OpenComponent<TbSelect<SchedulerResource>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbSelect<SchedulerResource>.Label),
            Labels.Resource ?? Localizer[TbStrings.SchedulerResource]);
        builder.AddComponentParameter(sequence + 2, nameof(TbSelect<SchedulerResource>.Items), Resources);
        builder.AddComponentParameter(sequence + 3, nameof(TbSelect<SchedulerResource>.ItemText),
            (Func<SchedulerResource, string>)(resource => resource.Name));
        builder.AddComponentParameter(sequence + 4, nameof(TbSelect<SchedulerResource>.Value), _resource);
        builder.AddComponentParameter(sequence + 5, nameof(TbSelect<SchedulerResource>.ValueChanged),
            EventCallback.Factory.Create<SchedulerResource?>(this, resource => Changed(chosen => _resource = chosen,
                resource)));
        builder.CloseComponent();
    }

    // A changed field clears the last check's message until it's saved again.
    private void Changed<T>(Action<T> set, T value)
    {
        set(value);
        _error = null;
    }

    private object? ResourceKey => _resource?.Key ?? Times.ResourceKey;

    // An all-day event keeps the offsets its dates were written with, as the scheduler reads its dates as written.
    private async Task SaveAsync()
    {
        SchedulerTimes? times = AllDay
            ? _firstDay is { } first && _lastDay is { } last && last >= first
                ? new(new(first.ToDateTime(TimeOnly.MinValue), Times.Start.Offset),
                    new(last.AddDays(1).ToDateTime(TimeOnly.MinValue), Times.End.Offset), ResourceKey)
                : null
            : _start is { } start && _end is { } end && end > start ? new(start, end, ResourceKey) : null;
        if (times is null)
        {
            _error = Labels.EndBeforeStart ?? Localizer[TbStrings.SchedulerEndBeforeStart];
            return;
        }

        if (await Check(times) is { Allowed: false } refused)
        {
            _error = refused.Reason ?? Labels.CantMove ?? Localizer[TbStrings.SchedulerCantMove];
            return;
        }

        await Dialog.CloseAsync(times);
    }
}
