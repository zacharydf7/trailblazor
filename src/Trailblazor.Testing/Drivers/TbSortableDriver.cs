using System.Globalization;
using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSortable</c>, found by its label. Its items are named by the list's <c>ItemLabel</c>, or by their
/// text when it has none. Its drags reach the list's script by that label, so they need one no other sortable list or
/// grid shares.</summary>
public sealed class TbSortableDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbSortableDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The sortable, around its list.</summary>
    public IElement Element => _find().Closest(".tb-sortable")!;

    /// <summary>The items' names, in the order they show.</summary>
    public IReadOnlyList<string> Items => [.. ItemElements().Select(NameOf)];

    /// <summary>Whether the user can move the item named <paramref name="item"/>. False when the list's
    /// <c>ItemMovable</c> returns false for it, or the list is disabled.</summary>
    public bool IsMovable(string item) => CanMove(Item(item));

    internal static bool CanMove(IElement item) =>
        FindHandle(item) is { } handle && !HandleMenu.IsLocked(HandleMenu.Trigger(handle));

    /// <summary>Moves the item named <paramref name="item"/> to <paramref name="index"/>, through its handle's menu as
    /// a user would: Move to start or Move to end for the first or last place, else Move up or Move down a place at a
    /// time, so <c>CanMove</c> and <c>OnMove</c> see each step, and a step the app doesn't make ends the move. Throws
    /// when the list is disabled, the item can't move, <paramref name="index"/> is past its last
    /// item, or the menu has a step turned off, as it is for a move <c>CanMove</c> refuses; the steps made before it
    /// are kept.</summary>
    public async Task MoveAsync(string item, int index) => await HandleMenu.MoveAsync(_scripts,
        () => HandleOf(Item(item), item), () => PlaceOf(Item(item)), Count(), index, item);

    // A list that draws only the items near the view, as a virtualized board's column does, gives each item its place
    // among them all.
    private int PlaceOf(IElement item) => item.GetAttribute("aria-posinset") is { } place
        ? int.Parse(place, CultureInfo.InvariantCulture) - 1 : ItemElements().IndexOf(item);

    private int Count() => ItemElements().FirstOrDefault()?.GetAttribute("aria-setsize") is { } count
        ? int.Parse(count, CultureInfo.InvariantCulture) : ItemElements().Count;

    /// <summary>Moves the item named <paramref name="item"/> to the end of the list labeled <paramref name="list"/> in
    /// its group, through its handle's menu as a user would. Throws when either list is disabled, the item can't
    /// move, or no other list in the group has that label.</summary>
    public async Task MoveToListAsync(string item, string list)
    {
        var trigger = await TbMenuDriver.DrawnAsync(() => Handle(Item(item), item));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"\"{item}\" can't move to \"{list}\": no other list in its group "
                + "has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the top half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes first in reading order, to move it
    /// just before that item, reporting the drag and the drop as the list's script would.</summary>
    public async Task DragBeforeAsync(string item, string target) => await DragAsync(item, target, before: true);

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the bottom half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes last in reading order, to move it
    /// just after that item, reporting the drag and the drop as the list's script would.</summary>
    public async Task DragAfterAsync(string item, string target) => await DragAsync(item, target, before: false);

    /// <summary>Drags the item named <paramref name="item"/> by its handle into the list labeled
    /// <paramref name="list"/> in its group, a sortable list, or a <c>TbDataGrid</c>, tree view or <c>TbDropZone</c>
    /// with the same <c>MoveGroup</c>, onto the first half of the item <paramref name="before"/> (in a grid, the row
    /// with a cell that reads it; in a tree view, onto the top edge of the row with that text) to land just before it,
    /// or onto the last half of that list's last item (onto the list itself when it's empty, and anywhere on a drop
    /// zone) when <paramref name="before"/> is null, reporting the drag and the drop as the lists' script would. Throws
    /// when either list is disabled, when the item can't move, when no other list in its group has that label, or when
    /// the item <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string item, string list, string? before = null)
    {
        var source = Item(item);
        Handle(source, item);
        await GroupLists.DragAsync(_scripts, _findAll, _find(), source, item, list, before);
    }

    private Task DragAsync(string item, string target, bool before)
    {
        var (source, onto) = (Item(item), Item(target));
        Handle(source, item);
        return Drag.DropAsync(_scripts, _find().GetAttribute("aria-label"), source, onto, before);
    }

    // Finds the button of the item's handle, and throws when its list is disabled or the item can't move.
    private static IElement Handle(IElement item, string name) => HandleMenu.TriggerOf(HandleOf(item, name), name);

    private static IElement HandleOf(IElement item, string name) => FindHandle(item)
        ?? throw new InvalidOperationException($"\"{name}\" can't move: its list's ItemMovable leaves it out.");

    private static IElement? FindHandle(IElement item) =>
        item.Children.FirstOrDefault(child => child.GetAttribute("data-part") == "handle");

    private List<IElement> ItemElements() =>
        [.. _find().Children.Where(child => child.GetAttribute("data-part") == "item")];

    // An item's name: the list's ItemLabel, or its text when the list has none. The Kanban driver names cards so too.
    internal static string NameOf(IElement item) => item.GetAttribute("data-text") ?? Notices.Collapsed(
        item.Children.First(child => child.ClassList.Contains("tb-sortable__content")).TextContent);

    private IElement Item(string name)
    {
        var items = ItemElements().Where(item => NameOf(item) == name).ToList();
        return items.Count == 1 ? items[0]
            : throw new InvalidOperationException($"Expected one item named \"{name}\", found {items.Count}.");
    }
}
