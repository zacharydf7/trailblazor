namespace Trailblazor.PdfViewer;

// The icons of the toolbar and the find bar, drawn on a 24-unit grid as lines in the text color.
internal static class PdfViewerIcons
{
    private const string Lines = "fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" "
        + "stroke-linejoin=\"round\"";

    public static Icon PreviousPage { get; } = new($"<path {Lines} d=\"M15 5l-7 7 7 7\" />");

    public static Icon NextPage { get; } = new($"<path {Lines} d=\"M9 5l7 7-7 7\" />");

    public static Icon ZoomOut { get; } = new($"<path {Lines} d=\"M5 12h14\" />");

    public static Icon ZoomIn { get; } = new($"<path {Lines} d=\"M5 12h14M12 5v14\" />");

    public static Icon Rotate { get; } = new($"<path {Lines} d=\"M19 12a7 7 0 1 1-2.1-5M19 4v4h-4\" />");

    // Two pages side by side.
    public static Icon PageView { get; } = new($"<path {Lines} d=\"M4 5h6v14H4zM14 5h6v14h-6z\" />");

    // A moon.
    public static Icon DarkPages { get; } = new($"<path {Lines} d=\"M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z\" />");

    public static Icon Open { get; } = new($"<path {Lines} d=\"M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 "
        + "2H5a2 2 0 0 1-2-2z\" />");

    public static Icon Download { get; } = new($"<path {Lines} d=\"M12 4v11M7 10l5 5 5-5M5 20h14\" />");

    public static Icon SidePanel { get; } = new($"<path {Lines} d=\"M4 5h16v14H4zM9 5v14\" />");

    // A magnifying glass.
    public static Icon Search { get; } = new($"<path {Lines} d=\"M16 10.5a5.5 5.5 0 1 1-11 0 5.5 5.5 0 0 1 11 "
        + "0M15 15l5 5\" />");

    public static Icon PreviousMatch { get; } = new($"<path {Lines} d=\"M6 15l6-6 6 6\" />");

    public static Icon NextMatch { get; } = new($"<path {Lines} d=\"M6 9l6 6 6-6\" />");

    // A large and a small letter a.
    public static Icon MatchCase { get; } = new($"<path {Lines} d=\"M3 18 7.5 6 12 18M4.9 14h5.2M20 11v7M20 14.5a3 3 0 1 "
        + "1-6 0 3 3 0 0 1 6 0\" />");

    // A small a and b over a line with turned-up ends, which marks off one word.
    public static Icon WholeWord { get; } = new($"<path {Lines} d=\"M10 8v6M10 11a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0M14 "
        + "5v9M14 11.5a2.5 2.5 0 1 0 5 0 2.5 2.5 0 0 0-5 0M3 17v2.5h18V17\" />");

    // Three lines, each with a dot before it.
    public static Icon Results { get; } = new($"<path {Lines} d=\"M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 "
        + "18h.01\" />");

    public static Icon Close { get; } = new($"<path {Lines} d=\"M6 6l12 12M18 6 6 18\" />");

    // A box's four corners, which open outward, and inward to leave full screen.
    public static Icon FullScreen { get; } = new($"<path {Lines} d=\"M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5\" />");

    public static Icon LeaveFullScreen { get; } = new($"<path {Lines} d=\"M9 4v5H4M20 9h-5V4M15 20v-5h5M4 15h5v5\" />");

    // A letter i in a circle.
    public static Icon Properties { get; } = new($"<path {Lines} d=\"M20 12a8 8 0 1 1-16 0 8 8 0 0 1 16 0M12 11.5V16M12 "
        + "8h.01\" />");

    public static Icon Print { get; } = new($"<path {Lines} d=\"M7 9V4h10v5M7 17H5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2h14a2 2 "
        + "0 0 1 2 2v4a2 2 0 0 1-2 2h-2M7 14h10v6H7z\" />");
}
