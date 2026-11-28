namespace Trailblazor;

/// <summary>Which side of a checkbox, switch or radio its label sits on. Start and End follow the reading direction.
/// </summary>
public enum ChoiceLabelPlacement
{
    /// <summary>After the control, as most forms show it.</summary>
    End,

    /// <summary>Before the control, which then sits at the end edge, so the controls line up down a settings list.
    /// </summary>
    Start,
}
