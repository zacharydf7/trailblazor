using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Benchmarks;

// A form of 50 fields whose popups are all closed, to see what the calendars and trees nobody has opened cost.
[MemoryDiagnoser]
public class ClosedPopupBenchmarks
{
    private const int Fields = 50;
    private static readonly Dictionary<string, string[]> Parks = Enumerable.Range(1, 10)
        .ToDictionary(park => $"Park {park}", park => Enumerable.Range(1, 9).Select(trail => $"Trail {park}.{trail}")
            .ToArray());
    private readonly InteractiveRenderer _renderer = new(rendersPerContext: 64);

    public enum FieldKind
    {
        Text,
        Date,
        DateTime,
        DateRange,
        Tree,
    }

    [ParamsAllValues]
    public FieldKind Kind { get; set; }

    // The element count goes to the run's log, since it doesn't change from run to run.
    [GlobalSetup]
    public async Task Setup()
    {
        await using var context = InteractiveRenderer.NewContext();
        Console.WriteLine($"// {Kind}: {InteractiveRenderer.CountElements(context.Render(Form).Markup)} elements, "
            + $"{context.JSInterop.Invocations.Count} script calls");
    }

    [GlobalCleanup]
    public async Task Cleanup() => await _renderer.DisposeAsync();

    [Benchmark]
    public Task Render() => _renderer.RenderAsync(Form);

    private void Form(RenderTreeBuilder builder)
    {
        for (var field = 1; field <= Fields; field++)
        {
            switch (Kind)
            {
                case FieldKind.Date:
                    builder.OpenComponent<TbDatePicker<DateOnly>>(0);
                    break;
                case FieldKind.DateTime:
                    builder.OpenComponent<TbDateTimePicker<DateTime>>(0);
                    break;
                case FieldKind.DateRange:
                    builder.OpenComponent<TbDateRangePicker<DateOnly>>(0);
                    break;
                case FieldKind.Tree:
                    builder.OpenComponent<TbTreeSelect<string, string>>(0);
                    builder.AddComponentParameter(1, nameof(TbTreeSelect<string, string>.Items), Parks.Keys);
                    builder.AddComponentParameter(2, nameof(TbTreeSelect<string, string>.ItemText),
                        (string item) => item);
                    builder.AddComponentParameter(3, nameof(TbTreeSelect<string, string>.ChildrenSelector),
                        (string item) => Parks.GetValueOrDefault(item));
                    builder.AddComponentParameter(4, nameof(TbTreeSelect<string, string>.InitialExpandDepth), 1);
                    break;
                default:
                    builder.OpenComponent<TbTextField<string>>(0);
                    break;
            }

            builder.AddComponentParameter(5, "Label", $"Field {field}");
            builder.CloseComponent();
        }
    }
}
