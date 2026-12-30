using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Difficulty = Trailblazor.Tests.GridRequestQueryableTests.Difficulty;

namespace Trailblazor.Tests;

// Runs the query helpers on EF Core's SQLite provider, which throws for a filter or sort it can't turn into SQL.
// The context here also throws on any warning, such as one about rows paged without an order.
public sealed class GridRequestSqliteTests : IDisposable
{
    public sealed class Place
    {
        public required string Town { get; set; }
    }

    public sealed class Club
    {
        public int Id { get; set; }

        public required string City { get; set; }
    }

    public sealed class Trail
    {
        public int Id { get; set; }

        public required string Name { get; set; }

        public string? Region { get; set; }

        public double LengthKm { get; set; }

        public int Sites { get; set; }

        public DateOnly Opened { get; set; }

        public DateTime LastVisit { get; set; }

        public Difficulty Difficulty { get; set; }

        public int? Rating { get; set; }

        public bool Loop { get; set; }

        public DateTimeOffset? Inspected { get; set; }

        public required Place Start { get; set; }

        public Club? Keeper { get; set; }
    }

    public sealed class TrailContext(DbContextOptions<TrailContext> options) : DbContext(options)
    {
        public DbSet<Trail> Trails => Set<Trail>();

        protected override void OnModelCreating(ModelBuilder model) =>
            model.Entity<Trail>().ComplexProperty(trail => trail.Start);
    }

    // An in-memory SQLite database lasts only while its connection is open.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly TrailContext _context;
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    public GridRequestSqliteTests()
    {
        _connection.Open();
        _context = new(new DbContextOptionsBuilder<TrailContext>().UseSqlite(_connection)
            .ConfigureWarnings(warnings => warnings.Default(WarningBehavior.Throw)).Options);
        _context.Database.EnsureCreated();
        _context.Trails.AddRange(GridRequestQueryableTests.Trails.Select(trail => new Trail
        {
            Id = trail.Id,
            Name = trail.Name,
            Region = trail.Region,
            LengthKm = trail.LengthKm,
            Sites = trail.Sites,
            Opened = trail.Opened,
            LastVisit = trail.LastVisit,
            Difficulty = trail.Difficulty,
            Rating = trail.Rating,
            Loop = trail.Id is 1 or 4,
            Inspected = trail.Rating is null ? null : new DateTimeOffset(trail.LastVisit, TimeSpan.Zero),
            Start = new() { Town = trail.Start.Town },
            Keeper = trail.Id is 1 or 2 ? new() { City = trail.Id == 1 ? "Ashford" : "Brook" } : null,
        }));
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    public static TheoryData<GridFilter, string> ColumnTypes => new()
    {
        { new("Loop", FilterOperator.EqualTo, true), "Pine Hollow,Ridge Loop" },
        { new("Difficulty", FilterOperator.NotEqualTo, Difficulty.Easy), "Eagle Ridge,Ridge Loop" },
        { new("LastVisit", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)), "Pine Hollow,Eagle Ridge" },
        {
            new("LastVisit", FilterOperator.Between,
                new List<object?> { new DateOnly(2026, 5, 31), new DateOnly(2026, 6, 1) }),
            "Pine Hollow,Eagle Ridge,Ridge Loop"
        },
        {
            new("Opened", FilterOperator.LessThanOrEqualTo, new DateOnly(2026, 5, 2)),
            "Pine Hollow,Cedar Flats,Fern Gully"
        },
        {
            new("Region", FilterOperator.IsAnyOf, new List<object?> { "NORTH RIDGE", "coast" }),
            "Pine Hollow,Eagle Ridge,Fern Gully"
        },
        { new("Rating", FilterOperator.IsEmpty), "Eagle Ridge" },
        { new("Inspected", FilterOperator.IsEmpty), "Eagle Ridge" },
        { new("LengthKm", FilterOperator.GreaterThan, "8.5"), "Eagle Ridge" },
    };

    private static GridRequest Where(params GridFilter[] filters) => new(0, null, []) { Filters = filters };

    private IQueryable<Trail> Applied(GridRequest request) => request.ApplyTo(_context.Trails, trail => trail.Id);

    private static List<string> Names(IEnumerable<Trail> rows) => [.. rows.Select(trail => trail.Name)];

    private Task<GridResult<Trail>> ResultAsync(GridRequest request) => request.ToResultAsync(_context.Trails,
        trail => trail.Id, rows => rows.CountAsync(_cancel), rows => rows.ToListAsync(_cancel),
        groups => groups.ToListAsync(_cancel));

    [Theory]
    [MemberData(nameof(GridRequestQueryableTests.EachOperator), MemberType = typeof(GridRequestQueryableTests))]
    public async Task ApplyTo_ShouldFilterInSql_WhenGivenEachOperator(FilterOperator op, string expected)
    {
        var rows = Applied(Where(GridRequestQueryableTests.FilterFor(op)));

        Assert.Contains("WHERE", rows.ToQueryString());
        Assert.Equal(expected.Split(','), Names(await rows.ToListAsync(_cancel)));
    }

    [Theory]
    [MemberData(nameof(ColumnTypes))]
    public async Task ApplyTo_ShouldFilterInSql_WhenGivenEachTypeOfColumn(GridFilter filter, string expected)
    {
        var rows = Applied(Where(filter));

        Assert.Contains("WHERE", rows.ToQueryString());
        Assert.Equal(expected.Split(','), Names(await rows.ToListAsync(_cancel)));
    }

    [Theory]
    [InlineData("Keeper.City", FilterOperator.EqualTo, "ashford", "Pine Hollow")]
    [InlineData("Keeper.City", FilterOperator.IsNotEmpty, null, "Pine Hollow,Eagle Ridge")]
    [InlineData("Keeper.City", FilterOperator.NotEqualTo, "ashford", "Eagle Ridge,Cedar Flats,Ridge Loop,Fern Gully")]
    [InlineData("Keeper.City", FilterOperator.IsEmpty, null, "Cedar Flats,Ridge Loop,Fern Gully")]
    [InlineData("Start.Town", FilterOperator.IsEmpty, null, "")]
    public async Task ToExpression_ShouldFilterInSql_WhenAConditionNamesAMemberOfAnother(string column,
        FilterOperator op, string? value, string expected)
    {
        var query = new QueryGroup { Conditions = [new(column, op, value)] };

        var rows = _context.Trails.Where(query.ToExpression<Trail>()).OrderBy(trail => trail.Id);

        Assert.Contains("WHERE", rows.ToQueryString());
        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), Names(await rows.ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldLowerTheColumnInSql_WhenATextFilterIgnoresCase()
    {
        var rows = Applied(Where(new GridFilter("Name", FilterOperator.Contains, "RIDGE")));

        Assert.Contains("lower(\"t\".\"Name\")", rows.ToQueryString());
        Assert.Equal(["Eagle Ridge", "Ridge Loop"], Names(await rows.ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldIgnoreTheCaseOfAsciiLettersOnly_WhenTheDatabaseIsSqlite()
    {
        _context.Trails.AddRange(new Trail { Id = 6, Name = "Élan Falls", Start = new() { Town = "Ashford" } },
            new Trail { Id = 7, Name = "Café Bluff", Start = new() { Town = "Brook" } });
        await _context.SaveChangesAsync(_cancel);

        async Task<List<string>> NamesAsync(FilterOperator op, string text) =>
            Names(await Applied(Where(new GridFilter("Name", op, text))).ToListAsync(_cancel));

        Assert.Equal(["Élan Falls"], await NamesAsync(FilterOperator.Contains, "FALLS"));
        Assert.Empty(await NamesAsync(FilterOperator.StartsWith, "Élan"));
        Assert.Empty(await NamesAsync(FilterOperator.StartsWith, "élan"));
        Assert.Equal(["Café Bluff"], await NamesAsync(FilterOperator.Contains, "É"));
    }

    [Fact]
    public async Task ApplyTo_ShouldThrow_WhenSqliteComparesOrSortsADateTimeOffset()
    {
        var day = Applied(Where(new GridFilter("Inspected", FilterOperator.EqualTo, new DateOnly(2026, 6, 1))));
        var sorted = Applied(new GridRequest(0, null, [new("Inspected", SortDirection.Ascending)]));

        await Assert.ThrowsAsync<InvalidOperationException>(() => day.ToListAsync(_cancel));
        await Assert.ThrowsAsync<NotSupportedException>(() => sorted.ToListAsync(_cancel));
    }

    [Fact]
    public async Task ApplyTo_ShouldKeepRowsMeetingEitherFilter_WhenTheSecondOnAColumnJoinsByOr()
    {
        var request = Where(new("LengthKm", FilterOperator.LessThan, 4m),
            new("LengthKm", FilterOperator.GreaterThan, 10m) { Join = FilterJoin.Or });

        Assert.Equal(["Eagle Ridge", "Cedar Flats"], Names(await Applied(request).ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldKeepRowsMeetingBothFilters_WhenTheSecondOnAColumnJoinsByAnd()
    {
        var request = Where(new("LengthKm", FilterOperator.GreaterThan, 4m),
            new("LengthKm", FilterOperator.LessThan, 10m), new("Region", FilterOperator.Contains, "ridge"));

        Assert.Equal(["Pine Hollow"], Names(await Applied(request).ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldFindTheSearchInEachTextColumn_WhenTheRequestHasASearch()
    {
        var request = new GridRequest(0, null, []) { Search = "RIDGE", SearchColumns = ["Name", "Region", "Sites"] };

        Assert.Equal(["Pine Hollow", "Eagle Ridge", "Ridge Loop"], Names(await Applied(request).ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldSortByEachSortInTurnAndThenTheKey_WhenGivenTwoSorts()
    {
        var rows = Applied(new GridRequest(0, null,
            [new("Region", SortDirection.Ascending), new("LengthKm", SortDirection.Descending)]));

        Assert.EndsWith("ORDER BY \"t\".\"Region\", \"t\".\"LengthKm\" DESC, \"t\".\"Id\"", rows.ToQueryString());
        Assert.Equal(["Cedar Flats", "Ridge Loop", "Fern Gully", "Eagle Ridge", "Pine Hollow"],
            Names(await rows.ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ApplyTo_ShouldBreakTiesByTheKey_WhenRowsShareTheSortedValue()
    {
        var rows = new GridRequest(0, null, [new("Sites", SortDirection.Descending)])
            .ApplyTo(_context.Trails, trail => trail.Name);

        Assert.Equal(["Cedar Flats", "Fern Gully", "Pine Hollow", "Eagle Ridge", "Ridge Loop"],
            Names(await rows.ToListAsync(_cancel)));
    }

    [Fact]
    public async Task ToResultAsync_ShouldGiveThePageAskedForAndCountEveryMatchingRow_WhenPaged()
    {
        var request = new GridRequest(1, 2, [new("Name", SortDirection.Ascending)])
        {
            Filters = [new("Region", FilterOperator.IsNotEmpty)],
        };

        var result = await ResultAsync(request);

        Assert.Equal(["Fern Gully", "Pine Hollow"], Names(result.Items));
        Assert.Equal(3, result.TotalCount);
    }

    [Fact]
    public async Task ToResultAsync_ShouldCountEachGroupInSql_WhenAskedForTheTopLevelGroups()
    {
        var request = new GridRequest(0, null, [])
        {
            Groups = ["Region"],
            Filters = [new("LengthKm", FilterOperator.LessThan, 10m)],
        };
        string? sql = null;

        var result = await request.ToResultAsync(_context.Trails, trail => trail.Id, rows => rows.CountAsync(_cancel),
            rows => rows.ToListAsync(_cancel), groups =>
            {
                sql = groups.ToQueryString();
                return groups.ToListAsync(_cancel);
            });

        Assert.Contains("GROUP BY \"t\".\"Region\"", sql);
        Assert.Contains("COUNT(*)", sql);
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

        Assert.Equal(["Pine Hollow", "Cedar Flats"], Names(result.Items));
        Assert.Equal(2, result.TotalCount);
    }
}
