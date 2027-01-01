using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Trailblazor.PdfViewer;

/// <summary>
/// The browser side of one viewer, as <see cref="TbPdfViewer"/> and its controller use it. The real one calls the
/// viewer's JavaScript. A test registers an <see cref="IViewerBackendFactory"/> to put a fake in its place.
/// </summary>
internal interface IViewerBackend : IAsyncDisposable
{
    Task ConfigureAsync(PdfViewerOptions options);

    Task SubscribeAsync(ViewerSubscriptions subscriptions);

    Task SetReadOnlyAsync(bool readOnly);
    Task SetLabelsAsync(ViewerLabelTexts labels);

    Task SetLayoutAsync(PdfLayout layout);

    Task SetSpreadAsync(PdfSpread spread);

    Task SetPageColorsAsync(PdfPageColors colors);

    /// <summary>Sets how regions are drawn where their own style leaves something out, or null for the defaults.</summary>
    Task SetRegionStyleAsync(PdfRegionStyle? style);

    /// <summary>An element outside the viewer where the keys that move regions also work, or null for none.</summary>
    Task SetKeyboardScopeAsync(ElementReference? scope);

    Task OpenAsync(PdfSource source, int initialPage);

    Task CloseAsync();

    Task ApplyRegionsAsync(RegionBatch batch);

    /// <summary>
    /// Selects one region, or none when given null or an ID with no region, and returns whether it selected what was
    /// asked, with the sequence of the selection now current.
    /// </summary>
    Task<SelectionApplied> SelectRegionIfPresentAsync(string? id);

    Task GoToPageAsync(int page, CancellationToken cancellationToken);

    /// <summary>Goes to the next page, or the one before.</summary>
    Task TurnPageAsync(bool forward, CancellationToken cancellationToken);

    Task SetZoomAsync(double scale);

    Task SetZoomAsync(PdfZoomMode mode);

    Task ZoomByAsync(double factor);

    Task SetRotationAsync(int degrees);

    Task RotateByAsync(int degrees);

    Task SetPageRotationAsync(int page, int? degrees);

    Task ScrollRegionIntoViewAsync(string id, CancellationToken cancellationToken);

    Task AnnounceAsync(string message);

    Task<PageInfo> GetPageInfoAsync(int page, CancellationToken cancellationToken);
    Task<IReadOnlyList<PdfOutlineItem>> GetOutlineAsync(CancellationToken cancellationToken);
    Task<PdfDocumentProperties> GetPropertiesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PdfAttachment>> GetAttachmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PdfLayer>> GetLayersAsync(CancellationToken cancellationToken);
    Task SetLayersVisibleAsync(IReadOnlyList<string> ids, bool visible);
    Task ResetLayersAsync();
    Task DownloadAttachmentAsync(string id);
    Task CopyAttachmentToAsync(string id, Stream destination, long maximumSize, CancellationToken cancellationToken);

    /// <summary>An image of a page, in the document's own colors, or in those the pages show in now.</summary>
    Task<string> GetThumbnailUrlAsync(int page, int width, bool asShown, CancellationToken cancellationToken);

    Task SetToolAsync(PdfTool tool, PdfDrawDefaults? drawDefaults);

    Task DownloadAsync(string? fileName);
    Task PrintAsync(CancellationToken cancellationToken);
    Task SetFullScreenAsync(bool on);
    Task<bool> StartKeyboardDrawAsync();
    Task SubmitPasswordAsync(string password);
    Task CancelPasswordAsync();
    Task ChooseFileAsync(ElementReference input);
    Task CopyDocumentToAsync(Stream destination, long maximumSize, CancellationToken cancellationToken);

    Task MoveRegionByAsync(string id, double deltaX, double deltaY);

    Task CommitDraftAsync(string id);

    Task DiscardDraftAsync(string id);

    Task SelectRegionsAsync(IEnumerable<string> ids);

    Task<IReadOnlyList<string>> GetSelectedRegionIdsAsync(CancellationToken cancellationToken);

    Task<PdfSearchResult> SearchAsync(string query, PdfSearchOptions? options, CancellationToken cancellationToken);

    Task<PdfSearchResult> NextMatchAsync(CancellationToken cancellationToken);

    Task<PdfSearchResult> PreviousMatchAsync(CancellationToken cancellationToken);

    Task<PdfSearchResult> GoToMatchAsync(int index, CancellationToken cancellationToken);

    Task<IReadOnlyList<PdfSearchMatch>> GetSearchMatchesAsync(int start, int count,
        CancellationToken cancellationToken);

    Task ClearSearchAsync();
}

/// <summary>Attaches a backend to a viewer once it has rendered.</summary>
internal interface IViewerBackendFactory
{
    /// <summary>
    /// Returns null if <paramref name="cancellationToken"/> is canceled while attaching, having released whatever it
    /// had set up. Canceled while it waits to try the viewer's script again, it throws instead.
    /// </summary>
    Task<IViewerBackend?> AttachAsync(ElementReference host, ViewerNotifications notifications,
        PdfViewerOptions options, ViewerSubscriptions subscriptions, CancellationToken cancellationToken);
}

/// <summary>Attaches to the viewer's JavaScript module, which the browser imports once per viewer.</summary>
internal sealed class JsViewerBackendFactory(IJSRuntime js, TimeProvider? time = null, ILogger? logger = null)
    : IViewerBackendFactory
{
    private const string ModulePath = "./_content/Trailblazor.PdfViewer/tb-pdf-viewer.js";

    public async Task<IViewerBackend?> AttachAsync(ElementReference host, ViewerNotifications notifications,
        PdfViewerOptions options, ViewerSubscriptions subscriptions, CancellationToken cancellationToken)
    {
        var module = await ImportAsync(cancellationToken);
        var reference = DotNetObjectReference.Create(notifications);
        if (cancellationToken.IsCancellationRequested)
        {
            await JsViewerBackend.ReleaseAsync(module, reference);
            return null;
        }
        IJSObjectReference bridge;
        try
        {
            bridge = await module.InvokeAsync<IJSObjectReference>("attach", host, reference, options, subscriptions);
        }
        catch
        {
            await JsViewerBackend.ReleaseAsync(module, reference);
            throw;
        }
        var backend = new JsViewerBackend(module, bridge, reference);
        if (cancellationToken.IsCancellationRequested)
        {
            await backend.DisposeAsync();
            return null;
        }
        return backend;
    }

    // A script that can't be loaded would otherwise end the circuit, so it's tried again until it arrives, each time at
    // another address, as Trailblazor's JsModuleLoader does and explains.
    private async Task<IJSObjectReference> ImportAsync(CancellationToken cancellationToken)
    {
        for (var (tries, seconds) = (0, 1); ; (tries, seconds) = (tries + 1, Math.Min(seconds * 2, 60)))
        {
            try
            {
                return await js.InvokeAsync<IJSObjectReference>("import",
                    tries == 0 ? ModulePath : $"{ModulePath}?retry={tries}");
            }
            // A call to the browser that gets no answer within its time limit is canceled.
            catch (Exception exception) when (exception is JSException or OperationCanceledException)
            {
                if (tries == 0 && !cancellationToken.IsCancellationRequested)
                {
                    logger?.ScriptNotLoaded(exception, ModulePath);
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(seconds), time ?? TimeProvider.System, cancellationToken);
        }
    }
}

/// <summary>Sends each call to the viewer's bridge in the browser.</summary>
internal sealed class JsViewerBackend(IJSObjectReference module, IJSObjectReference bridge,
    DotNetObjectReference<ViewerNotifications> notifications) : IViewerBackend
{
    private const long MaximumAnswerSize = 64L * 1024 * 1024;

    public Task ConfigureAsync(PdfViewerOptions options) => SendAsync("configure", options);

    public Task SubscribeAsync(ViewerSubscriptions subscriptions) => SendAsync("subscribe", subscriptions);

    public Task SetReadOnlyAsync(bool readOnly) => SendAsync("setReadOnly", readOnly);
    public Task SetLabelsAsync(ViewerLabelTexts labels) => SendAsync("setLabels", labels);

    public Task SetLayoutAsync(PdfLayout layout) => SendAsync("setLayout", layout);

    public Task SetSpreadAsync(PdfSpread spread) => SendAsync("setSpread", spread);

    public Task SetPageColorsAsync(PdfPageColors colors) => SendAsync("setPageColors", colors);

    public Task SetRegionStyleAsync(PdfRegionStyle? style) => SendAsync("setRegionStyle", style);

    public Task SetKeyboardScopeAsync(ElementReference? scope) => SendAsync("setKeyboardScope", scope);

    public Task OpenAsync(PdfSource source, int initialPage) => SendAsync("open", source.ToInterop(), initialPage);

    public Task CloseAsync() => SendAsync("close");

    public Task ApplyRegionsAsync(RegionBatch batch) => SendAsync("applyRegions", batch);

    public Task<SelectionApplied> SelectRegionIfPresentAsync(string? id) =>
        Answered(bridge.InvokeAsync<SelectionApplied?>("selectRegionIfPresent", id));

    public Task GoToPageAsync(int page, CancellationToken cancellationToken) =>
        bridge.InvokeVoidAsync("goToPage", cancellationToken, page).AsTask();

    public Task TurnPageAsync(bool forward, CancellationToken cancellationToken) =>
        bridge.InvokeVoidAsync("turnPage", cancellationToken, forward).AsTask();

    public Task SetZoomAsync(double scale) => SendAsync("setZoom", scale);

    public Task SetZoomAsync(PdfZoomMode mode) => SendAsync("setZoom", mode);
    public Task DownloadAsync(string? fileName) => SendAsync("download", fileName);

    // Passing a token turns off the default interop timeout, since a print dialog can stay open for minutes.
    public Task PrintAsync(CancellationToken cancellationToken) =>
        bridge.InvokeVoidAsync("print", cancellationToken).AsTask();

    public Task SetFullScreenAsync(bool on) => SendAsync("setFullScreen", on);

    public Task<bool> StartKeyboardDrawAsync() => bridge.InvokeAsync<bool>("startKeyboardDraw").AsTask();

    public Task SubmitPasswordAsync(string password) => SendAsync("submitPassword", password);

    public Task CancelPasswordAsync() => SendAsync("cancelPassword");
    public Task ChooseFileAsync(ElementReference input) => SendAsync("chooseFile", input);

    public Task ZoomByAsync(double factor) => SendAsync("zoomBy", factor);

    public Task SetRotationAsync(int degrees) => SendAsync("setRotation", degrees);

    public Task RotateByAsync(int degrees) => SendAsync("rotateBy", degrees);

    public Task SetPageRotationAsync(int page, int? degrees) => SendAsync("setPageRotation", page, degrees);

    public Task ScrollRegionIntoViewAsync(string id, CancellationToken cancellationToken) =>
        bridge.InvokeVoidAsync("scrollRegionIntoView", cancellationToken, id).AsTask();

    public Task AnnounceAsync(string message) => SendAsync("announce", message);

    public Task<PageInfo> GetPageInfoAsync(int page, CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<PageInfo?>("getPageInfo", cancellationToken, page));

    public Task<IReadOnlyList<PdfOutlineItem>> GetOutlineAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PdfOutlineItem>>("getOutline", cancellationToken);

    public Task<PdfDocumentProperties> GetPropertiesAsync(CancellationToken cancellationToken) =>
        ReadAsync<PdfDocumentProperties>("getProperties", cancellationToken);

    public Task<IReadOnlyList<PdfAttachment>> GetAttachmentsAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PdfAttachment>>("getAttachments", cancellationToken);

    public Task<IReadOnlyList<PdfLayer>> GetLayersAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PdfLayer>>("getLayers", cancellationToken);

    // These wait for the page to be drawn again, which can outlast the default interop timeout, so they turn it off.
    public Task SetLayersVisibleAsync(IReadOnlyList<string> ids, bool visible) =>
        bridge.InvokeVoidAsync("setLayersVisible", CancellationToken.None, ids, visible).AsTask();

    public Task ResetLayersAsync() => bridge.InvokeVoidAsync("resetLayers", CancellationToken.None).AsTask();

    public Task DownloadAttachmentAsync(string id) => SendAsync("downloadAttachment", id);

    public Task CopyAttachmentToAsync(string id, Stream destination, long maximumSize,
        CancellationToken cancellationToken) =>
        CopyAsync("getAttachmentData", destination, maximumSize, cancellationToken, id);

    public Task<string> GetThumbnailUrlAsync(int page, int width, bool asShown, CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<string?>("thumbnail", cancellationToken, page, width, asShown));

    public Task SetToolAsync(PdfTool tool, PdfDrawDefaults? drawDefaults) =>
        SendAsync("setTool", tool, drawDefaults);

    public Task CopyDocumentToAsync(Stream destination, long maximumSize, CancellationToken cancellationToken) =>
        CopyAsync("getDocumentData", destination, maximumSize, cancellationToken);

    public Task MoveRegionByAsync(string id, double deltaX, double deltaY) =>
        SendAsync("moveRegionBy", id, deltaX, deltaY);

    public Task CommitDraftAsync(string id) => SendAsync("commitDraft", id);

    public Task DiscardDraftAsync(string id) => SendAsync("discardDraft", id);

    public Task SelectRegionsAsync(IEnumerable<string> ids) => SendAsync("selectRegions", ids);

    public Task<IReadOnlyList<string>> GetSelectedRegionIdsAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<string>>("getSelectedRegionIds", cancellationToken);

    public Task<PdfSearchResult> SearchAsync(string query, PdfSearchOptions? options,
        CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<PdfSearchResult?>("search", cancellationToken, query, options));

    public Task<PdfSearchResult> NextMatchAsync(CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<PdfSearchResult?>("nextMatch", cancellationToken, []));

    public Task<PdfSearchResult> PreviousMatchAsync(CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<PdfSearchResult?>("previousMatch", cancellationToken, []));

    public Task<PdfSearchResult> GoToMatchAsync(int index, CancellationToken cancellationToken) =>
        Answered(bridge.InvokeAsync<PdfSearchResult?>("goToMatch", cancellationToken, index));

    public Task<IReadOnlyList<PdfSearchMatch>> GetSearchMatchesAsync(int start, int count,
        CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PdfSearchMatch>>("getSearchMatches", cancellationToken, start, count);

    public Task ClearSearchAsync() => SendAsync("clearSearch");

    private async Task CopyAsync(string method, Stream destination, long maximumSize,
        CancellationToken cancellationToken, params object?[] arguments)
    {
        await using var data =
            await Answered(bridge.InvokeAsync<IJSStreamReference?>(method, cancellationToken, arguments));
        // Over a circuit, a stream with nothing in it never ends.
        if (data.Length > 0)
        {
            await using var source = await data.OpenReadStreamAsync(maximumSize, cancellationToken);
            await source.CopyToAsync(destination, cancellationToken);
        }
    }

    /// <summary>
    /// Reads an answer the script gives as a stream of JSON. Use it for an answer whose size depends on the document,
    /// since an ordinary one over the hub's message size limit closes the circuit.
    /// </summary>
    private async Task<T> ReadAsync<T>(string method, CancellationToken cancellationToken,
        params object?[] arguments)
    {
        using var json = new MemoryStream();
        try
        {
            await CopyAsync(method, json, MaximumAnswerSize, cancellationToken, arguments);
            json.Position = 0;
            return (await JsonSerializer.DeserializeAsync<T>(json, JsonSerializerOptions.Web, cancellationToken))!;
        }
        // As for an ordinary answer that can't be read, such as an outline nested too deep.
        catch (Exception exception) when (exception is JsonException or ArgumentOutOfRangeException)
        {
            throw new JSException($"The answer to {method} can't be read.", exception);
        }
    }

    // The script always answers these calls; bUnit's loose JavaScript interop answers null.
    private static async Task<T> Answered<T>(ValueTask<T?> call) where T : class => await call
        ?? throw new InvalidOperationException("The PDF viewer's script returned nothing, which is what JavaScript "
            + "interop does when a test hasn't set it up. In a bUnit test, call Services.AddFakePdfViewer() before "
            + "rendering the viewer.");

    /// <summary>
    /// The custom element destroys the document itself when it leaves the page, which also works if the circuit is
    /// already gone. This only disconnects the .NET side.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await bridge.InvokeVoidAsync("dispose");
            await bridge.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the browser side cleans up after itself.
        }
        await ReleaseAsync(module, notifications);
    }

    /// <summary>Releases what attaching set up, whether or not it finished.</summary>
    internal static async Task ReleaseAsync(IJSObjectReference module,
        DotNetObjectReference<ViewerNotifications> notifications)
    {
        try
        {
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the browser side cleans up after itself.
        }
        notifications.Dispose();
    }

    private Task SendAsync(string method, params object?[] arguments) =>
        bridge.InvokeVoidAsync(method, arguments).AsTask();
}
