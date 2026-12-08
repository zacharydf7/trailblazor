using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A tree grid whose top rows come from a DataProvider and whose rows load their children as they open.
public class TbDataGridProviderTreeTests : BunitContext
{
    public TbDataGridProviderTreeTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Folder(int Id, string Name);

    private static readonly Folder[] Top = [new(1, "Docs"), new(5, "Photos"), new(7, "Music")];

    private static readonly Dictionary<int, Folder[]> Children = new()
    {
        [1] = [new(2, "Notes"), new(3, "Plans")],
        [2] = [new(4, "Drafts")],
        [3] = [],
        [5] = [],
        [7] = [],
    };

    private readonly List<GridRequest> _requests = [];
    private readonly List<string> _asked = [];
    private Folder[] _top = Top;
    // The next request waits for this, then answers with the top rows as they were when it was asked.
    private TaskCompletionSource? _hold;
    // The TotalCount the provider gives, when it isn't the number of top rows.
    private int? _totalCount;

    // The provider pages the top rows in the order it keeps them, whatever the grid's sort.
    private async Task<GridResult<Folder>> ProvideAsync(GridRequest request, CancellationToken _)
    {
        _requests.Add(request);
        var top = _top;
        if (_hold is { } hold)
        {
            _hold = null;
            await hold.Task;
        }

        var page = top.Skip(request.StartIndex).Take(request.Count ?? top.Length);
        return new GridResult<Folder>([.. page], _totalCount ?? top.Length);
    }

    private Task<IEnumerable<Folder>> LoadChildrenAsync(Folder folder, CancellationToken _)
    {
        _asked.Add(folder.Name);
        return Task.FromResult<IEnumerable<Folder>>(Children[folder.Id]);
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowTheRowsTheProviderGives_WhenALoadedChildIsNowATopRow()
    {
        var cut = RenderFolders();
        await cut.Find("tr[data-key='1'] [data-part=tree-toggle]").ClickAsync(new());
        _top = [Top[0], Children[1][0]];

        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(["1", "2"], cut.FindAll("tbody tr[data-part=row]").Select(row => row.GetAttribute("data-key")));
        Assert.Empty(cut.FindAll("[data-part=failed]"));
    }

    private IRenderedComponent<TbDataGrid<Folder>> RenderFolders(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Folder>>>? configure = null,
        Func<Folder, CancellationToken, Task<IEnumerable<Folder>>>? load = null) =>
        Render<TbDataGrid<Folder>>(parameters =>
        {
            parameters.Add(grid => grid.DataProvider, ProvideAsync).Add(grid => grid.AriaLabel, "Folders")
                .Add(grid => grid.KeySelector, folder => folder.Id)
                .Add(grid => grid.LoadChildren, load ?? LoadChildrenAsync)
                .AddChildContent<TbColumn<Folder, object?>>(column => column.Add(name => name.Field,
                    folder => folder.Name)
                    .Add(name => name.Sortable, true).Add(name => name.Filterable, true));
            configure?.Invoke(parameters);
        });

    private IRenderedComponent<TbDataGrid<Folder>> RenderVirtualFolders(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Folder>>>? configure = null,
        Func<Folder, CancellationToken, Task<IEnumerable<Folder>>>? load = null) =>
        RenderFolders(parameters =>
        {
            parameters.Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem");
            configure?.Invoke(parameters);
        }, load);

    // Each drawn row's aria-rowindex, aria-level, aria-posinset and aria-setsize, and its name.
    private static List<string> Places(IRenderedComponent<TbDataGrid<Folder>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=row]").Select(row => string.Join(" ", row.GetAttribute("aria-rowindex"),
            row.GetAttribute("aria-level"), row.GetAttribute("aria-posinset"), row.GetAttribute("aria-setsize"),
            row.QuerySelector("td[data-column=Name]")!.TextContent.Trim()))];

    private static string? RowCount(IRenderedComponent<TbDataGrid<Folder>> cut) =>
        cut.Find("table").GetAttribute("aria-rowcount");

    private static Task ToggleAsync(IRenderedComponent<TbDataGrid<Folder>> cut, int id) =>
        cut.Find($"tbody tr[data-key='{id}'] [data-part=tree-toggle]").ClickAsync(new());

    private static List<string> Lines(IRenderedComponent<TbDataGrid<Folder>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=row]").Select(row =>
            $"{row.GetAttribute("aria-level")} {row.QuerySelector("td[data-column=Name]")!.TextContent.Trim()}")];

    [Fact]
    public async Task ExpandAsync_ShouldLoadTheChildrenUnderAProvidersRow_WhenTheRowOpens()
    {
        var cut = RenderFolders();
        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut)));

        await cut.Tb().Grid("Folders").ExpandAsync("Docs");

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal("treegrid", cut.Find("table").GetAttribute("role"));
    }

    [Fact]
    public async Task PageSize_ShouldPageTheTopRows_WhenTheyComeFromAProvider()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.PageSize, 2));
        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "1 Photos"], Lines(cut)));

        await cut.Tb().Grid("Folders").ExpandAsync("Docs");

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos"], Lines(cut));
        Assert.All(_requests, request => Assert.Equal(2, request.Count));
    }

    [Fact]
    public async Task Sort_ShouldOrderTheChildrenAndLeaveTheTopRowsToTheProvider_WhenAColumnIsSorted()
    {
        var cut = RenderFolders();
        var grid = cut.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");

        await grid.SortAsync("Name", descending: true);

        Assert.Equal(["1 Docs", "2 Plans", "2 Notes", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal(SortDirection.Descending, Assert.Single(_requests[^1].Sorts).Direction);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldListEachTopRowWithTheChildrenLoadedUnderIt_WhenCalled()
    {
        var cut = RenderFolders();
        await cut.Tb().Grid("Folders").ExpandAsync("Docs");

        var csv = await cut.Instance.ExportCsvAsync();

        Assert.Equal(["Name", "Docs", "Notes", "Plans", "Photos", "Music"],
            csv.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task GoToPageAsync_ShouldAskForTheNextTopRows_WhenTheSecondPageShows()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.PageSize, 2));
        var grid = cut.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");

        await grid.GoToPageAsync(2);

        Assert.Equal(["1 Music"], Lines(cut));
        Assert.Equal(2, _requests[^1].StartIndex);
    }

    [Fact]
    public void State_ShouldPageTheTopRows_WhenItHasAPageSizeForAProvidersTree()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.State, new GridState { PageSize = 2 }));

        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "1 Photos"], Lines(cut)));
        Assert.Equal(2, _requests[^1].Count);
    }

    [Fact]
    public async Task Filter_ShouldGoToTheProviderAndKeepTheLoadedChildren_WhenAFilterApplies()
    {
        var cut = RenderFolders();
        var grid = cut.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");

        await grid.FilterAsync("Name", "o");

        Assert.Equal("Name", Assert.Single(_requests[^1].Filters).Column);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
        await grid.CollapseAsync("Docs");
        Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public void ExpandedParents_ShouldShowTheLoadedChildren_WhenTheAppOpensARowAgain()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.ExpandedParents, [Top[0]]));
        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut)));
        cut.Render(parameters => parameters.Add(grid => grid.ExpandedParents, []));
        Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut));

        cut.Render(parameters => parameters.Add(grid => grid.ExpandedParents, [Top[0]]));

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldOpenTheRowsAboveTheRow_WhenAPagedProvidersTreeHasThemClosed()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.PageSize, 2));
        var grid = cut.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");
        await grid.CollapseAsync("Docs");

        _ = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Children[1][1]));

        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos"], Lines(cut)));
    }

    [Fact]
    public void Virtualize_ShouldAskForEveryTopRowAtOnceAndNumberThem_WhenAProvidersTreeVirtualizes()
    {
        var cut = RenderVirtualFolders();

        cut.WaitForAssertion(() => Assert.Equal(["3 1 1 3 Docs", "4 1 2 3 Photos", "5 1 3 3 Music"], Places(cut)));
        // The header, the filter row and three rows.
        Assert.Equal("5", RowCount(cut));
        var request = Assert.Single(_requests);
        Assert.Equal(0, request.StartIndex);
        Assert.Null(request.Count);
    }

    [Fact]
    public async Task ExpandAsync_ShouldLoadTheChildrenInPlaceAndNumberTheRowsBelowAgain_WhenAVirtualizedRowOpens()
    {
        var cut = RenderVirtualFolders();
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));

        await ToggleAsync(cut, 1);

        Assert.Equal(["3 1 1 3 Docs", "4 2 1 2 Notes", "5 2 2 2 Plans", "6 1 2 3 Photos", "7 1 3 3 Music"],
            Places(cut));
        Assert.Equal("7", RowCount(cut));
        Assert.Equal("true", cut.Find("tbody tr[data-key='1']").GetAttribute("aria-expanded"));
        Assert.Equal(["Docs"], _asked);
        Assert.Single(_requests);
    }

    [Fact]
    public async Task CollapseAsync_ShouldHideTheChildrenAndKeepThemLoaded_WhenAVirtualizedRowCloses()
    {
        var cut = RenderVirtualFolders();
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        await ToggleAsync(cut, 1);

        await ToggleAsync(cut, 1);

        Assert.Equal(["3 1 1 3 Docs", "4 1 2 3 Photos", "5 1 3 3 Music"], Places(cut));
        Assert.Equal("5", RowCount(cut));
        await ToggleAsync(cut, 1);
        Assert.Equal(5, Places(cut).Count);
        Assert.Equal(["Docs"], _asked);
        Assert.Single(_requests);
    }

    [Fact]
    public async Task ExpandAsync_ShouldLoadEachLevelUnderItsParent_WhenAVirtualizedChildOpens()
    {
        var cut = RenderVirtualFolders();
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        await ToggleAsync(cut, 1);

        await ToggleAsync(cut, 2);

        Assert.Equal(["3 1 1 3 Docs", "4 2 1 2 Notes", "5 3 1 1 Drafts", "6 2 2 2 Plans", "7 1 2 3 Photos",
            "8 1 3 3 Music"], Places(cut));
        Assert.Equal("8", RowCount(cut));
        // Left on a child goes to the row its parent-row names, even when the parent isn't drawn.
        Assert.Equal("4", cut.Find("tbody tr[data-key='4']").GetAttribute("data-parent-row"));
        Assert.Equal(["Docs", "Notes"], _asked);
    }

    [Fact]
    public async Task Toggle_ShouldCloseTheRowAndReportIt_WhenAVirtualizedRowsChildrenFailToLoad()
    {
        var host = Render<AnnouncerHost>();
        var failures = new List<Exception>();
        var cut = RenderVirtualFolders(parameters => parameters.Add(grid => grid.OnLoadFailed,
                (Exception failure) => failures.Add(failure)),
            (_, _) => Task.FromException<IEnumerable<Folder>>(new InvalidOperationException("offline")));
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));

        await ToggleAsync(cut, 1);

        Assert.Equal("offline", Assert.Single(failures).Message);
        Assert.Equal("false", cut.Find("tbody tr[data-key='1']").GetAttribute("aria-expanded"));
        Assert.Equal(["3 1 1 3 Docs", "4 1 2 3 Photos", "5 1 3 3 Music"], Places(cut));
        Assert.Equal("5", RowCount(cut));
        host.WaitForAssertion(() => Assert.Contains("Couldn't load the rows.", host.Find("[role=status]").TextContent));
    }

    [Fact]
    public async Task Toggle_ShouldDropTheChildren_WhenAVirtualizedRowClosesBeforeTheyLoad()
    {
        var waiting = new TaskCompletionSource<IEnumerable<Folder>>();
        CancellationToken token = default;
        var cut = RenderVirtualFolders(load: (_, cancel) =>
        {
            token = cancel;
            return waiting.Task;
        });
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        var opening = ToggleAsync(cut, 1);
        Assert.Equal("true", cut.Find("tbody tr[data-key='1']").GetAttribute("aria-busy"));

        await ToggleAsync(cut, 1);
        waiting.SetResult(Children[1]);
        await opening;

        Assert.True(token.IsCancellationRequested);
        Assert.Equal(["3 1 1 3 Docs", "4 1 2 3 Photos", "5 1 3 3 Music"], Places(cut));
        Assert.Equal("5", RowCount(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldDropAnOlderLoadOfTheTopRows_WhenANewerOneEndsFirst()
    {
        var cut = RenderVirtualFolders();
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        var hold = _hold = new();
        var older = cut.InvokeAsync(cut.Instance.RefreshAsync);
        _top = [new(7, "Music")];

        await cut.InvokeAsync(cut.Instance.RefreshAsync);
        hold.SetResult();
        await older;

        Assert.Equal(["3 1 1 1 Music"], Places(cut));
        Assert.Equal("3", RowCount(cut));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldOpenTheRowsAboveAndScrollToItsLine_WhenAVirtualizedTreesRowIsClosedIn()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js");
        script.SetupModule("createDataGrid", _ => true);
        script.Mode = JSRuntimeMode.Loose;
        var cut = RenderVirtualFolders();
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Children[1][1]));

        Assert.Equal(5, Places(cut).Count);
        Assert.Equal(["3", 2], script.Invocations["scrollToRow"].Single().Arguments);
    }

    [Fact]
    public async Task Filter_ShouldCountTheTopRowsTheProviderGave_WhenAVirtualizedTreeHasAnOpenRow()
    {
        var host = Render<AnnouncerHost>();
        _totalCount = 1_000;
        var cut = RenderVirtualFolders();
        var grid = cut.Tb().Grid("Folders");
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        await ToggleAsync(cut, 1);

        await grid.FilterAsync("Name", "o");

        host.WaitForAssertion(() => Assert.Contains("Rows shown: 3.", host.Find("[role=status]").TextContent));
        Assert.Equal("7", RowCount(cut));
    }

    [Fact]
    public async Task SelectAll_ShouldSelectTheRowsShown_WhenAVirtualizedProvidersTreeSelectsMany()
    {
        IReadOnlyCollection<Folder> selected = [];
        var cut = RenderVirtualFolders(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, items => selected = items));
        cut.WaitForAssertion(() => Assert.Equal(3, Places(cut).Count));
        await ToggleAsync(cut, 1);
        // Notes' child Drafts loads, then hides as Notes closes.
        await ToggleAsync(cut, 2);
        await ToggleAsync(cut, 2);
        string[] shown = ["Docs", "Notes", "Plans", "Photos", "Music"];

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal(shown, selected.Select(folder => folder.Name));
        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Empty(selected);
        // The script raises this for Ctrl+A on a table that has data-select-all.
        Assert.True(cut.Find("table").HasAttribute("data-select-all"));
        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);
        Assert.Equal(shown, selected.Select(folder => folder.Name));
    }

    [Fact]
    public async Task ExpandAsync_ShouldScrollToTheRowAndOpenIt_WhenAVirtualizedProvidersTreeHasItFarDown()
    {
        _top = [.. Enumerable.Range(1, 500).Select(id => new Folder(id, $"Folder {id}"))];
        var cut = RenderVirtualFolders(parameters => parameters.Add(grid => grid.ExpandedParents, [_top[299]]),
            (folder, _) => Task.FromResult<IEnumerable<Folder>>([new(100_000 + folder.Id, $"File {folder.Id}")]));
        var grid = cut.Tb().Grid("Folders");
        cut.WaitForAssertion(() => Assert.Contains("3 1 1 500 Folder 1", Places(cut)));
        Assert.DoesNotContain(Places(cut), place => place.EndsWith("Folder 450", StringComparison.Ordinal));

        await grid.ExpandAsync("Folder 450");

        Assert.Contains("454 2 1 1 File 450", Places(cut));
        await grid.CollapseAsync("Folder 300");
        Assert.Equal("false", cut.Find("tbody tr[data-key='300']").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("tbody tr[data-key='100300']"));
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNoRows_WhenAVirtualizedProvidersTreePrerenders()
    {
        var state = AddBunitPersistentComponentState();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        RenderVirtualFolders(parameters => parameters.Add(grid => grid.PrerenderKey, "folders"));

        state.TriggerOnPersisting();

        Assert.Single(_requests);
        Assert.False(state.TryTake<JsonElement>("folders", out _));
    }

    [Fact]
    public void PrerenderKey_ShouldAskTheProviderAndNumberItsRows_WhenAVirtualizedProvidersTreeTurnsInteractive()
    {
        // Rows kept under the same key, as a grid without Virtualize keeps them.
        AddBunitPersistentComponentState().Persist("folders",
            new { Asked = (string?)null, Items = new[] { new Folder(9, "Kept") }, TotalCount = 1 });
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var hold = _hold = new();

        var cut = RenderVirtualFolders(parameters => parameters.Add(grid => grid.PrerenderKey, "folders"));

        Assert.Empty(Places(cut));
        hold.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(["3 1 1 3 Docs", "4 1 2 3 Photos", "5 1 3 3 Music"], Places(cut)));
        Assert.Equal("5", RowCount(cut));
        Assert.Single(_requests);
    }

    [Fact]
    public void PrerenderKey_ShouldShowTheKeptTopRowsWithTheChildrenUnderThem_WhenAPagedProvidersTreeTurnsInteractive()
    {
        void Configure(ComponentParameterCollectionBuilder<TbDataGrid<Folder>> parameters) => parameters
            .Add(grid => grid.PageSize, 2).Add(grid => grid.PrerenderKey, "folders")
            .Add(grid => grid.ExpandedParents, [Top[0]]);
        var state = AddBunitPersistentComponentState();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        RenderFolders(Configure);
        state.TriggerOnPersisting();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderFolders(Configure);

        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos"], Lines(cut)));
        Assert.Single(_requests);
        Assert.Equal(["Docs", "Docs"], _asked);
    }
}
