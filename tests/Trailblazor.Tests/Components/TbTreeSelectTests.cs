using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

public class TbTreeSelectTests : BunitContext
{
    public TbTreeSelectTests()
    {
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public sealed record Place(string Id, string Name, IReadOnlyList<Place>? Children = null, bool Area = false);

    public sealed record Numbered(int Id, string Name);

    private static readonly Place[] Places =
    [
        new("north", "North ridge", [new("pine", "Pine Hollow"), new("eagle", "Eagle Ridge")], Area: true),
        new("valley", "River valley", [new("cedar", "Cedar Flats")], Area: true),
    ];

    private List<string?> Chosen { get; } = [];

    private IRenderedComponent<TbTreeSelect<Place, string>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbTreeSelect<Place, string>>>? configure = null) =>
        Render<TbTreeSelect<Place, string>>(parameters =>
        {
            parameters.Add(select => select.Label, "Trail").Add(select => select.Items, Places)
                .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
                .Add(select => select.Placeholder, "Choose a trail")
                .Add(select => select.ValueChanged, (string id) => Chosen.Add(id));
            configure?.Invoke(parameters);
        }).DrawPopups();

    private IRenderedComponent<TbTreeSelect<Place, string>> RenderInMemory(
        Action<ComponentParameterCollectionBuilder<TbTreeSelect<Place, string>>>? configure = null) =>
        RenderPlaces(parameters =>
        {
            parameters.Add(select => select.ChildrenSelector, place => place.Children)
                .Add(select => select.InitialExpandDepth, 1);
            configure?.Invoke(parameters);
        });

    private static AngleSharp.Dom.IElement Item(IRenderedComponent<TbTreeSelect<Place, string>> cut, string name) =>
        cut.FindAll("[role=treeitem]").Single(item => ItemName(item) == name);

    private static string ItemName(AngleSharp.Dom.IElement item) =>
        item.QuerySelector("[data-part=content]")!.TextContent.Trim();

    [Fact]
    public async Task Virtualize_ShouldReachTheTree_WhenSet()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Virtualize, true));

        await cut.Tb().TreeSelect("Trail").OpenAsync();

        Assert.True(cut.FindComponent<TbTreeView<Place, string>>().Instance.Virtualize);
    }

    [Fact]
    public async Task Open_ShouldScrollToTheChosenItemAndOpenTheBranchesAboveIt_WhenItHasAValue()
    {
        var browser = Services.GetRequiredService<FakeBrowserService>();
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ChildrenSelector, place => place.Children)
            .Add(select => select.Value, "cedar"));
        Assert.Equal(["North ridge", "River valley"], cut.FindAll("[role=treeitem]").Select(ItemName));

        await cut.Tb().TreeSelect("Trail").OpenAsync();

        cut.WaitForAssertion(() => Assert.Single(browser.ScrolledTo));
        Assert.Equal(["North ridge", "River valley", "Cedar Flats"],
            cut.FindAll("[role=treeitem]").Select(ItemName));
        Assert.Equal("0", Item(cut, "Cedar Flats").GetAttribute("tabindex"));
    }

    [Fact]
    public async Task Close_ShouldMakeTheChosenItemTheTabStopAgain_WhenAnotherRowHadFocus()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "cedar"));
        var field = cut.Tb().TreeSelect("Trail");
        await field.OpenAsync();
        var tree = cut.FindComponent<TbTreeView<Place, string>>();
        await cut.InvokeAsync(() => tree.Instance.ScrollToAsync("pine", focus: true));
        Assert.Equal("0", Item(cut, "Pine Hollow").GetAttribute("tabindex"));

        await field.CloseAsync();

        Assert.Equal("0", Item(cut, "Cedar Flats").GetAttribute("tabindex"));
        Assert.Equal("-1", Item(cut, "Pine Hollow").GetAttribute("tabindex"));
    }

    [Fact]
    public void Render_ShouldUseEachItemAsItsKey_WhenItsItemsAreItsKeysAndItHasNoKeySelector()
    {
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, ["Pine Hollow", "Cedar Flats"]).Add(select => select.ItemText, name => name)
            .Add(select => select.Value, "Cedar Flats"));

        Assert.Equal("Cedar Flats", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenTheKeySelectorOrItemTextIsLeftOut()
    {
        var noKeys = Assert.Throws<InvalidOperationException>(() => Render<TbTreeSelect<Place, string>>(parameters =>
            parameters.Add(select => select.Label, "Trail").Add(select => select.Items, Places)
                .Add(select => select.ItemText, place => place.Name)));
        var noText = Assert.Throws<InvalidOperationException>(() => Render<TbMultiTreeSelect<Place, string>>(
            parameters => parameters.Add(select => select.Label, "Trails").Add(select => select.Items, Places)
                .Add(select => select.KeySelector, place => place.Id)));

        Assert.Equal("TbTreeSelect needs a KeySelector when its items aren't their own keys.", noKeys.Message);
        Assert.Equal("TbMultiTreeSelect needs an ItemText.", noText.Message);
    }

    [Fact]
    public void Render_ShouldNameTheButtonByItsLabelAndChoice_WhenShown()
    {
        var cut = RenderInMemory();

        var trigger = cut.Find("[data-part=input]");
        Assert.Equal("BUTTON", trigger.TagName);
        Assert.Equal(trigger.Id, cut.Find("label").GetAttribute("for"));
        var names = trigger.GetAttribute("aria-labelledby")!.Split(' ');
        Assert.Equal(["Trail", "Choose a trail"], names.Select(id => cut.Find($"#{id}").TextContent.Trim()));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
    }

    [Fact]
    public void Choose_ShouldSetTheValueAndShowItsText_WhenAnItemIsClicked()
    {
        var cut = RenderInMemory();

        Item(cut, "Cedar Flats").Click();

        Assert.Equal(["cedar"], Chosen);
        Assert.Equal("Cedar Flats", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task Choose_ShouldCloseTheTreeWithoutRaisingAChange_WhenTheChosenItemIsClickedAgain()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "cedar"));
        var popover = cut.FindComponent<TbPopover>().Instance;
        await cut.InvokeAsync(() => popover.OnToggleAsync(true));

        Item(cut, "Cedar Flats").Click();

        Assert.False(popover.Open);
        Assert.Empty(Chosen);
    }

    [Fact]
    public async Task Clear_ShouldEmptyTheValueAndRemoveTheButton_WhenClearableAndClicked()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "cedar")
            .Add(select => select.Clearable, true));

        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Equal([null], Chosen);
        cut.Render(parameters => parameters.Add(select => select.Value, null));
        Assert.Empty(cut.FindAll("[data-part=clear]"));
        Assert.Equal("Choose a trail", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData("cedar", true, false)]
    [InlineData("cedar", false, true)]
    public void Render_ShouldOfferNoClearButton_WhenThereIsNothingToClearOrItCantChange(string? value, bool disabled,
        bool readOnly)
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, value)
            .Add(select => select.Clearable, true).Add(select => select.Disabled, disabled)
            .Add(select => select.ReadOnly, readOnly));

        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Open_ShouldOpenTheTree_WhenTheParentSetsIt()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Open, true));

        Assert.True(cut.FindComponent<TbPopover>().Instance.Open);
    }

    [Fact]
    public void Open_ShouldCloseTheTreeAndItsFilter_WhenTheParentClearsIt()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Open, true)
            .Add(select => select.Filterable, true));
        cut.Find("[data-part=filter]").Input("cedar");

        cut.Render(parameters => parameters.Add(select => select.Open, false));

        Assert.False(cut.FindComponent<TbPopover>().Instance.Open);
        Assert.Equal("", cut.Find("[data-part=filter]").GetAttribute("value") ?? "");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Open_ShouldStayClosedAndSaySo_WhenTheFieldCantChange(bool disabled, bool readOnly)
    {
        var reported = new List<bool>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Disabled, disabled)
            .Add(select => select.ReadOnly, readOnly)
            .Add(select => select.OpenChanged, (bool open) => reported.Add(open)));

        cut.Render(parameters => parameters.Add(select => select.Open, true));

        Assert.DoesNotContain(cut.FindComponents<TbPopover>(), popover => popover.Instance.Open);
        Assert.Equal([false], reported);
    }

    [Fact]
    public async Task OpenChanged_ShouldReportEachToggle_WhenTheUserOpensAndChooses()
    {
        var reported = new List<bool>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.OpenChanged,
            (bool open) => reported.Add(open)));
        var popover = cut.FindComponent<TbPopover>().Instance;

        await cut.InvokeAsync(() => popover.OnToggleAsync(true));
        Item(cut, "Cedar Flats").Click();

        Assert.Equal([true, false], reported);
    }

    [Fact]
    public void Render_ShouldShowANestedItemsText_WhenTheValueIsSet()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "eagle"));

        Assert.Equal("Eagle Ridge", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldAskForTheText_WhenTheValuesItemIsntLoaded()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "summit")
            .Add(select => select.UnmatchedText, id => id == "summit" ? "Summit Gate" : id));

        Assert.Equal("Summit Gate", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldShowTheItemsText_WhenItsBranchWasLoaded()
    {
        var cut = RenderPlaces(parameters => parameters
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Children is not null));

        Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.Click();
        cut.WaitForAssertion(() => Item(cut, "Pine Hollow").Click());

        Assert.Equal(["pine"], Chosen);
        Assert.Equal("Pine Hollow", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task Filter_ShouldCountWhatTheTreeShows_WhenTheAppKeepsARefusedLoadOnItsItems()
    {
        var host = Render<AnnouncerHost>();
        var held = new Dictionary<string, Place[]>();
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.ChildrenSelector, place => held.GetValueOrDefault(place.Id))
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                held[place.Id] = [new("pine", "Pine Hollow"), Places[1]])));
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());

        cut.Find("[data-part=filter]").Input("pine");

        host.WaitForAssertion(() => Assert.Contains("No matches",
            host.FindAll("[role=status] p").Select(message => message.TextContent)));
    }

    [Fact]
    public async Task Items_ShouldGiveTheFieldItsText_WhenTheyTakeOverALoadedItem()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, "pine")
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                place.Children ?? [])));
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());

        cut.Render(parameters => parameters.Add(select => select.Items, [.. Places, new("pine", "Old Pine Hollow")]));

        Assert.Equal("Old Pine Hollow", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldKeepTheChosenText_WhenTheItemWasInsideALoadedOneThatIsGone()
    {
        Place[] inNorth = [new("old", "Old Ridge", [new("gate", "Ridge Gate")])];
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, "gate")
            .Add(select => select.ChildrenSelector, place => place.Id == "old" ? place.Children : null)
            .Add(select => select.LoadChildren, (_, _) => Task.FromResult<IEnumerable<Place>>(inNorth)));
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        inNorth = [];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync("north"));

        Assert.Equal("Ridge Gate", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldShowWhatTheServerHolds_WhenItsItemsChanged()
    {
        var host = Render<AnnouncerHost>();
        Place[] inNorth = [new("pine", "Pine Hollow"), new("eagle", "Eagle Ridge"), new("old", "Old Ridge")];
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                place.Id == "north" ? inNorth : place.Id == "old" ? [new("gate", "Ridge Gate")] : []))
            .Add(select => select.Value, "pine"));
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        await Item(cut, "Old Ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        inNorth = [new("eagle", "Eagle Ridge"), new("new", "New Ridge")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync("north"));

        Assert.Equal(["North ridge", "Eagle Ridge", "New Ridge"],
            cut.FindAll("[role=treeitem]").Select(ItemName).Take(3));
        Assert.Equal("Pine Hollow", cut.Find("[data-part=value]").TextContent.Trim());
        cut.Find("[data-part=filter]").Input("ridge");
        host.WaitForAssertion(() => Assert.Contains("Results: 3",
            host.FindAll("[role=status] p").Select(message => message.TextContent)));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldKnowTheItemsInsideAMovedBranch_WhenOneIsChosen()
    {
        var host = Render<AnnouncerHost>();
        var inside = new Dictionary<string, Place[]>
        {
            ["north"] = [new("old", "Old Ridge")],
            ["valley"] = [],
            ["old"] = [new("gate", "Summit Gate")],
        };
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                inside.GetValueOrDefault(place.Id) ?? [])));
        foreach (var name in new[] { "North ridge", "Old Ridge", "River valley" })
        {
            await Item(cut, name).QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        }

        (inside["north"], inside["valley"]) = ([], inside["north"]);
        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync("north"));
        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync("valley"));

        cut.Find("[data-part=filter]").Input("gate");
        host.WaitForAssertion(() => Assert.Contains("Results: 1",
            host.FindAll("[role=status] p").Select(message => message.TextContent)));
        await Item(cut, "Summit Gate").ClickAsync(new());
        Assert.Equal("Summit Gate", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowThePlaceholder_WhenAnIntKeyHoldsItsDefault()
    {
        var cut = Render<TbTreeSelect<Numbered, int>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, [new(1, "Pine Hollow"), new(2, "Cedar Flats")])
            .Add(select => select.KeySelector, item => item.Id).Add(select => select.ItemText, item => item.Name)
            .Add(select => select.Placeholder, "Choose a trail").Add(select => select.Required, true));

        Assert.Equal("Choose a trail", cut.Find("[data-part=value]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[role=treeitem][aria-selected=true]"));
        Assert.Equal("true", cut.Find("[data-part=input]").GetAttribute("aria-required"));
    }

    [Fact]
    public void Render_ShouldBeARequiredComboboxWhoseLabelNamesThePopup_WhenRequired()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Required, true));

        var trigger = cut.Find("[data-part=input]");
        Assert.Equal(("combobox", "true"), (trigger.GetAttribute("role"), trigger.GetAttribute("aria-required")));
        Assert.Equal(cut.Find("label").Id, cut.Find("[data-part=panel]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Activate_ShouldLeaveTheValue_WhenTheItemCantBeChosen()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area));

        Item(cut, "North ridge").DoubleClick();
        Item(cut, "North ridge").Click();

        Assert.Empty(Chosen);
    }

    [Fact]
    public void Filter_ShouldKeepTheMatchingItemsAndTheirParents_WhenTyped()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        cut.Find("[data-part=filter]").Input("cedar");

        Assert.Equal(["River valley", "Cedar Flats"], cut.FindAll("[role=treeitem]").Select(ItemName));
    }

    [Theory]
    [InlineData("SAWMILL", "River valley,Cedar Flats")]
    [InlineData("41", "North ridge,Eagle Ridge")]
    [InlineData("flats sawmill", "")]
    public void Filter_ShouldFindAnItemByItsKeywords_WhenTyped(string typed, string shown)
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.ItemKeywords, place => place.Id switch
            {
                "cedar" => ["Sawmill Road", "12"],
                "eagle" => ["41"],
                _ => [],
            }));

        cut.Find("[data-part=filter]").Input(typed);

        Assert.Equal(shown, string.Join(",", cut.FindAll("[role=treeitem]").Select(ItemName)));
        Assert.DoesNotContain("Sawmill", cut.Markup);
    }

    [Fact]
    public async Task Filter_ShouldReachTheSelect_WhenItRendersBetweenATestReadingTheFilterAndRaisingItsEvent()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));
        var handler = HandlerIds.Read(cut.Find("[data-part=filter]"), "oninput");

        // Stands in for a background continuation rendering the select after the test has read its handler id.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, handler, cut.FindComponent<TbPopover>().ComponentId, "cedar",
            new ChangeEventArgs { Value = "cedar" });

        Assert.Equal(["River valley", "Cedar Flats"], cut.FindAll("[role=treeitem]").Select(ItemName));
    }

    [Fact]
    public void Filter_ShouldIgnoreAccents_WhenTyped()
    {
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(select => select.Label, "Stop")
            .Add(select => select.Items, ["Café Rouge", "Pine Hollow"]).Add(select => select.KeySelector, name => name)
            .Add(select => select.ItemText, name => name).Add(select => select.Filterable, true)).DrawPopups();

        cut.Find("[data-part=filter]").Input("cafe");

        Assert.Equal(["Café Rouge"], cut.FindAll("[role=treeitem]").Select(ItemName));
    }

    [Fact]
    public void Filter_ShouldKeepTheItemsUnderAMatchingHeading_WhenTyped()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        cut.Find("[data-part=filter]").Input("north");

        Assert.Equal(["North ridge", "Pine Hollow", "Eagle Ridge"], cut.FindAll("[role=treeitem]").Select(ItemName));
    }

    [Fact]
    public void Filter_ShouldShowAndAnnounceThatNothingMatches_WhenNoItemDoes()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        cut.Find("[data-part=filter]").Input("summit");

        Assert.Equal("No matches", cut.Find("[data-part=no-results]").TextContent.Trim());
        host.WaitForAssertion(() => Assert.Contains("No matches", host.Find("[role=status]").TextContent));
    }

    [Fact]
    public void Labels_ShouldWordTheFilterItsResultsAndClear_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.Clearable, true).Add(select => select.Value, "cedar")
            .Add(select => select.Labels, new() { Filter = "Find a trail", NoResults = "No trail by that name",
                Results = "Trails: {0}", Clear = "Clear the trail" }));

        cut.Find("[data-part=filter]").Input("eagle");
        host.WaitForAssertion(() => Assert.Contains("Trails: 1", host.Find("[role=status]").TextContent));
        cut.Find("[data-part=filter]").Input("summit");

        Assert.Equal("Find a trail", cut.Find("[data-part=filter]").GetAttribute("aria-label"));
        Assert.Equal("Clear the trail", cut.Find("[data-part=clear]").GetAttribute("aria-label"));
        Assert.Equal("No trail by that name", cut.Find("[data-part=no-results]").TextContent.Trim());
        host.WaitForAssertion(() => Assert.Contains("No trail by that name", host.Find("[role=status]").TextContent));
    }

    [Fact]
    public void Labels_ShouldReachTheTree_WhenGivenTreeLabels()
    {
        var cut = Render<TbTreeSelect<Place, string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, []).Add(select => select.KeySelector, place => place.Id)
            .Add(select => select.ItemText, place => place.Name)
            .Add(select => select.Labels, new() { Tree = new() { Empty = "No trails yet" } })).DrawPopups();

        Assert.Equal("No trails yet", cut.Find(".tb-tree-select__tree [data-part=empty]").TextContent.Trim());
    }

    [Fact]
    public void Filter_ShouldKeepItsFilter_WhenTheFieldRendersAgain()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));
        cut.Find("[data-part=filter]").Input("cedar");
        var filter = cut.FindComponent<TbTreeView<Place, string>>().Instance.Filter;

        cut.Render();

        Assert.NotNull(filter);
        Assert.Same(filter, cut.FindComponent<TbTreeView<Place, string>>().Instance.Filter);
    }

    [Fact]
    public void Render_ShouldNotWalkTheTreeAgain_WhenTheItemsAreTheSame()
    {
        var reads = 0;
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, "cedar")
            .Add(select => select.ChildrenSelector, place =>
            {
                reads++;
                return place.Children;
            }));
        var first = reads;

        cut.Render();

        Assert.Equal(first, reads);
        Assert.Equal("Cedar Flats", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowTheNewItemsText_WhenGivenANewItemsCollection()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, "pine")
            .Add(select => select.ChildrenSelector, place => place.Children));

        cut.Render(parameters => parameters.Add(select => select.Items, [new Place("pine", "Pine Hollow loop")]));

        Assert.Equal("Pine Hollow loop", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowAnItemChangedInPlace_WhenCalled()
    {
        List<Place> places = [new("pine", "Pine Hollow")];
        var cut = Render<TbTreeSelect<Place, string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, places).Add(select => select.KeySelector, place => place.Id)
            .Add(select => select.ItemText, place => place.Name).Add(select => select.Value, "pine"));
        places[0] = new("pine", "Pine Hollow loop");

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Equal("Pine Hollow loop", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldChooseAnItemByItsPathAndReadItsText_WhenGivenAPath()
    {
        var cut = RenderInMemory();
        var field = cut.Tb().TreeSelect("Trail");
        Assert.Null(field.Text);

        await field.ChooseAsync("North ridge", "Pine Hollow");

        Assert.Equal(["pine"], Chosen);
        Assert.Equal("Pine Hollow", field.Text);
    }

    [Fact]
    public void ItemAttributes_ShouldGoOnTheItemsRow_WhenGiven()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ChildrenSelector, place => place.Children)
            .Add(select => select.ItemAttributes,
                place => new Dictionary<string, object> { ["data-place"] = place.Id }));

        Assert.Equal("North ridge", ItemName(cut.Find("[role=treeitem][data-place=north]")));
    }

    [Fact]
    public void Rows_ShouldCarryNoContextKey_WhenRendered()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ChildrenSelector, place => place.Children));

        Assert.NotEmpty(cut.FindAll("[role=treeitem]"));
        Assert.Empty(cut.FindAll("[data-context-key]"));
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldReadAnItemsState_WhenGivenItsPath()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ChildrenSelector, place => place.Children)
            .Add(select => select.Value, "pine").Add(select => select.ItemDisabled, place => place.Id == "eagle"));
        var field = cut.Tb().TreeSelect("Trail");

        var chosen = await field.OptionAsync("North ridge", "Pine Hollow");
        var disabled = await field.OptionAsync("North ridge", "Eagle Ridge");

        Assert.Equal(new OptionInfo("Pine Hollow", Disabled: false, Chosen: true), chosen);
        Assert.Equal(new OptionInfo("Eagle Ridge", Disabled: true, Chosen: false), disabled);
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldNarrowTheTree_WhenFiltering()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        await cut.Tb().TreeSelect("Trail").FilterAsync("cedar");

        Assert.Equal(["River valley", "Cedar Flats"], cut.FindAll("[role=treeitem]").Select(ItemName));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task TreeSelectDriver_ShouldThrow_WhenTheFieldCantChange(bool disabled, bool readOnly)
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Disabled, disabled)
            .Add(select => select.ReadOnly, readOnly));

        var problem = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().TreeSelect("Trail").ChooseAsync("River valley", "Cedar Flats"));

        Assert.Contains("disabled or read-only", problem.Message);
    }

    [Fact]
    public void Filter_ShouldAnnounceHowManyItemsMatch_WhenTheNumberChanges()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        foreach (var text in new[] { "rid", "ridge", "eagle", "" })
        {
            cut.Find("[data-part=filter]").Input(text);
        }

        Assert.Empty(cut.FindAll("[data-part=no-results]"));
        host.WaitForAssertion(() => Assert.Equal(["Results: 2", "Results: 1"],
            host.FindAll("[role=status] p").Select(message => message.TextContent)));
    }

    [Fact]
    public void Filter_ShouldCountALoadedItemOnce_WhenItsParentHoldsItToo()
    {
        var host = Render<AnnouncerHost>();
        IReadOnlyList<Place>? loaded = null;
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.ChildrenSelector, place => place.Id == "north" ? loaded : null)
            .Add(select => select.LoadChildren, (place, _) =>
                Task.FromResult<IEnumerable<Place>>(loaded = place.Children!.ToList()))
            .Add(select => select.HasChildren, place => place.Children is not null));
        Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.Click();
        cut.WaitForAssertion(() => Item(cut, "Pine Hollow"));

        cut.Find("[data-part=filter]").Input("pine");

        // The tree says how many items loaded too.
        host.WaitForAssertion(() => Assert.Equal("Results: 1", host.FindAll("[role=status] p")
            .Select(message => message.TextContent).Single(message => message.StartsWith("Results"))));
    }

    [Fact]
    public void Filter_ShouldAnnounceNothingMatchesOnce_WhenTheUserKeepsTypingWithoutAMatch()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));

        cut.Find("[data-part=filter]").Input("sum");
        cut.Find("[data-part=filter]").Input("summit");

        host.WaitForAssertion(() => Assert.Single(host.FindAll("[role=status] p"),
            message => message.TextContent == "No matches"));
    }

    [Fact]
    public async Task Filter_ShouldStartAfresh_WhenTheTreeClosesWithoutAChoice()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Filterable, true));
        var popover = cut.FindComponent<TbPopover>().Instance;
        await cut.InvokeAsync(() => popover.OnToggleAsync(true));
        cut.Find("[data-part=filter]").Input("summit");

        await cut.InvokeAsync(() => popover.OnToggleAsync(false));
        Assert.Equal("", cut.Find("[data-part=filter]").GetAttribute("value") ?? "");
        cut.Find("[data-part=filter]").Input("summit");

        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll("[role=status] p")
            .Count(message => message.TextContent == "No matches")));
    }

    [Fact]
    public void Render_ShouldShowAFocusableButtonThatOpensNothing_WhenReadOnly()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Value, "pine")
            .Add(select => select.ReadOnly, true));

        var trigger = cut.Find("[data-part=input]");
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(trigger.HasAttribute("popovertarget"));
        Assert.Equal("Pine Hollow", cut.Find("[data-part=value]").TextContent.Trim());
        Assert.Empty(cut.FindComponents<TbPopover>());
    }

    [Fact]
    public void Render_ShouldStayAComboboxThatSaysItIsReadOnly_WhenReadOnly()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.ReadOnly, true)
            .Add(select => select.Required, true).Add(select => select.Error, "Choose a trail that's open."));

        var trigger = cut.Find("[data-part=input]");
        Assert.Equal("combobox", trigger.GetAttribute("role"));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("true", trigger.GetAttribute("aria-readonly"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));
        Assert.Equal("true", trigger.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Render_ShouldDisableTheButton_WhenDisabled()
    {
        var cut = RenderInMemory(parameters => parameters.Add(select => select.Disabled, true));

        Assert.True(cut.Find("[data-part=input]").HasAttribute("disabled"));
    }

    [Fact]
    public void Form_ShouldBeInvalid_WhenARequiredTreeSelectIsEmpty()
    {
        bool? valid = null;
        Render<TbForm>(parameters => parameters.Add(form => form.IsValid, true)
            .Add(form => form.IsValidChanged, (bool now) => valid = now)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTreeSelect<Place, string>>(0);
                builder.AddAttribute(1, nameof(TbTreeSelect<Place, string>.Label), "Trail");
                builder.AddAttribute(2, nameof(TbTreeSelect<Place, string>.Items), Places);
                builder.AddAttribute(3, nameof(TbTreeSelect<Place, string>.KeySelector), (Func<Place, string>)(p => p.Id));
                builder.AddAttribute(4, nameof(TbTreeSelect<Place, string>.ItemText), (Func<Place, string>)(p => p.Name));
                builder.AddAttribute(5, nameof(TbTreeSelect<Place, string>.Required), true);
                builder.CloseComponent();
            })));

        Assert.False(valid);
    }

    [Fact]
    public Task Clear_ShouldGiveNullAndFailRequired_WhenTheKeyIsANullableInt() => ClearsToNullAsync<int?>(0, 7);

    [Fact]
    public Task Clear_ShouldGiveNullAndFailRequired_WhenTheKeyIsANullableGuid() =>
        ClearsToNullAsync<Guid?>(Guid.Empty, new Guid("0b6b6f3e-3a55-4a0e-9d5c-6b1f0c9f2a11"));

    [Theory]
    // A chosen value looks its item up at once; without one, the items are first read when the tree opens.
    [InlineData(7, "TbTreeSelect's KeySelector gave an item a null key. Every item needs a key; Clearable is what lets "
        + "people choose nothing.")]
    [InlineData(null, "TbTreeView's KeySelector gave an item a null key; every item needs a key.")]
    public void Render_ShouldSayEveryItemNeedsAKey_WhenKeySelectorGivesNull(int? value, string message)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbTreeSelect<string, int?>>(select => select
            .Add(tree => tree.Label, "Parent").Add(tree => tree.Items, ["(None)", "Cooking"])
            .Add(tree => tree.KeySelector, name => name == "Cooking" ? 7 : null)
            .Add(tree => tree.ItemText, name => name).Add(tree => tree.Value, value).Add(tree => tree.Open, true)));

        Assert.Equal(message, thrown.Message);
    }

    private sealed class Category<TKey>
    {
        [Required]
        public TKey? ParentId { get; set; }
    }

    // Chooses the key that is its type's default, which only a nullable key can hold, then clears the field.
    private async Task ClearsToNullAsync<TKey>(TKey first, TKey second)
    {
        var category = new Category<TKey> { ParentId = second };
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, category)
            .Add(form => form.DataAnnotations, true).AddChildContent<TbTreeSelect<string, TKey>>(select => select
                .Add(tree => tree.Label, "Parent").Add(tree => tree.Items, ["Clothing", "Cooking"])
                .Add(tree => tree.KeySelector, name => name == "Clothing" ? first : second)
                .Add(tree => tree.ItemText, name => name).Add(tree => tree.Clearable, true)
                .Bind(tree => tree.Value, category.ParentId, id => category.ParentId = id, () => category.ParentId)));
        var parent = cut.Tb().TreeSelect("Parent");
        Assert.Equal("Cooking", parent.Text);

        await parent.OpenAsync();
        await parent.ChooseAsync("Clothing");
        Assert.Equal((first, "Clothing"), (category.ParentId, parent.Text));
        Assert.True(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Null(category.ParentId);
        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
        Assert.Equal(["Parent is required."],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent));
    }
}
