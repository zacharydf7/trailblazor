using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c>, found by its label, or by its <c>AriaLabel</c>
/// when it has no label. Its items are named by their text, or by their <c>AriaLabel</c> when they show only an icon.
/// </summary>
public sealed class TbToggleGroupDriver
{
    private readonly Func<IElement> _find;

    internal TbToggleGroupDriver(Func<IElement> find) => _find = find;

    /// <summary>The group.</summary>
    public IElement Element => _find();

    /// <summary>The pressed items' names, in order.</summary>
    public IReadOnlyList<string> Pressed => [.. Items().Where(item => item.GetAttribute("aria-pressed") == "true")
        .Select(Choices.NameOf)];

    /// <summary>Whether the item with this name is disabled. The items of a <c>ReadOnly</c> group aren't. Throws for a
    /// name the group doesn't have.</summary>
    public bool IsDisabled(string item) => Choices.IsDisabled(Item(item));

    /// <summary>The <c>DisabledReason</c> the item with this name shows and is described by, or null when it shows
    /// none. Throws for a name the group doesn't have.</summary>
    public string? DisabledReason(string item) => Choices.ReasonOf(Item(item));

    /// <summary>Presses the items with these names that aren't pressed yet, as clicking them does. Give a
    /// <c>TbToggleGroup</c> just one, since it keeps one item pressed. A disabled item, or any item of a
    /// <c>ReadOnly</c> group, throws, and so does a group on a static page.</summary>
    public async Task ChooseAsync(params string[] items) => await SetAsync(items, pressed: true);

    /// <summary>Releases the pressed items with these names by pressing them again, which a <c>TbMultiToggleGroup</c>
    /// or a <c>Clearable</c> <c>TbToggleGroup</c> allows, and throws as <see cref="ChooseAsync"/> does.</summary>
    public async Task UnchooseAsync(params string[] items) => await SetAsync(items, pressed: false);

    private async Task SetAsync(string[] names, bool pressed)
    {
        ArgumentOutOfRangeException.ThrowIfZero(names.Length, nameof(names));
        var group = _find();
        if (group.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("A toggle group on a static page can't be pressed; render it on an "
                + "interactive page.");
        }

        if (pressed && names.Length > 1 && !group.HasAttribute("data-multiple"))
        {
            throw new ArgumentException("A TbToggleGroup has one item pressed at a time, so choose just one.",
                nameof(names));
        }

        if (!pressed && !group.HasAttribute("data-clearable"))
        {
            throw new InvalidOperationException("This TbToggleGroup can't release its pressed item; make it Clearable "
                + "to allow that.");
        }

        foreach (var name in names)
        {
            var item = Item(name);
            if (item.HasAttribute("data-readonly"))
            {
                throw new InvalidOperationException("This toggle group is read-only, so its choices can't be changed.");
            }

            if (Choices.IsDisabled(item))
            {
                throw new InvalidOperationException($"\"{name}\" is disabled.");
            }

            if ((item.GetAttribute("aria-pressed") == "true") != pressed)
            {
                await item.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    private IElement Item(string name) => Items().Where(each => Choices.NameOf(each) == name).ToList() is [var found]
        ? found : throw new InvalidOperationException($"The toggle group has no item named \"{name}\".");

    private IEnumerable<IElement> Items() => _find().QuerySelectorAll("[data-part=item]");
}
