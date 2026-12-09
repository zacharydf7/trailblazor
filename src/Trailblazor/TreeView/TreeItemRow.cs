using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// A row drawn from Items that draws again only when its state changes. The tree builds the row's markup, so events still
// reach the tree.
internal sealed class TreeItemRow : FieldHost
{
    private TreeRowState _drawn;

    [Parameter]
    public TreeRowState State { get; set; }

    protected override bool HasChanged => State != _drawn;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = State;
        base.BuildRenderTree(builder);
    }
}

// What a tree row shows that the tree can change by itself, with the row's template context compared by value. The
// version goes up when what the rows show from the tree's parameters changes, when RenderRows or RefreshAsync runs, or
// when a drop is applied, which covers the rest: the items, the templates and the functions that style them. With a
// RowVersion, RefreshAsync, a drop and new items leave it alone, and ItemVersion says whether the item changed.
internal readonly record struct TreeRowState(int Version, int Index, object? InsertParent, int Inserts, int? Place,
    int? Inside, bool TabStop, int SetSize, int Position, object Context, object? ItemVersion, object? Rename,
    object? MenuMoves);
