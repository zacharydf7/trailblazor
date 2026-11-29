using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

// Makes the unique part of the ids that tie a component's parts together, such as aria-labelledby. An app's are Guids,
// so they stay unique on a page that mixes render modes; the bUnit kit counts from zero, so markup repeats between runs.
internal sealed class ElementIds(bool counts = false)
{
    internal static readonly ElementIds Unique = new();
    private int _count;

    // A component can render without AddTrailblazor, and then gets Guids as an app does.
    public static ElementIds For(IServiceProvider services) => services.GetService<ElementIds>() ?? Unique;

    public string Next() => counts ? (_count++).ToString(CultureInfo.InvariantCulture) : Guid.NewGuid().ToString("N");
}
