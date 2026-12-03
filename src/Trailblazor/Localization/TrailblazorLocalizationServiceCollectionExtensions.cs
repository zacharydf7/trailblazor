using Microsoft.Extensions.DependencyInjection.Extensions;
using Trailblazor;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Trailblazor's translations.</summary>
public static class TrailblazorLocalizationServiceCollectionExtensions
{
    /// <summary>Makes <see cref="TbResourceLocalizer"/> the <see cref="ITbLocalizer"/>, so components speak the
    /// current UI culture's language where Trailblazor is translated into it, and English elsewhere. It can be called
    /// before or after <c>AddTrailblazor()</c>, and replaces any localizer registered earlier.</summary>
    public static IServiceCollection AddTrailblazorLocalization(this IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Scoped<ITbLocalizer, TbResourceLocalizer>());
}
