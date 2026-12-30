using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbQueryBuilder</c>, found by its <c>Label</c>. A group is named by its path of group numbers from
/// the outer group, so no numbers is the outer group itself and <c>2, 1</c> is the first group inside the outer
/// group's second group. Each change waits until the app has drawn it, and the add and remove methods and
/// <see cref="NotAsync"/> also wait for the app's <c>ValueChanged</c> to finish. Those throw when their button is
/// disabled or isn't there, as in a read-only query builder.</summary>
public sealed class TbQueryBuilderLocator(ILocator scope, string? label)
{
    private ILocator Root => Scope.ByRole(scope, AriaRole.Group, label).And(scope.Locator("[data-part=query-builder]"));

    /// <summary>The query builder.</summary>
    public ILocator Element => Root;

    /// <summary>The fields of a group's condition with this number, found by their labels, Field, Comparison and
    /// Value: <c>Condition(1).Select("Field").ChooseAsync("Region")</c>.</summary>
    public TrailblazorPage Condition(int number, params int[] group) => new(ConditionOf(number, group));

    /// <summary>Clicks the group's Add condition button and waits for the new condition.</summary>
    public async Task AddConditionAsync(params int[] group)
    {
        var conditions = Conditions(group);
        var count = await conditions.CountAsync();
        await ClickAsync(GroupOf(group), ":scope > [data-part=group-actions] [data-part=add-condition]", "add condition");
        await Assertions.Expect(conditions).ToHaveCountAsync(count + 1);
    }

    /// <summary>Clicks the group's Add group button and waits for the new group.</summary>
    public async Task AddGroupAsync(params int[] group)
    {
        var groups = Groups(group);
        var count = await groups.CountAsync();
        await ClickAsync(GroupOf(group), ":scope > [data-part=group-actions] [data-part=add-group]", "add group");
        await Assertions.Expect(groups).ToHaveCountAsync(count + 1);
    }

    /// <summary>Clicks the remove button of the group's condition with this number and waits for it to go.</summary>
    public async Task RemoveConditionAsync(int number, params int[] group)
    {
        var count = await Conditions(group).CountAsync();
        await ClickAsync(ConditionOf(number, group), "[data-part=remove-condition]", "remove condition");
        await Assertions.Expect(Conditions(group)).ToHaveCountAsync(count - 1);
    }

    /// <summary>Clicks the remove button of the group at this path, which can't be the outer group, and waits for it
    /// to go.</summary>
    public async Task RemoveGroupAsync(params int[] group)
    {
        ArgumentOutOfRangeException.ThrowIfZero(group.Length, nameof(group));
        var siblings = Groups(group[..^1]);
        var count = await siblings.CountAsync();
        await ClickAsync(GroupOf(group), ":scope > [data-part=group-header] [data-part=remove-group]", "remove group");
        await Assertions.Expect(siblings).ToHaveCountAsync(count - 1);
    }

    /// <summary>Picks whether the group matches items that meet all of its conditions or any of them.</summary>
    public async Task JoinAsync(QueryJoin join, params int[] group)
    {
        var select = new TbSelectLocator(scope,
            GroupOf(group).Locator(":scope > [data-part=group-header] [role=combobox]"));
        await select.ChooseAsync((await select.OptionsAsync())[join == QueryJoin.And ? 0 : 1]);
    }

    /// <summary>Presses or releases the group's Not button, which makes the group match the items its conditions
    /// leave out, and waits until it shows as asked. Changes nothing when the button is already as asked.</summary>
    public async Task NotAsync(bool not, params int[] group)
    {
        const string Not = ":scope > [data-part=group-header] [data-part=not]";
        await GroupOf(group).WaitForAsync();
        // A read-only group that doesn't use Not has no button.
        var pressed = GroupOf(group).Locator($"{Not}[aria-pressed=true]");
        if (await pressed.CountAsync() > 0 != not)
        {
            await ClickAsync(GroupOf(group), Not, "Not");
        }

        await Assertions.Expect(pressed).ToHaveCountAsync(not ? 1 : 0);
    }

    // Waits until the app's ValueChanged has finished, which the builder counts.
    private async Task ClickAsync(ILocator owner, string selector, string name)
    {
        await owner.WaitForAsync();
        var button = owner.Locator(selector);
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"There is no {name} button here. A read-only query builder has none, and "
                + "a group at the deepest level has no add group button.");
        }

        // An add button that is off until the fields load gets Playwright's own wait, in the click.
        if (await Root.GetAttributeAsync("aria-disabled") == "true"
            || await button.GetAttributeAsync("data-readonly") is not null)
        {
            throw new InvalidOperationException($"The {name} button is off because the query builder is disabled or "
                + "read-only.");
        }

        await Commit.WaitAsync(Root, async () =>
        {
            await button.ClickAsync();
            return true;
        });
    }

    private ILocator Conditions(int[] group) =>
        GroupOf(group).Locator(":scope > [data-part=conditions] > li > [data-part=condition]");

    private ILocator Groups(int[] group) => GroupOf(group).Locator(":scope > [data-part=groups] > [data-part=group]");

    private ILocator ConditionOf(int number, int[] group) => Conditions(group).Nth(number - 1);

    private ILocator GroupOf(int[] path) => path.Aggregate(Root, (group, number) =>
        group.Locator(":scope > [data-part=groups] > [data-part=group]").Nth(number - 1));
}
