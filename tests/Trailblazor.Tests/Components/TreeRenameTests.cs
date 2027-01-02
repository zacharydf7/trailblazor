using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TreeRenameTests : BunitContext
{
    private readonly List<TreeRename<Place>> _renames = [];

    public TreeRenameTests()
    {
        this.AddTrailblazor();
    }

    private sealed class Place(int id, string name, List<Place>? children = null)
    {
        public int Id { get; } = id;

        public string Name { get; set; } = name;

        public List<Place>? Children { get; } = children;
    }

    // North (1) holds Ridge (2), which holds Summit (3), and Pass (6); South (4) holds Lake (5).
    private readonly List<Place> _places =
    [
        new(1, "North", [new(2, "Ridge", [new(3, "Summit")]), new(6, "Pass")]),
        new(4, "South", [new(5, "Lake")]),
    ];

    [Fact]
    public async Task OnKey_ShouldTurnTheRowsTextIntoABoxHoldingIt_WhenF2IsPressed()
    {
        var cut = RenderPlaces();

        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));

        var box = Box(cut, "4");
        Assert.Equal("South", box.GetAttribute("value"));
        Assert.Equal("Rename South", box.GetAttribute("aria-label"));
        Assert.Empty(Row(cut, "4").QuerySelectorAll("[data-part=text]"));
        Assert.Single(JSInterop.Invocations["focusRename"]);
    }

    [Fact]
    public async Task RenameBox_ShouldRaiseOnRenameAndSayWhatChanged_WhenEnterIsPressed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces();

        await cut.Tb().Tree("Places").RenameAsync(["South"], "Southlands");

        var rename = Assert.Single(_renames);
        Assert.Same(_places[1], rename.Item);
        Assert.Equal("Southlands", rename.Text);
        Assert.Null(Row(cut, "4").QuerySelector("[data-part=rename]"));
        Assert.Equal("Southlands", Row(cut, "4").QuerySelector("[data-part=text]")!.TextContent);
        announcer.WaitForAssertion(() => Assert.Equal("South renamed to Southlands.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task RenameBox_ShouldRestoreTheTextAndRaiseNothing_WhenEscapeIsPressed()
    {
        var cut = RenderPlaces();
        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));

        await Box(cut, "4").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "Southlands" });
        await Box(cut, "4").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(_renames);
        Assert.Null(Row(cut, "4").QuerySelector("[data-part=rename]"));
        Assert.Equal("South", Row(cut, "4").QuerySelector("[data-part=text]")!.TextContent);
    }

    [Fact]
    public async Task RenameBox_ShouldStayOpenShowingAndSayingWhy_WhenTheAppRefusesTheName()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(onRename: rename => rename.Error = "A name can't be empty.");

        await cut.Tb().Tree("Places").RenameAsync(["South"], "");

        var box = Box(cut, "4");
        Assert.Equal("true", box.GetAttribute("aria-invalid"));
        Assert.Equal("A name can't be empty.",
            cut.Find($"[id='{box.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal("South", _places[1].Name);
        Assert.Single(_renames);
        announcer.WaitForAssertion(() => Assert.Equal("A name can't be empty.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task RenameBox_ShouldCloseWithoutRaisingOnRename_WhenTheTextIsUnchanged()
    {
        var cut = RenderPlaces();

        await cut.Tb().Tree("Places").RenameAsync(["South"], "South");

        Assert.Empty(_renames);
        Assert.Null(Row(cut, "4").QuerySelector("[data-part=rename]"));
    }

    [Fact]
    public async Task RenameBox_ShouldSaveTheName_WhenFocusLeavesIt()
    {
        var cut = RenderPlaces();
        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));

        await Box(cut, "4").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "Southlands" });
        await LeaveAsync(cut, crossesEdit: true);

        Assert.Equal("Southlands", Assert.Single(_renames).Text);
    }

    [Fact]
    public async Task RenameBox_ShouldStayOpen_WhenOnlyItsWindowLosesFocus()
    {
        var cut = RenderPlaces();
        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));
        await Box(cut, "4").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "South" });

        await LeaveAsync(cut, crossesEdit: false);

        Assert.Empty(_renames);
        Assert.NotNull(Box(cut, "4"));
    }

    private static Task LeaveAsync(IRenderedComponent<TbTreeView<Place, int>> cut, bool crossesEdit) =>
        Box(cut, "4").Closest("[data-tb-focus-root=edit]")!
            .TriggerEventAsync("ontbfocusleave", new FieldFocusEventArgs { CrossesEdit = crossesEdit });

    [Fact]
    public async Task Keys_ShouldActivateTheRow_WhenEnterIsPressedAfterTheBoxCloses()
    {
        var activated = new List<Place>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnActivate,
            (Place place) => activated.Add(place)));
        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));

        await Box(cut, "4").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Enter" });
        await cut.InvokeAsync(() => Events().OnKey("4", "Enter", false, false));

        Assert.Empty(_renames);
        Assert.Equal(["South"], activated.Select(place => place.Name));
    }

    [Fact]
    public async Task OnKey_ShouldLeaveTheRowAsItIs_WhenF2IsPressedOnARowThatCantBeRenamed()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ItemRenamable, place => place.Name != "South")
            .Add(tree => tree.ItemDisabled, place => place.Name == "North"));

        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));
        await cut.InvokeAsync(() => Events().OnKey("1", "F2", false, false));

        Assert.Empty(cut.FindAll("[data-part=rename]"));
        Assert.False(Row(cut, "4").HasAttribute("data-renamable"));
        Assert.False(Row(cut, "1").HasAttribute("data-renamable"));
    }

    [Fact]
    public async Task StartRenameAsync_ShouldOpenTheRowsAboveAndTheBox_WhenTheRowIsInsideClosedRows()
    {
        var cut = RenderPlaces();

        await cut.InvokeAsync(() => cut.Instance.StartRenameAsync(3));

        Assert.Equal("Summit", Box(cut, "3").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldDescribeEachRowByTheKeysThatMoveAndRenameIt_WhenItCanDoBoth()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnMove, (TreeMove<Place> _) => { }));

        var hints = Row(cut, "4").GetAttribute("aria-describedby")!.Split(' ')
            .Select(id => cut.Find($"[id='{id}']").TextContent);
        Assert.Equal(["Alt+Shift and the arrow keys move this item.", "F2 renames this item."], hints);
    }

    [Fact]
    public async Task Labels_ShouldWordTheBoxTheHintAndWhatIsSaid_WhenGiven()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Labels, new TreeViewLabels
        {
            Rename = "New name for {0}", Renamed = "{0} is now {1}.", RenameHint = "Press F2 to rename.",
        }));

        Assert.Equal("Press F2 to rename.",
            cut.Find($"[id='{Row(cut, "4").GetAttribute("aria-describedby")}']").TextContent);
        await cut.InvokeAsync(() => Events().OnKey("4", "F2", false, false));
        Assert.Equal("New name for South", Box(cut, "4").GetAttribute("aria-label"));
        await cut.Tb().Tree("Places").RenameAsync(["South"], "Southlands");
        announcer.WaitForAssertion(() => Assert.Equal("South is now Southlands.",
            announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task TreeDriver_ShouldSayTheRowCantBeRenamed_WhenTheTreeHasNoOnRename()
    {
        var cut = Render<TbTreeView<Place, int>>(parameters => parameters.Add(tree => tree.Items, _places)
            .Add(tree => tree.ChildrenSelector, place => place.Children).Add(tree => tree.KeySelector, place => place.Id)
            .Add(tree => tree.ItemText, place => place.Name).Add(tree => tree.AriaLabel, "Places"));

        var rename = cut.Tb().Tree("Places").RenameAsync(["South"], "Southlands");

        await Assert.ThrowsAsync<InvalidOperationException>(() => rename);
    }

    private TreeViewEvents Events() =>
        ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single().Arguments[1]!).Value;

    private static IElement Row(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        cut.Find($"[role=treeitem][data-key='{key}']");

    private static IElement Box(IRenderedComponent<TbTreeView<Place, int>> cut, string key) =>
        Row(cut, key).QuerySelector("[data-part=rename]")!;

    // The app takes each name it's given, unless onRename says otherwise.
    private IRenderedComponent<TbTreeView<Place, int>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbTreeView<Place, int>>>? configure = null,
        Action<TreeRename<Place>>? onRename = null) =>
        Render<TbTreeView<Place, int>>(parameters =>
        {
            parameters.Add(tree => tree.Items, _places).Add(tree => tree.ChildrenSelector, place => place.Children)
                .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.ItemText, place => place.Name)
                .Add(tree => tree.AriaLabel, "Places").Add(tree => tree.OnRename, (TreeRename<Place> rename) =>
                {
                    _renames.Add(rename);
                    if (onRename is null)
                    {
                        rename.Item.Name = rename.Text;
                    }
                    else
                    {
                        onRename(rename);
                    }
                });
            configure?.Invoke(parameters);
        });
}
