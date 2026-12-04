namespace Trailblazor;

/// <summary>Whether a dialog shows at its own size, collapsed to its header in a tray along the bottom-end edge, or
/// filling the window.</summary>
public enum DialogWindowState
{
    /// <summary>At its own size and position.</summary>
    Normal,

    /// <summary>Collapsed to its header in the tray.</summary>
    Minimized,

    /// <summary>Filling the window.</summary>
    Maximized,
}
