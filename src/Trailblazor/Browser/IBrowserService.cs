using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>Reaches browser features from C#: the clipboard, file downloads and saves, the eyedropper, scrolling, and
/// the viewport's size. Register it with <c>AddTrailblazor()</c>. It talks to the browser, so call it once the page is
/// interactive, from an event handler or <c>OnAfterRenderAsync</c>, not while prerendering.</summary>
public interface IBrowserService
{
    /// <summary>Copies text to the clipboard. The browser allows it only on a secure page (HTTPS or localhost) and
    /// soon after the user acts, such as from a click handler.</summary>
    /// <returns>Whether the text was copied.</returns>
    Task<bool> CopyTextAsync(string text);

    /// <summary>Downloads the stream as a file, the way a download link does. The stream is read from its current
    /// position and left open.</summary>
    Task DownloadAsync(Stream content, string fileName, string? contentType = null);

    // Only a literal null third argument is ambiguous; callers without a content type omit it rather than pass null.
#pragma warning disable RS0027
    /// <summary>Lets the user choose where to save the stream, in browsers with the File System Access API, and
    /// downloads it in the others. Call it from a click handler, since the browser opens the save dialog only soon
    /// after the user acts. The stream is read from its current position and left open. With a content type and a
    /// file name with an extension, the dialog offers that kind of file with that extension, such as text/csv as
    /// .csv.</summary>
    /// <returns>False when the user cancels the save dialog, and true otherwise.</returns>
    Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null);

    /// <summary>Saves the stream as <see cref="SaveAsync(Stream, string, string?)"/> does, offering the kinds of file
    /// the options name in the save dialog.</summary>
    /// <returns>False when the user cancels the save dialog, and true otherwise.</returns>
    Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options);
#pragma warning restore RS0027

    /// <summary>Whether the browser has a folder dialog for <see cref="PickFolderAsync"/>, so an app can download the
    /// files one by one where it doesn't.</summary>
    Task<bool> CanPickFolderAsync();

    /// <summary>Lets the user choose a folder to save several files in, in browsers with the File System Access API.
    /// Call it from a click handler, since the browser opens the folder dialog only soon after the user acts. The
    /// browser asks the user to let the page change the folder.</summary>
    /// <returns>The folder, or null when the user cancels or the browser has no folder dialog. If the browser refuses
    /// to open the dialog, as it does long after the user acts, the call throws a <c>JSException</c>.</returns>
    Task<IBrowserFolder?> PickFolderAsync();

    /// <summary>Whether the browser has an eyedropper for <see cref="PickColorAsync"/>, so the button for it can be
    /// left out where it would do nothing.</summary>
    Task<bool> CanPickColorAsync();

    /// <summary>Lets the user pick a color from anywhere on the screen with the browser's eyedropper. Call it from a
    /// click handler, since the browser opens the eyedropper only soon after the user acts. While it's open, the
    /// scrims of open dialogs clear, so they don't darken what's picked.</summary>
    /// <returns>The color as <c>#rrggbb</c>, or null when the user cancels or the browser has no eyedropper.</returns>
    Task<string?> PickColorAsync();

    /// <summary>Scrolls the element's containers until the element is in view. A smooth scroll jumps instead when the
    /// user has asked for reduced motion.</summary>
    Task ScrollIntoViewAsync(ElementReference element, ScrollAlignment alignment = ScrollAlignment.Nearest,
        bool smooth = false);

    /// <summary>Scrolls the first element that matches a CSS selector, such as <c>"#trail-12"</c>, into view, for an
    /// element the app has no reference to, and returns whether one matched. Unlike
    /// <see cref="ScrollIntoViewAsync"/>, it lines the element up with the start by default. A smooth scroll jumps
    /// instead when the user has asked for reduced motion. A selector that isn't valid CSS throws, so write an id that
    /// may start with a digit as <c>[id="12"]</c>.</summary>
    /// <returns>Whether an element matched.</returns>
    Task<bool> ScrollToAsync(string selector, ScrollAlignment alignment = ScrollAlignment.Start, bool smooth = false);

    /// <summary>Scrolls a container, or the page when it's null, back to its top. A smooth scroll jumps instead when
    /// the user has asked for reduced motion.</summary>
    Task ScrollToTopAsync(ElementReference? container = null, bool smooth = false);

    /// <summary>Stops the page from scrolling, as an open modal dialog does, for an overlay the app builds itself. The
    /// page keeps its place, padded where the hidden scrollbar was. Dispose the result to let it scroll again; the page
    /// stays locked until every lock taken is disposed.</summary>
    Task<IAsyncDisposable> LockScrollAsync();

    /// <summary>The browser's time zone, such as America/New_York, to show a user dates in their own zone on Blazor
    /// Server, where the app's local zone is the server's. Cascade it around the components that show dates.
    /// </summary>
    /// <returns>The zone, or null when .NET doesn't know the browser's.</returns>
    Task<TimeZoneInfo?> GetTimeZoneAsync();

    /// <summary>The viewport's size now, and the breakpoint it falls in.</summary>
    Task<Viewport> GetViewportAsync();

    /// <summary>Calls <paramref name="onChange"/> with the viewport now, and again each time the user stops resizing
    /// it. Dispose the result to stop. What the callback throws is logged as an error and reaches no error
    /// boundary, since the callback belongs to no component.</summary>
    Task<IAsyncDisposable> ObserveViewportAsync(Func<Viewport, Task> onChange);

    /// <summary>Calls <paramref name="onChange"/> with the breakpoint now, and again each time the viewport crosses
    /// into another one. It is cheaper than <see cref="ObserveViewportAsync"/> when only the breakpoint matters.
    /// Dispose the result to stop. What the callback throws is handled as for <see cref="ObserveViewportAsync"/>.
    /// </summary>
    Task<IAsyncDisposable> ObserveBreakpointAsync(Func<Breakpoint, Task> onChange);

    /// <summary>Calls <paramref name="onChange"/> with whether a CSS media query, such as <c>"(hover: none)"</c> or
    /// <c>"(orientation: portrait)"</c>, matches now, and again each time that changes. A query the browser can't
    /// parse never matches. Dispose the result to stop. What the callback throws is handled as for
    /// <see cref="ObserveViewportAsync"/>.</summary>
    Task<IAsyncDisposable> ObserveMediaQueryAsync(string query, Func<bool, Task> onChange);
}
