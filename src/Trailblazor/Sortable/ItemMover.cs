using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// Asks whether a move is allowed, has the app make it, and says what happened, for TbSortable and the data grid's rows,
// within a list or to another list of their group, and for a tree view's rows that go to another list. refused hears
// each move the app's CanMove turns down.
internal sealed class ItemMover<TItem>(IAnnouncer announcer, ITbLocalizer localizer, Action? refused = null)
{
    private bool _moving;

    // Where a move key sends the item at index, or null when it would stay where it is.
    public static int? TargetOf(string key, int index, int count)
    {
        var to = key switch
        {
            "ArrowUp" => index - 1,
            "ArrowDown" => index + 1,
            "Home" => 0,
            "End" => count - 1,
            _ => index,
        };
        return to < 0 || to >= count || to == index ? null : to;
    }

    // Where an item dropped before or after the one at target ends up, or null when it would stay where it is.
    public static int? DropIndex(int from, int target, bool before)
    {
        var slot = target + (before ? 0 : 1);
        var to = slot > from ? slot - 1 : slot;
        return from < 0 || target < 0 || to == from ? null : to;
    }

    // A list in a sortable group names itself as both ends of a move within it.
    public Task<MoveCheck> CheckAsync(IReadOnlyList<TItem> items, int from, int to,
        Func<SortableMove<TItem>, Task<MoveCheck>>? canMove, string? list) =>
        CheckAsync(items, from, list, items, to, list, canMove);

    // Whether the item at index from may move to index to of into, as into's canMove decides.
    public static async Task<MoveCheck> CheckAsync(IReadOnlyList<TItem> items, int from, string? fromList,
        IReadOnlyList<TItem> into, int to, string? toList, Func<SortableMove<TItem>, Task<MoveCheck>>? canMove) =>
        !Fits(items, from, into, to) ? new(false) : await AskAsync(items[from], from, fromList, to, toList, canMove);

    // Whether the item at index from may move to spot in another list of the group, as that list decides, unless keeps,
    // the reason the item's own board holds it, refuses it first.
    public static Task<MoveCheck> CheckAsync(IReadOnlyList<TItem> items, int from, string? fromList,
        IMoveList<TItem> to, MoveSpot spot, string? keeps)
    {
        if (!to.TakesItems || from < 0 || from >= items.Count)
        {
            return Task.FromResult(new MoveCheck(false));
        }

        return to switch
        {
            IFlatMoveList<TItem> flat when SlotIn(flat, spot) is { } at =>
                CheckAsync(items, from, fromList, flat.MoveItems, at, flat.ListId, Refusing(keeps) ?? flat.CanMove),
            ITreeMoveList<TItem> tree when tree.MoveTo(items[from], fromList, spot) is { } move =>
                AskTreeAsync(tree, move, keeps),
            IDropZone<TItem> zone =>
                Task.FromResult(keeps is null ? zone.Check(items[from]) : MoveCheck.Refuse(keeps)),
            _ => Task.FromResult(new MoveCheck(false)),
        };
    }

    // A CanMove that refuses every move for the reason given, or null for none.
    private static Func<SortableMove<TItem>, Task<MoveCheck>>? Refusing(string? reason) =>
        reason is null ? null : _ => Task.FromResult(MoveCheck.Refuse(reason));

    // Within a list the item must move and stay among its items; another list also takes it just past its last item.
    private static bool Fits(IReadOnlyList<TItem> items, int from, IReadOnlyList<TItem> into, int to)
    {
        var within = ReferenceEquals(items, into);
        return from >= 0 && from < items.Count && to >= 0 && to <= LastSlot(into, within) && !(within && from == to);
    }

    private static async Task<MoveCheck> AskAsync(TItem item, int from, string? fromList, int to, string? toList,
        Func<SortableMove<TItem>, Task<MoveCheck>>? canMove) =>
        canMove is null ? MoveCheck.Allow
            : await canMove(new(item, from, to) { FromList = fromList, ToList = toList });

    private static Task<MoveCheck> AskTreeAsync(ITreeMoveList<TItem> tree, TreeMove<TItem> move, string? keeps) =>
        keeps is not null ? Task.FromResult(MoveCheck.Refuse(keeps))
            : tree.CanMove?.Invoke(move) ?? Task.FromResult(MoveCheck.Allow);

    public Task<bool> MoveAsync(Func<IReadOnlyList<TItem>> items, int from, int to,
        Func<SortableMove<TItem>, Task<MoveCheck>>? canMove, EventCallback<SortableMove<TItem>> onMove,
        Func<TItem, string> text, string? moved, string? list) =>
        MoveAsync(items, from, list, items, to, list, canMove, onMove, (item, count) => string.Format(
            CultureInfo.CurrentCulture, moved ?? localizer[TbStrings.SortableMoved], text(item), to + 1, count));

    // True when the move was made. items and into read the lists as they are now; the same function for both means the
    // item stays in its list. said builds the announcement from the item and the number of items in the list it went
    // to.
    public Task<bool> MoveAsync(Func<IReadOnlyList<TItem>> items, int from, string? fromList,
        Func<IReadOnlyList<TItem>> into, int to, string? toList, Func<SortableMove<TItem>, Task<MoveCheck>>? canMove,
        EventCallback<SortableMove<TItem>> onMove, Func<TItem, int, string> said)
    {
        var within = items == into;
        IReadOnlyList<TItem> Into() => within ? items() : into();
        return RunAsync(items, from, _ => Fits(items(), from, Into(), to),
            item => AskAsync(item, from, fromList, to, toList, canMove), async item =>
            {
                var count = Into().Count + (within ? 0 : 1);
                await onMove.InvokeAsync(new(item, from, to) { FromList = fromList, ToList = toList });
                return said(item, count);
            });
    }

    // Moves the item at from to spot in another list of the group, as that list's CanMove decides unless keeps, the
    // reason the item's own board holds it, refuses it first; reads out where it went, and has that list draw it. A
    // drop zone counts the move with input. True when the move was made.
    public async Task<bool> TransferAsync(Func<IReadOnlyList<TItem>> items, int from, string? fromList,
        IMoveList<TItem> to, MoveSpot spot, string? keeps, bool follow, Func<TItem, string> text, string? movedToList,
        string input, bool focus = true)
    {
        var before = items();
        if (!to.TakesItems || from < 0 || from >= before.Count)
        {
            return false;
        }

        var item = before[from];
        switch (to)
        {
            case IFlatMoveList<TItem> flat when SlotIn(flat, spot) is { } at:
                if (!await MoveAsync(items, from, fromList, () => flat.MoveItems, at, flat.ListId,
                    Refusing(keeps) ?? flat.CanMove, flat.OnMove, (moved, count) => string.Format(
                        CultureInfo.CurrentCulture, movedToList ?? localizer[TbStrings.SortableMovedToList],
                        text(moved), at + 1, count, flat.MoveLabel)))
                {
                    return false;
                }

                await flat.TookAsync(item, at, follow, focus);
                return true;
            case ITreeMoveList<TItem> tree:
                TreeMove<TItem>? made = null;
                if (!await RunAsync(items, from, candidate => tree.MoveTo(candidate, fromList, spot) is not null,
                    candidate => AskTreeAsync(tree, tree.MoveTo(candidate, fromList, spot)!, keeps), async candidate =>
                    {
                        var said = tree.Said(spot, text(candidate));
                        made = tree.MoveTo(candidate, fromList, spot)!;
                        await tree.OnMove.InvokeAsync(made);
                        return said;
                    }))
                {
                    return false;
                }

                await tree.TookAsync(made!, follow);
                return true;
            case IDropZone<TItem> zone:
                if (!await RunAsync(items, from, _ => true,
                    candidate => Task.FromResult(AskZone(zone, candidate, keeps)), async candidate =>
                    {
                        await zone.OnMove.InvokeAsync(new(candidate, from, 0)
                        {
                            FromList = fromList,
                            ToList = zone.ListId,
                        });
                        return zone.Said(text(candidate));
                    }))
                {
                    return false;
                }

                zone.Took(follow, input);
                return true;
            default:
                return false;
        }
    }

    // A zone counts its own refusals; one by the item's board isn't the zone's.
    private static MoveCheck AskZone(IDropZone<TItem> zone, TItem item, string? keeps)
    {
        if (keeps is not null)
        {
            return MoveCheck.Refuse(keeps);
        }

        var check = zone.Check(item);
        if (!check.Allowed)
        {
            zone.Refused();
        }

        return check;
    }

    // The steps every move takes. A move asked for while another runs, such as a held key's repeats, is dropped, so the
    // app isn't asked again about a list that is about to change. fits says whether the item still has its place, ask
    // returns what the app's CanMove says, and make raises OnMove and returns what is read out.
    private async Task<bool> RunAsync(Func<IReadOnlyList<TItem>> items, int from, Func<TItem, bool> fits,
        Func<TItem, Task<MoveCheck>> ask, Func<TItem, Task<string>> make)
    {
        var before = items();
        if (_moving || from < 0 || from >= before.Count)
        {
            return false;
        }

        _moving = true;
        try
        {
            var item = before[from];
            if (!fits(item))
            {
                return false;
            }

            var check = await ask(item);
            if (!check.Allowed)
            {
                if (check.Reason is { } reason)
                {
                    announcer.Polite(reason);
                }

                refused?.Invoke();
                return false;
            }

            // The app can change or replace either list while CanMove runs, and then the move may no longer fit.
            var now = items();
            if (from >= now.Count || !EqualityComparer<TItem>.Default.Equals(now[from], item) || !fits(item))
            {
                return false;
            }

            announcer.Polite(await make(item));
            return true;
        }
        finally
        {
            _moving = false;
        }
    }

    // A flat list's index for spot: Left and Right give it, and otherwise it's beside the target, which a flat list
    // can't go into.
    private static int? SlotIn(IFlatMoveList<TItem> list, MoveSpot spot) => spot.Slot
        ?? (spot.Position == TreeMovePosition.Inside ? null
            : list.SlotOf(spot.TargetId, spot.Position == TreeMovePosition.Before));

    private static int LastSlot(IReadOnlyList<TItem> into, bool within) => within ? into.Count - 1 : into.Count;
}
