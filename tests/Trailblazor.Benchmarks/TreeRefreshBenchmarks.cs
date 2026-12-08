using BenchmarkDotNet.Attributes;
using Bunit;
using Trailblazor.Testing;

namespace Trailblazor.Benchmarks;

// A long tree whose items change often, one at a time, as on a page that shows live data.
[MemoryDiagnoser]
public class TreeRefreshBenchmarks
{
    private readonly BunitContext _context = new();
    private readonly int[] _versions = new int[3_001];
    private IRenderedComponent<TbTreeView<int, int>>? _tree;

    [Params(false, true)]
    public bool RowVersion { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _context.AddTrailblazor();
        // Ten roots, then ten children under each item in turn, every one open.
        _tree = _context.Render<TbTreeView<int, int>>(parameters => parameters.Add(tree => tree.AriaLabel, "Folders")
            .Add(tree => tree.Items, Enumerable.Range(1, 3_000).ToList())
            .Add(tree => tree.ParentKeySelector, id => id <= 10 ? null : (id - 1) / 10)
            .Add(tree => tree.ItemText, id => $"Folder {id}, version {_versions[id]}")
            .Add(tree => tree.InitialExpandDepth, 10)
            .Add(tree => tree.RowVersion, RowVersion ? id => _versions[id] : null));
    }

    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    [Benchmark]
    public Task Refresh() => _tree!.InvokeAsync(() =>
    {
        _versions[1_500]++;
        return _tree!.Instance.RefreshAsync();
    });
}
