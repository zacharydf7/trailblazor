using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class SelectItemsTests : BunitContext
{
    private static readonly Trail[] Trails = [new(1, "Ridge loop"), new(2, "Lake shore"), new(3, "Cedar flats")];

    // Only a disabled trail has a reason to look up.
    private static readonly Dictionary<int, string> Reasons = new() { [2] = "Flooded." };

    public SelectItemsTests() => this.AddTrailblazor();

    [Fact]
    public async Task Click_ShouldChooseTheItem_WhenItsOptionIsClicked()
    {
        Trail? chosen = null;
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ValueChanged, (Trail trail) => chosen = trail));

        await cut.FindAll("[role=option]")[1].ClickAsync(new());

        Assert.Equal(Trails[1], chosen);
        Assert.Equal(["Ridge loop", "Lake shore", "Cedar flats"],
            cut.FindAll("[role=option]").Select(option => option.GetAttribute("data-text")));
    }

    [Fact]
    public async Task Click_ShouldChooseTheItem_WhenTheOptionWasFoundBeforeTheSelectRenderedAgain()
    {
        Trail? chosen = null;
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ValueChanged, (Trail trail) => chosen = trail));
        var option = cut.FindAll("[role=option]")[1];

        cut.Render();
        await option.ClickAsync(new());

        Assert.Equal(Trails[1], chosen);
    }

    [Fact]
    public async Task Click_ShouldLeaveTheValue_WhenTheItemIsDisabled()
    {
        var chosen = 0;
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 2)
            .Add(select => select.ValueChanged, (Trail _) => chosen++));

        await cut.FindAll("[role=option]")[1].ClickAsync(new());

        Assert.Equal(0, chosen);
        Assert.Equal("true", cut.FindAll("[role=option]")[1].GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task ItemDisabledReason_ShouldDescribeTheOptionWithoutNamingIt_WhenTheItemIsDisabled()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 2)
            .Add(select => select.ItemDisabledReason, trail => Reasons[trail.Id]));
        var select = cut.Tb().Select("Trail");

        await select.OpenAsync();

        Assert.Equal(["Ridge loop", "Lake shore", "Cedar flats"], select.Options);
        Assert.Equal("Flooded.", select.Option("Lake shore").DisabledReason);
        Assert.Null(select.Option("Ridge loop").DisabledReason);
        var reason = Assert.Single(cut.FindAll("[data-part=reason]"));
        Assert.Equal(reason.Id, cut.FindAll("[role=option]")[1].GetAttribute("aria-describedby"));
        Assert.Equal("true", reason.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void ItemDisabledReason_ShouldFollowTheOptionsText_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 2)
            .Add(select => select.ItemDisabledReason, _ => "flooded"));

        Assert.Equal(["Ridge loop", "Lake shore (flooded)", "Cedar flats"],
            cut.FindAll("select > option:not([value=''])").Select(option => option.TextContent));
    }

    [Fact]
    public void ItemAttributes_ShouldJoinTheOptionsOwn_WhenGiven()
    {
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 2)
            .Add(select => select.ItemDisabledReason, _ => "Flooded.")
            .Add(select => select.ItemAttributes, trail => trail.Id != 2 ? null : new Dictionary<string, object>
            {
                ["id"] = "lake", ["class"] = "wet", ["style"] = "order: 2", ["data-hook"] = trail.Id, ["role"] = "button",
                ["aria-describedby"] = "map",
            }));

        var option = cut.Find("#lake");
        Assert.Equal("tb-select__option wet", option.ClassName);
        Assert.Equal(("order: 2", "2", "option", "map lake-reason"), (option.GetAttribute("style"),
            option.GetAttribute("data-hook"), option.GetAttribute("role"), option.GetAttribute("aria-describedby")));
        Assert.Equal("Flooded.", cut.Find("#lake-reason").TextContent);
        Assert.Equal("tb-select__option", cut.FindAll("[role=option]")[0].ClassName);
    }

    [Fact]
    public void Render_ShouldShowTheTemplateAndNameItWithItsText_WhenGivenAnItemTemplate()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemTemplate, trail => builder => builder.AddMarkupContent(0,
                $"<strong>{trail.Name}</strong> ({trail.Id})"))
            .Add(select => select.Value, Trails[2]));

        var option = cut.FindAll("[role=option]")[2];
        Assert.Equal("Cedar flats", option.GetAttribute("aria-label"));
        Assert.Equal("Cedar flats", option.QuerySelector("strong")!.TextContent);
        Assert.Contains("Cedar flats", cut.Find("[role=combobox]").TextContent);
    }

    [Fact]
    public async Task SelectAll_ShouldChooseEveryEnabledItem_WhenTheMultiSelectHasItems()
    {
        IReadOnlyList<Trail> chosen = [];
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 3).Add(select => select.SelectAll, true)
            .Add(select => select.ValueChanged, (IReadOnlyList<Trail> trails) => chosen = trails));

        await cut.Find("[data-part=select-all]").ClickAsync(new());

        Assert.Equal(Trails[..2], chosen);
    }

    [Fact]
    public void Render_ShouldListTheItemsAsNativeOptions_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.Value, Trails[1]));

        Assert.Equal(["Ridge loop", "Lake shore", "Cedar flats"],
            cut.FindAll("option:not([value=''])").Select(option => option.TextContent));
        Assert.True(cut.FindAll("option")[^2].HasAttribute("selected"));
    }

    [Fact]
    public async Task RemoveChip_ShouldTakeOutTheItem_WhenItsChipIsRemoved()
    {
        IReadOnlyList<Trail> chosen = [Trails[0], Trails[1]];
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.Chips, true).Add(select => select.Value, chosen)
            .Add(select => select.ValueChanged, (IReadOnlyList<Trail> trails) => chosen = trails));
        var chips = cut.FindAll("[data-part=chip]");
        Assert.Equal(["Ridge loop", "Lake shore"], chips.Select(chip => chip.TextContent.Trim()));
        var toggle = ((DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"].Single().Arguments[2]!)
            .Value;

        await cut.InvokeAsync(() => toggle.OnRemoveChip(chips[0].GetAttribute("data-option")!, "Ridge loop"));

        Assert.Equal([Trails[1]], chosen);
    }

    [Fact]
    public void Render_ShouldShowItemsAddedToTheList_WhenItIsFilledInPlace()
    {
        var trails = new List<Trail>();
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, trails).Add(select => select.ItemText, trail => trail.Name));

        trails.AddRange(Trails);
        cut.Render();

        Assert.Equal(3, cut.FindAll("[role=option]").Count);
    }

    [Fact]
    public void Render_ShouldVirtualizeTheOptions_WhenThereAreMoreThanAHundredItems()
    {
        var cut = RenderLong(count: 150, value: null);

        var listbox = cut.Find("[role=listbox]");
        Assert.Equal("150", listbox.GetAttribute("data-count"));
        var option = cut.Find("[role=option][data-index='3']");
        Assert.Equal(("Trail 4", "4", "150"), (option.GetAttribute("data-text"), option.GetAttribute("aria-posinset"),
            option.GetAttribute("aria-setsize")));
        Assert.False(RenderLong(count: 100, value: null).Find("[role=listbox]").HasAttribute("data-count"));
    }

    [Fact]
    public void Render_ShouldGiveTheChosenOptionsPlace_WhenTheListIsVirtualized()
    {
        var cut = RenderLong(count: 150, value: 120);

        Assert.Equal("119", cut.Find("[role=listbox]").GetAttribute("data-chosen"));
    }

    [Fact]
    public async Task Filter_ShouldShowOnlyMatchingItems_WhenTheVirtualizedListIsFiltered()
    {
        var cut = RenderLong(count: 150, value: null);

        await cut.InvokeAsync(() => Toggle().OnFilter("TRAIL 14"));

        Assert.Equal("11", cut.Find("[role=listbox]").GetAttribute("data-count"));
        Assert.All(cut.FindAll("[role=option][data-index]"),
            option => Assert.StartsWith("Trail 14", option.GetAttribute("data-text")));
        await cut.InvokeAsync(() => Toggle().OnFilter(""));
        Assert.Equal("150", cut.Find("[role=listbox]").GetAttribute("data-count"));
    }

    [Fact]
    public async Task SearchAsync_ShouldNarrowTheOptionsAsTheBrowserDoes_WhenTheSelectIsFilterable()
    {
        Trail? chosen = null;
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Filterable, true)
            .Add(select => select.Items, [new(1, "Éagle peak"), new(2, "Pine hollow"), new(3, "EAGLE rock")])
            .Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ValueChanged, (Trail trail) => chosen = trail));
        var select = cut.Tb().Select("Trail");

        await select.SearchAsync(" eagle ");
        var shown = select.Options;
        await Assert.ThrowsAsync<InvalidOperationException>(() => select.ChooseAsync("Pine hollow"));
        await select.ChooseAsync("EAGLE rock");

        Assert.Equal(["Éagle peak", "EAGLE rock"], shown);
        Assert.Equal(3, chosen?.Id);
        Assert.Equal(["Éagle peak", "Pine hollow", "EAGLE rock"], select.Options);
    }

    [Fact]
    public async Task SearchAsync_ShouldFilterOnTheServer_WhenTheFilterableListIsVirtualized()
    {
        var cut = RenderLong(count: 150, value: null);
        var select = cut.Tb().Select("Trail");

        await select.SearchAsync("TRAIL 14");
        var filtered = cut.Find("[role=listbox]").GetAttribute("data-count");
        await select.CloseAsync();

        Assert.Equal(("11", "150"), (filtered, cut.Find("[role=listbox]").GetAttribute("data-count")));
    }

    [Theory, InlineData(3), InlineData(150)]
    public async Task SearchAsync_ShouldFindAnItemByItsKeywordsInItsPlace_WhenGivenItemKeywords(int count)
    {
        var cut = Render<TbSelect<int>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Filterable, true).Add(select => select.Items, Enumerable.Range(1, count).ToList())
            .Add(select => select.ItemText, id => $"Trail {id}")
            .Add(select => select.ItemKeywords, id => id == 1 ? ["R-41", $"Old tráil {count}"] : []));
        var select = cut.Tb().Select("Trail");

        await select.SearchAsync($"TRAIL {count}");
        var found = select.Options;
        await select.SearchAsync("41old");

        Assert.Equal(["Trail 1", $"Trail {count}"], found);
        Assert.Empty(select.Options);
    }

    [Fact]
    public async Task SearchAsync_ShouldLeaveOutTheReasonAnOptionIsOff_WhenTheOptionHasNoText()
    {
        var cut = Render<TbSelect<string>>(parameters => parameters.Add(select => select.Label, "Size")
            .Add(select => select.Filterable, true).AddChildContent<TbOption<string>>(option => option
                .Add(o => o.Value, "L").Add(o => o.Disabled, true).Add(o => o.DisabledReason, "Sold out.")
                .AddChildContent("Large")));
        var select = cut.Tb().Select("Size");

        await select.SearchAsync("sold");
        var byReason = select.Options;
        await select.SearchAsync("large");

        Assert.Empty(byReason);
        Assert.Equal(["Large"], select.Options);
    }

    [Fact]
    public async Task SearchAsync_ShouldFindAnOptionByItsNewKeywords_WhenTheyChange()
    {
        string[] keywords = ["torch"];
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Gear")
            .Add(select => select.Filterable, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TbOption<string>>(0);
                builder.AddComponentParameter(1, nameof(TbOption<string>.Value), "Headlamp");
                builder.AddComponentParameter(2, nameof(TbOption<string>.Keywords), keywords);
                builder.CloseComponent();
            }));
        keywords = ["flashlight"];
        cut.Render();
        var select = cut.Tb().Select("Gear");

        await select.SearchAsync("torch");
        var gone = select.Options;
        await select.SearchAsync("flash");

        Assert.Empty(gone);
        Assert.Equal(["Headlamp"], select.Options);
    }

    [Fact]
    public async Task OpenAsync_ShouldShowEveryOptionAgain_WhenAChoiceClosedTheFilteredList()
    {
        var cut = RenderLong(count: 150, value: null);
        var select = cut.Tb().Select("Trail");
        await select.SearchAsync("trail 14");

        await select.ChooseAsync("Trail 14");
        await select.OpenAsync();

        Assert.Equal("150", cut.Find("[role=listbox]").GetAttribute("data-count"));
    }

    [Fact]
    public async Task OpenAsync_ShouldShowEveryOptionAgain_WhenTheAppClosedTheFilteredList()
    {
        var cut = RenderLong(count: 150, value: null);
        var select = cut.Tb().Select("Trail");
        await select.SearchAsync("trail 14");
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        cut.Render(parameters => parameters.Add(picker => picker.Open, false));
        var closed = select.IsOpen;

        await select.OpenAsync();

        Assert.False(closed);
        Assert.Equal("150", cut.Find("[role=listbox]").GetAttribute("data-count"));
    }

    [Fact]
    public async Task SearchAsync_ShouldFilterOnTheServer_WhenTheVirtualizedMultiSelectAlsoTakesNewItems()
    {
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Filterable, true)
            .Add(select => select.Items, Enumerable.Range(1, 150).Select(id => $"Trail {id}").ToList())
            .Add(select => select.NewItem, text => text));
        var select = cut.Tb().Select("Trails");

        await select.SearchAsync("trail 14");

        Assert.Equal("11", cut.Find("[role=listbox]").GetAttribute("data-count"));
        Assert.All(select.Options.Where(option => option.StartsWith("Trail", StringComparison.Ordinal)),
            option => Assert.StartsWith("Trail 14", option));
    }

    [Theory]
    [InlineData(-1, "trail 9", 8)]
    [InlineData(8, "t", 9)]
    [InlineData(-1, "nowhere", -1)]
    [InlineData(-1, "trail 2", 19)]
    public async Task Find_ShouldGiveThePlaceOfTheNextEnabledMatch_WhenGivenTypedText(int from, string typed, int found)
    {
        var cut = RenderLong(count: 150, value: null);

        Assert.Equal(found, await cut.InvokeAsync(() => Toggle().OnFind(from, typed)));
    }

    [Fact]
    public async Task Find_ShouldFindNothing_WhenTheItemsDropTo100BeforeTheTypedTextArrives()
    {
        var cut = RenderLong(count: 150, value: null);
        cut.Render(parameters => parameters.Add(select => select.Items,
            Enumerable.Range(1, 100).Select(id => new Trail(id, $"Trail {id}")).ToList()));

        Assert.Equal(-1, await cut.InvokeAsync(() => Toggle().OnFind(-1, "trail 9")));

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task Find_ShouldGiveADisabledMatchsPlace_WhenItSaysWhyItIsDisabled()
    {
        var cut = RenderLong(count: 150, value: null);
        Assert.Equal(19, await cut.InvokeAsync(() => Toggle().OnFind(-1, "trail 2")));

        cut.Render(parameters => parameters.Add(select => select.ItemDisabledReason, _ => "Flooded."));

        Assert.Equal(1, await cut.InvokeAsync(() => Toggle().OnFind(-1, "trail 2")));
    }

    [Fact]
    public void ItemGroup_ShouldListEachGroupsItemsTogetherUnderItsName_WhenGiven()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, [.. Trails, new(4, "Ridge spur")])
            .Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemGroup, trail => trail.Name.StartsWith("Ridge") ? "Ridges" : null));

        var listbox = cut.Find("[role=listbox]");
        var group = listbox.QuerySelector(":scope > [role=group]")!;
        Assert.Equal("Ridges", cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal(["Ridge loop", "Ridge spur"],
            group.QuerySelectorAll("[role=option]").Select(option => option.GetAttribute("data-text")));
        Assert.Equal(["Ridge loop", "Ridge spur", "Lake shore", "Cedar flats"], cut.Tb().Select("Trail").Options);
        Assert.Equal("Ridges", cut.Tb().Select("Trail").Option("Ridge spur").Group);
        Assert.Null(cut.Tb().Select("Trail").Option("Lake shore").Group);
    }

    [Fact]
    public void ItemGroup_ShouldListEachGroupsItemsInANativeOptionGroup_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Items, Trails).Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemGroup, trail => trail.Id == 2 ? "Water" : "Land"));

        Assert.Equal(["Land", "Water"], cut.FindAll("optgroup").Select(group => group.GetAttribute("label")));
        Assert.Equal(["Ridge loop", "Cedar flats"],
            cut.FindAll("optgroup")[0].QuerySelectorAll("option").Select(option => option.TextContent));
        Assert.Equal("Water", cut.Tb().Select("Trails").Option("Lake shore").Group);
    }

    [Fact]
    public void ItemGroup_ShouldPutAHeadingRowBeforeEachGroupAndNameEachOptionsGroup_WhenTheListIsVirtualized()
    {
        var cut = RenderLong(count: 150, value: null, grouped: true);

        var listbox = cut.Find("[role=listbox]");
        Assert.Equal("150", listbox.GetAttribute("data-count"));
        var rows = listbox.QuerySelectorAll("[data-part=group-label], [role=option]").ToList();
        Assert.Equal(("Trails 1-50", "true"), (rows[0].TextContent, rows[0].GetAttribute("aria-hidden")));
        var first = cut.Find("[role=option][data-index='0']");
        Assert.Equal(("group", "Trails 1-50"), (first.ParentElement!.GetAttribute("role"),
            first.ParentElement.GetAttribute("aria-label")));
        Assert.Equal(("1", "150"), (first.GetAttribute("aria-posinset"), first.GetAttribute("aria-setsize")));
        Assert.Equal("Trails 1-50", cut.Tb().Select("Trail").Option("Trail 3").Group);
    }

    [Fact]
    public async Task ItemGroup_ShouldStillFindAndFilterEveryItem_WhenTheListIsVirtualized()
    {
        var cut = RenderLong(count: 150, value: null, grouped: true);

        // Trail 120 is in the last group, past the options drawn.
        Assert.Equal(119, await cut.InvokeAsync(() => Toggle().OnFind(-1, "trail 120")));
        await cut.InvokeAsync(() => Toggle().OnFilter("trail 11"));

        Assert.Equal("11", cut.Find("[role=listbox]").GetAttribute("data-count"));
        Assert.Equal(["Trails 1-50", "Trails 101-150"],
            cut.FindAll("[data-part=group-label]").Select(heading => heading.TextContent));
    }

    // Trail 2 is disabled, so typing "trail 2" finds Trail 20.
    private IRenderedComponent<TbSelect<Trail>> RenderLong(int count, int? value, bool grouped = false) =>
        Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Filterable, true)
            .Add(select => select.Items, Enumerable.Range(1, count).Select(id => new Trail(id, $"Trail {id}")).ToList())
            .Add(select => select.ItemText, trail => trail.Name)
            .Add(select => select.ItemDisabled, trail => trail.Id == 2)
            .Add(select => select.ItemGroup, grouped ? FiftyOf : null)
            .Add(select => select.Value, value is null ? null : new Trail(value.Value, $"Trail {value}")));

    // Each 50 trails are a group, such as "Trails 51-100".
    private static string? FiftyOf(Trail trail) => $"Trails {(trail.Id - 1) / 50 * 50 + 1}-{(trail.Id + 49) / 50 * 50}";

    private SelectToggle Toggle() =>
        ((DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"].Last().Arguments[2]!).Value;

    private sealed record Trail(int Id, string Name);
}
