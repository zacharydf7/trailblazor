using System.Globalization;
using Microsoft.JSInterop;

namespace Trailblazor;

// A tree grid's rows move before, after or into other rows, from their handles, as a tree view's rows do.
public partial class TbDataGrid<TItem>
{
    // Before and After follow the items' own order, which sorted rows don't show.
    private bool CanMoveTreeRows => MovesTreeRows && _sorts.Count == 0;

    private bool MovesTreeRows => OnTreeMove.HasDelegate && ChildrenSelector is not null
        && TreeMovePositions != TreeMovePositions.None;

    private bool HasMoveHandles => CanReorder || CanMoveTreeRows;

    // The handle column stays while a sort, filter or grouping turns the handles off, so the columns don't shift.
    private bool HasMoveColumn => MovesItems || MovesTreeRows;

    private bool HandlesMoves => OnMove.HasDelegate || OnTreeMove.HasDelegate;

    // Where rows may move relative to this one.
    private TreeMovePositions TreePositionsAt(TItem row) => TreeRowMovePositions is null ? TreeMovePositions
        : TreeMovePositions & TreeRowMovePositions(row);

    // Stands for the parent of the top rows among the shown siblings.
    private static readonly object TopRows = new();

    private (List<GridLine> Lines, ShownTree Tree)? _shownTree;

    private TreeMenuMoves? _treeMenuMoves;

    // The row whose move menu last opened, and the move keys CanTreeMove refuses there, or null until it answers.
    private sealed record TreeMenuMoves(object Key, IReadOnlySet<string>? Refused);

    // The rows that show, in order, with each row's place among them, the place just past the rows shown under it and
    // its place among its shown siblings. Every row's handle menu reads them as it draws, so they're worked out once
    // for each set of lines; a tree grid's Items aren't paged, so every line is there.
    private sealed record ShownTree(List<TItem> Rows, Dictionary<object, int> At, Dictionary<object, int> End,
        Dictionary<object, List<TItem>> Siblings, Dictionary<object, int> Place);

    private ShownTree ShownTreeRows
    {
        get
        {
            if (_shownTree is { } shown && ReferenceEquals(shown.Lines, _lines))
            {
                return shown.Tree;
            }

            var tree = new ShownTree([], [], [], [], []);
            Stack<(object Key, int Level)> above = [];
            foreach (var line in _lines.Where(line => line.Tree is not null))
            {
                var (key, level) = (KeyOf(line.Item), line.Tree!.Value.Level);
                while (above.TryPeek(out var open) && open.Level >= level)
                {
                    tree.End[above.Pop().Key] = tree.Rows.Count;
                }

                tree.At[key] = tree.Rows.Count;
                tree.Rows.Add(line.Item);
                above.Push((key, level));
                var parent = ParentKeyOf(line.Item) ?? TopRows;
                var siblings = tree.Siblings.TryGetValue(parent, out var found) ? found : tree.Siblings[parent] = [];
                tree.Place[key] = siblings.Count;
                siblings.Add(line.Item);
            }

            foreach (var (key, _) in above)
            {
                tree.End[key] = tree.Rows.Count;
            }

            _shownTree = (_lines, tree);
            return tree;
        }
    }

    private object? ParentKeyOf(TItem item) =>
        _parentOf.TryGetValue(KeyOf(item), out var parent) ? KeyOf(parent) : null;

    // Whether row is item itself or sits somewhere under it.
    private bool IsWithin(TItem row, TItem item)
    {
        var (at, key) = (KeyOf(row), KeyOf(item));
        while (!Equals(at, key))
        {
            if (!_parentOf.TryGetValue(at, out var parent))
            {
                return false;
            }

            at = KeyOf(parent);
        }

        return true;
    }

    // Rows are named by their key's id, since a key pressed before the last move shows would name a stale row.
    private Task OnTreeRowAsync(string id, Func<TItem, Task> handle) =>
        _rows.FindIndex(row => IdOf(row) == id) is >= 0 and var at && CanMoveTreeRows ? handle(_rows[at])
            : Task.CompletedTask;

    private Task<MoveCheck> OnTreeRowDragOverAsync(string id, string targetId, TreeMovePosition position) =>
        _rows.FindIndex(row => IdOf(row) == targetId) is >= 0 and var at
            && _rows.FindIndex(row => IdOf(row) == id) is >= 0 and var from
            ? CheckTreeMoveCoreAsync(_rows[from], _rows[at], position) : Task.FromResult(new MoveCheck(false));

    private async Task<MoveCheck> CheckTreeMoveCoreAsync(TItem item, TItem target, TreeMovePosition position) =>
        (await CheckTreeMoveAsync(item, target, position)).Check;

    private Task OnTreeRowDropAsync(string id, string targetId, TreeMovePosition position) =>
        AnsweredAsync(() => OnTreeRowAsync(id, item => _rows.FindIndex(row => IdOf(row) == targetId) is >= 0 and var at
            ? DropTreeRowAsync(item, _rows[at], position) : Task.CompletedTask));

    private Task OnTreeRowKeyAsync(string id, string key) =>
        AnsweredAsync(() => OnTreeRowAsync(id, item => MoveTreeRowByKeyAsync(item, key, "keyboard")));

    // A move chosen from a row's handle menu names the row's key, whose item is found as it is now.
    private Task MoveTreeRowFromMenuAsync(object key, string moveKey, string input) =>
        AnsweredAsync(() => _treeItems.TryGetValue(key, out var item) && CanMoveTreeRows
            ? MoveTreeRowByKeyAsync(item, moveKey, input) : Task.CompletedTask);

    // Whether the move is allowed, and whether CanTreeMove refused it rather than the grid's own rules.
    private async Task<(MoveCheck Check, bool AppRefused)> CheckTreeMoveAsync(TItem item, TItem target,
        TreeMovePosition position)
    {
        // A place the grid doesn't allow is refused without a reason, as there is nothing the user could change.
        if (!CanMoveTreeRows || !TreePositionsAt(target).Allows(position))
        {
            return (new(false), false);
        }

        if (IsWithin(target, item))
        {
            return (MoveCheck.Refuse(Labels.CantMoveIntoItself ?? Localizer[TbStrings.TreeViewCantMoveIntoItself]),
                false);
        }

        if (CanTreeMove is null)
        {
            return (MoveCheck.Allow, false);
        }

        var check = await CanTreeMove(new([item], target, position));
        return (check, !check.Allowed);
    }

    private async Task DropTreeRowAsync(TItem item, TItem target, TreeMovePosition position)
    {
        var (check, appRefused) = await CheckTreeMoveAsync(item, target, position);
        if (check.Allowed)
        {
            await ApplyTreeMoveAsync(item, target, position, "pointer");
        }
        else
        {
            RefuseTreeMove(check.Reason, appRefused);
        }
    }

    // A move key tries each place its targets offer, nearest first, and the nearest refusal is read out when none
    // takes the row.
    private async Task MoveTreeRowByKeyAsync(TItem item, string key, string input)
    {
        string? refusal = null;
        var appRefused = false;
        foreach (var (target, position) in TreeKeyTargets(item, key))
        {
            var (check, byApp) = await CheckTreeMoveAsync(item, target, position);
            if (check.Allowed)
            {
                await ApplyTreeMoveAsync(item, target, position, input);
                return;
            }

            refusal ??= check.Reason;
            appRefused |= byApp;
        }

        RefuseTreeMove(refusal, appRefused);
    }

    private void RefuseTreeMove(string? reason, bool appRefused)
    {
        if (appRefused)
        {
            Telemetry.Used(TelemetryName, "refuse");
        }

        if (reason is not null)
        {
            Announcer.Polite(reason);
        }
    }

    // A move key sends the row before or after its neighbor, into the row above as its last child, or after its
    // parent. A grid whose rows only go into others files a row into the nearest showing row that takes it (Up, Down)
    // or into its parent's parent (Left), so the keys reach what a drag can.
    // The targets come one at a time, nearest first, so a handle's menu reads only the first as it draws, and its
    // check as it opens reads them until one is allowed.
    private IEnumerable<(TItem Target, TreeMovePosition Position)> TreeKeyTargets(TItem item, string key)
    {
        var shown = ShownTreeRows;
        var (own, parent) = (KeyOf(item), ParentKeyOf(item));
        if (TreeMovePositions == TreeMovePositions.Inside && key != "Indent")
        {
            if (key == "Outdent")
            {
                if (parent is not null && _parentOf.TryGetValue(parent, out var grandparent)
                    && TreePositionsAt(grandparent).Allows(TreeMovePosition.Inside))
                {
                    yield return (grandparent, TreeMovePosition.Inside);
                }
            }
            else if (shown.At.TryGetValue(own, out var at))
            {
                // Down passes over the rows shown under the row, which follow it.
                var (from, to, step) = key == "MoveUp" ? (at - 1, -1, -1) : (shown.End[own], shown.Rows.Count, 1);
                for (var index = from; index != to; index += step)
                {
                    if (!Equals(KeyOf(shown.Rows[index]), parent)
                        && TreePositionsAt(shown.Rows[index]).Allows(TreeMovePosition.Inside))
                    {
                        yield return (shown.Rows[index], TreeMovePosition.Inside);
                    }
                }
            }

            yield break;
        }

        // Above a row is also below the one before it, so a place that TreeRowMovePositions leaves out on the first
        // row may still be reached from the second.
        List<(TItem Target, TreeMovePosition Position)> places = key switch
        {
            "MoveUp" => [.. Beside(item, -1, TreeMovePosition.Before), .. Beside(item, -2, TreeMovePosition.After)],
            "MoveDown" => [.. Beside(item, 1, TreeMovePosition.After), .. Beside(item, 2, TreeMovePosition.Before)],
            "Indent" => [.. Beside(item, -1, TreeMovePosition.Inside)],
            _ => _parentOf.TryGetValue(own, out var above)
                ? [(above, TreeMovePosition.After), .. Beside(above, 1, TreeMovePosition.Before)] : [],
        };
        foreach (var place in places.Where(place => TreeMovePositions.Allows(places[0].Position)
            && TreePositionsAt(place.Target).Allows(place.Position)).Take(1))
        {
            yield return place;
        }

        // The shown sibling `by` steps from `from`, if there is one, paired with `position`.
        IEnumerable<(TItem, TreeMovePosition)> Beside(TItem from, int by, TreeMovePosition position) =>
            shown.Place.TryGetValue(KeyOf(from), out var place)
                && shown.Siblings[ParentKeyOf(from) ?? TopRows] is var siblings
                && place + by >= 0 && place + by < siblings.Count ? [(siblings[place + by], position)] : [];
    }

    // The app moves the item; the grid opens a row it went into, draws the rows again and says what moved. A key
    // press keeps focus on the moved row's handle.
    private async Task ApplyTreeMoveAsync(TItem item, TItem target, TreeMovePosition position, string input)
    {
        var said = position switch
        {
            TreeMovePosition.Before => Labels.MovedBefore ?? Localizer[TbStrings.TreeViewMovedBefore],
            TreeMovePosition.After => Labels.MovedAfter ?? Localizer[TbStrings.TreeViewMovedAfter],
            _ => Labels.MovedInside ?? Localizer[TbStrings.TreeViewMovedInside],
        };
        var (moved, onto) = (LabelOf(item), LabelOf(target));
        Telemetry.Used(TelemetryName, "move", input);
        await OnTreeMove.InvokeAsync(new([item], target, position));
        var targetKey = KeyOf(target);
        if (position == TreeMovePosition.Inside)
        {
            _closedWhileFiltered.Remove(targetKey);
            if (_openParents.TryAdd(targetKey, target))
            {
                await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
            }
        }

        await RefreshAsync();
        Announcer.Polite(string.Format(CultureInfo.CurrentCulture, said, moved, onto));
        if (input != "keyboard")
        {
            return;
        }

        var id = IdOf(item);
        if (Virtualize && _handle is not null && _rows.FindIndex(row => IdOf(row) == id) is >= 0 and var at)
        {
            await _handle.InvokeVoidAsync("scrollToRow", id, at);
        }

        if (_reorder is not null)
        {
            await _reorder.InvokeVoidAsync("focusHandle", id);
        }
    }

    // The handle's menu offers the moves the keys make, each only where TreeMovePositions allows its place, and turns
    // off one with nowhere to go, or one CanTreeMove refuses. It's read as the menu draws, so it follows the rows as
    // they are when it opens.
    private IEnumerable<MoveChoice> TreeMoveChoices(object key)
    {
        if (!_treeItems.TryGetValue(key, out var item))
        {
            yield break;
        }

        var inside = TreeMovePositions == TreeMovePositions.Inside;
        foreach (var (moveKey, step, position, text) in TreeMenuSteps)
        {
            if (inside || TreeMovePositions.Allows(position))
            {
                var refused = _treeMenuMoves is { } asked && Equals(asked.Key, key)
                    && asked.Refused?.Contains(moveKey) == true;
                yield return new(text, refused || !TreeKeyTargets(item, moveKey).Any(),
                    args => MoveTreeRowFromMenuAsync(key, moveKey, args.Detail > 0 ? "pointer" : "keyboard"))
                {
                    Step = step,
                };
            }
        }
    }

    // As the menu opens, CanTreeMove is asked about each move's places, and the moves it refuses everywhere turn off
    // when the menu draws again once this returns. The answers are dropped as the menu closes, so the next opening
    // starts afresh, and an opening that's closed or replaced stops asking, since an app's CanTreeMove may not allow
    // overlapping calls.
    private async Task CheckTreeMenuMovesAsync(object key, bool open)
    {
        if (!open || CanTreeMove is null || !_treeItems.TryGetValue(key, out var item))
        {
            if (Equals(_treeMenuMoves?.Key, key))
            {
                _treeMenuMoves = null;
            }

            return;
        }

        var asked = new TreeMenuMoves(key, null);
        _treeMenuMoves = asked;
        var refused = new HashSet<string>();
        foreach (var (moveKey, _, _, _) in TreeMenuSteps)
        {
            var allowed = false;
            foreach (var (target, position) in TreeKeyTargets(item, moveKey))
            {
                var check = (await CheckTreeMoveAsync(item, target, position)).Check;
                if (!ReferenceEquals(_treeMenuMoves, asked))
                {
                    return;
                }

                if (check.Allowed)
                {
                    allowed = true;
                    break;
                }
            }

            if (!allowed)
            {
                refused.Add(moveKey);
            }
        }

        _treeMenuMoves = asked with { Refused = refused };
    }

    // Each menu item, by the move key it stands for, its data-move, the place it goes and its text.
    private IEnumerable<(string Key, string Step, TreeMovePosition Position, string Text)> TreeMenuSteps =>
    [
        ("MoveUp", "up", TreeMovePosition.Before, Labels.RowHandles.MoveUp ?? Localizer[TbStrings.SortableMoveUp]),
        ("MoveDown", "down", TreeMovePosition.After,
            Labels.RowHandles.MoveDown ?? Localizer[TbStrings.SortableMoveDown]),
        ("Indent", "in", TreeMovePosition.Inside, Labels.MoveIn ?? Localizer[TbStrings.TreeViewMoveIn]),
        ("Outdent", "out", TreeMovePosition.After, Labels.MoveOut ?? Localizer[TbStrings.TreeViewMoveOut]),
    ];
}
