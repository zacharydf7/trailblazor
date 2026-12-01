using BenchmarkDotNet.Attributes;

namespace Trailblazor.Benchmarks;

// Every row rendered, without paging or virtualization, so the time grows with the rows a page draws.
[MemoryDiagnoser]
public class RenderBenchmarks
{
    private readonly StaticRenderer _renderer = new();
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
    public ValueTask Cleanup() => _renderer.DisposeAsync();

    [Benchmark]
    public Task<string> Grid() => _renderer.RenderAsync<TbDataGrid<Hike>>(HikeGrid.Parameters(_hikes));

    // The tree arranges the flat list by each folder's parent, then renders every folder open.
    [Benchmark]
    public Task<string> Tree() => _renderer.RenderAsync<TbTreeView<Folder, int>>(new()
    {
        [nameof(TbTreeView<Folder, int>.Items)] = _folders,
        [nameof(TbTreeView<Folder, int>.AriaLabel)] = "Folders",
        [nameof(TbTreeView<Folder, int>.KeySelector)] = (Func<Folder, int>)(folder => folder.Id),
        [nameof(TbTreeView<Folder, int>.ParentKeySelector)] = (Func<Folder, object?>)(folder => folder.ParentId),
        [nameof(TbTreeView<Folder, int>.ItemText)] = (Func<Folder, string>)(folder => folder.Name),
        [nameof(TbTreeView<Folder, int>.InitialExpandDepth)] = 10,
    });

    public sealed record Folder(int Id, int? ParentId)
    {
        public string Name { get; } = $"Folder {Id}";
    }
}
