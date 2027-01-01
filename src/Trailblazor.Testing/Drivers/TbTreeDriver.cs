using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTreeView</c>, found by its accessible name or its element, with the same helper names as the
/// Playwright locator. Rows are found by their path of texts from a root, such as <c>("Docs", "Guide")</c>, or from a
/// branch's row.</summary>
public sealed class TbTreeDriver
{
    private readonly Func<IElement> _find;
    private readonly string[] _branch;
    // Null for a tree select's tree, whose rows can't be renamed or moved to another list.
    private readonly ScriptCalls? _scripts;
    // Finds the other lists of the tree's MoveGroup.
    private readonly Func<string, IReadOnlyList<IElement>>? _findAll;

    internal TbTreeDriver(Func<IElement> find, ScriptCalls? scripts = null,
        Func<string, IReadOnlyList<IElement>>? findAll = null) : this(find, [], scripts, findAll) { }

    /// <summary>The tree.</summary>
    public IElement Element => _find();

    private TbTreeDriver(Func<IElement> find, string[] branch, ScriptCalls? scripts,
        Func<string, IReadOnlyList<IElement>>? findAll) =>
        (_find, _branch, _scripts, _findAll) = (find, branch, scripts, findAll);

    /// <summary>The texts of the rows that show, in order, as the app gives them, spaces included: the texts a path
    /// matches. In a branch, only the rows inside it count.</summary>
    public IReadOnlyList<string> Texts => [.. Shown().Select(row => row.GetAttribute("data-text") ?? "")];

    /// <summary>The rows inside the row at this path, as a driver whose paths start there, such as
    /// <c>Branch("Docs").SelectAsync("Guide")</c>. Its steps open the branch's row as they open the rows above.
    /// </summary>
    public TbTreeDriver Branch(params string[] path) => new(_find, [.. _branch, .. path], _scripts, _findAll);

    /// <summary>The row with this text at any depth, which must be showing. It throws when no row or several rows show
    /// the text; <see cref="Item"/> tells them apart by their path.</summary>
    public IElement Row(string text)
    {
        List<IElement> rows = [.. Shown().Where(row => row.GetAttribute("data-text") == text)];
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException(rows.Count == 0
            ? $"No row shows {text}." : $"{rows.Count} rows show {text}, so find it by its path with Item.");
    }

    /// <summary>The row at this path, which must be showing. When several rows match, it is the first.</summary>
    public IElement Item(params string[] path) => At([.. _branch, .. path]);

    /// <summary>Every row at this path, for rows that share their text. Their parents must be open.</summary>
    public IReadOnlyList<IElement> Items(params string[] path) => Find([.. _branch, .. path]);

    /// <summary>Whether the user can drag the row at this path.</summary>
    public bool IsMovable(params string[] path) => Item(path).HasAttribute("data-draggable");

    private async Task SetCheckedAsync(string[] path, string wanted)
    {
        await ExpandAsync(path[..^1]);
        // A partly checked row checks everything it can under it first, so unchecking it can take a second click.
        var clicks = wanted == "false" && Item(path).GetAttribute("aria-checked") == "mixed" ? 2 : 1;
        for (; clicks > 0 && Item(path).GetAttribute("aria-checked") != wanted; clicks--)
        {
            await (Item(path).QuerySelector("[data-part=check]")
                ?? throw new InvalidOperationException($"The row at {string.Join(" > ", path)} has no box to check."))
                .ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        if (Item(path).GetAttribute("aria-checked") != wanted)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", path)} can't be checked or "
                + "unchecked.");
        }
    }

    private IElement At(string[] path) => Find(path).FirstOrDefault()
        ?? throw new InvalidOperationException($"No row shows at {string.Join(" > ", path)}.");

    private List<IElement> Find(string[] path)
    {
        var rows = OwnRows();
        List<IElement> found = [];
        Walk(0, 0);
        return found;

        // Each name is looked for after its parent row and before the next row at the parent's level.
        void Walk(int start, int depth)
        {
            for (var index = start; index < rows.Count; index++)
            {
                var level = int.Parse(rows[index].GetAttribute("aria-level")!, CultureInfo.InvariantCulture);
                if (level <= depth)
                {
                    break;
                }

                if (level == depth + 1 && rows[index].GetAttribute("data-text") == path[depth])
                {
                    if (depth == path.Length - 1)
                    {
                        found.Add(rows[index]);
                    }
                    else
                    {
                        Walk(index + 1, depth + 1);
                    }
                }
            }
        }
    }

    /// <summary>Opens each row along the path, as clicking its toggle does.</summary>
    public async Task ExpandAsync(params string[] path)
    {
        string[] full = [.. _branch, .. path];
        for (var depth = 1; depth <= full.Length; depth++)
        {
            var row = At(full[..depth]);
            if (row.GetAttribute("aria-expanded") == "false")
            {
                await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    /// <summary>Closes the row at this path, as clicking its toggle does. It must be showing.</summary>
    public async Task CollapseAsync(params string[] path)
    {
        var row = Item(path);
        if (row.GetAttribute("aria-expanded") == "true")
        {
            await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Opens the rows above the one at this path and activates it, as double-clicking it does. That raises
    /// the tree's <c>OnActivate</c>. It also opens or closes a row with children, unless the row is disabled, or can
    /// be selected and the tree has an <c>OnActivate</c>.</summary>
    public async Task ActivateAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        // A double-click starts with two clicks, which can select the row or open one that can't be selected.
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 1 });
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 2 });
        await Item(path).DoubleClickAsync(new MouseEventArgs { Detail = 2 });
    }

    /// <summary>Opens every row, and the rows that appear inside them as they open. In a branch, it opens the branch's
    /// row and the rows inside it. A tree inside a row is a tree of its own, which this leaves closed; open it with its
    /// own helper.</summary>
    public async Task ExpandAllAsync()
    {
        await ExpandAsync();
        while (Shown().FirstOrDefault(row => row.GetAttribute("aria-expanded") == "false") is { } row)
        {
            var key = row.GetAttribute("data-key");
            await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
            // A disabled tree doesn't open, so the same row would be clicked forever.
            if (Shown().Any(again => again.GetAttribute("data-key") == key
                && again.GetAttribute("aria-expanded") == "false"))
            {
                throw new InvalidOperationException($"The row {row.GetAttribute("data-text")} didn't open.");
            }
        }
    }

    /// <summary>Opens the rows above the one at this path and selects it, as clicking it does.</summary>
    public async Task SelectAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Opens the rows above the one at this path and checks it, as clicking its box does, unless it is checked
    /// already. Throws when the row doesn't end up checked, such as when it, or a row under it, is disabled.</summary>
    public async Task CheckAsync(params string[] path) => await SetCheckedAsync(path, "true");

    /// <summary>Opens the rows above the one at this path and unchecks it, as clicking its box does, unless it is
    /// unchecked already. Throws when the row doesn't end up unchecked, such as when it, or a checked row under it, is
    /// disabled.</summary>
    public async Task UncheckAsync(params string[] path) => await SetCheckedAsync(path, "false");

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the top edge of the row at
    /// <paramref name="target"/> does: just before it, or where the tree's <c>MovePositions</c> and
    /// <c>ItemMovePositions</c> send that edge. Both rows must be showing, and the row must be one the tree lets move.
    /// </summary>
    public async Task DragBeforeAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.Before);

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the bottom edge of the row at
    /// <paramref name="target"/> does: just after it, which for an open row means above its first child, or where the
    /// tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send that edge. Both rows must be showing, and the row
    /// must be one the tree lets move.</summary>
    public async Task DragAfterAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.After);

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the middle of the row at
    /// <paramref name="target"/> does: inside it, or where the tree's <c>MovePositions</c> and
    /// <c>ItemMovePositions</c> send the middle. Both rows must be showing, and the row must be one the tree lets move.
    /// </summary>
    public async Task DragIntoAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.Inside);

    /// <summary>Drops the row at <paramref name="row"/> just after the open row at <paramref name="target"/> and every
    /// row inside it, as a drag onto the bottom edge of that branch's last row does with the pointer under the open
    /// row's indent. The tree's <c>MovePositions</c> and <c>ItemMovePositions</c> can send it elsewhere, as they would
    /// that drag. When the row at <paramref name="target"/> is closed, or has no rows showing inside it, this does what
    /// <c>DragAfterAsync</c> does. Both rows must be showing, and the row must be one the tree lets move.</summary>
    public async Task DragAfterBranchAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.After, branch: true);

    /// <summary>Opens the rows above the one at this path and moves it up past its neighbor, choosing Move up from its
    /// move handle's menu as a user would. Throws when the row has no handle, or the menu doesn't offer the move or
    /// has it turned off.</summary>
    public Task MoveUpAsync(params string[] path) => MoveFromMenuAsync(path, "up");

    /// <summary>Opens the rows above the one at this path and moves it down past its neighbor, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveDownAsync(params string[] path) => MoveFromMenuAsync(path, "down");

    /// <summary>Opens the rows above the one at this path and moves it into the row above it, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveInAsync(params string[] path) => MoveFromMenuAsync(path, "in");

    /// <summary>Opens the rows above the one at this path and moves it out of its parent, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveOutAsync(params string[] path) => MoveFromMenuAsync(path, "out");

    /// <summary>Opens the rows above the one at <paramref name="row"/> and renames it as a user would: F2 on the row,
    /// then <paramref name="text"/> typed into its box and Enter, which raises the tree's <c>OnRename</c>. When the app
    /// refuses the name, the box stays open with its message. Throws when the row can't be renamed.</summary>
    public async Task RenameAsync(string[] row, string text)
    {
        await ExpandAsync(row[..^1]);
        var element = Item(row);
        if (!element.HasAttribute("data-renamable") || _scripts is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be renamed: the tree "
                + "needs an OnRename and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemRenamable.");
        }

        var key = element.GetAttribute("data-key")!;
        var tree = _scripts.Tree(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => tree.OnKey(key, "F2", false, false));
        var box = Item(row).QuerySelector("[data-part=rename]")!;
        await box.TriggerEventAsync("oninput", new ChangeEventArgs { Value = text });
        await Item(row).QuerySelector("[data-part=rename]")!.TriggerEventAsync("onkeydown",
            new KeyboardEventArgs { Key = "Enter" });
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and moves it to the end of the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, through its move handle's menu as a user would. Throws when the row has no handle or no other
    /// list in the group has that label.</summary>
    public async Task MoveToListAsync(string[] row, string list)
    {
        await ExpandAsync(row[..^1]);
        await TbMenuDriver.DrawnAsync(() => HandleMenu.Trigger(HandleOf(row)));
        var menu = HandleOf(row);
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't move to \"{list}\": no "
                + "other list in the tree's group has that label.");
        await TbMenuDriver.ClickAsync(HandleMenu.Trigger(menu), choice);
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and drags it into the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it; in a tree, the row that shows it) to land just before it, or onto the last half of that list's last
    /// item (onto the list itself when it's empty) when <paramref name="before"/> is null, reporting the drag and the
    /// drop as the tree's script would. Only the row dragged moves, even when other rows are selected. Throws when
    /// the row can't be dragged, when the other list can't take items, when no other list in the group has that label,
    /// or when the item <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string[] row, string list, string? before = null)
    {
        await ExpandAsync(row[..^1]);
        var source = Item(row);
        if (!source.HasAttribute("data-draggable") || _scripts is null || _findAll is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        await GroupLists.DragAsync(_scripts, _findAll, _find(), source, string.Join(" > ", row), list, before);
    }

    private IElement HandleOf(string[] path) =>
        Item(path).Children.FirstOrDefault(child => child.ClassList.Contains("tb-tree__handle"))
            ?.QuerySelector("[data-part=handle]") ?? throw new InvalidOperationException(
                $"The row at {string.Join(" > ", path)} has no move handle: the tree needs an OnMove and "
                + "ShowMoveHandles and mustn't be disabled, and the row must be enabled, have a value and be allowed by "
                + "ItemMovable.");

    // The menu's items are found by their data-move, whatever the app's labels call them. The menu opens first, as it
    // does for a user, so the moves CanMove refuses turn off. Without a script to close it after an earlier choice, it
    // closes before it opens again.
    private async Task MoveFromMenuAsync(string[] path, string step)
    {
        await ExpandAsync(path[..^1]);
        if (_scripts is not null)
        {
            await TbMenuDriver.ToggleAsync(_scripts, () => HandleMenu.Trigger(HandleOf(path)), false);
            await TbMenuDriver.ToggleAsync(_scripts, () => HandleMenu.Trigger(HandleOf(path)), true);
        }

        var menu = HandleOf(path);
        var choice = menu.QuerySelectorAll("[role=menuitem]").FirstOrDefault(item => item.GetAttribute("data-move")
            == step) ?? throw new InvalidOperationException(
                $"The move handle of {string.Join(" > ", path)} doesn't offer that move, which the tree's MovePositions "
                + "doesn't allow.");
        await TbMenuDriver.ClickAsync(HandleMenu.Trigger(menu), choice);
    }

    // Follows the tree's script: a selected row brings the other selected rows that can move, where a drop on a row's
    // top edge, middle or bottom edge goes depends on the places that row allows, a drop below an open row goes above
    // its first child (or into the row when Before isn't allowed), and a drop on a moving row does nothing. The tree
    // then checks it with CanMove.
    private async Task DragAsync(string[] row, string[] target, TreeMovePosition gesture, bool branch = false)
    {
        var source = Item(row);
        if (!source.HasAttribute("data-draggable"))
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        var rows = OwnRows();
        List<IElement> moved = Selected(source)
            ? [.. rows.Where(other => Selected(other) && other.HasAttribute("data-draggable"))] : [source];
        var onto = Item(target);
        // A drag after a branch ends over its last row, and a drop over a moving row drops nothing.
        if (moved.Contains(onto) || branch && moved.Contains(TreeDrops.BranchEnd(rows, onto)))
        {
            return;
        }

        var places = _find().GetAttribute("data-move-positions");
        if ((branch ? TreeDrops.AfterBranch(rows, onto, places) : TreeDrops.Place(rows, onto, gesture, places)) is
            { } drop && !moved.Contains(drop.Row))
        {
            await _find().TriggerEventAsync("ontbtreedrop", new TreeDropEventArgs
            {
                Rows = [.. moved.Select(other => other.GetAttribute("data-key")!)],
                Target = drop.Row.GetAttribute("data-key")!,
                Position = drop.Position,
            });
        }

        static bool Selected(IElement other) => other.GetAttribute("aria-selected") == "true";
    }

    private static int Level(IElement row) => int.Parse(row.GetAttribute("aria-level")!, CultureInfo.InvariantCulture);

    // This tree's rows, or in a branch the rows after its row that sit deeper than it.
    private List<IElement> Shown()
    {
        var rows = OwnRows();
        if (_branch.Length == 0)
        {
            return rows;
        }

        var branch = At(_branch);
        return [.. rows.SkipWhile(row => row != branch).Skip(1).TakeWhile(row => Level(row) > Level(branch))];
    }

    // Leaves out the rows of a tree nested inside one of this tree's rows.
    private List<IElement> OwnRows()
    {
        var tree = _find();
        return [.. tree.QuerySelectorAll("[role=treeitem][data-key]").Where(row => row.Closest("[role=tree]") == tree)];
    }
}
