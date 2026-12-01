using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// The sortable lists and data grids on a page that share a group, so an item can move from one to another. Each has a
// ListId, which TbSortable requires in a group, as the grid does its MoveListId. Lists are offered in their handles'
// menus in the order a board gives with Order, such as a Kanban's columns, or else in the order they first joined, and
// the others redraw when one joins or leaves, so their menus stay current. The board gives the order, the item size
// and what hears its lists' refusals again before its lists draw, since all three are forgotten once the last list
// leaves.
internal sealed class SortableGroups
{
    private readonly Dictionary<string, List<ISortableGroupMember>> _groups = [];
    private readonly Dictionary<string, List<string>> _places = [];
    private readonly Dictionary<string, float> _itemSizes = [];
    private readonly Dictionary<string, Action> _refusals = [];

    // A list that joins later, such as a Kanban column that opens, then takes its place among the others.
    public void Order(string group, IEnumerable<string> listIds) => _places[group] = [.. listIds];

    // A board whose lists may be long, such as a Kanban with Virtualize, gives every item one height, in pixels, so
    // each list draws only the items near the view; null draws them all.
    public void SizeItems(string group, float? itemSize)
    {
        if (itemSize is { } size)
        {
            _itemSizes[group] = size;
        }
        else
        {
            _itemSizes.Remove(group);
        }
    }

    public float? ItemSize(string group) => _itemSizes.TryGetValue(group, out var size) ? size : null;

    // A board counts the moves the user asks for that its lists refuse, such as one that would break a limit.
    public void HearRefusals(string group, Action refused) => _refusals[group] = refused;

    public void Refused(string group) => _refusals.GetValueOrDefault(group)?.Invoke();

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
            _itemSizes.Remove(group);
            _refusals.Remove(group);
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

// A list of a group whose items are TItems, as a TbSortable or a data grid's rows are. An item moves to another list
// through that list: its CanMove is asked, its OnMove raised, and it draws the item once the app has moved it.
internal interface IMoveList<TItem> : ISortableGroupMember
{
    // Its name in the other lists' menus and in what is read out after a move to it.
    string MoveLabel { get; }

    // False while it takes no items, as when it's disabled or a grid is sorted.
    bool TakesItems { get; }

    IReadOnlyList<TItem> MoveItems { get; }

    Func<SortableMove<TItem>, Task<MoveCheck>>? CanMove { get; }

    EventCallback<SortableMove<TItem>> OnMove { get; }

    // Where an item dropped before or after the item with this id lands, or at the end with no id; null when there's
    // no such item.
    int? SlotOf(string? targetId, bool before);

    // Draws the item that moved in at index at, and with follow gives its handle focus.
    Task TookAsync(TItem item, int at, bool follow);
}
