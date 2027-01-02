using Microsoft.Extensions.Logging;

namespace Trailblazor.PdfViewer;

// Every message the viewer logs. Its IDs count down from the top of Trailblazor's range, 47000 to 49999, so the core
// library's blocks, which count up, never reach them.
internal static partial class PdfViewerLog
{
    [LoggerMessage(49900, LogLevel.Warning, "TbPdfViewer loaded all {Size} bytes of {Url} before showing it, because "
        + "the server didn't offer range requests. A large document opens faster when its response has "
        + "Accept-Ranges: bytes and a Content-Length, and no Content-Encoding. From another origin, the response also "
        + "has to list those headers in Access-Control-Expose-Headers.")]
    public static partial void UrlLoadedWhole(this ILogger logger, string url, long size);

    [LoggerMessage(49901, LogLevel.Warning, "TbPdfViewer loaded all {Size} bytes of a stream source before showing "
        + "it, because the stream can't seek. Return a stream that can, such as a FileStream, from the function given "
        + "to PdfSource.FromStream, so the browser fetches only the parts it needs.")]
    public static partial void StreamLoadedWhole(this ILogger logger, long size);

    [LoggerMessage(49902, LogLevel.Warning, "The browser couldn't load {Script}, so TbPdfViewer can't open a "
        + "document yet. It tries again until the script loads.")]
    public static partial void ScriptNotLoaded(this ILogger logger, Exception exception, string script);

    [LoggerMessage(49903, LogLevel.Warning, "TbPdfViewer couldn't open {Source}: {Code}. OnError has the details.")]
    public static partial void DocumentNotOpened(this ILogger logger, string source, string code);
}
