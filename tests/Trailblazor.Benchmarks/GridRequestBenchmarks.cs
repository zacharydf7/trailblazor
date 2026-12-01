using BenchmarkDotNet.Attributes;

namespace Trailblazor.Benchmarks;

// A DataProvider over rows held in memory applies the grid's request with GridRequest.ToResultAsync.
[MemoryDiagnoser]
public class GridRequestBenchmarks
{
    private IQueryable<Hike> _hikes = Enumerable.Empty<Hike>().AsQueryable();

    private readonly GridRequest _request = new(StartIndex: 500, Count: 50, [new("Trail", SortDirection.Ascending)])
    {
        Filters = [new("Miles", FilterOperator.GreaterThan, 5.0)],
    };

    [Params(100_000)]
    public int Rows { get; set; }

    [GlobalSetup]
    public void Setup() => _hikes = Hike.Generate(Rows).AsQueryable();

    [Benchmark]
    public Task<GridResult<Hike>> SortedFilteredPage() => _request.ToResultAsync(_hikes, hike => hike.Id,
        rows => Task.FromResult(rows.Count()), rows => Task.FromResult(rows.ToList()));
}
