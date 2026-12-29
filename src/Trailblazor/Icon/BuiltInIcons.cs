namespace Trailblazor;

// Icons the components draw themselves, so they work without an icon pack.
internal static class BuiltInIcons
{
    public static Icon Close { get; } =
        new("<path d=\"M6.4 5 5 6.4 10.6 12 5 17.6 6.4 19l5.6-5.6 5.6 5.6 1.4-1.4-5.6-5.6L19 6.4 17.6 5 12 10.6z\" />");

    public static Icon Sun { get; } = new("<circle cx=\"12\" cy=\"12\" r=\"4\" />"
        + "<path d=\"M11 1h2v3h-2zm0 19h2v3h-2zM1 11h3v2H1zm19 0h3v2h-3zM4.2 5.6l1.4-1.4 2.1 2.1-1.4 1.4z"
        + "m12.1 12.1 1.4-1.4 2.1 2.1-1.4 1.4zM4.2 18.4l2.1-2.1 1.4 1.4-2.1 2.1z"
        + "m12.1-12.1 2.1-2.1 1.4 1.4-2.1 2.1z\" />");

    public static Icon Moon { get; } = new("<path d=\"M20.5 14.6A8.5 8.5 0 0 1 9.4 3.5 9 9 0 1 0 20.5 14.6z\" />");

    public static Icon Monitor { get; } = new("<path d=\"M2 4h20v13h-9v2h3v2H8v-2h3v-2H2zm2 2v9h16V6z\" />");

    public static Icon Person { get; } =
        new("<path d=\"M12 12a4.5 4.5 0 1 0 0-9 4.5 4.5 0 0 0 0 9zm0 2c-4.4 0-8 2.2-8 5v2h16v-2c0-2.8-3.6-5-8-5z\" />");

    public static Icon Calendar { get; } =
        new("<path d=\"M7 2h2v2h6V2h2v2h3v18H4V4h3zM6 10v10h12V10zm0-2h12V6H6zm2 4h3v3H8z\" />");

    public static Icon Clock { get; } = new("<path d=\"M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 2a8 8 0 1 1 0 16 "
        + "8 8 0 0 1 0-16zm-1 3v6.6l4.8 2.9 1-1.7-3.8-2.3V7z\" />");

    public static Icon Palette { get; } = new("<path d=\"M12 3a9 9 0 1 0 0 18 2 2 0 0 0 1.5-3.3 2 2 0 0 1 "
        + "1.5-3.3h2.2A4.8 4.8 0 0 0 22 9.6C21.4 5.8 17.2 3 12 3zM7 12.5a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3zm3-4a1.5 "
        + "1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3zm4.5 0a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3zm3 4a1.5 1.5 0 1 1 0-3 1.5 1.5 0 "
        + "0 1 0 3z\" />");

    public static Icon Eyedropper { get; } = new("<path d=\"M19.6 4.4a2.2 2.2 0 0 0-3.1 0l-2.4 2.4-1.4-1.4-1.4 "
        + "1.4 1.4 1.4L5 15.9V19h3.1l7.6-7.7 1.4 1.4 1.4-1.4-1.4-1.4 2.5-2.4a2.2 2.2 0 0 0 0-3.1zM7.3 17H7v-.3l7.3-7.3"
        + ".3.3z\" />");

    public static Icon Upload { get; } =
        new("<path d=\"M11 16V7.8l-3.6 3.6L6 10l6-6 6 6-1.4 1.4L13 7.8V16zm-6 4v-5h2v3h10v-3h2v5z\" />");

    public static Icon ChevronDown { get; } = new("<path d=\"M7.4 8.6 12 13.2l4.6-4.6L18 10l-6 6-6-6z\" />");

    public static Icon ChevronUp { get; } = new("<path d=\"M7.4 15.4 12 10.8l4.6 4.6L18 14l-6-6-6 6z\" />");

    public static Icon ArrowUp { get; } = new("<path d=\"M11 20V7.8l-5.6 5.6L4 12l8-8 8 8-1.4 1.4L13 7.8V20z\" />");

    public static Icon Microphone { get; } = new("<path d=\"M12 14a3 3 0 0 0 3-3V5a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3zm5-3a5 "
        + "5 0 0 1-10 0H5a7 7 0 0 0 6 6.92V21h2v-3.08A7 7 0 0 0 19 11z\" />");

    public static Icon Paste { get; } = new("<path d=\"M9 2h6v2h3a1 1 0 0 1 1 1v15a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V5a1 1 0 0 "
        + "1 1-1h3zm0 4H7v13h10V6h-2v2H9zm2-2v2h2V4z\" />");

    public static Icon Filter { get; } = new("<path d=\"M3 4h18v2l-7 7v7l-4-2v-5L3 6z\" />");

    public static Icon ArrowDown { get; } = new("<path d=\"M13 4v12.2l5.6-5.6L20 12l-8 8-8-8 1.4-1.4 5.6 5.6V4z\" />");

    public static Icon Pause { get; } = new("<path d=\"M6 5h4v14H6zm8 0h4v14h-4z\" />");

    public static Icon Play { get; } = new("<path d=\"M8 5v14l11-7z\" />");

    // Points right; flip it in right-to-left text.
    public static Icon ChevronEnd { get; } = new("<path d=\"M8.6 16.6 13.2 12 8.6 7.4 10 6l6 6-6 6z\" />");

    // Points left; flip it in right-to-left text.
    public static Icon ChevronStart { get; } = new("<path d=\"M15.4 7.4 10.8 12l4.6 4.6L14 18l-6-6 6-6z\" />");

    // A chevron against a bar, pointing left and right; flip them in right-to-left text.
    public static Icon PageFirst { get; } = new("<path d=\"M18.4 16.6 13.8 12l4.6-4.6L17 6l-6 6 6 6zM6 6h2v12H6z\" />");

    public static Icon PageLast { get; } = new("<path d=\"M5.6 7.4 10.2 12l-4.6 4.6L7 18l6-6-6-6zM16 6h2v12h-2z\" />");

    public static Icon Eye { get; } = new("<path fill-rule=\"evenodd\" d=\"M12 5C6.5 5 2.7 8.6 1 12c1.7 3.4 5.5 7 "
        + "11 7s9.3-3.6 11-7c-1.7-3.4-5.5-7-11-7zm0 2c4.2 0 7.3 2.6 8.8 5-1.5 2.4-4.6 5-8.8 5s-7.3-2.6-8.8-5C4.7 9.6 "
        + "7.8 7 12 7zm0 1.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7z\" />");

    // The eye, struck through.
    public static Icon EyeOff { get; } = new(Eye.Svg + "<path d=\"M3.4 2 2 3.4 20.6 22l1.4-1.4z\" />");

    public static Icon Minus { get; } = new("<path d=\"M5 11h14v2H5z\" />");

    // Two columns of dots, the usual sign that a row can be dragged.
    public static Icon DragHandle { get; } = new("<circle cx=\"9\" cy=\"6\" r=\"1.75\" /><circle cx=\"15\" cy=\"6\" "
        + "r=\"1.75\" /><circle cx=\"9\" cy=\"12\" r=\"1.75\" /><circle cx=\"15\" cy=\"12\" r=\"1.75\" />"
        + "<circle cx=\"9\" cy=\"18\" r=\"1.75\" /><circle cx=\"15\" cy=\"18\" r=\"1.75\" />");

    public static Icon Check { get; } = new("<path d=\"M9 16.2 4.8 12l-1.4 1.4L9 19 21 7l-1.4-1.4z\" />");

    // A sheet over another, the second one's corner showing behind it.
    public static Icon Copy { get; } =
        new("<path d=\"M8 2h12v14h-2V4H8zM4 6h12v16H4zm2 2v12h8V8z\" />");

    public static Icon Info { get; } = new("<path d=\"M11 7h2v2h-2zm0 4h2v6h-2zm1-9a10 10 0 1 0 0 20 10 10 0 0 0 0-20z"
        + "m0 18a8 8 0 1 1 0-16 8 8 0 0 1 0 16z\" />");

    public static Icon Success { get; } = new("<path d=\"M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 18a8 8 0 1 1 "
        + "0-16 8 8 0 0 1 0 16zm-1.5-6.4-2.4-2.4-1.4 1.4 3.8 3.8 6.8-6.8-1.4-1.4z\" />");

    public static Icon Warning { get; } =
        new("<path d=\"M12 2 1 21h22zm0 4.2 7.5 12.8h-15zM11 10h2v5h-2zm0 6h2v2h-2z\" />");

    public static Icon Error { get; } = new("<path d=\"M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 18a8 8 0 1 1 0-16 "
        + "8 8 0 0 1 0 16zM11 7h2v6h-2zm0 8h2v2h-2z\" />");

    public static Icon Lock { get; } =
        new("<path d=\"M7 10V7a5 5 0 0 1 10 0v3h2v12H5V10zm2 0h6V7a3 3 0 0 0-6 0zm-2 2v8h10v-8zm4 2h2v4h-2z\" />");

    public static Icon Search { get; } = new("<path d=\"M10 3a7 7 0 1 0 4.2 12.6l5.1 5.1 1.4-1.4-5.1-5.1A7 7 0 0 0 "
        + "10 3zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10z\" />");

    public static Icon Maximize { get; } = new("<path d=\"M4 4h16v16H4zm2 2v12h12V6z\" />");

    public static Icon NewWindow { get; } =
        new("<path d=\"M4 5h8v2H6v11h11v-6h2v8H4zm10-1h6v6h-2V7.4l-6.3 6.3-1.4-1.4L16.6 6H14z\" />");

    public static Icon Restore { get; } = new("<path d=\"M8 4h12v12h-2V6H8zM4 8h12v12H4zm2 2v8h8v-8z\" />");

    public static Icon Delete { get; } =
        new("<path d=\"M9 3h6l1 2h4v2H4V5h4zM6 9h12l-1 12H7zm3 2v8h2v-8zm4 0v8h2v-8z\" />");

    public static Icon Plus { get; } = new("<path d=\"M11 5h2v6h6v2h-6v6h-2v-6H5v-2h6z\" />");

    public static Icon ZoomIn { get; } = new("<path d=\"M10 3a7 7 0 1 0 4.2 12.6l5.1 5.1 1.4-1.4-5.1-5.1A7 7 0 0 0 "
        + "10 3zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10zM9 7h2v2h2v2h-2v2H9v-2H7V9h2z\" />");

    public static Icon ZoomOut { get; } = new("<path d=\"M10 3a7 7 0 1 0 4.2 12.6l5.1 5.1 1.4-1.4-5.1-5.1A7 7 0 0 0 "
        + "10 3zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10zM7 9h6v2H7z\" />");

    public static Icon RotateLeft { get; } =
        new("<path d=\"M12 4a8 8 0 1 1-8 8h2a6 6 0 1 0 6-6v3L8 5l4-4z\" />");

    public static Icon RotateRight { get; } =
        new("<path d=\"M12 4a8 8 0 1 0 8 8h-2a6 6 0 1 1-6-6v3l4-4-4-4z\" />");

    public static Icon Fit { get; } =
        new("<path d=\"M4 4h6v2H6v4H4zm10 0h6v6h-2V6h-4zM4 14h2v4h4v2H4zm14 0h2v6h-6v-2h4z\" />");

    public static Icon Menu { get; } = new("<path d=\"M3 6h18v2H3zm0 5h18v2H3zm0 5h18v2H3z\" />");

    public static Icon Star { get; } =
        new("<path d=\"M12 17.3 18.2 21l-1.6-7 5.4-4.7-7.2-.6L12 2 9.2 8.7 2 9.3l5.4 4.7-1.6 7z\" />");

    // A large four-pointed star and a small one, the usual sign for writing with AI.
    public static Icon Sparkle { get; } = new("<path d=\"M10 3 11.8 8.2 17 10l-5.2 1.8L10 17l-1.8-5.2L3 10l5.2-1.8zm8 "
        + "10 .9 2.1L21 16l-2.1.9L18 19l-.9-2.1L15 16l2.1-.9z\" />");

    public static Icon More { get; } = new("<path d=\"M6 10a2 2 0 1 0 0 4 2 2 0 0 0 0-4zm6 0a2 2 0 1 0 0 4 2 2 0 0 0 "
        + "0-4zm6 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4z\" />");

    public static Icon Move { get; } = new("<path d=\"M12 2 8.5 5.5 9.9 6.9 11 5.8V11H5.8l1.1-1.1-1.4-1.4L2 12l3.5 "
        + "3.5 1.4-1.4L5.8 13H11v5.2l-1.1-1.1-1.4 1.4L12 22l3.5-3.5-1.4-1.4-1.1 1.1V13h5.2l-1.1 1.1 1.4 1.4L22 12l-3.5"
        + "-3.5-1.4 1.4 1.1 1.1H13V5.8l1.1 1.1 1.4-1.4z\" />");

    // Two arrows chasing each other around a loop, as calendars mark an event that repeats.
    public static Icon Repeat { get; } =
        new("<path d=\"M7 7h9V4l4 4-4 4V9H7v4H5V7zm10 10H8v3l-4-4 4-4v3h9v-4h2v6z\" />");

    // The icon that backs a status tone's color; only the status tones have one.
    public static Icon? ForTone(Tone tone) => tone switch
    {
        Tone.Success => Success,
        Tone.Warning => Warning,
        Tone.Danger => Error,
        Tone.Info => Info,
        _ => null,
    };

    // Dots toward the bottom-right corner; flip it in right-to-left text.
    public static Icon ResizeGrip { get; } = new("<path d=\"M18 18h2v2h-2zm0-4h2v2h-2zm-4 4h2v2h-2zm0-4h2v2h-2zm4-4h2"
        + "v2h-2zm-8 8h2v2h-2z\" />");
}
