using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbSortable</c>, found by its label. Its items are named by the list's <c>ItemLabel</c>, or by their
/// text when it has none.</summary>
public sealed class TbSortableLocator(ILocator scope, string? name)
{
    private ILocator List => Scope.ByRole(scope, AriaRole.List, name).And(scope.Locator("[data-sortable]"));

    /// <summary>The sortable, around its list.</summary>
    public ILocator Element => Scope.Closest(List, "tb-sortable");

    private ILocator Items => List.Locator(":scope > [data-part=item]");

    // An item's name, read in the page: the list's ItemLabel, or its text with whitespace collapsed when the list has
    // none. The Kanban locator names cards so too.
    internal const string NameOfItem = "item => item.dataset.text "
        + "?? item.querySelector(':scope > .tb-sortable__content').innerText.replace(/\\s+/g, ' ').trim()";

    /// <summary>The items' names, in the order they show.</summary>
    public async Task<IReadOnlyList<string>> ItemsAsync()
    {
        await Lookup.InPageAsync(List);
        return await Items.EvaluateAllAsync<string[]>($"items => items.map({NameOfItem})");
    }

    /// <summary>Whether the user can move the item named <paramref name="item"/>. False when the list's
    /// <c>ItemMovable</c> returns false for it, or the list is disabled.</summary>
    public Task<bool> IsMovableAsync(string item) => CanMoveAsync(Item(item), item);

    internal static async Task<bool> CanMoveAsync(ILocator item, string name)
    {
        await Lookup.PartAsync(item, $"No item is named \"{name}\".");
        var handle = item.Locator(HandleButton);
        return await handle.CountAsync() > 0 && await handle.IsEnabledAsync();
    }

    /// <summary>Moves the item named <paramref name="item"/> to <paramref name="index"/>, through its handle's menu as
    /// a user would: Move to start or Move to end for the first or last place, else Move up or Move down a place at a
    /// time, so <c>CanMove</c> and <c>OnMove</c> see each step. Waits for each step's answer, and a step the app
    /// doesn't make ends the move. Throws when the list is disabled, the item can't move,
    /// <paramref name="index"/> is past its last item, or the menu has a step turned off, as it is for a move
    /// <c>CanMove</c> refuses; the steps made before it are kept.</summary>
    public async Task MoveAsync(string item, int index) => await HandleMoves.MoveAsync(List,
        await HandleAsync(Item(item), item), () => PlaceAsync(item), CountAsync, index, item);

    // A list that draws only the items near the view, as a virtualized board's column does, gives each item its place
    // among them all.
    private Task<int> CountAsync() => List.EvaluateAsync<int>("list => {"
        + " const items = list.querySelectorAll(':scope > [data-part=item]');"
        + " return items[0]?.hasAttribute('aria-setsize') ? Number(items[0].getAttribute('aria-setsize'))"
        + " : items.length; }");

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the top half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes first in reading order, to move it
    /// just before that item, and waits for the app's answer.</summary>
    public Task DragBeforeAsync(string item, string target) => DragAsync(item, target, before: true);

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the bottom half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes last in reading order, to move it
    /// just after that item, and waits for the app's answer.</summary>
    public Task DragAfterAsync(string item, string target) => DragAsync(item, target, before: false);

    /// <summary>Moves the item named <paramref name="item"/> to the end of the list labeled <paramref name="list"/> in
    /// its group, through its handle's menu as a user would, and waits for the app's answer. Throws when either list
    /// is disabled, the item can't move, or no other list in the group has that label.</summary>
    public async Task MoveToListAsync(string item, string list) =>
        await HandleMoves.ChooseListAsync(List, await HandleAsync(Item(item), item), item, list);

    /// <summary>Drags the item named <paramref name="item"/> by its handle into the list labeled
    /// <paramref name="list"/> in its group, a sortable list, or a <c>TbDataGrid</c>, tree view or <c>TbDropZone</c>
    /// with the same <c>MoveGroup</c>, onto the first half of the item <paramref name="before"/> (in a grid, the row
    /// with a cell that reads it; in a tree view, onto the top edge of the row with that text) to land just before it,
    /// or onto the last half of that list's last item (onto the list itself when it's empty, and anywhere on a drop
    /// zone) when <paramref name="before"/> is null, and waits for the app's answer. Throws when either list is
    /// disabled, when the item can't move, when no other list in its group has that label, or when the item
    /// <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string item, string list, string? before = null) =>
        await HandleMoves.DragToListAsync(scope, List.Locator("xpath=.."), List, List,
            await HandleAsync(Item(item), item), item, list, before);

    private async Task DragAsync(string item, string target, bool before) =>
        await HandleMoves.DragAsync(List.Locator("xpath=.."), List,
            await HandleAsync(Item(item), item), Item(target), before, await PlaceAsync(item),
            await PlaceAsync(target), item);

    private ILocator Item(string name) => Named(List, ":scope > [data-part=item]", name);

    // The item named name among those the selector finds in the scope, by NameOfItem's rule.
    internal static ILocator Named(ILocator scope, string items, string name) => scope.Locator(
            $"{items}[data-text=\"{name.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]")
        .Or(scope.Locator($"{items}:not([data-text]) > .tb-sortable__content")
            .Filter(new() { HasTextRegex = Lookup.Whole(name) }).Locator("xpath=parent::*"));

    private const string HandleButton = ":scope > [data-part=handle] > [aria-haspopup=menu]";

    // The button of the item's handle once the item shows, or why it has none.
    internal static async Task<ILocator> HandleAsync(ILocator item, string name)
    {
        await Lookup.PartAsync(item, $"No item is named \"{name}\".");
        var handle = item.Locator(HandleButton);
        return await handle.CountAsync() > 0 ? handle : throw new InvalidOperationException(
            $"\"{name}\" can't move: its list's ItemMovable leaves it out.");
    }

    private Task<int> PlaceAsync(string item) => Item(item).EvaluateAsync<int>(
        "item => item.hasAttribute('aria-posinset') ? Number(item.getAttribute('aria-posinset')) - 1"
        + " : [...item.parentElement.children].filter(child => child.dataset.part === 'item').indexOf(item)");
}

// Moves an item or a grid's row by its handle, through the handle's menu or by a drag. The menu's items are Move up,
// Move down, Move to start and Move to end in that order, so they're found by place whatever the app's labels call
// them. The list or grid counts the moves it has answered, so each waits for its own.
internal static class HandleMoves
{
    public static async Task MoveAsync(ILocator answers, ILocator trigger, Func<Task<int>> place,
        Func<Task<int>> count, int index, string name)
    {
        // A grid whose rows can't move has no count, so finding the row first throws the reason, not an out-of-range
        // index.
        var from = await place();
        var last = await count() - 1;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, last);
        while (from != index)
        {
            var choice = index == 0 ? 2 : index == last ? 3 : index < from ? 0 : 1;
            await ChooseAsync(answers, trigger, name,
                menu => Task.FromResult(menu.Locator("[role=menuitem]").Nth(choice)));
            // Move to start or Move to end lands the item in one step, and a long list may not draw it there, so its
            // place isn't read again.
            if (choice >= 2)
            {
                return;
            }

            var now = await place();
            if (now == from)
            {
                return;
            }

            from = now;
        }
    }

    // Opens the handle's menu, chooses the move to the list labeled label, and waits for the app's answer.
    public static Task ChooseListAsync(ILocator answers, ILocator trigger, string name, string label) =>
        ChooseAsync(answers, trigger, name, async menu =>
        {
            foreach (var choice in await menu.Locator("[role=menuitem][data-list]").AllAsync())
            {
                if (Lookup.Words(await choice.GetAttributeAsync("data-list") ?? "") == label)
                {
                    return choice;
                }
            }

            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\": no other list in its group "
                + "has that label.");
        });

    // Drags the handle, or a tree's row, from the list from into the list labeled label in its group, a sortable list,
    // a grid's body, a tree or a drop zone, before the item or row named before or past the last one, and waits for
    // the app's answer.
    public static async Task DragToListAsync(ILocator scope, ILocator ready, ILocator answers, ILocator from,
        ILocator trigger, string name, string label, string? before)
    {
        // A grid's body is labeled by its table.
        var lists = scope.Locator("[data-part=list][data-sortable], table > tbody:is([data-sortable], [data-group]), "
            + ".tb-tree[data-group], .tb-drop-zone[data-group]");
        var labels = await lists.EvaluateAllAsync<string?[]>("lists => lists.map(list => (" + Lookup.AriaLabel
            + ")(list.localName === 'tbody' ? list.parentElement : list))");
        var found = Enumerable.Range(0, labels.Length).Where(at => labels[at] == label).ToList();
        if (found is not [var index])
        {
            throw new InvalidOperationException($"Expected one sortable list, grid, tree or drop zone labeled "
                + $"\"{label}\", but found {found.Count}.");
        }

        var other = lists.Nth(index);

        // Only another list of the item's group takes it.
        var group = await from.GetAttributeAsync("data-group");
        if (await other.GetAttributeAsync("data-list-id") == await from.GetAttributeAsync("data-list-id")
            || group is null || await other.GetAttributeAsync("data-group") != group)
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", which isn't another list of "
                + "its group.");
        }

        if (await other.EvaluateAsync<bool>("list => list.classList.contains('tb-tree')"))
        {
            await DragToTreeAsync(ready, answers, trigger, other, name, label, before);
            return;
        }

        // A drop zone takes an item dropped anywhere on it.
        if (await other.EvaluateAsync<bool>("list => list.classList.contains('tb-drop-zone')"))
        {
            if (await other.GetAttributeAsync("aria-disabled") == "true" || before is not null)
            {
                throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that drop zone is "
                    + "disabled, or because `before` was given and a drop zone has no items to go before.");
            }

            await DragOntoAsync(ready, answers, trigger, other, 0.5f, alongSource: false, answered: true, name);
            return;
        }

        // A grid's body is marked sortable only while its rows can move, and takes rows only then.
        if (await other.EvaluateAsync<bool>("list => !list.hasAttribute('data-sortable')"
            + " || list.parentElement.classList.contains('tb-sortable--disabled')"))
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that list is disabled, "
                + "or that grid's rows can't move: it needs an OnMove and in-memory Items, and mustn't be sorted, "
                + "filtered or grouped.");
        }

        const string items = ":scope > [data-part=item], :scope > tr[data-part=row]:not([data-new])";
        var named = before is null ? null : TbSortableLocator.Named(other, ":scope > [data-part=item]", before)
            .Or(other.Locator(":scope > tr[data-part=row]:not([data-new])").Filter(new()
            {
                Has = trigger.Page.Locator("td")
                    .Filter(new() { HasTextRegex = new($"^\\s*{Regex.Escape(before)}\\s*$") }),
            }));
        if (named is not null && await named.CountAsync() != 1)
        {
            throw new InvalidOperationException($"\"{label}\" has no item named \"{before}\".");
        }

        var (target, at) = named is not null ? (named, 0.25f)
            : await other.Locator(items).CountAsync() > 0 ? (other.Locator(items).Last, 0.75f) : (other, 0.5f);
        await DragOntoAsync(ready, answers, trigger, target, at, alongSource: false, answered: true, name);
    }

    // Onto the top edge of the tree's row named before, or the bottom edge of its last row shown, where the tree's
    // places send those edges, or onto an empty tree.
    private static async Task DragToTreeAsync(ILocator ready, ILocator answers, ILocator trigger, ILocator tree,
        string name, string label, string? before)
    {
        if (await tree.GetAttributeAsync("aria-disabled") == "true"
            || await tree.GetAttributeAsync("data-move-positions") is null)
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that tree is disabled "
                + "or has no OnMove.");
        }

        var rows = tree.Locator("[role=treeitem][data-key]");
        var named = before is null ? null : tree.Locator($"[role=treeitem][data-key][data-text={Quote(before)}]");
        if (named is not null && await named.CountAsync() != 1)
        {
            throw new InvalidOperationException($"\"{label}\" has no row named \"{before}\".");
        }

        var (target, at) = named is not null ? (named, 0.1f)
            : await rows.CountAsync() > 0 ? (rows.Last, 0.9f) : (tree, 0.5f);
        // A drop where the row allows no place marks nothing and isn't sent to the app.
        await DragOntoAsync(ready, answers, trigger, target, at, alongSource: false, answered: true, name,
            landing: () => tree.EvaluateAsync<bool>("tree => tree.matches('[data-drop], :has([data-drop])')"));
    }

    internal static string Quote(string text) => $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    // Opens the handle's menu, chooses the menu item that pick returns, and waits for the app's answer.
    public static async Task ChooseAsync(ILocator answers, ILocator trigger, string name,
        Func<ILocator, Task<ILocator>> pick)
    {
        await ThrowIfLockedAsync(trigger, name);
        // The menu's id changes as the page turns interactive, so it's read once the trigger is ready.
        await Ready.StartedAsync(trigger);
        var menu = Scope.Document(answers).Locator($"[id='{await trigger.GetAttributeAsync("aria-controls")}']");
        var step = (await (await pick(menu)).TextContentAsync())!.Trim();
        await Commit.WaitAsync(answers, async () =>
        {
            await new TbMenuLocator(trigger.Locator("xpath=.."), trigger).ChooseAsync(step);
            return true;
        });
    }

    // The item lands before the one under the pointer over its top half, else after it; a drop that leaves it where it
    // is isn't sent to the app, so there's no answer to wait for.
    public static Task DragAsync(ILocator ready, ILocator answers, ILocator trigger, ILocator target, bool before,
        int from, int onto, string name)
    {
        var slot = onto + (before ? 0 : 1);
        return DragOntoAsync(ready, answers, trigger, target, before ? 0.25f : 0.75f, alongSource: true,
            answered: slot != from && slot != from + 1, name);
    }

    // Drags the handle onto the target, at the fraction at of the target's height, in the handle's column when
    // alongSource or else the target's, and waits for the app's answer when answered and landing, read just before the
    // release, says it lands. In a sortable list with Row, at
    // runs along the target's width in reading order instead, and with Wrap the drop is in the target's column.
    public static async Task DragOntoAsync(ILocator ready, ILocator answers, ILocator trigger, ILocator target,
        float at, bool alongSource, bool answered, string name, Func<Task<bool>>? landing = null)
    {
        await ThrowIfLockedAsync(trigger, name);
        await Ready.MarkedAsync(ready);
        await Commit.WaitAsync(answers, async () =>
        {
            await target.EvaluateAsync("target => target.scrollIntoView({ block: 'center' })");
            await trigger.ScrollIntoViewIfNeededAsync();
            // Within a list the pointer drops in the handle's column, since a grid's row can be wider than the view.
            // The page's script finds the drop target under the pointer, so the handle and the target must each be
            // what's there: not out of view, clipped by a scroll box or under a sticky header. The check runs in the
            // element's own frame, whose coordinates can differ from the page coordinates the mouse uses.
            var start = (await trigger.BoundingBoxAsync())!;
            const string middle =
                "element => element.getBoundingClientRect().left + element.getBoundingClientRect().width / 2";
            // A fraction that runs along a row in reading order is measured from the right in right-to-left text.
            var layout = await target.EvaluateAsync<string>("""
                target => {
                    const list = target.matches('[data-sortable]') ? target : target.parentElement;
                    return list?.hasAttribute('data-row') ? (getComputedStyle(list).direction === 'rtl' ? 'rtl' : 'row')
                        : list?.hasAttribute('data-wrap') ? 'wrap' : 'column';
                }
                """);
            var sideways = layout is "row" or "rtl";
            var along = layout == "rtl" ? 1 - at : at;
            alongSource &= layout == "column";
            var x = await trigger.EvaluateAsync<double>(middle);
            var dropX = alongSource ? x : await target.EvaluateAsync<double>(middle);
            const string underPointer = """
                (element, [x, at, sideways]) => {
                    const box = element.getBoundingClientRect();
                    return element.contains(sideways ? document.elementFromPoint(box.left + box.width * at,
                        box.top + box.height / 2) : document.elementFromPoint(x, box.top + box.height * at));
                }
                """;
            if (!await trigger.EvaluateAsync<bool>(underPointer, new object[] { x, 0.5, false }) || !await target
                .EvaluateAsync<bool>(underPointer, new object[] { dropX, (double)along, sideways }))
            {
                throw new InvalidOperationException($"\"{name}\" can't be dragged there: its handle or its target is "
                    + "out of view or covered. Move it with MoveAsync, or MoveRowAsync for a grid's row.");
            }

            return await PointerDrag.DragAsync(trigger.Page, start, async () => (await target.BoundingBoxAsync())!,
                along, alongSource, landing, sideways) && answered;
        });
    }

    private static async Task ThrowIfLockedAsync(ILocator trigger, string name)
    {
        if (await trigger.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException($"\"{name}\" can't move on a static page; render it on an interactive "
                + "page.");
        }

        if (await trigger.IsDisabledAsync())
        {
            throw new InvalidOperationException($"\"{name}\" can't move, because its list is disabled.");
        }
    }
}
