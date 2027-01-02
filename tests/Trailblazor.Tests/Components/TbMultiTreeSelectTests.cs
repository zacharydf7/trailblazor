using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbMultiTreeSelectTests : BunitContext
{
    public TbMultiTreeSelectTests()
    {
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public sealed record Place(string Id, string Name, IReadOnlyList<Place>? Children = null, bool Area = false);

    private static readonly Place[] Places =
    [
        new("north", "North ridge", [new("pine", "Pine Hollow"), new("eagle", "Eagle Ridge")], Area: true),
        new("valley", "River valley", [new("cedar", "Cedar Flats")], Area: true),
    ];

    // A heading inside a heading.
    private static readonly Place[] Countries =
    [
        new("land", "Highlands", [new("north", "North ridge", [new("pine", "Pine Hollow")], Area: true)], Area: true),
    ];

    private List<IReadOnlyList<string>> Chosen { get; } = [];

    private IRenderedComponent<TbMultiTreeSelect<Place, string>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbMultiTreeSelect<Place, string>>>? configure = null,
        Place[]? items = null) =>
        Render<TbMultiTreeSelect<Place, string>>(parameters =>
        {
            parameters.Add(select => select.Label, "Trails").Add(select => select.Items, items ?? Places)
                .Add(select => select.KeySelector, place => place.Id)
                .Add(select => select.ItemText, place => place.Name)
                .Add(select => select.ChildrenSelector, place => place.Children)
                .Add(select => select.InitialExpandDepth, 1).Add(select => select.Placeholder, "Choose trails")
                .Add(select => select.ValueChanged, (IReadOnlyList<string> ids) => Chosen.Add(ids));
            configure?.Invoke(parameters);
        }).DrawPopups();

    private static AngleSharp.Dom.IElement Item(IRenderedComponent<TbMultiTreeSelect<Place, string>> cut,
        string name) =>
        cut.FindAll("[role=treeitem]").Single(item => item.QuerySelector("[data-part=content]")!.TextContent.Trim()
            == name);

    [Fact]
    public async Task Close_ShouldKeepTheTabStopWhereItWas_WhenRowsAreChecked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, ["cedar"]));
        var field = cut.Tb().TreeSelect("Trails");
        await field.OpenAsync();
        var tree = cut.FindComponent<TbTreeView<Place, string>>();
        await cut.InvokeAsync(() => tree.Instance.ScrollToAsync("pine", focus: true));

        await field.CloseAsync();
        await field.OpenAsync();

        Assert.Equal("0", Item(cut, "Pine Hollow").GetAttribute("tabindex"));
    }

    [Fact]
    public void Click_ShouldCheckTheItemAndAddItToTheValue_WhenARowIsClicked()
    {
        var cut = RenderPlaces();

        Item(cut, "Cedar Flats").Click();
        Item(cut, "Pine Hollow").Click();

        // Cedar Flats is all of River valley, so checking it checks the valley too; the value follows tree order.
        Assert.Equal(["pine", "valley", "cedar"], Chosen[^1]);
        Assert.Equal("true", Item(cut, "Cedar Flats").GetAttribute("aria-checked"));
    }

    private static IReadOnlyList<string> TurnedOff(IRenderedComponent<TbMultiTreeSelect<Place, string>> cut) =>
        [.. cut.FindAll("[role=treeitem][aria-disabled=true] [data-part=content]").Select(item => item.TextContent.Trim())];

    [Fact]
    public void MaxSelected_ShouldTurnOffTheItemsThatWouldPassItAndSayIt_WhenTheLimitIsReached()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 3));

        Item(cut, "Pine Hollow").Click();
        var offBefore = TurnedOff(cut);
        Item(cut, "Cedar Flats").Click();

        // Eagle Ridge would check North ridge too, and North ridge would bring Eagle Ridge.
        Assert.Empty(offBefore);
        Assert.Equal(["pine", "valley", "cedar"], Chosen[^1]);
        Assert.Equal(["North ridge", "Eagle Ridge"], TurnedOff(cut));
        Assert.Equal(["You can choose up to 3."], announcer.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public void MaxSelected_ShouldCountTheItemsACheckBrings_WhenChecksCascade()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 2));

        Item(cut, "Pine Hollow").Click();

        // Each other item would bring a heading or a trail with it, for three in all.
        Assert.Equal(["North ridge", "Eagle Ridge", "River valley", "Cedar Flats"], TurnedOff(cut));
    }

    [Fact]
    public void MaxSelected_ShouldTurnTheItemsBackOn_WhenAnItemIsUnchecked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 3)
            .Add(select => select.Value, ["pine", "valley", "cedar"]));

        Item(cut, "Cedar Flats").Click();

        Assert.Equal(["pine"], Chosen[^1]);
        Assert.Empty(TurnedOff(cut));
    }

    [Fact]
    public void MaxSelected_ShouldLeaveACompleteParentOn_WhenTheValueCameFromOutside()
    {
        // The value leaves out North ridge's key, though both its trails are checked.
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 2)
            .Add(select => select.Value, ["pine", "eagle"]));
        var off = TurnedOff(cut);

        Item(cut, "North ridge").Click();

        Assert.Equal(["River valley", "Cedar Flats"], off);
        Assert.Empty(Chosen[^1]);
    }

    [Fact]
    public void MaxSelected_ShouldUncheckAHeading_WhenTheItemsThatLoadInsideItDontFit()
    {
        var announcer = Render<AnnouncerHost>();
        // Loaded rather than held in memory, so North ridge's trails arrive only as it opens.
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails").Add(select => select.Items, Places)
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.MaxSelected, 2)
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Children is not null)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> ids) => Chosen.Add(ids))).DrawPopups();
        Item(cut, "North ridge").Click();
        var checkedBefore = Chosen[^1];

        Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.Click();

        cut.WaitForAssertion(() => Assert.Empty(Chosen[^1]));
        Assert.Equal(["north"], checkedBefore);
        Assert.Equal("false", Item(cut, "North ridge").GetAttribute("aria-checked"));
        Assert.Equal(["You can choose up to 2."], announcer.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public void MaxSelected_ShouldSayTheAppsWords_WhenGivenLimitReached()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 1)
            .Add(select => select.Labels, new TreeSelectLabels { LimitReached = "Only {0} trail, please." }));

        Item(cut, "Pine Hollow").Click();

        Assert.Equal(["Only 1 trail, please."], announcer.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public void MaxSelected_ShouldTurnOffAParent_WhenItemsLoadInsideItThatWouldPassTheLimit()
    {
        Place[] highlands =
        [
            new("land", "Highlands", [new("north", "North ridge", [new("pine", "Pine Hollow")]),
                new("valley", "River valley", [new("cedar", "Cedar Flats"), new("fern", "Fern Gully")])]),
        ];
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails").Add(select => select.Items, highlands)
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.MaxSelected, 4)
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Children is not null)).DrawPopups();
        Item(cut, "Highlands").QuerySelector("[data-part=toggle]")!.Click();
        cut.WaitForAssertion(() => Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.Click());
        cut.WaitForAssertion(() => Item(cut, "Pine Hollow"));
        // Highlands, North ridge, Pine Hollow and River valley fit.
        var offBefore = TurnedOff(cut);

        // Neither the tab stop nor anything else about Highlands' own row changes as River valley opens.
        Item(cut, "River valley").QuerySelector("[data-part=toggle]")!.Click();

        cut.WaitForAssertion(() => Assert.Equal(["Highlands"], TurnedOff(cut)));
        Assert.Empty(offBefore);
    }

    [Fact]
    public void MaxSelected_ShouldCountOnlyTheRowClicked_WhenCascadeChecksIsOff()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.MaxSelected, 2)
            .Add(select => select.CascadeChecks, false));

        Item(cut, "Pine Hollow").Click();
        var offBefore = TurnedOff(cut);
        Item(cut, "River valley").Click();

        Assert.Empty(offBefore);
        Assert.Equal(["North ridge", "Eagle Ridge", "Cedar Flats"], TurnedOff(cut));
    }

    [Fact]
    public void Render_ShouldShowTheCheckedItemsTextOrThePlaceholder_WhenGivenAValue()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, ["pine", "cedar"]));
        Assert.Equal("Pine Hollow, Cedar Flats", cut.Find("[data-part=value]").TextContent.Trim());

        cut.Render(parameters => parameters.Add(select => select.Value, []));

        Assert.Equal("Choose trails", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Theory]
    [InlineData(null, null, "Pine Hollow, Eagle Ridge, Cedar Flats")]
    [InlineData(2, null, "Pine Hollow, Eagle Ridge, 1 more")]
    [InlineData(0, "{0} trails", "3 trails")]
    public void Render_ShouldNameUpToMaxShownItemsAndCountTheRest_WhenGivenMaxShown(int? maxShown, string? more,
        string expected)
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, ["pine", "eagle", "cedar"])
            .Add(select => select.MaxShown, maxShown).Add(select => select.Labels, new() { More = more }));

        Assert.Equal(expected, cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldNameThreeItemsAndCountTheRest_WhenMaxShownIsLeftAlone()
    {
        var cut = RenderPlaces(parameters =>
            parameters.Add(select => select.Value, ["pine", "eagle", "cedar", "valley"]));

        Assert.Equal("Pine Hollow, Eagle Ridge, Cedar Flats, 1 more", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task Clear_ShouldUncheckEveryRow_WhenClearableAndClicked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.Clearable, true));
        Item(cut, "North ridge").QuerySelector("[data-part=check]")!.Click();
        Assert.Equal(["pine", "eagle"], Chosen[^1]);

        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Empty(Chosen[^1]);
        Assert.All(cut.FindAll("[role=treeitem]"), row => Assert.Equal("false", row.GetAttribute("aria-checked")));
    }

    [Fact]
    public async Task Clear_ShouldUncheckAHeadingWhoseItemsHaventLoaded_WhenTheValueWasEmptyBefore()
    {
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails").Add(select => select.Items, Countries)
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.LoadChildren,
                (place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Children is not null)
            .Add(select => select.Clearable, true).Add(select => select.Value, ["pine"])).DrawPopups();
        await cut.Find("[data-part=clear]").ClickAsync(new());
        // Nothing inside Highlands has loaded, so checking it leaves the value empty.
        Item(cut, "Highlands").QuerySelector("[data-part=check]")!.Click();
        cut.Render(parameters => parameters.Add(select => select.Value, ["pine"]));

        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Equal("false", Item(cut, "Highlands").GetAttribute("aria-checked"));
    }

    [Theory]
    [InlineData(true)] // its parent loads again without it
    [InlineData(false)] // the list goes and comes back with nothing loaded
    public async Task Check_ShouldLeaveOutALoadedHeading_WhenItIsNoLongerInTheTree(bool reloads)
    {
        Place[] inHighlands = [new("north", "North ridge", [new("pine", "Pine Hollow")], Area: true)];
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails")
            .Add(select => select.Items, [Countries[0], new("cedar", "Cedar Flats")])
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                place.Id == "land" ? inHighlands : place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Area)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> ids) => Chosen.Add(ids))).DrawPopups();
        await Item(cut, "Highlands").QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());
        await Item(cut, "North ridge").QuerySelector("[data-part=check]")!.ClickAsync(new());
        var before = Chosen[^1];

        if (reloads)
        {
            inHighlands = [new("eagle", "Eagle Ridge")];
            await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync("land"));
        }
        else
        {
            cut.Render(parameters => parameters.Add(select => select.ReadOnly, true));
            cut.Render(parameters => parameters.Add(select => select.ReadOnly, false));
            cut.DrawPopups();
            await cut.InvokeAsync(cut.Instance.RefreshAsync);
        }

        await Item(cut, "Cedar Flats").ClickAsync(new());

        Assert.Equal(["pine"], before);
        Assert.Equal(["cedar", "pine"], Chosen[^1]);
    }

    [Fact]
    public async Task Check_ShouldCheckWhatTheTreeShows_WhenTheAppKeepsLoadedItemsThatHoldEachOther()
    {
        // MaxSelected has the select work out the cascade itself.
        var held = new Dictionary<string, Place[]> { ["pine"] = [Places[0]] };
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails").Add(select => select.Items, Places)
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.ChildrenSelector, place => held.GetValueOrDefault(place.Id))
            .Add(select => select.LoadChildren, (place, _) => Task.FromResult<IEnumerable<Place>>(
                held[place.Id] = [.. place.Children ?? []]))
            .Add(select => select.MaxSelected, 3)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> ids) => Chosen.Add(ids))).DrawPopups();
        await Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.ClickAsync(new());

        await Item(cut, "North ridge").ClickAsync(new());

        Assert.Equal(["north", "pine", "eagle"], Chosen[^1]);
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldReadAnItemAsChosen_WhenItIsChecked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, ["pine"]));
        var field = cut.Tb().TreeSelect("Trails");

        var pine = await field.OptionAsync("North ridge", "Pine Hollow");
        var eagle = await field.OptionAsync("North ridge", "Eagle Ridge");
        var partly = await field.OptionAsync("North ridge");

        Assert.True(pine.Chosen);
        Assert.False(eagle.Chosen);
        Assert.False(partly.Chosen);
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldCheckAndUncheckItemsByTheirPaths_WhenCalled()
    {
        var cut = RenderPlaces();
        var field = cut.Tb().TreeSelect("Trails");

        await field.CheckAsync("North ridge", "Pine Hollow");
        await field.CheckAsync("North ridge", "Pine Hollow");
        Assert.Equal(["pine"], Chosen[^1]);

        await field.UncheckAsync("North ridge", "Pine Hollow");
        await field.UncheckAsync("North ridge", "Pine Hollow");

        Assert.Empty(Chosen[^1]);
        Assert.Equal(2, Chosen.Count);
    }

    [Fact]
    public async Task TreeSelectDriver_ShouldUncheckEveryRow_WhenTheHeadingIsPartlyChecked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.Value, ["pine"]));

        await cut.Tb().TreeSelect("Trails").UncheckAsync("North ridge");

        Assert.Empty(Chosen[^1]);
        Assert.Equal("false", Item(cut, "North ridge").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Check_ShouldLeaveAHeadingOutOfTheValue_WhenItemSelectableExcludesIt()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area));

        // A click on a heading's row opens or closes it, so the test checks it through its checkbox.
        Item(cut, "North ridge").QuerySelector("[data-part=check]")!.Click();

        Assert.Equal(["pine", "eagle"], Chosen[^1]);
    }

    [Fact]
    public void Check_ShouldUncheckEverythingInside_WhenAHeadingAboveAnotherIsClickedTwice()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area),
            Countries);

        Item(cut, "Highlands").QuerySelector("[data-part=check]")!.Click();
        Assert.Equal(["pine"], Chosen[^1]);
        Item(cut, "Highlands").QuerySelector("[data-part=check]")!.Click();

        Assert.Empty(Chosen[^1]);
        Assert.Equal("false", Item(cut, "Highlands").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Check_ShouldUncheckANestedHeadingOnTheFirstClick_WhenTheValueCameFromOutside()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.Value, ["pine"]), Countries);
        Assert.Equal("true", Item(cut, "Highlands").GetAttribute("aria-checked"));

        Item(cut, "Highlands").QuerySelector("[data-part=check]")!.Click();

        Assert.Empty(Chosen[^1]);
        Assert.Equal("false", Item(cut, "Highlands").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Check_ShouldReachItemsThatLoadLater_WhenAHeadingAboveThemIsChecked()
    {
        // Loaded rather than held in memory, so North ridge's trail arrives only as it opens.
        var cut = Render<TbMultiTreeSelect<Place, string>>(parameters => parameters
            .Add(select => select.Label, "Trails").Add(select => select.Items, Countries)
            .Add(select => select.KeySelector, place => place.Id).Add(select => select.ItemText, place => place.Name)
            .Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.LoadChildren,
                (place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? []))
            .Add(select => select.HasChildren, place => place.Children is not null)
            .Add(select => select.ValueChanged, (IReadOnlyList<string> ids) => Chosen.Add(ids))).DrawPopups();
        // Nothing inside Highlands has loaded yet.
        Item(cut, "Highlands").QuerySelector("[data-part=check]")!.Click();
        Assert.Empty(Chosen);
        Item(cut, "Highlands").QuerySelector("[data-part=toggle]")!.Click();
        cut.WaitForAssertion(() => Item(cut, "North ridge").QuerySelector("[data-part=toggle]")!.Click());

        cut.WaitForAssertion(() => Assert.Equal(["pine"], Chosen[^1]));
        Assert.Equal("true", Item(cut, "Highlands").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task Reset_ShouldUncheckAHeadingWhoseItemsHaventLoaded_WhenTheFormResets()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbMultiTreeSelect<Place, string>>(0);
            builder.AddAttribute(1, "Label", "Trails");
            builder.AddAttribute(2, "Items", Countries);
            builder.AddAttribute(3, "KeySelector", (Func<Place, string>)(place => place.Id));
            builder.AddAttribute(4, "ItemText", (Func<Place, string>)(place => place.Name));
            builder.AddAttribute(5, "ItemSelectable", (Func<Place, bool>)(place => !place.Area));
            builder.AddAttribute(6, "LoadChildren", (Func<Place, CancellationToken, Task<IEnumerable<Place>>>)
                ((place, _) => Task.FromResult<IEnumerable<Place>>(place.Children ?? [])));
            builder.AddAttribute(7, "HasChildren", (Func<Place, bool>)(place => place.Children is not null));
            builder.CloseComponent();
        }))).DrawPopups();
        AngleSharp.Dom.IElement Row(string name) => cut.FindAll("[role=treeitem]")
            .Single(item => item.QuerySelector("[data-part=content]")!.TextContent.Trim() == name);
        Row("Highlands").QuerySelector("[data-part=check]")!.Click();

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());
        Row("Highlands").QuerySelector("[data-part=toggle]")!.Click();
        cut.WaitForAssertion(() => Row("North ridge").QuerySelector("[data-part=toggle]")!.Click());

        cut.WaitForAssertion(() => Row("Pine Hollow"));
        Assert.Equal("false", Row("Pine Hollow").GetAttribute("aria-checked"));
        Assert.Equal("false", Row("Highlands").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Check_ShouldOfferNoCheckOnAHeading_WhenItemSelectableExcludesItAndItHoldsNothing()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area),
            [.. Places, new("closed", "Closed ridge", Area: true)]);

        Assert.Null(Item(cut, "Closed ridge").QuerySelector("[data-part=check]"));
        Assert.NotNull(Item(cut, "North ridge").QuerySelector("[data-part=check]"));
    }

    [Fact]
    public void Check_ShouldOfferNoCheckOnAnEmptyHeading_WhenHasChildrenNamesItAParent()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.HasChildren, place => place.Area),
            [.. Places, new("closed", "Closed ridge", [], true)]);

        var closed = Item(cut, "Closed ridge");
        Assert.NotNull(closed.GetAttribute("aria-expanded"));
        Assert.Null(closed.QuerySelector("[data-part=check]"));
        Assert.NotNull(Item(cut, "North ridge").QuerySelector("[data-part=check]"));
    }

    [Fact]
    public void Check_ShouldOfferNoCheckOnAHeading_WhenItemSelectableExcludesItAndCascadeChecksIsOff()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.ItemSelectable, place => !place.Area)
            .Add(select => select.CascadeChecks, false));
        var north = Item(cut, "North ridge");

        Assert.Null(north.QuerySelector("[data-part=check]"));
        Assert.Null(north.GetAttribute("aria-checked"));
        Assert.NotNull(Item(cut, "Pine Hollow").QuerySelector("[data-part=check]"));
    }

    [Fact]
    public void Check_ShouldCheckOnlyTheRowClicked_WhenCascadeChecksIsOff()
    {
        var cut = RenderPlaces(parameters => parameters.Add(select => select.CascadeChecks, false));

        Item(cut, "North ridge").Click();

        Assert.Equal(["north"], Chosen[^1]);
    }
}
