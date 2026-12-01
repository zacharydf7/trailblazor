using Microsoft.Extensions.Options;

namespace Trailblazor;

// Which interactive component links each stylesheet that heavy components load for themselves, such as data-grid.css.
// The first to render links it, and when it goes the next takes over, so the page holds one link while any of them is
// shown. A static or prerendered component always links its own, because a static component can't take the link over
// when the interactive one that held it goes away.
internal sealed class StylesheetLinks(IOptions<TrailblazorOptions> options)
{
    private readonly Dictionary<string, List<StylesheetLink>> _linkers = [];

    public void Add(StylesheetLink linker)
    {
        if (!_linkers.TryGetValue(linker.Name, out var linkers))
        {
            _linkers[linker.Name] = linkers = [];
        }

        linkers.Add(linker);
    }

    // With the bundle, the page's one stylesheet holds every component's styles.
    public bool IsLinkedBy(StylesheetLink linker, bool interactive) => !options.Value.BundleStyles
        && (!interactive || (_linkers.TryGetValue(linker.Name, out var linkers) && linkers[0] == linker));

    public void Remove(StylesheetLink linker)
    {
        if (!_linkers.TryGetValue(linker.Name, out var linkers) || linkers.IndexOf(linker) is not (>= 0 and var index))
        {
            return;
        }

        linkers.RemoveAt(index);
        if (index == 0 && linkers.Count > 0)
        {
            linkers[0].TakeOver();
        }
    }
}
