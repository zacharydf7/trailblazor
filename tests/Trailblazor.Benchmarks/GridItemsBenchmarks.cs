using BenchmarkDotNet.Attributes;

namespace Trailblazor.Benchmarks;

// A grid given all its rows as Items sorts, filters and groups them in .NET on every change, then renders one page.
[MemoryDiagnoser]
public class GridItemsBenchmarks
{
    private readonly StaticRenderer _renderer = new();
    private List<Hike> _hikes = [];

    [Params(100_000)]
    public int Rows { get; set; }

    [GlobalSetup]
    public void Setup() => _hikes = Hike.Generate(Rows);

    [GlobalCleanup]
    public ValueTask Cleanup() => _renderer.DisposeAsync();

    [Benchmark(Baseline = true)]
    public Task<string> FirstPage() => RenderAsync(_ => { });

    [Benchmark]
    public Task<string> Sorted() => RenderAsync(parameters =>
        parameters[nameof(TbDataGrid<Hike>.Sorts)] = new[] { new GridSort("Trail", SortDirection.Ascending) });

    [Benchmark]
    public Task<string> Filtered() => RenderAsync(parameters => parameters[nameof(TbDataGrid<Hike>.Filters)] =
        new[] { new GridFilter("Trail", FilterOperator.Contains, "ridge") });

    [Benchmark]
    public Task<string> Searched() => RenderAsync(parameters =>
        parameters[nameof(TbDataGrid<Hike>.SearchText)] = "lake");

    [Benchmark]
    public Task<string> Grouped() => RenderAsync(parameters =>
        parameters[nameof(TbDataGrid<Hike>.Groups)] = new[] { "Region" });

    private Task<string> RenderAsync(Action<Dictionary<string, object?>> change)
    {
        var parameters = HikeGrid.Parameters(_hikes);
        parameters[nameof(TbDataGrid<Hike>.PageSize)] = 50;
        change(parameters);
        return _renderer.RenderAsync<TbDataGrid<Hike>>(parameters);
    }
}
