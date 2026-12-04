namespace Trailblazor;

/// <summary>Where a dialog sits in the window. Start and End follow the reading direction.</summary>
public enum DialogPosition
{
    /// <summary>In the middle of the window.</summary>
    Center,

    /// <summary>Along the top edge, centered across.</summary>
    Top,

    /// <summary>Along the bottom edge, centered across.</summary>
    Bottom,

    /// <summary>Along the start edge, full height, like a drawer.</summary>
    Start,

    /// <summary>Along the end edge, full height, like a drawer.</summary>
    End,

    /// <summary>In the top-start corner.</summary>
    TopStart,

    /// <summary>In the top-end corner.</summary>
    TopEnd,

    /// <summary>In the bottom-start corner.</summary>
    BottomStart,

    /// <summary>In the bottom-end corner.</summary>
    BottomEnd,
}
