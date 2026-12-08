using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Benchmarks;

// Every row rendered, without paging or virtualization, so the time grows with the rows a page draws.
[MemoryDiagnoser]
public class RenderBenchmarks
{
    private readonly StaticRenderer _renderer = new();
    private readonly StaticRenderer _interactive = new(interactive: true);
    private List<Hike> _hikes = [];
    private List<Folder> _folders = [];

    [Params(1_000, 10_000)]
    public int Rows { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _hikes = Hike.Generate(Rows);
        // Ten top folders, then ten children under each folder in turn, so the tree is four levels deep at 10,000.
        _folders = [.. Enumerable.Range(1, Rows).Select(id => new Folder(id, id <= 10 ? null : (id - 1) / 10))];
    }

    [GlobalCleanup]
    public async Task Cleanup()
    {
        await _renderer.DisposeAsync();
        await _interactive.DisposeAsync();
    }

    [Benchmark]
    public Task<string> Grid() => _renderer.RenderAsync<TbDataGrid<Hike>>(HikeGrid.Parameters(_hikes));

    // The tree arranges the flat list by each folder's parent, then renders every folder open.
    [Benchmark]
    public Task<string> Tree() => _renderer.RenderAsync<TbTreeView<Folder, int>>(TreeParameters());

    // The rest draw a move handle on every row, on an interactive page, where a handle draws no menu until it's used.
    [Benchmark]
    public Task<string> GridWithHandles()
    {
        var parameters = HikeGrid.Parameters(_hikes);
        parameters[nameof(TbDataGrid<Hike>.OnMove)] =
            EventCallback.Factory.Create<SortableMove<Hike>>(this, _ => { });
        return _interactive.RenderAsync<TbDataGrid<Hike>>(parameters);
    }

    [Benchmark]
    public Task<string> TreeWithHandles()
    {
        var parameters = TreeParameters();
        parameters[nameof(TbTreeView<Folder, int>.OnMove)] =
            EventCallback.Factory.Create<TreeMove<Folder>>(this, _ => { });
        return _interactive.RenderAsync<TbTreeView<Folder, int>>(parameters);
    }

    [Benchmark]
    public Task<string> Sortable() => _interactive.RenderAsync<TbSortable<Hike>>(new()
    {
        [nameof(TbSortable<Hike>.Items)] = _hikes,
        [nameof(TbSortable<Hike>.Label)] = "Hikes",
        [nameof(TbSortable<Hike>.KeySelector)] = (Func<Hike, object>)(hike => hike.Id),
        [nameof(TbSortable<Hike>.ItemTemplate)] =
            (RenderFragment<Hike>)(hike => builder => builder.AddContent(0, hike.Trail)),
        [nameof(TbSortable<Hike>.OnMove)] = EventCallback.Factory.Create<SortableMove<Hike>>(this, _ => { }),
    });

    private Dictionary<string, object?> TreeParameters() => new()
    {
        [nameof(TbTreeView<Folder, int>.Items)] = _folders,
        [nameof(TbTreeView<Folder, int>.AriaLabel)] = "Folders",
        [nameof(TbTreeView<Folder, int>.KeySelector)] = (Func<Folder, int>)(folder => folder.Id),
        [nameof(TbTreeView<Folder, int>.ParentKeySelector)] = (Func<Folder, object?>)(folder => folder.ParentId),
        [nameof(TbTreeView<Folder, int>.ItemText)] = (Func<Folder, string>)(folder => folder.Name),
        [nameof(TbTreeView<Folder, int>.InitialExpandDepth)] = 10,
    };

    public sealed record Folder(int Id, int? ParentId)
    {
        public string Name { get; } = $"Folder {Id}";
    }
}
