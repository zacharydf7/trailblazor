using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbQueryBuilder</c>, found by its <c>Label</c>. A group is named by its path of group numbers from
/// the outer group, so no numbers is the outer group itself and <c>2, 1</c> is the first group inside the outer
/// group's second group. A method that clicks a button throws when the button is disabled or isn't there, as in a
/// read-only query builder.</summary>
public sealed class TbQueryBuilderDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbQueryBuilderDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The query builder.</summary>
    public IElement Element => _find();

    /// <summary>The fields of a group's condition with this number, found by their labels, Field, Comparison and
    /// Value: <c>Condition(1).Select("Field").ChooseAsync("Region")</c>.</summary>
    public TrailblazorMarkup Condition(int number, params int[] group) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => ConditionOf(number, group));

    /// <summary>Clicks the group's Add condition button, which adds a condition on the first field.</summary>
    public async Task AddConditionAsync(params int[] group) =>
        await Click(GroupOf(group), "group-actions", "add-condition");

    /// <summary>Clicks the group's Add group button, which adds a group with one condition inside it. Throws when the
    /// group is at the deepest level.</summary>
    public async Task AddGroupAsync(params int[] group) => await Click(GroupOf(group), "group-actions", "add-group");

    /// <summary>Clicks the remove button of the group's condition with this number.</summary>
    public async Task RemoveConditionAsync(int number, params int[] group) =>
        await Click(ConditionOf(number, group).QuerySelector("[data-part=remove-condition]"), "remove condition");

    /// <summary>Clicks the remove button of the group at this path, which can't be the outer group.</summary>
    public async Task RemoveGroupAsync(params int[] group)
    {
        ArgumentOutOfRangeException.ThrowIfZero(group.Length, nameof(group));
        await Click(GroupOf(group), "group-header", "remove-group");
    }

    /// <summary>Picks whether the group matches items that meet all of its conditions or any of them.</summary>
    public async Task JoinAsync(QueryJoin join, params int[] group)
    {
        var select = new TbSelectDriver(() => GroupOf(group).QuerySelector(":scope > [data-part=group-header] "
            + "[role=combobox]")!, _findAll, _scripts);
        await select.ChooseAsync(select.Options[join == QueryJoin.And ? 0 : 1]);
    }

    /// <summary>Presses or releases the group's Not button, which makes the group match the items its conditions
    /// leave out. Changes nothing when the button is already as asked.</summary>
    public async Task NotAsync(bool not, params int[] group)
    {
        // A read-only group that doesn't use Not has no button.
        var button = GroupOf(group).QuerySelector(":scope > [data-part=group-header] [data-part=not]");
        if ((button?.GetAttribute("aria-pressed") == "true") != not)
        {
            await Click(button, "Not");
        }
    }

    private static Task Click(IElement group, string part, string button) =>
        Click(group.QuerySelector($":scope > [data-part={part}] [data-part={button}]"), button.Replace('-', ' '));

    private static Task Click(IElement? button, string name) =>
        button is null ? throw new InvalidOperationException($"There is no {name} button here. A read-only query builder "
            + "has none, and a group at the deepest level has no add group button.")
        : Choices.IsDisabled(button) ? throw new InvalidOperationException($"The {name} button is off because the query "
            + "builder is disabled or read-only, or its Fields is empty.")
        : button.ClickAsync(new MouseEventArgs());

    private IElement ConditionOf(int number, int[] group) =>
        GroupOf(group).QuerySelectorAll(":scope > [data-part=conditions] > li > [data-part=condition]")
            .ElementAtOrDefault(number - 1) ?? throw new InvalidOperationException(
                $"The query builder's group has no condition {number}.");

    private IElement GroupOf(int[] path)
    {
        var group = _find();
        foreach (var number in path)
        {
            group = group.QuerySelectorAll(":scope > [data-part=groups] > [data-part=group]").ElementAtOrDefault(number - 1)
                ?? throw new InvalidOperationException($"The query builder has no group {string.Join(", ", path)}.");
        }

        return group;
    }
}
