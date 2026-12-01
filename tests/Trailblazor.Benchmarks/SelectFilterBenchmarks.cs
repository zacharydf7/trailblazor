using BenchmarkDotNet.Attributes;
using Bunit;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Benchmarks;

// A select with more than a hundred options filters them in .NET as the user types, then renders the rows in view.
[MemoryDiagnoser]
public class SelectFilterBenchmarks
{
    private readonly BunitContext _context = new();
    private IRenderedComponent<TbSelect<string>>? _select;
    private SelectToggle? _toggle;

    [Params(100_000)]
    public int Options { get; set; }

    // A query most options match, and one few do.
    [Params("r", "ridge lake 4")]
    public string Query { get; set; } = "";

    [GlobalSetup]
    public void Setup()
    {
        _context.AddTrailblazor();
        _select = _context.Render<TbSelect<string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Filterable, true)
            .Add(select => select.Items, Hike.Generate(Options).Select(hike => $"{hike.Trail} ({hike.Id})").ToList()));
        _toggle = ((DotNetObjectReference<SelectToggle>)_context.JSInterop.Invocations["createSelect"].Last()
            .Arguments[2]!).Value;
    }

    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    [Benchmark]
    public Task Filter() => _select!.InvokeAsync(() => _toggle!.OnFilter(Query));
}
