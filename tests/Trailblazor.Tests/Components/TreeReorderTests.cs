using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TreeReorderTests : BunitContext
{
    private readonly List<TreeMove<Place>> _drops = [];

    public TreeReorderTests()
    {
        this.AddTrailblazor();
    }

    private sealed record Place(int Id, string Name, IReadOnlyList<Place>? Children = null)
    {
        public override string ToString() => Name;
    }

    // North (1) holds Ridge (2), which holds Summit (3), and Pass (6); South (4) holds Lake (5).
    private static IReadOnlyList<Place> Nested =>
    [
        new(1, "North", [new(2, "Ridge", [new(3, "Summit")]), new(6, "Pass")]),
        new(4, "South", [new(5, "Lake")]),
    ];

    [Fact]
    public void Render_ShouldMarkTheRowsThatMoveAndDescribeTheirKeys_WhenOnMoveIsSet()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovable, place => place.Name != "South"));

        var north = Row(cut, "1");
        Assert.True(north.HasAttribute("data-draggable"));
        Assert.Equal("Alt+Shift and the arrow keys move this item.",
            cut.Find($"#{north.GetAttribute("aria-describedby")}").TextContent);
        Assert.False(Row(cut, "4").HasAttribute("data-draggable"));
        Assert.Null(Row(cut, "4").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void IsMovable_ShouldSayWhetherTheUserCanDragTheRow_WhenItemMovableAllowsSome()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovable, place => place.Name != "South"));

        var tree = cut.Tb().Tree();

        Assert.Equal((true, false), (tree.IsMovable("North"), tree.IsMovable("South")));
    }

    [Fact]
    public void Render_ShouldLetNoRowMove_WhenOnMoveIsNotSet()
    {
        var cut = Render<TbTreeView<Place, int>>(parameters => parameters.Add(tree => tree.Items, Nested)
            .Add(tree => tree.ChildrenSelector, place => place.Children)
            .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.AriaLabel, "Places"));

        Assert.Empty(cut.FindAll("[data-draggable]"));
        Assert.Empty(cut.FindAll("[data-part=drop-reason]"));
    }

    [Fact]
    public async Task DragOver_ShouldRefuseAMoveIntoTheItemsOwnBranch_WhenTheTargetIsItsDescendant()
    {
        var cut = RenderPlaces();

        var check = await cut.InvokeAsync(() => Events().OnDragOver(["1"], "2", TreeMovePosition.Inside));

        Assert.Equal(MoveCheck.Refuse("An item can't move into itself."), check);
    }

    [Fact]
    public async Task DragOver_ShouldAskTheApp_WhenTheMoveIsOtherwiseAllowed()
    {
        var asked = new List<TreeMove<Place>>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove, drop =>
        {
            asked.Add(drop);
            return Task.FromResult(drop.Position == TreeMovePosition.Inside && drop.Target is { Children: null }
                ? MoveCheck.Refuse("Lakes can't hold places.") : MoveCheck.Allow);
        }));

        var refused = await cut.InvokeAsync(() => Events().OnDragOver(["6"], "5", TreeMovePosition.Inside));
        var allowed = await cut.InvokeAsync(() => Events().OnDragOver(["6"], "5", TreeMovePosition.Before));

        Assert.Equal(MoveCheck.Refuse("Lakes can't hold places."), refused);
        Assert.Equal(MoveCheck.Allow, allowed);
        Assert.Equal(["Pass"], asked[0].Items.Select(place => place.Name));
        Assert.Equal("Lake", asked[0].Target?.Name);
    }

    [Fact]
    public async Task Drop_ShouldAskTheLocalizerForTheCountedWords_WhenSeveralRowsMove()
    {
        Services.AddScoped<ITbLocalizer, PluralRecorder>();
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces();

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["2", "4"], Target = "6", Position = TreeMovePosition.After });

        announcer.WaitForAssertion(() => Assert.Equal("TreeView.ItemCount for 2 moved after Pass.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Drop_ShouldRaiseOnMoveAndSayWhatMoved_WhenTheMoveIsAllowed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces();

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["2", "4"], Target = "6", Position = TreeMovePosition.After });

        var drop = Assert.Single(_drops);
        Assert.Equal(["Ridge", "South"], drop.Items.Select(place => place.Name));
        Assert.Equal(("Pass", TreeMovePosition.After), (drop.Target?.Name, drop.Position));
        announcer.WaitForAssertion(() =>
            Assert.Equal("2 items moved after Pass.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Drop_ShouldSayWhyAndNotRaiseOnMove_WhenTheAppRefuses()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove,
            _ => Task.FromResult(MoveCheck.Refuse("Places are read only."))));

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["6"], Target = "4", Position = TreeMovePosition.Inside });

        Assert.Empty(_drops);
        announcer.WaitForAssertion(() =>
            Assert.Equal("Places are read only.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Drop_ShouldOpenTheTarget_WhenItemsMoveInsideIt()
    {
        var cut = RenderPlaces();

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["6"], Target = "4", Position = TreeMovePosition.Inside });

        Assert.Equal("true", Row(cut, "4").GetAttribute("aria-expanded"));
    }

    [Theory]
    [InlineData("6", "MoveUp", "Ridge", TreeMovePosition.Before)]
    [InlineData("2", "MoveDown", "Pass", TreeMovePosition.After)]
    [InlineData("6", "Indent", "Ridge", TreeMovePosition.Inside)]
    [InlineData("2", "Outdent", "North", TreeMovePosition.After)]
    public async Task Keys_ShouldMoveTheRowPastItsNeighborIntoTheRowAboveOrOutOfItsParent_WhenAltShiftArrowsAreReported(
        string key, string move, string target, TreeMovePosition position)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2));

        await cut.InvokeAsync(() => Events().OnKey(key, move, false, false));

        var drop = Assert.Single(_drops);
        Assert.Equal((target, position), (drop.Target?.Name, drop.Position));
    }

    [Theory]
    [InlineData("1", "MoveUp")]
    [InlineData("4", "MoveDown")]
    [InlineData("1", "Indent")]
    [InlineData("1", "Outdent")]
    public async Task Keys_ShouldMoveNothing_WhenTheRowHasNoNeighborOrParentThatWay(string key, string move)
    {
        var cut = RenderPlaces();

        await cut.InvokeAsync(() => Events().OnKey(key, move, false, false));

        Assert.Empty(_drops);
    }

    [Theory]
    [InlineData(TreeMovePositions.Before, "2", "MoveDown", false)]
    [InlineData(TreeMovePositions.After, "6", "MoveUp", false)]
    [InlineData(TreeMovePositions.Before, "2", "Outdent", false)]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, "6", "MoveUp", true)]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, "6", "Indent", false)]
    public async Task Keys_ShouldMoveOnlyToAnAllowedPlace_WhenMovePositionsLimitThem(TreeMovePositions positions,
        string key, string move, bool moves)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, positions));

        await cut.InvokeAsync(() => Events().OnKey(key, move, false, false));

        Assert.Equal(moves ? 1 : 0, _drops.Count);
    }

    [Fact]
    public async Task Keys_ShouldCountNoRefusal_WhenTheTreesOwnRulesRefuseTheMove()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Before | TreeMovePositions.After)
            .Add(tree => tree.TelemetryName, "places"));

        await cut.InvokeAsync(() => Events().OnKey("6", "Indent", false, false));

        Assert.Empty(_drops);
        Assert.Empty(telemetry.Used("places"));
    }

    [Fact]
    public async Task Keys_ShouldCountOneRefusal_WhenCanMoveRefusesEveryPlaceTheKeyOffers()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.TelemetryName, "places")
            .Add(tree => tree.CanMove, _ => Task.FromResult(MoveCheck.Refuse("Pass stays put."))));

        await cut.InvokeAsync(() => Events().OnKey("6", "MoveUp", false, false));

        Assert.Empty(_drops);
        Assert.Equal(["refuse"], telemetry.Used("places").Select(use => use.Action));
    }

    [Theory]
    [InlineData("6", "5", TreeMovePosition.Inside)]
    [InlineData("1", "2", TreeMovePosition.Before)]
    public async Task Drop_ShouldCountNoRefusal_WhenTheTreesOwnRulesRefuseIt(string row, string target,
        TreeMovePosition position)
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Before | TreeMovePositions.After)
            .Add(tree => tree.TelemetryName, "places"));

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = [row], Target = target, Position = position });

        Assert.Empty(_drops);
        Assert.Empty(telemetry.Used("places"));
    }

    [Theory]
    [InlineData(TreeMovePositions.All, "before inside after")]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, "before after")]
    [InlineData(TreeMovePositions.Before, "before")]
    [InlineData(TreeMovePositions.Inside, "inside")]
    public void Render_ShouldTellTheScriptWhereRowsMayGo_WhenMovePositionsAreSet(TreeMovePositions positions,
        string shared)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.MovePositions, positions));

        Assert.Equal(shared, cut.Find(".tb-tree").GetAttribute("data-move-positions"));
    }

    [Fact]
    public void Render_ShouldLetNoRowBeDragged_WhenMovePositionsAreNone()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.MovePositions, TreeMovePositions.None));

        Assert.Empty(cut.FindAll("[data-draggable]"));
    }

    [Theory]
    [InlineData("MoveUp", "Summit", null)]
    [InlineData("MoveUp", "Ridge", "Summit")]
    [InlineData("MoveDown", "South", null)]
    public async Task Keys_ShouldFileTheRowIntoTheNearestRowThatTakesIt_WhenOnlyInsideIsAllowed(string move,
        string target, string? refused)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside)
            .Add(tree => tree.CanMove, (TreeMove<Place> drop) => Task.FromResult(drop.Target?.Name == refused
                ? MoveCheck.Refuse("Not there.") : MoveCheck.Allow)));

        await cut.InvokeAsync(() => Events().OnKey("6", move, false, false));

        var drop = Assert.Single(_drops);
        Assert.Equal((target, TreeMovePosition.Inside), (drop.Target?.Name, drop.Position));
    }

    [Fact]
    public async Task Keys_ShouldFileTheRowIntoItsParentsParent_WhenLeftIsPressedAndOnlyInsideIsAllowed()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside));

        await cut.InvokeAsync(() => Events().OnKey("3", "Outdent", false, false));

        Assert.Equal("North", Assert.Single(_drops).Target?.Name);
    }

    [Fact]
    public async Task Keys_ShouldSayWhyTheNearestRowRefused_WhenNoRowTakesTheRowAndOnlyInsideIsAllowed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside)
            .Add(tree => tree.CanMove, (TreeMove<Place> drop) => Task.FromResult(
                MoveCheck.Refuse($"{drop.Target?.Name} is full."))));

        await cut.InvokeAsync(() => Events().OnKey("6", "MoveUp", false, false));

        Assert.Empty(_drops);
        announcer.WaitForAssertion(() => Assert.Equal("Summit is full.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Theory]
    [InlineData(TreeMovePositions.Inside, "Pass", "South", TreeMovePosition.Inside)]
    [InlineData(TreeMovePositions.After | TreeMovePositions.Inside, "South", "North", TreeMovePosition.Inside)]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, "South", "North", TreeMovePosition.Before)]
    public async Task DragBeforeOrAfter_ShouldDropWhereTheBrowserWould_WhenMovePositionsLimitThePlaces(
        TreeMovePositions positions, string row, string target, TreeMovePosition position)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.MovePositions, positions));
        var tree = cut.Tb().Tree("Places");
        string[] from = row == "Pass" ? ["North", "Pass"] : [row];

        // The top edge with only Inside, and an open row's bottom edge otherwise.
        await (positions == TreeMovePositions.Inside ? tree.DragBeforeAsync(from, [target])
            : tree.DragAfterAsync(from, [target]));

        var drop = Assert.Single(_drops);
        Assert.Equal(position, drop.Position);
    }

    // A place with children takes every move; one without takes none into it.
    private static TreeMovePositions AroundLeaves(Place place) => place.Children is null
        ? TreeMovePositions.Before | TreeMovePositions.After : TreeMovePositions.All;

    [Fact]
    public async Task Drag_ShouldDropWhereTheRowAllows_WhenItemMovePositionsDiffer()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.ItemMovePositions, AroundLeaves));
        var tree = cut.Tb().Tree("Places");

        await tree.DragIntoAsync(["North", "Pass"], ["South", "Lake"]);
        await tree.DragIntoAsync(["North", "Pass"], ["South"]);

        Assert.Equal([("Lake", TreeMovePosition.After), ("South", TreeMovePosition.Inside)],
            _drops.Select(drop => (drop.Target?.Name, drop.Position)));
        Assert.Equal(("before after", "before inside after"),
            (Row(cut, "5").GetAttribute("data-move-positions"), Row(cut, "4").GetAttribute("data-move-positions")));
    }

    [Fact]
    public async Task Drag_ShouldGoIntoAnOpenRowOrNowhere_WhenItemMovePositionsRefuseTheRowBelowIt()
    {
        // South is open, so its bottom edge is above Lake, which takes nothing.
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.ItemMovePositions,
                place => place.Name == "Lake" ? TreeMovePositions.None : TreeMovePositions.All));
        var tree = cut.Tb().Tree("Places");

        await tree.DragAfterAsync(["North", "Pass"], ["South"]);
        await tree.DragAfterAsync(["North", "Pass"], ["South", "Lake"]);

        var drop = Assert.Single(_drops);
        Assert.Equal(("South", TreeMovePosition.Inside), (drop.Target?.Name, drop.Position));
    }

    [Theory]
    [InlineData("5", TreeMovePosition.Inside, TreeMovePositions.All, false)]
    [InlineData("4", TreeMovePosition.Inside, TreeMovePositions.All, true)]
    [InlineData("4", TreeMovePosition.Inside, TreeMovePositions.Before, false)]
    public async Task Drop_ShouldMoveOnlyToAPlaceBothAllow_WhenItemMovePositionsNarrowMovePositions(
        string target, TreeMovePosition position, TreeMovePositions whole, bool moves)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, whole).Add(tree => tree.ItemMovePositions, AroundLeaves));

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["6"], Target = target, Position = position });

        Assert.Equal(moves ? 1 : 0, _drops.Count);
    }

    [Theory]
    [InlineData("4", "Indent", true)]
    [InlineData("7", "Indent", false)]
    [InlineData("7", "MoveUp", true)]
    public async Task KeysAndMenu_ShouldMoveOnlyWhereTheRowAllows_WhenItemMovePositionsDiffer(string key, string move,
        bool moves)
    {
        // North holds places, so South can move into it; Lake holds none, so Cove can't.
        IReadOnlyList<Place> places = [new(1, "North", [new(2, "Ridge")]), new(4, "South"), new(5, "Lake"),
            new(7, "Cove")];
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovePositions, AroundLeaves), places);
        Row(cut, key).QuerySelector("[aria-haspopup=menu]")!.PointerEnter();

        var item = Row(cut, key).QuerySelector($"[data-move={(move == "Indent" ? "in" : "up")}]")!;
        await cut.InvokeAsync(() => Events().OnKey(key, move, false, false));

        Assert.Equal(moves, item.GetAttribute("aria-disabled") != "true");
        Assert.Equal(moves ? 1 : 0, _drops.Count);
    }

    [Fact]
    public void Menu_ShouldTurnOffEveryMove_WhenNoRowTakesTheRow()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside)
            .Add(tree => tree.ItemMovePositions, _ => TreeMovePositions.None));
        Row(cut, "6").QuerySelector("[aria-haspopup=menu]")!.PointerEnter();

        var moves = Row(cut, "6").QuerySelectorAll("[data-move]");
        Assert.NotEmpty(moves);
        Assert.All(moves, move => Assert.Equal("true", move.GetAttribute("aria-disabled")));
    }

    [Theory]
    [InlineData("7", "MoveUp", "Lake", TreeMovePosition.After)]
    [InlineData("5", "MoveDown", "Cove", TreeMovePosition.Before)]
    [InlineData("2", "Outdent", "Cove", TreeMovePosition.Before)]
    public async Task Keys_ShouldReachThePlaceFromItsOtherSide_WhenItemMovePositionsLeaveItOutOnTheNearestRow(string key,
        string move, string target, TreeMovePosition position)
    {
        // North, which takes rows only into it, sits between two that take rows only before or after them.
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.ItemMovePositions, place => place.Children is null
                ? TreeMovePositions.Before | TreeMovePositions.After : TreeMovePositions.Inside),
            [new(5, "Lake"), new(1, "North", [new(2, "Ridge")]), new(7, "Cove")]);

        await cut.InvokeAsync(() => Events().OnKey(key, move, false, false));

        var drop = Assert.Single(_drops);
        Assert.Equal((target, position), (drop.Target?.Name, drop.Position));
    }

    [Fact]
    public async Task Drop_ShouldSayTheAppsWords_WhenTheLabelsGiveAMoveAnnouncement()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Labels,
            new TreeViewLabels { MovedInside = "{0} filed under {1}." }));

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["6"], Target = "4", Position = TreeMovePosition.Inside });

        announcer.WaitForAssertion(() => Assert.Equal("Pass filed under South.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Labels_ShouldWordTheMoveHintTheRefusalAndTheCount_WhenGiven()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Labels, new TreeViewLabels
        {
            MoveHint = "Alt+Shift moves it.", CantMoveIntoItself = "It can't go inside itself.",
            ItemCount = "{0} places", MovedAfter = "{0} went after {1}.",
        }));

        var check = await cut.InvokeAsync(() => Events().OnDragOver(["1"], "2", TreeMovePosition.Inside));
        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["2", "4"], Target = "6", Position = TreeMovePosition.After });

        Assert.Equal("Alt+Shift moves it.", cut.Find($"#{Row(cut, "1").GetAttribute("aria-describedby")}").TextContent);
        Assert.Equal(MoveCheck.Refuse("It can't go inside itself."), check);
        announcer.WaitForAssertion(() => Assert.Equal("2 places went after Pass.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Drop_ShouldMoveOnlyTheOutermostRows_WhenARowAndOneInsideItAreBothDragged()
    {
        var cut = RenderPlaces();

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["1", "2"], Target = "4", Position = TreeMovePosition.After });

        Assert.Equal(["North"], Assert.Single(_drops).Items.Select(place => place.Name));
    }

    [Fact]
    public async Task Keys_ShouldMoveNothing_WhenTheRowCantBeDragged()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovable, place => place.Name != "South"));

        await cut.InvokeAsync(() => Events().OnKey("4", "MoveUp", false, false));

        Assert.Empty(_drops);
    }

    [Fact]
    public async Task Keys_ShouldMovePastTheNeighborsThatShow_WhenAFilterHidesSome()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Filter,
            place => place.Name is not ("Ridge" or "Summit")));

        await cut.InvokeAsync(() => Events().OnKey("6", "MoveUp", false, false));

        Assert.Empty(_drops);
    }

    [Fact]
    public void Render_ShouldNameEachRowByItsContentAndEnd_WhenItHasInsertSlots()
    {
        var cut = RenderPlaces(parameters => parameters
            .Add(tree => tree.ItemEndTemplate, place => builder => builder.AddContent(0, "end"))
            .Add(tree => tree.InsertTemplate, _ => builder => builder.AddContent(0, "insert")));

        var row = Row(cut, "1");
        var parts = row.GetAttribute("aria-labelledby")!.Split(' ').Select(id => cut.Find($"#{id}").TextContent.Trim());
        Assert.Equal(["North", "end"], parts);
    }

    [Fact]
    public void Render_ShouldTellEachInsertSlotWhereItsItemWouldGo_WhenGivenAnInsertTemplate()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.InsertTemplate, insert => builder =>
                builder.AddContent(0, $"{insert.Parent?.Name ?? "top"}:{insert.Index}")));

        Assert.Equal(["top:0", "North:0", "North:1", "top:1", "North:2", "South:0", "top:2", "South:1"],
            cut.FindAll("[data-part=insert]").Select(slot => slot.TextContent.Trim()));
    }

    [Theory]
    [InlineData(1, "Far north")]
    [InlineData(4, "South")]
    public void InsertTemplate_ShouldNameTheNewParent_WhenAChildsVersionHasNotChanged(int id, string name)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.RowVersion, place => place.Name)
            .Add(tree => tree.ExpandedKeys, [1, 4]).Add(tree => tree.InsertTemplate, SlotPlace),
            [new(1, "North", [new(2, "Ridge")])]);

        cut.Render(parameters => parameters.Add(tree => tree.Items, [new(id, name, [new(2, "Ridge")])]));

        Assert.Equal(["top:0", $"{name}:0", "top:1", $"{name}:1"], Slots(cut));
    }

    [Fact]
    public void InsertTemplate_ShouldNameTheNewParentAfterAnOpenRow_WhenTheParentChangesAndTheLastRowDoesNot()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.RowVersion, place => place.Name)
            .Add(tree => tree.ExpandedKeys, [1, 2]).Add(tree => tree.InsertTemplate, SlotPlace),
            [new(1, "North", [new(2, "Ridge", [new(3, "Summit")])])]);

        cut.Render(parameters => parameters.Add(tree => tree.Items,
            [new(1, "Far north", [new(2, "Ridge", [new(3, "Summit")])])]));

        // Summit's row is the same, but its slot after Ridge adds to the new North.
        Assert.Equal(["top:0", "Far north:0", "Ridge:0", "top:1", "Far north:1", "Ridge:1"], Slots(cut));
    }

    [Fact]
    public void InsertTemplate_ShouldGiveTheNewIndex_WhenAFilterHidesARowThatChangedIt()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.RowVersion, place => place.Name)
            .Add(tree => tree.Filter, place => place.Id == 2).Add(tree => tree.InsertTemplate, SlotPlace),
            [new(1, "North"), new(2, "South")]);

        cut.Render(parameters => parameters.Add(tree => tree.Items, [new(1, "North"), new(3, "East"), new(2, "South")]));

        Assert.Equal(["top:0", "top:3"], Slots(cut));
    }

    [Fact]
    public void Render_ShouldPutTheSlotBelowAnOpenEmptyParentInsideIt_WhenHasChildrenNamesItAParent()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ExpandedKeys, [1, 4])
            .Add(tree => tree.HasChildren, place => place.Children is not null)
            .Add(tree => tree.InsertTemplate, SlotPlace), WithEmptyNorth);

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(["top:0", "top:1", "North:0", "South:0", "top:2", "South:1"], Slots(cut));
    }

    [Fact]
    public void Render_ShouldKeepAnEmptyRowALeafWithItsSlotAfterIt_WhenHasChildrenIsNotSet()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ExpandedKeys, [1, 4])
            .Add(tree => tree.InsertTemplate, SlotPlace), WithEmptyNorth);

        Assert.Null(Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(["top:0", "top:1", "South:0", "top:2", "South:1"], Slots(cut));
    }

    [Fact]
    public void Toggle_ShouldOpenAnEmptyParentWithoutLoading_WhenTheAppGivesItNoChildren()
    {
        var loads = 0;
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InsertTemplate, SlotPlace)
            .Add(tree => tree.HasChildren, place => place.Children is not null)
            .Add(tree => tree.LoadChildren, (_, _) =>
            {
                loads++;
                return Task.FromResult<IEnumerable<Place>>([new(7, "Pass")]);
            }), WithEmptyNorth);

        Row(cut, "1").QuerySelector("[data-part=toggle]")!.Click();

        Assert.Equal(0, loads);
        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(["top:0", "top:1", "North:0", "top:2"], Slots(cut));
    }

    [Fact]
    public async Task Render_ShouldPutTheSlotAfterTheRow_WhenItsChildrenAreLoading()
    {
        var load = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderLazy((_, _) => load.Task);

        Row(cut, "1").QuerySelector("[data-part=toggle]")!.Click();
        Assert.Equal(["top:0", "top:1", "top:2"], Slots(cut));
        await cut.InvokeAsync(() => load.SetResult([new(2, "Ridge")]));

        cut.WaitForAssertion(() => Assert.Equal(["top:0", "North:0", "top:1", "North:1", "top:2"], Slots(cut)));
    }

    [Fact]
    public void Render_ShouldPutTheSlotAfterTheRow_WhenItsChildrenFailedToLoad()
    {
        var cut = RenderLazy((_, _) =>
            Task.FromException<IEnumerable<Place>>(new InvalidOperationException("Offline")));

        Row(cut, "1").QuerySelector("[data-part=toggle]")!.Click();

        Assert.Single(cut.FindAll("[data-part=failed]"));
        Assert.Equal(["top:0", "top:1", "top:2"], Slots(cut));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Toggle_ShouldTurnTheRowIntoALeaf_WhenItsChildrenLoadEmpty(bool hasChildren)
    {
        var loads = 0;
        var cut = RenderLazy((_, _) =>
        {
            loads++;
            return Task.FromResult<IEnumerable<Place>>([]);
        }, hasChildren);

        Row(cut, "1").QuerySelector("[data-part=toggle]")!.Click();

        Assert.Equal(1, loads);
        Assert.Null(Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal("top:1", Slots(cut).ElementAt(1));
    }

    [Fact]
    public async Task TreeDriver_ShouldOpenTheOtherRows_WhenALazyRowLoadsNoChildren()
    {
        var cut = RenderLazy((place, _) =>
            Task.FromResult<IEnumerable<Place>>(place.Id == 4 ? [new(5, "Lake")] : []), hasChildren: false);

        await cut.Tb().Tree("Places").ExpandAllAsync();

        Assert.Null(Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal(["North", "South", "Lake"], cut.Tb().Tree("Places").Texts);
    }

    [Fact]
    public async Task ExpandAllAsync_ShouldOpenEmptyParentsButNotLazyRows_WhenTheTreeAlsoLoadsChildren()
    {
        var loads = 0;
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.HasChildren, place => place.Name != "Lake")
            .Add(tree => tree.LoadChildren, (_, _) =>
            {
                loads++;
                return Task.FromResult<IEnumerable<Place>>([]);
            }), [.. WithEmptyNorth, new(8, "East")]);

        await cut.InvokeAsync(() => cut.Instance.ExpandAllAsync());

        Assert.Equal("true", Row(cut, "1").GetAttribute("aria-expanded"));
        Assert.Equal("false", Row(cut, "8").GetAttribute("aria-expanded"));
        Assert.Equal(0, loads);
    }

    [Fact]
    public async Task Drop_ShouldShowTheMove_WhenTheAppMovesItsItemsInPlace()
    {
        List<Place> places = [new(1, "North"), new(4, "South")];
        var cut = Render<TbTreeView<Place, int>>(parameters => parameters.Add(tree => tree.Items, places)
            .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.OnMove, (TreeMove<Place> drop) =>
            {
                places.Remove(drop.Items[0]);
                places.Insert(drop.Target is null ? places.Count : places.IndexOf(drop.Target), drop.Items[0]);
            }));

        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop",
            new TreeDropEventArgs { Rows = ["4"], Target = "1", Position = TreeMovePosition.Before });

        Assert.Equal(["4", "1"], cut.FindAll("[role=treeitem]").Select(row => row.GetAttribute("data-key")));
    }

    [Theory]
    [InlineData(TreeMovePosition.Before)]
    [InlineData(TreeMovePosition.After)]
    [InlineData(TreeMovePosition.Inside)]
    public async Task TreeDriver_ShouldReportTheDropThroughOnMove_WhenItDragsARowOntoAnother(TreeMovePosition position)
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();
        Func<string[], string[], Task> drag = position switch
        {
            TreeMovePosition.Before => tree.DragBeforeAsync,
            TreeMovePosition.After => tree.DragAfterAsync,
            _ => tree.DragIntoAsync,
        };

        await drag(["North", "Pass"], ["South", "Lake"]);

        var drop = Assert.Single(_drops);
        Assert.Equal(["Pass"], drop.Items.Select(place => place.Name));
        Assert.Equal(("Lake", position), (drop.Target?.Name, drop.Position));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropAboveTheFirstChild_WhenItDragsARowBelowAnOpenOne()
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragAfterAsync(["North", "Pass"], ["South"]);

        var drop = Assert.Single(_drops);
        Assert.Equal(("Lake", TreeMovePosition.Before), (drop.Target?.Name, drop.Position));
    }

    [Fact]
    public async Task TreeDriver_ShouldMoveEverySelectedRow_WhenItDragsASelectedOne()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple)
            .Add(tree => tree.SelectedKeys, [2, 6]));
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragAfterAsync(["North", "Pass"], ["South", "Lake"]);

        Assert.Equal(["Ridge", "Pass"], Assert.Single(_drops).Items.Select(place => place.Name));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropAfterTheOpenRow_WhenItDragsARowAfterItsBranch()
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragAfterBranchAsync(["South", "Lake"], ["North"]);
        await tree.DragAfterBranchAsync(["South", "Lake"], ["North", "Ridge"]);

        Assert.Equal([("North", TreeMovePosition.After), ("Ridge", TreeMovePosition.After)],
            _drops.Select(drop => (drop.Target?.Name, drop.Position)));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropNothing_WhenTheBranchsLastRowIsTheOneDragged()
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAsync("North");

        await tree.DragAfterBranchAsync(["North", "Pass"], ["North"]);

        Assert.Empty(_drops);
    }

    [Fact]
    public async Task TreeDriver_ShouldDropAfterTheRowItself_WhenItDragsAfterTheBranchOfAClosedRow()
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAsync("North");

        await tree.DragAfterBranchAsync(["North", "Pass"], ["South"]);

        Assert.Equal(("South", TreeMovePosition.After), (Assert.Single(_drops).Target?.Name, _drops[0].Position));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropAfterTheBranchsLastRow_WhenTheOpenRowTakesNoDropAfterIt()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovePositions, place =>
            place.Name == "North" ? TreeMovePositions.Before | TreeMovePositions.Inside : TreeMovePositions.All));
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragAfterBranchAsync(["South", "Lake"], ["North"]);

        Assert.Equal(("Pass", TreeMovePosition.After), (Assert.Single(_drops).Target?.Name, _drops[0].Position));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropNothing_WhenTheTargetIsOneOfTheMovingRows()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple)
            .Add(tree => tree.SelectedKeys, [2, 6]));
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragBeforeAsync(["North", "Pass"], ["North", "Ridge"]);
        await tree.DragAfterAsync(["North", "Pass"], ["North", "Ridge"]);

        Assert.Empty(_drops);
        Assert.Empty(announcer.FindAll("[role=status] p"));
    }

    [Fact]
    public async Task TreeDriver_ShouldDropNothing_WhenADropBelowAnOpenRowLandsOnAMovingChild()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.SelectionMode, SelectionMode.Multiple)
            .Add(tree => tree.SelectedKeys, [3, 6]));
        var tree = cut.Tb().Tree("Places");
        await tree.ExpandAllAsync();

        await tree.DragAfterAsync(["North", "Pass"], ["North", "Ridge"]);

        Assert.Empty(_drops);
        Assert.Empty(announcer.FindAll("[role=status] p"));
    }

    [Fact]
    public async Task TreeDriver_ShouldSayTheRowCantBeDragged_WhenTheTreeHasNoOnMove()
    {
        var cut = Render<TbTreeView<Place, int>>(parameters => parameters.Add(tree => tree.Items, Nested)
            .Add(tree => tree.ChildrenSelector, place => place.Children)
            .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.AriaLabel, "Places"));

        // The driver throws through its task, not when called, so a test can hold the task and await it later.
        var drag = cut.Tb().Tree("Places").DragAfterAsync(["North"], ["South"]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => drag);
    }

    [Theory]
    [InlineData(new[] { "North", "Pass" }, "up", "Ridge", TreeMovePosition.Before)]
    [InlineData(new[] { "North", "Ridge" }, "down", "Pass", TreeMovePosition.After)]
    [InlineData(new[] { "North", "Pass" }, "in", "Ridge", TreeMovePosition.Inside)]
    [InlineData(new[] { "North", "Ridge" }, "out", "North", TreeMovePosition.After)]
    public async Task TbTreeView_ShouldRaiseOnMoveFromTheMenu_WhenAPositionIsChosen(string[] row, string step,
        string target, TreeMovePosition position)
    {
        var cut = RenderPlaces();
        var tree = cut.Tb().Tree("Places");
        Func<string[], Task> move = step switch
        {
            "up" => tree.MoveUpAsync,
            "down" => tree.MoveDownAsync,
            "in" => tree.MoveInAsync,
            _ => tree.MoveOutAsync,
        };

        await move(row);

        var drop = Assert.Single(_drops);
        Assert.Equal([row[^1]], drop.Items.Select(place => place.Name));
        Assert.Equal((target, position), (drop.Target?.Name, drop.Position));
    }

    [Theory]
    [InlineData(TreeMovePositions.All, new[] { "up", "down", "in", "out" })]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, new[] { "up", "down", "out" })]
    [InlineData(TreeMovePositions.Before, new[] { "up" })]
    [InlineData(TreeMovePositions.Inside, new[] { "up", "down", "in", "out" })]
    public void Render_ShouldListOnlyTheAllowedMovesInEachHandlesMenu_WhenMovePositionsLimitThem(
        TreeMovePositions positions, string[] moves)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.MovePositions, positions));

        Assert.Equal(moves, Row(cut.DrawMenus(), "4").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("data-move")));
    }

    [Fact]
    public void Menu_ShouldNotBeDrawn_WhenItsHandleIsNotUsedYet()
    {
        var cut = RenderPlaces();

        Assert.NotEmpty(cut.FindAll("[data-part=handle] > [aria-haspopup=menu]"));
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public void Render_ShouldTurnOffTheMovesWithNowhereToGo_WhenARowIsTheFirstRoot()
    {
        var cut = RenderPlaces().DrawMenus();

        Assert.Equal(["true", null, "true", "true"], Row(cut, "1").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled")));
        Assert.Equal(["Move up", "Move down", "Move into the item above", "Move out one level"],
            Row(cut, "1").QuerySelectorAll("[role=menuitem]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public async Task Menu_ShouldTurnOffTheMovesCanMoveRefuses_WhenItOpens()
    {
        // North stays first and alone at the top, so nothing may go beside it.
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.ItemMovable, place => place.Name != "North")
            .Add(tree => tree.CanMove, move => Task.FromResult(move.Target?.Name == "North"
                && move.Position != TreeMovePosition.Inside ? MoveCheck.Refuse("North stays alone.")
                : MoveCheck.Allow)));
        var ridge = Row(cut, "2");

        ridge.QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        await cut.InvokeAsync(() => events.OnToggle(true));

        // Up and Into have nowhere to go; Out would put Ridge after North.
        Assert.Equal(["true", null, "true", "true"], Row(cut, "2").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled")));
    }

    [Fact]
    public async Task Menu_ShouldForgetWhatCanMoveRefused_WhenItCloses()
    {
        var answer = Task.FromResult(MoveCheck.Refuse("Places are read only."));
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove, _ => answer));
        Row(cut, "1").QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        string? Down() => Row(cut, "1").QuerySelector("[role=menuitem][data-move=down]")!.GetAttribute("aria-disabled");
        await cut.InvokeAsync(() => events.OnToggle(true));
        Assert.Equal("true", Down());
        await cut.InvokeAsync(() => events.OnToggle(false));

        // The next opening waits for the app, so only an answer kept from before could turn the move off meanwhile.
        var pending = new TaskCompletionSource<MoveCheck>();
        answer = pending.Task;
        var opening = cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Null(Down());
        pending.SetResult(MoveCheck.Allow);
        await opening;
    }

    [Fact]
    public async Task Menu_ShouldStopAskingForAnOpeningAndKeepNoneOfItsAnswers_WhenTheMenuClosesAndOpensAgainFirst()
    {
        // Only the first question waits, and its answer refuses; the rest are allowed at once.
        var asked = 0;
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.CanMove, _ => ++asked == 1 ? held.Task : Task.FromResult(MoveCheck.Allow)));
        Row(cut, "2").QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        string?[] TurnedOff() =>
            [.. Row(cut, "2").QuerySelectorAll("[role=menuitem]").Select(item => item.GetAttribute("aria-disabled"))];
        var first = cut.InvokeAsync(() => events.OnToggle(true));
        await cut.InvokeAsync(() => events.OnToggle(false));
        await cut.InvokeAsync(() => events.OnToggle(true));
        var (askedBefore, turnedOffBefore) = (asked, TurnedOff());

        held.SetResult(MoveCheck.Refuse("Places are locked."));
        await first;

        Assert.Equal(askedBefore, asked);
        Assert.Equal(turnedOffBefore, TurnedOff());
    }

    [Fact]
    public async Task Menu_ShouldForgetWhatCanMoveRefused_WhenCanMoveIsRemoved()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove,
            _ => Task.FromResult(MoveCheck.Refuse("Places are read only."))));
        Row(cut, "1").QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        string? Down() => Row(cut, "1").QuerySelector("[role=menuitem][data-move=down]")!.GetAttribute("aria-disabled");
        await cut.InvokeAsync(() => events.OnToggle(true));
        Assert.Equal("true", Down());

        await cut.InvokeAsync(() => events.OnToggle(false));
        cut.Render(parameters => parameters.Add(tree => tree.CanMove, null));
        await cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Null(Down());
    }

    [Fact]
    public async Task Menu_ShouldKeepAMoveOn_WhenCanMoveRefusesOnlySomeOfItsPlaces()
    {
        // With only Inside, Move up tries Ridge, and Move down tries South and then Lake.
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 1)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside)
            .Add(tree => tree.CanMove, move => Task.FromResult(move.Target?.Name is "Ridge" or "South"
                ? MoveCheck.Refuse("Full.") : MoveCheck.Allow)));
        var pass = Row(cut, "6");

        pass.QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        await cut.InvokeAsync(() => events.OnToggle(true));

        var moves = Row(cut, "6").QuerySelectorAll("[role=menuitem]");
        string? Disabled(string move) =>
            moves.Single(item => item.GetAttribute("data-move") == move).GetAttribute("aria-disabled");
        Assert.Equal("true", Disabled("up"));
        Assert.Null(Disabled("down"));
    }

    [Fact]
    public async Task TreeDriver_ShouldThrowAndMoveNothing_WhenCanMoveRefusesTheChosenMove()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove,
            _ => Task.FromResult(MoveCheck.Refuse("Places are read only."))));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Tree("Places").MoveDownAsync("North"));

        Assert.Empty(_drops);
    }

    [Fact]
    public void Render_ShouldGiveAHandleOnlyToRowsThatCanMove_WhenTheTreeHasAnOnMove()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovable, place => place.Name != "South"));

        Assert.Equal("Move North", Row(cut, "1").QuerySelector("[data-part=handle] [aria-haspopup=menu]")!
            .GetAttribute("aria-label"));
        Assert.Null(Row(cut, "4").QuerySelector("[data-part=handle]"));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Render_ShouldGiveNoRowAHandle_WhenTheTreeIsDisabledOrHidesThem(bool disabled, bool showHandles)
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Disabled, disabled)
            .Add(tree => tree.ShowMoveHandles, showHandles));

        Assert.Empty(cut.FindAll("[data-part=handle]"));
    }

    [Fact]
    public void Render_ShouldNameEachRowWithoutItsHandle_WhenRowsCanMove()
    {
        var cut = RenderPlaces();

        var row = Row(cut, "1");
        var parts = row.GetAttribute("aria-labelledby")!.Split(' ').Select(id => cut.FindAll($"[id='{id}']"))
            .SelectMany(found => found).Select(part => part.TextContent.Trim());
        Assert.Equal(["North"], parts);
    }

    [Fact]
    public async Task TbTreeView_ShouldMoveAndKeepTheSelection_WhenAMoveIsChosenFromTheMenu()
    {
        var selected = new List<IReadOnlyCollection<int>>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.SelectedKeysChanged,
            (IReadOnlyCollection<int> keys) => selected.Add(keys)));

        await cut.Tb().Tree("Places").MoveDownAsync("North");

        Assert.Equal(("South", TreeMovePosition.After), (Assert.Single(_drops).Target?.Name, _drops[0].Position));
        Assert.Empty(selected);
    }

    [Fact]
    public async Task TbTreeView_ShouldFileTheRowIntoTheNearestRowThatTakesIt_WhenUpIsChosenAndOnlyInsideIsAllowed()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.InitialExpandDepth, 2)
            .Add(tree => tree.MovePositions, TreeMovePositions.Inside));

        await cut.Tb().Tree("Places").MoveUpAsync("North", "Pass");

        Assert.Equal(("Summit", TreeMovePosition.Inside), (Assert.Single(_drops).Target?.Name, _drops[0].Position));
    }

    [Fact]
    public async Task TbTreeView_ShouldSayWhyAndMoveNothing_WhenTheAppRefusesAMoveFromTheMenu()
    {
        var announcer = Render<AnnouncerHost>();
        // The app takes the move as the menu opens and refuses it by the time it is chosen.
        var calls = 0;
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.CanMove,
            _ => Task.FromResult(calls++ == 0 ? MoveCheck.Allow : MoveCheck.Refuse("Places are read only."))));

        await cut.Tb().Tree("Places").MoveDownAsync("North");

        Assert.Empty(_drops);
        announcer.WaitForAssertion(() =>
            Assert.Equal("Places are read only.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public void Labels_ShouldWordTheHandleAndItsMenu_WhenGiven()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Labels, new TreeViewLabels
        {
            Handle = "Reorder {0}", MoveUp = "Earlier", MoveDown = "Later", MoveIn = "Under the one above",
            MoveOut = "Up a level",
        }));

        var row = Row(cut.DrawMenus(), "1");
        Assert.Equal("Reorder North", row.QuerySelector("[aria-haspopup=menu]")!.GetAttribute("aria-label"));
        Assert.Equal(["Earlier", "Later", "Under the one above", "Up a level"],
            row.QuerySelectorAll("[role=menuitem]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public async Task TreeDriver_ShouldSayTheRowHasNoHandle_WhenItCantMove()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemMovable, place => place.Name != "South"));

        var move = cut.Tb().Tree("Places").MoveUpAsync("South");

        await Assert.ThrowsAsync<InvalidOperationException>(() => move);
    }

    [Fact]
    public async Task TreeDriver_ShouldSayTheMenuDoesntOfferTheMove_WhenMovePositionsLeaveItOut()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.MovePositions, TreeMovePositions.Before));

        var move = cut.Tb().Tree("Places").MoveDownAsync("North");

        await Assert.ThrowsAsync<InvalidOperationException>(() => move);
        Assert.Empty(_drops);
    }

    private TreeViewEvents Events() =>
        ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single().Arguments[1]!).Value;

    private static IElement Row(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        cut.Find($"[role=treeitem][data-key='{key}']");

    // North holds nothing; South holds Lake.
    private static IReadOnlyList<Place> WithEmptyNorth => [new(1, "North", []), new(4, "South", [new(5, "Lake")])];

    private static RenderFragment SlotPlace(TreeInsertContext<Place> insert) =>
        builder => builder.AddContent(0, $"{insert.Parent?.Name ?? "top"}:{insert.Index}");

    private static IEnumerable<string> Slots(IRenderedComponent<TbTreeView<Place, int>> cut) =>
        cut.FindAll("[data-part=insert]").Select(slot => slot.TextContent.Trim());

    // North's children load when it opens; with HasChildren, South holds none, and without it, South loads too.
    private IRenderedComponent<TbTreeView<Place, int>> RenderLazy(
        Func<Place, CancellationToken, Task<IEnumerable<Place>>> load, bool hasChildren = true) =>
        Render<TbTreeView<Place, int>>(parameters =>
        {
            parameters.Add(tree => tree.Items, [new(1, "North"), new(4, "South")])
                .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.AriaLabel, "Places")
                .Add(tree => tree.LoadChildren, load).Add(tree => tree.InsertTemplate, SlotPlace);
            if (hasChildren)
            {
                parameters.Add(tree => tree.HasChildren, place => place.Id == 1);
            }
        });

    private IRenderedComponent<TbTreeView<Place, int>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbTreeView<Place, int>>>? configure = null,
        IReadOnlyList<Place>? items = null) =>
        Render<TbTreeView<Place, int>>(parameters =>
        {
            parameters.Add(tree => tree.Items, items ?? Nested)
                .Add(tree => tree.ChildrenSelector, place => place.Children)
                .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.AriaLabel, "Places")
                .Add(tree => tree.OnMove, (TreeMove<Place> drop) => _drops.Add(drop));
            configure?.Invoke(parameters);
        });
}
