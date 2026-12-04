namespace Trailblazor;

/// <summary>Where a <see cref="TbFab"/> or <see cref="TbSpeedDial"/> sits. A corner or edge keeps it in view as the page
/// scrolls, clear of a phone's rounded corners and home bar. Start and End follow the reading direction.</summary>
public enum FabPosition
{
    /// <summary>The bottom-end corner of the window.</summary>
    BottomEnd,

    /// <summary>The bottom-start corner of the window.</summary>
    BottomStart,

    /// <summary>The middle of the window's bottom edge.</summary>
    BottomCenter,

    /// <summary>The top-end corner of the window.</summary>
    TopEnd,

    /// <summary>The top-start corner of the window.</summary>
    TopStart,

    /// <summary>Where the layout puts it, such as in a card's corner or an app bar.</summary>
    Inline,
}
