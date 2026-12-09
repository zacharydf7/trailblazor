using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDropZone</c>, found by its <c>Label</c>: the item it holds, and moves of that item to the other lists
/// of its group. An item moves into the zone through its own list's helper, such as a sortable's
/// <c>MoveToListAsync(item, "Trash")</c> or <c>DragToListAsync(item, "Trash")</c>.</summary>
public sealed class TbDropZoneDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDropZoneDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The zone.</summary>
    public IElement Element => _find();

    /// <summary>The name of the item the zone holds, its <c>ItemLabel</c> or else its text, or null while the zone is
    /// empty.</summary>
    public string? Item => HeldItem() is { } item ? NameOf(item) : null;

    /// <summary>Moves the item the zone holds to the end of the list labeled <paramref name="list"/> in its group,
    /// through its handle's menu as a user would. Throws when the zone is empty or disabled, or no other list in the
    /// group has that label.</summary>
    public async Task MoveToListAsync(string list)
    {
        var (_, name) = Held();
        var trigger = await TbMenuDriver.DrawnAsync(() => HandleMenu.TriggerOf(Handle(Held().Item), name));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"\"{name}\" can't move to \"{list}\": no other list in its group "
                + "has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the item the zone holds by its handle into the list labeled <paramref name="list"/> in its
    /// group, as a sortable's <c>DragToListAsync</c> does: onto the first half of the item <paramref name="before"/>,
    /// or past that list's last item when it's null, reporting the drag and the drop as the zone's script would.
    /// Throws when the zone is empty or disabled, or no other list in its group has that label.</summary>
    public async Task DragToListAsync(string list, string? before = null)
    {
        var (item, name) = Held();
        HandleMenu.TriggerOf(Handle(item), name);
        await GroupLists.DragAsync(_scripts, _findAll, _find(), item, name, list, before);
    }

    private IElement? HeldItem() => _find().Children.FirstOrDefault(child => child.GetAttribute("data-part") == "item");

    private (IElement Item, string Name) Held() => HeldItem() is { } item ? (item, NameOf(item))
        : throw new InvalidOperationException($"The drop zone \"{_find().GetAttribute("aria-label")}\" holds no item.");

    private static IElement Handle(IElement item) =>
        item.Children.First(child => child.GetAttribute("data-part") == "handle");

    private static string NameOf(IElement item) => item.GetAttribute("data-text") ?? Notices.Collapsed(
        item.Children.First(child => child.ClassList.Contains("tb-drop-zone__content")).TextContent);
}
