using System.Collections.Concurrent;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Trailblazor.Analyzers;

namespace Trailblazor;

// Tells the developer, once for each component and name, about an attribute named like a parameter that isn't one, as
// analyzer rule TB018 does in a build that runs it. It can't read the .editorconfig patterns an app allows, so it checks
// only names that start with a capital letter, as no HTML attribute does.
internal sealed class AttributeCheck(IOptions<TrailblazorOptions> options, ILogger<AttributeCheck>? logger = null)
{
    private readonly ConcurrentDictionary<(Type Component, string Name), bool> _warned = new();

    public static void Check(IServiceProvider services, ComponentBase component,
        IReadOnlyDictionary<string, object>? attributes)
    {
        // Like TB018, this skips the app's own components, which may read attributes of their own.
        if (attributes is not null && component.GetType().Namespace is "Trailblazor" or "Trailblazor.PdfViewer")
        {
            services.GetService<AttributeCheck>()?.Check(component.GetType(), attributes.Keys);
        }
    }

    private void Check(Type component, IEnumerable<string> names)
    {
        if (!options.Value.WarnAboutUnknownAttributes)
        {
            return;
        }

        foreach (var name in names)
        {
            if (name is [>= 'A' and <= 'Z', ..] && !HtmlAttributes.IsHtml(name)
                && _warned.TryAdd((component, name), true))
            {
                logger?.UnknownAttribute(Telemetry.NameOf(component), name);
            }
        }
    }
}
