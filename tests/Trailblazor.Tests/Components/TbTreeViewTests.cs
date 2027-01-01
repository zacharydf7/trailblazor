using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbTreeViewTests : BunitContext
{
    private readonly List<IReadOnlyCollection<int>> _expandedChanges = [];
    private readonly List<IReadOnlyCollection<int>> _selectedChanges = [];
    private readonly List<IReadOnlyCollection<int>> _checkedChanges = [];
    private readonly List<string> _activated = [];

    public TbTreeViewTests()
    {
        this.AddTrailblazor();
    }

    private sealed record Place(int Id, string Name, int? ParentId = null, IReadOnlyList<Place>? Children = null)
    {
        public override string ToString() => Name;
    }

    // A filter as a page writes one: a method reading search text that changes.
    private sealed class Search
    {
        public string Text { get; set; } = "";

        public bool Matches(Place place) => place.Name == Text;
    }

    // North (1) holds Ridge (2), which holds Summit (3), and Pass (6); South (4) holds Lake (5).
    private static IReadOnlyList<Place> Nested =>
    [
        new(1, "North", Children: [new(2, "Ridge", Children: [new(3, "Summit")]), new(6, "Pass")]),
        new(4, "South", Children: [new(5, "Lake")]),
    ];

    private static IReadOnlyList<Place> Flat =>
    [
        new(3, "Summit", 2), new(1, "North"), new(2, "Ridge", 1), new(4, "South"), new(5, "Lake", 4),
        new(6, "Lost", 99),
    ];

    [Fact]
    public async Task Rows_ShouldCountTheUsersFinishedHandlers_WhenClickedToggledOrChecked()
    {
        var cut = RenderPlaces([new(1, "North", Children: [new(2, "Ridge")])],
            parameters => parameters.Add(tree => tree.Checkable, true));
        var before = cut.Find("[role=tree]").GetAttribute("data-commits");

        await cut.Find("[role=treeitem] [data-part=toggle]").ClickAsync(new());
        await cut.Find("[role=treeitem]").ClickAsync(new() { Detail = 1 });
        await cut.Find("[role=treeitem] [data-part=check]").ClickAsync(new());
        await cut.Find("[role=treeitem]").DoubleClickAsync(new());

        Assert.Equal(("0", "4"), (before, cut.Find("[role=tree]").GetAttribute("data-commits")));
    }

    [Fact]
    public async Task Rows_ShouldCountAFinishedDrop_WhenARowIsDroppedOntoAnother()
    {
        var moves = 0;
        var cut = RenderPlaces([new(1, "North"), new(2, "South")],
            parameters => parameters.Add(tree => tree.OnMove, (TreeMove<Place> _) => moves++));

        await cut.Tb().Tree("Places").DragBeforeAsync(["South"], ["North"]);

        Assert.Equal((1, "1"), (moves, cut.Find("[role=tree]").GetAttribute("data-commits")));
    }

    [Fact]
    public void Render_ShouldShowTheRootsClosedWithTheirTreePlaces_WhenGivenNestedItems()
    {
        var cut = RenderPlaces(Nested);

        Assert.Equal(["North", "South"], Texts(cut));
        var north = Row(cut, "1");
        Assert.Equal(["1", "2", "1", "false"], new[] { "aria-level", "aria-setsize", "aria-posinset", "aria-expanded" }
            .Select(north.GetAttribute));
        Assert.Equal("0", north.GetAttribute("tabindex"));
        Assert.Equal("-1", Row(cut, "4").GetAttribute("tabindex"));
    }

    [Fact]
    public void Render_ShouldPlaceEachItemUnderItsParent_WhenGivenAFlatList()
    {
        var cut = RenderPlaces(Flat, parameters => parameters
            .Add(tree => tree.ParentKeySelector, place => place.ParentId).Add(tree => tree.InitialExpandDepth, 3),
            nested: false);

        Assert.Equal(["North", "Ridge", "Summit", "South", "Lake", "Lost"], Texts(cut));
        Assert.Equal("3", Row(cut, "3").GetAttribute("aria-level"));
        Assert.Equal("1", Row(cut, "6").GetAttribute("aria-level"));
    }

    [Fact]
    public void Render_ShouldGiveAnEmptyParentAToggle_WhenHasChildrenNamesItInAFlatList()
    {
        var cut = RenderPlaces([new(1, "North"), new(2, "Ridge", 1), new(4, "South")], parameters => parameters
            .Add(tree => tree.ParentKeySelector, place => place.ParentId)
            .Add(tree => tree.HasChildren, place => place.ParentId is null).Add(tree => tree.ExpandedKeys, [1, 4]),
            nested: false);

        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-expanded"));
        Assert.Null(Row(cut, "2").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Render_ShouldNameALeafsToggleSpaceApartFromAParentsToggle_WhenCalled()
    {
        var cut = RenderPlaces([new(1, "North"), new(2, "Ridge", 1), new(4, "South")], parameters => parameters
            .Add(tree => tree.ParentKeySelector, place => place.ParentId)
            .Add(tree => tree.HasChildren, place => place.ParentId is null).Add(tree => tree.ExpandedKeys, [1]),
            nested: false);

        Assert.NotNull(Row(cut, "4").QuerySelector(":scope > [data-part=toggle]"));
        Assert.NotNull(Row(cut, "2").QuerySelector(":scope > [data-part=toggle-space]"));
        Assert.Null(Row(cut, "2").QuerySelector(":scope > [data-part=toggle]"));
    }

    [Fact]
    public void Render_ShouldThrowNamingTheKey_WhenTwoItemsShareOne()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => RenderPlaces([new(1, "North"), new(1, "Copy")]));

        Assert.Contains("key 1", failure.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenItsItemsArentItsKeysAndItHasNoKeySelector()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbTreeView<Place, int>>(parameters =>
            parameters.Add(tree => tree.Items, [new Place(1, "North")]).Add(tree => tree.AriaLabel, "Places")));

        Assert.Equal("TbTreeView needs a KeySelector when its items aren't their own keys.", failure.Message);
    }

    [Fact]
    public void Render_ShouldThrowNamingTheType_WhenAParentKeyIsntTheTreesKeyType()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => RenderPlaces([new(1, "A"), new(2, "B", 1)],
            parameters => parameters.Add(tree => tree.ParentKeySelector, place => (long?)place.ParentId),
            nested: false));

        Assert.Equal("TbTreeView's ParentKeySelector must give a key of type Int32 or null for a root, but gave a "
            + "Int64.", failure.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenParentsLeadBackToThemselves()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => RenderPlaces([new(1, "A", 2), new(2, "B", 1)],
            parameters => parameters.Add(tree => tree.ParentKeySelector, place => place.ParentId), nested: false));

        Assert.Contains("lead back", failure.Message);
    }

    [Fact]
    public void Toggle_ShouldShowTheChildrenAndRaiseTheKeys_WhenClicked()
    {
        var cut = RenderPlaces(Nested);

        Toggle(cut, "1");

        Assert.Equal(["North", "Ridge", "Pass", "South"], Texts(cut));
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal([1], _expandedChanges.Single());
    }

    [Fact]
    public void Render_ShouldKeepTheOpenAndSelectedRows_WhenTheItemsAreReplacedWithNewInstances()
    {
        var cut = RenderPlaces(Nested);
        Toggle(cut, "1");
        Row(cut, "2").Click();

        cut.Render(parameters => parameters.Add(tree => tree.Items, Nested));

        Assert.Equal(["North", "Ridge", "Pass", "South"], Texts(cut));
        Assert.Equal("true", Row(cut, "2").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Click_ShouldSelectItsRow_WhenTheItemsWereReplacedWithNewInstancesAfterTheRowWasFound()
    {
        var cut = RenderPlaces(Nested);
        // FindAll keeps the row as it was rendered before the new items arrive, which is the row a click already on
        // its way targets. Find would look the row up again when it's clicked.
        var row = cut.FindAll("[role=treeitem][data-key='4']").Single();

        cut.Render(parameters => parameters.Add(tree => tree.Items, Nested));
        row.Click();

        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Click_ShouldSelectOneRow_WhenTheModeIsSingle()
    {
        var cut = RenderPlaces(Nested);

        Row(cut, "1").Click();
        Row(cut, "4").Click();

        Assert.Equal([[1], [4]], _selectedChanges);
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Click_ShouldAddWithCtrlAndRangeWithShift_WhenTheModeIsMultiple()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));

        Row(cut, "1").Click();
        Row(cut, "4").Click(new() { ShiftKey = true });
        Assert.Equal([1, 2, 4, 6], _selectedChanges.Last().Order());
        Row(cut, "5").Click(new() { CtrlKey = true });

        Assert.Equal([1, 2, 4, 5, 6], _selectedChanges.Last().Order());
        Assert.Equal("true", cut.Find("[role=tree]").GetAttribute("aria-multiselectable"));
    }

    [Fact]
    public async Task SelectAll_ShouldReadOutHowManyRowsAreSelected_WhenEveryRowIsChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));

        await cut.InvokeAsync(() => Events().OnKey("1", "SelectAll", false, true));

        host.WaitForAssertion(() => Assert.Equal(["5 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Extend_ShouldReadOutHowManyRowsAreSelected_WhenARangeAddsSeveral()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));
        Row(cut, "1").Click();

        await cut.InvokeAsync(() => Events().OnKey("1", "Last", true, false));

        Assert.Equal([1, 2, 4, 5, 6], _selectedChanges.Last().Order());
        host.WaitForAssertion(() => Assert.Equal(["5 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Select_ShouldReadNothingOut_WhenOneRowChanges()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));
        Row(cut, "1").Click();
        Row(cut, "4").Click();

        await cut.InvokeAsync(() => Events().OnKey("4", "Next", true, false));

        Assert.Equal([4, 5], _selectedChanges.Last().Order());
        Assert.Empty(host.FindAll("[role=status] p"));
    }

    [Fact]
    public void Labels_ShouldWordTheSelectedCount_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.Labels, new TreeViewLabels { SelectedCount = "Picked: {0}" }));
        Row(cut, "1").Click();

        Row(cut, "6").Click(new() { ShiftKey = true });

        host.WaitForAssertion(() => Assert.Equal(["Picked: 3"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Extend_ShouldStartFromTheRowItLeft_WhenTheRowLastChosenIsInsideAClosedRow()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));
        Row(cut, "2").Click();
        await cut.InvokeAsync(() => Events().OnKey("1", "ArrowLeft", false, false));

        await cut.InvokeAsync(() => Events().OnExtend("4", "1"));

        Assert.Equal([1, 4], _selectedChanges.Last().Order());
    }

    [Fact]
    public async Task ShiftClick_ShouldSelectJustThatRow_WhenTheRowLastChosenIsInsideAClosedRow()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode,
            SelectionMode.Multiple).Add(tree => tree.InitialExpandDepth, 1));
        Row(cut, "2").Click();
        await cut.InvokeAsync(() => Events().OnKey("1", "ArrowLeft", false, false));

        Row(cut, "4").Click(new() { ShiftKey = true });

        Assert.Equal([4], _selectedChanges.Last().Order());
    }

    [Fact]
    public void Click_ShouldLeaveARowUnselected_WhenItIsntSelectable()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ItemSelectable,
            place => place.Children is null));

        Row(cut, "1").Click();

        Assert.Empty(_selectedChanges);
        Assert.Null(Row(cut, "1").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Check_ShouldCheckEveryRowInsideAndShowParentsAsMixed_WhenARowIsChecked()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.InitialExpandDepth, 3));

        Check(cut, "2");

        Assert.Equal([2, 3], _checkedChanges.Single().Order());
        Assert.Equal("true", Row(cut, "3").GetAttribute("aria-checked"));
        Assert.Equal("mixed", Row(cut, "1").GetAttribute("aria-checked"));
        Check(cut, "5");
        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Check_ShouldCheckOnlyTheRow_WhenChecksDontCascade()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.CascadeChecks, false));

        Check(cut, "1");

        Assert.Equal([1], _checkedChanges.Single());
    }

    [Fact]
    public void Tree_ShouldBeANamedGroupThatItsDriverFinds_WhenItHasNoRows()
    {
        var cut = RenderPlaces([]);

        Assert.Equal("group", cut.Find(".tb-tree").GetAttribute("role"));
        Assert.Empty(cut.Tb().Tree().Texts);
    }

    [Fact]
    public void Tree_ShouldShowNoMessageButStayANamedGroup_WhenShowEmptyIsOff()
    {
        var cut = RenderPlaces([], parameters => parameters.Add(tree => tree.ShowEmpty, false));

        Assert.Empty(cut.FindAll("[data-part=empty]"));
        var tree = cut.Find(".tb-tree");
        Assert.Equal(("group", "Places"), (tree.GetAttribute("role"), tree.GetAttribute("aria-label")));
    }

    [Fact]
    public void Tree_ShouldLeaveOutMultiselectable_WhenItHasNoRows()
    {
        var cut = RenderPlaces([], parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple));

        Assert.False(cut.Find(".tb-tree").HasAttribute("aria-multiselectable"));
    }

    [Fact]
    public void Check_ShouldLeaveAChildUnchecked_WhenChecksDontCascade()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.CascadeChecks, false).Add(tree => tree.InitialExpandDepth, 1));

        Check(cut, "1");

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-checked"));
        Assert.Equal("false", Row(cut, "2").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Filter_ShouldShowTheMatchesInsideTheirOpenParents_WhenSet()
    {
        var cut = RenderPlaces(Nested,
            parameters => parameters.Add(tree => tree.Filter, place => place.Name == "Summit"));

        Assert.Equal(["North", "Ridge", "Summit"], Texts(cut));
        Assert.Contains("tb-tree__item--match", Row(cut, "3").ClassList);
        Assert.Empty(_expandedChanges);
    }

    [Fact]
    public void Filter_ShouldKeepTheRowsInsideAMatch_WhenFilterKeepsDescendants()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Filter, place => place.Name == "South")
            .Add(tree => tree.FilterKeepsDescendants, true).Add(tree => tree.InitialExpandDepth, 1));

        Assert.Equal(["South", "Lake"], Texts(cut));
    }

    [Fact]
    public void Render_ShouldGiveEachRowItsOwnKey_WhenPlainItemsAreTheirOwnKeys()
    {
        var cut = Render<TbTreeView<Trailhead, Trailhead>>(parameters => parameters
            .Add(tree => tree.AriaLabel, "Trailheads")
            .Add(tree => tree.Items, [new Trailhead("North"), new Trailhead("South")])
            .Add(tree => tree.ItemText, trailhead => trailhead.Name));

        var keys = cut.FindAll("[role=treeitem]").Select(row => row.GetAttribute("data-key")).ToList();

        Assert.Equal(2, keys.Distinct().Count());
    }

    [Fact]
    public void Render_ShouldGiveEachRowItsOwnKey_WhenTwoKeysHaveTheSameText()
    {
        var cut = Render<TbTreeView<Place, object>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.Items, [new Place(1, "North"), new Place(2, "South")])
            .Add(tree => tree.KeySelector, place => place.Id == 2 ? "1" : place.Id));

        var keys = cut.FindAll("[role=treeitem]").Select(row => row.GetAttribute("data-key")).ToList();

        Assert.Equal("1", keys[0]);
        Assert.NotEqual(keys[0], keys[1]);
    }

    // A plain class, whose text is its type's name, so its rows need made-up keys.
    private sealed class Trailhead(string name)
    {
        public string Name { get; } = name;
    }

    [Fact]
    public async Task Expand_ShouldLoadTheChildrenAndShowLoadingMeanwhile_WhenTheyLoadLazily()
    {
        var load = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.LoadChildren, (_, _) => load.Task), nested: false);

        Toggle(cut, "1");
        Assert.Single(cut.FindAll("[data-part=loading]"));
        await cut.InvokeAsync(() => load.SetResult([new(2, "Ridge")]));

        cut.WaitForAssertion(() => Assert.Equal(["North", "Ridge"], Texts(cut)));
        Assert.Empty(cut.FindAll("[data-part=loading]"));
    }

    [Fact]
    public async Task Toggle_ShouldTakeASecondClick_WhenFoundBeforeTheChildrenLoaded()
    {
        var load = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.LoadChildren, (_, _) => load.Task), nested: false);
        var toggle = Row(cut, "1").QuerySelector("[data-part=toggle]")!;

        toggle.Click();
        await cut.InvokeAsync(() => load.SetResult([new(2, "Ridge")]));
        cut.WaitForAssertion(() => Assert.Equal(["North", "Ridge"], Texts(cut)));
        toggle.Click();

        Assert.Equal(["North"], Texts(cut));
    }

    [Fact]
    public async Task Expand_ShouldLoadAgain_WhenTheRowReopensBeforeItsCancelledLoadEnds()
    {
        var loads = new List<TaskCompletionSource<IEnumerable<Place>>>();
        var failures = new List<Exception>();
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.OnLoadFailed, (Exception failure) => failures.Add(failure))
            .Add(tree => tree.LoadChildren, (_, _) =>
            {
                loads.Add(new TaskCompletionSource<IEnumerable<Place>>());
                return loads[^1].Task;
            }), nested: false);
        Toggle(cut, "1");
        Toggle(cut, "1");
        Toggle(cut, "1");

        // The first load ignored its token and ends with a provider's own error for the cancel.
        await cut.InvokeAsync(() => loads[0].SetException(new InvalidOperationException("Cancelled upstream")));
        cut.WaitForAssertion(() => Assert.Equal(2, loads.Count));
        Assert.Single(cut.FindAll("[data-part=loading]"));
        await cut.InvokeAsync(() => loads[1].SetResult([new(2, "Ridge")]));

        cut.WaitForAssertion(() => Assert.Equal(["North", "Ridge"], Texts(cut)));
        Assert.Empty(failures);
    }

    [Fact]
    public async Task Expand_ShouldOfferToRetryAndReportTheError_WhenLoadingFails()
    {
        var failures = new List<Exception>();
        var attempts = 0;
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.OnLoadFailed, (Exception failure) => failures.Add(failure))
            .Add(tree => tree.LoadChildren, (_, _) => ++attempts == 1
                ? Task.FromException<IEnumerable<Place>>(new InvalidOperationException("Offline"))
                : Task.FromResult<IEnumerable<Place>>([new(2, "Ridge")])), nested: false);

        Toggle(cut, "1");
        Assert.Equal("Offline", Assert.Single(failures).Message);
        await cut.InvokeAsync(() => cut.Find("[data-part=failed] button").Click());

        cut.WaitForAssertion(() => Assert.Equal(["North", "Ridge"], Texts(cut)));
    }

    [Fact]
    public void Expand_ShouldSayTheLoadFailed_WhenLoadingFails()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces([new(1, "North")], parameters => parameters.Add(tree => tree.LoadChildren,
            (_, _) => Task.FromException<IEnumerable<Place>>(new InvalidOperationException("Offline"))), nested: false);

        Toggle(cut, "1");

        announcer.WaitForAssertion(() =>
            Assert.Equal("Couldn't load these items.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task ExpandAll_ShouldOpenEveryParent_WhenNoDepthIsGiven()
    {
        var cut = RenderPlaces(Nested);

        await cut.InvokeAsync(() => cut.Instance.ExpandAllAsync());

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South", "Lake"], Texts(cut));
        await cut.InvokeAsync(() => cut.Instance.CollapseAllAsync());
        Assert.Equal(["North", "South"], Texts(cut));
    }

    [Fact]
    public async Task ExpandAsync_ShouldOpenTheRowAndTheRowsItSitsIn_WhenGivenADeepKey()
    {
        var cut = RenderPlaces(Nested);

        await cut.InvokeAsync(() => cut.Instance.ExpandAsync(2));

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South"], Texts(cut));
    }

    [Fact]
    public async Task Keys_ShouldOpenCloseActivateAndCheck_WhenTheBrowserReportsThem()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true));
        var events = Events();

        await cut.InvokeAsync(() => events.OnKey("1", "ArrowRight", false, false));
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => events.OnKey("1", "ArrowLeft", false, false));
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => events.OnKey("1", "*", false, false));
        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => events.OnKey("4", "Enter", false, false));
        await cut.InvokeAsync(() => events.OnKey("4", " ", false, false));

        Assert.Equal(["South"], _activated);
        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task OnKey_ShouldSelectTheRowFocusMovedTo_WhenSelectionFollowsFocus()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionFollowsFocus, true));

        await cut.InvokeAsync(() => Events().OnKey("4", "Follow", false, false));

        Assert.Equal([4], _selectedChanges.Single());
        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-selected"));
        Assert.Equal("", cut.Find("[role=tree]").GetAttribute("data-follows-focus"));
    }

    [Theory]
    [InlineData(SelectionMode.Single, false, false)]
    [InlineData(SelectionMode.Multiple, true, false)]
    [InlineData(SelectionMode.Single, true, true)]
    public async Task OnKey_ShouldLeaveTheSelection_WhenFocusMovesWithoutFollowingASingleSelection(SelectionMode mode,
        bool follows, bool disabled)
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, mode)
            .Add(tree => tree.SelectionFollowsFocus, follows).Add(tree => tree.Disabled, disabled));

        await cut.InvokeAsync(() => Events().OnKey("4", "Follow", false, false));

        Assert.Empty(_selectedChanges);
        Assert.Null(cut.Find("[role=tree]").GetAttribute("data-follows-focus"));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "")]
    public void Render_ShouldTellTheBrowserWhetherTypingFindsRows_WhenGivenTypeAhead(bool typeAhead, string? expected)
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.TypeAhead, typeAhead));

        Assert.Equal(expected, cut.Find("[role=tree]").GetAttribute("data-no-typeahead"));
    }

    [Fact]
    public async Task OnKey_ShouldOpenAndCloseARowWithChildren_WhenEnterIsPressedInATreeWithNoOnActivate()
    {
        var cut = RenderPlaces(Nested, activates: false);

        await cut.InvokeAsync(() => Events().OnKey("4", "Enter", false, false));
        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => Events().OnKey("4", "Enter", false, false));

        Assert.Equal("false", Row(cut, "4").GetAttribute("aria-expanded"));
        Assert.Equal([4], _selectedChanges[^1]);
    }

    [Fact]
    public async Task Activate_ShouldLeaveTheRowAsItIs_WhenEnterOrADoubleClickRunsAnOnActivateThatWaits()
    {
        // The app's handler waits, as one that opens a dialog does, and the row was open before it.
        var answer = new TaskCompletionSource();
        var cut = RenderPlaces(Nested, onActivate: async place =>
        {
            _activated.Add(place.Name);
            await answer.Task;
        });
        Toggle(cut, "1");
        var changes = _expandedChanges.Count;

        var enter = cut.InvokeAsync(() => Events().OnKey("1", "Enter", false, false));
        var doubleClick = Row(cut, "1").DoubleClickAsync(new());
        answer.SetResult();
        await enter;
        await doubleClick;

        Assert.Equal(["North", "North"], _activated);
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(changes, _expandedChanges.Count);
    }

    [Fact]
    public async Task OnKey_ShouldOpenAParentRowThatCantBeSelectedBeforeItsOnActivateRuns_WhenEnterIsPressed()
    {
        var answer = new TaskCompletionSource();
        IRenderedComponent<TbTreeView<Place, int>>? tree = null;
        var cut = tree = RenderPlaces(Nested,
            parameters => parameters.Add(places => places.SelectionMode, SelectionMode.None), onActivate: async place =>
            {
                _activated.Add($"{place.Name} while {Row(tree!, "1").GetAttribute("aria-expanded")}");
                await answer.Task;
            });

        var enter = cut.InvokeAsync(() => Events().OnKey("1", "Enter", false, false));
        answer.SetResult();
        await enter;

        // A click opens such a row, so Enter does too, and it has opened by the time the app hears of it.
        Assert.Equal(["North while true"], _activated);
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Single(_expandedChanges);

        await cut.InvokeAsync(() => Events().OnKey("1", "Enter", false, false));

        Assert.Equal(["North while true", "North while false"], _activated);
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task OnKey_ShouldOpenTheRowAndKeepTheTabStop_WhenADragRestsOnIt()
    {
        var cut = RenderPlaces(Nested);
        await cut.InvokeAsync(() => Events().OnFocus("4"));

        await cut.InvokeAsync(() => Events().OnKey("1", "Open", false, false));

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal("0", Row(cut, "4").GetAttribute("tabindex"));
        Assert.Equal("-1", Row(cut, "1").GetAttribute("tabindex"));
    }

    [Fact]
    public void Click_ShouldOpenAndCloseAParentRow_WhenTheRowCantBeSelected()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.None));

        Row(cut, "1").Click(new() { Detail = 1 });
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Row(cut, "1").Click(new() { Detail = 1 });

        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Click_ShouldLeaveADisabledParentRowClosed_WhenTheRowCantBeSelected()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.None)
            .Add(tree => tree.ItemDisabled, place => place.Id == 1));

        Row(cut, "1").Click(new() { Detail = 1 });

        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
    }

    [Theory]
    [InlineData("Click"), InlineData("Enter")]
    public async Task Row_ShouldCheckAndUncheckItself_WhenRowsOnlyCheckAndItHasNoChildren(string gesture)
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.None)
            .Add(tree => tree.Checkable, true).Add(tree => tree.InitialExpandDepth, 1), activates: false);

        await PressAsync(cut, "5", gesture);
        await PressAsync(cut, "5", gesture);

        Assert.Equal([[4, 5], []], _checkedChanges.Select(keys => keys.Order().ToArray()));
    }

    // A parent row closes instead, a disabled row stays as it is, and with an OnActivate only the box and Space check.
    [Theory]
    [InlineData("Click", "parent"), InlineData("Click", "disabled"), InlineData("Click", "activates")]
    [InlineData("Enter", "parent"), InlineData("Enter", "disabled"), InlineData("Enter", "activates")]
    public async Task Row_ShouldStayUnchecked_WhenAClickOrEnterDoesSomethingElseOrNothingThere(string gesture,
        string row)
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.None)
            .Add(tree => tree.Checkable, true).Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.ItemDisabled, place => row == "disabled" && place.Id == 5),
            activates: row == "activates");

        await PressAsync(cut, row == "parent" ? "1" : "5", gesture);

        Assert.Empty(_checkedChanges);
        Assert.Equal(row == "parent" ? "false" : "true", Row(cut, "1").GetAttribute("aria-expanded"));
    }

    private async Task PressAsync(IRenderedComponent<TbTreeView<Place, int>> cut, string key, string gesture)
    {
        if (gesture == "Enter")
        {
            await cut.InvokeAsync(() => Events().OnKey(key, "Enter", false, false));
        }
        else
        {
            await Row(cut, key).ClickAsync(new() { Detail = 1 });
        }
    }

    [Theory]
    [InlineData("Enter", true), InlineData("Enter", false)]
    [InlineData("DoubleClick", true), InlineData("DoubleClick", false)]
    [InlineData("Click", true)]
    public async Task DisabledParentRow_ShouldStayAsItIs_WhenEnterADoubleClickOrAClickReachesIt(string gesture,
        bool activates)
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ItemDisabled, place => place.Id == 1),
            activates: activates);

        switch (gesture)
        {
            case "Enter":
                await cut.InvokeAsync(() => Events().OnKey("1", "Enter", false, false));
                break;
            case "DoubleClick":
                Row(cut, "1").DoubleClick();
                break;
            default:
                Row(cut, "1").Click(new() { Detail = 1 });
                break;
        }

        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Empty(_expandedChanges);
        Assert.Empty(_activated);
    }

    [Fact]
    public async Task DisabledParentRow_ShouldOpenAndClose_WhenItsChevronOrTheArrowKeysAreUsed()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ItemDisabled, place => place.Id == 1));

        Toggle(cut, "1");
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Toggle(cut, "1");
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => Events().OnKey("1", "ArrowRight", false, false));
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        await cut.InvokeAsync(() => Events().OnKey("1", "ArrowLeft", false, false));

        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void DoubleClick_ShouldOpenAParentRowThatCantBeSelectedOnce_WhenItsClicksComeFirst()
    {
        var cut = RenderPlaces(Nested,
            parameters => parameters.Add(tree => tree.ItemSelectable, place => place.Id != 1));

        Row(cut, "1").Click(new() { Detail = 1 });
        Row(cut, "1").Click(new() { Detail = 2 });
        Row(cut, "1").DoubleClick();

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Single(_expandedChanges);
        Assert.Equal(["North"], _activated);
    }

    [Fact]
    public void DoubleClick_ShouldOpenARowWithChildrenAndLeaveALeaf_WhenTheTreeHasNoOnActivate()
    {
        var cut = RenderPlaces(Nested, activates: false);

        Row(cut, "1").DoubleClick();
        Row(cut, "6").DoubleClick();

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.DoesNotContain(_expandedChanges, keys => keys.Contains(6));
    }

    [Fact]
    public void DoubleClick_ShouldActivateARowWithoutOpeningOrClosingIt_WhenTheTreeHasAnOnActivate()
    {
        var cut = RenderPlaces(Nested);

        Row(cut, "4").DoubleClick();
        Toggle(cut, "1");
        Row(cut, "1").DoubleClick();
        Row(cut, "6").DoubleClick();

        Assert.Equal("false", Row(cut, "4").GetAttribute("aria-expanded"));
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(["South", "North", "Pass"], _activated);
    }

    [Fact]
    public async Task OnKey_ShouldActivateTheRowAtOnce_WhenEnterOpensChildrenThatAreStillLoading()
    {
        // The row can't be selected, so Enter opens it even though the tree has an OnActivate.
        var load = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.SelectionMode, SelectionMode.None)
            .Add(tree => tree.LoadChildren, (_, _) => load.Task), nested: false);

        var enter = cut.InvokeAsync(() => Events().OnKey("1", "Enter", false, false));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-part=loading]")));
        Assert.Equal(["North"], _activated);
        await cut.InvokeAsync(() => load.SetResult([]));
        await enter;
    }

    [Fact]
    public async Task Collapse_ShouldCloseARowTheFilterOpened_WhenTheUserClosesIt()
    {
        var cut = RenderPlaces(Nested,
            parameters => parameters.Add(tree => tree.Filter, place => place.Name == "Summit"));

        Toggle(cut, "2");
        Assert.Equal(["North", "Ridge"], Texts(cut));
        Assert.Equal("false", Row(cut, "2").GetAttribute("aria-expanded"));
        Assert.Empty(_expandedChanges);
        await cut.InvokeAsync(() => Events().OnKey("1", "ArrowLeft", false, false));

        Assert.Equal(["North"], Texts(cut));
    }

    [Fact]
    public void Render_ShouldOpenToTheInitialDepth_WhenTheItemsArriveAfterTheFirstRender()
    {
        var cut = RenderPlaces([], parameters => parameters.Add(tree => tree.InitialExpandDepth, 1));

        cut.Render(parameters => parameters.Add(tree => tree.Items, Nested));

        Assert.Equal(["North", "Ridge", "Pass", "South", "Lake"], Texts(cut));
    }

    [Fact]
    public void Render_ShouldLoadTheChildren_WhenTheParentOpensALazyRow()
    {
        var cut = RenderPlaces([new(1, "North")], parameters => parameters
            .Add(tree => tree.ExpandedKeys, [1])
            .Add(tree => tree.LoadChildren, (_, _) => Task.FromResult<IEnumerable<Place>>([new(2, "Ridge")])),
            nested: false);

        cut.WaitForAssertion(() => Assert.Equal(["North", "Ridge"], Texts(cut)));
    }

    [Fact]
    public async Task Check_ShouldCheckTheChildren_WhenARowCheckedBeforeLoadingLoads()
    {
        var cut = RenderPlaces([new(1, "North")], parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.LoadChildren, (_, _) =>
                Task.FromResult<IEnumerable<Place>>([new(2, "Ridge"), new(3, "Pass")])), nested: false);

        Check(cut, "1");
        Toggle(cut, "1");
        await cut.InvokeAsync(() => { });

        cut.WaitForAssertion(() => Assert.Equal("true", Row(cut, "3").GetAttribute("aria-checked")));
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-checked"));
        Assert.Equal([1, 2, 3], _checkedChanges.Last().Order());
    }

    [Fact]
    public void Check_ShouldPassOverTurnedOffRows_WhenAParentCascades()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.ItemDisabled, place => place.Name == "Pass"));

        Check(cut, "1");
        Assert.Equal([2, 3], _checkedChanges.Single().Order());
        Assert.Equal("mixed", Row(cut, "1").GetAttribute("aria-checked"));
        Check(cut, "1");

        Assert.Empty(_checkedChanges.Last());
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task ScrollTo_ShouldOpenTheRowsAboveAndScrollThroughTheBrowserService_WhenGivenAKey()
    {
        var browser = Services.GetRequiredService<FakeBrowserService>();
        var cut = RenderPlaces(Nested);

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(3));

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South"], Texts(cut));
        Assert.Single(browser.ScrolledTo);
    }

    [Fact]
    public void Check_ShouldLeaveOutParentsAboveATurnedOffRow_WhenItIsDeeperDown()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.ItemDisabled, place => place.Name == "Summit").Add(tree => tree.InitialExpandDepth, 2));

        Check(cut, "1");

        Assert.Equal([6], _checkedChanges.Single());
        Assert.Equal("mixed", Row(cut, "1").GetAttribute("aria-checked"));
        Assert.Equal("false", Row(cut, "2").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task ScrollTo_ShouldOpenRowsTheUserClosedDuringAFilter_WhenTheTargetIsInside()
    {
        var browser = Services.GetRequiredService<FakeBrowserService>();
        var cut = RenderPlaces(Nested,
            parameters => parameters.Add(tree => tree.Filter, place => place.Name == "Summit"));
        Toggle(cut, "2");

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(3));

        Assert.Equal(["North", "Ridge", "Summit"], Texts(cut));
        Assert.Single(browser.ScrolledTo);
    }

    [Fact]
    public async Task ScrollTo_ShouldNotScroll_WhenTheFilterHidesARowThatWasShown()
    {
        var browser = Services.GetRequiredService<FakeBrowserService>();
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.InitialExpandDepth, 1));
        cut.Render(parameters => parameters.Add(tree => tree.Filter, place => place.Name == "Summit"));

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(5));

        Assert.Empty(browser.ScrolledTo);
    }

    [Fact]
    public void Render_ShouldSayItIsEmpty_WhenThereAreNoItems()
    {
        var cut = RenderPlaces([]);

        Assert.Equal("Nothing to show.", cut.Find("[data-part=empty]").TextContent.Trim());
    }

    [Fact]
    public void Select_ShouldReportTheItemsThemselves_WhenTheTreeHasNoKeySelector()
    {
        IReadOnlyCollection<string> selected = [];
        var cut = Render<TbTreeView<string, string>>(parameters => parameters
            .Add(tree => tree.Items, ["Trails", "Huts"])
            .Add(tree => tree.SelectedKeysChanged, (IReadOnlyCollection<string> keys) => selected = keys));

        cut.Find("[data-key=Huts]").Click();

        Assert.Equal(["Huts"], selected);
    }

    private TreeViewEvents Events() =>
        ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single().Arguments[1]!).Value;

    [Fact]
    public void Render_ShouldBuildTheRowsOnce_WhenTheParentRendersAgainAndPassesTheOpenRowsBack()
    {
        var built = 0;
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ChildrenSelector, place =>
        {
            built++;
            return place.Children;
        }), nested: false);

        Toggle(cut, "1");
        cut.Render(parameters => parameters.Add(tree => tree.ExpandedKeys, _expandedChanges[^1]));
        cut.Render(parameters => parameters.Add(tree => tree.AriaLabel, "Places"));

        Assert.Equal(Nested.Count + 4, built);
        Assert.Equal(["North", "Ridge", "Pass", "South"], Texts(cut));
    }

    [Fact]
    public void Filter_ShouldNotRunAgain_WhenTheParentPassesBackTheTreesOwnOpenRows()
    {
        var filtered = 0;
        Func<Place, bool> roots = place =>
        {
            filtered++;
            return place.Id is 1 or 4;
        };
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Filter, roots)
            .Add(tree => tree.FilterKeepsDescendants, true));
        Toggle(cut, "1");
        var before = filtered;

        cut.Render(parameters => parameters.Add(tree => tree.ExpandedKeys, _expandedChanges[^1]));

        Assert.Equal(before, filtered);
        Assert.Equal(["North", "Ridge", "Pass", "South"], Texts(cut));
    }

    [Fact]
    public void Filter_ShouldShowTheNewMatches_WhenTheParentPassesAFilterFromTheSameMethodReadingNewText()
    {
        var search = new Search { Text = "Ridge" };
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Filter, search.Matches));

        search.Text = "Lake";
        cut.Render(parameters => parameters.Add(tree => tree.Filter, search.Matches));

        Assert.Equal(["South", "Lake"], Texts(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowChildrenAddedInPlace_WhenCalled()
    {
        List<Place> children = [new(2, "Ridge")];
        var cut = RenderPlaces([new(1, "North", Children: children)], parameters => parameters
            .Add(tree => tree.InitialExpandDepth, 1));
        children.Add(new(6, "Pass"));

        cut.Render(parameters => parameters.Add(tree => tree.AriaLabel, "Places"));
        Assert.Equal(["North", "Ridge"], Texts(cut));
        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(["North", "Ridge", "Pass"], Texts(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldLoadTheChildrenOfAnOpenRowItAdds_WhenCalled()
    {
        List<Place> places = [new(1, "North")];
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ExpandedKeys, [4])
            .Add(tree => tree.LoadChildren, (place, _) =>
                Task.FromResult<IEnumerable<Place>>(place.Id == 4 ? [new(5, "Lake")] : [])), nested: false);
        places.Add(new(4, "South"));

        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(["North", "South", "Lake"], Texts(cut));
    }

    [Fact]
    public void Render_ShouldAddTheItemsClassToItsRow_WhenGivenAnItemClass()
    {
        var cut = RenderPlaces(Nested, parameters => parameters
            .Add(tree => tree.ItemClass, place => place.Id == 4 ? "needs-review" : null));

        Assert.Contains("needs-review", Row(cut, "4").ClassList);
        Assert.DoesNotContain("needs-review", Row(cut, "1").ClassList);
    }

    [Fact]
    public void Render_ShouldGiveEachRowItsItemsAttributesButKeepTheTreesOwn_WhenGivenItemAttributes()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ItemAttributes,
            place => new Dictionary<string, object>
            {
                ["id"] = $"place-{place.Id}", ["role"] = "button", ["tabindex"] = "5", ["class"] = "wrong",
                ["aria-expanded"] = "true", ["aria-selected"] = "true", ["aria-level"] = "9",
            }));

        var row = cut.Find("#place-1");
        Assert.Equal("1", row.GetAttribute("data-key"));
        Assert.Equal(("treeitem", "0"), (row.GetAttribute("role"), row.GetAttribute("tabindex")));
        Assert.Equal(("false", "1"), (row.GetAttribute("aria-expanded"), row.GetAttribute("aria-level")));
        Assert.NotEqual("true", row.GetAttribute("aria-selected"));
        Assert.DoesNotContain("wrong", row.ClassList);
        // The toggle the docs point tests to: Find throws when nothing matches.
        cut.Find("#place-1 > [data-part=toggle]");
    }

    [Fact]
    public void Rows_ShouldCarryAContextKeyThatMapsBackToTheirItem_WhenRendered()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ExpandedKeys, [1]));

        var row = Row(cut, "2");
        var found = cut.Instance.TryGetItem(row.GetAttribute("data-context-key"), out var place);

        Assert.True(found);
        Assert.Equal("Ridge", place!.Name);
        Assert.False(cut.Instance.TryGetItem(null, out _));
        Assert.False(cut.Instance.TryGetItem("gone", out _));
    }

    [Fact]
    public void Rows_ShouldCarryTheAppsContextKey_WhenItemAttributesGiveOne()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.ItemAttributes,
            place => new Dictionary<string, object> { ["data-context-key"] = $"place-{place.Id}" }));

        Assert.Equal("place-1", Row(cut, "1").GetAttribute("data-context-key"));
    }

    [Fact]
    public void Render_ShouldLeaveOutAnAriaStateTheTreeOmits_WhenItemAttributesSetIt()
    {
        var cut = RenderPlaces(Flat, parameters => parameters.Add(tree => tree.ItemAttributes,
            _ => new Dictionary<string, object> { ["aria-expanded"] = "true" }), nested: false);

        var rows = cut.FindAll("[role=treeitem]");
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.False(row.HasAttribute("aria-expanded")));
    }

    [Fact]
    public void Render_ShouldGiveTheFirstSelectedRowTheTabStop_WhenNoRowHasBeenFocused()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectedKeys, [4]));

        Assert.Equal("0", Row(cut, "4").GetAttribute("tabindex"));
        Assert.Equal("-1", Row(cut, "1").GetAttribute("tabindex"));
    }

    [Fact]
    public void Click_ShouldDrawOnlyTheRowsThatChange_WhenOneRowIsSelected()
    {
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East"), new(3, "South"), new(4, "West")];
        var cut = RenderPlaces(places, nested: false);
        var rows = cut.FindComponents<TreeItemRow>();
        var before = rows.Select(row => row.RenderCount).ToList();

        Row(cut, "3").Click();

        // The third row is now selected, and the tab stop moves to it from the first.
        Assert.Equal([true, false, true, false], rows.Select((row, index) => row.RenderCount > before[index]));
        Assert.Equal("true", Row(cut, "3").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Click_ShouldDrawOnlyTheRowsThatChange_WhenTheParentBindsSelectedKeys()
    {
        var host = Render<BoundTree>();
        var rows = host.FindComponents<TreeItemRow>();
        var before = rows.Select(row => row.RenderCount).ToList();

        host.Find("[data-key='3']").Click();

        Assert.Equal([true, false, true, false], rows.Select((row, index) => row.RenderCount > before[index]));
        Assert.Equal("true", host.Find("[data-key='3']").GetAttribute("aria-selected"));
    }

    [Theory]
    [InlineData("Disabled")]
    [InlineData("SelectionMode")]
    [InlineData("Checkable")]
    [InlineData("Classes")]
    [InlineData("ItemTemplate")]
    public void Render_ShouldDrawEveryRowAgain_WhenTheParentChangesWhatTheRowsShow(string change)
    {
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        var cut = RenderPlaces(places, nested: false);

        cut.Render(parameters => _ = change switch
        {
            "Disabled" => parameters.Add(tree => tree.Disabled, true),
            "SelectionMode" => parameters.Add(tree => tree.SelectionMode, SelectionMode.None),
            "Checkable" => parameters.Add(tree => tree.Checkable, true),
            "Classes" => parameters.Add(tree => tree.Classes, new TreeViewClasses { Item = "my-row" }),
            _ => parameters.Add(tree => tree.ItemTemplate,
                context => builder => builder.AddContent(0, $"Row {context.Item.Name}")),
        });

        Assert.All(cut.FindAll("[data-part=item]"), row => Assert.True(change switch
        {
            "Disabled" => row.GetAttribute("aria-disabled") == "true",
            "SelectionMode" => !row.HasAttribute("aria-selected"),
            "Checkable" => row.HasAttribute("aria-checked"),
            "Classes" => row.ClassList.Contains("my-row"),
            _ => row.TextContent.Contains("Row ", StringComparison.Ordinal),
        }));
    }

    [Fact]
    public void Render_ShouldDrawEveryRowWithTheNewTemplate_WhenTheParentSwitchesTemplates()
    {
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        RenderFragment<TreeItemContext<Place, int>> full = context => builder =>
            builder.AddContent(0, $"Full {context.Item.Name}");
        RenderFragment<TreeItemContext<Place, int>> compact = context => builder =>
            builder.AddContent(0, $"Compact {context.Item.Name}");
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ItemTemplate, full), nested: false);

        cut.Render(parameters => parameters.Add(tree => tree.ItemTemplate, compact));

        Assert.Equal(["Compact North", "Compact East"],
            cut.FindAll("[data-part=content]").Select(content => content.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldMarkEachRowsText_WhenTheRowsHaveNoTemplate()
    {
        var bound = RenderPlaces([new(1, "North"), new(2, "East")], nested: false);
        var declared = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Areas")
            .AddChildContent<TbTreeItem<string>>(item => item.Add(row => row.Value, "north")
                .Add(row => row.Text, "North"))
            .AddChildContent<TbTreeItem<string>>(item => item.Add(row => row.Value, "east")
                .Add(row => row.Text, "East")));

        Assert.Equal(["North", "East"], bound.FindAll("[data-part=text]").Select(text => text.TextContent));
        Assert.Equal(["North", "East"], declared.FindAll("[data-part=text]").Select(text => text.TextContent));
    }

    [Fact]
    public async Task RenderRows_ShouldDrawEveryRowAgain_WhenPageStateTheRowsReadChanged()
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East" };
        Func<Place, string> text = place => names[place.Id];
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ItemText, text), nested: false);
        names[2] = "Far East";

        cut.Render(parameters => parameters.Add(tree => tree.ItemText, text));
        Assert.Equal(["North", "East"], Texts(cut));
        await cut.InvokeAsync(cut.Instance.RenderRows);

        Assert.Equal(["North", "Far East"], Texts(cut));
    }

    [Fact]
    public void RowsVersion_ShouldDrawEveryRowAgain_WhenItChanges()
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East" };
        Func<Place, string> text = place => names[place.Id];
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ItemText, text)
            .Add(tree => tree.RowsVersion, 1), nested: false);
        names[2] = "Far East";

        cut.Render(parameters => parameters.Add(tree => tree.ItemText, text).Add(tree => tree.RowsVersion, 2));

        Assert.Equal(["North", "Far East"], Texts(cut));
    }

    [Fact]
    public void RowVersion_ShouldDrawOnlyTheRowsThatChanged_WhenGivenNewItems()
    {
        var cut = RenderPlaces(Regions("Far"), parameters => parameters.Add(tree => tree.RowVersion, place => place.Name)
            .Add(tree => tree.InitialExpandDepth, 1));
        var drawn = DrawnSince(cut);

        cut.Render(parameters => parameters.Add(tree => tree.Items, Regions("Near")));

        Assert.Equal(["302"], drawn());
        Assert.Equal("Near", Row(cut, "302").GetAttribute("data-text"));

        // New instances every time, so without a version each row draws again.
        static IReadOnlyList<Place> Regions(string name) => [.. Enumerable.Range(1, 10).Select(region =>
            new Place(region * 100, $"Region {region}", Children: [.. Enumerable.Range(1, 5).Select(trail =>
                new Place((region * 100) + trail, (region, trail) == (3, 2) ? name : $"Trail {trail}"))]))];
    }

    [Theory]
    [InlineData(true, new[] { "2" })]
    [InlineData(false, new[] { "1", "2", "3" })]
    public async Task RowVersion_ShouldDrawOnlyTheRowsThatChanged_WhenRefreshed(bool versioned, string[] expected)
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East", [3] = "South" };
        var cut = RenderPlaces([new(1, ""), new(2, ""), new(3, "")], parameters => parameters
            .Add(tree => tree.ItemText, place => names[place.Id])
            .Add(tree => tree.RowVersion, versioned ? place => names[place.Id] : null), nested: false);
        var drawn = DrawnSince(cut);
        names[2] = "Far East";

        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(expected, drawn());
        Assert.Equal(["North", "Far East", "South"], Texts(cut));
    }

    [Fact]
    public async Task RowVersion_ShouldDrawOnlyTheRowsThatChanged_WhenADropIsApplied()
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East", [3] = "South" };
        var cut = RenderPlaces([new(1, ""), new(2, ""), new(3, "")], parameters => parameters
            .Add(tree => tree.ItemText, place => names[place.Id]).Add(tree => tree.RowVersion, place => names[place.Id])
            .Add(tree => tree.OnMove, (TreeMove<Place> _) => names[3] = "Deep South"), nested: false);
        var drawn = DrawnSince(cut);

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["2"], Target = "1", Position = TreeMovePosition.Before });

        Assert.Equal(["3"], drawn());
    }

    [Fact]
    public async Task Activate_ShouldPassTheCurrentItem_WhenTheRowsVersionHasNotChanged()
    {
        var cut = RenderPlaces([new(1, "North")], parameters => parameters.Add(tree => tree.RowVersion, place => place.Id),
            nested: false);
        cut.Render(parameters => parameters.Add(tree => tree.Items, [new(1, "Far north")]));

        await Row(cut, "1").DoubleClickAsync(new());

        Assert.Equal(["Far north"], _activated);
    }

    // The keys of the rows drawn again since it was called.
    private static Func<IEnumerable<string>> DrawnSince(IRenderedComponent<TbTreeView<Place, int>> cut)
    {
        var before = cut.FindComponents<TreeItemRow>().Select(row => (Row: row, row.RenderCount)).ToList();
        return () => before.Where(drawn => drawn.Row.RenderCount > drawn.RenderCount)
            .Select(drawn => drawn.Row.Find("[role=treeitem]").GetAttribute("data-key")!);
    }

    [Fact]
    public void Toggle_ShouldLeaveTheRowsBelowAlone_WhenARowOpens()
    {
        var cut = RenderPlaces(Nested);
        var south = cut.FindComponents<TreeItemRow>().Single(row => row.Find("[role=treeitem]").GetAttribute("data-key")
            == "4");
        var before = south.RenderCount;

        Toggle(cut, "1");

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(before, south.RenderCount);
    }

    [Fact]
    public void Render_ShouldDrawEveryRowAgain_WhenTheParentGivesANewFunction()
    {
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        var cut = RenderPlaces(places, nested: false);

        cut.Render(parameters => parameters.Add(tree => tree.ItemClass, place => $"place-{place.Id}"));

        Assert.Contains("place-1", Row(cut, "1").ClassList);
        Assert.Contains("place-2", Row(cut, "2").ClassList);
    }

    [Fact]
    public async Task RefreshAsync_ShouldDrawEveryRowAgain_WhenWhatTheRowsShowChangedInPlace()
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East" };
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East")];
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ItemText, place => names[place.Id]),
            nested: false);
        names[2] = "Far East";

        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(["North", "Far East"], Texts(cut));
    }

    [Fact]
    public async Task Drop_ShouldDrawEveryRowAgain_WhenTheAppChangesWhatTheRowsShowInPlace()
    {
        var names = new Dictionary<int, string> { [1] = "North", [2] = "East", [3] = "South" };
        IReadOnlyList<Place> places = [new(1, "North"), new(2, "East"), new(3, "South")];
        var cut = RenderPlaces(places, parameters => parameters.Add(tree => tree.ItemText, place => names[place.Id])
            .Add(tree => tree.OnMove, (TreeMove<Place> _) => names[3] = "Deep South"), nested: false);

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["2"], Target = "1", Position = TreeMovePosition.Before });

        Assert.Equal("Deep South", Row(cut, "3").GetAttribute("data-text"));
    }

    private static IElement Row(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        cut.Find($"[role=treeitem][data-key='{key}']");

    private static void Toggle(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        Row(cut, key).QuerySelector("[data-part=toggle]")!.Click();

    private static void Check(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        Row(cut, key).QuerySelector("[data-part=check]")!.Click();

    [Fact]
    public async Task SelectAsync_ShouldSelectOnlyThatRowAndRaiseTheChange_WhenGivenAKey()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple));

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(1));
        await cut.InvokeAsync(() => cut.Instance.SelectAsync(4));

        Assert.Equal([[1], [4]], _selectedChanges);
        Assert.Equal("true", cut.Find("[role=treeitem][data-key='4']").GetAttribute("aria-selected"));
        Assert.Equal("false", cut.Find("[role=treeitem][data-key='1']").GetAttribute("aria-selected"));
    }

    [Fact]
    public void SelectedKey_ShouldSelectTheRowAndReportTheNextOne_WhenBound()
    {
        var reported = new List<int>();
        var cut = RenderPlaces(Nested, parameters => parameters.Bind(tree => tree.SelectedKey, 4, reported.Add));

        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-selected"));
        Row(cut, "1").Click();

        Assert.Equal([1], reported);
        Assert.Equal([[1]], _selectedChanges);
        Assert.Equal("false", Row(cut, "4").GetAttribute("aria-selected"));
    }

    [Fact]
    public void SelectedKey_ShouldFollowTheApp_WhenItChangesOrClearsTheKey()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectedKey, 4));

        cut.Render(parameters => parameters.Add(tree => tree.SelectedKey, 1));
        var moved = cut.FindAll("[role=treeitem][aria-selected=true]").Select(row => row.GetAttribute("data-key"));
        Assert.Equal(["1"], moved);

        cut.Render(parameters => parameters.Add(tree => tree.SelectedKey, 0));
        Assert.Empty(cut.FindAll("[role=treeitem][aria-selected=true]"));
    }

    [Fact]
    public void SelectedKey_ShouldLeaveTheUsersChoice_WhenTheParentRendersAgainWithTheSameKey()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectedKey, 4));
        Row(cut, "1").Click();

        cut.Render(parameters => parameters.Add(tree => tree.SelectedKey, 4));

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-selected"));
    }

    [Fact]
    public void SelectedKey_ShouldDoNothing_WhenTheTreeTakesSeveral()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple)
            .Add(tree => tree.SelectedKeys, [1]).Add(tree => tree.SelectedKey, 4));

        Assert.Equal(["1"],
            cut.FindAll("[role=treeitem][aria-selected=true]").Select(row => row.GetAttribute("data-key")));
    }

    [Fact]
    public async Task SelectAsync_ShouldChangeNothing_WhenTheRowCantBeSelectedOrNoRowHasTheKey()
    {
        var cut = RenderPlaces(Nested,
            parameters => parameters.Add(tree => tree.ItemSelectable, place => place.Id != 4));

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(4));
        await cut.InvokeAsync(() => cut.Instance.SelectAsync(99));

        Assert.Empty(_selectedChanges);
    }

    [Fact]
    public void Render_ShouldAddPartClasses_WhenClassesAreSet()
    {
        var cut = RenderPlaces(Nested, parameters => parameters.Add(tree => tree.Checkable, true)
            .Add(tree => tree.ItemEndTemplate, context => builder => builder.AddContent(0, "3 new"))
            .Add(tree => tree.InsertTemplate, context => builder => builder.AddContent(0, "Add"))
            .Add(tree => tree.Classes, new TreeViewClasses
            {
                Item = "my-item", Toggle = "my-toggle", Check = "my-check", Content = "my-content", End = "my-end",
                Insert = "my-insert",
            }));

        foreach (var (part, name) in new[]
        {
            ("item", "my-item"), ("toggle", "my-toggle"), ("check", "my-check"), ("content", "my-content"),
            ("end", "my-end"), ("insert", "my-insert"),
        })
        {
            var parts = cut.FindAll($"[data-part={part}]");
            Assert.NotEmpty(parts);
            Assert.All(parts, element => Assert.Contains(name, element.ClassList));
        }
    }

    [Fact]
    public void Render_ShouldAddTheEmptyClass_WhenTheTreeHasNoItems()
    {
        var cut = RenderPlaces([], parameters => parameters.Add(tree => tree.Classes,
            new TreeViewClasses { Empty = "my-empty" }));

        Assert.Contains("my-empty", cut.Find("[data-part=empty]").ClassList);
    }

    private static string[] Texts(IRenderedComponent<TbTreeView<Place, int>> cut) =>
        [.. cut.FindAll("[data-part=item]").Select(row => row.GetAttribute("data-text")!)];

    // A page that binds the selection, so a click renders it, and the tree, again.
    private sealed class BoundTree : ComponentBase
    {
        private static readonly IReadOnlyList<Place> Places = [new(1, "North"), new(2, "East"), new(3, "South"),
            new(4, "West")];

        private IReadOnlyCollection<int> _selected = [];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTreeView<Place, int>>(0);
            builder.AddComponentParameter(1, nameof(TbTreeView<Place, int>.Items), Places);
            builder.AddComponentParameter(2, nameof(TbTreeView<Place, int>.KeySelector),
                (Func<Place, int>)(place => place.Id));
            builder.AddComponentParameter(3, nameof(TbTreeView<Place, int>.AriaLabel), "Places");
            builder.AddComponentParameter(4, nameof(TbTreeView<Place, int>.SelectedKeys), _selected);
            builder.AddComponentParameter(5, nameof(TbTreeView<Place, int>.SelectedKeysChanged),
                EventCallback.Factory.Create<IReadOnlyCollection<int>>(this, keys => _selected = keys));
            builder.CloseComponent();
        }
    }

    // Nested places give their own children; the others come as a flat list or load lazily.
    // The tree notes each activated place's name, unless a test passes its own onActivate, or turns activates off
    // for a tree with no OnActivate.
    private IRenderedComponent<TbTreeView<Place, int>> RenderPlaces(IReadOnlyList<Place> items,
        Action<ComponentParameterCollectionBuilder<TbTreeView<Place, int>>>? configure = null, bool nested = true,
        bool activates = true, Func<Place, Task>? onActivate = null) =>
        Render<TbTreeView<Place, int>>(parameters =>
        {
            if (onActivate is not null)
            {
                parameters.Add(tree => tree.OnActivate, onActivate);
            }
            else if (activates)
            {
                parameters.Add(tree => tree.OnActivate, (Place place) => _activated.Add(place.Name));
            }

            if (nested)
            {
                parameters.Add(tree => tree.ChildrenSelector, place => place.Children);
            }

            parameters.Add(tree => tree.Items, items).Add(tree => tree.KeySelector, place => place.Id)
                .Add(tree => tree.AriaLabel, "Places")
                .Add(tree => tree.ExpandedKeysChanged, (IReadOnlyCollection<int> keys) => _expandedChanges.Add(keys))
                .Add(tree => tree.SelectedKeysChanged, (IReadOnlyCollection<int> keys) => _selectedChanges.Add(keys))
                .Add(tree => tree.CheckedKeysChanged, (IReadOnlyCollection<int> keys) => _checkedChanges.Add(keys));
            configure?.Invoke(parameters);
        });
}
