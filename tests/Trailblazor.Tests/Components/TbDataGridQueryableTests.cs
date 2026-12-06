using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using static Trailblazor.Tests.GridRequestQueryableTests;

namespace Trailblazor.Tests.Components;

// A grid that filters, searches and sorts its Items shows the same rows as one whose provider applies its requests
// with ToResultAsync.
public class TbDataGridQueryableTests : BunitContext
{
    public TbDataGridQueryableTests()
    {
        this.AddTrailblazor();
    }

    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(5);

    public static TheoryData<FilterOperator> Operators => new(Enum.GetValues<FilterOperator>());

    [Theory, MemberData(nameof(Operators))]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenFilteredWithEachOperator(FilterOperator op)
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.Filters, [FilterFor(op)]));
    }

    // Cedar Flats, rated 5, always shows, so each case compares a list with rows in it.
    [Theory]
    [InlineData(FilterOperator.GreaterThan, double.NaN)]
    [InlineData(FilterOperator.LessThan, double.NaN)]
    [InlineData(FilterOperator.EqualTo, double.NaN)]
    [InlineData(FilterOperator.NotEqualTo, double.NaN)]
    [InlineData(FilterOperator.GreaterThan, double.PositiveInfinity)]
    [InlineData(FilterOperator.LessThan, double.PositiveInfinity)]
    [InlineData(FilterOperator.GreaterThan, double.NegativeInfinity)]
    [InlineData(FilterOperator.LessThan, double.NegativeInfinity)]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenAWholeNumberColumnMeetsNaNOrAnInfinity(FilterOperator op,
        double value)
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.Filters, [
            new("Rating", op, value),
            new("Rating", FilterOperator.EqualTo, 5m) { Join = FilterJoin.Or }]));
    }

    [Fact]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenWholeNumberColumnsMeetFractions()
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.Filters, [
            new("Sites", FilterOperator.GreaterThan, 3.5m),
            new("Rating", FilterOperator.NotEqualTo, 4.5m),
            new("Rating", FilterOperator.LessThanOrEqualTo, 4.5m) { Join = FilterJoin.Or }]));
    }

    [Fact]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenTwoFiltersOnAColumnJoinByOr()
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.Filters, [
            new("LengthKm", FilterOperator.LessThan, 4m),
            new("LengthKm", FilterOperator.GreaterThan, 10m) { Join = FilterJoin.Or }]));
    }

    [Fact]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenSortedByTwoColumns()
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.Sorts,
            [new("Region", SortDirection.Ascending), new("LengthKm", SortDirection.Descending)]));
    }

    [Fact]
    public void DataProvider_ShouldShowTheRowsItemsShow_WhenSearchedAndQueried()
    {
        AssertSameRows(parameters => parameters.Add(grid => grid.SearchText, "ridge")
            .Add(grid => grid.Query, new QueryGroup
            {
                Join = QueryJoin.Or,
                Conditions = [new("Start.Town", FilterOperator.EqualTo, "brook"),
                    new("Sites", FilterOperator.GreaterThan, 10m)],
            }));
    }

    private void AssertSameRows(Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>> configure)
    {
        var inMemory = Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Items, Trails).Add(grid => grid.AriaLabel, "In memory")
                .Add(grid => grid.KeySelector, trail => trail.Id).Add(grid => grid.ChildContent, Columns);
            configure(parameters);
        });
        var provided = Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.DataProvider, (GridRequest request, CancellationToken _) =>
                    request.ToResultAsync(Trails.AsQueryable(), trail => trail.Id,
                        rows => Task.FromResult(rows.Count()), rows => Task.FromResult(rows.ToList())))
                .Add(grid => grid.AriaLabel, "From a provider").Add(grid => grid.KeySelector, trail => trail.Id)
                .Add(grid => grid.ChildContent, Columns);
            configure(parameters);
        });

        var expected = Names(inMemory);
        Assert.NotEmpty(expected);
        provided.WaitForAssertion(() => Assert.Equal(expected, Names(provided)), LoadTimeout);
    }

    private static List<string> Names(IRenderedComponent<TbDataGrid<Trail>> cut) =>
        [.. cut.FindAll("tr[data-part=row] td[data-column=Name]").Select(cell => cell.TextContent)];

    private static readonly RenderFragment Columns = builder =>
    {
        Column(builder, trail => trail.Name);
        Column(builder, trail => trail.Region);
        Column(builder, trail => trail.LengthKm);
        Column(builder, trail => trail.Sites);
        Column(builder, trail => trail.Opened);
        Column(builder, trail => trail.LastVisit);
        Column(builder, trail => trail.Difficulty);
        Column(builder, trail => trail.Rating);
        Column(builder, trail => trail.Start.Town);
    };

    private static void Column(RenderTreeBuilder builder, Expression<Func<Trail, object?>> field)
    {
        builder.OpenComponent<TbColumn<Trail, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Field), field);
        builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Sortable), true);
        builder.AddAttribute(3, nameof(TbColumn<Trail, object?>.Filterable), true);
        builder.CloseComponent();
    }
}
