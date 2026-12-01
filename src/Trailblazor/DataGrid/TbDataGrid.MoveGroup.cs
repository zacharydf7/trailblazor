using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// A grid with a MoveGroup exchanges rows with the sortable lists and other grids of that group, as a sortable list
// exchanges items with the others of its Group.
public partial class TbDataGrid<TItem> : IMoveList<TItem>
{
    // The group this grid last joined, so a new MoveGroup leaves the old one.
    private string? _joinedGroup;

    [Inject]
    private SortableGroups MoveGroups { get; set; } = default!;

    string? ISortableGroupMember.ListId => MoveListId;

    string IMoveList<TItem>.MoveLabel => AriaLabel ?? "";

    bool IMoveList<TItem>.TakesItems => CanReorder;

    IReadOnlyList<TItem> IMoveList<TItem>.MoveItems => AllItems;

    // The rows draw their handles' menus only when told to, and the menus list the group's other lists.
    void ISortableGroupMember.GroupChanged() => _ = InvokeAsync(RenderRows);

    private IEnumerable<IMoveList<TItem>> MovePeers => MoveGroups.Peers(MoveGroup, this);

    private IMoveList<TItem>? MovePeer(string listId) => MovePeers.FirstOrDefault(list => list.ListId == listId);

    private void JoinMoveGroup()
    {
        if (MoveGroup is not null && string.IsNullOrEmpty(MoveListId))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(MoveGroup)} needs a "
                + $"{nameof(MoveListId)}, which names it in moves between the group's lists.");
        }

        if (MoveGroup is not null && string.IsNullOrEmpty(AriaLabel))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(MoveGroup)} needs an "
                + $"{nameof(AriaLabel)}, which names it in the other lists' menus and in what is read out.");
        }

        if (MoveGroup is not null && IsTree)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(ChildrenSelector)} or "
                + $"{nameof(LoadChildren)} can't join a {nameof(MoveGroup)}; its rows move within it with "
                + $"{nameof(OnTreeMove)}.");
        }

        _joinedGroup = MoveGroups.Rejoin(_joinedGroup, MoveGroup, this, () => new InvalidOperationException(
            $"{nameof(TbDataGrid<TItem>)} \"{MoveListId}\" shares its {nameof(MoveListId)} with another list of the "
            + $"group \"{MoveGroup}\"; give each list its own."));
    }

    // Where a row dropped before or after the row with targetId lands among all the items, or at their end with none.
    int? IMoveList<TItem>.SlotOf(string? targetId, bool before) => targetId is null ? AllItems.Count
        : AllIndexOf(targetId) is >= 0 and var index ? index + (before ? 0 : 1) : null;

    Task IMoveList<TItem>.TookAsync(TItem item, int at, bool follow) => ShowMovedRowAsync(item, at, follow);

    // The handle's menu offers each other list of the group, and choosing one moves the row to the end of that list.
    private IReadOnlyList<MoveChoice> MoveTargets(TItem item) => MoveHandle.ListChoices(MovePeers, Labels.RowHandles,
        Localizer, (peer, args) => TransferRowAsync(AllIndexOf(item), peer, peer.MoveItems.Count,
            args.Detail > 0 ? "pointer" : "keyboard", follow: true));

    private Task<MoveCheck> OnRowDragOverListAsync(string id, string listId, string? targetId, bool before) =>
        CanReorder && MovePeer(listId) is { TakesItems: true } peer && peer.SlotOf(targetId, before) is { } to
            ? ItemMover<TItem>.CheckAsync(AllItems, AllIndexOf(id), MoveListId, peer.MoveItems, to, peer.ListId,
                peer.CanMove)
            : Task.FromResult(new MoveCheck(false));

    private Task OnRowDropListAsync(string id, string listId, string? targetId, bool before) =>
        MovePeer(listId) is { } peer && peer.SlotOf(targetId, before) is { } to
            ? TransferRowAsync(AllIndexOf(id), peer, to, "pointer", follow: false) : Task.CompletedTask;

    // The list the row goes to raises the move and draws the row; this grid draws its rows again without it.
    private Task TransferRowAsync(int from, IMoveList<TItem> peer, int to, string input, bool follow) =>
        AnsweredAsync(async () =>
        {
            if (!CanReorder || !await Mover.TransferAsync(() => AllItems, from, MoveListId, peer, peer.CanMove, to,
                follow, LabelOf, Labels.RowHandles.MovedToList))
            {
                return;
            }

            Telemetry.Used(TelemetryName, "move", input);
            await RefreshAsync();
        });
}
