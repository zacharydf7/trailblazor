using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Swapping one loaded row's item, as after a dialog changes it, without asking the provider again.
public class TbDataGridReplaceItemTests : BunitContext
{
    private readonly List<Hike> _hikes =
        [new(1, "Pine Hollow", "Easy", 6), new(2, "Eagle Ridge", "Hard", 14), new(3, "Cedar Flats", "Easy", 4)];

    private int _loads;
    private Task _loadWithoutGroups = Task.CompletedTask;

    public TbDataGridReplaceItemTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Trail, string Difficulty, int Km);

    private async Task<GridResult<Hike>> LoadAsync(GridRequest request, CancellationToken cancel)
    {
        _loads++;
        await (request.Groups.Count == 0 ? _loadWithoutGroups : Task.CompletedTask);
        if (request.Groups.Count > 0 && request.Group.Count == 0)
        {
            return new([], _hikes.Count)
            {
                Groups = [.. _hikes.GroupBy(hike => hike.Difficulty).Select(hikes => new GridGroup(hikes.Key, hikes.Count()))],
            };
        }

        var rows = _hikes.Where(hike => request.Group.Count == 0 || Equals(request.Group[0], hike.Difficulty)).ToList();
        return new([.. rows.Skip(request.StartIndex).Take(request.Count ?? rows.Count)], rows.Count);
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? more = null) => Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.DataProvider, LoadAsync).Add(grid => grid.KeySelector, hike => hike.Id)
                .Add(grid => grid.AriaLabel, "Hikes").AddChildContent(Columns);
            more?.Invoke(parameters);
        });

    private static readonly RenderFragment Columns = builder =>
    {
        AddColumn(builder, 0, hike => hike.Trail);
        AddColumn(builder, 10, hike => hike.Difficulty);
        AddColumn(builder, 20, hike => hike.Km);
    };

    private static void AddColumn<TValue>(RenderTreeBuilder builder, int at,
        System.Linq.Expressions.Expression<Func<Hike, TValue>> field)
    {
        builder.OpenComponent<TbColumn<Hike, TValue>>(at);
        builder.AddComponentParameter(at + 1, "Field", field);
        builder.AddComponentParameter(at + 2, "Groupable", true);
        builder.AddComponentParameter(at + 3, "Sortable", true);
        builder.AddComponentParameter(at + 4, "Editable", true);
        builder.CloseComponent();
    }

    private static List<string> Trails(IRenderedComponent<TbDataGrid<Hike>> grid) =>
        [.. grid.FindAll("tbody tr[data-key]").Select(row => row.QuerySelector("td[data-column=Trail]")!.TextContent.Trim())];

    private static Task ToggleDetailsAsync(IRenderedComponent<TbDataGrid<Hike>> grid, int id) =>
        grid.Find($"tr[data-key='{id}'] [data-part=detail-toggle]").ClickAsync(new MouseEventArgs());

    private static Task<bool> ReplaceAsync(IRenderedComponent<TbDataGrid<Hike>> grid, Hike hike) =>
        grid.InvokeAsync(() => grid.Instance.ReplaceItem(hike));

    [Fact]
    public async Task ReplaceItem_ShouldShowTheItemInItsPlaceWithoutALoad_WhenItsRowIsShown()
    {
        var grid = RenderHikes(parameters => parameters.Add(component => component.Sorts, [new GridSort("Trail", SortDirection.Descending)]));
        var loads = _loads;

        var replaced = await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });

        Assert.True(replaced);
        Assert.Equal(["Pine Hollow", "Zenith Ridge", "Cedar Flats"], Trails(grid));
        Assert.Equal(loads, _loads);
    }

    [Fact]
    public async Task ReplaceItem_ShouldDrawOnlyItsRow_WhenOthersAreShown()
    {
        var drawn = new List<int>();
        var grid = RenderHikes(parameters => parameters.AddChildContent<TbTemplateColumn<Hike>>(column => column
            .Add(template => template.Title, "Drawn").Add(template => template.CellTemplate, hike =>
            {
                drawn.Add(hike.Id);
                return "";
            })));
        drawn.Clear();

        await ReplaceAsync(grid, _hikes[1] with { Km = 15 });

        Assert.Equal([2], drawn);
    }

    [Fact]
    public async Task ReplaceItem_ShouldReturnFalseAndChangeNothing_WhenNoLoadedRowHasTheKey()
    {
        var grid = RenderHikes(parameters => parameters.Add(component => component.PageSize, 2));

        var replaced = await ReplaceAsync(grid, _hikes[2] with { Trail = "Zenith Ridge" });

        Assert.False(replaced);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Trails(grid));
    }

    [Fact]
    public async Task ReplaceItem_ShouldKeepTheSelectionAndOpenDetailsOnTheNewItem_WhenTheRowHasThem()
    {
        IReadOnlyCollection<Hike> selected = [];
        IReadOnlyCollection<Hike> expanded = [];
        var grid = RenderHikes(parameters => parameters.Add(component => component.SelectionMode, SelectionMode.Multiple)
            .Add(component => component.SelectedItemsChanged, (IReadOnlyCollection<Hike> hikes) => selected = hikes)
            .Add(component => component.ExpandedItemsChanged, (IReadOnlyCollection<Hike> hikes) => expanded = hikes)
            .Add(component => component.DetailTemplate, hike => $"{hike.Km} km"));
        var hikes = grid.Tb().Grid("Hikes");
        await hikes.SelectAsync("Eagle Ridge");
        await ToggleDetailsAsync(grid, 2);

        await ReplaceAsync(grid, _hikes[1] with { Km = 15 });
        var detail = grid.Find("[data-part=detail]").TextContent;
        await hikes.SelectAsync("Pine Hollow");
        await ToggleDetailsAsync(grid, 1);

        Assert.Equal("15 km", detail);
        Assert.Equal([15, 6], selected.Select(hike => hike.Km));
        Assert.Equal([15, 6], expanded.Select(hike => hike.Km));
    }

    [Fact]
    public async Task ReplaceItem_ShouldReplaceARowOfAClosedGroupToo_WhenTheProviderGroups()
    {
        IReadOnlyCollection<Hike> selected = [];
        var grid = RenderHikes(parameters => parameters.Add(component => component.Groups, ["Difficulty"])
            .Add(component => component.SelectionMode, SelectionMode.Multiple)
            .Add(component => component.SelectedItemsChanged, (IReadOnlyCollection<Hike> hikes) => selected = hikes));
        var hikes = grid.Tb().Grid("Hikes");
        await hikes.ExpandGroupAsync("Difficulty: Hard");
        await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });
        var shown = Trails(grid);
        await hikes.SelectAsync("Zenith Ridge");
        await hikes.CollapseGroupAsync("Difficulty: Hard");
        var loads = _loads;

        await ReplaceAsync(grid, _hikes[1] with { Trail = "Summit Gate" });
        await hikes.ExpandGroupAsync("Difficulty: Easy");
        await hikes.SelectAsync("Pine Hollow");
        var chosen = selected.Select(hike => hike.Trail).ToList();
        await hikes.CollapseGroupAsync("Difficulty: Easy");
        await hikes.ExpandGroupAsync("Difficulty: Hard");

        Assert.Equal(["Zenith Ridge"], shown);
        Assert.Equal(["Summit Gate"], Trails(grid));
        Assert.Equal(["Summit Gate", "Pine Hollow"], chosen);
        // Only the other group's rows.
        Assert.Equal(loads + 1, _loads);
    }

    [Fact]
    public async Task ReplaceItem_ShouldReplaceATopRowAndALoadedChild_WhenTheGridIsATree()
    {
        var child = new Hike(20, "Ridge spur", "Hard", 2);
        var grid = RenderHikes(parameters => parameters.Add(component => component.LoadChildren,
            (hike, _) => Task.FromResult<IEnumerable<Hike>>(hike.Id == 2 ? [child] : [])));
        await grid.Tb().Grid("Hikes").ExpandAsync("Eagle Ridge");

        await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });
        await ReplaceAsync(grid, child with { Trail = "Zenith spur" });

        Assert.Equal(["Pine Hollow", "Zenith Ridge", "Zenith spur", "Cedar Flats"], Trails(grid));
    }

    [Fact]
    public async Task ReplaceItem_ShouldShowTheItem_WhenTheGridIsVirtualized()
    {
        var grid = RenderHikes(parameters => parameters.Add(component => component.Virtualize, true)
            .Add(component => component.Height, "20rem"));
        grid.WaitForAssertion(() => Assert.Equal(3, Trails(grid).Count));
        var loads = _loads;

        var replaced = await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });

        Assert.True(replaced);
        Assert.Equal(["Pine Hollow", "Zenith Ridge", "Cedar Flats"], Trails(grid));
        Assert.Equal(loads, _loads);
    }

    [Fact]
    public async Task ReplaceItem_ShouldKeepWhatIsTypedAndSaveItWithTheNewItem_WhenTheRowIsBeingEdited()
    {
        GridCellEdit<Hike>? saved = null;
        var grid = RenderHikes(parameters => parameters
            .Add(component => component.OnCellEdit, (GridCellEdit<Hike> edit) => saved = edit));

        await grid.Tb().Grid("Hikes").EditCellAsync("Eagle Ridge", "Km", async cell =>
        {
            await cell.NumberField("Km").EnterAsync("20");
            await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });
        });

        Assert.Equal(("Zenith Ridge", 20), (saved?.Item.Trail, saved?.Value));
    }

    [Fact]
    public async Task ReplaceItem_ShouldSaveTheNewValuesOfUntouchedCells_WhenTheRowIsBeingEditedWhole()
    {
        GridRowEdit<Hike>? saved = null;
        var grid = RenderHikes(parameters => parameters.Add(component => component.EditMode, GridEditMode.Row)
            .Add(component => component.OnRowEdit, (GridRowEdit<Hike> edit) => saved = edit));
        var row = await grid.Tb().Grid("Hikes").EditRowAsync("Eagle Ridge");
        await row.Tb().NumberField("Km").EnterAsync("20");

        await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge", Km = 15 });
        await row.SaveAsync();

        Assert.Equal(("Zenith Ridge", 20), (saved?.Values["Trail"], saved?.Values["Km"]));
    }

    [Fact]
    public async Task ReplaceItem_ShouldReplaceTheRow_WhenItsGroupIsClearedAndTheRowsAreStillLoading()
    {
        var loading = new TaskCompletionSource();
        var grid = RenderHikes(parameters => parameters.Add(component => component.Groups, ["Difficulty"]));
        await grid.Tb().Grid("Hikes").ExpandGroupAsync("Difficulty: Hard");
        _loadWithoutGroups = loading.Task;
        grid.Render(parameters => parameters.Add(component => component.Groups, []));

        var replaced = await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });

        Assert.True(replaced);
        Assert.Equal(["Zenith Ridge"], Trails(grid));
        loading.SetResult();
    }

    [Fact]
    public async Task ReplaceItem_ShouldTellAChildFromATopRow_WhenATreeGridHoldsItemsAndLoadsTheirChildren()
    {
        var child = new Hike(20, "Ridge spur", "Hard", 2);
        var grid = Render<TbDataGrid<Hike>>(parameters => parameters.Add(component => component.Items, _hikes)
            .Add(component => component.KeySelector, hike => hike.Id).Add(component => component.AriaLabel, "Hikes")
            .Add(component => component.Sorts, [new GridSort("Trail", SortDirection.Ascending)])
            .Add(component => component.LoadChildren, (hike, _) => Task.FromResult<IEnumerable<Hike>>(
                hike.Id == 2 ? [child, new(21, "Saddle", "Hard", 1)] : []))
            .AddChildContent(Columns));
        await grid.Tb().Grid("Hikes").ExpandAsync("Eagle Ridge");

        var replaced = await ReplaceAsync(grid, child with { Trail = "Zenith spur" });
        var missing = await ReplaceAsync(grid, child with { Id = 30 });

        Assert.Equal((true, false), (replaced, missing));
        // The child sorts among its siblings again.
        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Saddle", "Zenith spur", "Pine Hollow"], Trails(grid));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReplaceAsync(grid, _hikes[1]));
    }

    [Fact]
    public async Task ReplaceItem_ShouldKeepAnUnsavedChangeOnTheNewItem_WhenTheGridEditsInBatches()
    {
        GridBatchEdit<Hike>? saved = null;
        var grid = RenderHikes(parameters => parameters.Add(component => component.EditMode, GridEditMode.Batch)
            .Add(component => component.OnBatchSave, (GridBatchEdit<Hike> batch) => saved = batch));
        await grid.Tb().Grid("Hikes").EditCellAsync("Eagle Ridge", "Km", cell => cell.NumberField("Km").EnterAsync("20"));

        await ReplaceAsync(grid, _hikes[1] with { Trail = "Zenith Ridge" });
        await grid.InvokeAsync(grid.Instance.SaveChangesAsync);

        var change = Assert.Single(saved!.Changes);
        Assert.Equal(("Zenith Ridge", 20), (change.Item.Trail, change.Value));
    }

    [Fact]
    public async Task ReplaceItem_ShouldSayWhatToDo_WhenTheGridHasNoKeysOrHoldsItems()
    {
        var keyless = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.DataProvider, LoadAsync)
            .AddChildContent(Columns));
        var held = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, _hikes)
            .Add(grid => grid.KeySelector, hike => hike.Id).AddChildContent(Columns));

        var withoutKeys = await Assert.ThrowsAsync<InvalidOperationException>(() => ReplaceAsync(keyless, _hikes[1]));
        var withItems = await Assert.ThrowsAsync<InvalidOperationException>(() => ReplaceAsync(held, _hikes[1]));

        Assert.Contains("give the TbDataGrid a KeySelector", withoutKeys.Message);
        Assert.Contains("replace the item there", withItems.Message);
    }
}
