namespace Trailblazor.PdfViewer;

/// <summary>
/// The keyboard shortcuts of a <see cref="TbPdfViewer"/>, each in <see cref="TbHotkey"/>'s format, such as
/// <c>"Mod+S"</c>, where Mod is Ctrl, or ⌘ on Apple devices. Null turns one off. They act only while focus is in the
/// viewer, and a letter alone never fires while someone types in a field. The defaults follow browsers' own PDF viewers.
/// </summary>
public sealed record PdfViewerShortcuts
{
    /// <summary>The defaults: N and P for pages, Mod with plus, minus and backslash for zoom, Mod+] to rotate, Mod+F
    /// to find text, Mod+O to open, Mod+S to download, Mod+P to print and D to draw a region. They act only while a
    /// document is open, except Open.</summary>
    public static PdfViewerShortcuts Default { get; } = new();

    /// <summary>Goes to the next page. <c>"N"</c> by default.</summary>
    public string? NextPage { get; init; } = "N";

    /// <summary>Goes to the previous page. <c>"P"</c> by default.</summary>
    public string? PreviousPage { get; init; } = "P";

    /// <summary>Zooms in. <c>"Mod+= Mod+Plus"</c> by default: the key that also types a plus sign, and a plus key of
    /// its own, such as the number pad's.</summary>
    public string? ZoomIn { get; init; } = "Mod+= Mod+Plus";

    /// <summary>Zooms out. <c>"Mod+-"</c> by default.</summary>
    public string? ZoomOut { get; init; } = "Mod+-";

    /// <summary>Fits the page's width to the viewer. <c>"Mod+\"</c> by default.</summary>
    public string? FitWidth { get; init; } = "Mod+\\";

    /// <summary>Turns the pages clockwise. <c>"Mod+]"</c> by default.</summary>
    public string? Rotate { get; init; } = "Mod+]";

    /// <summary>Opens the find bar, or selects its text if it's open, while <see cref="TbPdfViewer.ShowSearch"/> is on.
    /// <c>"Mod+F"</c> by default, in place of the browser's own find, which sees only the text of the pages near the view.
    /// </summary>
    public string? Search { get; init; } = "Mod+F";

    /// <summary>Opens a PDF from the user's device, while <see cref="TbPdfViewer.ShowOpen"/> is on. <c>"Mod+O"</c> by
    /// default.</summary>
    public string? Open { get; init; } = "Mod+O";

    /// <summary>Downloads the document, while <see cref="TbPdfViewer.ShowDownload"/> is on. <c>"Mod+S"</c> by
    /// default.</summary>
    public string? Download { get; init; } = "Mod+S";

    /// <summary>Prints the document, while <see cref="TbPdfViewer.ShowPrint"/> is on. <c>"Mod+P"</c> by default, which
    /// the browser would otherwise take to print the whole page.</summary>
    public string? Print { get; init; } = "Mod+P";

    /// <summary>Starts drawing a region from the keyboard, while the draw tool is chosen and the viewer isn't
    /// read-only, as <see cref="PdfViewerController.StartKeyboardDrawAsync"/> does. <c>"D"</c> by default.</summary>
    public string? Draw { get; init; } = "D";

    /// <summary>Shows the pages dark, or in the document's own colors if they're dark, as the toolbar's button does,
    /// while <see cref="TbPdfViewer.ShowPageColors"/> is on. Null by default, since browsers' own PDF viewers have no
    /// key for it.</summary>
    public string? DarkPages { get; init; }

    /// <summary>Fills the screen with the viewer, or brings it back, as the toolbar's button does, while
    /// <see cref="TbPdfViewer.ShowFullScreen"/> is on. Null by default, since browsers' own PDF viewers have no key for
    /// it.</summary>
    public string? FullScreen { get; init; }
}
