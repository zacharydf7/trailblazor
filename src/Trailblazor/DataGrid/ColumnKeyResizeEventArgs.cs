using System.ComponentModel;

namespace Trailblazor.Internal.Events;

/// <summary>A step of a keyboard resize that a data grid's script reports: the resize starting, Left or Right pressed,
/// or the width kept or canceled. Raised by <see cref="TbDataGrid{TItem}"/>'s table; consumers don't normally handle
/// it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ColumnKeyResizeEventArgs : EventArgs
{
    /// <summary>The key of the column being resized.</summary>
    public string Column { get; set; } = "";

    /// <summary>What happened: <c>start</c>, <c>left</c>, <c>right</c>, <c>keep</c> or <c>cancel</c>.</summary>
    public string Action { get; set; } = "";

    /// <summary>Whether Shift was held with Left or Right.</summary>
    public bool ShiftKey { get; set; }

    /// <summary>Whether the grid reads right to left, where Left widens the column.</summary>
    public bool RightToLeft { get; set; }

    /// <summary>On <c>start</c>, each column's width in pixels, by column key.</summary>
    public Dictionary<string, double> Widths { get; set; } = [];

    /// <summary>On <c>start</c>, the narrowest the column goes, in pixels.</summary>
    public double MinWidth { get; set; }
}
