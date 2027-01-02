using Microsoft.JSInterop;

namespace Trailblazor.PdfViewer;

/// <summary>
/// Receives the browser's notifications for one viewer. They arrive here rather than on <see cref="TbPdfViewer"/>, so
/// its public surface carries no methods meant only for JavaScript. What the app's handlers throw goes to the viewer's
/// renderer, as an event handler's failure does, rather than back to the script.
/// </summary>
internal sealed class ViewerNotifications(TbPdfViewer viewer, Func<Exception, Task> onException)
{
    [JSInvokable]
    public Task NotifyDocumentLoaded(DocumentLoadedNotification notification) =>
        Run(() => viewer.HandleDocumentLoadedAsync(notification));

    [JSInvokable]
    public Task NotifyPageChanged(PageChangedArgs args) => Run(() => viewer.HandlePageChangedAsync(args));

    [JSInvokable]
    public Task NotifyError(PdfError error) => Run(() => viewer.HandleErrorAsync(error));

    [JSInvokable]
    public Task NotifyChanges(ChangesNotification notification) => Run(() => viewer.HandleChangesAsync(notification));

    /// <summary>The browser keeps the drawn region as a draft until this completes.</summary>
    [JSInvokable]
    public Task NotifyRegionDrawn(RegionDrawnNotification notification) =>
        Run(() => viewer.HandleRegionDrawnAsync(notification));

    [JSInvokable]
    public Task NotifyDeleteRequested(DeleteRequestedArgs args) => Run(() => viewer.HandleDeleteRequestedAsync(args));

    [JSInvokable]
    public Task NotifySearchChanged(PdfSearchResult result) => Run(() => viewer.HandleSearchChangedAsync(result));

    [JSInvokable]
    public Task NotifyWheelZoom() => Run(() =>
    {
        viewer.HandleWheelZoom();
        return Task.CompletedTask;
    });

    [JSInvokable]
    public Task NotifyZoomChanged(ZoomChangedArgs args) => Run(() => viewer.HandleZoomChangedAsync(args));

    [JSInvokable]
    public Task NotifyPageColorsChanged(PageColorsChangedNotification notification) =>
        Run(() => viewer.HandlePageColorsChangedAsync(notification.Dark));

    [JSInvokable]
    public Task NotifyPixelRatioChanged() => Run(() =>
    {
        viewer.HandlePixelRatioChanged();
        return Task.CompletedTask;
    });

    [JSInvokable]
    public Task NotifyLayersChanged() => Run(() => viewer.HandleLayersChangedAsync());

    /// <summary>A part of the document that wouldn't load has loaded after all.</summary>
    [JSInvokable]
    public Task NotifyRecovered() => Run(() =>
    {
        viewer.HandleRecovered();
        return Task.CompletedTask;
    });

    [JSInvokable]
    public Task NotifyFullScreenChanged(FullScreenChangedNotification notification) =>
        Run(() => viewer.HandleFullScreenChangedAsync(notification.On));

    [JSInvokable]
    public Task NotifyFullScreenUnavailable() => Run(() =>
    {
        viewer.HandleFullScreenUnavailable();
        return Task.CompletedTask;
    });

    [JSInvokable]
    public Task NotifyPasswordRequired(PasswordRequiredArgs args) =>
        Run(() => viewer.HandlePasswordRequiredAsync(args));

    // A canceled call ends quietly, as a canceled event handler does, and so does one cut short by a circuit that is
    // gone. The script still gets its answer.
    private async Task Run(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception exception)
        {
            if (exception is not (OperationCanceledException or JSDisconnectedException))
            {
                await onException(exception);
            }
        }
    }

    /// <summary>
    /// Runs work on the viewer's renderer, where notifications from the browser arrive. A backend in .NET, such as a
    /// test's fake, sends its notifications through this instead of interop, and what the app's handlers throw goes
    /// back to it, so a test sees the failure at the call that caused it.
    /// </summary>
    internal Task DispatchAsync(Func<ViewerNotifications, Task> work) =>
        viewer.DispatchAsync(() => work(new ViewerNotifications(viewer, Task.FromException)));
}

/// <summary>
/// What changed in the browser in one task: the regions the user changed, and the selection as it now stands. Either
/// part is null when it didn't change or .NET hasn't subscribed to it. <paramref name="Sequence"/> is that of the
/// latest change reported.
/// </summary>
internal sealed record ChangesNotification(long Sequence, RegionChanges? Regions, SelectionState? Selection);

internal sealed record RegionChanges(IReadOnlyList<PdfRegion> Added, IReadOnlyList<RegionUpdate> Updated,
    IReadOnlyList<PdfRegion> Removed);

internal sealed record SelectionState(ChangeOrigin Origin, string? PrimaryId, int Count);

/// <summary>The user finished drawing <paramref name="Region"/>, which the browser holds as a draft.</summary>
internal sealed record RegionDrawnNotification(PdfRegion Region);

/// <summary>The colors pages are drawn in changed. <paramref name="Dark"/> is whether they're dark now.</summary>
internal sealed record PageColorsChangedNotification(bool Dark);

/// <summary>The viewer filled the screen or came back, which the user can also do with Escape.</summary>
internal sealed record FullScreenChangedNotification(bool On);

/// <summary>
/// Regions to add or replace and IDs to remove, applied as one change. <paramref name="BasedOn"/> is the sequence of
/// the latest change .NET had heard of, so the browser can leave alone anything the user changed after that.
/// </summary>
internal sealed record RegionBatch(IReadOnlyList<PdfRegion> Upsert, IReadOnlyList<string> Remove, long BasedOn);

/// <summary>
/// Whether the browser selected what it was asked to, and the sequence of the selection now current there.
/// </summary>
internal sealed record SelectionApplied(bool Present, long Sequence);

/// <summary>
/// The document opened. <paramref name="Page"/> is the page the viewer shows first. <paramref name="LoadedWholeSize"/>
/// is the size in bytes of a document from a URL that the browser loaded whole, though it's large enough for range
/// requests, because the server didn't offer them; it's null otherwise.
/// </summary>
internal sealed record DocumentLoadedNotification(int PageCount, int Page, long? LoadedWholeSize = null);

/// <summary>
/// Which notifications .NET has handlers for. Each one sent costs a message over the circuit. With
/// <paramref name="Drawn"/> the browser also keeps each drawn region as a draft until its handler has finished, and
/// with <paramref name="DeleteRequested"/> it leaves a region the user asks to delete where it is.
/// </summary>
internal readonly record struct ViewerSubscriptions(bool Regions, bool Selection, bool Drawn, bool DeleteRequested,
    bool WheelZoom, bool Password);
