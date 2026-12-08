using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

public class ReferenceKeyTests : BunitContext
{
    public sealed record Rule
    {
        public string Name { get; set; } = "";
    }

    [Fact]
    public void Of_ShouldGiveEachObjectItsOwnKey_WhenTheirValuesAreEqual()
    {
        var (first, second) = (new Rule(), new Rule());

        Assert.Equal(first, second);
        Assert.NotEqual(ReferenceKey.Of(first), ReferenceKey.Of(second));
    }

    [Fact]
    public void Of_ShouldGiveTheSameKeyAndHash_WhenTheObjectsValuesChange()
    {
        var rule = new Rule();
        var before = ReferenceKey.Of(rule);
        var hash = before.GetHashCode();

        rule.Name = "Block spam";

        Assert.Equal(before, ReferenceKey.Of(rule));
        Assert.Equal(hash, ReferenceKey.Of(rule).GetHashCode());
    }

    [Fact]
    public void KeySelector_ShouldKeepEachRowsKey_WhenTheRowsValuesChange()
    {
        this.AddTrailblazor();
        Rule[] rules = [new(), new()];
        var cut = Render<TbDataGrid<Rule>>(parameters => parameters.Add(grid => grid.Items, rules)
            .Add(grid => grid.AriaLabel, "Rules").Add(grid => grid.KeySelector, ReferenceKey.Of));
        string?[] Keys() => [.. cut.FindAll("tr[data-part=row]").Select(row => row.GetAttribute("data-key"))];
        var before = Keys();

        rules[0].Name = "Block spam";
        cut.Render(parameters => parameters.Add(grid => grid.Items, rules.ToArray()));

        Assert.Equal(2, before.Distinct().Count());
        Assert.Equal(before, Keys());
    }

    [Fact]
    public void KeySelector_ShouldGiveATreesItemsTheirKeys_WhenItIsGivenOf()
    {
        this.AddTrailblazor();
        Rule[] rules = [new(), new()];

        var tree = Render<TbTreeView<Rule, ReferenceKey>>(parameters => parameters.Add(view => view.Items, rules)
            .Add(view => view.AriaLabel, "Rules").Add(view => view.ItemText, rule => rule.Name)
            .Add(view => view.KeySelector, ReferenceKey.Of));

        Assert.Equal(2, tree.FindAll("[role=treeitem]").Count);
    }
}
