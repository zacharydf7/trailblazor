using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

// What every component that draws a link does with its NewTab and NewTabHint.
internal static class NewTabLink
{
    // Set after the consumer's attributes, so these carry the consumer's own target and rel along.
    internal static object? Target(bool newTab, IReadOnlyDictionary<string, object>? given) =>
        newTab ? "_blank" : given?.GetValueOrDefault("target");

    internal static object? Rel(bool newTab, IReadOnlyDictionary<string, object>? given) => newTab
        ? $"{given?.GetValueOrDefault("rel")} noopener noreferrer".TrimStart()
        : given?.GetValueOrDefault("rel");

    // What follows the link's name, or null for a link that stays in its tab. The localizer is asked for only when
    // it's needed, so a button works without AddTrailblazor.
    internal static string? HintText(bool newTab, string? hint, IServiceProvider services) =>
        newTab ? $" ({hint ?? services.GetRequiredService<ITbLocalizer>()[TbStrings.NewTabHint]})" : null;

    // The hint as hidden text at the end of the link.
    internal static RenderFragment? Hint(bool newTab, string? hint, IServiceProvider services) =>
        HintText(newTab, hint, services) is not { } text ? null : builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "tb-visually-hidden");
            builder.AddContent(2, text);
            builder.CloseElement();
        };
}
