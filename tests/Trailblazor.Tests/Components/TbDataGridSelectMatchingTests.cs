using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// With AllMatching bound, the header's box selects every row the provider would give, loaded or not.
public class TbDataGridSelectMatchingTests : BunitContext
{
    private static readonly Trail[] Trails = [.. Enumerable.Range(1, 12).Select(id => new Trail(id,
        id % 3 == 0 ? $"Ridge {id}" : $"Hollow {id}"))];

    private readonly List<GridRequest> _requests = [];
    private GridSelection? _allMatching;
    private IReadOnlyCollection<Trail> _selected = [];
    private bool _showsIds;

    public TbDataGridSelectMatchingTests()
    {
        this.AddTrailblazor();
    }

    private sealed record Trail(int Id, string Name);

    [Fact]
    public async Task SelectAll_ShouldSelectEveryMatchingRowAndTellTheApp_WhenAVirtualizedGridBindsAllMatching()
    {
        var cut = RenderGrid(virtualize: true);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr[data-part=row]")));

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.NotNull(_allMatching);
        Assert.Equal((0, null, 12), (_allMatching.Request.StartIndex, _allMatching.Request.Count, _allMatching.Count));
        Assert.Empty(_allMatching.Except);
        Assert.All(cut.FindAll("tr[data-part=row]"), row => Assert.True(row.HasAttribute("data-selected")));
        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("checked"));
    }

    [Fact]
    public async Task SelectAll_ShouldSelectTheRowsOfOtherPages_WhenAPagedGridBindsAllMatching()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();
        await grid.GoToPageAsync(3);

        Assert.Equal(12, _allMatching?.Count);
        Assert.Equal(grid.Rows, grid.Selected);
        Assert.Equal(4, grid.Selected.Count);
    }

    [Fact]
    public async Task SelectAll_ShouldReadOutHowManyRowsAreSelected_WhenEveryMatchingRowIsCounted()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        host.WaitForAssertion(() => Assert.Equal(["12 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task SelectAll_ShouldReadNothingNewOut_WhenEveryMatchingRowIsAlreadySelected()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        Assert.Equal(["12 selected"], host.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public async Task SelectAll_ShouldReadOutHowManyRowsAreSelected_WhenSomeMatchingRowsWereUnselected()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();
        await grid.UnselectAsync("Hollow 2");

        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        host.WaitForAssertion(() => Assert.Equal(["12 selected", "12 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task SelectAll_ShouldSayEveryMatchingRowIsSelected_WhenTheProviderDoesntCountThem()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid(counted: false);
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        Assert.NotNull(_allMatching);
        Assert.Null(_allMatching.Count);
        host.WaitForAssertion(() => Assert.Equal(["All matching rows selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task SelectAll_ShouldReadNothingNewOut_WhenEveryMatchingRowIsUnselected()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });

        Assert.Null(_allMatching);
        Assert.Equal(["12 selected"], host.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public async Task Labels_ShouldWordEveryMatchingRowSelected_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid(counted: false);
        cut.Render(parameters => parameters.Add(grid => grid.Labels,
            new DataGridLabels { AllMatchingSelected = "Every match picked" }));
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        host.WaitForAssertion(() => Assert.Equal(["Every match picked"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Unselect_ShouldListTheRowsKeyAndCountOneFewer_WhenEveryMatchingRowIsSelected()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await grid.UnselectAsync("Hollow 2");

        Assert.Equal([2], _allMatching!.Except.Cast<int>());
        Assert.Equal(11, _allMatching.Count);
        Assert.False(grid.Row("Hollow 2").HasAttribute("data-selected"));
        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("data-mixed"));
    }

    [Fact]
    public async Task Select_ShouldTakeTheRowOffTheExceptions_WhenItIsCheckedAgain()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();
        await grid.UnselectAsync("Hollow 2");

        await grid.SelectAsync("Hollow 2");

        Assert.Empty(_allMatching!.Except);
        Assert.Null(cut.Find("[data-part=select-all]").GetAttribute("data-mixed"));
    }

    [Fact]
    public async Task SelectAll_ShouldClearTheSelection_WhenTheHeadersBoxIsUncheckedWithEveryRowSelected()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });

        Assert.Null(_allMatching);
        Assert.Empty(grid.Selected);
    }

    [Fact]
    public async Task SelectAll_ShouldSelectEveryMatchingRowAgain_WhenTheHeadersBoxIsMixed()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();
        await grid.UnselectAsync("Hollow 2");

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Empty(_allMatching!.Except);
        Assert.Equal(12, _allMatching.Count);
    }

    [Fact]
    public async Task SelectAll_ShouldEmptyTheSelectedItems_WhenRowsWereSelectedBefore()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAsync("Hollow 1");
        Assert.Single(_selected);

        await grid.SelectAllAsync();

        Assert.Empty(_selected);
        Assert.NotNull(_allMatching);
    }

    [Fact]
    public async Task SelectAll_ShouldHoldTheFiltersAndSearch_WhenTheRowsAreFiltered()
    {
        var cut = RenderGrid(search: true);
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.FilterAsync("Name", "Ridge");
        await grid.SearchAsync("1");

        await grid.SelectAllAsync();

        Assert.Equal("Name", Assert.Single(_allMatching!.Request.Filters).Column);
        Assert.Equal("1", _allMatching.Request.Search);
        Assert.Equal(1, _allMatching.Count);
    }

    [Fact]
    public async Task SelectAll_ShouldHoldTheQuery_WhenTheGridHasOne()
    {
        var query = new QueryGroup();
        var cut = RenderGrid();
        cut.Render(parameters => parameters.Add(grid => grid.Query, query));
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        Assert.Same(query, _allMatching?.Request.Query);
    }

    [Fact]
    public async Task Query_ShouldClearEveryMatchingRow_WhenTheGridsQueryChanges()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        cut.Render(parameters => parameters.Add(component => component.Query, new QueryGroup { Not = true })
            .Add(component => component.AllMatching, _allMatching));

        Assert.Null(_allMatching);
    }

    [Fact]
    public async Task Filter_ShouldClearEveryMatchingRowAndTellTheApp_WhenTheFiltersChange()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await grid.FilterAsync("Name", "Ridge");

        Assert.Null(_allMatching);
        Assert.Empty(grid.Selected);
    }

    [Fact]
    public async Task Sort_ShouldKeepEveryMatchingRowSelected_WhenTheRowsAreSorted()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        await grid.SortAsync("Name", descending: true);

        Assert.NotNull(_allMatching);
        Assert.Equal(grid.Rows, grid.Selected);
    }

    [Fact]
    public async Task CtrlA_ShouldSelectEveryMatchingRow_WhenAllMatchingIsBound()
    {
        var cut = RenderGrid(virtualize: true);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr[data-part=row]")));

        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        Assert.Equal(12, _allMatching?.Count);
        Assert.NotNull(cut.Find("table").GetAttribute("data-select-all"));
    }

    [Fact]
    public async Task ShiftClick_ShouldTakeTheRangeOffTheExceptions_WhenEveryMatchingRowIsSelected()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();
        await grid.UnselectAsync("Hollow 2");
        await grid.UnselectAsync("Ridge 3");

        await grid.Row("Hollow 4").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal([2], _allMatching!.Except.Cast<int>());
        Assert.Equal(11, _allMatching.Count);
    }

    [Fact]
    public async Task AllMatching_ShouldSelectEveryRowButTheExceptions_WhenTheParentSetsIt()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        cut.Render(parameters => parameters.Add(component => component.AllMatching,
            new GridSelection(new GridRequest(0, null, []), [3])));

        Assert.Equal(["Hollow 1", "Hollow 2", "Hollow 4"], grid.Selected.Select(row => row[0]));
        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("data-mixed"));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void AllMatching_ShouldStaySelected_WhenTheGridStartsWithItsSearch(bool virtualize)
    {
        _allMatching = new GridSelection(new GridRequest(0, null, []) { Search = "ridge" }, []);

        var cut = RenderGrid(virtualize, configure: parameters => parameters.Add(grid => grid.SearchText, "ridge")
            .Add(grid => grid.AllMatching, _allMatching));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr[data-part=row]")));
        Assert.All(cut.FindAll("tr[data-part=row]"), row => Assert.True(row.HasAttribute("data-selected")));
        Assert.NotNull(_allMatching);
    }

    [Fact]
    public async Task State_ShouldClearEveryMatchingRow_WhenItHidesASearchedColumn()
    {
        _showsIds = true;
        var cut = RenderGrid(configure: parameters => parameters.Add(grid => grid.HideableColumns, true)
            .Add(grid => grid.State, new GridState { Search = "ridge" }));
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();
        Assert.NotNull(_allMatching);

        cut.Render(parameters => parameters.Add(component => component.AllMatching, _allMatching)
            .Add(component => component.State, new GridState { Search = "ridge", HiddenColumns = ["Id"] }));

        Assert.Null(_allMatching);
    }

    [Fact]
    public async Task AllMatching_ShouldGiveWayToTheItems_WhenTheParentSetsSelectedItems()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAllAsync();

        cut.Render(parameters => parameters.Add(component => component.SelectedItems, [Trails[1]])
            .Add(component => component.AllMatching, _allMatching));

        Assert.Equal(["Hollow 2"], grid.Selected.Select(row => row[0]));
        Assert.Null(_allMatching);
    }

    [Fact]
    public async Task AllMatching_ShouldEmptyTheSelectedItemsAndTellTheApp_WhenTheParentSetsIt()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.SelectAsync("Hollow 1");

        cut.Render(parameters => parameters.Add(component => component.SelectedItems, _selected)
            .Add(component => component.AllMatching, new GridSelection(new GridRequest(0, null, []), [])));

        Assert.Empty(_selected);
        Assert.Equal(grid.Rows, grid.Selected);
    }

    [Fact]
    public async Task SelectAll_ShouldCountNoRows_WhenTheProviderDoesNotCountThem()
    {
        var cut = RenderGrid(counted: false);
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        Assert.NotNull(_allMatching);
        Assert.Null(_allMatching.Count);
    }

    [Fact]
    public async Task ExportCsv_ShouldAskForTheMatchingRowsLessThoseUnchecked_WhenEveryMatchingRowIsSelected()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();
        await grid.FilterAsync("Name", "Ridge");
        await grid.SelectAllAsync();
        await grid.UnselectAsync("Ridge 6");

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync(GridExportRows.Selected));

        Assert.Equal(["Name", "Ridge 3", "Ridge 9", "Ridge 12"],
            csv.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries));
        Assert.Null(_requests[^1].Count);
    }

    [Fact]
    public async Task SelectAll_ShouldSelectOnlyThePage_WhenAllMatchingIsNotBound()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.DataProvider, LoadAsync).Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.PageSize, 4).Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => _selected = changed)
            .Add(grid => grid.ChildContent, Columns));
        var grid = cut.Tb().Grid("Trails");
        await grid.WaitForRowsAsync();

        await grid.SelectAllAsync();

        Assert.Equal(4, _selected.Count);
    }

    private IRenderedComponent<TbDataGrid<Trail>> RenderGrid(bool virtualize = false, bool counted = true,
        bool search = false, Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? configure = null) =>
        Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.DataProvider, (request, cancel) => LoadAsync(request, cancel, counted))
                .Add(grid => grid.KeySelector, trail => trail.Id).Add(grid => grid.ShowSearch, search)
                .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
                .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => _selected = changed)
                .Add(grid => grid.AllMatchingChanged, (GridSelection? changed) => _allMatching = changed)
                .Add(grid => grid.ChildContent, Columns);
            if (virtualize)
            {
                parameters.Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "10rem");
            }
            else
            {
                parameters.Add(grid => grid.PageSize, 4);
            }

            configure?.Invoke(parameters);
        });

    private Task<GridResult<Trail>> LoadAsync(GridRequest request, CancellationToken cancel) =>
        LoadAsync(request, cancel, counted: true);

    // Filters by the text a name holds, which is all the Name column's filter and the search ask of it.
    private Task<GridResult<Trail>> LoadAsync(GridRequest request, CancellationToken cancel, bool counted)
    {
        _requests.Add(request);
        IEnumerable<Trail> trails = Trails;
        foreach (var text in request.Filters.SelectMany(filter => filter.Values).Append(request.Search))
        {
            trails = trails.Where(trail => text is not string held
                || trail.Name.Contains(held, StringComparison.OrdinalIgnoreCase));
        }

        if (request.Sorts is [{ Direction: SortDirection.Descending }, ..])
        {
            trails = trails.Reverse();
        }

        List<Trail> matched = [.. trails];
        var page = matched.Skip(request.StartIndex).Take(request.Count ?? matched.Count).ToList();
        return Task.FromResult(counted ? new GridResult<Trail>(page, matched.Count)
            : new GridResult<Trail>(page, null) { HasMore = request.StartIndex + page.Count < matched.Count });
    }

    private void Columns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Trail, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.Name));
        builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Sortable), true);
        builder.AddAttribute(3, nameof(TbColumn<Trail, object?>.Filterable), true);
        builder.CloseComponent();
        if (_showsIds)
        {
            builder.OpenComponent<TbColumn<Trail, object?>>(4);
            builder.AddAttribute(5, nameof(TbColumn<Trail, object?>.Field),
                (Expression<Func<Trail, object?>>)(trail => trail.Id));
            builder.AddAttribute(6, nameof(TbColumn<Trail, object?>.Filterable), true);
            builder.CloseComponent();
        }
    }
}
