using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c>, found by its label, by its <c>AriaLabel</c> when it
/// has no label, or by a locator. Its items are named by their text, or by their <c>AriaLabel</c> when they show
/// only an icon.</summary>
public sealed class TbToggleGroupLocator(ILocator scope, ILocator group)
{
    // A group with a label or helper text sits in a field that takes its id, so the group is also looked for inside
    // the match.
    private ILocator Group => @group.Locator("xpath=descendant-or-self::*[@role='group'][1]")
        .And(scope.Locator(".tb-toggle-group"));

    // The scope and name a helper found the group by, so a name no group has fails after a short wait.
    internal (ILocator Scope, string Name)? FoundBy { get; init; }

    /// <summary>The group.</summary>
    public ILocator Element => Group;

    /// <summary>The pressed items' names, in order, once a theme picker has read the page's theme.</summary>
    public async Task<IReadOnlyList<string>> PressedAsync()
    {
        await FoundAsync();
        await Assertions.Expect(Group).Not.ToHaveAttributeAsync("aria-busy", "true");
        return await Group.EvaluateAsync<string[]>(Choices.PressedNames);
    }

    /// <summary>Whether the item with this name is disabled. The items of a <c>ReadOnly</c> group aren't.</summary>
    public async Task<bool> IsDisabledAsync(string item)
    {
        await FoundAsync();
        return await IsDisabledAsync(Item(item));
    }

    /// <summary>The <c>DisabledReason</c> the item with this name shows and is described by, or null when it shows
    /// none. Throws for a name the group doesn't have.</summary>
    public async Task<string?> DisabledReasonAsync(string item)
    {
        await FoundAsync();
        return await Choices.ReasonOfAsync(Item(item));
    }

    /// <summary>Presses the items with these names that aren't pressed yet, and waits until the app has each. Give a
    /// <c>TbToggleGroup</c> just one, since it keeps one item pressed. A disabled item, or any item of a
    /// <c>ReadOnly</c> group, throws, and so does a statically rendered group.</summary>
    public Task ChooseAsync(params string[] items) => SetAsync(items, pressed: true);

    /// <summary>Releases the pressed items with these names by pressing them again, which a <c>TbMultiToggleGroup</c>
    /// or a <c>Clearable</c> <c>TbToggleGroup</c> allows, and throws and waits as <see cref="ChooseAsync"/> does.
    /// </summary>
    public Task UnchooseAsync(params string[] items) => SetAsync(items, pressed: false);

    private async Task SetAsync(string[] items, bool pressed)
    {
        ArgumentOutOfRangeException.ThrowIfZero(items.Length, nameof(items));
        await FoundAsync();
        if (await Group.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("A toggle group on a static page can't be pressed; render it on an "
                + "interactive page.");
        }

        if (pressed && items.Length > 1 && await Group.GetAttributeAsync("data-multiple") is null)
        {
            throw new ArgumentException("A TbToggleGroup has one item pressed at a time, so choose just one.",
                nameof(items));
        }

        if (!pressed && await Group.GetAttributeAsync("data-clearable") is null)
        {
            throw new InvalidOperationException("This TbToggleGroup can't release its pressed item; make it Clearable "
                + "to allow that.");
        }

        await Ready.MarkedAsync(Group);
        // A theme picker is busy until it has read the page's theme and pressed the matching item.
        await Assertions.Expect(Group).Not.ToHaveAttributeAsync("aria-busy", "true");
        var state = pressed ? "true" : "false";
        foreach (var name in items)
        {
            var item = Item(name);
            if (await item.GetAttributeAsync("data-readonly") is not null)
            {
                throw new InvalidOperationException("This toggle group is read-only, so its choices can't be changed.");
            }

            if (await IsDisabledAsync(item))
            {
                throw new InvalidOperationException($"\"{name}\" is disabled.");
            }

            if (await item.GetAttributeAsync("aria-pressed") != state)
            {
                await Commit.ClickedAsync(item);
                // The pressed state arrives with the next render, so wait for it before reading the next item.
                await Assertions.Expect(item).ToHaveAttributeAsync("aria-pressed", state);
            }
        }
    }

    private ILocator Item(string name) => Group.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static async Task<bool> IsDisabledAsync(ILocator item) =>
        await item.IsDisabledAsync() || await item.GetAttributeAsync("aria-disabled") == "true";

    private Task FoundAsync() => FoundBy is { } found ? Lookup.FoundAsync(Group,
        found.Scope.Locator(Kinds.Find(typeof(TbToggleGroupLocator))!.Selector), "toggle group", found.Name)
        : Task.CompletedTask;
}
