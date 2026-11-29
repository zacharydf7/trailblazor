namespace Trailblazor;

/// <summary>Which lines a table or data grid draws between its cells.</summary>
public enum GridLines
{
    /// <summary>A line under each row, the default.</summary>
    Horizontal,

    /// <summary>No lines between rows or columns. The header row keeps its line.</summary>
    None,

    /// <summary>A line between columns, and none between rows. The header row keeps its line.</summary>
    Vertical,

    /// <summary>Lines between rows and between columns, as in a spreadsheet.</summary>
    Both,
}
