using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbDropZone</c>, found by its <c>Label</c>: the item it holds, and moves of that item to the other lists
/// of its group. An item moves into the zone through its own list's helper, such as a sortable's
/// <c>MoveToListAsync(item, "Trash")</c> or <c>DragToListAsync(item, "Trash")</c>.</summary>
public sealed class TbDropZoneLocator(ILocator scope, string label)
{
    /// <summary>The zone.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Group, label).And(scope.Locator(".tb-drop-zone"));

    private ILocator Trigger =>
        Element.Locator(":scope > [data-part=item] > [data-part=handle] > [aria-haspopup=menu]");

    /// <summary>The name of the item the zone holds, its <c>ItemLabel</c> or else its text, or null while the zone is
    /// empty. Waits for the zone to show.</summary>
    public async Task<string?> ItemAsync() => await Element.EvaluateAsync<string?>("""
        zone => {
            const item = zone.querySelector(':scope > [data-part=item]');
            return item ? item.dataset.text ?? item.querySelector(':scope > .tb-drop-zone__content').innerText
                .replace(/\s+/g, ' ').trim() : null;
        }
        """);

    /// <summary>Moves the item the zone holds to the end of the list labeled <paramref name="list"/> in its group,
    /// through its handle's menu as a user would, and waits for the app's answer. Throws when the zone is empty or
    /// disabled, or no other list in the group has that label.</summary>
    public async Task MoveToListAsync(string list) =>
        await HandleMoves.ChooseListAsync(Element, Trigger, await NameAsync(), list);

    /// <summary>Drags the item the zone holds by its handle into the list labeled <paramref name="list"/> in its
    /// group, as a sortable's <c>DragToListAsync</c> does: onto the first half of the item <paramref name="before"/>,
    /// or past that list's last item when it's null, and waits for the app's answer. Throws when the zone is empty or
    /// disabled, or no other list in its group has that label.</summary>
    public async Task DragToListAsync(string list, string? before = null) => await HandleMoves.DragToListAsync(scope,
        Element, Element, Element, Trigger, await NameAsync(), list, before);

    private async Task<string> NameAsync() => await ItemAsync()
        ?? throw new InvalidOperationException($"The drop zone \"{label}\" holds no item.");
}
