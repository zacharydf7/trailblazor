using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// A tree with a MoveGroup exchanges rows with the sortable lists, data grids, Kanban columns and other trees of that
// group. To them the whole tree is one list: an item that comes in goes before, after or into one of its rows, as the
// tree's own moves do, and is asked and raised as a TreeMove; a row that leaves goes to the other list's CanMove and
// OnMove as a SortableMove.
public partial class TbTreeView<TItem, TKey> : ITreeMoveList<TItem>
{
    // The group this tree last joined, so a new MoveGroup leaves the old one.
    private string? _joinedGroup;
    private ItemMover<TItem>? _listMover;
    // Whether the other list's CanMove refused the row's last move there.
    private bool _listRefused;

    /// <summary>A name shared by the lists a row can move between: <see cref="TbSortable{TItem}"/> lists, data grids,
    /// Kanban boards and other trees with the same <c>MoveGroup</c>. To the others the whole tree is one list, named by
    /// <see cref="MoveListId"/> and labeled by <see cref="AriaLabel"/>. A row moves to another list by a drag or from
    /// its move handle's menu, which adds Move to each other list. An item that comes in goes before, after or into the
    /// row it's dropped on, or from a menu after the tree's last top-level row (into or before it when
    /// <see cref="MovePositions"/> or its <see cref="ItemMovePositions"/> leaves out After), and is asked of
    /// <see cref="CanMove"/> and raised on <see cref="OnMove"/> with its <see cref="TreeMove{TItem}.FromList"/>. A row
    /// that leaves is asked and raised on the other list's <c>CanMove</c> and <c>OnMove</c> instead, so only the list
    /// an item goes to hears of the move. The lists must have the same item type, and the tree needs an
    /// <see cref="OnMove"/> for its rows to move in or out.</summary>
    [Parameter]
    public string? MoveGroup { get; set; }

    /// <summary>Names this tree in every move's <see cref="TreeMove{TItem}.FromList"/> and
    /// <see cref="TreeMove{TItem}.ToList"/>, its own moves included, and in a <see cref="SortableMove{TItem}"/> for a
    /// row that leaves it. Required with a <see cref="MoveGroup"/>, and unique within it.</summary>
    [Parameter]
    public string? MoveListId { get; set; }

    [Inject]
    private SortableGroups MoveGroups { get; set; } = default!;

    private ItemMover<TItem> ListMover => _listMover ??= new(Announcer, Localizer, () => _listRefused = true);

    string? ISortableGroupMember.ListId => MoveListId;

    string IMoveList<TItem>.MoveLabel => AriaLabel ?? "";

    bool IMoveList<TItem>.TakesItems => OnMove.HasDelegate && MovePositions != TreeMovePositions.None && !Disabled;

    // The handles' menus list the group's other lists, so the rows draw again when one joins or leaves.
    void ISortableGroupMember.GroupChanged() => _ = InvokeAsync(RenderRows);

    private IEnumerable<IMoveList<TItem>> MovePeers => MoveGroups.Peers(MoveGroup, this);

    private IMoveList<TItem>? MovePeer(string listId) => MovePeers.FirstOrDefault(list => list.ListId == listId);

    private void JoinMoveGroup()
    {
        if (MoveGroup is not null && string.IsNullOrEmpty(MoveListId))
        {
            throw new InvalidOperationException($"A {nameof(TbTreeView<TItem, TKey>)} with a {nameof(MoveGroup)} "
                + $"needs a {nameof(MoveListId)}, which names it in moves between the group's lists.");
        }

        if (MoveGroup is not null && string.IsNullOrEmpty(AriaLabel))
        {
            throw new InvalidOperationException($"A {nameof(TbTreeView<TItem, TKey>)} with a {nameof(MoveGroup)} "
                + $"needs an {nameof(AriaLabel)}, which names it in the other lists' menus and in what is read out.");
        }

        _joinedGroup = MoveGroups.Rejoin(_joinedGroup, MoveGroup, this, () => new InvalidOperationException(
            $"{nameof(TbTreeView<TItem, TKey>)} \"{MoveListId}\" shares its {nameof(MoveListId)} with another list "
            + $"of the group \"{MoveGroup}\"; give each list its own."));
    }

    // Where an item from another list lands: beside or into the row the spot names, as MovePositions and
    // ItemMovePositions allow, or, when the spot names no row, after the last top-level row that takes a move, or into
    // or before it when After isn't allowed. In an empty tree it lands inside no row, as the first root. Null when the
    // spot isn't a place in this tree.
    private (TreeNode<TItem>? Target, TreeMovePosition Position)? PlaceOf(MoveSpot spot)
    {
        if (spot.Slot is not null)
        {
            return null;
        }

        if (spot.TargetId is not null)
        {
            return _byId.TryGetValue(spot.TargetId, out var node) && HasValue(node)
                && PositionsAt(node).Allows(spot.Position) ? (node, spot.Position) : null;
        }

        if (_roots.Count == 0)
        {
            return (null, TreeMovePosition.Inside);
        }

        TreeMovePosition[] ends = [TreeMovePosition.After, TreeMovePosition.Inside, TreeMovePosition.Before];
        var last = _roots.LastOrDefault(root => HasValue(root) && PositionsAt(root) != TreeMovePositions.None);
        return last is not null ? (last, ends.First(end => PositionsAt(last).Allows(end))) : null;
    }

    TreeMove<TItem>? ITreeMoveList<TItem>.MoveTo(TItem item, string? fromList, MoveSpot spot) =>
        PlaceOf(spot) is var (target, position)
            ? new([item], target is null ? default : target.Item, position)
            {
                FromList = fromList,
                ToList = MoveListId,
            }
            : null;

    string ITreeMoveList<TItem>.Said(MoveSpot spot, string text)
    {
        if (PlaceOf(spot) is not ({ } target, var position))
        {
            return string.Format(CultureInfo.CurrentCulture,
                Labels.MovedToList ?? Localizer[TbStrings.SortableMovedToList], text, 1, 1, AriaLabel);
        }

        var said = position switch
        {
            TreeMovePosition.Before => Labels.MovedToListBefore ?? Localizer[TbStrings.TreeViewMovedToListBefore],
            TreeMovePosition.After => Labels.MovedToListAfter ?? Localizer[TbStrings.TreeViewMovedToListAfter],
            _ => Labels.MovedToListInside ?? Localizer[TbStrings.TreeViewMovedToListInside],
        };
        return string.Format(CultureInfo.CurrentCulture, said, text, TextOf(target), AriaLabel);
    }

    // The app has put the item in its items, so the rows are built again from them, the row it went into opens, and a
    // move from a menu takes focus to its row.
    async Task ITreeMoveList<TItem>.TookAsync(TreeMove<TItem> move, bool follow)
    {
        RebuildChanged();
        StateHasChanged();
        var loaded = false;
        // A struct's default, the target in an empty tree, may have no key.
        if (move.Target is { } target && KeyOf(target) is TKey key)
        {
            var inside = move.Position == TreeMovePosition.Inside;
            var row = _nodes.GetValueOrDefault(key);
            loaded = await ReloadParentsAsync(follow, inside ? row : row?.Parent);
            if (inside)
            {
                await ExpandAsync(key);
            }
        }

        if (follow)
        {
            await FocusAfterLoadAsync((TKey)KeyOf(move.Items[0]), loaded);
        }
    }

    // The handle's menu offers each other list of the group, and choosing one moves the row to the end of that list.
    private IEnumerable<MoveChoice> ListChoices(object key) => MoveHandle.ListChoices(MovePeers, Labels.MoveToList,
        Localizer, (peer, args) => MoveToListFromMenuAsync(key, peer, ControlTelemetry.InputOf(args)));

    // A menu item's click doesn't draw the tree again, so the tree draws itself once the move is counted.
    private async Task MoveToListFromMenuAsync(object key, IMoveList<TItem> peer, string input)
    {
        await CountedAsync(() => OnNodeAsync(key, node => TransferRowAsync(node, peer, MoveSpot.End, input,
            follow: true)));
        StateHasChanged();
    }

    private Task<MoveCheck> OnDragOverListAsync(string id, string listId, string? targetId,
        TreeMovePosition position) =>
        _byId.TryGetValue(id, out var node) && CanDragRow(node) && MovePeer(listId) is { } peer
            ? ItemMover<TItem>.CheckAsync(SiblingItems(node), SiblingIndex(node), MoveListId, peer,
                new(targetId, position), keeps: null)
            : Task.FromResult(new MoveCheck(false));

    // A drop on another list arrives as a script call rather than an event, so the tree draws itself once it's counted.
    private async Task OnDropListAsync(string id, string listId, string? targetId, TreeMovePosition position)
    {
        await CountedAsync(() => _byId.TryGetValue(id, out var node) && MovePeer(listId) is { } peer
            ? TransferRowAsync(node, peer, new(targetId, position), "pointer", follow: false) : Task.CompletedTask);
        StateHasChanged();
    }

    // The list the row goes to asks its CanMove, raises its OnMove and draws the row; this tree builds its rows again
    // without it, and counts the move, or a refusal by that list's CanMove.
    private async Task TransferRowAsync(TreeNode<TItem> node, IMoveList<TItem> peer, MoveSpot spot, string input,
        bool follow)
    {
        _listRefused = false;
        if (!CanDragRow(node) || !await ListMover.TransferAsync(() => SiblingItems(node), SiblingIndex(node),
            MoveListId, peer, spot, keeps: null, follow, _ => TextOf(node), Labels.MovedToList, input))
        {
            if (_listRefused)
            {
                Telemetry.Used(TelemetryName, "refuse");
            }

            return;
        }

        Telemetry.Used(TelemetryName, "move", input);
        RebuildChanged();
        StateHasChanged();
        await ReloadParentsAsync(keepFocus: false, node.Parent);
    }

    // A row that leaves is named in its SortableMove by its index among its siblings, which matches the app's data only
    // when that holds each row's children as a list.
    private List<TItem> SiblingItems(TreeNode<TItem> node) => [.. Siblings(node).Select(sibling => sibling.Item)];

    private int SiblingIndex(TreeNode<TItem> node) => Siblings(node).ToList().IndexOf(node);
}
