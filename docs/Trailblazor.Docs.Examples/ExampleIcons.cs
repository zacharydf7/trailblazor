namespace Trailblazor.Docs.Examples;

// Simple shapes drawn for the examples, since the docs site loads the Material icon pack only on its icon pages.
public static class ExampleIcons
{
    public static Icon Plus { get; } = new("<path d=\"M11 5h2v6h6v2h-6v6h-2v-6H5v-2h6z\" />");

    public static Icon Gear { get; } = new("<path fill-rule=\"evenodd\" d=\""
        + "M10.5 2h3l.5 2.6 1.7.7 2.2-1.5 2.1 2.1-1.5 2.2.7 1.7 2.6.5v3l-2.6.5-.7 1.7 1.5 2.2-2.1 "
        + "2.1-2.2-1.5-1.7.7-.5 2.6h-3l-.5-2.6-1.7-.7-2.2 1.5-2.1-2.1 "
        + "1.5-2.2-.7-1.7-2.6-.5v-3l2.6-.5.7-1.7-1.5-2.2 2.1-2.1 2.2 1.5 1.7-.7zM12 8.5a3.5 3.5 0 1 0 "
        + "0 7 3.5 3.5 0 0 0 0-7z\" />");

    public static Icon More { get; } =
        new("<circle cx=\"12\" cy=\"5\" r=\"2\" /><circle cx=\"12\" cy=\"12\" r=\"2\" /><circle cx=\"12\" "
            + "cy=\"19\" r=\"2\" />");

    public static Icon Check { get; } = new("<path d=\"M9 16.2 4.8 12l-1.4 1.4L9 19 21 7l-1.4-1.4z\" />");

    public static Icon Close { get; } =
        new("<path d=\"M6.4 5 5 6.4 10.6 12 5 17.6 6.4 19l5.6-5.6 5.6 5.6 1.4-1.4-5.6-5.6L19 6.4 17.6 5 12 10.6z\" />");

    public static Icon Trash { get; } = new("<path d=\"M9 3h6l1 2h4v2H4V5h4zM6 9h12l-1 12H7z\" />");

    public static Icon Bell { get; } =
        new("<path d=\"M12 22a2 2 0 0 0 2-2h-4a2 2 0 0 0 2 2z"
            + "m6-6v-5a6 6 0 0 0-5-5.9V4h-2v1.1A6 6 0 0 0 6 11v5l-2 2v1h16v-1z\" />");

    public static Icon Search { get; } = new("<path d=\"M10 3a7 7 0 0 1 5.6 11.2l5.1 5.1-1.4 1.4-5.1-5.1A7 7 0 1 1 10 3zm0 2a5 5 0 1 0 0 10 5 5 0 0 0 0-10z\" />");

    public static Icon Filter { get; } = new("<path d=\"M3 5h18l-7 8v6l-4 2v-8z\" />");

    public static Icon Folder { get; } = new("<path d=\"M3 5h7l2 2h9v12H3z\" />");

    public static Icon Pencil { get; } = new("<path d=\"M4 17 15 6l3 3L7 20H4zM16 5l2-2 3 3-2 2z\" />");

    public static Icon Cart { get; } = new("<path d=\"M2 4h3l.8 3H21l-2 8H7.6L4 6H2zM9 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4z"
        + "m8 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4z\" />");

    public static Icon Truck { get; } = new("<path d=\"M2 6h12v9H2zm13 3h4l3 3v3h-7zM7 16a2 2 0 1 0 0 4 2 2 0 0 0 0-4z"
        + "m10 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4z\" />");

    public static Icon Card { get; } = new("<path fill-rule=\"evenodd\" d=\"M3 5h18v14H3zm2 6v6h14v-6z\" />");

    public static Icon Trail { get; } = new("<path d=\"M12 3 4 21h3l5-11 5 11h3z\" />");

    public static Icon Minus { get; } = new("<path d=\"M5 11h14v2H5z\" />");

    public static Icon ArrowUp { get; } = new("<path d=\"M11 20V7.8l-5.6 5.6L4 12l8-8 8 8-1.4 1.4L13 7.8V20z\" />");

    public static Icon ArrowDown { get; } = new("<path d=\"M11 4v12.2l-5.6-5.6L4 12l8 8 8-8-1.4-1.4-5.6 5.6V4z\" />");

    public static Icon ChevronDown { get; } = new("<path d=\"M7.4 8.6 12 13.2l4.6-4.6L18 10l-6 6-6-6z\" />");

    public static Icon ChevronUp { get; } = new("<path d=\"M7.4 15.4 12 10.8l4.6 4.6L18 14l-6-6-6 6z\" />");

    public static Icon Star { get; } =
        new("<path d=\"M12 17.3 18.2 21l-1.6-7L22 9.2l-7.2-.6L12 2 9.2 8.6 2 9.2 7.4 14l-1.6 7z\" />");
}
