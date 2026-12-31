using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Benchmarks;

// Renders in bUnit, as on an interactive page. bUnit keeps every script call it records, each select's included, so
// the context is replaced after rendersPerContext renders.
internal sealed partial class InteractiveRenderer(int rendersPerContext) : IAsyncDisposable
{
    private BunitContext _context = NewContext();
    private int _renders;

    public static BunitContext NewContext()
    {
        var context = new BunitContext();
        context.AddTrailblazor();
        return context;
    }

    // Disposed each time so every render starts fresh, as a dialog opening does; the time includes disposal.
    public async Task RenderAsync(RenderFragment content)
    {
        if (++_renders % rendersPerContext == 0)
        {
            await _context.DisposeAsync();
            _context = NewContext();
        }

        _context.Render(content);
        await _context.DisposeComponentsAsync();
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    public static int CountElements(string markup) => ElementPattern().Count(markup);

    [GeneratedRegex("<[a-zA-Z]")]
    private static partial Regex ElementPattern();
}
