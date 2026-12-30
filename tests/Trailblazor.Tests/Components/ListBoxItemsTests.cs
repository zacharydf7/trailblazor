using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class ListBoxItemsTests : BunitContext
{
    private static readonly Trail[] Trails =
        [new(1, "Ridge loop", "Hard"), new(2, "Lake shore", "Easy"), new(3, "Cedar flats", "Easy")];

    public ListBoxItemsTests() => this.AddTrailblazor();

    [Fact]
    public async Task Choose_ShouldTakeTheItem_WhenItsOptionIsChosen()
    {
        Trail? chosen = null;
        var cut = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ValueChanged, (Trail trail) => chosen = trail));

        await cut.Tb().ListBox("Trail").ChooseAsync("Lake shore");

        Assert.Equal(Trails[1], chosen);
        Assert.Equal(["Ridge loop", "Lake shore", "Cedar flats"], cut.Tb().ListBox("Trail").Options);
        Assert.Equal(["Lake shore"], cut.Tb().ListBox("Trail").Selected);
    }

    [Fact]
    public async Task Choose_ShouldAddEachItem_WhenAMultipleListBoxsItemsAreChosen()
    {
        IReadOnlyList<Trail> chosen = [];
        var cut = Render<TbMultiListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trails")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ValueChanged, (IReadOnlyList<Trail> trails) => chosen = trails));

        await cut.Tb().ListBox("Trails").ChooseAsync("Cedar flats", "Ridge loop");

        Assert.Equal([Trails[2], Trails[0]], chosen);
        Assert.Equal(["Ridge loop", "Cedar flats"], cut.Tb().ListBox("Trails").Selected);
        Assert.Equal(3, cut.FindAll("[role=option] > .tb-select__box").Count);
    }

    [Fact]
    public async Task Choose_ShouldRefuseTheItem_WhenItemDisabledSaysItCantBeChosen()
    {
        var cut = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ItemDisabled, trail => trail.Id == 1));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().ListBox("Trail").ChooseAsync("Ridge loop"));
        await cut.FindAll("[role=option]")[0].ClickAsync(new());

        Assert.True(cut.Tb().ListBox("Trail").Option("Ridge loop").Disabled);
        Assert.Null(cut.Instance.Value);
    }

    [Fact]
    public void Render_ShouldPutEachItemsKeywordsOnItsOptionForTheFilter_WhenGivenItemKeywords()
    {
        var one = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemKeywords, trail => [trail.Level, "Path"]));
        var several = Render<TbMultiListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trails")
            .Add(list => list.Items, Trails).Add(list => list.ItemKeywords, trail => [trail.Level, "Path"]));

        Assert.All([one.FindAll("[role=option]"), several.FindAll("[role=option]")], options => Assert.Equal(
            ["Hard\nPath", "Easy\nPath", "Easy\nPath"], options.Select(option => option.GetAttribute("data-keywords"))));
    }

    [Fact]
    public void Render_ShouldListEachGroupUnderItsName_WhenGivenItemGroup()
    {
        var cut = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ItemGroup, trail => trail.Level));

        var list = cut.Tb().ListBox("Trail");
        Assert.Equal(("Hard", "Easy", "Easy"),
            (list.Option("Ridge loop").Group, list.Option("Lake shore").Group, list.Option("Cedar flats").Group));
        Assert.Equal(["Hard", "Easy"], cut.FindAll("[data-part=group-label]").Select(label => label.TextContent));
    }

    [Fact]
    public void Render_ShouldShowTheTemplateAndNameTheOptionByItsText_WhenGivenItemTemplate()
    {
        var cut = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ItemTemplate, trail => builder => builder.AddMarkupContent(0,
                $"<strong>{trail.Name}</strong> <small>{trail.Level}</small>")));

        var option = cut.FindAll("[role=option]")[0];
        Assert.Equal("Ridge loop", option.GetAttribute("aria-label"));
        Assert.Equal("Hard", option.QuerySelector("small")!.TextContent);
    }

    [Fact]
    public void Render_ShouldListTheItemsAfterTheOptionChildren_WhenGivenBoth()
    {
        var cut = Render<TbListBox<string>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, ["Lake shore", "Cedar flats"])
            .AddChildContent<TbOption<string>>(option => option.Add(item => item.Value, "Any trail")));

        Assert.Equal(["Any trail", "Lake shore", "Cedar flats"], cut.Tb().ListBox("Trail").Options);
        Assert.Empty(cut.FindAll("[data-part=status]"));
    }

    [Fact]
    public void Render_ShouldListTheItemsAddedToTheList_WhenRenderedAgain()
    {
        List<string> trails = ["Lake shore"];
        var cut = Render<TbListBox<string>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, trails));

        trails.Add("Cedar flats");
        cut.Render();

        Assert.Equal(["Lake shore", "Cedar flats"], cut.Tb().ListBox("Trail").Options);
    }

    [Fact]
    public void Render_ShouldSayTheListIsEmpty_WhenItsItemsBecomeEmpty()
    {
        var cut = Render<TbListBox<string>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, ["Lake shore"]));

        cut.Render(parameters => parameters.Add(list => list.Items, []));

        Assert.Empty(cut.Tb().ListBox("Trail").Options);
        Assert.Single(cut.FindAll("[role=listbox] [data-part=status]"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemDisabledReason_ShouldDescribeTheOptionItCantChoose_WhenTheItemIsDisabled(bool multiple)
    {
        var changes = 0;
        IRenderedComponent<IComponent> cut = multiple
            ? Render<TbMultiListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
                .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
                .Add(list => list.ItemDisabled, trail => trail.Id == 2).Add(list => list.ItemDisabledReason, _ => "Flooded.")
                .Add(list => list.ItemAttributes, trail => new Dictionary<string, object> { ["id"] = $"trail-{trail.Id}" })
                .Add(list => list.ValueChanged, (IReadOnlyList<Trail> _) => changes++))
            : Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
                .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
                .Add(list => list.ItemDisabled, trail => trail.Id == 2).Add(list => list.ItemDisabledReason, _ => "Flooded.")
                .Add(list => list.ItemAttributes, trail => new Dictionary<string, object> { ["id"] = $"trail-{trail.Id}" })
                .Add(list => list.ValueChanged, (Trail _) => changes++));

        await cut.Find("#trail-2").ClickAsync(new());

        Assert.Equal(0, changes);
        Assert.Equal("Flooded.", cut.Tb().ListBox("Trail").Option("Lake shore").DisabledReason);
        Assert.Equal("trail-2-reason", cut.Find("#trail-2").GetAttribute("aria-describedby"));
        Assert.Single(cut.FindAll("[data-part=reason]"));
    }

    [Fact]
    public void Render_ShouldMakeNativeOptionsInTheirGroups_WhenRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbListBox<Trail>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.Items, Trails).Add(list => list.ItemText, trail => trail.Name)
            .Add(list => list.ItemGroup, trail => trail.Level).Add(list => list.ItemDisabled, trail => trail.Id == 3)
            .Add(list => list.ItemDisabledReason, _ => "flooded").Add(list => list.Value, Trails[1]));

        Assert.Equal(["Hard", "Easy"], cut.FindAll("select > optgroup").Select(group => group.GetAttribute("label")));
        var options = cut.FindAll("optgroup > option");
        Assert.Equal(["Ridge loop", "Lake shore", "Cedar flats (flooded)"], options.Select(option => option.TextContent));
        Assert.Equal((false, true, false), (options[0].HasAttribute("selected"), options[1].HasAttribute("selected"),
            options[1].HasAttribute("disabled")));
        Assert.True(options[2].HasAttribute("disabled"));
    }

    private sealed record Trail(int Id, string Name, string Level)
    {
        public override string ToString() => Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
