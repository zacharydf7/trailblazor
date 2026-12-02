namespace Trailblazor;

/// <summary>The words a <see cref="TbStatistic"/> says to screen readers. Each one left null uses the app's text.
/// </summary>
public sealed record StatisticLabels
{
    /// <summary>What screen readers hear for a rise, with <c>{0}</c> for the change's text and <c>{1}</c> for the
    /// statistic's DeltaLabel, as in "up 12% from last month". Leave it null for the app's text for
    /// <see cref="TbStrings.StatisticUp"/>.</summary>
    public string? Up { get; init; }

    /// <summary>What screen readers hear for a fall, with <c>{0}</c> for the change's text and <c>{1}</c> for the
    /// statistic's DeltaLabel, as in "down 3% from last month". Leave it null for the app's text for
    /// <see cref="TbStrings.StatisticDown"/>.</summary>
    public string? Down { get; init; }

    /// <summary>What screen readers hear for a change that is zero in its format, with <c>{1}</c> for the statistic's
    /// DeltaLabel, as in "no change from last month". Leave it null for the app's text for
    /// <see cref="TbStrings.StatisticNoChange"/>.</summary>
    public string? NoChange { get; init; }

    /// <summary>What screen readers hear in place of the value while it loads. Leave it null for the app's text for
    /// <see cref="TbStrings.StatisticLoading"/>.</summary>
    public string? Loading { get; init; }

    /// <summary>What screen readers hear for the dash shown without a value. Leave it null for the app's text for
    /// <see cref="TbStrings.EmptyValue"/>.</summary>
    public string? NoValue { get; init; }
}
