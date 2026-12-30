namespace Trailblazor;

/// <summary>A ready-made date a <see cref="TbDatePicker{TDate}"/> offers beside its calendar, such as "Tomorrow", or a
/// date and time for a <see cref="TbDateTimePicker{TDateTime}"/>.</summary>
/// <param name="Label">The preset's button text.</param>
/// <param name="Value">The date, or date and time, it chooses.</param>
public sealed record DatePreset<TDate>(string Label, TDate Value) where TDate : struct;
