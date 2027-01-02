using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Children that LoadChildren gives, once the data on the server has changed.
public class TreeReloadTests : BunitContext
{
    // North (1) holds Ridge (2) and Pass (6), Ridge holds Summit (3), and South (4) holds Lake (5).
    private readonly Dictionary<int, Place[]> _server = new()
    {
        [1] = [new(2, "Ridge"), new(6, "Pass")],
        [2] = [new(3, "Summit")],
        [4] = [new(5, "Lake")],
    };

    private readonly List<int> _asked = [];
    private readonly List<Exception> _failures = [];
    private Func<Task>? _onFailed;

    public TreeReloadTests() => this.AddTrailblazor();

    private sealed record Place(int Id, string Name);

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public async Task Expand_ShouldTakeTheChildFromAnotherOpenRow_WhenItMovedBetweenTheirLoads()
    {
        var cut = RenderPlaces();
        await Tree(cut).ExpandAsync("North");
        Move(2, from: 1, to: 4);

        await Tree(cut).ExpandAsync("South");

        Assert.Equal(["North", "Pass", "South", "Lake", "Ridge"], Tree(cut).Texts);
        Assert.Empty(_failures);
    }

    [Theory]
    [InlineData(1)] // a root
    [InlineData(4)] // the row itself
    [InlineData(5)] // another child
    public async Task Expand_ShouldFailTheLoad_WhenAChildHasTheKeyOfARowThatStays(int key)
    {
        _server[4] = [new(5, "Lake"), new(key, "Ford")];
        var cut = RenderPlaces();

        await Tree(cut).ExpandAsync("South");

        Assert.Equal(["North", "South"], Tree(cut).Texts);
        Assert.Contains($"two items with the key {key}", Assert.Single(_failures).Message);
        _server[4] = [new(5, "Lake")];
        await cut.Find("[data-part=failed] button").ClickAsync(new());
        Assert.Equal(["North", "South", "Lake"], Tree(cut).Texts);
    }

    [Fact]
    public async Task Expand_ShouldFailTheLoad_WhenAChildIsARowAboveIt()
    {
        var cut = RenderPlaces();
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("North", "Ridge");
        _server[3] = [new(2, "Ridge")];

        await Tree(cut).ExpandAsync("North", "Ridge", "Summit");

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South"], Tree(cut).Texts);
        Assert.Single(_failures);
    }

    // The app's items can hold some of their children themselves, as when the server sends two levels at once.
    [Fact]
    public async Task Expand_ShouldTakeAnItemInsideAChild_WhenItMovedBetweenTheirLoads()
    {
        var given = new Dictionary<int, Place[]> { [2] = [new(5, "Lake")] };
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => given.GetValueOrDefault(place.Id)));
        await Tree(cut).ExpandAsync("South");

        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("North", "Ridge");

        Assert.Equal(["North", "Ridge", "Lake", "Pass", "South"], Tree(cut).Texts);
        Assert.Empty(_failures);
        cut.Render(parameters => parameters.Add(tree => tree.Items,
            [new(1, "North"), new(4, "South"), new(5, "Lake")]));
        Assert.Equal(["North", "Ridge", "Pass", "South", "Lake"], Tree(cut).Texts);
    }

    [Fact]
    public async Task Expand_ShouldNotThrow_WhenTheAppKeepsLoadedChildrenOnItsItems()
    {
        var held = new Dictionary<int, IEnumerable<Place>>();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => held.GetValueOrDefault(place.Id)), async (place, _) => held[place.Id] = await Load(place));
        await Tree(cut).ExpandAsync("North");
        Move(2, from: 1, to: 4);

        await Tree(cut).ExpandAsync("South");
        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(1));

        Assert.Equal(["North", "Pass", "South", "Lake", "Ridge"], Tree(cut).Texts);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(4, 1)]
    public async Task Expand_ShouldFailTheLoad_WhenTheAppKeepsARefusedChildOnItsItems(params int[] roots)
    {
        var held = new Dictionary<int, IEnumerable<Place>>();
        _server[4] = [new(5, "Lake"), new(1, "North")];
        var items = roots.Select(id => new Place(id, id == 1 ? "North" : "South")).ToList();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => held.GetValueOrDefault(place.Id)), async (place, _) => held[place.Id] = await Load(place));
        cut.Render(parameters => parameters.Add(tree => tree.Items, items));

        await Tree(cut).ExpandAsync("South");

        Assert.Equal(items.Select(place => place.Name), Tree(cut).Texts);
        Assert.Single(_failures);
        _server[4] = [new(5, "Lake")];
        await cut.Find("[data-part=failed] button").ClickAsync(new());
        Assert.Contains("Lake", Tree(cut).Texts);
    }

    [Theory]
    [InlineData(true)] // the first load, which would have been refused
    [InlineData(false)] // a later one
    public async Task Collapse_ShouldLetTheChildrenLoadAgain_WhenTheAppKeepsChildrenOnItsItems(bool first)
    {
        var held = new Dictionary<int, IEnumerable<Place>>();
        var gate = new TaskCompletionSource();
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => held.GetValueOrDefault(place.Id)), async (place, cancel) =>
            {
                var children = await Load(place);
                if (_asked.Count == (first ? 1 : 2))
                {
                    // A first loader that never looks at the token, then one that does.
                    await (first ? gate.Task : gate.Task.WaitAsync(cancel));
                }

                return held[place.Id] = children;
            });
        Task loading;
        if (first)
        {
            _server[4] = [new(5, "Lake"), new(1, "North")];
            loading = Tree(cut).ExpandAsync("South");
        }
        else
        {
            await Tree(cut).ExpandAsync("South");
            loading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));
        }

        await Tree(cut).CollapseAsync("South");
        gate.SetResult();
        await loading;
        _server[4] = [new(7, "Creek")];
        await Tree(cut).ExpandAsync("South");

        Assert.Equal(["North", "South", "Creek"], Tree(cut).Texts);
        Assert.Empty(_failures);
    }

    [Fact]
    public async Task Expand_ShouldShowAnItemInsideItsSibling_WhenTheLoadGivesItTwice()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => place.Id == 2 ? [new(6, "Pass")] : null));
        await Tree(cut).ExpandAsync("North");

        await Tree(cut).ExpandAsync("North", "Ridge");

        Assert.Equal(["North", "Ridge", "Pass", "South"], Tree(cut).Texts);
        Assert.Empty(_failures);
    }

    [Fact]
    public async Task Expand_ShouldLeaveARootInItsPlace_WhenAnItemInsideALoadedChildHasItsKey()
    {
        var held = new Dictionary<int, IEnumerable<Place>> { [2] = [new(4, "South")] };
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => held.GetValueOrDefault(place.Id)), async (place, _) => held[place.Id] = await Load(place));

        await Tree(cut).ExpandAsync("North");

        Assert.Equal(["North", "Ridge", "Pass", "South"], Tree(cut).Texts);
        Assert.Empty(_failures);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldShowTheChildInItsNewPlace_WhenItWasInsideAnItemOfTheReloadedRow()
    {
        var given = new Dictionary<int, Place[]> { [2] = [new(5, "Lake")] };
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.ChildrenSelector,
            place => given.GetValueOrDefault(place.Id)));
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("South");
        given[2] = [];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(1));

        Assert.Equal(["North", "Ridge", "Pass", "South", "Lake"], Tree(cut).Texts);
        Assert.Equal([1, 4, 1], _asked);
    }

    [Fact]
    public async Task Items_ShouldWinOverLoadedChildren_WhenAChildBecomesARoot()
    {
        var cut = RenderPlaces();
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("North", "Ridge");

        cut.Render(parameters => parameters.Add(tree => tree.Items,
            [new(1, "North"), new(4, "South"), new(2, "Ridge")]));

        Assert.Equal(["North", "Pass", "South", "Ridge", "Summit"], Tree(cut).Texts);
    }

    [Fact]
    public async Task Move_ShouldShowTheRowInItsNewPlace_WhenItsNewParentHadNotLoaded()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnMove,
            (TreeMove<Place> move) => Move(move.Items[0].Id, from: 1, to: move.Target!.Id)));
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("North", "Ridge");

        await Tree(cut).DragIntoAsync(["North", "Ridge"], ["South"]);

        Assert.Equal(["North", "Pass", "South", "Lake", "Ridge", "Summit"], Tree(cut).Texts);
        Assert.Equal([1, 2, 1, 4], _asked);
    }

    [Fact]
    public async Task Move_ShouldShowTheRowInItsNewPlace_WhenItMovesBesideItsSibling()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnMove,
            (TreeMove<Place> _) => Array.Reverse(_server[1])));
        await Tree(cut).ExpandAsync("North");

        await Tree(cut).DragAfterAsync(["North", "Ridge"], ["North", "Pass"]);

        Assert.Equal(["North", "Pass", "Ridge", "South"], Tree(cut).Texts);
        Assert.Equal([1, 1], _asked);
    }

    [Fact]
    public async Task DragToList_ShouldShowTheRowInItsNewTree_WhenBothTreesHaveLoadedTheirRows()
    {
        var cut = Render(builder =>
        {
            AddTree(builder, 0, "North places", new(1, "North"));
            AddTree(builder, 10, "South places", new(4, "South"));
        });
        var (north, south) = (cut.Tb().Tree("North places"), cut.Tb().Tree("South places"));
        await north.ExpandAsync("North");
        await south.ExpandAsync("South");

        await north.DragToListAsync(["North", "Ridge"], "South places", before: "Lake");

        Assert.Equal(["North", "Pass"], north.Texts);
        Assert.Equal(["South", "Lake", "Ridge"], south.Texts);

        void AddTree(RenderTreeBuilder builder, int sequence, string name, Place root)
        {
            builder.OpenComponent<TbTreeView<Place, int>>(sequence);
            builder.AddComponentParameter(sequence + 1, "Items", (Place[])[root]);
            builder.AddComponentParameter(sequence + 2, "KeySelector", (Func<Place, int>)(place => place.Id));
            builder.AddComponentParameter(sequence + 3, "ItemText", (Func<Place, string>)(place => place.Name));
            builder.AddComponentParameter(sequence + 4, "AriaLabel", name);
            builder.AddComponentParameter(sequence + 5, "LoadChildren",
                (Func<Place, CancellationToken, Task<IEnumerable<Place>>>)((place, _) => Load(place)));
            builder.AddComponentParameter(sequence + 6, "MoveGroup", "places");
            builder.AddComponentParameter(sequence + 7, "MoveListId", name);
            builder.AddComponentParameter(sequence + 8, "OnMove", EventCallback.Factory.Create<TreeMove<Place>>(this,
                move => Move(move.Items[0].Id, from: 1, to: 4)));
            builder.CloseComponent();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Move_ShouldShowTheRowInItsNewPlace_WhenTheAppReplacesItsItems(bool opened)
    {
        var page = Render<PageWithNewItems>(parameters => parameters.Add(host => host.Tests, this));
        var tree = page.Tb().Tree("Places");
        if (opened)
        {
            await tree.ExpandAsync("North");
        }

        await tree.DragIntoAsync(["South"], ["North"]);

        Assert.Equal(["North", "Ridge", "Pass", "South"], tree.Texts);
        Assert.Empty(_failures);
    }

    // A page that answers a move with a new list, which reaches the tree only once the page has rendered.
    private sealed class PageWithNewItems : ComponentBase
    {
        private Place[] _items = [new(1, "North"), new(4, "South")];

        [Parameter, EditorRequired]
        public TreeReloadTests Tests { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTreeView<Place, int>>(0);
            builder.AddComponentParameter(1, "Items", _items);
            builder.AddComponentParameter(2, "KeySelector", (Func<Place, int>)(place => place.Id));
            builder.AddComponentParameter(3, "ItemText", (Func<Place, string>)(place => place.Name));
            builder.AddComponentParameter(4, "AriaLabel", "Places");
            builder.AddComponentParameter(5, "LoadChildren",
                (Func<Place, CancellationToken, Task<IEnumerable<Place>>>)((place, _) => Tests.Load(place)));
            builder.AddComponentParameter(6, "OnLoadFailed",
                EventCallback.Factory.Create<Exception>(this, Tests._failures.Add));
            builder.AddComponentParameter(7, "OnMove", EventCallback.Factory.Create<TreeMove<Place>>(this, Take));
            builder.CloseComponent();
        }

        private void Take(TreeMove<Place> move)
        {
            Tests._server[1] = [.. Tests._server[1], move.Items[0]];
            _items = [.. _items.Except(move.Items)];
        }
    }

    [Fact]
    public async Task Rename_ShouldShowTheNewText_WhenTheAppReplacesTheLoadedItem()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnRename,
            (TreeRename<Place> rename) => _server[1] = [new(rename.Item.Id, rename.Text), new(6, "Pass")]));
        await Tree(cut).ExpandAsync("North");

        await Tree(cut).RenameAsync(["North", "Ridge"], "High Ridge");

        Assert.Equal(["North", "High Ridge", "Pass", "South"], Tree(cut).Texts);
        Assert.Equal("Ridge renamed to High Ridge.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Rename_ShouldSaveAnotherRow_WhenTheFirstRowsParentIsStillLoading()
    {
        var reload = new TaskCompletionSource<IEnumerable<Place>>();
        List<string> saved = [];
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.OnRename,
                (TreeRename<Place> rename) => saved.Add(rename.Text)),
            (place, _) => place.Id == 1 && _asked.Contains(1) ? reload.Task : Load(place));
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("South");

        var first = Tree(cut).RenameAsync(["North", "Ridge"], "High Ridge");
        await Tree(cut).RenameAsync(["South", "Lake"], "Long Lake");

        Assert.Equal(["High Ridge", "Long Lake"], saved);
        Assert.Empty(cut.FindAll("[data-part=rename]"));
        await cut.InvokeAsync(() => reload.SetResult(_server[1]));
        await first;
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldKeepTheOldChildrenInView_WhenTheNewOnesAreOnTheirWay()
    {
        var reload = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderPlaces(load: (place, _) => place.Id == 1 && _asked.Contains(1) ? reload.Task : Load(place));
        await Tree(cut).ExpandAsync("North");
        await Tree(cut).ExpandAsync("North", "Ridge");

        var reloading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(1));
        var meanwhile = Tree(cut).Texts;
        await cut.InvokeAsync(() => reload.SetResult([new(2, "Ridge"), new(7, "Creek")]));
        await reloading;

        Assert.Equal(["North", "Ridge", "Summit", "Pass", "South"], meanwhile);
        Assert.Equal(["North", "Ridge", "Summit", "Creek", "South"], Tree(cut).Texts);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadOnceMore_WhenTheFirstLoadIsStillRunning()
    {
        var first = new TaskCompletionSource<IEnumerable<Place>>();
        var cut = RenderPlaces(load: (place, _) => _asked.Count == 0 ? Ask(place, first.Task) : Load(place));
        var opening = Tree(cut).ExpandAsync("South");

        var reloading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));
        await cut.InvokeAsync(() => first.SetResult([]));
        await Task.WhenAll(opening, reloading);

        Assert.Equal(["North", "South", "Lake"], Tree(cut).Texts);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldKeepTheOldChildren_WhenTheLoadFails()
    {
        var cut = RenderPlaces(load: (place, _) => _asked.Count > 0
            ? Task.FromException<IEnumerable<Place>>(new InvalidOperationException("Offline")) : Load(place));
        await Tree(cut).ExpandAsync("South");

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));

        Assert.Equal(["North", "South", "Lake"], Tree(cut).Texts);
        Assert.Equal("Offline", Assert.Single(_failures).Message);
        Assert.Equal("Couldn't load these items.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadAgain_WhenTheAppCallsItAsALoadFails()
    {
        var cut = RenderPlaces(load: (place, _) => _asked.Count > 0 && _failures.Count == 0
            ? Task.FromException<IEnumerable<Place>>(new InvalidOperationException("Offline")) : Load(place));
        _onFailed = () => cut.Instance.ReloadChildrenAsync(4);
        await Tree(cut).ExpandAsync("South");
        _server[4] = [new(7, "Creek")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4))
            .WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(["North", "South", "Creek"], Tree(cut).Texts);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadTheNewChildrenOnOpening_WhenTheRowClosesMeanwhile()
    {
        var cut = RenderPlaces(load: async (place, cancel) =>
        {
            if (_asked.Count == 1)
            {
                _asked.Add(place.Id);
                await Task.Delay(Timeout.Infinite, cancel);
            }

            return await Load(place);
        });
        await Tree(cut).ExpandAsync("South");
        _server[4] = [new(7, "Creek")];

        var reloading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));
        await Tree(cut).CollapseAsync("South");
        await reloading;
        await Tree(cut).ExpandAsync("South");

        Assert.Equal(["North", "South", "Creek"], Tree(cut).Texts);
        Assert.Equal([4, 4, 4], _asked);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadNothing_WhenTheRowHasNotLoadedOrIsGone()
    {
        var cut = RenderPlaces();

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));
        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(99));

        Assert.Empty(_asked);
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLeaveANewChildUnchecked_WhenItsParentIsChecked()
    {
        var cut = RenderPlaces(parameters => parameters.Add(tree => tree.Checkable, true));
        await Tree(cut).ExpandAsync("South");
        await Tree(cut).CheckAsync("South");
        _server[4] = [new(5, "Lake"), new(7, "Creek")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(4));

        Assert.Equal(("mixed", "true", "false"), (Checked("South"), Checked("South", "Lake"), Checked("South", "Creek")));

        string? Checked(params string[] path) => Tree(cut).Item(path).GetAttribute("aria-checked");
    }

    private void Move(int id, int from, int to)
    {
        var moved = _server[from].Single(place => place.Id == id);
        _server[from] = [.. _server[from].Where(place => place.Id != id)];
        _server[to] = [.. _server[to], moved];
    }

    private Task<IEnumerable<Place>> Load(Place place) =>
        Ask(place, Task.FromResult<IEnumerable<Place>>(_server.GetValueOrDefault(place.Id) ?? []));

    private Task<IEnumerable<Place>> Ask(Place place, Task<IEnumerable<Place>> answer)
    {
        _asked.Add(place.Id);
        return answer;
    }

    private static TbTreeDriver Tree(IRenderedComponent<TbTreeView<Place, int>> cut) => cut.Tb().Tree("Places");

    private IRenderedComponent<TbTreeView<Place, int>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbTreeView<Place, int>>>? configure = null,
        Func<Place, CancellationToken, Task<IEnumerable<Place>>>? load = null) =>
        Render<TbTreeView<Place, int>>(parameters =>
        {
            parameters.Add(tree => tree.Items, [new(1, "North"), new(4, "South")])
                .Add(tree => tree.KeySelector, place => place.Id).Add(tree => tree.ItemText, place => place.Name)
                .Add(tree => tree.AriaLabel, "Places")
                .Add(tree => tree.LoadChildren, load ?? ((place, _) => Load(place)))
                .Add(tree => tree.OnLoadFailed, (Exception failure) =>
                {
                    _failures.Add(failure);
                    return _onFailed?.Invoke() ?? Task.CompletedTask;
                });
            configure?.Invoke(parameters);
        });
}
