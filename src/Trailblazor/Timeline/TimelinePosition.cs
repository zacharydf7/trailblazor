namespace Trailblazor;

/// <summary>Which side of a <see cref="TbTimeline"/>'s line its events sit on, with each event's
/// <see cref="TbTimelineItem.Opposite"/> content across the line from it. Start and End follow the reading direction,
/// and in a <see cref="TbTimeline.Row"/> timeline they're above and below the line.</summary>
public enum TimelinePosition
{
    /// <summary>After the line: to its right in left-to-right text, or below it in a row.</summary>
    End,

    /// <summary>Before the line: to its left in left-to-right text, or above it in a row.</summary>
    Start,

    /// <summary>On each side in turn, starting after the line. Below the medium breakpoint, 768px wide, a column
    /// timeline folds into one column, with each event's opposite content above it.</summary>
    Alternate,
}
