using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Trailblazor.PdfViewer.Testing;

/// <summary>
/// The fakes standing in for every <see cref="TbPdfViewer"/> a test renders, for a page with several viewers. A test
/// with one viewer can use the fake <c>AddFakePdfViewer()</c> returns instead.
/// </summary>
public sealed class FakePdfViewers
{
    private readonly List<FakePdfViewer> _viewers = [];

    /// <summary>A fake for each viewer, in the order the viewers attached, including any since disposed.</summary>
    public IReadOnlyList<FakePdfViewer> All => _viewers;

    /// <summary>The settings a test made before any viewer rendered, which each viewer starts with.</summary>
    internal FakeViewerSettings Pending { get; } = new();

    internal void Add(FakeViewerBackend backend) =>
        _viewers.Add(new FakePdfViewer(() => backend, () => backend.Settings));

    /// <summary>The settings of the viewer <see cref="Only"/> finds, or those waiting for one to render.</summary>
    internal FakeViewerSettings OnlySettings() => _viewers.Count == 0 ? Pending : Only().Settings;

    /// <summary>The only viewer on display, or the last one shown once none is.</summary>
    internal FakeViewerBackend Only()
    {
        var shown = _viewers.Select(viewer => viewer.Backend).Where(backend => !backend.IsDisposed).ToList();
        return shown switch
        {
            [var only] => only,
            [] when _viewers.Count > 0 => _viewers[^1].Backend,
            [] => throw new InvalidOperationException("No PDF viewer has rendered yet. Render the component first."),
            _ => throw new InvalidOperationException($"There are {shown.Count} PDF viewers on display, so the fake "
                + "can't tell which one to use. Call AddFakePdfViewers() instead, and pick one from All."),
        };
    }
}

/// <summary>Registers the fakes that stand in for <see cref="TbPdfViewer"/> in a test.</summary>
public static class FakePdfViewerServiceCollectionExtensions
{
    /// <summary>
    /// Makes the <see cref="TbPdfViewer"/> a test renders use a fake instead of the browser, and returns that fake.
    /// Register it before rendering, for example on a bUnit context's <c>Services</c>. A viewer opens a
    /// <see cref="PdfSource.FromStream"/> source as if the server's endpoint were set up.
    /// </summary>
    /// <remarks>
    /// The fake acts on the viewer on display each time it's used, so it can be taken before the component renders,
    /// and it follows a viewer that renders again. Settings such as <see cref="FakePdfViewer.PageText"/> made before
    /// any viewer renders are where each viewer starts; made afterward, they change only the viewer on display. Once
    /// that viewer has gone, the fake uses the last one shown, so a test can still check
    /// <see cref="FakePdfViewer.IsDisposed"/>. Its other members throw when no viewer has rendered yet, or when more
    /// than one is on display; for a page with several viewers, use <see cref="AddFakePdfViewers"/>.
    /// </remarks>
    public static FakePdfViewer AddFakePdfViewer(this IServiceCollection services)
    {
        var viewers = services.AddFakePdfViewers();
        return new(viewers.Only, viewers.OnlySettings);
    }

    /// <summary>
    /// Makes every <see cref="TbPdfViewer"/> rendered with these services use a fake instead of the browser, and
    /// returns the fakes. Use it for a page with several viewers, and register it before rendering, as with
    /// <see cref="AddFakePdfViewer"/>.
    /// </summary>
    public static FakePdfViewers AddFakePdfViewers(this IServiceCollection services)
    {
        var viewers = new FakePdfViewers();
        services.AddSingleton(viewers);
        services.TryAddSingleton<PdfStreamRegistry>();
        services.AddSingleton<IViewerBackendFactory>(new FakeViewerBackendFactory(viewers));
        return viewers;
    }
}

internal sealed class FakeViewerBackendFactory(FakePdfViewers viewers) : IViewerBackendFactory
{
    public async Task<IViewerBackend?> AttachAsync(ElementReference host, ViewerNotifications notifications,
        PdfViewerOptions options, ViewerSubscriptions subscriptions, CancellationToken cancellationToken)
    {
        var backend = new FakeViewerBackend(notifications, options, subscriptions, viewers.Pending.Copy());
        viewers.Add(backend);
        if (!backend.Settings.FullScreenAvailable)
        {
            await notifications.NotifyFullScreenUnavailable();
        }
        return backend;
    }
}
