using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Filters that find the rows without a value: Blank among a column's choices, or under a date column's range.
public class TbDataGridBlankFilterTests : BunitContext
{
    private static readonly Repair[] Repairs =
    [
        new(1, "Ash crew", new(2026, 5, 2), Priority.High, true),
        new(2, null, null, null, null),
        new(3, "Fern crew", new(2026, 6, 14), Priority.Low, false),
        new(4, "", null, Priority.High, null),
    ];

    private IReadOnlyList<GridFilter> _filters = [];

    public TbDataGridBlankFilterTests()
    {
        this.AddTrailblazor();
    }

    public enum Priority
    {
        Low,
        High,
    }

    public sealed record Repair(int Id, string? Crew, DateOnly? Closed, Priority? Priority, bool? Paid);

    private IRenderedComponent<TbDataGrid<Repair>> RenderRepairs(GridFilterMode mode,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Repair>>>? more = null) =>
        Render<TbDataGrid<Repair>>(parameters =>
        {
            parameters.Add(grid => grid.AriaLabel, "Repairs").Add(grid => grid.KeySelector, repair => repair.Id)
                .Add(grid => grid.FilterMode, mode)
                .Add(grid => grid.FiltersChanged, (IReadOnlyList<GridFilter> filters) => _filters = filters)
                .Add(grid => grid.ChildContent, builder =>
                {
                    Column(builder, repair => repair.Id);
                    Column(builder, repair => repair.Crew, ["Ash crew", null, "Fern crew", ""]);
                    Column(builder, repair => repair.Closed);
                    Column(builder, repair => repair.Priority);
                    Column(builder, repair => repair.Paid);
                });
            if (more is null)
            {
                parameters.Add(grid => grid.Items, Repairs);
            }

            more?.Invoke(parameters);
        });

    private static void Column(RenderTreeBuilder builder, Expression<Func<Repair, object?>> field,
        IEnumerable<object?>? choices = null)
    {
        builder.OpenComponent<TbColumn<Repair, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Repair, object?>.Field), field);
        builder.AddAttribute(2, nameof(TbColumn<Repair, object?>.Filterable), true);
        builder.AddAttribute(3, nameof(TbColumn<Repair, object?>.FilterChoices), choices);
        builder.CloseComponent();
    }

    private static List<string> Ids(IRenderedComponent<TbDataGrid<Repair>> cut) =>
        [.. cut.FindAll("tr[data-part=row] td[data-column=Id]").Select(cell => cell.TextContent)];

    [Theory]
    [InlineData("Priority", "2")]
    [InlineData("Paid", "2 4")]
    public async Task FilterRow_ShouldFindTheRowsWithoutAValue_WhenBlankIsChosen(string column, string ids)
    {
        var cut = RenderRepairs(GridFilterMode.Row);
        var filter = cut.Tb().Select($"Filter {column}");

        await filter.ChooseAsync("Blank");

        Assert.Equal(ids.Split(' '), Ids(cut));
        Assert.Equal([new GridFilter(column, FilterOperator.IsEmpty)], _filters);
        Assert.Equal("Blank", filter.Text);
    }

    [Fact]
    public async Task FilterRow_ShouldFindMissingAndEmptyText_WhenTheChoicesHoldANull()
    {
        var cut = RenderRepairs(GridFilterMode.Row);

        await cut.Tb().Grid("Repairs").FilterChoicesAsync("Crew", "Ash crew", "Blank");

        Assert.Equal(["1", "2", "4"], Ids(cut));
        Assert.Equal("Ash crew", cut.Find("[data-part=filter][data-column=Crew]").GetAttribute("data-value"));
    }

    [Fact]
    public async Task Menu_ShouldKeepTheBlankRows_WhenAppliedAsItOpensOnAnAppsEmptyString()
    {
        var cut = RenderRepairs(GridFilterMode.Menu, parameters => parameters.Add(grid => grid.Items, Repairs)
            .Add(grid => grid.Filters, [new GridFilter("Crew", FilterOperator.IsAnyOf, new[] { "Ash crew", "" })]));

        await cut.Find("th[data-column=Crew] [data-part=filter-apply]").ClickAsync(new());

        Assert.Equal(["1", "2", "4"], Ids(cut));
    }

    [Fact]
    public async Task FilterRow_ShouldAddTheRowsWithoutADateToTheRange_WhenItsBlankBoxIsChecked()
    {
        var cut = RenderRepairs(GridFilterMode.Row);
        var blank = cut.Tb().Checkbox("Blank, Filter Closed");

        await blank.CheckAsync();
        Assert.Equal(["2", "4"], Ids(cut));

        await cut.Tb().Grid("Repairs").FilterDatesAsync("Closed", new(2026, 5, 1), new(2026, 5, 31));
        Assert.Equal(["1", "2", "4"], Ids(cut));
        Assert.True(blank.IsChecked);

        await blank.UncheckAsync();
        Assert.Equal(["1"], Ids(cut));
    }

    [Theory]
    [InlineData("Crew", "Fern crew", "2 3 4")]
    [InlineData("Priority", "High", "1 2 4")]
    [InlineData("Paid", "No", "2 3 4")]
    public async Task Menu_ShouldAddTheRowsWithoutAValueAndOpenOnBothChoices_WhenBlankIsCheckedToo(string column,
        string choice, string ids)
    {
        var cut = RenderRepairs(GridFilterMode.Menu);

        await cut.Tb().Grid("Repairs").FilterChoicesAsync(column, choice, "Blank");

        Assert.Equal(ids.Split(' '), Ids(cut));
        Assert.Equal([FilterOperator.IsAnyOf, FilterOperator.IsEmpty], _filters.Select(filter => filter.Operator));
        Assert.Equal(["Blank", choice], cut.FindAll($"th[data-column={column}] input[type=checkbox]")
            .Where(box => box.HasAttribute("checked")).Select(box => box.Closest("label")!.TextContent.Trim()).Order());
    }

    [Fact]
    public async Task Menu_ShouldFindTheRowsWithoutADateAndStartFromIt_WhenBlankIsChecked()
    {
        var cut = RenderRepairs(GridFilterMode.Menu);
        var grid = cut.Tb().Grid("Repairs");

        await grid.FilterChoicesAsync("Closed", "Blank");

        Assert.Equal(["2", "4"], Ids(cut));
        Assert.True(cut.Find("th[data-column=Closed] input[type=checkbox]").HasAttribute("checked"));

        await grid.FilterChoicesAsync("Closed");
        Assert.Equal(["1", "2", "3", "4"], Ids(cut));
    }

    [Theory]
    [InlineData(GridFilterMode.Row)]
    [InlineData(GridFilterMode.Menu)]
    public async Task FilterDatesAsync_ShouldLeaveAnEndOpenOrClearTheRange_WhenGivenNulls(GridFilterMode mode)
    {
        var cut = RenderRepairs(mode);
        var grid = cut.Tb().Grid("Repairs");

        await grid.FilterDatesAsync("Closed", new(2026, 6, 1), null);
        Assert.Equal([new GridFilter("Closed", FilterOperator.GreaterThanOrEqualTo, new DateOnly(2026, 6, 1))],
            _filters);

        await grid.FilterDatesAsync("Closed", null, null);
        Assert.Empty(_filters);
    }

    [Theory]
    [InlineData(GridFilterMode.Row)]
    [InlineData(GridFilterMode.Menu)]
    public async Task FilterDatesAsync_ShouldThrow_WhenTheColumnDoesntHoldDates(GridFilterMode mode)
    {
        var cut = RenderRepairs(mode);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Repairs").FilterDatesAsync("Crew", new(2026, 6, 1), null));

        Assert.Equal("The \"Crew\" column has no date range filter. Make a date column Filterable; for another kind of "
            + "column, use FilterAsync or FilterChoicesAsync.",
            error.Message);
    }

    [Fact]
    public async Task FilterRow_ShouldFindTheRowsWithAnyDate_WhenNotBlankIsChecked()
    {
        var cut = RenderRepairs(GridFilterMode.Row);
        var blank = cut.Tb().Checkbox("Blank, Filter Closed");
        var notBlank = cut.Tb().Checkbox("Not blank, Filter Closed");
        await blank.CheckAsync();

        await notBlank.CheckAsync();
        Assert.Equal(["1", "3"], Ids(cut));
        Assert.Equal((false, true), (blank.IsChecked, notBlank.IsChecked));
        Assert.Equal([new GridFilter("Closed", FilterOperator.IsNotEmpty)], _filters);

        await cut.Tb().Grid("Repairs").FilterDatesAsync("Closed", new(2026, 5, 1), new(2026, 5, 31));
        Assert.Equal(["1"], Ids(cut));
        Assert.False(notBlank.IsChecked);

        await notBlank.CheckAsync();
        await notBlank.UncheckAsync();
        Assert.Empty(_filters);
    }

    [Fact]
    public async Task Menu_ShouldFindTheRowsWithAnyDateInPlaceOfTheRange_WhenNotBlankIsChecked()
    {
        var cut = RenderRepairs(GridFilterMode.Menu);
        var grid = cut.Tb().Grid("Repairs");
        await grid.FilterDatesAsync("Closed", new(2026, 5, 1), new(2026, 5, 31));
        Assert.Equal(["1"], Ids(cut));

        await grid.FilterChoicesAsync("Closed", "Not blank");
        Assert.Equal(["1", "3"], Ids(cut));
        Assert.Equal([new GridFilter("Closed", FilterOperator.IsNotEmpty)], _filters);
        Assert.True(cut.Find("[data-part=filter-not-blank] input").HasAttribute("checked"));

        await grid.FilterDatesAsync("Closed", new(2026, 6, 1), new(2026, 6, 30));
        Assert.Equal(["3"], Ids(cut));

        await grid.FilterChoicesAsync("Closed", "Not blank");
        await grid.FilterChoicesAsync("Closed", "Blank");
        Assert.Equal(["2", "4"], Ids(cut));
    }

    [Fact]
    public async Task Menu_ShouldKeepTheRange_WhenAppliedAsItOpensOnAnAppsNotBlankAndRange()
    {
        var cut = RenderRepairs(GridFilterMode.Menu, parameters => parameters.Add(grid => grid.Items, Repairs)
            .Add(grid => grid.Filters,
            [
                new GridFilter("Closed", FilterOperator.GreaterThanOrEqualTo, new DateOnly(2026, 6, 1)),
                new GridFilter("Closed", FilterOperator.IsNotEmpty),
            ]));
        Assert.Equal(["3"], Ids(cut));

        await cut.Find("th[data-column=Closed] [data-part=filter-apply]").ClickAsync(new());

        Assert.Equal(["3"], Ids(cut));
    }

    [Fact]
    public async Task DataProvider_ShouldBeAskedForTheBlankRows_WhenBlankIsChosen()
    {
        GridRequest? asked = null;
        var cut = RenderRepairs(GridFilterMode.Menu, parameters => parameters.Add(grid => grid.DataProvider,
            (request, _) =>
            {
                asked = request;
                Repair[] found = [.. request.ApplyTo(Repairs.AsQueryable(), repair => repair.Id)];
                return Task.FromResult(new GridResult<Repair>(found, found.Length));
            }));

        await cut.Tb().Grid("Repairs").FilterChoicesAsync("Priority", "Low", "Blank");

        Assert.Equal(["2", "3"], Ids(cut));
        Assert.Equal([FilterJoin.And, FilterJoin.Or], asked!.Filters.Select(filter => filter.Join));
    }

    [Fact]
    public async Task Menu_ShouldFindEveryTimeInAMinute_WhenChoicesDifferOnlyInSeconds()
    {
        TimeOnly[] times = [new(10, 30, 15), new(10, 30, 45), new(11, 0)];
        Expression<Func<TimeOnly, TimeOnly>> field = time => time;
        var cut = Render<TbDataGrid<TimeOnly>>(parameters => parameters.Add(grid => grid.AriaLabel, "Visits")
            .Add(grid => grid.Items, times).Add(grid => grid.FilterMode, GridFilterMode.Menu)
            .AddChildContent<TbColumn<TimeOnly, TimeOnly>>(column => column.Add(c => c.Field, field)
                .Add(c => c.Title, "Time").Add(c => c.Id, "Time").Add(c => c.Format, "HH:mm:ss")
                .Add(c => c.Filterable, true).Add(c => c.FilterChoices, [.. times.Cast<object?>()])));

        await cut.Tb().Grid("Visits").FilterChoicesAsync("Time", "10:30:45");

        Assert.Equal(["10:30:15", "10:30:45"], cut.FindAll("tr[data-part=row] td[data-column=Time]")
            .Select(cell => cell.TextContent));
    }

    [Fact]
    public void Labels_ShouldWordTheBlankChoices_WhenGiven()
    {
        var cut = RenderRepairs(GridFilterMode.Row, parameters => parameters.Add(grid => grid.Items, Repairs)
            .Add(grid => grid.Labels, new DataGridLabels { FilterBlank = "No date yet", FilterNotBlank = "Any date" }));

        Assert.False(cut.Tb().Checkbox("No date yet, Filter Closed").IsChecked);
        Assert.False(cut.Tb().Checkbox("Any date, Filter Closed").IsChecked);
    }
}
