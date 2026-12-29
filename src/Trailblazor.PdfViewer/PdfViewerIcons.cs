namespace Trailblazor.PdfViewer;

// The toolbar's icons, drawn on a 24-unit grid as lines in the text color.
internal static class PdfViewerIcons
{
    private const string Lines = "fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" "
        + "stroke-linejoin=\"round\"";

    public static Icon PreviousPage { get; } = new($"<path {Lines} d=\"M15 5l-7 7 7 7\" />");

    public static Icon NextPage { get; } = new($"<path {Lines} d=\"M9 5l7 7-7 7\" />");

    public static Icon ZoomOut { get; } = new($"<path {Lines} d=\"M5 12h14\" />");

    public static Icon ZoomIn { get; } = new($"<path {Lines} d=\"M5 12h14M12 5v14\" />");

    public static Icon Rotate { get; } = new($"<path {Lines} d=\"M19 12a7 7 0 1 1-2.1-5M19 4v4h-4\" />");

    // A moon.
    public static Icon DarkPages { get; } = new($"<path {Lines} d=\"M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z\" />");

    public static Icon Open { get; } = new($"<path {Lines} d=\"M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 "
        + "2H5a2 2 0 0 1-2-2z\" />");

    public static Icon Download { get; } = new($"<path {Lines} d=\"M12 4v11M7 10l5 5 5-5M5 20h14\" />");

    public static Icon SidePanel { get; } = new($"<path {Lines} d=\"M4 5h16v14H4zM9 5v14\" />");

    public static Icon Print { get; } = new($"<path {Lines} d=\"M7 9V4h10v5M7 17H5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2h14a2 2 "
        + "0 0 1 2 2v4a2 2 0 0 1-2 2h-2M7 14h10v6H7z\" />");
}
