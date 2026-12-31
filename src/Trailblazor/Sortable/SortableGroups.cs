using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// The sortable lists, data grids, tree views and drop zones on a page that share a group, so an item can move from one
// to another. Each has a ListId, the MoveListId a component in a group must have. Lists are offered in their handles'
// menus in the order a board gives with Own, such as a Kanban's columns, or else in the order they first joined, and
// the others redraw when one joins or leaves, so their menus stay current. A board owns some lists of the group, which
// it sizes and counts, and gives them again before they draw, since the group forgets them once its last list leaves.
internal sealed class SortableGroups
{
    private readonly Dictionary<string, List<ISortableGroupMember>> _groups = [];
    private readonly Dictionary<string, List<string>> _places = [];
    private readonly Dictionary<string, Dictionary<string, ISortableBoard>> _boards = [];

    // The board's lists, in its order, so one that joins later, such as a Kanban column that opens, takes its place
    // among them. The group's other lists keep their places before or after the board's.
    public void Own(string group, ISortableBoard board, IReadOnlyList<string> listIds)
    {
        var places = _places.GetValueOrDefault(group) ?? [];
        var first = places.FindIndex(listIds.Contains);
        List<string> others = [.. places.Where(id => !listIds.Contains(id))];
        others.InsertRange(first < 0 ? others.Count : first, listIds);
        _places[group] = others;

        Disown(group, board);
        if (!_boards.TryGetValue(group, out var owned))
        {
            _boards[group] = owned = [];
        }

        foreach (var id in listIds)
        {
            owned[id] = board;
        }
    }

    public void Disown(string? group, ISortableBoard board)
    {
        if (group is not null && _boards.TryGetValue(group, out var owned))
        {
            foreach (var id in owned.Where(pair => pair.Value == board).Select(pair => pair.Key).ToList())
            {
                owned.Remove(id);
            }
        }
    }

    // The list ids the group's other boards own, which their lists take as they join.
    public IEnumerable<string> OwnedByOthers(string group, ISortableBoard board) =>
        _boards.TryGetValue(group, out var owned)
            ? owned.Where(pair => pair.Value != board).Select(pair => pair.Key) : [];

    // The board that owns the list, or null for a list of its own.
    public ISortableBoard? BoardOf(string? group, string? listId) =>
        group is not null && listId is not null && _boards.TryGetValue(group, out var owned)
            ? owned.GetValueOrDefault(listId) : null;

    public void Join(string group, ISortableGroupMember list)
    {
        if (!_groups.TryGetValue(group, out var lists))
        {
            _groups[group] = lists = [];
        }

        if (lists.Contains(list))
        {
            return;
        }

        if (!_places.TryGetValue(group, out var places))
        {
            _places[group] = places = [];
        }

        if (!places.Contains(list.ListId!))
        {
            places.Add(list.ListId!);
        }

        var place = Place(places, list);
        var before = lists.FindIndex(other => Place(places, other) > place);
        lists.Insert(before < 0 ? lists.Count : before, list);
        Changed(lists, list);
    }

    private static int Place(List<string> places, ISortableGroupMember list) => places.IndexOf(list.ListId!);

    // Moves the list from the group it joined last to group, which may be null for none, and returns group. Throws the
    // exception shared gives when another list of group has the list's ListId.
    public string? Rejoin(string? joined, string? group, ISortableGroupMember list, Func<Exception> shared)
    {
        if (group is not null && Lists<ISortableGroupMember>(group)
            .Any(other => other != list && other.ListId == list.ListId))
        {
            throw shared();
        }

        if (group != joined)
        {
            Leave(joined, list);
            if (group is not null)
            {
                Join(group, list);
            }
        }

        return group;
    }

    public void Leave(string? group, ISortableGroupMember list)
    {
        if (group is null || !_groups.TryGetValue(group, out var lists) || !lists.Remove(list))
        {
            return;
        }

        if (lists.Count == 0)
        {
            _groups.Remove(group);
            _places.Remove(group);
            _boards.Remove(group);
        }

        Changed(lists, list);
    }

    // The lists of the group whose items are of this type; a list of another type can't take them.
    public IEnumerable<T> Lists<T>(string group) => _groups.TryGetValue(group, out var lists) ? lists.OfType<T>() : [];

    // The other lists of the group that take the list's items, whichever component each is.
    public IEnumerable<IMoveList<TItem>> Peers<TItem>(string? group, IMoveList<TItem> list) =>
        group is null ? [] : Lists<IMoveList<TItem>>(group).Where(other => other != list);

    private static void Changed(List<ISortableGroupMember> lists, ISortableGroupMember except)
    {
        foreach (var other in lists.Where(other => other != except).ToList())
        {
            other.GroupChanged();
        }
    }
}

internal interface ISortableGroupMember
{
    string? ListId { get; }

    void GroupChanged();
}

// A board whose lists are among its group's, such as a Kanban's columns.
internal interface ISortableBoard
{
    // Every item's height in its lists, in pixels, so each draws only the items near the view; null draws them all.
    float? ItemSize { get; }

    // The ids of the items in all its lists.
    KeyIds Ids { get; }

    // Hears each move the user makes from one of its lists, and each refusal of one.
    void Used(string action, string? input);

    // Why the board keeps an item in fromList rather than let it go to toList, a list outside the board, or null when
    // it lets the item go; a move between its own lists is checked by the list it goes to.
    string? Keeps(string fromList, string? toList);

    // What an item that leaves its list fromList for toList, a list outside the board, breaks, read out after the move.
    IReadOnlyList<string> Breaks(string fromList, string? toList);
}

// A list of a group whose items are TItems: a TbSortable, a data grid's rows, a tree view's rows or a drop zone. An
// item moves to another list through that list: its CanMove is asked, its OnMove raised, and it draws the item once the
// app has moved it.
internal interface IMoveList<TItem> : ISortableGroupMember
{
    // Its name in the other lists' menus and in what is read out after a move to it.
    string MoveLabel { get; }

    // False while it takes no items, as when it's disabled or a grid is sorted.
    bool TakesItems { get; }
}

// A list whose items are in one row, as a TbSortable's and a data grid's are, so a SortableMove's To is an index there.
internal interface IFlatMoveList<TItem> : IMoveList<TItem>
{
    IReadOnlyList<TItem> MoveItems { get; }

    Func<SortableMove<TItem>, Task<MoveCheck>>? CanMove { get; }

    EventCallback<SortableMove<TItem>> OnMove { get; }

    // Where an item dropped before or after the item with this id lands, or at the end with no id; null when there's
    // no such item.
    int? SlotOf(string? targetId, bool before);

    // Draws the item that moved in at index at. With follow it's drawn even out of view, and its handle gets focus,
    // unless focus is false: the script that sent the key gives it that.
    Task TookAsync(TItem item, int at, bool follow, bool focus);

    // The id under which the list draws an item that moved in at index at.
    string IdAt(int at, TItem item);
}

// A tree view, where an item from another list goes before, after or into one of its rows, as a TreeMove says.
internal interface ITreeMoveList<TItem> : IMoveList<TItem>
{
    Func<TreeMove<TItem>, Task<MoveCheck>>? CanMove { get; }

    EventCallback<TreeMove<TItem>> OnMove { get; }

    // The move that puts item, from the list fromList, at spot, or null when spot isn't a place in this tree.
    TreeMove<TItem>? MoveTo(TItem item, string? fromList, MoveSpot spot);

    // What is read out once the item, named by text, has moved to spot. It's asked before the app moves the item.
    string Said(MoveSpot spot, string text);

    // Builds the rows again once the app has made the move, and with follow gives the moved item's row focus.
    Task TookAsync(TreeMove<TItem> move, bool follow);
}

// A TbDropZone, which takes one item at a time wherever it's dropped on it, as its Accepts allows; its SortableMove's To
// is always 0.
internal interface IDropZone<TItem> : IMoveList<TItem>
{
    MoveCheck Check(TItem item);

    EventCallback<SortableMove<TItem>> OnMove { get; }

    // What is read out once the item, named by text, has moved into the zone.
    string Said(string text);

    // Counts a refusal by Accepts.
    void Refused();

    // Counts the move, made with input, and with follow gives the zone focus once it draws the item.
    void Took(bool follow, string input);
}

// Where an item from another list of the group goes: before, after or, in a tree, into the item TargetId names, or with
// no TargetId at the list's end. Left and Right name a flat list's Slot, an index there, instead.
internal readonly record struct MoveSpot(string? TargetId, TreeMovePosition Position, int? Slot = null)
{
    public static MoveSpot End => new(null, TreeMovePosition.After);

    public static MoveSpot AtSlot(int slot) => new(null, TreeMovePosition.Before, slot);
}
