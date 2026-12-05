using System.Text.RegularExpressions;
using BenchmarkDotNet.Attributes;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Benchmarks;

// A large editor form, 40 fields across four tabs that all render, as a dialog whose tabs use RenderAllPanels does.
// Some fields are selects, one long and the rest short, to see what the options of closed selects cost. A static render
// keeps native selects with every option, which a page without scripts needs, so the interactive render is the
// dialog's case.
[MemoryDiagnoser]
public partial class FormBenchmarks
{
    private const int Tabs = 4;
    private const int FieldsPerTab = 10;
    private const int RendersPerContext = 256;
    private static readonly string[] ShortChoices = [.. Enumerable.Range(1, 20).Select(index => $"Choice {index}")];
    private static readonly string[] LongChoices = [.. Enumerable.Range(1, 200).Select(index => $"Region {index}")];
    private readonly StaticRenderer _renderer = new();
    private BunitContext _context = NewContext();
    private int _renders;

    // Text fields only, then three selects on each tab in place of three text fields: one long and two short.
    [Params(0, 3)]
    public int SelectsPerTab { get; set; }

    [Params(false, true)]
    public bool Interactive { get; set; }

    // The element count goes to the run's log, since it doesn't change from run to run.
    [GlobalSetup]
    public async Task Setup()
    {
        string markup;
        if (Interactive)
        {
            await using var context = NewContext();
            markup = context.Render(Dialog).Markup;
        }
        else
        {
            markup = await _renderer.RenderAsync<TbTabs>(Parameters());
        }

        Console.WriteLine($"// {SelectsPerTab} selects a tab, interactive {Interactive}: "
            + $"{ElementPattern().Count(markup)} elements");
    }

    [GlobalCleanup]
    public async Task Cleanup()
    {
        await _context.DisposeAsync();
        await _renderer.DisposeAsync();
    }

    [Benchmark]
    public async Task Form()
    {
        if (Interactive)
        {
            // bUnit keeps every script call it records, each select's included, so a context is replaced now and then.
            if (++_renders % RendersPerContext == 0)
            {
                await _context.DisposeAsync();
                _context = NewContext();
            }

            // Disposed each time so every render starts fresh, as a dialog opening does; the time includes disposal.
            _context.Render(Dialog);
            await _context.DisposeComponentsAsync();
        }
        else
        {
            await _renderer.RenderAsync<TbTabs>(Parameters());
        }
    }

    private static BunitContext NewContext()
    {
        var context = new BunitContext();
        context.AddTrailblazor();
        return context;
    }

    private void Dialog(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTabs>(0);
        foreach (var (name, value) in Parameters())
        {
            builder.AddComponentParameter(1, name, value);
        }

        builder.CloseComponent();
    }

    private Dictionary<string, object?> Parameters() => new()
    {
        [nameof(TbTabs.AriaLabel)] = "Hike details",
        [nameof(TbTabs.RenderAllPanels)] = true,
        [nameof(TbTabs.ChildContent)] = (RenderFragment)(builder =>
        {
            for (var tab = 1; tab <= Tabs; tab++)
            {
                builder.OpenComponent<TbTab>(0);
                builder.AddComponentParameter(1, nameof(TbTab.Text), $"Section {tab}");
                builder.AddComponentParameter(2, nameof(TbTab.ChildContent), Fields(tab));
                builder.CloseComponent();
            }
        }),
    };

    private RenderFragment Fields(int tab) => builder =>
    {
        for (var field = 1; field <= FieldsPerTab; field++)
        {
            if (field <= SelectsPerTab)
            {
                builder.OpenComponent<TbSelect<string>>(0);
                builder.AddComponentParameter(1, nameof(TbSelect<string>.Label), $"Choice {tab}.{field}");
                var choices = field == 1 ? LongChoices : ShortChoices;
                builder.AddComponentParameter(2, nameof(TbSelect<string>.Items), choices);
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<TbTextField<string>>(3);
                builder.AddComponentParameter(4, nameof(TbTextField<string>.Label), $"Field {tab}.{field}");
                builder.CloseComponent();
            }
        }
    };

    [GeneratedRegex("<[a-zA-Z]")]
    private static partial Regex ElementPattern();
}
