using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Trailblazor.PdfViewer.Server;

/// <summary>
/// The endpoint that serves <see cref="PdfSource.FromStream"/> sources to the browser, so a viewer rendered on the
/// server shows a document the server reads with range requests, and no PDF bytes cross the circuit. Call both methods
/// in the server's <c>Program.cs</c>.
/// </summary>
public static class PdfViewerStreamExtensions
{
    /// <summary>Lets viewers on this server open stream sources.</summary>
    public static IServiceCollection AddPdfViewerStreams(this IServiceCollection services)
    {
        services.TryAddSingleton<PdfStreamRegistry>();
        return services;
    }

    /// <summary>
    /// Maps the endpoint, at <c>_trailblazor/pdf-viewer/streams/{id}</c> under the app's base path. Each open stream
    /// source has an ID no one can guess, which works only while a viewer shows that source. Add authorization to the
    /// returned builder, as to any endpoint, to also require the user to be signed in.
    /// </summary>
    public static IEndpointConventionBuilder MapPdfViewerStreams(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/" + PdfStreamRegistry.Path + "{id}", ServeAsync);

    private static async Task<IResult> ServeAsync(string id, PdfStreamRegistry streams, HttpContext context,
        CancellationToken aborted)
    {
        if (streams.Find(id) is not { } openStream)
        {
            return Results.NotFound();
        }
        var stream = await openStream(aborted);
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.Stream(stream, "application/pdf", enableRangeProcessing: true);
    }
}
