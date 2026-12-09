namespace Trailblazor;

/// <summary>Where a <see cref="TbTreeView{TItem, TKey}"/>, or a <see cref="TbDataGrid{TItem}"/> with a
/// <c>ChildrenSelector</c>, lets rows move to, relative to the row they're dropped on. Combine them, as in
/// <c>TreeMovePositions.Before | TreeMovePositions.After</c> for a tree with no drops into a row.</summary>
[Flags]
public enum TreeMovePositions
{
    /// <summary>Nowhere: no row can be moved. From a tree view's <c>ItemMovePositions</c> or a tree grid's
    /// <c>TreeRowMovePositions</c>, no row can move before, after or into that one.</summary>
    None = 0,

    /// <summary>Before the row, among its siblings.</summary>
    Before = 1,

    /// <summary>After the row, among its siblings.</summary>
    After = 2,

    /// <summary>Into the row, as its last child.</summary>
    Inside = 4,

    /// <summary>Before, after or into the row.</summary>
    All = Before | After | Inside,
}

// The tree view and the tree grid share these, and their scripts and the testing helpers read the attribute's places.
internal static class TreeMovePositionsExtensions
{
    public static bool Allows(this TreeMovePositions positions, TreeMovePosition position) =>
        positions.HasFlag(position switch
        {
            TreeMovePosition.Before => TreeMovePositions.Before,
            TreeMovePosition.After => TreeMovePositions.After,
            _ => TreeMovePositions.Inside,
        });

    // The allowed places, which the scripts split each row into as drop zones, for data-move-positions.
    public static string ToAttribute(this TreeMovePositions positions) => string.Join(' ', new[]
    {
        positions.Allows(TreeMovePosition.Before) ? "before" : null,
        positions.Allows(TreeMovePosition.Inside) ? "inside" : null,
        positions.Allows(TreeMovePosition.After) ? "after" : null,
    }.OfType<string>());
}
