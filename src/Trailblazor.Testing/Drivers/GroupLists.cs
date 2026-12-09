using AngleSharp.Dom;

namespace Trailblazor.Testing;

// The lists of a group: sortable lists, named by their labels, grids' bodies, named by their grids' labels, tree
// views and drop zones.
internal static class GroupLists
{
    private static string? LabelOf(IElement list) =>
        (list.LocalName == "tbody" ? list.ParentElement : list)?.GetAttribute("aria-label");

    private static bool IsTree(IElement list) => list.ClassList.Contains("tb-tree");

    private static bool IsZone(IElement list) => list.ClassList.Contains("tb-drop-zone");

    // Drags item, from the list from, into the list labeled label in its group, before the item or row named before,
    // or past the last one, as the source list's script reports it.
    public static async Task DragAsync(ScriptCalls scripts, Func<string, IReadOnlyList<IElement>> findAll,
        IElement from, IElement item, string name, string label, string? before)
    {
        var others = findAll("[data-part=list][data-sortable], table > tbody[data-sortable], "
                + "table > tbody[data-group], .tb-tree[data-group], .tb-drop-zone[data-group]")
            .Where(other => Choices.Collapse(LabelOf(other)) == label).ToList();
        if (others is not [var other])
        {
            throw new InvalidOperationException($"Expected one sortable list, grid, tree or drop zone labeled "
                + $"\"{label}\", but found {others.Count}.");
        }

        // Only another list of the item's group takes it.
        var group = from.GetAttribute("data-group");
        if (other.GetAttribute("data-list-id") == from.GetAttribute("data-list-id") || group is null
            || other.GetAttribute("data-group") != group)
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", which isn't another list of "
                + "its group.");
        }

        if (IsZone(other))
        {
            if (other.GetAttribute("aria-disabled") == "true" || before is not null)
            {
                throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that drop zone is "
                    + "disabled, or because `before` was given and a drop zone has no items to go before.");
            }
        }
        else if (IsTree(other))
        {
            if (other.GetAttribute("aria-disabled") == "true" || !other.HasAttribute("data-move-positions"))
            {
                throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that tree is "
                    + "disabled or has no OnMove.");
            }
        }
        // A grid's body is marked sortable only while its rows can move, and takes rows only then.
        else if (other.ParentElement?.ClassList.Contains("tb-sortable--disabled") == true
            || !other.HasAttribute("data-sortable"))
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that list is disabled, "
                + "or that grid's rows can't move: it needs an OnMove and in-memory Items, and mustn't be sorted, "
                + "filtered or grouped.");
        }

        // A drop zone takes an item dropped anywhere on it.
        (IElement? Target, TreeMovePosition Position)? spot = IsZone(other) ? (null, TreeMovePosition.After)
            : IsTree(other) ? TreeSpot(other, before) : FlatSpot(other, before);
        if (spot is not (var target, var position))
        {
            return;
        }

        var (id, listId, targetId) = (item.GetAttribute("data-key")!, other.GetAttribute("data-list-id")!,
            target?.GetAttribute("data-key"));
        var tree = IsTree(from) ? scripts.Tree(LabelOf(from)) : null;
        var events = tree is null ? scripts.Sortable(LabelOf(from)) : null;
        await scripts.InvokeAsync(async () =>
        {
            if (tree is not null)
            {
                await tree.OnDragOverList(id, listId, targetId, position);
                await tree.OnDropList(id, listId, targetId, position);
                return;
            }

            await events!.OnDragOverList(id, listId, targetId, position);
            await events.OnDropList(id, listId, targetId, position);
        });
    }

    // Onto the first half of the item before, or the last half of the last item; nothing marks an empty list's end.
    private static (IElement? Target, TreeMovePosition Position) FlatSpot(IElement list, string? before) =>
        before is not null ? (Named(list, before), TreeMovePosition.Before)
            : (ItemsOf(list).LastOrDefault(), TreeMovePosition.After);

    // Onto the top edge of the row before, or the bottom edge of the last row shown, as the tree's script places it,
    // or past the rows of an empty tree; null when that edge takes no drop.
    private static (IElement? Target, TreeMovePosition Position)? TreeSpot(IElement tree, string? before)
    {
        List<IElement> rows = [.. tree.QuerySelectorAll("[role=treeitem][data-key]")
            .Where(row => row.Closest(".tb-tree") == tree)];
        if (before is null && rows.Count == 0)
        {
            return (null, TreeMovePosition.After);
        }

        var onto = before is null ? rows[^1] : rows.Where(row => row.GetAttribute("data-text") == before).ToList()
            is [var named] ? named : throw new InvalidOperationException($"Expected one row named \"{before}\".");
        return TreeDrops.Place(rows, onto, before is null ? TreeMovePosition.After : TreeMovePosition.Before,
            tree.GetAttribute("data-move-positions")) is (var row, var position) ? (row, position) : null;
    }

    private static List<IElement> ItemsOf(IElement list) => [.. list.Children.Where(child => child.LocalName == "tr"
        ? child.GetAttribute("data-part") == "row" && !child.HasAttribute("data-new")
        : child.GetAttribute("data-part") == "item")];

    // A sortable list's item by its name, or a grid's row by a cell's text.
    private static IElement Named(IElement list, string name)
    {
        var found = ItemsOf(list).Where(item => item.LocalName == "tr"
            ? item.Children.Any(cell => cell.TextContent.Trim() == name)
            : TbSortableDriver.NameOf(item) == name).ToList();
        return found.Count == 1 ? found[0]
            : throw new InvalidOperationException($"Expected one item named \"{name}\", found {found.Count}.");
    }
}
