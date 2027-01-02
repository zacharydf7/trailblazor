using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class TreeViewExampleTests : DocsTest
{
    private static readonly TimeSpan Load = TimeSpan.FromSeconds(5);

    [Fact]
    public void PageStateExample_ShouldShowEveryLengthInMiles_WhenTheSwitchIsTurnedOn()
    {
        var cut = Render<TreeViewPageStateExample>();

        cut.Find("input[role=switch]").Change(true);

        var lengths = cut.Tb().Tree("Trail lengths").Texts.Where(text => text.Contains(',')).ToList();
        Assert.Equal(3, lengths.Count);
        Assert.All(lengths, text => Assert.EndsWith(" mi", text));
    }

    [Fact]
    public async Task RowVersionExample_ShouldShowTheTrailsAndItsRegionsNewCounts_WhenAHikerIsCounted()
    {
        var cut = Render<TreeViewRowVersionExample>();

        await cut.Tb().Button("Count a hiker on Cedar Flats").ClickAsync();

        Assert.Equal(["North ridge: 21", "Pine Hollow loop: 13", "Eagle Ridge traverse: 8", "River valley: 11",
            "Cedar Flats: 5", "Mill Creek: 6"], cut.Tb().Tree("Hikers today").Texts);
    }

    [Fact]
    public void LoadExample_ShouldShowTheLoadingRowThenTheChildren_WhenARowOpens()
    {
        var cut = Render<TreeViewLoadExample>();
        var tree = cut.Tb().Tree("Regions to open");

        tree.Item("North ridge").QuerySelector("[data-part=toggle]")!.Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=loading]")));
        cut.WaitForAssertion(() => Assert.Contains("North ridge loop", tree.Texts), Load);
    }

    [Fact]
    public async Task LoadAgainExample_ShouldShowTheNewTrailAndTheNewName_WhenOneIsAddedAndAnotherRenamed()
    {
        var cut = Render<TreeViewLoadAgainExample>();
        var tree = cut.Tb().Tree("Regions whose trails change");
        await tree.ExpandAsync("North ridge");

        await cut.Tb().Button("Add a trail to North ridge").ClickAsync();
        await tree.RenameAsync(["North ridge", "Pine Hollow"], "Pine Hollow loop");

        Assert.Equal(["North ridge", "Pine Hollow loop", "Eagle Ridge", "New trail 1", "River valley"], tree.Texts);
    }

    [Fact]
    public void LoadExample_ShouldOfferToTryAgainAndCountTheFailure_WhenALoadFails()
    {
        var cut = Render<TreeViewLoadExample>();
        cut.Find("input[type=checkbox]").Change(true);

        cut.Tb().Tree("Regions to open").Item("River valley").QuerySelector("[data-part=toggle]")!.Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")), Load);
        Assert.Equal("Failed loads: 1", cut.Find("output").TextContent.Trim());
        Assert.False(cut.Find("input[type=checkbox]").HasAttribute("checked"));

        cut.Find("[data-part=failed] button").Click();

        cut.WaitForAssertion(() => Assert.Contains("River valley spur", cut.Tb().Tree("Regions to open").Texts), Load);
    }

    [Fact]
    public async Task MoveExample_ShouldAddTheFirstStopToANewDay_WhenTheOpenDaysSlotIsPressed()
    {
        var cut = Render<TreeViewMoveExample>();
        var plan = cut.Tb().Tree("Trip plan");

        await cut.Tb().Button("Add a day at 1").ClickAsync();
        await plan.ExpandAsync("Day 8");
        await cut.Tb().Button("Add a stop to Day 8 at 1").ClickAsync();

        Assert.Equal(["Stop 9"], plan.Branch("Day 8").Texts);
    }

    [Fact]
    public async Task OwnMoveExample_ShouldMoveStepsAndKeepTheButtonAtAnEndFocusable_WhenItsButtonsArePressed()
    {
        var cut = Render<TreeViewOwnMoveExample>();
        var tree = cut.Tb().Tree("Hike plan");
        Assert.Empty(cut.FindAll("[data-part=handle]"));

        await Button(cut, "Move Cross the creek up").ClickAsync(new());

        Assert.Equal(["Cross the creek", "Park at the trailhead", "Climb to the saddle", "Rest"], tree.Texts);
        AssertOffButFocusable(Button(cut, "Move Cross the creek up"));

        await Button(cut, "Move Climb to the saddle down").ClickAsync(new());

        Assert.Equal(["Cross the creek", "Park at the trailhead", "Rest", "Climb to the saddle"], tree.Texts);
        AssertOffButFocusable(Button(cut, "Move Climb to the saddle down"));
        Assert.NotEqual("true", Button(cut, "Move Climb to the saddle up").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task OwnMoveExample_ShouldPutADraggedStepBeforeOrAfterItsTarget_WhenDropped()
    {
        var cut = Render<TreeViewOwnMoveExample>();
        var tree = cut.Tb().Tree("Hike plan");

        await tree.DragBeforeAsync(["Rest"], ["Park at the trailhead"]);

        Assert.Equal(["Rest", "Park at the trailhead", "Cross the creek", "Climb to the saddle"], tree.Texts);

        await tree.DragAfterAsync(["Rest"], ["Climb to the saddle"]);

        Assert.Equal(["Park at the trailhead", "Cross the creek", "Climb to the saddle", "Rest"], tree.Texts);
    }

    [Fact]
    public void OpenStateExample_ShouldKeepEachFoldersOpenStateOnIt_WhenRowsOpenAndClose()
    {
        var cut = Render<TreeViewOpenStateExample>();
        var tree = cut.Tb().Tree("Saved maps");
        Assert.Contains("Pine Hollow loop", tree.Texts);

        tree.Item("Backpacking").QuerySelector("[data-part=toggle]")!.Click();
        tree.Item("Day hikes").QuerySelector("[data-part=toggle]")!.Click();

        Assert.Equal("Open: Backpacking", cut.Find(".tb-text").TextContent.Trim());
        Assert.Contains("High peaks", tree.Texts);
        Assert.DoesNotContain("Pine Hollow loop", tree.Texts);
    }

    [Fact]
    public void EmptyExample_ShouldShowTheDefaultMessageAndItsOwnContent_WhenThereAreNoRows()
    {
        var cut = Render<TreeViewEmptyExample>();

        var messages = cut.FindAll("[data-part=empty]");

        Assert.Equal(2, messages.Count);
        Assert.False(string.IsNullOrWhiteSpace(messages[0].TextContent));
        Assert.Contains("Regions you save show here.", messages[1].TextContent);
    }

    [Fact]
    public void EmptyExample_ShouldShowTheRow_WhenARegionIsSaved()
    {
        var cut = Render<TreeViewEmptyExample>();

        Button(cut, "Save a region").Click();

        Assert.Equal(["North ridge"], cut.Tb().Tree("Saved regions").Texts);
    }

    [Fact]
    public void ReloadExample_ShouldKeepTheOpenAndSelectedRows_WhenTheFoldersAreLoadedAgain()
    {
        var cut = Render<TreeViewReloadExample>();
        var tree = cut.Tb().Tree("Shared folders");
        tree.Item("Guides").QuerySelector("[data-part=toggle]")!.Click();
        tree.Item("Guides", "Trail guide").Click();

        Button(cut, "Reload").Click();

        Assert.Equal("Loaded 2 times.", cut.Find("output").TextContent.Trim());
        Assert.Equal(["Guides", "Trail guide", "Bird guide", "Permits"], tree.Texts);
        Assert.Equal("true", tree.Item("Guides", "Trail guide").GetAttribute("aria-selected"));
    }

    [Fact]
    public void FlatExample_ShouldNestEachPlaceUnderItsParent_WhenRendered()
    {
        var cut = Render<TreeViewFlatExample>();

        var tree = cut.Tb().Tree("Park map");

        Assert.Equal(["North ridge", "Pine Hollow loop", "Eagle Ridge traverse", "River valley", "Cedar Flats"],
            tree.Texts);
        Assert.Equal("2", tree.Item("North ridge", "Pine Hollow loop").GetAttribute("aria-level"));
    }

    [Fact]
    public void MultipleExample_ShouldHoldEveryChosenRow_WhenARowIsAddedWithCtrl()
    {
        var cut = Render<TreeViewMultipleExample>();
        var tree = cut.Tb().Tree("Regions to visit");

        tree.Item("North ridge").Click();
        tree.Item("High peaks").Click(new() { CtrlKey = true });

        Assert.Equal("Chosen: 2", cut.Find("output").TextContent.Trim());
    }

    [Fact]
    public void DisabledExample_ShouldTurnOffOnlyTheClosedRow_WhenRendered()
    {
        var cut = Render<TreeViewDisabledExample>();

        var tree = cut.Tb().Tree("Open and closed regions");

        Assert.Equal("true", tree.Item("River valley").GetAttribute("aria-disabled"));
        Assert.Null(tree.Item("North ridge").GetAttribute("aria-disabled"));
    }

    [Fact]
    public void TemplateExample_ShouldDrawItsOwnContentAndKeepTheText_WhenRendered()
    {
        var cut = Render<TreeViewTemplateExample>();

        var tree = cut.Tb().Tree("Regions and hours");

        Assert.Equal(["North ridge", "River valley"], tree.Texts);
        Assert.Contains("Open 8 to 6", tree.Item("North ridge").TextContent);
    }

    [Theory]
    [InlineData("f"), InlineData("F")]
    public void TypeAheadExample_ShouldLeaveTheLetterToThePage_WhenTheTreesTypeAheadIsOff(string key)
    {
        var cut = Render<TreeViewTypeAheadExample>();

        cut.Find("[aria-label='Regions to flag']").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.Contains("Flags: 1", cut.Find("output").TextContent);
        Assert.True(cut.Find("[aria-label='Regions to flag']").HasAttribute("data-no-typeahead"));
        Assert.False(cut.Find("[aria-label='Regions to find']").HasAttribute("data-no-typeahead"));
    }

    [Fact]
    public async Task IndependentChecksExample_ShouldCheckOnlyTheParent_WhenItIsChecked()
    {
        var cut = Render<TreeViewIndependentChecksExample>();
        var tree = cut.Tb().Tree("Gear to pack");

        await tree.CheckAsync("Kitchen kit");

        Assert.Equal("true", tree.Item("Kitchen kit").GetAttribute("aria-checked"));
        Assert.Equal("false", tree.Item("Kitchen kit", "Stove").GetAttribute("aria-checked"));
    }

    [Fact]
    public void LabelsExample_ShouldUseItsOwnWords_WhenALoadFails()
    {
        var cut = Render<TreeViewLabelsExample>();

        cut.Tb().Tree("Regions on the old map").Item("North ridge").QuerySelector("[data-part=toggle]")!.Click();

        cut.WaitForAssertion(() =>
            Assert.Contains("Reading the old map...", cut.Find("[data-part=loading]").TextContent));
        cut.WaitForAssertion(() =>
            Assert.Contains("The old map wouldn't load.", cut.Find("[data-part=failed]").TextContent), Load);
        Assert.Contains("Ask again", cut.Find("[data-part=failed] button").TextContent);
    }

    [Fact]
    public async Task FilterDescendantsExample_ShouldKeepEveryTrailInAMatchingRegion_WhenARegionIsTyped()
    {
        var cut = Render<TreeViewFilterDescendantsExample>();

        var tree = cut.Tb().Tree("Regions and their trails");

        await cut.Tb().TextField("Find a region or trail").EnterAsync("river");
        await tree.ExpandAsync("River valley");

        Assert.Equal(["River valley", "Cedar Flats", "Fern Gully"], tree.Texts);
    }

    [Fact]
    public void RowClassExample_ShouldMarkAndNameOnlyTheClosedTrail_WhenRendered()
    {
        var cut = Render<TreeViewRowClassExample>();

        var closed = Assert.Single(cut.FindAll(".closed-trail"));

        Assert.Equal("place-3", closed.Id);
        Assert.Equal("Eagle Ridge traverse, closed", closed.GetAttribute("data-text"));
    }

    [Fact]
    public void ContentExample_ShouldOpenTheWeather_WhenItsButtonIsPressed()
    {
        var cut = Render<TreeViewContentExample>();

        Button(cut, "Show the weather").Click();

        Assert.Contains("Clear until the afternoon", cut.Markup);
        Assert.Equal("true", cut.Tb().Tree("Trip notes").Item("Weather").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task ContextMenuExample_ShouldActOnTheRowItOpenedOn_WhenAnItemIsChosen()
    {
        var cut = Render<TreeViewContextMenuExample>();
        var menu = cut.Tb().ContextMenu("Folder actions");

        await menu.On("2").ChooseAsync("Delete Ridge maps");
        Assert.Equal(["Maps", "Lake maps", "Permits", "Fishing"], cut.Tb().Tree("Trip folders").Texts);

        await menu.ChooseAsync("New folder");
        Assert.Equal(["Maps", "Lake maps", "Permits", "Fishing", "New folder 6"],
            cut.Tb().Tree("Trip folders").Texts);
    }

    [Fact]
    public void ComponentPage_ShouldGroupTheKeysAndKeepFeaturesOutOfAccessibility_WhenShowingTheTreeView()
    {
        var cut = ComponentPage("tree-view");
        var accessibility = cut.Find("ul[aria-label=Accessibility]").TextContent;

        Assert.Contains("Moving rows", cut.Markup);
        Assert.Contains("ExpandAllAsync", cut.Find("ul[aria-label='Testing tips']").TextContent);
        Assert.DoesNotContain("OnMove", accessibility);
        Assert.DoesNotContain("InsertTemplate", accessibility);
    }

    // Off, but still a tab stop, so focus stays on it when the step reaches an end.
    private static void AssertOffButFocusable(IElement button)
    {
        Assert.Equal("true", button.GetAttribute("aria-disabled"));
        Assert.False(button.HasAttribute("disabled"));
    }
}
