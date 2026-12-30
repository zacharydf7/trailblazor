namespace Trailblazor;

/// <summary>The words a <see cref="TbDurationField{TValue}"/> shows and says to screen readers. The words for its units
/// come from the app's strings, such as <see cref="TbStrings.DurationFieldHoursShort"/>, since they read the same in
/// every duration field.</summary>
public sealed record DurationFieldLabels
{
    /// <summary>The message for text that isn't a duration, with <c>{0}</c> for the field's label and <c>{1}</c> for an
    /// example written as the field writes durations, such as <c>1 h 30 min</c>. Leave it null for the app's text for
    /// <see cref="TbStrings.DurationFieldNotADuration"/>.</summary>
    public string? NotADuration { get; init; }

    /// <summary>The message for a duration outside <c>Min</c> and <c>Max</c>, with <c>{0}</c> for the field's label and
    /// <c>{1}</c> and <c>{2}</c> for the shortest and longest durations. Leave it null for the app's text for
    /// <see cref="TbStrings.DurationFieldRange"/>.</summary>
    public string? Range { get; init; }

    /// <summary>The message for a duration below <c>Min</c> when there is no <c>Max</c>, with <c>{0}</c> for the
    /// field's label and <c>{1}</c> for the shortest duration. Leave it null for the app's text for
    /// <see cref="TbStrings.DurationFieldAtLeast"/>.</summary>
    public string? AtLeast { get; init; }

    /// <summary>The message for a duration above <c>Max</c> when <c>Min</c> is null, with <c>{0}</c> for the field's
    /// label and <c>{1}</c> for the longest duration. <c>Min</c> defaults to zero, so otherwise a field with a
    /// <c>Max</c> uses <see cref="Range"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.DurationFieldAtMost"/>.</summary>
    public string? AtMost { get; init; }

    /// <summary>The clear button's name. Leave it null for the app's text for
    /// <see cref="TbStrings.DurationFieldClear"/>.</summary>
    public string? Clear { get; init; }
}
