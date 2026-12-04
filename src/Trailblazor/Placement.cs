namespace Trailblazor;

/// <summary>The side a part goes on: for an anchored component, such as a menu, popover or tooltip, the side of its
/// trigger it opens on; for a tab list, the side of its panels it sits on. Start and End follow the reading
/// direction.</summary>
public enum Placement
{
    /// <summary>Above.</summary>
    Top,

    /// <summary>Below.</summary>
    Bottom,

    /// <summary>On the start side.</summary>
    Start,

    /// <summary>On the end side.</summary>
    End,
}
