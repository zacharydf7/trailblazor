namespace Trailblazor;

/// <summary>How an anchored component lines up with its trigger along the side it opens on. Start and End follow the
/// reading direction on the top and bottom sides.</summary>
public enum PlacementAlign
{
    /// <summary>Lined up with the trigger's start edge, or its top edge when opening on the start or end side.</summary>
    Start,

    /// <summary>Centered on the trigger.</summary>
    Center,

    /// <summary>Lined up with the trigger's end edge, or its bottom edge when opening on the start or end side.</summary>
    End,
}
