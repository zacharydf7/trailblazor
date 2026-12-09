using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trailblazor.Docs.Recipes;

namespace Trailblazor.Tests;

public class GridRequestQueryableTests
{
    public enum Difficulty
    {
        Easy,
        Moderate,
        Hard,
    }

    public sealed record Place(string Town);

    public sealed record Visit(int Id, DateTimeOffset At);

    public sealed record Booking(int Id, TimeOnly Start, Guid Code, char Grade, long Ticket, byte Seats);

    private static readonly Booking[] Bookings =
    [
        new(1, new(8, 30), Guid.Parse("0b8e3f52-6a5c-4f7e-9d61-2c4a7b1e9f03"), 'A', 9_007_199_254_740_993, 2),
        new(2, new(9, 0), Guid.Parse("5d2a9c41-3e7b-4b8f-a0d6-8f1c2e6b4a97"), 'B', 9_007_199_254_740_992, 5),
    ];

    private static List<int> BookingsWhere(GridFilter filter) =>
        [.. Where(filter).ApplyTo(Bookings.AsQueryable(), booking => booking.Id).Select(booking => booking.Id)];

    public sealed record Trail(int Id, string Name, string? Region, double LengthKm, int Sites, DateOnly Opened,
        DateTime LastVisit, Difficulty Difficulty, int? Rating, Place Start);

    // Listed by id, so with no sort the rows come back in this order.
    public static readonly Trail[] Trails =
    [
        new(1, "Pine Hollow", "North ridge", 6.4, 12, new(2026, 5, 2), new(2026, 6, 1, 8, 30, 0), Difficulty.Easy, 4,
            new("Ashford")),
        new(2, "Eagle Ridge", "North ridge", 14.2, 4, new(2026, 6, 14), new(2026, 6, 1, 23, 59, 0), Difficulty.Hard,
            null, new("Brook")),
        new(3, "Cedar Flats", null, 3.1, 30, new(2026, 4, 20), new(2026, 6, 2, 0, 0, 0), Difficulty.Easy, 5,
            new("Ashford")),
        new(4, "Ridge Loop", "", 8.5, 0, new(2026, 8, 23), new(2026, 5, 31, 12, 0, 0), Difficulty.Moderate, 3,
            new("Carver")),
        new(5, "Fern Gully", "Coast", 6.4, 12, new(2026, 5, 2), new(2026, 7, 4, 9, 0, 0), Difficulty.Easy, 4,
            new("Brook")),
    ];

    // One filter for each operator, with values typed as the grid's filters hold them: numbers as decimals and dates
    // as days.
    public static GridFilter FilterFor(FilterOperator op) => op switch
    {
        FilterOperator.Contains => new("Name", op, "RIDGE"),
        FilterOperator.DoesNotContain => new("Region", op, "north"),
        FilterOperator.StartsWith => new("Name", op, "ridge"),
        FilterOperator.EndsWith => new("Name", op, "FLATS"),
        FilterOperator.EqualTo => new("Sites", op, 12m),
        FilterOperator.NotEqualTo => new("Rating", op, 4m),
        FilterOperator.LessThan => new("LengthKm", op, 6.4m),
        FilterOperator.LessThanOrEqualTo => new("LengthKm", op, 6.4m),
        FilterOperator.GreaterThan => new("Opened", op, new DateOnly(2026, 5, 2)),
        FilterOperator.GreaterThanOrEqualTo => new("LastVisit", op, new DateOnly(2026, 6, 2)),
        FilterOperator.IsEmpty => new("Region", op),
        FilterOperator.IsNotEmpty => new("Region", op),
        FilterOperator.IsAnyOf => new("Difficulty", op, new List<object?> { Difficulty.Hard, Difficulty.Moderate }),
        FilterOperator.IsNoneOf => new("Start.Town", op, new List<object?> { "ashford" }),
        FilterOperator.Between => new("Sites", op, new List<object?> { 4m, 12m }),
        _ => throw new ArgumentOutOfRangeException(nameof(op)),
    };

    private static IQueryable<Trail> Rows => Trails.AsQueryable();

    private static List<string> Names(IQueryable<Trail> rows) => [.. rows.Select(trail => trail.Name)];

    private static List<string> Applied(GridRequest request,
        IReadOnlyDictionary<string, Expression<Func<Trail, object?>>>? columns = null) =>
        Names(request.ApplyTo(Rows, trail => trail.Id, columns));

    private static GridRequest Where(params GridFilter[] filters) => new(0, null, []) { Filters = filters };

    private static Task<GridResult<Trail>> ResultAsync(GridRequest request) => request.ToResultAsync(Rows,
        trail => trail.Id, rows => Task.FromResult(rows.Count()), rows => Task.FromResult(rows.ToList()),
        groups => Task.FromResult(groups.ToList()));

    private static GridRequest RoundTrip(GridRequest request) =>
        JsonSerializer.Deserialize(JsonSerializer.Serialize(request, GridRequest.Json), GridRequest.Json)!;

    // The rows each operator keeps in the seed data, shared with the SQLite tests.
    public static TheoryData<FilterOperator, string> EachOperator => new()
    {
        { FilterOperator.Contains, "Eagle Ridge,Ridge Loop" },
        { FilterOperator.DoesNotContain, "Cedar Flats,Ridge Loop,Fern Gully" },
        { FilterOperator.StartsWith, "Ridge Loop" },
        { FilterOperator.EndsWith, "Cedar Flats" },
        { FilterOperator.EqualTo, "Pine Hollow,Fern Gully" },
        { FilterOperator.NotEqualTo, "Eagle Ridge,Cedar Flats,Ridge Loop" },
        { FilterOperator.LessThan, "Cedar Flats" },
        { FilterOperator.LessThanOrEqualTo, "Pine Hollow,Cedar Flats,Fern Gully" },
        { FilterOperator.GreaterThan, "Eagle Ridge,Ridge Loop" },
        { FilterOperator.GreaterThanOrEqualTo, "Cedar Flats,Fern Gully" },
        { FilterOperator.IsEmpty, "Cedar Flats,Ridge Loop" },
        { FilterOperator.IsNotEmpty, "Pine Hollow,Eagle Ridge,Fern Gully" },
        { FilterOperator.IsAnyOf, "Eagle Ridge,Ridge Loop" },
        { FilterOperator.IsNoneOf, "Eagle Ridge,Ridge Loop,Fern Gully" },
        { FilterOperator.Between, "Pine Hollow,Eagle Ridge,Fern Gully" },
    };

    [Theory]
    [MemberData(nameof(EachOperator))]
    public void ApplyTo_ShouldKeepTheRowsTheFilterMatches_WhenGivenEachOperator(FilterOperator op, string expected)
    {
        Assert.Equal(expected.Split(','), Applied(Where(FilterFor(op))));
    }

    [Theory]
    [InlineData(FilterOperator.Contains)]
    [InlineData(FilterOperator.NotEqualTo)]
    [InlineData(FilterOperator.GreaterThan)]
    [InlineData(FilterOperator.GreaterThanOrEqualTo)]
    [InlineData(FilterOperator.IsAnyOf)]
    [InlineData(FilterOperator.IsNoneOf)]
    [InlineData(FilterOperator.Between)]
    public void Json_ShouldReadBackAFilterThatMatchesTheSameRows_WhenGivenEachKindOfValue(FilterOperator op)
    {
        var request = Where(FilterFor(op));

        Assert.Equal(Applied(request), Applied(RoundTrip(request)));
    }

    [Fact]
    public void ApplyTo_ShouldKeepRowsMeetingEitherFilter_WhenTheSecondOnAColumnJoinsByOr()
    {
        var request = Where(new("LengthKm", FilterOperator.LessThan, 4m),
            new("LengthKm", FilterOperator.GreaterThan, 10m) { Join = FilterJoin.Or });

        Assert.Equal(["Eagle Ridge", "Cedar Flats"], Applied(request));
    }

    [Fact]
    public void ApplyTo_ShouldKeepRowsMeetingBothFilters_WhenTheSecondOnAColumnJoinsByAnd()
    {
        var request = Where(new("LengthKm", FilterOperator.GreaterThan, 4m),
            new("LengthKm", FilterOperator.LessThan, 10m), new("Region", FilterOperator.Contains, "ridge"));

        Assert.Equal(["Pine Hollow"], Applied(request));
    }

    [Fact]
    public void ApplyTo_ShouldSortByEachSortInTurn_WhenGivenTwo()
    {
        var request = new GridRequest(0, null,
            [new("Region", SortDirection.Ascending), new("LengthKm", SortDirection.Descending)]);

        Assert.Equal(["Cedar Flats", "Ridge Loop", "Fern Gully", "Eagle Ridge", "Pine Hollow"], Applied(request));
    }

    [Fact]
    public void ApplyTo_ShouldBreakTiesByTheKey_WhenRowsShareTheSortedValue()
    {
        var reversed = Trails.Reverse().AsQueryable();
        var request = new GridRequest(0, null, [new("Sites", SortDirection.Descending)]);

        Assert.Equal(["Cedar Flats", "Pine Hollow", "Fern Gully", "Eagle Ridge", "Ridge Loop"],
            Names(request.ApplyTo(reversed, trail => trail.Id)));
        Assert.Equal([1, 2, 3, 4, 5], new GridRequest(0, null, []).ApplyTo(reversed, trail => trail.Id)
            .Select(trail => trail.Id));
    }

    [Fact]
    public void ApplyTo_ShouldReadTheMemberAtTheEndOfThePath_WhenTheKeyIsANestedPath()
    {
        var request = new GridRequest(0, null, [new("Start.Town", SortDirection.Descending)])
        {
            Filters = [new("Start.Town", FilterOperator.StartsWith, "b")],
        };

        Assert.Equal(["Eagle Ridge", "Fern Gully"], Applied(request));
    }

    [Fact]
    public void ApplyTo_ShouldUseTheMappedMember_WhenTheKeyIsInColumns()
    {
        Dictionary<string, Expression<Func<Trail, object?>>> columns = new()
        {
            ["town"] = trail => trail.Start.Town,
            ["length"] = trail => trail.LengthKm,
        };
        var request = new GridRequest(0, null, [new("length", SortDirection.Ascending)])
        {
            Filters = [new("town", FilterOperator.EqualTo, "ASHFORD")],
        };

        Assert.Equal(["Cedar Flats", "Pine Hollow"], Applied(request, columns));
    }

    [Fact]
    public void ApplyTo_ShouldThrowNamingTheColumn_WhenTheKeyNamesNoMember()
    {
        var request = new GridRequest(0, null, [new("Start.Country", SortDirection.Ascending)]);

        var error = Assert.Throws<InvalidOperationException>(() => Applied(request));

        Assert.Contains("\"Start.Country\" column", error.Message);
        Assert.Contains("Trail", error.Message);
    }

    [Fact]
    public void ApplyTo_ShouldThrowNamingTheColumn_WhenColumnsAreGivenAndTheKeyNamesAMemberOutsideThem()
    {
        Dictionary<string, Expression<Func<Trail, object?>>> columns = new() { ["town"] = trail => trail.Start.Town };

        var error = Assert.Throws<InvalidOperationException>(() =>
            Applied(Where(new GridFilter("Rating", FilterOperator.GreaterThan, 3m)), columns));

        Assert.Contains("\"Rating\" column", error.Message);
    }

    [Fact]
    public void ApplyTo_ShouldReadNumberTextAsANumber_WhenAWholeOrADoubleColumnIsCompared()
    {
        Assert.Equal(["Pine Hollow", "Fern Gully"],
            Applied(Where(new GridFilter("Sites", FilterOperator.EqualTo, "12"))));
        Assert.Equal(["Pine Hollow", "Cedar Flats", "Fern Gully"],
            Applied(Where(new GridFilter("LengthKm", FilterOperator.LessThan, "6.5"))));
    }

    [Fact]
    public void ApplyTo_ShouldReadTypedTextAsTheColumnsType_WhenATimeOrAnIdIsCompared()
    {
        Assert.Equal([2], BookingsWhere(new("Start", FilterOperator.EqualTo, "09:00")));
        Assert.Equal([1, 2], BookingsWhere(new("Start", FilterOperator.IsAnyOf, new List<object?> { "8:30", "9:00" })));
        Assert.Equal([1], BookingsWhere(new("Code", FilterOperator.EqualTo, "0B8E3F52-6A5C-4F7E-9D61-2C4A7B1E9F03")));
        Assert.Equal([2],
            BookingsWhere(new("Code", FilterOperator.NotEqualTo, "0b8e3f52-6a5c-4f7e-9d61-2c4a7b1e9f03")));
    }

    [Theory]
    [InlineData("Code", FilterOperator.Contains, "0b8e")]
    [InlineData("Start", FilterOperator.StartsWith, "8")]
    [InlineData("Grade", FilterOperator.EqualTo, "A")]
    public void ApplyTo_ShouldThrowNamingTheColumnAndOperator_WhenTextCantBeComparedWithTheColumnsType(string column,
        FilterOperator op, string text)
    {
        var error = Assert.Throws<NotSupportedException>(() => BookingsWhere(new(column, op, text)));

        Assert.Contains($"\"{column}\" column", error.Message);
        Assert.Contains(op.ToString(), error.Message);
    }

    [Theory]
    [InlineData("Ticket", FilterOperator.EqualTo, "9007199254740993", "1")]
    [InlineData("Ticket", FilterOperator.GreaterThan, "9007199254740992", "1")]
    [InlineData("Seats", FilterOperator.GreaterThan, "2.5", "2")]
    [InlineData("Seats", FilterOperator.GreaterThan, "4.5", "2")]
    [InlineData("Seats", FilterOperator.GreaterThanOrEqualTo, "2.5", "2")]
    [InlineData("Seats", FilterOperator.LessThan, "2.5", "1")]
    [InlineData("Seats", FilterOperator.LessThanOrEqualTo, "2.5", "1")]
    [InlineData("Seats", FilterOperator.EqualTo, "2.5", "")]
    [InlineData("Seats", FilterOperator.NotEqualTo, "2.5", "1,2")]
    [InlineData("Seats", FilterOperator.GreaterThan, "300", "")]
    [InlineData("Seats", FilterOperator.LessThan, "300", "1,2")]
    [InlineData("Seats", FilterOperator.GreaterThanOrEqualTo, "-5", "1,2")]
    [InlineData("Seats", FilterOperator.LessThanOrEqualTo, "-5", "")]
    [InlineData("Seats", FilterOperator.EqualTo, "300", "")]
    public void ApplyTo_ShouldMatchAsTheGridDoesInMemory_WhenAWholeNumberMeetsAFractionOrAValueOutOfRange(
        string column, FilterOperator op, string value, string expected)
    {
        var filter = new GridFilter(column, op, decimal.Parse(value, CultureInfo.InvariantCulture));

        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse),
            BookingsWhere(filter));
    }

    [Fact]
    public void ApplyTo_ShouldCompareAWholeNumberInItsOwnType_WhenGivenADecimal()
    {
        var seats = Where(new GridFilter("Seats", FilterOperator.GreaterThan, 2.5m))
            .ApplyTo(Bookings.AsQueryable(), booking => booking.Id);

        Assert.DoesNotContain("Convert", seats.Expression.ToString());
        Assert.Equal(["Pine Hollow", "Cedar Flats", "Ridge Loop", "Fern Gully"],
            Applied(Where(new GridFilter("Rating", FilterOperator.LessThan, 10_000_000_000m))));
    }

    [Fact]
    public void ApplyTo_ShouldFindTheSearchInAnyTextColumnIgnoringCase_WhenTheRequestHasASearch()
    {
        var request = new GridRequest(0, null, [])
        {
            Search = "RIDGE",
            SearchColumns = ["Name", "Region", "LengthKm"],
        };

        Assert.Equal(["Pine Hollow", "Eagle Ridge", "Ridge Loop"], Applied(request));
    }

    [Fact]
    public void ApplyTo_ShouldMatchTheDayInUtc_WhenADayFiltersATimeWithAnOffset()
    {
        Visit[] visits =
        [
            new(1, new(2026, 6, 1, 23, 30, 0, TimeSpan.FromHours(-2))),
            new(2, new(2026, 6, 1, 23, 30, 0, TimeSpan.Zero)),
        ];
        var request = Where(new GridFilter("At", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)));

        Assert.Equal([2], request.ApplyTo(visits.AsQueryable(), visit => visit.Id).Select(visit => visit.Id));
    }

    [Fact]
    public void ApplyTo_ShouldMatchTheQuery_WhenTheRequestHasOne()
    {
        var request = new GridRequest(0, null, [])
        {
            Query = new()
            {
                Join = QueryJoin.Or,
                Conditions = [new("Start.Town", FilterOperator.EqualTo, "carver"),
                    new("LengthKm", FilterOperator.GreaterThan, 10m)],
            },
        };

        Assert.Equal(["Eagle Ridge", "Ridge Loop"], Applied(request));
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveThePageAskedForAndCountEveryMatchingRow_WhenPaged()
    {
        var request = new GridRequest(1, 2, [new("Name", SortDirection.Ascending)])
        {
            Filters = [new("Region", FilterOperator.IsNotEmpty)],
        };

        var result = await ResultAsync(request);

        Assert.Equal(["Fern Gully", "Pine Hollow"], result.Items.Select(trail => trail.Name));
        Assert.Equal(3, result.TotalCount);
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveEveryRowAfterTheStart_WhenTheCountIsNull()
    {
        var result = await ResultAsync(new GridRequest(3, null, []));

        Assert.Equal(["Ridge Loop", "Fern Gully"], result.Items.Select(trail => trail.Name));
        Assert.Equal(5, result.TotalCount);
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveEachGroupsValueAndCountInOrder_WhenAskedForTheTopLevelGroups()
    {
        var request = new GridRequest(0, null, [])
        {
            Groups = ["Region"],
            Filters = [new("LengthKm", FilterOperator.LessThan, 10m)],
        };

        var result = await ResultAsync(request);

        Assert.Empty(result.Items);
        Assert.Equal([(null, 1), ("", 1), ("Coast", 1), ("North ridge", 1)],
            result.Groups.Select(group => ((string?)group.Value, group.Count)));
    }

    [Fact]
    public async Task ToResultAsync_ShouldTurnTheGroupsAround_WhenTheirColumnIsSortedDescending()
    {
        var request = new GridRequest(0, null, [new("Difficulty", SortDirection.Descending)])
        {
            Groups = ["Difficulty"],
        };

        var result = await ResultAsync(request);

        Assert.Equal([(Difficulty.Hard, 1), (Difficulty.Moderate, 1), (Difficulty.Easy, 3)],
            result.Groups.Select(group => ((Difficulty)group.Value!, group.Count)));
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveTheGroupsInsideTheGroup_WhenAskedForAnInnerLevel()
    {
        var request = new GridRequest(0, null, []) { Groups = ["Difficulty", "Start.Town"], Group = [Difficulty.Easy] };

        var result = await ResultAsync(request);

        Assert.Equal([("Ashford", 2), ("Brook", 1)],
            result.Groups.Select(group => ((string)group.Value!, group.Count)));
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveTheGroupsSortedRows_WhenTheRequestHasAValueForEachLevel()
    {
        var request = new GridRequest(0, null, [new("LengthKm", SortDirection.Descending)])
        {
            Groups = ["Difficulty", "Start.Town"],
            Group = [Difficulty.Easy, "Ashford"],
        };

        var result = await ResultAsync(request);

        Assert.Equal(["Pine Hollow", "Cedar Flats"], result.Items.Select(trail => trail.Name));
        Assert.Equal(2, result.TotalCount);
        Assert.Empty(result.Groups);
    }

    [Fact]
    public async Task ToResultAsync_ShouldOpenTheSameGroup_WhenItsValuesComeBackFromJson()
    {
        var request = new GridRequest(0, null, [])
        {
            Groups = ["Difficulty", "Sites", "LastVisit"],
            Group = [Difficulty.Easy, 12, new DateTime(2026, 6, 1, 8, 30, 0)],
        };

        var result = await ResultAsync(RoundTrip(request));

        Assert.Equal(["Pine Hollow"], result.Items.Select(trail => trail.Name));
    }

    [Fact]
    public async Task ToResultAsync_ShouldThrowNamingTheColumn_WhenAskedForGroupsWithoutAWayToListThem()
    {
        var request = new GridRequest(0, null, []) { Groups = ["Region"] };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => request.ToResultAsync(Rows,
            trail => trail.Id, rows => Task.FromResult(rows.Count()), rows => Task.FromResult(rows.ToList())));

        Assert.Contains("\"Region\" column", error.Message);
    }

    [Fact]
    public void Json_ShouldWriteEnumsByNameAndDaysAsDates_WhenGivenARequest()
    {
        var request = Where(FilterFor(FilterOperator.IsAnyOf), FilterFor(FilterOperator.GreaterThan));

        var json = JsonSerializer.Serialize(request, GridRequest.Json);

        Assert.Contains("\"value\":[\"Hard\",\"Moderate\"]", json);
        Assert.Contains("\"value\":\"2026-05-02\"", json);
    }

    [Theory]
    [InlineData(0, 25, 1, 25)]
    [InlineData(50, 25, 3, 25)]
    [InlineData(30, 25, null, null)]
    [InlineData(0, null, null, null)]
    [InlineData(0, 0, null, null)]
    public void Page_ShouldFollowTheStartAndCount_WhenGivenThem(int start, int? count, int? page, int? size)
    {
        var request = new GridRequest(start, count, []);

        Assert.Equal((page, size), (request.Page, request.PageSize));
    }

    [Fact]
    public void Json_ShouldLeaveOutThePageButGiveItBack_WhenWrittenAndRead()
    {
        var request = new GridRequest(50, 25, []);

        var json = JsonSerializer.Serialize(request, GridRequest.Json);

        Assert.DoesNotContain("page", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal((3, 25), (RoundTrip(request).Page, RoundTrip(request).PageSize));
    }

    [Fact]
    public void Json_ShouldReadBackEveryPartOfTheRequest_WhenWrittenAndRead()
    {
        var request = new GridRequest(20, 10, [new("Name", SortDirection.Descending)])
        {
            Filters = [new("LengthKm", FilterOperator.GreaterThan, 10m),
                new("LengthKm", FilterOperator.LessThan, 4m) { Join = FilterJoin.Or }],
            Search = "ridge",
            SearchColumns = ["Name", "Region"],
            Query = new() { Not = true, Conditions = [FilterFor(FilterOperator.EndsWith)] },
            Aggregates = [new("Sites", ColumnAggregate.Sum)],
            Groups = ["Region"],
            Group = ["North ridge"],
        };

        var read = RoundTrip(request);

        Assert.Equal((20, 10, "ridge"), (read.StartIndex, read.Count, read.Search));
        Assert.Equal(request.Sorts, read.Sorts);
        Assert.Equal(request.SearchColumns, read.SearchColumns);
        Assert.Equal(request.Aggregates, read.Aggregates);
        Assert.Equal(request.Groups, read.Groups);
        Assert.Equal([FilterJoin.And, FilterJoin.Or], read.Filters.Select(filter => filter.Join));
        Assert.Equal("North ridge", ((JsonElement)read.Group[0]!).GetString());
        Assert.True(read.Query!.Not);
        Assert.Equal(["Eagle Ridge"], Applied(read));
    }

    // Each expression an EF Core provider can translate: no delegate to call, and only the methods it knows.
    [Fact]
    public async Task ToResultAsync_ShouldBuildOnlyTranslatableExpressions_WhenGivenEveryPartOfARequest()
    {
        var request = new GridRequest(1, 2,
            [new("Region", SortDirection.Ascending), new("Sites", SortDirection.Descending)])
        {
            Filters = [.. Enum.GetValues<FilterOperator>().Select(FilterFor)],
            Search = "ridge",
            SearchColumns = ["Name", "Region"],
            Query = new() { Conditions = [FilterFor(FilterOperator.Between)] },
            Groups = ["Difficulty", "Start.Town"],
        };
        List<Expression> built = [];

        Task<List<T>> Listed<T>(IQueryable<T> rows)
        {
            built.Add(rows.Expression);
            return Task.FromResult(rows.ToList());
        }

        await request.ToResultAsync(Rows, trail => trail.Id, rows => Task.FromResult(rows.Count()), Listed, Listed);
        await (request with { Group = [Difficulty.Easy, "Ashford"] }).ToResultAsync(Rows, trail => trail.Id,
            rows => Task.FromResult(rows.Count()), Listed, Listed);

        Assert.Equal(2, built.Count);
        Assert.All(built, expression => Assert.Empty(Untranslatable.In(expression)));
    }

    [Fact]
    public async Task ToResultAsync_ShouldRunThroughEfCore_WhenGivenItsAsyncMethods()
    {
        var options = new DbContextOptionsBuilder<HikeContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var context = new HikeContext(options);
        context.Hikes.AddRange(
            new Hike { Id = 1, Date = new(2026, 6, 1), Trail = "Pine Hollow loop", Hours = 3 },
            new Hike { Id = 2, Date = new(2026, 6, 2), Trail = "Eagle Ridge", Hours = 1 },
            new Hike { Id = 3, Date = new(2026, 6, 3), Trail = "Pine Hollow loop", Hours = 2 });
        var cancel = TestContext.Current.CancellationToken;
        await context.SaveChangesAsync(cancel);
        var request = new GridRequest(0, 1, [new("Hours", SortDirection.Ascending)])
        {
            Filters = [new("Trail", FilterOperator.Contains, "HOLLOW"), new("Date", FilterOperator.Between,
                new List<object?> { new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 3) })],
        };

        var page = await request.ToResultAsync(context.Hikes, hike => hike.Id, rows => rows.CountAsync(cancel),
            rows => rows.ToListAsync(cancel), groups => groups.ToListAsync(cancel));
        var groups = await (request with { Groups = ["Trail"] }).ToResultAsync(context.Hikes, hike => hike.Id,
            rows => rows.CountAsync(cancel), rows => rows.ToListAsync(cancel), groups => groups.ToListAsync(cancel));

        Assert.Equal((3, 2), (page.Items.Single().Id, page.TotalCount));
        Assert.Equal(("Pine Hollow loop", 2), ((string?)groups.Groups.Single().Value, groups.Groups.Single().Count));
    }

    private sealed class Untranslatable : ExpressionVisitor
    {
        private static readonly string[] TextMethods = ["ToLower", "Contains", "StartsWith", "EndsWith"];

        private readonly List<string> _found = [];

        public static List<string> In(Expression expression)
        {
            var visitor = new Untranslatable();
            visitor.Visit(expression);
            return visitor._found;
        }

        protected override Expression VisitInvocation(InvocationExpression node)
        {
            _found.Add($"invokes {node.Expression}");
            return base.VisitInvocation(node);
        }

        protected override Expression VisitConstant(ConstantExpression node)
        {
            if (node.Value is Delegate)
            {
                _found.Add($"holds a delegate, {node.Value}");
            }

            return base.VisitConstant(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var method = node.Method;
            var known = method.DeclaringType == typeof(Queryable)
                || (method.DeclaringType == typeof(Enumerable) && method.Name == nameof(Enumerable.Count))
                || (method.DeclaringType == typeof(string) && TextMethods.Contains(method.Name)
                    && method.GetParameters().All(parameter => parameter.ParameterType == typeof(string)));
            if (!known)
            {
                _found.Add($"calls {method.DeclaringType?.Name}.{method.Name}");
            }

            return base.VisitMethodCall(node);
        }
    }
}
